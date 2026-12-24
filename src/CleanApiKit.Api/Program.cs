using CleanApiKit.Api.Common.Exceptions;
using CleanApiKit.Api.Features.Projects;
using CleanApiKit.Api.Infrastructure.Data;
using CleanApiKit.Api.Infrastructure.Logging;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole(options =>
{
    options.IncludeScopes = true;
    options.TimestampFormat = "O";
});

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddSingleton<IDbConnectionFactory, SqliteConnectionFactory>();
builder.Services.AddSingleton<SqlMigrationRunner>();
builder.Services.AddScoped<ProjectRepository>();
builder.Services.AddScoped<ProjectService>();

var app = builder.Build();

app.UseExceptionHandler();
app.UseMiddleware<CorrelationIdMiddleware>();

using (var scope = app.Services.CreateScope())
{
    var migrator = scope.ServiceProvider.GetRequiredService<SqlMigrationRunner>();
    await migrator.MigrateAsync();
}

app.MapGet("/health", () => Results.Ok(new
{
    status = "Healthy",
    service = "CleanApiKit.Api"
}));

app.MapProjectEndpoints();

app.Run();

public partial class Program;
