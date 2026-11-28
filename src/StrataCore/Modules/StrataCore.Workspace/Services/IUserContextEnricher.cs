using System.Security.Claims;
using StrataCore.Application.Common;

namespace StrataCore.Workspace.Services;

/// <summary>
/// Lets a module add what it knows about the current user to the <see cref="UserContext"/>,
/// such as the capabilities backed by its own permissions.
/// </summary>
public interface IUserContextEnricher
{
    Task<UserContext> EnrichAsync(ClaimsPrincipal principal, UserContext context);
}
