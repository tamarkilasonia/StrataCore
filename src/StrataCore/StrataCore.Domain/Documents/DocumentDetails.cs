namespace StrataCore.Domain.Documents;

/// <summary>
/// The descriptive details of a document entered by its owner, validated by <see cref="ManagedDocument"/>.
/// </summary>
public sealed record DocumentDetails
{
    public string? Title { get; init; }

    public string? Description { get; init; }

    /// <summary>A free category such as "Policy" or "Contract".</summary>
    public string? Category { get; init; }

    public ConfidentialityLevel Confidentiality { get; init; } = ConfidentialityLevel.Internal;

    /// <summary>The department owning the document, if any.</summary>
    public string? DepartmentId { get; init; }

    public IReadOnlyList<string> Tags { get; init; } = [];
}
