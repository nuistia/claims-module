// App Service plan (F1, Linux) and the API web app, which also runs the Hangfire server (docs/decisions.md Z2, Z5).

param location string
param planName string
param appName string
param sqlServerFqdn string
param sqlDatabaseName string
param blobServiceUri string

@description('Origin of the Angular app, allowed by CORS.')
param frontendOrigin string

@secure()
param jwtSigningKey string

resource plan 'Microsoft.Web/serverfarms@2023-12-01' = {
  name: planName
  location: location
  kind: 'linux'
  sku: {
    name: 'F1'
    tier: 'Free'
  }
  properties: {
    reserved: true // required for a Linux plan
  }
}

resource api 'Microsoft.Web/sites@2023-12-01' = {
  name: appName
  location: location
  kind: 'app,linux'
  identity: {
    type: 'SystemAssigned'
  }
  properties: {
    serverFarmId: plan.id
    httpsOnly: true
    siteConfig: {
      linuxFxVersion: 'DOTNETCORE|9.0'
      alwaysOn: false // not available on F1
      ftpsState: 'Disabled'
      minTlsVersion: '1.2'
      http20Enabled: true
      cors: {
        allowedOrigins: [
          frontendOrigin
        ]
      }
      appSettings: [
        {
          // The API signs in to Azure SQL with its managed identity, so the connection string has no password.
          name: 'ConnectionStrings__ClaimsDb'
          value: 'Server=tcp:${sqlServerFqdn},1433;Database=${sqlDatabaseName};Authentication=Active Directory Managed Identity;Encrypt=True;TrustServerCertificate=False;Connect Timeout=60'
        }
        {
          // Spec 13's setting name; documents go to Blob storage, reached with the managed identity.
          name: 'StorageProvider'
          value: 'AzureBlob'
        }
        {
          // Not 'AzureBlobStorage__...': App Service refuses app settings with that name (decisions.md B25).
          name: 'BlobStorage__ServiceUri'
          value: blobServiceUri
        }
        {
          name: 'Jwt__Issuer'
          value: 'claims-module'
        }
        {
          name: 'Jwt__Audience'
          value: 'claims-ui'
        }
        {
          name: 'Jwt__SigningKey'
          value: jwtSigningKey
        }
      ]
    }
  }
}

output appName string = api.name
output defaultHostname string = api.properties.defaultHostName
output principalId string = api.identity.principalId
