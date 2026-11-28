using Microsoft.AspNetCore.Http;
using StrataCore.Domain.Common;

namespace StrataCore.Workspace.Api;

/// <summary>
/// Maps the business <see cref="Result"/>s of the application layer to RFC 9457 problem responses.
/// </summary>
public static class ResultHttpExtensions
{
    public static IResult ToProblem(this Result result)
    {
        ArgumentNullException.ThrowIfNull(result);

        if (result.Succeeded)
        {
            throw new ArgumentException("A successful result is not a problem.", nameof(result));
        }

        var error = result.FirstError;

        if (error.Kind == ErrorKind.Validation)
        {
            var errors = result.Errors
                .Where(e => e.Kind == ErrorKind.Validation)
                .GroupBy(e => e.Code)
                .ToDictionary(group => group.Key, group => group.Select(e => e.Message).ToArray());

            return TypedResults.ValidationProblem(errors, title: "The request is invalid.");
        }

        var statusCode = error.Kind switch
        {
            ErrorKind.NotFound => StatusCodes.Status404NotFound,
            ErrorKind.Conflict => StatusCodes.Status409Conflict,
            ErrorKind.Forbidden => StatusCodes.Status403Forbidden,
            _ => StatusCodes.Status400BadRequest,
        };

        return TypedResults.Problem(
            title: error.Message,
            statusCode: statusCode,
            extensions: new Dictionary<string, object> { ["code"] = error.Code });
    }

    /// <summary>
    /// Returns <c>200 OK</c> with the mapped value of a successful result, or its problem.
    /// </summary>
    public static IResult ToHttpResult<T, TResponse>(this Result<T> result, Func<T, TResponse> map)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(map);

        return result.Succeeded ? TypedResults.Ok(map(result.Value)) : result.ToProblem();
    }

    /// <summary>
    /// Returns <c>204 No Content</c> for a successful result, or its problem.
    /// </summary>
    public static IResult ToHttpResult(this Result result)
    {
        ArgumentNullException.ThrowIfNull(result);

        return result.Succeeded ? TypedResults.NoContent() : result.ToProblem();
    }
}
