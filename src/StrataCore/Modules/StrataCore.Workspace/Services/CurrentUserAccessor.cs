using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using StrataCore.Application.Common;
using StrataCore.Domain.Common;

namespace StrataCore.Workspace.Services;

/// <summary>
/// Builds the <see cref="UserContext"/> of the current request from its claims principal, and
/// evaluates every StrataCore permission once per request.
/// </summary>
public sealed class CurrentUserAccessor : ICurrentUserAccessor
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IAuthorizationService _authorizationService;
    private readonly IEnumerable<IUserContextEnricher> _enrichers;
    private readonly ClaimsIdentityOptions _claimsOptions;

    private UserContext _current;

    public CurrentUserAccessor(
        IHttpContextAccessor httpContextAccessor,
        IAuthorizationService authorizationService,
        IEnumerable<IUserContextEnricher> enrichers,
        IOptions<IdentityOptions> identityOptions)
    {
        _httpContextAccessor = httpContextAccessor;
        _authorizationService = authorizationService;
        _enrichers = enrichers;
        _claimsOptions = identityOptions.Value.ClaimsIdentity;
    }

    public async Task<UserContext> GetCurrentUserAsync()
    {
        if (_current is not null)
        {
            return _current;
        }

        var principal = _httpContextAccessor.HttpContext?.User;

        if (principal?.Identity?.IsAuthenticated != true)
        {
            return _current = UserContext.Anonymous;
        }

        var userId = principal.FindFirstValue(_claimsOptions.UserIdClaimType)
            ?? principal.FindFirstValue("sub")
            ?? string.Empty;

        var userName = principal.FindFirstValue(_claimsOptions.UserNameClaimType)
            ?? principal.Identity.Name
            ?? userId;

        var roles = principal.FindAll(_claimsOptions.RoleClaimType).Select(claim => claim.Value);

        var capabilities = new List<string>();

        foreach (var (capability, permission) in StrataPermissions.ByCapability)
        {
            if (await _authorizationService.AuthorizeAsync(principal, permission))
            {
                capabilities.Add(capability);
            }
        }

        var context = new UserContext(new Actor(userId, userName), isAuthenticated: true, roles, capabilities);

        foreach (var enricher in _enrichers)
        {
            context = await enricher.EnrichAsync(principal, context);
        }

        return _current = context;
    }
}
