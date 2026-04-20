using System.Security.Cryptography;
using System.Text;
using Prism.Pipeline.Core.Models.Canonical;
using Prism.Pipeline.OmegaFcu.Mappers;
using Prism.Pipeline.OmegaFcu.Models;

namespace Prism.Pipeline.OmegaFcu.Tests.Mappers;

public sealed class OmegaFcuTransactionMapperTests
{
    private const string CuId      = "OMEGA_FCU";
    private const string AccountId = "OMEGA_FCU-10001-10";
    private const string MemberId  = "10001";
    private const string BatchId   = "batch-001";
    private const string FileName  = "export.json";

    // ── Builder helpers ───────────────────────────────────────────────────────

    private static OmegaTransaction BuildTxn(
        int     sequenceNumber    = 1,
        string  postDate          = "2024-01-10T00:00:00",
        decimal amount            = 500m,
        string  transactionType   = "DD",
        string  comment           = "Test transaction",
        string  deviceType        = "ACH",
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
    public void Should_MapAllFields_When_ValidTransactionProvided()
    {
        OmegaTransaction txn    = BuildTxn();
        CuTransaction    result = OmegaFcuTransactionMapper.Map(txn, CuId, AccountId, MemberId, 0, BatchId, FileName);

        result.CuId.Should().Be(CuId);
        result.AccountId.Should().Be(AccountId);
        result.MemberId.Should().Be(MemberId);
        result.Amount.Should().Be(500m);
        result.Description.Should().Be("Test transaction");
        result.Channel.Should().Be("ACH");
        result.BalanceAfter.Should().Be(3500m);
        result.TransactionDate.Should().Be(new DateTime(2024, 1, 10, 0, 0, 0, DateTimeKind.Utc));
        result.IsSyntheticKey.Should().BeTrue();
        result.IngestionBatchId.Should().Be(BatchId);
        result.SourceFileName.Should().Be(FileName);
    }

    // ── Transaction type code mapping ─────────────────────────────────────────

    [Theory]
    [InlineData("DD",      "DirectDeposit")]
    [InlineData("POS",     "DebitCard")]
    [InlineData("ATM",     "ATMWithdrawal")]
    [InlineData("DEP",     "Other")]
    [InlineData("LPY",     "LoanPayment")]
    [InlineData("XIN",     "Transfer")]
    [InlineData("XFR",     "Transfer")]
    [InlineData("WIR",     "WireTransfer")]
    [InlineData("FEE",     "Fee")]
    [InlineData("CHK",     "Check")]
    [InlineData("DIV",     "Interest")]
    [InlineData("UNKNOWN", "Other")]   // unknown code → Other
    public void Should_MapTransactionType_When_TypeCodeProvided(string code, string expected)
    {
        OmegaTransaction txn    = BuildTxn(transactionType: code);
        CuTransaction    result = OmegaFcuTransactionMapper.Map(txn, CuId, AccountId, MemberId, 0, BatchId, FileName);

        result.TransactionType.Should().Be(expected);
    }

    // ── Deterministic transaction ID ──────────────────────────────────────────

    [Fact]
    public void Should_GenerateDeterministicTransactionId_ForSameInputs()
    {
        OmegaTransaction txn = BuildTxn();
        string id1 = OmegaFcuTransactionMapper.Map(txn, CuId, AccountId, MemberId, 0, BatchId, FileName).TransactionId;
        string id2 = OmegaFcuTransactionMapper.Map(txn, CuId, AccountId, MemberId, 0, BatchId, FileName).TransactionId;

        id1.Should().Be(id2);
    }

    [Fact]
    public void Should_GenerateDifferentTransactionId_WhenSequenceNoDiffers()
    {
        OmegaTransaction txn = BuildTxn();
        string id0 = OmegaFcuTransactionMapper.Map(txn, CuId, AccountId, MemberId, 0, BatchId, FileName).TransactionId;
        string id1 = OmegaFcuTransactionMapper.Map(txn, CuId, AccountId, MemberId, 1, BatchId, FileName).TransactionId;

        id0.Should().NotBe(id1);
    }

    [Fact]
    public void Should_GenerateDifferentTransactionId_WhenAmountDiffers()
    {
        OmegaTransaction txn1 = BuildTxn(amount: 100m);
        OmegaTransaction txn2 = BuildTxn(amount: 200m);

        string id1 = OmegaFcuTransactionMapper.Map(txn1, CuId, AccountId, MemberId, 0, BatchId, FileName).TransactionId;
        string id2 = OmegaFcuTransactionMapper.Map(txn2, CuId, AccountId, MemberId, 0, BatchId, FileName).TransactionId;

        id1.Should().NotBe(id2);
    }

    [Fact]
    public void Should_ProduceTransactionId_As24LowercaseHexChars()
    {
        OmegaTransaction txn    = BuildTxn();
        CuTransaction    result = OmegaFcuTransactionMapper.Map(txn, CuId, AccountId, MemberId, 0, BatchId, FileName);

        result.TransactionId.Should().HaveLength(24);
        result.TransactionId.Should().MatchRegex("^[0-9a-f]+$");
    }

    [Fact]
    public void Should_MatchExpectedSha256Hash_ForKnownInputs()
    {
        // Manually compute the expected ID for a known input
        const string postDateStr = "2024-01-10T00:00:00";
        DateTime     postDate    = DateTime.Parse(postDateStr);
        string       raw         = $"OMEGA_FCU|{AccountId}|{postDate:yyyyMMdd}|500.00|0";
        byte[]       hash        = SHA256.HashData(Encoding.UTF8.GetBytes(raw));
        string       expected    = Convert.ToHexString(hash)[..24].ToLowerInvariant();

        OmegaTransaction txn    = BuildTxn(amount: 500m, postDate: postDateStr);
        CuTransaction    result = OmegaFcuTransactionMapper.Map(txn, CuId, AccountId, MemberId, 0, BatchId, FileName);

        result.TransactionId.Should().Be(expected);
    }

    // ── IsSyntheticKey ────────────────────────────────────────────────────────

    [Fact]
    public void Should_SetIsSyntheticKeyTrue_Always()
    {
        OmegaTransaction txn    = BuildTxn();
        CuTransaction    result = OmegaFcuTransactionMapper.Map(txn, CuId, AccountId, MemberId, 0, BatchId, FileName);

        result.IsSyntheticKey.Should().BeTrue();
    }

    // ── Transaction date parsing ──────────────────────────────────────────────

    [Fact]
    public void Should_ParseTransactionDate_When_ValidIsoDateTimeProvided()
    {
        OmegaTransaction txn    = BuildTxn(postDate: "2023-07-04T12:30:00");
        CuTransaction    result = OmegaFcuTransactionMapper.Map(txn, CuId, AccountId, MemberId, 0, BatchId, FileName);

        result.TransactionDate.Should().Be(new DateTime(2023, 7, 4, 12, 30, 0, DateTimeKind.Utc));
    }

    [Fact]
    public void Should_ParseTransactionDate_When_DateOnlyStringProvided()
    {
        OmegaTransaction txn    = BuildTxn(postDate: "2023-12-25");
        CuTransaction    result = OmegaFcuTransactionMapper.Map(txn, CuId, AccountId, MemberId, 0, BatchId, FileName);

        result.TransactionDate.Date.Should().Be(new DateTime(2023, 12, 25).Date);
    }

    [Fact]
    public void Should_ThrowException_When_TransactionPostDateInvalid()
    {
        OmegaTransaction txn = BuildTxn(postDate: "INVALID_DATE");

        Action act = () => OmegaFcuTransactionMapper.Map(txn, CuId, AccountId, MemberId, 0, BatchId, FileName);

        act.Should().Throw<Exception>();
    }

    // ── Negative balance is valid ─────────────────────────────────────────────

    [Fact]
    public void Should_NotThrow_When_RunningBalanceIsNegative()
    {
        OmegaTransaction txn    = BuildTxn(balance: -250m);
        CuTransaction    result = OmegaFcuTransactionMapper.Map(txn, CuId, AccountId, MemberId, 0, BatchId, FileName);

        result.BalanceAfter.Should().Be(-250m);
    }

    // ── Negative amount (debit) is valid ─────────────────────────────────────

    [Fact]
    public void Should_NotThrow_When_AmountIsNegative()
    {
        OmegaTransaction txn    = BuildTxn(amount: -75.50m);
        CuTransaction    result = OmegaFcuTransactionMapper.Map(txn, CuId, AccountId, MemberId, 0, BatchId, FileName);

        result.Amount.Should().Be(-75.50m);
    }
}
