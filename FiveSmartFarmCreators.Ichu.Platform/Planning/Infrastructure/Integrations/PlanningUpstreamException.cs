namespace FiveSmartFarmCreators.Ichu.Platform.Planning.Infrastructure.Integrations;

public sealed class PlanningUpstreamException(string dependency) : Exception($"The {dependency} service is unavailable.");
