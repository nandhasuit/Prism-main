Run the `test-builder` agent to generate or regenerate the full xUnit test suite for a credit union pipeline.

Ask the user for the CU ID (e.g. ALPHA_CCCU).

Verify `src/Prism.Pipeline.{CuId}/` exists. If not found, stop and tell the user to run /add-cu-source first.

Detect the file format automatically from the SourceFileFormat value in {CuId}Pipeline.cs.

If `tests/Prism.Pipeline.{CuId}.Tests/` already exists, ask:
  1. Regenerate all (overwrite)
  2. Add only missing test files
  3. Cancel

Run the `test-builder` agent to produce:
- `{CuId}PipelineTests.cs` (8+ tests)
- `Mappers/{CuId}MemberMapperTests.cs`
- `Mappers/{CuId}AccountMapperTests.cs`
- `Mappers/{CuId}LoanMapperTests.cs`
- `Mappers/{CuId}TransactionMapperTests.cs`
- `Extensions/ServiceCollectionExtensionsTests.cs`
- `Prism.Pipeline.{CuId}.Tests.csproj`

After test-builder completes, run: dotnet test tests/Prism.Pipeline.{CuId}.Tests/ --verbosity normal

Report the final pass/fail count.

$ARGUMENTS
