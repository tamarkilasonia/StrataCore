namespace StrataCore.Application.Common;

/// <summary>
/// Thrown by a repository when an aggregate was changed by another request since it was loaded.
/// The use cases report it as a conflict, so that the user can reload and retry.
/// </summary>
public sealed class ConcurrencyConflictException : Exception
{
    public ConcurrencyConflictException()
    {
    }

    public ConcurrencyConflictException(string message)
        : base(message)
    {
    }

    public ConcurrencyConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
