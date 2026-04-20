using Prism.Pipeline.Core.Models.Canonical;
using Prism.Pipeline.CreditUnionJson.Mappers;
using Prism.Pipeline.CreditUnionJson.Models;

namespace Prism.Pipeline.CreditUnionJson.Tests.Mappers;

public sealed class KeystoneTransactionMapperTests
{
    private const string CuId      = "TESTCU";
    private const string AccountId = "TESTCU-M1001-S01";
    private const string MemberId  = "M1001";
    private const string BatchId   = "batch-001";
    private const string FileName  = "export.json";

    private static KeystoneTransaction BuildTxn(
        string postedDate  = "20231015",
        decimal amount     = 500m,
        int tranCode       = 7001,
        string? desc       = "Payroll",
        decimal balAfter   = 2_000m) => new()
    {
        PostedDate   = postedDate,
        Amount       = amount,
        TranCode     = tranCode,
        Description  = desc,
        BalanceAfter = balAfter
    };

    [Fact]
    public void Map_ValidTransaction_MapsAllFields()
    {
        KeystoneTransaction txn    = BuildTxn();
        CuTransaction result = KeystoneTransactionMapper.Map(txn, CuId, AccountId, MemberId, 0, BatchId, FileName);

        result.CuId.Should().Be(CuId);
        result.AccountId.Should().Be(AccountId);
        result.MemberId.Should().Be(MemberId);
        result.Amount.Should().Be(500m);
        result.Description.Should().Be("Payroll");
        result.BalanceAfter.Should().Be(2_000m);
        result.TransactionDate.Should().Be(new DateTime(2023, 10, 15, 0, 0, 0, DateTimeKind.Utc));
        result.IsSyntheticKey.Should().BeTrue();
        result.IngestionBatchId.Should().Be(BatchId);
        result.SourceFileName.Should().Be(FileName);
    }

    // ── Tran code → TransactionType ───────────────────────────────────────────

    [Theory]
    [InlineData(7001, "DirectDeposit")]
    [InlineData(5001, "LoanPayment")]
    [InlineData(3001, "DebitCard")]
    [InlineData(6001, "ATMWithdrawal")]
    [InlineData(6002, "ATMDeposit")]
    [InlineData(2001, "Check")]
    [InlineData(4001, "Transfer")]
    [InlineData(4002, "Transfer")]
    [InlineData(9001, "Fee")]
    [InlineData(9002, "WireTransfer")]
    [InlineData(1001, "Interest")]
    [InlineData(8001, "MobileDeposit")]
    [InlineData(9999, "Other")]   // unknown code
    public void Map_TranCode_MapsToTransactionType(int tranCode, string expected)
    {
        KeystoneTransaction txn    = BuildTxn(tranCode: tranCode);
        CuTransaction result = KeystoneTransactionMapper.Map(txn, CuId, AccountId, MemberId, 0, BatchId, FileName);
        result.TransactionType.Should().Be(expected);
    }

    // ── Deterministic ID ──────────────────────────────────────────────────────

    [Fact]
    public void Map_TransactionId_IsDeterministic_ForSameInputs()
    {
        KeystoneTransaction txn = BuildTxn();
        string id1 = KeystoneTransactionMapper.Map(txn, CuId, AccountId, MemberId, 0, BatchId, FileName).TransactionId;
        string id2 = KeystoneTransactionMapper.Map(txn, CuId, AccountId, MemberId, 0, BatchId, FileName).TransactionId;

        id1.Should().Be(id2);
    }

    [Fact]
    public void Map_TransactionId_DiffersForDifferentSequenceNo()
    {
        KeystoneTransaction txn = BuildTxn();
        string id0 = KeystoneTransactionMapper.Map(txn, CuId, AccountId, MemberId, 0, BatchId, FileName).TransactionId;
        string id1 = KeystoneTransactionMapper.Map(txn, CuId, AccountId, MemberId, 1, BatchId, FileName).TransactionId;

        id0.Should().NotBe(id1);
    }

    [Fact]
    public void Map_TransactionId_Is24HexChars()
    {
        KeystoneTransaction txn    = BuildTxn();
        CuTransaction result = KeystoneTransactionMapper.Map(txn, CuId, AccountId, MemberId, 0, BatchId, FileName);
        result.TransactionId.Should().HaveLength(24)
            .And.MatchRegex("^[0-9A-F]+$");
    }

    // ── Date parsing ──────────────────────────────────────────────────────────

    [Fact]
    public void Map_ValidPostedDate_ParsedCorrectly()
    {
        KeystoneTransaction txn    = BuildTxn(postedDate: "20220701");
        CuTransaction result = KeystoneTransactionMapper.Map(txn, CuId, AccountId, MemberId, 0, BatchId, FileName);
        result.TransactionDate.Should().Be(new DateTime(2022, 7, 1, 0, 0, 0, DateTimeKind.Utc));
    }

    [Theory]
    [InlineData("2022-07-01")]  // wrong format — length != 8, throws FormatException
    [InlineData("BADDATE")]     // non-numeric — int.TryParse fails, throws FormatException
    public void Map_InvalidPostedDate_ThrowsFormatException(string badDate)
    {
        KeystoneTransaction txn = BuildTxn(postedDate: badDate);
        Action act = () => KeystoneTransactionMapper.Map(txn, CuId, AccountId, MemberId, 0, BatchId, FileName);
        act.Should().Throw<FormatException>()
            .WithMessage("*posted_date*");
    }

    [Fact]
    public void Map_ReversedPostedDate_ThrowsArgumentOutOfRangeException()
    {
        // "07012022" parses as year=701, month=20, day=22 — DateOnly ctor throws
        KeystoneTransaction txn = BuildTxn(postedDate: "07012022");
        Action act = () => KeystoneTransactionMapper.Map(txn, CuId, AccountId, MemberId, 0, BatchId, FileName);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
