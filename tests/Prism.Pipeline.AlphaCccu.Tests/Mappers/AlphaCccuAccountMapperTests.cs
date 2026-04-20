using Prism.Pipeline.AlphaCccu.Mappers;
using Prism.Pipeline.Core.Models.Canonical;

namespace Prism.Pipeline.AlphaCccu.Tests.Mappers;

public sealed class AlphaCccuAccountMapperTests
{
    private const string CuId      = "ALPHA_CCCU";
    private const string MemberId  = "M1001";
    private const string BatchId   = "batch-001";
    private const string FileName  = "dna_export.xlsx";

    // ── Builder helper ────────────────────────────────────────────────────────

    private static IReadOnlyDictionary<string, string> BuildRow(
        string accountNumber    = "ACC001",
        string productCode      = "SHR",
        string openDate         = "01/15/2020",
        string accountStatus    = "Active",
        string currentBalance   = "2500.00",
        string availableBalance = "2400.00",
        string dividendRate     = "0.005",
        string maturityDate     = "") =>
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["AccountNumber"]    = accountNumber,
            ["ProductCode"]      = productCode,
            ["OpenDate"]         = openDate,
            ["AccountStatus"]    = accountStatus,
            ["CurrentBalance"]   = currentBalance,
            ["AvailableBalance"] = availableBalance,
            ["DividendRate"]     = dividendRate,
            ["MaturityDate"]     = maturityDate
        };

    // ── AccountType mapping ───────────────────────────────────────────────────

    [Theory]
    [InlineData("SHR", "Share")]
    [InlineData("DFT", "Draft/Checking")]
    [InlineData("MM",  "MoneyMarket")]
    [InlineData("CD",  "Certificate")]
    [InlineData("IRA", "IRA")]
    [InlineData("shr", "Share")]          // lower-case passthrough
    [InlineData("UNKN", "Other")]         // unmapped → Other
    public void Should_MapAccountType_Correctly(string productCode, string expected)
    {
        IReadOnlyDictionary<string, string> row = BuildRow(productCode: productCode);
        CuAccount result = AlphaCccuAccountMapper.Map(row, CuId, MemberId, BatchId, FileName);
        result.AccountType.Should().Be(expected);
    }

    // ── AccountStatus mapping ─────────────────────────────────────────────────

    [Theory]
    [InlineData("Active",  "Active")]
    [InlineData("ACTIVE",  "Active")]
    [InlineData("Dormant", "Dormant")]
    [InlineData("DORMANT", "Dormant")]
    [InlineData("Closed",  "Closed")]
    [InlineData("CLOSED",  "Closed")]
    [InlineData("Frozen",  "Active")]     // unmapped → Active
    public void Should_MapAccountStatus_Correctly(string status, string expected)
    {
        IReadOnlyDictionary<string, string> row = BuildRow(accountStatus: status);
        CuAccount result = AlphaCccuAccountMapper.Map(row, CuId, MemberId, BatchId, FileName);
        result.AccountStatus.Should().Be(expected);
    }

    // ── AccountId taken verbatim (IsSyntheticKey = false) ─────────────────────

    [Fact]
    public void Should_UseSourceAccountNumberAsAccountId()
    {
        IReadOnlyDictionary<string, string> row = BuildRow(accountNumber: "ACC-42");
        CuAccount result = AlphaCccuAccountMapper.Map(row, CuId, MemberId, BatchId, FileName);
        result.AccountId.Should().Be("ACC-42");
    }

    [Fact]
    public void Should_SetIsSyntheticKeyFalse_BecauseAccountIdFromSource()
    {
        IReadOnlyDictionary<string, string> row = BuildRow();
        CuAccount result = AlphaCccuAccountMapper.Map(row, CuId, MemberId, BatchId, FileName);
        result.IsSyntheticKey.Should().BeFalse();
    }

    // ── BuildAccountId helper ─────────────────────────────────────────────────

    [Fact]
    public void Should_BuildAccountId_WithExpectedFormat()
    {
        string id = AlphaCccuAccountMapper.BuildAccountId("ALPHA_CCCU", "M001", "ACC001");
        id.Should().Be("ALPHA_CCCU-M001-ACC001");
    }

    // ── Balance mapping ───────────────────────────────────────────────────────

    [Fact]
    public void Should_MapBalance_Correctly()
    {
        IReadOnlyDictionary<string, string> row = BuildRow(
            currentBalance: "1234.56",
            availableBalance: "1000.00");
        CuAccount result = AlphaCccuAccountMapper.Map(row, CuId, MemberId, BatchId, FileName);
        result.Balance.Should().Be(1234.56m);
        result.AvailableBalance.Should().Be(1000.00m);
    }

    [Fact]
    public void Should_RoundBalance_ToTwoDecimalPlaces()
    {
        IReadOnlyDictionary<string, string> row = BuildRow(
            currentBalance: "1234.5678",
            availableBalance: "1000.1234");
        CuAccount result = AlphaCccuAccountMapper.Map(row, CuId, MemberId, BatchId, FileName);
        result.Balance.Should().Be(1234.57m);
        result.AvailableBalance.Should().Be(1000.12m);
    }

    // ── DividendRate — already a fraction, no conversion ─────────────────────

    [Fact]
    public void Should_StoreDividendRate_AsProvidedFraction_WithNoConversion()
    {
        IReadOnlyDictionary<string, string> row = BuildRow(dividendRate: "0.0525");
        CuAccount result = AlphaCccuAccountMapper.Map(row, CuId, MemberId, BatchId, FileName);
        // Source already stores as decimal fraction; pipeline must NOT divide by 100
        result.InterestRate.Should().Be(0.0525m);
    }

    [Fact]
    public void Should_SetInterestRateNull_When_DividendRateIsEmpty()
    {
        IReadOnlyDictionary<string, string> row = BuildRow(dividendRate: "");
        CuAccount result = AlphaCccuAccountMapper.Map(row, CuId, MemberId, BatchId, FileName);
        result.InterestRate.Should().BeNull();
    }

    // ── MaturityDate ──────────────────────────────────────────────────────────

    [Fact]
    public void Should_HandleNullMaturityDate_When_MaturityDateEmpty()
    {
        IReadOnlyDictionary<string, string> row = BuildRow(maturityDate: "");
        CuAccount result = AlphaCccuAccountMapper.Map(row, CuId, MemberId, BatchId, FileName);
        result.MaturityDate.Should().BeNull();
    }

    [Fact]
    public void Should_ParseMaturityDate_When_Present()
    {
        IReadOnlyDictionary<string, string> row = BuildRow(maturityDate: "12/31/2025");
        CuAccount result = AlphaCccuAccountMapper.Map(row, CuId, MemberId, BatchId, FileName);
        result.MaturityDate.Should().Be(new DateOnly(2025, 12, 31));
    }

    // ── OpenDate ──────────────────────────────────────────────────────────────

    [Fact]
    public void Should_ParseOpenDate_InMmDdYyyyFormat()
    {
        IReadOnlyDictionary<string, string> row = BuildRow(openDate: "01/15/2020");
        CuAccount result = AlphaCccuAccountMapper.Map(row, CuId, MemberId, BatchId, FileName);
        result.OpenDate.Should().Be(new DateOnly(2020, 1, 15));
    }

    [Fact]
    public void Should_ParseOpenDate_When_OleSerialProvided()
    {
        DateOnly expected = DateOnly.FromDateTime(DateTime.FromOADate(43405));
        IReadOnlyDictionary<string, string> row = BuildRow(openDate: "43405");
        CuAccount result = AlphaCccuAccountMapper.Map(row, CuId, MemberId, BatchId, FileName);
        result.OpenDate.Should().Be(expected);
    }

    // ── Audit fields ──────────────────────────────────────────────────────────

    [Fact]
    public void Should_SetIngestionBatchId_And_SourceFileName()
    {
        IReadOnlyDictionary<string, string> row = BuildRow();
        CuAccount result = AlphaCccuAccountMapper.Map(row, CuId, MemberId, BatchId, FileName);
        result.IngestionBatchId.Should().Be(BatchId);
        result.SourceFileName.Should().Be(FileName);
    }

    [Fact]
    public void Should_ThrowInvalidOperationException_When_AccountNumberMissing()
    {
        Dictionary<string, string> row = new(StringComparer.OrdinalIgnoreCase)
        {
            ["ProductCode"]      = "SHR",
            ["OpenDate"]         = "01/01/2020",
            ["AccountStatus"]    = "Active",
            ["CurrentBalance"]   = "100.00",
            ["AvailableBalance"] = "100.00"
        };
        Action act = () => AlphaCccuAccountMapper.Map(row, CuId, MemberId, BatchId, FileName);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*AccountNumber*");
    }
}
