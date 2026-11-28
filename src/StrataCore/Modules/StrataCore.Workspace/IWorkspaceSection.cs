using StrataCore.Application.Common;

namespace StrataCore.Workspace;

/// <summary>
/// A section of the workspace shown as a tile on its landing page, such as Documents or Approvals.
/// Each module registers its sections with <c>services.AddScoped&lt;IWorkspaceSection, ...&gt;()</c>.
/// </summary>
public interface IWorkspaceSection
{
    string Title { get; }

    string Description { get; }

    /// <summary>Gets the position of the tile, lower values first.</summary>
    int Position { get; }

    string Area { get; }

    string Controller { get; }

    string Action { get; }

    bool IsVisibleTo(UserContext user);

    /// <summary>
    /// Returns a short live figure shown on the tile, such as the number of pending approvals, or <see langword="null"/>.
    /// </summary>
    Task<string> GetMetricAsync(UserContext user);
}
