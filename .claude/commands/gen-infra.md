Run the `infra-builder` agent to update all infrastructure files for a credit union pipeline.

Ask the user for the CU ID (e.g. ALPHA_CCCU).

Verify `src/Prism.Pipeline.{CuId}/` exists before proceeding. If not found, stop and tell the user to run /add-cu-source first.

Run the `infra-builder` agent to apply all 3 infrastructure changes:
1. `k8s/dockerfiles/Dockerfile.transform` — add COPY line for the new pipeline .csproj
2. `k8s/configmap.yaml` — add PIPELINE__ACTIVECUIDS__N entry
3. `k8s/jobs/topic-provisioner-job.yaml` — add 10 Kafka topics (5 pipeline + 5 DLQ)

After infra-builder completes, present the exact kubectl deployment commands the user must run.

$ARGUMENTS
