# Architecture — Azure Orders Microservice

> Portfolio lab for senior cloud / platform roles. Not a production system; see "Lab vs production" below.

## 1. Context

An Orders capability that must never lose the integration event that follows a state change
(e.g. `OrderCreated` → billing, fulfilment). The design goal is **consistency between DB state and published events**
without distributed transactions.

```mermaid
flowchart LR
    Consumer[API consumer<br/>web / partner system] -->|HTTPS JSON| Orders[Orders service]
    Orders -->|integration events| Bus[(Azure Service Bus topic)]
    Bus --> Downstream[Downstream subscribers<br/>billing, fulfilment]
    Orders -->|traces / logs| Obs[(App Insights / OTLP)]
```

## 2. Containers / components (C4-lite)

```mermaid
flowchart TB
    subgraph TB1[Trust boundary: public edge]
        Client[Client]
    end
    subgraph TB2[Trust boundary: service VNet / app environment]
        API[Orders.Api<br/>ASP.NET Core minimal API]
        Worker[Orders.Worker<br/>BackgroundService]
        DB[(Orders DB<br/>SQLite local / Azure SQL)]
    end
    subgraph TB3[Trust boundary: Azure PaaS - managed identity]
        SB[(Service Bus topic)]
    end
    Client -->|POST/GET /orders| API
    API -->|1 tx: Order + OutboxMessage| DB
    Worker -->|poll unprocessed| DB
    Worker -->|publish| SB
```

| Component | Responsibility | Key code |
|---|---|---|
| `Orders.Api` | HTTP surface, validation via domain, ProblemDetails, correlation id, health/ready | `Program.cs`, `Middleware/` |
| `Orders.Domain` | `Order` aggregate, status lifecycle, rule violations | `Entities/Order.cs` |
| `Orders.Infrastructure` | EF Core, repository, outbox table, publisher adapters | `Data/`, `Messaging/` |
| `Orders.Worker` | Outbox dispatcher loop | `Services/OutboxWorkerService.cs` |

## 3. Request pipeline (API)

1. `CorrelationIdMiddleware` — accepts a safe inbound `X-Correlation-ID` or generates one; echoed on the response and pushed into the log scope.
2. Security headers — `nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy`, strict CSP (Swagger UI exempt).
3. `UseExceptionHandler` + `DomainExceptionHandler` — domain/argument violations → `400 application/problem+json`; anything else → generic 500 problem details (no stack traces).
4. Endpoints — all async with `CancellationToken` flowed to EF Core.

## 4. Trust boundaries and threats (lab-level)

| Boundary | Threat | Lab control | Production control (not implemented) |
|---|---|---|---|
| Client → API | Unauthenticated writes | none (explicit limit) | Entra ID JWT + scope policy (see `entra-oidc-secure-api`) |
| Client → API | Log/header injection via correlation id | charset + length validation | same + WAF |
| Client → API | Error detail leakage | ProblemDetails, no stack traces | same |
| API → DB | Secrets in config | no secrets committed; SQLite local | Managed identity to Azure SQL, Key Vault refs |
| Worker → Service Bus | Duplicate delivery | at-least-once; consumers must be idempotent | message id dedupe / idempotent consumers |

## 5. Observability

- `/health` = liveness (process up); `/ready` = readiness (DB health check).
- OpenTelemetry tracing for ASP.NET Core + HttpClient.
- Correlation id in every log scope as `CorrelationId`; also set as `HttpContext.TraceIdentifier` so ProblemDetails responses carry it.
- Container `HEALTHCHECK` hits `/health`; runs as non-root `$APP_UID`.

## 6. Lab vs production

| Area | In this repo | Needed for production |
|---|---|---|
| Persistence | SQLite, `EnsureCreated`-style init | Azure SQL, EF migrations in pipeline, backups/PITR |
| Messaging | In-memory or Service Bus via connection string | Managed identity, DLQ handling, poison message alerts |
| AuthN/Z | None | Entra ID, scopes/roles, per-client throttling |
| Deploy | Dockerfile + CI build/test | IaC (see `iac-azure-bicep-terraform`), slots, approvals |
| SLOs | Not defined here | See SLI table pattern in `cloud-observability-demo` |
