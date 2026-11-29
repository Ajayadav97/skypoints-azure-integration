# SkyPoints project status

**Last updated:** 30 November 2026

## Verified in a live Azure sandbox (KodeKloud, November 2026)
- Logic App (Consumption) deployed, with the HTTP request trigger configured.
- JSON validation and the points condition configured.
- Positive and negative points paths tested; the positive path returned HTTP 202.
- Service Bus namespace and `aj-points-events` queue created.

## Attempted in the sandbox, not verified
- Service Bus delivery via SAS from a Logic App HTTP action. At sandbox expiry the queue showed 0 incoming messages.
- The Service Bus managed connector was blocked by `RequestDisallowedByPolicy`.
- APIM deployment was blocked by sandbox Azure Policy.

## Implemented as code (30 November 2026)
| Item | Verification so far |
|---|---|
| C# Service Bus-triggered Function (validation, idempotency, DLQ handling) | Builds and passes unit tests in GitHub Actions |
| Bicep for the full environment, including RBAC, diagnostics and the DLQ alert | Compiles and lints in GitHub Actions |
| Logic App definition using a managed-identity Service Bus send | Valid JSON; loaded by Bicep |
| APIM OpenAPI + policy + Bicep module | Compiles in Bicep; not deployed |
| ADF linked services, datasets, data flow, pipeline, trigger | Valid JSON; not imported |
| KQL queries | Written against the emitted telemetry; not run |
| Deploy and test scripts | Not run |

## Next session
1. Deploy `infra/main.bicep` to a fresh sandbox (`scripts/deploy.sh`).
2. Run `scripts/send-test-events.sh` and confirm: 202/400 responses, one table row, an empty DLQ.
3. Send an invalid event straight to the queue and confirm it is dead-lettered and the alert fires.
4. Import the ADF pipeline and run it with `sample-data/daily-points-batch.csv` (expect 3 curated and 3 rejected rows).
5. Save screenshots or exports (sanitized) in `docs/evidence/` and update this file.
