# Infrastructure as Code (Bicep)

[`main.bicep`](main.bicep) deploys the whole target architecture into one resource group.

| Resource | Notes |
|---|---|
| Log Analytics + Application Insights | Workspace-based App Insights |
| Storage account | Function host storage + `PointsTransactions` table. TLS 1.2, no public blob access |
| Key Vault (RBAC) | Holds the Function host storage connection string as a secret; the Function reads it through a Key Vault reference |
| Service Bus (Standard) | `disableLocalAuth: true` (no SAS keys). Queue `aj-points-events`: duplicate detection (1 h), `maxDeliveryCount` 5, dead-letter on expiry |
| Function App (Y1, .NET 8 isolated) | System-assigned identity; settings point at Service Bus / Table by endpoint, not by key |
| Logic App (Consumption) | Definition from `../logic-app/workflow.json`; system-assigned identity |
| RBAC | Logic App → SB Data **Sender** (queue); Function → SB Data **Receiver** (queue), Storage **Table Data Contributor**, Key Vault **Secrets User** |
| Diagnostics | Logic App and Service Bus logs and metrics → Log Analytics |
| Alert | Metric alert when the queue's dead-letter count is above 0 (optional email action group) |
| API Management (optional) | `modules/apim.bicep`, Consumption tier, `deployApim=true` |

Outputs contain resource names only, never keys or URLs.

## Deploy

```bash
az login
scripts/deploy.sh rg-skypoints centralindia
# or, infra only:
az deployment group create -g rg-skypoints -f infra/main.bicep -p infra/main.bicepparam
```

Parameters: `prefix`, `location`, `queueName`, `transactionTableName`, `deployApim`, `apimPublisherEmail`, `alertEmail`.

**Permissions:** the deploying identity needs **Owner**, or **Contributor + User Access Administrator**, on the resource group to create role assignments. Training sandboxes often block role assignments or some resource types.

## Status

CI compiles the template (`az bicep build`). **Not yet deployed to Azure.**
