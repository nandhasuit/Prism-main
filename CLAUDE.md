# Prism Pipeline POC — Claude Instructions

## Architecture

This is an **event-driven microservices data ingestion pipeline** deployed on Azure Kubernetes Service.

```
Azure Blob Storage (raw files)
  → Azure Event Grid (BlobCreated)
  → Webhook service (POST /webhooks/blob-events)
  → Kafka topic: {cuId}_ingestion_listener
  → [Stage 1: Ingestion] → [Stage 2: Transform] → [Stage 3: Schema Validation]
  → [Stage 4: Rules Validation] → [Stage 5: Publishing]
  → Azure SQL Server (canonical schema: cfl.*, audit.*)
```

**Critical rules:**
- Services communicate **exclusively via Kafka topics**. Never add direct HTTP calls between pipeline stages.
- `pipeline-temp/{correlationId}/` in Azure Blob Storage is the cross-pod file bus (local `/tmp` is not shared between K8s pods).
- The `TransformListener` (Stage 2) is the **only** service that references pipeline projects. All other stages work on the `CanonicalPipelineResult` JSON already written to pipeline-temp.

**BlobPoller dedup (in-memory, per pod lifetime):**
`BlobPollerService` scans each `{CuId}/` blob prefix every 30 seconds. Without dedup it re-queues every discovered blob on every poll tick. The fix is a `ConcurrentDictionary<string, DateTimeOffset>` with a 2-hour TTL in `BlobPollerService.cs` — each blob is queued once per pod lifetime. **Caveat:** this dedup is in-memory and resets on pod restart. If the pod restarts while a file is in-flight, the poller will re-queue it. The Ingestion and Transform stages are idempotent (TransactionId is SHA-256 deterministic), so duplicate processing is safe.

**Event Grid duplicate delivery + Webhook DB-backed dedup:**
Azure Event Grid retries webhook delivery with new event IDs if your pod responds slowly or restarts. The webhook uses two dedup layers:
1. **Layer 1 — in-memory event ID cache** (10-min TTL): suppresses same-delivery retries within a single pod lifetime.
2. **Layer 2 — DB-backed blob name check** (`kafka.WebhookEvents` table, 30-min TTL via `WasBlobRecentlyAcceptedAsync`): survives pod restarts and suppresses Event Grid backlog floods.

If you see the same file triggering the pipeline repeatedly after a pod restart, layer 2 is the guard. The `kafka.WebhookEvents` table must exist — see the gotcha below.

**`kafka.WebhookEvents` table — EF EnsureCreatedAsync gotcha:**
`EnsureCreatedAsync()` only creates tables that were present in the EF model when the database was **first initialised**. Tables added to the model later are silently skipped. `kafka.WebhookEvents` was added after the initial DB creation, so it must be created explicitly. `Webhook/Program.cs` runs an `IF NOT EXISTS CREATE TABLE` SQL block at startup to guarantee the table exists regardless of DB history. **If you add a new EF entity to an existing DB**, do the same — do not rely on `EnsureCreatedAsync` to pick it up.

---

## How to Add a New Credit Union Pipeline

Run `/add-cu-source` for fully automated onboarding, or follow these steps manually:

### Step 1 — Create the pipeline project
```
src/Prism.Pipeline.{CuId}/
├── Prism.Pipeline.{CuId}.csproj           ← copy CreditUnionJson.csproj, add Core reference
├── {CuId}Pipeline.cs                         ← implements ICanonicalPipeline
├── Models/                                  ← source-format models (JSON/XML only; skip for CSV/XLSX)
│   └── {Source}Export.cs
├── Mappers/
│   ├── {CuId}MemberMapper.cs                ← static class, static methods
│   ├── {CuId}AccountMapper.cs
│   ├── {CuId}LoanMapper.cs
│   └── {CuId}TransactionMapper.cs
├── Configuration/
│   └── {CuId}Options.cs                     ← section name: "Pipelines:{CuId}"
└── Extensions/
    └── ServiceCollectionExtensions.cs       ← services.AddSingleton<ICanonicalPipeline, {CuId}Pipeline>()
```

### Step 2 — Wire into the Transform service AND the Runner

- **`src/Prism.Pipeline.Service.Transform/Prism.Pipeline.Service.Transform.csproj`**
  Add: `<ProjectReference Include="..\Prism.Pipeline.{CuId}\Prism.Pipeline.{CuId}.csproj" />`
- **`src/Prism.Pipeline.Service.Transform/Program.cs`** (after the existing `AddCreditUnionJson` call)
  Add: `builder.Services.Add{CuId}(builder.Configuration);` + corresponding `using Prism.Pipeline.{CuId}.Extensions;`
- **`src/Prism.Pipeline.Runner/Prism.Pipeline.Runner.csproj`**
  Add: `<ProjectReference Include="..\Prism.Pipeline.{CuId}\Prism.Pipeline.{CuId}.csproj" />`
- **`src/Prism.Pipeline.Runner/Program.cs`** (after the existing `AddCreditUnionJson` call in the pipeline registrations block)
  Add: `builder.Services.Add{CuId}(builder.Configuration);` + corresponding `using Prism.Pipeline.{CuId}.Extensions;`

> **Why both?** `Service.Transform` is the K8s microservice pod. `Runner` is the local/dev monolith that hosts all listeners together. If Runner is missing the registration, `TransformListener` finds 0 matching pipelines and throws `InvalidOperationException` at startup — or silently uses the wrong pipeline.

> **Multi-pipeline DI pattern:** `TransformListener` receives `IEnumerable<ICanonicalPipeline>` and resolves the correct pipeline with `.Where(a => a.CreditUnionId == cuId).ToArray()`. Always use `sp.GetServices<ICanonicalPipeline>()` — **NEVER** `sp.GetRequiredService<ICanonicalPipeline>()` which returns only the last-registered pipeline and silently breaks all other CUs.

### Step 3 — Update the Dockerfile
**`k8s/dockerfiles/Dockerfile.transform`** — add after the existing CreditUnionJson COPY line:
```dockerfile
COPY src/Prism.Pipeline.{CuId}/Prism.Pipeline.{CuId}.csproj  src/Prism.Pipeline.{CuId}/
```

### Step 4 — Activate the CU in the ConfigMap
**`k8s/configmap.yaml`** — append next index:
```yaml
PIPELINE__ACTIVECUIDS__1: "{CuId}"   # increment index for each additional CU
```

### Step 5 — Provision Kafka topics
**`k8s/jobs/topic-provisioner-job.yaml`** — add 10 topics to the `for topic in` loop:
```
{cuid_lowercase}_ingestion_listener      {cuid_lowercase}_ingestion_dlq
{cuid_lowercase}_transform_listener      {cuid_lowercase}_transform_dlq
{cuid_lowercase}_schema_validation_listener  {cuid_lowercase}_schema_validation_dlq
{cuid_lowercase}_rules_validation_listener   {cuid_lowercase}_rules_validation_dlq
{cuid_lowercase}_publishing_listener     {cuid_lowercase}_publishing_dlq
```
Topic names: lowercase, non-alphanumeric → underscore. (`CREDIT_UNION_A` → `credit_union_a`)

### Step 6 — Write tests
```
tests/Prism.Pipeline.{CuId}.Tests/
├── {CuId}PipelineTests.cs
├── Extensions/ServiceCollectionExtensionsTests.cs
└── Mappers/{Entity}MapperTests.cs  (one per mapper)
```

### Step 7 — Deploy
```bash
# Push code → GitHub Actions auto-builds prism-transform:latest → ACR
git push origin developement

# Re-provision Kafka topics (one-time per new CU)
kubectl delete job topic-provisioner -n prism --ignore-not-found
kubectl apply -f k8s/jobs/topic-provisioner-job.yaml
kubectl wait --for=condition=complete job/topic-provisioner -n prism --timeout=120s

# Apply updated ConfigMap and restart transform pod
kubectl apply -f k8s/configmap.yaml
kubectl rollout restart deployment/prism-transform -n prism
kubectl rollout status deployment/prism-transform -n prism
```

---

## .NET Standards

- **Target framework:** `net8.0`
- **Zero-warning policy:** Never use `#pragma warning disable`. All warnings are errors in CI (`dotnet build -warnaserror`).
- **Dates:** Use `DateOnly` for date-only fields. Never use `DateTime` when there is no time component.
- **JSON:** Use `System.Text.Json` only. Never add `Newtonsoft.Json`.
- **Mappers:** Must be `static class` with `static` methods. No instance state in mappers.
- **Nullable:** All projects have `<Nullable>enable</Nullable>`. Annotate nullable fields with `?`.
- **Logging:** Use structured logging (`logger.LogInformation("... {Field}", value)`), not string interpolation.

---

## Pipeline Implementation Rules

### CreditUnionId
`CreditUnionId` must exactly match the string used in `Pipeline:ActiveCuIds` (ConfigMap) and the blob folder prefix in Azure Blob Storage.

```csharp
public static readonly string Id = "CREDIT_UNION_A";   // must match PIPELINE__ACTIVECUIDS__N
public string CreditUnionId => Id;
```

### File Reading (CSV)
```csharp
// Inject FileReaderFactory (registered by AddPipelineCore())
// CsvFileReader is fully implemented — works via FileReaderFactory for .csv files
IReadOnlyList<IReadOnlyDictionary<string, string>> rows =
    await fileReaderFactory.GetReader(filePath).ReadAsync(filePath, ct);
```

### File Reading (XLSX)
`ExcelFileReader` in Core is an **unimplemented stub** — calling `FileReaderFactory` for `.xlsx` throws `NotSupportedException`. Use **EPPlus directly** in the pipeline project:
```csharp
// Add to pipeline .csproj: <PackageReference Include="EPPlus" Version="7.5.0" />
ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
using var package = new ExcelPackage(new FileInfo(filePath));
ExcelWorksheet ws = package.Workbook.Worksheets["SheetName"]!;
// ... read rows from ws.Cells[row, col].Text
```
See `src/Prism.Pipeline.AlphaCccu/AlphaCccuPipeline.cs` for the full multi-sheet reference pattern.

### File Reading (TXT)
No `TxtFileReader` exists. For delimited TXT: use `CsvFileReader` directly (register it for `.txt` in DI) or rename the source file to `.csv`. For fixed-width TXT: implement a custom parser in the pipeline project.

### File Reading (structured formats: JSON, XML)
```csharp
// JSON: use IFileStreamProvider (registered by AddPipelineCore())
await using Stream stream = fileStreamProvider.OpenRead(filePath);
MyExport export = await JsonSerializer.DeserializeAsync<MyExport>(stream, JsonOptions, ct);

// XML: use XDocument
using Stream stream = fileStreamProvider.OpenRead(filePath);
XDocument doc = await XDocument.LoadAsync(stream, LoadOptions.None, ct);
```

### TransactionId — Deterministic SHA-256
```csharp
// Always generate via SHA-256 of the natural key — prevents duplicate inserts on re-run
string raw = $"{cuId}|{accountId}|{postedDate:yyyyMMdd}|{amount:F2}|{sequenceNo}";
byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(raw));
string transactionId = Convert.ToHexString(hash)[..24].ToLowerInvariant();
```

### Interest Rates
Store as decimal fraction: `0.0625` = 6.25%. If source provides percentage (e.g. `6.25`), divide by 100.

### IsSyntheticKey
Set `IsSyntheticKey = true` on `CuAccount` and `CuTransaction` whenever the key is composed by the pipeline (not taken verbatim from the source).

### IngestionBatch
```csharp
new IngestionBatch
{
    IngestionBatchId = batchId,
    CuId             = CreditUnionId,
    RunType          = BatchRunType.Bau,
    SourceFilePath   = Path.GetFileName(filePath),
    Status           = errors.Count == 0 ? BatchStatus.Succeeded : BatchStatus.Failed,
    RowsRead         = totalRowCount,
    RowsLoaded       = members.Count,
    RowsFailed       = errors.Count,
    StartedAt        = DateTime.UtcNow,
    CompletedAt      = DateTime.UtcNow,
}
```

### CuRegistry
```csharp
new CuRegistry
{
    CuId              = CreditUnionId,
    CuName            = "<source CU display name>",
    CoreBankingSystem = "<system name>",
    SourceFileFormat  = SourceFileFormat.Csv,   // .Json / .Csv / .Xml / .Xlsx
    SourceBlobPath    = $"{CreditUnionId}/",
    OnboardingStatus  = OnboardingStatus.Active,
    UpdatedAt         = DateTime.UtcNow,
}
```

### Per-Record Error Tolerance
```csharp
for (int i = 0; i < rows.Count; i++)
{
    try
    {
        members.Add(MemberMapper.Map(rows[i], cuId, batchId, sourceFile));
        // accounts, loans, transactions...
    }
    catch (Exception ex)
    {
        errors.Add(new PipelineError
        {
            RowIndex  = i,
            FieldName = "Row",
            Message   = ex.Message,
            RawValue  = null,
            Severity  = ErrorSeverity.Error,
        });
    }
}
```

---

## Pipeline Conventions

### Kafka Topic Naming
| Pattern | Example |
|---|---|
| `{cuId_lower}_{stage}_listener` | `credit_union_a_transform_listener` |
| `{cuId_lower}_{stage}_dlq` | `credit_union_a_transform_dlq` |

### Consumer Group Naming
`prism-pipeline-{cuId}-{stage}` — e.g. `prism-pipeline-credit_union_a-transform`

### New Stage Listeners
All pipeline stage listeners inherit from `KafkaStageListenerBase<TInput, TOutput>` in
`src/Prism.Pipeline.Listeners/Base/`. Only override `ProcessAsync()` — retry, DLQ routing, and
offset commit logic live entirely in the base class.

---

## Validation Gates

| Gate | Stage | Failure action |
|---|---|---|
| Gate 1 — Structural | SchemaValidation | Halt entire batch → DLQ |
| Gate 2 — Business rules | RulesValidation | Strip bad records, batch continues with clean records |
| Gate 3 — Reconciliation | Publishing | Data already saved; log error, mark report partial |

Abort entire batch in Transform if error rate > `BatchAbortThresholdPercent` (default 20%).

---

## Testing

- **Framework:** xUnit + Moq + FluentAssertions
- **Naming:** `Should_[ExpectedBehavior]_When_[Condition]`
- **Edge cases:** `[Theory]` + `[InlineData]` for status code / enum mappings
- **File I/O:** Use `MemoryStream` wrapping inline bytes — no real disk I/O in unit tests
- **Database:** Never mock the database in integration tests
- **Builder helpers:** Use static helper methods to construct complex canonical objects in tests

---

## Configuration (12-Factor)

- Base config: `appsettings.json` (no secrets, no connection strings)
- Overrides: environment variables (injected by K8s ConfigMap + Secret)
- Env var format: double-underscore for nested keys (`Kafka__BootstrapServers`)
- New pipeline config section: `"Pipelines:{CuId}": { ... }` in appsettings.json

---

## Infrastructure Reference

| File | What changes per new CU |
|---|---|
| `k8s/dockerfiles/Dockerfile.transform` | Add COPY line for new pipeline `.csproj` |
| `k8s/configmap.yaml` | Add `PIPELINE__ACTIVECUIDS__N` |
| `k8s/jobs/topic-provisioner-job.yaml` | Add 10 Kafka topics |
| `src/.../Service.Transform/*.csproj` | Add `<ProjectReference>` |
| `src/.../Service.Transform/Program.cs` | Add `builder.Services.Add{CuId}()` |
| `src/.../Runner/*.csproj` | Add `<ProjectReference>` |
| `src/.../Runner/Program.cs` | Add `builder.Services.Add{CuId}()` |
| `.github/workflows/docker-push.yml` | **No change needed** — `transform` already in matrix |
| `k8s/schema-validation.yaml`, `rules-validation.yaml`, `publishing.yaml` | Verify `resources.limits.memory: "1Gi"` — 512Mi causes OOM on large datasets (>5k members / >50k transactions), all 3 retries fail silently → DLQ |

> **Memory limits:** The current defaults for schema-validation, rules-validation, and publishing are already set to `1Gi`. Do not lower them. If you see `OutOfMemoryException` in any downstream stage, messages will exhaust all 3 retries and route to DLQ with no data written — reset the consumer group offset and re-process after correcting the limit.

---

## Ops Runbook — Recovering a Stalled Stage

Use this when a stage exhausts all retries and routes to DLQ (e.g. after fixing an OOM, a code bug, or a bad config). You must replay the message from the upstream topic.

### Step 1 — Identify which stage stalled

```bash
# Check lag on all 5 stages for a CU (replace alpha_cccu with your cuid_lower)
kubectl exec -n prism <kafka-pod> -- bash -c "
kafka-consumer-groups --bootstrap-server localhost:9092 --describe --group prism-pipeline-ALPHA_CCCU-transform
kafka-consumer-groups --bootstrap-server localhost:9092 --describe --group prism-pipeline-ALPHA_CCCU-schema
kafka-consumer-groups --bootstrap-server localhost:9092 --describe --group prism-pipeline-ALPHA_CCCU-rules
kafka-consumer-groups --bootstrap-server localhost:9092 --describe --group prism-pipeline-ALPHA_CCCU-publishing
"
# Also check DLQ end offsets to confirm messages were routed there
kubectl exec -n prism <kafka-pod> -- bash -c "
kafka-get-offsets --bootstrap-server localhost:9092 --topic alpha_cccu_schema_validation_dlq
kafka-get-offsets --bootstrap-server localhost:9092 --topic alpha_cccu_rules_validation_dlq
kafka-get-offsets --bootstrap-server localhost:9092 --topic alpha_cccu_publishing_dlq
"
```

Find the kafka pod name with: `kubectl get pods -n prism | grep kafka | grep Running`

### Step 2 — Fix the root cause first

Apply the fix (e.g. update memory limits, fix code, redeploy image) **before** replaying. Replaying into a broken stage just sends the message to DLQ again.

### Step 3 — Scale down the failing stage

The consumer group must be **inactive** (no connected consumers) before offset reset works.

```bash
# Example: schema-validation stalled
kubectl scale deployment/prism-schema-validation -n prism --replicas=0
sleep 20   # wait for Kafka to see the group as Empty/Dead
```

### Step 4 — Confirm the group is inactive

```bash
kubectl exec -n prism <kafka-pod> -- bash -c "
kafka-consumer-groups --bootstrap-server localhost:9092 --describe --group prism-pipeline-ALPHA_CCCU-schema
"
# CONSUMER-ID column must be empty — if still shows a client ID, wait longer and retry
```

If the group shows `Stable` after 30 s, the pod is still connected — check `kubectl get pods -n prism` for lingering old pods.

### Step 5 — Reset the offset

```bash
# Reset to replay the last message (current offset - 1)
# Replace N with CURRENT-OFFSET value from Step 4 minus 1
kubectl exec -n prism <kafka-pod> -- bash -c "
kafka-consumer-groups --bootstrap-server localhost:9092 \
  --reset-offsets \
  --group prism-pipeline-ALPHA_CCCU-schema \
  --topic alpha_cccu_schema_validation_listener:0 \
  --to-offset N \
  --execute
"
```

To reset **all messages** from the beginning: use `--to-earliest` instead of `--to-offset N`.
To skip all backlog and start fresh: use `--to-latest`.

### Step 6 — Scale the stage back up

```bash
kubectl scale deployment/prism-schema-validation -n prism --replicas=1
kubectl rollout status deployment/prism-schema-validation -n prism
```

### Step 7 — Verify the stage processed successfully

```bash
kubectl logs deployment/prism-schema-validation -n prism --tail=40
# Look for processing log lines, not just health check pings.
# Also confirm the NEXT stage received a message:
kubectl exec -n prism <kafka-pod> -- bash -c "
kafka-consumer-groups --bootstrap-server localhost:9092 --describe --group prism-pipeline-ALPHA_CCCU-rules
"
# LAG should be 0 and LOG-END-OFFSET should have incremented.
```

### Stage → deployment name mapping

| Stage | Deployment | Consumer group suffix |
|---|---|---|
| Transform | `prism-transform` | `-transform` |
| Schema Validation | `prism-schema-validation` | `-schema` |
| Rules Validation | `prism-rules-validation` | `-rules` |
| Publishing | `prism-publishing` | `-publishing` |

---

## Before Opening a PR

Run `/audit-pipeline` and resolve all ❌ FAIL items. All 28 checklist points must pass.
