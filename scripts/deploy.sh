#!/usr/bin/env bash
# Déploie UN digest GHCR immuable sur cet hôte Docker : pull (jamais de build), activation, vérification,
# et retour automatique au digest précédent si le candidat échoue. La base de données n'est jamais touchée.
#
# État sur l'hôte (deploy/state/, ignoré par Git) :
#   current-image  digest actif et vérifié          previous-image  digest connu bon précédent (P)
#   pending-image  marqueur "opération en cours" : s'il reste après coup, une opération a été interrompue
#   failed-*       trace d'un candidat qui a échoué    deploy.log   journal
set -Eeuo pipefail

IMAGE_REF="${1:-}"
digest_re='^ghcr\.io/[a-z0-9][a-z0-9._/-]*@sha256:[0-9a-f]{64}$'

# 1) Contrat : n'accepter qu'un digest GHCR immuable. Vérifié AVANT tout accès à Docker ou à l'état.
if [[ ! "$IMAGE_REF" =~ $digest_re ]]; then
  echo "ERROR: Only immutable GHCR digests are allowed (ghcr.io/<owner>/<repo>/delivery-api@sha256:<64 hex>)" >&2
  exit 1
fi

ROOT="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd -P)"
cd "$ROOT"
. scripts/course-env.sh

PROJECT="${COMPOSE_PROJECT_NAME:-docker-delivery}"
STATE_DIR="$ROOT/deploy/state"
CURRENT="$STATE_DIR/current-image"
PREVIOUS="$STATE_DIR/previous-image"
PENDING="$STATE_DIR/pending-image"
mkdir -p "$STATE_DIR"; chmod 700 "$STATE_DIR"

log() { printf '%s %s\n' "$(date -u +%FT%TZ)" "$*" | tee -a "$STATE_DIR/deploy.log" >&2; }

# Un seul déploiement à la fois.
if ! mkdir "$STATE_DIR/.lock" 2>/dev/null; then echo "ERROR: un autre déploiement est en cours ($STATE_DIR/.lock)" >&2; exit 1; fi
trap 'rmdir "$STATE_DIR/.lock" 2>/dev/null || true' EXIT

# Une opération interrompue laisse un marqueur : on refuse de continuer sans revue humaine.
if [[ -e "$PENDING" ]]; then
  echo "ERROR: opération interrompue détectée (candidat $(cat "$PENDING")). Lis $STATE_DIR/deploy.log, puis exécute scripts/rollback.sh ou supprime le marqueur après vérification." >&2
  exit 1
fi

image_revision() { docker image inspect --format '{{index .Config.Labels "org.opencontainers.image.revision"}}' "$1"; }

running_image() {
  local id
  id="$(docker compose -p "$PROJECT" ps -q delivery-api 2>/dev/null | head -n1 || true)"
  if [[ -n "$id" ]]; then docker inspect --format '{{.Config.Image}}' "$id" 2>/dev/null || true; fi
}

# Image actuellement active (P pour ce déploiement).
current=""
if [[ -s "$CURRENT" ]]; then
  current="$(cat "$CURRENT")"
else
  candidate_current="$(running_image)"
  if [[ "$candidate_current" =~ $digest_re ]]; then current="$candidate_current"; printf '%s\n' "$current" > "$CURRENT"; fi
fi
if [[ "$current" == "$IMAGE_REF" ]]; then log "déjà actif : $IMAGE_REF"; exit 0; fi

activate() {  # $1 = image ; recrée UNIQUEMENT l'API (proxy et base restent en place)
  DELIVERY_API_IMAGE="$1" docker compose -p "$PROJECT" up --detach --no-build --no-deps --force-recreate \
    --wait --wait-timeout 120 delivery-api
}

verify() {  # $1 = image ; l'image qui tourne doit être exactement celle demandée
  local image="$1" sha id attempt
  sha="$(image_revision "$image")" || return 1
  id="$(docker compose -p "$PROJECT" ps -q delivery-api)"
  [[ "$(docker inspect --format '{{.Config.Image}}' "$id")" == "$image" ]] || { log "l'API ne tourne pas sur $image"; return 1; }
  # Le proxy rafraîchit son DNS toutes les 10 s : quelques essais après recréation de l'API.
  for attempt in 1 2 3 4 5 6; do
    if EXPECTED_GIT_SHA="$sha" bash scripts/smoke.sh >/dev/null 2>&1; then break; fi
    [[ "$attempt" -lt 6 ]] || { log "smoke.sh en échec"; return 1; }
    sleep 5
  done
  EXPECTED_GIT_SHA="$sha" bash scripts/regression.sh >/dev/null || { log "regression.sh en échec"; return 1; }
}

printf '%s\n' "$IMAGE_REF" > "$PENDING"
log "début du déploiement : candidat D=$IMAGE_REF ; actif P=${current:-<aucun>}"

# 2) Pull, jamais de build : si le digest est refusé ou absent, rien n'a changé.
if ! docker pull --platform "$COURSE_IMAGE_PLATFORM" "$IMAGE_REF"; then
  log "pull refusé ou impossible (login GHCR ? droits du package ?) : aucune modification"
  rm -f "$PENDING"; exit 1
fi
if [[ ! "$(image_revision "$IMAGE_REF")" =~ ^[0-9a-f]{40}$ ]]; then
  log "le label org.opencontainers.image.revision est absent ou invalide : candidat refusé"
  rm -f "$PENDING"; exit 1
fi

# 3) Activation puis vérification.
if activate "$IMAGE_REF" && verify "$IMAGE_REF"; then
  if [[ -n "$current" ]]; then
    printf '%s\n' "$current" > "$STATE_DIR/previous-image.tmp"; mv -f "$STATE_DIR/previous-image.tmp" "$PREVIOUS"
  fi
  printf '%s\n' "$IMAGE_REF" > "$STATE_DIR/current-image.tmp"; mv -f "$STATE_DIR/current-image.tmp" "$CURRENT"
  rm -f "$PENDING"
  log "déploiement réussi : actif=$IMAGE_REF précédent=${current:-<aucun>}"
  exit 0
fi

# 4) Échec : trace, puis retour à P si on en a un.
printf 'candidate=%s\nprevious=%s\nat=%s\n' "$IMAGE_REF" "$current" "$(date -u +%FT%TZ)" > "$STATE_DIR/failed-$(date -u +%Y%m%dT%H%M%SZ)"
log "ÉCHEC du candidat $IMAGE_REF"
if [[ -n "$current" ]]; then
  log "retour automatique à $current"
  if activate "$current" && verify "$current"; then
    rm -f "$PENDING"; log "retour réussi : actif=$current"
  else
    log "ÉCHEC DU RETOUR : marqueur $PENDING conservé, intervention humaine nécessaire"
  fi
else
  log "aucun digest précédent connu : pas de retour automatique possible (marqueur conservé)"
fi
exit 1
