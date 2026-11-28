using StrataCore.Application.Common;
using StrataCore.Domain.Documents;

namespace StrataCore.Documents.Api;

/// <summary>
/// The body of <c>POST</c> and <c>PUT api/strata/documents</c>.
/// </summary>
public sealed class DocumentDetailsRequest
{
    public string Title { get; set; }

    public string Description { get; set; }

    public string Category { get; set; }

    /// <summary>Public, Internal (the default), Confidential or Restricted.</summary>
    public string Confidentiality { get; set; }

    public string DepartmentId { get; set; }

    public List<string> Tags { get; set; } = [];

    public DocumentDetails ToDetails() => new()
    {
        Title = Title,
        Description = Description,
        Category = Category,
        Confidentiality = ParseConfidentiality(Confidentiality),
        DepartmentId = DepartmentId,
        Tags = Tags ?? [],
    };

    /// <summary>
    /// Parses a level by name, ignoring case. An unknown level is passed on as an undefined value, which
    /// the domain rejects with a validation error.
    /// </summary>
    internal static ConfidentialityLevel ParseConfidentiality(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return ConfidentialityLevel.Internal;
        }

        return Enum.TryParse<ConfidentialityLevel>(value, ignoreCase: true, out var level) && Enum.IsDefined(level) && !int.TryParse(value, out _)
            ? level
            : (ConfidentialityLevel)(-1);
    }
}

public sealed class ShareRequest
{
    /// <summary>The user name or email of the user to share the document with.</summary>
    public string User { get; set; }
}

public sealed record DocumentSummaryResponse(
    string Id,
    string Title,
    string Category,
    string Status,
    string Confidentiality,
    string OwnerId,
    string OwnerName,
    string DepartmentId,
    IReadOnlyList<string> Tags,
    DateTime CreatedUtc,
    DateTime ModifiedUtc)
{
    public static DocumentSummaryResponse From(ManagedDocument document) => new(
        document.DocumentId,
        document.Title,
        document.Category,
        document.Status.ToString(),
        document.Confidentiality.ToString(),
        document.OwnerId,
        document.OwnerName,
        document.DepartmentId,
        document.Tags,
        document.CreatedUtc,
        document.ModifiedUtc);
}

public sealed record DocumentResponse(
    DocumentSummaryResponse Document,
    string Description,
    IReadOnlyList<string> SharedWithUserIds,
    bool CanEdit)
{
    public static DocumentResponse From(ManagedDocument document, UserContext user) => new(
        DocumentSummaryResponse.From(document),
        document.Description,
        document.SharedWithUserIds,
        Application.Documents.DocumentAccessPolicy.CanEdit(document, user));
}

public sealed record DocumentActivityResponse(string Kind, string UserId, string UserName, DateTime OccurredUtc, string Details)
{
    public static DocumentActivityResponse From(DocumentActivity activity)
        => new(activity.Kind.ToString(), activity.UserId, activity.UserName, activity.OccurredUtc, activity.Details);
}
