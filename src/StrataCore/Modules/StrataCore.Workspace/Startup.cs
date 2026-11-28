using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OrchardCore.Modules;
using OrchardCore.Navigation;
using OrchardCore.Security.Permissions;
using StrataCore.Application.Common;
using StrataCore.Workspace.Api;
using StrataCore.Workspace.Navigation;
using StrataCore.Workspace.Services;

namespace StrataCore.Workspace;

public sealed class Startup : StartupBase
{
    public override void ConfigureServices(IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);

        services.AddPermissionProvider<StrataPermissionProvider>();
        services.AddScoped<ICurrentUserAccessor, CurrentUserAccessor>();
        services.AddScoped<IUserDirectory, UserDirectory>();

        services.AddNavigationProvider<WorkspaceNavigation>();
        services.AddNavigationProvider<AdminMenu>();

        services.AddAuthentication()
            .AddPolicyScheme(StrataApi.AuthenticationScheme, "StrataCore API", StrataApi.ConfigureScheme);
        services.Configure<AuthorizationOptions>(StrataApi.AddPolicy);
    }

    public override void Configure(IApplicationBuilder app, IEndpointRouteBuilder routes, IServiceProvider serviceProvider)
    {
        routes.MapSessionEndpoints();
    }
}
