using System.Text.Json.Serialization;
using StrataCore.Domain.Common;

namespace StrataCore.Domain.Documents;

/// <summary>
/// A document managed by StrataCore: its details, its lifecycle, who it is shared with, and its audit history.
/// It is the consistency boundary of every change made to a document: all its rules are enforced here.
/// </summary>
public sealed class ManagedDocument
{
    public const int TitleMinLength = 3;
    public const int TitleMaxLength = 200;
    public const int DescriptionMaxLength = 4000;
    public const int CategoryMaxLength = 60;
    public const int MaxShares = 100;

    /// <summary>The history keeps its most recent entries only, so that a document stays small.</summary>
    public const int MaxHistoryEntries = 500;

    [JsonInclude]
    [JsonPropertyName("Tags")]
    private List<string> _tags = [];

    [JsonInclude]
    [JsonPropertyName("SharedWithUserIds")]
    private List<string> _sharedWithUserIds = [];

    [JsonInclude]
    [JsonPropertyName("History")]
    private List<DocumentActivity> _history = [];

    [JsonConstructor]
    private ManagedDocument()
    {
    }

    [JsonInclude]
    public string DocumentId { get; private set; } = string.Empty;

    [JsonInclude]
    public string Title { get; private set; } = string.Empty;

    [JsonInclude]
    public string? Description { get; private set; }

    [JsonInclude]
    public string? Category { get; private set; }

    [JsonInclude]
    public ConfidentialityLevel Confidentiality { get; private set; }

    [JsonInclude]
    public DocumentStatus Status { get; private set; }

    [JsonInclude]
    public string OwnerId { get; private set; } = string.Empty;

    [JsonInclude]
    public string OwnerName { get; private set; } = string.Empty;

    [JsonInclude]
    public string? DepartmentId { get; private set; }

    [JsonInclude]
    public DateTime CreatedUtc { get; private set; }

    [JsonInclude]
    public DateTime ModifiedUtc { get; private set; }

    [JsonIgnore]
    public IReadOnlyList<string> Tags => _tags;

    [JsonIgnore]
    public IReadOnlyList<string> SharedWithUserIds => _sharedWithUserIds;

    /// <summary>
    /// Gets the audit history of the document, oldest first.
    /// </summary>
    [JsonIgnore]
    public IReadOnlyList<DocumentActivity> History => _history;

    public bool IsArchived => Status == DocumentStatus.Archived;

    public bool IsOwnedBy(string userId) => string.Equals(OwnerId, userId, StringComparison.Ordinal);

    public bool IsSharedWith(string userId) => _sharedWithUserIds.Contains(userId, StringComparer.Ordinal);

    /// <summary>
    /// Creates a draft document owned by <paramref name="owner"/>.
    /// </summary>
    public static Result<ManagedDocument> Create(DocumentDetails details, Actor owner, DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(details);
        ArgumentNullException.ThrowIfNull(owner);

        var document = new ManagedDocument
        {
            DocumentId = Ids.New(),
            OwnerId = owner.UserId,
            OwnerName = owner.UserName,
            Status = DocumentStatus.Draft,
            CreatedUtc = utcNow,
        };

        var applied = document.ApplyDetails(details);

        if (applied.Failed)
        {
            return Result<ManagedDocument>.From(applied);
        }

        document.Record(DocumentActivityKind.Created, owner, utcNow, document.Title);

        return document;
    }

    /// <summary>
    /// Changes the details of the document. A document in review or archived can't be changed.
    /// </summary>
    public Result UpdateDetails(DocumentDetails details, Actor actor, DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(details);
        ArgumentNullException.ThrowIfNull(actor);

        var editable = EnsureEditable();

        if (editable.Failed)
        {
            return editable;
        }

        var applied = ApplyDetails(details);

        if (applied.Failed)
        {
            return applied;
        }

        Record(DocumentActivityKind.DetailsUpdated, actor, utcNow);

        return Result.Success();
    }

    /// <summary>
    /// Shares the document with a user, who can then see it whatever its confidentiality.
    /// </summary>
    public Result ShareWith(Actor user, Actor actor, DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(actor);

        if (IsArchived)
        {
            return DocumentErrors.Archived;
        }

        if (IsOwnedBy(user.UserId))
        {
            return Error.Validation("Document.ShareWithOwner", "The owner can already see the document.");
        }

        if (IsSharedWith(user.UserId))
        {
            return Error.Conflict("Document.AlreadyShared", $"The document is already shared with {user.UserName}.");
        }

        if (_sharedWithUserIds.Count >= MaxShares)
        {
            return Error.Validation("Document.TooManyShares", $"A document can be shared with at most {MaxShares} users.");
        }

        _sharedWithUserIds.Add(user.UserId);
        Record(DocumentActivityKind.Shared, actor, utcNow, user.UserName);

        return Result.Success();
    }

    public Result Unshare(Actor user, Actor actor, DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(actor);

        if (_sharedWithUserIds.RemoveAll(id => id == user.UserId) == 0)
        {
            return Error.NotFound("Document.NotShared", "The document isn't shared with this user.");
        }

        Record(DocumentActivityKind.Unshared, actor, utcNow, user.UserName);

        return Result.Success();
    }

    /// <summary>
    /// Archives the document: it becomes read only and is hidden from default searches.
    /// </summary>
    public Result Archive(Actor actor, DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(actor);

        var transition = TransitionTo(DocumentStatus.Archived);

        if (transition.Succeeded)
        {
            Record(DocumentActivityKind.Archived, actor, utcNow);
        }

        return transition;
    }

    /// <summary>
    /// Brings an archived document back as a draft.
    /// </summary>
    public Result Unarchive(Actor actor, DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(actor);

        if (!IsArchived)
        {
            return Error.Conflict("Document.NotArchived", "The document isn't archived.");
        }

        TransitionTo(DocumentStatus.Draft);
        Record(DocumentActivityKind.Unarchived, actor, utcNow);

        return Result.Success();
    }

    internal Result TransitionTo(DocumentStatus status)
    {
        if (!DocumentLifecycle.CanTransition(Status, status))
        {
            return Error.Conflict(
                "Document.InvalidTransition",
                $"A document can't go from '{Status}' to '{status}'.");
        }

        Status = status;

        return Result.Success();
    }

    internal Result EnsureEditable() => Status switch
    {
        DocumentStatus.Archived => DocumentErrors.Archived,
        DocumentStatus.InReview => DocumentErrors.InReview,
        _ => Result.Success(),
    };

    internal void Record(DocumentActivityKind kind, Actor actor, DateTime utcNow, string? details = null)
    {
        _history.Add(new DocumentActivity(kind, actor.UserId, actor.UserName, utcNow, details));

        if (_history.Count > MaxHistoryEntries)
        {
            _history.RemoveRange(0, _history.Count - MaxHistoryEntries);
        }

        ModifiedUtc = utcNow;
    }

    private Result ApplyDetails(DocumentDetails details)
    {
        var errors = new List<Error>();

        var title = Text.Required(details.Title, "title", "Document.Title", TitleMinLength, TitleMaxLength);
        var description = Text.Optional(details.Description, "description", "Document.Description", DescriptionMaxLength);
        var category = Text.Optional(Text.Normalize(details.Category), "category", "Document.Category", CategoryMaxLength);
        var tags = DocumentTags.Normalize(details.Tags);

        errors.AddRange(title.Errors);
        errors.AddRange(description.Errors);
        errors.AddRange(category.Errors);
        errors.AddRange(tags.Errors);

        if (!Enum.IsDefined(details.Confidentiality))
        {
            errors.Add(Error.Validation("Document.ConfidentialityInvalid", "The confidentiality level is invalid."));
        }

        var departmentId = string.IsNullOrWhiteSpace(details.DepartmentId) ? null : details.DepartmentId.Trim();

        if (departmentId is not null && !Ids.IsValid(departmentId))
        {
            errors.Add(Error.Validation("Document.DepartmentInvalid", "The department is invalid."));
        }

        if (errors.Count > 0)
        {
            return Result.Failure(errors);
        }

        Title = title.Value;
        Description = description.Value;
        Category = category.Value;
        Confidentiality = details.Confidentiality;
        DepartmentId = departmentId;
        _tags = [.. tags.Value];

        return Result.Success();
    }
}
