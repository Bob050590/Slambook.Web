using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Slambook.Api.Data;
namespace Slambook.Api.Modules.Books;

public static class BookEndpoints
{
    public static void MapBooks(this WebApplication app)
    {
        var books = app.MapGroup("/api/v1/books").RequireAuthorization().WithTags("Books");
        books.MapPost("/", async (BookRequest request, ClaimsPrincipal user, SlambookDbContext db, CancellationToken ct) =>
        {
            if (!Valid(request)) return Invalid();
            var ownerId = Owner(user);
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtext({ownerId.ToString()}))", ct);
            if (await db.Books.CountAsync(b => b.OwnerId == ownerId, ct) >= 100)
                return Results.Problem(statusCode: 429, title: "Your account has reached the 100-book limit. Delete an old book before creating another.");
            var book = new Book { OwnerId = Owner(user), CreatorDisplayName = request.CreatorDisplayName!.Trim(), Title = request.Title!.Trim(), Theme = request.Theme!, Questions = Questions(request) };
            db.Books.Add(book);
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return Results.Created($"/api/v1/books/{book.Id}", Dto(book));
        }).RequireRateLimiting("creation");
        books.MapDelete("/{id:guid}", async (Guid id, ClaimsPrincipal user, SlambookDbContext db, CancellationToken ct) =>
        {
            var owner = Owner(user);
            if (!await db.Books.AnyAsync(b => b.Id == id && b.OwnerId == owner, ct)) return Results.NotFound();
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtext({id.ToString()}))", ct);
            await db.Set<Slambook.Api.Modules.Responses.Answer>().Where(a => db.Submissions.Any(s => s.Id == a.SubmissionId && s.BookId == id)).ExecuteDeleteAsync(ct);
            await db.Books.Where(b => b.Id == id && b.OwnerId == owner).ExecuteDeleteAsync(ct);
            await transaction.CommitAsync(ct); return Results.NoContent();
        });
        books.MapGet("/", async (ClaimsPrincipal user, SlambookDbContext db, CancellationToken ct, int page = 1) =>
        {
            if (page is < 1 or > 10000) return Invalid();
            var owner = Owner(user);
            var items = await db.Books.AsNoTracking().Where(b => b.OwnerId == owner).Include(b => b.Questions)
                .OrderByDescending(b => b.CreatedAt).ThenBy(b => b.Id).Skip((page - 1) * 20).Take(21).ToListAsync(ct);
            return Results.Ok(new { items = items.Take(20).Select(Dto), hasMore = items.Count > 20, page });
        });
        books.MapGet("/{id:guid}", async (Guid id, ClaimsPrincipal user, SlambookDbContext db, CancellationToken ct) =>
        {
            var book = await Owned(db, id, user).AsNoTracking().SingleOrDefaultAsync(ct);
            return book is null ? Results.NotFound() : Results.Ok(Dto(book));
        });
        books.MapPatch("/{id:guid}", async (Guid id, BookRequest request, ClaimsPrincipal user, SlambookDbContext db, CancellationToken ct) =>
        {
            if (!Valid(request)) return Invalid();
            var book = await Owned(db, id, user).SingleOrDefaultAsync(ct);
            if (book is null) return Results.NotFound();
            if (book.Status != "draft" || book.Version != request.Version) return Conflict();
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            book.Title = request.Title!.Trim(); book.CreatorDisplayName = request.CreatorDisplayName!.Trim(); book.Theme = request.Theme!; book.Version++;
            db.RemoveRange(book.Questions); book.Questions.Clear();
            try
            {
                await db.SaveChangesAsync(ct);
                book.Questions = Questions(request);
                db.AddRange(book.Questions);
                await db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
                return Results.Ok(Dto(book));
            }
            catch (DbUpdateConcurrencyException) { return Conflict(); }
        });
        books.MapPost("/{id:guid}/publish", async (Guid id, VersionRequest request, ClaimsPrincipal user, SlambookDbContext db, CancellationToken ct) =>
        {
            var owner = Owner(user);
            if (!await db.Users.AnyAsync(u => u.Id == owner && u.AdultConfirmedAt != null, ct))
                return Results.Problem(statusCode: 403, title: "Confirm you are 18 or older in Account settings before publishing.");
            var book = await Owned(db, id, user).SingleOrDefaultAsync(ct);
            if (book is null) return Results.NotFound();
            if (book.Status != "draft" || book.Version != request.Version) return Conflict();
            book.Status = "published"; book.Version++;
            for (var attempt = 0; attempt < 3; attempt++)
            {
                book.Slug = Convert.ToHexString(RandomNumberGenerator.GetBytes(12)).ToLowerInvariant();
                try { await db.SaveChangesAsync(ct); return Results.Ok(Dto(book)); }
                catch (DbUpdateConcurrencyException) { return Conflict(); }
                catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23505", ConstraintName: "IX_Books_Slug" }) { }
            }
            return Results.Problem(statusCode: 503, title: "Could not allocate a share link. Try again.");
        });
        books.MapPost("/{id:guid}/close", async (Guid id, VersionRequest request, ClaimsPrincipal user, SlambookDbContext db, CancellationToken ct) =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtext({id.ToString()}))", ct);
            var book = await Owned(db, id, user).SingleOrDefaultAsync(ct);
            if (book is null) return Results.NotFound();
            if (book.Status != "published" || book.Version != request.Version) return Conflict();
            book.Status = "closed"; book.Version++;
            try { await db.SaveChangesAsync(ct); await transaction.CommitAsync(ct); return Results.Ok(Dto(book)); }
            catch (DbUpdateConcurrencyException) { return Conflict(); }
        });
        app.MapGet("/api/v1/public/books/{slug}", async (string slug, SlambookDbContext db, CancellationToken ct) =>
        {
            if (slug.Length > 32) return Results.NotFound();
            var book = await db.Books.AsNoTracking().Include(b => b.Questions).SingleOrDefaultAsync(b => b.Slug == slug && b.Status == "published", ct);
            return book is null ? Results.NotFound() : Results.Ok(new PublicBookDto(book.Slug!, book.CreatorDisplayName, book.Title, book.Version, Ordered(book), book.Theme));
        }).WithTags("Books");
    }
    private static IQueryable<Book> Owned(SlambookDbContext db, Guid id, ClaimsPrincipal user)
    {
        var owner = Owner(user);
        return db.Books.Include(b => b.Questions).Where(b => b.Id == id && b.OwnerId == owner);
    }
    internal static Guid Owner(ClaimsPrincipal user) => Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private static bool Valid(BookRequest r) => !string.IsNullOrWhiteSpace(r.CreatorDisplayName) && r.CreatorDisplayName.Length <= 60 &&
        !string.IsNullOrWhiteSpace(r.Title) && r.Title.Length <= 120 && r.Questions is { Length: >= 1 and <= 12 } &&
        r.Questions.All(q => !string.IsNullOrWhiteSpace(q) && q.Length <= 250) && r.Theme is "pink" or "lavender" or "lime";
    private static List<Question> Questions(BookRequest r) => r.Questions!.Select((q, i) => new Question { Text = q!.Trim(), Order = i }).ToList();
    private static QuestionDto[] Ordered(Book b) => b.Questions.OrderBy(q => q.Order).Select(q => new QuestionDto(q.Id, q.Text, q.Order)).ToArray();
    private static PrivateBookDto Dto(Book b) => new(b.Id, b.CreatorDisplayName, b.Title, b.Status, b.Slug, b.Version, b.CreatedAt, Ordered(b), b.Theme);
    private static IResult Invalid() => Results.Problem(statusCode: 400, title: "Use a name (60 characters), title (120), and 1–12 nonempty questions (250 each).");
    private static IResult Conflict() => Results.Problem(statusCode: 409, title: "This book changed or cannot be edited in its current state. Reload and try again.");
    public sealed record BookRequest(string? CreatorDisplayName, string? Title, string?[]? Questions, int Version = 0, string? Theme = "pink");
    public sealed record VersionRequest(int Version);
}
