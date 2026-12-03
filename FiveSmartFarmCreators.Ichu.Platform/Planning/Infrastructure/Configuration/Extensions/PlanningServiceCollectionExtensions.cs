using FiveSmartFarmCreators.Ichu.Platform.Planning.Application.CommandServices;
using FiveSmartFarmCreators.Ichu.Platform.Planning.Application.Internal.CommandServices;
using FiveSmartFarmCreators.Ichu.Platform.Planning.Application.Internal.OutboundServices;
using FiveSmartFarmCreators.Ichu.Platform.Planning.Application.Internal.QueryServices;
using FiveSmartFarmCreators.Ichu.Platform.Planning.Application.QueryServices;
using FiveSmartFarmCreators.Ichu.Platform.Planning.Domain.Repositories;
using FiveSmartFarmCreators.Ichu.Platform.Planning.Domain.Services;
using FiveSmartFarmCreators.Ichu.Platform.Planning.Infrastructure.Persistence.EntityFrameworkCore.Repositories;
using Microsoft.Extensions.DependencyInjection.Extensions;
using FiveSmartFarmCreators.Ichu.Platform.Planning.Infrastructure.Integrations;

namespace FiveSmartFarmCreators.Ichu.Platform.Planning.Infrastructure.Configuration.Extensions;

/// <summary>
///     Registers the Planning context. The host registers the Planning database context, unit of work and authenticated HTTP integration clients.
/// </summary>
public static class PlanningServiceCollectionExtensions
{
    public static IServiceCollection AddPlanning(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<IPlanningCampaignRepository, PlanningCampaignRepository>();
        services.AddScoped<IPlannedActivityRepository, PlannedActivityRepository>();
        services.AddScoped<IWithdrawalPeriodRepository, WithdrawalPeriodRepository>();
        services.AddScoped<INutritionPlanRepository, NutritionPlanRepository>();
        services.AddScoped<IPlanningAccessControl, RemotePlanningAccessControl>();
        services.AddScoped<IPlanningCattleLookup, RemotePlanningCattleLookup>();
        services.AddScoped<IPlanningLotLookup, RemotePlanningLotLookup>();
        services.AddScoped<IClinicalInterventionLookup, RemoteClinicalInterventionLookup>();
        services.AddScoped<IPlanningTransaction, PlanningTransaction>();
        services.AddScoped<NutritionPlanScheduler>();
        services.AddScoped<PlanningReminderPolicy>();
        services.AddScoped<PlanningGuard>();
        services.AddScoped<IPlanningCampaignCommandService, PlanningCampaignCommandService>();
        services.AddScoped<IPlannedActivityCommandService, PlannedActivityCommandService>();
        services.AddScoped<IWithdrawalPeriodCommandService, WithdrawalPeriodCommandService>();
        services.AddScoped<INutritionPlanCommandService, NutritionPlanCommandService>();
        services.AddScoped<IPlanningCampaignQueryService, PlanningCampaignQueryService>();
        services.AddScoped<IPlannedActivityQueryService, PlannedActivityQueryService>();
        services.AddScoped<IWithdrawalPeriodQueryService, WithdrawalPeriodQueryService>();
        services.AddScoped<INutritionPlanQueryService, NutritionPlanQueryService>();
        services.AddScoped<IPlanningReminderQueryService, PlanningReminderQueryService>();
        return services;
    }
}
