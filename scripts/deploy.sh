#!/usr/bin/env bash
# Deploy SkyPoints infrastructure and publish the Function.
# Prereqs: Azure CLI (logged in with `az login`), .NET 8 SDK, Azure Functions Core Tools v4.
#
# Usage: scripts/deploy.sh <resource-group> [location] [extra bicep params...]
#   scripts/deploy.sh rg-skypoints centralindia
#   scripts/deploy.sh rg-skypoints centralindia deployApim=true apimPublisherEmail=you@example.com
set -euo pipefail

RG="${1:?resource group required}"
LOCATION="${2:-centralindia}"
shift $(( $# >= 2 ? 2 : 1 ))

ROOT="$(cd "$(dirname "$0")/.." && pwd)"

echo "==> Resource group $RG ($LOCATION)"
az group create --name "$RG" --location "$LOCATION" --output none

echo "==> Deploying infra/main.bicep"
OUTPUTS=$(az deployment group create \
  --resource-group "$RG" \
  --template-file "$ROOT/infra/main.bicep" \
  --parameters "$ROOT/infra/main.bicepparam" "$@" \
  --query properties.outputs --output json)

FUNC_APP=$(echo "$OUTPUTS" | jq -r '.functionAppName.value')
LOGIC_APP=$(echo "$OUTPUTS" | jq -r '.logicAppName.value')
echo "    Function App: $FUNC_APP"
echo "    Logic App:    $LOGIC_APP"

echo "==> Publishing Function"
pushd "$ROOT/function-app/src/SkyPoints.Functions" > /dev/null
func azure functionapp publish "$FUNC_APP" --dotnet-isolated
popd > /dev/null

echo "==> Done. Send test events with:"
echo "    scripts/send-test-events.sh $RG $LOGIC_APP"
