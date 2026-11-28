namespace StrataCore.Application.Documents;

/// <summary>
/// Stores the content of the document versions. A key is written once and never changed.
/// </summary>
public interface IDocumentContentStore
{
    Task SaveAsync(string key, Stream content, CancellationToken cancellationToken = default);

    /// <summary>
    /// Opens the content of a key for reading, or returns <see langword="null"/> when it doesn't exist.
    /// </summary>
    Task<Stream?> OpenReadAsync(string key, CancellationToken cancellationToken = default);

    Task DeleteAsync(string key, CancellationToken cancellationToken = default);
}
