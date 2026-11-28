using StrataCore.Application.Common;
using StrataCore.Domain.Documents;

namespace StrataCore.Application.Documents;

/// <summary>
/// Decides who can see and change a document. <see cref="VisibilityFor"/> describes the same rule as
/// <see cref="CanView"/> for the stores, which apply it in their queries.
/// </summary>
public static class DocumentAccessPolicy
{
    /// <summary>
    /// Returns whether a user can see a document:
    /// <list type="bullet">
    /// <item>its owner, the users it is shared with, and holders of classified access always can;</item>
    /// <item>other workspace users can see public and internal documents;</item>
    /// <item>confidential documents are also visible to the workspace users of their department;</item>
    /// <item>restricted documents are visible to no one else.</item>
    /// </list>
    /// </summary>
    public static bool CanView(ManagedDocument document, UserContext user)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(user);

        if (!user.IsAuthenticated)
        {
            return false;
        }

        if (document.IsOwnedBy(user.UserId) ||
            document.IsSharedWith(user.UserId) ||
            user.Has(Capability.AccessClassifiedDocuments))
        {
            return true;
        }

        if (!user.Has(Capability.AccessWorkspace))
        {
            return false;
        }

        return document.Confidentiality switch
        {
            ConfidentialityLevel.Public or ConfidentialityLevel.Internal => true,
            ConfidentialityLevel.Confidential =>
                document.DepartmentId is not null && user.DepartmentIds.Contains(document.DepartmentId),
            _ => false,
        };
    }

    /// <summary>
    /// Returns whether a user can change a document: its owner if they can contribute, or a document manager.
    /// </summary>
    public static bool CanEdit(ManagedDocument document, UserContext user)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(user);

        return user.Has(Capability.ManageAllDocuments) ||
            (document.IsOwnedBy(user.UserId) && user.Has(Capability.ContributeDocuments));
    }

    public static bool CanCreate(UserContext user)
    {
        ArgumentNullException.ThrowIfNull(user);

        return user.Has(Capability.ContributeDocuments);
    }

    /// <summary>
    /// Describes the documents a user can see, for the stores to filter their queries.
    /// </summary>
    public static DocumentVisibility VisibilityFor(UserContext user)
    {
        ArgumentNullException.ThrowIfNull(user);

        if (!user.IsAuthenticated)
        {
            return DocumentVisibility.Nothing;
        }

        if (user.Has(Capability.AccessClassifiedDocuments))
        {
            return DocumentVisibility.Everything;
        }

        return new DocumentVisibility(
            Unrestricted: false,
            UserId: user.UserId,
            IncludesOpenDocuments: user.Has(Capability.AccessWorkspace),
            DepartmentIds: [.. user.DepartmentIds]);
    }
}

/// <summary>
/// The documents a user can see. When <see cref="Unrestricted"/> is false, a document is visible when
/// it is owned by <see cref="UserId"/> or shared with them, when <see cref="IncludesOpenDocuments"/> and
/// it is public or internal, or when <see cref="IncludesOpenDocuments"/>, it is confidential and its
/// department is one of <see cref="DepartmentIds"/>.
/// </summary>
public sealed record DocumentVisibility(
    bool Unrestricted,
    string UserId,
    bool IncludesOpenDocuments,
    IReadOnlyList<string> DepartmentIds)
{
    public static DocumentVisibility Everything { get; } = new(true, string.Empty, true, []);

    public static DocumentVisibility Nothing { get; } = new(false, string.Empty, false, []);
}
