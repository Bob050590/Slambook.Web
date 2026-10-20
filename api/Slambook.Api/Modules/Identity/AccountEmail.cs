using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Slambook.Api.Data;

namespace Slambook.Api.Modules.Identity;

public sealed class EmailMessage
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CreatorId { get; set; }
    public string Payload { get; set; } = "";
    public int Attempts { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset NextAttemptAt { get; set; } = DateTimeOffset.UtcNow;
}
public sealed record AccountMail(string To, string Subject, string Text);

public sealed class AccountEmail(IConfiguration configuration, IDataProtectionProvider protection)
{
    public bool Enabled => !string.IsNullOrWhiteSpace(configuration["Email:ApiKey"]) &&
        !string.IsNullOrWhiteSpace(configuration["Email:From"]) &&
        Uri.TryCreate(configuration["SLAMBOOK_PUBLIC_URL"], UriKind.Absolute, out var uri) && uri.Scheme == "https";
    public bool RequireConfirmation => configuration.GetValue("Identity:RequireConfirmedEmail", false);
    public EmailMessage Create(Creator user, string action, string token)
    {
        if (!Enabled) throw new InvalidOperationException("Account email is not configured.");
        // Fragments are not sent to web servers or included in HTTP access logs.
        var link = new Uri(new Uri(configuration["SLAMBOOK_PUBLIC_URL"]!), $"/account/{action}#userId={user.Id}&token={Uri.EscapeDataString(token)}").AbsoluteUri;
        var mail = new AccountMail(user.Email!, action == "verify" ? "Verify your SlamBook email" : "Reset your SlamBook password",
            $"{(action == "verify" ? "Confirm your email" : "Choose a new password")}: {link}\n\nThis link expires in two hours. If you did not request this, ignore this email. Never share the link.");
        return new EmailMessage { CreatorId = user.Id, Payload = protection.CreateProtector("Slambook.AccountMail.v1").Protect(JsonSerializer.Serialize(mail)) };
    }
    public AccountMail Read(string payload) => JsonSerializer.Deserialize<AccountMail>(protection.CreateProtector("Slambook.AccountMail.v1").Unprotect(payload))!;
}

public sealed class AccountEmailWorker(IServiceScopeFactory scopes, IHttpClientFactory clients, IConfiguration configuration, ILogger<AccountEmailWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<SlambookDbContext>();
                var sender = scope.ServiceProvider.GetRequiredService<AccountEmail>();
                if (sender.Enabled)
                {
                    // A DB lock serializes deliveries across workers; idempotency also covers provider retries.
                    await using var transaction = await db.Database.BeginTransactionAsync(stoppingToken);
                    await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(726193805)", stoppingToken);
                    var now = DateTimeOffset.UtcNow;
                    var messages = await db.EmailMessages.Where(m => m.NextAttemptAt <= now).OrderBy(m => m.CreatedAt).Take(10).ToListAsync(stoppingToken);
                    foreach (var message in messages)
                    {
                        if (message.CreatedAt < now.AddHours(-2) || message.Attempts >= 5) { db.EmailMessages.Remove(message); continue; }
                        try
                        {
                            var mail = sender.Read(message.Payload);
                            using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.resend.com/emails");
                            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", configuration["Email:ApiKey"]);
                            request.Headers.Add("Idempotency-Key", message.Id.ToString());
                            request.Content = JsonContent.Create(new { from = configuration["Email:From"], to = new[] { mail.To }, subject = mail.Subject, text = mail.Text });
                            using var response = await clients.CreateClient("AccountEmail").SendAsync(request, stoppingToken);
                            if (response.IsSuccessStatusCode) { db.EmailMessages.Remove(message); continue; }
                            logger.LogWarning("Account email delivery failed with status {Status}; message {MessageId} will be retried.", (int)response.StatusCode, message.Id);
                        }
                        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { throw; }
                        catch { logger.LogWarning("Account email delivery failed; message {MessageId} will be retried without logging its content.", message.Id); }
                        message.Attempts++; message.NextAttemptAt = now.AddMinutes(Math.Pow(2, message.Attempts));
                    }
                    await db.SaveChangesAsync(stoppingToken); await transaction.CommitAsync(stoppingToken);
                }
                await db.EmailMessages.Where(m => m.CreatedAt < DateTimeOffset.UtcNow.AddHours(-2) || m.Attempts >= 5).ExecuteDeleteAsync(stoppingToken);
                // Moderation evidence is retained for 30 days, then removed, including pending reports.
                await db.AbuseReports.Where(r => r.CreatedAt < DateTimeOffset.UtcNow.AddDays(-30)).ExecuteDeleteAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch { logger.LogError("Account email/safety maintenance failed; retrying without logging personal data."); }
            try { await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }
}
