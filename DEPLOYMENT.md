# Prism Pipeline — AKS Deployment Guide

> Last updated: March 2026
> Cluster: `prism` | Resource Group: `DataAI` | Region: East US
> ACR: `prism.azurecr.io` | Namespace: `prism`
> Public hostname: `prism-app.southcentralus.cloudapp.azure.com`

---

## Table of Contents

1. [Prerequisites](#1-prerequisites)
2. [Pack NuGet Libraries](#2-pack-nuget-libraries)
3. [Authenticate to Azure and ACR](#3-authenticate-to-azure-and-acr)
4. [Build and Push Docker Image](#4-build-and-push-docker-image)
5. [Connect kubectl to AKS](#5-connect-kubectl-to-aks)
6. [Create Namespace](#6-create-namespace)
7. [Create ACR Pull Secret](#7-create-acr-pull-secret)
8. [Create Application Secrets](#8-create-application-secrets)
9. [Apply Kubernetes Manifests](#9-apply-kubernetes-manifests)
10. [Verify the Deployment](#10-verify-the-deployment)
11. [Configure TLS Certificate](#11-configure-tls-certificate)
12. [Fix Azure Load Balancer Health Probe](#12-fix-azure-load-balancer-health-probe)
13. [Wire Azure Event Grid](#13-wire-azure-event-grid)
14. [Upload a Test File](#14-upload-a-test-file)
15. [Re-deploy After Code Changes](#15-re-deploy-after-code-changes)
16. [Known Issues and Fixes](#16-known-issues-and-fixes)

---

## 1. Prerequisites

Install these tools before starting. Open a **new terminal** after each install.

| Tool | Why needed | Install |
|------|-----------|---------|
| **Azure CLI** (`az`) | Authenticate to Azure, get AKS credentials, manage ACR | `winget install Microsoft.AzureCLI` |
| **kubectl** | Apply manifests, check pods, read logs | `az aks install-cli` (after az is installed) |
| **Docker Desktop** | Build container images locally | https://www.docker.com/products/docker-desktop |
| **.NET 8 SDK** | Pack NuGet libraries used in the Docker build | https://dotnet.microsoft.com/download |

**Verify all tools:**
```powershell
az --version
kubectl version --client
docker --version
dotnet --version
```

> **Issue:** `'az' is not recognized` after install
> **Fix:** Close and reopen the terminal. The PATH is only updated for new sessions.

---

## 2. Pack NuGet Libraries

The pipeline references two libraries from sibling repositories that are not on NuGet.org.
They must be packed locally and placed in `nuget-packages/` so the Docker build can restore
them offline without internet access.

Run from the **repo root** (`d:\Truestage\Git\Trustage-git`):

```powershell
# Pack the data validation library
dotnet pack DataValidationApp/src/Prism.Pipeline.Validation/Prism.Pipeline.Validation.csproj `
  -c Release `
  -o Prism_Pipeline_POC/nuget-packages/

# Pack the telemetry/observability library
dotnet pack TelemetryApp/src/CuPipeline.Observability/CuPipeline.Observability.csproj `
  -c Release `
  -o Prism_Pipeline_POC/nuget-packages/
```

**Verify:** `.nupkg` files appear in `Prism_Pipeline_POC/nuget-packages/`

> **Why this step exists:** The Dockerfile uses `CuPipeline/NuGet.Docker.Config` which maps
> `Prism.*` and `CuPipeline.*` packages to a local folder `/nuget-local` inside the build
> container. Without this, `dotnet restore` inside Docker fails with package-not-found errors.

> **Issue:** Docker build fails with `Unable to find package Prism.Pipeline.Validation`
> **Fix:** Re-run the pack commands above. Also verify `NuGet.Docker.Config` has both
> `CuPipeline.*` and `Prism.*` patterns listed under the `local-packages` source mapping.

---

## 3. Authenticate to Azure and ACR

### Login to Azure

```powershell
az login
```

### Login to Azure Container Registry

**Option A — Local machine with Docker Desktop running:**
```powershell
az acr login --name prism
```

**Option B — Cloud Shell or environments without Docker daemon:**
```powershell
$acrPassword = az acr credential show --name prism --query passwords[0].value -o tsv
docker login prism.azurecr.io -u prism -p $acrPassword
```

> **Issue:** `az acr login` fails with "This command requires running the Docker daemon"
> **Cause:** Azure Cloud Shell has no Docker daemon.
> **Fix:** Use Option B — get the admin password and pass it directly to `docker login`.

> **Issue:** `docker push` returns `unauthorized: authentication required`
> **Fix:** Re-run the login command. Docker login tokens expire.

---

## 4. Build and Push Docker Image

Run from the `Prism_Pipeline_POC/` folder — this is the Docker build context.

```powershell
cd Prism_Pipeline_POC

docker build `
  -t prism.azurecr.io/prism-pipeline:latest `
  -f CuPipeline/Dockerfile `
  .

docker push prism.azurecr.io/prism-pipeline:latest
```

**What the Dockerfile does:**
1. **Build stage** — restores NuGet packages from the local `nuget-packages/` folder,
   compiles all projects in Release mode inside a Linux container.
2. **Runtime stage** — copies only the published output into a minimal
   `mcr.microsoft.com/dotnet/aspnet:8.0` image. Runs as non-root `appuser`.

> **Issue:** Build fails with `COPY failed: file not found in build context`
> **Fix:** Make sure you are running `docker build` from `Prism_Pipeline_POC/` not from the repo root.

> **Issue:** Build fails restoring NuGet packages
> **Fix:** Re-run Step 2 to repopulate `nuget-packages/`. Check that `NuGet.Docker.Config`
> includes both `Prism.*` and `CuPipeline.*` package patterns.

---

## 5. Connect kubectl to AKS

Downloads and merges the AKS kubeconfig into `~/.kube/config` so kubectl knows which
cluster to talk to and how to authenticate.

```powershell
az aks get-credentials `
  --resource-group DataAI `
  --name prism `
  --overwrite-existing

# Verify connection — should list cluster nodes
kubectl get nodes
```

Expected output: one or more nodes in `Ready` status.

---

## 6. Create Namespace

All Prism resources live in the `prism` namespace. The `--dry-run=client` pattern
is idempotent — it creates the namespace if missing and does nothing if it already exists.

```powershell
kubectl create namespace prism --dry-run=client -o yaml | kubectl apply -f -
```

---

## 7. Create ACR Pull Secret

AKS nodes need credentials to pull the `prism-pipeline` image from the private ACR.
This secret is referenced in `pipeline.yaml` under `imagePullSecrets`.

```powershell
$acrPassword = az acr credential show --name prism --query passwords[0].value -o tsv

kubectl create secret docker-registry acr-pull-secret `
  --namespace prism `
  --docker-server=prism.azurecr.io `
  --docker-username=prism `
  --docker-password=$acrPassword `
  --dry-run=client -o yaml | kubectl apply -f -
```

> **Issue:** Pod stuck in `ImagePullBackOff`
> **Fix:** The ACR pull secret is missing or has stale credentials.
> Delete and recreate it using the commands above.

---

## 8. Create Application Secrets

Sensitive values (connection strings, storage keys) are stored as Kubernetes Secrets —
never in ConfigMaps or source code.

```powershell
$sqlConn  = "Server=prism.database.windows.net,1433;Initial Catalog=prism;User ID=saadmin;Password=Trustage@2026;Encrypt=True;TrustServerCertificate=False;"
$blobConn = "DefaultEndpointsProtocol=https;AccountName=prism;AccountKey=<your-key>;EndpointSuffix=core.windows.net"

kubectl create secret generic prism-pipeline-secrets `
  --namespace prism `
  --from-literal=SQL_CONNECTION_STRING=$sqlConn `
  --from-literal=BLOB_STORAGE_CONNECTION_STRING=$blobConn `
  --dry-run=client -o yaml | kubectl apply -f -
```

**How secrets map to .NET config:**
`pipeline.yaml` maps secret keys to environment variables using double-underscore notation:
- `SQL_CONNECTION_STRING` → env var `ConnectionStrings__PipelineDb` → `ConnectionStrings:PipelineDb` in appsettings
- `BLOB_STORAGE_CONNECTION_STRING` → env var `BlobStorage__ConnectionString` → `BlobStorage:ConnectionString`

> **Issue:** Pod fails with `CreateContainerConfigError`
> **Fix:** The secret `prism-pipeline-secrets` does not exist.
> Run the command above to create it.

> **Issue:** `$(...)` substitution produces empty string in PowerShell
> **Fix:** PowerShell does not support Bash `$()` inline command substitution.
> Always assign to a variable first (`$var = az ...`) then use `$var`.

---

## 9. Apply Kubernetes Manifests

### Step 0 — Install ingress-nginx (first time only)

> **Skip this if ingress-nginx is already installed.** Check with:
> `kubectl get svc ingress-nginx-controller -n ingress-nginx`

Always install using the values file in this repo. It sets two critical annotations that
prevent recurring DNS and Load Balancer issues (see Known Issues 5 and 8):

```powershell
helm repo add ingress-nginx https://kubernetes.github.io/ingress-nginx
helm repo update

helm install ingress-nginx ingress-nginx/ingress-nginx `
  -n ingress-nginx --create-namespace `
  -f k8s/ingress-nginx-values.yaml
```

> **WARNING:** Never run the bare `helm install` without `-f k8s/ingress-nginx-values.yaml`.
> Without the values file, the DNS label and LB health probe will be wrong and external
> traffic will not reach the cluster. See `k8s/ingress-nginx-values.yaml` for details.

If ingress-nginx is already installed but was NOT installed with the values file, upgrade it:
```powershell
helm upgrade ingress-nginx ingress-nginx/ingress-nginx `
  -n ingress-nginx `
  -f k8s/ingress-nginx-values.yaml
```

Wait for the controller to be ready:
```powershell
kubectl rollout status deployment ingress-nginx-controller -n ingress-nginx
```

---

**Order matters** — Kafka must be running before the pipeline starts.

```powershell
cd Prism_Pipeline_POC

# 1. Kafka broker — everything depends on this
kubectl apply -f k8s/kafka.yaml -n prism

# 2. Kafka UI — browser dashboard (optional but useful)
kubectl apply -f k8s/kafka-ui.yaml -n prism

# 3. ConfigMap — non-sensitive env vars for the pipeline
kubectl apply -f k8s/configmap.yaml -n prism

# 4. Wait for Kafka to be healthy before deploying the pipeline
kubectl rollout status deployment/kafka -n prism

# 5. Deploy the pipeline
kubectl apply -f k8s/pipeline.yaml -n prism
```

### What each manifest contains

| File | Contents |
|------|----------|
| `kafka.yaml` | Kafka Deployment (KRaft mode) + ClusterIP Service + PersistentVolumeClaim |
| `kafka-ui.yaml` | Kafka UI Deployment + Service + Ingress at `/kafka-ui` |
| `configmap.yaml` | Non-sensitive env vars: Kafka bootstrap servers, consumer group prefix, active CU IDs |
| `pipeline.yaml` | Pipeline Deployment (with init container) + Service + Ingress at `/webhooks` and `/healthz` |

### Init container in pipeline.yaml

The pipeline pod has an init container `kafka-init` that:
1. Waits until Kafka is ready to accept connections
2. Pre-creates all 5 pipeline topics before the main container starts

This prevents `Unknown topic or partition` errors at startup when Kafka has just restarted
and not yet recreated its topics.

> **Issue:** Pipeline pod stuck in `Init:0/1`
> **Fix:** Kafka is not ready yet. Run `kubectl logs <pipeline-pod> -c kafka-init -n prism`
> to watch the init container waiting. Once Kafka is ready it will proceed automatically.

---

## 10. Verify the Deployment

```powershell
# All 3 pods should be Running with 0 restarts
kubectl get pods -n prism

# Watch live until all are Ready
kubectl get pods -n prism -w

# Follow pipeline logs
kubectl logs -f deployment/prism-pipeline -n prism
```

**Healthy startup log sequence:**
```
[Ingestion]        Started. Listening on creditunionjson_ingestion_listener
[Transform]        Started. Listening on creditunionjson_transform_listener
[SchemaValidation] Started. Listening on creditunionjson_schema_validation_listener
[RulesValidation]  Started. Listening on creditunionjson_rules_validation_listener
[Publishing]       Started. Listening on creditunionjson_publishing_listener
[CreditUnionJson]  Topic already exists, skipping: creditunionjson_ingestion_listener
... (4 more "Topic already exists" lines)
```

**Test the health endpoint (bypasses ingress — always works):**
```powershell
kubectl port-forward deployment/prism-pipeline 8080:8080 -n prism
# In another terminal:
curl http://localhost:8080/healthz
# Expected: "healthy"
```

---

## 11. Configure TLS Certificate

Azure Event Grid requires a **valid HTTPS certificate** to deliver webhook events.
cert-manager automates Let's Encrypt certificate provisioning.

### Step 1 — Assign a DNS label to the ingress controller's public IP

First find the nginx ingress controller's external IP:
```powershell
kubectl get svc ingress-nginx-controller -n ingress-nginx
# Note the EXTERNAL-IP — e.g. 20.118.85.90
```

Find and update the Azure public IP resource to assign a DNS name:
```powershell
$nodeRg = az aks show --name prism --resource-group DataAI --query nodeResourceGroup -o tsv

$ipName = az network public-ip list `
  --resource-group $nodeRg `
  --query "[?ipAddress=='20.118.85.90'].name" -o tsv

az network public-ip update `
  --resource-group $nodeRg `
  --name $ipName `
  --dns-name prism-app
```

This creates the permanent hostname:
`prism-app.southcentralus.cloudapp.azure.com`

> **Why not use the AKS DNS hostname (`*.hcp.southcentralus.azmk8s.io`)?**
> That hostname points to the **AKS API server** (used by kubectl), not to your application
> ingress. The ingress controller gets its own separate public IP that needs its own DNS name.

### Step 2 — Install cert-manager

```powershell
kubectl apply -f https://github.com/cert-manager/cert-manager/releases/download/v1.14.4/cert-manager.yaml
kubectl rollout status deployment cert-manager -n cert-manager
```

### Step 3 — Create a Let's Encrypt ClusterIssuer

```powershell
kubectl apply -f - <<'EOF'
apiVersion: cert-manager.io/v1
kind: ClusterIssuer
metadata:
  name: letsencrypt-prod
spec:
  acme:
    email: admin@prism.com
    server: https://acme-v02.api.letsencrypt.org/directory
    privateKeySecretRef:
      name: letsencrypt-prod-account-key
    solvers:
      - http01:
          ingress:
            ingressClassName: nginx
            ingressTemplate:
              metadata:
                annotations:
                  # Critical: disable HTTPS redirect on ACME challenge ingresses.
                  # Let's Encrypt validates via plain HTTP — if nginx redirects to
                  # HTTPS the challenge fails with "Timeout during connect".
                  nginx.ingress.kubernetes.io/ssl-redirect: "false"
                  nginx.ingress.kubernetes.io/force-ssl-redirect: "false"
EOF
```

> **Issue:** Certificate stays `READY: False` with error `order is in "invalid" state`
> **Cause:** Let's Encrypt tries to verify domain ownership by fetching a file via plain HTTP.
> When the `pipeline.yaml` ingress has a TLS block, nginx redirects ALL HTTP traffic (including
> the ACME challenge path) to HTTPS. Let's Encrypt does not follow HTTPS redirects.
> **Fix:** The `ingressTemplate` annotations above tell cert-manager to create challenge
> ingresses with `ssl-redirect: false`, bypassing the redirect for that specific path only.

### Step 4 — Re-apply the pipeline ingress and wait for the cert

```powershell
kubectl apply -f k8s/pipeline.yaml -n prism

# Watch certificate status — wait for READY: True
kubectl get certificate -n prism -w
```

**Verify the certificate is valid:**
```powershell
curl -sv https://prism-app.southcentralus.cloudapp.azure.com/healthz 2>&1 | grep -E "issuer|subject|HTTP/"
# Expected: issuer: Let's Encrypt, HTTP/2 200
```

---

## 12. Fix Azure Load Balancer Health Probe

> **If you installed ingress-nginx using `k8s/ingress-nginx-values.yaml` (Step 9), this is
> already handled automatically. Skip this step.**
>
> Only follow this if ingress-nginx was installed manually without the values file and the
> LB probes are showing `Http` protocol.

**Problem:** By default, AKS configures the Azure Load Balancer to use an **HTTP health probe**
that sends `GET /` to the nginx NodePort. nginx returns `404` (no matching `Host` header for a
raw IP request). The Azure LB treats `404` as unhealthy and **silently drops all external traffic**.

**Symptom:** `curl http://<hostname>/healthz` times out, but
`kubectl port-forward` works perfectly. This is because port-forward bypasses the LB entirely.

**Permanent fix (prevents recurrence):** Upgrade ingress-nginx with the values file:
```powershell
helm upgrade ingress-nginx ingress-nginx/ingress-nginx `
  -n ingress-nginx `
  -f k8s/ingress-nginx-values.yaml
```

**Manual fix (if Helm is not available):**

```powershell
$nodeRg = az aks show --name prism --resource-group DataAI --query nodeResourceGroup -o tsv

# Find the current probe names (they change on each fresh install)
az network lb probe list --resource-group $nodeRg --lb-name kubernetes -o table

# Change port 80 probe to TCP  (replace probe name with actual name from above)
az network lb probe update `
  --resource-group $nodeRg `
  --lb-name kubernetes `
  --name <probe-name-TCP-80> `
  --protocol Tcp `
  --path null

# Change port 443 probe to TCP
az network lb probe update `
  --resource-group $nodeRg `
  --lb-name kubernetes `
  --name <probe-name-TCP-443> `
  --protocol Tcp `
  --path null
```

> **Note:** The probe names and NodePorts are assigned by AKS and differ on every fresh install.
> Always look them up first with `az network lb probe list`.

Wait ~20 seconds then verify:
```powershell
curl http://prism-app.southcentralus.cloudapp.azure.com/healthz
# Expected: 308 redirect to HTTPS (means traffic is reaching nginx)

curl -k https://prism-app.southcentralus.cloudapp.azure.com/healthz
# Expected: "healthy"
```

> **Issue:** Traffic stops working again after nginx upgrade or pod restart
> **Cause:** AKS reconciles the LB probes back to Http whenever the nginx service changes,
> unless the annotation `service.beta.kubernetes.io/azure-load-balancer-health-probe-protocol: tcp`
> is set on the service. The values file sets this permanently.
> **Fix:** Upgrade ingress-nginx with the values file (see above).

---

## 13. Wire Azure Event Grid

Event Grid triggers the pipeline by calling the pipeline's webhook whenever a blob is uploaded.

### Step 1 — Create the blob storage container

```powershell
az storage container create --name prism --account-name prism
```

### Step 2 — Create the Event Grid subscription

```powershell
$storageId = az storage account show --name prism --query id -o tsv

az eventgrid event-subscription create `
  --name prism-blob-created `
  --source-resource-id $storageId `
  --endpoint https://prism-app.southcentralus.cloudapp.azure.com/webhooks/blob-events `
  --endpoint-type webhook `
  --included-event-types Microsoft.Storage.BlobCreated
```

**What happens during subscription creation:**
Event Grid immediately sends a validation handshake (`POST /webhooks/blob-events` with
`eventType: Microsoft.EventGrid.SubscriptionValidationEvent`). The pipeline responds with the
`validationResponse` code. If HTTPS is not working, Event Grid will refuse to create the
subscription.

> **Issue:** Event Grid subscription creation fails with certificate error
> **Fix:** Complete Step 11 (TLS certificate) before this step. Event Grid rejects
> self-signed certificates and plain HTTP endpoints.

> **Issue:** Event Grid subscription creation fails with timeout
> **Fix:** Complete Step 12 (LB health probe fix) before this step. If external traffic
> cannot reach the pipeline, the validation handshake times out.

---

## 14. Upload a Test File

The blob **name must contain `CreditUnionJson`** (case-insensitive). The webhook handler
matches this string in the blob subject path to route the file to the correct pipeline.

```powershell
az storage blob upload `
  --account-name prism `
  --container-name prism `
  --name CreditUnionJson/keystone_full_export_5k.json `
  --file "C:\path\to\your\keystone_full_export_5k.json"
```

**Watch the pipeline process it:**
```powershell
kubectl logs -f deployment/prism-pipeline -n prism
```

**Expected log sequence:**
```
BlobCreated event received. File=keystone_full_export_5k.json BlobName=CreditUnionJson/keystone_full_export_5k.json CuId=CreditUnionJson
Published BlobDiscoveredEvent to topic creditunionjson_ingestion_listener
[Ingestion]        Downloaded CreditUnionJson/keystone_full_export_5k.json → /tmp/xxxx.json
[Ingestion]        Processed message for CU CreditUnionJson (attempt 1)
[Transform]        5000 members, 0 errors
[Transform]        Processed message for CU CreditUnionJson (attempt 1)
[SchemaValidation] batch xxxx passed schema validation (5000 members)
[SchemaValidation] Processed message for CU CreditUnionJson (attempt 1)
[RulesValidation]  Gate1=PASS Gate2=PASS
[RulesValidation]  Processed message for CU CreditUnionJson (attempt 1)
[Publishing]       Processed message for CU CreditUnionJson (attempt 1)
```

> **Issue:** `BlobNotFound` on all 3 retry attempts, message goes to DLQ
> **Cause A:** File not uploaded yet. Upload the file first, then upload again to trigger
> a new Event Grid event.
> **Cause B (code bug — already fixed):** `BlobUri` was set to the full Azure Storage URL
> (`https://prism.blob.core.windows.net/...`) instead of the blob name relative to the
> container (`CreditUnionJson/file.json`). `BlobContainerClient.GetBlobClient(name)` expects
> a relative name — passing a full URL causes it to look for a blob literally named
> `https://...` which never exists.
> **Fix applied in:** `Program.cs` — extract blob name from the `subject` field
> (`/blobServices/default/containers/{container}/blobs/{blobPath}`) not from `data.url`.

---

## 15. Re-deploy After Code Changes

```powershell
cd Prism_Pipeline_POC

# If libraries changed, re-pack them first (Step 2)
# Then rebuild and push:
docker build -t prism.azurecr.io/prism-pipeline:latest -f CuPipeline/Dockerfile .
docker push prism.azurecr.io/prism-pipeline:latest

# Rolling restart — pulls the new :latest image and replaces pods one at a time
kubectl rollout restart deployment prism-pipeline -n prism
kubectl rollout status deployment prism-pipeline -n prism
```

> **Why `rollout restart` instead of `kubectl apply`?**
> The image tag is `:latest` so the manifest YAML has not changed. `kubectl apply` sees no
> diff and does nothing. `rollout restart` forces a new ReplicaSet, which triggers a fresh
> pull with `imagePullPolicy: Always`.

**What redeployment does and does NOT affect:**

| Component | Affected by `rollout restart`? | Affected by `kubectl apply -f pipeline.yaml`? |
|-----------|-------------------------------|----------------------------------------------|
| Pipeline pod / container | Yes — replaced with new image | Yes — if spec changed |
| Kafka pods | No | No |
| Azure Load Balancer probes | **No** — controlled by ingress-nginx service | No |
| DNS hostname | **No** — controlled by ingress-nginx service | No |
| TLS certificate | No | No |
| Event Grid subscription | No | No |

Redeploying the pipeline container **never affects the LB, DNS, or ingress-nginx**.
Those are only changed when the `ingress-nginx-controller` service itself is modified.

---

## 16. Known Issues and Fixes

### Issue 1 — Kafka pod in CrashLoopBackOff after deployment

**Log:**
```
WARN  port is deprecated. Please use listeners instead.
ERROR Cannot start with both 'port' and 'listeners' configured.
```
**Cause:** Kubernetes auto-injects a `KAFKA_PORT` environment variable into every pod in the
namespace when a Service named `kafka` exists. The Confluent cp-kafka image parses all `KAFKA_*`
env vars as broker settings, so `KAFKA_PORT=tcp://10.0.x.x:9092` becomes an invalid config.
**Fix:** `enableServiceLinks: false` in the Kafka Deployment spec (already set in `kafka.yaml`).

---

### Issue 2 — Kafka broker registration timeout

**Log:**
```
WARN Node 1 was unable to contact bootstrap brokers after 10000 ms
```
**Cause:** KRaft mode requires the broker to reach the controller on port 9093. The Kafka Service
only exposed port 9092.
**Fix:** Port 9093 added to the Kafka Service spec (already in `kafka.yaml`).

---

### Issue 3 — Topics disappear after Kafka pod restart

**Cause:** Kafka stores topic data in `/var/lib/kafka/data`. Without a PersistentVolumeClaim,
this is ephemeral pod storage — wiped on every restart.
**Fix (two-part):**
1. `KAFKA_AUTO_CREATE_TOPICS_ENABLE: "true"` — Kafka recreates topics on first use
2. Init container in `pipeline.yaml` — pre-creates all 5 topics before the pipeline starts
3. PersistentVolumeClaim in `kafka.yaml` — 5 Gi Azure Managed Disk survives pod restarts

---

### Issue 4 — Pipeline crashes: "Hosting failed to start / TaskCanceledException"

**Log:**
```
info: [Ingestion] Started. Listening on creditunionjson_ingestion_listener
info: [Ingestion] Shutting down gracefully
fail: Hosting failed to start
      System.Threading.Tasks.TaskCanceledException at KestrelServerImpl.BindAsync
```
**Cause (two bugs):**
- `KafkaStageListenerBase.ExecuteAsync` had no `await Task.Yield()` at startup, causing it
  to run synchronously on the host startup thread and block all other services from starting.
- `catch (OperationCanceledException)` was too broad — it caught librdkafka internal
  exceptions, returned silently, and .NET 8 called `StopApplication()` when `ExecuteAsync`
  completed as `RanToCompletion`.
**Fix:** Added `await Task.Yield()` at the start of `ExecuteAsync`, and changed the catch
to `when (ct.IsCancellationRequested)` + `throw` (already fixed in `KafkaStageListenerBase.cs`).

---

### Issue 5 — External URL unreachable (timeout)

**Symptom:** `curl http://<hostname>/healthz` times out. `kubectl port-forward` works.
**Cause:** Azure Load Balancer HTTP health probe sends `GET /` to nginx, gets `404`
(no matching Host header), marks all backends unhealthy, drops all external traffic.
**Fix:** Change LB health probes from HTTP to TCP (Step 12).

---

### Issue 6 — Let's Encrypt certificate stuck in "invalid" state

**Symptom:** `kubectl get certificate -n prism` shows `READY: False` for hours.
**Log:** `Timeout during connect (likely firewall problem)`
**Cause:** The pipeline ingress TLS block causes nginx to redirect ALL HTTP traffic to HTTPS,
including Let's Encrypt's HTTP-01 challenge validation path. Let's Encrypt does not follow
HTTPS redirects.
**Fix:** Add `ssl-redirect: false` to the `ingressTemplate` in the ClusterIssuer (Step 11).

---

### Issue 7 — BlobNotFound: pipeline can't download uploaded file

**Cause:** The webhook set `BlobUri` to the full Azure Storage URL from `data.url`
(`https://prism.blob.core.windows.net/prism/file.json`).
`BlobContainerClient.GetBlobClient(name)` expects a relative blob path (`file.json`),
not a full URL. Passing the full URL creates a path like
`{containerUri}/https%3A%2F%2F...` which does not exist.
**Fix:** Extract blob name from the Event Grid `subject` field instead (already fixed in `Program.cs`).

---

### Issue 8 — DNS does not resolve / external URL unreachable after fresh install

**Symptom:** `nslookup prism-app.southcentralus.cloudapp.azure.com` returns
`Non-existent domain`. `curl` to the hostname fails.

**Cause:** ingress-nginx was installed without the values file, so the DNS label annotation
was set to a different name (e.g. `prism-ingress`) instead of `prism-app`. The Kubernetes
ingress rules all specify `host: prism-app.southcentralus.cloudapp.azure.com`, so the
DNS name must match exactly.

**Fix (permanent — prevents recurrence):**
```powershell
helm upgrade ingress-nginx ingress-nginx/ingress-nginx `
  -n ingress-nginx `
  -f k8s/ingress-nginx-values.yaml
```

**Fix (manual — if Helm is not available):**
```powershell
# 1. Update the annotation on the service
kubectl annotate svc ingress-nginx-controller -n ingress-nginx `
  "service.beta.kubernetes.io/azure-dns-label-name=prism-app" --overwrite

# 2. Update the Azure public IP DNS label to match
$nodeRg = az aks show --name prism --resource-group DataAI --query nodeResourceGroup -o tsv
$lbIp = kubectl get svc ingress-nginx-controller -n ingress-nginx -o jsonpath='{.status.loadBalancer.ingress[0].ip}'
$ipName = az network public-ip list --resource-group $nodeRg --query "[?ipAddress=='$lbIp'].name" -o tsv
az network public-ip update --resource-group $nodeRg --name $ipName --dns-name prism-app

# 3. Verify (use Google DNS — local resolver may cache the old NXDOMAIN)
nslookup prism-app.southcentralus.cloudapp.azure.com 8.8.8.8
# Expected: Address: 20.118.85.90
```

> **Note:** After the annotation is updated, AKS will reconcile and rename the Azure public IP
> DNS label automatically within ~60 seconds. The manual `az network public-ip update` command
> just speeds this up.

---

## Quick Reference

### Check pod status
```powershell
kubectl get pods -n prism
kubectl describe pod <pod-name> -n prism
```

### Read logs
```powershell
kubectl logs -f deployment/prism-pipeline -n prism
kubectl logs <pod-name> -n prism -p          # previous crashed container
kubectl logs <pod-name> -n prism -c kafka-init  # init container
```

### Kafka operations (from inside the Kafka pod)
```powershell
kubectl exec -it deployment/kafka -n prism -- bash

kafka-topics --bootstrap-server kafka:9092 --list
kafka-topics --bootstrap-server kafka:9092 --describe --topic creditunionjson_ingestion_listener
kafka-consumer-groups --bootstrap-server kafka:9092 --list
kafka-consumer-groups --bootstrap-server kafka:9092 --describe --group prism-pipeline-CreditUnionJson-ingestion
```

### Decode a secret value
```powershell
kubectl get secret prism-pipeline-secrets -n prism `
  -o jsonpath='{.data.SQL_CONNECTION_STRING}' | `
  [System.Text.Encoding]::UTF8.GetString([System.Convert]::FromBase64String($input))
```

### Force rolling restart
```powershell
kubectl rollout restart deployment prism-pipeline -n prism
kubectl rollout status deployment prism-pipeline -n prism
kubectl rollout undo deployment prism-pipeline -n prism   # roll back
```

### URLs
| Resource | URL |
|----------|-----|
| Health check | `https://prism-app.southcentralus.cloudapp.azure.com/healthz` |
| Kafka UI | `https://prism-app.southcentralus.cloudapp.azure.com/kafka-ui` |
| Webhook endpoint | `https://prism-app.southcentralus.cloudapp.azure.com/webhooks/blob-events` |
