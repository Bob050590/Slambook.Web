using Microsoft.Extensions.Configuration;
using Npgsql;
using Slambook.Api.Data;
using Xunit;

namespace Slambook.Api.Tests;
public class DatabaseSettingsTests
{
    [Fact]
    public void Hosted_postgres_URL_decodes_credentials_and_requires_TLS()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        { ["DATABASE_URL"] = "postgresql://test%40user:pw%3Bwith%3Aparts@db.internal:5433/staging_db" }).Build();
        var parsed = new NpgsqlConnectionStringBuilder(DatabaseSettings.ConnectionString(configuration));
        Assert.Equal("test@user", parsed.Username); Assert.Equal("pw;with:parts", parsed.Password);
        Assert.Equal("db.internal", parsed.Host); Assert.Equal(5433, parsed.Port); Assert.Equal("staging_db", parsed.Database); Assert.Equal(SslMode.Require, parsed.SslMode);
    }
    [Fact]
    public void Invalid_URL_does_not_echo_credentials()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["DATABASE_URL"] = "https://user:sensitive@other.example/db" }).Build();
        var error = Assert.Throws<InvalidOperationException>(() => DatabaseSettings.ConnectionString(configuration));
        Assert.DoesNotContain("sensitive", error.Message);
    }
}
