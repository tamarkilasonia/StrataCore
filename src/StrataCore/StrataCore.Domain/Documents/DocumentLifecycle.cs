namespace StrataCore.Domain.Documents;

/// <summary>
/// The state machine of <see cref="DocumentStatus"/>: the only transitions a document can make.
/// </summary>
public static class DocumentLifecycle
{
    private static readonly Dictionary<DocumentStatus, DocumentStatus[]> s_transitions = new()
    {
        [DocumentStatus.Draft] = [DocumentStatus.InReview, DocumentStatus.Archived],
        [DocumentStatus.InReview] = [DocumentStatus.Approved, DocumentStatus.Rejected, DocumentStatus.Draft],
        [DocumentStatus.Approved] = [DocumentStatus.Draft, DocumentStatus.InReview, DocumentStatus.Archived],
        [DocumentStatus.Rejected] = [DocumentStatus.Draft, DocumentStatus.InReview, DocumentStatus.Archived],
        [DocumentStatus.Archived] = [DocumentStatus.Draft],
    };

    public static bool CanTransition(DocumentStatus from, DocumentStatus to)
        => s_transitions.TryGetValue(from, out var targets) && targets.Contains(to);

    public static IReadOnlyList<DocumentStatus> NextStatuses(DocumentStatus from)
        => s_transitions.TryGetValue(from, out var targets) ? targets : [];

    /// <summary>
    /// Returns whether the details and files of a document in this status can be changed.
    /// </summary>
    public static bool IsEditable(DocumentStatus status)
        => status is not DocumentStatus.InReview and not DocumentStatus.Archived;
}
