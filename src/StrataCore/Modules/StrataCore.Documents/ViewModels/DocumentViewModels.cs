using System.ComponentModel.DataAnnotations;
using StrataCore.Application.Common;
using StrataCore.Application.Documents;
using StrataCore.Domain.Documents;

namespace StrataCore.Documents.ViewModels;

public sealed class DocumentListViewModel
{
    public string Q { get; set; }

    public DocumentStatus? Status { get; set; }

    public ConfidentialityLevel? Confidentiality { get; set; }

    public string Tag { get; set; }

    public bool IncludeArchived { get; set; }

    public bool Mine { get; set; }

    public DocumentSort Sort { get; set; }

    public PagedResult<ManagedDocument> Results { get; set; }

    public bool CanCreate { get; set; }
}

/// <summary>
/// The form creating or editing the details of a document.
/// </summary>
public sealed class DocumentFormViewModel
{
    public string DocumentId { get; set; }

    [Required]
    [StringLength(ManagedDocument.TitleMaxLength, MinimumLength = ManagedDocument.TitleMinLength)]
    public string Title { get; set; }

    [StringLength(ManagedDocument.DescriptionMaxLength)]
    public string Description { get; set; }

    [StringLength(ManagedDocument.CategoryMaxLength)]
    public string Category { get; set; }

    public ConfidentialityLevel Confidentiality { get; set; } = ConfidentialityLevel.Internal;

    public string DepartmentId { get; set; }

    /// <summary>The tags, separated by commas.</summary>
    public string Tags { get; set; }

    /// <summary>The departments the document can belong to, by identifier.</summary>
    public IReadOnlyDictionary<string, string> Departments { get; set; } = new Dictionary<string, string>();

    public static DocumentFormViewModel From(ManagedDocument document) => new()
    {
        DocumentId = document.DocumentId,
        Title = document.Title,
        Description = document.Description,
        Category = document.Category,
        Confidentiality = document.Confidentiality,
        DepartmentId = document.DepartmentId,
        Tags = string.Join(", ", document.Tags),
    };

    public DocumentDetails ToDetails() => new()
    {
        Title = Title,
        Description = Description,
        Category = Category,
        Confidentiality = Confidentiality,
        DepartmentId = DepartmentId,
        Tags = (Tags ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
    };
}

public sealed class DocumentDetailsViewModel
{
    public ManagedDocument Document { get; set; }

    public bool CanEdit { get; set; }

    /// <summary>The users the document is shared with, by identifier.</summary>
    public IReadOnlyDictionary<string, string> SharedWith { get; set; } = new Dictionary<string, string>();

    public string DepartmentName { get; set; }

    /// <summary>Extra panels added by other modules, such as versions and approvals.</summary>
    public IList<DocumentPanel> Panels { get; } = [];
}

/// <summary>
/// A partial view rendered on the details page of a document, with its model.
/// </summary>
public sealed record DocumentPanel(string ViewName, object Model, int Position);

public sealed class VersionsPanelViewModel
{
    public ManagedDocument Document { get; set; }

    public bool CanEdit { get; set; }

    public bool CanUpload { get; set; }

    public bool CanForceRelease { get; set; }

    public DocumentCheckOut ActiveCheckOut { get; set; }

    public bool IsCheckedOutByMe { get; set; }

    public long MaxFileSizeMegabytes { get; set; }

    public string AcceptedExtensions { get; set; }
}
