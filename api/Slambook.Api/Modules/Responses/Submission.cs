namespace Slambook.Api.Modules.Responses;
public sealed class Submission
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BookId { get; set; }
    public int BookVersion { get; set; }
    public string? DisplayName { get; set; }
    public Guid IdempotencyKey { get; set; }
    public string RequestHash { get; set; } = "";
    public string? VisitorHash { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public List<Answer> Answers { get; set; } = [];
}
public sealed class Answer
{
    public Guid SubmissionId { get; set; }
    public Guid QuestionId { get; set; }
    public string Value { get; set; } = "";
}
