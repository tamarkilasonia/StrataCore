using StrataCore.Application.Common;
using StrataCore.Documents.ViewModels;
using StrataCore.Domain.Documents;

namespace StrataCore.Documents.Services;

/// <summary>
/// Adds panels to the details page of a document, such as its versions or its approval requests.
/// A panel is a partial view given by its absolute path, e.g. <c>/Areas/StrataCore.Approvals/Views/Shared/_Panel.cshtml</c>.
/// </summary>
public interface IDocumentPanelProvider
{
    Task<IEnumerable<DocumentPanel>> GetPanelsAsync(ManagedDocument document, UserContext user);
}
