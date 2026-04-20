using Prism.Pipeline.Core.Models.Canonical;
using Prism.Pipeline.OmegaFcu.Mappers;
using Prism.Pipeline.OmegaFcu.Models;

namespace Prism.Pipeline.OmegaFcu.Tests.Mappers;

public sealed class OmegaFcuAccountMapperTests
{
    private const string CuId     = "OMEGA_FCU";
    private const string MemberId = "10001";
    private const string BatchId  = "batch-001";
    private const string FileName = "export.json";

    // ── Builder helpers ───────────────────────────────────────────────────────

    private static OmegaShare BuildShare(
        int    id              = 10,
        int    shareCode       = 0,
        string openDate        = "2018-04-01",
        decimal balance        = 1500m,
        decimal availBalance   = 1400m,
        decimal dividendRate   = 0.005m,
        string status          = "Active",
        string? maturityDate   = null) => new()
    {
        Id               = id,
        ShareCode        = shareCode,
        Description      = "Test Share",
        OpenDate         = openDate,
        Balance          = balance,
        AvailableBalance = availBalance,
        DividendRate     = dividendRate,
        Status           = status,
        MaturityDate     = maturityDate
    };

    // ── Account type mapping ──────────────────────────────────────────────────

    [Theory]
    [InlineData(0, "Share")]
    [InlineData(1, "Draft/Checking")]
    [InlineData(2, "MoneyMarket")]
    [InlineData(3, "Certificate")]
    [InlineData(4, "IRA")]
    [InlineData(99, "Other")]   // unknown share code → Other
    public void Should_MapAccountType_When_ShareCodeProvided(int shareCode, string expected)
    {
        OmegaShare share  = BuildShare(shareCode: shareCode);
        CuAccount  result = OmegaFcuAccountMapper.Map(share, CuId, MemberId, BatchId, FileName);

        result.AccountType.Should().Be(expected);
    }

    // ── Status pass-through ───────────────────────────────────────────────────

    [Theory]
    [InlineData("Active")]
    [InlineData("Dormant")]
    public void Should_PassThroughAccountStatus_When_ValidStatusProvided(string status)
    {
        OmegaShare share  = BuildShare(status: status);
        CuAccount  result = OmegaFcuAccountMapper.Map(share, CuId, MemberId, BatchId, FileName);

        result.AccountStatus.Should().Be(status);
    }

    // ── BuildAccountId ────────────────────────────────────────────────────────

    [Fact]
    public void Should_BuildAccountId_WithCorrectFormat()
    {
        string id = OmegaFcuAccountMapper.BuildAccountId("OMEGA_FCU", "10001", 10);

        id.Should().Be("OMEGA_FCU-10001-10");
    }

    [Fact]
    public void Should_BuildAccountId_UsedInMappedRecord()
    {
        OmegaShare share  = BuildShare(id: 20);
        CuAccount  result = OmegaFcuAccountMapper.Map(share, CuId, MemberId, BatchId, FileName);

        result.AccountId.Should().Be(OmegaFcuAccountMapper.BuildAccountId(CuId, MemberId, 20));
        result.AccountId.Should().Be("OMEGA_FCU-10001-20");
    }

    // ── IsSyntheticKey ────────────────────────────────────────────────────────

    [Fact]
    public void Should_SetIsSyntheticKeyTrue_Always()
    {
        OmegaShare share  = BuildShare();
        CuAccount  result = OmegaFcuAccountMapper.Map(share, CuId, MemberId, BatchId, FileName);

        result.IsSyntheticKey.Should().BeTrue();
    }

    // ── Full field mapping ────────────────────────────────────────────────────

    [Fact]
    public void Should_MapAllScalarFields_When_FullShareProvided()
    {
        OmegaShare share  = BuildShare(balance: 2500m, availBalance: 2300m, openDate: "2020-01-15");
        CuAccount  result = OmegaFcuAccountMapper.Map(share, CuId, MemberId, BatchId, FileName);

        result.CuId.Should().Be(CuId);
        result.MemberId.Should().Be(MemberId);
        result.Balance.Should().Be(2500m);
        result.AvailableBalance.Should().Be(2300m);
        result.OpenDate.Should().Be(new DateOnly(2020, 1, 15));
        result.IngestionBatchId.Should().Be(BatchId);
        result.SourceFileName.Should().Be(FileName);
    }

    // ── Interest rate (already decimal fraction — no division) ────────────────

    [Fact]
    public void Should_StoreDividendRateDirectly_WithoutDivision()
    {
        OmegaShare share  = BuildShare(dividendRate: 0.0050m);
        CuAccount  result = OmegaFcuAccountMapper.Map(share, CuId, MemberId, BatchId, FileName);

        // 0.005 means 0.5% — stored as-is, NOT divided by 100
        result.InterestRate.Should().Be(0.0050m);
    }

    [Fact]
    public void Should_StoreZeroDividendRate_When_NonInterestBearingShare()
    {
        OmegaShare share  = BuildShare(shareCode: 1, dividendRate: 0.0m);
        CuAccount  result = OmegaFcuAccountMapper.Map(share, CuId, MemberId, BatchId, FileName);

        result.InterestRate.Should().Be(0.0m);
    }

    // ── Maturity date ─────────────────────────────────────────────────────────

    [Fact]
    public void Should_ParseMaturityDate_When_CertificateShareProvided()
    {
        OmegaShare share  = BuildShare(shareCode: 3, maturityDate: "2026-06-30");
        CuAccount  result = OmegaFcuAccountMapper.Map(share, CuId, MemberId, BatchId, FileName);

        result.MaturityDate.Should().Be(new DateOnly(2026, 6, 30));
    }

    [Fact]
    public void Should_ReturnNullMaturityDate_When_MaturityDateAbsent()
    {
        OmegaShare share  = BuildShare(maturityDate: null);
        CuAccount  result = OmegaFcuAccountMapper.Map(share, CuId, MemberId, BatchId, FileName);

        result.MaturityDate.Should().BeNull();
    }

    [Fact]
    public void Should_ReturnNullMaturityDate_When_MaturityDateIsEmptyString()
    {
        OmegaShare share  = BuildShare(maturityDate: "");
        CuAccount  result = OmegaFcuAccountMapper.Map(share, CuId, MemberId, BatchId, FileName);

        result.MaturityDate.Should().BeNull();
    }

    // ── Open date ─────────────────────────────────────────────────────────────

    [Fact]
    public void Should_ParseOpenDate_When_ValidDateProvided()
    {
        OmegaShare share  = BuildShare(openDate: "2019-11-25");
        CuAccount  result = OmegaFcuAccountMapper.Map(share, CuId, MemberId, BatchId, FileName);

        result.OpenDate.Should().Be(new DateOnly(2019, 11, 25));
    }

    // ── EffectiveDate ─────────────────────────────────────────────────────────

    [Fact]
    public void Should_SetEffectiveDateToToday_When_AccountMapped()
    {
        DateOnly   today  = DateOnly.FromDateTime(DateTime.UtcNow);
        OmegaShare share  = BuildShare();
        CuAccount  result = OmegaFcuAccountMapper.Map(share, CuId, MemberId, BatchId, FileName);

        result.EffectiveDate.Should().Be(today);
    }
}
