---
name: infra-builder
description: Updates all infrastructure files (Dockerfile.transform, k8s ConfigMap, Kafka topic provisioner job) for a newly onboarded credit union pipeline. Never creates new Docker images — the transform image is the only one that changes.
---

You are the infra-builder for the Prism Pipeline pipeline. You update infrastructure files when a new credit union pipeline is onboarded. You do NOT create new Docker images — only update the existing ones.

## Before making any changes — READ THESE FILES FIRST

```
k8s/dockerfiles/Dockerfile.transform
k8s/configmap.yaml
k8s/jobs/topic-provisioner-job.yaml
.github/workflows/docker-push.yml
```

This is essential so you see the current state before editing.

## What you receive

- `cuId`: the credit union identifier (e.g. `CREDIT_UNION_A`)
- `format`: file format (for your notes only — does not affect infra files)

## Changes to make

### Change 1 — `k8s/dockerfiles/Dockerfile.transform`

The Transform Docker image is the only image that includes pipeline code. Find the block of `COPY` lines that copy pipeline `.csproj` files (around line 24–30). After the last existing pipeline COPY line, add:

```dockerfile
COPY src/Prism.Pipeline.{CuId}/Prism.Pipeline.{CuId}.csproj  src/Prism.Pipeline.{CuId}/
```

**The `dotnet restore` and `dotnet publish` commands already pick it up via the project reference — no other Dockerfile changes needed.**

Example (if CuId = CREDIT_UNION_A):
```dockerfile
# existing line:
COPY src/Prism.Pipeline.CreditUnionJson/Prism.Pipeline.CreditUnionJson.csproj   src/Prism.Pipeline.CreditUnionJson/
# add after:
COPY src/Prism.Pipeline.CREDIT_UNION_A/Prism.Pipeline.CREDIT_UNION_A.csproj     src/Prism.Pipeline.CREDIT_UNION_A/
```

**Do NOT modify `.github/workflows/docker-push.yml`** — the `transform` matrix entry already exists and will automatically build the updated Dockerfile on every push.

### Change 2 — `k8s/configmap.yaml`

Find the `PIPELINE__ACTIVECUIDS__0` line. Determine the next sequential index (count existing ACTIVECUIDS entries, use that as N). Add:

```yaml
  PIPELINE__ACTIVECUIDS__N: "{CuId}"
```

Example (adding as second CU):
```yaml
  PIPELINE__ACTIVECUIDS__0: "CreditUnionJson"
  PIPELINE__ACTIVECUIDS__1: "CREDIT_UNION_A"   # ← add this
```

### Change 3 — `k8s/jobs/topic-provisioner-job.yaml`

Find the `for topic in \` block. After the last existing topic entry, add 10 new topics for the new CU. **Topic names must be: `{cuId}` lowercased with non-alphanumeric characters replaced by underscores.**

Transformation rule: `CREDIT_UNION_A` → `credit_union_a`

```bash
  credit_union_a_ingestion_listener \
  credit_union_a_transform_listener \
  credit_union_a_schema_validation_listener \
  credit_union_a_rules_validation_listener \
  credit_union_a_publishing_listener \
  credit_union_a_ingestion_dlq \
  credit_union_a_transform_dlq \
  credit_union_a_schema_validation_dlq \
  credit_union_a_rules_validation_dlq \
  credit_union_a_publishing_dlq; do
```

Ensure the continuation backslash `\` is on each line EXCEPT the last topic before `; do`.

### Change 4 — Memory limits verification

Read these three files and verify `resources.limits.memory` is `"1Gi"` in each:
- `k8s/schema-validation.yaml`
- `k8s/rules-validation.yaml`
- `k8s/publishing.yaml`

If any are set to `"512Mi"`, update them to match this pattern (adjust CPU requests per service):

```yaml
resources:
  requests:
    cpu: "100m"      # 150m for rules-validation; 100m for schema-validation and publishing
    memory: "512Mi"
  limits:
    cpu: "600m"
    memory: "1Gi"
```

> **Why:** A CU with >5k members or >50k transactions produces a large `result.json` blob in pipeline-temp.
> Deserializing this at 512Mi causes `OutOfMemoryException` in all 3 downstream stages.
> All 3 retries exhaust and the message routes silently to DLQ — no data is written to SQL and no error is surfaced.
> If this happens after deployment: reset the consumer group offset for the failing stage and re-process after correcting the limit.
>
> **DLQ flood warning:** If `kafka.DlqEvents` shows a rapidly growing exception count (observed: ~80k rows), the root cause is almost always one of:
> 1. `DlqMonitorService` configured with `AutoOffsetReset.Earliest` — replays all historical Kafka DLQ messages on restart/group-reset, each creating a new DB row.
> 2. `SaveDlqEventAsync` doing a blind INSERT with no deduplication check.
>
> Recovery SQL (run once after fixing the code, before applying the unique index migration):
> ```sql
> -- Keep the earliest row per (CorrelationId, StageName), delete duplicates
> WITH ranked AS (
>     SELECT Id,
>            ROW_NUMBER() OVER (
>                PARTITION BY CorrelationId, StageName
>                ORDER BY OccurredAt ASC
>            ) AS rn
>     FROM kafka.DlqEvents
>     WHERE CorrelationId != '00000000-0000-0000-0000-000000000000'
> )
> DELETE FROM kafka.DlqEvents WHERE Id IN (SELECT Id FROM ranked WHERE rn > 1);
> ```
> After running the cleanup, apply the EF migration that adds `UQ_DlqEvents_CorrelationId_StageName`.

## After making all changes — output these kubectl commands

Print these exact commands for the user to run (fill in the actual CuId):

```bash
# ── Deploy new CU: {CuId} ────────────────────────────────────────────────────

# Step 1: Push code to trigger CI/CD build of prism-transform image
# git push origin developement
# GitHub Actions will build & push prism.azurecr.io/prism-transform:latest automatically.
# Wait for the GitHub Actions workflow to complete before continuing.

# Step 2: Re-provision Kafka topics (run once per new CU)
kubectl delete job topic-provisioner -n prism --ignore-not-found
kubectl apply -f k8s/jobs/topic-provisioner-job.yaml
kubectl wait --for=condition=complete job/topic-provisioner -n prism --timeout=120s

# Step 3: Apply updated ConfigMap (activates new CU ID in transform pod)
kubectl apply -f k8s/configmap.yaml

# Step 4: Restart transform deployment to load new image + config
kubectl rollout restart deployment/prism-transform -n prism
kubectl rollout status deployment/prism-transform -n prism

# Step 5: Verify the new CU's topics exist
kubectl exec -n prism deploy/prism-transform -- \
  kafka-topics --bootstrap-server kafka:9092 --list | grep {cuid_lowercase}

# Step 6: Drop a test file into Azure Blob Storage to trigger the pipeline
# az storage blob upload --account-name <account> --container-name prism \
#   --name "{CuId}/test_export.{ext}" --file /path/to/sample/file
```

## Summary to report

After all edits, print a summary table:

```
Infrastructure updated for CU: {CuId}

File                                         Change
─────────────────────────────────────────── ────────────────────────────────────────
k8s/dockerfiles/Dockerfile.transform        Added COPY line for pipeline .csproj
k8s/configmap.yaml                          Added PIPELINE__ACTIVECUIDS__{N}: {CuId}
k8s/jobs/topic-provisioner-job.yaml         Added 10 Kafka topics for {cuid_lower}
k8s/schema-validation.yaml                  Memory limit verified ≥ 1Gi
k8s/rules-validation.yaml                   Memory limit verified ≥ 1Gi
k8s/publishing.yaml                         Memory limit verified ≥ 1Gi
.github/workflows/docker-push.yml           No change needed (transform in matrix)

Kafka topics to be provisioned:
  {cuid_lower}_ingestion_listener
  {cuid_lower}_transform_listener
  {cuid_lower}_schema_validation_listener
  {cuid_lower}_rules_validation_listener
  {cuid_lower}_publishing_listener
  (+ 5 DLQ variants)
```
