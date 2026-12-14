using FlowPact.Application.Abstractions;
using FlowPact.Infrastructure.Background;
using FlowPact.Infrastructure.Persistence;
using FlowPact.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FlowPact.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("FlowPact")
            ?? throw new InvalidOperationException(
                "ConnectionStrings:FlowPact 未配置，无法连接 MySQL。");
        services.AddDbContext<FlowPactDbContext>(options =>
            options.UseMySQL(
                connectionString,
                mysql => mysql.MigrationsAssembly(
                    typeof(FlowPactDbContext).Assembly.FullName)));

        services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<ISessionRepository, SessionRepository>();
        services.AddScoped<IFolderRepository, FolderRepository>();
        services.AddScoped<IDiagramRepository, DiagramRepository>();
        services.AddScoped<ISharingRepository, SharingRepository>();
        services.AddScoped<IAdminRepository, AdminRepository>();
        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.AddSingleton<ISecretTokenService, SecretTokenService>();
        services.AddSingleton<IClock, SystemClock>();
        services.AddScoped<IAuditLogWriter, AuditLogWriter>();

        if (!bool.TryParse(
                configuration["Maintenance:CleanupEnabled"],
                out var cleanupEnabled)
            || cleanupEnabled)
        {
            services.AddHostedService<ExpiredDiagramCleanupWorker>();
        }

        return services;
    }
}
