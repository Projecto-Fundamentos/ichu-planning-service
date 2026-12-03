using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace FiveSmartFarmCreators.Ichu.Platform.Planning.Infrastructure.Integrations;

public sealed class PlanningRemoteClient(IHttpClientFactory clients, IHttpContextAccessor accessor)
{
    public async Task<JsonElement?> GetAsync(string service, string path, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        var authorization = accessor.HttpContext?.Request.Headers.Authorization.ToString();
        if (AuthenticationHeaderValue.TryParse(authorization, out var bearer) && bearer.Scheme.Equals("Bearer", StringComparison.OrdinalIgnoreCase))
        {
            request.Headers.Authorization = bearer;
        }

        try
        {
            using var response = await clients.CreateClient(service).SendAsync(request, cancellationToken);
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.NotFound)
            {
                return null;
            }

            if (!response.IsSuccessStatusCode)
            {
                throw new PlanningUpstreamException(service);
            }

            await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var json = await JsonDocument.ParseAsync(body, cancellationToken: cancellationToken);
            return json.RootElement.Clone();
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException || exception is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            throw new PlanningUpstreamException(service);
        }
    }
}
