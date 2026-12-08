#!/usr/bin/env bash
# Restauration PostgreSQL (notes + keycloak) et MinIO depuis un dossier de sauvegarde.
# Usage : ./scripts/restore.sh ./backups/AAAAMMJJ-HHMMSS
set -euo pipefail

if [ $# -lt 1 ]; then
  echo "Usage : ./scripts/restore.sh <dossier_backup>"
  exit 1
fi

BACKUP="$1"
NETWORK="notessharing_default"
[ -d "$BACKUP" ] || { echo "Dossier de sauvegarde introuvable : $BACKUP"; exit 1; }
FULL="$(cd "$BACKUP" && pwd)"

echo "== Restauration notes-db =="
docker cp "$FULL/notes-db.sql" notesharing-notes-db:/tmp/notes-db.sql
docker exec notesharing-notes-db psql -U notes_user -d notesdb -f /tmp/notes-db.sql

echo "== Restauration keycloak-db =="
docker cp "$FULL/keycloak-db.sql" notesharing-keycloak-db:/tmp/keycloak-db.sql
docker exec notesharing-keycloak-db psql -U keycloak -d keycloak -f /tmp/keycloak-db.sql

echo "== Restauration MinIO (bucket notes-files) =="
MINIO_USER="$(docker exec notesharing-files-storage printenv MINIO_ROOT_USER)"
MINIO_PASS="$(docker exec notesharing-files-storage printenv MINIO_ROOT_PASSWORD)"
MC_ENV="MC_HOST_dst=http://$MINIO_USER:$MINIO_PASS@files-storage:9000"
docker run --rm --network "$NETWORK" -e "$MC_ENV" minio/mc mb --ignore-existing dst/notes-files >/dev/null
docker run --rm --network "$NETWORK" -e "$MC_ENV" -v "$FULL/minio:/backup" minio/mc mirror --overwrite --quiet /backup dst/notes-files

echo ""
echo "Restauration terminee."
echo "IMPORTANT : redemarre Keycloak pour qu'il recharge son etat  ->  docker compose restart keycloak"
