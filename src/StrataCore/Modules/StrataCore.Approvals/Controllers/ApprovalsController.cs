using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using StrataCore.Application.Approvals;
using StrataCore.Application.Common;
using StrataCore.Domain.Approvals;
using StrataCore.Workspace.Mvc;

namespace StrataCore.Approvals.Controllers;

[Route("approvals")]
public sealed class ApprovalsController : WorkspaceController
{
    private readonly ApprovalService _approvals;
    private readonly ICurrentUserAccessor _currentUserAccessor;
    private readonly TimeProvider _timeProvider;
    internal readonly IStringLocalizer S;

    public ApprovalsController(ApprovalService approvals, ICurrentUserAccessor currentUserAccessor, TimeProvider timeProvider, IStringLocalizer<ApprovalsController> localizer)
    {
        _approvals = approvals;
        _currentUserAccessor = currentUserAccessor;
        _timeProvider = timeProvider;
        S = localizer;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        var user = await _currentUserAccessor.GetCurrentUserAsync();

        if (!user.Has(Capability.AccessWorkspace))
        {
            return Forbid();
        }

        ViewData["Workflows"] = await _approvals.ListWorkflowsAsync();
        ViewData["CanManage"] = user.Has(Capability.ManageApprovalWorkflows);
        ViewData["UtcNow"] = _timeProvider.GetUtcNow().UtcDateTime;

        return View(await _approvals.InboxAsync());
    }

    [HttpPost("{id}/decide")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Decide(string id, bool approve, string comment)
    {
        var result = await _approvals.DecideAsync(id, approve, comment);
        string message = result.Succeeded ? result.Value switch
        {
            ApprovalOutcome.Approved => S["The document is approved and its version published."],
            ApprovalOutcome.Rejected => S["The document was rejected."],
            ApprovalOutcome.StageCompleted => S["The stage is complete: the document moved to the next stage."],
            _ => S["Your approval was recorded."],
        } : null;

        return RedirectWithResult(result, message, nameof(Index), null);
    }

    [HttpPost("submit/{documentId}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Submit(string documentId, string workflowId)
        => RedirectWithResult(await _approvals.SubmitAsync(documentId, workflowId), S["The document was submitted for review."], "Details", new { area = "StrataCore.Documents", controller = "Documents", id = documentId });

    [HttpPost("{id}/cancel")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(string id, string documentId)
        => RedirectWithResult(await _approvals.CancelAsync(id), S["The review was cancelled."], "Details", new { area = "StrataCore.Documents", controller = "Documents", id = documentId });

    [HttpPost("workflows")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateWorkflow(string name, string description, string stageName, string role, int approvals = 1, int dueInHours = 72)
        => RedirectWithResult(
            await _approvals.CreateWorkflowAsync(name, description, [new ApprovalStage(stageName, role, approvals, dueInHours)]),
            S["The workflow was created."],
            nameof(Index),
            null);
}
