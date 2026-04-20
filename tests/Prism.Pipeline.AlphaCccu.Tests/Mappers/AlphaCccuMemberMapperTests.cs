using Prism.Pipeline.AlphaCccu.Mappers;
using Prism.Pipeline.Core.Models.Canonical;

namespace Prism.Pipeline.AlphaCccu.Tests.Mappers;

public sealed class AlphaCccuMemberMapperTests
{
    private const string CuId      = "ALPHA_CCCU";
    private const string BatchId   = "batch-001";
    private const string FileName  = "dna_export.xlsx";

    // ── Builder helper ────────────────────────────────────────────────────────

    private static IReadOnlyDictionary<string, string> BuildRow(
        string memberId       = "M1001",
        string firstName      = "Jane",
        string lastName       = "Doe",
        string dob            = "03/15/1985",
        string address1       = "123 Main St",
        string city           = "Springfield",
        string state          = "IL",
        string zip            = "62701",
        string cellPhone      = "555-0100",
        string homePhone      = "",
        string workPhone      = "",
        string email          = "jane@example.com",
        string memberSince    = "01/01/2010",
        string memberStatus   = "Active",
        string closureReason  = "",
        string creditScore    = "720",
        string annualIncome   = "75000",
        string employer       = "Acme Corp") =>
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["MemberNumber"]  = memberId,
            ["FirstName"]     = firstName,
            ["LastName"]      = lastName,
            ["DateOfBirth"]   = dob,
            ["Address1"]      = address1,
            ["City"]          = city,
            ["State"]         = state,
            ["PostalCode"]    = zip,
            ["CellPhone"]     = cellPhone,
            ["HomePhone"]     = homePhone,
            ["WorkPhone"]     = workPhone,
            ["EmailAddress"]  = email,
            ["MemberSince"]   = memberSince,
            ["MemberStatus"]  = memberStatus,
            ["ClosureReason"] = closureReason,
            ["CreditScore"]   = creditScore,
            ["AnnualIncome"]  = annualIncome,
            ["Employer"]      = employer
        };

    // ── Tests ─────────────────────────────────────────────────────────────────

    [Fact]
    public void Should_MapAllFields_When_FullMemberProvided()
    {
        IReadOnlyDictionary<string, string> row = BuildRow();
        CuMember result = AlphaCccuMemberMapper.Map(row, CuId, BatchId, FileName);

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
        result.Email.Should().Be("jane@example.com");
        result.MemberStatus.Should().Be(MemberStatus.Active);
        result.CreditScore.Should().Be(720);
        result.Income.Should().Be(75_000m);
        result.Employer.Should().Be("Acme Corp");
        result.IngestionBatchId.Should().Be(BatchId);
        result.SourceFileName.Should().Be(FileName);
        result.SourceSystemId.Should().Be("M1001");
    }

    [Fact]
    public void Should_SetEffectiveDateToToday()
    {
        IReadOnlyDictionary<string, string> row = BuildRow();
        CuMember result = AlphaCccuMemberMapper.Map(row, CuId, BatchId, FileName);
        result.EffectiveDate.Should().Be(DateOnly.FromDateTime(DateTime.UtcNow));
    }

    [Fact]
    public void Should_SetIngestionBatchId()
    {
        IReadOnlyDictionary<string, string> row = BuildRow();
        CuMember result = AlphaCccuMemberMapper.Map(row, CuId, BatchId, FileName);
        result.IngestionBatchId.Should().Be(BatchId);
    }

    [Theory]
    [InlineData("Active",   "Active")]
    [InlineData("ACTIVE",   "Active")]
    [InlineData("Closed",   "Closed")]
    [InlineData("CLOSED",   "Closed")]
    [InlineData("Unknown",  "Active")]    // falls through to default
    [InlineData("",         "Active")]    // empty → default
    public void Should_MapMemberStatus_Correctly(string statusValue, string expected)
    {
        IReadOnlyDictionary<string, string> row = BuildRow(memberStatus: statusValue);
        CuMember result = AlphaCccuMemberMapper.Map(row, CuId, BatchId, FileName);
        result.MemberStatus.Should().Be(expected);
    }

    [Fact]
    public void Should_MapStatusDeceased_When_ClosureReasonIsDeceasedMember()
    {
        IReadOnlyDictionary<string, string> row = BuildRow(
            memberStatus: "Closed",
            closureReason: "Deceased Member");
        CuMember result = AlphaCccuMemberMapper.Map(row, CuId, BatchId, FileName);
        result.MemberStatus.Should().Be(MemberStatus.Deceased);
    }

    [Fact]
    public void Should_MapStatusDeceased_CaseInsensitive_When_ClosureReasonVariesCase()
    {
        IReadOnlyDictionary<string, string> row = BuildRow(
            memberStatus: "Closed",
            closureReason: "deceased member");
        CuMember result = AlphaCccuMemberMapper.Map(row, CuId, BatchId, FileName);
        result.MemberStatus.Should().Be(MemberStatus.Deceased);
    }

    [Fact]
    public void Should_PrioritiseCellPhone_When_AllPhonesPresent()
    {
        IReadOnlyDictionary<string, string> row = BuildRow(
            cellPhone: "555-0100",
            homePhone: "555-0200",
            workPhone: "555-0300");
        CuMember result = AlphaCccuMemberMapper.Map(row, CuId, BatchId, FileName);
        result.PhoneNumber.Should().Be("555-0100");
    }

    [Fact]
    public void Should_FallBackToHomePhone_When_CellPhoneIsEmpty()
    {
        IReadOnlyDictionary<string, string> row = BuildRow(
            cellPhone: "",
            homePhone: "555-0200",
            workPhone: "555-0300");
        CuMember result = AlphaCccuMemberMapper.Map(row, CuId, BatchId, FileName);
        result.PhoneNumber.Should().Be("555-0200");
    }

    [Fact]
    public void Should_FallBackToWorkPhone_When_CellAndHomeAreEmpty()
    {
        IReadOnlyDictionary<string, string> row = BuildRow(
            cellPhone: "",
            homePhone: "",
            workPhone: "555-0300");
        CuMember result = AlphaCccuMemberMapper.Map(row, CuId, BatchId, FileName);
        result.PhoneNumber.Should().Be("555-0300");
    }

    [Fact]
    public void Should_HandleNullPhone_When_NoPhones()
    {
        IReadOnlyDictionary<string, string> row = BuildRow(
            cellPhone: "", homePhone: "", workPhone: "");
        CuMember result = AlphaCccuMemberMapper.Map(row, CuId, BatchId, FileName);
        result.PhoneNumber.Should().BeNull();
    }

    [Fact]
    public void Should_HandleNullAddress_When_NoAddressFields()
    {
        IReadOnlyDictionary<string, string> row = BuildRow(
            address1: "", city: "", state: "", zip: "");
        CuMember result = AlphaCccuMemberMapper.Map(row, CuId, BatchId, FileName);
        result.Address.Should().BeNull();
        result.City.Should().BeNull();
        result.State.Should().BeNull();
        result.ZipCode.Should().BeNull();
    }

    [Fact]
    public void Should_ParseDateOfBirth_InMmDdYyyyFormat()
    {
        IReadOnlyDictionary<string, string> row = BuildRow(dob: "07/04/1976");
        CuMember result = AlphaCccuMemberMapper.Map(row, CuId, BatchId, FileName);
        result.DateOfBirth.Should().Be(new DateOnly(1976, 7, 4));
    }

    [Fact]
    public void Should_ParseDateOfBirth_When_OleSerialProvided()
    {
        // OLE serial 33156 == a known date
        DateOnly expected = DateOnly.FromDateTime(DateTime.FromOADate(33156));
        IReadOnlyDictionary<string, string> row = BuildRow(dob: "33156");
        CuMember result = AlphaCccuMemberMapper.Map(row, CuId, BatchId, FileName);
        result.DateOfBirth.Should().Be(expected);
    }

    [Fact]
    public void Should_ThrowFormatException_When_DateOfBirthInvalid()
    {
        IReadOnlyDictionary<string, string> row = BuildRow(dob: "INVALID_DATE");
        Action act = () => AlphaCccuMemberMapper.Map(row, CuId, BatchId, FileName);
        act.Should().Throw<FormatException>();
    }

    [Fact]
    public void Should_ParseMembershipOpenDate_When_MemberSincePresent()
    {
        IReadOnlyDictionary<string, string> row = BuildRow(memberSince: "03/01/2015");
        CuMember result = AlphaCccuMemberMapper.Map(row, CuId, BatchId, FileName);
        result.MembershipOpenDate.Should().Be(new DateOnly(2015, 3, 1));
    }

    [Fact]
    public void Should_SetMembershipOpenDateNull_When_MemberSinceIsEmpty()
    {
        IReadOnlyDictionary<string, string> row = BuildRow(memberSince: "");
        CuMember result = AlphaCccuMemberMapper.Map(row, CuId, BatchId, FileName);
        result.MembershipOpenDate.Should().BeNull();
    }

    [Fact]
    public void Should_SetCreditScoreNull_When_CreditScoreIsEmpty()
    {
        IReadOnlyDictionary<string, string> row = BuildRow(creditScore: "");
        CuMember result = AlphaCccuMemberMapper.Map(row, CuId, BatchId, FileName);
        result.CreditScore.Should().BeNull();
    }

    [Fact]
    public void Should_SetIncomeNull_When_AnnualIncomeIsEmpty()
    {
        IReadOnlyDictionary<string, string> row = BuildRow(annualIncome: "");
        CuMember result = AlphaCccuMemberMapper.Map(row, CuId, BatchId, FileName);
        result.Income.Should().BeNull();
    }

    [Fact]
    public void Should_ThrowInvalidOperationException_When_MemberNumberMissing()
    {
        Dictionary<string, string> row = new(StringComparer.OrdinalIgnoreCase)
        {
            ["FirstName"] = "Jane",
            ["LastName"]  = "Doe"
        };
        Action act = () => AlphaCccuMemberMapper.Map(row, CuId, BatchId, FileName);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*MemberNumber*");
    }
}
