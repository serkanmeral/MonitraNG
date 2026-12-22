using Microsoft.Extensions.DependencyInjection;
using MngOperations.Application.Configuration;
using MngOperations.Application.Diagnostics;
using MngOperations.Application.Interfaces;
using MngOperations.Application.Rules;
using MngOperations.Infrastructure.Clients;
using MngOperations.Infrastructure.Services;

namespace MngOperations.Infrastructure;

public static class ServiceRegistration
{
    public static IServiceCollection AddInfrastructureServices(
        this IServiceCollection services,
        MngOperationsSettings settings)
    {
        services.AddHttpClient("MngDataGateway", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(Math.Max(5, settings.DataGateway.TimeoutSeconds));
        });

        services.AddHttpClient("HealthCheck", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(5);
        });

        services.AddHttpClient("MngNotifiers", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(30);
        });

        services.AddHttpClient("MngScheduler", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(60);
        });

        services.AddHttpClient("MngKeeper", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(15);
        });

        services.AddHttpClient("MngWorkflow", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(30);
        });

        services.AddHttpClient("MngHub", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(10);
        });

        services.AddHttpClient("MngDocument", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(180);
        });

        services.AddHttpClient("MngLLM", client =>
        {
            client.BaseAddress = new Uri("http://mngllm:5030/");
            client.Timeout = TimeSpan.FromSeconds(600);
        });

        // GEÇİCİ (perf/oc-optimization): istek başına downstream çağrı ölçümü.
        services.AddScoped<OcCallStats>();

        services.AddScoped<IMngDataGatewayClient, MngDataGatewayClient>();
        services.AddScoped<IKeeperDirectoryClient, MngKeeperClient>();
        services.AddScoped<IPersonDirectory, PersonDirectoryService>();
        services.AddScoped<IGroupDirectory, GroupDirectoryService>();
        services.AddScoped<IMngNotifiersClient, MngNotifiersClient>();
        services.AddScoped<IMngHubNotificationClient, MngHubNotificationClient>();
        services.AddScoped<IMngSchedulerClient, MngSchedulerClient>();
        services.AddScoped<IMngWorkflowClient, MngWorkflowClient>();
        services.AddScoped<IInAppNotificationComposer, InAppNotificationComposer>();
        services.AddScoped<INotificationOrchestrator, NotificationOrchestratorService>();
        services.AddScoped<INotificationQueryService, NotificationQueryService>();
        services.AddSingleton<IOcEventPublisher, OcEventPublisher>();
        services.AddScoped<IHealthCheckService, HealthCheckService>();
        services.AddScoped<IMetadataCache, MetadataCacheService>();
        services.AddScoped<IMetadataCacheAdminService, MetadataCacheAdminService>();
        services.AddScoped<ICatalogService, CatalogService>();
        services.AddScoped<IWorkItemKeyGenerator, WorkItemKeyGenerator>();
        services.AddScoped<IOrgSeatLookup, OrgSeatLookup>();
        services.AddScoped<ILeaveAudienceService, LeaveAudienceService>();
        services.AddScoped<IPermissionEvaluator, PermissionEvaluator>();
        services.AddScoped<IRuleEngine, RuleEngineService>();
        services.AddScoped<ICreateDatasetRowsActionExecutor, CreateDatasetRowsActionExecutor>();
        services.AddScoped<IUpdateDatasetRowsActionExecutor, UpdateDatasetRowsActionExecutor>();
        services.AddScoped<TransitionQueryStepService>();
        services.AddScoped<IFieldBehaviorResolver, FieldBehaviorResolverService>();
        services.AddScoped<ISlaCalculator, SlaCalculatorService>();
        services.AddScoped<IWorkItemTimelineService, WorkItemTimelineService>();
        services.AddScoped<IWorkItemCommandService, WorkItemCommandService>();
        services.AddScoped<IRuntimeContextService, RuntimeContextService>();
        services.AddScoped<IWorkItemScheduleSyncService, WorkItemScheduleSyncService>();
        services.AddScoped<IWorkItemScheduleExecuteService, WorkItemScheduleExecuteService>();
        services.AddScoped<IWorkspaceAutomationService, WorkspaceAutomationService>();
        services.AddScoped<IWorkspaceFolderService, WorkspaceFolderService>();
        services.AddScoped<IWorkspaceVisibilityService, WorkspaceVisibilityService>();
        services.AddScoped<IWorkspacePackInstallService, WorkspacePackInstallService>();
        services.AddScoped<ISprintService, SprintService>();
        services.AddScoped(sp => new Lazy<IWorkItemCommandService>(
            () => sp.GetRequiredService<IWorkItemCommandService>()));
        services.AddScoped<ISlaBreachScanService, SlaBreachScanService>();
        services.AddScoped<ICrmActivityReminderService, CrmActivityReminderService>();
        services.AddScoped<IGrcIcReminderService, GrcIcReminderService>();
        services.AddScoped<IGrcIdReminderService, GrcIdReminderService>();
        services.AddScoped<IGrcIdMonthlyReportService, GrcIdMonthlyReportService>();
        services.AddScoped<IGrcRiskReminderService, GrcRiskReminderService>();
        services.AddScoped<IGrcRiskAcceptanceService, GrcRiskAcceptanceService>();
        services.AddScoped<IGrcIcAiService, GrcIcAiService>();
        services.AddScoped<ISlaBreachScanSyncService, SlaBreachScanSyncService>();
        services.AddScoped<IDeliveryReportService, DeliveryReportService>();
        services.AddScoped<IWeeklyBriefingDispatchService, WeeklyBriefingDispatchService>();
        services.AddScoped<IProjectPlanningService, ProjectPlanningService>();
        services.AddScoped(sp => new Lazy<IProjectPlanningService>(
            () => sp.GetRequiredService<IProjectPlanningService>()));

        return services;
    }
}
