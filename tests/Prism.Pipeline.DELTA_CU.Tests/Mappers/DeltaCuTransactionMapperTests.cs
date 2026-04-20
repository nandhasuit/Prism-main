using Prism.Pipeline.Core.Models.Canonical;
using Prism.Pipeline.DELTA_CU.Mappers;
using Prism.Pipeline.DELTA_CU.Models;

namespace Prism.Pipeline.DELTA_CU.Tests.Mappers;

public sealed class DeltaCuTransactionMapperTests
{
    private const string CuId      = "DELTA_CU";
    private const string AccountId = "DELTA_CU-10001-1";
    private const string MemberId  = "10001";
    private const string BatchId   = "batch-001";
    private const string FileName  = "symxchange_export.json";

    // ── Builder helper ────────────────────────────────────────────────────────

    private static SymxchangeTransaction BuildTxn(
        int     sequenceNumber    = 1,
        string  postDate          = "2026-02-10T09:00:00",
        decimal amount            = 500m,
        string  transactionType   = "DD",
        string? comment           = "Payroll",
        string? deviceType        = "Online",
        decimal balance           = 3500m) => new()
    {
        SequenceNumber       = sequenceNumber,
        TransactionPostDate  = postDate,
        Amount               = amount,
        TransactionType      = transactionType,
        Comment              = comment,
        DeviceType           = deviceType,
        Balance              = balance
    };

    // ── Full field mapping ────────────────────────────────────────────────────

    [Fact]
    public void Should_MapAllFields_When_ValidTransaction()
    {
        SymxchangeTransaction txn = BuildTxn();
        CuTransaction result = DeltaCuTransactionMapper.Map(txn, CuId, AccountId, MemberId, 0, BatchId, FileName);

        result.CuId.Should().Be(CuId);
        result.AccountId.Should().Be(AccountId);
        result.MemberId.Should().Be(MemberId);
        result.Amount.Should().Be(500m);
        result.Description.Should().Be("Payroll");
        result.BalanceAfter.Should().Be(3500m);
        result.TransactionDate.Should().Be(new DateTime(2026, 2, 10, 9, 0, 0, DateTimeKind.Utc));
        result.IsSyntheticKey.Should().BeTrue();
        result.IngestionBatchId.Should().Be(BatchId);
        result.SourceFileName.Should().Be(FileName);
    }

    // ── TransactionType mapping ───────────────────────────────────────────────

    [Theory]
    [InlineData("LPY", "LoanPayment")]
    [InlineData("POS", "DebitCard")]
    [InlineData("DD",  "DirectDeposit")]
    [InlineData("ATM", "ATMWithdrawal")]
    [InlineData("XIN", "Transfer")]
    [InlineData("XFR", "Transfer")]
    [InlineData("CHK", "Check")]
    [InlineData("DEP", "Other")]
    [InlineData("WIR", "WireTransfer")]
    [InlineData("FEE", "Fee")]
    [InlineData("DIV", "Interest")]
    public void Should_MapTransactionType_When_KnownCode(string typeCode, string expected)
    {
        SymxchangeTransaction txn = BuildTxn(transactionType: typeCode);
        CuTransaction result = DeltaCuTransactionMapper.Map(txn, CuId, AccountId, MemberId, 0, BatchId, FileName);

        result.TransactionType.Should().Be(expected);
    }

    [Fact]
    public void Should_MapUnknownTransactionType_ToOther()
    {
        SymxchangeTransaction txn = BuildTxn(transactionType: "ZZZ");
        CuTransaction result = DeltaCuTransactionMapper.Map(txn, CuId, AccountId, MemberId, 0, BatchId, FileName);

        result.TransactionType.Should().Be("Other");
    }

    // ── Channel mapping ───────────────────────────────────────────────────────

    [Theory]
    [InlineData("Online", "Online")]
    [InlineData("ATM",    "ATM")]
    [InlineData("Branch", "Branch")]
    [InlineData("Phone",  "Other")]
    [InlineData("Mobile", "Mobile")]
    [InlineData(null,     "Other")]
    public void Should_MapChannel_When_DeviceTypeProvided(string? deviceType, string expected)
    {
        SymxchangeTransaction txn = BuildTxn(deviceType: deviceType);
        CuTransaction result = DeltaCuTransactionMapper.Map(txn, CuId, AccountId, MemberId, 0, BatchId, FileName);

        result.Channel.Should().Be(expected);
    }

    // ── Deterministic TransactionId ───────────────────────────────────────────

    [Fact]
    public void Should_GenerateDeterministicTransactionId_When_SameInputProvided()
    {
        SymxchangeTransaction txn = BuildTxn();
        string id1 = DeltaCuTransactionMapper.Map(txn, CuId, AccountId, MemberId, 0, BatchId, FileName).TransactionId;
        string id2 = DeltaCuTransactionMapper.Map(txn, CuId, AccountId, MemberId, 0, BatchId, FileName).TransactionId;

        id1.Should().Be(id2);
    }

    [Fact]
    public void Should_GenerateDifferentTransactionId_WhenSequenceNoDiffers()
    {
        SymxchangeTransaction txn = BuildTxn();
        string id0 = DeltaCuTransactionMapper.Map(txn, CuId, AccountId, MemberId, 0, BatchId, FileName).TransactionId;
        string id1 = DeltaCuTransactionMapper.Map(txn, CuId, AccountId, MemberId, 1, BatchId, FileName).TransactionId;

        id0.Should().NotBe(id1);
    }

    [Fact]
    public void Should_ProduceTransactionId_As24LowercaseHexChars()
    {
        SymxchangeTransaction txn = BuildTxn();
        CuTransaction result = DeltaCuTransactionMapper.Map(txn, CuId, AccountId, MemberId, 0, BatchId, FileName);

        result.TransactionId.Should().HaveLength(24);
        result.TransactionId.Should().MatchRegex("^[0-9a-f]+$");
    }

    [Fact]
    public void Should_SetIsSyntheticKeyTrue_When_MappingTransaction()
    {
        SymxchangeTransaction txn = BuildTxn();
        CuTransaction result = DeltaCuTransactionMapper.Map(txn, CuId, AccountId, MemberId, 0, BatchId, FileName);

        result.IsSyntheticKey.Should().BeTrue();
    }

    // ── Date parsing ──────────────────────────────────────────────────────────

    [Fact]
    public void Should_ParseTransactionDate_When_Iso8601DateTimeProvided()
    {
        SymxchangeTransaction txn = BuildTxn(postDate: "2026-02-26T08:53:05");
        CuTransaction result = DeltaCuTransactionMapper.Map(txn, CuId, AccountId, MemberId, 0, BatchId, FileName);

        result.TransactionDate.Should().Be(new DateTime(2026, 2, 26, 8, 53, 5, DateTimeKind.Utc));
    }

    [Fact]
    public void Should_ThrowFormatException_When_TransactionPostDateInvalid()
    {
        SymxchangeTransaction txn = BuildTxn(postDate: "NOT-A-DATE");
        Action act = () => DeltaCuTransactionMapper.Map(txn, CuId, AccountId, MemberId, 0, BatchId, FileName);

        act.Should().Throw<FormatException>()
            .WithMessage("*TransactionPostDate*");
    }

    // ── Amount sign ───────────────────────────────────────────────────────────

    [Fact]
    public void Should_MapSignedAmount_When_NegativeDebit()
    {
        SymxchangeTransaction txn = BuildTxn(amount: -150.00m, transactionType: "POS");
        CuTransaction result = DeltaCuTransactionMapper.Map(txn, CuId, AccountId, MemberId, 0, BatchId, FileName);

        result.Amount.Should().Be(-150.00m);
    }

    [Fact]
    public void Should_MapSignedAmount_When_PositiveCredit()
    {
        SymxchangeTransaction txn = BuildTxn(amount: 2500.00m, transactionType: "DD");
        CuTransaction result = DeltaCuTransactionMapper.Map(txn, CuId, AccountId, MemberId, 0, BatchId, FileName);

        result.Amount.Should().Be(2500.00m);
    }
}
