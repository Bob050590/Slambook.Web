using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;

namespace Slambook.Api.Modules.Safety;

public static class VisitorIdentity
{
    private const string Item = "Slambook.Visitor";
    public static string Hash(HttpContext context) => (string)context.Items[Item]!;
    public static async Task Establish(HttpContext context, RequestDelegate next)
    {
        if (!context.Request.Path.StartsWithSegments("/api/v1")) { await next(context); return; }
        var protector = context.RequestServices.GetRequiredService<IDataProtectionProvider>().CreateProtector("Slambook.Visitor.v1");
        string? identity = null;
        if (context.Request.Cookies.TryGetValue("slambook.visitor", out var cookie) && cookie.Length < 2048)
        {
            try { var value = protector.Unprotect(cookie); if (Guid.TryParseExact(value, "N", out _)) identity = value; }
            catch (CryptographicException) { /* Replace invalid cookies. */ }
        }
        if (identity is null)
        {
            identity = Guid.NewGuid().ToString("N");
            context.Response.Cookies.Append("slambook.visitor", protector.Protect(identity), new CookieOptions
            {
                HttpOnly = true, Secure = context.Request.IsHttps, SameSite = SameSiteMode.Strict,
                Path = "/", MaxAge = TimeSpan.FromDays(30), IsEssential = true,
            });
        }
        context.Items[Item] = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity)));
        await next(context);
    }
}
