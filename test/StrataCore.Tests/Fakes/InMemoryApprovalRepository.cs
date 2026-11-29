using System.Text.Json;
using StrataCore.Application.Approvals;
using StrataCore.Domain.Approvals;

namespace StrataCore.Tests.Fakes;

/// <summary>
/// Stores workflows and requests as JSON, like the database does.
/// </summary>
public sealed class InMemoryApprovalRepository : IApprovalWorkflowRepository, IApprovalRequestRepository
{
    private readonly Dictionary<string, string> _workflows = [];
    private readonly Dictionary<string, string> _requests = [];

    Task<ApprovalWorkflow?> IApprovalWorkflowRepository.FindAsync(string workflowId)
        => Task.FromResult(_workflows.TryGetValue(workflowId, out var json) ? JsonSerializer.Deserialize<ApprovalWorkflow>(json) : null);

    public Task<IReadOnlyList<ApprovalWorkflow>> ListAsync(bool activeOnly)
        => Task.FromResult<IReadOnlyList<ApprovalWorkflow>>(_workflows.Values
            .Select(json => JsonSerializer.Deserialize<ApprovalWorkflow>(json)!)
            .Where(w => !activeOnly || w.IsActive)
            .ToList());

    public Task SaveAsync(ApprovalWorkflow workflow)
    {
        _workflows[workflow.WorkflowId] = JsonSerializer.Serialize(workflow);

        return Task.CompletedTask;
    }

    public Task<ApprovalRequest?> FindAsync(string requestId)
        => Task.FromResult(_requests.TryGetValue(requestId, out var json) ? Deserialize(json) : null);

    public Task<ApprovalRequest?> FindPendingForDocumentAsync(string documentId)
        => Task.FromResult(All().FirstOrDefault(r => r.DocumentId == documentId && r.IsPending));

    public Task<IReadOnlyList<ApprovalRequest>> ListForDocumentAsync(string documentId)
        => Task.FromResult<IReadOnlyList<ApprovalRequest>>(All().Where(r => r.DocumentId == documentId).ToList());

    public Task<IReadOnlyList<ApprovalRequest>> ListPendingForRolesAsync(IEnumerable<string> roles)
        => Task.FromResult<IReadOnlyList<ApprovalRequest>>(All().Where(r => r.IsPending && roles.Contains(r.CurrentStage!.RequiredRole)).ToList());

    public Task SaveAsync(ApprovalRequest request)
    {
        _requests[request.RequestId] = JsonSerializer.Serialize(request);

        return Task.CompletedTask;
    }

    private IEnumerable<ApprovalRequest> All() => _requests.Values.Select(Deserialize);

    private static ApprovalRequest Deserialize(string json) => JsonSerializer.Deserialize<ApprovalRequest>(json)!;
}
