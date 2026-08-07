# Cahier — plateforme de partage de notes de cours

Une application web où des étudiants déposent leurs notes de cours (avec la fiche PDF associée) et les retrouvent, classées par matière. Le projet est surtout une démonstration d'**architecture** : une application découpée en petits services indépendants, sécurisée, observable, sauvegardable, et qui démarre **d'une seule commande**.

---

## En deux mots (pour tout le monde)

Imaginez l'application comme un petit immeuble de bureaux plutôt qu'une seule grande pièce :

- un **accueil** unique par lequel tout passe (l'*API Gateway*) ;
- trois **bureaux spécialisés** qui ne font chacun qu'une chose : gérer les **comptes**, gérer les **notes**, gérer les **fichiers** ;
- un **vigile** qui vérifie l'identité de chacun (Keycloak) ;
- des **archives** (bases de données), un **entrepôt** (stockage des fichiers), un **tableau de bord** de surveillance (les logs), et un **service de statistiques**.

Chaque « bureau » vit dans sa propre boîte isolée (un *conteneur* Docker). L'intérêt : on peut les développer, les redémarrer et les remplacer séparément, sans casser le reste.

---

## Ce que fait l'application

- **Créer un compte / se connecter** (identité gérée par un vrai fournisseur d'identité).
- **Déposer une note** : titre, matière, description, et une **fiche de cours** optionnelle (PDF ou image).
- **Consulter les notes** déposées, avec la date et le lien de téléchargement de la fiche.
- **Parcourir par matière** : voir la liste des matières, cliquer sur l'une, lire toutes ses notes.
- En coulisses : **statistiques** automatiques (nombre de notes par matière, par auteur…) calculées en continu.

---

## Comment c'est construit

```
                         Navigateur
                             │
                     ┌───────▼────────┐
                     │   Frontend     │  Blazor (interface web)
                     │   (webapp)     │
                     └───────┬────────┘
                             │  tout passe par un point d'entrée unique
                     ┌───────▼────────┐
                     │  API Gateway   │  Kong (aiguilleur de requêtes)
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

   Transverse :  Serilog → Elasticsearch → Kibana   (surveillance / logs)
                 Warehouse Worker → PostgreSQL DW     (statistiques)
```

**Pourquoi ce découpage ?** Chaque microservice suit l'**architecture Onion** (4 couches : Domain, Application, Infrastructure, Api) : le cœur métier ne dépend de rien, la technique (base de données, stockage…) est branchée « autour ». Cela rend le code testable et remplaçable. L'*API Gateway* offre une porte unique au frontend, qui n'a pas à connaître l'adresse de chaque service.

---

## Prérequis

Une seule chose à installer : **[Docker Desktop](https://www.docker.com/products/docker-desktop/)** (Windows, macOS ou Linux).
Pas besoin d'installer .NET, PostgreSQL, Keycloak, etc. — tout est fourni dans les conteneurs.

---

## Démarrer en une commande

Depuis la racine du projet :

```bash
docker compose up -d --build
```

La **première fois**, Docker télécharge les images et compile les applications : comptez plusieurs minutes. Les fois suivantes, c'est quasi instantané.

Pour vérifier que tout tourne :

```bash
docker compose ps
```

Au premier démarrage sur une machine neuve, tout se met en place automatiquement : les bases créent leur schéma, Keycloak **réimporte** le realm de sécurité (comptes inclus), et le stockage se prépare. Aucune configuration manuelle.

---

## Les points d'accès

| Service | Adresse | Identifiants |
|---|---|---|
| **Application** (frontend) | http://localhost:8090 | `etudiant1` / `etudiant1` |
| API Gateway (Kong) | http://localhost:8000 | — |
| Kong Manager (interface de la gateway, lecture seule) | http://localhost:8002 | — |
| Console d'administration Keycloak | http://localhost:8080 | `admin` / `admin` |
| Kibana (visualisation des logs) | http://localhost:5601 | — |
| Console MinIO (fichiers stockés) | http://localhost:9101 | `minioadmin` / `minioadmin` |

**Pour utiliser l'application** : ouvrez http://localhost:8090, connectez-vous avec `etudiant1` / `etudiant1`, créez une note (avec ou sans fiche), puis explorez l'onglet « Matières ».

---

## La stack technique

| Brique | Rôle | Techno |
|---|---|---|
| Frontend | Interface web | Blazor (ASP.NET Core, .NET 10) |
| API Gateway | Point d'entrée unique, routage | Kong (mode DB-less) |
| Microservice Auth | Inscription / connexion | ASP.NET Core + Keycloak |
| Microservice Notes | CRUD des notes | ASP.NET Core + PostgreSQL + cache Redis |
| Microservice Files | Dépôt / téléchargement des fiches | ASP.NET Core + MinIO (stockage objet S3) |
| Identité | Comptes, jetons JWT | Keycloak |
| Observabilité | Logs centralisés | Serilog → Elasticsearch → Kibana |
| Datawarehouse | Agrégats / statistiques | PostgreSQL + worker ETL .NET |
| Conteneurisation | Orchestration de tout | Docker Compose |

---

## Structure du projet

```
NotesSharing/
├── docker-compose.yml         Orchestration de tous les services
├── keycloak-import/           Realm Keycloak exporté (réimporté au démarrage)
├── kong/kong.yml              Configuration de la gateway Kong (DB-less)
├── docs/
│   └── RTO-RPO.md             Plan de reprise + stratégie de sauvegarde
├── scripts/
│   ├── backup.ps1 / .sh       Sauvegarde bases + fichiers
│   └── restore.ps1 / .sh      Restauration
└── src/
    ├── Frontend/WebApp/               Interface Blazor
    ├── Gateway/ApiGateway/            Gateway YARP initiale (remplacée par Kong)
    ├── Services/
    │   ├── Auth/   (Domain/Application/Infrastructure/Api)
    │   ├── Notes/  (Domain/Application/Infrastructure/Api)
    │   └── Files/  (Domain/Application/Infrastructure/Api)
    └── Warehouse/Warehouse.Worker/    Worker ETL du datawarehouse
```

---

## Sauvegarde et restauration

La stratégie complète (objectifs RTO/RPO, quoi est sauvegardé et pourquoi) est décrite dans **[`docs/RTO-RPO.md`](docs/RTO-RPO.md)**.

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

Un second PostgreSQL (`warehouse-db`) séparé de la base opérationnelle, rempli en continu par un **worker ETL** qui recalcule les agrégats toutes les 30 secondes. Pour consulter les statistiques :

```bash
docker exec notesharing-warehouse-db psql -U warehouse_user -d warehouse -c "SELECT * FROM notes_par_matiere ORDER BY nombre DESC;"
docker exec notesharing-warehouse-db psql -U warehouse_user -d warehouse -c "SELECT * FROM stats_globales;"
```

---

## Arrêter / réinitialiser

```bash
docker compose stop                  # arrêter sans rien perdre
docker compose down                  # arrêter et supprimer les conteneurs (données conservées)
docker compose down -v               # tout supprimer, y compris les données (remise à zéro)
```

Après un `down -v`, un simple `docker compose up -d --build` reconstruit tout à partir de zéro — c'est la preuve que le projet est autonome et reproductible.

---

## Notes pour les développeurs

- **Migrations de base** : Notes.Api applique automatiquement ses migrations EF Core au démarrage ; une base vierge obtient son schéma seule.
- **Sécurité Keycloak** : le realm `notesharing` (client + utilisateur de test) est exporté dans `keycloak-import/` et réimporté via `--import-realm` s'il n'existe pas encore.
- **Reconstruire un seul service** : `docker compose up -d --build <service>` (ex. `notes-api`, `webapp`, `warehouse-worker`).
- **Voir les logs d'un service** : `docker compose logs -f <service>`.
- **Configuration** : en local, les services visent `localhost` ; dans Docker, les adresses sont surchargées par variables d'environnement dans `docker-compose.yml` (les services se joignent par leurs noms de conteneurs).

> Les identifiants de ce dépôt (mots de passe, secret client) sont volontairement simples et versionnés pour faciliter la reprise. Dans un contexte réel, ils seraient sortis en secrets d'environnement.
