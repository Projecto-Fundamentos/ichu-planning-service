using System.Text.Json;

namespace FiveSmartFarmCreators.Ichu.Platform.Planning.Infrastructure.Integrations;

internal static class RemotePayload
{
    public static JsonElement Property(JsonElement value, string name, string service)
    {
        if (value.ValueKind != JsonValueKind.Object || !value.TryGetProperty(name, out var property))
        {
            throw new PlanningUpstreamException(service);
        }

        return property;
    }

    public static Guid Identifier(JsonElement value, string name, string service)
    {
        var property = Property(value, name, service);
        return property.ValueKind == JsonValueKind.String && property.TryGetGuid(out var id)
            ? id : throw new PlanningUpstreamException(service);
    }

    public static string Text(JsonElement value, string name, string service)
    {
        var property = Property(value, name, service);
        return property.ValueKind == JsonValueKind.String
            ? property.GetString()! : throw new PlanningUpstreamException(service);
    }

    public static bool Boolean(JsonElement value, string name, string service)
    {
        var property = Property(value, name, service);
        return property.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? property.GetBoolean() : throw new PlanningUpstreamException(service);
    }
}
