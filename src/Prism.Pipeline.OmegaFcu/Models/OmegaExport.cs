using System.Text.Json.Serialization;

namespace Prism.Pipeline.OmegaFcu.Models;

public sealed class OmegaExport
{
    [JsonPropertyName("export_metadata")]
    public OmegaExportMetadata ExportMetadata { get; init; } = new();

    [JsonPropertyName("members")]
    public List<OmegaMember> Members { get; init; } = [];
}

public sealed class OmegaExportMetadata
{
    [JsonPropertyName("cu_id")]
    public string CuId { get; init; } = string.Empty;

    [JsonPropertyName("cu_name")]
    public string CuName { get; init; } = string.Empty;

    [JsonPropertyName("system")]
    public string System { get; init; } = string.Empty;

    [JsonPropertyName("export_type")]
    public string ExportType { get; init; } = string.Empty;

    [JsonPropertyName("export_timestamp")]
    public string ExportTimestamp { get; init; } = string.Empty;

    [JsonPropertyName("record_count")]
    public int RecordCount { get; init; }

    [JsonPropertyName("includes_transactions")]
    public bool IncludesTransactions { get; init; }

    [JsonPropertyName("transaction_window_days")]
    public int TransactionWindowDays { get; init; }
}

public sealed class OmegaMember
{
    public string AccountNumber { get; init; } = string.Empty;
    public string OpenDate { get; init; } = string.Empty;
    public string MemberStatus { get; init; } = string.Empty;
    public List<OmegaName> Names { get; init; } = [];
    public List<OmegaShare> Shares { get; init; } = [];
    public List<OmegaLoan> Loans { get; init; } = [];
}

public sealed class OmegaName
{
    public int Locator { get; init; }
    public int Type { get; init; }   // 0 = primary, 1 = joint
    public string First { get; init; } = string.Empty;
    public string Last { get; init; } = string.Empty;
    public string? Middle { get; init; }
    public string? Suffix { get; init; }
    public string ShortName { get; init; } = string.Empty;
    public string BirthDate { get; init; } = string.Empty;
    public string TaxIdMasked { get; init; } = string.Empty;
    public string Street { get; init; } = string.Empty;
    public string? ExtraAddress { get; init; }
    public string City { get; init; } = string.Empty;
    public string State { get; init; } = string.Empty;
    public string ZipCode { get; init; } = string.Empty;
    public string? HomePhone { get; init; }
    public string? WorkPhone { get; init; }
    public string? MobilePhone { get; init; }
    public string? Email { get; init; }
    public int? CreditScore { get; init; }
    public decimal? Income { get; init; }
    public string? Employer { get; init; }
}

public sealed class OmegaShare
{
    public int Id { get; init; }
    public int ShareCode { get; init; }
    public string Description { get; init; } = string.Empty;
    public string OpenDate { get; init; } = string.Empty;
    public decimal Balance { get; init; }
    public decimal AvailableBalance { get; init; }
    public decimal DividendRate { get; init; }
    public string Status { get; init; } = string.Empty;
    public string? MaturityDate { get; init; }
    public List<OmegaTransaction> Transactions { get; init; } = [];
}

public sealed class OmegaTransaction
{
    public int SequenceNumber { get; init; }
    public string TransactionPostDate { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public string TransactionType { get; init; } = string.Empty;
    public string Comment { get; init; } = string.Empty;
    public string DeviceType { get; init; } = string.Empty;
    public decimal Balance { get; init; }
    public string? DonorAccountNumber { get; init; }
    public string? RecipientAccountNumber { get; init; }
}

public sealed class OmegaLoan
{
    public int Id { get; init; }
    public int Type { get; init; }
    public string Description { get; init; } = string.Empty;
    public string OriginalDate { get; init; } = string.Empty;
    public decimal OriginalAmount { get; init; }
    public decimal Balance { get; init; }
    public decimal InterestRate { get; init; }   // stored as percentage e.g. 20.47 — divide by 100
    public int Term { get; init; }               // months; 0 = revolving
    public string DueDate { get; init; } = string.Empty;
    public decimal PaymentDue { get; init; }
    public int DaysDelinquent { get; init; }
    public string Purpose { get; init; } = string.Empty;
    public string LoanChannel { get; init; } = string.Empty;
    public string DecisionOutcome { get; init; } = string.Empty;
    public int? CreditScoreAtOrigination { get; init; }
    public decimal DebtToIncomeRatio { get; init; }
    public string? PrepaymentPenalty { get; init; }
    public OmegaCollateral? Collateral { get; init; }
}

public sealed class OmegaCollateral
{
    public string CollateralType { get; init; } = string.Empty;
    public decimal CollateralValue { get; init; }
    public string? PropertyAddress { get; init; }
    public string? PropertyCity { get; init; }
    public string? PropertyState { get; init; }
    public string? PropertyZip { get; init; }
    public string? VIN { get; init; }
    public int? Year { get; init; }
    public string? Make { get; init; }
    public string? Model { get; init; }
}
