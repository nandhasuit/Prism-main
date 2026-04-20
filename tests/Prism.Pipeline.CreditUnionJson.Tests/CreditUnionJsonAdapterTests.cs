using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Prism.Pipeline.Core.Contracts;
using Prism.Pipeline.Core.Models;
using Prism.Pipeline.CreditUnionJson.Configuration;

namespace Prism.Pipeline.CreditUnionJson.Tests;

/// <summary>
/// Integration-style tests for <see cref="CreditUnionJsonPipeline"/>.
/// Uses an in-memory <see cref="IFileStreamProvider"/> so no disk I/O is needed
/// (Dependency Inversion Principle).
/// </summary>
public sealed class CreditUnionJsonPipelineTests
{
    // ── Helpers ───────────────────────────────────────────────────────────────

    private static CreditUnionJsonPipeline BuildPipeline(IFileStreamProvider streamProvider)
    {
        IOptions<CreditUnionJsonOptions> options = Options.Create(new CreditUnionJsonOptions());
        NullLogger<CreditUnionJsonPipeline> logger  = NullLogger<CreditUnionJsonPipeline>.Instance;
        return new CreditUnionJsonPipeline(options, logger, streamProvider);
    }

    /// <summary>Creates a fake IFileStreamProvider that returns the given JSON string.</summary>
    private static IFileStreamProvider FakeProvider(string json)
    {
        Mock<IFileStreamProvider> mock = new Mock<IFileStreamProvider>();
        mock.Setup(p => p.OpenRead(It.IsAny<string>()))
            .Returns(() => new MemoryStream(Encoding.UTF8.GetBytes(json)));
        return mock.Object;
    }

    private const string ValidExportJson = """
        {
          "export_metadata": {
            "cu_id": "CU001",
            "cu_name": "Test Credit Union",
            "system": "Keystone",
            "export_type": "full",
            "export_timestamp": "2024-01-15T00:00:00Z",
            "record_count": 2,
            "includes_transactions": true,
            "transaction_window_days": 30
          },
          "members": [
            {
              "member_key": "M001",
              "status": "A",
              "membership_since": "2010-01-01",
              "personal": {
                "legal_name": "Alice Smith",
                "dob": "01/20/1980",
                "credit_score": 750
              },
              "contact": {
                "addresses": [
                  { "type": "primary", "street": "1 Oak Ave", "city": "Madison", "state": "WI", "zip": "53703" }
                ],
                "phones": []
              },
              "shares": [
                {
                  "share_id": "SH01",
                  "share_type": "S0",
                  "status": "A",
                  "balance": 5000.00,
                  "available_balance": 4900.00,
                  "dividend_rate": 0.005,
                  "opened": "2010-01-01",
                  "transactions": [
                    {
                      "posted_date": "20240110",
                      "amount": 200.00,
                      "tran_code": 7001,
                      "description": "Payroll",
                      "balance_after": 5000.00
                    }
                  ]
                }
              ],
              "loans": [
                {
                  "loan_id": "LN001",
                  "loan_type": "VH",
                  "purpose": "purchase",
                  "origination_dt": "06/01/2022",
                  "original_amount": 20000.00,
                  "current_balance": 15000.00,
                  "rate": 5.99,
                  "term_months": 60,
                  "payment_amount": 380.00,
                  "dpd_bucket": "0"
                }
              ],
              "joint_owners": []
            },
            {
              "member_key": "M002",
              "status": "I",
              "membership_since": "2015-06-01",
              "personal": {
                "legal_name": "Bob Jones",
                "dob": "03/12/1975",
                "credit_score": 680
              },
              "contact": { "addresses": [], "phones": [] },
              "shares": [],
              "loans": [],
              "joint_owners": []
            }
          ]
        }
        """;

    // ── Tests ─────────────────────────────────────────────────────────────────

    [Fact]
    public async Task ProcessFileAsync_ValidExport_ReturnsMappedMembers()
    {
        CreditUnionJsonPipeline pipeline = BuildPipeline(FakeProvider(ValidExportJson));

        CanonicalPipelineResult result = await pipeline.ProcessFileAsync("fake.json");

        result.IsSuccess.Should().BeTrue();
        result.Members.Should().HaveCount(2);
        result.Members[0].MemberId.Should().Be("M001");
        result.Members[0].FirstName.Should().Be("Alice");
        result.Members[0].LastName.Should().Be("Smith");
        result.Members[1].MemberId.Should().Be("M002");
        result.Members[1].MemberStatus.Should().Be("Inactive");
    }

    [Fact]
    public async Task ProcessFileAsync_ValidExport_MapsAccountsAndLoans()
    {
        CreditUnionJsonPipeline pipeline = BuildPipeline(FakeProvider(ValidExportJson));

        CanonicalPipelineResult result = await pipeline.ProcessFileAsync("fake.json");

        result.Accounts.Should().HaveCount(1);
        result.Accounts[0].MemberId.Should().Be("M001");
        result.Loans.Should().HaveCount(1);
        result.Loans[0].LoanId.Should().Be("LN001");
        result.Loans[0].LoanType.Should().Be("Auto");
    }

    [Fact]
    public async Task ProcessFileAsync_ValidExport_MapsTransactions()
    {
        CreditUnionJsonPipeline pipeline = BuildPipeline(FakeProvider(ValidExportJson));

        CanonicalPipelineResult result = await pipeline.ProcessFileAsync("fake.json");

        result.Transactions.Should().HaveCount(1);
        result.Transactions[0].TransactionType.Should().Be("DirectDeposit");
        result.Transactions[0].Amount.Should().Be(200m);
    }

    [Fact]
    public async Task ProcessFileAsync_ValidExport_BuildsBatchAndRegistry()
    {
        CreditUnionJsonPipeline pipeline = BuildPipeline(FakeProvider(ValidExportJson));

        CanonicalPipelineResult result = await pipeline.ProcessFileAsync("fake.json");

        result.Batch.CuId.Should().Be(CreditUnionJsonPipeline.Id);
        result.Batch.RowsRead.Should().Be(2);
        result.Registry.CuId.Should().Be(CreditUnionJsonPipeline.Id);
        result.Registry.CuName.Should().Be("Test Credit Union");
    }

    [Fact]
    public async Task ProcessFileAsync_EmptyMemberList_ReturnsSuccessWithZeroCounts()
    {
        const string emptyJson = """
            {
              "export_metadata": {
                "cu_id": "CU002", "cu_name": "Empty CU", "system": "Keystone",
                "export_type": "full", "export_timestamp": "2024-01-01T00:00:00Z",
                "record_count": 0, "includes_transactions": false, "transaction_window_days": 0
              },
              "members": []
            }
            """;

        CreditUnionJsonPipeline pipeline = BuildPipeline(FakeProvider(emptyJson));
        CanonicalPipelineResult result  = await pipeline.ProcessFileAsync("empty.json");

        result.IsSuccess.Should().BeTrue();
        result.Members.Should().BeEmpty();
        result.Accounts.Should().BeEmpty();
        result.Loans.Should().BeEmpty();
        result.Transactions.Should().BeEmpty();
        result.Errors.Should().BeEmpty();
    }

    [Fact]
    public async Task ProcessFileAsync_MemberWithInvalidDob_ReturnsPartialResultWithError()
    {
        const string badMemberJson = """
            {
              "export_metadata": {
                "cu_id": "CU003", "cu_name": "Bad DOB CU", "system": "Keystone",
                "export_type": "full", "export_timestamp": "2024-01-01T00:00:00Z",
                "record_count": 1, "includes_transactions": false, "transaction_window_days": 0
              },
              "members": [
                {
                  "member_key": "MBAD",
                  "status": "A",
                  "personal": { "legal_name": "Bad Member", "dob": "INVALID_DATE" },
                  "contact": { "addresses": [], "phones": [] },
                  "shares": [],
                  "loans": [],
                  "joint_owners": []
                }
              ]
            }
            """;

        CreditUnionJsonPipeline pipeline = BuildPipeline(FakeProvider(badMemberJson));
        CanonicalPipelineResult result  = await pipeline.ProcessFileAsync("bad.json");

        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().HaveCount(1);
        result.Errors[0].RowIndex.Should().Be(0);
        result.Members.Should().BeEmpty();
    }

    [Fact]
    public async Task ProcessFileAsync_JointOwners_CreatesOneRecordPerMemberPerShare()
    {
        const string jointOwnerJson = """
            {
              "export_metadata": {
                "cu_id": "CU004", "cu_name": "JO CU", "system": "Keystone",
                "export_type": "full", "export_timestamp": "2024-01-01T00:00:00Z",
                "record_count": 1, "includes_transactions": false, "transaction_window_days": 0
              },
              "members": [
                {
                  "member_key": "MPRIM",
                  "status": "A",
                  "personal": { "legal_name": "Primary Member", "dob": "01/01/1980" },
                  "contact": { "addresses": [], "phones": [] },
                  "shares": [
                    { "share_id": "SH01", "share_type": "S0", "status": "A",
                      "balance": 1000.0, "available_balance": 1000.0, "dividend_rate": 0, "transactions": [] },
                    { "share_id": "SH02", "share_type": "DFT", "status": "A",
                      "balance": 500.0, "available_balance": 500.0, "dividend_rate": 0, "transactions": [] }
                  ],
                  "loans": [],
                  "joint_owners": ["MJOINT1", "MJOINT2"]
                }
              ]
            }
            """;

        CreditUnionJsonPipeline pipeline = BuildPipeline(FakeProvider(jointOwnerJson));
        CanonicalPipelineResult result  = await pipeline.ProcessFileAsync("jo.json");

        // 2 joint owners × 2 shares = 4 joint owner records
        result.JointOwners.Should().HaveCount(4);
        result.JointOwners.Select(j => j.PrimaryMemberId).Distinct().Should().ContainSingle("MPRIM");
    }

    [Fact]
    public void CreditUnionId_ReturnsCorrectId()
    {
        CreditUnionJsonPipeline pipeline = BuildPipeline(FakeProvider("{}"));
        pipeline.CreditUnionId.Should().Be(CreditUnionJsonPipeline.Id);
    }
}
