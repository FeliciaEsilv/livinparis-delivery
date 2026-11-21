#!/usr/bin/env bash
# Rejette les définitions de livraison dangereuses (Dockerfile, compose.yaml, workflow CI).
# Usage : bash scripts/validate-definitions.sh [racine-du-projet]
# Exigences publiques vérifiées ici (TD2 à TD6) : pas de tag mutable, pas de root, pas de socket Docker,
# publication uniquement sur la boucle locale, secrets par fichier, durcissement, limites, actions figées.
set -Eeuo pipefail

ROOT="${1:-$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd -P)}"
DF="$ROOT/Dockerfile"; CF="$ROOT/compose.yaml"; WF="$ROOT/.github/workflows/container-delivery.yml"
errors=0
bad() { echo "REJETÉ : $*" >&2; errors=$((errors + 1)); }
count() { grep -cE "$1" "$2" || true; }

for f in "$DF" "$CF" "$WF"; do [[ -f "$f" ]] || { echo "fichier manquant : $f" >&2; exit 2; }; done

# --- Dockerfile ---
grep -qE '^USER[[:space:]]+10001' "$DF"                      || bad "Dockerfile : l'image doit s'exécuter en UID 10001 (USER 10001...)"
grep -qE '^HEALTHCHECK' "$DF"                                || bad "Dockerfile : HEALTHCHECK manquant"
grep -q 'org.opencontainers.image.revision' "$DF"            || bad "Dockerfile : label OCI revision manquant"
grep -qE '^ENTRYPOINT[[:space:]]+\[' "$DF"                   || bad "Dockerfile : ENTRYPOINT en forme exec requis"
grep -qE ':latest([[:space:]]|$)' "$DF"                      && bad "Dockerfile : tag :latest interdit"
grep -qE '^ADD[[:space:]]+https?://' "$DF"                   && bad "Dockerfile : ADD depuis une URL interdit"
grep -qiE '^(ENV|ARG)[[:space:]]+[A-Z_]*(PASSWORD|SECRET|TOKEN)[A-Z_]*=' "$DF" && bad "Dockerfile : secret en ENV/ARG"

# --- compose.yaml ---
grep -qE 'privileged:[[:space:]]*true' "$CF"                 && bad "compose : privileged: true interdit"
grep -q 'docker\.sock' "$CF"                                 && bad "compose : montage de docker.sock interdit"
grep -qE 'network_mode:[[:space:]]*"?host' "$CF"             && bad "compose : network_mode host interdit"
grep -qE 'pid:[[:space:]]*"?host' "$CF"                      && bad "compose : pid host interdit"
grep -qE '^[[:space:]]*POSTGRES_PASSWORD:' "$CF"             && bad "compose : mot de passe en variable (utiliser POSTGRES_PASSWORD_FILE)"
grep -qE '^[[:space:]]*-[[:space:]]*"?(0\.0\.0\.0:|[0-9]+:[0-9]+)' "$CF" && bad "compose : port publié hors 127.0.0.1"
[[ "$(count '^[[:space:]]*-[[:space:]]*"127\.0\.0\.1:' "$CF")" -eq 1 ]] || bad "compose : exactement une publication sur 127.0.0.1 attendue (le proxy)"
grep -q 'POSTGRES_PASSWORD_FILE' "$CF"                       || bad "compose : POSTGRES_PASSWORD_FILE manquant"
[[ "$(count '^[[:space:]]*read_only:[[:space:]]*true' "$CF")" -ge 2 ]]        || bad "compose : read_only: true requis pour l'API et le proxy"
[[ "$(count '^[[:space:]]*-[[:space:]]*ALL[[:space:]]*$' "$CF")" -ge 3 ]]      || bad "compose : cap_drop ALL requis pour les 3 services"
[[ "$(count 'no-new-privileges:true' "$CF")" -ge 3 ]]                          || bad "compose : no-new-privileges requis pour les 3 services"
[[ "$(count '^[[:space:]]*mem_limit:' "$CF")" -ge 3 ]]                         || bad "compose : mem_limit requis pour les 3 services"
[[ "$(count '^[[:space:]]*pids_limit:' "$CF")" -ge 3 ]]                        || bad "compose : pids_limit requis pour les 3 services"
grep -qE '^[[:space:]]*user:[[:space:]]*"?10001:10001' "$CF" || bad "compose : l'API doit tourner en 10001:10001"
# toute image de service doit être épinglée par digest (sauf l'API, injectée via DELIVERY_API_IMAGE)
while IFS= read -r line; do
  [[ "$line" == *DELIVERY_API_IMAGE* || "$line" == *@sha256:* ]] || bad "compose : image non épinglée par digest : $line"
done < <(grep -E '^[[:space:]]*image:' "$CF")

# --- workflow CI ---
grep -q 'docker\.sock' "$WF"                                 && bad "workflow : docker.sock interdit (scan via archive d'image, pas via le démon)"
grep -qiE 'ssh-action|ssh -|scp ' "$WF"                      && bad "workflow : aucun accès SSH/déploiement depuis la CI"
[[ "$(count '^[[:space:]]*packages:[[:space:]]*write' "$WF")" -eq 1 ]]    || bad "workflow : packages: write doit apparaître une seule fois (job de publication)"
while IFS= read -r line; do
  [[ "$line" =~ @[0-9a-f]{40}([[:space:]]|$) ]] || bad "workflow : action non figée par SHA complet : $line"
done < <(grep -E '^[[:space:]]*-?[[:space:]]*uses:' "$WF")
while IFS= read -r name; do
  [[ "$name" == "secrets.GITHUB_TOKEN" ]] || bad "workflow : secret inattendu $name"
done < <(grep -oE 'secrets\.[A-Za-z0-9_]+' "$WF" | sort -u)

if (( errors > 0 )); then echo "ÉCHEC : $errors exigence(s) violée(s)" >&2; exit 1; fi
echo "PASS : définitions conformes aux exigences vérifiées"
