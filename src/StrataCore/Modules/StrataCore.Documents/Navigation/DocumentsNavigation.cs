using Microsoft.Extensions.Localization;
using OrchardCore.Navigation;
using StrataCore.Application.Common;
using StrataCore.Application.Documents;
using StrataCore.Workspace;
using StrataCore.Workspace.Navigation;

namespace StrataCore.Documents.Navigation;

public sealed class DocumentsNavigation : NamedNavigationProvider
{
    internal readonly IStringLocalizer S;

    public DocumentsNavigation(IStringLocalizer<DocumentsNavigation> localizer)
        : base(WorkspaceNavigation.MenuName)
    {
        S = localizer;
    }

    protected override ValueTask BuildAsync(NavigationBuilder builder)
    {
        builder.Add(S["Documents"], "2", item => item
            .Action("Index", "Documents", "StrataCore.Documents")
            .Permission(StrataPermissions.AccessWorkspace)
            .Id("strata-documents"));

        return ValueTask.CompletedTask;
    }
}

/// <summary>
/// The Documents tile of the workspace, showing how many documents the user can see.
/// </summary>
public sealed class DocumentsSection : IWorkspaceSection
{
    private readonly DocumentService _documentService;
    internal readonly IStringLocalizer S;

    public DocumentsSection(DocumentService documentService, IStringLocalizer<DocumentsSection> localizer)
    {
        _documentService = documentService;
        S = localizer;
    }

    public string Title => S["Documents"];

    public string Description => S["Search, classify and share the documents of your organization."];

    public int Position => 10;

    public string Area => "StrataCore.Documents";

    public string Controller => "Documents";

    public string Action => "Index";

    public bool IsVisibleTo(UserContext user) => user.Has(Capability.AccessWorkspace);

    public async Task<string> GetMetricAsync(UserContext user)
    {
        var page = await _documentService.SearchAsync(new DocumentSearchCriteria(), new PageRequest(1, 1));

        return page.TotalCount.ToString(System.Globalization.CultureInfo.CurrentCulture);
    }
}
