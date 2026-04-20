using Prism.Pipeline.Core.Models.Canonical;
using Prism.Pipeline.OmegaFcu.Mappers;
using Prism.Pipeline.OmegaFcu.Models;

namespace Prism.Pipeline.OmegaFcu.Tests.Mappers;

public sealed class OmegaFcuLoanMapperTests
{
    private const string CuId     = "OMEGA_FCU";
    private const string MemberId = "10001";
    private const string BatchId  = "batch-001";
    private const string FileName = "export.json";

    // ── Builder helpers ───────────────────────────────────────────────────────

    private static OmegaLoan BuildLoan(
        int     id                        = 1,
        int     type                      = 1,
        string  originalDate              = "2022-03-15",
        decimal originalAmount            = 25_000m,
        decimal balance                   = 20_000m,
        decimal interestRate              = 6.25m,
        int     term                      = 60,
        string  dueDate                   = "2024-04-01",
        decimal paymentDue                = 450m,
        int     daysDelinquent            = 0,
        string  purpose                   = "Purchase",
        string  loanChannel               = "Branch",
        OmegaCollateral? collateral       = null,
        int? creditScoreAtOrigination     = null,
        decimal debtToIncomeRatio         = 0.35m) => new()
    {
        Id                       = id,
        Type                     = type,
        Description              = "Test Loan",
        OriginalDate             = originalDate,
        OriginalAmount           = originalAmount,
        Balance                  = balance,
        InterestRate             = interestRate,
        Term                     = term,
        DueDate                  = dueDate,
        PaymentDue               = paymentDue,
        DaysDelinquent           = daysDelinquent,
        Purpose                  = purpose,
        LoanChannel              = loanChannel,
        DecisionOutcome          = "Approved",
        CreditScoreAtOrigination = creditScoreAtOrigination,
        DebtToIncomeRatio        = debtToIncomeRatio,
        Collateral               = collateral
    };

    // ── LoanId synthetic key ──────────────────────────────────────────────────

    [Fact]
    public void Should_BuildLoanId_WithCorrectSyntheticKeyFormat()
    {
        OmegaLoan loan   = BuildLoan(id: 5);
        CuLoan    result = OmegaFcuLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);

        result.LoanId.Should().Be("OMEGA_FCU-10001-L5");
    }

    // ── Loan type mapping ─────────────────────────────────────────────────────

    [Theory]
    [InlineData(1, "Auto")]
    [InlineData(2, "Mortgage")]
    [InlineData(3, "PersonalUnsecured")]
    [InlineData(4, "CreditCard")]
    [InlineData(5, "StudentLoan")]
    [InlineData(6, "HELOC")]
    [InlineData(99, "Other")]   // unknown type → Other
    public void Should_MapLoanType_When_TypeCodeProvided(int typeCode, string expected)
    {
        OmegaLoan loan   = BuildLoan(type: typeCode);
        CuLoan    result = OmegaFcuLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);

        result.LoanType.Should().Be(expected);
    }

    // ── Loan purpose mapping ──────────────────────────────────────────────────

    [Theory]
    [InlineData("Purchase",          "Purchase")]
    [InlineData("Refinance",         "Refinance")]
    [InlineData("CashOut",           "CashOut")]
    [InlineData("HomeImprovement",   "HomeImprovement")]
    [InlineData("DebtConsolidation", "DebtConsolidation")]
    [InlineData("UnknownPurpose",    null)]   // unknown → null
    [InlineData("",                  null)]   // empty → null
    public void Should_MapLoanPurpose_When_PurposeCodeProvided(string purpose, string? expected)
    {
        OmegaLoan loan   = BuildLoan(purpose: purpose);
        CuLoan    result = OmegaFcuLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);

        result.LoanPurpose.Should().Be(expected);
    }

    // ── Interest rate — divide by 100 (CRITICAL) ──────────────────────────────

    [Fact]
    public void Should_DivideInterestRateBy100_When_SourceStoresAsPercentage()
    {
        OmegaLoan loan   = BuildLoan(interestRate: 6.25m);
        CuLoan    result = OmegaFcuLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);

        result.InterestRate.Should().Be(0.0625m);
    }

    [Fact]
    public void Should_DivideHighInterestRateBy100_When_CreditCardProvided()
    {
        OmegaLoan loan   = BuildLoan(type: 4, interestRate: 20.47m);
        CuLoan    result = OmegaFcuLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);

        result.InterestRate.Should().Be(0.2047m);
    }

    // ── Term / revolving ──────────────────────────────────────────────────────

    [Fact]
    public void Should_SetTermMonthsNull_When_TermIsZero()
    {
        OmegaLoan loan   = BuildLoan(type: 4, term: 0);   // revolving credit card
        CuLoan    result = OmegaFcuLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);

        result.TermMonths.Should().BeNull();
    }

    [Fact]
    public void Should_SetTermMonths_When_TermNonZero()
    {
        OmegaLoan loan   = BuildLoan(term: 60);
        CuLoan    result = OmegaFcuLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);

        result.TermMonths.Should().Be(60);
    }

    // ── Delinquency status mapping ────────────────────────────────────────────

    [Theory]
    [InlineData(0,   "Current",          0)]
    [InlineData(30,  "Delinquent30",     30)]
    [InlineData(60,  "Delinquent60",     60)]
    [InlineData(90,  "Delinquent90Plus", 90)]
    [InlineData(120, "Delinquent90Plus", 120)]
    [InlineData(1,   "Current",          1)]    // 1 DPD → rounds to Current
    public void Should_MapDelinquencyStatus_When_DaysDelinquentProvided(
        int daysDelinquent, string expectedStatus, int expectedDays)
    {
        OmegaLoan loan   = BuildLoan(daysDelinquent: daysDelinquent);
        CuLoan    result = OmegaFcuLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);

        result.DelinquencyStatus.Should().Be(expectedStatus);
        result.DaysPastDue.Should().Be(expectedDays);
    }

    // ── Collateral type mapping ───────────────────────────────────────────────

    [Theory]
    [InlineData("RealEstate", "RealEstate")]
    [InlineData("Vehicle",    "Other")]       // Vehicle maps to Other per mapper logic
    public void Should_MapCollateralType_When_CollateralProvided(string collateralType, string expected)
    {
        OmegaCollateral collateral = new OmegaCollateral
        {
            CollateralType  = collateralType,
            CollateralValue = 25_000m
        };
        OmegaLoan loan   = BuildLoan(collateral: collateral);
        CuLoan    result = OmegaFcuLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);

        result.CollateralType.Should().Be(expected);
    }

    [Fact]
    public void Should_SetCollateralTypeNull_When_NoCollateralProvided()
    {
        OmegaLoan loan   = BuildLoan(collateral: null);
        CuLoan    result = OmegaFcuLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);

        result.CollateralType.Should().BeNull();
    }

    [Fact]
    public void Should_SetCollateralTypeNull_When_CollateralTypeIsUnknown()
    {
        OmegaCollateral collateral = new OmegaCollateral
        {
            CollateralType  = "UnknownType",
            CollateralValue = 10_000m
        };
        OmegaLoan loan   = BuildLoan(collateral: collateral);
        CuLoan    result = OmegaFcuLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);

        result.CollateralType.Should().BeNull();
    }

    [Fact]
    public void Should_MapCollateralValue_When_CollateralPresent()
    {
        OmegaCollateral collateral = new OmegaCollateral
        {
            CollateralType  = "RealEstate",
            CollateralValue = 350_000m
        };
        OmegaLoan loan   = BuildLoan(collateral: collateral);
        CuLoan    result = OmegaFcuLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);

        result.CollateralValue.Should().Be(350_000m);
    }

    // ── Scalar fields ─────────────────────────────────────────────────────────

    [Fact]
    public void Should_MapAllScalarFields_When_FullLoanProvided()
    {
        OmegaLoan loan   = BuildLoan(
            originalAmount: 25_000m,
            balance:        20_000m,
            term:           60,
            paymentDue:     450m,
            originalDate:   "2022-03-15");
        CuLoan result = OmegaFcuLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);

        result.CuId.Should().Be(CuId);
        result.MemberId.Should().Be(MemberId);
        result.LoanAmount.Should().Be(25_000m);
        result.CurrentBalance.Should().Be(20_000m);
        result.TermMonths.Should().Be(60);
        result.MonthlyPaymentAmount.Should().Be(450m);
        result.OriginationDate.Should().Be(new DateOnly(2022, 3, 15));
        result.IngestionBatchId.Should().Be(BatchId);
        result.SourceFileName.Should().Be(FileName);
    }

    // ── Origination date parsing ──────────────────────────────────────────────

    [Fact]
    public void Should_ThrowException_When_OriginationDateInvalid()
    {
        OmegaLoan loan = BuildLoan(originalDate: "not-a-date");

        Action act = () => OmegaFcuLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);

        act.Should().Throw<Exception>();
    }

    // ── Negative balance ──────────────────────────────────────────────────────

    [Fact]
    public void Should_NotThrow_When_BalanceIsNegative()
    {
        OmegaLoan loan   = BuildLoan(balance: -50m);
        CuLoan    result = OmegaFcuLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);

        result.CurrentBalance.Should().Be(-50m);
    }

    // ── Loan channel ─────────────────────────────────────────────────────────

    [Fact]
    public void Should_PassThroughLoanChannel_When_Provided()
    {
        OmegaLoan loan   = BuildLoan(loanChannel: "Online");
        CuLoan    result = OmegaFcuLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);

        result.LoanChannel.Should().Be("Online");
    }

    [Fact]
    public void Should_SetLoanChannelEmpty_When_LoanChannelIsEmptyString()
    {
        OmegaLoan loan   = BuildLoan(loanChannel: "");
        CuLoan    result = OmegaFcuLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);

        // Empty string is passed through as-is from the source model
        result.LoanChannel.Should().Be("");
    }

    // ── Credit score and DTI ──────────────────────────────────────────────────

    [Fact]
    public void Should_MapCreditScoreAtOrigination_When_Provided()
    {
        OmegaLoan loan   = BuildLoan(creditScoreAtOrigination: 720);
        CuLoan    result = OmegaFcuLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);

        result.CreditScoreAtOrigination.Should().Be(720);
    }

    [Fact]
    public void Should_MapDebtToIncomeRatio_When_Provided()
    {
        OmegaLoan loan   = BuildLoan(debtToIncomeRatio: 0.38m);
        CuLoan    result = OmegaFcuLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);

        result.DebtToIncomeRatio.Should().Be(0.38m);
    }
}
