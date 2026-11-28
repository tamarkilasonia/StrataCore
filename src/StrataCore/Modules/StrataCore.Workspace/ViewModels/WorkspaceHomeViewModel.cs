namespace StrataCore.Workspace.ViewModels;

public sealed class WorkspaceHomeViewModel
{
    public string UserName { get; init; }

    public IReadOnlyList<WorkspaceSectionViewModel> Sections { get; init; } = [];
}

public sealed class WorkspaceSectionViewModel
{
    public string Title { get; init; }

    public string Description { get; init; }

    public string Url { get; init; }

    public string Metric { get; init; }
}
