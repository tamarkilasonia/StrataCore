using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using OrchardCore;

namespace StrataCore.Workspace.Api;

/// <summary>
/// The conventions shared by every endpoint of the StrataCore REST API.
/// </summary>
public static class StrataApi
{
    public const string RoutePrefix = "api/strata";

    public const string AuthorizationPolicy = "StrataApi";

    /// <summary>
    /// The authentication scheme of the API: it authenticates a bearer token with the Orchard Core
    /// 'Api' scheme and any other request with the site cookie, and always answers an unauthenticated
    /// request with <c>401</c> instead of redirecting it to the login page.
    /// </summary>
    public const string AuthenticationScheme = "StrataApi";

    public const string Tag = "StrataCore";

    /// <summary>
    /// Creates a group of endpoints under <c>api/strata/{prefix}</c> requiring an authenticated user,
    /// either with a bearer token or with the site cookie. Requests authenticated with the cookie
    /// must send an antiforgery token for unsafe methods.
    /// </summary>
    public static RouteGroupBuilder MapStrataApiGroup(this IEndpointRouteBuilder routes, string prefix)
    {
        ArgumentNullException.ThrowIfNull(routes);

        return routes.MapGroup($"{RoutePrefix}/{prefix}")
            .WithTags(Tag)
            .RequireAuthorization(AuthorizationPolicy)
            .DisableAntiforgery()
            .AddEndpointFilter<ApiAntiforgeryFilter>();
    }

    internal static void AddPolicy(AuthorizationOptions options)
    {
        options.AddPolicy(AuthorizationPolicy, policy =>
        {
            policy.AddAuthenticationSchemes(AuthenticationScheme);
            policy.RequireAuthenticatedUser();
        });
    }

    internal static void ConfigureScheme(PolicySchemeOptions options)
    {
        options.ForwardDefaultSelector = context => HasBearerToken(context.Request)
            ? OrchardCoreConstants.AuthenticationSchemes.Api
            : IdentityConstants.ApplicationScheme;

        // The 'Api' scheme answers with a status code, where the cookie scheme would redirect.
        options.ForwardChallenge = OrchardCoreConstants.AuthenticationSchemes.Api;
        options.ForwardForbid = OrchardCoreConstants.AuthenticationSchemes.Api;
    }

    /// <summary>
    /// Returns whether a request is authenticated with a bearer token instead of the ambient site cookie.
    /// </summary>
    internal static bool HasBearerToken(HttpRequest request)
        => request.Headers.Authorization.Any(value => value?.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) == true);
}
