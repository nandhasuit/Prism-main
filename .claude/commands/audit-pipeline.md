Run the `pipeline-auditor` agent to check one or all credit union pipelines against the 25-point completeness checklist.

Ask the user:
- Enter a CU ID (e.g. CREDIT_UNION_A) to audit one pipeline
- Enter 'all' to audit every pipeline listed in k8s/configmap.yaml under PIPELINE__ACTIVECUIDS__*

For each CU ID to audit, run the `pipeline-auditor` agent.

For 'all': show a summary table across all pipelines first, then full failure details for any with FAILs.

Format:
```
CU ID              Passed  Failed  Status
─────────────────────────────────────────
CreditUnionJson    25/25   0       ✅ READY
ALPHA_CCCU         22/25   3       ❌ NEEDS FIXES
```

If there are any FAIL items, ask: "Would you like me to fix them now?"
If yes: read the relevant file, make the fix, then re-run pipeline-auditor to confirm.

$ARGUMENTS
