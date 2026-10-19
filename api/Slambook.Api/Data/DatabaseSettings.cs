using Npgsql;
namespace Slambook.Api.Data;

public static class DatabaseSettings
{
    public static string ConnectionString(IConfiguration configuration)
    {
        var configured = configuration.GetConnectionString("Slambook");
        if (!string.IsNullOrWhiteSpace(configured)) return configured;
        if (!Uri.TryCreate(configuration["DATABASE_URL"], UriKind.Absolute, out var url) ||
            url.Scheme is not ("postgres" or "postgresql") || string.IsNullOrEmpty(url.Host))
            throw new InvalidOperationException("Configure ConnectionStrings:Slambook or a PostgreSQL DATABASE_URL.");
        var credentials = url.UserInfo.Split(':', 2);
        if (credentials.Length != 2 || url.AbsolutePath.Length < 2)
            throw new InvalidOperationException("DATABASE_URL must include a database and credentials.");
        return new NpgsqlConnectionStringBuilder
        {
            Host = url.Host, Port = url.Port > 0 ? url.Port : 5432,
            Database = Uri.UnescapeDataString(url.AbsolutePath.TrimStart('/')),
            Username = Uri.UnescapeDataString(credentials[0]), Password = Uri.UnescapeDataString(credentials[1]),
            SslMode = SslMode.Require,
        }.ConnectionString;
    }
}
