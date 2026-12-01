# ClaimsModule: FNOL Intake & Reserve Management

A job-application technical assessment for DICEUS (Fullstack Engineer). The task is a greenfield vertical slice of an insurance Claims module, with a .NET 9 backend, an Angular frontend and an Azure deployment.

Source documents (read them before you design anything):
- `DICEUS_Fullstack_Technical_Assessment.docx`: required stack, architecture, deliverables, scoring, live review format
- `Claims_Module_Candidate_Specification.docx`: business rules, entities, API and UI behaviour (the detailed spec)

## How to work in this repo

- **Never act autonomously.** Propose the next step, wait for the author's explicit go-ahead, do only that step, then stop and report back.
- One phase per branch and pull request. Never push to `main` directly, and never start the next phase without an OK.
- The author must be able to explain and change every line live in the review. Prefer clear, conventional code over clever code, and explain any non-obvious choice in `ARCHITECTURE.md`.
- When AI output turns out wrong (a domain rule, an EF config, a concurrency bug), record the case in `docs/ai-corrections.md`. These cases feed `AI-WORKFLOW.md`, which must contain at least two of them.

### Branches and commits

- Two long-lived branches:
  - `dev`: integration branch. **Every work branch starts from `dev` and its pull request targets `dev`.**
  - `main`: release branch. It only changes through a separate pull request from `dev`, opened as its own stage when the author asks.
- Never push directly to `dev` or `main`.
- Branch names: `<type>/<short-kebab-description>`, lowercase, ASCII only, for example `feature/fnol-intake-form` or `fix/reserve-approval-role-check`.
- Types (the same ones as in commit messages):

  | Type | Use for |
  | --- | --- |
  | `feature/` | New functionality (a phase's main work) |
  | `fix/` | Bug fixes |
  | `docs/` | Documentation only |
  | `chore/` | Repository setup, tooling, dependencies |
  | `build/` | Solution, project files, build settings |
  | `ci/` | GitHub Actions and deployment pipeline |
  | `test/` | Tests only |
  | `refactor/` | Code changes with no behaviour change |

- Commit messages follow [Conventional Commits](https://www.conventionalcommits.org): `<type>(<optional scope>): <summary>`, imperative mood, at most 72 characters. Example: `feat(reserves): add approval authority policy`. The commit type `feat` matches branch type `feature/`.
- Squash a branch's commits into **one commit before opening the pull request**. Its message describes the total work done, not each step: a Conventional Commits summary line, then a short body listing what changed. `main` keeps a clean, linear history with one commit per pull request.

### Before opening a pull request

1. `dotnet build ClaimsModule.sln` gives 0 warnings and 0 errors.
2. Every test project with tests passes (today: all four: Domain, Persistence, Application and Integration tests; `dotnet test ClaimsModule.sln` runs them all and needs Docker), and the Angular checks pass (`npm run format:check`, `lint`, `test:ci`, `build` in `web/claims-ui`).
3. Docs audit: read `README.md`, `ARCHITECTURE.md`, `CLAUDE.md`, `docs/decisions.md`, `docs/ai-corrections.md` and `docs/azure-setup.md` end to end against the code and fix anything stale, wrong or missing (project tree, commands, versions, names, counts, status lines, decision references). `README.md` stays free of internal references (phase numbers, rule or decision ids).
4. Squash the branch into one commit (Conventional Commits summary, short body).
5. Write a concise PR description: summary, testing, notes.

### Workflow phases (assessment section 5.2)

1. **Architecture and design:** the project structure and domain model (aggregate roots, value objects, domain events), checked against the spec. Output: a draft `ARCHITECTURE.md`.
2. **Database schema:** EF Core configurations, the initial migration and seed data, checked against the data conventions.
3. **Backend:** MediatR commands and queries with validators, the reserve workflow, and the Hangfire jobs with idempotency.
4. **Frontend:** the Angular service layer, the dashboard, the multi-step FNOL form and the claim detail tabs.
5. **Review and deployment:** check everything against the business rules, then the CI/CD pipeline, Azure, `README.md` and `AI-WORKFLOW.md`.

## Code style and conventions

Follow Microsoft's guidance by default. Where the assessment or spec says something different, **the task documents win**. Note each such case in `ARCHITECTURE.md`.

- C#: the [.NET coding conventions](https://learn.microsoft.com/dotnet/csharp/fundamentals/coding-style/coding-conventions) and [naming guidelines](https://learn.microsoft.com/dotnet/standard/design-guidelines/naming-guidelines). Enforce them with `.editorconfig` and analyzers (`EnableNETAnalyzers`, `TreatWarningsAsErrors` in CI).
- Private fields are `_camelCase`; constants and `static readonly` fields are PascalCase (enforced by `.editorconfig`). Enums sit in an `Enums` subfolder of their feature, with a matching namespace.
- Architecture: the [.NET architecture guides](https://learn.microsoft.com/dotnet/architecture/) (Clean Architecture, DDD and CQRS in microservices), and [ASP.NET Core best practices](https://learn.microsoft.com/aspnet/core/fundamentals/best-practices).
- EF Core: Microsoft's EF Core documentation (Fluent API configuration, migrations, global query filters, concurrency tokens).
- Angular and TypeScript: Microsoft has no Angular guide, so use the official [Angular style guide](https://angular.dev/style-guide).
- Examples where the task documents override Microsoft's guidance: the required five-project split, singular versus plural table names (use the spec's examples: Claims, LossEvents), and AutoMapper (which Microsoft doesn't require, but the assessment does).

## Stack (mandatory)

.NET 9 / C# 13, ASP.NET Core Web API, MediatR 12+, EF Core 9, FluentValidation, AutoMapper, Hangfire, SQL Server 2022 / Azure SQL, Azure Blob Storage, Angular 18+ with Angular Material and Reactive Forms, GitHub Actions, Azure App Service + Static Web App.

## Backend architecture

Clean Architecture, using exactly these projects:

| Project | Contains |
| --- | --- |
| `ClaimsModule.Domain` | Entities, value objects, domain events, enums, state machine, `Result`/`Error` types. No dependencies except `MediatR.Contracts` (for `INotification`). |
| `ClaimsModule.Application` | Commands and queries, handlers, validators, DTOs, interfaces, AutoMapper profiles, pipeline behaviours |
| `ClaimsModule.Infrastructure` | Storage services (Azure Blob / local), Hangfire setup and job classes, clock, current-user service, correlation context |
| `ClaimsModule.Persistence` | `DbContext`, `IEntityTypeConfiguration<T>` classes, migrations, repositories, Unit of Work, seed data |
| `ClaimsModule.API` | Controllers, error-handling middleware, auth, Swagger, DI composition |

Rules:
- Every state change is a Command and every read is a Query, both through MediatR. Controllers stay thin and only call `ISender`.
- FluentValidation runs as a MediatR **pipeline behaviour**, not in controllers.
- The Unit of Work coordinates the transaction. Domain events raised by aggregates are dispatched when the Unit of Work saves.
- AutoMapper profiles live in Application only.
- Audit entries go only through `IAuditLogService`, never through direct `DbContext` writes from handlers. The audit log is append-only: no updates or deletes. Every entry carries the request's CorrelationId.
- File storage goes through `IStorageService` (`AzureBlobStorageService`, `LocalFileSystemStorageService`), selected by the top-level `StorageProvider` setting (spec 13's name). Download links are 1-hour user-delegation SAS URLs; file bytes are never proxied through the API in Azure (the local provider's signed link is served by the dev-only `/api/local-files/{token}` endpoint).
- Write endpoints honour an optional `Idempotency-Key` header through the API's `IdempotencyFilter` and `IIdempotencyStore` (decisions.md B26). That store is the one deliberate exception to "every state change is a Command": it keeps HTTP responses, not business state, in its own short transactions.
- Expected failures use the **Result pattern** (`Result`, `Result<T>`, `Error` with an `ErrorType`), not exceptions. Exceptions are only for guard clauses and infrastructure failures. Validation and business-rule errors return HTTP 422 with the structured body from spec section 10.4.

## Data conventions (spec section 15)

- Primary keys: `UNIQUEIDENTIFIER` with a `NEWSEQUENTIALID()` default. Money: `DECIMAL(19,4)` (`HasPrecision(19,4)`). Timestamps: `DATETIMEOFFSET(7)`, stored in UTC.
- Every table has: soft delete (`IsDeleted`, `DeletedAt`), audit columns (`CreatedAt`, `UpdatedAt`, `UserCreated`, `UserModified`) and a tenant column. The one exception is the claim-number counter `ClaimNumberSequences` (decisions.md D12).
- Global query filters handle soft delete and tenant isolation. `RowVer` (`IsRowVersion()`) is set on aggregate roots (Claims, ClaimReserveComponents).
- Fluent API only, no data annotations for schema. Seed data goes in via `HasData` or migrations, never startup code. There are no hard-coded GUIDs in application logic.
- Naming: `CreateClaimCommand`, `GetClaimDetailQuery`, `ListClaimsQuery`, `ClaimDetailDto`. API routes use kebab-case plural nouns.

## Key business rules (full list in the spec, sections 4, 6 and 7)

- Claim numbers are `CLM-{YYYY}-{0000000}`, generated atomically in the database and unique per organisation. Numbers are never reused.
- Validation issues are **Critical** (block the move from Draft to Open until resolved or waived with a reason) or **Warning** (non-blocking; acknowledged).
- Status changes follow the state machine in spec 4.2 exactly; an invalid transition returns 422 listing the valid next statuses. Closing checks conditions CC-01 to CC-04. Reopening needs a supervisor and a reason, then goes straight to Open. Handlers may perform every other transition (stored in `ClaimStatusTransitions.RequiredRole`).
- Reserves are **event-sourced**: insert `ReserveHistory` rows, never update amounts. The balance is the sum of approved transactions.
- Authority tiers apply per transaction: ≤ $10k is auto-approved, ≤ $100k needs a supervisor or manager, > $100k needs a manager. Self-approval is not allowed. A claim total above $10M needs a manager override flag. A pending reserve can't be edited, only retracted (Cancelled).
- The GL posting job uses the idempotency key `Reserve:{ReserveId}:Change:{ChangeSequence}` and is re-entrant safe.
- The SLA job runs every 15 minutes and detects Draft or Open claims not updated for 48 hours, with at most one audit entry per claim per 24 hours.

### Where the two documents disagree (the spec always wins; record each choice in ARCHITECTURE.md)

- Reserve components are Indemnity, Expense, ALAE and SubrogationRecoverable (only SubrogationRecoverable may be negative).
- The SLA job only writes `SLA_BREACH_DETECTED` audit entries. "SLA breached" is derived in queries (a stored flag would reset `UpdatedAt`), and the claim status is **not** changed.
- The assessment's `PUT /api/claims/{id}/reserves/{reserveId}` creates an Adjust transaction instead of updating in place.
- The tenant column is `OrganizationEntityId` (the assessment's name, chosen by the author; the one exception to the spec-wins rule).

## Frontend rules

- All HTTP goes through typed services; components never call `HttpClient` directly.
- Routes are lazy-loaded (ClaimsList, ClaimDetail, FnolIntake).
- A mock auth service provides handler, supervisor and manager users with a role switcher. An interceptor adds the Bearer token to every request.
- Approve and Reject buttons show only for supervisors and managers. Retract shows only for the submitter.
- Every API error appears in a Material snackbar. Every async action shows a loading state and disables its button.
- Reactive Forms throughout, with Material `mat-error` messages and a custom primary palette. Layout must work from 1280px wide.
- Minimal, calm UI with a light and a dark theme; the spec's colours wherever it names them (status badges, spec 11.1); every other colour neutral (muted green accent, warm greys).
- No literal colours, sizes or other values in components: styling tokens live in `src/styles/` (`_tokens.scss`, `_colors.scss` with the `--signal-*` colours, `_status-colors.scss`, `_theme-colors.scss`), TypeScript constants in `core/constants`.
- HTTP: one typed service per resource in `src/app/api`; the interceptors in `core/http` add the Bearer token and a correlation id and show every API error in a snackbar; forms put 422 messages on their fields with `applyServerErrors`.
- Angular style guide file naming (`shell.ts` / class `Shell`, no `.component` suffix); standalone components, signals, zoneless.
- Templates always live in a separate `<name>.html` file (`templateUrl`), never inline, even for one line; styles go in `<name>.scss` when the component has any.
- Shared form pieces (party form, `fieldError`, policy typeahead) live in `shared/`; test helpers used by several specs go in a `testing.ts`, which `tsconfig.app.json` leaves out of the app build.

## Commands

- Build: `dotnet build ClaimsModule.sln` (must give 0 warnings; CI treats warnings as errors)
- CI: `.github/workflows/ci.yml` runs restore, a Release build with warnings as errors, and the Domain, Persistence, Application and Integration tests on every pull request and push to `dev` and `main`; a second job runs the Angular app's format check, lint, unit tests and build. A new test project must be added to the workflow.
- Domain tests: `dotnet test tests/ClaimsModule.Domain.Tests`
- Persistence model tests (no database needed): `dotnet test tests/ClaimsModule.Persistence.Tests`
- Application tests (pipeline behaviours, audit handlers, validators, AutoMapper configuration, GL posting enqueue and journal, document file-type and file-name rules): `dotnet test tests/ClaimsModule.Application.Tests`
- Integration tests (API over HTTP against a throwaway SQL Server container, needs Docker running; the Hangfire server is off there, and tests run the jobs themselves; uploads use the local storage provider in a temporary folder; it also holds plain unit tests of API classes such as the Idempotency-Key rules): `dotnet test tests/ClaimsModule.IntegrationTests`
- All tests: `dotnet test ClaimsModule.sln`
- AutoMapper licence key (optional, only a warning without it): `dotnet user-secrets set "AutoMapper:LicenseKey" "<key>" --project src/ClaimsModule.API`
- JWT signing key for local runs: `dotnet user-secrets set "Jwt:SigningKey" "<at least 32 characters>" --project src/ClaimsModule.API`
- Run the API: `dotnet run --project src/ClaimsModule.API` (Swagger at http://localhost:5080/swagger; apply the migrations first, because Hangfire creates its `HangFire` schema on first use)
- Hangfire dashboard: http://localhost:5080/hangfire, Managers only; open `/hangfire?access_token=<manager token>` once (the token from `POST /api/auth/token`)
- Local database: `docker compose up -d` (SQL Server 2022 on port 1433; sa password in the git-ignored `.env`, template in `.env.example`)
- Connection string: `dotnet user-secrets set "ConnectionStrings:ClaimsDb" "<connection string>" --project src/ClaimsModule.API` (the design-time factory reads the same secrets; the `ConnectionStrings__ClaimsDb` environment variable overrides them)
- EF tool: `dotnet tool restore` (pinned in `.config/dotnet-tools.json`)
- Add a migration: `dotnet ef migrations add <Name> -p src/ClaimsModule.Persistence -s src/ClaimsModule.API -o Migrations`
- Apply migrations: `dotnet ef database update -p src/ClaimsModule.Persistence -s src/ClaimsModule.API` (connection string from user secrets or `ConnectionStrings__ClaimsDb`)
- Bicep check: `az bicep lint --file infra/main.bicep` and `az bicep build-params --file infra/main.bicepparam` (the second needs a `JWT_SIGNING_KEY` environment variable of at least 32 characters; any value works for a local check)
- Deploy: runs on every push to `main` (the release PR from `dev`), or by hand with GitHub Actions › Deploy › Run workflow (`.github/workflows/deploy.yml`; needs the `production` environment's variables and the `JWT_SIGNING_KEY` secret, see `docs/azure-setup.md`)
- Hand-written SQL must be kept if a migration is ever regenerated: the audit-log trigger in `InitialCreate`, and `READ_COMMITTED_SNAPSHOT` in `EnableReadCommittedSnapshot` (its own migration, because `ALTER DATABASE` can't run in a transaction).
- Frontend (from `web/claims-ui`, Node 22.22.3+, 24.15+ or 26+): `npm install`, then `npm start` (ng serve at http://localhost:4200; `/api` is proxied to http://localhost:5080, so run the API too)
- Frontend checks: `npm run lint`, `npm run format:check` (`npm run format` fixes), `npm run test:ci` (Vitest, one run), `npm run build`
- New Material palette: change the seeds in `src/styles/_tokens.scss`, then `npx ng generate @angular/material:theme-color --primary-color='<accent>' --neutral-color='<grey>' --neutral-variant-color='<grey>' --directory=src/styles/ --is-scss --force`
