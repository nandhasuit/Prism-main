using System.Globalization;
using Prism.Pipeline.CreditUnionJson.Models;
using Prism.Pipeline.Core.Models.Canonical;

namespace Prism.Pipeline.CreditUnionJson.Mappers;

/// <summary>
/// Maps a <see cref="KeystoneMember"/> to the canonical <see cref="CuMember"/>.
/// </summary>
public static class KeystoneMemberMapper
{
    private const string DobFormat = "MM/dd/yyyy";

    public static CuMember Map(
        KeystoneMember src,
        string cuId,
        string batchId,
        string sourceFileName)
    {
        (string firstName, string lastName) = ParseName(src.Personal.LegalName);
        KeystoneAddress? address = PickAddress(src.Contact.Addresses);

        return new CuMember
        {
            CuId                = cuId,
            MemberId            = src.MemberKey,
            FirstName           = firstName,
            LastName            = lastName,
            DateOfBirth         = ParseDate(src.Personal.Dob, DobFormat),
            Address             = address?.Street,
            City                = address?.City,
            State               = address?.State,
            ZipCode             = address?.Zip,
            PhoneNumber         = src.Contact.Phones.FirstOrDefault()?.Number,
            MembershipOpenDate  = ParseFlexDate(src.MembershipSince),
            MemberStatus        = MapStatus(src.Status),
            CreditScore         = src.Personal.CreditScore,
            Income              = src.Employment?.AnnualIncome,
            Employer            = src.Employment?.EmployerName,
            IngestionBatchId    = batchId,
            EffectiveDate       = DateOnly.FromDateTime(DateTime.UtcNow),
            SourceSystemId      = src.MemberKey,
            SourceFileName      = sourceFileName
        };
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static (string firstName, string lastName) ParseName(string legalName)
    {
        string[] parts = legalName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length switch
        {
            0 => ("Unknown", "Unknown"),
            1 => (parts[0], parts[0]),
            _ => (parts[0], parts[^1])
        };
    }

    private static KeystoneAddress? PickAddress(List<KeystoneAddress> addresses)
    {
        return addresses.FirstOrDefault(a => a.Type == "primary")
            ?? addresses.FirstOrDefault(a => a.Type == "mailing")
            ?? addresses.FirstOrDefault();
    }

    private static DateOnly ParseDate(string value, string format)
    {
        if (DateOnly.TryParseExact(value, format, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out DateOnly result))
            return result;

        throw new FormatException($"Cannot parse date '{value}' with format '{format}'.");
    }

    private static DateOnly? ParseFlexDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (DateOnly.TryParse(value, out DateOnly d)) return d;
        return null;
    }

    private static string MapStatus(string status) => status.ToUpperInvariant() switch
    {
        "A" => MemberStatus.Active,
        "I" => MemberStatus.Inactive,
        "D" => MemberStatus.Deceased,
        "C" => MemberStatus.Closed,
        "S" => MemberStatus.Suspended,
        _   => MemberStatus.Active
    };
}
