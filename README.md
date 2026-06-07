# Enterprise Notification Platform

> Scalable, resilient, cloud-native notification platform built on .NET 8,
> Apache Kafka, AWS, WhatsApp and Telegram.

[![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4)](https://dotnet.microsoft.com)
[![Build](https://img.shields.io/badge/build-passing-brightgreen)](#)
[![Tests](https://img.shields.io/badge/tests-17%20passing-brightgreen)](#)

---

## Architecture at a glance

```
┌────────────────────┐     POST /notifications      ┌─────────────────────┐
│  Client Apps       │ ───────────────────────────▶ │  Notification API   │
│  (mobile, web,     │                              │  (ASP.NET Core 8)   │
│   back-office)     │ ◀────── 202 + tracking id ───│  CQRS / MediatR     │
└────────────────────┘                              └──────────┬──────────┘
                                                                │ publish
                                                                ▼
                                                  ┌─────────────────────────┐
                                                  │ Apache Kafka (MSK)      │
                                                  │ notifications.dispatch │
                                                  └──────────┬──────────────┘
                                                             │ consume
                                                             ▼
                                                  ┌─────────────────────────┐
                                                  │ Notification Worker     │
                                                  │ (.NET 8 BackgroundSvc)  │
                                                  └──────────┬──────────────┘
                                                             │ route by channel
                                              ┌──────────────┴───────────────┐
                                              ▼                              ▼
                                  ┌────────────────────┐         ┌────────────────────┐
                                  │ WhatsApp Adapter   │         │ Telegram Adapter   │
                                  │  (Meta Cloud API)  │         │  (Bot API)         │
                                  └────────────────────┘         └────────────────────┘
```

The same wire-format message lives on the bus for any future channel (SMS, Email,
Push). Failed deliveries hit a dedicated dead-letter topic for inspection.

---

## Solution layout

```
NotificationPlatform/
├── src/
│   ├── Notification.Domain          # Entities, enums, abstractions (no deps)
│   ├── Notification.Application     # CQRS handlers, validators, behaviours
│   ├── Notification.Infrastructure  # Kafka, S3, channel adapters, Polly
│   ├── Notification.Api             # ASP.NET Core 8 HTTP API
│   └── Notification.Worker          # BackgroundService that consumes Kafka
├── tests/
│   ├── Notification.UnitTests       # xUnit + Moq + FluentAssertions
│   └── Notification.IntegrationTests# xUnit + Testcontainers (Kafka, etc.)
├── deploy/
│   ├── ecs/                         # ECS Fargate task definitions
│   ├── otel-collector-config.yaml   # OTel collector pipeline
│   └── prometheus.yml               # Prometheus scrape config
├── .github/workflows/               # CI + CD pipelines
├── docker-compose.yml               # Local Kafka, LocalStack, services
└── global.json
```

### Clean Architecture

* **Domain** — entities, value objects, domain events, repository / channel
  abstractions. Zero dependencies on infrastructure concerns.
* **Application** — CQRS handlers, FluentValidation validators, MediatR
  pipeline behaviours (validation + logging), message contracts.
* **Infrastructure** — Confluent.Kafka, AWS S3, AWS Secrets Manager,
  WhatsApp Cloud API, Telegram Bot API, Polly resilience pipelines.
* **API / Worker** — thin processes that compose the layers and own
  cross-cutting concerns (auth, OpenAPI, OTel, health checks).

### CQRS

Every request is a `IRequest<Result<T>>`. Handlers live next to their
command/query in the Application layer. A custom MediatR pipeline runs
validators and structured logging around every handler.

### Domain model

```
Notification (aggregate root)
  ├── Id, CorrelationId, TenantId
  ├── Channel (WhatsApp, Telegram, ...)
  ├── Destination, Content
  ├── Attachments[]  (file name, content type, s3 URI, size, caption)
  ├── Status (Pending -> Queued -> Processing -> Sent -> Delivered
                   \-> Failed \-> DeadLettered)
  ├── RetryCount, LastError
  └── timestamps: CreatedAt, QueuedAt, SentAt, DeliveredAt
```

### Message contracts

`NotificationMessage` is the wire format published on Kafka:

```json
{
  "schema": "1.0",
  "notificationId": "8c1a...",
  "correlationId": "ab12...",
  "channel": "WhatsApp",
  "destination": "+15555550100",
  "content": "Your verification code is 7421",
  "attachments": [
    { "fileName": "invoice.pdf", "contentType": "application/pdf",
      "s3Uri": "s3://...", "sizeBytes": 12345, "caption": null }
  ],
  "enqueuedAt": "2026-06-06T20:11:00Z",
  "attempt": 1,
  "tenantId": "tenant-a"
}
```

Headers carry `x-correlation-id`, `x-tenant-id`, and a schema marker so
operators can trace and validate traffic with `kcat` or AKHQ.

### Apache Kafka

* **Topics**
  * `notifications.dispatch` — main work topic
  * `notifications.dlq` — dead letters with reason header
* **Producer** — idempotent, acks=all, lz4 compression, partition key =
  tenant id (falls back to destination) so per-tenant ordering is
  preserved.
* **Consumer** — manual commit, retries, exponential backoff, DLQ on
  permanent failure or attempt budget exhaustion.
* **Security** — `SecurityProtocol` and `SaslMechanism` configurable for
  MSK IAM / SASL/SCRAM.

### AWS services

| Service          | Purpose                                                   |
|------------------|-----------------------------------------------------------|
| **MSK**          | Managed Kafka clusters                                    |
| **S3**           | Attachment storage (presigned URLs handed to providers)   |
| **ECS/Fargate**  | Hosts the API and Worker                                 |
| **CloudWatch**   | Logs (via awslogs driver) and metric streams              |
| **Secrets Mgr**  | API tokens, Kafka credentials, DB connection strings      |
| **IAM**          | Task roles for AWS API access; no long-lived creds        |
| **ECR**          | Container registry for API & Worker images                |
| **ALB**          | (recommended) HTTPS termination in front of the API       |

### WhatsApp & Telegram

* **WhatsApp** — official Meta Cloud API. Text messages via
  `/messages`; documents via the same endpoint with a presigned S3
  URL handed to the provider. Idempotency, 401/429/5xx classification,
  per-status code retry decisions.
* **Telegram** — `Telegram.Bot` client. Markdown by default; documents
  streamed straight from S3. Surfaces 429 and `retry_after` from the
  Bot API as transient.

### Resilience

Every outbound HTTP call goes through a Polly v8 pipeline:

```csharp
builder
  .AddRetry(retry 3, exponential, jitter, handle 5xx + HttpRequestException)
  .AddCircuitBreaker(0.5 ratio, 10 throughput, 30s sampling, 15s break)
  .AddTimeout(20s);
```

In-process message handling adds its own backoff before republishing;
attempts > `MaxAttempts` (default 5) go to the DLQ.

### Security

* **TLS** everywhere; `RequireHttpsMetadata` is on by default (off in
  dev).
* **JWT bearer** authentication; authority and audience are config-driven
  so you can plug in any IdP (Cognito, Auth0, Keycloak, your own).
* **Secrets** never in the image — pulled at task start from AWS
  Secrets Manager and injected as env vars.
* **Audit** — every state transition is logged with correlation id
  and tenant id.

### Observability

* **Tracing** — OpenTelemetry with `AddSource("NotificationPlatform")`
  on the API and Worker. OTLP exporter sends to a collector, which
  fans out to Prometheus and a logging exporter.
* **Metrics** — ASP.NET Core, HttpClient, and runtime instrumentation
  are enabled. Custom counters live on the shared ActivitySource.
* **Logs** — Serilog with structured enrichment, console sink, and
  OTel sink. In production the awslogs driver ships JSON to
  CloudWatch Logs.
* **Health** — `/health/live` and `/health/ready` for liveness /
  readiness probes; S3 and Kafka checks are wired in.

### CI/CD

`.github/workflows/`

* `ci.yml` — restore, build (warnings as errors), test, build Docker
  images on PRs and main.
* `deploy.yml` — tag-driven deploy to ECS via OIDC, multi-env support
  via `workflow_dispatch`.

---

## Getting started

### Prerequisites

* .NET 8 SDK
* Docker (for the local stack)
* (optional) A WhatsApp Business number + Meta Cloud API access token
* (optional) A Telegram bot token from @BotFather

### Run the full stack locally

```bash
# Copy and edit env
cp .env.example .env

# Start Kafka, LocalStack (S3, Secrets Manager), the API, the Worker,
# an OpenTelemetry collector, Prometheus, and Grafana.
docker compose up -d

# Create the S3 bucket in LocalStack
aws --endpoint-url http://localhost:4566 s3 mb s3://notification-attachments

# Tail the logs
docker compose logs -f api worker
```

Once it's up:

* API: <http://localhost:8080/swagger>
* Health: <http://localhost:8080/health/live>
* Prometheus: <http://localhost:9090>
* Grafana: <http://localhost:3000> (admin / admin)

### Run the API alone (in-memory backends)

```bash
dotnet run --project src/Notification.Api
```

The default registration uses an in-memory repository and a Kafka
publisher that will throw until you point it at a real broker — fine
for UI smoke tests, not for end-to-end.

### Send a test notification

```bash
curl -X POST http://localhost:8080/api/v1/notifications \
  -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" \
  -d '{
    "channel": "Telegram",
    "destination": "123456789",
    "content": "Hello from the notification platform!"
  }'
```

Response (`202 Accepted`):

```json
{
  "notificationId": "8c1a7e9a-...",
  "correlationId": "ab12cd34-...",
  "message": { "schema": "1.0", "attempt": 1, ... }
}
```

Fetch its status:

```bash
curl http://localhost:8080/api/v1/notifications/8c1a7e9a-... \
  -H "Authorization: Bearer $TOKEN"
```

Upload an attachment first (multipart, max 25 MB):

```bash
curl -X POST http://localhost:8080/api/v1/attachments \
  -H "Authorization: Bearer $TOKEN" \
  -F "file=@invoice.pdf"
# -> 201 Created, body: { "fileName": "...", "s3Uri": "s3://...", ... }
```

Then reference the `s3Uri` in your enqueue request's `attachments` array.

### Run the tests

```bash
dotnet test
```

Unit tests cover the domain entity, validators, the enqueue handler, and
the in-memory repository. Integration tests use Testcontainers to spin
up real Kafka and Postgres instances (add as you wire them in).

---

## Production checklist

* [ ] Provision MSK cluster (or use a managed alternative) and put IAM
      auth / SASL in place
* [ ] Create the S3 bucket with bucket policies + KMS encryption
* [ ] Set up secrets in AWS Secrets Manager: WhatsApp token, Telegram
      token, Kafka bootstrap, JWT authority
* [ ] Provision an ECR repository per service
* [ ] Build the task definitions in `deploy/ecs/`
* [ ] Set up an ALB + ACM certificate in front of the API
* [ ] Enable CloudWatch alarms for DLQ depth, error rate, p99 latency
* [ ] Wire Grafana dashboards (see `deploy/grafana/`)
* [ ] Run a load test (k6 / NBomber) before cutting over
* [ ] Swap the in-memory repository for EF Core / Dapper + a real
      database (Postgres recommended)

---

## Roadmap

* **SMS** channel (Twilio / MessageBird adapters)
* **Email** channel (SES adapter)
* **Push** notifications (FCM / APNs)
* **Grafana dashboards** and **Prometheus alert rules**
* **Multi-tenant** controls (rate limits per tenant, per-tenant DLQ)
* **Database-backed** repository with EF Core
* **Replay tool** for DLQ messages

---

## License

MIT — see [LICENSE](LICENSE).
