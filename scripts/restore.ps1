# Restauration PostgreSQL (notes + keycloak) et MinIO depuis un dossier de sauvegarde.
# Usage : .\scripts\restore.ps1 -Backup .\backups\AAAAMMJJ-HHMMSS
param(
    [Parameter(Mandatory = $true)][string]$Backup
)
$ErrorActionPreference = "Stop"

if (-not (Test-Path $Backup)) { throw "Dossier de sauvegarde introuvable : $Backup" }
$network = "notessharing_default"
$full    = (Resolve-Path $Backup).Path

Write-Host "== Restauration notes-db =="
docker cp "$full\notes-db.sql" notesharing-notes-db:/tmp/notes-db.sql
docker exec notesharing-notes-db psql -U notes_user -d notesdb -f /tmp/notes-db.sql

Write-Host "== Restauration keycloak-db =="
docker cp "$full\keycloak-db.sql" notesharing-keycloak-db:/tmp/keycloak-db.sql
docker exec notesharing-keycloak-db psql -U keycloak -d keycloak -f /tmp/keycloak-db.sql

Write-Host "== Restauration MinIO (bucket notes-files) =="
$minioDir = Join-Path $full "minio"
$minioUser = (docker exec notesharing-files-storage printenv MINIO_ROOT_USER).Trim()
$minioPass = (docker exec notesharing-files-storage printenv MINIO_ROOT_PASSWORD).Trim()
$mcEnv = "MC_HOST_dst=http://${minioUser}:${minioPass}@files-storage:9000"
docker run --rm --network $network -e $mcEnv minio/mc mb --ignore-existing dst/notes-files | Out-Null
docker run --rm --network $network -e $mcEnv -v "${minioDir}:/backup" minio/mc mirror --overwrite --quiet /backup dst/notes-files

Write-Host ""
Write-Host "Restauration terminee."
Write-Host "IMPORTANT : redemarre Keycloak pour qu'il recharge son etat  ->  docker compose restart keycloak"
