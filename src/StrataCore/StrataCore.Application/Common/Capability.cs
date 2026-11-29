namespace StrataCore.Application.Common;

/// <summary>
/// The names of the capabilities the application layer checks. Each capability is backed by a
/// permission of the same name, granted to roles in the admin.
/// </summary>
public static class Capability
{
    /// <summary>Create documents and manage the documents one owns.</summary>
    public const string ContributeDocuments = "StrataContributeDocuments";

    /// <summary>Edit, archive and unlock any document, whatever its owner.</summary>
    public const string ManageAllDocuments = "StrataManageAllDocuments";

    /// <summary>View confidential and restricted documents one doesn't own.</summary>
    public const string AccessClassifiedDocuments = "StrataAccessClassifiedDocuments";

    /// <summary>View the workspace and the documents visible to everyone.</summary>
    public const string AccessWorkspace = "StrataAccessWorkspace";

    /// <summary>Create departments and manage their members.</summary>
    public const string ManageDepartments = "StrataManageDepartments";

    /// <summary>Define and change approval workflows.</summary>
    public const string ManageApprovalWorkflows = "StrataManageApprovalWorkflows";

    public static IReadOnlyList<string> All { get; } =
    [
        AccessWorkspace,
        ContributeDocuments,
        ManageAllDocuments,
        AccessClassifiedDocuments,
        ManageDepartments,
        ManageApprovalWorkflows,
    ];
}
