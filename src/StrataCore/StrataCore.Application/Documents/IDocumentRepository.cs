using StrataCore.Application.Common;
using StrataCore.Domain.Documents;

namespace StrataCore.Application.Documents;

/// <summary>
/// Stores the <see cref="ManagedDocument"/> aggregates.
/// </summary>
public interface IDocumentRepository
{
    Task<ManagedDocument?> FindAsync(string documentId);

    /// <summary>
    /// Stages a new or changed document, committed by <see cref="IUnitOfWork.CommitAsync"/>, which fails
    /// when the document was changed by another request since it was loaded.
    /// </summary>
    Task SaveAsync(ManagedDocument document);

    /// <summary>
    /// Returns the documents matching <paramref name="criteria"/> among those in <paramref name="visibility"/>.
    /// </summary>
    Task<PagedResult<ManagedDocument>> SearchAsync(DocumentSearchCriteria criteria, DocumentVisibility visibility, PageRequest page);
}

/// <summary>
/// Filters and sorts a document search. Every filter is optional.
/// </summary>
public sealed record DocumentSearchCriteria
{
    /// <summary>Text the title must contain, ignoring case.</summary>
    public string? Text { get; init; }

    public DocumentStatus? Status { get; init; }

    public ConfidentialityLevel? Confidentiality { get; init; }

    public string? Tag { get; init; }

    public string? OwnerId { get; init; }

    public string? DepartmentId { get; init; }

    /// <summary>Whether archived documents are included when no status is given. They are excluded by default.</summary>
    public bool IncludeArchived { get; init; }

    public DocumentSort Sort { get; init; } = DocumentSort.RecentlyModified;
}

public enum DocumentSort
{
    RecentlyModified,
    RecentlyCreated,
    Title,
}
