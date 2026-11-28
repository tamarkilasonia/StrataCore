using StrataCore.Documents.ViewModels;

namespace StrataCore.Documents.Services;

/// <summary>
/// Lets a module complete the document screens with what it owns, such as the departments a
/// document can belong to.
/// </summary>
public interface IDocumentFormEnricher
{
    Task EnrichAsync(DocumentFormViewModel model);

    /// <summary>
    /// Returns the name of a department, or <see langword="null"/> when it is unknown to this module.
    /// </summary>
    Task<string> GetDepartmentNameAsync(string departmentId);
}
