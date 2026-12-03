using System.Text.Json;
using FiveSmartFarmCreators.Ichu.Platform.Planning.Application.Internal.OutboundServices;

namespace FiveSmartFarmCreators.Ichu.Platform.Planning.Infrastructure.Integrations;

public sealed class RemotePlanningAccessControl(PlanningRemoteClient remote, TimeProvider clock) : IPlanningAccessControl
{
    private Task<Guid?>? _account;
    private Task<JsonElement?>? _ranches;

    public Task<Guid?> GetCurrentAccountIdAsync(CancellationToken cancellationToken) =>
        _account ??= FetchAccountAsync(cancellationToken);

    public Task<JsonElement?> GetRanchesAsync(CancellationToken cancellationToken) =>
        _ranches ??= remote.GetAsync("Iam", "api/v1/accounts/me/ranches", cancellationToken);

    public async Task<bool> CanAccessRanchAsync(Guid accountId, Guid ranchId, PlanningPermission permission, CancellationToken cancellationToken)
    {
        if (accountId != await GetCurrentAccountIdAsync(cancellationToken) || !Enum.IsDefined(permission))
        {
            return false;
        }

        var grants = await GetRanchesAsync(cancellationToken);
        if (grants is null)
        {
            return false;
        }

        if (grants.Value.ValueKind != JsonValueKind.Array)
        {
            throw new PlanningUpstreamException("Iam");
        }

        foreach (var grant in grants.Value.EnumerateArray())
        {
            if (RemotePayload.Identifier(grant, "ranchId", "Iam") != ranchId)
            {
                continue;
            }

            if (grant.TryGetProperty("expiresAt", out var expiry) && expiry.ValueKind != JsonValueKind.Null
                && (expiry.ValueKind != JsonValueKind.String || !expiry.TryGetDateTimeOffset(out var until) || until <= clock.GetUtcNow()))
            {
                continue;
            }

            var name = RemotePayload.Text(grant, "scope", "Iam");
            if (name == "Manage" || permission == PlanningPermission.ReadPlanning && name is "Read" or "ClinicalWrite"
                || permission == PlanningPermission.RecordClinicalPlanning && name == "ClinicalWrite")
            {
                return true;
            }
        }

        return false;
    }

    private async Task<Guid?> FetchAccountAsync(CancellationToken cancellationToken)
    {
        var account = await remote.GetAsync("Iam", "api/v1/accounts/me", cancellationToken);
        if (account is null)
        {
            return null;
        }

        var accountId = RemotePayload.Identifier(account.Value, "id", "Iam");
        return RemotePayload.Text(account.Value, "status", "Iam") == "Active" && accountId != Guid.Empty ? accountId : null;
    }
}
