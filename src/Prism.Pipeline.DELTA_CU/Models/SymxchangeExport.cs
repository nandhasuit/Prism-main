using System.Text.Json.Serialization;

namespace Prism.Pipeline.DELTA_CU.Models;

// ── Root ──────────────────────────────────────────────────────────────────────

public sealed class SymxchangeExport
{
    [JsonPropertyName("export_metadata")]
    public SymxchangeExportMetadata ExportMetadata { get; set; } = default!;

    [JsonPropertyName("members")]
    public List<SymxchangeMember> Members { get; set; } = new();
}

public sealed class SymxchangeExportMetadata
{
    [JsonPropertyName("cu_id")]
    public string CuId { get; set; } = default!;

    [JsonPropertyName("cu_name")]
    public string CuName { get; set; } = default!;

    [JsonPropertyName("system")]
    public string System { get; set; } = default!;

    [JsonPropertyName("export_type")]
    public string ExportType { get; set; } = default!;

    [JsonPropertyName("export_timestamp")]
    public DateTimeOffset ExportTimestamp { get; set; }

    [JsonPropertyName("record_count")]
    public int RecordCount { get; set; }

    [JsonPropertyName("includes_transactions")]
    public bool IncludesTransactions { get; set; }

    [JsonPropertyName("transaction_window_days")]
    public int TransactionWindowDays { get; set; }
}

// ── Member ────────────────────────────────────────────────────────────────────

public sealed class SymxchangeMember
{
    [JsonPropertyName("AccountNumber")]
    public string AccountNumber { get; set; } = default!;

    [JsonPropertyName("OpenDate")]
    public string OpenDate { get; set; } = default!;

    [JsonPropertyName("MemberStatus")]
    public string MemberStatus { get; set; } = "Active";

    [JsonPropertyName("Names")]
    public List<SymxchangeName> Names { get; set; } = new();

    [JsonPropertyName("Shares")]
    public List<SymxchangeShare> Shares { get; set; } = new();

    [JsonPropertyName("Loans")]
    public List<SymxchangeLoan> Loans { get; set; } = new();
}

public sealed class SymxchangeName
{
    [JsonPropertyName("Locator")]
    public int Locator { get; set; }

    /// <summary>0 = primary member, 1 = joint owner</summary>
    [JsonPropertyName("Type")]
    public int Type { get; set; }

    [JsonPropertyName("First")]
    public string First { get; set; } = default!;

    [JsonPropertyName("Last")]
    public string Last { get; set; } = default!;

    [JsonPropertyName("Middle")]
    public string? Middle { get; set; }

    [JsonPropertyName("BirthDate")]
    public string? BirthDate { get; set; }

    [JsonPropertyName("TaxIdMasked")]
    public string? TaxIdMasked { get; set; }

    [JsonPropertyName("Street")]
    public string? Street { get; set; }

    [JsonPropertyName("City")]
    public string? City { get; set; }

    [JsonPropertyName("State")]
    public string? State { get; set; }

    [JsonPropertyName("ZipCode")]
    public string? ZipCode { get; set; }

    [JsonPropertyName("HomePhone")]
    public string? HomePhone { get; set; }

    [JsonPropertyName("MobilePhone")]
    public string? MobilePhone { get; set; }

    [JsonPropertyName("Email")]
    public string? Email { get; set; }

    [JsonPropertyName("CreditScore")]
    public int? CreditScore { get; set; }

    [JsonPropertyName("Income")]
    public decimal? Income { get; set; }

    [JsonPropertyName("Employer")]
    public string? Employer { get; set; }
}

// ── Share (Account) ───────────────────────────────────────────────────────────

public sealed class SymxchangeShare
{
    [JsonPropertyName("Id")]
    public int Id { get; set; }

    /// <summary>0=Share, 1=Draft/Checking, 2=MoneyMarket, 3=Certificate, 4=IRA</summary>
    [JsonPropertyName("ShareCode")]
    public int ShareCode { get; set; }

    [JsonPropertyName("Description")]
    public string? Description { get; set; }

    [JsonPropertyName("OpenDate")]
    public string? OpenDate { get; set; }

    [JsonPropertyName("Balance")]
    public decimal Balance { get; set; }

    [JsonPropertyName("AvailableBalance")]
    public decimal AvailableBalance { get; set; }

    /// <summary>Already stored as decimal fraction (e.g. 0.0045 = 0.45%). Do NOT divide by 100.</summary>
    [JsonPropertyName("DividendRate")]
    public decimal DividendRate { get; set; }

    [JsonPropertyName("Status")]
    public string Status { get; set; } = "Active";

    [JsonPropertyName("MaturityDate")]
    public string? MaturityDate { get; set; }

    [JsonPropertyName("Transactions")]
    public List<SymxchangeTransaction> Transactions { get; set; } = new();
}

public sealed class SymxchangeTransaction
{
    [JsonPropertyName("SequenceNumber")]
    public int SequenceNumber { get; set; }

    /// <summary>ISO-8601 datetime string, e.g. "2026-02-26T08:53:05"</summary>
    [JsonPropertyName("TransactionPostDate")]
    public string TransactionPostDate { get; set; } = default!;

    [JsonPropertyName("Amount")]
    public decimal Amount { get; set; }

    [JsonPropertyName("TransactionType")]
    public string TransactionType { get; set; } = default!;

    [JsonPropertyName("Comment")]
    public string? Comment { get; set; }

    [JsonPropertyName("DeviceType")]
    public string? DeviceType { get; set; }

    [JsonPropertyName("Balance")]
    public decimal Balance { get; set; }

    [JsonPropertyName("DonorAccountNumber")]
    public string? DonorAccountNumber { get; set; }

    [JsonPropertyName("RecipientAccountNumber")]
    public string? RecipientAccountNumber { get; set; }
}

// ── Loan ──────────────────────────────────────────────────────────────────────

public sealed class SymxchangeLoan
{
    [JsonPropertyName("Id")]
    public int Id { get; set; }

    /// <summary>1=Auto, 2=Mortgage, 3=PersonalUnsecured, 4=CreditCard, 5=StudentLoan, 6=HELOC</summary>
    [JsonPropertyName("Type")]
    public int Type { get; set; }

    [JsonPropertyName("Description")]
    public string? Description { get; set; }

    [JsonPropertyName("OriginalDate")]
    public string? OriginalDate { get; set; }

    [JsonPropertyName("OriginalAmount")]
    public decimal OriginalAmount { get; set; }

    [JsonPropertyName("Balance")]
    public decimal Balance { get; set; }

    /// <summary>Stored as percentage (e.g. 20.47 = 20.47%). Divide by 100 when mapping.</summary>
    [JsonPropertyName("InterestRate")]
    public decimal InterestRate { get; set; }

    /// <summary>0 for CreditCard (revolving) loans — map to null TermMonths.</summary>
    [JsonPropertyName("Term")]
    public int Term { get; set; }

    [JsonPropertyName("DueDate")]
    public string? DueDate { get; set; }

    [JsonPropertyName("PaymentDue")]
    public decimal PaymentDue { get; set; }

    [JsonPropertyName("DaysDelinquent")]
    public int DaysDelinquent { get; set; }

    [JsonPropertyName("Purpose")]
    public string? Purpose { get; set; }

    [JsonPropertyName("LoanChannel")]
    public string? LoanChannel { get; set; }

    [JsonPropertyName("DecisionOutcome")]
    public string? DecisionOutcome { get; set; }

    [JsonPropertyName("CreditScoreAtOrigination")]
    public int? CreditScoreAtOrigination { get; set; }

    [JsonPropertyName("DebtToIncomeRatio")]
    public decimal? DebtToIncomeRatio { get; set; }

    [JsonPropertyName("ChargeOffDate")]
    public string? ChargeOffDate { get; set; }

    [JsonPropertyName("PrepaymentPenalty")]
    public string? PrepaymentPenalty { get; set; }

    [JsonPropertyName("Collateral")]
    public SymxchangeCollateral? Collateral { get; set; }
}

public sealed class SymxchangeCollateral
{
    [JsonPropertyName("CollateralType")]
    public string CollateralType { get; set; } = default!;

    [JsonPropertyName("CollateralValue")]
    public decimal? CollateralValue { get; set; }

    [JsonPropertyName("VIN")]
    public string? Vin { get; set; }

    [JsonPropertyName("Year")]
    public int? Year { get; set; }

    [JsonPropertyName("Make")]
    public string? Make { get; set; }

    [JsonPropertyName("Model")]
    public string? Model { get; set; }
}
