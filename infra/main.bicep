// SkyPoints – AJ Airlines loyalty-points integration
// Deploys the full target architecture into one resource group:
//   Log Analytics + Application Insights, Storage (Function host + transaction table),
//   Key Vault, Service Bus (Standard, SAS disabled), Function App, Logic App,
//   optional API Management (Consumption), RBAC for managed identities, diagnostics and a DLQ alert.
//
// No keys, passwords or callback URLs are stored in this file or its outputs.

targetScope = 'resourceGroup'

@description('Short prefix used in resource names (lowercase letters/numbers).')
@minLength(3)
@maxLength(10)
param prefix string = 'skypts'

@description('Azure region. Defaults to the resource group location.')
param location string = resourceGroup().location

@description('Service Bus queue that carries loyalty events.')
param queueName string = 'aj-points-events'

@description('Table that stores processed transactions.')
param transactionTableName string = 'PointsTransactions'

@description('Deploy API Management (Consumption tier). Some training sandboxes block APIM via Azure Policy.')
param deployApim bool = false

@description('Publisher email for API Management (required when deployApim = true).')
param apimPublisherEmail string = ''

@description('Optional email for the dead-letter alert. Leave empty to skip the action group.')
param alertEmail string = ''

param tags object = {
  project: 'SkyPoints'
  owner: 'Ajay K Yadav'
  environment: 'sandbox'
}

var suffix = uniqueString(resourceGroup().id)
var names = {
  logAnalytics: '${prefix}-log-${suffix}'
  appInsights: '${prefix}-appi-${suffix}'
  storage: take(toLower(replace('${prefix}st${suffix}', '-', '')), 24)
  keyVault: take('${prefix}-kv-${suffix}', 24)
  serviceBus: '${prefix}-sb-${suffix}'
  plan: '${prefix}-plan-${suffix}'
  functionApp: '${prefix}-func-${suffix}'
  logicApp: '${prefix}-logic-${suffix}'
  apim: '${prefix}-apim-${suffix}'
}
var contentShareName = toLower('${prefix}-func-content')
var logicAppTriggerName = 'When_a_points_event_is_received'

// Built-in role definition IDs
var roles = {
  serviceBusDataSender: '69a216fc-b8fb-44d8-bc22-1f3c2cd27a39'
  serviceBusDataReceiver: '4f6d3b9b-027b-4f4c-9142-0e5a2a2247e0'
  storageTableDataContributor: '0a9a7e1f-b9d0-4cc4-a60d-0319b160aaa3'
  keyVaultSecretsUser: '4633458b-17de-408a-b874-0445c86b69e6'
}

// ---------------------------------------------------------------------------
// Monitoring
// ---------------------------------------------------------------------------

resource logAnalytics 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: names.logAnalytics
  location: location
  tags: tags
  properties: {
    sku: { name: 'PerGB2018' }
    retentionInDays: 30
  }
}

resource appInsights 'Microsoft.Insights/components@2020-02-02' = {
  name: names.appInsights
  location: location
  tags: tags
  kind: 'web'
  properties: {
    Application_Type: 'web'
    WorkspaceResourceId: logAnalytics.id
  }
}

// ---------------------------------------------------------------------------
// Storage: Function host storage + transaction table
// ---------------------------------------------------------------------------

resource storage 'Microsoft.Storage/storageAccounts@2023-05-01' = {
  #disable-next-line BCP334 // prefix has @minLength(3) and the suffix is always 13 chars
  name: names.storage
  location: location
  tags: tags
  kind: 'StorageV2'
  sku: { name: 'Standard_LRS' }
  properties: {
    minimumTlsVersion: 'TLS1_2'
    allowBlobPublicAccess: false
    supportsHttpsTrafficOnly: true
  }
}

resource fileService 'Microsoft.Storage/storageAccounts/fileServices@2023-05-01' = {
  parent: storage
  name: 'default'
}

resource contentShare 'Microsoft.Storage/storageAccounts/fileServices/shares@2023-05-01' = {
  parent: fileService
  name: contentShareName
}

resource tableService 'Microsoft.Storage/storageAccounts/tableServices@2023-05-01' = {
  parent: storage
  name: 'default'
}

resource transactionTable 'Microsoft.Storage/storageAccounts/tableServices/tables@2023-05-01' = {
  parent: tableService
  name: transactionTableName
}

// ---------------------------------------------------------------------------
// Key Vault: holds the Function host storage connection string
// ---------------------------------------------------------------------------

resource keyVault 'Microsoft.KeyVault/vaults@2023-07-01' = {
  name: names.keyVault
  location: location
  tags: tags
  properties: {
    tenantId: subscription().tenantId
    sku: { family: 'A', name: 'standard' }
    enableRbacAuthorization: true
    enableSoftDelete: true
    softDeleteRetentionInDays: 7
  }
}

resource storageConnectionSecret 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = {
  parent: keyVault
  name: 'function-host-storage'
  properties: {
    value: 'DefaultEndpointsProtocol=https;AccountName=${storage.name};AccountKey=${storage.listKeys().keys[0].value};EndpointSuffix=${environment().suffixes.storage}'
  }
}

// ---------------------------------------------------------------------------
// Service Bus: Standard tier for duplicate detection; SAS keys disabled (Entra ID only)
// ---------------------------------------------------------------------------

resource serviceBus 'Microsoft.ServiceBus/namespaces@2022-10-01-preview' = {
  name: names.serviceBus
  location: location
  tags: tags
  sku: { name: 'Standard', tier: 'Standard' }
  properties: {
    disableLocalAuth: true
    minimumTlsVersion: '1.2'
  }
}

resource queue 'Microsoft.ServiceBus/namespaces/queues@2022-10-01-preview' = {
  parent: serviceBus
  name: queueName
  properties: {
    maxDeliveryCount: 5
    lockDuration: 'PT1M'
    defaultMessageTimeToLive: 'P7D'
    deadLetteringOnMessageExpiration: true
    requiresDuplicateDetection: true
    duplicateDetectionHistoryTimeWindow: 'PT1H'
  }
}

// ---------------------------------------------------------------------------
// Function App (Windows Consumption, .NET 8 isolated)
// ---------------------------------------------------------------------------

resource plan 'Microsoft.Web/serverfarms@2023-12-01' = {
  name: names.plan
  location: location
  tags: tags
  sku: { name: 'Y1', tier: 'Dynamic' }
  properties: {}
}

var hostStorageReference = '@Microsoft.KeyVault(SecretUri=${storageConnectionSecret.properties.secretUri})'

resource functionApp 'Microsoft.Web/sites@2023-12-01' = {
  name: names.functionApp
  location: location
  tags: tags
  kind: 'functionapp'
  identity: { type: 'SystemAssigned' }
  properties: {
    serverFarmId: plan.id
    httpsOnly: true
    siteConfig: {
      netFrameworkVersion: 'v8.0'
      use32BitWorkerProcess: false
      ftpsState: 'Disabled'
      minTlsVersion: '1.2'
      appSettings: [
        { name: 'FUNCTIONS_EXTENSION_VERSION', value: '~4' }
        { name: 'FUNCTIONS_WORKER_RUNTIME', value: 'dotnet-isolated' }
        { name: 'AzureWebJobsStorage', value: hostStorageReference }
        { name: 'WEBSITE_CONTENTAZUREFILECONNECTIONSTRING', value: hostStorageReference }
        { name: 'WEBSITE_CONTENTSHARE', value: contentShareName }
        { name: 'WEBSITE_SKIP_CONTENTSHARE_VALIDATION', value: '1' }
        { name: 'APPLICATIONINSIGHTS_CONNECTION_STRING', value: appInsights.properties.ConnectionString }
        { name: 'ServiceBusQueueName', value: queueName }
        { name: 'ServiceBusConnection__fullyQualifiedNamespace', value: '${serviceBus.name}.servicebus.windows.net' }
        { name: 'TransactionStore__Endpoint', value: storage.properties.primaryEndpoints.table }
        { name: 'TransactionStore__TableName', value: transactionTableName }
      ]
    }
  }
  dependsOn: [
    contentShare
  ]
}

// ---------------------------------------------------------------------------
// Logic App (Consumption) – definition loaded from logic-app/workflow.json
// ---------------------------------------------------------------------------

resource logicApp 'Microsoft.Logic/workflows@2019-05-01' = {
  name: names.logicApp
  location: location
  tags: tags
  identity: { type: 'SystemAssigned' }
  properties: {
    state: 'Enabled'
    definition: loadJsonContent('../logic-app/workflow.json').definition
    parameters: {
      serviceBusNamespace: { value: serviceBus.name }
      queueName: { value: queueName }
    }
  }
}

// ---------------------------------------------------------------------------
// RBAC for managed identities (least privilege, scoped to the specific resource)
// ---------------------------------------------------------------------------

resource logicAppSender 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: queue
  name: guid(queue.id, logicApp.id, roles.serviceBusDataSender)
  properties: {
    principalId: logicApp.identity.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', roles.serviceBusDataSender)
  }
}

resource functionReceiver 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: queue
  name: guid(queue.id, functionApp.id, roles.serviceBusDataReceiver)
  properties: {
    principalId: functionApp.identity.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', roles.serviceBusDataReceiver)
  }
}

resource functionTableWriter 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: storage
  name: guid(storage.id, functionApp.id, roles.storageTableDataContributor)
  properties: {
    principalId: functionApp.identity.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', roles.storageTableDataContributor)
  }
}

resource functionSecretsUser 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: keyVault
  name: guid(keyVault.id, functionApp.id, roles.keyVaultSecretsUser)
  properties: {
    principalId: functionApp.identity.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', roles.keyVaultSecretsUser)
  }
}

// ---------------------------------------------------------------------------
// Diagnostics -> Log Analytics
// ---------------------------------------------------------------------------

resource logicAppDiagnostics 'Microsoft.Insights/diagnosticSettings@2021-05-01-preview' = {
  scope: logicApp
  name: 'to-log-analytics'
  properties: {
    workspaceId: logAnalytics.id
    logs: [ { category: 'WorkflowRuntime', enabled: true } ]
    metrics: [ { category: 'AllMetrics', enabled: true } ]
  }
}

resource serviceBusDiagnostics 'Microsoft.Insights/diagnosticSettings@2021-05-01-preview' = {
  scope: serviceBus
  name: 'to-log-analytics'
  properties: {
    workspaceId: logAnalytics.id
    logs: [ { categoryGroup: 'allLogs', enabled: true } ]
    metrics: [ { category: 'AllMetrics', enabled: true } ]
  }
}

// ---------------------------------------------------------------------------
// Alert: any message in the dead-letter queue
// ---------------------------------------------------------------------------

resource actionGroup 'Microsoft.Insights/actionGroups@2023-01-01' = if (!empty(alertEmail)) {
  name: '${prefix}-ag-ops'
  location: 'global'
  tags: tags
  properties: {
    groupShortName: 'skypoints'
    enabled: true
    emailReceivers: [
      {
        name: 'ops-email'
        emailAddress: alertEmail
        useCommonAlertSchema: true
      }
    ]
  }
}

resource deadLetterAlert 'Microsoft.Insights/metricAlerts@2018-03-01' = {
  name: '${prefix}-alert-dlq'
  location: 'global'
  tags: tags
  properties: {
    description: 'SkyPoints: messages present in the ${queueName} dead-letter queue.'
    severity: 2
    enabled: true
    scopes: [ serviceBus.id ]
    evaluationFrequency: 'PT5M'
    windowSize: 'PT5M'
    criteria: {
      'odata.type': 'Microsoft.Azure.Monitor.SingleResourceMultipleMetricCriteria'
      allOf: [
        {
          criterionType: 'StaticThresholdCriterion'
          name: 'DeadLetteredMessages'
          metricNamespace: 'Microsoft.ServiceBus/namespaces'
          metricName: 'DeadletteredMessages'
          operator: 'GreaterThan'
          threshold: 0
          timeAggregation: 'Average'
          dimensions: [
            {
              name: 'EntityName'
              operator: 'Include'
              values: [ queueName ]
            }
          ]
        }
      ]
    }
    actions: empty(alertEmail) ? [] : [ { actionGroupId: actionGroup.id } ]
  }
}

// ---------------------------------------------------------------------------
// Optional: API Management (Consumption) in front of the Logic App
// ---------------------------------------------------------------------------

module apim 'modules/apim.bicep' = if (deployApim) {
  name: 'apim'
  params: {
    name: names.apim
    location: location
    tags: tags
    publisherEmail: apimPublisherEmail
    appInsightsId: appInsights.id
    appInsightsInstrumentationKey: appInsights.properties.InstrumentationKey
    logicAppName: logicApp.name
    logicAppTriggerName: logicAppTriggerName
  }
}

// ---------------------------------------------------------------------------
// Outputs (no secrets)
// ---------------------------------------------------------------------------

output functionAppName string = functionApp.name
output logicAppName string = logicApp.name
output logicAppTriggerName string = logicAppTriggerName
output serviceBusNamespace string = serviceBus.name
output queueName string = queue.name
output storageAccountName string = storage.name
output keyVaultName string = keyVault.name
output appInsightsName string = appInsights.name
output logAnalyticsWorkspaceName string = logAnalytics.name
output apimGatewayUrl string = deployApim ? apim!.outputs.gatewayUrl : ''
