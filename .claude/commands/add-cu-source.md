Run the full end-to-end credit union onboarding workflow.

Guide the user through every step in order:

1. Gather CU ID, file format, sample file path, display name, and core banking system.

2. Validate the CU ID (uppercase + underscores, not already in configmap or src/).

3. **Check for format reuse opportunity** — read `k8s/configmap.yaml` to find all active CU IDs.
   For each active CU, check its pipeline format. Ask the user:
   > "Does {CuId}'s file have the **same column names, same sheet names, and same business logic**
   > as an existing pipeline (e.g. {existingCuId})? If yes, we can reuse its mappers as a thin wrapper
   > (no duplicate code) instead of generating new mapper classes from scratch."

   - If **yes (same format + logic)**: skip schema-analyst. Go straight to step 5 using PATH A (thin wrapper).
   - If **no (different format or different logic)**: continue with step 4.

4. Run the `schema-analyst` agent on the sample file and present results for user review.
   Wait for user confirmation before proceeding.

5. Run the `pipeline-builder` agent. Pass the reuse decision:
   - PATH A (thin wrapper): pass `sourceCuId` of the existing pipeline to reuse.
   - PATH B (full pipeline): pass the schema-analyst output as `schemaAnalysis`.

   The pipeline-builder generates all files + patches 4 files:
   Service.Transform.csproj, Service.Transform/Program.cs, Runner.csproj, Runner/Program.cs.

6. Run the `infra-builder` agent to patch:
   - Dockerfile.transform
   - configmap.yaml
   - topic-provisioner-job.yaml
   - Verify memory limits on schema-validation/rules-validation/publishing YAMLs (must be 1Gi)

7. Run the `test-builder` agent to generate the xUnit test project.
   For a thin wrapper pipeline, the test suite is lighter — focus on:
   - CreditUnionId property returns "{CuId}"
   - CuRegistry has correct CuId, CuName, SourceBlobPath
   - IngestionBatch has correct CuId
   - All entities have CuId rewritten to "{CuId}" (not the source pipeline's CuId)
   - ServiceCollectionExtensions registers the correct pipeline type as singleton

8. Run the `pipeline-auditor` agent and fix any FAIL items before proceeding.

9. Build BOTH the Transform service AND the Runner to catch compile errors in all 4 patched files:
   ```
   dotnet build src/Prism.Pipeline.Service.Transform/Prism.Pipeline.Service.Transform.csproj -warnaserror
   dotnet build src/Prism.Pipeline.Runner/Prism.Pipeline.Runner.csproj -warnaserror
   ```

10. Run tests:
    ```
    dotnet test tests/Prism.Pipeline.{CuId}.Tests/ --verbosity normal
    ```

11. Present the complete deployment checklist with exact kubectl commands:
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

    # Apply memory limit YAMLs if infra-builder updated them (always safe to run)
    kubectl apply -f k8s/schema-validation.yaml
    kubectl apply -f k8s/rules-validation.yaml
    kubectl apply -f k8s/publishing.yaml
    ```

Do not skip any step. Do not proceed to the next step until the current one passes.

$ARGUMENTS
