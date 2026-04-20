using Prism.Pipeline.OmegaFcu.Models;
using Prism.Pipeline.Core.Models.Canonical;

namespace Prism.Pipeline.OmegaFcu.Mappers;

/// <summary>
/// Maps an <see cref="OmegaMember"/> to the canonical <see cref="CuMember"/>.
/// The primary name record (Type == 0) drives all identity and contact fields.
/// </summary>
public static class OmegaFcuMemberMapper
{
    public static CuMember Map(
        OmegaMember src,
        string cuId,
        string batchId,
        string sourceFileName)
    {
        OmegaName primary = src.Names.FirstOrDefault(n => n.Type == 0)
            ?? throw new InvalidOperationException(
                $"Member {src.AccountNumber} has no primary name record (Type == 0).");

        return new CuMember
        {
            CuId               = cuId,
            MemberId           = src.AccountNumber,
            FirstName          = primary.First,
            LastName           = primary.Last,
            DateOfBirth        = DateOnly.Parse(primary.BirthDate),
            Address            = primary.Street,
            City               = primary.City,
            State              = primary.State,
            ZipCode            = primary.ZipCode,
            PhoneNumber        = primary.HomePhone,
            Email              = primary.Email,
            MembershipOpenDate = ParseFlexDate(src.OpenDate),
            MemberStatus       = src.MemberStatus,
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

    private static DateOnly? ParseFlexDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (DateOnly.TryParse(value, out DateOnly d)) return d;
        return null;
    }
}
