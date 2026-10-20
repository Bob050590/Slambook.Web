namespace Slambook.Api.Modules.Safety;

public sealed class AbuseReport
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BookId { get; set; }
    public Guid? SubmissionId { get; set; }
    public string ReporterHash { get; set; } = "";
    public string Reason { get; set; } = "";
    public string Details { get; set; } = "";
    public string Evidence { get; set; } = "";
    public string Status { get; set; } = "pending";
    public string? Action { get; set; }
    public string? ReviewNote { get; set; }
    public Guid? ReviewedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ReviewedAt { get; set; }
}

public sealed class BlockedVisitor
{
    public Guid BookId { get; set; }
    public string VisitorHash { get; set; } = "";
}
