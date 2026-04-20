using Prism.Pipeline.Core.Models.Canonical;
using Prism.Pipeline.CreditUnionJson.Mappers;
using Prism.Pipeline.CreditUnionJson.Models;

namespace Prism.Pipeline.CreditUnionJson.Tests.Mappers;

public sealed class KeystoneAccountMapperTests
{
    private const string CuId     = "TESTCU";
    private const string MemberId = "M1001";
    private const string BatchId  = "batch-001";
    private const string FileName = "export.json";

    private static KeystoneShare BuildShare(
        string shareId   = "S01",
        string shareType = "S0",
        string status    = "A",
        decimal balance  = 1500m,
        string? opened   = "2018-04-01",
        string? maturity = null) => new()
    {
        ShareId          = shareId,
        ShareType        = shareType,
        Status           = status,
        Balance          = balance,
        AvailableBalance = 1400m,
        DividendRate     = 0.005m,
        Opened           = opened,
        MaturityDt       = maturity
    };

    // ── Account type mapping ──────────────────────────────────────────────────

    [Theory]
    [InlineData("S0",   "Share")]
    [InlineData("DFT",  "Draft/Checking")]
    [InlineData("IRA",  "IRA")]
    [InlineData("MM",   "MoneyMarket")]
    [InlineData("CERT", "Certificate")]
    [InlineData("HSA",  "HSA")]
    [InlineData("UNKN", "Other")]
    public void Map_ShareType_MapsToAccountType(string shareType, string expected)
    {
        KeystoneShare share  = BuildShare(shareType: shareType);
        CuAccount result = KeystoneAccountMapper.Map(share, CuId, MemberId, BatchId, FileName);
        result.AccountType.Should().Be(expected);
    }

    // ── Status mapping ────────────────────────────────────────────────────────

    [Theory]
    [InlineData("A", "Active")]
    [InlineData("D", "Dormant")]
    [InlineData("C", "Closed")]
    [InlineData("F", "Frozen")]
    [InlineData("X", "Active")]   // unknown → Active
    public void Map_Status_MapsToAccountStatus(string status, string expected)
    {
        KeystoneShare share  = BuildShare(status: status);
        CuAccount result = KeystoneAccountMapper.Map(share, CuId, MemberId, BatchId, FileName);
        result.AccountStatus.Should().Be(expected);
    }

    // ── BuildAccountId ────────────────────────────────────────────────────────

    [Fact]
    public void BuildAccountId_FormatsCorrectly()
    {
        string id = KeystoneAccountMapper.BuildAccountId("CU1", "M001", "S01");
        id.Should().Be("CU1-M001-S01");
    }

    // ── Field mapping ─────────────────────────────────────────────────────────

    [Fact]
    public void Map_FullShare_MapsAllFields()
    {
        KeystoneShare share  = BuildShare(balance: 2500m, opened: "2020-01-15");
        CuAccount result = KeystoneAccountMapper.Map(share, CuId, MemberId, BatchId, FileName);

        result.CuId.Should().Be(CuId);
        result.MemberId.Should().Be(MemberId);
        result.AccountId.Should().Be(KeystoneAccountMapper.BuildAccountId(CuId, MemberId, share.ShareId));
        result.Balance.Should().Be(2500m);
        result.AvailableBalance.Should().Be(1400m);
        result.InterestRate.Should().Be(0.005m);
        result.OpenDate.Should().Be(new DateOnly(2020, 1, 15));
        result.IsSyntheticKey.Should().BeTrue();
        result.IngestionBatchId.Should().Be(BatchId);
        result.SourceFileName.Should().Be(FileName);
    }

    [Fact]
    public void Map_MaturityDate_ParsedWhenPresent()
    {
        KeystoneShare share  = BuildShare(maturity: "2025-12-31");
        CuAccount result = KeystoneAccountMapper.Map(share, CuId, MemberId, BatchId, FileName);
        result.MaturityDate.Should().Be(new DateOnly(2025, 12, 31));
    }

    [Fact]
    public void Map_NullMaturityDate_ReturnsNullMaturityDate()
    {
        KeystoneShare share  = BuildShare(maturity: null);
        CuAccount result = KeystoneAccountMapper.Map(share, CuId, MemberId, BatchId, FileName);
        result.MaturityDate.Should().BeNull();
    }

    [Fact]
    public void Map_NullOpenDate_DefaultsToDateOnlyMin()
    {
        KeystoneShare share  = BuildShare(opened: null);
        CuAccount result = KeystoneAccountMapper.Map(share, CuId, MemberId, BatchId, FileName);
        result.OpenDate.Should().Be(DateOnly.MinValue);
    }
}
