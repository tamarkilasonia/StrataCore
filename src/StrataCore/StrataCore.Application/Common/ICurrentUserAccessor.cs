namespace StrataCore.Application.Common;

/// <summary>
/// Resolves the <see cref="UserContext"/> of the current request.
/// </summary>
public interface ICurrentUserAccessor
{
    Task<UserContext> GetCurrentUserAsync();
}
