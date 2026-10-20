using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Identity;
using Slambook.Api.Data;
using Slambook.Api.Modules.Safety;
namespace Slambook.Api.Modules.Identity;

public static class IdentityEndpoints
{
    public static void MapIdentity(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/auth").WithTags("Identity");
        group.MapGet("/csrf", (HttpContext context, IAntiforgery csrf) =>
            Results.Ok(new { token = csrf.GetAndStoreTokens(context).RequestToken }));
        group.MapPost("/register", async (RegisterRequest request, UserManager<Creator> users, SignInManager<Creator> sessions, AccountEmail mail, SlambookDbContext db, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.DisplayName) || request.DisplayName.Length > 60 ||
                !ValidEmail(request.Email) || request.Password is null || request.Password.Length is < 12 or > 128)
                return Results.Problem(statusCode: 400, title: "Use a name, valid email, and a password of 12–128 characters with uppercase, lowercase and a number.");
            if (!request.Agree18) return Results.Problem(statusCode: 400, title: "You must confirm that you are at least 18 and agree to the community rules.");
            if (mail.RequireConfirmation && !mail.Enabled) return AccountEndpoints.EmailUnavailable();
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            var user = new Creator { Id = Guid.NewGuid(), UserName = request.Email!.Trim(), Email = request.Email.Trim(), DisplayName = request.DisplayName.Trim(), AdultConfirmedAt = DateTimeOffset.UtcNow };
            var result = await users.CreateAsync(user, request.Password);
            if (!result.Succeeded)
                return Results.Problem(statusCode: 400, title: "Could not create an account. Check the password requirements or try signing in.");
            if (mail.Enabled)
            {
                db.EmailMessages.Add(mail.Create(user, "verify", await users.GenerateEmailConfirmationTokenAsync(user)));
                user.LastAccountEmailAt = DateTimeOffset.UtcNow;
                await db.SaveChangesAsync(ct);
            }
            await transaction.CommitAsync(ct);
            if (mail.RequireConfirmation) return Results.Accepted(value: new { requiresVerification = true });
            await sessions.SignInAsync(user, isPersistent: false);
            return Results.Created("/api/v1/auth/me", new { user.DisplayName, user.Email });
        }).RequireRateLimiting("auth");
        group.MapPost("/login", async (LoginRequest request, SignInManager<Creator> sessions) =>
        {
            if (!ValidEmail(request.Email) || string.IsNullOrEmpty(request.Password) || request.Password.Length > 128)
                return Results.Problem(statusCode: 401, title: "Email or password is incorrect, or sign-in is temporarily locked.");
            var result = await sessions.PasswordSignInAsync(request.Email!.Trim(), request.Password, isPersistent: false, lockoutOnFailure: true);
            return result.Succeeded ? Results.NoContent() : Results.Problem(statusCode: 401, title: "Email or password is incorrect, or sign-in is temporarily locked.");
        }).RequireRateLimiting("auth");
        group.MapGet("/me", async (HttpContext context, UserManager<Creator> users, IConfiguration configuration) =>
        {
            var user = await users.GetUserAsync(context.User);
            return user is null ? Results.Unauthorized() : Results.Ok(new { user.Id, user.DisplayName, user.Email, user.EmailConfirmed, adultConfirmed = user.AdultConfirmedAt != null, isModerator = SafetyEndpoints.IsModerator(context.User, configuration) });
        }).RequireAuthorization();
        group.MapPost("/logout", async (SignInManager<Creator> sessions) =>
        {
            await sessions.SignOutAsync(); return Results.NoContent();
        }).RequireAuthorization();
    }
    private static bool ValidEmail(string? value) => !string.IsNullOrWhiteSpace(value) && value.Length <= 254 && new EmailAddressAttribute().IsValid(value);
    public sealed record RegisterRequest(string? DisplayName, string? Email, string? Password, bool Agree18 = false);
    public sealed record LoginRequest(string? Email, string? Password);
}
