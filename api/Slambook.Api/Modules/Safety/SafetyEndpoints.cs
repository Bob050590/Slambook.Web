using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Slambook.Api.Data;
using Slambook.Api.Modules.Books;

namespace Slambook.Api.Modules.Safety;

public static class SafetyEndpoints
{
    public static bool IsModerator(ClaimsPrincipal user, IConfiguration configuration) =>
        Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) &&
        (configuration["Safety:ModeratorIds"] ?? "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Any(value => Guid.TryParse(value, out var configured) && configured == id);

    public static void MapSafety(this WebApplication app)
    {
        app.MapGet("/api/v1/moderation/status", async (SlambookDbContext db, CancellationToken ct) => Results.Ok(new
        {
            pendingReports = await db.AbuseReports.CountAsync(r => r.Status == "pending", ct),
            oldestPendingReport = await db.AbuseReports.Where(r => r.Status == "pending").MinAsync(r => (DateTimeOffset?)r.CreatedAt, ct),
            queuedEmails = await db.EmailMessages.CountAsync(ct),
            retriedEmails = await db.EmailMessages.CountAsync(m => m.Attempts > 0, ct),
        })).RequireAuthorization("Moderator");
        app.MapPost("/api/v1/public/books/{slug}/reports", async (string slug, ReportRequest request, HttpContext context, SlambookDbContext db, CancellationToken ct) =>
        {
            if (!Valid(request)) return Invalid();
            var book = slug.Length <= 32 ? await db.Books.AsNoTracking().Include(b => b.Questions).SingleOrDefaultAsync(b => b.Slug == slug && b.Status == "published", ct) : null;
            if (book is null) return Results.NotFound();
            var evidence = JsonSerializer.Serialize(new { book.Title, book.CreatorDisplayName, questions = book.Questions.OrderBy(q => q.Order).Select(q => q.Text) });
            return await Record(db, context, book.Id, null, request, evidence, ct);
        }).RequireRateLimiting("reports");

        app.MapPost("/api/v1/books/{bookId:guid}/responses/{id:guid}/report", async (Guid bookId, Guid id, ReportRequest request, HttpContext context, SlambookDbContext db, CancellationToken ct) =>
        {
            if (!Valid(request)) return Invalid();
            var owner = BookEndpoints.Owner(context.User);
            if (!await db.Books.AnyAsync(b => b.Id == bookId && b.OwnerId == owner, ct)) return Results.NotFound();
            var response = await db.Submissions.AsNoTracking().Include(s => s.Answers).SingleOrDefaultAsync(s => s.Id == id && s.BookId == bookId, ct);
            if (response is null) return Results.NotFound();
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtext({bookId.ToString()}))", ct);
            var result = await Record(db, context, bookId, id, request,
                JsonSerializer.Serialize(new { response.DisplayName, answers = response.Answers.Select(a => new { a.QuestionId, a.Value }) }), ct);
            if (result is Microsoft.AspNetCore.Http.HttpResults.Accepted && request.BlockBrowser && response.VisitorHash is not null &&
                !await db.BlockedVisitors.AnyAsync(b => b.BookId == bookId && b.VisitorHash == response.VisitorHash, ct))
            {
                db.BlockedVisitors.Add(new BlockedVisitor { BookId = bookId, VisitorHash = response.VisitorHash });
                await db.SaveChangesAsync(ct);
            }
            await transaction.CommitAsync(ct);
            return result;
        }).RequireAuthorization().RequireRateLimiting("reports");

        var moderation = app.MapGroup("/api/v1/moderation/reports").RequireAuthorization("Moderator").RequireRateLimiting("moderation");
        moderation.MapGet("/", async (SlambookDbContext db, CancellationToken ct, int page = 1, string status = "pending") =>
        {
            if (page is < 1 or > 10000 || status is not ("pending" or "resolved")) return Invalid();
            var items = await db.AbuseReports.AsNoTracking().Where(r => r.Status == status).OrderBy(r => r.CreatedAt).ThenBy(r => r.Id)
                .Skip((page - 1) * 20).Take(21).Select(r => new { r.Id, r.BookId, r.SubmissionId, r.Reason, r.Details, r.Evidence, r.Status, r.Action, r.ReviewNote, r.CreatedAt, r.ReviewedAt }).ToListAsync(ct);
            return Results.Ok(new { items = items.Take(20), page, hasMore = items.Count > 20 });
        });
        moderation.MapPost("/{id:guid}/resolve", async (Guid id, ResolveRequest request, HttpContext context, SlambookDbContext db, CancellationToken ct) =>
        {
            if (request.Action is not ("dismiss" or "close-book" or "remove-response") || string.IsNullOrWhiteSpace(request.Note) || request.Note.Length > 1000) return Invalid();
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            var report = await db.AbuseReports.SingleOrDefaultAsync(r => r.Id == id, ct);
            if (report is null) return Results.NotFound();
            if (report.Status != "pending") return Results.Conflict(new { title = "This report has already been reviewed." });
            if (request.Action == "close-book")
            {
                await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtext({report.BookId.ToString()}))", ct);
                await db.Books.Where(b => b.Id == report.BookId && b.Status == "published").ExecuteUpdateAsync(s => s.SetProperty(b => b.Status, "closed").SetProperty(b => b.Version, b => b.Version + 1), ct);
            }
            if (request.Action == "remove-response")
            {
                if (report.SubmissionId is null) return Invalid();
                await db.Submissions.Where(s => s.Id == report.SubmissionId && s.BookId == report.BookId).ExecuteDeleteAsync(ct);
            }
            report.Status = "resolved"; report.Action = request.Action; report.ReviewNote = request.Note.Trim();
            report.ReviewedBy = BookEndpoints.Owner(context.User); report.ReviewedAt = DateTimeOffset.UtcNow;
            try { await db.SaveChangesAsync(ct); await transaction.CommitAsync(ct); }
            catch (DbUpdateConcurrencyException) { return Results.Conflict(new { title = "Another moderator already reviewed this report." }); }
            return Results.NoContent();
        });
    }

    private static async Task<IResult> Record(SlambookDbContext db, HttpContext context, Guid bookId, Guid? submissionId, ReportRequest request, string evidence, CancellationToken ct)
    {
        var reporter = context.User.Identity?.IsAuthenticated == true ? $"account:{BookEndpoints.Owner(context.User)}" : VisitorIdentity.Hash(context);
        await using var transaction = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(ct) : null;
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtext({reporter}))", ct);
        // The same pending report is acknowledged without exposing its contents or creating duplicates.
        if (await db.AbuseReports.AnyAsync(r => r.BookId == bookId && r.SubmissionId == submissionId && r.ReporterHash == reporter && r.Status == "pending", ct)) return Results.Accepted();
        var since = DateTimeOffset.UtcNow.AddDays(-1);
        if (await db.AbuseReports.CountAsync(r => r.ReporterHash == reporter && r.CreatedAt > since, ct) >= 20)
            return Results.Problem(statusCode: 429, title: "Daily report limit reached. Please try again tomorrow.");
        db.AbuseReports.Add(new AbuseReport { BookId = bookId, SubmissionId = submissionId, ReporterHash = reporter, Reason = request.Reason!, Details = request.Details?.Trim() ?? "", Evidence = evidence });
        await db.SaveChangesAsync(ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
        return Results.Accepted();
    }
    private static bool Valid(ReportRequest r) => r.Reason is "harassment" or "hate" or "sexual-content" or "personal-information" or "spam" or "other" && (r.Details?.Length ?? 0) <= 1000;
    private static IResult Invalid() => Results.Problem(statusCode: 400, title: "Choose a valid reason and keep details or review notes under 1000 characters.");
    public sealed record ReportRequest(string? Reason, string? Details, bool BlockBrowser = false);
    public sealed record ResolveRequest(string? Action, string? Note);
}
