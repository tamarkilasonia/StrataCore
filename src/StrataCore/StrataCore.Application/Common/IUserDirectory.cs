using StrataCore.Domain.Common;

namespace StrataCore.Application.Common;

/// <summary>
/// Looks up the users of the site.
/// </summary>
public interface IUserDirectory
{
    /// <summary>
    /// Finds an enabled user by user name or email, or returns <see langword="null"/>.
    /// </summary>
    Task<Actor?> FindByNameAsync(string userNameOrEmail);

    /// <summary>
    /// Finds an enabled user by identifier, or returns <see langword="null"/>.
    /// </summary>
    Task<Actor?> FindByIdAsync(string userId);
}
