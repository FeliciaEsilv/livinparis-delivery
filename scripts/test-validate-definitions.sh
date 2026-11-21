#!/usr/bin/env bash
# Démontre que le validateur REJETTE une exigence violée (et accepte le projet sain).
set -Eeuo pipefail
ROOT="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd -P)"
tmp="$(mktemp -d)"; trap 'rm -rf -- "$tmp"' EXIT

fresh() { rm -rf "$tmp/p"; mkdir -p "$tmp/p/.github/workflows"
  cp "$ROOT/Dockerfile" "$ROOT/compose.yaml" "$tmp/p/"
  cp "$ROOT/.github/workflows/container-delivery.yml" "$tmp/p/.github/workflows/"; }
must_fail() {  # $1 = description ; le validateur doit sortir avec un code non nul
  if bash "$ROOT/scripts/validate-definitions.sh" "$tmp/p" >/dev/null 2>&1; then
    echo "ÉCHEC DU TEST : violation non détectée -> $1" >&2; exit 1
  fi
  echo "ok : violation rejetée -> $1"
}

fresh; bash "$ROOT/scripts/validate-definitions.sh" "$tmp/p" >/dev/null && echo "ok : projet sain accepté"

fresh; sed -i 's|^    user: "10001:10001"|    user: "0:0"|' "$tmp/p/compose.yaml";                       must_fail "API lancée en root"
fresh; sed -i 's|^    read_only: true|    read_only: false|' "$tmp/p/compose.yaml";                  must_fail "système de fichiers inscriptible"
fresh; sed -i 's|127.0.0.1:\${COURSE_HTTP_PORT:-8080}:8080|0.0.0.0:8080:8080|' "$tmp/p/compose.yaml";   must_fail "proxy publié sur toutes les interfaces"
fresh; printf '      - /var/run/docker.sock:/var/run/docker.sock\n' >> "$tmp/p/compose.yaml";           must_fail "socket Docker monté"
fresh; sed -i 's|POSTGRES_PASSWORD_FILE: /run/secrets/postgres_password|POSTGRES_PASSWORD: secret|' "$tmp/p/compose.yaml"; must_fail "mot de passe en variable"
fresh; sed -i 's|@sha256:f7d23353e1b15400d22ebe31189f4d314b87a4c129cc400c8c2d8d4ca127bf81||' "$tmp/p/compose.yaml"; must_fail "image PostgreSQL sans digest"
fresh; sed -i 's|^USER 10001:10001|USER root|' "$tmp/p/Dockerfile";                                      must_fail "Dockerfile sans USER 10001"
fresh; sed -i 's|actions/checkout@[0-9a-f]\{40\}|actions/checkout@v4|' "$tmp/p/.github/workflows/container-delivery.yml"; must_fail "action non figée"
fresh; printf '      - run: docker run -v /var/run/docker.sock:/var/run/docker.sock x\n' >> "$tmp/p/.github/workflows/container-delivery.yml"; must_fail "docker.sock dans la CI"

echo "PASS : le validateur rejette bien chaque violation testée"
