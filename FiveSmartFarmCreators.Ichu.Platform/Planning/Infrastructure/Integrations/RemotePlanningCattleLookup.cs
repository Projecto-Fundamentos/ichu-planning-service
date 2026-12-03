using System.Text.Json;
using FiveSmartFarmCreators.Ichu.Platform.Planning.Application.Internal.OutboundServices;

namespace FiveSmartFarmCreators.Ichu.Platform.Planning.Infrastructure.Integrations;

public sealed class RemotePlanningCattleLookup(PlanningRemoteClient remote) : IPlanningCattleLookup
{
    public async Task<bool> CattleBelongsToRanchAsync(Guid ranchId, Guid cattleId, CancellationToken cancellationToken) =>
        await remote.GetAsync("Cattle", $"api/v1/ranches/{ranchId}/cattle/{cattleId}", cancellationToken) is not null;

    public async Task<int> CountActiveCattleAsync(Guid ranchId, CancellationToken cancellationToken)
    {
        var count = 0;
        const int pageSize = 100;
        for (var page = 1; ; page++)
        {
            var result = await remote.GetAsync("Cattle", $"api/v1/ranches/{ranchId}/cattle?status=Active&page={page}&pageSize={pageSize}", cancellationToken);
            if (result is null || result.Value.ValueKind != JsonValueKind.Array)
            {
                throw new PlanningUpstreamException("Cattle");
            }

            var size = result.Value.GetArrayLength();
            count = checked(count + size);
            if (size < pageSize)
            {
                return count;
            }
        }
    }
}
