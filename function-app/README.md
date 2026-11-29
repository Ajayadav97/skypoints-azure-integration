# Azure Function – `ProcessPointsEvent`

A .NET 8 isolated-worker Function, triggered by the `aj-points-events` Service Bus queue. It validates each loyalty event, applies the business rules, and stores it in Azure Table Storage **exactly once per `eventId`**.

```text
function-app/
├── src/
│   ├── SkyPoints.Core/            # Pure logic, no Azure SDK: model, validator, processor
│   └── SkyPoints.Functions/       # Function host: trigger, DI, Table Storage adapter
└── tests/
    └── SkyPoints.Core.Tests/      # xUnit tests (run in GitHub Actions)
```

## Behaviour

| Situation | Outcome | Message settlement |
|---|---|---|
| Valid, new `eventId` | Stored in `PointsTransactions` | Complete |
| Valid, `eventId` already stored | Not stored again (idempotent) | Complete |
| Malformed JSON or failed business rule | Logged with reasons | **Dead-letter** (`ValidationFailed`), straight away |
| Storage outage or other transient error | Exception bubbles up | Abandoned; Service Bus retries and dead-letters after `maxDeliveryCount` (5) |

Business rules (`PointsEventValidator`): `eventId`, `passengerId`, `eventType` and `eventDate` are required. `points` must be between 1 and 100,000. `eventType` must be `POINTS_CREDIT` or `POINTS_DEBIT`. Airports must be 3-letter IATA codes and must differ. The flight number must look like `AJ302`. `eventDate` cannot be in the future (5 minutes of clock skew is allowed). A debit is stored with negative `SignedPoints`.

**Idempotency:** each row is keyed `PartitionKey = eventId`, `RowKey = "txn"`. `AddEntity` returns HTTP 409 when the row already exists, so a duplicate is caught without a separate read-then-write race. This sits behind Service Bus duplicate detection (`MessageId = eventId`, set by the Logic App) as a second line of defence.

**Security:** no secrets in configuration. In Azure, the Function reaches Service Bus (`ServiceBusConnection__fullyQualifiedNamespace`) and Table Storage (`TransactionStore__Endpoint`) through its **system-assigned managed identity**. The host storage connection string is a **Key Vault reference**.

## Run tests

```bash
cd function-app
dotnet test tests/SkyPoints.Core.Tests
```

## Run locally

1. Start [Azurite](https://learn.microsoft.com/azure/storage/common/storage-use-azurite) for local storage.
2. `cp src/SkyPoints.Functions/local.settings.sample.json src/SkyPoints.Functions/local.settings.json` (this file is git-ignored) and set your Service Bus namespace.
3. Run `az login`. Your user needs **Azure Service Bus Data Receiver** on the queue.
4. `cd src/SkyPoints.Functions && func start`

## Status

Code complete. CI builds it and runs the unit tests. **Not yet deployed to or tested against a live Azure environment.**
