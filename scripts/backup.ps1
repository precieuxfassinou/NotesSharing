# Sauvegarde PostgreSQL (notes + keycloak) et MinIO (fiches de cours).
# Usage : depuis la racine du projet, .\scripts\backup.ps1
$ErrorActionPreference = "Stop"

$network = "notessharing_default"
$stamp   = Get-Date -Format "yyyyMMdd-HHmmss"
$dir     = Join-Path (Get-Location) "backups\$stamp"
New-Item -ItemType Directory -Force -Path $dir | Out-Null

Write-Host "== Sauvegarde notes-db =="
docker exec notesharing-notes-db pg_dump -U notes_user --clean --if-exists -f /tmp/notes-db.sql notesdb
docker cp notesharing-notes-db:/tmp/notes-db.sql "$dir\notes-db.sql"

Write-Host "== Sauvegarde keycloak-db =="
docker exec notesharing-keycloak-db pg_dump -U keycloak --clean --if-exists -f /tmp/keycloak-db.sql keycloak
docker cp notesharing-keycloak-db:/tmp/keycloak-db.sql "$dir\keycloak-db.sql"

Write-Host "== Sauvegarde MinIO (bucket notes-files) =="
$minioDir = Join-Path $dir "minio"
New-Item -ItemType Directory -Force -Path $minioDir | Out-Null
$minioUser = (docker exec notesharing-files-storage printenv MINIO_ROOT_USER).Trim()
$minioPass = (docker exec notesharing-files-storage printenv MINIO_ROOT_PASSWORD).Trim()
$mcEnv = "MC_HOST_src=http://${minioUser}:${minioPass}@files-storage:9000"
docker run --rm --network $network -e $mcEnv minio/mc mb --ignore-existing src/notes-files | Out-Null
docker run --rm --network $network -e $mcEnv -v "${minioDir}:/backup" minio/mc mirror --overwrite --quiet src/notes-files /backup

Write-Host ""
Write-Host "Sauvegarde terminee : $dir"
