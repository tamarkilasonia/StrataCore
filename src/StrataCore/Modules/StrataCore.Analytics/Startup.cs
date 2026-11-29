using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using OrchardCore.Modules;
using OrchardCore.Navigation;
using StrataCore.Application.Analytics;
using StrataCore.Application.Common;
using StrataCore.Application.Documents;
using StrataCore.Application.Organization;
using StrataCore.Approvals.Services;
using StrataCore.Documents.Services;
using StrataCore.Domain.Approvals;
using StrataCore.Domain.Documents;
using StrataCore.Workspace;
using StrataCore.Workspace.Api;
using StrataCore.Workspace.Mvc;
using StrataCore.Workspace.Navigation;
using YesSql;
using ISession = YesSql.ISession;

namespace StrataCore.Analytics;

public sealed class Startup : StartupBase
{
    public override void ConfigureServices(IServiceCollection services)
    {
        services.AddScoped<IAnalyticsDataSource, YesSqlAnalyticsDataSource>();
        services.AddScoped<DashboardService>();
        services.AddNavigationProvider<DashboardNavigation>();
    }

    public override void Configure(IApplicationBuilder app, IEndpointRouteBuilder routes, IServiceProvider serviceProvider)
    {
        routes.MapStrataApiGroup("dashboard")
            .MapGet(string.Empty, async (DashboardService dashboards, int? days) =>
                (await dashboards.GetAsync(days ?? 30)).ToHttpResult(dashboard => dashboard))
            .WithName("StrataGetDashboard");
    }
}

/// <summary>
/// Reads the dashboard facts from the index tables only, applying the visibility of the user to documents.
/// </summary>
public sealed class YesSqlAnalyticsDataSource : IAnalyticsDataSource
{
    private readonly ISession _session;
    private readonly YesSqlDocumentRepository _documents;
    private readonly IDepartmentRepository _departments;

    public YesSqlAnalyticsDataSource(ISession session, YesSqlDocumentRepository documents, IDepartmentRepository departments)
    {
        _session = session;
        _documents = documents;
        _departments = departments;
    }

    public async Task<IReadOnlyList<DocumentFact>> GetDocumentFactsAsync(DocumentVisibility visibility)
        => (await _documents.ListIndexRowsAsync(visibility))
            .Select(x => new DocumentFact((DocumentStatus)x.Status, (ConfidentialityLevel)x.Confidentiality, x.DepartmentId, x.CreatedUtc))
            .ToList();

    public async Task<IReadOnlyList<ApprovalFact>> GetApprovalFactsAsync(DateTime sinceUtc)
    {
        const int pending = (int)ApprovalStatus.Pending;

        var rows = await _session
            .QueryIndex<StrataApprovalRequestIndex>(x => x.Status == pending || x.SubmittedUtc >= sinceUtc, collection: ApprovalCollections.Approvals)
            .ListAsync();

        return rows.Select(x => new ApprovalFact((ApprovalStatus)x.Status, x.SubmittedUtc, x.CompletedUtc, x.DueUtc)).ToList();
    }

    public async Task<IReadOnlyDictionary<string, string>> GetDepartmentNamesAsync()
        => (await _departments.ListAsync()).ToDictionary(d => d.DepartmentId, d => d.Name);
}

[Route("dashboard")]
public sealed class DashboardController : WorkspaceController
{
    private readonly DashboardService _dashboards;

    public DashboardController(DashboardService dashboards)
    {
        _dashboards = dashboards;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(int days = 30)
    {
        var result = await _dashboards.GetAsync(days);

        return result.Succeeded ? View(result.Value) : ErrorResult(result.FirstError);
    }
}

public sealed class DashboardNavigation : NamedNavigationProvider
{
    internal readonly IStringLocalizer S;

    public DashboardNavigation(IStringLocalizer<DashboardNavigation> localizer)
        : base(WorkspaceNavigation.MenuName)
    {
        S = localizer;
    }

    protected override ValueTask BuildAsync(NavigationBuilder builder)
    {
        builder.Add(S["Dashboard"], "1", item => item
            .Action("Index", "Dashboard", "StrataCore.Analytics")
            .Permission(StrataPermissions.AccessWorkspace)
            .Id("strata-dashboard"));

        return ValueTask.CompletedTask;
    }
}
