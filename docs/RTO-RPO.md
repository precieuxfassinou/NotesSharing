# Plan de reprise d'activité — RTO / RPO

Plateforme de partage de notes de cours (microservices ASP.NET Core + Docker). Ce document définit les objectifs de reprise, la stratégie de sauvegarde, et les procédures de restauration.

## Définitions

**RPO — *Recovery Point Objective*** : la quantité maximale de données que l'on accepte de perdre, exprimée en temps. Un RPO de 24 h signifie qu'après un incident, on peut perdre jusqu'à une journée de données (celles créées depuis la dernière sauvegarde).

**RTO — *Recovery Time Objective*** : la durée maximale d'indisponibilité acceptable, c'est-à-dire le temps pour remettre le service en marche après un incident.

## Les magasins de données

Le système comporte plusieurs stockages, de criticité inégale. Seuls ceux qui contiennent une donnée *non reconstructible* sont sauvegardés.

| Magasin | Contenu | Critique ? | Sauvegardé |
|---|---|---|---|
| `notes-db` (PostgreSQL) | Notes de cours (titre, matière, description, auteur, référence de fiche) | Oui | **Oui** |
| `keycloak-db` (PostgreSQL) | Identités : realm, client, utilisateurs, mots de passe | Oui | **Oui** |
| `files-storage` (MinIO) | Fiches de cours (PDF, images) | Oui | **Oui** |
| `notes-cache` (Redis) | Cache de la liste des notes | Non | Non — reconstruit automatiquement depuis `notes-db` |
| `notes-logs-es` (Elasticsearch) | Logs applicatifs (observabilité) | Non | Non — perte tolérée, ne bloque pas le service |

Ce qui n'est **pas** sauvegardé l'est par choix : le cache Redis se régénère au premier appel après un redémarrage, et les logs ELK servent l'observabilité, pas le fonctionnement. Les **images applicatives** ne sont pas non plus sauvegardées : elles se reconstruisent depuis le code source via `docker compose build`.

## Objectifs retenus

| Objectif | Valeur | Justification |
|---|---|---|
| **RPO** | 24 h | Sauvegarde quotidienne. La plateforme est un outil académique non transactionnel ; la perte d'au plus une journée de dépôts est acceptable. |
| **RTO** | ≈ 1 h | Le service se réinstalle d'une seule commande (`docker compose up`) et se restaure par script. Le délai couvre la mise à disposition d'une machine, la restauration des sauvegardes et le redémarrage. |

La combinaison choisie privilégie la **simplicité opérationnelle** : une sauvegarde logique par jour, restaurable en quelques minutes, sans infrastructure de réplication.

## Stratégie de sauvegarde

- **Fréquence** : quotidienne (planifiable via le Planificateur de tâches Windows ou une tâche `cron`).
- **Méthode** :
  - PostgreSQL → sauvegarde *logique* avec `pg_dump` (`--clean --if-exists` : le script de restauration peut réécrire une base existante).
  - MinIO → miroir du bucket `notes-files` avec le client `mc` (on récupère les fiches en tant que fichiers réels).
- **Emplacement** : chaque exécution crée un dossier horodaté `backups/AAAAMMJJ-HHMMSS/` contenant `notes-db.sql`, `keycloak-db.sql` et `minio/`.
- **Rétention conseillée** : conserver 7 sauvegardes quotidiennes glissantes (à adapter selon l'espace disque).

Les scripts se trouvent dans `scripts/` : `backup.ps1` / `restore.ps1` (Windows PowerShell) et `backup.sh` / `restore.sh` (Linux/macOS).

## Procédure de sauvegarde

Les conteneurs doivent tourner (`docker compose up -d`). Depuis la racine du projet :

```powershell
# Windows
.\scripts\backup.ps1
```
```bash
# Linux/macOS
./scripts/backup.sh
```

Un dossier `backups/<horodatage>/` est créé. Copiez-le sur un support distinct (autre disque, stockage externe) pour se prémunir d'une panne matérielle.

## Procédure de restauration

En cas d'incident, sur une machine où le stack est démarré :

```powershell
# Windows — remplacer par le dossier de sauvegarde voulu
.\scripts\restore.ps1 -Backup .\backups\20260807-214000
```
```bash
# Linux/macOS
./scripts/restore.sh ./backups/20260807-214000
```

Le script réinjecte les deux bases PostgreSQL et remet les fiches dans MinIO. **Après restauration de `keycloak-db`, redémarrer Keycloak** pour qu'il recharge son état :

```
docker compose restart keycloak
```

## Scénarios de reprise

**Perte d'un conteneur applicatif** (Notes/Auth/Files/Gateway/Frontend) : aucune donnée en jeu, `docker compose up -d` le recrée. RTO de quelques secondes.

**Corruption d'une base** (`notes-db` ou `keycloak-db`) : restaurer la dernière sauvegarde via `restore.ps1`. RPO = âge de la sauvegarde (≤ 24 h), RTO de quelques minutes.

**Perte totale de la machine** : sur un nouvel hôte, cloner le dépôt, lancer `docker compose up -d --build` (le schéma des bases et le realm Keycloak se recréent automatiquement), puis restaurer la dernière sauvegarde pour retrouver les données. RTO ≈ 1 h.

## Limites connues

- Les sauvegardes `pg_dump` prises à chaud sont cohérentes au niveau transactionnel, mais un très fort trafic concurrent pourrait bénéficier d'une sauvegarde à froid (service arrêté).
- Le RPO de 24 h implique la perte des dépôts de la journée en cours en cas d'incident avant la sauvegarde suivante ; réduire la fréquence de sauvegarde abaisse le RPO au prix d'un coût de stockage accru.
