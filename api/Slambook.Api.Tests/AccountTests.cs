using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Slambook.Api.Data;
using Slambook.Api.Modules.Identity;
using Xunit;

namespace Slambook.Api.Tests;

public class AccountTests
{
    private static async Task<HttpResponseMessage> Write(HttpClient client, string path, object body)
    {
        var csrf = await client.GetFromJsonAsync<JsonElement>("/api/v1/auth/csrf");
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/" + path) { Content = JsonContent.Create(body) };
        request.Headers.Add("X-CSRF-TOKEN", csrf.GetProperty("token").GetString()); return await client.SendAsync(request);
    }
    [Fact]
    public async Task Email_confirmation_and_password_recovery_are_private_expiring_and_single_use()
    {
        using var app = new App(settings: new() { ["Email:ApiKey"] = "test-key-never-sent", ["Email:From"] = "test@example.test", ["SLAMBOOK_PUBLIC_URL"] = "https://slambook.example.test", ["Identity:RequireConfirmedEmail"] = "true" });
        await app.InitializeAsync(); using var client = app.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        var email = $"verify-{Guid.NewGuid():N}@example.test"; const string password = "VerifyPassword42"; const string nextPassword = "FreshPassword43";
        Assert.Equal(HttpStatusCode.Accepted, (await Write(client, "register", new { displayName = "Verify tester", email, password, agree18 = true })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Write(client, "login", new { email, password })).StatusCode);
        Guid id; string verificationToken;
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SlambookDbContext>(); var mail = scope.ServiceProvider.GetRequiredService<AccountEmail>();
            var user = await db.Users.SingleAsync(u => u.Email == email); id = user.Id;
            var queued = await db.EmailMessages.SingleAsync(m => m.CreatorId == id);
            Assert.DoesNotContain(email, queued.Payload);
            var content = mail.Read(queued.Payload); Assert.Contains("/account/verify#", content.Text);
            verificationToken = Uri.UnescapeDataString(content.Text.Split("&token=")[1].Split('\n')[0]);
        }
        Assert.Equal(HttpStatusCode.BadRequest, (await Write(client, "confirm-email", new { userId = id, token = "invalid" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Write(client, "confirm-email", new { userId = id, token = verificationToken })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Write(client, "confirm-email", new { userId = id, token = verificationToken })).StatusCode);
        // Confirmation and reset policies use separate per-browser clients to avoid the intentional three/minute email limit.
        using var recovery = app.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        var unknown = await Write(recovery, "request-email", new { email = "unknown@example.test", action = "reset" });
        Assert.Equal(HttpStatusCode.Accepted, unknown.StatusCode);
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SlambookDbContext>();
            await db.Users.Where(u => u.Id == id).ExecuteUpdateAsync(s => s.SetProperty(u => u.LastAccountEmailAt, DateTimeOffset.UtcNow.AddMinutes(-6)));
        }
        var known = await Write(recovery, "request-email", new { email, action = "reset" });
        Assert.Equal(await unknown.Content.ReadAsStringAsync(), await known.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Accepted, known.StatusCode);
        string reset;
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SlambookDbContext>(); var mail = scope.ServiceProvider.GetRequiredService<AccountEmail>();
            var content = (await db.EmailMessages.Where(m => m.CreatorId == id).ToListAsync()).Select(m => mail.Read(m.Payload)).Single(m => m.Subject.Contains("Reset"));
            reset = Uri.UnescapeDataString(content.Text.Split("&token=")[1].Split('\n')[0]);
        }
        using var session = app.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        Assert.Equal(HttpStatusCode.NoContent, (await Write(session, "login", new { email, password })).StatusCode);
        using var resetClient = app.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        Assert.Equal(HttpStatusCode.NoContent, (await Write(resetClient, "reset-password", new { userId = id, token = reset, password = nextPassword })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Write(resetClient, "reset-password", new { userId = id, token = reset, password = "AnotherPassword44" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await session.GetAsync("/api/v1/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Write(session, "login", new { email, password })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Write(session, "login", new { email, password = nextPassword })).StatusCode);
        using var expiration = app.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        string expired;
        using (var scope = app.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<Creator>>();
            expired = await users.GeneratePasswordResetTokenAsync((await users.FindByIdAsync(id.ToString()))!);
        }
        app.Services.GetRequiredService<IOptions<DataProtectionTokenProviderOptions>>().Value.TokenLifespan = TimeSpan.FromSeconds(-1);
        Assert.Equal(HttpStatusCode.BadRequest, (await Write(expiration, "reset-password", new { userId = id, token = expired, password = "ExpiredPassword45" })).StatusCode);
    }
}
