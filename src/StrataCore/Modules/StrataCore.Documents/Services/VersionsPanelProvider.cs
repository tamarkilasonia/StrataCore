using StrataCore.Application.Common;
using StrataCore.Application.Documents;
using StrataCore.Documents.ViewModels;
using StrataCore.Domain.Documents;

namespace StrataCore.Documents.Services;

/// <summary>
/// Shows the file, the check-out and the versions of a document on its details page.
/// </summary>
public sealed class VersionsPanelProvider : IDocumentPanelProvider
{
    private readonly TimeProvider _timeProvider;
    private readonly DocumentStorageOptions _options;

    public VersionsPanelProvider(TimeProvider timeProvider, DocumentStorageOptions options)
    {
        _timeProvider = timeProvider;
        _options = options;
    }

    public Task<IEnumerable<DocumentPanel>> GetPanelsAsync(ManagedDocument document, UserContext user)
    {
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var canEdit = DocumentAccessPolicy.CanEdit(document, user) && DocumentLifecycle.IsEditable(document.Status);

        var model = new VersionsPanelViewModel
        {
            Document = document,
            CanEdit = canEdit,
            ActiveCheckOut = document.CheckOut is { } checkOut && checkOut.IsActive(now) ? checkOut : null,
            IsCheckedOutByMe = document.CheckOut is { } mine && mine.IsActive(now) && mine.UserId == user.UserId,
            CanUpload = canEdit && !document.IsCheckedOutByOther(user.UserId, now),
            CanForceRelease = user.Has(Capability.ManageAllDocuments),
            MaxFileSizeMegabytes = _options.MaxFileSizeBytes / (1024 * 1024),
            AcceptedExtensions = string.Join(",", FileUploadPolicy.AllowedExtensions),
        };

        return Task.FromResult<IEnumerable<DocumentPanel>>([new DocumentPanel("_VersionsPanel", model, 10)]);
    }
}
