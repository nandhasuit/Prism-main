using Prism.Pipeline.Core.Models.Canonical;
using Prism.Pipeline.CreditUnionJson.Mappers;
using Prism.Pipeline.CreditUnionJson.Models;

namespace Prism.Pipeline.CreditUnionJson.Tests.Mappers;

public sealed class KeystoneLoanMapperTests
{
    private const string CuId     = "TESTCU";
    private const string MemberId = "M1001";
    private const string BatchId  = "batch-001";
    private const string FileName = "export.json";

    private static KeystoneLoan BuildLoan(
        string loanId          = "L001",
        string loanType        = "VH",
        string? purpose        = "purchase",
        string? originationDt  = "03/15/2022",
        decimal amount         = 25_000m,
        decimal balance        = 20_000m,
        decimal rate           = 6.25m,
        int termMonths         = 60,
        string dpdBucket       = "0",
        string? channel        = "branch",
        KeystoneCollateral? collateral = null) => new()
    {
        LoanId          = loanId,
        LoanType        = loanType,
        Purpose         = purpose,
        OriginationDt   = originationDt,
        OriginalAmount  = amount,
        CurrentBalance  = balance,
        Rate            = rate,
        TermMonths      = termMonths,
        PaymentAmount   = 450m,
        DpdBucket       = dpdBucket,
        Channel         = channel,
        Collateral      = collateral
    };

    // ── Loan type mapping ─────────────────────────────────────────────────────

    [Theory]
    [InlineData("VH", "Auto")]
    [InlineData("RE", "Mortgage")]
    [InlineData("HE", "HELOC")]
    [InlineData("PL", "PersonalUnsecured")]
    [InlineData("CC", "CreditCard")]
    [InlineData("SL", "StudentLoan")]
    [InlineData("XX", "Other")]
    public void Map_LoanType_MapsCorrectly(string loanType, string expected)
    {
        KeystoneLoan loan   = BuildLoan(loanType: loanType);
        CuLoan result = KeystoneLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);
        result.LoanType.Should().Be(expected);
    }

    // ── Purpose mapping ───────────────────────────────────────────────────────

    [Theory]
    [InlineData("purchase",    "Purchase")]
    [InlineData("refi",        "Refinance")]
    [InlineData("cashout",     "CashOut")]
    [InlineData("debt_consol", "DebtConsolidation")]
    [InlineData("home_imp",    "HomeImprovement")]
    [InlineData("unknown_val", "unknown_val")]  // preserved as-is
    [InlineData(null,          null)]
    public void Map_Purpose_MapsCorrectly(string? purpose, string? expected)
    {
        KeystoneLoan loan   = BuildLoan(purpose: purpose);
        CuLoan result = KeystoneLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);
        result.LoanPurpose.Should().Be(expected);
    }

    // ── Rate conversion ───────────────────────────────────────────────────────

    [Fact]
    public void Map_Rate_DividedBy100()
    {
        KeystoneLoan loan   = BuildLoan(rate: 6.25m);
        CuLoan result = KeystoneLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);
        result.InterestRate.Should().Be(0.0625m);
    }

    // ── DPD bucket mapping ────────────────────────────────────────────────────

    [Theory]
    [InlineData("0",  "Current",           0)]
    [InlineData("30", "Delinquent30",      30)]
    [InlineData("60", "Delinquent60",      60)]
    [InlineData("90", "Delinquent90Plus",  90)]
    [InlineData("CO", "ChargedOff",        null)]
    [InlineData("PD", "Paid",              null)]
    public void Map_DpdBucket_MapsStatusAndDays(string bucket, string expectedStatus, int? expectedDays)
    {
        KeystoneLoan loan   = BuildLoan(dpdBucket: bucket);
        CuLoan result = KeystoneLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);
        result.DelinquencyStatus.Should().Be(expectedStatus);
        result.DaysPastDue.Should().Be(expectedDays);
    }

    // ── Collateral mapping ────────────────────────────────────────────────────

    [Theory]
    [InlineData("vehicle",     "Auto")]
    [InlineData("real_estate", "RealEstate")]
    [InlineData("other_type",  "Other")]
    public void Map_CollateralType_MapsCorrectly(string type, string expected)
    {
        KeystoneCollateral collateral = new KeystoneCollateral { Type = type, Value = 20_000m };
        KeystoneLoan loan       = BuildLoan(collateral: collateral);
        CuLoan result     = KeystoneLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);
        result.CollateralType.Should().Be(expected);
    }

    [Fact]
    public void Map_NoCollateral_CollateralTypeIsUnsecured()
    {
        KeystoneLoan loan   = BuildLoan(collateral: null);
        CuLoan result = KeystoneLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);
        result.CollateralType.Should().Be(CollateralType.Unsecured);
    }

    [Fact]
    public void Map_CollateralVehicleValue_MappedToCollateralValue()
    {
        KeystoneCollateral collateral = new KeystoneCollateral { Type = "vehicle", Value = 18_000m };
        KeystoneLoan loan       = BuildLoan(collateral: collateral);
        CuLoan result     = KeystoneLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);
        result.CollateralValue.Should().Be(18_000m);
    }

    [Fact]
    public void Map_RealEstateAppraisalValue_FallsBackToAppraisalValue()
    {
        KeystoneCollateral collateral = new KeystoneCollateral { Type = "real_estate", AppraisalValue = 300_000m };
        KeystoneLoan loan       = BuildLoan(collateral: collateral);
        CuLoan result     = KeystoneLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);
        result.CollateralValue.Should().Be(300_000m);
    }

    // ── Field coverage ────────────────────────────────────────────────────────

    [Fact]
    public void Map_AllScalarFields_MappedCorrectly()
    {
        KeystoneLoan loan   = BuildLoan(amount: 25_000m, balance: 20_000m, termMonths: 60);
        CuLoan result = KeystoneLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);

        result.CuId.Should().Be(CuId);
        result.LoanId.Should().Be("L001");
        result.MemberId.Should().Be(MemberId);
        result.LoanAmount.Should().Be(25_000m);
        result.CurrentBalance.Should().Be(20_000m);
        result.TermMonths.Should().Be(60);
        result.MonthlyPaymentAmount.Should().Be(450m);
        result.OriginationDate.Should().Be(new DateOnly(2022, 3, 15));
        result.IngestionBatchId.Should().Be(BatchId);
        result.SourceFileName.Should().Be(FileName);
    }

    [Fact]
    public void Map_InvalidOriginationDate_ThrowsFormatException()
    {
        KeystoneLoan loan = BuildLoan(originationDt: "not-a-date");
        Action act  = () => KeystoneLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);
        act.Should().Throw<FormatException>()
            .WithMessage("*origination date*");
    }

    // ── Channel mapping ───────────────────────────────────────────────────────

    [Theory]
    [InlineData("branch", "Branch")]
    [InlineData("online", "Online")]
    [InlineData("broker", "Broker")]
    [InlineData("mobile", "MobileApp")]
    [InlineData(null,     null)]
    public void Map_Channel_MapsCorrectly(string? channel, string? expected)
    {
        KeystoneLoan loan   = BuildLoan(channel: channel);
        CuLoan result = KeystoneLoanMapper.Map(loan, CuId, MemberId, BatchId, FileName);
        result.LoanChannel.Should().Be(expected);
    }
}
