using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using StrataCore.Application.Approvals;
using StrataCore.Domain.Approvals;
using StrataCore.Workspace.Api;

namespace StrataCore.Approvals.Api;

/// <summary>
/// The approval endpoints of the REST API: workflows, submissions, the review inbox and decisions.
/// </summary>
public static class ApprovalEndpoints
{
    public static IEndpointRouteBuilder MapApprovalEndpoints(this IEndpointRouteBuilder routes)
    {
        var workflows = routes.MapStrataApiGroup("workflows");
        workflows.MapGet(string.Empty, ListWorkflowsAsync).WithName("StrataListWorkflows");
        workflows.MapPost(string.Empty, CreateWorkflowAsync).WithName("StrataCreateWorkflow");
        workflows.MapPut("{id}", UpdateWorkflowAsync).WithName("StrataUpdateWorkflow");

        var documents = routes.MapStrataApiGroup("documents");
        documents.MapPost("{id}/submit", SubmitAsync).WithName("StrataSubmitDocument");
        documents.MapGet("{id}/approvals", ListForDocumentAsync).WithName("StrataListDocumentApprovals");

        var approvals = routes.MapStrataApiGroup("approvals");
        approvals.MapGet("inbox", InboxAsync).WithName("StrataApprovalInbox");
        approvals.MapGet("{id}", GetAsync).WithName("StrataGetApproval");
        approvals.MapPost("{id}/decision", DecideAsync).WithName("StrataDecideApproval");
        approvals.MapPost("{id}/cancel", CancelAsync).WithName("StrataCancelApproval");

        return routes;
    }

    private static async Task<IResult> ListWorkflowsAsync(ApprovalService approvals)
        => TypedResults.Ok((await approvals.ListWorkflowsAsync()).Select(WorkflowResponse.From).ToList());

    private static async Task<IResult> CreateWorkflowAsync(WorkflowRequest request, ApprovalService approvals)
    {
        var result = await approvals.CreateWorkflowAsync(request?.Name, request?.Description, request?.Stages ?? []);

        return result.Succeeded
            ? TypedResults.Created($"/{StrataApi.RoutePrefix}/workflows/{result.Value.WorkflowId}", WorkflowResponse.From(result.Value))
            : result.ToProblem();
    }

    private static async Task<IResult> UpdateWorkflowAsync(string id, WorkflowRequest request, ApprovalService approvals)
        => (await approvals.UpdateWorkflowAsync(id, request?.Name, request?.Description, request?.Stages ?? [], request?.IsActive ?? true))
            .ToHttpResult(WorkflowResponse.From);

    private static async Task<IResult> SubmitAsync(string id, SubmitRequest request, ApprovalService approvals, TimeProvider clock)
    {
        var result = await approvals.SubmitAsync(id, request?.WorkflowId);

        return result.Succeeded
            ? TypedResults.Created($"/{StrataApi.RoutePrefix}/approvals/{result.Value.RequestId}", ApprovalResponse.From(result.Value, clock.GetUtcNow().UtcDateTime))
            : result.ToProblem();
    }

    private static async Task<IResult> ListForDocumentAsync(string id, ApprovalService approvals, TimeProvider clock)
        => (await approvals.ListForDocumentAsync(id)).ToHttpResult(list => list.Select(r => ApprovalResponse.From(r, clock.GetUtcNow().UtcDateTime)).ToList());

    private static async Task<IResult> InboxAsync(ApprovalService approvals, TimeProvider clock)
        => TypedResults.Ok((await approvals.InboxAsync()).Select(r => ApprovalResponse.From(r, clock.GetUtcNow().UtcDateTime)).ToList());

    private static async Task<IResult> GetAsync(string id, ApprovalService approvals, TimeProvider clock)
        => (await approvals.GetAsync(id)).ToHttpResult(r => ApprovalResponse.From(r, clock.GetUtcNow().UtcDateTime));

    private static async Task<IResult> DecideAsync(string id, DecisionRequest request, ApprovalService approvals)
    {
        if (request?.Approve is null)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["Approval.DecisionRequired"] = ["Set 'approve' to true or false."] });
        }

        return (await approvals.DecideAsync(id, request.Approve.Value, request.Comment)).ToHttpResult(outcome => new { outcome = outcome.ToString() });
    }

    private static async Task<IResult> CancelAsync(string id, ApprovalService approvals)
        => (await approvals.CancelAsync(id)).ToHttpResult();
}

public sealed class WorkflowRequest
{
    public string Name { get; set; }

    public string Description { get; set; }

    public bool? IsActive { get; set; }

    public List<ApprovalStage> Stages { get; set; } = [];
}

public sealed class SubmitRequest
{
    public string WorkflowId { get; set; }
}

public sealed class DecisionRequest
{
    public bool? Approve { get; set; }

    public string Comment { get; set; }
}

public sealed record WorkflowResponse(string Id, string Name, string Description, bool IsActive, IReadOnlyList<ApprovalStage> Stages)
{
    public static WorkflowResponse From(ApprovalWorkflow w) => new(w.WorkflowId, w.Name, w.Description, w.IsActive, w.Stages);
}

public sealed record ApprovalResponse(
    string Id,
    string DocumentId,
    string DocumentTitle,
    string WorkflowName,
    string Status,
    string CurrentStage,
    string CurrentRole,
    DateTime? DueUtc,
    bool IsOverdue,
    string SubmittedBy,
    DateTime SubmittedUtc,
    DateTime? CompletedUtc,
    IReadOnlyList<ApprovalDecision> Decisions)
{
    public static ApprovalResponse From(ApprovalRequest r, DateTime utcNow) => new(
        r.RequestId,
        r.DocumentId,
        r.DocumentTitle,
        r.WorkflowName,
        r.Status.ToString(),
        r.CurrentStage?.Name,
        r.CurrentStage?.RequiredRole,
        r.CurrentStageDueUtc,
        r.IsOverdue(utcNow),
        r.SubmittedByName,
        r.SubmittedUtc,
        r.CompletedUtc,
        r.Decisions);
}
