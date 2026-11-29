namespace StrataCore.Application.Common;

/// <summary>
/// Commits the changes staged by the repositories in one transaction. Repositories never commit
/// on their own: a use case changing several aggregates commits them together, once.
/// </summary>
public interface IUnitOfWork
{
    /// <summary>
    /// Commits the staged changes.
    /// </summary>
    /// <exception cref="ConcurrencyConflictException">An aggregate was changed by another request since it was loaded.</exception>
    Task CommitAsync();
}
