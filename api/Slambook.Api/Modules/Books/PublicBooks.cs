using Microsoft.EntityFrameworkCore;
using Slambook.Api.Data;
namespace Slambook.Api.Modules.Books;
// The Responses module consumes this contract instead of querying Books' entities.
public interface IPublicBooks
{
    Task<SubmissionBook?> FindOpenAsync(string slug, CancellationToken ct);
    Task<bool> IsOwnerAsync(Guid bookId, Guid ownerId, CancellationToken ct);
}
public sealed record SubmissionBook(Guid Id, int Version, Guid[] QuestionIds);
internal sealed class PublicBooks(SlambookDbContext db) : IPublicBooks
{
    public async Task<SubmissionBook?> FindOpenAsync(string slug, CancellationToken ct)
    {
        var book = await db.Books.AsNoTracking().Include(b => b.Questions)
            .SingleOrDefaultAsync(b => b.Slug == slug && b.Status == "published", ct);
        return book is null ? null : new(book.Id, book.Version, book.Questions.OrderBy(q => q.Order).Select(q => q.Id).ToArray());
    }
    public Task<bool> IsOwnerAsync(Guid bookId, Guid ownerId, CancellationToken ct) => db.Books.AnyAsync(b => b.Id == bookId && b.OwnerId == ownerId, ct);
}
