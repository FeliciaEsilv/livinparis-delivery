#!/usr/bin/env bash
# Épingle les images .NET par digest dans versions.env (exigence du cours : pas de tag mutable seul).
set -Eeuo pipefail
ROOT="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd -P)"
cd "$ROOT"
. scripts/course-env.sh

pin() {  # $1 = nom de variable ; $2 = référence actuelle (tag, avec ou sans digest déjà présent)
  local var="$1" ref="${2%%@*}" digest pinned
  docker pull --platform "$COURSE_IMAGE_PLATFORM" "$ref" >/dev/null
  digest="$(docker image inspect --format '{{index .RepoDigests 0}}' "$ref")"
  digest="${digest#*@}"
  [[ "$digest" =~ ^sha256:[0-9a-f]{64}$ ]] || { echo "digest introuvable pour $ref" >&2; exit 1; }
  pinned="${ref}@${digest}"
  sed -i "s|^${var}=.*|${var}=${pinned}|" versions.env
  echo "${var}=${pinned}"
}

pin DOTNET_SDK_IMAGE "$DOTNET_SDK_IMAGE"
pin DOTNET_RUNTIME_IMAGE "$DOTNET_RUNTIME_IMAGE"
echo "versions.env mis à jour : committe-le, puis reconstruis l'image."
