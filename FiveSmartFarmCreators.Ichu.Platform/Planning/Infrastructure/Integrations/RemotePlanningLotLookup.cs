using System.Text.Json;
using FiveSmartFarmCreators.Ichu.Platform.Planning.Application.Internal.OutboundServices;

namespace FiveSmartFarmCreators.Ichu.Platform.Planning.Infrastructure.Integrations;

public sealed class RemotePlanningLotLookup(PlanningRemoteClient remote, RemotePlanningAccessControl access) : IPlanningLotLookup
{
    public async Task<Guid?> FindRanchIdAsync(Guid lotId, CancellationToken cancellationToken)
    {
        var grants = await access.GetRanchesAsync(cancellationToken);
        if (grants is null)
        {
            return null;
        }

        if (grants.Value.ValueKind != JsonValueKind.Array)
        {
            throw new PlanningUpstreamException("Iam");
        }

        foreach (var grant in grants.Value.EnumerateArray())
        {
            var ranchId = RemotePayload.Identifier(grant, "ranchId", "Iam");
            var lots = await remote.GetAsync("Cattle", $"api/v1/ranches/{ranchId}/lots", cancellationToken);
            if (lots is null)
            {
                continue;
            }

            if (lots.Value.ValueKind != JsonValueKind.Array)
            {
                throw new PlanningUpstreamException("Cattle");
            }

            if (lots.Value.EnumerateArray().Any(lot => RemotePayload.Identifier(lot, "id", "Cattle") == lotId))
            {
                return ranchId;
            }
        }

        return null;
    }
}
