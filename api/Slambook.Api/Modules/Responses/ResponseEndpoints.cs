using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Slambook.Api.Data;
using Slambook.Api.Modules.Books;
using Slambook.Api.Modules.Safety;
namespace Slambook.Api.Modules.Responses;

public static class ResponseEndpoints
{
    public static void MapResponses(this WebApplication app)
    {
        app.MapPost("/api/v1/public/books/{slug}/submissions", async (string slug, SubmitRequest request, HttpContext context,
            IPublicBooks books, SlambookDbContext db, CancellationToken ct) =>
        {
            if (slug.Length > 32) return Results.NotFound();
            if (!request.Agree18) return Results.Problem(statusCode: 400, title: "SlamBook is for people aged 18 or older. Confirm your age before answering.");
            if (!Guid.TryParse(context.Request.Headers["Idempotency-Key"], out var key) || key == Guid.Empty ||
                request.IdentityMode is not ("anonymous" or "named") || request.Answers is not { Length: >= 1 and <= 12 } ||
                request.Answers.Any(a => a is null || string.IsNullOrWhiteSpace(a.Value) || a.Value.Length > 1000) ||
                (request.IdentityMode == "named" && (string.IsNullOrWhiteSpace(request.DisplayName) || request.DisplayName.Length > 60)))
                return Results.Problem(statusCode: 400, title: "Supply a retry key, valid identity choice and complete answers (up to 1000 characters each).");
            var book = await books.FindOpenAsync(slug, ct);
            if (book is null) return Results.NotFound();
            if (request.Version != book.Version) return Results.Problem(statusCode: 409, title: "This book has changed. Reload before answering.");
            var answers = request.Answers.Select(a => a!).OrderBy(a => a.QuestionId).ToArray();
            if (!answers.Select(a => a.QuestionId).SequenceEqual(book.QuestionIds.Order()))
                return Results.Problem(statusCode: 400, title: "Answer each question exactly once.");
            var name = request.IdentityMode == "named" ? request.DisplayName!.Trim() : null;
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { request.Version, name, answers }))));
            var previous = await db.Submissions.AsNoTracking().SingleOrDefaultAsync(s => s.BookId == book.Id && s.IdempotencyKey == key, ct);
            if (previous is not null) return Receipt(previous, hash);
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtext({book.Id.ToString()}))", ct);
            previous = await db.Submissions.AsNoTracking().SingleOrDefaultAsync(s => s.BookId == book.Id && s.IdempotencyKey == key, ct);
            if (previous is not null) return Receipt(previous, hash);
            if (!await db.Books.AnyAsync(b => b.Id == book.Id && b.Status == "published", ct)) return Results.NotFound();
            var visitor = VisitorIdentity.Hash(context);
            if (await db.BlockedVisitors.AnyAsync(b => b.BookId == book.Id && b.VisitorHash == visitor, ct))
                return Results.Problem(statusCode: 403, title: "This browser can no longer submit to this book.");
            var since = DateTimeOffset.UtcNow.AddDays(-1);
            if (await db.Submissions.CountAsync(s => s.BookId == book.Id && s.CreatedAt > since, ct) >= 1000 ||
                await db.Submissions.CountAsync(s => s.BookId == book.Id && s.VisitorHash == visitor && s.CreatedAt > since, ct) >= 5)
                return Results.Problem(statusCode: 429, title: "This book's daily answer limit has been reached. Please try again tomorrow.");
            var submission = new Submission
            {
                BookId = book.Id, BookVersion = book.Version, DisplayName = name, IdempotencyKey = key, RequestHash = hash, VisitorHash = visitor,
                Answers = answers.Select(a => new Answer { QuestionId = a.QuestionId, Value = a.Value!.Trim() }).ToList()
            };
            db.Submissions.Add(submission);
            try { await db.SaveChangesAsync(ct); }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23505", ConstraintName: "IX_Submissions_BookId_IdempotencyKey" })
            {
                await transaction.RollbackAsync(ct); await transaction.DisposeAsync();
                db.ChangeTracker.Clear();
                var saved = await db.Submissions.AsNoTracking().SingleAsync(s => s.BookId == book.Id && s.IdempotencyKey == key, ct);
                return Receipt(saved, hash);
            }
            await transaction.CommitAsync(ct);
            return Results.Json(new { submission.Id }, statusCode: 201);
        }).RequireRateLimiting("submissions").WithTags("Responses");

        var inbox = app.MapGroup("/api/v1/books/{bookId:guid}/responses").RequireAuthorization().WithTags("Responses");
        inbox.MapGet("/", async (Guid bookId, ClaimsPrincipal user, IPublicBooks books, SlambookDbContext db, CancellationToken ct, int page = 1) =>
        {
            if (!await books.IsOwnerAsync(bookId, BookEndpoints.Owner(user), ct)) return Results.NotFound();
            if (page is < 1 or > 10000) return Results.Problem(statusCode: 400, title: "Invalid page.");
            var items = await db.Submissions.AsNoTracking().Where(s => s.BookId == bookId).OrderByDescending(s => s.CreatedAt).ThenBy(s => s.Id)
                .Skip((page - 1) * 20).Take(21).Select(s => new { s.Id, s.DisplayName, s.CreatedAt, answers = s.Answers.Select(a => new { a.QuestionId, a.Value }).ToArray() }).ToListAsync(ct);
            return Results.Ok(new { items = items.Take(20), hasMore = items.Count > 20, page });
        });
        inbox.MapDelete("/{id:guid}", async (Guid bookId, Guid id, ClaimsPrincipal user, IPublicBooks books, SlambookDbContext db, CancellationToken ct) =>
        {
            if (!await books.IsOwnerAsync(bookId, BookEndpoints.Owner(user), ct)) return Results.NotFound();
            var response = await db.Submissions.SingleOrDefaultAsync(s => s.Id == id && s.BookId == bookId, ct);
            if (response is null) return Results.NotFound();
            db.Submissions.Remove(response); await db.SaveChangesAsync(ct); return Results.NoContent();
        });
    }
    private static IResult Receipt(Submission saved, string hash) => saved.RequestHash == hash
        ? Results.Ok(new { saved.Id }) : Results.Problem(statusCode: 409, title: "This retry key was already used for different answers.");
    public sealed record SubmitRequest(int Version, string? IdentityMode, string? DisplayName, AnswerRequest?[]? Answers, bool Agree18 = false);
    public sealed record AnswerRequest(Guid QuestionId, string? Value);
}
