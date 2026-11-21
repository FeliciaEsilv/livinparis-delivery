#!/usr/bin/env bash
# Contrat d'exécution : inspecte les conteneurs EN COURS et échoue si une exigence est violée.
set -Eeuo pipefail

PROJECT="${COMPOSE_PROJECT_NAME:-docker-delivery}"
errors=0
bad() { echo "VIOLATION : $*" >&2; errors=$((errors + 1)); }
ok()  { echo "ok : $*"; }
insp() { docker inspect --format "$2" "$1"; }

declare -A ID
for svc in proxy delivery-api postgres; do
  ID[$svc]="$(docker compose -p "$PROJECT" ps -q "$svc")"
  [[ -n "${ID[$svc]}" ]] || { echo "service $svc non démarré" >&2; exit 1; }
done

# 1. Publication : seul le proxy, uniquement sur 127.0.0.1
published="$(insp "${ID[proxy]}" '{{range $p, $b := .HostConfig.PortBindings}}{{range $b}}{{.HostIp}}:{{.HostPort}} {{end}}{{end}}')"
[[ -n "$published" ]] || bad "le proxy ne publie aucun port"
for b in $published; do [[ "$b" == 127.0.0.1:* ]] || bad "proxy publié hors boucle locale : $b"; done
for svc in delivery-api postgres; do
  pb="$(insp "${ID[$svc]}" '{{json .HostConfig.PortBindings}}')"
  [[ "$pb" == "{}" || "$pb" == "null" ]] && ok "$svc n'est pas publié" || bad "$svc publie des ports : $pb"
done

# 2. Réseaux : data est interne ; le proxy n'atteint pas la base
[[ "$(docker network inspect "${PROJECT}_data" --format '{{.Internal}}')" == "true" ]] && ok "réseau data interne" || bad "le réseau data n'est pas interne"
proxy_nets="$(insp "${ID[proxy]}" '{{range $k, $v := .NetworkSettings.Networks}}{{$k}} {{end}}')"
[[ "$proxy_nets" != *"${PROJECT}_data"* ]] && ok "le proxy n'est pas sur le réseau data" || bad "le proxy est sur le réseau data"
pg_nets="$(insp "${ID[postgres]}" '{{range $k, $v := .NetworkSettings.Networks}}{{$k}} {{end}}')"
[[ "$pg_nets" != *"${PROJECT}_edge"* ]] && ok "postgres n'est pas sur le réseau edge" || bad "postgres est sur le réseau edge"

# 3. Durcissement commun aux 3 services
for svc in proxy delivery-api postgres; do
  id="${ID[$svc]}"
  [[ "$(insp "$id" '{{.HostConfig.Privileged}}')" == "false" ]] || bad "$svc est privilégié"
  [[ "$(insp "$id" '{{.HostConfig.NetworkMode}}')" != "host" ]] || bad "$svc utilise le réseau hôte"
  [[ -z "$(insp "$id" '{{.HostConfig.PidMode}}')" ]] || bad "$svc partage l'espace de PID de l'hôte"
  [[ "$(insp "$id" '{{json .HostConfig.CapDrop}}')" == *'"ALL"'* ]] || bad "$svc ne retire pas toutes les capacités"
  [[ "$(insp "$id" '{{json .HostConfig.SecurityOpt}}')" == *"no-new-privileges"* ]] || bad "$svc sans no-new-privileges"
  [[ "$(insp "$id" '{{range .Mounts}}{{.Source}} {{end}}')" != *docker.sock* ]] || bad "$svc monte le socket Docker"
  mem="$(insp "$id" '{{.HostConfig.Memory}}')"; cpu="$(insp "$id" '{{.HostConfig.NanoCpus}}')"; pids="$(insp "$id" '{{.HostConfig.PidsLimit}}')"
  [[ "$mem" =~ ^[1-9][0-9]*$ ]]  || bad "$svc sans limite mémoire"
  [[ "$cpu" =~ ^[1-9][0-9]*$ ]]  || bad "$svc sans limite CPU"
  [[ "$pids" =~ ^[1-9][0-9]*$ ]] || bad "$svc sans limite de processus"
done

# 4. API et proxy : non-root pour l'API, systèmes de fichiers racine en lecture seule
[[ "$(insp "${ID[delivery-api]}" '{{.Config.User}}')" == "10001:10001" ]] && ok "API en 10001:10001" || bad "l'API ne tourne pas en 10001:10001"
for svc in delivery-api proxy; do
  [[ "$(insp "${ID[$svc]}" '{{.HostConfig.ReadonlyRootfs}}')" == "true" ]] || bad "$svc : système de fichiers racine inscriptible"
done

# 5. Secrets : fichier monté en lecture seule, jamais de mot de passe dans l'environnement
for svc in delivery-api postgres; do
  id="${ID[$svc]}"
  [[ "$(insp "$id" '{{range .Mounts}}{{.Destination}}:{{.RW}} {{end}}')" == *"/run/secrets/postgres_password:false"* ]] || bad "$svc : secret absent ou inscriptible"
  envs="$(insp "$id" '{{range .Config.Env}}{{println .}}{{end}}')"
  grep -q '^POSTGRES_PASSWORD=' <<<"$envs" && bad "$svc : mot de passe en variable d'environnement"
  grep -q '^POSTGRES_PASSWORD_FILE=/run/secrets/postgres_password$' <<<"$envs" || bad "$svc : POSTGRES_PASSWORD_FILE manquant"
done

# 6. Données : volume nommé persistant pour PostgreSQL
[[ "$(insp "${ID[postgres]}" '{{range .Mounts}}{{.Destination}}={{.Name}} {{end}}')" == *"/var/lib/postgresql/data=pg-data-livin"* ]] \
  && ok "données sur le volume pg-data-livin" || bad "PostgreSQL n'utilise pas le volume pg-data-livin"

if (( errors > 0 )); then echo "ÉCHEC : $errors violation(s) du contrat d'exécution" >&2; exit 1; fi
echo "PASS : contrat d'exécution respecté"
