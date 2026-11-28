using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using OrchardCore.Data;
using OrchardCore.Data.Migration;
using OrchardCore.Modules;
using OrchardCore.Navigation;
using OrchardCore.Security.Permissions;
using StrataCore.Application.Organization;
using StrataCore.Documents.Services;
using StrataCore.Organization.Api;
using StrataCore.Organization.Indexes;
using StrataCore.Organization.Migrations;
using StrataCore.Organization.Services;
using StrataCore.Workspace;
using StrataCore.Workspace.Navigation;
using StrataCore.Workspace.Services;

namespace StrataCore.Organization;

public sealed class Startup : StartupBase
{
    public override void ConfigureServices(IServiceCollection services)
    {
        services.Configure<StoreCollectionOptions>(options => options.Collections.Add(OrganizationCollections.Departments));
        services.AddIndexProvider<StrataDepartmentIndexProvider>();
        services.AddDataMigration<DepartmentMigrations>();

        services.AddPermissionProvider<OrganizationPermissionProvider>();
        services.AddScoped<IDepartmentRepository, YesSqlDepartmentRepository>();
        services.AddScoped<DepartmentService>();
        services.AddScoped<IUserContextEnricher, DepartmentUserContextEnricher>();
        services.AddScoped<IDocumentFormEnricher, DepartmentDocumentFormEnricher>();
        services.AddNavigationProvider<OrganizationNavigation>();
    }

    public override void Configure(IApplicationBuilder app, IEndpointRouteBuilder routes, IServiceProvider serviceProvider)
    {
        routes.MapDepartmentEndpoints();
    }
}

public sealed class OrganizationNavigation : NamedNavigationProvider
{
    internal readonly IStringLocalizer S;

    public OrganizationNavigation(IStringLocalizer<OrganizationNavigation> localizer)
        : base(WorkspaceNavigation.MenuName)
    {
        S = localizer;
    }

    protected override ValueTask BuildAsync(NavigationBuilder builder)
    {
        builder.Add(S["Departments"], "5", item => item
            .Action("Index", "Departments", "StrataCore.Organization")
            .Permission(StrataPermissions.AccessWorkspace)
            .Id("strata-departments"));

        return ValueTask.CompletedTask;
    }
}
