Run the `schema-analyst` agent to analyze a sample data file and produce a complete schema analysis — without writing any code.

Ask the user for:
1. Absolute path to the sample file
2. CU ID this file belongs to (e.g. ALPHA_CCCU)
3. Primary key field that uniquely identifies a member record

Auto-detect the format from the file extension (.json, .csv, .xml, .xlsx, .txt) and confirm with the user.

Run the `schema-analyst` agent and display the full output:
- Field inventory (name, type, nullability, examples)
- Canonical field mapping table (source field → CuMember / CuAccount / CuLoan / CuTransaction)
- Suggested Gate 1 structural validation rules
- Suggested Gate 2 business rule validation rules
- Identified edge cases and date format notes

After presenting results, ask:
1. Proceed to full onboarding → run /add-cu-source
2. Correct a mapping → apply and re-run schema-analyst
3. Save for reference → write to docs/schema-analysis/{CuId}_{format}_analysis.md

$ARGUMENTS
