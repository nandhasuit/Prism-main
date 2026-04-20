using Prism.Pipeline.Core.Models.Canonical;
using Prism.Pipeline.DELTA_CU.Mappers;
using Prism.Pipeline.DELTA_CU.Models;

namespace Prism.Pipeline.DELTA_CU.Tests.Mappers;

public sealed class DeltaCuAccountMapperTests
{
    private const string CuId     = "DELTA_CU";
    private const string MemberId = "10001";
    private const string BatchId  = "batch-001";
    private const string FileName = "symxchange_export.json";

    // ── Builder helper ────────────────────────────────────────────────────────

    private static SymxchangeShare BuildShare(
        int     shareId       = 1,
        int     shareCode     = 0,
        string? openDate      = "2018-04-01",
        decimal balance       = 1500m,
        decimal availBalance  = 1400m,
        decimal dividendRate  = 0.0045m,
        string  status        = "Active",
        string? maturityDate  = null) => new()
    {
        Id               = shareId,
        ShareCode        = shareCode,
        OpenDate         = openDate,
        Balance          = balance,
        AvailableBalance = availBalance,
        DividendRate     = dividendRate,
        Status           = status,
        MaturityDate     = maturityDate,
        Transactions     = new List<SymxchangeTransaction>()
    };

    // ── BuildAccountId ────────────────────────────────────────────────────────

    [Fact]
    public void Should_BuildSyntheticAccountId_When_AccountAndShareIdProvided()
    {
        string id = DeltaCuAccountMapper.BuildAccountId("DELTA_CU", "10001", 1);
        id.Should().Be("DELTA_CU-10001-1");
    }

    [Fact]
    public void Should_BuildAccountId_WithCuIdPrefix()
    {
        string id = DeltaCuAccountMapper.BuildAccountId("DELTA_CU", "20002", 5);
        id.Should().Be("DELTA_CU-20002-5");
    }

    // ── AccountType mapping via ShareCode ─────────────────────────────────────

    [Theory]
    [InlineData(0, "Share")]
    [InlineData(1, "Draft/Checking")]
    [InlineData(2, "MoneyMarket")]
    [InlineData(3, "Certificate")]
    [InlineData(4, "IRA")]
    [InlineData(9, "Other")]   // unknown share code → Other
    public void Should_MapShareCodeToAccountType_When_ValidShareCode(int shareCode, string expected)
    {
        SymxchangeShare share = BuildShare(shareCode: shareCode);
        CuAccount result = DeltaCuAccountMapper.Map(share, CuId, MemberId, BatchId, FileName);

        result.AccountType.Should().Be(expected);
    }

    // ── AccountStatus mapping ─────────────────────────────────────────────────

    [Theory]
    [InlineData("Active",  "Active")]
    [InlineData("Dormant", "Dormant")]
    [InlineData("Unknown", "Active")]   // unknown → default Active
    public void Should_MapAccountStatus_When_ActiveOrDormant(string status, string expected)
    {
        SymxchangeShare share = BuildShare(status: status);
        CuAccount result = DeltaCuAccountMapper.Map(share, CuId, MemberId, BatchId, FileName);

        result.AccountStatus.Should().Be(expected);
    }

    // ── IsSyntheticKey ────────────────────────────────────────────────────────

    [Fact]
    public void Should_SetIsSyntheticKeyTrue_When_MappingAccount()
    {
        SymxchangeShare share = BuildShare();
        CuAccount result = DeltaCuAccountMapper.Map(share, CuId, MemberId, BatchId, FileName);

        result.IsSyntheticKey.Should().BeTrue();
    }

    // ── DividendRate — already a fraction, must NOT be divided by 100 ─────────

    [Fact]
    public void Should_NotDivideDividendRate_When_RateAlreadyFraction()
    {
        // DividendRate 0.0045 is already 0.45% — must be stored as-is
        SymxchangeShare share = BuildShare(dividendRate: 0.0045m);
        CuAccount result = DeltaCuAccountMapper.Map(share, CuId, MemberId, BatchId, FileName);

        result.InterestRate.Should().Be(0.0045m);
    }

    [Fact]
    public void Should_MapZeroDividendRate_When_DraftChecking()
    {
        SymxchangeShare share = BuildShare(shareCode: 1, dividendRate: 0.0m);
        CuAccount result = DeltaCuAccountMapper.Map(share, CuId, MemberId, BatchId, FileName);

        result.InterestRate.Should().Be(0.0m);
    }

    // ── Maturity date ─────────────────────────────────────────────────────────

    [Fact]
    public void Should_MapNullMaturityDate_When_MaturityDateAbsent()
    {
        SymxchangeShare share = BuildShare(maturityDate: null);
        CuAccount result = DeltaCuAccountMapper.Map(share, CuId, MemberId, BatchId, FileName);

        result.MaturityDate.Should().BeNull();
    }

    [Fact]
    public void Should_MapMaturityDate_When_CdOrIra()
    {
        SymxchangeShare share = BuildShare(shareCode: 3, maturityDate: "2027-06-30");
        CuAccount result = DeltaCuAccountMapper.Map(share, CuId, MemberId, BatchId, FileName);

        result.MaturityDate.Should().Be(new DateOnly(2027, 6, 30));
    }

    // ── Open date ─────────────────────────────────────────────────────────────

    [Fact]
    public void Should_HandleNullOpenDate_DefaultsToMinValue()
    {
        SymxchangeShare share = BuildShare(openDate: null);
        CuAccount result = DeltaCuAccountMapper.Map(share, CuId, MemberId, BatchId, FileName);

        result.OpenDate.Should().Be(DateOnly.MinValue);
    }

    [Fact]
    public void Should_ParseOpenDate_When_ValidDateProvided()
    {
        SymxchangeShare share = BuildShare(openDate: "2020-05-20");
        CuAccount result = DeltaCuAccountMapper.Map(share, CuId, MemberId, BatchId, FileName);

        result.OpenDate.Should().Be(new DateOnly(2020, 5, 20));
    }

    // ── Full field coverage ───────────────────────────────────────────────────

    [Fact]
    public void Should_MapAllFields_When_FullShareProvided()
    {
        SymxchangeShare share = BuildShare(
            shareId:      2,
            shareCode:    0,
            openDate:     "2020-01-15",
            balance:      2500m,
            availBalance: 2400m,
            dividendRate: 0.005m,
            status:       "Active");

        CuAccount result = DeltaCuAccountMapper.Map(share, CuId, MemberId, BatchId, FileName);

        result.CuId.Should().Be(CuId);
        result.MemberId.Should().Be(MemberId);
        result.AccountId.Should().Be(DeltaCuAccountMapper.BuildAccountId(CuId, MemberId, 2));
        result.Balance.Should().Be(2500m);
        result.AvailableBalance.Should().Be(2400m);
        result.InterestRate.Should().Be(0.005m);
        result.OpenDate.Should().Be(new DateOnly(2020, 1, 15));
        result.IsSyntheticKey.Should().BeTrue();
        result.IngestionBatchId.Should().Be(BatchId);
        result.SourceFileName.Should().Be(FileName);
    }

    [Fact]
    public void Should_SetEffectiveDateToToday_When_Mapped()
    {
        DateOnly today = DateOnly.FromDateTime(DateTime.UtcNow);
        SymxchangeShare share = BuildShare();
        CuAccount result = DeltaCuAccountMapper.Map(share, CuId, MemberId, BatchId, FileName);

        result.EffectiveDate.Should().Be(today);
    }
}
