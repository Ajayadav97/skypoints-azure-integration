# Logic App – HTTP intake

[`workflow.json`](workflow.json) is the sanitized Consumption workflow definition. `infra/main.bicep` loads it directly with `loadJsonContent`, so this file is the single source of truth.

```text
HTTP POST (schema-validated trigger)
   └── If points > 0 AND eventId AND passengerId present
         ├── true  → HTTP POST to Service Bus REST /<queue>/messages
         │             auth: managed identity, audience https://servicebus.azure.net
         │             BrokerProperties: {"MessageId": eventId}  (enables duplicate detection)
         │             retry: exponential ×4
         │           ├── Succeeded        → 202 Accepted  { status, eventId, trackingId }
         │           └── Failed/TimedOut  → 503 + Retry-After
         └── false → 400 Rejected
```

Key design choices:

- **Managed identity instead of SAS.** The Service Bus namespace has `disableLocalAuth: true`. The Logic App identity has only **Azure Service Bus Data Sender** on this one queue. This also avoids the managed-connector API connection that sandbox policy blocked in the first attempt (`RequestDisallowedByPolicy`).
- **Schema validation on the trigger** (`EnableSchemaValidation`). Requests missing required fields get a 400 before any action runs.
- **The Logic App does only a light check.** The Function applies the full business rules and dead-letters anything that fails them.

Parameters: `serviceBusNamespace`, `queueName` (default `aj-points-events`).

## Status

- Sandbox history: the HTTP trigger, validation and response branches were built in the portal and tested (the positive path returned 202). SAS-based delivery to Service Bus was attempted but **not verified** before the sandbox expired.
- This definition (managed-identity send, 503 path, `MessageId`) is written for the Bicep deployment and is **not yet deployed**.
