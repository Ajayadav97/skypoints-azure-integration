# Helper scripts

| Script | Purpose |
|---|---|
| `deploy.sh <rg> [location] [bicep params]` | Creates the resource group, deploys `infra/main.bicep`, and publishes the Function with Core Tools |
| `send-test-events.sh <rg> <logic-app>` | Fetches the Logic App callback URL at runtime and posts the valid, invalid and duplicate sample events |
| `Send-TestEvents.ps1` | PowerShell 7 version of the above |

Scripts read credentials from your `az login` session only. They never hardcode or save keys, connection strings, SAS tokens or signed callback URLs.

Prerequisites: Azure CLI, `jq`, .NET 8 SDK, Azure Functions Core Tools v4.
