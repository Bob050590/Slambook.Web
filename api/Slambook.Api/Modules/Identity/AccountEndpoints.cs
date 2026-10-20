using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Slambook.Api.Data;
using Slambook.Api.Modules.Books;
using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Slambook.Api.Modules.Identity;

public static class AccountEndpoints
{
    public static void MapAccount(this WebApplication app)
    {
        var auth = app.MapGroup("/api/v1/auth");
        auth.MapGet("/options", (AccountEmail email) => Results.Ok(new { emailEnabled = email.Enabled, requireConfirmation = email.RequireConfirmation }));
        auth.MapPost("/request-email", async (EmailRequest request, UserManager<Creator> users, AccountEmail mail, SlambookDbContext db, CancellationToken ct) =>
        {
            var started = Stopwatch.StartNew();
            if (request.Action is not ("verify" or "reset") || string.IsNullOrWhiteSpace(request.Email) || request.Email.Length > 254)
                return Results.Problem(statusCode: 400, title: "Enter a valid email and action.");
            if (!mail.Enabled) return EmailUnavailable();
            var user = await users.FindByEmailAsync(request.Email.Trim());
            if (user is not null && (request.Action == "reset" ? user.EmailConfirmed : !user.EmailConfirmed))
            {
                await using var transaction = await db.Database.BeginTransactionAsync(ct);
                await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtext({user.Id.ToString()}))", ct);
                var since = DateTimeOffset.UtcNow.AddMinutes(-5);
                await db.Entry(user).ReloadAsync(ct);
                if (user.LastAccountEmailAt is null || user.LastAccountEmailAt < since)
                {
                    var token = request.Action == "verify" ? await users.GenerateEmailConfirmationTokenAsync(user) : await users.GeneratePasswordResetTokenAsync(user);
                    db.EmailMessages.Add(mail.Create(user, request.Action, token)); user.LastAccountEmailAt = DateTimeOffset.UtcNow; await db.SaveChangesAsync(ct);
                }
                await transaction.CommitAsync(ct);
            }
            if (started.Elapsed < TimeSpan.FromMilliseconds(500)) await Task.Delay(TimeSpan.FromMilliseconds(500) - started.Elapsed, ct);
            return Results.Accepted(value: new { message = "If the account is eligible, an email will arrive shortly. Check your spam folder too." });
        }).RequireRateLimiting("email");
        auth.MapPost("/confirm-email", async (TokenRequest request, UserManager<Creator> users) =>
        {
            if (!Valid(request)) return BadToken();
            var user = await users.FindByIdAsync(request.UserId!);
            if (user is null || user.EmailConfirmed) return BadToken();
            var result = await users.ConfirmEmailAsync(user, request.Token!);
            return result.Succeeded ? Results.NoContent() : BadToken();
        }).RequireRateLimiting("email");
        auth.MapPost("/reset-password", async (TokenRequest request, UserManager<Creator> users) =>
        {
            if (!Valid(request) || request.Password is null || request.Password.Length is < 12 or > 128) return BadToken();
            var user = await users.FindByIdAsync(request.UserId!);
            if (user is null || !user.EmailConfirmed) return BadToken();
            var result = await users.ResetPasswordAsync(user, request.Token!, request.Password);
            return result.Succeeded ? Results.NoContent() : Results.Problem(statusCode: 400, title: "The link is invalid or expired, or the password does not meet the requirements.");
        }).RequireRateLimiting("email");
        auth.MapPost("/confirm-adult", async (AdultRequest request, HttpContext context, UserManager<Creator> users) =>
        {
            if (!request.Agree18) return Results.BadRequest();
            var user = (await users.GetUserAsync(context.User))!;
            user.AdultConfirmedAt = DateTimeOffset.UtcNow;
            return (await users.UpdateAsync(user)).Succeeded ? Results.NoContent() : Results.Conflict();
        }).RequireAuthorization();
        auth.MapDelete("/account", async ([FromBody] DeleteRequest request, HttpContext context, UserManager<Creator> users, SignInManager<Creator> sessions, SlambookDbContext db, CancellationToken ct) =>
        {
            var user = (await users.GetUserAsync(context.User))!;
            if (string.IsNullOrEmpty(request.Password) || request.Password.Length > 128 || !await users.CheckPasswordAsync(user, request.Password))
                return Results.Problem(statusCode: 400, title: "Enter your current password to delete your account.");
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtext({user.Id.ToString()}))", ct);
            var bookIds = db.Books.Where(b => b.OwnerId == user.Id).Select(b => b.Id);
            foreach (var bookId in await bookIds.OrderBy(id => id).ToListAsync(ct))
                await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtext({bookId.ToString()}))", ct);
            await db.Set<Slambook.Api.Modules.Responses.Answer>().Where(a => db.Submissions.Any(s => s.Id == a.SubmissionId && bookIds.Contains(s.BookId))).ExecuteDeleteAsync(ct);
            await db.EmailMessages.Where(m => m.CreatorId == user.Id).ExecuteDeleteAsync(ct);
            var result = await users.DeleteAsync(user);
            if (!result.Succeeded) return Results.Conflict();
            await transaction.CommitAsync(ct); await sessions.SignOutAsync(); return Results.NoContent();
        }).RequireAuthorization().RequireRateLimiting("auth");
    }
    private static bool Valid(TokenRequest r) => Guid.TryParse(r.UserId, out _) && r.Token is { Length: > 0 and <= 4096 };
    internal static IResult EmailUnavailable() => Results.Problem(statusCode: 503, title: "Account email is not available yet. Please contact support.");
    private static IResult BadToken() => Results.Problem(statusCode: 400, title: "This link is invalid, expired or already used. Request a new email.");
    public sealed record EmailRequest(string? Email, string? Action);
    public sealed record TokenRequest(string? UserId, string? Token, string? Password);
    public sealed record AdultRequest(bool Agree18);
    public sealed record DeleteRequest(string? Password);
}
