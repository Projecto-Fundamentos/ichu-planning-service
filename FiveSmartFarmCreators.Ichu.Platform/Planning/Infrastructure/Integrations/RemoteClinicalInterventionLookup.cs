using System.Text.Json;
using FiveSmartFarmCreators.Ichu.Platform.Planning.Application.Internal.OutboundServices;

namespace FiveSmartFarmCreators.Ichu.Platform.Planning.Infrastructure.Integrations;

public sealed class RemoteClinicalInterventionLookup(PlanningRemoteClient remote) : IClinicalInterventionLookup
{
    public async Task<ClinicalInterventionSnapshot?> FindAsync(Guid interventionId, Guid ranchId, Guid cattleId, CancellationToken cancellationToken)
    {
        var result = await remote.GetAsync("Monitoring",
            $"api/v1/ranches/{ranchId}/cattle/{cattleId}/livestock-operations?from=0001-01-01T00:00:00Z&to=9999-12-31T23:59:59Z", cancellationToken);
        if (result is null)
        {
            return null;
        }

        if (result.Value.ValueKind != JsonValueKind.Array)
        {
            throw new PlanningUpstreamException("Monitoring");
        }

        foreach (var operation in result.Value.EnumerateArray())
        {
            if (RemotePayload.Identifier(operation, "operationId", "Monitoring") == interventionId && RemotePayload.Boolean(operation, "isClinical", "Monitoring"))
            {
                return new ClinicalInterventionSnapshot(interventionId,
                    RemotePayload.Identifier(operation, "ranchId", "Monitoring"), RemotePayload.Identifier(operation, "cattleId", "Monitoring"));
            }
        }

        return null;
    }
}
