using Prism.Pipeline.Core.Models.Canonical;
using Prism.Pipeline.OmegaFcu.Mappers;
using Prism.Pipeline.OmegaFcu.Models;

namespace Prism.Pipeline.OmegaFcu.Tests.Mappers;

public sealed class OmegaFcuMemberMapperTests
{
    private const string CuId     = "OMEGA_FCU";
    private const string BatchId  = "batch-001";
    private const string FileName = "export.json";

    // ── Builder helpers ───────────────────────────────────────────────────────

    private static OmegaName BuildPrimaryName(
        string first      = "Jane",
        string last       = "Doe",
        string birthDate  = "1985-03-15",
        string street     = "123 Main St",
        string city       = "Portland",
        string state      = "OR",
        string zipCode    = "97201",
        string? phone     = "503-555-0100",
        string? email     = "jane@example.com",
        int? creditScore  = 720,
        decimal? income   = 75_000m,
        string? employer  = "Acme Corp") => new()
    {
        Locator      = 1,
        Type         = 0,
        First        = first,
        Last         = last,
        ShortName    = $"{last.ToUpper()} {first.First()}",
        BirthDate    = birthDate,
        TaxIdMasked  = "XXX-XX-1234",
        Street       = street,
        City         = city,
        State        = state,
        ZipCode      = zipCode,
        HomePhone    = phone,
        Email        = email,
        CreditScore  = creditScore,
        Income       = income,
        Employer     = employer
    };

    private static OmegaMember BuildMember(
        string accountNumber  = "M1001",
        string openDate       = "2010-06-01",
        string memberStatus   = "Active",
        OmegaName? primaryName = null) => new()
    {
        AccountNumber = accountNumber,
        OpenDate      = openDate,
        MemberStatus  = memberStatus,
        Names         = [ primaryName ?? BuildPrimaryName() ]
    };

    // ── Tests ─────────────────────────────────────────────────────────────────

    [Fact]
    public void Should_MapAllFields_When_FullMemberProvided()
    {
        OmegaMember src    = BuildMember();
        CuMember    result = OmegaFcuMemberMapper.Map(src, CuId, BatchId, FileName);

        result.CuId.Should().Be(CuId);
        result.MemberId.Should().Be("M1001");
        result.FirstName.Should().Be("Jane");
        result.LastName.Should().Be("Doe");
        result.DateOfBirth.Should().Be(new DateOnly(1985, 3, 15));
        result.Address.Should().Be("123 Main St");
        result.City.Should().Be("Portland");
        result.State.Should().Be("OR");
        result.ZipCode.Should().Be("97201");
        result.PhoneNumber.Should().Be("503-555-0100");
        result.Email.Should().Be("jane@example.com");
        result.CreditScore.Should().Be(720);
        result.Income.Should().Be(75_000m);
        result.Employer.Should().Be("Acme Corp");
        result.MemberStatus.Should().Be("Active");
        result.IngestionBatchId.Should().Be(BatchId);
        result.SourceFileName.Should().Be(FileName);
        result.SourceSystemId.Should().Be("M1001");
    }

    [Fact]
    public void Should_MapMemberIdFromAccountNumber_When_MemberProvided()
    {
        OmegaMember src    = BuildMember(accountNumber: "99999");
        CuMember    result = OmegaFcuMemberMapper.Map(src, CuId, BatchId, FileName);

        result.MemberId.Should().Be("99999");
        result.SourceSystemId.Should().Be("99999");
    }

    [Fact]
    public void Should_SelectPrimaryNameType0_When_MultipleNamesPresent()
    {
        OmegaName jointName = new OmegaName
        {
            Locator     = 2,
            Type        = 1,
            First       = "JointFirst",
            Last        = "JointLast",
            ShortName   = "JOINTLAST J",
            BirthDate   = "1990-01-01",
            TaxIdMasked = "XXX-XX-9999",
            Street      = "999 Other St",
            City        = "Other City",
            State       = "CA",
            ZipCode     = "90001"
        };
        OmegaMember src = new OmegaMember
        {
            AccountNumber = "M2001",
            OpenDate      = "2015-01-01",
            MemberStatus  = "Active",
            Names         = [ BuildPrimaryName(first: "Primary", last: "Person"), jointName ]
        };

        CuMember result = OmegaFcuMemberMapper.Map(src, CuId, BatchId, FileName);

        result.FirstName.Should().Be("Primary");
        result.LastName.Should().Be("Person");
    }

    [Fact]
    public void Should_ThrowInvalidOperationException_When_NoPrimaryNameExists()
    {
        OmegaName jointOnly = new OmegaName
        {
            Locator     = 1,
            Type        = 1,
            First       = "Joint",
            Last        = "Only",
            ShortName   = "ONLY J",
            BirthDate   = "1990-01-01",
            TaxIdMasked = "XXX-XX-0000",
            Street      = "1 St",
            City        = "City",
            State       = "WI",
            ZipCode     = "53001"
        };
        OmegaMember src = new OmegaMember
        {
            AccountNumber = "NOPRIMARY",
            OpenDate      = "2018-01-01",
            MemberStatus  = "Active",
            Names         = [ jointOnly ]
        };

        Action act = () => OmegaFcuMemberMapper.Map(src, CuId, BatchId, FileName);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*NOPRIMARY*");
    }

    [Fact]
    public void Should_ParseDateOfBirth_WhenValidIsoDate()
    {
        OmegaMember src    = BuildMember(primaryName: BuildPrimaryName(birthDate: "1990-07-04"));
        CuMember    result = OmegaFcuMemberMapper.Map(src, CuId, BatchId, FileName);

        result.DateOfBirth.Should().Be(new DateOnly(1990, 7, 4));
    }

    [Fact]
    public void Should_ThrowFormatException_When_DateOfBirthInvalid()
    {
        OmegaMember src = BuildMember(primaryName: BuildPrimaryName(birthDate: "NOT_A_DATE"));

        Action act = () => OmegaFcuMemberMapper.Map(src, CuId, BatchId, FileName);

        act.Should().Throw<Exception>();
    }

    [Fact]
    public void Should_SetMembershipOpenDate_When_OpenDateValid()
    {
        OmegaMember src    = BuildMember(openDate: "2015-09-01");
        CuMember    result = OmegaFcuMemberMapper.Map(src, CuId, BatchId, FileName);

        result.MembershipOpenDate.Should().Be(new DateOnly(2015, 9, 1));
    }

    [Fact]
    public void Should_SetMembershipOpenDateNull_When_OpenDateEmpty()
    {
        OmegaMember src    = BuildMember(openDate: "");
        CuMember    result = OmegaFcuMemberMapper.Map(src, CuId, BatchId, FileName);

        result.MembershipOpenDate.Should().BeNull();
    }

    [Fact]
    public void Should_SetEffectiveDateToToday_When_MemberMapped()
    {
        DateOnly today  = DateOnly.FromDateTime(DateTime.UtcNow);
        OmegaMember src = BuildMember();
        CuMember result = OmegaFcuMemberMapper.Map(src, CuId, BatchId, FileName);

        result.EffectiveDate.Should().Be(today);
    }

    [Fact]
    public void Should_SetIngestionBatchId_When_MemberMapped()
    {
        OmegaMember src    = BuildMember();
        CuMember    result = OmegaFcuMemberMapper.Map(src, CuId, BatchId, FileName);

        result.IngestionBatchId.Should().Be(BatchId);
    }

    [Fact]
    public void Should_HandleNullPhone_When_HomePhoneAbsent()
    {
        OmegaMember src    = BuildMember(primaryName: BuildPrimaryName(phone: null));
        CuMember    result = OmegaFcuMemberMapper.Map(src, CuId, BatchId, FileName);

        result.PhoneNumber.Should().BeNull();
    }

    [Fact]
    public void Should_HandleNullEmail_When_EmailAbsent()
    {
        OmegaMember src    = BuildMember(primaryName: BuildPrimaryName(email: null));
        CuMember    result = OmegaFcuMemberMapper.Map(src, CuId, BatchId, FileName);

        result.Email.Should().BeNull();
    }

    [Fact]
    public void Should_HandleNullCreditScore_When_CreditScoreAbsent()
    {
        OmegaMember src    = BuildMember(primaryName: BuildPrimaryName(creditScore: null));
        CuMember    result = OmegaFcuMemberMapper.Map(src, CuId, BatchId, FileName);

        result.CreditScore.Should().BeNull();
    }

    [Fact]
    public void Should_HandleNullIncome_When_IncomeAbsent()
    {
        OmegaMember src    = BuildMember(primaryName: BuildPrimaryName(income: null));
        CuMember    result = OmegaFcuMemberMapper.Map(src, CuId, BatchId, FileName);

        result.Income.Should().BeNull();
    }

    [Fact]
    public void Should_HandleNullEmployer_When_EmployerAbsent()
    {
        OmegaMember src    = BuildMember(primaryName: BuildPrimaryName(employer: null));
        CuMember    result = OmegaFcuMemberMapper.Map(src, CuId, BatchId, FileName);

        result.Employer.Should().BeNull();
    }

    [Theory]
    [InlineData("Active")]
    [InlineData("Inactive")]
    [InlineData("Deceased")]
    public void Should_PassThroughMemberStatus_When_ValidStatusProvided(string status)
    {
        OmegaMember src    = BuildMember(memberStatus: status);
        CuMember    result = OmegaFcuMemberMapper.Map(src, CuId, BatchId, FileName);

        result.MemberStatus.Should().Be(status);
    }
}
