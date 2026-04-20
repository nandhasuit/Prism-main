using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using OfficeOpenXml;
using Prism.Pipeline.AlphaCccu;
using Prism.Pipeline.AlphaCccu.Configuration;
using Prism.Pipeline.Core.Contracts;
using Prism.Pipeline.Core.Models;
using Prism.Pipeline.Core.Models.Canonical;
using Prism.Pipeline.SIGMA_CCCU.Configuration;

namespace Prism.Pipeline.SIGMA_CCCU.Tests;

/// <summary>
/// Tests for <see cref="SigmaCccuPipeline"/>.
/// The pipeline is a thin wrapper around <see cref="AlphaCccuPipeline"/> that rewrites the CU
/// identity on every canonical entity.  Tests exercise that rewrite behaviour and verify the
/// CuRegistry is always created with the Sigma identity — regardless of what the inner pipeline
/// would have produced.
///
/// Because the inner pipeline uses EPPlus directly (reads from FileInfo), tests that exercise the
/// full pipeline write a minimal XLSX workbook to a temp file and clean up afterwards.
/// Tests that only verify identity properties or error-path behaviour construct the pipeline
/// without any file I/O.
/// </summary>
public sealed class SigmaCccuPipelineTests : IDisposable
{
    private readonly List<string> _tempFiles = new();

    // ── Factory helpers ───────────────────────────────────────────────────────

    private static SigmaCccuPipeline BuildPipeline()
    {
        IOptions<SigmaCccuOptions> sigmaOptions  = Options.Create(new SigmaCccuOptions());
        IOptions<AlphaCccuOptions> alphaOptions  = Options.Create(new AlphaCccuOptions());
        NullLogger<SigmaCccuPipeline>  sigmaLogger = NullLogger<SigmaCccuPipeline>.Instance;
        NullLogger<AlphaCccuPipeline>  alphaLogger = NullLogger<AlphaCccuPipeline>.Instance;
        return new SigmaCccuPipeline(sigmaOptions, alphaOptions, sigmaLogger, alphaLogger);
    }

    /// <summary>
    /// Writes an in-memory XLSX workbook to a temp file and registers it for cleanup.
    /// Returns the absolute file path.
    /// </summary>
    private string WriteTempXlsx(Action<ExcelPackage> populate)
    {
        ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
        string path = Path.GetTempFileName() + ".xlsx";
        _tempFiles.Add(path);
        using ExcelPackage pkg = new(new FileInfo(path));
        populate(pkg);
        pkg.Save();
        return path;
    }

    /// <summary>
    /// Adds a sheet with a header row and zero or more data rows.
    /// <paramref name="headerRow"/> is 1-based; rows above it are filled with a placeholder
    /// to match the two-row-header layout expected by AlphaCccuPipeline.
    /// </summary>
    private static void AddSheet(
        ExcelPackage pkg,
        string name,
        string[] headers,
        IEnumerable<string[]>? dataRows = null,
        int headerRow = 1)
    {
        ExcelWorksheet ws = pkg.Workbook.Worksheets.Add(name);

        for (int filler = 1; filler < headerRow; filler++)
            ws.Cells[filler, 1].Value = "Section Label";

        for (int c = 0; c < headers.Length; c++)
            ws.Cells[headerRow, c + 1].Value = headers[c];

        if (dataRows is null) return;

        int row = headerRow + 1;
        foreach (string[] values in dataRows)
        {
            for (int c = 0; c < values.Length; c++)
                ws.Cells[row, c + 1].Value = values[c];
            row++;
        }
    }

    // ── Shared column header definitions (mirror AlphaCccu sheet layout) ─────

    private static readonly string[] MemberHeaders =
    [
        "MemberNumber", "FirstName", "LastName", "DateOfBirth",
        "Address1", "City", "State", "PostalCode",
        "CellPhone", "HomePhone", "WorkPhone", "EmailAddress",
        "MemberSince", "MemberStatus", "ClosureReason",
        "CreditScore", "AnnualIncome", "Employer"
    ];

    private static readonly string[] DepositHeaders =
    [
        "MemberNumber", "AccountNumber", "ProductCode", "OpenDate",
        "AccountStatus", "CurrentBalance", "AvailableBalance",
        "DividendRate", "MaturityDate"
    ];

    private static readonly string[] LoanHeaders =
    [
        "MemberNumber", "LoanNumber", "LoanType", "LoanPurpose",
        "OriginationDate", "OriginalAmount", "CurrentBalance", "InterestRate",
        "TermMonths", "PaymentAmount", "NextPaymentDueDate", "DaysPastDue",
        "CollateralType", "CollateralValue", "CreditScoreAtOrigination",
        "DebtToIncomeRatio", "OriginationChannel"
    ];

    private static readonly string[] TxHeaders =
    [
        "MemberNumber", "AccountNumber", "TransactionDate", "PostedDate",
        "Amount", "TransactionCode", "CheckNumber",
        "TransactionDescription", "RunningBalance", "Channel"
    ];

    // ── Identity tests ────────────────────────────────────────────────────────

    [Fact]
    public void Should_ReturnSigmaCccuCreditUnionId_When_PropertyRead()
    {
        SigmaCccuPipeline pipeline = BuildPipeline();

        pipeline.CreditUnionId.Should().Be("SIGMA_CCCU");
    }

    [Fact]
    public void Should_ReturnCreditUnionId_MatchingStaticIdField()
    {
        SigmaCccuPipeline pipeline = BuildPipeline();

        pipeline.CreditUnionId.Should().Be(SigmaCccuPipeline.Id);
    }

    [Fact]
    public void Should_NotReturnAlphaCccuId_When_CreditUnionIdRead()
    {
        SigmaCccuPipeline pipeline = BuildPipeline();

        pipeline.CreditUnionId.Should().NotBe(AlphaCccuPipeline.Id);
    }

    // ── CuRegistry rewrite tests ──────────────────────────────────────────────

    [Fact]
    public async Task Should_SetRegistryCuIdToSigmaCccu_When_ValidXlsxProvided()
    {
        string path = WriteTempXlsx(pkg =>
        {
            AddSheet(pkg, "Members_Active", MemberHeaders, new[]
            {
                new[] { "M001", "Alice", "Smith", "05/15/1980",
                        "1 Oak Ave", "Madison", "WI", "53703",
                        "608-555-0100", "", "", "alice@example.com",
                        "01/01/2010", "Active", "", "720", "65000", "Acme Corp" }
            }, headerRow: 2);
            AddSheet(pkg, "Members_Closed", MemberHeaders, headerRow: 2);
            AddSheet(pkg, "Deposits",         DepositHeaders);
            AddSheet(pkg, "Loans_Current",    LoanHeaders);
            AddSheet(pkg, "Loans_Delinquent", LoanHeaders);
            AddSheet(pkg, "Transactions_MTD", TxHeaders);
        });

        SigmaCccuPipeline pipeline = BuildPipeline();
        CanonicalPipelineResult result = await pipeline.ProcessFileAsync(path);

        result.Registry.CuId.Should().Be("SIGMA_CCCU");
    }

    [Fact]
    public async Task Should_SetRegistryCuNameToSigmaCommunity_When_ValidXlsxProvided()
    {
        string path = WriteTempXlsx(pkg =>
        {
            AddSheet(pkg, "Members_Active",   MemberHeaders, headerRow: 2);
            AddSheet(pkg, "Members_Closed",   MemberHeaders, headerRow: 2);
            AddSheet(pkg, "Deposits",         DepositHeaders);
            AddSheet(pkg, "Loans_Current",    LoanHeaders);
            AddSheet(pkg, "Loans_Delinquent", LoanHeaders);
            AddSheet(pkg, "Transactions_MTD", TxHeaders);
        });

        SigmaCccuPipeline pipeline = BuildPipeline();
        CanonicalPipelineResult result = await pipeline.ProcessFileAsync(path);

        result.Registry.CuName.Should().Be("Sigma Community Credit Union");
    }

    [Fact]
    public async Task Should_SetRegistrySourceBlobPathToSigmaPrefix_When_ValidXlsxProvided()
    {
        string path = WriteTempXlsx(pkg =>
        {
            AddSheet(pkg, "Members_Active",   MemberHeaders, headerRow: 2);
            AddSheet(pkg, "Members_Closed",   MemberHeaders, headerRow: 2);
            AddSheet(pkg, "Deposits",         DepositHeaders);
            AddSheet(pkg, "Loans_Current",    LoanHeaders);
            AddSheet(pkg, "Loans_Delinquent", LoanHeaders);
            AddSheet(pkg, "Transactions_MTD", TxHeaders);
        });

        SigmaCccuPipeline pipeline = BuildPipeline();
        CanonicalPipelineResult result = await pipeline.ProcessFileAsync(path);

        result.Registry.SourceBlobPath.Should().Be("SIGMA_CCCU/");
    }

    [Fact]
    public async Task Should_SetRegistryCoreSystemToDnaFiserv_When_ValidXlsxProvided()
    {
        string path = WriteTempXlsx(pkg =>
        {
            AddSheet(pkg, "Members_Active",   MemberHeaders, headerRow: 2);
            AddSheet(pkg, "Members_Closed",   MemberHeaders, headerRow: 2);
            AddSheet(pkg, "Deposits",         DepositHeaders);
            AddSheet(pkg, "Loans_Current",    LoanHeaders);
            AddSheet(pkg, "Loans_Delinquent", LoanHeaders);
            AddSheet(pkg, "Transactions_MTD", TxHeaders);
        });

        SigmaCccuPipeline pipeline = BuildPipeline();
        CanonicalPipelineResult result = await pipeline.ProcessFileAsync(path);

        result.Registry.CoreBankingSystem.Should().Be("DNA (Fiserv)");
    }

    // ── IngestionBatch rewrite tests ──────────────────────────────────────────

    [Fact]
    public async Task Should_SetBatchCuIdToSigmaCccu_When_ValidXlsxProvided()
    {
        string path = WriteTempXlsx(pkg =>
        {
            AddSheet(pkg, "Members_Active", MemberHeaders, new[]
            {
                new[] { "M001", "Alice", "Smith", "05/15/1980",
                        "", "", "", "", "", "", "", "",
                        "01/01/2010", "Active", "", "", "", "" }
            }, headerRow: 2);
            AddSheet(pkg, "Members_Closed",   MemberHeaders, headerRow: 2);
            AddSheet(pkg, "Deposits",         DepositHeaders);
            AddSheet(pkg, "Loans_Current",    LoanHeaders);
            AddSheet(pkg, "Loans_Delinquent", LoanHeaders);
            AddSheet(pkg, "Transactions_MTD", TxHeaders);
        });

        SigmaCccuPipeline pipeline = BuildPipeline();
        CanonicalPipelineResult result = await pipeline.ProcessFileAsync(path);

        result.Batch.CuId.Should().Be("SIGMA_CCCU");
    }

    // ── Entity CuId rewrite tests ─────────────────────────────────────────────

    [Fact]
    public async Task Should_RewriteMemberCuIdToSigmaCccu_When_ValidXlsxProvided()
    {
        string path = WriteTempXlsx(pkg =>
        {
            AddSheet(pkg, "Members_Active", MemberHeaders, new[]
            {
                new[] { "M001", "Alice", "Smith", "05/15/1980",
                        "1 Oak Ave", "Madison", "WI", "53703",
                        "608-555-0100", "", "", "alice@example.com",
                        "01/01/2010", "Active", "", "720", "65000", "Acme Corp" },
                new[] { "M002", "Bob", "Jones", "03/12/1975",
                        "", "", "", "", "", "", "", "",
                        "06/01/2015", "Active", "", "", "", "" }
            }, headerRow: 2);
            AddSheet(pkg, "Members_Closed",   MemberHeaders, headerRow: 2);
            AddSheet(pkg, "Deposits",         DepositHeaders);
            AddSheet(pkg, "Loans_Current",    LoanHeaders);
            AddSheet(pkg, "Loans_Delinquent", LoanHeaders);
            AddSheet(pkg, "Transactions_MTD", TxHeaders);
        });

        SigmaCccuPipeline pipeline = BuildPipeline();
        CanonicalPipelineResult result = await pipeline.ProcessFileAsync(path);

        result.Members.Should().HaveCount(2);
        result.Members.Should().OnlyContain(m => m.CuId == "SIGMA_CCCU");
    }

    [Fact]
    public async Task Should_RewriteAccountCuIdToSigmaCccu_When_ValidXlsxProvided()
    {
        string path = WriteTempXlsx(pkg =>
        {
            AddSheet(pkg, "Members_Active", MemberHeaders, new[]
            {
                new[] { "M001", "Alice", "Smith", "05/15/1980",
                        "", "", "", "", "", "", "", "",
                        "01/01/2010", "Active", "", "", "", "" }
            }, headerRow: 2);
            AddSheet(pkg, "Members_Closed", MemberHeaders, headerRow: 2);
            AddSheet(pkg, "Deposits", DepositHeaders, new[]
            {
                new[] { "M001", "ACC001", "SHR", "01/01/2010",
                        "Active", "5000.00", "4900.00", "0.005", "" },
                new[] { "M001", "ACC002", "CHK", "03/15/2015",
                        "Active", "1200.00", "1200.00", "0.001", "" }
            });
            AddSheet(pkg, "Loans_Current",    LoanHeaders);
            AddSheet(pkg, "Loans_Delinquent", LoanHeaders);
            AddSheet(pkg, "Transactions_MTD", TxHeaders);
        });

        SigmaCccuPipeline pipeline = BuildPipeline();
        CanonicalPipelineResult result = await pipeline.ProcessFileAsync(path);

        result.Accounts.Should().HaveCount(2);
        result.Accounts.Should().OnlyContain(a => a.CuId == "SIGMA_CCCU");
    }

    [Fact]
    public async Task Should_RewriteLoanCuIdToSigmaCccu_When_ValidXlsxProvided()
    {
        string path = WriteTempXlsx(pkg =>
        {
            AddSheet(pkg, "Members_Active", MemberHeaders, new[]
            {
                new[] { "M001", "Alice", "Smith", "05/15/1980",
                        "", "", "", "", "", "", "", "",
                        "01/01/2010", "Active", "", "", "", "" }
            }, headerRow: 2);
            AddSheet(pkg, "Members_Closed", MemberHeaders, headerRow: 2);
            AddSheet(pkg, "Deposits",       DepositHeaders);
            AddSheet(pkg, "Loans_Current",  LoanHeaders, new[]
            {
                new[] { "M001", "LN001", "Auto", "Purchase",
                        "06/01/2022", "20000.00", "15000.00", "5.99",
                        "60", "380.00", "", "0",
                        "Vehicle", "18000.00", "", "", "Branch" }
            });
            AddSheet(pkg, "Loans_Delinquent", LoanHeaders, new[]
            {
                new[] { "M001", "LN002", "Personal", "",
                        "03/01/2021", "5000.00", "4200.00", "9.99",
                        "48", "120.00", "", "60",
                        "", "", "", "", "" }
            });
            AddSheet(pkg, "Transactions_MTD", TxHeaders);
        });

        SigmaCccuPipeline pipeline = BuildPipeline();
        CanonicalPipelineResult result = await pipeline.ProcessFileAsync(path);

        result.Loans.Should().HaveCount(2);
        result.Loans.Should().OnlyContain(l => l.CuId == "SIGMA_CCCU");
    }

    [Fact]
    public async Task Should_RewriteTransactionCuIdToSigmaCccu_When_ValidXlsxProvided()
    {
        string path = WriteTempXlsx(pkg =>
        {
            AddSheet(pkg, "Members_Active", MemberHeaders, new[]
            {
                new[] { "M001", "Alice", "Smith", "05/15/1980",
                        "", "", "", "", "", "", "", "",
                        "01/01/2010", "Active", "", "", "", "" }
            }, headerRow: 2);
            AddSheet(pkg, "Members_Closed", MemberHeaders, headerRow: 2);
            AddSheet(pkg, "Deposits", DepositHeaders, new[]
            {
                new[] { "M001", "ACC001", "SHR", "01/01/2010",
                        "Active", "5000.00", "4900.00", "0.005", "" }
            });
            AddSheet(pkg, "Loans_Current",    LoanHeaders);
            AddSheet(pkg, "Loans_Delinquent", LoanHeaders);
            AddSheet(pkg, "Transactions_MTD", TxHeaders, new[]
            {
                new[] { "M001", "ACC001", "01/10/2024", "01/10/2024",
                        "200.00", "DD", "", "Payroll", "5200.00", "Teller" },
                new[] { "M001", "ACC001", "01/11/2024", "01/11/2024",
                        "-50.00", "WD", "", "ATM Withdrawal", "5150.00", "ATM" }
            });
        });

        SigmaCccuPipeline pipeline = BuildPipeline();
        CanonicalPipelineResult result = await pipeline.ProcessFileAsync(path);

        result.Transactions.Should().HaveCount(2);
        result.Transactions.Should().OnlyContain(t => t.CuId == "SIGMA_CCCU");
    }

    // ── Member data integrity (rewrite must not corrupt field values) ─────────

    [Fact]
    public async Task Should_PreserveMemberFieldValues_When_CuIdRewritten()
    {
        string path = WriteTempXlsx(pkg =>
        {
            AddSheet(pkg, "Members_Active", MemberHeaders, new[]
            {
                new[] { "M001", "Alice", "Smith", "05/15/1980",
                        "1 Oak Ave", "Madison", "WI", "53703",
                        "608-555-0100", "", "", "alice@example.com",
                        "01/01/2010", "Active", "", "720", "65000", "Acme Corp" }
            }, headerRow: 2);
            AddSheet(pkg, "Members_Closed",   MemberHeaders, headerRow: 2);
            AddSheet(pkg, "Deposits",         DepositHeaders);
            AddSheet(pkg, "Loans_Current",    LoanHeaders);
            AddSheet(pkg, "Loans_Delinquent", LoanHeaders);
            AddSheet(pkg, "Transactions_MTD", TxHeaders);
        });

        SigmaCccuPipeline pipeline = BuildPipeline();
        CanonicalPipelineResult result = await pipeline.ProcessFileAsync(path);

        result.Members.Should().HaveCount(1);
        CuMember member = result.Members[0];
        member.CuId.Should().Be("SIGMA_CCCU");
        member.MemberId.Should().Be("M001");
        member.FirstName.Should().Be("Alice");
        member.LastName.Should().Be("Smith");
    }

    // ── Empty-file / error-path tests ─────────────────────────────────────────

    [Fact]
    public async Task Should_ReturnSuccessWithZeroCounts_When_AllSheetsEmpty()
    {
        string path = WriteTempXlsx(pkg =>
        {
            AddSheet(pkg, "Members_Active",   MemberHeaders, headerRow: 2);
            AddSheet(pkg, "Members_Closed",   MemberHeaders, headerRow: 2);
            AddSheet(pkg, "Deposits",         DepositHeaders);
            AddSheet(pkg, "Loans_Current",    LoanHeaders);
            AddSheet(pkg, "Loans_Delinquent", LoanHeaders);
            AddSheet(pkg, "Transactions_MTD", TxHeaders);
        });

        SigmaCccuPipeline pipeline = BuildPipeline();
        CanonicalPipelineResult result = await pipeline.ProcessFileAsync(path);

        result.IsSuccess.Should().BeTrue();
        result.Members.Should().BeEmpty();
        result.Accounts.Should().BeEmpty();
        result.Loans.Should().BeEmpty();
        result.Transactions.Should().BeEmpty();
        result.Errors.Should().BeEmpty();
        result.Registry.CuId.Should().Be("SIGMA_CCCU");
        result.Batch.CuId.Should().Be("SIGMA_CCCU");
    }

    [Fact]
    public async Task Should_ReturnPartialResult_When_MemberRowMissingRequiredField()
    {
        string path = WriteTempXlsx(pkg =>
        {
            // MemberNumber column intentionally absent — forces a mapping error in the inner pipeline
            AddSheet(pkg, "Members_Active",
                headers: ["FirstName", "LastName", "DateOfBirth", "MemberStatus"],
                dataRows: [["Alice", "Smith", "05/15/1980", "Active"]],
                headerRow: 2);
            AddSheet(pkg, "Members_Closed",   MemberHeaders, headerRow: 2);
            AddSheet(pkg, "Deposits",         DepositHeaders);
            AddSheet(pkg, "Loans_Current",    LoanHeaders);
            AddSheet(pkg, "Loans_Delinquent", LoanHeaders);
            AddSheet(pkg, "Transactions_MTD", TxHeaders);
        });

        SigmaCccuPipeline pipeline = BuildPipeline();
        CanonicalPipelineResult result = await pipeline.ProcessFileAsync(path);

        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().HaveCount(1);
        result.Errors[0].RowIndex.Should().Be(0);
        // Even in a partial-result the registry and batch must carry the Sigma identity
        result.Registry.CuId.Should().Be("SIGMA_CCCU");
        result.Batch.CuId.Should().Be("SIGMA_CCCU");
    }

    [Fact]
    public async Task Should_ReturnBatchStatusFailed_When_AnyRowErrors()
    {
        string path = WriteTempXlsx(pkg =>
        {
            AddSheet(pkg, "Members_Active",
                headers: ["FirstName", "LastName", "DateOfBirth", "MemberStatus"],
                dataRows: [["Alice", "Smith", "05/15/1980", "Active"]],
                headerRow: 2);
            AddSheet(pkg, "Members_Closed",   MemberHeaders, headerRow: 2);
            AddSheet(pkg, "Deposits",         DepositHeaders);
            AddSheet(pkg, "Loans_Current",    LoanHeaders);
            AddSheet(pkg, "Loans_Delinquent", LoanHeaders);
            AddSheet(pkg, "Transactions_MTD", TxHeaders);
        });

        SigmaCccuPipeline pipeline = BuildPipeline();
        CanonicalPipelineResult result = await pipeline.ProcessFileAsync(path);

        result.Batch.Status.Should().Be("Failed");
        result.Batch.RowsFailed.Should().BeGreaterThan(0);
        result.Batch.CuId.Should().Be("SIGMA_CCCU");
    }

    // ── Full-pipeline smoke test ───────────────────────────────────────────────

    [Fact]
    public async Task Should_RewriteAllEntityCuIds_When_FullWorkbookProvided()
    {
        string path = WriteTempXlsx(pkg =>
        {
            AddSheet(pkg, "Members_Active", MemberHeaders, new[]
            {
                new[] { "M001", "Alice", "Smith", "05/15/1980",
                        "1 Oak Ave", "Madison", "WI", "53703",
                        "608-555-0100", "", "", "alice@example.com",
                        "01/01/2010", "Active", "", "720", "65000", "Acme Corp" }
            }, headerRow: 2);
            AddSheet(pkg, "Members_Closed", MemberHeaders, headerRow: 2);
            AddSheet(pkg, "Deposits", DepositHeaders, new[]
            {
                new[] { "M001", "ACC001", "SHR", "01/01/2010",
                        "Active", "5000.00", "4900.00", "0.005", "" }
            });
            AddSheet(pkg, "Loans_Current", LoanHeaders, new[]
            {
                new[] { "M001", "LN001", "Auto", "Purchase",
                        "06/01/2022", "20000.00", "15000.00", "5.99",
                        "60", "380.00", "", "0",
                        "Vehicle", "18000.00", "", "", "Branch" }
            });
            AddSheet(pkg, "Loans_Delinquent", LoanHeaders);
            AddSheet(pkg, "Transactions_MTD", TxHeaders, new[]
            {
                new[] { "M001", "ACC001", "01/10/2024", "01/10/2024",
                        "200.00", "DD", "", "Payroll", "5200.00", "Teller" }
            });
        });

        SigmaCccuPipeline pipeline = BuildPipeline();
        CanonicalPipelineResult result = await pipeline.ProcessFileAsync(path);

        result.IsSuccess.Should().BeTrue();
        result.Members.Should().OnlyContain(m => m.CuId == "SIGMA_CCCU");
        result.Accounts.Should().OnlyContain(a => a.CuId == "SIGMA_CCCU");
        result.Loans.Should().OnlyContain(l => l.CuId == "SIGMA_CCCU");
        result.Transactions.Should().OnlyContain(t => t.CuId == "SIGMA_CCCU");
        result.Registry.CuId.Should().Be("SIGMA_CCCU");
        result.Registry.CuName.Should().Be("Sigma Community Credit Union");
        result.Registry.SourceBlobPath.Should().Be("SIGMA_CCCU/");
        result.Batch.CuId.Should().Be("SIGMA_CCCU");
    }

    // ── IDisposable ───────────────────────────────────────────────────────────

    public void Dispose()
    {
        foreach (string f in _tempFiles)
        {
            try { File.Delete(f); } catch { /* best-effort cleanup */ }
        }
    }
}
