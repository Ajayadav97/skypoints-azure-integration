# SkyPoints – AJ Airlines Azure Integration Pipeline

[![CI](https://github.com/Ajayadav97/skypoints-azure-integration/actions/workflows/ci.yml/badge.svg)](https://github.com/Ajayadav97/skypoints-azure-integration/actions/workflows/ci.yml)

**A hands-on Azure integration project by Ajay K Yadav**

SkyPoints is an event-driven integration pipeline for **AJ Airlines**, a fictional airline loyalty programme. Loyalty-points events arrive over HTTP and are validated, queued on Service Bus, processed exactly once by an Azure Function, and stored. A daily batch path in Data Factory loads the same store. All of it is defined as code: Bicep, a Logic App definition, C#, an APIM policy, ADF JSON and KQL.

> **Project status (30 November 2026): code complete, not yet deployed end to end.**
> Every component has a working definition in this repo. GitHub Actions builds the C# Function, runs its unit tests and compiles the Bicep on every push.
> Verified in a live Azure sandbox so far: the Logic App HTTP trigger, validation and 202/400 responses.
> Not yet verified live: Logic App → Service Bus delivery, the Function, APIM, ADF and alerts. See [docs/project-status.md](docs/project-status.md).
> No production system or real passenger data is involved.

## Architecture

```mermaid
flowchart TD
    A[Postman / API client] -->|subscription key| B[API Management<br/>rate limit + schema validation]
    B --> C[Logic App<br/>HTTP trigger + light validation]
    A -. direct, when APIM is not deployed .-> C
    C -->|invalid| F[HTTP 400]
    C -->|valid: Managed Identity<br/>MessageId = eventId| E[(Service Bus queue<br/>aj-points-events<br/>duplicate detection)]
    E --> G[Azure Function .NET 8<br/>business rules]
    G -->|new eventId| I[(Table Storage<br/>PointsTransactions)]
    G -->|duplicate| X[complete, no write]
    G -->|fails rules| DLQ[(Dead-letter queue)]
    DLQ --> AL[Metric alert]
    J[Blob CSV daily file] --> K[Data Factory<br/>data flow validate + copy]
    K -->|merge on eventId| I
    KV[Key Vault] -. KV reference .-> G
    M[App Insights + Log Analytics<br/>KQL queries] -. telemetry .-> C
    M -. telemetry .-> G
```

## What's in each part

| Component | What it does | Where | State |
|---|---|---|---|
| **Logic App** | HTTP intake, schema validation, sends to Service Bus with managed identity, 202/400/503 | [`logic-app/`](logic-app/) | Intake + validation tested in sandbox; MI send not yet deployed |
| **Service Bus** | Standard queue, duplicate detection, max delivery count 5, DLQ; SAS disabled | [`infra/main.bicep`](infra/main.bicep) | Defined in Bicep |
| **Azure Function (C#)** | Queue-triggered, validates, idempotent write, dead-letters poison messages | [`function-app/`](function-app/) | Built and unit-tested in CI |
| **Table Storage** | Transaction store keyed by `eventId` | [`infra/main.bicep`](infra/main.bicep) | Defined in Bicep |
| **Key Vault + Managed Identity** | No keys in config; least-privilege RBAC per identity | [`infra/main.bicep`](infra/main.bicep) | Defined in Bicep |
| **API Management** | OpenAPI contract, rate limiting, `validate-content`, hides Logic App signature | [`apim/`](apim/), [`infra/modules/apim.bicep`](infra/modules/apim.bicep) | Optional (`deployApim`); sandbox blocked it |
| **Data Factory** | Daily CSV → validate → curated/rejected → Table (idempotent merge) | [`adf/`](adf/) | JSON definitions written |
| **Monitoring** | App Insights, diagnostics → Log Analytics, DLQ alert, 6 KQL queries | [`queries/`](queries/), [`infra/main.bicep`](infra/main.bicep) | Defined |
| **CI** | .NET build + tests, Bicep build/lint, JSON validation, secret scan | [`.github/workflows/ci.yml`](.github/workflows/ci.yml) | Running |

## Reliability and security decisions

- **Exactly-once effect on top of at-least-once delivery.** The Logic App sets `MessageId = eventId`, so Service Bus duplicate detection drops repeats inside a 1-hour window. The Function also inserts with `PartitionKey = eventId`, so a later redelivery hits HTTP 409 and is completed without writing twice.
- **Poison vs transient.** A message that can never succeed (bad JSON, failed rule) is **dead-lettered at once** with a reason. A transient failure (storage outage) **throws**, so Service Bus retries it and dead-letters it after 5 attempts. The DLQ alert fires either way.
- **No shared keys.** Service Bus has `disableLocalAuth: true`. The Logic App and Function use system-assigned managed identities with queue-scoped **Sender** / **Receiver** roles. The one unavoidable connection string, for Function host storage, sits in Key Vault.
- **Defence in depth on validation.** APIM checks against the OpenAPI schema, the Logic App trigger checks its schema, and the Function applies the authoritative business rules.

## Repository structure

```text
skypoints-azure-integration/
├── .github/workflows/ci.yml       # build, test, bicep, lint, secret scan
├── adf/                           # linked services, datasets, data flow, pipeline, trigger
├── apim/                          # openapi.yaml, policy.xml
├── docs/                          # architecture.mmd, project-status.md
├── function-app/
│   ├── src/SkyPoints.Core/        # model, validator, processor (no Azure deps)
│   ├── src/SkyPoints.Functions/   # Service Bus trigger, Table Storage store, DI
│   └── tests/SkyPoints.Core.Tests/
├── infra/                         # main.bicep, main.bicepparam, modules/apim.bicep
├── logic-app/workflow.json
├── postman/                       # collection (trigger URL is a placeholder)
├── queries/                       # *.kql
├── sample-data/                   # valid/invalid JSON events, daily CSV batch
└── scripts/                       # deploy.sh, send-test-events.sh, Send-TestEvents.ps1
```

## Quick start

```bash
# 1. Unit tests (no Azure needed)
dotnet test function-app/tests/SkyPoints.Core.Tests

# 2. Deploy everything to your own subscription
az login
scripts/deploy.sh rg-skypoints centralindia

# 3. Send the sample events (the trigger URL is fetched at runtime, never saved)
scripts/send-test-events.sh rg-skypoints <logicAppName from deploy output>
```

Then check:

1. **Logic App → Run history:** the valid event is 202, the invalid one is 400.
2. **Service Bus Explorer** on `aj-points-events`: the message is consumed and the DLQ is empty.
3. **Storage browser → Tables → `PointsTransactions`:** one row for `AJ-EVT-10001`, and the duplicate send did not add a second.
4. **App Insights → Logs:** run [`queries/function-failures.kql`](queries/function-failures.kql) and [`queries/duplicates.kql`](queries/duplicates.kql).

To use Postman instead, import [`postman/AJ-Airlines-SkyPoints.postman_collection.json`](postman/AJ-Airlines-SkyPoints.postman_collection.json) and set `logicAppTriggerUrl` locally. Don't save that URL back to the repo.

## Sample event

```json
{
  "eventId": "AJ-EVT-10001",
  "passengerId": "AJ-PAX-1001",
  "airline": "AJ Airlines",
  "flightNumber": "AJ302",
  "origin": "DEL",
  "destination": "LHR",
  "points": 1500,
  "eventType": "POINTS_CREDIT",
  "eventDate": "2026-11-11T10:30:00Z"
}
```

## Security

Never commit Azure credentials, client secrets, Service Bus keys or connection strings, SAS tokens, Logic App callback URLs containing `sig=`, or unsanitized exports. CI fails if common secret patterns appear. See [`SECURITY.md`](SECURITY.md).

## Next steps

1. Deploy `infra/main.bicep` to a fresh subscription and capture evidence (run history, queue metrics, table rows) in `docs/`.
2. Import and run the ADF pipeline with the sample CSV.
3. Add a deploy workflow (GitHub Actions + OIDC federated credential) once a persistent subscription is available.
4. Record a short demo.

## Disclaimer

This is a personal learning project using fictional AJ Airlines data. It is not affiliated with any real airline and is not a production system.
