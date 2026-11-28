using Microsoft.AspNetCore.Identity;
using OrchardCore.Users;
using OrchardCore.Users.Models;
using StrataCore.Application.Common;
using StrataCore.Domain.Common;

namespace StrataCore.Workspace.Services;

/// <summary>
/// Looks up the enabled users of the site with the ASP.NET Core Identity user manager.
/// </summary>
public sealed class UserDirectory : IUserDirectory
{
    private readonly UserManager<IUser> _userManager;

    public UserDirectory(UserManager<IUser> userManager)
    {
        _userManager = userManager;
    }

    public async Task<Actor> FindByNameAsync(string userNameOrEmail)
    {
        if (string.IsNullOrWhiteSpace(userNameOrEmail))
        {
            return null;
        }

        var user = await _userManager.FindByNameAsync(userNameOrEmail)
            ?? await _userManager.FindByEmailAsync(userNameOrEmail);

        return ToActor(user);
    }

    public async Task<Actor> FindByIdAsync(string userId)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return null;
        }

        return ToActor(await _userManager.FindByIdAsync(userId));
    }

    private static Actor ToActor(IUser user)
        => user is User { IsEnabled: true } enabled ? new Actor(enabled.UserId, enabled.UserName) : null;
}
