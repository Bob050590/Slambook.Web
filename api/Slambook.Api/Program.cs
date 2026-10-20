using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Slambook.Api.Data;
using Slambook.Api.Modules.Books;
using Slambook.Api.Modules.Identity;
using Slambook.Api.Modules.Responses;
using Slambook.Api.Modules.Safety;
using System.Security.Claims;
using System.Diagnostics;
using System.Security.Cryptography.X509Certificates;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration["Identity:RequireConfirmedEmail"] ??= builder.Environment.IsProduction() ? "true" : "false";
// Never log request URLs (which can contain sensitive query strings) or SQL parameter values.
builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);
builder.Logging.AddFilter("Microsoft.EntityFrameworkCore.Database.Command", LogLevel.Warning);
builder.Logging.AddFilter("Microsoft.AspNetCore.Routing.EndpointMiddleware", LogLevel.Warning);
builder.Logging.AddFilter("Microsoft.AspNetCore.Http.Result", LogLevel.Warning);
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 32_768);
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
    context.ProblemDetails.Extensions["traceId"] = context.HttpContext.TraceIdentifier);
builder.Services.AddDbContext<SlambookDbContext>(options => options.UseNpgsql(DatabaseSettings.ConnectionString(builder.Configuration)));
if (builder.Configuration.GetValue<bool>("DataProtection:PersistToDatabase"))
{
    var keys = builder.Services.AddDataProtection().SetApplicationName(builder.Environment.IsProduction() ? "Slambook.Production" : "Slambook.Staging").PersistKeysToDbContext<SlambookDbContext>();
    if (builder.Configuration["DataProtection:CertificateBase64"] is { Length: > 0 } certificate)
    {
        var keyCertificate = X509CertificateLoader.LoadPkcs12(Convert.FromBase64String(certificate), builder.Configuration["DataProtection:CertificatePassword"]);
        if (!keyCertificate.HasPrivateKey) throw new InvalidOperationException("The data-protection certificate must include its private key.");
        keys.ProtectKeysWithCertificate(keyCertificate);
    }
}
builder.Services.AddIdentity<Creator, IdentityRole<Guid>>(options =>
{
    options.User.RequireUniqueEmail = true;
    options.SignIn.RequireConfirmedEmail = builder.Configuration.GetValue<bool>("Identity:RequireConfirmedEmail");
    options.Password.RequiredLength = 12;
    options.Password.RequireNonAlphanumeric = false;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
}).AddEntityFrameworkStores<SlambookDbContext>().AddDefaultTokenProviders();
builder.Services.Configure<DataProtectionTokenProviderOptions>(options => options.TokenLifespan = TimeSpan.FromHours(2));
builder.Services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.Zero);
builder.Services.AddScoped<AccountEmail>();
builder.Services.AddHttpClient("AccountEmail", client => client.Timeout = TimeSpan.FromSeconds(10));
if (builder.Configuration.GetValue("Maintenance:Enabled", true)) builder.Services.AddHostedService<AccountEmailWorker>();
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = "slambook.session";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = false;
    options.Events.OnRedirectToLogin = context => { context.Response.StatusCode = 401; return Task.CompletedTask; };
    options.Events.OnRedirectToAccessDenied = context => { context.Response.StatusCode = 403; return Task.CompletedTask; };
});
builder.Services.AddAuthorization(options => options.AddPolicy("Moderator", policy =>
    policy.RequireAuthenticatedUser().RequireAssertion(context => SafetyEndpoints.IsModerator(context.User, builder.Configuration))));
builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-CSRF-TOKEN";
    options.Cookie.Name = "slambook.csrf";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
});
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = 429;
    // Aggregate ceiling also bounds visitors who clear cookies. No raw client IPs are stored.
    options.GlobalLimiter = PartitionedRateLimiter.CreateChained(
        PartitionedRateLimiter.Create<HttpContext, string>(context => RateLimitPartition.GetFixedWindowLimiter(
            "api", _ => new FixedWindowRateLimiterOptions { PermitLimit = 1200, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 })),
        PartitionedRateLimiter.Create<HttpContext, string>(context => HttpMethods.IsGet(context.Request.Method)
            ? RateLimitPartition.GetNoLimiter("read")
            : RateLimitPartition.GetFixedWindowLimiter("writes", _ => new FixedWindowRateLimiterOptions { PermitLimit = 200, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 })));
    options.OnRejected = async (context, ct) =>
    {
        context.HttpContext.Response.Headers.RetryAfter = "60";
        await Results.Problem(statusCode: 429, title: "Too many requests. Please wait a minute and try again.").ExecuteAsync(context.HttpContext);
    };
    options.AddPolicy("auth", context => RateLimitPartition.GetFixedWindowLimiter(
        VisitorIdentity.Hash(context),
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("submissions", context => RateLimitPartition.GetFixedWindowLimiter(
        VisitorIdentity.Hash(context),
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 60, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    foreach (var (name, permits) in new[] { ("reports", 5), ("creation", 10), ("moderation", 60), ("email", 3) })
        options.AddPolicy(name, context => RateLimitPartition.GetFixedWindowLimiter(
            context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? VisitorIdentity.Hash(context),
            _ => new FixedWindowRateLimiterOptions { PermitLimit = permits, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});
builder.Services.AddScoped<IPublicBooks, PublicBooks>();
var app = builder.Build();
if (app.Environment.IsProduction())
{
    using var scope = app.Services.CreateScope();
    if (!scope.ServiceProvider.GetRequiredService<AccountEmail>().Enabled || !builder.Configuration.GetValue<bool>("Identity:RequireConfirmedEmail"))
        throw new InvalidOperationException("Production requires configured account email and confirmed email sign-in.");
    if (!(builder.Configuration["Safety:ModeratorIds"] ?? "").Split(',').Any(value => Guid.TryParse(value.Trim(), out var id) && id != Guid.Empty))
        throw new InvalidOperationException("Production requires at least one configured moderator ID.");
    if (!builder.Configuration.GetValue<bool>("DataProtection:PersistToDatabase") || string.IsNullOrWhiteSpace(builder.Configuration["DataProtection:CertificateBase64"]))
        throw new InvalidOperationException("Production requires persistent, certificate-protected data-protection keys.");
}
if (builder.Configuration.GetValue<bool>("MigrateOnly"))
{
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<SlambookDbContext>().Database.MigrateAsync();
    return;
}
app.UseExceptionHandler();
// Next.js is the loopback proxy. Retain the default loopback-only trust list.
app.UseForwardedHeaders(new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedProto,
    ForwardLimit = 1,
});
app.UseStatusCodePages();
app.Use(async (context, next) =>
{
    var started = Stopwatch.StartNew();
    var failed = false;
    try { await next(context); }
    catch { failed = true; throw; }
    finally
    {
        if (context.Request.Path.StartsWithSegments("/api/v1"))
            app.Logger.LogInformation("API {Method} completed with {StatusCode} in {ElapsedMs}ms; trace {TraceId}",
                context.Request.Method, failed ? 500 : context.Response.StatusCode, started.ElapsedMilliseconds, context.TraceIdentifier);
    }
});
app.Use(VisitorIdentity.Establish);
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/api/v1"))
    {
        context.Response.Headers.CacheControl = "no-store";
        if (!HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method))
        {
            try { await context.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(context); }
            catch (AntiforgeryValidationException)
            {
                await Results.Problem(statusCode: 400, title: "Refresh the page and try again.").ExecuteAsync(context);
                return;
            }
        }
    }
    await next();
});
if (app.Environment.IsDevelopment()) app.MapOpenApi();
app.MapGet("/health", () => Results.Ok(new { status = "healthy" }));
app.MapGet("/health/ready", async (SlambookDbContext db, CancellationToken ct) =>
    await db.Database.CanConnectAsync(ct) && !(await db.Database.GetPendingMigrationsAsync(ct)).Any()
        ? Results.Ok(new { status = "ready" }) : Results.StatusCode(503));
app.MapIdentity();
app.MapBooks();
app.MapResponses();
app.MapSafety();
app.MapAccount();
app.Run();
public partial class Program;
