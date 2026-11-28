using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StrataCore.Domain.Common;

namespace StrataCore.Workspace.Mvc;

/// <summary>
/// The base of the workspace controllers: requires a signed in user and maps business errors to responses.
/// </summary>
[Authorize]
public abstract class WorkspaceController : Controller
{
    public const string MessageKey = "strata:message";
    public const string ErrorKey = "strata:error";

    protected void Confirm(string message) => TempData[MessageKey] = message;

    protected void Alert(string message) => TempData[ErrorKey] = message;

    /// <summary>
    /// Returns the response of an error that a page can't show on a form.
    /// </summary>
    protected IActionResult ErrorResult(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);

        return error.Kind switch
        {
            ErrorKind.NotFound => NotFound(),
            ErrorKind.Forbidden => Forbid(),
            _ => BadRequest(error.Message),
        };
    }

    /// <summary>
    /// Shows the message of a failed action on the next page, or returns the not found or forbidden response.
    /// </summary>
    protected IActionResult RedirectWithResult(Result result, string successMessage, string action, object routeValues)
    {
        ArgumentNullException.ThrowIfNull(result);

        if (result.Failed)
        {
            if (result.FirstError.Kind is ErrorKind.NotFound or ErrorKind.Forbidden)
            {
                return ErrorResult(result.FirstError);
            }

            Alert(string.Join(" ", result.Errors.Select(e => e.Message)));
        }
        else
        {
            Confirm(successMessage);
        }

        return RedirectToAction(action, routeValues);
    }
}
