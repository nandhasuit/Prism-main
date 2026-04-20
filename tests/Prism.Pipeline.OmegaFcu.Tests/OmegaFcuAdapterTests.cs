using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Prism.Pipeline.Core.Contracts;
using Prism.Pipeline.Core.Models;
using Prism.Pipeline.Core.Models.Canonical;
using Prism.Pipeline.OmegaFcu.Configuration;

namespace Prism.Pipeline.OmegaFcu.Tests;

/// <summary>
/// Integration-style tests for <see cref="OmegaFcuPipeline"/>.
/// Uses an in-memory <see cref="IFileStreamProvider"/> so no disk I/O is needed
/// for unit tests. The full-file integration test uses the real sample file.
/// </summary>
public sealed class OmegaFcuPipelineTests
{
    // ── Helpers ───────────────────────────────────────────────────────────────

    private static OmegaFcuPipeline BuildPipeline(IFileStreamProvider streamProvider)
    {
        IOptions<OmegaFcuOptions> options = Options.Create(new OmegaFcuOptions());
        NullLogger<OmegaFcuPipeline> logger = NullLogger<OmegaFcuPipeline>.Instance;
        return new OmegaFcuPipeline(options, logger, streamProvider);
    }

    private static IFileStreamProvider FakeProvider(string json)
    {
        Mock<IFileStreamProvider> mock = new Mock<IFileStreamProvider>();
        mock.Setup(p => p.OpenRead(It.IsAny<string>()))
            .Returns(() => new MemoryStream(Encoding.UTF8.GetBytes(json)));
        return mock.Object;
    }

    // ── Inline sample data ────────────────────────────────────────────────────

    private const string ValidExportJson = """
        {
          "export_metadata": {
            "cu_id": "OMEGA_FCU",
            "cu_name": "Omega Federal Credit Union",
            "system": "Jack Henry Symitar SymXchange",
            "export_type": "full",
            "export_timestamp": "2024-01-15T00:00:00Z",
            "record_count": 2,
            "includes_transactions": true,
            "transaction_window_days": 30
          },
          "members": [
            {
              "AccountNumber": "10001",
              "OpenDate": "2010-03-15",
              "MemberStatus": "Active",
              "Names": [
                {
                  "Locator": 1,
                  "Type": 0,
                  "First": "Alice",
                  "Last": "Morgan",
                  "ShortName": "MORGAN A",
                  "BirthDate": "1980-05-12",
                  "TaxIdMasked": "XXX-XX-1234",
                  "Street": "100 Oak Ave",
                  "City": "Portland",
                  "State": "OR",
                  "ZipCode": "97201",
                  "HomePhone": "503-555-0100",
                  "Email": "alice@example.com",
                  "CreditScore": 740,
                  "Income": 85000.00
                }
              ],
              "Shares": [
                {
                  "Id": 10,
                  "ShareCode": 0,
                  "Description": "Regular Share",
                  "OpenDate": "2010-03-15",
                  "Balance": 3500.00,
                  "AvailableBalance": 3400.00,
                  "DividendRate": 0.005,
                  "Status": "Active",
                  "Transactions": [
                    {
                      "SequenceNumber": 1,
                      "TransactionPostDate": "2024-01-10T00:00:00",
                      "Amount": 1200.00,
                      "TransactionType": "DD",
                      "Comment": "Payroll direct deposit",
                      "DeviceType": "ACH",
                      "Balance": 3500.00
                    }
                  ]
                }
              ],
              "Loans": [
                {
                  "Id": 1,
                  "Type": 1,
                  "Description": "Auto Loan",
                  "OriginalDate": "2022-06-01",
                  "OriginalAmount": 22000.00,
                  "Balance": 17500.00,
                  "InterestRate": 5.99,
                  "Term": 60,
                  "DueDate": "2024-02-01",
                  "PaymentDue": 425.00,
                  "DaysDelinquent": 0,
                  "Purpose": "Purchase",
                  "LoanChannel": "Branch",
                  "DecisionOutcome": "Approved",
                  "DebtToIncomeRatio": 0.32
                }
              ]
            },
            {
              "AccountNumber": "10002",
              "OpenDate": "2015-07-20",
              "MemberStatus": "Inactive",
              "Names": [
                {
                  "Locator": 2,
                  "Type": 0,
                  "First": "Bob",
                  "Last": "Chen",
                  "ShortName": "CHEN B",
                  "BirthDate": "1975-11-30",
                  "TaxIdMasked": "XXX-XX-5678",
                  "Street": "200 Pine St",
                  "City": "Seattle",
                  "State": "WA",
                  "ZipCode": "98101"
                }
              ],
              "Shares": [],
              "Loans": []
            }
          ]
        }
        """;

    private const string EmptyExportJson = """
        {
          "export_metadata": {
            "cu_id": "OMEGA_FCU",
            "cu_name": "Omega Federal Credit Union",
            "system": "Jack Henry Symitar SymXchange",
            "export_type": "full",
            "export_timestamp": "2024-01-01T00:00:00Z",
            "record_count": 0,
            "includes_transactions": false,
            "transaction_window_days": 0
          },
          "members": []
        }
        """;

    private const string BadDobExportJson = """
        {
          "export_metadata": {
            "cu_id": "OMEGA_FCU",
            "cu_name": "Omega Federal Credit Union",
            "system": "Jack Henry Symitar SymXchange",
            "export_type": "full",
            "export_timestamp": "2024-01-01T00:00:00Z",
            "record_count": 1,
            "includes_transactions": false,
            "transaction_window_days": 0
          },
          "members": [
            {
              "AccountNumber": "BAD001",
              "OpenDate": "2020-01-01",
              "MemberStatus": "Active",
              "Names": [
                {
                  "Locator": 1,
                  "Type": 0,
                  "First": "Bad",
                  "Last": "Member",
                  "ShortName": "BAD M",
                  "BirthDate": "NOT_A_DATE",
                  "TaxIdMasked": "XXX-XX-0000",
                  "Street": "1 Error Lane",
                  "City": "Nowhere",
                  "State": "XX",
                  "ZipCode": "00000"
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
            "cu_id": "OMEGA_FCU",
            "cu_name": "Omega Federal Credit Union",
            "system": "Jack Henry Symitar SymXchange",
            "export_type": "full",
            "export_timestamp": "2024-01-01T00:00:00Z",
            "record_count": 1,
            "includes_transactions": false,
            "transaction_window_days": 0
          },
          "members": [
            {
              "AccountNumber": "20001",
              "OpenDate": "2012-04-01",
              "MemberStatus": "Active",
              "Names": [
                {
                  "Locator": 1,
                  "Type": 0,
                  "First": "Primary",
                  "Last": "Owner",
                  "ShortName": "OWNER P",
                  "BirthDate": "1978-03-20",
                  "TaxIdMasked": "XXX-XX-1111",
                  "Street": "300 Elm St",
                  "City": "Denver",
                  "State": "CO",
                  "ZipCode": "80201"
                },
                {
                  "Locator": 2,
                  "Type": 1,
                  "First": "Joint",
                  "Last": "OwnerOne",
                  "ShortName": "OWNERONE J",
                  "BirthDate": "1980-06-15",
                  "TaxIdMasked": "XXX-XX-2222",
                  "Street": "300 Elm St",
                  "City": "Denver",
                  "State": "CO",
                  "ZipCode": "80201"
                },
                {
                  "Locator": 3,
                  "Type": 1,
                  "First": "Joint",
                  "Last": "OwnerTwo",
                  "ShortName": "OWNERTWO J",
                  "BirthDate": "1982-09-01",
                  "TaxIdMasked": "XXX-XX-3333",
                  "Street": "300 Elm St",
                  "City": "Denver",
                  "State": "CO",
                  "ZipCode": "80201"
                }
              ],
              "Shares": [
                {
                  "Id": 10,
                  "ShareCode": 0,
                  "Description": "Regular Share",
                  "OpenDate": "2012-04-01",
                  "Balance": 1000.00,
                  "AvailableBalance": 1000.00,
                  "DividendRate": 0.003,
                  "Status": "Active",
                  "Transactions": []
                },
                {
                  "Id": 20,
                  "ShareCode": 1,
                  "Description": "Checking",
                  "OpenDate": "2012-04-01",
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
    public async Task ProcessFileAsync_ValidExport_ReturnsMappedMembers()
    {
        OmegaFcuPipeline pipeline = BuildPipeline(FakeProvider(ValidExportJson));

        CanonicalPipelineResult result = await pipeline.ProcessFileAsync("fake.json");

        result.IsSuccess.Should().BeTrue();
        result.Members.Should().HaveCount(2);
        result.Members[0].MemberId.Should().Be("10001");
        result.Members[0].FirstName.Should().Be("Alice");
        result.Members[0].LastName.Should().Be("Morgan");
        result.Members[1].MemberId.Should().Be("10002");
        result.Members[1].MemberStatus.Should().Be("Inactive");
    }

    [Fact]
    public async Task ProcessFileAsync_ValidExport_MapsAccountsAndLoans()
    {
        OmegaFcuPipeline pipeline = BuildPipeline(FakeProvider(ValidExportJson));

        CanonicalPipelineResult result = await pipeline.ProcessFileAsync("fake.json");

        result.Accounts.Should().HaveCount(1);
        result.Accounts[0].MemberId.Should().Be("10001");
        result.Accounts[0].AccountId.Should().Be("OMEGA_FCU-10001-10");
        result.Loans.Should().HaveCount(1);
        result.Loans[0].LoanId.Should().Be("OMEGA_FCU-10001-L1");
        result.Loans[0].LoanType.Should().Be("Auto");
    }

    [Fact]
    public async Task ProcessFileAsync_ValidExport_MapsTransactions()
    {
        OmegaFcuPipeline pipeline = BuildPipeline(FakeProvider(ValidExportJson));

        CanonicalPipelineResult result = await pipeline.ProcessFileAsync("fake.json");

        result.Transactions.Should().HaveCount(1);
        result.Transactions[0].TransactionType.Should().Be("DirectDeposit");
        result.Transactions[0].Amount.Should().Be(1200m);
        result.Transactions[0].MemberId.Should().Be("10001");
    }

    [Fact]
    public async Task ProcessFileAsync_ValidExport_BuildsBatchAndRegistry()
    {
        OmegaFcuPipeline pipeline = BuildPipeline(FakeProvider(ValidExportJson));

        CanonicalPipelineResult result = await pipeline.ProcessFileAsync("fake.json");

        result.Batch.CuId.Should().Be(OmegaFcuPipeline.Id);
        result.Batch.RowsRead.Should().Be(2);
        result.Registry.CuId.Should().Be(OmegaFcuPipeline.Id);
        result.Registry.SourceBlobPath.Should().Be("OMEGA_FCU/");
        result.Registry.SourceFileFormat.Should().Be("json");
    }

    [Fact]
    public async Task ProcessFileAsync_EmptyMemberList_ReturnsSuccessWithZeroCounts()
    {
        OmegaFcuPipeline pipeline = BuildPipeline(FakeProvider(EmptyExportJson));

        CanonicalPipelineResult result = await pipeline.ProcessFileAsync("empty.json");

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
        OmegaFcuPipeline pipeline = BuildPipeline(FakeProvider(BadDobExportJson));

        CanonicalPipelineResult result = await pipeline.ProcessFileAsync("bad.json");

        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().HaveCount(1);
        result.Errors[0].RowIndex.Should().Be(0);
        result.Members.Should().BeEmpty();
    }

    [Fact]
    public async Task ProcessFileAsync_JointOwners_CreatesOneRecordPerJointNamePerShare()
    {
        OmegaFcuPipeline pipeline = BuildPipeline(FakeProvider(JointOwnerExportJson));

        CanonicalPipelineResult result = await pipeline.ProcessFileAsync("jo.json");

        // 2 joint names × 2 shares = 4 joint owner records
        result.JointOwners.Should().HaveCount(4);
        result.JointOwners.Select(j => j.PrimaryMemberId).Distinct().Should().ContainSingle("20001");
    }

    [Fact]
    public void CreditUnionId_ReturnsCorrectId()
    {
        OmegaFcuPipeline pipeline = BuildPipeline(FakeProvider("{}"));

        pipeline.CreditUnionId.Should().Be(OmegaFcuPipeline.Id);
        pipeline.CreditUnionId.Should().Be("OMEGA_FCU");
    }

    [Fact]
    public async Task ProcessFileAsync_ValidExport_BatchHasCorrectRowCounts()
    {
        OmegaFcuPipeline pipeline = BuildPipeline(FakeProvider(ValidExportJson));

        CanonicalPipelineResult result = await pipeline.ProcessFileAsync("fake.json");

        result.Batch.RowsRead.Should().Be(2);
        result.Batch.RowsLoaded.Should().Be(2);
        result.Batch.RowsFailed.Should().Be(0);
        result.Batch.Status.Should().Be(BatchStatus.Succeeded);
    }

    [Fact]
    public async Task ProcessFileAsync_ValidExport_RegistryHasCorrectMetadata()
    {
        OmegaFcuPipeline pipeline = BuildPipeline(FakeProvider(ValidExportJson));

        CanonicalPipelineResult result = await pipeline.ProcessFileAsync("fake.json");

        result.Registry.CuName.Should().Be("Omega Federal Credit Union");
        result.Registry.CoreBankingSystem.Should().Be("Jack Henry Symitar SymXchange");
        result.Registry.OnboardingStatus.Should().Be("Active");
    }

    /// <summary>
    /// Full-file integration test using the real 5 000-member sample.
    /// Reads the actual file from the sample-data directory — not inline JSON.
    /// </summary>
    [Fact]
    public async Task ProcessFileAsync_RealSampleFile_Maps5000Members()
    {
        const string samplePath =
            @"D:\Truestage\Git\Trustage-git\Prism_Pipeline_POC\sample-data\OMEGA_FCU\symxchange_omega_export_5k.json";

        if (!File.Exists(samplePath))
        {
            // Skip gracefully if sample data is not present in this environment
            return;
        }

        using var fileStream = File.OpenRead(samplePath);
        Mock<IFileStreamProvider> mockProvider = new Mock<IFileStreamProvider>();
        mockProvider.Setup(p => p.OpenRead(It.IsAny<string>()))
            .Returns(() => File.OpenRead(samplePath));

        OmegaFcuPipeline pipeline = BuildPipeline(mockProvider.Object);

        CanonicalPipelineResult result = await pipeline.ProcessFileAsync(samplePath);

        result.Batch.CuId.Should().Be("OMEGA_FCU");
        result.Batch.RowsRead.Should().Be(5000);
        result.Members.Should().HaveCount(5000);
        result.Registry.SourceBlobPath.Should().Be("OMEGA_FCU/");
    }
}
