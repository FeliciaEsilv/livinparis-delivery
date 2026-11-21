#!/usr/bin/env bash
# Non-régression : isolation réseau, identité de l'image, persistance des données, chemin d'écriture.
# Échoue (code non nul) si l'identité ne correspond pas ou si un comportement requis est cassé.
set -Eeuo pipefail

PROJECT="${COMPOSE_PROJECT_NAME:-docker-delivery}"
BASE_URL="${BASE_URL:-http://127.0.0.1:${COURSE_HTTP_PORT:-8080}}"

fail() { echo "ERREUR : $*" >&2; exit 1; }

# JSON -> valeur d'un champ (python3, déjà requis par le cours). Usage: jget '<json>' 'a.b.c'
jget() {
  python3 - "$1" "$2" <<'PY'
import json, sys
value = json.loads(sys.argv[1])
for part in sys.argv[2].split('.'):
    value = value[int(part)] if isinstance(value, list) else value[part]
print(value)
PY
}
http() { curl --fail --silent --show-error --max-time 10 "$@"; }

echo "1. Isolation réseau : seul le proxy est publié, sur la boucle locale"
proxy_port="$(docker compose -p "$PROJECT" port proxy 8080)"
[[ "$proxy_port" == 127.0.0.1:* ]] || fail "le proxy est exposé sur $proxy_port au lieu de 127.0.0.1"
for svc in delivery-api postgres; do
  id="$(docker compose -p "$PROJECT" ps -q "$svc")"
  [[ -n "$id" ]] || fail "service $svc absent"
  bindings="$(docker inspect --format '{{json .HostConfig.PortBindings}}' "$id")"
  [[ "$bindings" == "{}" || "$bindings" == "null" ]] || fail "$svc publie un port sur l'hôte : $bindings"
done

echo "2. Identité : /version doit correspondre au label OCI de l'image qui tourne"
api_id="$(docker compose -p "$PROJECT" ps -q delivery-api)"
running_image="$(docker inspect --format '{{.Config.Image}}' "$api_id")"
label_sha="$(docker image inspect --format '{{index .Config.Labels "org.opencontainers.image.revision"}}' "$running_image")"
[[ "$label_sha" =~ ^[0-9a-f]{40}$ ]] || fail "label org.opencontainers.image.revision invalide : '$label_sha'"
served_sha="$(jget "$(http "$BASE_URL/version")" git_sha)"
[[ "$served_sha" == "$label_sha" ]] || fail "/version annonce $served_sha mais l'image porte $label_sha"
if [[ -n "${EXPECTED_GIT_SHA:-}" && "$served_sha" != "$EXPECTED_GIT_SHA" ]]; then
  fail "SHA attendu $EXPECTED_GIT_SHA, observé $served_sha"
fi
http "$BASE_URL/healthz" >/dev/null
[[ "$(jget "$(http "$BASE_URL/readyz")" status)" == "ready" ]] || fail "/readyz n'est pas 'ready'"

echo "3. Persistance : les données de démonstration sont toujours là"
[[ "$(jget "$(http "$BASE_URL/api/plats/1")" id_plat)" == "1" ]] || fail "plat 1 introuvable"
total="$(jget "$(http "$BASE_URL/api/commandes/1")" total_plats)"
python3 - "$total" <<'PY' || fail "total de la commande 1 inattendu : $total (attendu 70.0)"
import sys
raise SystemExit(0 if abs(float(sys.argv[1]) - 70.0) < 0.001 else 1)
PY

echo "4. Chemin d'écriture : créer un plat, le relire, le désactiver"
name="regression-$(date +%s)"
created="$(http -X POST -H 'Content-Type: application/json' \
  -d "{\"nom\":\"$name\",\"prix\":1.5,\"nb_plats_dispo\":1,\"id_utilisateur\":3,\"nationalite\":\"test\"}" \
  "$BASE_URL/api/plats")"
new_id="$(jget "$created" id_plat)"
[[ "$(jget "$(http "$BASE_URL/api/plats/$new_id")" nom)" == "$name" ]] || fail "relecture du plat $new_id échouée"
http -X DELETE "$BASE_URL/api/plats/$new_id" >/dev/null
[[ "$(jget "$(http "$BASE_URL/api/plats/$new_id")" situation)" == "Inactif" ]] || fail "plat $new_id non désactivé"

echo "5. Métro : un chemin existe entre deux stations voisines"
[[ "$(jget "$(http "$BASE_URL/api/metro/chemin?depart=1&arrivee=2")" changements)" == "0" ]] || fail "chemin métro inattendu"

echo "PASS : tous les tests de régression sont passés"
