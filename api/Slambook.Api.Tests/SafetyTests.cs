using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slambook.Api.Data;
using Slambook.Api.Modules.Identity;
using Xunit;

namespace Slambook.Api.Tests;

public class SafetyTests
{
    private const string Password = "SafetyTestPassword42";
    private static HttpClient Client(App app) => app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
    private static async Task<JsonElement> Json(HttpResponseMessage response) => await response.Content.ReadFromJsonAsync<JsonElement>();
    private static async Task<HttpResponseMessage> Write(HttpClient client, string path, object? body = null, HttpMethod? method = null, string? key = null)
    {
        var csrf = await client.GetFromJsonAsync<JsonElement>("/api/v1/auth/csrf");
        var request = new HttpRequestMessage(method ?? HttpMethod.Post, "/api/v1/" + path) { Content = JsonContent.Create(body) };
        request.Headers.Add("X-CSRF-TOKEN", csrf.GetProperty("token").GetString());
        if (key is not null) request.Headers.Add("Idempotency-Key", key);
        return await client.SendAsync(request);
    }
    private static async Task Register(HttpClient client, string? email = null) => Assert.Equal(HttpStatusCode.Created,
        (await Write(client, "auth/register", new { displayName = "Safety tester", email = email ?? $"safety-{Guid.NewGuid():N}@example.test", password = Password, agree18 = true })).StatusCode);
    private static async Task<JsonElement> Publish(HttpClient owner)
    {
        var draft = await Json(await Write(owner, "books", new { creatorDisplayName = "Safety tester", title = "Safety test", questions = new[] { "Your memory?" } }));
        return await Json(await Write(owner, $"books/{draft.GetProperty("id").GetString()}/publish", new { version = 1 }));
    }
    private static object Answers(JsonElement book, bool agree18 = true) => new { agree18, version = 2, identityMode = "anonymous", answers = book.GetProperty("questions").EnumerateArray().Select(q => new { questionId = q.GetProperty("id").GetGuid(), value = "A private memory" }).ToArray() };

    [Fact]
    public async Task Reports_are_private_moderators_are_configured_and_browser_blocks_are_enforced()
    {
        var moderatorId = Guid.NewGuid();
        using var app = new App(settings: new() { ["Safety:ModeratorIds"] = moderatorId.ToString() }); await app.InitializeAsync();
        using var owner = Client(app); using var guest = Client(app); using var stranger = Client(app); using var moderator = Client(app);
        await Register(owner); await Register(stranger);
        using (var scope = app.Services.CreateScope())
        {
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<Creator>>();
            var email = $"moderator-{moderatorId:N}@example.test";
            Assert.True((await manager.CreateAsync(new Creator { Id = moderatorId, UserName = email, Email = email, DisplayName = "Moderator", AdultConfirmedAt = DateTimeOffset.UtcNow }, Password)).Succeeded);
            Assert.Equal(HttpStatusCode.NoContent, (await Write(moderator, "auth/login", new { email, password = Password })).StatusCode);
        }
        var book = await Publish(owner); var bookId = book.GetProperty("id").GetGuid(); var slug = book.GetProperty("slug").GetString();
        var submission = await Json(await Write(guest, $"public/books/{slug}/submissions", Answers(book), key: Guid.NewGuid().ToString()));
        var id = submission.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NotFound, (await Write(stranger, $"books/{bookId}/responses/{id}/report", new { reason = "harassment" })).StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, (await Write(owner, $"books/{bookId}/responses/{id}/report", new { reason = "harassment", details = "Please review", blockBrowser = true })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Write(guest, $"public/books/{slug}/submissions", Answers(book), key: Guid.NewGuid().ToString())).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Write(stranger, $"public/books/{slug}/submissions", Answers(book), key: Guid.NewGuid().ToString())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync("/api/v1/moderation/reports")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.GetAsync("/api/v1/moderation/reports")).StatusCode);
        var queue = await moderator.GetFromJsonAsync<JsonElement>("/api/v1/moderation/reports");
        var report = queue.GetProperty("items").EnumerateArray().Single(r => r.GetProperty("bookId").GetGuid() == bookId);
        Assert.Contains("A private memory", report.GetProperty("evidence").GetString());
        Assert.DoesNotContain("reporterHash", report.GetRawText());
        var inbox = await owner.GetStringAsync($"/api/v1/books/{bookId}/responses");
        Assert.DoesNotContain("visitorHash", inbox);
        Assert.Equal(HttpStatusCode.NoContent, (await Write(moderator, $"moderation/reports/{report.GetProperty("id").GetGuid()}/resolve", new { action = "remove-response", note = "Confirmed harassment" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Write(moderator, $"moderation/reports/{report.GetProperty("id").GetGuid()}/resolve", new { action = "dismiss", note = "Second review" })).StatusCode);
        var duplicates = await Task.WhenAll(Write(guest, $"public/books/{slug}/reports", new { reason = "spam" }), Write(guest, $"public/books/{slug}/reports", new { reason = "spam" }));
        Assert.All(duplicates, result => Assert.Equal(HttpStatusCode.Accepted, result.StatusCode));
        queue = await moderator.GetFromJsonAsync<JsonElement>("/api/v1/moderation/reports");
        var publicReport = queue.GetProperty("items").EnumerateArray().Single(r => r.GetProperty("bookId").GetGuid() == bookId);
        Assert.Equal(HttpStatusCode.NoContent, (await Write(moderator, $"moderation/reports/{publicReport.GetProperty("id").GetGuid()}/resolve", new { action = "close-book", note = "Confirmed spam" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await guest.GetAsync($"/api/v1/public/books/{slug}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Write(stranger, $"public/books/{slug}/submissions", Answers(book), key: Guid.NewGuid().ToString())).StatusCode);
    }

    [Fact]
    public async Task Closing_a_book_serializes_with_answers_and_rejects_later_submissions()
    {
        using var app = new App(); await app.InitializeAsync(); using var owner = Client(app); using var guest = Client(app);
        await Register(owner); var book = await Publish(owner); var id = book.GetProperty("id").GetGuid(); var slug = book.GetProperty("slug").GetString();
        await guest.GetAsync("/api/v1/auth/csrf");
        var results = await Task.WhenAll(Write(owner, $"books/{id}/close", new { version = 2 }), Write(guest, $"public/books/{slug}/submissions", Answers(book), key: Guid.NewGuid().ToString()));
        Assert.Equal(HttpStatusCode.OK, results[0].StatusCode);
        Assert.True(results[1].StatusCode is HttpStatusCode.Created or HttpStatusCode.NotFound);
        Assert.Equal(HttpStatusCode.NotFound, (await Write(guest, $"public/books/{slug}/submissions", Answers(book), key: Guid.NewGuid().ToString())).StatusCode);
    }

    [Fact]
    public async Task Age_limits_durable_quotas_retries_and_deletion_work_together()
    {
        using var app = new App(); await app.InitializeAsync(); using var owner = Client(app); using var guest = Client(app); using var stranger = Client(app);
        Assert.Equal(HttpStatusCode.BadRequest, (await Write(owner, "auth/register", new { displayName = "Too young", email = $"age-{Guid.NewGuid():N}@example.test", password = Password })).StatusCode);
        await Register(owner); await Register(stranger);
        var book = await Publish(owner); var id = book.GetProperty("id").GetGuid(); var slug = book.GetProperty("slug").GetString();
        Assert.Equal(HttpStatusCode.BadRequest, (await Write(guest, $"public/books/{slug}/submissions", Answers(book, false), key: Guid.NewGuid().ToString())).StatusCode);
        var firstKey = Guid.NewGuid().ToString();
        for (var i = 0; i < 5; i++) Assert.Equal(HttpStatusCode.Created, (await Write(guest, $"public/books/{slug}/submissions", Answers(book), key: i == 0 ? firstKey : Guid.NewGuid().ToString())).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await Write(guest, $"public/books/{slug}/submissions", Answers(book), key: Guid.NewGuid().ToString())).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Write(guest, $"public/books/{slug}/submissions", Answers(book), key: firstKey)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Write(stranger, $"books/{id}", method: HttpMethod.Delete)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Write(owner, $"books/{id}", method: HttpMethod.Delete)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await guest.GetAsync($"/api/v1/public/books/{slug}")).StatusCode);
        book = await Publish(owner); id = book.GetProperty("id").GetGuid(); slug = book.GetProperty("slug").GetString();
        Assert.Equal(HttpStatusCode.Created, (await Write(guest, $"public/books/{slug}/submissions", Answers(book), key: Guid.NewGuid().ToString())).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Write(owner, "auth/account", new { password = "wrong" }, HttpMethod.Delete)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Write(owner, "auth/account", new { password = Password }, HttpMethod.Delete)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await owner.GetAsync("/api/v1/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await guest.GetAsync($"/api/v1/public/books/{slug}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await stranger.GetAsync("/api/v1/auth/me")).StatusCode);
        using var scope = app.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<SlambookDbContext>();
        Assert.False(await db.Submissions.AnyAsync(s => s.BookId == id));
    }
}
