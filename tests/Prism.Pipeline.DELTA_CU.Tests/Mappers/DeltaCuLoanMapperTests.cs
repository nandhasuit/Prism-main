using Prism.Pipeline.Core.Models.Canonical;
using Prism.Pipeline.DELTA_CU.Mappers;
using Prism.Pipeline.DELTA_CU.Models;

namespace Prism.Pipeline.DELTA_CU.Tests.Mappers;

public sealed class DeltaCuLoanMapperTests
{
    private const string CuId     = "DELTA_CU";
    private const string MemberId = "10001";
    private const string BatchId  = "batch-001";
    private const string FileName = "symxchange_export.json";

    // ── Builder helper ────────────────────────────────────────────────────────

    private static SymxchangeLoan BuildLoan(
        int     id                  = 1,
        int     type                = 1,
        string? originalDate        = "2023-06-01",
        decimal originalAmount      = 18000m,
        decimal balance             = 14000m,
        decimal interestRate        = 7.99m,
        int     term                = 60,
        string? dueDate             = "2026-03-01",
        decimal paymentDue          = 365m,
        int     daysDelinquent      = 0,
        string? purpose             = "Purchase",
        string? loanChannel         = "Branch",
        string? chargeOffDate       = null,
        SymxchangeCollateral? collateral = null) => new()
    {
        Id                      = id,
        Type                    = type,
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
        ChargeOffDate            = chargeOffDate,
        Collateral               = collateral
    };

    // ── InterestRate ─────────────────────────────────────────────────────────

    [Fact]
    public void Should_DivideInterestRateBy100_When_RateIsPercentage()
    {
        // Source stores 20.47 (percent); canonical must be 0.2047 (fraction)
        SymxchangeLoan loan = BuildLoan(interestRate: 20.47m);
        CuLoan result = DeltaCuLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);

        result.InterestRate.Should().Be(0.2047m);
    }

    [Fact]
    public void Should_DivideInterestRateBy100_When_StandardRate()
    {
        SymxchangeLoan loan = BuildLoan(interestRate: 7.99m);
        CuLoan result = DeltaCuLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);

        result.InterestRate.Should().Be(0.0799m);
    }

    // ── LoanType mapping ──────────────────────────────────────────────────────

    [Theory]
    [InlineData(1, "Auto")]
    [InlineData(2, "Mortgage")]
    [InlineData(3, "PersonalUnsecured")]
    [InlineData(4, "CreditCard")]
    [InlineData(5, "StudentLoan")]
    [InlineData(6, "HELOC")]
    [InlineData(9, "PersonalUnsecured")]   // unknown → default PersonalUnsecured
    public void Should_MapLoanTypeFromTypeCode_When_ValidCode(int typeCode, string expected)
    {
        SymxchangeLoan loan = BuildLoan(type: typeCode);
        CuLoan result = DeltaCuLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);

        result.LoanType.Should().Be(expected);
    }

    // ── TermMonths ────────────────────────────────────────────────────────────

    [Fact]
    public void Should_MapNullTermMonths_When_RevolvingCreditCard()
    {
        // Term == 0 on a CreditCard loan must map to null TermMonths
        SymxchangeLoan loan = BuildLoan(type: 4, term: 0);
        CuLoan result = DeltaCuLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);

        result.TermMonths.Should().BeNull();
    }

    [Fact]
    public void Should_MapTermMonths_When_NonRevolvingLoan()
    {
        SymxchangeLoan loan = BuildLoan(type: 1, term: 60);
        CuLoan result = DeltaCuLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);

        result.TermMonths.Should().Be(60);
    }

    // ── PaymentDueDate ────────────────────────────────────────────────────────

    [Fact]
    public void Should_MapNullDueDate_When_ChargedOffLoan()
    {
        SymxchangeLoan loan = BuildLoan(dueDate: null, chargeOffDate: "2025-01-15", balance: 5000m);
        CuLoan result = DeltaCuLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);

        result.PaymentDueDate.Should().BeNull();
    }

    [Fact]
    public void Should_MapDueDate_When_ActiveLoan()
    {
        SymxchangeLoan loan = BuildLoan(dueDate: "2026-03-01");
        CuLoan result = DeltaCuLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);

        result.PaymentDueDate.Should().Be(new DateOnly(2026, 3, 1));
    }

    // ── DelinquencyStatus ─────────────────────────────────────────────────────

    [Theory]
    [InlineData(0,   1000, "Current")]
    [InlineData(15,  1000, "Current")]
    [InlineData(30,  1000, "Delinquent30")]
    [InlineData(59,  1000, "Delinquent30")]
    [InlineData(60,  1000, "Delinquent60")]
    [InlineData(89,  1000, "Delinquent60")]
    [InlineData(90,  1000, "Delinquent90Plus")]
    [InlineData(120, 1000, "Delinquent90Plus")]
    public void Should_DeriveDelinquencyStatus_When_DaysDelinquentProvided(
        int daysDelinquent, int balanceInt, string expected)
    {
        decimal balance = (decimal)balanceInt;
        SymxchangeLoan loan = BuildLoan(daysDelinquent: daysDelinquent, balance: balance, chargeOffDate: null);
        CuLoan result = DeltaCuLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);

        result.DelinquencyStatus.Should().Be(expected);
    }

    [Fact]
    public void Should_DeriveChargedOffStatus_When_ChargeOffDatePresent()
    {
        SymxchangeLoan loan = BuildLoan(chargeOffDate: "2025-01-15", balance: 3000m);
        CuLoan result = DeltaCuLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);

        result.DelinquencyStatus.Should().Be("ChargedOff");
        result.ChargeOffDate.Should().Be(new DateOnly(2025, 1, 15));
    }

    [Fact]
    public void Should_DerivePaidStatus_When_BalanceZeroAndNoChargeOff()
    {
        SymxchangeLoan loan = BuildLoan(daysDelinquent: 0, balance: 0m, chargeOffDate: null);
        CuLoan result = DeltaCuLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);

        result.DelinquencyStatus.Should().Be("Paid");
    }

    // ── Collateral ────────────────────────────────────────────────────────────

    [Fact]
    public void Should_MapCollateralType_When_VehicleCollateral()
    {
        SymxchangeCollateral collateral = new() { CollateralType = "Vehicle", CollateralValue = 15000m };
        SymxchangeLoan loan = BuildLoan(collateral: collateral);
        CuLoan result = DeltaCuLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);

        result.CollateralType.Should().Be("Auto");
        result.CollateralValue.Should().Be(15000m);
    }

    [Fact]
    public void Should_MapCollateralType_When_RealEstateCollateral()
    {
        SymxchangeCollateral collateral = new() { CollateralType = "RealEstate", CollateralValue = 250000m };
        SymxchangeLoan loan = BuildLoan(collateral: collateral);
        CuLoan result = DeltaCuLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);

        result.CollateralType.Should().Be("RealEstate");
        result.CollateralValue.Should().Be(250000m);
    }

    [Fact]
    public void Should_MapNullCollateralType_When_NoCollateral()
    {
        SymxchangeLoan loan = BuildLoan(collateral: null);
        CuLoan result = DeltaCuLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);

        result.CollateralType.Should().BeNull();
        result.CollateralValue.Should().BeNull();
    }

    // ── LoanPurpose mapping ───────────────────────────────────────────────────

    [Theory]
    [InlineData("Purchase",          "Purchase")]
    [InlineData("Refinance",         "Refinance")]
    [InlineData("CashOut",           "CashOut")]
    [InlineData("HomeImprovement",   "HomeImprovement")]
    [InlineData("DebtConsolidation", "DebtConsolidation")]
    public void Should_MapLoanPurpose_When_KnownPurpose(string purpose, string expected)
    {
        SymxchangeLoan loan = BuildLoan(purpose: purpose);
        CuLoan result = DeltaCuLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);

        result.LoanPurpose.Should().Be(expected);
    }

    [Theory]
    [InlineData("General")]
    [InlineData("Vacation")]
    [InlineData("Medical")]
    [InlineData("Education")]
    [InlineData("Other")]
    public void Should_MapNullPurpose_When_UnmappableLoanPurpose(string purpose)
    {
        SymxchangeLoan loan = BuildLoan(purpose: purpose);
        CuLoan result = DeltaCuLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);

        result.LoanPurpose.Should().BeNull();
    }

    [Fact]
    public void Should_MapNullPurpose_When_PurposeNull()
    {
        SymxchangeLoan loan = BuildLoan(purpose: null);
        CuLoan result = DeltaCuLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);

        result.LoanPurpose.Should().BeNull();
    }

    // ── LoanChannel mapping ───────────────────────────────────────────────────

    [Theory]
    [InlineData("Branch",    "Branch")]
    [InlineData("Online",    "Online")]
    [InlineData("Broker",    "Broker")]
    [InlineData("MobileApp", "MobileApp")]
    [InlineData("Phone",     "Other")]
    [InlineData(null,        "Other")]
    public void Should_MapLoanChannel_When_ChannelProvided(string? channel, string expected)
    {
        SymxchangeLoan loan = BuildLoan(loanChannel: channel);
        CuLoan result = DeltaCuLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);

        result.LoanChannel.Should().Be(expected);
    }

    // ── OriginationDate ───────────────────────────────────────────────────────

    [Fact]
    public void Should_MapAllScalarFields_Correctly()
    {
        SymxchangeLoan loan = BuildLoan(
            id:             42,
            type:           1,
            originalDate:   "2023-06-01",
            originalAmount: 18000m,
            balance:        14000m,
            interestRate:   7.99m,
            term:           60,
            paymentDue:     365m);

        CuLoan result = DeltaCuLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);

        result.CuId.Should().Be(CuId);
        result.LoanId.Should().Be("DELTA_CU-10001-42");
        result.MemberId.Should().Be(MemberId);
        result.LoanAmount.Should().Be(18000m);
        result.CurrentBalance.Should().Be(14000m);
        result.InterestRate.Should().Be(0.0799m);
        result.TermMonths.Should().Be(60);
        result.MonthlyPaymentAmount.Should().Be(365m);
        result.OriginationDate.Should().Be(new DateOnly(2023, 6, 1));
        result.IngestionBatchId.Should().Be(BatchId);
        result.SourceFileName.Should().Be(FileName);
    }

    [Fact]
    public void Should_ThrowInvalidOperationException_When_OriginationDateNull()
    {
        SymxchangeLoan loan = BuildLoan(originalDate: null);
        Action act = () => DeltaCuLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*OriginalDate*");
    }
}
