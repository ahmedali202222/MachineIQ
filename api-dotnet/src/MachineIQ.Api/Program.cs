using System.Text.Json.Serialization;
using MachineIQ.Api.Data;
using MachineIQ.Api.Services;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// ---- Database: SQL Server / Azure SQL in production, SQLite for local runs and tests ----
var provider = builder.Configuration["Database:Provider"] ?? "Sqlite";
var connection = builder.Configuration.GetConnectionString("MachineIq")
    ?? throw new InvalidOperationException("Set ConnectionStrings:MachineIq.");

builder.Services.AddDbContext<MachineIqDbContext>(options =>
{
    if (provider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase))
        options.UseSqlServer(connection, sql => sql.EnableRetryOnFailure()); // Azure SQL can drop connections briefly
    else if (provider.Equals("Sqlite", StringComparison.OrdinalIgnoreCase))
        options.UseSqlite(connection);
    else
        throw new InvalidOperationException($"Unknown Database:Provider '{provider}'. Use SqlServer or Sqlite.");
});

// ---- App services ----
builder.Services.Configure<FloorOptions>(builder.Configuration.GetSection(FloorOptions.Section));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<FloorClock>();
builder.Services.AddScoped<IJamRepository, JamRepository>();
builder.Services.AddScoped<JamService>();
builder.Services.AddScoped<ReportService>();
builder.Services.AddScoped<NoteService>();

builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<FloorRuleExceptionHandler>();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks().AddDbContextCheck<MachineIqDbContext>("database");

// The Jam helper on GitHub Pages (and the Vite dev server) call this API from the browser.
var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

// Create the tables (and the floor's machines) on first run.
if (app.Configuration.GetValue("Database:CreateOnStartup", true))
{
    using var scope = app.Services.CreateScope();
    scope.ServiceProvider.GetRequiredService<MachineIqDbContext>().Database.EnsureCreated();
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCors();

app.MapOpenApi();                 // /openapi/v1.json
app.MapScalarApiReference();      // /scalar: interactive API docs
app.MapGet("/", () => Results.Redirect("/scalar")).ExcludeFromDescription();
app.MapHealthChecks("/health");
app.MapControllers();

app.Run();

/// <summary>Exposed so the integration tests can start the app in memory.</summary>
public partial class Program { }
