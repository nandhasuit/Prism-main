namespace Prism.Pipeline.Persistence.Entities;

/// <summary>
/// EF Core entity for audit.PipelineValidationReports.
/// Stores a flat summary of the three-gate validation run for each ingestion batch,
/// plus the full gate detail serialised as JSON for deep inspection.
/// </summary>
public sealed class PipelineValidationReportEntity
{
    // ── Identity ──────────────────────────────────────────────────────────────
    public required string   IngestionBatchId { get; set; }
    public required string   CuId             { get; set; }
    public required string   SourceFileName   { get; set; }
    public          DateTime ReportedAt       { get; set; }

    // ── Overall verdict ───────────────────────────────────────────────────────
    public required string OverallStatus  { get; set; }   // "Passed" | "PartiallyPassed" | "Failed"
    public          bool   AllGatesPassed { get; set; }
    public          int    TotalErrors    { get; set; }
    public          int    TotalWarnings  { get; set; }

    // ── Gate summaries ────────────────────────────────────────────────────────
    public bool Gate1Passed     { get; set; }
    public int  Gate1ErrorCount { get; set; }
    public bool Gate2Passed     { get; set; }
    public int  Gate2ErrorCount { get; set; }
    public bool Gate3Passed     { get; set; }
    public int  Gate3ErrorCount { get; set; }

    // ── Source counts ─────────────────────────────────────────────────────────
    public int SourceMemberCount      { get; set; }
    public int SourceAccountCount     { get; set; }
    public int SourceLoanCount        { get; set; }
    public int SourceTransactionCount { get; set; }

    // ── Prod counts (what actually landed in DB) ──────────────────────────────
    public int ProdMemberCount      { get; set; }
    public int ProdAccountCount     { get; set; }
    public int ProdLoanCount        { get; set; }
    public int ProdTransactionCount { get; set; }

    // ── DQ summary ────────────────────────────────────────────────────────────
    public int DqBlocked  { get; set; }
    public int DqWarnings { get; set; }

    // ── Full gate detail for debugging / dashboards ───────────────────────────
    /// <summary>Full JSON of the three ValidationGate objects and all snapshots.</summary>
    public string? GateDetailsJson { get; set; }
}
