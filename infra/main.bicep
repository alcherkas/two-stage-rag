targetScope = 'resourceGroup'

@description('Azure region for all resources')
param location string = resourceGroup().location

@description('Base name for all resources (e.g. two-stage-rag)')
param baseName string = 'two-stage-rag'

@secure()
@description('PostgreSQL administrator password')
param postgresAdminPassword string

@description('Container image tag (e.g. latest, v1.0.0)')
param imageTag string = 'latest'

// Sanitize base name for resources that require alphanumeric-only names
var acrName = replace(baseName, '-', '')

module acr 'modules/acr.bicep' = {
  name: 'acr'
  params: {
    name: acrName
    location: location
  }
}

module postgres 'modules/postgres.bicep' = {
  name: 'postgres'
  params: {
    name: '${baseName}-pg'
    location: location
    adminPassword: postgresAdminPassword
  }
}

module containerApp 'modules/container-app.bicep' = {
  name: 'container-app'
  params: {
    name: baseName
    location: location
    acrLoginServer: acr.outputs.loginServer
    acrId: acr.outputs.acrId
    containerImage: '${acr.outputs.loginServer}/two-stage-rag:${imageTag}'
    postgresConnectionString: postgres.outputs.connectionString
  }
}

output appUrl string = containerApp.outputs.appUrl
output acrLoginServer string = acr.outputs.loginServer
output postgresServerFqdn string = postgres.outputs.serverFqdn
