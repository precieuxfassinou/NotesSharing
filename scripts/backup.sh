#!/usr/bin/env bash
# Sauvegarde PostgreSQL (notes + keycloak) et MinIO (fiches de cours).
# Usage : depuis la racine du projet, ./scripts/backup.sh
set -euo pipefail

NETWORK="notessharing_default"
STAMP="$(date +%Y%m%d-%H%M%S)"
DIR="backups/$STAMP"
mkdir -p "$DIR/minio"

echo "== Sauvegarde notes-db =="
docker exec notesharing-notes-db pg_dump -U notes_user --clean --if-exists -f /tmp/notes-db.sql notesdb
docker cp notesharing-notes-db:/tmp/notes-db.sql "$DIR/notes-db.sql"

echo "== Sauvegarde keycloak-db =="
docker exec notesharing-keycloak-db pg_dump -U keycloak --clean --if-exists -f /tmp/keycloak-db.sql keycloak
docker cp notesharing-keycloak-db:/tmp/keycloak-db.sql "$DIR/keycloak-db.sql"

echo "== Sauvegarde MinIO (bucket notes-files) =="
MINIO_USER="$(docker exec notesharing-files-storage printenv MINIO_ROOT_USER)"
MINIO_PASS="$(docker exec notesharing-files-storage printenv MINIO_ROOT_PASSWORD)"
MC_ENV="MC_HOST_src=http://$MINIO_USER:$MINIO_PASS@files-storage:9000"
docker run --rm --network "$NETWORK" -e "$MC_ENV" minio/mc mb --ignore-existing src/notes-files >/dev/null
docker run --rm --network "$NETWORK" -e "$MC_ENV" -v "$(pwd)/$DIR/minio:/backup" minio/mc mirror --overwrite --quiet src/notes-files /backup

echo ""
echo "Sauvegarde terminee : $DIR"
