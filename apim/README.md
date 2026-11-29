# API Management

Exposes `POST /skypoints/points-events` in front of the Logic App.

| File | Purpose |
|---|---|
| [`openapi.yaml`](openapi.yaml) | OpenAPI 3 contract with the request schema (IATA patterns, points 1–100,000, eventType enum) |
| [`policy.xml`](policy.xml) | API policy: rate limit (30 calls/min per key), `validate-content` against the schema, correlation id, backend rewrite to the Logic App, strips `x-ms-workflow-*` headers |

APIM is deployed by `infra/modules/apim.bicep` when `deployApim=true` (Consumption tier). The module reads the Logic App callback URL with `listCallbackUrl()` at deployment time and stores the signature only as a **secret named value** (`skypoints-logicapp-query`). Callers use an APIM subscription key (`Ocp-Apim-Subscription-Key`) and never see the Logic App URL.

## Status

Not deployed. The training sandbox's Azure Policy blocked APIM creation, so `deployApim` defaults to `false`. Never commit subscription keys.
