using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using StrataCore.Application.Documents;
using StrataCore.Documents.Api;
using StrataCore.Domain.Documents;
using StrataCore.Workspace.Mvc;

namespace StrataCore.Documents.Controllers;

/// <summary>
/// The file actions of the document details page: upload, check-out, restore and download.
/// </summary>
[Route("documents/{id}")]
public sealed class DocumentFilesController : WorkspaceController
{
    private readonly DocumentVersioningService _versioning;
    internal readonly IStringLocalizer S;

    public DocumentFilesController(DocumentVersioningService versioning, IStringLocalizer<DocumentFilesController> localizer)
    {
        _versioning = versioning;
        S = localizer;
    }

    [HttpPost("upload")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Upload(string id, IFormFile file, string comment, bool checkIn)
    {
        if (file is null)
        {
            Alert(S["Choose a file to upload."]);

            return RedirectToAction("Details", "Documents", new { id });
        }

        await using var stream = file.OpenReadStream();
        var result = await _versioning.UploadAsync(id, file.FileName, file.Length, stream, comment, checkIn, HttpContext.RequestAborted);

        return RedirectWithResult(result, S["The new version was uploaded."], "Details", new { id, controller = "Documents" });
    }

    [HttpPost("checkout")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CheckOut(string id)
        => RedirectWithResult(await _versioning.CheckOutAsync(id), S["The document is checked out to you."], "Details", new { id, controller = "Documents" });

    [HttpPost("release")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Release(string id)
        => RedirectWithResult(await _versioning.ReleaseCheckOutAsync(id), S["The check-out was released."], "Details", new { id, controller = "Documents" });

    [HttpPost("versions/{number}/restore")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Restore(string id, string number)
    {
        if (!VersionNumber.TryParse(number, out var parsed))
        {
            return NotFound();
        }

        return RedirectWithResult(await _versioning.RestoreAsync(id, parsed), S["The version was restored."], "Details", new { id, controller = "Documents" });
    }

    [HttpGet("versions/{number}/download")]
    public async Task<IActionResult> Download(string id, string number)
    {
        if (!VersionNumber.TryParse(number, out var parsed))
        {
            return NotFound();
        }

        var result = await VersionEndpoints.SendVersionAsync(id, parsed, _versioning, HttpContext);

        return new HttpResultAdapter(result);
    }

    /// <summary>
    /// Runs a minimal API result from an MVC action, so that both share the download logic.
    /// </summary>
    private sealed class HttpResultAdapter : IActionResult
    {
        private readonly IResult _result;

        public HttpResultAdapter(IResult result)
        {
            _result = result;
        }

        public Task ExecuteResultAsync(ActionContext context) => _result.ExecuteAsync(context.HttpContext);
    }
}
