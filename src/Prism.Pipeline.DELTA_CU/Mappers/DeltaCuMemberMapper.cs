using Prism.Pipeline.DELTA_CU.Models;
using Prism.Pipeline.Core.Models.Canonical;

namespace Prism.Pipeline.DELTA_CU.Mappers;

/// <summary>
/// Maps a <see cref="SymxchangeMember"/> to the canonical <see cref="CuMember"/>.
/// Primary identity is sourced from the Names entry where Type == 0.
/// </summary>
public static class DeltaCuMemberMapper
{
    public static CuMember Map(
        SymxchangeMember src,
        string cuId,
        string batchId,
        string sourceFileName)
    {
        SymxchangeName primary = src.Names.FirstOrDefault(n => n.Type == 0)
            ?? throw new InvalidOperationException(
                $"Member {src.AccountNumber} has no primary name record (Type == 0).");

        DateOnly dob = ParseDateOnly(primary.BirthDate)
            ?? throw new InvalidOperationException(
                $"Member {src.AccountNumber} has a missing or unparseable BirthDate.");

        return new CuMember
        {
            CuId               = cuId,
            MemberId           = src.AccountNumber,
            FirstName          = primary.First,
            LastName           = primary.Last,
            DateOfBirth        = dob,
            Address            = primary.Street,
            City               = primary.City,
            State              = primary.State,
            ZipCode            = primary.ZipCode,
            PhoneNumber        = primary.MobilePhone ?? primary.HomePhone,
            Email              = primary.Email,
            MembershipOpenDate = ParseDateOnly(src.OpenDate),
            MemberStatus       = MapMemberStatus(src.MemberStatus),
            CreditScore        = primary.CreditScore,
            Income             = primary.Income,
            Employer           = primary.Employer,
            IngestionBatchId   = batchId,
            EffectiveDate      = DateOnly.FromDateTime(DateTime.UtcNow),
            SourceSystemId     = src.AccountNumber,
            SourceFileName     = sourceFileName
        };
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static string MapMemberStatus(string status) => status switch
    {
        "Active"    => MemberStatus.Active,
        "Inactive"  => MemberStatus.Inactive,
        "Deceased"  => MemberStatus.Deceased,
        "Closed"    => MemberStatus.Closed,
        "Suspended" => MemberStatus.Suspended,
        _           => MemberStatus.Active
    };

    private static DateOnly? ParseDateOnly(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (DateOnly.TryParse(value, out DateOnly d)) return d;
        return null;
    }
}
