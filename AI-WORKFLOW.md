# AI Workflow Report

How this Claims module was built with AI assistance: the tools, how the work was organised, representative prompts, where the AI was wrong and how it was corrected, and an honest view of where AI helped most.

The full log of AI mistakes is in [`docs/ai-corrections.md`](docs/ai-corrections.md) (25 cases), and every design choice is in [`docs/decisions.md`](docs/decisions.md).

---

## 1. Tools

| Tool | Used for |
| --- | --- |
| **Claude Code** (in a claude.ai project) | Requirements analysis, architecture, all code, tests, Bicep and workflows, documentation, code explanations |
| **Claude Code cloud environment** | Builds and test runs (.NET 9 SDK and SQL Server 2022 in Docker), so work continued while my PC was off |
| **Remote Control** (Claude Code on my PC) | Early builds and tests in my local repository, before the cloud environment was set up |
| **GitHub Actions** | CI on every pull request (build with warnings as errors, all .NET tests, Angular lint, format, tests and build) as the independent check of AI output |
| **JetBrains Rider, Visual Studio, VS Code** | My own review of every change, local runs, manual testing in the browser and Swagger |

## 2. How the workflow was structured

### Context loading

The AI never worked from a single prompt. Each session started from the same written context:

- **The task documents.** Both documents were read once at the start. The requirements were then written into repository files, so later sessions worked from those and didn't re-interpret the originals each time.
- **`CLAUDE.md`**: the working rules (never act on its own, one step per branch and PR, squash before PR), the mandatory stack and layers, data conventions, key business rules and the resolved conflicts between the two documents.
- **`ARCHITECTURE.md`**: the design, written and approved before any code (aggregates, CQRS flow, transactions, Hangfire idempotency, Azure).
- **`docs/decisions.md`**: every decision with its reason, so a new session could not silently undo one.
- **`docs/ai-corrections.md`**: AI mistakes, recorded as soon as they were found.
- **Project memory**: my standing preferences (for example "spec data sets are the minimum", "no magic numbers", "mark every reading that conflicts with the spec").

### Prompt sequencing

I followed the assessment's five suggested phases: architecture and design, database schema, backend, frontend, then review and deployment. Each phase was split into small steps. The backend had ten steps and the frontend seven. Each step was one branch and one pull request, in a fresh conversation thread, so the context stayed small and focused.

Each step ran the same loop:

1. **Plan first, no code.** The AI proposed what it would build and listed its *readings*: places where the spec is silent or ambiguous. It marked any reading that conflicts with the spec with ⚠.
2. **I approved or changed the readings.** The final ones went into `decisions.md`.
3. **Build and test.** The AI wrote the code and tests, then ran the full build (0 warnings) and every test project.
4. **WIP pull request.** I reviewed the diff in Rider or VS Code, ran the app locally, and asked "why" about anything unclear.
5. **Docs audit**, then a squash into one commit on my OK, and the merge.

### Iteration

Corrections came from four sources, in this order of value:

1. My review questions on plans and diffs.
2. My manual testing in the browser, in Swagger and on Azure.
3. Tests and CI.
4. Deliberate review passes I asked for, such as the ACID review, the backend review against the spec, and the final spec check.

## 3. Representative prompts

These are five of my real prompts, lightly trimmed, with their purpose and what came out of them.

### Prompt 1: domain tests that follow the spec, not the code

> Now, start writing tests for existing logic in domain. You must follow business rules that are defined either by the spec file or our decisions. The most important part: it doesn't matter if tests fail or succeed, the business rule inside test methods must comply with the spec file. Include boundary value analysis, for example BR-R-05: several tests with a random correct value, a random failing value and boundary values like 10.000.000 and 10.000.001. Tests for a method must be grouped by region and named like "AddParty tests". After you are done, list me briefly "test method name - business rules tested" so I can check and compare manually.

**Purpose:** stop the AI from writing tests that confirm whatever the code does. **Result:** 149 domain tests in the first pass, now 752. The rule-by-rule list I asked for is how I found the wrong waiver rule (correction 1 below) and a test set that used only 2 of the spec's 5 policies (#4).

### Prompt 2: transactions must follow ACID

> Make sure transactions follow or will follow ACID principles.

**Purpose:** make the AI review its own design for consistency and isolation before any persistence code existed. **Result:** a review that found a real race condition (correction 2) and added CHECK constraints that mirror the domain rules, an append-only trigger on the audit log, read committed snapshot isolation and one transaction per command.

### Prompt 3: decomposing the backend with traceable spec references

> Let's proceed with the backend and finish it. I want you to decompose it so we can go step by step and everything will be checked properly. Also, from now on, briefly note things related to the spec's rules: for example, if you created a controller method, add a "link" in brackets that tells which business rules it implements, in the form "(spec s.1 r.1-10)".

**Purpose:** keep every piece of backend code traceable to a requirement, and keep steps small enough to review. **Result:** a ten-step backend plan. Every report tied code to spec sections, which made gaps visible. The backend review later found the missing audit-log endpoint because of these references.

### Prompt 4: frontend rules before any frontend code

> Before starting to write the code, let's set some rules: the UI must be as minimalistic as possible, have a light and a dark theme, and strictly follow the colours from the spec where it has them. Store constants, colours and styling variables in separate files, so it will be easier to make changes. The frontend must strictly follow the spec. We will be working step by step, like you planned.

**Purpose:** fix the design constraints up front, so seven frontend steps produce one consistent app instead of seven styles. **Result:** design tokens in `src/styles/`, TypeScript constants in `core/constants`, the spec's status colours, and both themes. The rules went into `CLAUDE.md` so every later step followed them.

### Prompt 5: learning concurrency while building it

> Go on, and while working, I want you to teach me things related to multithreading, because the assessment's section 5.2 phase 3 says that it is a good area to test your reasoning.

**Purpose:** I must explain the concurrency design live, so I asked the AI to explain each mechanism as it built it. Generating it without explanation wasn't enough. **Result:**
- Short lessons tied to this code: check-then-act races, unique-index arbitration, optimistic versus pessimistic locking, one DbContext per operation, and async without threads.
- Parallel integration tests that fire real concurrent requests at SQL Server.
- A concurrency map in `ARCHITECTURE.md` section 4.12.
- A latent bug, found while applying these lessons: validators ran in parallel on one DbContext ([ai-corrections](docs/ai-corrections.md) #17).

## 4. What was AI-generated and what was designed or refined by me

**AI-generated, reviewed by me:** nearly all the code: entities, EF Core configurations and migrations, commands, queries, validators, AutoMapper profiles, controllers, Hangfire jobs, Angular components and services, Bicep templates, GitHub Actions workflows, about 1,300 .NET tests and about 335 frontend tests. The first drafts of `ARCHITECTURE.md`, `README.md` and the decision log came from the AI too.

**My decisions** (each is recorded in `decisions.md`):
- **Conflict rules:** the spec wins every conflict with the assessment. The one exception is the tenant column, `OrganizationEntityId`, which I chose.
- **Working method:** step-by-step delivery with my approval at each step, one squashed commit per pull request, and `dev` → `main` as the release (a push to `main` deploys).
- **Standing quality rules:** ACID transactions, spec data sets as the minimum, boundary value tests grouped by method, no magic numbers, `_camelCase` private fields, and enums in `Enums` folders.
- **Design choices:**
  - the Result pattern for expected failures;
  - a public `Result` failure constructor instead of an extra factory class;
  - critical validation issues can be waived;
  - a server-side intake check, so the warning dialog shows exactly what the server records;
  - an optional Idempotency-Key, as the spec words it.
- **Azure:** the setup within free-tier limits, and creating the SQL server by hand after the template deploys failed.
- **UI:** a minimal design with a muted green accent, both themes, templates always in separate `.html` files, and the policy list opening on click.

**Refined by me after AI output:** the business rules in corrections 1 to 5 below, plus smaller cases:
- named constants instead of literal limits;
- the README contradicting where the JWT key is stored;
- inline templates;
- a missing NuGet cache in CI;
- internal planning words in pull request descriptions.

## 5. Where the AI was wrong, and how I corrected it

Five cases I caught myself, chosen for their impact. Each links to its entry in [`docs/ai-corrections.md`](docs/ai-corrections.md).

### Correction 1: critical validation issues could never be waived (core workflow blocked)

- **What the AI did:** the domain rejected waiving a Critical validation issue, and a unit test locked that behaviour in.
- **Why it was wrong:** the spec's Draft → Open rule says "No critical validation issues remain (or all waived)". With the AI's rule, a claim with a Critical issue that can't be fixed could never be opened, which blocks the core claim lifecycle.
- **How I caught it:** while checking the test list against the spec, I wrote: *"Following spec, critical issue should be waivable; handler can waive because handlers can close claims."*
- **Fix:** a separate `Waived` status with a required reason and its own audit event. Warnings are still acknowledged, and the test now asserts the spec's rule. ([#5](docs/ai-corrections.md))

### Correction 2: closing a claim and submitting a reserve could both succeed (concurrency)

- **What the AI did:** to protect the $10M cap, the design touched the claim's concurrency token only when a reserve was approved.
- **Why it was wrong:** closing a claim requires "no pending reserves", but submitting a reserve didn't touch the claim. A close and a submit at the same moment could both pass, leaving a Closed claim with a pending reserve.
- **How I caught it:** my ACID prompt (prompt 2) asked the AI to review isolation, and the review exposed it.
- **Fix:** every reserve change bumps the claim's version through `Claim.RecordReserveChange()`, so one of the two requests fails with a concurrency conflict. A parallel integration test proves it. ([#3](docs/ai-corrections.md))

### Correction 3: the Azure plan assumed regions the subscription could not use (deployment)

- **What the AI did:** the plan put every resource in Germany West Central and the Static Web App in West Europe, and the Bicep templates created the SQL server themselves.
- **Why it was wrong:** this free subscription may not create SQL servers in Germany West Central or North Europe, or Static Web Apps in West Europe. The first deploys failed one after another. After a region move they failed again, because Azure keeps a deleted SQL server's name tied to its old region.
- **How I caught it:** I ran the deploys and read the errors myself. I then decided to stop retrying regions: *"I create SQL manually, and all other resources will be created from the Bicep file."*
- **Fix:** I created the SQL server by hand in Sweden Central, where the portal shows which regions the subscription may use. The templates reference it, the Static Web App moved to East US 2, and resource names now include the region. ([#7, #8](docs/ai-corrections.md))

### Correction 4: AI-invented details that conflicted with the spec (configuration and retries)

- **What the AI did:** it named the storage setting `Storage:Provider` and planned the GL job with 5 automatic retries. Neither came from the spec.
- **Why it was wrong:** the spec names the setting `StorageProvider` and asks for Hangfire's default retry policy, which is 10 attempts. The wrong setting name had already reached the Bicep app settings, so it would have shipped to Azure.
- **How I caught it:** before approving each plan, I asked *"Is there any conflict with the spec?"* Both deviations came out of that question.
- **Fix:** the spec's names and values are used everywhere. I also made it a standing rule that every plan marks readings that conflict with the spec. ([#13, #15](docs/ai-corrections.md))

### Correction 5: no warning in the UI for the $10M claim limit (business rule hidden from the user)

- **What the AI did:** the Add Reserve panel showed who must approve as you type, but nothing about the claim's total reserve limit.
- **Why it was wrong:** the spec requires the warning "Total reserves will exceed $10,000,000. Manager override required." The API returned it, but the panel never showed it. Amounts too large for the database only surfaced as a 422 after submitting.
- **How I caught it:** manual testing. I entered a $30,000,000,000,000 reserve and saw no hint.
- **Fix:** the panel shows the spec's warning live, using the same rules as the API: only increases on Indemnity, Expense and ALAE count; exactly $10M doesn't warn but one cent more does; and the warning disappears once a Manager sets the override. The panel also rejects amounts the database can't store before sending them. Unit tests cover the boundaries. ([#25](docs/ai-corrections.md))

## 6. Honest assessment

**Where AI helped most**
- **Volume with consistency.** About 1,600 tests, five layers, seven Angular screens and the Bicep and workflow files, all following one set of conventions. Writing these by hand would have taken several times longer.
- **Reasoning about concurrency and transactions.** Once asked, the AI explained races, isolation levels and idempotency clearly, and wrote parallel tests that prove the guarantees. Together with prompt 5, this was the most valuable part for me as a learning tool.
- **Turning the spec into a checklist.** The AI mapped spec rules to code and tests, which made gaps visible: the missing audit endpoint, the audit-log permissions and the GL job name.
- **Infrastructure and CI.** Bicep, OIDC sign-in to Azure and the GitHub Actions workflows came together much faster than doing it alone.

**Where it needed the closest checking**
- **Business rules.** The AI fills gaps confidently. Each of my five corrections is a place where it chose a plausible rule or name instead of reading the spec.
- **Environment facts.** It can't know which Azure regions a subscription allows, and it invented a GitHub Action input that doesn't exist (#23).
- **Tests that agree with the code instead of the spec.** That is why prompt 1 says the rule in the test must follow the spec whether the test passes or fails.

**What I would keep doing:** plan first with marked readings, small reviewed steps, a written decision log, and asking "does this conflict with the spec?" before every build.

## 7. AI interaction history

The AI conversation history is provided separately with the submission. During the live review I'll walk through it: what context was loaded, how the prompts evolved, and where the AI was corrected.
