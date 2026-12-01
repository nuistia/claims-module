# Azure setup (one-time, manual)

These steps are done once, by hand, before the first deployment. Everything else (App Service, storage account and Static Web App) is created by the Bicep templates through a manually triggered GitHub Actions workflow. The deploy identity can only change one resource group, so the steps below cover what it is not allowed to do itself.

All of it fits an Azure free account. When the portal offers Microsoft Defender, geo-redundant backups or a paid plan, decline it.

## Values used

| Item | Value |
| --- | --- |
| Region | Sweden Central for the resources (Static Web App: East US 2). The resource group itself was created in Germany West Central; a group's region only holds its metadata. |
| Resource group | `rg-claimsmodule` |
| Budget | `budget-claimsmodule`, $1 a month, subscription scope |
| Deploy identity (app registration) | `github-claimsmodule-deploy` |
| GitHub environment | `production` |
| GitHub repository | `nuistia/claims-module` (owner id `102611362`, repository id `1468013005`) |

## 1. Azure portal

1. **Register the resource providers.** Subscriptions › your subscription › Resource providers: register `Microsoft.Web`, `Microsoft.Sql` and `Microsoft.Storage`. A new subscription often has them unregistered, and the deploy identity can't register them because its access ends at the resource group.
2. **Create the resource group** `rg-claimsmodule` (any region; ours is in Germany West Central). The templates choose the resources' regions.
3. **Create the budget alert.** Cost Management › Budgets › Add: name `budget-claimsmodule`, monthly, $1, with an e-mail alert at 100% of actual cost. The subscription scope covers everything on the account; to cover only the resource group, create it from the resource group's own Cost Management › Budgets page.
4. **Create the deploy identity.** Microsoft Entra ID › App registrations › New registration: name `github-claimsmodule-deploy`, single tenant, no redirect URI. Note the **Application (client) ID** and the **Directory (tenant) ID**.
5. **Add a federated credential.** In the app registration: Certificates & secrets › Federated credentials › Add credential › scenario "GitHub Actions deploying Azure resources":
   - Organization `nuistia`, repository `claims-module`
   - Entity type **Environment**, environment name `production`
   - The portal builds the subject identifier from the owner and repository ids: `repo:nuistia@102611362/claims-module@1468013005:environment:production`. Ids don't change when a repository or account is renamed, so a new repository with the same name can't reuse the credential.
   - The subject must match exactly what GitHub puts in the token of a job that runs in the `production` environment. If the first deployment fails to sign in with "No matching federated identity record found", the error shows the subject GitHub sent: add a second federated credential with that subject.

   No client secret is created: GitHub proves who it is with a short-lived token for each run.
6. **Grant access to the resource group only.** `rg-claimsmodule` › Access control (IAM) › Add role assignment, both for `github-claimsmodule-deploy`:
   - **Contributor**: creates and updates the resources.
   - **Role Based Access Control Administrator**, with the condition "Allow user to only assign selected roles" limited to **Storage Blob Data Contributor**: lets the deployment give the API's managed identity access to Blob storage, and nothing else.
7. Note the **Subscription ID** (Subscriptions page).
8. **Create the SQL server and database** (Create a resource › SQL Database). The template only references them, because Azure refused template-created SQL servers for this subscription in Germany West Central and North Europe.
   - Server `sql-claimsmodule-db-server` in **Sweden Central** (the first region the portal accepted), resource group `rg-claimsmodule`.
   - Authentication: **Microsoft Entra-only**, admin **`github-claimsmodule-deploy`** (the app registration, so the deploy workflow can run the migrations).
   - Networking: public endpoint, "Allow Azure services and resources to access this server" **Yes**. No Microsoft Defender for SQL.
   - Database `sql-claimsmodule-db`, **Basic** tier, locally-redundant backups. (Use the free offer instead if the portal shows "Apply offer".)
   - If the server name or region ever changes, update `infra/main.bicepparam`.

## 2. GitHub

9. Repository › Settings › Environments › New environment `production`.
10. Under the environment's **Environment variables**, add:

   | Name | Value |
   | --- | --- |
   | `AZURE_CLIENT_ID` | Application (client) ID from step 4 |
   | `AZURE_TENANT_ID` | Directory (tenant) ID from step 4 |
   | `AZURE_SUBSCRIPTION_ID` | Subscription ID from step 7 |

   They are identifiers, not secrets, so variables are enough.
11. Under **Environment secrets**, add `JWT_SIGNING_KEY`: a random value of at least 32 characters that signs the mock users' tokens. Generate one with `openssl rand -base64 48`, or in PowerShell with `[Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(48))`. Nobody can read it back after saving; to change it, overwrite it and run the deploy again.

## 3. First deployment

12. Repository › Actions › **Deploy** › Run workflow (pick `dev`, or the branch being tested). After this first run, every push to `main` deploys by itself, so the release PR from `dev` is the deploy; the button stays for a redeploy or a test from another branch.
13. The first run creates every resource and takes about 7 minutes. The frontend is built and uploaded to the Static Web App in the same run (no token to copy: the workflow reads it with the deploy identity). Its log shows the API and frontend URLs at the end.
14. If the sign-in to Azure fails with "No matching federated identity record found", add a second federated credential with the subject shown in the error (step 5).

### After the first deployment

1. The run's last job prints the API and frontend URLs; they are also in the README.
2. Open the frontend (the first request can take about a minute while the API wakes up) and check: switch the user in the header menu, open a claim and refresh the page, and upload a document and download it.
3. Swagger is at `<API URL>/swagger`; get a token from `POST /api/auth/token` with `{ "userName": "manager" }`.

## Free-tier limits to keep in mind

- **Azure SQL Basic:** about $5 a month, paid from the free account's credit; 2 GB of data. It never pauses, so the $1 budget alert fires after about a week: that is expected.
- **App Service F1:** sleeps after about 20 idle minutes, no Always On, 60 CPU minutes a day. Background jobs run only while the app is awake, so open the site a few minutes before a demo.
- **Free account:** it expires 30 days after sign-up unless it is upgraded to pay-as-you-go. The free amounts above still apply after an upgrade, and the budget alert warns about any charge.
