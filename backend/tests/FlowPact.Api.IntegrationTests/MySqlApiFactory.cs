using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace FlowPact.Api.IntegrationTests;

public sealed class MySqlApiFactory : WebApplicationFactory<Program>
{
    private readonly string connectionString = ResolveConnectionString();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:FlowPact"] = connectionString,
                ["Database:ApplyMigrations"] = "true",
                ["Database:SeedDemoUsers"] = "true",
                ["Auth:SessionLifetimeHours"] = "12",
                ["DiagramLimits:MaxContentBytes"] = "5242880",
                ["Maintenance:CleanupEnabled"] = "false"
            });
        });
    }

    private static string ResolveConnectionString()
    {
        var connectionString =
            Environment.GetEnvironmentVariable("FLOWPACT_TEST_MYSQL")
            ?? "Server=127.0.0.1;Port=3306;Database=flowpact_test;User=flowpact;Password=flowpact_dev_only";

        if (!connectionString.Contains("Database=flowpact_test", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "FLOWPACT_TEST_MYSQL 的 Database 必须以 flowpact_test 开头，防止误删开发库。");
        }

        return connectionString;
    }
}

[CollectionDefinition(Name)]
public sealed class MySqlApiCollection : ICollectionFixture<MySqlApiFactory>
{
    public const string Name = "mysql-api";
}
