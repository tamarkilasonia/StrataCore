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
    public const int MaxVersions = 1000;
    public const int VersionCommentMaxLength = 500;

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

    [JsonInclude]
    [JsonPropertyName("Versions")]
    private List<DocumentVersion> _versions = [];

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

    /// <summary>
    /// Gets the lock of the user editing the file of the document, if any. Check <see cref="IsCheckedOutByOther"/>
    /// to know whether it still applies, since a lock expires.
    /// </summary>
    [JsonInclude]
    public DocumentCheckOut? CheckOut { get; private set; }

    [JsonIgnore]
    public IReadOnlyList<string> Tags => _tags;

    /// <summary>
    /// Gets the versions of the file, oldest first.
    /// </summary>
    [JsonIgnore]
    public IReadOnlyList<DocumentVersion> Versions => _versions;

    [JsonIgnore]
    public DocumentVersion? CurrentVersion => _versions.Count == 0 ? null : _versions[^1];

    /// <summary>
    /// Gets the last major version, published by an approval, if any.
    /// </summary>
    [JsonIgnore]
    public DocumentVersion? PublishedVersion => _versions.LastOrDefault(v => v.Number.IsMajor);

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
    /// Returns whether another user holds an active lock on the document.
    /// </summary>
    public bool IsCheckedOutByOther(string userId, DateTime utcNow)
        => CheckOut is { } lockInfo && lockInfo.IsActive(utcNow) && lockInfo.UserId != userId;

    public DocumentVersion? FindVersion(VersionNumber number) => _versions.Find(v => v.Number == number);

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
            // An archived document is read only: a check-out no longer means anything.
            CheckOut = null;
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

    /// <summary>
    /// Takes the exclusive lock of the document for <paramref name="duration"/>, or extends the lock the
    /// user already holds. Other users can't add versions while the lock is active.
    /// </summary>
    public Result CheckOutFor(Actor actor, DateTime utcNow, TimeSpan duration)
    {
        ArgumentNullException.ThrowIfNull(actor);

        if (duration <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(duration), "A check-out lasts a positive duration.");
        }

        var editable = EnsureEditable();

        if (editable.Failed)
        {
            return editable;
        }

        if (IsCheckedOutByOther(actor.UserId, utcNow))
        {
            return CheckedOutError(utcNow);
        }

        CheckOut = new DocumentCheckOut(actor.UserId, actor.UserName, utcNow, utcNow.Add(duration));
        Record(DocumentActivityKind.CheckedOut, actor, utcNow, $"Until {CheckOut.ExpiresUtc:yyyy-MM-dd HH:mm} UTC");

        return Result.Success();
    }

    /// <summary>
    /// Releases the lock of the document without adding a version. Only its holder can release an active
    /// lock, unless <paramref name="force"/> is set by a document manager.
    /// </summary>
    public Result ReleaseCheckOut(Actor actor, DateTime utcNow, bool force = false)
    {
        ArgumentNullException.ThrowIfNull(actor);

        if (CheckOut is null)
        {
            return Error.Conflict("Document.NotCheckedOut", "The document isn't checked out.");
        }

        if (!force && IsCheckedOutByOther(actor.UserId, utcNow))
        {
            return Error.Forbidden("Document.CheckOutNotOwned", $"Only {CheckOut.UserName} can release the check-out.");
        }

        var holder = CheckOut.UserName;
        CheckOut = null;
        Record(DocumentActivityKind.CheckOutReleased, actor, utcNow, holder);

        return Result.Success();
    }

    /// <summary>
    /// Adds a new minor version of the file. A change of the content of an approved or rejected document
    /// brings it back to a draft. With <paramref name="checkIn"/>, the lock of the actor is released.
    /// </summary>
    public Result<DocumentVersion> AddVersion(StoredFile file, string? comment, Actor actor, DateTime utcNow, bool checkIn = false)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(actor);

        var editable = EnsureEditable();

        if (editable.Failed)
        {
            return Result<DocumentVersion>.From(editable);
        }

        if (IsCheckedOutByOther(actor.UserId, utcNow))
        {
            return CheckedOutError(utcNow);
        }

        if (string.Equals(CurrentVersion?.File.Sha256, file.Sha256, StringComparison.OrdinalIgnoreCase))
        {
            return Error.Conflict("Document.UnchangedContent", "The file is identical to the current version.");
        }

        var validComment = Text.Optional(comment, "comment", "Version.Comment", VersionCommentMaxLength);

        if (validComment.Failed)
        {
            return Result<DocumentVersion>.From(validComment);
        }

        var version = AppendVersion(CurrentVersion?.Number.NextMinor() ?? VersionNumber.Initial, file, validComment.Value, actor, utcNow);

        if (version.Failed)
        {
            return version;
        }

        if (Status is DocumentStatus.Approved or DocumentStatus.Rejected)
        {
            TransitionTo(DocumentStatus.Draft);
        }

        Record(DocumentActivityKind.VersionAdded, actor, utcNow, $"Version {version.Value.Number}: {file.FileName}");

        if (checkIn && CheckOut?.UserId == actor.UserId)
        {
            CheckOut = null;
            Record(DocumentActivityKind.CheckedIn, actor, utcNow);
        }

        return version;
    }

    /// <summary>
    /// Makes the content of an earlier version current again, as a new minor version.
    /// </summary>
    public Result<DocumentVersion> RestoreVersion(VersionNumber number, Actor actor, DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(actor);

        var source = FindVersion(number);

        if (source is null)
        {
            return Error.NotFound("Document.VersionNotFound", $"The document has no version {number}.");
        }

        var added = AddVersion(source.File, $"Restored from version {number}", actor, utcNow);

        if (added.Succeeded)
        {
            // Replaces the 'VersionAdded' entry with a more precise one.
            _history.RemoveAt(_history.Count - 1);
            Record(DocumentActivityKind.VersionRestored, actor, utcNow, $"Version {added.Value.Number} from {number}");
        }

        return added;
    }

    /// <summary>
    /// Freezes the document for review. It needs a file, and no one else may be editing it.
    /// </summary>
    public Result SubmitForReview(Actor actor, DateTime utcNow, string workflowName)
    {
        ArgumentNullException.ThrowIfNull(actor);

        if (CurrentVersion is null)
        {
            return Error.Conflict("Document.NoFile", "Upload a file before submitting the document for review.");
        }

        if (IsCheckedOutByOther(actor.UserId, utcNow))
        {
            return CheckedOutError(utcNow);
        }

        var transition = TransitionTo(DocumentStatus.InReview);

        if (transition.Failed)
        {
            return transition;
        }

        CheckOut = null;
        Record(DocumentActivityKind.SubmittedForReview, actor, utcNow, workflowName);

        return Result.Success();
    }

    /// <summary>
    /// Approves the document and publishes its current file as the next major version.
    /// </summary>
    public Result<DocumentVersion> Approve(Actor actor, DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(actor);

        var transition = TransitionTo(DocumentStatus.Approved);

        if (transition.Failed)
        {
            return Result<DocumentVersion>.From(transition);
        }

        var current = CurrentVersion!;
        var published = AppendVersion(current.Number.NextMajor(), current.File, $"Published from version {current.Number}", actor, utcNow);

        Record(DocumentActivityKind.Approved, actor, utcNow, $"Version {published.Value.Number}");

        return published;
    }

    public Result Reject(Actor actor, string reason, DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(actor);

        var transition = TransitionTo(DocumentStatus.Rejected);

        if (transition.Succeeded)
        {
            Record(DocumentActivityKind.Rejected, actor, utcNow, reason);
        }

        return transition;
    }

    /// <summary>
    /// Ends the review without a decision: the document is a draft again.
    /// </summary>
    public Result WithdrawFromReview(Actor actor, DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(actor);

        if (Status != DocumentStatus.InReview)
        {
            return Error.Conflict("Document.NotInReview", "The document isn't in review.");
        }

        TransitionTo(DocumentStatus.Draft);
        Record(DocumentActivityKind.ReviewWithdrawn, actor, utcNow);

        return Result.Success();
    }

    private Result<DocumentVersion> AppendVersion(VersionNumber number, StoredFile file, string? comment, Actor actor, DateTime utcNow)
    {
        if (_versions.Count >= MaxVersions)
        {
            return Error.Conflict("Document.TooManyVersions", $"A document can have at most {MaxVersions} versions.");
        }

        var version = new DocumentVersion(Ids.New(), number, file, actor.UserId, actor.UserName, utcNow, comment);
        _versions.Add(version);

        return version;
    }

    private Error CheckedOutError(DateTime utcNow)
        => Error.Conflict(
            "Document.CheckedOut",
            $"The document is checked out by {CheckOut!.UserName} for {Math.Ceiling((CheckOut.ExpiresUtc - utcNow).TotalMinutes)} more minutes.");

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
