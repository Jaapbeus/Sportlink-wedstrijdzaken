// ── Storage Account module ───────────────────────────────────────────────────
// Beschrijft het bestaande storage account dat de Function App (Flex Consumption) gebruikt voor
// host-opslag en deploymentpakketten. modules/function-app-flex.bicep verwijst ernaar via 'existing'.
//
// Tot #2105 stond deze resource in de module van de oude Linux Consumption-app. Die app is op
// 2026-11-14 verwijderd; het storage account blijft in gebruik en mag nooit worden verwijderd.

@description('Azure-regio voor alle resources in dit module')
param location string = resourceGroup().location

@description('Naam van het Storage Account voor de Function App')
param storageAccountName string

resource storageAccount 'Microsoft.Storage/storageAccounts@2023-01-01' = {
  name: storageAccountName
  location: location
  sku: {
    name: 'Standard_LRS'
  }
  kind: 'StorageV2'
  properties: {
    minimumTlsVersion: 'TLS1_2'
    supportsHttpsTrafficOnly: true
    allowBlobPublicAccess: false
  }
}
