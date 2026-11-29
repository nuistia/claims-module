// Azure SQL logical server and database. Both are created by hand in the portal (docs/azure-setup.md),
// because Azure refused to create SQL servers for this subscription in the first regions tried
// (docs/decisions.md Z13). The template only references them and keeps the firewall rule in place.
// The server uses Entra-only authentication, with the deploy identity as its admin: no SQL password exists.

param serverName string
param databaseName string

resource server 'Microsoft.Sql/servers@2023-08-01' existing = {
  name: serverName
}

resource database 'Microsoft.Sql/servers/databases@2023-08-01' existing = {
  parent: server
  name: databaseName
}

// 0.0.0.0 to 0.0.0.0 is Azure's "Allow Azure services" rule, which lets the App Service reach the server.
// The deploy workflow opens the GitHub runner's own IP only while it runs the migrations.
resource allowAzureServices 'Microsoft.Sql/servers/firewallRules@2023-08-01' = {
  parent: server
  name: 'AllowAllWindowsAzureIps'
  properties: {
    startIpAddress: '0.0.0.0'
    endIpAddress: '0.0.0.0'
  }
}

output serverName string = server.name
output serverFqdn string = server.properties.fullyQualifiedDomainName
output databaseName string = database.name
