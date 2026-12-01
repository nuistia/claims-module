// Static Web App for the Angular frontend, Free plan (docs/decisions.md Z4).
// Not linked to the repository: the deploy workflow uploads the built app with the deployment token.

param location string
param name string

resource staticWebApp 'Microsoft.Web/staticSites@2023-12-01' = {
  name: name
  location: location
  sku: {
    name: 'Free'
    tier: 'Free'
  }
  properties: {}
}

output name string = staticWebApp.name
output defaultHostname string = staticWebApp.properties.defaultHostname
