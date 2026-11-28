using Microsoft.AspNetCore.Mvc.ModelBinding;
using StrataCore.Domain.Common;

namespace StrataCore.Workspace.Mvc;

/// <summary>
/// Reports the errors of a failed <see cref="Result"/> on the fields of a form.
/// </summary>
public static class ResultModelStateExtensions
{
    /// <summary>
    /// Adds each error to the field whose name follows the aggregate name in its code: the error
    /// <c>Document.TitleLength</c> goes to the <c>Title</c> field when <paramref name="fields"/> holds it,
    /// and to the summary of the form otherwise.
    /// </summary>
    public static void AddErrors(this ModelStateDictionary modelState, Result result, params string[] fields)
    {
        ArgumentNullException.ThrowIfNull(modelState);
        ArgumentNullException.ThrowIfNull(result);

        foreach (var error in result.Errors)
        {
            var name = error.Code.Contains('.', StringComparison.Ordinal) ? error.Code[(error.Code.IndexOf('.', StringComparison.Ordinal) + 1)..] : error.Code;
            var field = fields.FirstOrDefault(f => name.StartsWith(f, StringComparison.Ordinal)) ?? string.Empty;

            modelState.AddModelError(field, error.Message);
        }
    }
}
