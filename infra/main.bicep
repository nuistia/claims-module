// Azure resources for ClaimsModule, on free tiers where Azure allows it (docs/decisions.md Z1 to Z12).
// Deployed into the existing resource group rg-claimsmodule by the GitHub Actions deploy workflow.
// The resource group, budget, resource providers, the deploy identity and the SQL server and database
// are created by hand once (docs/azure-setup.md).

targetScope = 'resourceGroup'

@description('Region for the API and storage. Use the SQL server\'s region, so the API sits next to its database.')
param location string = resourceGroup().location

@description('Region for the Static Web App. It is offered only in a few regions; its content is served worldwide anyway.')
@allowed([
  'westeurope'
  'centralus'
  'eastus2'
  'westus2'
  'eastasia'
])
param staticWebAppLocation string = 'eastus2'

@description('Name of the existing SQL server (created by hand), without .database.windows.net.')
param sqlServerName string

@description('Name of the existing database on that server.')
param sqlDatabaseName string

@description('Key that signs the mock users\' JWTs. Comes from the GitHub environment secret JWT_SIGNING_KEY.')
@secure()
@minLength(32)
param jwtSigningKey string

// Short, stable suffix: the same resource group and region always give the same names,
// and it makes the globally unique names (web app, storage account) unique.
// The region is part of it because Azure keeps a name tied to its first region for a while,
// even after the resource is deleted, so moving regions needs new names.
var suffix = take(uniqueString(resourceGroup().id, location), 6)

var names = {
  appServicePlan: 'asp-claimsmodule'
  apiApp: 'app-claimsmodule-api-${suffix}'
  storageAccount: 'stclaimsmodule${suffix}'
  staticWebApp: 'stapp-claimsmodule'
}

// Built-in role: Storage Blob Data Contributor (read, write and delete blobs; also issue user-delegation SAS keys).
var storageBlobDataContributorRoleId = 'ba92f5b4-2d11-453d-a403-e96b0029c9fe'

module sql 'modules/sql.bicep' = {
  name: 'sql'
  params: {
    serverName: sqlServerName
    databaseName: sqlDatabaseName
  }
}

module storage 'modules/storage.bicep' = {
  name: 'storage'
  params: {
    location: location
    accountName: names.storageAccount
  }
}

module staticWebApp 'modules/static-web-app.bicep' = {
  name: 'staticWebApp'
  params: {
    location: staticWebAppLocation
    name: names.staticWebApp
  }
}

module appService 'modules/app-service.bicep' = {
  name: 'appService'
  params: {
    location: location
    planName: names.appServicePlan
    appName: names.apiApp
    sqlServerFqdn: sql.outputs.serverFqdn
    sqlDatabaseName: sql.outputs.databaseName
    blobServiceUri: storage.outputs.blobServiceUri
    frontendOrigin: 'https://${staticWebApp.outputs.defaultHostname}'
    jwtSigningKey: jwtSigningKey
  }
}

// The API's managed identity may read and write documents and issue 1-hour user-delegation SAS links.
// The deploy identity may assign only this role (its Role Based Access Control Administrator condition).
resource storageAccount 'Microsoft.Storage/storageAccounts@2023-05-01' existing = {
  name: names.storageAccount
  dependsOn: [
    storage
  ]
}

resource apiBlobDataContributor 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(storageAccount.id, names.apiApp, storageBlobDataContributorRoleId)
  scope: storageAccount
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', storageBlobDataContributorRoleId)
    principalId: appService.outputs.principalId
    principalType: 'ServicePrincipal'
  }
}

output apiAppName string = appService.outputs.appName
output apiUrl string = 'https://${appService.outputs.defaultHostname}'
output sqlServerName string = sql.outputs.serverName
output sqlServerFqdn string = sql.outputs.serverFqdn
output sqlDatabaseName string = sql.outputs.databaseName
output storageAccountName string = storage.outputs.accountName
output staticWebAppName string = staticWebApp.outputs.name
output frontendUrl string = 'https://${staticWebApp.outputs.defaultHostname}'
