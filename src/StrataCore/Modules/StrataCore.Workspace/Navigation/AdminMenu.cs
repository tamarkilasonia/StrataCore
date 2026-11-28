using Microsoft.Extensions.Localization;
using OrchardCore.Navigation;

namespace StrataCore.Workspace.Navigation;

/// <summary>
/// Links the admin to the StrataCore workspace.
/// </summary>
public sealed class AdminMenu : AdminNavigationProvider
{
    internal readonly IStringLocalizer S;

    public AdminMenu(IStringLocalizer<AdminMenu> localizer)
    {
        S = localizer;
    }

    protected override ValueTask BuildAsync(NavigationBuilder builder)
    {
        builder.Add(S["StrataCore"], "0", strata => strata
            .AddClass("strata")
            .Id("strata")
            .Add(S["Open workspace"], "1", item => item
                .Action("Index", "Home", "StrataCore.Workspace")
                .Permission(StrataPermissions.AccessWorkspace)
                .Id("strata-workspace")));

        return ValueTask.CompletedTask;
    }
}
