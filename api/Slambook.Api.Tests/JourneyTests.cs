using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slambook.Api.Data;
using Xunit;

namespace Slambook.Api.Tests;

public sealed class App(bool persistentKeys = false, string environment = "Development", Dictionary<string, string>? settings = null) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var connection = Environment.GetEnvironmentVariable("SLAMBOOK_TEST_CONNECTION")
            ?? throw new InvalidOperationException("Set SLAMBOOK_TEST_CONNECTION to a dedicated PostgreSQL test database.");
        builder.UseEnvironment(environment).UseSetting("ConnectionStrings:Slambook", connection);
        builder.UseSetting("DataProtection:PersistToDatabase", persistentKeys.ToString());
        builder.UseSetting("Maintenance:Enabled", "false");
        if (settings is not null) foreach (var setting in settings) builder.UseSetting(setting.Key, setting.Value);
    }
    public async Task InitializeAsync()
    {
        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<SlambookDbContext>().Database.MigrateAsync();
    }
}

public class JourneyTests
{
    [Fact]
    public async Task Staging_csrf_accepts_https_from_loopback_proxy_only()
    {
        using var app = new App(environment: "Staging"); await app.InitializeAsync();
        var accepted = await app.Server.SendAsync(context =>
        {
            context.Connection.RemoteIpAddress = IPAddress.Loopback;
            context.Request.Method = "GET";
            context.Request.Path = "/api/v1/auth/csrf";
            context.Request.Scheme = "http";
            context.Request.Headers["X-Forwarded-Proto"] = "https";
        });
        Assert.Equal(200, accepted.Response.StatusCode);
        Assert.Contains("secure", accepted.Response.Headers.SetCookie.ToString(), StringComparison.OrdinalIgnoreCase);
        var rejected = await app.Server.SendAsync(context =>
        {
            context.Connection.RemoteIpAddress = IPAddress.Parse("203.0.113.1");
            context.Request.Method = "GET";
            context.Request.Path = "/api/v1/auth/csrf";
            context.Request.Scheme = "http";
            context.Request.Headers["X-Forwarded-Proto"] = "https";
        });
        Assert.Equal(500, rejected.Response.StatusCode);
    }

    private const string Password = "LocalTestPassword42";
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
    private static async Task Register(HttpClient client, string email)
    {
        var response = await Write(client, "auth/register", new { displayName = "Test creator", email, password = Password, agree18 = true });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Contains(response.Headers.GetValues("Set-Cookie"), cookie => cookie.Contains("slambook.session=") && cookie.Contains("httponly", StringComparison.OrdinalIgnoreCase) && cookie.Contains("samesite=strict", StringComparison.OrdinalIgnoreCase));
    }
    private static object Draft(string title = "Friendship files", int version = 0) => new { creatorDisplayName = "Alex", title, questions = new[] { "Our best memory?", "My energy?" }, version };

    [Fact]
    public async Task Ownership_csrf_question_versions_and_submission_retries_are_enforced()
    {
        using var app = new App(); await app.InitializeAsync();
        using var owner = Client(app); using var stranger = Client(app); using var guest = Client(app);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Write(guest, "books", Draft())).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await guest.PostAsJsonAsync("/api/v1/auth/register", new { })).StatusCode);
        await Register(owner, $"owner-{Guid.NewGuid():N}@example.test");
        await Register(stranger, $"stranger-{Guid.NewGuid():N}@example.test");
        Assert.Equal(HttpStatusCode.BadRequest, (await Write(owner, "books", new { creatorDisplayName = "Alex", title = " ", questions = new[] { "Hi?" } })).StatusCode);
        var created = await Write(owner, "books", Draft()); Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var book = await Json(created); var id = book.GetProperty("id").GetString();
        Assert.Equal("draft", book.GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/api/v1/books/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/api/v1/books/{id}/responses")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Write(stranger, $"books/{id}", Draft(version: 1), HttpMethod.Patch)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Write(stranger, $"books/{id}/publish", new { version = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Write(owner, $"books/{id}", Draft(version: 99), HttpMethod.Patch)).StatusCode);
        var edited = await Write(owner, $"books/{id}", Draft("Edited draft", 1), HttpMethod.Patch); Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        var published = await Write(owner, $"books/{id}/publish", new { version = 2 }); Assert.Equal(HttpStatusCode.OK, published.StatusCode);
        book = await Json(published); var slug = book.GetProperty("slug").GetString(); var version = book.GetProperty("version").GetInt32();
        var publicResult = await guest.GetAsync($"/api/v1/public/books/{slug}"); Assert.Equal(HttpStatusCode.OK, publicResult.StatusCode);
        var publicBook = await Json(publicResult);
        Assert.False(publicBook.TryGetProperty("ownerId", out _)); Assert.False(publicBook.TryGetProperty("email", out _)); Assert.False(publicBook.TryGetProperty("responses", out _));
        Assert.Equal("no-store", publicResult.Headers.CacheControl?.ToString());
        Assert.Equal(HttpStatusCode.Conflict, (await Write(owner, $"books/{id}", Draft(version: version), HttpMethod.Patch)).StatusCode);
        var questionIds = publicBook.GetProperty("questions").EnumerateArray().Select(q => q.GetProperty("id").GetGuid()).ToArray();
        var payload = new { version, agree18 = true, identityMode = "anonymous", displayName = "DO NOT STORE", answers = questionIds.Select(q => new { questionId = q, value = "A lovely memory" }).ToArray() };
        var path = $"public/books/{slug}/submissions"; var key = Guid.NewGuid().ToString();
        Assert.Equal(HttpStatusCode.BadRequest, (await Write(guest, path, new { version, agree18 = true, identityMode = "anonymous", answers = new[] { new { questionId = questionIds[0], value = "incomplete" } } }, key: Guid.NewGuid().ToString())).StatusCode);
        var first = await Write(guest, path, payload, key: key); Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        var receipt = await Json(first);
        var retry = await Write(guest, path, payload, key: key); Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        Assert.Equal(receipt.GetProperty("id").GetGuid(), (await Json(retry)).GetProperty("id").GetGuid());
        Assert.Equal(HttpStatusCode.Conflict, (await Write(guest, path, new { version, agree18 = true, identityMode = "named", displayName = "Jules", payload.answers }, key: key)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Write(guest, path, new { version, agree18 = true, identityMode = "named", displayName = "Jules", payload.answers }, key: Guid.NewGuid().ToString())).StatusCode);
        var inbox = await owner.GetFromJsonAsync<JsonElement>($"/api/v1/books/{id}/responses");
        Assert.Equal(2, inbox.GetProperty("items").GetArrayLength());
        Assert.Contains(inbox.GetProperty("items").EnumerateArray(), item => item.GetProperty("displayName").ValueKind == JsonValueKind.Null);
        Assert.DoesNotContain("DO NOT STORE", inbox.GetRawText());
        var submissionId = receipt.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NotFound, (await Write(stranger, $"books/{id}/responses/{submissionId}", method: HttpMethod.Delete)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Write(owner, $"books/{id}/responses/{submissionId}", method: HttpMethod.Delete)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Write(owner, $"books/{id}/close", new { version })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await guest.GetAsync($"/api/v1/public/books/{slug}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Write(guest, path, payload, key: Guid.NewGuid().ToString())).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Write(owner, "auth/logout")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await owner.GetAsync("/api/v1/books")).StatusCode);
    }

    [Fact]
    public async Task Database_key_ring_preserves_sessions_across_hosts()
    {
        string sessionCookie;
        using (var app = new App(persistentKeys: true))
        {
            await app.InitializeAsync(); using var client = Client(app);
            var response = await Write(client, "auth/register", new { agree18 = true, displayName = "Staging tester", email = $"keys-{Guid.NewGuid():N}@example.test", password = Password });
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            sessionCookie = response.Headers.GetValues("Set-Cookie").Single(cookie => cookie.StartsWith("slambook.session=")).Split(';')[0];
        }
        using var restarted = new App(persistentKeys: true); await restarted.InitializeAsync(); using var restored = Client(restarted);
        restored.DefaultRequestHeaders.Add("Cookie", sessionCookie);
        Assert.Equal(HttpStatusCode.OK, (await restored.GetAsync("/api/v1/auth/me")).StatusCode);
        using var scope = restarted.Services.CreateScope();
        Assert.True(await scope.ServiceProvider.GetRequiredService<SlambookDbContext>().DataProtectionKeys.AnyAsync());
    }

    [Fact]
    public async Task Themes_are_validated_persisted_and_publicly_visible_without_private_data()
    {
        using var app = new App(); await app.InitializeAsync(); using var owner = Client(app); using var guest = Client(app);
        await Register(owner, $"theme-{Guid.NewGuid():N}@example.test");
        object Payload(string theme) => new { creatorDisplayName = "Alex", title = "The lavender lore", questions = new[] { "Our best memory?" }, theme };
        Assert.Equal(HttpStatusCode.BadRequest, (await Write(owner, "books", Payload("<script>"))).StatusCode);
        var book = await Json(await Write(owner, "books", Payload("lavender")));
        var id = book.GetProperty("id").GetString(); Assert.Equal("lavender", book.GetProperty("theme").GetString());
        book = await Json(await Write(owner, $"books/{id}/publish", new { version = 1 }));
        var slug = book.GetProperty("slug").GetString();
        var published = await guest.GetFromJsonAsync<JsonElement>($"/api/v1/public/books/{slug}");
        Assert.Equal("lavender", published.GetProperty("theme").GetString());
        Assert.False(published.TryGetProperty("ownerId", out _)); Assert.False(published.TryGetProperty("responses", out _));
        var defaultBook = await Json(await Write(owner, "books", Draft())); Assert.Equal("pink", defaultBook.GetProperty("theme").GetString());
    }

    [Fact]
    public async Task Concurrent_retries_create_one_submission_and_failed_sign_ins_lock_the_account()
    {
        using var app = new App(); await app.InitializeAsync(); using var owner = Client(app); using var guest = Client(app);
        var email = $"concurrent-{Guid.NewGuid():N}@example.test"; await Register(owner, email);
        var book = await Json(await Write(owner, "books", Draft())); var id = book.GetProperty("id").GetString();
        book = await Json(await Write(owner, $"books/{id}/publish", new { version = 1 }));
        var slug = book.GetProperty("slug").GetString(); var key = Guid.NewGuid().ToString();
        var answers = book.GetProperty("questions").EnumerateArray().Select(q => new { questionId = q.GetProperty("id").GetGuid(), value = "One answer per retry" }).ToArray();
        var payload = new { version = 2, agree18 = true, identityMode = "anonymous", answers };
        await guest.GetAsync("/api/v1/auth/csrf");
        var results = await Task.WhenAll(Write(guest, $"public/books/{slug}/submissions", payload, key: key), Write(guest, $"public/books/{slug}/submissions", payload, key: key));
        Assert.All(results, response => Assert.True(response.StatusCode is HttpStatusCode.Created or HttpStatusCode.OK));
        var inbox = await owner.GetFromJsonAsync<JsonElement>($"/api/v1/books/{id}/responses"); Assert.Single(inbox.GetProperty("items").EnumerateArray());
        await Write(owner, "auth/logout");
        for (var attempt = 0; attempt < 5; attempt++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await Write(owner, "auth/login", new { email, password = "incorrect-password" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Write(owner, "auth/login", new { email, password = Password })).StatusCode);
    }

    [Fact]
    public async Task Accounts_books_and_answers_survive_a_new_application_host()
    {
        var email = $"restart-{Guid.NewGuid():N}@example.test"; string id; string slug;
        using (var app = new App())
        {
            await app.InitializeAsync(); using var owner = Client(app);
            await Register(owner, email);
            var book = await Json(await Write(owner, "books", Draft())); id = book.GetProperty("id").GetString()!;
            book = await Json(await Write(owner, $"books/{id}/publish", new { version = 1 })); slug = book.GetProperty("slug").GetString()!;
            using var guest = Client(app);
            var answers = book.GetProperty("questions").EnumerateArray().Select(q => new { questionId = q.GetProperty("id").GetGuid(), value = "Survives a restart" }).ToArray();
            Assert.Equal(HttpStatusCode.Created, (await Write(guest, $"public/books/{slug}/submissions", new { version = 2, agree18 = true, identityMode = "anonymous", answers }, key: Guid.NewGuid().ToString())).StatusCode);
        }
        using (var restarted = new App())
        {
            await restarted.InitializeAsync(); using var owner = Client(restarted); using var guest = Client(restarted);
            Assert.Equal(HttpStatusCode.NoContent, (await Write(owner, "auth/login", new { email, password = Password })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync($"/api/v1/books/{id}")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await guest.GetAsync($"/api/v1/public/books/{slug}")).StatusCode);
            var inbox = await owner.GetFromJsonAsync<JsonElement>($"/api/v1/books/{id}/responses");
            Assert.Single(inbox.GetProperty("items").EnumerateArray());
        }
    }
}
