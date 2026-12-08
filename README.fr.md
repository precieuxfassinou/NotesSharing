# Cahier : plateforme de partage de notes de cours

*[English version](README.md)*

Une application web où des étudiants déposent leurs notes de cours (avec la fiche PDF associée) et les retrouvent, classées par matière. Le projet est surtout un exercice d'**architecture** : une application découpée en petits services indépendants, sécurisée, observable, sauvegardable, et qui démarre **d'une seule commande**.

Projet académique réalisé en première année de Master génie logiciel à l'ISI Dakar (2025-2026).

---

## En deux mots

Imaginez l'application comme un petit immeuble de bureaux plutôt qu'une seule grande pièce :

- un **accueil** unique par lequel tout passe (l'*API Gateway*) ;
- trois **bureaux spécialisés** qui ne font chacun qu'une chose : gérer les **comptes**, gérer les **notes**, gérer les **fichiers** ;
- un **vigile** qui vérifie l'identité de chacun (Keycloak) ;
- des **archives** (bases de données), un **entrepôt** (stockage des fichiers), un **tableau de bord** de surveillance (les logs) et un **service de statistiques**.

Chaque bureau vit dans sa propre boîte isolée (un *conteneur* Docker). On peut les développer, les redémarrer et les remplacer séparément, sans casser le reste.

---

## Ce que fait l'application

- **Créer un compte et se connecter** (identité gérée par un vrai fournisseur d'identité).
- **Déposer une note** : titre, matière, description, et une **fiche de cours** optionnelle (PDF ou image).
- **Consulter les notes** déposées, avec la date et le lien de téléchargement de la fiche.
- **Parcourir par matière** : voir la liste des matières, cliquer sur l'une, lire toutes ses notes.
- En coulisses : des **statistiques** (nombre de notes par matière, par auteur, etc.) recalculées en continu.

---

## Comment c'est construit

```
                         Navigateur
                             │
                     ┌───────▼────────┐
                     │   Frontend     │  Blazor (interface web)
                     │   (webapp)     │
                     └───────┬────────┘
                             │  point d'entrée unique
                     ┌───────▼────────┐
                     │  API Gateway   │  Kong (aiguillage des requêtes)
                     └──┬────┬─────┬──┘
             /auth/*    │    │/notes/* │/files/*
              ┌─────────▼┐ ┌─▼───────┐ ┌▼─────────┐
              │ Auth API │ │Notes API│ │Files API │   3 microservices (Onion)
              └────┬─────┘ └────┬────┘ └────┬─────┘
                   │            │           │
             ┌─────▼───┐  ┌─────▼────┐ ┌────▼─────┐
             │Keycloak │  │PostgreSQL│ │  MinIO   │
             │(+ base) │  │ + Redis  │ │(fichiers)│
             └─────────┘  └──────────┘ └──────────┘

   Transverse :  Serilog > Elasticsearch > Kibana   (surveillance / logs)
                 Warehouse Worker > PostgreSQL DW    (statistiques)
```

**Pourquoi ce découpage ?** Chaque microservice suit l'**architecture Onion** (4 couches : Domain, Application, Infrastructure, Api) : le cœur métier ne dépend de rien, la technique (base de données, stockage) est branchée autour. Le code reste ainsi testable et remplaçable. L'*API Gateway* offre une porte unique au frontend, qui n'a pas à connaître l'adresse de chaque service.

---

## Prérequis

Une seule chose à installer : **[Docker Desktop](https://www.docker.com/products/docker-desktop/)** (Windows, macOS ou Linux).
Pas besoin d'installer .NET, PostgreSQL ou Keycloak : tout tourne dans des conteneurs.

---

## Démarrer

Depuis la racine du projet, créez une fois votre fichier d'environnement local :

```bash
cp .env.example .env          # Linux / macOS
copy .env.example .env        # Windows
```

`.env.example` ne contient que des valeurs de développement. `.env` est ignoré par Git.

Puis lancez tout :

```bash
docker compose up -d --build
```

La **première fois**, Docker télécharge les images et compile les applications : comptez plusieurs minutes. Ensuite, le démarrage est quasi instantané.

Pour vérifier que tout tourne :

```bash
docker compose ps
```

Au premier démarrage sur une machine neuve, tout se met en place automatiquement : les bases créent leur schéma, Keycloak **importe** le realm de sécurité (comptes de test inclus) et génère ses clés de signature, et le stockage se prépare. Aucune configuration manuelle.

---

## Les points d'accès

| Service | Adresse | Identifiants |
|---|---|---|
| **Application** (frontend) | http://localhost:8090 | compte de test `etudiant1` / `etudiant1` |
| API Gateway (Kong) | http://localhost:8000 | aucun |
| Kong Manager (interface de la gateway, lecture seule) | http://localhost:8002 | aucun |
| Console d'administration Keycloak | http://localhost:8080 | `admin` / valeur de `KEYCLOAK_ADMIN_PASSWORD` dans `.env` |
| Kibana (logs) | http://localhost:5601 | aucun |
| Console MinIO (fichiers stockés) | http://localhost:9101 | valeurs de `MINIO_ROOT_USER` / `MINIO_ROOT_PASSWORD` dans `.env` |

**Pour utiliser l'application** : ouvrez http://localhost:8090, connectez-vous avec `etudiant1` / `etudiant1`, créez une note (avec ou sans fiche), puis explorez l'onglet « Matières ».

---

## La stack technique

| Brique | Rôle | Techno |
|---|---|---|
| Frontend | Interface web | Blazor (ASP.NET Core, .NET 10) |
| API Gateway | Point d'entrée unique, routage | Kong (mode DB-less) |
| Microservice Auth | Inscription et connexion | ASP.NET Core + Keycloak |
| Microservice Notes | CRUD des notes | ASP.NET Core + PostgreSQL + cache Redis |
| Microservice Files | Dépôt et téléchargement des fiches | ASP.NET Core + MinIO (stockage objet S3) |
| Identité | Comptes, jetons JWT | Keycloak |
| Observabilité | Logs centralisés | Serilog, Elasticsearch, Kibana |
| Datawarehouse | Agrégats et statistiques | PostgreSQL + worker ETL .NET |
| Conteneurisation | Orchestration | Docker Compose |

---

## Structure du projet

```
NotesSharing/
├── docker-compose.yml         Orchestration de tous les services
├── .env.example               Identifiants de développement (à copier en .env)
├── keycloak-import/           Realm Keycloak exporté (importé au démarrage)
├── kong/kong.yml              Configuration de la gateway Kong (DB-less)
├── docs/
│   └── RTO-RPO.md             Plan de reprise et stratégie de sauvegarde
├── scripts/
│   ├── backup.ps1 / .sh       Sauvegarde des bases et des fichiers
│   └── restore.ps1 / .sh      Restauration
└── src/
    ├── Frontend/WebApp/               Interface Blazor
    ├── Gateway/ApiGateway/            Première gateway YARP (remplacée par Kong)
    ├── Services/
    │   ├── Auth/   (Domain/Application/Infrastructure/Api)
    │   ├── Notes/  (Domain/Application/Infrastructure/Api)
    │   └── Files/  (Domain/Application/Infrastructure/Api)
    └── Warehouse/Warehouse.Worker/    Worker ETL du datawarehouse
```

---

## Sauvegarde et restauration

La stratégie complète (objectifs RTO/RPO, ce qui est sauvegardé et pourquoi) est décrite dans **[`docs/RTO-RPO.md`](docs/RTO-RPO.md)**.

Sauvegarder les bases PostgreSQL et les fiches MinIO dans un dossier horodaté :

```powershell
.\scripts\backup.ps1        # Windows
./scripts/backup.sh         # Linux / macOS
```

Restaurer depuis une sauvegarde :

```powershell
.\scripts\restore.ps1 -Backup .\backups\AAAAMMJJ-HHMMSS     # Windows
./scripts/restore.sh ./backups/AAAAMMJJ-HHMMSS              # Linux / macOS

docker compose restart keycloak      # obligatoire après restauration de la base Keycloak
```

---

## Le datawarehouse

Un second PostgreSQL (`warehouse-db`), séparé de la base opérationnelle, rempli en continu par un **worker ETL** qui recalcule les agrégats toutes les 30 secondes. Pour consulter les statistiques :

```bash
docker exec notesharing-warehouse-db psql -U warehouse_user -d warehouse -c "SELECT * FROM notes_par_matiere ORDER BY nombre DESC;"
docker exec notesharing-warehouse-db psql -U warehouse_user -d warehouse -c "SELECT * FROM stats_globales;"
```

---

## Arrêter et réinitialiser

```bash
docker compose stop                  # arrêter sans rien perdre
docker compose down                  # arrêter et supprimer les conteneurs (données conservées)
docker compose down -v               # tout supprimer, y compris les données (remise à zéro)
```

Après un `down -v`, un simple `docker compose up -d --build` reconstruit tout à partir de zéro : le projet est autonome et reproductible.

---

## Notes pour les développeurs

- **Migrations de base** : Notes.Api applique ses migrations EF Core au démarrage, une base vierge obtient donc son schéma seule.
- **Keycloak** : le realm `notesharing` (client et utilisateurs de test) est exporté dans `keycloak-import/` et importé via `--import-realm` s'il n'existe pas encore. Les clés de signature ne sont pas versionnées : Keycloak les génère au premier import.
- **Reconstruire un seul service** : `docker compose up -d --build <service>` (par exemple `notes-api`, `webapp`, `warehouse-worker`).
- **Voir les logs d'un service** : `docker compose logs -f <service>`.
- **Configuration** : en local, les services visent `localhost` ; dans Docker, adresses et identifiants sont surchargés par variables d'environnement dans `docker-compose.yml` (les services se joignent par leurs noms de conteneurs).

> Les identifiants sont dans `.env`, qui n'est pas versionné. Les valeurs de `.env.example` et le secret client du fichier de realm sont des valeurs de développement. Changez-les avant d'exposer la stack en dehors de votre machine.
