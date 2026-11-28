using StrataCore.Domain.Common;

namespace StrataCore.Domain.Documents;

/// <summary>
/// The errors shared by the document operations.
/// </summary>
public static class DocumentErrors
{
    public static readonly Error NotFound = Error.NotFound("Document.NotFound", "The document doesn't exist.");

    public static readonly Error Archived = Error.Conflict("Document.Archived", "The document is archived and read only.");

    public static readonly Error InReview = Error.Conflict("Document.InReview", "The document is in review and can't be changed until a decision is made.");

    public static readonly Error EditForbidden = Error.Forbidden("Document.EditForbidden", "You are not allowed to change this document.");

    public static readonly Error ConcurrentChange = Error.Conflict("Document.ConcurrentChange", "The document was changed by someone else in the meantime. Reload it and try again.");

    public static readonly Error CreateForbidden = Error.Forbidden("Document.CreateForbidden", "You are not allowed to create documents.");
}
