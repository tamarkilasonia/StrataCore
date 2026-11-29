using StrataCore.Application.Common;
using StrataCore.Domain.Common;
using StrataCore.Domain.Documents;

namespace StrataCore.Application.Documents;

/// <summary>
/// The use cases of document management. Every operation is authorized against the current user:
/// a document the user can't see is reported as not found, so that its existence doesn't leak.
/// </summary>
public sealed class DocumentService
{
    private readonly IDocumentRepository _repository;
    private readonly ICurrentUserAccessor _currentUserAccessor;
    private readonly IUserDirectory _userDirectory;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public DocumentService(
        IDocumentRepository repository,
        ICurrentUserAccessor currentUserAccessor,
        IUserDirectory userDirectory,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _currentUserAccessor = currentUserAccessor;
        _userDirectory = userDirectory;
        _timeProvider = timeProvider;
    }

    private DateTime UtcNow => _timeProvider.GetUtcNow().UtcDateTime;

    public async Task<Result<ManagedDocument>> CreateAsync(DocumentDetails details)
    {
        ArgumentNullException.ThrowIfNull(details);

        var user = await _currentUserAccessor.GetCurrentUserAsync();

        if (!DocumentAccessPolicy.CanCreate(user))
        {
            return DocumentErrors.CreateForbidden;
        }

        var created = ManagedDocument.Create(details, user.Actor, UtcNow);

        if (created.Succeeded)
        {
            await _repository.SaveAsync(created.Value);
            await _unitOfWork.CommitAsync();
        }

        return created;
    }

    /// <summary>
    /// Returns a document visible to the current user.
    /// </summary>
    public async Task<Result<ManagedDocument>> GetAsync(string documentId)
    {
        var user = await _currentUserAccessor.GetCurrentUserAsync();

        return await FindVisibleAsync(documentId, user);
    }

    public async Task<PagedResult<ManagedDocument>> SearchAsync(DocumentSearchCriteria criteria, PageRequest page)
    {
        ArgumentNullException.ThrowIfNull(criteria);
        ArgumentNullException.ThrowIfNull(page);

        var user = await _currentUserAccessor.GetCurrentUserAsync();

        return await _repository.SearchAsync(criteria, DocumentAccessPolicy.VisibilityFor(user), page);
    }

    public Task<Result<ManagedDocument>> UpdateDetailsAsync(string documentId, DocumentDetails details)
    {
        ArgumentNullException.ThrowIfNull(details);

        return EditAsync(documentId, (document, user) => document.UpdateDetails(details, user.Actor, UtcNow));
    }

    public Task<Result<ManagedDocument>> ArchiveAsync(string documentId)
        => EditAsync(documentId, (document, user) => document.Archive(user.Actor, UtcNow));

    public Task<Result<ManagedDocument>> UnarchiveAsync(string documentId)
        => EditAsync(documentId, (document, user) => document.Unarchive(user.Actor, UtcNow));

    /// <summary>
    /// Shares a document with a user found by user name or email.
    /// </summary>
    public async Task<Result<ManagedDocument>> ShareAsync(string documentId, string userNameOrEmail)
    {
        if (string.IsNullOrWhiteSpace(userNameOrEmail))
        {
            return Error.Validation("Document.ShareUserRequired", "The user to share the document with is required.");
        }

        var target = await _userDirectory.FindByNameAsync(userNameOrEmail.Trim());

        if (target is null)
        {
            return Error.Validation("Document.ShareUserNotFound", $"No active user is named '{userNameOrEmail.Trim()}'.");
        }

        return await EditAsync(documentId, (document, user) => document.ShareWith(target, user.Actor, UtcNow));
    }

    public async Task<Result<ManagedDocument>> UnshareAsync(string documentId, string userId)
    {
        var target = await _userDirectory.FindByIdAsync(userId) ?? new Actor(userId, userId);

        return await EditAsync(documentId, (document, user) => document.Unshare(target, user.Actor, UtcNow));
    }

    /// <summary>
    /// Loads a document, checks that the current user can change it, applies a change and saves it.
    /// </summary>
    internal async Task<Result<ManagedDocument>> EditAsync(string documentId, Func<ManagedDocument, UserContext, Result> change)
    {
        var user = await _currentUserAccessor.GetCurrentUserAsync();
        var found = await FindVisibleAsync(documentId, user);

        if (found.Failed)
        {
            return found;
        }

        var document = found.Value;

        if (!DocumentAccessPolicy.CanEdit(document, user))
        {
            return DocumentErrors.EditForbidden;
        }

        var changed = change(document, user);

        if (changed.Failed)
        {
            return Result<ManagedDocument>.From(changed);
        }

        try
        {
            await _repository.SaveAsync(document);
            await _unitOfWork.CommitAsync();
        }
        catch (ConcurrencyConflictException)
        {
            return DocumentErrors.ConcurrentChange;
        }

        return document;
    }

    private async Task<Result<ManagedDocument>> FindVisibleAsync(string documentId, UserContext user)
    {
        if (!Ids.IsValid(documentId))
        {
            return DocumentErrors.NotFound;
        }

        var document = await _repository.FindAsync(documentId);

        if (document is null || !DocumentAccessPolicy.CanView(document, user))
        {
            return DocumentErrors.NotFound;
        }

        return document;
    }
}
