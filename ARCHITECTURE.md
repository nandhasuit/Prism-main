# Prism Pipeline — Architecture & Flow

## Table of Contents
1. [Overview](#overview)
2. [High-Level Architecture](#high-level-architecture)
3. [Microservices](#microservices)
4. [End-to-End Pipeline Flow](#end-to-end-pipeline-flow)
5. [Kafka Topics & Events](#kafka-topics--events)
6. [Azure Blob Storage Structure](#azure-blob-storage-structure)
7. [Validation Gates](#validation-gates)
8. [Database Schema](#database-schema)
9. [Kubernetes Deployment](#kubernetes-deployment)
10. [Configuration](#configuration)
11. [Observability & Telemetry](#observability--telemetry)
12. [Error Handling & Dead Letter Queue](#error-handling--dead-letter-queue)
13. [Container Telemetry](#container-telemetry)

---

## Overview

The Prism Pipeline is a **microservices-based data ingestion pipeline** that processes credit union (CU) data files from Azure Blob Storage, transforms them into a canonical format, validates them through three quality gates, and persists the results to Azure SQL Database.

The pipeline is triggered either by **Azure Event Grid** (instant, on file upload) or a **30-second polling fallback**. Each stage is an independent Kubernetes pod communicating exclusively through **Apache Kafka** topics.

---

## High-Level Architecture

```
┌─────────────────────────────────────────────────────────────────────────┐
│                          Azure Blob Storage                             │
│                                                                         │
│  CreditUnionJson/          pipeline-temp/{correlationId}/   archive/   │
│  ├── export.json  ──────►  ├── source.json                  ├── ...    │
│                            ├── result.json                             │
│                            └── validation.json                         │
└───────────────────────────────────┬─────────────────────────────────────┘
                                    │ BlobCreated Event
                                    ▼
┌───────────────┐         ┌─────────────────┐
│  Azure Event  │────────►│   Webhook :8080  │  (or 30s BlobPollerService)
│     Grid      │         └────────┬────────┘
└───────────────┘                  │ BlobDiscoveredEvent
                                   ▼
                          ┌─────────────────┐
                          │  Ingestion :8081 │  Stage 1 — Download & Stage
                          └────────┬────────┘
                                   │ BlobDownloadCompletedEvent
                                   ▼
                          ┌─────────────────┐
                          │  Transform :8082 │  Stage 2 — Parse & Map
                          └────────┬────────┘
                                   │ TransformCompletedEvent
                                   ▼
                          ┌──────────────────────┐
                          │ Schema Valid. :8083   │  Gate 1 — Structural Check
                          └────────┬─────────────┘
                                   │ SchemaValidationPassedEvent
                                   ▼
                          ┌──────────────────────┐
                          │  Rules Valid. :8084   │  Gate 2 — Business Rules
                          └────────┬─────────────┘
                                   │ BusinessRuleValidationPassedEvent
                                   ▼
                          ┌─────────────────┐
                          │ Publishing :8085 │  Gate 3 — Persist & Reconcile
                          └────────┬────────┘
                                   │
                          ┌────────▼────────┐
                          │  Azure SQL DB   │
                          │  cfl.* tables   │
                          └─────────────────┘

Supporting Services:
  Observability :8086 ──► kafka.TopicOffsets, ConsumerGroupLags, DlqEvents
```

---

## Microservices

### Pipeline Services

| Service | Port | Role |
|---------|------|------|
| **prism-webhook** | 8080 | HTTP gateway. Receives Azure Event Grid `BlobCreated` notifications, filters internal blobs (`archive/`, `pipeline-temp/`), extracts CU ID, and publishes `BlobDiscoveredEvent` to Kafka. |
| **prism-ingestion** | 8081 | Stage 1. Downloads source blob from `CreditUnionJson/`, uploads to `pipeline-temp/{correlationId}/source.json` for cross-pod sharing, writes `kafka.BatchJourneys`. Also runs a 30-second fallback `BlobPollerService`. |
| **prism-transform** | 8082 | Stage 2. Downloads from `pipeline-temp`, runs `ICanonicalPipeline.ProcessFileAsync()` to parse the CU-specific JSON format into canonical domain objects, serialises result to `pipeline-temp/{correlationId}/result.json`. |
| **prism-schema-validation** | 8083 | Gate 1. Validates structural integrity (members exist, required IDs present). Hard-stops batch on failure by routing to DLQ. |
| **prism-rules-validation** | 8084 | Gate 2. Runs business rules (credit score 300–850, DTI 0–2.00, non-negative balances, referential integrity). Strips hard-failing records and writes a validation sidecar (`validation.json`) with Gate 1 & 2 snapshots. |
| **prism-publishing** | 8085 | Terminal stage. Bulk-upserts canonical data to `cfl.*` SQL tables, runs Gate 3 post-save reconciliation, archives source blob to `archive/`, deletes all `pipeline-temp/` blobs, and marks `kafka.BatchJourneys` as `Completed`. |

### Supporting Service

| Service | Port | Role |
|---------|------|------|
| **prism-observability** | 8086 | Two background services: `KafkaMetricsCollectorService` (polls Kafka AdminClient every 60s → `kafka.TopicOffsets`, `kafka.ConsumerGroupLags`) and `DlqMonitorService` (subscribes to all DLQ topics → `kafka.DlqEvents`). |

---

## End-to-End Pipeline Flow

### Step-by-Step

```
1. FILE DROP
   A CU uploads a JSON file to:
   Azure Blob Storage → prism container → CreditUnionJson/export.json

2. TRIGGER (Webhook — instant)
   Azure Event Grid fires BlobCreated event
   → Webhook pod receives POST /webhooks/blob-events
   → Filters: skips archive/ and pipeline-temp/ blobs
   → Extracts CuId from blob path
   → Publishes BlobDiscoveredEvent(CuId, BlobUri, CorrelationId) to Kafka

   TRIGGER FALLBACK (BlobPollerService — every 30s)
   → IngestionListener pod's BlobPollerService lists CreditUnionJson/ prefix
   → Publishes BlobDiscoveredEvent for each blob found

3. INGESTION (prism-ingestion)
   Consumes: BlobDiscoveredEvent
   → Downloads CreditUnionJson/export.json → local /tmp file
   → Uploads /tmp file → pipeline-temp/{correlationId}/source.json (cross-pod sharing)
   → Creates kafka.BatchJourneys record (FinalStatus = "InProgress")
   → Records PipelineStageTimings
   Produces: BlobDownloadCompletedEvent(TempFilePath = "pipeline-temp/.../source.json")

4. TRANSFORM (prism-transform)
   Consumes: BlobDownloadCompletedEvent
   → Downloads pipeline-temp/{correlationId}/source.json → local /tmp
   → Calls CreditUnionJsonPipeline.ProcessFileAsync()
     - Deserialises Keystone JSON export
     - Maps Members → CuMember[]
     - Maps Shares → CuAccount[] + CuTransaction[]
     - Maps Loans → CuLoan[]
     - Maps JointOwners → CuJointOwner[]
   → Checks error rate vs BatchAbortThresholdPercent (default 20%)
   → Serialises CanonicalPipelineResult → pipeline-temp/{correlationId}/result.json
   Produces: TransformCompletedEvent(ResultFilePath = "pipeline-temp/.../result.json")

5. SCHEMA VALIDATION — Gate 1 (prism-schema-validation)
   Consumes: TransformCompletedEvent
   → Downloads result.json, deserialises CanonicalPipelineResult
   → Validates: members array is non-empty, all MemberIds are non-null
   → PASS: Produces SchemaValidationPassedEvent (passes ResultFilePath forward)
   → FAIL: Produces SchemaValidationFailedEvent → DLQ (batch blocked)

6. RULES VALIDATION — Gate 2 (prism-rules-validation)
   Consumes: SchemaValidationPassedEvent
   → Downloads result.json
   → Runs IPipelineValidationService.RunGate1And2():
     - Credit score: 300–850
     - Debt-to-income ratio: 0.00–2.00
     - Non-negative balances (accounts, loans, transactions)
     - Referential integrity: joint owners must reference valid members
     - Duplicate member ID detection
   → Strips hard-failing records from result
   → Re-uploads cleaned result → pipeline-temp/{correlationId}/result.json
   → Writes validation sidecar → pipeline-temp/{correlationId}/validation.json
     (contains SourceSnapshot, TransformedSnapshot, ReadyForProdSnapshot, Gate1, Gate2)
   Produces: BusinessRuleValidationPassedEvent(ResultFilePath, ValidationFilePath)

7. PUBLISHING — Gate 3 (prism-publishing)
   Consumes: BusinessRuleValidationPassedEvent
   → Downloads result.json & validation.json
   → Calls ICanonicalRepository.SaveAsync() → bulk upserts to:
     cfl.CU_Members, cfl.CU_Accounts, cfl.CU_Loans,
     cfl.CU_Transactions, cfl.CU_JointOwners,
     cfl.IngestionBatches, cfl.CU_Registry
   → Queries ProdSnapshot from DB (actual row counts after insert)
   → Runs RunGate3AndBuildReport() (pre-save vs post-save reconciliation)
   → Saves full PipelineValidationReport → audit.PipelineValidationReports
   → Archives source: CreditUnionJson/export.json → archive/CreditUnionJson/export.json
   → Deletes pipeline-temp blobs: source.json, result.json, validation.json
   → Updates kafka.BatchJourneys: FinalStatus = "Completed", PublishedAt, RecordsOut
   → Fires telemetry: TrackIngestionCompletedAsync, TrackRunCompletedAsync
```

### Cross-Pod Data Sharing via pipeline-temp

Because each stage runs in a separate pod with an isolated filesystem, files cannot be passed by local path. Instead, **Azure Blob Storage acts as the shared file bus**:

```
Ingestion Pod          Azure Blob Storage          Transform Pod
     │                        │                         │
     │── Upload ─────────────►│ pipeline-temp/{id}/     │
     │   source.json          │   source.json ─────────►│ Download
     │                        │                         │
     │                        │ pipeline-temp/{id}/     │
     │                        │   result.json ◄─────────│ Upload
     │                        │       │                 │
     │                        │       └────────────────►│ (next stage downloads)
```

The `CorrelationId` (GUID) generated at trigger time threads through all 5 stages, uniquely identifying each batch run.

---

## Kafka Topics & Events

### Topics (per Credit Union)

For `CreditUnionJson`, the naming convention is `{cuId_lowercase}_{stage}_listener`:

| Topic | Producer | Consumer | Message |
|-------|----------|----------|---------|
| `creditunionjson_ingestion_listener` | Webhook / BlobPollerService | IngestionListener | `BlobDiscoveredEvent` |
| `creditunionjson_transform_listener` | IngestionListener | TransformListener | `BlobDownloadCompletedEvent` |
| `creditunionjson_schema_validation_listener` | TransformListener | SchemaValidationListener | `TransformCompletedEvent` |
| `creditunionjson_rules_validation_listener` | SchemaValidationListener | RulesValidationListener | `SchemaValidationPassedEvent` |
| `creditunionjson_publishing_listener` | RulesValidationListener | PublishingListener | `BusinessRuleValidationPassedEvent` |
| `creditunionjson_ingestion_dlq` | IngestionListener | DlqMonitorService | `BlobDiscoveredEvent` (failed) |
| `creditunionjson_transform_dlq` | TransformListener | DlqMonitorService | `BlobDownloadCompletedEvent` (failed) |
| `creditunionjson_schema_validation_dlq` | SchemaValidationListener | DlqMonitorService | `TransformCompletedEvent` (failed) |
| `creditunionjson_rules_validation_dlq` | RulesValidationListener | DlqMonitorService | `SchemaValidationPassedEvent` (failed) |
| `creditunionjson_publishing_dlq` | PublishingListener | DlqMonitorService | `BusinessRuleValidationPassedEvent` (failed) |

**Kafka Configuration:**
- Bootstrap Servers: `kafka:9092` (internal AKS DNS)
- Consumer Group Prefix: `prism-pipeline`
- Consumer Groups: `prism-pipeline-{cuId}-{stage}` (e.g., `prism-pipeline-CreditUnionJson-ingestion`)
- Partitions: 1 per topic
- Retention: 7 days

### Event Payloads

```
BlobDiscoveredEvent
  CuId, BlobUri, FileName, DiscoveredAt, CorrelationId

BlobDownloadCompletedEvent
  CuId, TempFilePath (pipeline-temp blob name), FileExtension,
  CorrelationId, OriginalBlobName

TransformCompletedEvent
  CuId, BatchId, MemberCount, ErrorCount, ResultFilePath,
  CorrelationId, OriginalBlobName

SchemaValidationPassedEvent
  CuId, BatchId, ResultFilePath, CorrelationId, OriginalBlobName

BusinessRuleValidationPassedEvent
  CuId, BatchId, ResultFilePath, ValidationFilePath,
  Warnings[], CorrelationId, OriginalBlobName

StageFailedEvent (sent to DLQ on unrecoverable error)
  CuId, StageName, OriginalTopic, Reason,
  OriginalPayload (JSON), CorrelationId, Timestamp
```

---

## Azure Blob Storage Structure

**Container:** `prism`

```
prism/
│
├── CreditUnionJson/                    ← Drop zone for incoming CU data files
│   └── keystone_full_export.json       ← BlobPoller and Webhook watch this prefix
│
├── pipeline-temp/                      ← Transient inter-stage handoff (auto-cleaned)
│   └── {CorrelationId}/
│       ├── source.json                 ← Written by Ingestion, read by Transform
│       ├── result.json                 ← Written by Transform, read by Schema/Rules/Publishing
│       └── validation.json            ← Written by RulesValidation, read by Publishing
│
└── archive/                            ← Long-term storage of processed source files
    └── CreditUnionJson/
        └── keystone_full_export.json   ← Moved here by Publishing after success
```

**Blob Lifecycle:**
1. User drops file into `CreditUnionJson/`
2. Pipeline creates `pipeline-temp/{guid}/source.json`, `result.json`, `validation.json`
3. On Publishing success: source archived, all 3 pipeline-temp blobs deleted
4. `CreditUnionJson/` is empty again — ready for next file

---

## Validation Gates

### Gate 1 — Structural Validation (SchemaValidationListener)

**Checks:**
- Members array is not empty
- Every member has a non-null `MemberId`

**On Failure:** Routes entire batch to DLQ — pipeline blocked.

---

### Gate 2 — Business Rules (RulesValidationListener)

**Checks:**

| Rule | Condition |
|------|-----------|
| Credit Score | Must be between 300 and 850 |
| Debt-to-Income Ratio | Must be between 0.00 and 2.00 |
| Account Balance | Must be ≥ 0 |
| Loan Balance | Must be ≥ 0 |
| Transaction Amount | Must be ≥ 0 |
| Referential Integrity | Joint owner primary and joint MemberIds must exist in the member list |
| Duplicate Members | No duplicate MemberIds within the batch |

**On Failure:** Hard-failing records are **stripped** from the result (batch continues with clean records). Failures are logged to `audit.PipelineValidationReports`.

**Outputs:**
- `ValidationSidecar` (validation.json) with:
  - `SourceSnapshot` — row counts at source
  - `TransformedSnapshot` — row counts after transform
  - `ReadyForProdSnapshot` — row counts after rules filtering
  - `Gate1` and `Gate2` results

---

### Gate 3 — Post-Save Reconciliation (PublishingListener)

**Checks:** Compares `ReadyForProdSnapshot` (expected) against `ProdSnapshot` (actual rows queried from DB after insert).

**On Failure:** Error logged — data is already saved. Report is marked as failed/partial.

**Output:** Complete `PipelineValidationReport` saved to `audit.PipelineValidationReports` covering all 3 gates.

---

## Database Schema

### PipelineDbContext (Pipeline infrastructure tables)

```
kafka.BatchJourneys
  Id, CorrelationId, CuId, BlobName, BatchId
  FinalStatus (InProgress | Completed | Failed)
  IngestedAt, TransformedAt, SchemaValidatedAt, RulesValidatedAt, PublishedAt
  RecordsIn, RecordsOut, RecordsDropped, TotalDurationMs

kafka.PipelineStageTimings
  Id, CorrelationId, CuId, StageName
  StartedAt, CompletedAt, DurationMs

kafka.DlqEvents
  Id, CorrelationId, CuId, StageName, Topic
  Reason, OriginalPayload, ReceivedAt

kafka.TopicOffsets
  Id, Topic, Partition, Offset, CollectedAt

kafka.ConsumerGroupLags
  Id, GroupId, Topic, Partition, Lag, CollectedAt

kafka.WebhookEvents
  Id, CorrelationId, CuId, BlobName, EventType
  Status (ValidationHandshake | Accepted | Skipped | Error)
  ErrorMessage, ReceivedAt, ProcessingDurationMs
```

### CanonicalDbContext (CU data — existing CFL tables)

```
cfl.CU_Registry       — Credit union metadata (CuId, CuName, CoreBankingSystem, ...)
cfl.CU_Members        — Member demographics (MemberId PK, CuId, Name, Status, ...)
cfl.CU_Accounts       — Share/deposit accounts (AccountId PK, MemberId FK, Balance, ...)
cfl.CU_Loans          — Loan records (LoanId PK, MemberId FK, Balance, ...)
cfl.CU_Transactions   — Transaction history (TransactionId PK, AccountId FK, Amount, ...)
cfl.CU_JointOwners    — Joint ownership (PrimaryMemberId, JointMemberId, AccountId)
cfl.IngestionBatches  — Batch metadata (RowsRead, RowsLoaded, RowsFailed, Status)

audit.PipelineValidationReports
  IngestionBatchId, CuId, SourceFileName, ReportedAt
  OverallStatus, AllGatesPassed
  Gate1Passed, Gate1ErrorCount
  Gate2Passed, Gate2ErrorCount
  Gate3Passed, Gate3ErrorCount
  SourceMemberCount, ProdMemberCount (+ Account, Loan, Transaction counts)
  DqBlocked, DqWarnings
  GateDetailsJson (full detail blob)
```

---

## Kubernetes Deployment

**Namespace:** `prism`

### Pods & Resources

| Deployment | Replicas | CPU Request/Limit | Memory Request/Limit | Port |
|------------|----------|-------------------|----------------------|------|
| prism-webhook | 2 | 50m / 200m | 128Mi / 256Mi | 8080 |
| prism-ingestion | 1 | 50m / 300m | 256Mi / 512Mi | 8081 |
| prism-transform | 1 | 200m / 600m | 512Mi / 1Gi | 8082 |
| prism-schema-validation | 1 | 100m / 300m | 256Mi / 512Mi | 8083 |
| prism-rules-validation | 1 | 150m / 400m | 256Mi / 512Mi | 8084 |
| prism-publishing | 1 | 100m / 300m | 256Mi / 512Mi | 8085 |
| prism-observability | 1 | 50m / 150m | 128Mi / 256Mi | 8086 |

### Startup Init Container

All 7 pods have an `init` container that waits for Kafka to be ready before starting:
```
kafka-topics --bootstrap-server kafka:9092 --list
```

### Health Checks

All pods expose `GET /healthz` returning `200 OK`. Probes are configured per port (8080–8086).

| Probe | Initial Delay | Period | Failure Threshold |
|-------|--------------|--------|-------------------|
| Liveness | 40s | 15s | 3 |
| Readiness | 30s | 10s | 3 |

### Startup Jobs

| Job | Purpose |
|-----|---------|
| `topic-provisioner-job` | Creates all 10 Kafka topics (5 main + 5 DLQ) for each active CU |
| `db-migrate-job` | Runs EF Core migrations against the SQL database |

### External Ingress (Webhook only)

```
Host: prism-app.southcentralus.cloudapp.azure.com
TLS: Let's Encrypt (cert-manager)
Paths: /webhooks/* → prism-webhook:8080
       /healthz    → prism-webhook:8080
```

All other services are `ClusterIP` (internal Kafka communication only).

---

## Configuration

### ConfigMap (`prism-pipeline-config`)

| Key | Value | Mapped To |
|-----|-------|-----------|
| `KAFKA__BOOTSTRAPSERVERS` | `kafka:9092` | `Kafka:BootstrapServers` |
| `KAFKA__CONSUMERGROUPPREFIX` | `prism-pipeline` | `Kafka:ConsumerGroupPrefix` |
| `PIPELINE__ACTIVECUIDS__0` | `CreditUnionJson` | `Pipeline:ActiveCuIds[0]` |
| `BlobStorage__ContainerName` | `prism` | `BlobStorage:ContainerName` |
| `CuPipeline__Observability__PipelineId` | `Prism` | `CuPipeline:Observability:PipelineId` |

> Double-underscore (`__`) is the .NET convention for nested config keys via `AddEnvironmentVariables()`.

### Secret (`prism-pipeline-secrets`)

| Key | Purpose |
|-----|---------|
| `SQL_CONNECTION_STRING` | Azure SQL — canonical + pipeline tables |
| `BLOB_STORAGE_CONNECTION_STRING` | Azure Blob Storage — source files & pipeline-temp |
| `TELEMETRY_SQL_CONNECTION_STRING` | Azure SQL — CuPipeline observability telemetry |

### Adding a New Credit Union

1. Add `PIPELINE__ACTIVECUIDS__1: "NewCuId"` to the ConfigMap
2. Implement a new `ICanonicalPipeline` for the CU's file format
3. Register it via `builder.Services.AddCreditUnionXxx()`
4. Re-deploy — the framework auto-creates Kafka topics and listeners for each CU ID

---

## Observability & Telemetry

### Internal Metrics (kafka.* tables)

| Table | Updated By | Contains |
|-------|-----------|---------|
| `kafka.BatchJourneys` | Every stage | Full lifecycle of each batch (timestamps, record counts, final status) |
| `kafka.PipelineStageTimings` | Every stage | Duration of each stage per batch |
| `kafka.DlqEvents` | DlqMonitorService | Full payload of every failed message |
| `kafka.TopicOffsets` | Observability pod (60s) | Current offset per topic/partition |
| `kafka.ConsumerGroupLags` | Observability pod (60s) | Consumer lag per group/partition |
| `kafka.WebhookEvents` | Webhook pod | Each HTTP request received (status, latency) |

### External Telemetry (CuPipeline.Observability)

Integrates with the shared `CuPipeline.Observability` NuGet package:

| Stage | Method Called |
|-------|--------------|
| Ingestion | `TrackBlobReceivedAsync`, `TrackIngestionStartedAsync` |
| Transform | `TrackMappingAppliedAsync` |
| Schema Validation | `TrackSchemaDetectedAsync` |
| Rules Validation | `TrackValidationCompletedAsync` |
| Publishing | `TrackIngestionCompletedAsync`, `TrackRunCompletedAsync` |

---

## Error Handling & Dead Letter Queue

### Retry Policy

All listeners use `KafkaStageListenerBase` with:
- **3 attempts** with linear backoff (1000ms between retries)
- On all retries exhausted → message routed to **DLQ topic**
- Offset is only committed after `ProcessAsync` succeeds

### DLQ Routing

```
Stage fails after 3 retries
    ↓
Listener calls OnDlqAsync()
    ↓
Publishes StageFailedEvent to {cuId}_{stage}_dlq topic
    ↓
DlqMonitorService (in Observability pod) consumes all DLQ topics
    ↓
Writes to kafka.DlqEvents table with full original payload
```

### Partial Batch Handling

| Scenario | Behaviour |
|----------|-----------|
| Individual member mapping error in Transform | Member skipped, logged as `MemberTransformFailedEvent`. Batch continues. |
| Error rate exceeds 20% in Transform | `BatchAbortedEvent` published. Batch aborted. |
| Gate 1 failure (structural) | Entire batch to DLQ. |
| Gate 2 failure (business rules) | Offending records stripped. Batch continues with clean records. |
| Gate 3 failure (post-save reconciliation) | Data already saved. Error logged. Report flagged. |
| Archive failure in Publishing | Error logged. Data saved. Manual archive needed. |
| Pipeline-temp cleanup failure in Publishing | Non-blocking — best-effort fire-and-forget deletion. |

---

## Container Telemetry

### Collection Method

The `prism-observability` pod runs **inside** AKS and collects container metrics directly from the **Kubernetes API** every 60 seconds using `ContainerTelemetryCollectorService` (via the `KubernetesClient` NuGet package). No external Log Analytics workspace is required.

Authentication uses the pod's mounted **ServiceAccount token** (in-cluster config at `/var/run/secrets/kubernetes.io/serviceaccount/`). RBAC is defined in `k8s/rbac-observability.yaml`.

### Data Collected

| K8s API Call | Target Table | Description |
|---|---|---|
| `CoreV1.ListNamespacedPodAsync("prism")` | `container_telemetry.PodHealth` | Current phase/ready/restart state — one row per service, upserted |
| `CoreV1.ListNamespacedPodAsync("prism")` | `container_telemetry.HealthSnapshots` | Point-in-time append per service — used for uptime % and restart trend charts |
| `CoreV1.ListNodeAsync()` | `container_telemetry.NodeHealth` | Node ready state — one row per node, upserted |
| `CoreV1.ListNamespacedEventAsync("prism", type=Warning)` | `container_telemetry.ClusterEvents` | K8s warning events — deduplicated by ObjectName+Reason, purged after 7 days |

### Database Schema (`container_telemetry`)

```
container_telemetry.PodHealth
  Id, ServiceName (unique), PodName, Namespace
  PodPhase (Running/Pending/Failed/Succeeded)
  ContainerState (running/waiting/terminated), ContainerReason (e.g. CrashLoopBackOff)
  IsReady, RestartCount, NodeName, PodIp, PodStartTime, CollectedAt

container_telemetry.NodeHealth
  Id, NodeName (unique), KubernetesVersion, OsImage
  NodeStatus (Ready/NotReady), IsReady, CollectedAt

container_telemetry.HealthSnapshots
  Id, ServiceName, IsReady, RestartCount, PodPhase
  SnapshotTime  ← append-only, 7-day retention

container_telemetry.ClusterEvents
  Id, ServiceName, ObjectKind, ObjectName, Namespace
  Reason, Message, EventCount, EventType, FirstSeen, LastSeen
  CollectedAt   ← deduplicated by ObjectName+Reason, 7-day retention
```

### RBAC Requirements

Apply before deploying:
```bash
kubectl apply -f k8s/rbac-observability.yaml
```

Grants `prism-observability` ServiceAccount:
- **Role** (namespace-scoped): `get/list/watch` on `pods` and `events` in `prism`
- **ClusterRole** (cluster-scoped): `get/list/watch` on `nodes`

### Observability Dashboard Integration

The `prism-observability-dashboard` AKS Health page reads directly from `container_telemetry.*` via `AksRepository`. Pipeline run history (Runs tab) is sourced from `kafka.BatchJourneys` + `kafka.PipelineStageTimings` — no separate log parsing needed.
