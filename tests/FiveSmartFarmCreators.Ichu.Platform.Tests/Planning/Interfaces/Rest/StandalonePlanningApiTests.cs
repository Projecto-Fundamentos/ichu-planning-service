using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace FiveSmartFarmCreators.Ichu.Platform.Tests.Planning.Interfaces.Rest;

public sealed class PlanningDatabaseFactAttribute : FactAttribute
{
    public PlanningDatabaseFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("PLANNING_TEST_POSTGRES")))
        {
            Skip = "Set PLANNING_TEST_POSTGRES to an isolated PostgreSQL test database.";
        }
    }
}

public sealed class PlanningApiFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Planning"] = Environment.GetEnvironmentVariable("PLANNING_TEST_POSTGRES")
        }));
        builder.ConfigureTestServices(services =>
        {
            foreach (var dependency in new[] { "Iam", "Cattle", "Monitoring" })
            {
                services.AddHttpClient(dependency).ConfigurePrimaryHttpMessageHandler(() => new PlanningUpstreamStub());
            }
        });
    }

    public HttpClient Authenticated(string token = "test-manager")
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }
}

internal sealed class PlanningUpstreamStub : HttpMessageHandler
{
    internal static readonly Guid RanchId = Guid.Parse("10000000-0000-0000-0000-000000000001");
    internal static readonly Guid CattleId = Guid.Parse("20000000-0000-0000-0000-000000000001");
    internal static readonly Guid LotId = Guid.Parse("30000000-0000-0000-0000-000000000001");
    internal static readonly Guid InterventionId = Guid.Parse("40000000-0000-0000-0000-000000000001");

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var token = request.Headers.Authorization?.Parameter;
        if (token == "test-down")
        {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        }

        if (token == "test-malformed")
        {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { id = 123, status = "Active" }) });
        }

        if (token is not ("test-manager" or "test-read" or "test-vet"))
        {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));
        }

        var uri = request.RequestUri!;
        object? body = uri.AbsolutePath switch
        {
            "/api/v1/accounts/me" => new { id = Guid.Parse("50000000-0000-0000-0000-000000000001"), status = "Active" },
            "/api/v1/accounts/me/ranches" => new[] { new { ranchId = RanchId, scope = token == "test-manager" ? "Manage" : token == "test-vet" ? "ClinicalWrite" : "Read", expiresAt = (DateTimeOffset?)null } },
            var path when path.EndsWith($"/cattle/{CattleId}") => new { id = CattleId, ranchId = RanchId },
            var path when path.EndsWith("/lots") => new[] { new { id = LotId, ranchId = RanchId } },
            var path when path.EndsWith("/livestock-operations") => new[] { new { operationId = InterventionId, ranchId = RanchId, cattleId = CattleId, isClinical = true } },
            var path when path.EndsWith("/cattle") => Enumerable.Range(0, uri.Query.Contains("page=3&") ? 1 : 100).Select(_ => new { id = Guid.NewGuid() }).ToArray(),
            _ => null
        };
        return Task.FromResult(body is null
            ? new HttpResponseMessage(HttpStatusCode.NotFound)
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(body) });
    }
}

public sealed class StandalonePlanningApiTests : IClassFixture<PlanningApiFactory>
{
    private readonly PlanningApiFactory _factory;
    private static Guid Ranch => PlanningUpstreamStub.RanchId;
    private static Guid Cattle => PlanningUpstreamStub.CattleId;
    private static Guid Lot => PlanningUpstreamStub.LotId;

    public StandalonePlanningApiTests(PlanningApiFactory factory) => _factory = factory;

    [PlanningDatabaseFact]
    public async Task EveryPublishedPlanningOperation_WorksWithDedicatedPostgresAndHttpDependencies()
    {
        using var client = _factory.Authenticated();
        var day = DateTimeOffset.UtcNow.AddDays(1);
        var campaign = await PostAsync(client, $"api/v1/ranches/{Ranch}/planning-campaigns", new
        {
            name = "Standalone " + Guid.NewGuid(), kind = "Sanitary", startsOn = "2026-01-01", endsOn = "2030-12-31"
        });
        var campaignId = campaign.GetProperty("id").GetGuid();
        await GetAsync(client, $"api/v1/ranches/{Ranch}/planning-campaigns");
        await GetAsync(client, $"api/v1/planning-campaigns/{campaignId}");
        var activity = await PostAsync(client, $"api/v1/ranches/{Ranch}/planned-activities", new
        {
            campaignId, cattleId = Cattle, title = "Vaccination", scheduledAt = day
        });
        var activityId = activity.GetProperty("id").GetGuid();
        await GetAsync(client, $"api/v1/planned-activities/{activityId}");
        await GetAsync(client, $"api/v1/ranches/{Ranch}/calendar?from=2026-01-01T00:00:00Z&to=2030-12-31T00:00:00Z");
        var reminders = await GetAsync(client, $"api/v1/ranches/{Ranch}/planning-reminders?leadDays=3");
        Assert.Contains(reminders.EnumerateArray(), r => r.GetProperty("activityId").GetGuid() == activityId);
        await PostAsync(client, $"api/v1/planned-activities/{activityId}/applications", new
        {
            cattleId = Cattle, appliedAt = day, interventionId = PlanningUpstreamStub.InterventionId
        });
        var applications = await GetAsync(client, $"api/v1/planned-activities/{activityId}/applications");
        Assert.Single(applications.EnumerateArray());
        await PostAsync(client, $"api/v1/planned-activities/{activityId}/follow-ups", new { dueAt = day.AddDays(2) });
        Assert.Single((await GetAsync(client, $"api/v1/planned-activities/{activityId}/follow-ups")).EnumerateArray());
        await PostAsync(client, $"api/v1/ranches/{Ranch}/withdrawal-periods", new
        {
            cattleId = Cattle, interventionId = PlanningUpstreamStub.InterventionId, startsAt = day, endsAt = day.AddDays(7)
        });
        Assert.NotEmpty((await GetAsync(client, $"api/v1/ranches/{Ranch}/withdrawal-periods?cattleId={Cattle}")).EnumerateArray());
        var start = DateOnly.FromDateTime(DateTime.UtcNow).AddYears(30).AddDays(Random.Shared.Next(1, 10000));
        await PostAsync(client, $"api/v1/lots/{Lot}/nutrition-plans", new
        {
            name = "Forage plan", validFrom = start, validTo = start,
            items = new[] { new { feed = "Hay", kind = "Forage", kilogramsPerHeadPerDay = 5.125m } }
        });
        await GetAsync(client, $"api/v1/lots/{Lot}/nutrition-plans");
        var current = await GetAsync(client, $"api/v1/lots/{Lot}/nutrition-plans/current?on={start:yyyy-MM-dd}");
        Assert.Equal(5.125m, current.GetProperty("items")[0].GetProperty("kilogramsPerHeadPerDay").GetDecimal());

        using var restarted = new PlanningApiFactory();
        using var afterRestart = restarted.Authenticated();
        Assert.Equal(campaignId, (await GetAsync(afterRestart, $"api/v1/planning-campaigns/{campaignId}")).GetProperty("id").GetGuid());
    }

    [PlanningDatabaseFact]
    public async Task MissingToken_IsRejectedForAllSixteenOperations()
    {
        using var client = _factory.CreateClient();
        var routes = new[]
        {
            ("GET", $"ranches/{Ranch}/planning-campaigns"), ("POST", $"ranches/{Ranch}/planning-campaigns"),
            ("GET", $"planning-campaigns/{Guid.NewGuid()}"), ("POST", $"ranches/{Ranch}/planned-activities"),
            ("GET", $"planned-activities/{Guid.NewGuid()}"), ("GET", $"planned-activities/{Guid.NewGuid()}/applications"),
            ("POST", $"planned-activities/{Guid.NewGuid()}/applications"), ("GET", $"planned-activities/{Guid.NewGuid()}/follow-ups"),
            ("POST", $"planned-activities/{Guid.NewGuid()}/follow-ups"), ("GET", $"ranches/{Ranch}/calendar"),
            ("GET", $"ranches/{Ranch}/planning-reminders"), ("GET", $"ranches/{Ranch}/withdrawal-periods"),
            ("POST", $"ranches/{Ranch}/withdrawal-periods"), ("GET", $"lots/{Lot}/nutrition-plans"),
            ("POST", $"lots/{Lot}/nutrition-plans"), ("GET", $"lots/{Lot}/nutrition-plans/current")
        };
        foreach (var (method, route) in routes)
        {
            using var response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(method), "api/v1/" + route));
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        }
    }

    [PlanningDatabaseFact]
    public async Task ReadAndClinicalGrants_DoNotPermitCampaignManagement()
    {
        foreach (var token in new[] { "test-read", "test-vet" })
        {
            using var client = _factory.Authenticated(token);
            await GetAsync(client, $"api/v1/ranches/{Ranch}/planning-campaigns");
            using var response = await client.PostAsJsonAsync($"api/v1/ranches/{Ranch}/planning-campaigns", new
            {
                name = "Forbidden", kind = "Sanitary", startsOn = "2026-01-01", endsOn = "2026-12-31"
            });
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }
    }

    [PlanningDatabaseFact]
    public async Task RejectedTokenAndUnavailableIam_DoNotGrantAccess()
    {
        foreach (var (token, expected) in new[] { ("test-invalid", HttpStatusCode.Unauthorized), ("test-down", HttpStatusCode.ServiceUnavailable), ("test-malformed", HttpStatusCode.ServiceUnavailable) })
        {
            using var client = _factory.Authenticated(token);
            using var response = await client.GetAsync($"api/v1/ranches/{Ranch}/planning-campaigns");
            Assert.Equal(expected, response.StatusCode);
            Assert.DoesNotContain("Exception", await response.Content.ReadAsStringAsync());
        }
    }

    [PlanningDatabaseFact]
    public async Task InvalidDatesQueriesAndUnknownRanches_RetainDomainErrors()
    {
        using var client = _factory.Authenticated();
        using var campaign = await client.PostAsJsonAsync($"api/v1/ranches/{Ranch}/planning-campaigns", new
        {
            name = "Invalid", kind = "Sanitary", startsOn = "2027-01-01", endsOn = "2026-01-01"
        });
        Assert.Equal(HttpStatusCode.BadRequest, campaign.StatusCode);
        using var calendar = await client.GetAsync($"api/v1/ranches/{Ranch}/calendar?from=2027-01-01T00:00:00Z&to=2026-01-01T00:00:00Z");
        Assert.Equal(HttpStatusCode.BadRequest, calendar.StatusCode);
        using var reminders = await client.GetAsync($"api/v1/ranches/{Ranch}/planning-reminders?leadDays=31");
        Assert.Equal(HttpStatusCode.BadRequest, reminders.StatusCode);
        using var denied = await client.GetAsync($"api/v1/ranches/{Guid.NewGuid()}/planning-campaigns");
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
    }

    [PlanningDatabaseFact]
    public async Task ConcurrencyFailure_ReturnsLocalizedProblemWithoutResourceResolutionFailure()
    {
        using var scope = _factory.Services.CreateScope();
        var handler = scope.ServiceProvider.GetServices<IExceptionHandler>().Single();
        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        context.Request.Headers.Accept = "application/problem+json";
        context.Response.Body = new MemoryStream();
        Assert.True(await handler.TryHandleAsync(context, new DbUpdateConcurrencyException("test conflict"), CancellationToken.None));
        Assert.Equal(409, context.Response.StatusCode);
        context.Response.Body.Position = 0;
        var body = await new StreamReader(context.Response.Body).ReadToEndAsync();
        Assert.Contains("concurrent", body, StringComparison.OrdinalIgnoreCase);
    }

    [PlanningDatabaseFact]
    public async Task RemoteHerdCount_FollowsEveryPage()
    {
        using var client = _factory.Authenticated();
        var activity = await PostAsync(client, $"api/v1/ranches/{Ranch}/planned-activities", new
        {
            title = "Whole herd " + Guid.NewGuid(), scheduledAt = DateTimeOffset.UtcNow.AddDays(1)
        });
        var reminders = await GetAsync(client, $"api/v1/ranches/{Ranch}/planning-reminders");
        var reminder = reminders.EnumerateArray().Single(r => r.GetProperty("activityId").GetGuid() == activity.GetProperty("id").GetGuid());
        Assert.Equal(201, reminder.GetProperty("pendingCattleCount").GetInt32());
    }

    private static async Task<JsonElement> PostAsync(HttpClient client, string path, object body)
    {
        using var response = await client.PostAsJsonAsync(path, body);
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.Created, $"POST {path}: {(int)response.StatusCode} {text}");
        using var json = JsonDocument.Parse(text);
        return json.RootElement.Clone();
    }

    private static async Task<JsonElement> GetAsync(HttpClient client, string path)
    {
        using var response = await client.GetAsync(path);
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"GET {path}: {(int)response.StatusCode} {text}");
        using var json = JsonDocument.Parse(text);
        return json.RootElement.Clone();
    }
}
