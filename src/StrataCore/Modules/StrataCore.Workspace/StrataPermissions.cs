using OrchardCore.Localization;
using OrchardCore.Security.Permissions;
using StrataCore.Application.Common;

namespace StrataCore.Workspace;

/// <summary>
/// The permissions backing the <see cref="Capability"/> names checked by the application layer.
/// </summary>
public static class StrataPermissions
{
    public static readonly Permission ManageAllDocuments = new(
        Capability.ManageAllDocuments,
        LocalizationSource.Create("Manage all documents, whatever their owner", typeof(StrataPermissions)),
        isSecurityCritical: true);

    public static readonly Permission AccessClassifiedDocuments = new(
        Capability.AccessClassifiedDocuments,
        LocalizationSource.Create("View confidential and restricted documents", typeof(StrataPermissions)),
        [ManageAllDocuments],
        isSecurityCritical: true);

    public static readonly Permission ContributeDocuments = new(
        Capability.ContributeDocuments,
        LocalizationSource.Create("Create documents and manage own documents", typeof(StrataPermissions)),
        [ManageAllDocuments]);

    public static readonly Permission AccessWorkspace = new(
        Capability.AccessWorkspace,
        LocalizationSource.Create("Access the StrataCore workspace", typeof(StrataPermissions)),
        [ContributeDocuments]);

    /// <summary>
    /// Gets the permissions of the workspace, indexed by their capability name.
    /// </summary>
    public static IReadOnlyDictionary<string, Permission> ByCapability { get; } = new Dictionary<string, Permission>
    {
        [Capability.AccessWorkspace] = AccessWorkspace,
        [Capability.ContributeDocuments] = ContributeDocuments,
        [Capability.ManageAllDocuments] = ManageAllDocuments,
        [Capability.AccessClassifiedDocuments] = AccessClassifiedDocuments,
    };
}
