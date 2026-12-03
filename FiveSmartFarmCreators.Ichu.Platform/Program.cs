using System.Text.Json.Serialization;
using FiveSmartFarmCreators.Ichu.Platform.Planning.Infrastructure.Configuration.Extensions;
using FiveSmartFarmCreators.Ichu.Platform.Planning.Infrastructure.Integrations;
using FiveSmartFarmCreators.Ichu.Platform.Shared.Domain.Repositories;
using FiveSmartFarmCreators.Ichu.Platform.Shared.Infrastructure.Persistence.EntityFrameworkCore.Configuration;
using FiveSmartFarmCreators.Ichu.Platform.Shared.Infrastructure.Persistence.EntityFrameworkCore.Repositories;
using FiveSmartFarmCreators.Ichu.Platform.Shared.Infrastructure.Pipeline.Middleware.Components;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using FiveSmartFarmCreators.Ichu.Platform.Planning.Infrastructure.Persistence.EntityFrameworkCore.Configuration;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers().AddJsonOptions(options =>
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddLocalization();
builder.Services.AddOpenApi();
builder.Services.AddSwaggerGen();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<PlanningRemoteClient>();
builder.Services.AddScoped<RemotePlanningAccessControl>();
builder.Services.AddAuthentication("Iam").AddScheme<AuthenticationSchemeOptions, PlanningAuthenticationHandler>("Iam", _ => { });
builder.Services.AddAuthorization();
builder.Services.AddPlanning();
builder.Services.AddScoped<FiveSmartFarmCreators.Ichu.Platform.Planning.Application.Internal.OutboundServices.IPlanningAccessControl>(services =>
    services.GetRequiredService<RemotePlanningAccessControl>());

foreach (var dependency in new[] { "Iam", "Cattle", "Monitoring" })
{
    var configured = builder.Configuration[$"Services:{dependency}:BaseUrl"]
        ?? "https://ichu-web-service.onrender.com/";
    if (!Uri.TryCreate(configured, UriKind.Absolute, out var baseUrl)
        || baseUrl.Scheme != "https" && !(baseUrl.Scheme == "http" && baseUrl.IsLoopback)
        || !string.IsNullOrEmpty(baseUrl.UserInfo) || !string.IsNullOrEmpty(baseUrl.Query) || !string.IsNullOrEmpty(baseUrl.Fragment))
    {
        throw new InvalidOperationException($"Services:{dependency}:BaseUrl must be an HTTPS origin or loopback test URL.");
    }

    builder.Services.AddHttpClient(dependency, client =>
    {
        client.BaseAddress = new Uri(baseUrl.AbsoluteUri.TrimEnd('/') + "/");
        client.Timeout = TimeSpan.FromSeconds(25);
    }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
        .RemoveAllLoggers();
}

builder.Services.AddDbContext<AppDbContext>((services, options) =>
{
    var configuration = services.GetRequiredService<IConfiguration>();
    var connection = configuration.GetConnectionString("Planning");
    if (string.IsNullOrWhiteSpace(connection) && configuration["DATABASE_URL"] is { } databaseUrl)
    {
        var url = new Uri(databaseUrl);
        var credentials = url.UserInfo.Split(':', 2);
        if (url.Scheme is not ("postgres" or "postgresql") || credentials.Length != 2)
        {
            throw new InvalidOperationException("DATABASE_URL must be a PostgreSQL connection URL.");
        }

        connection = new Npgsql.NpgsqlConnectionStringBuilder
        {
            Host = url.Host,
            Port = url.Port > 0 ? url.Port : 5432,
            Database = Uri.UnescapeDataString(url.AbsolutePath.TrimStart('/')),
            Username = Uri.UnescapeDataString(credentials[0]),
            Password = Uri.UnescapeDataString(credentials[1]),
            SslMode = Npgsql.SslMode.Require
        }.ConnectionString;
    }

    if (string.IsNullOrWhiteSpace(connection))
    {
        throw new InvalidOperationException("ConnectionStrings:Planning or DATABASE_URL must point to the dedicated Planning database.");
    }

    options.UseNpgsql(Environment.ExpandEnvironmentVariables(connection));
});
builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();
builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>();
builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
{
    var origins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? [];
    if (origins.Length > 0)
    {
        policy.WithOrigins(origins).AllowAnyMethod().AllowAnyHeader();
    }
}));

var app = builder.Build();
if (!app.Configuration.GetValue<bool>("Database:SkipMigrations"))
{
    using var scope = app.Services.CreateScope();
    await PlanningDatabaseStartup.MigrateAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>());
}

app.UseExceptionHandler();
app.UseRequestLocalization(new RequestLocalizationOptions().SetDefaultCulture("en")
    .AddSupportedCultures("en", "es").AddSupportedUICultures("en", "es"));
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapHealthChecks("/health").AllowAnonymous();
app.MapGet("/health/live", () => Results.Ok(new { service = "ichu-planning-service", status = "live" })).AllowAnonymous();
app.MapGet("/openapi/contract.json", () => Results.File(Path.Combine(AppContext.BaseDirectory, "openapi.json"), "application/json")).AllowAnonymous();
app.MapOpenApi();
app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/contract.json", "ICHU Planning v0.1.0"));
app.Run();

public partial class Program;
