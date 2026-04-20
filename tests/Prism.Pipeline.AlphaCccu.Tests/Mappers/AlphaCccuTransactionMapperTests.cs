using Prism.Pipeline.AlphaCccu.Mappers;
using Prism.Pipeline.Core.Models.Canonical;

namespace Prism.Pipeline.AlphaCccu.Tests.Mappers;

public sealed class AlphaCccuTransactionMapperTests
{
    private const string CuId      = "ALPHA_CCCU";
    private const string AccountId = "ACC001";
    private const string MemberId  = "M1001";
    private const string BatchId   = "batch-001";
    private const string FileName  = "dna_export.xlsx";

    // ── Builder helper ────────────────────────────────────────────────────────

    private static IReadOnlyDictionary<string, string> BuildRow(
        string transactionDate = "01/15/2024",
        string postedDate      = "01/15/2024",
        string amount          = "500.00",
        string tranCode        = "DD",
        string checkNumber     = "",
        string description     = "Payroll DD",
        string runningBalance  = "3500.00",
        string channel         = "Teller") =>
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["TransactionDate"]    = transactionDate,
            ["PostedDate"]         = postedDate,
            ["Amount"]             = amount,
            ["TransactionCode"]    = tranCode,
            ["CheckNumber"]        = checkNumber,
            ["TransactionDescription"] = description,
            ["RunningBalance"]     = runningBalance,
            ["Channel"]            = channel
        };

    // ── Full field mapping ────────────────────────────────────────────────────

    [Fact]
    public void Should_MapAllFields_When_ValidTransaction()
    {
        IReadOnlyDictionary<string, string> row = BuildRow();
        CuTransaction result = AlphaCccuTransactionMapper.Map(
            row, CuId, AccountId, MemberId, 0, BatchId, FileName);

        result.CuId.Should().Be(CuId);
        result.AccountId.Should().Be(AccountId);
        result.MemberId.Should().Be(MemberId);
        result.Amount.Should().Be(500m);
        result.Description.Should().Be("Payroll DD");
        result.BalanceAfter.Should().Be(3500m);
        result.TransactionDate.Should().Be(new DateTime(2024, 1, 15, 0, 0, 0, DateTimeKind.Utc));
        result.IsSyntheticKey.Should().BeTrue();
        result.IngestionBatchId.Should().Be(BatchId);
        result.SourceFileName.Should().Be(FileName);
    }

    // ── TransactionCode → TransactionType mapping ─────────────────────────────

    [Theory]
    [InlineData("XIN", "Transfer")]
    [InlineData("XFR", "Transfer")]
    [InlineData("CHK", "Check")]
    [InlineData("ATM", "ATMWithdrawal")]
    [InlineData("DD",  "DirectDeposit")]
    [InlineData("DEP", "MobileDeposit")]
    [InlineData("DIV", "Interest")]
    [InlineData("FEE", "Fee")]
    [InlineData("POS", "DebitCard")]
    [InlineData("WIR", "WireTransfer")]
    [InlineData("xin", "Transfer")]         // lower-case passthrough
    [InlineData("UNK", "Other")]            // unmapped code → Other
    public void Should_MapTransactionCode_ToTransactionType(string tranCode, string expected)
    {
        IReadOnlyDictionary<string, string> row = BuildRow(tranCode: tranCode);
        CuTransaction result = AlphaCccuTransactionMapper.Map(
            row, CuId, AccountId, MemberId, 0, BatchId, FileName);
        result.TransactionType.Should().Be(expected);
    }

    // ── Channel mapping ───────────────────────────────────────────────────────

    [Theory]
    [InlineData("Teller", "Branch")]
    [InlineData("Mobile", "Mobile")]
    [InlineData("Online", "Online")]
    [InlineData("ATM",    "ATM")]
    [InlineData("",       null)]
    [InlineData("Other",  null)]      // unmapped → null
    public void Should_MapChannel_Correctly(string channel, string? expected)
    {
        IReadOnlyDictionary<string, string> row = BuildRow(channel: channel);
        CuTransaction result = AlphaCccuTransactionMapper.Map(
            row, CuId, AccountId, MemberId, 0, BatchId, FileName);
        result.Channel.Should().Be(expected);
    }

    // ── Deterministic SHA-256 TransactionId ───────────────────────────────────

    [Fact]
    public void Should_GenerateDeterministicTransactionId_ForSameInputs()
    {
        IReadOnlyDictionary<string, string> row = BuildRow();
        string id1 = AlphaCccuTransactionMapper.Map(row, CuId, AccountId, MemberId, 0, BatchId, FileName).TransactionId;
        string id2 = AlphaCccuTransactionMapper.Map(row, CuId, AccountId, MemberId, 0, BatchId, FileName).TransactionId;
        id1.Should().Be(id2);
    }

    [Fact]
    public void Should_GenerateDifferentTransactionId_WhenTranCodeDiffers()
    {
        IReadOnlyDictionary<string, string> rowDd  = BuildRow(tranCode: "DD");
        IReadOnlyDictionary<string, string> rowChk = BuildRow(tranCode: "CHK");

        string idDd  = AlphaCccuTransactionMapper.Map(rowDd,  CuId, AccountId, MemberId, 0, BatchId, FileName).TransactionId;
        string idChk = AlphaCccuTransactionMapper.Map(rowChk, CuId, AccountId, MemberId, 0, BatchId, FileName).TransactionId;

        idDd.Should().NotBe(idChk);
    }

    [Fact]
    public void Should_GenerateDifferentTransactionId_WhenCheckNumberDiffers()
    {
        IReadOnlyDictionary<string, string> row1 = BuildRow(tranCode: "CHK", checkNumber: "1001");
        IReadOnlyDictionary<string, string> row2 = BuildRow(tranCode: "CHK", checkNumber: "1002");

        string id1 = AlphaCccuTransactionMapper.Map(row1, CuId, AccountId, MemberId, 0, BatchId, FileName).TransactionId;
        string id2 = AlphaCccuTransactionMapper.Map(row2, CuId, AccountId, MemberId, 0, BatchId, FileName).TransactionId;

        id1.Should().NotBe(id2);
    }

    [Fact]
    public void Should_ProduceTransactionId_As24LowercaseHexChars()
    {
        IReadOnlyDictionary<string, string> row = BuildRow();
        CuTransaction result = AlphaCccuTransactionMapper.Map(
            row, CuId, AccountId, MemberId, 0, BatchId, FileName);

        result.TransactionId.Should().HaveLength(24)
            .And.MatchRegex("^[0-9a-f]+$");
    }

    [Fact]
    public void Should_SetIsSyntheticKeyTrue()
    {
        IReadOnlyDictionary<string, string> row = BuildRow();
        CuTransaction result = AlphaCccuTransactionMapper.Map(
            row, CuId, AccountId, MemberId, 0, BatchId, FileName);
        result.IsSyntheticKey.Should().BeTrue();
    }

    // ── Date parsing ──────────────────────────────────────────────────────────

    [Fact]
    public void Should_ParseTransactionDate_InMmDdYyyyFormat()
    {
        IReadOnlyDictionary<string, string> row = BuildRow(
            transactionDate: "07/04/2023", postedDate: "07/04/2023");
        CuTransaction result = AlphaCccuTransactionMapper.Map(
            row, CuId, AccountId, MemberId, 0, BatchId, FileName);
        result.TransactionDate.Should().Be(new DateTime(2023, 7, 4, 0, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public void Should_FallBackToPostedDate_When_TransactionDateIsEmpty()
    {
        IReadOnlyDictionary<string, string> row = BuildRow(
            transactionDate: "", postedDate: "09/10/2023");
        CuTransaction result = AlphaCccuTransactionMapper.Map(
            row, CuId, AccountId, MemberId, 0, BatchId, FileName);
        result.TransactionDate.Should().Be(new DateTime(2023, 9, 10, 0, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public void Should_ThrowFormatException_When_BothDatesAreInvalid()
    {
        IReadOnlyDictionary<string, string> row = BuildRow(
            transactionDate: "BADDATE", postedDate: "BADDATE");
        Action act = () => AlphaCccuTransactionMapper.Map(
            row, CuId, AccountId, MemberId, 0, BatchId, FileName);
        act.Should().Throw<FormatException>();
    }

    // ── Amount sign ───────────────────────────────────────────────────────────

    [Fact]
    public void Should_PreserveNegativeAmount_When_DebitTransaction()
    {
        IReadOnlyDictionary<string, string> row = BuildRow(amount: "-75.50", tranCode: "POS");
        CuTransaction result = AlphaCccuTransactionMapper.Map(
            row, CuId, AccountId, MemberId, 0, BatchId, FileName);
        result.Amount.Should().Be(-75.50m);
    }

    [Fact]
    public void Should_SetBalanceAfterNull_When_RunningBalanceIsEmpty()
    {
        IReadOnlyDictionary<string, string> row = BuildRow(runningBalance: "");
        CuTransaction result = AlphaCccuTransactionMapper.Map(
            row, CuId, AccountId, MemberId, 0, BatchId, FileName);
        result.BalanceAfter.Should().BeNull();
    }

    [Fact]
    public void Should_RoundBalanceAfter_ToTwoDecimalPlaces()
    {
        IReadOnlyDictionary<string, string> row = BuildRow(runningBalance: "1234.5678");
        CuTransaction result = AlphaCccuTransactionMapper.Map(
            row, CuId, AccountId, MemberId, 0, BatchId, FileName);
        result.BalanceAfter.Should().Be(1234.57m);
    }

    [Fact]
    public void Should_ThrowInvalidOperationException_When_AmountMissing()
    {
        Dictionary<string, string> row = new(StringComparer.OrdinalIgnoreCase)
        {
            ["TransactionDate"] = "01/15/2024",
            ["PostedDate"]      = "01/15/2024",
            ["TransactionCode"] = "DD"
            // "Amount" deliberately absent
        };
        Action act = () => AlphaCccuTransactionMapper.Map(
            row, CuId, AccountId, MemberId, 0, BatchId, FileName);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*Amount*");
    }
}
