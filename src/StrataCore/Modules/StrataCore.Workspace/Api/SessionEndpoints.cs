using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using StrataCore.Application.Common;

namespace StrataCore.Workspace.Api;

/// <summary>
/// <c>GET api/strata/session</c>: describes the current user and returns the antiforgery token a
/// browser client must send with unsafe requests.
/// </summary>
public static class SessionEndpoints
{
    public static IEndpointRouteBuilder MapSessionEndpoints(this IEndpointRouteBuilder routes)
    {
        routes.MapStrataApiGroup("session")
            .MapGet(string.Empty, GetSessionAsync)
            .WithName("StrataGetSession");

        return routes;
    }

    private static async Task<IResult> GetSessionAsync(
        HttpContext httpContext,
        ICurrentUserAccessor currentUserAccessor,
        IAntiforgery antiforgery)
    {
        var user = await currentUserAccessor.GetCurrentUserAsync();
        var tokens = antiforgery.GetAndStoreTokens(httpContext);

        return TypedResults.Ok(new SessionResponse(
            user.UserId,
            user.Actor.UserName,
            [.. user.Roles.Order(StringComparer.OrdinalIgnoreCase)],
            [.. user.Capabilities.Order(StringComparer.Ordinal)],
            tokens.HeaderName,
            tokens.RequestToken));
    }
}

public sealed record SessionResponse(
    string UserId,
    string UserName,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Capabilities,
    string AntiforgeryHeaderName,
    string AntiforgeryToken);
