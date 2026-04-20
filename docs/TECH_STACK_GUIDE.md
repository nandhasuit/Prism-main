# Prism Pipeline — Technology & Architecture Guide

> **Purpose:** Explains *what each technology and architectural component does* within this solution — not just what it is, but why it exists here and the specific role it plays in the pipeline.

## Table of Contents

1. [Architecture Pattern](#architecture-pattern)
2. [Pipeline Services — What Each Does](#pipeline-services--what-each-does)
3. [Core Libraries — What Each Does](#core-libraries--what-each-does)
4. [Technology Roles](#technology-roles)
   - [Apache Kafka](#apache-kafka)
   - [Azure Blob Storage](#azure-blob-storage)
   - [Azure SQL Database + EF Core](#azure-sql-database--ef-core)
   - [Azure Event Grid](#azure-event-grid)
   - [Azure Key Vault + Managed Identity](#azure-key-vault--managed-identity)
   - [Docker](#docker)
   - [Kubernetes / AKS](#kubernetes--aks)
5. [.NET Framework Features Used](#net-framework-features-used)
6. [Key Design Patterns](#key-design-patterns)
7. [Test Stack](#test-stack)
8. [CI/CD Pipeline](#cicd-pipeline)
9. [Local Development Stack](#local-development-stack)

---

## Architecture Pattern

**Event-Driven Microservices Pipeline**

The solution uses a **pipeline architecture** where independent microservice pods process data sequentially. Services do **not** call each other over HTTP. Instead, each stage:

1. Reads a message from a **Kafka topic** (its input)
2. Does its specific work (download, transform, validate, or persist)
3. Publishes a new message to the **next Kafka topic** (its output)

This means stages are completely decoupled — they can be restarted, scaled, or replaced independently without affecting other stages.

```
Webhook → [Kafka] → Ingestion → [Kafka] → Transform → [Kafka] → SchemaValidation
       → [Kafka] → RulesValidation → [Kafka] → Publishing → Azure SQL DB
```

Azure Blob Storage acts as the **shared file bus** between pods, since each stage runs in its own isolated container and cannot share a local filesystem.

---

## Pipeline Services — What Each Does

### prism-webhook (Port 8080)
**Role:** Pipeline entry point — the front door.

Receives HTTP `POST` requests from **Azure Event Grid** when a file is uploaded to Blob Storage. It:
- Validates the Event Grid request (handles the initial subscription handshake)
- Filters out internal blobs (`archive/`, `pipeline-temp/`) so the pipeline only triggers on real CU file uploads
- Extracts the `CuId` from the blob path to know which credit union the file belongs to
- Publishes a `BlobDiscoveredEvent` to Kafka to kick off the pipeline

Also runs a **BlobPollerService** background task (every 30 seconds) as a fallback in case the Event Grid webhook misses a notification.

---

### prism-ingestion (Port 8081)
**Role:** Stage 1 — Download and stage the source file.

Consumes `BlobDiscoveredEvent` from Kafka. It:
- Downloads the CU source file from `CreditUnionJson/` in Blob Storage to a local `/tmp` path
- Re-uploads it to `pipeline-temp/{correlationId}/source.json` so all subsequent pods can access it (cross-pod sharing)
- Creates a `kafka.BatchJourneys` record to track the full lifecycle of this batch
- Records a `PipelineStageTimings` entry for performance tracking

Produces `BlobDownloadCompletedEvent` so Transform knows where to find the staged file.

---

### prism-transform (Port 8082)
**Role:** Stage 2 — Parse and map the CU-specific file format into the canonical model.

Consumes `BlobDownloadCompletedEvent`. It:
- Downloads `pipeline-temp/{correlationId}/source.json`
- Calls the pluggable `ICanonicalPipeline.ProcessFileAsync()` — for `CreditUnionJson`, this is `CreditUnionJsonPipeline`, which parses the Keystone JSON export and maps it to canonical domain objects (`CuMember[]`, `CuAccount[]`, `CuLoan[]`, `CuTransaction[]`, `CuJointOwner[]`)
- Checks the error rate: if more than 20% of records fail to map, the batch is **aborted** (prevents publishing near-empty data sets)
- Serialises the result to `pipeline-temp/{correlationId}/result.json`

Produces `TransformCompletedEvent`.

---

### prism-schema-validation (Port 8083)
**Role:** Gate 1 — Structural integrity check.

Consumes `TransformCompletedEvent`. It:
- Downloads `result.json`
- Checks that the members array is non-empty and all `MemberId` values are non-null (minimum structural requirements for a valid batch)

**Pass:** Produces `SchemaValidationPassedEvent` — pipeline continues.
**Fail:** Routes the message to the DLQ — the entire batch is blocked. No partial data proceeds.

---

### prism-rules-validation (Port 8084)
**Role:** Gate 2 — Business rule enforcement.

Consumes `SchemaValidationPassedEvent`. It:
- Downloads `result.json`
- Runs business rules: credit score range (300–850), DTI ratio (0.00–2.00), non-negative balances, referential integrity of joint owners, duplicate member detection
- **Strips** records that fail rules (rather than blocking the whole batch) so clean records still proceed
- Re-uploads the cleaned `result.json`
- Writes a `validation.json` sidecar capturing row-count snapshots at each stage (Source → Transformed → ReadyForProd) plus Gate 1 and Gate 2 results

Produces `BusinessRuleValidationPassedEvent` with paths to both files.

---

### prism-publishing (Port 8085)
**Role:** Terminal stage — persist to database, reconcile, and clean up.

Consumes `BusinessRuleValidationPassedEvent`. It:
- Downloads `result.json` and `validation.json`
- Bulk-upserts canonical data into Azure SQL (`cfl.CU_Members`, `cfl.CU_Accounts`, `cfl.CU_Loans`, `cfl.CU_Transactions`, `cfl.CU_JointOwners`, `cfl.IngestionBatches`, `cfl.CU_Registry`)
- Runs **Gate 3** reconciliation: queries actual row counts from the DB after insert and compares them against the expected `ReadyForProdSnapshot` counts. Flags any discrepancy in `audit.PipelineValidationReports`
- Moves the source file from `CreditUnionJson/` to `archive/CreditUnionJson/`
- Deletes all three `pipeline-temp/{correlationId}/` blobs (source, result, validation)
- Marks `kafka.BatchJourneys` as `Completed`
- Fires external telemetry events via `CuPipeline.Observability`

---

### prism-observability (Port 8086)
**Role:** Passive monitoring — collects Kafka and Kubernetes health metrics.

Runs two background services:

**KafkaMetricsCollectorService** (every 60s):
- Polls the Kafka `AdminClient` for topic offsets and consumer group lag
- Writes to `kafka.TopicOffsets` and `kafka.ConsumerGroupLags`
- Lets operators detect stalled consumers before messages pile up

**DlqMonitorService**:
- Subscribes to all DLQ topics (`*_dlq`)
- Writes every failed message to `kafka.DlqEvents` with the full original payload
- Enables post-mortem investigation and manual replay

**ContainerTelemetryCollectorService** (every 60s):
- Uses the Kubernetes API (in-cluster ServiceAccount) to collect pod/node health and cluster warning events
- Writes to `container_telemetry.*` tables — feeds the AKS Health dashboard

---

## Core Libraries — What Each Does

### Prism.Pipeline.Core
Contracts and shared primitives used by all services. Contains:
- `ICanonicalPipeline` — the interface every CU format pipeline must implement
- `IFileReader` / `FileReaderFactory` — reads files from Blob Storage by extension
- Base domain models and event record definitions
- No runtime service dependencies — pure contracts

### Prism.Pipeline.Messaging
Kafka event payload records (`BlobDiscoveredEvent`, `TransformCompletedEvent`, etc.). Intentionally has **no runtime dependencies** — it is a pure data-contract library referenced by both producers and consumers to ensure type safety across service boundaries.

### Prism.Pipeline.Kafka
All Kafka wiring:
- `KafkaProducerService` — generic typed producer, handles serialisation to JSON
- `KafkaConsumerService` — generic typed consumer, handles deserialisation
- `TopicProvisioner` — creates all Kafka topics (5 main + 5 DLQ per CU) on startup using `AdminClient`
- Registered via `builder.Services.AddKafka()`

### Prism.Pipeline.Listeners
Base classes for the pipeline stage pattern:
- `KafkaStageListenerBase<TInput, TOutput>` — **Template Method** pattern. Defines the consume → process → produce → commit flow, including retry logic (3 attempts, 1000ms backoff) and DLQ routing on exhaustion. Each service inherits from this and only implements `ProcessAsync()`

### Prism.Pipeline.Persistence
All database access:
- `PipelineDbContext` — EF Core context for `kafka.*` and `container_telemetry.*` tables (pipeline metadata)
- `CanonicalDbContext` — EF Core context for `cfl.*` and `audit.*` tables (CU data)
- Repository implementations: `ICanonicalRepository`, `IPipelineResultRepository`, `IPipelineValidationRepository`
- EF Core migrations are stored here; `db-migrate-job` runs them on deployment

### Prism.Pipeline.CreditUnionJson
The format-specific pipeline for the Keystone JSON export format:
- `CreditUnionJsonPipeline` implements `ICanonicalPipeline`
- Contains all mapping logic: Keystone members → `CuMember`, shares → `CuAccount` + `CuTransaction`, loans → `CuLoan`, joint owners → `CuJointOwner`
- Adding a new CU format means adding a new library like this one and registering it — no changes to pipeline services

### Prism.Pipeline.Runner
Console entry point for running the full pipeline locally as a single process (development convenience). In production each service has its own `Program.cs`.

---

## Technology Roles

### Apache Kafka
**What it does here:** Acts as the **message bus between all pipeline stages**.

Each stage reads from one topic and writes to the next. Kafka provides:
- **Durability** — messages are persisted to disk (7-day retention), so if a pod restarts mid-pipeline, it replays from where it left off
- **Offset management** — offsets are only committed after `ProcessAsync()` succeeds, ensuring at-least-once processing (no message loss)
- **Multi-tenancy** — each CU gets its own set of topics (`{cuId}_*_listener`), isolating CU data flows from one another
- **DLQ topics** — failed messages are routed to `{cuId}_{stage}_dlq` rather than being lost

Running in **KRaft mode** (Kafka 7.6.0) — no Zookeeper dependency required.

---

### Azure Blob Storage
**What it does here:** Serves two distinct roles.

**1. Source drop zone (`CreditUnionJson/`):** Credit unions upload their data files here. The Webhook or BlobPoller detects new files and triggers the pipeline.

**2. Cross-pod file bus (`pipeline-temp/`):** Because each stage runs in a separate pod with an isolated filesystem, files cannot be passed by local path. Blob Storage is the shared medium — Ingestion uploads `source.json`, Transform produces `result.json`, RulesValidation produces `validation.json`. Each subsequent stage downloads the file it needs.

Files in `pipeline-temp/` are ephemeral — Publishing deletes them after a successful run. Source files are archived to `archive/CreditUnionJson/` for 30-day retention.

---

### Azure SQL Database + EF Core
**What it does here:** Stores two categories of data.

**Pipeline metadata (`kafka.*`, `container_telemetry.*` — via `PipelineDbContext`):**
- `kafka.BatchJourneys` — full lifecycle record of every pipeline run (timestamps, record counts, status)
- `kafka.PipelineStageTimings` — duration of each stage per batch (performance tracking)
- `kafka.DlqEvents` — full payload of every failed message (debugging)
- `kafka.TopicOffsets` / `kafka.ConsumerGroupLags` — Kafka health metrics
- `kafka.WebhookEvents` — audit of every Event Grid request received
- `container_telemetry.*` — pod/node health snapshots from Kubernetes

**Canonical CU data (`cfl.*`, `audit.*` — via `CanonicalDbContext`):**
- `cfl.CU_Members`, `cfl.CU_Accounts`, `cfl.CU_Loans`, `cfl.CU_Transactions`, `cfl.CU_JointOwners` — the processed, validated credit union data
- `audit.PipelineValidationReports` — full Gate 1/2/3 reconciliation report per batch

**EF Core 8.0** handles schema migrations (run as a one-shot Kubernetes Job on deployment) and all CRUD via strongly-typed `DbContext` and LINQ queries.

---

### Azure Event Grid
**What it does here:** Provides **instant file-upload detection**.

When a CU drops a file into `CreditUnionJson/`, Event Grid fires a `BlobCreated` event to the Webhook's public HTTP endpoint within seconds. This eliminates the latency of polling.

The 30-second `BlobPollerService` in the Ingestion pod exists as a **fallback** in case Event Grid delivery fails or the webhook is temporarily unavailable.

---

### Azure Key Vault + Managed Identity
**What it does here:** Manages secrets without embedding credentials in code or config files.

- SQL connection strings, Blob Storage keys, and telemetry connection strings are stored in Key Vault
- Kubernetes pods authenticate to Key Vault using **Azure Managed Identity** (no passwords or certificates to rotate manually)
- In the Kubernetes deployment, secrets are injected as environment variables from `prism-pipeline-secrets`
- Follows 12-Factor App methodology: no secrets in source control

---

### Docker
**What it does here:** Packages each microservice into a portable, reproducible container image.

Each service has a **multi-stage Dockerfile**:
1. `build` stage — compiles and publishes the .NET app
2. `runtime` stage — copies only the published output into a minimal `mcr.microsoft.com/dotnet/aspnet:8.0` base image

This keeps images small (no SDK in production) and ensures consistent environments from developer laptop to AKS.

Images are pushed to **Azure Container Registry (ACR)** tagged with both `:latest` and the Git commit SHA for rollback traceability.

A shared `NuGet.Docker.Config` routes local NuGet packages (`CuPipeline.Observability`, `Prism.Pipeline.Validation`) from the `nuget-packages/` directory during the Docker build — these are packed from source before running `docker build`.

---

### Kubernetes / AKS
**What it does here:** Orchestrates all 7 service pods in production.

Key responsibilities:

| Feature | How it's used |
|---------|--------------|
| **Deployments** | Each service runs as a K8s Deployment in the `prism` namespace |
| **Init containers** | Every pod waits for Kafka to be healthy before starting (`kafka-topics --list`) |
| **Health probes** | Liveness + Readiness probes on `GET /healthz` detect and restart unhealthy pods |
| **Resource limits** | CPU/memory requests and limits set per service (Transform gets more memory for JSON parsing) |
| **Jobs** | `db-migrate-job` runs EF Core migrations; `topic-provisioner-job` creates Kafka topics — both are one-shot on deployment |
| **ConfigMap** | Non-sensitive config (Kafka bootstrap, CU IDs, container names) |
| **Secret** | Sensitive config (SQL/Blob connection strings) — base64-encoded, mounted as env vars |
| **Ingress** | NGINX ingress exposes only the Webhook publicly (TLS via Let's Encrypt); all other services are internal `ClusterIP` |
| **RBAC** | `prism-observability` ServiceAccount has minimal K8s API permissions (read pods, events, nodes) |

---

## .NET Framework Features Used

| Feature | Where / Purpose |
|---------|----------------|
| **`IHostedService` / `BackgroundService`** | All Kafka listeners and metric collectors run as long-lived background tasks within the ASP.NET Core host |
| **`IOptions<T>`** | Strongly-typed configuration binding for `KafkaOptions`, `PipelineOptions`, `BlobStorageOptions` |
| **`Microsoft.Extensions.DependencyInjection`** | Constructor injection throughout — all services, repositories, pipelines, and Kafka clients are registered in DI |
| **`IConfiguration` + `AddEnvironmentVariables()`** | 12-factor config: `appsettings.json` as base, environment variables override at runtime (double-underscore convention for nested keys) |
| **`System.Text.Json`** | JSON serialisation/deserialisation of Kafka event payloads and Blob Storage files — no Newtonsoft.Json dependency |
| **EF Core Migrations** | Schema-as-code: database schema is versioned alongside the application and applied at deploy time via a K8s Job |
| **`IServiceScope`** | Publishing listener creates a scoped `DbContext` per message to avoid long-lived EF Core context issues in background services |
| **`CancellationToken` propagation** | Graceful shutdown: all listeners and background services respond to the host's cancellation token and stop cleanly |

---

## Key Design Patterns

### Pipeline Pattern (ICanonicalPipeline)
The pipeline's core extensibility mechanism. `ICanonicalPipeline` defines a single contract (`ProcessFileAsync()`). Each credit union's file format gets its own implementation (currently `CreditUnionJsonPipeline`). The pipeline services never reference the concrete pipeline — only the interface — so a new CU format is added by implementing this interface and registering it, with zero changes to the pipeline services.

### Template Method (KafkaStageListenerBase)
Defines the fixed skeleton of a pipeline stage:
```
Consume → [ProcessAsync()] → Produce → CommitOffset
         ↑ only this is overridden
```
Retry logic (3 attempts, 1000ms backoff) and DLQ routing are implemented once in the base class. Each service inherits and only implements `ProcessAsync()`.

### Repository Pattern
Database access is abstracted behind `ICanonicalRepository`, `IPipelineResultRepository`, and `IPipelineValidationRepository`. Services depend on these interfaces, not on `DbContext` directly — making them independently testable with mocked repositories.

### Options Pattern
All external configuration is bound to typed POCO classes (`KafkaOptions`, `PipelineOptions`, `BlobStorageOptions`) via `IOptions<T>`. Services declare a constructor dependency on `IOptions<T>` rather than reading raw `IConfiguration` strings.

### Factory Pattern
`FileReaderFactory` returns the appropriate `IFileReader` implementation based on file extension. `ICanonicalPipeline` resolution in the Transform service selects the right pipeline based on the `CuId` from the Kafka message.

---

## Test Stack

| Library | Role |
|---------|------|
| **xUnit 2.9.2** | Test framework — `[Fact]` for single-case tests, `[Theory]` + `[InlineData]` for parameterised tests |
| **Moq 4.20.72** | Creates mocks of interfaces (e.g., `ICanonicalRepository`, `IKafkaProducerService`) to isolate units under test |
| **FluentAssertions 6.12.2** | Readable assertion syntax (`result.Should().BeEquivalentTo(expected)`) with better failure messages than `Assert.*` |
| **coverlet.collector** | Measures code coverage during `dotnet test` runs |

Tests follow the **Arrange / Act / Assert** structure. Builder helpers construct complex test objects. Fake providers (`FakeCanonicalPipeline`) replace real implementations for deterministic tests.

---

## CI/CD Pipeline

**File:** `.github/workflows/docker-push.yml`

**Triggers:** Push to `developement`, `feature/CCCU`, or `main` branches, or manual dispatch.

**What it does:**

1. **Matrix build** — builds all 9 Docker images in **parallel** (one GitHub Actions job per service), using per-service cache keys to avoid invalidating other services' caches on unrelated changes
2. **Tags** each image with both `:latest` and `:${github.sha}` for rollback traceability
3. **Pushes** to Azure Container Registry (`prism.azurecr.io`)

**Prerequisites (run locally before first deploy):**
```bash
# Pack external NuGet packages needed by Docker builds
dotnet pack CuPipeline/DataValidationApp -o nuget-packages/
dotnet pack CuPipeline/TelemetryApp -o nuget-packages/

# Login and push
az login && az acr login --name prism
docker build -f k8s/dockerfiles/Dockerfile.webhook -t prism.azurecr.io/prism-webhook:latest .
docker push prism.azurecr.io/prism-webhook:latest
```

**Kubernetes apply order** (dependencies matter):
```bash
kubectl apply -f k8s/secret.yaml                          # Secrets first
kubectl apply -f k8s/configmap.yaml                       # Config
kubectl apply -f k8s/rbac-observability.yaml              # RBAC for observability pod
kubectl apply -f k8s/kafka.yaml                           # Kafka must be up before services
kubectl apply -f k8s/jobs/topic-provisioner-job.yaml      # Create Kafka topics
kubectl apply -f k8s/jobs/db-migrate-job.yaml             # Run EF migrations
kubectl apply -f k8s/*.yaml                               # All service deployments
```

---

## Local Development Stack

`docker-compose.yml` provides a full local environment:

| Container | Image | Purpose |
|-----------|-------|---------|
| **kafka** | `confluentinc/cp-kafka:7.6.0` | Local Kafka broker (KRaft, single node) |
| **kafka-ui** | Kafka UI | Browse topics and messages at `http://localhost:8080` |
| **sqlserver** | `mcr.microsoft.com/mssql/server:2022-latest` | Local Azure SQL substitute at `localhost:1433` |
| **azurite** | `mcr.microsoft.com/azure-storage/azurite` | Azure Blob Storage emulator at `http://localhost:10000` |

```bash
# Start local stack
docker compose up -d

# Apply migrations
dotnet ef database update --project src/Prism.Pipeline.Persistence

# Run a specific service
dotnet run --project src/Prism.Pipeline.Service.Ingestion
```

`appsettings.Development.json` (gitignored) overrides connection strings to point at the local Docker containers instead of Azure.
