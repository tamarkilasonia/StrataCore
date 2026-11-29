using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using OrchardCore.Data;
using OrchardCore.Data.Migration;
using OrchardCore.Modules;
using OrchardCore.Navigation;
using OrchardCore.Security.Permissions;
using StrataCore.Application.Approvals;
using StrataCore.Approvals.Api;
using StrataCore.Approvals.Services;
using StrataCore.Documents.Services;
using StrataCore.Workspace;
using StrataCore.Workspace.Services;

namespace StrataCore.Approvals;

public sealed class Startup : StartupBase
{
    public override void ConfigureServices(IServiceCollection services)
    {
        services.Configure<StoreCollectionOptions>(options => options.Collections.Add(ApprovalCollections.Approvals));
        services.AddIndexProvider<ApprovalIndexProvider>();
        services.AddIndexProvider<ApprovalRequestIndexProvider>();
        services.AddDataMigration<ApprovalMigrations>();

        services.AddScoped<YesSqlApprovalRepository>();
        services.AddScoped<IApprovalWorkflowRepository>(sp => sp.GetRequiredService<YesSqlApprovalRepository>());
        services.AddScoped<IApprovalRequestRepository>(sp => sp.GetRequiredService<YesSqlApprovalRepository>());
        services.AddScoped<ApprovalService>();

        services.AddPermissionProvider<ApprovalPermissionProvider>();
        services.AddScoped<IUserContextEnricher, ApprovalUserContextEnricher>();
        services.AddScoped<IDocumentPanelProvider, ApprovalPanelProvider>();
        services.AddScoped<IWorkspaceSection, ApprovalsSection>();
        services.AddNavigationProvider<ApprovalNavigation>();
    }

    public override void Configure(IApplicationBuilder app, IEndpointRouteBuilder routes, IServiceProvider serviceProvider)
    {
        routes.MapApprovalEndpoints();
    }
}
