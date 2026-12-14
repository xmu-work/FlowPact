using FlowPact.Application.Abstractions;
using FlowPact.Domain.Entities;
using FlowPact.Application.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FlowPact.Infrastructure.Persistence;

public static class DatabaseSetup
{
    public static async Task InitializeAsync(
        IServiceProvider services,
        IConfiguration configuration,
        CancellationToken cancellationToken = default)
    {
        if (bool.TryParse(
                configuration["Database:ApplyMigrations"],
                out var applyMigrations)
            && applyMigrations)
        {
            await using var scope = services.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<FlowPactDbContext>();
            await dbContext.Database.MigrateAsync(cancellationToken);
        }

        if (!bool.TryParse(
                configuration["Database:SeedDemoUsers"],
                out var seedDemoUsers)
            || !seedDemoUsers)
        {
            return;
        }

        await using var seedScope = services.CreateAsyncScope();
        var database = seedScope.ServiceProvider.GetRequiredService<FlowPactDbContext>();
        var hasher = seedScope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var clock = seedScope.ServiceProvider.GetRequiredService<IClock>();
        await SeedDemoUserAsync(
            database,
            hasher,
            clock,
            "user",
            "林舟",
            "user123",
            FlowPactRoles.User,
            cancellationToken);
        await SeedDemoUserAsync(
            database,
            hasher,
            clock,
            "admin",
            "系统管理员",
            "admin123",
            FlowPactRoles.Admin,
            cancellationToken);
    }

    private static async Task SeedDemoUserAsync(
        FlowPactDbContext database,
        IPasswordHasher hasher,
        IClock clock,
        string username,
        string displayName,
        string password,
        string roleCode,
        CancellationToken cancellationToken)
    {
        if (await database.Users.AnyAsync(user => user.Username == username, cancellationToken))
        {
            return;
        }

        var now = clock.UtcNow;
        var user = User.Create(
            Guid.CreateVersion7(),
            username,
            displayName,
            hasher.Hash(password),
            now);
        database.Users.Add(user);
        database.UserRoles.Add(new UserRole(user.Id, roleCode));
        await database.SaveChangesAsync(cancellationToken);
    }
}
