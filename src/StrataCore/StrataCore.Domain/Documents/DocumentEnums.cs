namespace StrataCore.Domain.Documents;

/// <summary>
/// The stage of a document in its lifecycle, see <see cref="DocumentLifecycle"/>.
/// </summary>
public enum DocumentStatus
{
    /// <summary>The document is being written and can be changed freely.</summary>
    Draft = 0,

    /// <summary>The document was submitted to an approval workflow and is frozen until a decision is made.</summary>
    InReview = 1,

    /// <summary>The document was approved: its current version is the published one.</summary>
    Approved = 2,

    /// <summary>The approval workflow rejected the document, it can be revised and submitted again.</summary>
    Rejected = 3,

    /// <summary>The document is kept for records only: it is hidden from default searches and read only.</summary>
    Archived = 4,
}

/// <summary>
/// How sensitive a document is, which decides who can see it, see the access policy of the application layer.
/// </summary>
public enum ConfidentialityLevel
{
    /// <summary>Visible to every user of the workspace.</summary>
    Public = 0,

    /// <summary>Visible to every user of the workspace, not meant to leave the organization.</summary>
    Internal = 1,

    /// <summary>Visible to its owner, its department, the users it is shared with, and classified access holders.</summary>
    Confidential = 2,

    /// <summary>Visible to its owner, the users it is shared with, and classified access holders only.</summary>
    Restricted = 3,
}

/// <summary>
/// The kind of an entry in the history of a document.
/// </summary>
public enum DocumentActivityKind
{
    Created,
    DetailsUpdated,
    Shared,
    Unshared,
    Archived,
    Unarchived,
    VersionAdded,
    VersionRestored,
    CheckedOut,
    CheckedIn,
    CheckOutReleased,
    SubmittedForReview,
    Approved,
    Rejected,
    ReviewWithdrawn,
}
