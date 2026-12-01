# ClaimsModule: FNOL Intake & Reserve Management

A vertical slice of an insurance Claims Management system, built as a technical assessment. It covers First Notice of Loss (FNOL) intake, the claim lifecycle, reserve management with authority-based approval, simulated general-ledger (GL) posting with Hangfire, document storage on Azure Blob, and an immutable audit log.

**Stack:** .NET 9 · ASP.NET Core Web API · MediatR · EF Core 9 · FluentValidation · AutoMapper · Hangfire · SQL Server · Azure Blob Storage · Angular · Angular Material · Azure.

> **Status:** work in progress. Parts marked _TBD_ are filled in as the features are built. Design details are in [ARCHITECTURE.md](ARCHITECTURE.md).

| | Link |
| --- | --- |
| Frontend (Azure) | https://green-ground-0056a810f.6.azurestaticapps.net |
| API + Swagger (Azure) | https://app-claimsmodule-api-ihol6m.azurewebsites.net (Swagger at `/swagger`) |
| Architecture | [ARCHITECTURE.md](ARCHITECTURE.md) |
| AI workflow report | _TBD (AI-WORKFLOW.md)_ |

---

## 1. Prerequisites

| Tool | Version | Used for |
| --- | --- | --- |
| [.NET SDK](https://dotnet.microsoft.com/download/dotnet/9.0) | 9.0.100 or later 9.0.x (pinned in `global.json`) | Backend |
| EF Core CLI | 9.0.9, pinned as a local tool (`dotnet tool restore`) | Database migrations |
| [Node.js](https://nodejs.org) | 22.22.3+, 24.15+ or 26+ (the versions Angular 22 supports) | Frontend build |
| Angular CLI | 22.3, installed with the app's packages (`npx ng ...` or the npm scripts) | Frontend dev server, tests, lint |
| [Docker Desktop](https://www.docker.com/products/docker-desktop/) | latest | Local SQL Server 2022 (`docker-compose.yml`) |
| [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) | latest | Deployment only |
| IDE | — | Visual Studio 2022 (17.12+) or JetBrains Rider 2024.3+; WebStorm, Rider or VS Code for the Angular app |

## 2. Local development setup

1. Clone the repository and open `ClaimsModule.sln` (in the repository root).
2. Copy `.env.example` to `.env` and set a strong `MSSQL_SA_PASSWORD` (at least 8 characters with upper case, lower case, digits and symbols; avoid `;`, `'`, `"` and `=`). `.env` is git-ignored.
3. Start SQL Server 2022 in Docker: `docker compose up -d`. Wait until `docker ps` shows `claims-sqlserver` as `healthy`.
4. Store the connection string in the API's user secrets, with the same password as in `.env`:

   ```bash
   dotnet user-secrets set "ConnectionStrings:ClaimsDb" "Server=localhost,1433;Database=ClaimsModule;User Id=sa;Password=<your password>;TrustServerCertificate=True;Encrypt=True" --project src/ClaimsModule.API
   ```

5. Store a JWT signing key (any random string of at least 32 characters) the same way:

   ```bash
   dotnet user-secrets set "Jwt:SigningKey" "<at least 32 random characters>" --project src/ClaimsModule.API
   ```

   Optionally, add an AutoMapper licence key (free Community licence from luckypennysoftware.com). Without one the API runs normally and only logs a licence warning at start-up:

   ```bash
   dotnet user-secrets set "AutoMapper:LicenseKey" "<your key>" --project src/ClaimsModule.API
   ```

6. Apply migrations and seed data (see [Database migrations](#4-database-migrations-and-seed-data)).
7. Run the API: `dotnet run --project src/ClaimsModule.API`. Swagger opens at http://localhost:5080/swagger. Get a token from `POST /api/auth/token` with `{ "userName": "handler" }` (or `supervisor`, `manager`) and paste it into Swagger's **Authorize** button.
8. Run the frontend: `cd web/claims-ui`, then `npm install` and `npm start`. It opens at http://localhost:4200 and passes `/api` calls to the API on port 5080, so start the API first.
9. _TBD:_ sign in with one of the test users (see [Application walkthrough](#6-application-walkthrough)).

### Build and run the tests

```bash
dotnet build ClaimsModule.sln
dotnet test ClaimsModule.sln
```

The Angular app (in `web/claims-ui`) has its own checks:

```bash
npm run lint          # ESLint
npm run format:check  # Prettier
npm run test:ci       # unit tests (Vitest), one run
npm run build         # production build into dist/claims-ui
```

The integration tests need Docker running: they start their own throwaway SQL Server 2022 container, so they don't touch your local database. To run only the tests that need no Docker, run the Domain, Persistence and Application test projects one by one (`dotnet test tests/ClaimsModule.Domain.Tests` and so on).

Tests live in `tests/`. `ClaimsModule.Domain.Tests` covers the domain rules and value objects; `ClaimsModule.Persistence.Tests` checks the EF Core model (table and column conventions, seed data, migrations up to date); `ClaimsModule.Application.Tests` covers the request pipeline (validation, logging), the handlers and the audit entries written for domain events; `ClaimsModule.IntegrationTests` calls the API over HTTP against a real SQL Server with the real migrations applied (sign-in, error responses, correlation ids, claim intake and later changes, the claim lifecycle, reserves and their approval, the claims list, detail and audit log, reference data, Idempotency-Key repeats (including parallel ones), and the background jobs: GL posting, its failure and retry, recovery, SLA monitoring and the job dashboard).

GitHub Actions runs the same build (with warnings treated as errors), all four test projects and the Angular app's checks on every pull request and every push to `dev` and `main` (`.github/workflows/ci.yml`).

## 3. Configuration (appsettings / environment variables)

Keys, with example values. `ConnectionStrings:ClaimsDb`, the `Jwt` keys, `AutoMapper:LicenseKey`, the `ReserveAuthority` keys, the `Hangfire` keys and the storage keys are used today.

| Key | Example | Purpose |
| --- | --- | --- |
| `ConnectionStrings:ClaimsDb` | `Server=localhost,1433;Database=ClaimsModule;User Id=sa;Password=<local-only>;TrustServerCertificate=True;Encrypt=True` | Application and Hangfire database |
| `StorageProvider` | `LocalFileSystem` or `AzureBlob` | Where uploaded documents are kept; `LocalFileSystem` by default, `AzureBlob` in Azure |
| `BlobStorage:ServiceUri` | `https://<account>.blob.core.windows.net` | Blob endpoint, reached with the managed identity (no key); required when the provider is `AzureBlob` |
| `BlobStorage:ContainerName` | `claim-documents` | Blob container; optional, `claim-documents` by default |
| `LocalFileStorage:RootPath` | `uploads` | Folder for the local provider, relative to the API project; optional, `uploads` by default (git-ignored) |
| `Jwt:Issuer` / `Jwt:Audience` / `Jwt:SigningKey` / `Jwt:ExpiryMinutes` | `claims-module` / `claims-ui` / `<secret, 32+ characters>` / `480` | Mock token issuing and validation; the API refuses to start without a valid signing key |
| `AutoMapper:LicenseKey` | `<secret>` | AutoMapper licence; optional (without it only a warning is logged) |
| `ReserveAuthority:AutoApprovalLimit` | `10000` | Reserve transactions up to this amount (USD) are approved automatically; optional, `10000` by default |
| `ReserveAuthority:SupervisorLimit` | `100000` | A Supervisor approves up to this amount, a Manager above it; optional, `100000` by default |
| `ReserveAuthority:ClaimTotalLimit` | `10000000` | A claim's reserves can total more than this only after a Manager sets the override; optional, `10000000` by default |
| `Hangfire:ServerEnabled` | `true` | Runs the background job server in the API and registers the recurring jobs; optional, `true` by default (the integration tests turn it off) |
| `Hangfire:WorkerCount` | `2` | Background job workers, from 1 to 20; optional, `2` by default |

The three reserve limits must not be negative and must rise in that order; the API refuses to start otherwise.

Secrets are never committed. Locally they go in [user secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets) (`dotnet user-secrets`); in Azure the API uses its managed identity for the database and Blob storage, and the JWT signing key is kept as a GitHub environment secret, which the deploy workflow copies into an App Service application setting.

## 4. Database migrations and seed data

```bash
dotnet tool restore
dotnet ef database update --project src/ClaimsModule.Persistence --startup-project src/ClaimsModule.API
```

Run `dotnet ef` from the repository root and always pass both `--project src/ClaimsModule.Persistence` (`-p`, where the DbContext and migrations live) and `--startup-project src/ClaimsModule.API` (`-s`); without them it fails with "No project was found" or "No DbContext was found". In Rider's EF Core window, set Migrations project = `ClaimsModule.Persistence` and Startup project = `ClaimsModule.API`.

`dotnet ef` reads `ConnectionStrings:ClaimsDb` from the API's user secrets (step 4 above) or from the `ConnectionStrings__ClaimsDb` environment variable, which wins when both are set (CI and Azure use the variable). If neither is set, the command stops with a message saying how to set it.

Migrations create the full schema and seed the reference data through EF Core `HasData`: the 10 cause of loss codes, the 5 simulated policies, the 12 status transitions and 3 test users (handler, supervisor, manager), all in one seeded organisation. They also add CHECK constraints, a trigger that keeps the audit log append-only, and turn on `READ_COMMITTED_SNAPSHOT`. No manual database setup is needed beyond this command. Run it before the first start of the API: the API's background jobs (Hangfire) create their own `HangFire` schema in the same database when they first use it.

## 5. Azure deployment

Everything except the database runs on Azure free tiers, in one resource group (`rg-claimsmodule`), with the resources in Sweden Central:

| Resource | Tier | Purpose |
| --- | --- | --- |
| App Service (Linux, .NET 9) | F1 (free) | API and Hangfire server |
| Static Web App | Free | Angular frontend |
| Azure SQL Database | Basic (5 DTU, 2 GB) | Application and Hangfire data |
| Storage account | Standard LRS | `claim-documents` container |

The SQL Database is the one paid resource, at about $5 a month, which the free account's credit covers.

The API reaches the database and Blob storage through its managed identity, so no connection password or storage key is stored anywhere.

**Free-tier behaviour.** The F1 plan has no "Always On": the API sleeps after about 20 idle minutes, and background jobs (GL posting, the 15-minute SLA check) run only while it is awake. The first request after the API has slept takes up to a minute, so open the site a few minutes before using it.

**Setup.** A one-time manual setup (resource group, budget alert, the SQL server and database, and a GitHub identity that signs in to Azure through OpenID Connect, so GitHub stores no password) is described in [docs/azure-setup.md](docs/azure-setup.md). The other resources are described as Bicep templates in `infra/` (`main.bicep`, one module per service, parameters in `main.bicepparam`). The Static Web App resource sits in East US 2, because West Europe isn't accepting new Static Web Apps; the site is served worldwide either way.

**Deploying.** Every push to `main` (a release, merged from `dev`) deploys automatically; Actions › Deploy › Run workflow starts the same deployment by hand from any branch. The workflow previews and applies the infrastructure changes, applies the EF Core migrations to Azure SQL, creates the API's database user, and publishes the API, then builds the Angular app and uploads it to the Static Web App; the app finds the API through a `config.json` the workflow writes, and the site's `staticwebapp.config.json` sends every unknown path to `index.html`, so a refresh on a claim page works. Each step can be repeated safely. It needs the `JWT_SIGNING_KEY` secret in the `production` environment (see the setup doc).

## 6. Application walkthrough

Available in the API today (try them from Swagger): `POST /api/claims` logs a new claim with its parties and risk objects and returns its claim number; `GET /api/claims` lists claims with filters (status, loss date range, handler, cause of loss, policy, search by claim number or client name) and paging; `GET /api/claims/{id}` returns the full claim and `GET /api/claims/{id}/audit` its whole audit log, newest first, page by page; after intake, parties can be added and removed (`/api/claims/{id}/parties`), a policy linked (`PUT /api/claims/{id}/policy`), notes edited (`PUT /api/claims/{id}/notes`, up to 4000 characters), validation warnings acknowledged and critical issues waived with a reason (`/api/claims/{id}/validation-issues/{issueId}/acknowledge` and `/waive`), and the intake checks run again (`POST /api/claims/{id}/validate`); `POST /api/claims/intake-check` takes the same body as `POST /api/claims` and returns the validation issues the claim would get, without saving anything; `PUT /api/claims/{id}/status` moves a claim through its lifecycle (open, investigate, pending payment, close, withdraw, and reopen for supervisors), checking the closing conditions and locking closed and withdrawn claims against edits; reserves are set at intake (optional `initialReserve`) or with `POST /api/claims/{id}/reserves` (Add, Adjust or Reverse) and `PUT /api/claims/{id}/reserves/{reserveId}` (adjust), approved, rejected or retracted with `POST /api/claims/{id}/reserves/{txnId}/approve`, `/reject` and `/retract`, and read with `GET /api/claims/{id}/reserves`; every approved reserve change is posted to a simulated general ledger by a background job (the journal entry appears in the claim's audit log, and the transaction's posting status moves from `Pending` to `Posted`), retried automatically, and, if it still fails, retried by hand with `POST /api/claims/{id}/reserves/{txnId}/retry-posting`; every 15 minutes a job records Draft and Open claims not updated for 48 hours in the audit log (at most once a day per claim); a Manager sees the job dashboard at `/hangfire` (open `/hangfire?access_token=<token>` once in the browser); up to $10,000 is approved at once, a Supervisor approves up to $100,000 and a Manager above that, nobody approves their own, and a claim above $10,000,000 needs a Manager's `PUT /api/claims/{id}/reserve-limit-override`; documents are uploaded with `POST /api/claims/{id}/documents` (multipart: `file`, `documentType`, optional `notes`; up to 50 MB of PDF, JPEG, PNG, DOCX, XLSX, TXT or CSV, checked by content, not only by name) and listed with `GET /api/claims/{id}/documents`, each with a download link that works for one hour (a fresh one from `GET /api/claims/{id}/documents/{documentId}/download-url`); in Azure the files live in Blob storage and the link goes straight there, locally they are saved under `src/ClaimsModule.API/uploads`; `GET /api/reference/cause-of-loss-codes`, `GET /api/reference/claim-statuses`, `GET /api/reference/reserve-authority` (the approval limits), `GET /api/policies/search?q=` and `GET /api/policies/{id}/coverage` serve the lookup data. Enum values travel as names, for example `"Draft"` or `"Claimant"`. Every write request may carry an `Idempotency-Key` header (for example a new UUID per action): sending the same request again with the same key returns the first response instead of doing the work twice (the response then has `Idempotent-Replayed: true`); while the first is still running the repeat gets 409, and reusing a key for a different request gets 422.

In the frontend today: the **claims dashboard**, a paginated list with colour-coded status badges, filters for status, loss date range, handler name and cause of loss (kept in the address, so a refresh or a shared link shows the same list), a page size selector with the total count, an "SLA breached" marker, and a Log New Claim button. Clicking a row opens the claim.

The **new claim form** (Log New Claim) has three steps. Step 1: click the policy field to see the policies (or type a number or client name to narrow them) and pick one (a badge shows whether the loss date falls in the policy period), or turn on Unknown Policy; then the loss date and time, a searchable cause of loss, a description of at least 20 characters (with a counter), the location and an optional estimate. Step 2: add parties and damaged items as cards, with a reminder while there is no Claimant or no risk object. Step 3: an optional initial reserve with a live "who must approve" indicator, a summary of everything entered, and Create Claim. If the claim would get validation issues, a dialog lists them first; on success the claim opens with its new number.

The **claim detail** shows the claim number (with a copy button), its status, an "SLA breached" marker when it applies, the policy and client, the loss date and cause, and the assigned handler. **Change status** lists the statuses the claim can move to (a move that needs a higher role is shown but disabled) and asks for confirmation; withdrawing and reopening need a reason, and closing shows a checklist (no reserves waiting for approval, no open critical issues, an active claimant) and asks for a justification when reserves still hold a balance. The **Overview** tab shows the loss details, severity, estimated loss, the validation issues (acknowledge a warning, waive a critical issue with a reason, run the checks again), a Link policy field while no policy is linked, and editable notes. The **Parties** tab lists every party with its role, contact details and status, adds a party inline and removes one after confirmation (never the last claimant). The **Reserves** tab shows a card per reserve component with its balance and the amount waiting for approval (in amber), and the full transaction history (increases in green, decreases in red) with each change's approval and ledger posting status. **Add reserve** opens a side panel (type, component, amount, reason) that shows who must approve as you type; a manager can also allow the claim to exceed the total reserve limit there. Supervisors and managers approve or reject pending changes within their limit (never their own), the submitter can retract a pending change, and a failed ledger posting can be retried. The **Documents** tab lists the files with their type, upload date, uploader and size; Upload picks a file, asks for its type and optional notes and shows the upload progress, and Download opens a fresh one-hour link in a new tab. The **Audit Log** tab lists every recorded event, newest first and page by page, with its time, type, description, user and a link to the related reserve, document or party; it can't be edited. Closed and withdrawn claims are read-only. The open tab is kept in the address, and Back returns to the list with its filters.

Test users: one per role, `handler`, `supervisor` and `manager`, with no password. `POST /api/auth/token` with `{ "userName": "handler" }` returns a bearer token (also usable from Swagger). In the frontend, pick a user from the menu in the header; the app signs in as that user by itself.
