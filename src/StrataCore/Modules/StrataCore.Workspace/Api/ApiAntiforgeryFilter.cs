using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace StrataCore.Workspace.Api;

/// <summary>
/// Protects the API against cross-site request forgery. A request authenticated with the site
/// cookie is sent by the browser automatically, so an unsafe method must carry the antiforgery
/// token returned by <c>GET api/strata/session</c>. A bearer token is never sent automatically,
/// so such requests are not checked.
/// </summary>
public sealed class ApiAntiforgeryFilter : IEndpointFilter
{
    public async ValueTask<object> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var httpContext = context.HttpContext;
        var request = httpContext.Request;

        if (!IsSafeMethod(request.Method) && !StrataApi.HasBearerToken(request))
        {
            var antiforgery = httpContext.RequestServices.GetRequiredService<IAntiforgery>();

            if (!await antiforgery.IsRequestValidAsync(httpContext))
            {
                return TypedResults.Problem(
                    title: "Invalid antiforgery token",
                    detail: "Requests authenticated with the site cookie must send the antiforgery header returned by 'GET api/strata/session'.",
                    statusCode: StatusCodes.Status400BadRequest);
            }
        }

        return await next(context);
    }

    private static bool IsSafeMethod(string method)
        => HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method);
}
