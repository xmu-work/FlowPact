using Microsoft.AspNetCore.Authorization;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddProblemDetails();

var app = builder.Build();

app.UseExceptionHandler();
if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.MapControllers();
app.MapGet("/api/health", () => Results.Ok(new
    {
        status = "ok",
        service = "FlowPact.Api"
    }))
    .AllowAnonymous();

app.Run();

public partial class Program;
