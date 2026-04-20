using Prism.Pipeline.Core.Models.Canonical;
using Prism.Pipeline.CreditUnionJson.Mappers;
using Prism.Pipeline.CreditUnionJson.Models;

namespace Prism.Pipeline.CreditUnionJson.Tests.Mappers;

public sealed class KeystoneMemberMapperTests
{
    private const string CuId    = "TESTCU";
    private const string BatchId = "batch-001";
    private const string FileName = "export.json";

    private static KeystoneMember BuildMember(
        string legalName   = "Jane Anne Doe",
        string dob         = "03/15/1985",
        string status      = "A",
        string? membershipSince = "2010-06-01") => new()
    {
        MemberKey        = "M1001",
        MembershipSince  = membershipSince,
        Status           = status,
        Personal = new KeystonePersonal
        {
            LegalName    = legalName,
            Dob          = dob,
            CreditScore  = 720
        },
        Employment = new KeystoneEmployment
        {
            EmployerName  = "Acme Corp",
            AnnualIncome  = 75_000m
        },
        Contact = new KeystoneContact
        {
            Addresses = new List<KeystoneAddress>
            {
                new() { Type = "primary", Street = "123 Main St", City = "Springfield", State = "IL", Zip = "62701" },
                new() { Type = "mailing", Street = "PO Box 1", City = "Springfield", State = "IL", Zip = "62701" }
            },
            Phones = new List<KeystonePhone>
            {
                new() { Type = "mobile", Number = "555-0100" }
            }
        }
    };

    [Fact]
    public void Map_FullMember_MapsAllFields()
    {
        KeystoneMember src    = BuildMember();
        CuMember result = KeystoneMemberMapper.Map(src, CuId, BatchId, FileName);

        result.CuId.Should().Be(CuId);
        result.MemberId.Should().Be("M1001");
        result.FirstName.Should().Be("Jane");
        result.LastName.Should().Be("Doe");
        result.DateOfBirth.Should().Be(new DateOnly(1985, 3, 15));
        result.Address.Should().Be("123 Main St");
        result.City.Should().Be("Springfield");
        result.State.Should().Be("IL");
        result.ZipCode.Should().Be("62701");
        result.PhoneNumber.Should().Be("555-0100");
        result.MemberStatus.Should().Be(MemberStatus.Active);
        result.CreditScore.Should().Be(720);
        result.Income.Should().Be(75_000m);
        result.Employer.Should().Be("Acme Corp");
        result.IngestionBatchId.Should().Be(BatchId);
        result.SourceFileName.Should().Be(FileName);
        result.SourceSystemId.Should().Be("M1001");
    }

    [Fact]
    public void Map_SingleWordName_BothFirstAndLastSetToWord()
    {
        KeystoneMember src    = BuildMember(legalName: "Madonna");
        CuMember result = KeystoneMemberMapper.Map(src, CuId, BatchId, FileName);

        result.FirstName.Should().Be("Madonna");
        result.LastName.Should().Be("Madonna");
    }

    [Fact]
    public void Map_EmptyName_DefaultsToUnknown()
    {
        // An empty name (no words) should return ("Unknown", "Unknown")
        KeystoneMember src    = BuildMember(legalName: "   ");
        CuMember result = KeystoneMemberMapper.Map(src, CuId, BatchId, FileName);

        result.FirstName.Should().Be("Unknown");
        result.LastName.Should().Be("Unknown");
    }

    [Theory]
    [InlineData("A", "Active")]
    [InlineData("I", "Inactive")]
    [InlineData("D", "Deceased")]
    [InlineData("C", "Closed")]
    [InlineData("S", "Suspended")]
    [InlineData("X", "Active")]   // unknown → Active
    public void Map_StatusCodes_MapsCorrectly(string statusCode, string expected)
    {
        KeystoneMember src    = BuildMember(status: statusCode);
        CuMember result = KeystoneMemberMapper.Map(src, CuId, BatchId, FileName);
        result.MemberStatus.Should().Be(expected);
    }

    [Fact]
    public void Map_PrimaryAddressPrioritized_OverMailing()
    {
        KeystoneMember src = BuildMember(); // has primary + mailing
        CuMember result = KeystoneMemberMapper.Map(src, CuId, BatchId, FileName);
        result.Address.Should().Be("123 Main St");
    }

    [Fact]
    public void Map_NoAddresses_NullAddressFields()
    {
        KeystoneMember src = BuildMember();
        src.Contact.Addresses.Clear();
        CuMember result = KeystoneMemberMapper.Map(src, CuId, BatchId, FileName);

        result.Address.Should().BeNull();
        result.City.Should().BeNull();
        result.State.Should().BeNull();
        result.ZipCode.Should().BeNull();
    }

    [Fact]
    public void Map_MailingAddressOnly_FallsBackToMailing()
    {
        KeystoneMember src = BuildMember();
        src.Contact.Addresses = new List<KeystoneAddress>
        {
            new() { Type = "mailing", Street = "PO Box 99", City = "Chicago", State = "IL", Zip = "60601" }
        };
        CuMember result = KeystoneMemberMapper.Map(src, CuId, BatchId, FileName);
        result.Address.Should().Be("PO Box 99");
    }

    [Fact]
    public void Map_NullMembershipSince_MembershipOpenDateIsNull()
    {
        KeystoneMember src    = BuildMember(membershipSince: null);
        CuMember result = KeystoneMemberMapper.Map(src, CuId, BatchId, FileName);
        result.MembershipOpenDate.Should().BeNull();
    }

    [Fact]
    public void Map_ValidMembershipSince_Parsed()
    {
        KeystoneMember src    = BuildMember(membershipSince: "2015-03-01");
        CuMember result = KeystoneMemberMapper.Map(src, CuId, BatchId, FileName);
        result.MembershipOpenDate.Should().Be(new DateOnly(2015, 3, 1));
    }
}
