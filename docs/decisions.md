# Decision log

Every design choice made so far, one line each, so they are easy to find before the review. Details live in `ARCHITECTURE.md` (the "Where" column). Cases where the AI's output was wrong are in [`ai-corrections.md`](ai-corrections.md).

**Labels**
- **Decision**: picks one of several reasonable options, or settles an ambiguity in the task documents.
- **Tradeoff**: a choice that buys something at a known cost; the cost is named.
- **Refinement**: an earlier plan adjusted once the details were worked out.

## Process and conventions

| # | Label | Topic | Choice | Why | Where |
| --- | --- | --- | --- | --- | --- |
| P1 | Decision | Document conflicts | The candidate spec wins over the assessment. | The spec is the more detailed functional document. | ARCHITECTURE 9 |
| P2 | Decision | Tenant column name | `OrganizationEntityId` (assessment), not `OrganisationId` (spec). The only exception to P1. | Matches the FRS convention the assessment names. | ARCHITECTURE 9 |
| P3 | Decision | Code style | Microsoft .NET conventions and architecture guides; the task documents win where they differ. | A recognised baseline a reviewer can check against. | CLAUDE.md |
| P4 | Decision | Table names | Plural table names as in the spec (`Claims`, `LossEvents`); singular C# entities (`Claim`). | Spec examples win over Microsoft's singular-table habit. | CLAUDE.md |
| P5 | Decision | Branching | `dev` integration branch, one squashed commit per PR, `dev` → `main` as a separate stage. | Clean linear history, one reviewable unit per phase. | CLAUDE.md |
| P6 | Refinement | Private field naming | Private instance fields and private static mutable fields use `_camelCase` (`_parties`, `_counter`). Constants and `static readonly` fields stay PascalCase. Enforced by `.editorconfig` naming rules (IDE1006). | Microsoft's C# naming guide and Rider's defaults. | Code |
| P7 | Tradeoff | `Error` type name | Keep `Error` and suppress CA1716 on that type only. | C#-only solution; `Error` is the usual Result-pattern name, and the keyword clash is VB.NET only. | Code |

## Architecture

| # | Label | Topic | Choice | Why | Where |
| --- | --- | --- | --- | --- | --- |
| A1 | Tradeoff | Aggregates | Two write aggregates (Claim, ReserveComponent) instead of one large Claim. | Follows the spec's `RowVer` placement; reserve activity doesn't lock the claim. Cost: the $10M rule needs the claim "touch" (A2). | ARCHITECTURE 2.1, 8 |
| A2 | Refinement | $10M cap across components | Every reserve change raises `Claim.ReserveVersion` (widened from approvals only, see T1), so concurrent approvals on one claim conflict (409). | Cheaper than locking; easy to explain. | ARCHITECTURE 2.1, T1 |
| A3 | Tradeoff | CQRS read side | Repositories for commands; `IReadDbContext` + `ProjectTo` for queries. | Clear split and efficient SQL. Cost: two access styles to learn. | ARCHITECTURE 4.1, 8 |
| A4 | Tradeoff | Domain events and jobs | Events dispatched inside the transaction; GL jobs enqueued after commit, plus a recovery job. | Atomic audit log at a fraction of a full outbox. Cost: a short gap after commit, covered by the recovery job and idempotency. | ARCHITECTURE 4.2, 8 |
| A5 | Tradeoff | Claim numbers | Counter table updated inside the claim's transaction, not a SQL `SEQUENCE`. | No gaps, scoped per organisation and year. Cost: claim creation is serialised per organisation and year. | ARCHITECTURE 4.4 |
| A6 | Decision | GL idempotency | Conditional update (`WHERE PostingStatus <> 'Posted'`) as the job's first write. | No race window between check and write. | ARCHITECTURE 4.5 |
| A7 | Refinement | Expected failures | Result pattern (`Result`, `Result<T>`, `Error` with an `ErrorType`) replaces "exceptions mapped to 422" (author's call). Exceptions remain only for programming errors (guards) and infrastructure failures (database, storage, concurrency → 409). | Failures show in method signatures and can't be silently ignored; several errors can be returned at once (BR-ST-03); no exceptions as control flow. Cost: every caller checks `IsFailure`. | Domain `Common/Results`, `ClaimErrors`, `ReserveErrors` |
| A8 | Tradeoff | Cross-cutting columns | EF shadow properties added by one model loop. | Clean domain classes; shows EF features. Cost: queries use `EF.Property<T>` for them. | ARCHITECTURE 3 |
| A9 | Decision | Status transition table | Allowed pairs and roles stored in seeded `ClaimStatusTransitions`, generated from one list in Domain. | Assessment asks for a transitions table; one source stops code and data drifting. | ARCHITECTURE 4.3 |
| A10 | Decision | Auth | Dev/test token endpoint issuing real signed JWTs for seeded mock users. | Standard `JwtBearer` validation, no fake middleware. | ARCHITECTURE 4.8 |

## Business rule readings

| # | Label | Topic | Choice | Why | Where |
| --- | --- | --- | --- | --- | --- |
| B1 | Decision | Reserve component types | Indemnity, Expense, ALAE, SubrogationRecoverable (spec). | P1; the spec defines sign rules for them. | ARCHITECTURE 9 |
| B2 | Decision | SLA job effect | Audit entry only; "SLA breached" derived in queries; claim status unchanged. | A stored flag would reset `UpdatedAt`, the clock it measures. | ARCHITECTURE 4.6 |
| B3 | Decision | Adjusting reserves | The assessment's `PUT .../reserves/{id}` creates an Adjust transaction. | Reserves are insert-only (spec). | ARCHITECTURE 5, 9 |
| B4 | Decision | Critical issues at intake | Field errors → 422, nothing saved; state issues (no claimant) → stored Critical issue blocking Open. | Reconciles "create fails" (assessment) with "stays in Draft" (spec). | ARCHITECTURE 9 |
| B5 | Decision | Reserve decreases | Add > 0; Adjust may be negative while the balance stays ≥ 0 (except SubrogationRecoverable); authority on the absolute amount. Must be tested. | BR-R-01 says > 0, but a reserve must be able to go down. | ARCHITECTURE 10.1, 11.1 |
| B6 | Decision | $10M total | Gross total of positive components; SubrogationRecoverable doesn't reduce it. | Conservative reading of BR-R-05. | ARCHITECTURE 10.2 |
| B7 | Decision | Who may transition | Handlers do every transition except Closed → Reopened (Supervisor+). | Spec role table vs transition table disagree; this follows the transition table. | ARCHITECTURE 4.3, 10.3 |
| B8 | Decision | Unknown policy at FNOL | Initial Reserve section disabled with a note; API also rejects it with 422. Must be tested. | BR-C-06 blocks reserves without a policy, even if the UI is bypassed. | ARCHITECTURE 10.4, 11.2 |
| B9 | Decision | Withdrawal reason | Stored in `Claims.ClosureReason`, shared with the closure reason. | Both are terminal reasons; the spec has only one column. | Domain `Claim.ClosureReason` |
| B10 | Decision | `PostingStatus.NotApplicable` | Added to the spec's posting statuses for pending, rejected and cancelled transactions. | Never mistaken for "waiting to post". | ARCHITECTURE 2.4 |

## Domain model (database schema phase)

| # | Label | Topic | Choice | Why | Where |
| --- | --- | --- | --- | --- | --- |
| D1 | Tradeoff | Primary keys | The domain assigns sequential GUIDs (`SequentialGuid`) at creation; columns keep `DEFAULT NEWSEQUENTIALID()`. | Audit entries and events need the id before the insert. Cost: the database default only serves SQL-inserted rows. | Domain `Common/SequentialGuid.cs` |
| D2 | Decision | Key naming | C# property `Id`, mapped to the spec's column names (`ClaimId`, `ReserveHistoryId`…). | Microsoft naming in C#, spec naming in the database. | Persistence configurations |
| D3 | Refinement | Money storage | Amounts are decimal columns with one currency column per row; `Money` is used in the domain's methods only. Replaces "Money as an EF complex property". | EF Core 9 complex types can't be nullable, and three amounts per reserve row would mean three currency columns. | Domain `LossEvent`, `ReserveTransaction`, `ReserveComponent` |
| D4 | Refinement | `RowVer` | A shadow property, like the other cross-cutting columns. | The domain never reads it. | Persistence |
| D5 | Refinement | `ClaimNumberSequence` | Moved from Domain to Persistence. | A storage counter only; the domain has the `ClaimNumber` value object. | Persistence |
| D6 | Decision | `Policy.CoverageTypes` | JSON array via an EF Core primitive collection. | Queryable, no extra table. | Domain `Policy` |
| D7 | Decision | Audit `CreatedAt` | A business property on `ClaimAuditLogEntry`, so the shared shadow `CreatedAt` isn't added twice. | It is shown on the audit tab. | Domain `ClaimAuditLogEntry` |
| D8 | Refinement | Validation issue entity | `ClaimValidationIssue` (Open / Acknowledged / Resolved / Waived). Warnings are acknowledged (BR-C-02); Critical issues are waived with a required reason (spec 4.2 "or all waived"); Handler and above may do both. | BR-C-02 and CC-02 need issues stored with a status; a separate status keeps the audit trail clear; Handlers can close claims, so they can waive. | Domain `ClaimValidationIssue` |
| D9 | Decision | Role hierarchy | `UserRole` values ordered Handler < Supervisor < Manager; a check is `role >= required`. | Higher roles inherit lower rights in one comparison. | Domain `UserRole` |
| D10 | Decision | Workflow methods | Status transitions and the reserve submit/approve/reject/retract flow are added with the backend commands, not in this phase. | This phase delivers the schema; each rule arrives with its tests. | Domain `Claim`, `ReserveComponent` |
| D11 | Decision | Enum folders | Enums sit in an `Enums` subfolder of their feature (`Reserves/Enums`), with the namespace following the folder (`ClaimsModule.Domain.Reserves.Enums`). Other types stay in the feature folder. | Author's choice for navigation; matching namespace and folder follows Microsoft's convention (IDE0130). Cost: files using enums need one more `using`. | Domain `*/Enums` |

## Transactions (ACID)

| # | Label | Topic | Choice | Why | Where |
| --- | --- | --- | --- | --- | --- |
| T1 | Refinement | Reserve change vs claim close (isolation) | Every reserve change (submit, approve, reject, retract) calls `Claim.RecordReserveChange()`, bumping `ReserveVersion` and the claim's `RowVer`. | Without it a close and a submit could run at once and both pass, leaving a Closed claim with a pending reserve (CC-01). | Domain `Claim.RecordReserveChange` |
| T2 | Decision | Atomicity | One command = one database transaction: aggregate, audit entries (domain events) and claim-number increment are saved together, inside `ExecutionStrategy`. | Audit log can never disagree with the data it describes. | ARCHITECTURE 4.2 |
| T3 | Tradeoff | Work outside the transaction | GL job enqueue happens after commit; idempotent job plus recovery job. | Avoids a job running for a rolled-back change. Cost: a short gap after commit, closed by the recovery job. | ARCHITECTURE 4.2, 4.5 |
| T4 | Decision | Consistency backstop | CHECK constraints mirror the domain rules: balances ≥ 0 except SubrogationRecoverable, `ChangeSequence ≥ 1`, `FileSizeBytes > 0`, policy dates in order, 3-letter currency, enum columns limited to their values. | A bug or a manual SQL fix can't store an impossible row. | Persistence configurations |
| T5 | Decision | Append-only audit log | A database trigger rejects UPDATE and DELETE on `ClaimAuditLog`; the soft delete interceptor skips it. | BR-A-01 holds even outside the application. | Persistence migration |
| T6 | Decision | Read isolation | `READ_COMMITTED_SNAPSHOT ON` (default in Azure SQL, set explicitly for SQL Server). | Reads don't block writes; writes still use optimistic concurrency and the counter lock. | Persistence migration |
| T7 | Tradeoff | Document upload | Blob first, then the row; delete the blob if the save fails. | Blob storage can't join a SQL transaction. Cost: a crash between the two can leave an orphan blob (harmless, unreferenced). | Backend upload command |
| T8 | Decision | Durability | Standard SQL Server / Azure SQL commit (delayed durability off); Hangfire jobs stored in the same database. | A committed change and its queued job survive a restart. | ARCHITECTURE 7 |
