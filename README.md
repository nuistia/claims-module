# ClaimsModule: FNOL Intake & Reserve Management

A vertical slice of an insurance Claims Management system, built as a technical assessment. It covers First Notice of Loss (FNOL) intake, the claim lifecycle, reserve management with authority-based approval, simulated general-ledger (GL) posting with Hangfire, document storage on Azure Blob, and an immutable audit log.

**Stack:** .NET 9 · ASP.NET Core Web API · MediatR · EF Core 9 · FluentValidation · AutoMapper · Hangfire · SQL Server · Azure Blob Storage · Angular · Angular Material · Azure.

> **Status:** work in progress. Parts marked _TBD_ are filled in as the features are built. Design details are in [ARCHITECTURE.md](ARCHITECTURE.md).

| | Link |
| --- | --- |
| Frontend (Azure) | _TBD_ |
| API + Swagger (Azure) | _TBD_ |
| Architecture | [ARCHITECTURE.md](ARCHITECTURE.md) |
| AI workflow report | _TBD (AI-WORKFLOW.md)_ |

---

## 1. Prerequisites

| Tool | Version | Used for |
| --- | --- | --- |
| [.NET SDK](https://dotnet.microsoft.com/download/dotnet/9.0) | 9.0.100 or later 9.0.x (pinned in `global.json`) | Backend |
| EF Core CLI | 9.0.9, pinned as a local tool (`dotnet tool restore`) | Database migrations |
| [Node.js](https://nodejs.org) | 22 LTS | Frontend build |
| Angular CLI | _TBD_ | Frontend dev server |
| [Docker Desktop](https://www.docker.com/products/docker-desktop/) | latest | Local SQL Server 2022 (`docker-compose.yml`) |
| [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) | latest | Deployment only |
| IDE | — | Visual Studio 2022 (17.12+) or JetBrains Rider 2024.3+; VS Code for the Angular app |

## 2. Local development setup

1. Clone the repository and open `ClaimsModule.sln` (in the repository root).
2. Copy `.env.example` to `.env` and set a strong `MSSQL_SA_PASSWORD` (at least 8 characters with upper case, lower case, digits and symbols; avoid `;`, `'`, `"` and `=`). `.env` is git-ignored.
3. Start SQL Server 2022 in Docker: `docker compose up -d`. Wait until `docker ps` shows `claims-sqlserver` as `healthy`.
4. Store the connection string in the API's user secrets, with the same password as in `.env`:

   ```bash
   dotnet user-secrets set "ConnectionStrings:ClaimsDb" "Server=localhost,1433;Database=ClaimsModule;User Id=sa;Password=<your password>;TrustServerCertificate=True;Encrypt=True" --project src/ClaimsModule.API
   ```

5. Apply migrations and seed data (see [Database migrations](#4-database-migrations-and-seed-data)).
6. _TBD:_ run the API: `dotnet run --project src/ClaimsModule.API`. Swagger opens at `/swagger`.
7. _TBD:_ run the frontend: `cd web/claims-ui && npm install && ng serve`.
8. _TBD:_ sign in with one of the test users (see [Application walkthrough](#6-application-walkthrough)).

### Build and run the tests

The domain and persistence layers and their tests already work, with no database needed:

```bash
dotnet build ClaimsModule.sln
dotnet test tests/ClaimsModule.Domain.Tests
dotnet test tests/ClaimsModule.Persistence.Tests
```

Tests live in `tests/`. `ClaimsModule.Domain.Tests` covers the domain rules and value objects; `ClaimsModule.Persistence.Tests` checks the EF Core model (table and column conventions, seed data, migrations up to date); `ClaimsModule.Application.Tests` and `ClaimsModule.IntegrationTests` are placeholders that get their tests with the application and API layers. Until then, run the two test projects above rather than `dotnet test ClaimsModule.sln`, which fails on the empty placeholders.

GitHub Actions runs the same build (with warnings treated as errors) and both test projects on every pull request and every push to `dev` and `main` (`.github/workflows/ci.yml`).

## 3. Configuration (appsettings / environment variables)

Keys, with example values. `ConnectionStrings:ClaimsDb` is already used (by the migrations); the others are _TBD_ and arrive with the API.

| Key | Example | Purpose |
| --- | --- | --- |
| `ConnectionStrings:ClaimsDb` | `Server=localhost,1433;Database=ClaimsModule;User Id=sa;Password=<local-only>;TrustServerCertificate=True;Encrypt=True` | Application and Hangfire database |
| `Storage:Provider` | `LocalFileSystem` or `AzureBlob` | Document storage provider |
| `Storage:AzureBlob:ServiceUri` | `https://<account>.blob.core.windows.net` | Blob endpoint (managed identity in Azure) |
| `Storage:LocalFileSystem:RootPath` | `uploads` | Local fallback folder |
| `Jwt:Issuer` / `Jwt:Audience` / `Jwt:SigningKey` | `claims-module` / `claims-ui` / `<secret>` | Mock token issuing and validation |
| `ReserveAuthority:SupervisorThreshold` | `10000` | Auto-approval limit |
| `ReserveAuthority:ManagerThreshold` | `100000` | Supervisor approval limit |

Secrets are never committed. Locally they go in [user secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets) (`dotnet user-secrets`); in Azure they go in Key Vault.

## 4. Database migrations and seed data

```bash
dotnet tool restore
dotnet ef database update --project src/ClaimsModule.Persistence --startup-project src/ClaimsModule.API
```

Run `dotnet ef` from the repository root and always pass both `--project src/ClaimsModule.Persistence` (`-p`, where the DbContext and migrations live) and `--startup-project src/ClaimsModule.API` (`-s`); without them it fails with "No project was found" or "No DbContext was found". In Rider's EF Core window, set Migrations project = `ClaimsModule.Persistence` and Startup project = `ClaimsModule.API`.

`dotnet ef` reads `ConnectionStrings:ClaimsDb` from the API's user secrets (step 4 above) or from the `ConnectionStrings__ClaimsDb` environment variable, which wins when both are set (CI and Azure use the variable). If neither is set, the command stops with a message saying how to set it.

Migrations create the full schema and seed the reference data through EF Core `HasData`: the 10 cause of loss codes, the 5 simulated policies, the 12 status transitions and 3 test users (handler, supervisor, manager), all in one seeded organisation. They also add CHECK constraints, a trigger that keeps the audit log append-only, and turn on `READ_COMMITTED_SNAPSHOT`. No manual database setup is needed beyond this command.

## 5. Azure deployment

_TBD. Planned resources:_

| Resource | Purpose |
| --- | --- |
| App Service (Linux, B1+) | API and Hangfire server ("Always On" required for recurring jobs) |
| Static Web App | Angular frontend |
| Azure SQL Database | Application and Hangfire data |
| Storage account | `claim-documents` container |
| Key Vault | Connection strings and signing key |

Deployment runs through a manually triggered GitHub Actions workflow: build backend → run EF migrations → build frontend → deploy both.

## 6. Application walkthrough

_TBD._ Planned features:

- **Claims dashboard:** a paginated, filterable list with colour-coded status badges.
- **FNOL intake:** a 3-step form (policy and loss details, parties and risk objects, initial reserve and review) with a live authority threshold indicator.
- **Claim detail:** Overview, Parties, Reserves (approve, reject, retract), Documents (upload, SAS download), and Audit Log tabs; status transitions with confirmation.
- **Background jobs:** GL posting simulation (idempotent) and SLA monitoring every 15 minutes.

Test users: the database already seeds one user per role (`handler`, `supervisor`, `manager`); signing in with them is _TBD_.
