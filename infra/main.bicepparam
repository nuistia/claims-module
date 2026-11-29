using 'main.bicep'

// Values that differ per environment. Only one environment exists (production).
param location = 'swedencentral'
param staticWebAppLocation = 'eastus2'
// Created by hand in the portal (docs/azure-setup.md).
param sqlServerName = 'sql-claimsmodule-db-server'
param sqlDatabaseName = 'sql-claimsmodule-db'

// Never stored in the repository: the deploy workflow passes the GitHub environment secret in this variable.
param jwtSigningKey = readEnvironmentVariable('JWT_SIGNING_KEY')
