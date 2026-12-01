# ClaimsModule Architecture

> **Status: Phase 1 design approved; the Domain and Persistence layers (schema, initial migration, seed data) are implemented and tested; CI and the Azure deployment (Bicep templates and the deploy workflow) work. Phase 3 (backend) is built: the MediatR pipeline, the API host with auth and error handling, FNOL intake, the claim queries and audit log, claim maintenance, the status workflow, the reserve workflow and its endpoints, the Hangfire jobs (GL posting with retries and recovery, SLA monitoring), claim documents (upload, list, 1-hour download links on Azure Blob or local storage) and the Idempotency-Key header. Phase 4 (frontend) has started: the Angular app shell (themes, layout, lazy routes), its CI checks and the core layer (typed API services, mock auth with a role switcher, interceptors, error snackbars and the shared pieces) are in place, and the claims dashboard, the FNOL intake form and the claim detail with all five tabs are built.** Items marked _(Phase N)_ are designed but not built yet; they arrive in that phase. Open questions are in [section 10](#10-open-questions); every decision is logged in [`docs/decisions.md`](docs/decisions.md).

ClaimsModule is a standalone vertical slice of an insurance Claims Management system. It covers First Notice of Loss (FNOL) intake, the claim lifecycle, reserve management with authority-based approval, simulated general-ledger (GL) posting, document storage and an immutable audit log.

- **Backend:** .NET 9 Web API, built with Clean Architecture, CQRS through MediatR, and EF Core 9 on SQL Server, with Hangfire for background jobs.
- **Frontend:** Angular with Angular Material.
- **Hosting:** Azure.

Sources of truth:
- `DICEUS_Fullstack_Technical_Assessment.docx`: stack, architecture, deliverables
- `Claims_Module_Candidate_Specification.docx` ("the spec"): business rules, entities, API and UI behaviour

Guidelines: Microsoft .NET guidance by default. Where the task documents differ, they win, and the difference is noted here.

---

## 1. Solution structure

```
ClaimsModule.sln
├── src/
│   ├── ClaimsModule.Domain/            # Entities, value objects, enums, domain events, Result/Error types. No package references except MediatR.Contracts.
│   ├── ClaimsModule.Application/       # Commands, queries, handlers, validators, DTOs, AutoMapper profiles, pipeline behaviours, interfaces
│   ├── ClaimsModule.Persistence/       # DbContext, entity configurations, interceptors, migrations, seed data, repositories, Unit of Work
│   ├── ClaimsModule.Infrastructure/    # Hangfire setup, jobs and scheduler, storage services (Azure Blob, local), current user, correlation context, options
│   └── ClaimsModule.API/               # Controllers, exception handler, auth, Swagger, DI composition root
├── tests/
│   ├── ClaimsModule.Domain.Tests/      # xUnit: aggregates, value objects, transition table, boundary values
│   ├── ClaimsModule.Persistence.Tests/ # xUnit: EF Core model conventions, seed data, migrations up to date (no database)
│   ├── ClaimsModule.Application.Tests/ # xUnit: pipeline behaviours, audit handlers, validators, handlers (hand-written fakes)
│   └── ClaimsModule.IntegrationTests/  # API over HTTP: WebApplicationFactory + Testcontainers SQL Server (real migrations)
├── web/claims-ui/                      # Angular 22 app (section 6): src/app, src/styles (design tokens, theme), proxy.conf.json (dev proxy)
├── infra/                              # Bicep: main.bicep, main.bicepparam, modules/ (SQL, storage, Static Web App, App Service)
├── .github/workflows/ci.yml            # Build (warnings as errors), .NET tests and the Angular lint/format/test/build on every pull request and push to dev/main
├── .github/workflows/deploy.yml        # Deploy to Azure on push to main, or by hand: Bicep, EF migrations, API, frontend
├── docs/                               # decisions.md (decision log), ai-corrections.md, azure-setup.md (one-time Azure setup)
├── docker-compose.yml                  # Local SQL Server 2022 (sa password in the git-ignored .env; decisions.md D21)
└── .config/dotnet-tools.json           # Pinned dotnet-ef 9.0.9
```

Local secrets (the `ClaimsDb` connection string) live in the API's user secrets, which the `dotnet ef` design-time factory also reads (decisions.md D22). Every `dotnet ef` command runs from the repository root with `-p src/ClaimsModule.Persistence -s src/ClaimsModule.API`.

### Dependency rule

```mermaid
flowchart LR
    API --> Application
    API --> Infrastructure
    API --> Persistence
    Infrastructure --> Application
    Persistence --> Application
    Application --> Domain
```

- **Domain** depends on nothing. Domain events implement `INotification` from the dependency-free `MediatR.Contracts` package, so Domain never references MediatR itself.
- **Application** defines the ports it needs (`IClaimRepository`, `IUnitOfWork`, `IPostCommitHandler`, `IStorageService`, `IAuditLogService`, `IBackgroundJobScheduler`, `IJobScanReader`, `ICurrentUser`, `ICorrelationContext`, `IUserDirectory`, `IAccessTokenIssuer`, `IReadDbContext`, `IIdempotencyStore`). Persistence and Infrastructure implement them.
- **API** is the only composition root. Each lower project exposes one `AddXxx(this IServiceCollection, IConfiguration)` extension method.
- **Persistence vs Infrastructure:** the split is required by the assessment. Persistence owns everything EF Core. Infrastructure owns everything outside the process (Blob, Hangfire, identity).

---

## 2. Domain model

### 2.1 Aggregates

An aggregate is a cluster of objects that must stay consistent together inside one transaction. The boundaries follow the spec's concurrency hint: `RowVer` sits on **Claims** and **ClaimReserveComponents**, so those two are aggregate roots.

```mermaid
classDiagram
    direction LR
    class Claim {
        <<Aggregate root>>
        ClaimNumber
        Status
        Severity
        PolicyId?
        AssignedHandlerId?
        ReserveLimitOverride
        RowVer
    }
    class LossEvent
    class ClaimParty
    class ClaimRiskObject
    class ClaimValidationIssue
    Claim "1" *-- "1" LossEvent
    Claim "1" *-- "*" ClaimParty
    Claim "1" *-- "*" ClaimRiskObject
    Claim "1" *-- "*" ClaimValidationIssue

    class ReserveComponent {
        <<Aggregate root>>
        ComponentType
        CurrentAmount
        Status
        NextChangeSequence
        RowVer
    }
    class ReserveTransaction {
        Amount : Money
        ApprovalStatus
        PostingStatus
        ChangeSequence
        IdempotencyKey
    }
    ReserveComponent "1" *-- "*" ReserveTransaction

    class ClaimDocument {
        <<Aggregate root>>
    }
    class ClaimAuditLogEntry {
        <<Append-only>>
    }
    class Policy {
        <<Read-only reference>>
    }

    ReserveComponent ..> Claim : ClaimId
    ClaimDocument ..> Claim : ClaimId
    ClaimAuditLogEntry ..> Claim : ClaimId
    Claim ..> Policy : PolicyId
```

| Aggregate | Owns | Why it's its own aggregate |
| --- | --- | --- |
| **Claim** | LossEvent (1:1), ClaimParties, ClaimRiskObjects, ClaimValidationIssues | Status transitions depend on parties and validation issues, so they must be checked together. |
| **ReserveComponent** | ReserveTransactions (table `ReserveHistory`) | One per component type per claim. The change sequence and balance must stay consistent, and they change far more often than the claim itself. |
| **ClaimDocument** | — | No rule ties a document to other claim data. Uploads shouldn't lock or load the claim. |
| **ClaimAuditLogEntry** | — | Append-only, written only through `IAuditLogService`. |
| **Policy, CauseOfLossCode, ClaimStatusTransition, AppUser** | — | Seeded reference data, read-only in this module. |

**One rule spans aggregates.** BR-R-05 caps the total approved reserves on a claim at $10M, and that total spans all ReserveComponents. Two approvals on different components could each pass the check at the same moment. To prevent that, every reserve change (submit, approve, reject, retract) also **touches the Claim** through `Claim.RecordReserveChange()`, which raises its `ReserveVersion` and so changes its `RowVer`. Concurrent reserve changes on the same claim then conflict, and one of them gets a 409. The same touch stops a claim from being closed while a reserve is being submitted (CC-01; decisions.md T1). This is cheaper than locking and easy to explain.

**Identity.** The domain assigns ids at creation with `SequentialGuid` (sequential, index-friendly GUIDs), so audit entries and domain events can reference an entity before it is inserted. The columns keep their `NEWSEQUENTIALID()` default for rows inserted by SQL (decisions.md D1).

### 2.2 Entities

`Claim`, `LossEvent`, `ClaimParty`, `ClaimRiskObject`, `ClaimValidationIssue`, `ReserveComponent`, `ReserveTransaction`, `ClaimDocument`, `ClaimAuditLogEntry`, `Policy`, `CauseOfLossCode`, `ClaimStatusTransition`, `AppUser`.

- Entities expose behaviour, not setters, for example `claim.AddParty(...)` and `claim.WaiveValidationIssue(...)` `claim.ChangeStatus(...)`, `component.Submit(...)` and `component.Approve(...)`. Collections are exposed as `IReadOnlyCollection<T>`. Expected failures come back as a `Result` (see 4.9).
- **Added beyond the spec's entity list:**
  - `ClaimValidationIssue`: closure condition CC-02 and rule BR-C-02 need validation issues stored, with a status (Open / Acknowledged / Resolved / Waived).
  - `AppUser`: seeded mock users for names, roles and test logins.
- The atomic claim-number counter (`ClaimNumberSequence`, see 4.4) is a Persistence concern, not a domain entity; the domain only has the `ClaimNumber` value object (decisions.md D5).
- **Naming:** the table `ReserveHistory` maps to the entity `ReserveTransaction`. The spec itself calls these "reserve transactions", and a singular entity named "History" reads badly.

### 2.3 Value objects

| Value object | Purpose |
| --- | --- |
| `Money` (Amount `decimal(19,4)`, Currency `char(3)`) | All monetary values. Currency is always `USD` for now, so multi-currency becomes a data change, not a schema change. Used in domain methods; stored as decimal amount columns plus one currency column per row (decisions.md D3). |
| `ClaimNumber` | Formats and parses `CLM-{YYYY}-{0000000}`. |
| `ContactInfo` (Email, Phone) | Party contact details. Mapped as an EF Core complex property into the party's own `Email` and `Phone` columns. |
| `PostingIdempotencyKey` | Builds `Reserve:{ReserveComponentId}:Change:{ChangeSequence}`. |

### 2.4 Enumerations (stored as `NVARCHAR(50)` strings through value conversion)

`ClaimStatus` (Draft, Open, UnderInvestigation, PendingPayment, Closed, Reopened, Withdrawn), `ClaimSeverity`, `PartyRole`, `PartyType`, `AssetType`, `ReserveComponentType` (Indemnity, Expense, ALAE, SubrogationRecoverable), `ReserveTransactionType` (Add, Adjust, Reverse), `ApprovalStatus` (AutoApproved, PendingApproval, Approved, Rejected, Cancelled), `PostingStatus` (NotApplicable, Pending, Posted, Failed), `ReserveComponentStatus`, `ValidationSeverity`, `ValidationIssueStatus`, `DocumentType`, `UserRole` (Handler, Supervisor, Manager), `PerilCategory`.

`NotApplicable` is our addition to the spec's posting statuses (Pending, Posted, Failed, Cancelled). It is the posting status of a transaction that is still pending approval, was rejected, or was cancelled, so it is never mistaken for one waiting to post.

Audit event types are string constants (`AuditEventTypes.ClaimCreated = "CLAIM_CREATED"` and so on), so new events need no enum migration.

### 2.5 Domain services and policies

- **`ReserveAuthorityPolicy`**: maps a transaction's absolute amount to the required authority (None, Supervisor or Manager), checks whether a role covers it, and checks the $10M claim total (BR-R-05). Its limits ($10,000, $100,000 and $10,000,000 by default, `ReserveAuthorityPolicy.Default`) are passed in as plain values, so Domain stays free of configuration code. Infrastructure binds them from the `ReserveAuthority` options (`AutoApprovalLimit`, `SupervisorLimit`, `ClaimTotalLimit`), checks at start-up that they are not negative and rise in that order, and registers one `ReserveAuthorityPolicy` for the handlers (decisions.md B22).
- **Reserve workflow inputs**: the reserve methods take the `Claim` (lock, policy, override flag) and the claim's approved total, which the command handler reads from the other components. They call `claim.RecordReserveChange()` themselves (decisions.md B17).
- **`ClaimStatusTransitionRules`**: the allowed status pairs from spec 4.2 and the role each needs, as one list in Domain. It is the single source for the seeded `ClaimStatusTransitions` table (see 4.3), so code and data can't drift apart.
- **Transition guards**: the conditions per transition (closure conditions CC-01 to CC-04, at least one claimant, at least one approved reserve) are checked by `Claim.ChangeStatus`. The reserve facts come from another aggregate, so the command handler reads them and passes them in as a `ClaimReserveSummary` (decisions.md B16).

### 2.6 Domain events

Aggregates raise events into an internal list. The Unit of Work dispatches them (see 4.2).

| Event | Raised by | Handlers |
| --- | --- | --- |
| `ClaimCreated` | `Claim.Create` | Audit `CLAIM_CREATED` |
| `ValidationIssueRaised` | `Claim` | Audit `VALIDATION_ISSUE_ADDED` |
| `ValidationIssueWaived` | `Claim.WaiveValidationIssue` | Audit `VALIDATION_ISSUE_WAIVED` (an event type we added; carries the reason) |
| `ClaimStatusChanged` | `Claim.ChangeStatus` (twice on a reopen) | Audit `STATUS_CHANGED` (+ `CLAIM_CLOSED` / `CLAIM_REOPENED`) |
| `PartyAdded` / `PartyRemoved` | `Claim` | Audit `PARTY_ADDED` / `PARTY_REMOVED` |
| `ValidationIssueAcknowledged` | `Claim.AcknowledgeValidationIssue` | Audit `VALIDATION_ISSUE_ACKNOWLEDGED` (an event type we added, decisions.md B11) |
| `PolicyLinked` | `Claim.LinkPolicy` | Audit `POLICY_LINKED` (an event type we added) |
| `ClaimNotesUpdated` | `Claim.UpdateNotes` | Audit `CLAIM_NOTES_UPDATED` with old and new text (an event type we added) |
| `ReserveTransactionSubmitted` | `ReserveComponent.Submit` / `SubmitReversal` | Audit `RESERVE_CREATED` |
| `ReserveTransactionAutoApproved` | `ReserveComponent.Submit` | Audit `RESERVE_AUTO_APPROVED`; **after commit:** enqueue GL posting |
| `ReserveTransactionApproved` | `ReserveComponent.Approve` | Audit `RESERVE_APPROVED`; **after commit:** enqueue GL posting |
| `ReserveTransactionPostingRetried` | `ReserveComponent.RetryPosting` | Audit `GL_POSTING_RETRY_REQUESTED` (an event type we added); **after commit:** enqueue GL posting with the same key |
| `ReserveTransactionRejected` / `ReserveTransactionRetracted` | `ReserveComponent.Reject` / `Retract` | Audit `RESERVE_REJECTED` / `RESERVE_RETRACTED` |
| `ReserveLimitOverrideSet` | `Claim.SetReserveLimitOverride` | Audit `RESERVE_LIMIT_OVERRIDE_SET` (an event type we added) |
| `DocumentUploaded` | `ClaimDocument.Create` | Audit `DOCUMENT_UPLOADED` |

---

## 3. Data model

Conventions from spec section 15 apply to every table: `UNIQUEIDENTIFIER` primary keys with a `NEWSEQUENTIALID()` default, `DECIMAL(19,4)` money, `DATETIMEOFFSET(7)` in UTC, `NVARCHAR(50/255/MAX)`, and `BIT NOT NULL DEFAULT 0` flags.

```mermaid
erDiagram
    Policies ||--o{ Claims : "PolicyId (nullable)"
    CauseOfLossCodes ||--o{ LossEvents : CauseOfLossCode
    Claims ||--|| LossEvents : has
    Claims ||--o{ ClaimParties : has
    Claims ||--o{ ClaimRiskObjects : has
    Claims ||--o{ ClaimValidationIssues : has
    Claims ||--o{ ClaimReserveComponents : has
    ClaimReserveComponents ||--o{ ReserveHistory : "transactions"
    Claims ||--o{ ClaimDocuments : has
    Claims ||--o{ ClaimAuditLog : has
    AppUsers ||--o{ Claims : AssignedHandlerId
```

Additional tables: `ClaimStatusTransitions` (FromStatus, ToStatus, RequiredRole), `ClaimNumberSequences` (OrganizationEntityId, Year, LastValue), `AppUsers`, `IdempotentRequests` (4.10; a storage detail of the API, with the usual tenant, soft-delete and audit columns), and the `HangFire` schema, which Hangfire creates and upgrades itself when the API first uses its storage, so it is not in the EF migrations (decisions.md B23). The database must exist by then: apply the migrations before the first start.

**How it is built** (`ClaimsModule.Persistence`):

| Part | Where | What it does |
| --- | --- | --- |
| `ClaimsDbContext` | root | DbSets, conventions (decimals `(19,4)`, `datetimeoffset(7)`, enums as `NVARCHAR(50)` names), the cross-cutting columns and the query filters |
| `IEntityTypeConfiguration<T>` | `Configurations/<Feature>/` | One per entity, Fluent API only: table and key column names from spec 9 (`ClaimId`, `ReserveHistoryId`…; decisions.md D2), lengths, relationships, indexes, CHECK constraints, `HasData` seed rows |
| `AuditableEntityInterceptor` | `Interceptors/` | Before every save: stamps the tenant and the created/modified columns, turns deletes into soft deletes, and refuses to update or delete audit entries or delete reserve history |
| `UnitOfWork` | root | Dispatches domain events, saves and commits in one transaction inside the execution strategy (4.2) |
| `ClaimNumberGenerator` | `ClaimNumbers/` | The counter from 4.4 |
| Repositories | `Repositories/` | `IClaimRepository`, `IReserveComponentRepository`, `IClaimDocumentRepository` (load aggregates with their children, add new ones) |
| `SeedData` | `Seeding/` | The seed rows and their fixed ids |
| `InitialCreate` | `Migrations/` | Generated, plus one hand-written step: the audit-log trigger |
| `EnableReadCommittedSnapshot` | `Migrations/` | Hand-written, one step: turns on `READ_COMMITTED_SNAPSHOT`. Kept apart because `ALTER DATABASE` can't run in a transaction (decisions.md D23) |

The ports (`ICurrentUser`, `IUnitOfWork`, `IClaimNumberGenerator`, the repositories) are interfaces in `ClaimsModule.Application/Abstractions`.

**Cross-cutting columns as EF shadow properties.** Tenant, soft delete and user-audit columns (`OrganizationEntityId`, `IsDeleted`, `DeletedAt`, `CreatedAt`, `UpdatedAt`, `UserCreated`, `UserModified`) are shadow properties. A single model-building loop adds them to every domain entity, and a `SaveChangesInterceptor` sets their values. On insert, `UpdatedAt` starts equal to `CreatedAt` (decisions.md D13). `RowVer` (`ROWVERSION NOT NULL`) is a shadow property on the two aggregate roots spec 15.1 names, `Claims` and `ClaimReserveComponents`. Domain classes stay focused on business data. Queries reach these columns with `EF.Property<T>(e, "UpdatedAt")` where needed (the SLA job). The claim-number counter is the one table without them (decisions.md D12).

**Global query filters** on every entity: `!IsDeleted && OrganizationEntityId == CurrentOrganizationEntityId`, where the context reads the organisation from `ICurrentUser` per request. Audit log entries and reserve transactions are never soft-deleted, but they carry the columns anyway to keep the conventions uniform.

**Key indexes:**
- Unique `(OrganizationEntityId, ClaimNumber)`
- Unique `ReserveHistory.IdempotencyKey`
- Unique `(ReserveComponentId, ChangeSequence)`
- Unique `(ClaimId, Component)` on components
- Unique `(OrganizationEntityId, PolicyNumber)`, `(OrganizationEntityId, UserName)` and `(OrganizationEntityId, FromStatus, ToStatus)`; `CauseOfLossCodes.Code` is a unique alternate key, because `LossEvents.CauseOfLossCode` references it (spec 9.2)
- `ClaimAuditLog (ClaimId, EventType, CreatedAt DESC)`, used by the audit tab and SLA deduplication
- `Claims (Status, UpdatedAt)`, used by the SLA scan
- An index on every foreign key

**CHECK constraints** (decisions.md T4): every enum column is limited to its names; currency codes are three upper-case letters; balances are ≥ 0 except `SubrogationRecoverable`; `ChangeSequence`/`NextChangeSequence` ≥ 1; `FileSizeBytes` > 0; policy dates in order; estimated loss ≥ 0 and paired with its currency; a person party has first and last name, a company party a company name; a waived validation issue has a reason; a transition changes the status.

**Seed data** via `HasData` (`Seeding/SeedData.cs`): one organisation GUID, the 10 cause of loss codes from spec 5.6, the 5 policies from spec 5.5, the 12 transitions generated from `ClaimStatusTransitionRules`, and 3 mock users (handler, supervisor, manager). Seed ids are fixed and readable: the table number in the 4th group and the row number in the last (`00000000-0000-0000-0002-000000000001` is `COL-FIRE`).

---

## 4. Key flows

### 4.1 CQRS request pipeline

```mermaid
sequenceDiagram
    participant C as Controller
    participant M as MediatR
    participant L as LoggingBehaviour
    participant V as ValidationBehaviour
    participant H as Command handler
    participant A as Aggregate
    participant U as Unit of Work
    C->>M: Send(CreateClaimCommand)
    M->>L: log + correlation id
    L->>V: run FluentValidation validators
    V-->>C: 422 if invalid (failed Result, Validation errors)
    V->>H: Handle
    H->>A: Claim.Create(...) raises ClaimCreated
    H->>U: SaveChangesAsync()
    U->>U: begin tx, dispatch domain events (audit writes), save, commit
    U->>U: after commit: post-commit handlers (enqueue GL job)
    H-->>C: ClaimCreatedDto
```

- **Requests** implement `ICommand`, `ICommand<T>` or `IQuery<T>` (Application `Messaging`), so every handler returns a `Result` or `Result<T>` and the pipeline behaviours can rely on that. MediatR runs `LoggingBehaviour` (request name, duration, error codes), then `ValidationBehaviour`, then the handler.
- **Commands** load aggregates through repositories, call domain methods, and save through `IUnitOfWork`. They return a small result DTO.
- **Queries** never touch repositories or the Unit of Work. They read through `IReadDbContext` (`AsNoTracking` `IQueryable<T>`) and use AutoMapper `ProjectTo<TDto>` to produce SQL-side projections. This is the "read side" of CQRS without the cost of a separate read store. Values from other tables (cause of loss name, handler name, total reserves) and the derived SLA flag are filled after the page is read, with one small query each (decisions.md A23, A24). Enum columns hold names, so a query that must sort by an enum's order sorts in memory.
- **Validation has two layers.** FluentValidation checks input shape and reference data on the command; for example BR-C-05 uses an async validator that checks the cause of loss code exists and is active. `ValidationBehaviour` runs every validator of the request, one after another (4.12), collects all failures and returns them as `Validation` errors tied to their field (decisions.md A12). Only rules with `Severity.Error` block; spec 8's Warning rules are recorded by the handler as validation issues on the claim (A13). Aggregates enforce state rules and return a failed `Result` with an `Error` (for example `ClaimErrors.PartyNotActive`); exceptions are kept for guard clauses (a programming error) and infrastructure failures.

### 4.2 Unit of Work and domain event dispatch

`SaveChangesAsync` on the Unit of Work:

1. Opens a transaction (inside an `ExecutionStrategy`, for Azure SQL transient retries). When a command must write before the final save (claim numbers, 4.4), it wraps its work in `IUnitOfWork.ExecuteInTransactionAsync`, and the save joins that transaction. Changes are accepted only after the commit, so a retried transaction saves them again. Before a retry runs the work again, the change tracker is cleared, so the work must create or load everything it changes inside the delegate (decisions.md A22).
2. Collects domain events from the tracked aggregates and dispatches them through `IPublisher`. Handlers write audit entries through `IAuditLogService`, which adds them to the same `DbContext`.
3. Repeats until no new events appear, then calls `SaveChanges` and commits. **The audit entries are therefore atomic with the change they describe.**
4. After the commit, hands every event of that commit to the `IPostCommitHandler`s. `EnqueueGlPostingAfterCommit` queues a GL posting job for each approved, auto-approved or retried transaction. A handler failure is logged, not thrown, because the change is already committed. A retried transaction (step 1) starts its event list again, so the handlers see each event once.

**Why the jobs are enqueued after the commit:** a job enqueued inside the transaction could run before the commit, or for a transaction that later rolls back. A crash between the commit and the enqueue would leave an approved transaction with `PostingStatus = Pending` and no job. A recurring `GlPostingRecoveryJob` (every 10 minutes) re-enqueues those. That is safe because the job is idempotent (4.5). Together this gives **at-least-once delivery with exactly-once effect**, without a full outbox table.

### 4.3 Status transitions

```mermaid
stateDiagram-v2
    [*] --> Draft
    Draft --> Open : no open Critical issues (resolved or waived), ≥1 Claimant, loss-date warning acknowledged, handler set
    Open --> UnderInvestigation
    Open --> PendingPayment : ≥1 approved reserve
    Open --> Closed : CC-01..04
    Open --> Withdrawn : reason
    UnderInvestigation --> Open
    UnderInvestigation --> PendingPayment : ≥1 approved reserve
    UnderInvestigation --> Closed : CC-01..04
    UnderInvestigation --> Withdrawn : reason
    PendingPayment --> Closed : CC-01..04
    Closed --> Reopened : Supervisor + reason
    Reopened --> Open : automatic
```

- The allowed pairs and their required role live in the **`ClaimStatusTransitions` table**, as the assessment requires ("validate against allowed transitions table"). The table is seeded through `HasData` from one static definition in Domain, so code and data can't drift apart.
- An invalid pair returns **422 listing the valid next statuses** (BR-ST-01). A failed guard returns **422 listing every blocking condition**, not only the first one (BR-ST-03).
- **Closing with open reserves (CC-04)** returns a warning, unless the request includes `confirmOpenReserves: true` and a justification note (the `reason`).
- **Loss-date warning (BR-C-02)** must be acknowledged before Draft → Open; other Warnings don't block (decisions.md B15).
- **Edit lock:** a Closed or Withdrawn claim can't be edited (422 `Claim.Locked`); a Closed claim can only be reopened (decisions.md B14).
- **Reopen** is a single command: Closed → Reopened → Open. It writes two `STATUS_CHANGED` entries plus `CLAIM_REOPENED`.
- **Who may transition (agreed 2026-11-22):** a Handler may perform every transition except Closed → Reopened, which needs Supervisor or Manager. Managers inherit Supervisor rights and Supervisors inherit Handler rights. The rule lives in the `RequiredRole` column of the seeded `ClaimStatusTransitions` rows (Handler on all rows, Supervisor on Closed → Reopened), not in code. The command handler compares it with `ICurrentUser.Role` (from the token) and returns 403 when the role is too low.
- **Assigning a handler:** if no handler is assigned when the claim moves Draft → Open, the acting user is assigned.

### 4.4 Claim number generation (BR-C-04)

A `ClaimNumberSequences` row per (organisation, year). `ClaimNumberGenerator` creates or increments it with one statement:

```sql
MERGE ClaimNumberSequences WITH (HOLDLOCK) AS target
USING (SELECT @org AS OrganizationEntityId, @year AS [Year]) AS source
    ON target.OrganizationEntityId = source.OrganizationEntityId AND target.[Year] = source.[Year]
WHEN MATCHED THEN UPDATE SET LastValue = target.LastValue + 1
WHEN NOT MATCHED THEN INSERT (OrganizationEntityId, [Year], LastValue) VALUES (source.OrganizationEntityId, source.[Year], 1)
OUTPUT inserted.LastValue;
```

`HOLDLOCK` keeps the row, or the gap where a new year's row will go, locked until the transaction ends, so two requests can't take the same number. The statement runs **inside the claim's transaction**: the generator refuses to run outside `IUnitOfWork.ExecuteInTransactionAsync` (decisions.md D14), so a rollback also rolls back the increment, which means **no gaps**. A SQL `SEQUENCE` would be simpler but leaves gaps on rollback and has no per-organisation or per-year scope. The cost is that claim creation is serialised per organisation and year until commit, which is acceptable at FNOL volumes. Soft-deleted claims keep their number, because the counter never goes down.

### 4.5 Reserves, approval and GL posting

```mermaid
sequenceDiagram
    actor U as User
    participant API
    participant RC as ReserveComponent
    participant Q as Hangfire
    participant J as PostGLReserveChangeJob
    U->>API: POST /claims/{id}/reserves
    API->>RC: Submit(amount, type, reason, user)
    alt |amount| ≤ 10k
        RC-->>API: AutoApproved, balance updated
        API->>Q: (after commit) Enqueue(txnId, key)
    else above threshold
        RC-->>API: PendingApproval (no job)
        U->>API: POST .../approve (other user, sufficient role)
        API->>RC: Approve(approver) checks self-approval, role, $10M cap
        API->>Q: (after commit) Enqueue(txnId, key)
    end
    Q->>J: Execute
    J->>J: tx: UPDATE ... SET PostingStatus='Posted' WHERE Id=@id AND IdempotencyKey=@key AND PostingStatus='Pending'
    alt 1 row updated
        J->>J: insert GL_POSTING_SIMULATED audit entry, commit
    else 0 rows
        J->>J: rollback, no-op (already posted)
    end
```

- **Event-sourced balance.** Reserve transactions are inserted, never updated in amount. `ReserveComponent.CurrentAmount` is a cached projection, recalculated as the sum of AutoApproved and Approved transactions whenever one is approved. `PreviousBalance` and `NewBalance` are set at approval time, because other transactions may have been approved since submission.
- **Change sequence.** `ReserveComponent.NextChangeSequence` is incremented inside the aggregate. Its `RowVer` plus the unique index `(ReserveComponentId, ChangeSequence)` guarantee no duplicates under concurrent submissions.
- **Idempotent GL job** (`GlPostingJob` → `PostGlReserveChangeCommand`, BR-R-06). The job's first write is a **conditional update** that only moves a `Pending` transaction to `Posted` (with `PostingJobId` and `PostedAt`); the `GL_POSTING_SIMULATED` entry is added in the same transaction only when that update changed a row. If two runs race, only one updates the row; the other changes nothing and writes nothing. Spec 12.1 says "check whether the key is already Posted, then write"; checking first and writing later would leave a race window, and this avoids it (decisions.md A6). Requiring `Pending` (not just "not Posted") also means a transaction still waiting for approval can never be posted.
- **Job input.** The spec's `ReserveHistoryId`, `ClaimId` and `IdempotencyKey`, plus the tenant and the approving request's correlation id (`GlPostingJobRequest`), because a job has no signed-in user (4.11).
- **Simulated journal** (spec 6.5): an increase is `DR Change in Outstanding Reserves / CR Outstanding Loss Reserves`; a decrease is the opposite entry, always with a positive amount (decisions.md B24). The description reads like the spec's ("…, Amount = 4,000.00 USD."), and `NewValue` holds the key, the job id and both accounts.
- **Failure handling** (spec 12.1). `[AutomaticRetry(Attempts = 10)]`, Hangfire's default policy as the spec asks, with growing delays (about 7 hours in total). When the last attempt fails, the job lands in Failed, and `GlPostingFailureFilter` (an `IApplyStateFilter`) queues a `GlPostingFailureJob`. That job does the same kind of conditional update, from `Pending` to `Failed`, and writes `GL_POSTING_FAILED` with the reason. The filter only queues a job, because Hangfire calls it inside its own state change; the write then runs, and is retried, like any job (decisions.md B23).
- **Retry** (spec 11.3). `POST /api/claims/{id}/reserves/{txnId}/retry-posting` (our addition, backing the UI's retry button) works only on a `Failed` posting (otherwise 422, `Reserve.Posting.NotFailed`). `ReserveComponent.RetryPosting` sets it back to `Pending` and raises `ReserveTransactionPostingRetried`; after the commit the job is queued again with the same key. Any signed-in user of the organisation may retry, because the transaction is already approved and only its posting runs again. Requeuing the failed job from the dashboard does nothing, because the transaction is no longer `Pending`; the endpoint is the way to retry.
- **Recovery** (`GlPostingRecoveryJob`, `*/10 * * * *`). Approved transactions still `Pending` 10 minutes after approval are queued again (4.2).
- **Rules enforced in `ReserveComponent`:**
  - BR-R-01 and B5: an Add is above zero (SubrogationRecoverable may be negative); an Adjust may lower the balance to zero but not below (except SubrogationRecoverable); zero is never a change. Reverse takes the balance to zero and fails at approval if the balance moved since (B20).
  - BR-R-02: authority from the absolute amount; the approver's or rejecter's role must cover it (Supervisor ≤ $100k, Manager above).
  - BR-R-03: self-approval rejected with 422 "Self-approval is not permitted."; the submitter can't reject either, they retract (B19).
  - BR-R-05: an increase that would take the claim's Indemnity + Expense + ALAE total above $10M without the override returns a warning and waits for a Manager, even when small (B18); approval is refused until a Manager sets the override. The balance and the cap are checked again at approval.
  - Spec 6.4: a pending transaction can't be modified, only retracted by its submitter (Cancelled) and submitted again.
  - BR-C-06: no reserves without a linked policy.
  - No submissions or approvals on Closed or Withdrawn claims _(our assumption, B14)_; rejecting and retracting a pending transaction still work there, so it doesn't hang (B21).

### 4.6 SLA monitoring (`SlaMonitoringJob`, cron `*/15 * * * *`)

1. Select claims with Status in (Draft, Open) where `UpdatedAt < now − 48h`, across every organisation (`IJobScanReader`, 4.11).
2. Leave out claims that already have an `SLA_BREACH_DETECTED` entry in the last 24h (one indexed `NOT EXISTS`).
3. Per organisation, send `RecordSlaBreachesCommand` in a scope with that tenant set. It checks each claim again (status, last update, last entry) and writes one entry per remaining claim through `IAuditLogService`, with the spec's description "Claim has not been updated in 48 hours". It makes **no change to the Claim row**. One correlation id ties a run's entries together.

`[DisableConcurrentExecution]` keeps two runs from overlapping (for example a catch-up run when the app wakes), so the 24-hour rule can't be raced. The limits are `ClaimSla.BreachAfter` (48 hours) and `ClaimSla.BreachEntryInterval` (24 hours).

**SLA breach is a derived value, not a stored flag.** Writing a flag would bump `UpdatedAt` and reset the 48-hour clock it measures. Instead, the list and detail queries compute `IsSlaBreached` from status and `UpdatedAt`, so the UI still shows a badge. This also resolves the conflict between the assessment ("flag them") and the spec ("do not change claim status").

### 4.7 Documents

Endpoints (spec 10): `POST /api/claims/{id}/documents` (multipart form: `file`, `documentType`, optional `notes`; 201 with the document and its link), `GET /api/claims/{id}/documents` (newest first, each with a link) and `GET /api/claims/{id}/documents/{documentId}/download-url` (a fresh link for the Download button, so a list loaded more than an hour ago still works). Any signed-in user of the organisation may upload (spec 3: handlers upload documents).

- **Provider.** `IStorageService` (Application) has two implementations in Infrastructure, `AzureBlobStorageService` and `LocalFileSystemStorageService`, chosen by the top-level `StorageProvider` setting (`AzureBlob` | `LocalFileSystem`), the key spec 13 names. The default in `appsettings.json` is `LocalFileSystem`; the deploy sets `AzureBlob` and `AzureBlobStorage__ServiceUri` (decisions.md B25).
- **Path.** Container (or local root folder) `claim-documents`, path `{organizationEntityId}/{claimId}/{documentId}-{safeName}`. Spec 13 gives `{organisationId}/{claimId}/{sanitisedFilename}`; the document id prefix keeps a second file with the same name from overwriting the first (decisions.md B25). `DocumentFileNames` drops any folder part the browser sends (both `/` and `\`), replaces every character outside ASCII letters, digits, `.`, `-` and `_` with `_`, strips leading dots and caps the name at 100 characters, keeping the extension, so a name can't climb out of its folder (BR-D-01). The original name is kept in `DocumentName` for display.
- **Validation** (`UploadClaimDocumentCommandValidator`): a document type; a file of 1 byte to 50 MB; a type on the allowlist (PDF, JPEG, PNG, DOCX, XLSX, TXT, CSV) whose extension belongs to the declared MIME type (`application/vnd.ms-excel` is accepted for `.csv`, as Windows browsers send it, and stored as `text/csv`); and, for the binary types, content that starts with that type's magic bytes (DOCX and XLSX are ZIP packages). Each failure is a 422 on `File`. The action accepts requests up to 51 MB, so a file just over the limit still gets the 422; anything bigger stops at the server with a 400.
- **Upload order** (decisions.md T7): the claim's status is read (not the aggregate: a document is its own aggregate); Closed and Withdrawn claims return 422 `Claim.Locked` (B14). Then the file is written (never overwriting), then the row is saved together with its `DOCUMENT_UPLOADED` audit entry (`RelatedEntityId` = the document). If the save fails, the file is deleted again; a crash between the two can only leave an unreferenced file.
- **Azure downloads** use a **user-delegation SAS, read-only, 1-hour TTL**, signed with a key Azure issues to the App Service managed identity, so no account key exists (Z11). The SAS also sets the response's content type and an `inline` content disposition with the original name, so the browser shows the file in the new tab. The delegation key is fetched for one day and reused for every link, so listing documents doesn't call Azure once per file. Links start five minutes in the past to allow for clock skew.
- **Local downloads** (development and tests only): the link points at `GET /api/local-files/{token}`, mapped only when the local provider is on. The token is the file's path, name and type, signed and time-limited (1 hour) by ASP.NET Core Data Protection, the local stand-in for a SAS. The endpoint is anonymous, like a SAS URL, because a browser opens the link in a new tab without the Bearer token. Here the API does serve the bytes, which spec 13 allows for the fallback ("Return a local URL for download"); in Azure they never pass through the API (BR-D-02).

### 4.8 Authentication and authorisation

- The dev/test token endpoint `POST /api/auth/token` (`{ userName }`, no password) issues a **real signed JWT** (HMAC-SHA256, 8 hours) for the seeded mock users; `GET /api/auth/me` returns the signed-in user. The API validates tokens with the standard `JwtBearer` middleware, with the inbound claim mapping turned off so the short names below are read back as they are.
- Claims carried in the token: `sub`, `name`, `role`, `org`. Infrastructure's `CurrentUser` reads `sub` and `org` for the audit columns, audit entries and tenant filter.
- Every endpoint requires a signed-in user (a fallback policy) unless it is marked `[AllowAnonymous]`; today that is only the token endpoint. Swagger stays open (decisions.md A19).
- Sign-in looks the user up before there is an organisation to filter by, so that one query skips the global query filters and checks soft delete itself (decisions.md A17).
- Settings: `Jwt:Issuer`, `Jwt:Audience`, `Jwt:SigningKey` (at least 32 characters; user secrets locally, an app setting in Azure) and `Jwt:ExpiryMinutes`. They are validated at start-up, so a missing key stops the app instead of failing the first sign-in.
- Policies: `CanApproveReserves` (Supervisor, Manager; approve and reject), `CanSetReserveLimitOverride` (Manager), `CanReopenClaims` (Supervisor, Manager) and `CanViewBackgroundJobs` (Manager; the Hangfire dashboard, 4.11).
- Amount-level authority (supervisor up to $100k) is a **domain** rule, not an endpoint policy, because it depends on the transaction's data.

### 4.9 Error handling

- **Expected failures are values, not exceptions.** Domain methods, validators and handlers return `Result` / `Result<T>`; a failure carries one or more `Error`s, each with a stable `Code` (for example `Claim.ValidationIssue.NotOpen`), a `Description` and an `ErrorType`. Several errors can be returned at once (BR-ST-03). The API maps a failed result to RFC 9457 `ProblemDetails`, in the exact shape from spec 10.4 (`type`, `title`, `status`, `errors`):

  | `ErrorType` | Status |
  | --- | --- |
  | `Validation`, `BusinessRule` | 422 |
  | `NotFound` | 404 |
  | `Forbidden` | 403 |
  | `Conflict` | 409 |

- **Exceptions** are left for guard clauses (a programming error, such as a null argument) and infrastructure failures. An `IExceptionHandler` maps them:

  | Exception | Status |
  | --- | --- |
  | `DbUpdateConcurrencyException` | 409 |
  | anything else | 500, without exposing details |

- The `errors` object groups messages by field: an `Error` with a `Field` (for example `LossDate`, set by `ValidationBehaviour` or by `Error.ForField`) goes under that name, any other error under its `Code` (decisions.md A12).
- A body that MVC can't bind (for example malformed JSON) returns **400** in the same shape, with `type: "BadRequest"` (decisions.md A18). Responses without a body of their own, such as 401 and 403 from the auth middleware, get a standard problem body through `UseStatusCodePages`.
- Every error response includes a `traceId`.
- **Correlation ID:** middleware reads `X-Correlation-ID` or generates one, adds it to the logging scope and exposes it through `ICorrelationContext`; `IAuditLogService` stamps it, with the acting user, on every audit entry in that request (decisions.md A14).
- Logging uses the built-in `ILogger` console provider with scopes on, so every line carries the correlation id (decisions.md A16). App Service collects the console output.

### 4.10 Idempotency-Key header

Spec 10: "All write operations are idempotent where an Idempotency-Key header is provided." A client that times out can send the same request again with the same key and be sure it runs at most once (decisions.md B26).

- **Where.** `IdempotencyFilter`, an MVC resource filter registered for every controller. It acts on POST, PUT, PATCH and DELETE when the header is present; without the header nothing changes. `POST /api/auth/token` changes no state and opts out with `[SkipIdempotency]`. A resource filter runs after authorization (the key belongs to the signed-in user) and before model binding (it can read the body first, and a repeat never reaches the action).
- **Key.** 1 to 200 printable ASCII characters (a UUID is the usual choice); anything else is a 422 under the `Idempotency-Key` field. Keys are scoped per organisation **and user**, so one user is never served another's response.
- **Same request?** A SHA-256 fingerprint of method, path, query and body. A multipart upload is hashed field by field and file by file, because the browser picks a new boundary every time it sends a form.
- **Three phases**, each a short transaction of `IIdempotencyStore` (Persistence `IdempotencyStore`) in its own DI scope and DbContext, separate from the command's Unit of Work:

```mermaid
sequenceDiagram
    participant C as Client
    participant F as IdempotencyFilter
    participant S as IdempotencyStore
    participant A as Controller → MediatR → Unit of Work
    C->>F: POST + Idempotency-Key: k
    F->>S: BeginAsync(k, hash)
    S->>S: INSERT IdempotentRequests (InProgress); unique index (tenant, user, key) WHERE IsDeleted = 0
    alt key already Completed, same hash
        S-->>F: Replay(stored response)
        F-->>C: stored status and body, Idempotent-Replayed: true
    else key InProgress, same hash
        F-->>C: 409
    else same key, different hash
        F-->>C: 422
    else row inserted (this request won)
        F->>A: run the action (its own transaction)
        A-->>F: response, written to a buffer
        alt 2xx
            F->>S: CompleteAsync (store status, content type, Location, body)
        else 4xx, 5xx or exception
            F->>S: ReleaseAsync (soft delete; the key is free again)
        end
        F-->>C: the response
    end
```

- **Why the INSERT and not a read decides.** Two identical requests can both read "no row" at the same moment; under RCSI readers don't even wait for writers. Only one INSERT can pass the unique index; the loser gets SQL error 2601, reads the winner's row and answers 409 or replays it. The read before the insert only saves an exception on ordinary repeats.
- **Why a separate DbContext.** The request's scoped context belongs to the command: on a transient failure the Unit of Work clears its change tracker and runs again (decisions.md A22), which would drop a row added there, and the row would otherwise commit or roll back with the command. A DbContext is also not safe for two operations at once.
- **Why not one transaction around the whole request.** It would hold the row lock for the whole request, and EF Core's retrying execution strategy can't wrap a transaction the caller opened. The price is a small gap: if the process stops after the command commits but before the response is stored, the row stays InProgress and the key answers 409 for good. The command is never run twice; the client checks the claim and uses a new key (decisions.md B26).
- **Release after any failure.** Only 2xx responses are stored. After a 422 the client can correct the body and send it again with the same key. `ReleaseAsync` and `CompleteAsync` ignore the request's cancellation token, so a client that hangs up can't leave a key claimed.
- **Swagger** shows the optional header on every write endpoint (`IdempotencyKeyOperationFilter`), so reviewers can try a repeat from the browser.
- **Retention.** Rows are kept; there is no expiry or clean-up job yet.

### 4.11 Background jobs (Hangfire)

- **Where they run.** Hangfire's server runs inside the API process (`AddHangfireServer`, 2 workers by default, `Hangfire:WorkerCount`). Jobs are stored in the application database, in Hangfire's `HangFire` schema, through `Microsoft.Data.SqlClient` like EF Core, so the managed-identity connection string works in Azure (decisions.md T8).
- **Which jobs.** `GlPostingJob` (fire-and-forget, queued after commit), `GlPostingFailureJob` (queued by the failure filter), and two recurring jobs registered at start-up: `SlaMonitoringJob` (`*/15 * * * *`) and `GlPostingRecoveryJob` (`*/10 * * * *`). Cron times are UTC.
- **Thin job classes.** Each job sets its context and sends one MediatR command (or runs one scan), so the logic is tested like any handler and goes through the same pipeline, Unit of Work and audit log service.
- **Tenant and user in a job** (decisions.md B23). A job has no JWT. It enters its organisation in the scoped `BackgroundJobScope`, which `CurrentUser` falls back to, so the tenant filter and new rows use it; the user is null, so audit entries and modified columns show system work. The correlation id comes from the job's arguments (the approving request) or is new for the run.
- **Cross-tenant scans.** The recurring jobs read across organisations through `IJobScanReader` (Persistence `JobScanReader`), which skips the tenant filter on purpose and checks soft delete itself. Nothing else uses it. Their writes then happen per organisation, with the filter on.
- **Static configuration.** Hangfire keeps its storage, log provider and filters in static configuration, one per process. `HangfireSetup` adds the failure filter only once, so a second host in the same process (the integration tests start several) doesn't record a failure twice.
- **Dashboard.** `/hangfire`, Managers only (4.8). A browser can't send a Bearer header when it opens a page, so the dashboard also accepts the token once as `?access_token=…` and keeps it in an HttpOnly, SameSite=Strict cookie limited to `/hangfire`; the token is validated like any Bearer token.
- **Tests.** The integration tests turn the server off (`Hangfire:ServerEnabled = false`), so jobs stay in the queue. Each test reads the queue, runs the job itself in its own scope, and checks the database: queued only after approval, posted once even with 5 parallel runs, failure after the last retry, retry from the API, recovery, SLA boundaries and the 24-hour rule.

### 4.12 Concurrency: where two requests meet

Many requests run at once in the API process, and the Hangfire workers run alongside them. These are the places where they can collide, and what keeps the data right. Each one has a test that runs the collision in parallel.

| Collision | What stops it | Kind | Test |
| --- | --- | --- | --- |
| Two intakes need a claim number at the same time | `MERGE ... WITH (HOLDLOCK)` on `ClaimNumberSequences`: the first holds a key-range lock until its transaction ends, the second waits and gets the next number; a rollback undoes the increment (4.4) | Pessimistic lock | `Create_ParallelRequests_GetDistinctConsecutiveNumbers` |
| Two approvers approve the same pending transaction | `RowVer` on `ClaimReserveComponents`: the second save finds a changed row version and gets 409 (`DbUpdateConcurrencyException`), or, if it loaded after the first commit, the domain refuses (422) | Optimistic concurrency | `Approve_TwoApproversAtOnce_ExactlyOneApproves` |
| A reserve change and a close on the same claim | Every reserve change "touches" the claim (`ReserveVersion`), so the claim's `RowVer` changes and one of the two saves fails (decisions.md T1) | Optimistic concurrency | Domain and status tests |
| Two GL job runs for the same posting (Hangfire is at-least-once: a retry, the recovery job, a worker that died after finishing) | The first write is `UPDATE ... WHERE PostingStatus = 'Pending'`; only one run changes a row, and only that run writes the audit entry (4.5) | Atomic conditional write | `ExecuteAsync_ParallelRuns_PostOnce` |
| Two identical requests with one Idempotency-Key | Unique filtered index on `IdempotentRequests`; one INSERT wins (4.10) | Unique constraint | `CreateClaim_ParallelRequestsWithSameKey_CreateExactlyOneClaim` |
| The SLA job runs twice in one window | At most one entry per claim per 24 hours, checked again per claim inside the write; Hangfire's recurring jobs don't overlap (4.6) | Re-check inside the write | SLA job tests |

Ground rules behind the table:
- **Check-then-act is a race.** "Read, decide, write" lets two requests both decide on the same stale read. Each guard above makes the decision part of the write itself (a lock, a row version, a `WHERE`, a unique index), so the database settles it.
- **RCSI** (`READ_COMMITTED_SNAPSHOT`, its own migration) lets readers see the last committed version without shared locks, so list and detail queries never wait for writers and writers never wait for readers. It does not stop two writers: that is what the row versions and locks are for.
- **async is not threads.** While a request awaits SQL Server, it holds no thread; the thread goes back to the pool. Concurrency comes from many requests in flight, not from blocked threads, which is why these races happen even on the single small App Service instance.
- **One DbContext per scope, one operation at a time.** A request has one scoped `ClaimsDbContext`; code never runs two queries on it at once (no `Task.WhenAll` over one context). That is why `ValidationBehaviour` runs a request's validators one after another (ai-corrections.md #17). Work that needs its own transaction (the idempotency store, background jobs) gets its own scope.
- **Short transactions.** One command is one transaction (4.2); nothing waits on a user or on HTTP while holding locks. Jobs are queued after the commit so they never see uncommitted data (4.5).

---

## 5. API surface

Routes as in spec section 10 and assessment 3.3. JSON enums are sent and read as names (`"Draft"`, `"Claimant"`). Every write endpoint honours an optional `Idempotency-Key` header (4.10). `GET /api/claims/{id}/audit` pages through the claim's audit log, newest first (decisions.md B27); each entry carries `createdByName`, null for a job (F33). `POST /api/claims` takes the whole intake in one body and returns 201 with the claim detail (decisions.md A25). `PUT /api/claims/{id}/status` takes the spec's `{ targetStatus, reason? }` plus `confirmOpenReserves` for CC-04, and returns 204 (decisions.md B16). `POST /api/claims/{id}/reserves` takes the spec's `{ component, amount, changeReason, transactionType }` (Add when the type is left out, no amount for a Reverse) and, like the adjust `PUT`, returns 201 with `{ transaction, warnings }`; approve, reject, retract and retry-posting return 200 with the transaction; the FNOL body takes an optional `initialReserve: { component, amount }` (decisions.md B22). **Additions** (needed by spec rules, marked in Swagger):

| Route | Why |
| --- | --- |
| `PUT /api/claims/{id}/reserves/{reserveId}` | Assessment's "adjust" endpoint. Creates an `Adjust` transaction (no in-place update). |
| `POST /api/claims/{id}/reserves/{txnId}/retract` | Spec 10.2 |
| `POST /api/claims/{id}/reserves/{txnId}/retry-posting` | Retry button for Failed postings (spec 11.3). Only on a Failed posting; any signed-in user (decisions.md B23). |
| `PUT /api/claims/{id}/policy` | BR-C-06 says reserves are blocked "until a policy is linked", so linking must be possible. Only while no policy is linked (decisions.md B11). |
| `POST /api/claims/{id}/validate` | Spec 5.4 names a "validate endpoint". Runs the intake checks again and returns the claim's issues (decisions.md B12). |
| `POST /api/claims/intake-check` | ⚠ Beyond spec 10. Takes the FNOL body, runs the same intake checks (`IntakeChecks.Evaluate`) without saving, and returns the issues the claim would get, for the warnings dialog before Create Claim (spec 11.2; decisions.md F2). |
| `POST /api/claims/{id}/validation-issues/{issueId}/acknowledge` | Clears an open Warning (BR-C-02). Handler and above (decisions.md D8). |
| `POST /api/claims/{id}/validation-issues/{issueId}/waive` | Overrides an open Critical issue; a reason is required (spec 4.2 "or all waived"). Handler and above (decisions.md D8). |
| `PUT /api/claims/{id}/reserve-limit-override` | BR-R-05 manager override flag |
| `PUT /api/claims/{id}/notes` | Editable notes on the Overview tab (spec 11.3). At most 4000 characters, our limit (decisions.md B13). |
| `GET /api/claims?assignedHandler=` | The dashboard's handler text search (spec 11.1); spec 10.1 lists only `assignedHandlerId`. Matches part of the handler's display name (decisions.md F1). |
| `GET /api/policies/{id}/coverage` | Assessment 3.3.2 |
| `POST /api/auth/token` | Mock login (dev/test) |

---

## 6. Frontend architecture

Angular 22 (the spec asks for 18+) with standalone components, signals and zoneless change detection, Angular Material 22, Reactive Forms and Vitest (decisions.md F11). File names follow the current Angular style guide: `shell.ts` holds class `Shell`, with no `.component` suffix. _Built so far: the app shell, themes, styling tokens, the three lazy routes, the core layer (`api/`, `core/`, `shared/`), the claims dashboard, the FNOL intake form, and the claim detail's header, Overview and Parties tabs; its Reserves, Documents and Audit Log tabs are placeholders._

```
web/claims-ui/
├── proxy.conf.json      dev server: /api → http://localhost:5080 (no CORS needed locally)
├── public/config.json   runtime settings: the API base URL (empty = same origin), read at start-up (F10)
└── src/
    ├── styles.scss      applies the theme, the snackbar styles, page background and minimum width
    ├── styles/
    │   ├── _tokens.scss         fonts, spacing, radii, layout widths, palette seed colours
    │   ├── _colors.scss         neutral light/dark pairs (page, surfaces, text, borders) and the signal colours
    │   │                        (green, amber, red; emitted as --signal-* properties, F18)
    │   ├── _status-colors.scss  claim status badge colours (spec 11.1), also emitted as --status-* CSS properties
    │   ├── _theme-colors.scss   Material 3 palettes generated from the seed colours (ng generate @angular/material:theme-color)
    │   ├── _theme.scss          one Material theme for light and dark, plus surface and component-shape overrides
    │   └── _snackbar.scss       snackbar colours per severity
    └── app/
        ├── app.config.ts        HttpClient with the interceptors, config.json loaded before start
        ├── app.routes.ts        lazy routes: /claims, /claims/new, /claims/:id (spec 11.4)
        ├── api/         typed services, one per resource (claims, reserves, documents, policies, reference data,
        │                auth); the only place HttpClient is used (spec 11). models/ holds the DTOs and enums
        ├── core/
        │   ├── auth/            mock users, AuthService (token in memory), header user menu with the role switcher
        │   ├── config/          AppConfigService: reads config.json, builds API URLs
        │   ├── constants/       route paths, API paths, headers, storage keys, labels, money formats, messages
        │   ├── http/            interceptors: error → snackbar, correlation id, Bearer token; problem-details helpers
        │   ├── layout/          shell (toolbar, user menu, theme toggle)
        │   ├── notifications/   NotificationService: snackbars with a severity
        │   └── theme/           ThemeService
        ├── shared/      status badge, SLA marker, money pipe, confirm dialog (with an optional reason), authority
        │                indicator, forms (applyServerErrors, fieldError), the party form and its fields, the
        │                policy typeahead (F30)
        └── features/
            ├── claims-list/   (lazy) dashboard: filter bar, table, paginator, empty state; claims-list-state.ts maps URL ↔ filters
            ├── fnol-intake/   (lazy) 3-step stepper: fnol-intake-state.ts (the step FormGroups, shared by the steps),
            │                  fnol-intake-form.ts (form factories, validators, the request mapping), one component per step
            └── claim-detail/  (lazy) claim-detail-state.ts (the claim, reloaded after each command), claim-detail-rules.ts
                               (menu, closing checklist, party removal; no Angular), the header, the status dialog,
                               overview-tab/ (notes, validation issues, link policy), parties-tab/,
                               reserves-tab/ (cards, history, reserve-panel/, reserve-rules.ts), documents-tab/
                               (upload, download, document-rules.ts), audit-tab/ (list, paginator, audit-rules.ts)
```

- **Lazy routes:** each feature has its own `<feature>.routes.ts`, loaded with `loadChildren` (spec 11.4). `/claims/new` is declared before `/claims/:id`, so "new" is never read as a claim id.
- **UI rules** (the author's): minimal screens, a light and a dark theme, the spec's colours wherever it names them, and no literal colours or sizes in components (decisions.md F12 to F14).
- **Themes:** one Material 3 theme compiled with `theme-type: color-scheme`, so its colours are CSS `light-dark()` values. `ThemeService` switches by setting `color-scheme` on `<html>`; the first visit follows the operating system and a toggle is remembered in localStorage (F12). The custom primary palette (a muted green; neutral, because the spec names no colour) and warm grey neutrals are generated from the seed colours in `_tokens.scss` (spec 11.4). Material's surfaces are then replaced by the warm neutrals of `_colors.scss`, and buttons, fields and cards get small rounded corners. Titles use a serif font (Source Serif 4), text a sans-serif (Inter), both from Google Fonts.
- **Status colours:** the spec's hues with our shades and a contrasting text colour, the same in both themes (F13).
- **State:** a signal-based store service per feature, with no NgRx. The state is mostly per screen, so NgRx's boilerplate wouldn't pay off.
- **API services:** one injectable service per resource returns typed Observables; components never see URLs or HttpClient (spec 11). Enums are string unions with a list of their values (`ClaimStatuses`), because the API sends enum names. Lookup lists (cause of loss codes, claim statuses, reserve authority) are fetched once and shared with `shareReplay(1)`; a failed request is not kept.
- **Interceptors** (functional, in this order): the error interceptor shows every failed request in a snackbar with a severity (F3, F18) and passes the error on; the correlation-id interceptor gives each request a new `X-Correlation-ID`; the auth interceptor waits for a valid token and adds `Authorization: Bearer …` (spec 11.4).
- **Mock auth** (F4, F17): the handler, supervisor and manager are hard-coded; the header shows the user's name and role and switches user from a menu. Each sign-in gets a real JWT from `POST /api/auth/token`, kept in memory and renewed shortly before it expires. `AuthService.hasRole()` and `userId()` drive the role-dependent buttons (Approve / Reject, Retract).
- **Form errors:** `applyServerErrors` puts 422 messages under the matching form fields and returns the rest for the top of the step (F19).
- **Shared pieces:** the status badge (spec 11.1 colours from the `--status-*` properties), the SLA marker, the party form and its fields component, the policy typeahead and `fieldError` (used by the FNOL form and the claim detail, F30), the `money` pipe (`$12,500.00`), a confirm dialog that can ask for a reason, and the authority indicator (spec 11.2 step 3), which reads the thresholds from `GET /api/reference/reserve-authority` (F16), so the frontend and backend can't disagree on them.
- **Readings for the screens** (decisions.md F1 to F10): handler name filter on the list endpoint (F1), a no-save `intake-check` call for the warnings dialog before Create Claim (F2), API errors in a snackbar from one interceptor plus inline 422 errors (F3), mock users signing in through the real token endpoint (F4), validation issues and Link policy on the Overview tab (F5), transaction type and the manager override in the reserve panel (F6), an SLA breached marker (F7), a fresh download link per click (F8), one Idempotency-Key per FNOL form (F9), and the API address read from `config.json` at start-up (F10).
- **Dashboard** (spec 11.1, decisions.md F1, F7, F21, F22): the filters and the page live in the URL, which is the single source of truth. The form and the paginator only change the URL (`replaceUrl`, so Back leaves the dashboard); each URL change loads its page through `switchMap`, which drops the answer of an older request, so a slow response can't overwrite newer filters. The handler search waits 300 ms after typing (`debounceTime`), and a filter change goes back to page 1. Hand-edited URL values that make no sense (an unknown status, a page size the paginator doesn't offer, a date that doesn't exist) fall back to no filter or the default. Rows open the claim detail by click or Enter; amounts are right-aligned; an empty result shows a message with Clear filters, or Log New Claim when there are no filters. Page sizes, the debounce, column names and texts are constants in `core/constants/claims-list.ts`, and sizes are tokens in `_tokens.scss`.
- **FNOL intake** (spec 11.2; decisions.md F2, F9, F19, F23 to F26, F34): a linear Material stepper with one FormGroup per step, held by `FnolIntakeState`, which the page provides (a new form per visit) and the step components inject. Step 1: the policy typeahead (the first policies are loaded up front, so clicking the field opens the list, F34; then `switchMap` over the typed text after a 300 ms pause, so an older answer can't replace a newer one) with a policy card and the in-force badge, the Unknown Policy toggle (it disables the policy field and the reserve section), date and time pickers, a cause of loss autocomplete filtered in the browser, and the description counter. Step 2: Add Party / Add Risk Object open an inline row (a disabled FormGroup while closed, so the step is invalid only while a row is open); Save copies it into the step's FormArray, shown as cards; amber lines remind about a missing Claimant or risk object without blocking (F23). Step 3: the optional initial reserve with the authority indicator, a review table, and Create Claim, enabled once every step is valid. Create Claim calls `intake-check` first; when it returns issues, the confirm dialog lists them, and only then is the claim created with the form's Idempotency-Key (F9). Success shows the claim number in a snackbar and opens the claim; a 422 puts each message on its field and at the top of its step, and opens the first such step. Control names match the API's field names, so `applyServerErrors` needs only one mapping (`PolicyId` → `policy`). Texts, limits and the step order are in `core/constants/fnol-intake.ts`.
- **Claim detail** (spec 11.3; decisions.md F5, F7, F27 to F29, F31 to F33): the page provides `ClaimDetailState`, which loads the claim through `switchMap` (an older answer can't overwrite a newer one) and is read by the header and the tabs; after each successful command a component calls `reload()`, so status, issues, parties and audit fields always come from the server. The open tab is the `tab` query parameter (`replaceUrl`, like the dashboard); tab contents are lazy (`matTabContent`). The header shows the claim number with a copy button (CDK `Clipboard`), the status badge, the SLA marker, policy and client, loss date and cause, the handler, and Change status: the valid next statuses from the reference endpoint, a move above the user's role shown disabled. Every move opens the status dialog: Withdraw and Reopen need a reason; Close first loads the reserves and shows CC-01 to CC-04, blocked while CC-01 to CC-03 fail, with a confirmation and a justification for open reserves (CC-04). Overview: the loss event, a neutral severity pill, the estimate, Link policy (while none is linked), the validation issues with Acknowledge / Waive / Re-run checks, and the notes (Save only for a changed text, 4000 characters). Parties: a table with role pills, names, contacts and Active / Inactive; Add Party opens the shared party fields inline (422 messages under the fields); Remove asks first and is disabled for the last active Claimant. A Closed or Withdrawn claim shows "Claim is locked" and disables every edit but the status change (B14). The rules that need no Angular (menu, closing checks, reason rule, party removal, tab names) are plain functions in `claim-detail-rules.ts`; texts and limits are in `core/constants/claim-detail.ts`.
- **Reserves, Documents and Audit Log tabs** (spec 11.3; decisions.md F6, F8, F31 to F33): each tab loads its own data with `rxResource` (Angular's signal-based async resource: `params` is a signal computation, `stream` returns the Observable, `reload()` runs it again and a newer request replaces an older one), keeps the old rows faded while it reloads, and after a successful command calls its own `reload()` and the claim's. Reserves: four component cards (Pending in amber), the history with signed amounts in green or red, status and GL posting pills, and per-row Approve / Reject (Supervisor and Manager only; disabled for their own submission and above their tier), Retract (submitter) and Retry (failed posting). Add Reserve is a `MatDialog` docked to the right with its own slide-in animation (`prefers-reduced-motion` turns it off); it gets the tab's injector, so it sees the claim's services, and returns the API's answer, whose warnings (the $10M limit) become warning snackbars; the same limit warning shows live under the authority indicator while the amount would exceed it (`exceedsClaimTotal`, the rule of the backend's `WouldExceedClaimTotal`, with the limit from the reference endpoint). Its amount validator reads the type and component controls, so those are created first. Documents: the file is checked for size and extension, then an inline row takes the type and notes; the upload observable emits progress events and then the response (`reportProgress`, `observe: 'events'`). Download opens a blank tab within the click and sets its address when the fresh link arrives. Audit Log: a paginated list with neutral event pills, the user name ("System" for jobs) and a `routerLink` to the related entity's tab. Rules without Angular (approval and retract checks, the amount rule, the booked amount of a Reverse, the file checks and size format, event labels and related links) are plain functions with tests; texts and limits are in `core/constants/reserves.ts`, `documents.ts` and `audit-log.ts`, sizes in `_tokens.scss`.
- **Tests:** unit tests only, run with `npm run test:ci` (F15): services (URLs, parameters, headers, caching), interceptors, auth, the 422 mapping, the pipe, the authority rule with boundary values, the shared components, the policy typeahead (list before typing, debounce, clear, picked policy), the dashboard (URL ↔ filter mapping with boundary values, the query it sends, its rows, row click and both empty states), the FNOL form (validators with boundary values for the loss date, the description length, the in-force period and the reserve amount; the request it builds; Unknown Policy; 422 messages per step; the check → confirm → create flow), and the claim detail (the closing checks with the CC-04 boundary at 0 / 0.01, the menu by role, the reason rules, last-Claimant protection, the status dialog, notes with the 4000-character boundary, issue actions, add / remove party with a 422, the tab in the URL, the Back link, the approval and retract rules by role and tier, the reserve amount rule at 0 / 0.01 and at 15 whole digits, the claim total warning at $10,000,000 / $10,000,000.01, the reserve buttons by role, the 50 MB boundary and file types, upload progress, the download tab, and the audit entries with their links).

---

## 7. Azure architecture _(Phase 5)_

```mermaid
flowchart LR
    U[Browser] --> SWA[Static Web App Free: Angular]
    U --> APP[App Service F1 Linux: API + Hangfire server]
    APP -. managed identity .-> SQL[(Azure SQL Basic: app schema + HangFire schema)]
    APP -. managed identity .-> BLOB[(Storage Standard LRS: claim-documents)]
    U -. SAS URL .-> BLOB
    GH[GitHub Actions] -. OIDC .-> RG[rg-claimsmodule]
```

Everything except the database stays inside Azure's free tiers (the author's account is a free account; decisions.md Z1 to Z4, Z13). The one-time manual setup is in [`docs/azure-setup.md`](docs/azure-setup.md).

- The Hangfire server runs in-process with the API, with 2 workers. That's the simplest option, and fine for this load. The dashboard is at `/hangfire`, restricted to managers (4.11). Hangfire deletes succeeded jobs after 24 hours, so its tables stay small.
- **App Service F1 has no "Always On"** (decisions.md Z2). The app sleeps after about 20 idle minutes, so recurring jobs run only while it is awake, and a missed recurring job runs once when the app wakes. That is acceptable for an assessment demo, but not for production: there, B1 or higher with Always On keeps the 15-minute SLA check on time. A sleeping API also stops Hangfire from polling the database.
- **Azure SQL Basic** (decisions.md Z13, replacing the free offer of Z3): created by hand in the portal, because template deployments of a SQL server were refused in two regions and the portal offered no free offer. Basic (5 DTU, 2 GB) costs about $5 a month from the free account's credit and never pauses. Because a sleeping API stops Hangfire's polling, F1 still keeps the load low.
- **No Key Vault** (decisions.md Z5): the API's system-assigned managed identity reaches SQL (Entra authentication) and Blob storage (Storage Blob Data Contributor, also used for user-delegation SAS). The JWT signing key is a GitHub environment secret, written to an App Service application setting by the deploy workflow.
- **Deployment** (decisions.md Z6, Z7): Bicep templates and manually triggered GitHub Actions workflows. GitHub signs in through OpenID Connect to an Entra app registration whose roles cover `rg-claimsmodule` only, so no Azure password is stored in GitHub.
- **Templates** (`infra/`): `main.bicep` wires four modules (`sql`, which only references the hand-made server and keeps its firewall rule, `storage`, `static-web-app`, `app-service`) and assigns Storage Blob Data Contributor to the API's managed identity. Globally unique names get a 6-character suffix from `uniqueString(resourceGroup().id, location)`, so every deploy to the same group and region gives the same names; the region is included because Azure keeps a deleted name tied to its old region for a while. The deploy identity is the SQL server's only Entra admin, set when the server was created, which lets the workflow run the migrations and create the API's database user (Z8, Z13). The JWT signing key is a secure parameter, because a deployment replaces the whole app-settings list (Z9). The resources run in Sweden Central, because Germany West Central and North Europe refused new SQL servers for this subscription; the Static Web App sits in East US 2, because West Europe isn't accepting new ones (Z10). Shared-key access to storage is off (Z11).
- **Deploy workflow** (`.github/workflows/deploy.yml`, Z12, Z15), started by every push to `main` (a release) or by hand. Job 1 previews the Bicep changes (what-if) and deploys them. Job 2 builds an EF Core migration bundle, lets the runner's IP through the SQL firewall for that job only, applies the migrations with the deploy identity's Entra sign-in, and creates the API's database user from its managed identity (by SID, so the server needs no directory read permission). Job 3 publishes the API to App Service. Job 4 builds the Angular app, writes `config.json` with the API address from the Bicep output (one build serves every environment, F10), reads the Static Web App's deployment token with the deploy identity (`az staticwebapp secrets list`, masked in the log, so no extra secret is stored) and uploads the built folder with `Azure/static-web-apps-deploy` (`skip_app_build`, so the build is the one `npm run build` makes). A last job prints both URLs. The site's `staticwebapp.config.json` (in `public/`) rewrites unknown paths to `index.html`, because the lazy client-side routes don't exist as files, and serves `config.json` and `index.html` with `no-cache`, so a new deployment shows at once (Z14). Every step can be repeated safely.

---

## 8. Key decisions and tradeoffs

| Decision | Alternative | Why |
| --- | --- | --- |
| Two write aggregates (Claim, ReserveComponent) | One big Claim aggregate | Follows the spec's `RowVer` placement; reserve activity doesn't lock the claim. Cost: the $10M rule needs the claim "touch" (2.1). |
| Repositories for commands, `IQueryable` read context for queries | Repositories everywhere, or Dapper reads | Clear CQRS split; `ProjectTo` gives efficient SQL with little code. |
| Domain events dispatched inside the transaction, jobs after commit | Full transactional outbox | Atomic audit log; a recovery job plus idempotency covers the post-commit gap at a fraction of the outbox's complexity. |
| Counter table for claim numbers | SQL `SEQUENCE` | No gaps; scoped per organisation and year. |
| Conditional update for GL idempotency | Check status, then write | No race window. |
| Idempotency-Key claimed by a unique-index INSERT, stored in its own transactions | Check for the key first; or one transaction around the whole request | The INSERT can't race; separate transactions survive the Unit of Work's retry and hold no lock during the request. Cost: a crash between commit and storing the response leaves the key answering 409 (decisions.md B26). |
| SLA breach derived, not stored | Stored flag | Writing a flag would reset the clock it measures. |
| Result pattern for rule violations (`Result`, `Result<T>`, `Error` with `ErrorType`) | Exceptions mapped to 422 | Failures show in method signatures and can't be silently ignored; several errors can be returned at once (BR-ST-03); no exceptions as control flow. Cost: every caller checks `IsFailure` (decisions.md A7). |
| Shadow properties for cross-cutting columns | Base-class properties | Keeps the domain clean; demonstrates EF features the assessment checks. |
| `Money` value object with currency | Bare `decimal` | Prepares for multi-currency (a likely review question). |

---

## 9. Conflicts between the documents and how we resolved them

**Rule (agreed 2026-11-22): where the two documents conflict, the spec wins.** The spec is the more detailed functional document. Each case is listed below so a reviewer can see the choice.

| Topic | Assessment | Spec | Chosen |
| --- | --- | --- | --- |
| Reserve component types | Indemnity, Expense, Recovery, Litigation | Indemnity, Expense, ALAE, SubrogationRecoverable | **Spec** (more detailed, defines sign rules) |
| SLA job effect | "flags them with SlaBreached status" | "Do not change claim status" | Audit entry + **derived** `IsSlaBreached` (4.6) |
| Adjusting reserves | `PUT .../reserves/{id}` adjusts amount | Insert-only transactions | PUT creates an **Adjust transaction** |
| BR-C-06 meaning | Draft can't go directly to Closed | No policy → warning, reserves blocked | Both are enforced (the state machine already covers the first) |
| Claim with Critical issues | Create fails on invalid data | "Critical: claim stays in Draft" | Field-level rules (future loss date, short description, bad code) → **422, nothing saved**. State-level rules (no claimant) → saved as a Critical **issue** that blocks Open until it is resolved or waived. |
| Document path | — | `{organisationId}/{claimId}/{sanitisedFilename}` (spec 13, BR-D-01) | **Spec, with the document id before the name**, so equal file names don't overwrite each other (decisions.md B25) |
| Tenant column name | `OrganizationEntityId` | `OrganisationId` | **Assessment:** `OrganizationEntityId` (author's choice: matches the FRS convention named in the assessment; the only exception to the rule) |

---

## 10. Open questions

_Resolved:_ the spec wins conflicts (section 9). The one exception is the tenant column, named `OrganizationEntityId` by the author's choice.

1. **Reserve decreases (Adjust with a negative amount): approved 2026-11-22. ⚠ Must be tested, see [section 11](#11-checks-to-verify-with-tests).** BR-R-01 says amount > 0, but an Adjust has to be able to lower a reserve. Decision: Add must be > 0; Adjust may be negative as long as the balance stays ≥ 0 (except SubrogationRecoverable); authority is checked on the absolute amount.
2. **$10M total (BR-R-05): approved 2026-11-22.** Decision: gross total of positive components; SubrogationRecoverable doesn't reduce it.
3. **Who may perform status transitions: approved 2026-11-22.** The spec's role table says supervisors "manage claim status transitions", but the transition table has handlers doing most of them. Decision: handlers can do every transition except Reopen (Supervisor+). Stored in the `ClaimStatusTransitions.RequiredRole` seed data and documented in 4.3.
4. **Initial reserve with an unknown policy at FNOL: approved 2026-11-22. ⚠ Must be checked, see [section 11](#11-checks-to-verify-with-tests).** Decision, following spec 11.2: the **Create Claim** button stays disabled until steps 1 and 2 are valid. When "Unknown Policy" is on, the Initial Reserve section on step 3 is **disabled** (not removed), with a short note: "Link a policy to add a reserve." The API also rejects an initial reserve without a policy with 422 (BR-C-06), so the rule holds even if the UI is bypassed.

---

## 11. Checks to verify with tests

Decisions that rest on our reading of an ambiguous rule. Each one must be covered by automated tests (Phase 3), and confirmed again in the Phase 5 review.

### 11.1 Reserve decreases (section 10, item 1)

| # | Scenario | Expected |
| --- | --- | --- |
| 1 | Add with amount ≤ 0 on Indemnity, Expense or ALAE | 422 "Reserve amount must be greater than zero." |
| 2 | Adjust −5,000 on an Indemnity balance of 20,000 | Accepted; new balance 15,000 after approval |
| 3 | Adjust −25,000 on an Indemnity balance of 20,000 | 422, because the balance would go below zero |
| 4 | Adjust on SubrogationRecoverable taking the balance below zero | Accepted (allowed to be negative) |
| 5 | Adjust −8,000 (absolute value ≤ $10k) | Auto-approved, GL job enqueued |
| 6 | Adjust −50,000 | PendingApproval, supervisor required |
| 7 | Adjust −150,000 | PendingApproval, manager required; a supervisor approval returns 422 |
| 8 | Two decreases pending at once whose sum would go below zero | The second approval returns 422, because the balance is rechecked at approval time |

### 11.2 FNOL step 3 with an unknown policy (section 10, item 4)

| # | Scenario | Expected |
| --- | --- | --- |
| 1 | Step 1 or step 2 invalid | Create Claim button disabled |
| 2 | Steps 1 and 2 valid | Create Claim button enabled |
| 3 | "Unknown Policy" on | Initial Reserve section visible but disabled, with the note "Link a policy to add a reserve." |
| 4 | Policy selected after toggling Unknown Policy off | Initial Reserve section enabled again |
| 5 | `POST /api/claims` with an initial reserve and no policy (UI bypassed) | 422, nothing saved |
| 6 | Review the note's wording and placement in the real UI (Phase 4) | Agreed with the author |

