# Azure Orders Microservice (Portfolio / Lab)

This is an interview-defensible lab implementation of an Orders microservice with clean boundaries, outbox reliability pattern, async processing, and CI.

## Problem Statement

Order APIs often write business state and publish integration events separately, causing data/event drift on failures.  
This project demonstrates a **transactional outbox** to ensure order state and event messages stay consistent.

## Architecture

Full write-up (C4-lite, trust boundaries, lab vs production): [`docs/ARCHITECTURE.md`](docs/ARCHITECTURE.md).

```mermaid
flowchart LR
    Client[Client / API consumer] --> API[Orders.Api - ASP.NET Core Minimal API]
    API --> DB[(SQLite / Azure SQL)]
    API --> OUTBOX[(Outbox table)]
    Worker[Orders.Worker Background Service] --> OUTBOX
    Worker --> PUB[Event Publisher Abstraction]
    PUB --> MEM[(In-memory publish)]
    PUB --> SB[(Azure Service Bus topic)]
```

## Solution Layout

- `Orders.Api` - HTTP endpoints, health/readiness, request orchestration
- `Orders.Worker` - background dispatcher for pending outbox messages
- `Orders.Domain` - aggregate, value rules, status transitions
- `Orders.Infrastructure` - EF Core persistence, repository, outbox and publisher adapters
- `Orders.Tests` - unit tests + integration-style API test

## Domain Model

- Aggregate: `Order`
- Child entity: `OrderItem`
- Status lifecycle: `Created -> Paid -> Shipped`, with cancellation constraints

## Outbox Pattern

During order creation:
1. Persist `Order` to `Orders` table
2. Persist serialized `OrderCreatedEvent` to `OutboxMessages`
3. Commit once

Worker process:
1. Poll unprocessed outbox rows
2. Publish through `IEventPublisher`
3. Mark rows processed (or keep error details for retries/inspection)

## API Hardening

- **OpenAPI**: Swagger UI at `/swagger` (disabled when `ASPNETCORE_ENVIRONMENT=Production`)
- **Errors**: RFC 7807 `application/problem+json`; domain rule violations return `400`, never a stack trace
- **Correlation**: `X-Correlation-ID` accepted (validated) or generated, echoed on every response, added to the log scope
- **Security headers**: `X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy`, CSP
- **Health**: `/health` (liveness) and `/ready` (DB readiness); container `HEALTHCHECK`, non-root user

## Local Run

### Prerequisites

- .NET SDK 8.0

### API

```bash
dotnet run --project Orders.Api
```

### Worker

```bash
dotnet run --project Orders.Worker
```

### Tests

```bash
dotnet test Orders.sln
```

## Configuration

No secrets are committed.

- `Orders.Api/appsettings.Development.json` includes local-only defaults
- Service Bus connection is optional:
  - Empty connection string => in-memory publisher (safe local mode)
  - Provided connection string => Azure Service Bus publisher

## Container

Build API container:

```bash
docker build -f Orders.Api/Dockerfile -t orders-api:local .
```

Run:

```bash
docker run -p 8080:8080 orders-api:local
```

## Azure Deployment Shape (Target Topology)

- `Orders.Api` -> Azure App Service (Linux container or code)
- `Orders.Worker` -> Azure Container Apps Job, Functions isolated worker, or dedicated worker App Service
- Database -> Azure SQL
- Messaging -> Azure Service Bus Topic
- Observability -> Application Insights / OpenTelemetry pipeline

## CI

GitHub Actions pipeline (`.github/workflows/ci.yml`) runs:
- restore
- build
- test

## Honest Limits (Portfolio Scope)

- Lab/portfolio implementation, not a production SLA-backed service
- Uses SQLite locally; production migration scripts and ops hardening are minimal
- No authn/authz, rate limiting, or advanced saga orchestration in this iteration (see sibling repos below)

## Portfolio map

This repo is one of ten **portfolio labs for senior cloud / platform roles** (.NET 8, Azure, platform engineering).
Each lab is deliberately scoped and lists its limits; none claims to be a production system.

| Pack | Repo | Focus |
|---|---|---|
| Cloud engineering | [azure-orders-microservice](https://github.com/smarudya/azure-orders-microservice) | Orders API, transactional outbox, Service Bus, problem details |
| Cloud engineering | [dotnet-aci-k8s-lab](https://github.com/smarudya/dotnet-aci-k8s-lab) | Hardened container, Kubernetes probes, HPA, PDB, network policy |
| Cloud engineering | [iac-azure-bicep-terraform](https://github.com/smarudya/iac-azure-bicep-terraform) | Bicep + Terraform, naming and cost-tag conventions, mock-provider tests |
| Cloud engineering | [cloud-observability-demo](https://github.com/smarudya/cloud-observability-demo) | OpenTelemetry, KQL, SLIs/SLOs, burn-rate alerts, incident runbook |
| Cloud engineering | [ai-assist-api-azure](https://github.com/smarudya/ai-assist-api-azure) | Azure OpenAI assist API, per-client rate limits, request size limits |
| Institutional | [entra-oidc-secure-api](https://github.com/smarudya/entra-oidc-secure-api) | Entra ID / OIDC resource server, exact-scope policies, JWKS |
| Institutional | [multi-tenant-saas-dotnet](https://github.com/smarudya/multi-tenant-saas-dotnet) | Tenant isolation, per-tenant quotas and rate limits |
| Institutional | [event-payments-saga](https://github.com/smarudya/event-payments-saga) | Idempotent payments, saga + compensation, outbox, audit |
| Institutional | [gdpr-data-residency-lab](https://github.com/smarudya/gdpr-data-residency-lab) | Fail-closed data residency, PII log redaction |
| Institutional | [platform-golden-path](https://github.com/smarudya/platform-golden-path) | Service template, shared HTTP baseline (ADR-0002), CODEOWNERS |

Every ASP.NET Core API in the portfolio follows the same HTTP baseline: `X-Correlation-ID`, security headers,
RFC 7807 problem details and `/health` + `/ready` probes
([ADR-0002](https://github.com/smarudya/platform-golden-path/blob/main/docs/adr/0002-service-baseline.md)).
