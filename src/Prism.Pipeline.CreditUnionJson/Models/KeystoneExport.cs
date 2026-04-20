using System.Text.Json.Serialization;

namespace Prism.Pipeline.CreditUnionJson.Models;

// ── Root ──────────────────────────────────────────────────────────────────────

public sealed class KeystoneExport
{
    [JsonPropertyName("export_metadata")]
    public KeystoneExportMetadata ExportMetadata { get; set; } = default!;

    [JsonPropertyName("members")]
    public List<KeystoneMember> Members { get; set; } = new();
}

public sealed class KeystoneExportMetadata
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
    public bool HasTransactions { get; set; }

    [JsonPropertyName("transaction_window_days")]
    public int TransactionWindowDays { get; set; }
}

// ── Member ────────────────────────────────────────────────────────────────────

public sealed class KeystoneMember
{
    [JsonPropertyName("member_key")]
    public string MemberKey { get; set; } = default!;

    [JsonPropertyName("personal")]
    public KeystonePersonal Personal { get; set; } = default!;

    [JsonPropertyName("membership_since")]
    public string? MembershipSince { get; set; }

    [JsonPropertyName("status")]
    public string Status { get; set; } = "A";

    [JsonPropertyName("employment")]
    public KeystoneEmployment? Employment { get; set; }

    [JsonPropertyName("contact")]
    public KeystoneContact Contact { get; set; } = default!;

    [JsonPropertyName("shares")]
    public List<KeystoneShare> Shares { get; set; } = new();

    [JsonPropertyName("loans")]
    public List<KeystoneLoan> Loans { get; set; } = new();

    [JsonPropertyName("joint_owners")]
    public List<string> JointOwners { get; set; } = new();
}

public sealed class KeystonePersonal
{
    [JsonPropertyName("legal_name")]
    public string LegalName { get; set; } = default!;

    [JsonPropertyName("dob")]
    public string Dob { get; set; } = default!;

    [JsonPropertyName("tax_id_masked")]
    public string? TaxIdMasked { get; set; }

    [JsonPropertyName("credit_score")]
    public int? CreditScore { get; set; }
}

public sealed class KeystoneEmployment
{
    [JsonPropertyName("employer_name")]
    public string? EmployerName { get; set; }

    [JsonPropertyName("annual_income")]
    public decimal? AnnualIncome { get; set; }
}

public sealed class KeystoneContact
{
    [JsonPropertyName("addresses")]
    public List<KeystoneAddress> Addresses { get; set; } = new();

    [JsonPropertyName("phones")]
    public List<KeystonePhone> Phones { get; set; } = new();
}

public sealed class KeystoneAddress
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = default!;   // primary | mailing

    [JsonPropertyName("street")]
    public string? Street { get; set; }

    [JsonPropertyName("city")]
    public string? City { get; set; }

    [JsonPropertyName("state")]
    public string? State { get; set; }

    [JsonPropertyName("zip")]
    public string? Zip { get; set; }
}

public sealed class KeystonePhone
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = default!;   // home | mobile | work

    [JsonPropertyName("number")]
    public string Number { get; set; } = default!;

    [JsonPropertyName("ext")]
    public string? Ext { get; set; }
}

// ── Share (Account) ───────────────────────────────────────────────────────────

public sealed class KeystoneShare
{
    [JsonPropertyName("share_id")]
    public string ShareId { get; set; } = default!;

    [JsonPropertyName("share_type")]
    public string ShareType { get; set; } = default!;   // S0 | DFT | IRA | MM | CERT

    [JsonPropertyName("opened")]
    public string? Opened { get; set; }

    [JsonPropertyName("balance")]
    public decimal Balance { get; set; }

    [JsonPropertyName("available_balance")]
    public decimal AvailableBalance { get; set; }

    [JsonPropertyName("dividend_rate")]
    public decimal DividendRate { get; set; }

    [JsonPropertyName("maturity_dt")]
    public string? MaturityDt { get; set; }

    [JsonPropertyName("status")]
    public string Status { get; set; } = "A";   // A | D

    [JsonPropertyName("transactions")]
    public List<KeystoneTransaction> Transactions { get; set; } = new();
}

public sealed class KeystoneTransaction
{
    [JsonPropertyName("posted_date")]
    public string PostedDate { get; set; } = default!;   // yyyyMMdd

    [JsonPropertyName("amount")]
    public decimal Amount { get; set; }

    [JsonPropertyName("tran_code")]
    public int TranCode { get; set; }

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("balance_after")]
    public decimal BalanceAfter { get; set; }
}

// ── Loan ──────────────────────────────────────────────────────────────────────

public sealed class KeystoneLoan
{
    [JsonPropertyName("loan_id")]
    public string LoanId { get; set; } = default!;

    [JsonPropertyName("loan_type")]
    public string LoanType { get; set; } = default!;   // VH | RE | PL | SL | HE

    [JsonPropertyName("purpose")]
    public string? Purpose { get; set; }

    [JsonPropertyName("origination_dt")]
    public string? OriginationDt { get; set; }   // MM/dd/yyyy

    [JsonPropertyName("original_amount")]
    public decimal OriginalAmount { get; set; }

    [JsonPropertyName("current_balance")]
    public decimal CurrentBalance { get; set; }

    [JsonPropertyName("rate")]
    public decimal Rate { get; set; }

    [JsonPropertyName("term_months")]
    public int TermMonths { get; set; }

    [JsonPropertyName("next_payment_dt")]
    public string? NextPaymentDt { get; set; }   // yyyy-MM-dd

    [JsonPropertyName("payment_amount")]
    public decimal PaymentAmount { get; set; }

    [JsonPropertyName("dpd_bucket")]
    public string DpdBucket { get; set; } = "0";

    [JsonPropertyName("charge_off_dt")]
    public string? ChargeOffDt { get; set; }

    [JsonPropertyName("channel")]
    public string? Channel { get; set; }

    [JsonPropertyName("credit_score_at_orig")]
    public int? CreditScoreAtOrig { get; set; }

    [JsonPropertyName("dti_ratio")]
    public decimal? DtiRatio { get; set; }

    [JsonPropertyName("collateral")]
    public KeystoneCollateral? Collateral { get; set; }
}

public sealed class KeystoneCollateral
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = default!;   // vehicle | real_estate

    // Vehicle fields
    [JsonPropertyName("vin")]
    public string? Vin { get; set; }

    [JsonPropertyName("year")]
    public int? Year { get; set; }

    [JsonPropertyName("make")]
    public string? Make { get; set; }

    [JsonPropertyName("model")]
    public string? Model { get; set; }

    [JsonPropertyName("value")]
    public decimal? Value { get; set; }

    // Real-estate fields
    [JsonPropertyName("property_address")]
    public string? PropertyAddress { get; set; }

    [JsonPropertyName("property_city")]
    public string? PropertyCity { get; set; }

    [JsonPropertyName("property_state")]
    public string? PropertyState { get; set; }

    [JsonPropertyName("appraisal_value")]
    public decimal? AppraisalValue { get; set; }
}
