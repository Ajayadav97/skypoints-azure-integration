using './main.bicep'

// Sandbox defaults. Override on the command line, e.g.
//   az deployment group create -g <rg> -f infra/main.bicep -p infra/main.bicepparam -p deployApim=true apimPublisherEmail=you@example.com

param prefix = 'skypts'
param queueName = 'aj-points-events'
param transactionTableName = 'PointsTransactions'
param deployApim = false
param apimPublisherEmail = ''
param alertEmail = ''
