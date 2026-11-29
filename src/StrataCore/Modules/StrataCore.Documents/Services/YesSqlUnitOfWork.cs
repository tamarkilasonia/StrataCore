using StrataCore.Application.Common;
using YesSql;

namespace StrataCore.Documents.Services;

/// <summary>
/// Commits the YesSql session of the request, reporting optimistic concurrency failures to the use cases.
/// </summary>
public sealed class YesSqlUnitOfWork : IUnitOfWork
{
    private readonly ISession _session;

    public YesSqlUnitOfWork(ISession session)
    {
        _session = session;
    }

    public async Task CommitAsync()
    {
        try
        {
            await _session.SaveChangesAsync();
        }
        catch (ConcurrencyException exception)
        {
            throw new ConcurrencyConflictException("An aggregate was changed by another request.", exception);
        }
    }
}
