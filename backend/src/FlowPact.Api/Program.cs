using FlowPact.Api.Errors;
using FlowPact.Api.Security;
using FlowPact.Application.Administration;
using FlowPact.Application.Abstractions;
using FlowPact.Application.Authentication;
using FlowPact.Application.Diagrams;
using FlowPact.Application.Sharing;
using FlowPact.Infrastructure;
using FlowPact.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ApplicationAuthenticationService = FlowPact.Application.Authentication.AuthenticationService;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddSingleton(CreateAuthenticationSettings(builder.Configuration));
builder.Services.AddSingleton(CreateDiagramLimits(builder.Configuration));
builder.Services.AddScoped<ApplicationAuthenticationService>();
builder.Services.AddScoped<DiagramService>();
builder.Services.AddScoped<FolderService>();
builder.Services.AddScoped<DiagramLifecycleService>();
builder.Services.AddScoped<DiagramVersionService>();
builder.Services.AddScoped<DiagramMaintenanceService>();
builder.Services.AddScoped<SharingService>();
builder.Services.AddScoped<AdministrationService>();
builder.Services.AddControllers()
    .ConfigureApiBehaviorOptions(options =>
    {
        options.InvalidModelStateResponseFactory =
            ApiProblemDetails.FromInvalidModelState;
    });
builder.Services.AddProblemDetails();
builder.Services
    .AddAuthentication(SessionAuthenticationHandler.SchemeName)
    .AddScheme<AuthenticationSchemeOptions, SessionAuthenticationHandler>(
        SessionAuthenticationHandler.SchemeName,
        _ => { });
builder.Services.AddAuthorization(options =>
{
    PermissionPolicies.Configure(options);
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});

var allowedOrigins = builder.Configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>()
    ?? ["http://localhost:5173", "http://127.0.0.1:5173"];
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy => policy
        .WithOrigins(allowedOrigins)
        .AllowCredentials()
        .AllowAnyHeader()
        .AllowAnyMethod());
});

var app = builder.Build();

await DatabaseSetup.InitializeAsync(app.Services, app.Configuration);

app.UseMiddleware<ApplicationExceptionMiddleware>();
if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.UseRouting();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapGet("/api/health", () => Results.Ok(new
    {
        status = "ok",
        service = "FlowPact.Api"
    }))
    .AllowAnonymous();

app.Run();

static AuthenticationSettings CreateAuthenticationSettings(IConfiguration configuration)
{
    var hours = configuration.GetValue<double?>("Auth:SessionLifetimeHours") ?? 12;
    if (hours is <= 0 or > 24 * 30)
    {
        throw new InvalidOperationException("Auth:SessionLifetimeHours 配置无效。");
    }

    return new AuthenticationSettings(TimeSpan.FromHours(hours));
}

static DiagramLimits CreateDiagramLimits(IConfiguration configuration)
{
    var maxBytes = configuration.GetValue<int?>("DiagramLimits:MaxContentBytes")
        ?? 5 * 1024 * 1024;
    if (maxBytes < 5 * 1024 * 1024)
    {
        throw new InvalidOperationException(
            "DiagramLimits:MaxContentBytes 不能小于 5 MB。");
    }

    return new DiagramLimits(maxBytes);
}

public partial class Program;
