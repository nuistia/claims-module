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
| EF Core CLI | 9.x (`dotnet tool install --global dotnet-ef`) | Database migrations |
| [Node.js](https://nodejs.org) | 22 LTS | Frontend build |
| Angular CLI | _TBD_ | Frontend dev server |
| [Docker Desktop](https://www.docker.com/products/docker-desktop/) | latest | Local SQL Server and Azurite (Azure Storage emulator) |
| [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) | latest | Deployment only |
| IDE | — | Visual Studio 2022 (17.12+) or JetBrains Rider 2024.3+; VS Code for the Angular app |

## 2. Local development setup

_TBD. Planned steps:_

1. Clone the repository and open `ClaimsModule.sln` (in the repository root).
2. Start SQL Server and Azurite: `docker compose up -d`.
3. Apply migrations and seed data (see [Database migrations](#4-database-migrations-and-seed-data)).
4. Run the API: `dotnet run --project src/ClaimsModule.API`. Swagger opens at `/swagger`.
5. Run the frontend: `cd web/claims-ui && npm install && ng serve`.
6. Sign in with one of the test users (see [Application walkthrough](#6-application-walkthrough)).

### Build and run the tests

The domain layer and its unit tests already work:

```bash
dotnet build ClaimsModule.sln
dotnet test tests/ClaimsModule.Domain.Tests
```

Tests live in `tests/`. `ClaimsModule.Domain.Tests` covers the domain rules and value objects; `ClaimsModule.Application.Tests` and `ClaimsModule.IntegrationTests` are placeholders that get their tests with the application and API layers.

## 3. Configuration (appsettings / environment variables)

_TBD. Planned keys, with example values:_

| Key | Example | Purpose |
| --- | --- | --- |
| `ConnectionStrings:ClaimsDb` | `Server=localhost,1433;Database=ClaimsModule;User Id=sa;Password=<local-only>;TrustServerCertificate=True` | Application and Hangfire database |
| `Storage:Provider` | `LocalFileSystem` or `AzureBlob` | Document storage provider |
| `Storage:AzureBlob:ServiceUri` | `https://<account>.blob.core.windows.net` | Blob endpoint (managed identity in Azure) |
| `Storage:LocalFileSystem:RootPath` | `uploads` | Local fallback folder |
| `Jwt:Issuer` / `Jwt:Audience` / `Jwt:SigningKey` | `claims-module` / `claims-ui` / `<secret>` | Mock token issuing and validation |
| `ReserveAuthority:SupervisorThreshold` | `10000` | Auto-approval limit |
| `ReserveAuthority:ManagerThreshold` | `100000` | Supervisor approval limit |

Secrets are never committed. Locally they go in [user secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets) (`dotnet user-secrets`); in Azure they go in Key Vault.

## 4. Database migrations and seed data

_TBD. Planned:_

```bash
dotnet ef database update --project src/ClaimsModule.Persistence --startup-project src/ClaimsModule.API
```

Migrations create the full schema and seed the reference data (cause of loss codes, simulated policies, status transitions, test users) through EF Core `HasData`. No manual database setup is needed beyond this command.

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

Test users (handler, supervisor, manager): _TBD._
