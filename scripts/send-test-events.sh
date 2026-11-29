#!/usr/bin/env bash
# Fetch the Logic App trigger URL at runtime (never stored on disk) and POST the sample events.
# Usage: scripts/send-test-events.sh <resource-group> <logic-app-name>
set -euo pipefail

RG="${1:?resource group required}"
LOGIC_APP="${2:?logic app name required}"
TRIGGER="When_a_points_event_is_received"
ROOT="$(cd "$(dirname "$0")/.." && pwd)"

SUB=$(az account show --query id -o tsv)
URL=$(az rest --method post \
  --uri "https://management.azure.com/subscriptions/$SUB/resourceGroups/$RG/providers/Microsoft.Logic/workflows/$LOGIC_APP/triggers/$TRIGGER/listCallbackUrl?api-version=2019-05-01" \
  --query value -o tsv)

send() {
  local name="$1" file="$2"
  local code
  code=$(curl -s -o /tmp/skypoints-response.json -w '%{http_code}' \
    -H 'Content-Type: application/json' --data-binary "@$file" "$URL")
  echo "$name -> HTTP $code  $(cat /tmp/skypoints-response.json)"
}

send "valid event   (expect 202)" "$ROOT/sample-data/valid-points-event.json"
send "invalid event (expect 400)" "$ROOT/sample-data/invalid-points-event.json"
send "duplicate     (expect 202; dropped by duplicate detection / idempotency)" "$ROOT/sample-data/valid-points-event.json"
