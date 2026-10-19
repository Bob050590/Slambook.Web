namespace Slambook.Api.Modules.Books;
public sealed class Book
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OwnerId { get; set; }
    public string CreatorDisplayName { get; set; } = "";
    public string Title { get; set; } = "";
    public string Theme { get; set; } = "pink";
    public string Status { get; set; } = "draft";
    public string? Slug { get; set; }
    public int Version { get; set; } = 1;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public List<Question> Questions { get; set; } = [];
}
public sealed class Question
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BookId { get; set; }
    public string Text { get; set; } = "";
    public int Order { get; set; }
}
public sealed record QuestionDto(Guid Id, string Text, int Order, bool Required = true);
public sealed record PublicBookDto(string Slug, string CreatorDisplayName, string Title, int Version, QuestionDto[] Questions, string Theme);
public sealed record PrivateBookDto(Guid Id, string CreatorDisplayName, string Title, string Status, string? Slug, int Version, DateTimeOffset CreatedAt, QuestionDto[] Questions, string Theme);
