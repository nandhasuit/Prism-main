using Prism.Pipeline.AlphaCccu.Mappers;
using Prism.Pipeline.Core.Models.Canonical;

namespace Prism.Pipeline.AlphaCccu.Tests.Mappers;

public sealed class AlphaCccuLoanMapperTests
{
    private const string CuId     = "ALPHA_CCCU";
    private const string MemberId = "M1001";
    private const string BatchId  = "batch-001";
    private const string FileName = "dna_export.xlsx";

    // ── Builder helper ────────────────────────────────────────────────────────

    private static IReadOnlyDictionary<string, string> BuildRow(
        string loanNumber         = "LN001",
        string loanType           = "Auto",
        string loanPurpose        = "Purchase",
        string originationDate    = "06/01/2022",
        string originalAmount     = "25000.00",
        string currentBalance     = "20000.00",
        string interestRate       = "6.25",
        string termMonths         = "60",
        string paymentAmount      = "450.00",
        string nextPaymentDueDate = "",
        string daysPastDue        = "0",
        string collateralType     = "Vehicle",
        string collateralValue    = "18000.00",
        string creditScoreAtOrig  = "720",
        string debtToIncomeRatio  = "0.35",
        string originationChannel = "Branch") =>
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["LoanNumber"]              = loanNumber,
            ["LoanType"]                = loanType,
            ["LoanPurpose"]             = loanPurpose,
            ["OriginationDate"]         = originationDate,
            ["OriginalAmount"]          = originalAmount,
            ["CurrentBalance"]          = currentBalance,
            ["InterestRate"]            = interestRate,
            ["TermMonths"]              = termMonths,
            ["PaymentAmount"]           = paymentAmount,
            ["NextPaymentDueDate"]      = nextPaymentDueDate,
            ["DaysPastDue"]             = daysPastDue,
            ["CollateralType"]          = collateralType,
            ["CollateralValue"]         = collateralValue,
            ["CreditScoreAtOrigination"] = creditScoreAtOrig,
            ["DebtToIncomeRatio"]       = debtToIncomeRatio,
            ["OriginationChannel"]      = originationChannel
        };

    // ── LoanType mapping ──────────────────────────────────────────────────────

    [Theory]
    [InlineData("Auto",        "Auto")]
    [InlineData("Mortgage",    "Mortgage")]
    [InlineData("HomeEquity",  "HELOC")]
    [InlineData("StudentLoan", "StudentLoan")]
    [InlineData("Personal",    "PersonalUnsecured")]
    [InlineData("CreditCard",  "CreditCard")]
    [InlineData("Unknown",     "Other")]         // unmapped → Other
    public void Should_MapLoanType_Correctly(string loanType, string expected)
    {
        IReadOnlyDictionary<string, string> row = BuildRow(loanType: loanType);
        CuLoan result = AlphaCccuLoanMapper.Map(row, CuId, MemberId, BatchId, FileName, isDelinquent: false);
        result.LoanType.Should().Be(expected);
    }

    // ── LoanPurpose mapping ───────────────────────────────────────────────────

    [Theory]
    [InlineData("Purchase",          "Purchase")]
    [InlineData("Refinance",         "Refinance")]
    [InlineData("CashOut",           "CashOut")]
    [InlineData("HomeImprovement",   "HomeImprovement")]
    [InlineData("DebtConsolidation", "DebtConsolidation")]
    [InlineData("Recreational",      null)]    // unmapped → null
    [InlineData("",                  null)]    // empty → null
    public void Should_MapLoanPurpose_Correctly(string purpose, string? expected)
    {
        IReadOnlyDictionary<string, string> row = BuildRow(loanPurpose: purpose);
        CuLoan result = AlphaCccuLoanMapper.Map(row, CuId, MemberId, BatchId, FileName, isDelinquent: false);
        result.LoanPurpose.Should().Be(expected);
    }

    // ── Interest rate: source stores as percent (6.25), must divide by 100 ───

    [Fact]
    public void Should_DivideInterestRateBy100_When_SourceStoresAsPercent()
    {
        IReadOnlyDictionary<string, string> row = BuildRow(interestRate: "6.25");
        CuLoan result = AlphaCccuLoanMapper.Map(row, CuId, MemberId, BatchId, FileName, isDelinquent: false);
        result.InterestRate.Should().Be(0.0625m);
    }

    [Fact]
    public void Should_ConvertZeroRate_When_RateIsZero()
    {
        IReadOnlyDictionary<string, string> row = BuildRow(interestRate: "0.00");
        CuLoan result = AlphaCccuLoanMapper.Map(row, CuId, MemberId, BatchId, FileName, isDelinquent: false);
        result.InterestRate.Should().Be(0m);
    }

    // ── TermMonths: "0" → null (revolving products) ───────────────────────────

    [Fact]
    public void Should_SetTermMonthsNull_When_TermIsZero()
    {
        IReadOnlyDictionary<string, string> row = BuildRow(termMonths: "0");
        CuLoan result = AlphaCccuLoanMapper.Map(row, CuId, MemberId, BatchId, FileName, isDelinquent: false);
        result.TermMonths.Should().BeNull();
    }

    [Fact]
    public void Should_SetTermMonthsNull_When_TermIsEmpty()
    {
        IReadOnlyDictionary<string, string> row = BuildRow(termMonths: "");
        CuLoan result = AlphaCccuLoanMapper.Map(row, CuId, MemberId, BatchId, FileName, isDelinquent: false);
        result.TermMonths.Should().BeNull();
    }

    [Fact]
    public void Should_MapTermMonths_When_NonZeroValue()
    {
        IReadOnlyDictionary<string, string> row = BuildRow(termMonths: "60");
        CuLoan result = AlphaCccuLoanMapper.Map(row, CuId, MemberId, BatchId, FileName, isDelinquent: false);
        result.TermMonths.Should().Be(60);
    }

    // ── DaysPastDue and DelinquencyStatus ─────────────────────────────────────

    [Theory]
    [InlineData("0",   false, "Current",          0)]
    [InlineData("30",  false, "Current",           30)]    // non-delinquent sheet: status always Current
    [InlineData("60",  true,  "Delinquent60",      60)]
    [InlineData("90+", true,  "Delinquent90Plus",  90)]
    [InlineData("",    true,  "Current",           null)]  // delinquent but no DPD value
    public void Should_MapDelinquencyStatusAndDpd_Correctly(
        string dpd,
        bool isDelinquent,
        string expectedStatus,
        int? expectedDpd)
    {
        IReadOnlyDictionary<string, string> row = BuildRow(daysPastDue: dpd);
        CuLoan result = AlphaCccuLoanMapper.Map(row, CuId, MemberId, BatchId, FileName, isDelinquent);
        result.DelinquencyStatus.Should().Be(expectedStatus);
        result.DaysPastDue.Should().Be(expectedDpd);
    }

    [Fact]
    public void Should_SetDelinquencyStatusCurrent_When_IsDelinquentFalse()
    {
        IReadOnlyDictionary<string, string> row = BuildRow(daysPastDue: "90+");
        // Even with "90+" in the field, if isDelinquent=false the sheet is Loans_Current
        CuLoan result = AlphaCccuLoanMapper.Map(row, CuId, MemberId, BatchId, FileName, isDelinquent: false);
        result.DelinquencyStatus.Should().Be(DelinquencyStatus.Current);
    }

    // ── CollateralType mapping ────────────────────────────────────────────────

    [Theory]
    [InlineData("Vehicle",    "Auto")]
    [InlineData("RealEstate", "RealEstate")]
    [InlineData("Unsecured",  "Unsecured")]
    [InlineData("Other",      null)]          // unmapped
    [InlineData("",           null)]          // empty
    public void Should_MapCollateralType_Correctly(string collateral, string? expected)
    {
        IReadOnlyDictionary<string, string> row = BuildRow(collateralType: collateral);
        CuLoan result = AlphaCccuLoanMapper.Map(row, CuId, MemberId, BatchId, FileName, isDelinquent: false);
        result.CollateralType.Should().Be(expected);
    }

    // ── LoanChannel mapping ───────────────────────────────────────────────────

    [Theory]
    [InlineData("Branch", "Branch")]
    [InlineData("Online", "Online")]
    [InlineData("Broker", "Broker")]
    [InlineData("Phone",  "Other")]
    [InlineData("",       null)]
    [InlineData("ATM",    null)]           // unmapped → null
    public void Should_MapLoanChannel_Correctly(string channel, string? expected)
    {
        IReadOnlyDictionary<string, string> row = BuildRow(originationChannel: channel);
        CuLoan result = AlphaCccuLoanMapper.Map(row, CuId, MemberId, BatchId, FileName, isDelinquent: false);
        result.LoanChannel.Should().Be(expected);
    }

    // ── Scalar field coverage ─────────────────────────────────────────────────

    [Fact]
    public void Should_MapAllScalarFields_Correctly()
    {
        IReadOnlyDictionary<string, string> row = BuildRow(
            loanNumber: "LN001",
            originalAmount: "25000.00",
            currentBalance: "20000.00",
            termMonths: "60",
            paymentAmount: "450.00",
            creditScoreAtOrig: "740",
            debtToIncomeRatio: "0.38");

        CuLoan result = AlphaCccuLoanMapper.Map(row, CuId, MemberId, BatchId, FileName, isDelinquent: false);

        result.CuId.Should().Be(CuId);
        result.LoanId.Should().Be("LN001");
        result.MemberId.Should().Be(MemberId);
        result.LoanAmount.Should().Be(25_000m);
        result.CurrentBalance.Should().Be(20_000m);
        result.TermMonths.Should().Be(60);
        result.MonthlyPaymentAmount.Should().Be(450m);
        result.OriginationDate.Should().Be(new DateOnly(2022, 6, 1));
        result.CreditScoreAtOrigination.Should().Be(740);
        result.DebtToIncomeRatio.Should().Be(0.38m);
        result.IngestionBatchId.Should().Be(BatchId);
        result.SourceFileName.Should().Be(FileName);
    }

    [Fact]
    public void Should_ThrowFormatException_When_OriginationDateInvalid()
    {
        IReadOnlyDictionary<string, string> row = BuildRow(originationDate: "not-a-date");
        Action act = () => AlphaCccuLoanMapper.Map(row, CuId, MemberId, BatchId, FileName, isDelinquent: false);
        act.Should().Throw<FormatException>()
            .WithMessage("*Cannot parse date*");
    }

    [Fact]
    public void Should_SetMonthlyPaymentNull_When_PaymentAmountIsZero()
    {
        // A payment of 0 is treated as "revolving / no fixed payment"
        IReadOnlyDictionary<string, string> row = BuildRow(paymentAmount: "0");
        CuLoan result = AlphaCccuLoanMapper.Map(row, CuId, MemberId, BatchId, FileName, isDelinquent: false);
        result.MonthlyPaymentAmount.Should().BeNull();
    }

    [Fact]
    public void Should_ParseNextPaymentDueDate_When_Present()
    {
        IReadOnlyDictionary<string, string> row = BuildRow(nextPaymentDueDate: "07/01/2024");
        CuLoan result = AlphaCccuLoanMapper.Map(row, CuId, MemberId, BatchId, FileName, isDelinquent: false);
        result.PaymentDueDate.Should().Be(new DateOnly(2024, 7, 1));
    }

    [Fact]
    public void Should_SetPaymentDueDateNull_When_NextPaymentDueDateEmpty()
    {
        IReadOnlyDictionary<string, string> row = BuildRow(nextPaymentDueDate: "");
        CuLoan result = AlphaCccuLoanMapper.Map(row, CuId, MemberId, BatchId, FileName, isDelinquent: false);
        result.PaymentDueDate.Should().BeNull();
    }
}
