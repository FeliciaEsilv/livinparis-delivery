#!/usr/bin/env bash
# Prépare l'hôte Docker : secret de base de données + volume nommé. Idempotent, n'affiche JAMAIS le mot de passe.
set -Eeuo pipefail
ROOT="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd -P)"
cd "$ROOT"

umask 077
mkdir -p secrets
chmod 700 secrets   # seul ton compte peut lister ce dossier

if [[ -s secrets/db_password ]]; then
  echo "secrets/db_password existe déjà : conservé."
else
  python3 -c 'import secrets, sys; sys.stdout.write(secrets.token_hex(24))' > secrets/db_password
  echo "secrets/db_password créé (48 caractères aléatoires, valeur non affichée)."
fi
# L'API tourne en UID 10001 : le fichier monté doit être lisible par un autre utilisateur que toi.
# Compromis assumé : fichier en 0644 DANS un dossier en 0700 (voir THREAT_MODEL du TD5).
chmod 644 secrets/db_password

if docker volume inspect pg-data-livin >/dev/null 2>&1; then
  echo "volume pg-data-livin existe déjà : conservé."
else
  docker volume create --label course.lab=TD03 --label course.environment=course-lab pg-data-livin >/dev/null
  echo "volume pg-data-livin créé."
fi
echo "OK. Étape suivante : voir README.md (section 3)."
