using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FlowPact.Infrastructure.Persistence;

public sealed class FlowPactDbContextFactory : IDesignTimeDbContextFactory<FlowPactDbContext>
{
    public FlowPactDbContext CreateDbContext(string[] args)
    {
        var connectionString =
            Environment.GetEnvironmentVariable("ConnectionStrings__FlowPact")
            ?? "Server=127.0.0.1;Port=3306;Database=flowpact;User=flowpact;Password=flowpact_dev_only";
        var options = new DbContextOptionsBuilder<FlowPactDbContext>()
            .UseMySQL(connectionString, optionsBuilder =>
                optionsBuilder.MigrationsAssembly(typeof(FlowPactDbContext).Assembly.FullName))
            .Options;
        return new FlowPactDbContext(options);
    }
}
