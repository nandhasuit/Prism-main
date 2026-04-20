using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using OfficeOpenXml;
using Prism.Pipeline.AlphaCccu.Configuration;
using Prism.Pipeline.Core.Contracts;
using Prism.Pipeline.Core.Models;
using Prism.Pipeline.Core.Models.Canonical;

namespace Prism.Pipeline.AlphaCccu.Tests;

/// <summary>
/// Integration-style tests for <see cref="AlphaCccuPipeline"/>.
/// The pipeline uses EPPlus which reads directly from a <see cref="FileInfo"/>, so tests
/// that exercise the full pipeline write a minimal XLSX workbook to a temp file via
/// EPPlus itself and clean up afterwards. Tests that only need the CreditUnionId or
/// error-path behaviour construct the pipeline without any file I/O.
/// </summary>
public sealed class AlphaCccuPipelineTests : IDisposable
{
    private readonly List<string> _tempFiles = new();

    // ── Factory helpers ───────────────────────────────────────────────────────

    private static AlphaCccuPipeline BuildPipeline()
    {
        IOptions<AlphaCccuOptions> options = Options.Create(new AlphaCccuOptions());
        NullLogger<AlphaCccuPipeline> logger = NullLogger<AlphaCccuPipeline>.Instance;
        return new AlphaCccuPipeline(options, logger);
    }

    /// <summary>
    /// Writes an in-memory XLSX to a temp file path and registers it for cleanup.
    /// Returns the file path.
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
    /// </summary>
    private static void AddSheet(
        ExcelPackage pkg,
        string name,
        string[] headers,
        IEnumerable<string[]>? dataRows = null,
        int headerRow = 1)
    {
        ExcelWorksheet ws = pkg.Workbook.Worksheets.Add(name);

        // Fill optional filler rows above the header (for two-row-header sheets)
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

    // ── Shared column definitions ─────────────────────────────────────────────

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

    // ── Tests ─────────────────────────────────────────────────────────────────

    [Fact]
    public void Should_ReturnCorrectCreditUnionId()
    {
        AlphaCccuPipeline pipeline = BuildPipeline();
        pipeline.CreditUnionId.Should().Be("ALPHA_CCCU");
    }

    [Fact]
    public void Should_ReturnCorrectCreditUnionId_MatchingStaticId()
    {
        AlphaCccuPipeline pipeline = BuildPipeline();
        pipeline.CreditUnionId.Should().Be(AlphaCccuPipeline.Id);
    }

    [Fact]
    public async Task Should_MapAllMembers_When_ValidXlsxProvided()
    {
        string path = WriteTempXlsx(pkg =>
        {
            AddSheet(pkg, "Members_Active", MemberHeaders, new[]
            {
                new[] { "M001", "Alice", "Smith", "05/15/1980",
                        "1 Oak Ave", "Madison", "WI", "53703",
                        "608-555-0100", "", "", "alice@example.com",
                        "01/01/2010", "Active", "",
                        "720", "65000", "Acme Corp" }
            }, headerRow: 2);
            AddSheet(pkg, "Members_Closed", MemberHeaders, new[]
            {
                new[] { "M002", "Bob", "Jones", "03/12/1975",
                        "", "", "", "",
                        "", "", "", "",
                        "06/01/2015", "Closed", "",
                        "", "", "" }
            }, headerRow: 2);
            AddSheet(pkg, "Deposits", DepositHeaders);
            AddSheet(pkg, "Loans_Current", LoanHeaders);
            AddSheet(pkg, "Loans_Delinquent", LoanHeaders);
            AddSheet(pkg, "Transactions_MTD", TxHeaders);
        });

        AlphaCccuPipeline pipeline = BuildPipeline();
        CanonicalPipelineResult result = await pipeline.ProcessFileAsync(path);

        result.IsSuccess.Should().BeTrue();
        result.Members.Should().HaveCount(2);
        result.Members[0].MemberId.Should().Be("M001");
        result.Members[0].FirstName.Should().Be("Alice");
        result.Members[0].LastName.Should().Be("Smith");
        result.Members[1].MemberId.Should().Be("M002");
    }

    [Fact]
    public async Task Should_MapAccountsAndLoans_When_ValidXlsxProvided()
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
            AddSheet(pkg, "Loans_Current", LoanHeaders, new[]
            {
                new[] { "M001", "LN001", "Auto", "Purchase",
                        "06/01/2022", "20000.00", "15000.00", "5.99",
                        "60", "380.00", "", "0",
                        "Vehicle", "18000.00", "", "", "Branch" }
            });
            AddSheet(pkg, "Loans_Delinquent", LoanHeaders);
            AddSheet(pkg, "Transactions_MTD", TxHeaders);
        });

        AlphaCccuPipeline pipeline = BuildPipeline();
        CanonicalPipelineResult result = await pipeline.ProcessFileAsync(path);

        result.Accounts.Should().HaveCount(1);
        result.Accounts[0].AccountId.Should().Be("ACC001");
        result.Accounts[0].MemberId.Should().Be("M001");
        result.Loans.Should().HaveCount(1);
        result.Loans[0].LoanId.Should().Be("LN001");
        result.Loans[0].LoanType.Should().Be("Auto");
    }

    [Fact]
    public async Task Should_MapTransactions_When_ValidXlsxProvided()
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
            AddSheet(pkg, "Loans_Current", LoanHeaders);
            AddSheet(pkg, "Loans_Delinquent", LoanHeaders);
            AddSheet(pkg, "Transactions_MTD", TxHeaders, new[]
            {
                new[] { "M001", "ACC001", "01/10/2024", "01/10/2024",
                        "200.00", "DD", "", "Payroll", "5200.00", "Teller" }
            });
        });

        AlphaCccuPipeline pipeline = BuildPipeline();
        CanonicalPipelineResult result = await pipeline.ProcessFileAsync(path);

        result.Transactions.Should().HaveCount(1);
        result.Transactions[0].TransactionType.Should().Be("DirectDeposit");
        result.Transactions[0].Amount.Should().Be(200.00m);
    }

    [Fact]
    public async Task Should_BuildBatchAndRegistry_When_ValidXlsxProvided()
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
            AddSheet(pkg, "Deposits", DepositHeaders);
            AddSheet(pkg, "Loans_Current", LoanHeaders);
            AddSheet(pkg, "Loans_Delinquent", LoanHeaders);
            AddSheet(pkg, "Transactions_MTD", TxHeaders);
        });

        AlphaCccuPipeline pipeline = BuildPipeline();
        CanonicalPipelineResult result = await pipeline.ProcessFileAsync(path);

        result.Batch.CuId.Should().Be(AlphaCccuPipeline.Id);
        result.Batch.RowsRead.Should().BeGreaterThanOrEqualTo(1);
        result.Registry.CuId.Should().Be(AlphaCccuPipeline.Id);
        result.Registry.CuName.Should().Be("Alpha CCCU");
        result.Registry.CoreBankingSystem.Should().Be("DNA (Fiserv)");
    }

    [Fact]
    public async Task Should_ReturnSuccessWithZeroCounts_When_AllSheetsEmpty()
    {
        string path = WriteTempXlsx(pkg =>
        {
            AddSheet(pkg, "Members_Active", MemberHeaders, headerRow: 2);
            AddSheet(pkg, "Members_Closed", MemberHeaders, headerRow: 2);
            AddSheet(pkg, "Deposits", DepositHeaders);
            AddSheet(pkg, "Loans_Current", LoanHeaders);
            AddSheet(pkg, "Loans_Delinquent", LoanHeaders);
            AddSheet(pkg, "Transactions_MTD", TxHeaders);
        });

        AlphaCccuPipeline pipeline = BuildPipeline();
        CanonicalPipelineResult result = await pipeline.ProcessFileAsync(path);

        result.IsSuccess.Should().BeTrue();
        result.Members.Should().BeEmpty();
        result.Accounts.Should().BeEmpty();
        result.Loans.Should().BeEmpty();
        result.Transactions.Should().BeEmpty();
        result.Errors.Should().BeEmpty();
    }

    [Fact]
    public async Task Should_ReturnPartialResult_When_MemberRowMissingRequiredField()
    {
        string path = WriteTempXlsx(pkg =>
        {
            // MemberNumber column intentionally absent to force a mapping error
            AddSheet(pkg, "Members_Active",
                headers: ["FirstName", "LastName", "DateOfBirth", "MemberStatus"],
                dataRows: [["Alice", "Smith", "05/15/1980", "Active"]],
                headerRow: 2);
            AddSheet(pkg, "Members_Closed", MemberHeaders, headerRow: 2);
            AddSheet(pkg, "Deposits", DepositHeaders);
            AddSheet(pkg, "Loans_Current", LoanHeaders);
            AddSheet(pkg, "Loans_Delinquent", LoanHeaders);
            AddSheet(pkg, "Transactions_MTD", TxHeaders);
        });

        AlphaCccuPipeline pipeline = BuildPipeline();
        CanonicalPipelineResult result = await pipeline.ProcessFileAsync(path);

        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().HaveCount(1);
        result.Errors[0].RowIndex.Should().Be(0);
        result.Members.Should().BeEmpty();
    }

    [Fact]
    public async Task Should_SeparateDelinquentLoans_When_LoansDelinquentSheetHasData()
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
            AddSheet(pkg, "Deposits", DepositHeaders);
            AddSheet(pkg, "Loans_Current", LoanHeaders, new[]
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

        AlphaCccuPipeline pipeline = BuildPipeline();
        CanonicalPipelineResult result = await pipeline.ProcessFileAsync(path);

        result.Loans.Should().HaveCount(2);
        CuLoan? currentLoan    = result.Loans.FirstOrDefault(l => l.LoanId == "LN001");
        CuLoan? delinquentLoan = result.Loans.FirstOrDefault(l => l.LoanId == "LN002");
        currentLoan.Should().NotBeNull();
        delinquentLoan.Should().NotBeNull();
        currentLoan!.DelinquencyStatus!.Should().Be("Current");
        delinquentLoan!.DelinquencyStatus!.Should().Be("Delinquent60");
    }

    [Fact]
    public async Task Should_ReturnBatchStatusFailed_When_AnyRowErrors()
    {
        string path = WriteTempXlsx(pkg =>
        {
            // Row missing required MemberNumber — will cause error
            AddSheet(pkg, "Members_Active",
                headers: ["FirstName", "LastName", "DateOfBirth", "MemberStatus"],
                dataRows: [["Alice", "Smith", "05/15/1980", "Active"]],
                headerRow: 2);
            AddSheet(pkg, "Members_Closed", MemberHeaders, headerRow: 2);
            AddSheet(pkg, "Deposits", DepositHeaders);
            AddSheet(pkg, "Loans_Current", LoanHeaders);
            AddSheet(pkg, "Loans_Delinquent", LoanHeaders);
            AddSheet(pkg, "Transactions_MTD", TxHeaders);
        });

        AlphaCccuPipeline pipeline = BuildPipeline();
        CanonicalPipelineResult result = await pipeline.ProcessFileAsync(path);

        result.Batch.Status.Should().Be("Failed");
        result.Batch.RowsFailed.Should().BeGreaterThan(0);
    }

    // ── IDisposable ───────────────────────────────────────────────────────────

    public void Dispose()
    {
        foreach (string f in _tempFiles)
        {
            try { File.Delete(f); } catch { /* best-effort */ }
        }
    }
}
