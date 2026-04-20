using Prism.Pipeline.Core.Models.Canonical;
using Prism.Pipeline.DELTA_CU.Mappers;
using Prism.Pipeline.DELTA_CU.Models;

namespace Prism.Pipeline.DELTA_CU.Tests.Mappers;

public sealed class DeltaCuMemberMapperTests
{
    private const string CuId     = "DELTA_CU";
    private const string BatchId  = "batch-001";
    private const string FileName = "symxchange_export.json";

    // ── Builder helpers ───────────────────────────────────────────────────────

    private static SymxchangeMember BuildMember(
        string accountNumber   = "10001",
        string openDate        = "2015-03-15",
        string memberStatus    = "Active",
        string firstName       = "Janet",
        string lastName        = "Rivera",
        string? birthDate      = "1982-07-04",
        string? mobilePhone    = "404-555-0199",
        string? homePhone      = "404-555-0100",
        int?   creditScore     = 740,
        decimal? income        = 65000m,
        string? employer       = "Acme Corp",
        string? street         = "100 Oak St",
        string? city           = "Atlanta",
        string? state          = "GA",
        string? zipCode        = "30301",
        string? email          = "janet@example.com") => new()
    {
        AccountNumber = accountNumber,
        OpenDate      = openDate,
        MemberStatus  = memberStatus,
        Names = new List<SymxchangeName>
        {
            new()
            {
                Locator     = 1,
                Type        = 0,
                First       = firstName,
                Last        = lastName,
                BirthDate   = birthDate,
                MobilePhone = mobilePhone,
                HomePhone   = homePhone,
                CreditScore = creditScore,
                Income      = income,
                Employer    = employer,
                Street      = street,
                City        = city,
                State       = state,
                ZipCode     = zipCode,
                Email       = email
            }
        },
        Shares = new List<SymxchangeShare>(),
        Loans  = new List<SymxchangeLoan>()
    };

    // ── Field mapping ─────────────────────────────────────────────────────────

    [Fact]
    public void Should_MapMemberId_When_AccountNumberProvided()
    {
        SymxchangeMember src = BuildMember(accountNumber: "10001");
        CuMember result = DeltaCuMemberMapper.Map(src, CuId, BatchId, FileName);

        result.MemberId.Should().Be("10001");
        result.SourceSystemId.Should().Be("10001");
    }

    [Fact]
    public void Should_MapFirstAndLastName_When_PrimaryNameExists()
    {
        SymxchangeMember src = BuildMember(firstName: "Janet", lastName: "Rivera");
        CuMember result = DeltaCuMemberMapper.Map(src, CuId, BatchId, FileName);

        result.FirstName.Should().Be("Janet");
        result.LastName.Should().Be("Rivera");
    }

    [Fact]
    public void Should_MapDateOfBirth_When_BirthDateProvided()
    {
        SymxchangeMember src = BuildMember(birthDate: "1982-07-04");
        CuMember result = DeltaCuMemberMapper.Map(src, CuId, BatchId, FileName);

        result.DateOfBirth.Should().Be(new DateOnly(1982, 7, 4));
    }

    [Fact]
    public void Should_MapMembershipOpenDate_When_OpenDateProvided()
    {
        SymxchangeMember src = BuildMember(openDate: "2015-03-15");
        CuMember result = DeltaCuMemberMapper.Map(src, CuId, BatchId, FileName);

        result.MembershipOpenDate.Should().Be(new DateOnly(2015, 3, 15));
    }

    [Fact]
    public void Should_PreferMobilePhone_When_BothPhonesPresent()
    {
        SymxchangeMember src = BuildMember(mobilePhone: "404-555-0199", homePhone: "404-555-0100");
        CuMember result = DeltaCuMemberMapper.Map(src, CuId, BatchId, FileName);

        result.PhoneNumber.Should().Be("404-555-0199");
    }

    [Fact]
    public void Should_FallBackToHomePhone_When_MobilePhoneNull()
    {
        SymxchangeMember src = BuildMember(mobilePhone: null, homePhone: "404-555-0100");
        CuMember result = DeltaCuMemberMapper.Map(src, CuId, BatchId, FileName);

        result.PhoneNumber.Should().Be("404-555-0100");
    }

    [Fact]
    public void Should_MapNullCreditScore_When_CreditScoreAbsent()
    {
        SymxchangeMember src = BuildMember(creditScore: null);
        CuMember result = DeltaCuMemberMapper.Map(src, CuId, BatchId, FileName);

        result.CreditScore.Should().BeNull();
    }

    [Fact]
    public void Should_MapAllFields_When_FullMemberProvided()
    {
        SymxchangeMember src = BuildMember();
        CuMember result = DeltaCuMemberMapper.Map(src, CuId, BatchId, FileName);

        result.CuId.Should().Be(CuId);
        result.MemberId.Should().Be("10001");
        result.FirstName.Should().Be("Janet");
        result.LastName.Should().Be("Rivera");
        result.DateOfBirth.Should().Be(new DateOnly(1982, 7, 4));
        result.Address.Should().Be("100 Oak St");
        result.City.Should().Be("Atlanta");
        result.State.Should().Be("GA");
        result.ZipCode.Should().Be("30301");
        result.PhoneNumber.Should().Be("404-555-0199");
        result.Email.Should().Be("janet@example.com");
        result.CreditScore.Should().Be(740);
        result.Income.Should().Be(65000m);
        result.Employer.Should().Be("Acme Corp");
        result.IngestionBatchId.Should().Be(BatchId);
        result.SourceFileName.Should().Be(FileName);
        result.SourceSystemId.Should().Be("10001");
    }

    // ── MemberStatus mapping ─────────────────────────────────────────────────

    [Theory]
    [InlineData("Active",    "Active")]
    [InlineData("Inactive",  "Inactive")]
    [InlineData("Deceased",  "Deceased")]
    [InlineData("Closed",    "Closed")]
    [InlineData("Suspended", "Suspended")]
    [InlineData("Unknown",   "Active")]   // unknown → default Active
    public void Should_MapMemberStatus_When_StatusCodeProvided(string statusCode, string expected)
    {
        SymxchangeMember src = BuildMember(memberStatus: statusCode);
        CuMember result = DeltaCuMemberMapper.Map(src, CuId, BatchId, FileName);

        result.MemberStatus.Should().Be(expected);
    }

    // ── EffectiveDate / IngestionBatchId ──────────────────────────────────────

    [Fact]
    public void Should_SetEffectiveDateToToday_When_Mapped()
    {
        DateOnly today = DateOnly.FromDateTime(DateTime.UtcNow);
        SymxchangeMember src = BuildMember();
        CuMember result = DeltaCuMemberMapper.Map(src, CuId, BatchId, FileName);

        result.EffectiveDate.Should().Be(today);
    }

    [Fact]
    public void Should_SetIngestionBatchId_When_Mapped()
    {
        SymxchangeMember src = BuildMember();
        CuMember result = DeltaCuMemberMapper.Map(src, CuId, BatchId, FileName);

        result.IngestionBatchId.Should().Be(BatchId);
    }

    // ── Edge cases ────────────────────────────────────────────────────────────

    [Fact]
    public void Should_ReturnNullPhone_When_BothPhonesNull()
    {
        SymxchangeMember src = BuildMember(mobilePhone: null, homePhone: null);
        CuMember result = DeltaCuMemberMapper.Map(src, CuId, BatchId, FileName);

        result.PhoneNumber.Should().BeNull();
    }

    [Fact]
    public void Should_ReturnNullAddress_When_AddressFieldsNull()
    {
        SymxchangeMember src = BuildMember(street: null, city: null, state: null, zipCode: null);
        CuMember result = DeltaCuMemberMapper.Map(src, CuId, BatchId, FileName);

        result.Address.Should().BeNull();
        result.City.Should().BeNull();
        result.State.Should().BeNull();
        result.ZipCode.Should().BeNull();
    }

    [Fact]
    public void Should_ReturnNullMembershipOpenDate_When_OpenDateNull()
    {
        // BuildMember accepts "" which ParseDateOnly converts to null
        SymxchangeMember src = BuildMember(openDate: "");
        CuMember result = DeltaCuMemberMapper.Map(src, CuId, BatchId, FileName);

        result.MembershipOpenDate.Should().BeNull();
    }

    [Fact]
    public void Should_ThrowInvalidOperationException_When_BirthDateNull()
    {
        SymxchangeMember src = BuildMember(birthDate: null);
        Action act = () => DeltaCuMemberMapper.Map(src, CuId, BatchId, FileName);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*BirthDate*");
    }

    [Fact]
    public void Should_ThrowInvalidOperationException_When_NoPrimaryName()
    {
        SymxchangeMember src = BuildMember();
        // Set the only Name to Type == 1 (joint owner) so no primary name exists
        src.Names[0].Type = 1;

        Action act = () => DeltaCuMemberMapper.Map(src, CuId, BatchId, FileName);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*no primary name record*");
    }
}
