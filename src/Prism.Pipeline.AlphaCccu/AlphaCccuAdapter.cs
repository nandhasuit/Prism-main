using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OfficeOpenXml;
using Prism.Pipeline.AlphaCccu.Configuration;
using Prism.Pipeline.AlphaCccu.Mappers;
using Prism.Pipeline.Core.Contracts;
using Prism.Pipeline.Core.Models;
using Prism.Pipeline.Core.Models.Canonical;
using static Prism.Pipeline.Core.Models.Canonical.OnboardingStatus;
using static Prism.Pipeline.Core.Models.Canonical.SourceFileFormat;

namespace Prism.Pipeline.AlphaCccu;

/// <summary>
/// Canonical pipeline for Alpha CCCU using the DNA (Fiserv) XLSX export format.
/// Reads six sheets: Members_Active, Members_Closed, Deposits,
/// Loans_Current, Loans_Delinquent, and Transactions_MTD.
/// </summary>
public sealed class AlphaCccuPipeline : ICanonicalPipeline
{
    public static readonly string Id = "ALPHA_CCCU";

    private readonly AlphaCccuOptions _options;
    private readonly ILogger<AlphaCccuPipeline> _logger;

    // Sheet names
    private const string SheetMembersActive     = "Members_Active";
    private const string SheetMembersClosed     = "Members_Closed";
    private const string SheetDeposits          = "Deposits";
    private const string SheetLoansCurrent      = "Loans_Current";
    private const string SheetLoansDelinquent   = "Loans_Delinquent";
    private const string SheetTransactions      = "Transactions_MTD";

    public AlphaCccuPipeline(
        IOptions<AlphaCccuOptions> options,
        ILogger<AlphaCccuPipeline> logger)
    {
        _options = options.Value;
        _logger  = logger;
    }

    public string CreditUnionId => Id;

    public Task<CanonicalPipelineResult> ProcessFileAsync(
        string filePath,
        CancellationToken cancellationToken = default)
    {
        // EPPlus is synchronous; wrap in Task.Run to avoid blocking the thread pool.
        return Task.Run(() => Process(filePath, cancellationToken), cancellationToken);
    }

    // ── Core processing ───────────────────────────────────────────────────────

    private CanonicalPipelineResult Process(string filePath, CancellationToken ct)
    {
        _logger.LogInformation(
            "Pipeline [{CreditUnionId}] starting processing of file: {FilePath}",
            CreditUnionId, filePath);

        ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

        string cuId       = CreditUnionId;
        string batchId    = Guid.NewGuid().ToString();
        string sourceFile = Path.GetFileName(filePath);

        List<CuMember>      members      = [];
        List<CuAccount>     accounts     = [];
        List<CuLoan>        loans        = [];
        List<CuTransaction> transactions = [];
        List<CuJointOwner>  jointOwners  = [];
        List<PipelineError>  errors       = [];

        int totalRowCount = 0;

        using var package = new ExcelPackage(new FileInfo(filePath));

        // ── Members_Active (two-row header: row 1 = labels, row 2 = column names) ──
        ct.ThrowIfCancellationRequested();
        IReadOnlyList<IReadOnlyDictionary<string, string>> activeRows =
            ReadSheet(package, SheetMembersActive, headerRow: 2);
        totalRowCount += activeRows.Count;

        for (int i = 0; i < activeRows.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                members.Add(AlphaCccuMemberMapper.Map(activeRows[i], cuId, batchId, sourceFile));
            }
            catch (Exception ex)
            {
                LogAndRecordError(errors, i, "Members_Active", ex);
            }
        }

        // ── Members_Closed (same two-row header structure) ────────────────────
        ct.ThrowIfCancellationRequested();
        IReadOnlyList<IReadOnlyDictionary<string, string>> closedRows =
            ReadSheet(package, SheetMembersClosed, headerRow: 2);
        totalRowCount += closedRows.Count;

        for (int i = 0; i < closedRows.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                members.Add(AlphaCccuMemberMapper.Map(closedRows[i], cuId, batchId, sourceFile));
            }
            catch (Exception ex)
            {
                LogAndRecordError(errors, activeRows.Count + i, "Members_Closed", ex);
            }
        }

        _logger.LogInformation(
            "Pipeline [{CreditUnionId}] mapped {Count} members ({Active} active, {Closed} closed)",
            CreditUnionId, members.Count, activeRows.Count, closedRows.Count);

        // Build a quick member-ID lookup for FK validation (informational only — we do not drop rows)
        HashSet<string> memberIds = new(members.Select(m => m.MemberId), StringComparer.Ordinal);

        // ── Deposits ─────────────────────────────────────────────────────────
        ct.ThrowIfCancellationRequested();
        IReadOnlyList<IReadOnlyDictionary<string, string>> depositRows =
            ReadSheet(package, SheetDeposits, headerRow: 1);
        totalRowCount += depositRows.Count;

        for (int i = 0; i < depositRows.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                string memberId = GetRequired(depositRows[i], "MemberNumber");
                if (!memberIds.Contains(memberId))
                {
                    _logger.LogWarning(
                        "Pipeline [{CreditUnionId}] Deposits row {Index}: MemberNumber '{MemberId}' not found in Members sheets",
                        CreditUnionId, i, memberId);
                }
                accounts.Add(AlphaCccuAccountMapper.Map(depositRows[i], cuId, memberId, batchId, sourceFile));
            }
            catch (Exception ex)
            {
                LogAndRecordError(errors, i, "Deposits", ex);
            }
        }

        // ── Loans_Current ─────────────────────────────────────────────────────
        ct.ThrowIfCancellationRequested();
        IReadOnlyList<IReadOnlyDictionary<string, string>> currentLoanRows =
            ReadSheet(package, SheetLoansCurrent, headerRow: 1);
        totalRowCount += currentLoanRows.Count;

        for (int i = 0; i < currentLoanRows.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                string memberId = GetRequired(currentLoanRows[i], "MemberNumber");
                loans.Add(AlphaCccuLoanMapper.Map(currentLoanRows[i], cuId, memberId, batchId, sourceFile, isDelinquent: false));
            }
            catch (Exception ex)
            {
                LogAndRecordError(errors, i, "Loans_Current", ex);
            }
        }

        // ── Loans_Delinquent ──────────────────────────────────────────────────
        ct.ThrowIfCancellationRequested();
        IReadOnlyList<IReadOnlyDictionary<string, string>> delinqLoanRows =
            ReadSheet(package, SheetLoansDelinquent, headerRow: 1);
        totalRowCount += delinqLoanRows.Count;

        for (int i = 0; i < delinqLoanRows.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                string memberId = GetRequired(delinqLoanRows[i], "MemberNumber");
                loans.Add(AlphaCccuLoanMapper.Map(delinqLoanRows[i], cuId, memberId, batchId, sourceFile, isDelinquent: true));
            }
            catch (Exception ex)
            {
                LogAndRecordError(errors, i, "Loans_Delinquent", ex);
            }
        }

        _logger.LogInformation(
            "Pipeline [{CreditUnionId}] mapped {Count} loans ({Current} current, {Delinq} delinquent)",
            CreditUnionId, loans.Count, currentLoanRows.Count, delinqLoanRows.Count);

        // ── Transactions_MTD ──────────────────────────────────────────────────
        ct.ThrowIfCancellationRequested();
        IReadOnlyList<IReadOnlyDictionary<string, string>> txRows =
            ReadSheet(package, SheetTransactions, headerRow: 1);
        totalRowCount += txRows.Count;

        // Build account-ID set for FK validation
        HashSet<string> accountIds = new(accounts.Select(a => a.AccountId), StringComparer.Ordinal);

        for (int i = 0; i < txRows.Count; i++)
        {
            ct.ThrowIfCancellationRequested();

            // Skip periodic subtotal/summary rows that DNA exports with a blank AccountNumber
            string accountId = txRows[i].TryGetValue("AccountNumber", out string? acctVal)
                ? acctVal?.Trim() ?? string.Empty
                : string.Empty;
            if (string.IsNullOrEmpty(accountId)) continue;

            try
            {
                string memberId  = GetRequired(txRows[i], "MemberNumber");

                if (!accountIds.Contains(accountId))
                {
                    _logger.LogWarning(
                        "Pipeline [{CreditUnionId}] Transactions row {Index}: AccountNumber '{AccountId}' not found in Deposits",
                        CreditUnionId, i, accountId);
                }

                transactions.Add(AlphaCccuTransactionMapper.Map(
                    txRows[i], cuId, accountId, memberId, i, batchId, sourceFile));
            }
            catch (Exception ex)
            {
                LogAndRecordError(errors, i, "Transactions_MTD", ex);
            }
        }

        _logger.LogInformation(
            "Pipeline [{CreditUnionId}] finished: {Members} members, {Accounts} accounts, " +
            "{Loans} loans, {Txns} transactions, {Errors} errors",
            CreditUnionId, members.Count, accounts.Count,
            loans.Count, transactions.Count, errors.Count);

        // ── IngestionBatch ────────────────────────────────────────────────────
        IngestionBatch batch = new()
        {
            IngestionBatchId = batchId,
            CuId             = cuId,
            RunType          = BatchRunType.Bau,
            SourceFilePath   = sourceFile,
            Status           = errors.Count == 0 ? BatchStatus.Succeeded : BatchStatus.Failed,
            RowsRead         = totalRowCount,
            RowsLoaded       = members.Count + accounts.Count + loans.Count + transactions.Count,
            RowsFailed       = errors.Count,
            StartedAt        = DateTime.UtcNow,
            CompletedAt      = DateTime.UtcNow
        };

        // ── CuRegistry ────────────────────────────────────────────────────────
        CuRegistry registry = new()
        {
            CuId              = cuId,
            CuName            = "Alpha CCCU",
            CoreBankingSystem = "DNA (Fiserv)",
            SourceFileFormat  = Xlsx,
            SourceBlobPath    = $"{CreditUnionId}/",
            OnboardingStatus  = Active,
            UpdatedAt         = DateTime.UtcNow
        };

        return errors.Count == 0
            ? CanonicalPipelineResult.Success(CreditUnionId, filePath,
                members, accounts, loans, transactions, jointOwners, batch, registry)
            : CanonicalPipelineResult.Partial(CreditUnionId, filePath,
                members, accounts, loans, transactions, jointOwners, batch, registry, errors);
    }

    // ── Sheet reader ──────────────────────────────────────────────────────────

    /// <summary>
    /// Reads a worksheet into a list of row dictionaries.
    /// </summary>
    /// <param name="package">The open EPPlus package.</param>
    /// <param name="sheetName">Worksheet name.</param>
    /// <param name="headerRow">1-based row index that contains column headers.</param>
    private IReadOnlyList<IReadOnlyDictionary<string, string>> ReadSheet(
        ExcelPackage package,
        string sheetName,
        int headerRow)
    {
        ExcelWorksheet? ws = package.Workbook.Worksheets[sheetName];
        if (ws is null)
        {
            _logger.LogWarning(
                "Pipeline [{CreditUnionId}] worksheet '{Sheet}' not found — skipping.",
                CreditUnionId, sheetName);
            return Array.Empty<IReadOnlyDictionary<string, string>>();
        }

        int lastCol = ws.Dimension?.End.Column ?? 0;
        int lastRow = ws.Dimension?.End.Row    ?? 0;

        if (lastCol == 0 || lastRow <= headerRow)
        {
            _logger.LogWarning(
                "Pipeline [{CreditUnionId}] worksheet '{Sheet}' is empty or has no data rows.",
                CreditUnionId, sheetName);
            return Array.Empty<IReadOnlyDictionary<string, string>>();
        }

        // Build column-name → zero-based index map from the header row
        Dictionary<string, int> columnIndex = new(StringComparer.OrdinalIgnoreCase);
        for (int col = 1; col <= lastCol; col++)
        {
            string? header = ws.Cells[headerRow, col].Text?.Trim();
            if (!string.IsNullOrEmpty(header) && !columnIndex.ContainsKey(header))
                columnIndex[header] = col;
        }

        int dataStartRow = headerRow + 1;
        List<IReadOnlyDictionary<string, string>> rows = new(lastRow - dataStartRow + 1);

        for (int row = dataStartRow; row <= lastRow; row++)
        {
            // Skip entirely blank rows
            bool hasData = false;
            for (int col = 1; col <= lastCol; col++)
            {
                if (!string.IsNullOrWhiteSpace(ws.Cells[row, col].Text))
                {
                    hasData = true;
                    break;
                }
            }
            if (!hasData) continue;

            Dictionary<string, string> dict = new(columnIndex.Count, StringComparer.OrdinalIgnoreCase);
            foreach ((string header, int colIdx) in columnIndex)
                dict[header] = ws.Cells[row, colIdx].Text ?? string.Empty;

            rows.Add(dict);
        }

        _logger.LogInformation(
            "Pipeline [{CreditUnionId}] sheet '{Sheet}' read {Count} data rows.",
            CreditUnionId, sheetName, rows.Count);

        return rows;
    }

    // ── Error helpers ─────────────────────────────────────────────────────────

    private void LogAndRecordError(
        List<PipelineError> errors,
        int rowIndex,
        string sheetName,
        Exception ex)
    {
        _logger.LogWarning(
            ex,
            "Pipeline [{CreditUnionId}] failed to map row {Index} in sheet '{Sheet}'",
            CreditUnionId, rowIndex, sheetName);

        errors.Add(new PipelineError
        {
            RowIndex  = rowIndex,
            FieldName = sheetName,
            Message   = ex.Message,
            RawValue  = null,
            Severity  = ErrorSeverity.Error
        });
    }

    private static string GetRequired(IReadOnlyDictionary<string, string> row, string column)
    {
        if (!row.TryGetValue(column, out string? value) || string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException($"Required column '{column}' is missing or empty.");
        return value.Trim();
    }
}
