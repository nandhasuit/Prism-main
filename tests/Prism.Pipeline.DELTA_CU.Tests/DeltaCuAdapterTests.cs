using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Prism.Pipeline.Core.Contracts;
using Prism.Pipeline.Core.Models;
using Prism.Pipeline.Core.Models.Canonical;
using Prism.Pipeline.DELTA_CU.Configuration;

namespace Prism.Pipeline.DELTA_CU.Tests;

/// <summary>
/// Integration-style tests for <see cref="DeltaCuPipeline"/>.
/// Inline-JSON tests use a fake <see cref="IFileStreamProvider"/> (no disk I/O).
/// Count-assertion tests use the real sample file via <see cref="Prism.Pipeline.Core.IO.PhysicalFileStreamProvider"/>.
/// </summary>
public sealed class DeltaCuPipelineTests
{
    // ── Sample file path ──────────────────────────────────────────────────────

    private static readonly string SampleFilePath = Path.Combine(
        AppContext.BaseDirectory,
        "..", "..", "..", "..", "..",
        "sample-data", "Delta_CU", "symxchange_delta_export_5k.json");

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static DeltaCuPipeline BuildPipeline(IFileStreamProvider streamProvider)
    {
        IOptions<DeltaCuOptions> options = Options.Create(new DeltaCuOptions());
        NullLogger<DeltaCuPipeline> logger = NullLogger<DeltaCuPipeline>.Instance;
        return new DeltaCuPipeline(options, logger, streamProvider);
    }

    private static DeltaCuPipeline BuildPipelineWithRealFs()
    {
        IOptions<DeltaCuOptions> options = Options.Create(new DeltaCuOptions());
        NullLogger<DeltaCuPipeline> logger = NullLogger<DeltaCuPipeline>.Instance;
        var provider = new Prism.Pipeline.Core.IO.PhysicalFileStreamProvider();
        return new DeltaCuPipeline(options, logger, provider);
    }

    private static IFileStreamProvider FakeProvider(string json)
    {
        Mock<IFileStreamProvider> mock = new Mock<IFileStreamProvider>();
        mock.Setup(p => p.OpenRead(It.IsAny<string>()))
            .Returns(() => new MemoryStream(Encoding.UTF8.GetBytes(json)));
        return mock.Object;
    }

    // ── Minimal valid export JSON ─────────────────────────────────────────────

    private const string SingleMemberExportJson = """
        {
          "export_metadata": {
            "cu_id": "ALPHA-CU-001",
            "cu_name": "Delta Community Credit Union",
            "system": "SymXchange",
            "export_type": "full",
            "export_timestamp": "2026-02-26T00:00:00Z",
            "record_count": 1,
            "includes_transactions": true,
            "transaction_window_days": 90
          },
          "members": [
            {
              "AccountNumber": "10001",
              "OpenDate": "2015-03-15",
              "MemberStatus": "Active",
              "Names": [
                {
                  "Locator": 1,
                  "Type": 0,
                  "First": "Janet",
                  "Last": "Rivera",
                  "BirthDate": "1982-07-04",
                  "Street": "100 Oak St",
                  "City": "Atlanta",
                  "State": "GA",
                  "ZipCode": "30301",
                  "HomePhone": "404-555-0100",
                  "MobilePhone": "404-555-0199",
                  "Email": "janet.rivera@example.com",
                  "CreditScore": 740
                }
              ],
              "Shares": [
                {
                  "Id": 1,
                  "ShareCode": 0,
                  "Description": "Regular Share",
                  "OpenDate": "2015-03-15",
                  "Balance": 3500.00,
                  "AvailableBalance": 3400.00,
                  "DividendRate": 0.0045,
                  "Status": "Active",
                  "Transactions": [
                    {
                      "SequenceNumber": 1,
                      "TransactionPostDate": "2026-02-10T09:00:00",
                      "Amount": 500.00,
                      "TransactionType": "DD",
                      "Comment": "Payroll",
                      "DeviceType": "Online",
                      "Balance": 3500.00
                    }
                  ]
                }
              ],
              "Loans": [
                {
                  "Id": 1,
                  "Type": 1,
                  "OriginalDate": "2023-06-01",
                  "OriginalAmount": 18000.00,
                  "Balance": 14000.00,
                  "InterestRate": 7.99,
                  "Term": 60,
                  "DueDate": "2026-03-01",
                  "PaymentDue": 365.00,
                  "DaysDelinquent": 0,
                  "LoanChannel": "Branch",
                  "Collateral": {
                    "CollateralType": "Vehicle",
                    "CollateralValue": 16000.00
                  }
                }
              ]
            }
          ]
        }
        """;

    private const string EmptyMembersExportJson = """
        {
          "export_metadata": {
            "cu_id": "ALPHA-CU-001",
            "cu_name": "Delta Community Credit Union",
            "system": "SymXchange",
            "export_type": "full",
            "export_timestamp": "2026-01-01T00:00:00Z",
            "record_count": 0,
            "includes_transactions": false,
            "transaction_window_days": 0
          },
          "members": []
        }
        """;

    private const string MemberMissingBirthDateJson = """
        {
          "export_metadata": {
            "cu_id": "ALPHA-CU-001",
            "cu_name": "Delta Community Credit Union",
            "system": "SymXchange",
            "export_type": "full",
            "export_timestamp": "2026-01-01T00:00:00Z",
            "record_count": 1,
            "includes_transactions": false,
            "transaction_window_days": 0
          },
          "members": [
            {
              "AccountNumber": "MBAD",
              "OpenDate": "2020-01-01",
              "MemberStatus": "Active",
              "Names": [
                {
                  "Locator": 1,
                  "Type": 0,
                  "First": "Bad",
                  "Last": "Member",
                  "BirthDate": null
                }
              ],
              "Shares": [],
              "Loans": []
            }
          ]
        }
        """;

    private const string JointOwnerExportJson = """
        {
          "export_metadata": {
            "cu_id": "ALPHA-CU-001",
            "cu_name": "Delta Community Credit Union",
            "system": "SymXchange",
            "export_type": "full",
            "export_timestamp": "2026-01-01T00:00:00Z",
            "record_count": 1,
            "includes_transactions": false,
            "transaction_window_days": 0
          },
          "members": [
            {
              "AccountNumber": "20001",
              "OpenDate": "2018-05-01",
              "MemberStatus": "Active",
              "Names": [
                {
                  "Locator": 1,
                  "Type": 0,
                  "First": "Primary",
                  "Last": "Member",
                  "BirthDate": "1975-01-01"
                },
                {
                  "Locator": 2,
                  "Type": 1,
                  "First": "Joint",
                  "Last": "OwnerOne",
                  "BirthDate": "1977-06-15"
                },
                {
                  "Locator": 3,
                  "Type": 1,
                  "First": "Joint",
                  "Last": "OwnerTwo",
                  "BirthDate": "1980-11-20"
                }
              ],
              "Shares": [
                {
                  "Id": 1,
                  "ShareCode": 0,
                  "OpenDate": "2018-05-01",
                  "Balance": 2000.00,
                  "AvailableBalance": 1900.00,
                  "DividendRate": 0.002,
                  "Status": "Active",
                  "Transactions": []
                },
                {
                  "Id": 2,
                  "ShareCode": 1,
                  "OpenDate": "2018-05-01",
                  "Balance": 500.00,
                  "AvailableBalance": 500.00,
                  "DividendRate": 0.0,
                  "Status": "Active",
                  "Transactions": []
                }
              ],
              "Loans": []
            }
          ]
        }
        """;

    // ── Tests ─────────────────────────────────────────────────────────────────

    [Fact]
    public void Should_ReturnCreditUnionId_When_PropertyAccessed()
    {
        DeltaCuPipeline pipeline = BuildPipeline(FakeProvider("{}"));
        pipeline.CreditUnionId.Should().Be("DELTA_CU");
        pipeline.CreditUnionId.Should().Be(DeltaCuPipeline.Id);
    }

    [Fact]
    public async Task Should_MapAllMembers_When_ValidFileProcessed()
    {
        DeltaCuPipeline pipeline = BuildPipelineWithRealFs();
        string resolvedPath = Path.GetFullPath(SampleFilePath);

        CanonicalPipelineResult result = await pipeline.ProcessFileAsync(resolvedPath);

        result.Members.Should().HaveCount(5000);
    }

    [Fact]
    public async Task Should_MapAllShares_When_ValidFileProcessed()
    {
        DeltaCuPipeline pipeline = BuildPipelineWithRealFs();
        string resolvedPath = Path.GetFullPath(SampleFilePath);

        CanonicalPipelineResult result = await pipeline.ProcessFileAsync(resolvedPath);

        result.Accounts.Should().HaveCount(9071);
    }

    [Fact]
    public async Task Should_MapAllLoans_When_ValidFileProcessed()
    {
        DeltaCuPipeline pipeline = BuildPipelineWithRealFs();
        string resolvedPath = Path.GetFullPath(SampleFilePath);

        CanonicalPipelineResult result = await pipeline.ProcessFileAsync(resolvedPath);

        result.Loans.Should().HaveCount(5161);
    }

    [Fact]
    public async Task Should_MapAllTransactions_When_ValidFileProcessed()
    {
        DeltaCuPipeline pipeline = BuildPipelineWithRealFs();
        string resolvedPath = Path.GetFullPath(SampleFilePath);

        CanonicalPipelineResult result = await pipeline.ProcessFileAsync(resolvedPath);

        result.Transactions.Should().HaveCount(31942);
    }

    [Fact]
    public async Task Should_SetCorrectCuId_When_MappingEntities()
    {
        DeltaCuPipeline pipeline = BuildPipeline(FakeProvider(SingleMemberExportJson));

        CanonicalPipelineResult result = await pipeline.ProcessFileAsync("fake.json");

        result.Members.Should().AllSatisfy(m => m.CuId.Should().Be("DELTA_CU"));
        result.Accounts.Should().AllSatisfy(a => a.CuId.Should().Be("DELTA_CU"));
        result.Loans.Should().AllSatisfy(l => l.CuId.Should().Be("DELTA_CU"));
        result.Transactions.Should().AllSatisfy(t => t.CuId.Should().Be("DELTA_CU"));
    }

    [Fact]
    public async Task Should_SetIsSyntheticKeyTrue_When_MappingAccounts()
    {
        DeltaCuPipeline pipeline = BuildPipeline(FakeProvider(SingleMemberExportJson));

        CanonicalPipelineResult result = await pipeline.ProcessFileAsync("fake.json");

        result.Accounts.Should().NotBeEmpty();
        result.Accounts.Should().AllSatisfy(a => a.IsSyntheticKey.Should().BeTrue());
    }

    [Fact]
    public async Task Should_SetIsSyntheticKeyTrue_When_MappingTransactions()
    {
        DeltaCuPipeline pipeline = BuildPipeline(FakeProvider(SingleMemberExportJson));

        CanonicalPipelineResult result = await pipeline.ProcessFileAsync("fake.json");

        result.Transactions.Should().NotBeEmpty();
        result.Transactions.Should().AllSatisfy(t => t.IsSyntheticKey.Should().BeTrue());
    }

    [Fact]
    public async Task Should_GenerateDeterministicTransactionId_When_SameInputRepeated()
    {
        string resolvedPath = Path.GetFullPath(SampleFilePath);
        DeltaCuPipeline pipelineRun1 = BuildPipelineWithRealFs();
        DeltaCuPipeline pipelineRun2 = BuildPipelineWithRealFs();

        CanonicalPipelineResult result1 = await pipelineRun1.ProcessFileAsync(resolvedPath);
        CanonicalPipelineResult result2 = await pipelineRun2.ProcessFileAsync(resolvedPath);

        IEnumerable<string> ids1 = result1.Transactions.Select(t => t.TransactionId).OrderBy(id => id);
        IEnumerable<string> ids2 = result2.Transactions.Select(t => t.TransactionId).OrderBy(id => id);

        ids1.Should().BeEquivalentTo(ids2);
    }

    [Fact]
    public async Task Should_ReturnSuccessResult_When_NoErrors()
    {
        DeltaCuPipeline pipeline = BuildPipeline(FakeProvider(SingleMemberExportJson));

        CanonicalPipelineResult result = await pipeline.ProcessFileAsync("fake.json");

        result.IsSuccess.Should().BeTrue();
        result.Errors.Should().BeEmpty();
        result.Batch.Status.Should().Be(BatchStatus.Succeeded);
    }

    [Fact]
    public async Task Should_IgnoreExportMetadataCuId_When_MetadataContainsWrongCuId()
    {
        // export_metadata.cu_id is "ALPHA-CU-001" (stale test data).
        // All canonical entities must carry "DELTA_CU", the hard-coded constant.
        DeltaCuPipeline pipeline = BuildPipeline(FakeProvider(SingleMemberExportJson));

        CanonicalPipelineResult result = await pipeline.ProcessFileAsync("fake.json");

        result.Members.Should().AllSatisfy(m => m.CuId.Should().Be("DELTA_CU"));
        result.Accounts.Should().AllSatisfy(a => a.CuId.Should().Be("DELTA_CU"));
        result.Loans.Should().AllSatisfy(l => l.CuId.Should().Be("DELTA_CU"));
        result.Transactions.Should().AllSatisfy(t => t.CuId.Should().Be("DELTA_CU"));
        result.Batch.CuId.Should().Be("DELTA_CU");
        result.Registry.CuId.Should().Be("DELTA_CU");
    }

    [Fact]
    public async Task Should_ReturnSuccessWithZeroCounts_When_EmptyMemberList()
    {
        DeltaCuPipeline pipeline = BuildPipeline(FakeProvider(EmptyMembersExportJson));

        CanonicalPipelineResult result = await pipeline.ProcessFileAsync("empty.json");

        result.IsSuccess.Should().BeTrue();
        result.Members.Should().BeEmpty();
        result.Accounts.Should().BeEmpty();
        result.Loans.Should().BeEmpty();
        result.Transactions.Should().BeEmpty();
        result.Errors.Should().BeEmpty();
    }

    [Fact]
    public async Task Should_ReturnPartialResult_When_MemberHasMissingBirthDate()
    {
        DeltaCuPipeline pipeline = BuildPipeline(FakeProvider(MemberMissingBirthDateJson));

        CanonicalPipelineResult result = await pipeline.ProcessFileAsync("bad.json");

        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().HaveCount(1);
        result.Errors[0].RowIndex.Should().Be(0);
        result.Members.Should().BeEmpty();
    }

    [Fact]
    public async Task Should_CreateJointOwnerRecords_When_JointOwnersPresent()
    {
        // 2 joint names × 2 shares = 4 joint owner records
        DeltaCuPipeline pipeline = BuildPipeline(FakeProvider(JointOwnerExportJson));

        CanonicalPipelineResult result = await pipeline.ProcessFileAsync("jo.json");

        result.JointOwners.Should().HaveCount(4);
        result.JointOwners.Should().AllSatisfy(jo => jo.PrimaryMemberId.Should().Be("20001"));
        result.JointOwners.Should().AllSatisfy(jo => jo.CuId.Should().Be("DELTA_CU"));
    }

    [Fact]
    public async Task Should_BuildBatchAndRegistry_When_ValidFileProvided()
    {
        DeltaCuPipeline pipeline = BuildPipeline(FakeProvider(SingleMemberExportJson));

        CanonicalPipelineResult result = await pipeline.ProcessFileAsync("fake.json");

        result.Batch.CuId.Should().Be(DeltaCuPipeline.Id);
        result.Batch.RowsRead.Should().Be(1);
        result.Batch.RowsLoaded.Should().Be(1);
        result.Batch.RowsFailed.Should().Be(0);
        result.Registry.CuId.Should().Be(DeltaCuPipeline.Id);
        result.Registry.CuName.Should().Be("Delta Community Credit Union");
        result.Registry.CoreBankingSystem.Should().Be("SymXchange");
    }
}
