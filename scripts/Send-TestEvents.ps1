<#
.SYNOPSIS
  PowerShell version of send-test-events.sh. Fetches the Logic App trigger URL at runtime
  (never written to disk) and posts the sample events.

.EXAMPLE
  ./scripts/Send-TestEvents.ps1 -ResourceGroup rg-skypoints -LogicAppName skypts-logic-abc123
#>
param(
    [Parameter(Mandatory)] [string] $ResourceGroup,
    [Parameter(Mandatory)] [string] $LogicAppName,
    [string] $TriggerName = 'When_a_points_event_is_received'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

$sub = az account show --query id -o tsv
$uri = "https://management.azure.com/subscriptions/$sub/resourceGroups/$ResourceGroup/providers/Microsoft.Logic/workflows/$LogicAppName/triggers/$TriggerName/listCallbackUrl?api-version=2019-05-01"
$url = az rest --method post --uri $uri --query value -o tsv

function Send-Event([string] $Label, [string] $File) {
    $body = Get-Content -Raw -Path (Join-Path $root $File)
    try {
        $r = Invoke-WebRequest -Method Post -Uri $url -ContentType 'application/json' -Body $body -SkipHttpErrorCheck
        Write-Host "$Label -> HTTP $($r.StatusCode)  $($r.Content)"
    } catch {
        Write-Host "$Label -> ERROR $($_.Exception.Message)"
    }
}

Send-Event 'valid event   (expect 202)' 'sample-data/valid-points-event.json'
Send-Event 'invalid event (expect 400)' 'sample-data/invalid-points-event.json'
Send-Event 'duplicate     (expect 202)' 'sample-data/valid-points-event.json'
