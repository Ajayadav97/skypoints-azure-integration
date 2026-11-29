// API Management (Consumption) exposing POST /points-events in front of the Logic App.
// The Logic App trigger signature is stored only as a secret named value in APIM.

param name string
param location string
param tags object
param publisherEmail string
param appInsightsId string
param appInsightsInstrumentationKey string
param logicAppName string
param logicAppTriggerName string

resource logicApp 'Microsoft.Logic/workflows@2019-05-01' existing = {
  name: logicAppName
}

resource trigger 'Microsoft.Logic/workflows/triggers@2019-05-01' existing = {
  parent: logicApp
  name: logicAppTriggerName
}

// basePath: https://<host>/workflows/<id>/triggers/<name>/paths/invoke
// queries : api-version, sp, sv, sig
var callback = trigger.listCallbackUrl()
var backendBase = replace(callback.basePath, '/paths/invoke', '/paths')
var backendQuery = 'api-version=${callback.queries['api-version']}&sp=${uriComponent(callback.queries.sp)}&sv=${callback.queries.sv}&sig=${callback.queries.sig}'

resource apim 'Microsoft.ApiManagement/service@2023-05-01-preview' = {
  name: name
  location: location
  tags: tags
  sku: { name: 'Consumption', capacity: 0 }
  properties: {
    publisherEmail: publisherEmail
    publisherName: 'AJ Airlines (fictional)'
  }
}

resource logger 'Microsoft.ApiManagement/service/loggers@2023-05-01-preview' = {
  parent: apim
  name: 'appinsights'
  properties: {
    loggerType: 'applicationInsights'
    resourceId: appInsightsId
    credentials: {
      instrumentationKey: appInsightsInstrumentationKey
    }
  }
}

resource backendBaseValue 'Microsoft.ApiManagement/service/namedValues@2023-05-01-preview' = {
  parent: apim
  name: 'skypoints-logicapp-base'
  properties: {
    displayName: 'skypoints-logicapp-base'
    value: backendBase
    secret: false
  }
}

resource backendQueryValue 'Microsoft.ApiManagement/service/namedValues@2023-05-01-preview' = {
  parent: apim
  name: 'skypoints-logicapp-query'
  properties: {
    displayName: 'skypoints-logicapp-query'
    value: backendQuery
    secret: true
  }
}

resource api 'Microsoft.ApiManagement/service/apis@2023-05-01-preview' = {
  parent: apim
  name: 'skypoints'
  properties: {
    displayName: 'AJ Airlines SkyPoints API'
    path: 'skypoints'
    protocols: [ 'https' ]
    subscriptionRequired: true
    format: 'openapi'
    value: loadTextContent('../../apim/openapi.yaml')
  }
}

resource apiPolicy 'Microsoft.ApiManagement/service/apis/policies@2023-05-01-preview' = {
  parent: api
  name: 'policy'
  properties: {
    format: 'rawxml'
    value: loadTextContent('../../apim/policy.xml')
  }
  dependsOn: [
    backendBaseValue
    backendQueryValue
  ]
}

resource apiDiagnostics 'Microsoft.ApiManagement/service/apis/diagnostics@2023-05-01-preview' = {
  parent: api
  name: 'applicationinsights'
  properties: {
    loggerId: logger.id
    alwaysLog: 'allErrors'
    sampling: { samplingType: 'fixed', percentage: 100 }
  }
}

output gatewayUrl string = '${apim.properties.gatewayUrl}/skypoints'
