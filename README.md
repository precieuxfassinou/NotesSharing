# Cahier: a course notes sharing platform

*[Version française](README.fr.md)*

A web application where students upload their course notes (with an optional PDF handout) and find them again, sorted by subject. The project is mainly an **architecture** exercise: an application split into small independent services, secured, observable, backed up, and started with **a single command**.

Built as an academic project during the first year of my Master's in Software Engineering at ISI Dakar (2025-2026).

---

## In short

Think of the application as a small office building rather than one large room:

- a single **front desk** that every request goes through (the *API Gateway*);
- three **specialised offices**, each doing one thing only: managing **accounts**, managing **notes**, managing **files**;
- a **security guard** who checks everyone's identity (Keycloak);
- **archives** (databases), a **warehouse** (file storage), a **monitoring dashboard** (logs) and a **statistics service**.

Each office lives in its own isolated box (a Docker *container*). They can be developed, restarted and replaced separately without breaking the rest.

---

## What the application does

- **Sign up and log in** (identity handled by a real identity provider).
- **Upload a note**: title, subject, description, and an optional **course handout** (PDF or image).
- **Browse uploaded notes**, with their date and a download link for the handout.
- **Browse by subject**: list the subjects, open one, read all its notes.
- Behind the scenes: **statistics** (notes per subject, per author, and so on) recomputed continuously.

---

## How it is built

```
                         Browser
                             │
                     ┌───────▼────────┐
                     │   Frontend     │  Blazor (web UI)
                     │   (webapp)     │
                     └───────┬────────┘
                             │  single entry point
                     ┌───────▼────────┐
                     │  API Gateway   │  Kong (request routing)
                     └──┬────┬─────┬──┘
             /auth/*    │    │/notes/* │/files/*
              ┌─────────▼┐ ┌─▼───────┐ ┌▼─────────┐
              │ Auth API │ │Notes API│ │Files API │   3 microservices (Onion)
              └────┬─────┘ └────┬────┘ └────┬─────┘
                   │            │           │
             ┌─────▼───┐  ┌─────▼────┐ ┌────▼─────┐
             │Keycloak │  │PostgreSQL│ │  MinIO   │
             │(+ db)   │  │ + Redis  │ │ (files)  │
             └─────────┘  └──────────┘ └──────────┘

   Cross-cutting:  Serilog > Elasticsearch > Kibana   (monitoring / logs)
                   Warehouse Worker > PostgreSQL DW    (statistics)
```

**Why this split?** Each microservice follows the **Onion architecture** (4 layers: Domain, Application, Infrastructure, Api): the business core depends on nothing, and the technical parts (database, storage) are plugged in around it. This keeps the code testable and replaceable. The *API Gateway* gives the frontend a single door, so it does not need to know the address of each service.

---

## Requirements

Only one thing to install: **[Docker Desktop](https://www.docker.com/products/docker-desktop/)** (Windows, macOS or Linux).
No need to install .NET, PostgreSQL or Keycloak: everything runs in containers.

---

## Getting started

From the project root, create your local environment file once:

```bash
cp .env.example .env          # Linux / macOS
copy .env.example .env        # Windows
```

`.env.example` contains development values only. `.env` is ignored by Git.

Then start everything:

```bash
docker compose up -d --build
```

The **first time**, Docker downloads the images and builds the applications, which takes several minutes. After that, startup is almost instant.

To check that everything is running:

```bash
docker compose ps
```

On a fresh machine, everything sets itself up on first start: the databases create their schema, Keycloak **imports** the security realm (test accounts included) and generates its signing keys, and the storage is prepared. No manual configuration is needed.

---

## Access points

| Service | Address | Credentials |
|---|---|---|
| **Application** (frontend) | http://localhost:8090 | test account `etudiant1` / `etudiant1` |
| API Gateway (Kong) | http://localhost:8000 | none |
| Kong Manager (gateway UI, read only) | http://localhost:8002 | none |
| Keycloak admin console | http://localhost:8080 | `admin` / value of `KEYCLOAK_ADMIN_PASSWORD` in `.env` |
| Kibana (logs) | http://localhost:5601 | none |
| MinIO console (stored files) | http://localhost:9101 | values of `MINIO_ROOT_USER` / `MINIO_ROOT_PASSWORD` in `.env` |

**To use the application**: open http://localhost:8090, log in as `etudiant1` / `etudiant1`, create a note (with or without a handout), then open the "Matières" (subjects) tab.

---

## Tech stack

| Component | Role | Technology |
|---|---|---|
| Frontend | Web UI | Blazor (ASP.NET Core, .NET 10) |
| API Gateway | Single entry point, routing | Kong (DB-less mode) |
| Auth microservice | Sign up / log in | ASP.NET Core + Keycloak |
| Notes microservice | Notes CRUD | ASP.NET Core + PostgreSQL + Redis cache |
| Files microservice | Handout upload / download | ASP.NET Core + MinIO (S3 object storage) |
| Identity | Accounts, JWT tokens | Keycloak |
| Observability | Centralised logs | Serilog, Elasticsearch, Kibana |
| Data warehouse | Aggregates / statistics | PostgreSQL + .NET ETL worker |
| Containers | Orchestration | Docker Compose |

---

## Project structure

```
NotesSharing/
├── docker-compose.yml         Orchestration of all services
├── .env.example               Development credentials (copy to .env)
├── keycloak-import/           Exported Keycloak realm (imported on startup)
├── kong/kong.yml              Kong gateway configuration (DB-less)
├── docs/
│   └── RTO-RPO.md             Recovery plan and backup strategy (in French)
├── scripts/
│   ├── backup.ps1 / .sh       Back up databases and files
│   └── restore.ps1 / .sh      Restore
└── src/
    ├── Frontend/WebApp/               Blazor UI
    ├── Gateway/ApiGateway/            First YARP gateway (replaced by Kong)
    ├── Services/
    │   ├── Auth/   (Domain/Application/Infrastructure/Api)
    │   ├── Notes/  (Domain/Application/Infrastructure/Api)
    │   └── Files/  (Domain/Application/Infrastructure/Api)
    └── Warehouse/Warehouse.Worker/    Data warehouse ETL worker
```

---

## Backup and restore

The full strategy (RTO/RPO targets, what is backed up and why) is described in **[`docs/RTO-RPO.md`](docs/RTO-RPO.md)**.

Back up the PostgreSQL databases and the MinIO handouts into a timestamped folder:

```powershell
.\scripts\backup.ps1        # Windows
./scripts/backup.sh         # Linux / macOS
```

Restore from a backup:

```powershell
.\scripts\restore.ps1 -Backup .\backups\YYYYMMDD-HHMMSS     # Windows
./scripts/restore.sh ./backups/YYYYMMDD-HHMMSS              # Linux / macOS

docker compose restart keycloak      # required after restoring the Keycloak database
```

---

## Data warehouse

A second PostgreSQL (`warehouse-db`), separate from the operational database, filled continuously by an **ETL worker** that recomputes the aggregates every 30 seconds. To query the statistics:

```bash
docker exec notesharing-warehouse-db psql -U warehouse_user -d warehouse -c "SELECT * FROM notes_par_matiere ORDER BY nombre DESC;"
docker exec notesharing-warehouse-db psql -U warehouse_user -d warehouse -c "SELECT * FROM stats_globales;"
```

---

## Stop and reset

```bash
docker compose stop                  # stop without losing anything
docker compose down                  # stop and remove the containers (data kept)
docker compose down -v               # remove everything, data included (full reset)
```

After a `down -v`, a plain `docker compose up -d --build` rebuilds everything from scratch, which shows that the project is self-contained and reproducible.

---

## Developer notes

- **Database migrations**: Notes.Api applies its EF Core migrations on startup, so an empty database gets its schema on its own.
- **Keycloak**: the `notesharing` realm (client and test users) is exported in `keycloak-import/` and imported with `--import-realm` if it does not exist yet. Signing keys are not versioned: Keycloak generates them on first import.
- **Rebuild a single service**: `docker compose up -d --build <service>` (for example `notes-api`, `webapp`, `warehouse-worker`).
- **Follow a service's logs**: `docker compose logs -f <service>`.
- **Configuration**: run locally, the services point to `localhost`; in Docker, addresses and credentials are overridden by environment variables in `docker-compose.yml` (services reach each other by container name).

> Credentials live in `.env`, which is not versioned. The values in `.env.example` and the client secret in the realm file are development values only. Change them before exposing the stack anywhere outside your machine.
