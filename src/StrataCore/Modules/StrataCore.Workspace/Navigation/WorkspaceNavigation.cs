using Microsoft.Extensions.Localization;
using OrchardCore.Navigation;

namespace StrataCore.Workspace.Navigation;

/// <summary>
/// The main menu of the workspace, rendered by the StrataCore theme. Modules add their entries
/// with a <see cref="NamedNavigationProvider"/> for <see cref="MenuName"/>.
/// </summary>
public sealed class WorkspaceNavigation : NamedNavigationProvider
{
    public const string MenuName = "strata";

    internal readonly IStringLocalizer S;

    public WorkspaceNavigation(IStringLocalizer<WorkspaceNavigation> localizer)
        : base(MenuName)
    {
        S = localizer;
    }

    protected override ValueTask BuildAsync(NavigationBuilder builder)
    {
        builder.Add(S["Home"], "1", item => item
            .Action("Index", "Home", "StrataCore.Workspace")
            .Permission(StrataPermissions.AccessWorkspace)
            .Id("strata-home"));

        return ValueTask.CompletedTask;
    }
}
