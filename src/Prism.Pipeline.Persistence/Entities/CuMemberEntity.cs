namespace Prism.Pipeline.Persistence.Entities;

public class CuMemberEntity
{
    public string CuId { get; set; } = default!;
    public string MemberId { get; set; } = default!;
    public string FirstName { get; set; } = default!;
    public string LastName { get; set; } = default!;
    public DateOnly DateOfBirth { get; set; }
    public string? Address { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? ZipCode { get; set; }
    public string? PhoneNumber { get; set; }
    public string? Email { get; set; }
    public DateOnly? MembershipOpenDate { get; set; }
    public string MemberStatus { get; set; } = "Active";
    public int? CreditScore { get; set; }
    public decimal? Income { get; set; }
    public string? Employer { get; set; }
    public string IngestionBatchId { get; set; } = default!;
    public DateOnly EffectiveDate { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public string? SourceSystemId { get; set; }
    public string? SourceFileName { get; set; }
}
