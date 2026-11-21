#!/usr/bin/env bash
# Retour au digest précédent P : pull, activation, vérification du label OCI contre /version,
# non-régression, puis échange de l'état current/previous SEULEMENT après réussite.
# Un simple redémarrage n'est pas un rollback : on réactive une image précise.
# Rollback d'IMAGE uniquement : la base de données n'est pas modifiée (voir TD3 pour sa restauration).
set -Eeuo pipefail

ROOT="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd -P)"
cd "$ROOT"
. scripts/course-env.sh

PROJECT="${COMPOSE_PROJECT_NAME:-docker-delivery}"
STATE_DIR="$ROOT/deploy/state"
CURRENT="$STATE_DIR/current-image"
PREVIOUS="$STATE_DIR/previous-image"
PENDING="$STATE_DIR/pending-image"
MARKER="$STATE_DIR/rollback-in-progress"
digest_re='^ghcr\.io/[a-z0-9][a-z0-9._/-]*@sha256:[0-9a-f]{64}$'

log() { printf '%s %s\n' "$(date -u +%FT%TZ)" "$*" | tee -a "$STATE_DIR/deploy.log" >&2; }

# 1) Il faut les DEUX coordonnées immuables enregistrées.
[[ -s "$CURRENT" && -s "$PREVIOUS" ]] || { echo "ERROR: current-image et previous-image doivent exister dans $STATE_DIR" >&2; exit 1; }
current="$(cat "$CURRENT")"; previous="$(cat "$PREVIOUS")"
[[ "$current" =~ $digest_re ]]  || { echo "ERROR: current-image n'est pas un digest GHCR : $current" >&2; exit 1; }
[[ "$previous" =~ $digest_re ]] || { echo "ERROR: previous-image n'est pas un digest GHCR : $previous" >&2; exit 1; }
[[ "$current" != "$previous" ]] || { echo "ERROR: current et previous sont identiques : rien à restaurer" >&2; exit 1; }

if ! mkdir "$STATE_DIR/.lock" 2>/dev/null; then echo "ERROR: une opération est en cours ($STATE_DIR/.lock)" >&2; exit 1; fi
trap 'rmdir "$STATE_DIR/.lock" 2>/dev/null || true' EXIT

printf 'from=%s\nto=%s\nstarted_at=%s\n' "$current" "$previous" "$(date -u +%FT%TZ)" > "$MARKER"
log "rollback : $current -> $previous"

# 2) Pull de P (déjà en cache en général ; sinon un login GHCR peut être nécessaire).
if ! docker pull --platform "$COURSE_IMAGE_PLATFORM" "$previous"; then
  docker image inspect "$previous" >/dev/null 2>&1 || { log "P absent du cache et pull impossible : rollback impossible"; exit 1; }
  log "pull impossible, utilisation de l'image P déjà présente en local"
fi

# 3) Activation de P (uniquement l'API).
sha="$(docker image inspect --format '{{index .Config.Labels "org.opencontainers.image.revision"}}' "$previous")"
[[ "$sha" =~ ^[0-9a-f]{40}$ ]] || { log "label de révision de P invalide : '$sha'"; exit 1; }
DELIVERY_API_IMAGE="$previous" docker compose -p "$PROJECT" up --detach --no-build --no-deps --force-recreate \
  --wait --wait-timeout 120 delivery-api

# 4) Vérification : l'image active est P, /version annonce son SHA, la non-régression passe.
id="$(docker compose -p "$PROJECT" ps -q delivery-api)"
[[ "$(docker inspect --format '{{.Config.Image}}' "$id")" == "$previous" ]] || { log "l'API ne tourne pas sur P"; exit 1; }
for attempt in 1 2 3 4 5 6; do
  if EXPECTED_GIT_SHA="$sha" bash scripts/smoke.sh >/dev/null 2>&1; then break; fi
  [[ "$attempt" -lt 6 ]] || { log "smoke.sh en échec après rollback : état non échangé, marqueur conservé"; exit 1; }
  sleep 5
done
EXPECTED_GIT_SHA="$sha" bash scripts/regression.sh >/dev/null || { log "regression.sh en échec après rollback : état non échangé, marqueur conservé"; exit 1; }

# 5) Échange de l'état, seulement maintenant que la récupération est prouvée.
printf '%s\n' "$previous" > "$STATE_DIR/current-image.tmp"
printf '%s\n' "$current"  > "$STATE_DIR/previous-image.tmp"
mv -f "$STATE_DIR/current-image.tmp"  "$CURRENT"
mv -f "$STATE_DIR/previous-image.tmp" "$PREVIOUS"
rm -f "$MARKER" "$PENDING"
log "rollback réussi : actif=$previous (ancien candidat conservé comme previous=$current)"
