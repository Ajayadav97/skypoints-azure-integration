# KQL queries

Operational queries for SkyPoints. Run the Application Insights ones from the App Insights **Logs** blade and the `AzureDiagnostics` / `AzureMetrics` ones from the Log Analytics workspace.

| File | Question it answers |
|---|---|
| `function-failures.kql` | How often is the Function failing, and when? |
| `validation-rejections.kql` | Which events were dead-lettered for validation, and why? |
| `duplicates.kql` | Which events were redelivered and caught by the idempotency check? |
| `end-to-end-latency.kql` | p50/p95/p99 processing time per hour |
| `logic-app-runs.kql` | Logic App run outcomes (Succeeded / Failed) per hour |
| `service-bus-dead-letters.kql` | Dead-letter queue depth over time |

The Bicep template also creates a metric alert, `<prefix>-alert-dlq`, that fires when the dead-letter count goes above 0.

**Status:** written against the telemetry the code emits; not yet run against a live workspace.
