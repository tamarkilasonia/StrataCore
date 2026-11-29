using StrataCore.Application.Common;
using StrataCore.Application.Documents;
using StrataCore.Domain.Approvals;
using StrataCore.Domain.Common;
using StrataCore.Domain.Documents;

namespace StrataCore.Application.Approvals;

public interface IApprovalWorkflowRepository
{
    Task<ApprovalWorkflow?> FindAsync(string workflowId);

    Task<IReadOnlyList<ApprovalWorkflow>> ListAsync(bool activeOnly);

    Task SaveAsync(ApprovalWorkflow workflow);
}

public interface IApprovalRequestRepository
{
    Task<ApprovalRequest?> FindAsync(string requestId);

    Task<ApprovalRequest?> FindPendingForDocumentAsync(string documentId);

    Task<IReadOnlyList<ApprovalRequest>> ListForDocumentAsync(string documentId);

    /// <summary>Returns the pending requests whose current stage is reviewed by one of <paramref name="roles"/>.</summary>
    Task<IReadOnlyList<ApprovalRequest>> ListPendingForRolesAsync(IEnumerable<string> roles);

    Task SaveAsync(ApprovalRequest request);
}

/// <summary>
/// The use cases of the approval workflows: defining workflows, submitting documents, and reviewing them.
/// A request and its document change together: the request decides, the document follows its lifecycle.
/// </summary>
public sealed class ApprovalService
{
    public static readonly Error RequestNotFound = Error.NotFound("Approval.NotFound", "The approval request doesn't exist.");
    public static readonly Error WorkflowNotFound = Error.NotFound("Workflow.NotFound", "The workflow doesn't exist or is inactive.");
    public static readonly Error ManageForbidden = Error.Forbidden("Workflow.Forbidden", "You are not allowed to manage approval workflows.");

    private readonly IApprovalWorkflowRepository _workflows;
    private readonly IApprovalRequestRepository _requests;
    private readonly IDocumentRepository _documents;
    private readonly ICurrentUserAccessor _currentUserAccessor;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public ApprovalService(
        IApprovalWorkflowRepository workflows,
        IApprovalRequestRepository requests,
        IDocumentRepository documents,
        ICurrentUserAccessor currentUserAccessor,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _unitOfWork = unitOfWork;
        _workflows = workflows;
        _requests = requests;
        _documents = documents;
        _currentUserAccessor = currentUserAccessor;
        _timeProvider = timeProvider;
    }

    private DateTime UtcNow => _timeProvider.GetUtcNow().UtcDateTime;

    public async Task<IReadOnlyList<ApprovalWorkflow>> ListWorkflowsAsync()
    {
        var user = await _currentUserAccessor.GetCurrentUserAsync();

        return await _workflows.ListAsync(activeOnly: !user.Has(Capability.ManageApprovalWorkflows));
    }

    public async Task<Result<ApprovalWorkflow>> CreateWorkflowAsync(string? name, string? description, IReadOnlyList<ApprovalStage> stages)
    {
        if (!(await _currentUserAccessor.GetCurrentUserAsync()).Has(Capability.ManageApprovalWorkflows))
        {
            return ManageForbidden;
        }

        var created = ApprovalWorkflow.Create(name, description, stages, UtcNow);

        if (created.Succeeded)
        {
            await _workflows.SaveAsync(created.Value);
            await _unitOfWork.CommitAsync();
        }

        return created;
    }

    public async Task<Result<ApprovalWorkflow>> UpdateWorkflowAsync(string workflowId, string? name, string? description, IReadOnlyList<ApprovalStage> stages, bool isActive)
    {
        if (!(await _currentUserAccessor.GetCurrentUserAsync()).Has(Capability.ManageApprovalWorkflows))
        {
            return ManageForbidden;
        }

        var workflow = Ids.IsValid(workflowId) ? await _workflows.FindAsync(workflowId) : null;

        if (workflow is null)
        {
            return WorkflowNotFound;
        }

        var updated = workflow.Update(name, description, stages, UtcNow);

        if (updated.Failed)
        {
            return Result<ApprovalWorkflow>.From(updated);
        }

        workflow.SetActive(isActive, UtcNow);
        await _workflows.SaveAsync(workflow);
        await _unitOfWork.CommitAsync();

        return workflow;
    }

    /// <summary>
    /// Submits a document the current user can edit to an active workflow.
    /// </summary>
    public async Task<Result<ApprovalRequest>> SubmitAsync(string documentId, string workflowId)
    {
        var user = await _currentUserAccessor.GetCurrentUserAsync();
        var document = await FindVisibleDocumentAsync(documentId, user);

        if (document is null)
        {
            return DocumentErrors.NotFound;
        }

        if (!DocumentAccessPolicy.CanEdit(document, user))
        {
            return DocumentErrors.EditForbidden;
        }

        var workflow = Ids.IsValid(workflowId) ? await _workflows.FindAsync(workflowId) : null;

        if (workflow is null || !workflow.IsActive)
        {
            return WorkflowNotFound;
        }

        if (await _requests.FindPendingForDocumentAsync(documentId) is not null)
        {
            return Error.Conflict("Approval.AlreadyPending", "The document already has a pending approval request.");
        }

        var submitted = document.SubmitForReview(user.Actor, UtcNow, workflow.Name);

        if (submitted.Failed)
        {
            return Result<ApprovalRequest>.From(submitted);
        }

        var request = ApprovalRequest.Start(workflow, document.DocumentId, document.Title, user.Actor, UtcNow);

        await _requests.SaveAsync(request);
        await _documents.SaveAsync(document);

        if (!await TryCommitAsync())
        {
            return ConcurrentChange;
        }

        return request;
    }

    /// <summary>
    /// Records the decision of the current user on the current stage of a request, and approves or rejects
    /// the document when the request completes.
    /// </summary>
    public async Task<Result<ApprovalOutcome>> DecideAsync(string requestId, bool approve, string? comment)
    {
        var user = await _currentUserAccessor.GetCurrentUserAsync();
        var (request, document) = await FindRequestAsync(requestId, user);

        if (request is null || document is null)
        {
            return RequestNotFound;
        }

        var outcome = request.Decide(user.Actor, user.Roles, approve, comment, UtcNow);

        if (outcome.Failed)
        {
            return outcome;
        }

        if (outcome.Value == ApprovalOutcome.Approved)
        {
            document.Approve(user.Actor, UtcNow);
        }
        else if (outcome.Value == ApprovalOutcome.Rejected)
        {
            document.Reject(user.Actor, comment!.Trim(), UtcNow);
        }

        await _requests.SaveAsync(request);

        if (outcome.Value is ApprovalOutcome.Approved or ApprovalOutcome.Rejected)
        {
            await _documents.SaveAsync(document);
        }

        // The request is checked for concurrency: two reviewers deciding at once can't both complete a stage.
        if (!await TryCommitAsync())
        {
            return ConcurrentChange;
        }

        return outcome;
    }

    /// <summary>
    /// Cancels a pending request: allowed to its submitter and to document managers.
    /// </summary>
    public async Task<Result> CancelAsync(string requestId)
    {
        var user = await _currentUserAccessor.GetCurrentUserAsync();
        var (request, document) = await FindRequestAsync(requestId, user);

        if (request is null || document is null)
        {
            return RequestNotFound;
        }

        if (request.SubmittedById != user.UserId && !user.Has(Capability.ManageAllDocuments))
        {
            return Error.Forbidden("Approval.CancelForbidden", "Only the submitter or a document manager can cancel the request.");
        }

        var cancelled = request.Cancel(UtcNow);

        if (cancelled.Failed)
        {
            return cancelled;
        }

        document.WithdrawFromReview(user.Actor, UtcNow);
        await _requests.SaveAsync(request);
        await _documents.SaveAsync(document);

        return await TryCommitAsync() ? Result.Success() : ConcurrentChange;
    }

    public async Task<Result<ApprovalRequest>> GetAsync(string requestId)
    {
        var user = await _currentUserAccessor.GetCurrentUserAsync();
        var (request, _) = await FindRequestAsync(requestId, user);

        return request is null ? RequestNotFound : request;
    }

    public async Task<Result<IReadOnlyList<ApprovalRequest>>> ListForDocumentAsync(string documentId)
    {
        var user = await _currentUserAccessor.GetCurrentUserAsync();

        if (await FindVisibleDocumentAsync(documentId, user) is null)
        {
            return DocumentErrors.NotFound;
        }

        return Result.Success(await _requests.ListForDocumentAsync(documentId));
    }

    /// <summary>
    /// Returns the requests waiting for a decision of the current user, the most urgent first.
    /// </summary>
    public async Task<IReadOnlyList<ApprovalRequest>> InboxAsync()
    {
        var user = await _currentUserAccessor.GetCurrentUserAsync();

        if (!user.IsAuthenticated || user.Roles.Count == 0)
        {
            return [];
        }

        var pending = await _requests.ListPendingForRolesAsync(user.Roles);

        return pending
            .Where(r => r.CanDecide(user.UserId, user.Roles))
            .OrderBy(r => r.CurrentStageDueUtc)
            .ToList();
    }

    private static readonly Error ConcurrentChange = Error.Conflict("Approval.ConcurrentChange", "The request was changed by someone else in the meantime. Reload it and try again.");

    private async Task<bool> TryCommitAsync()
    {
        try
        {
            await _unitOfWork.CommitAsync();

            return true;
        }
        catch (ConcurrencyConflictException)
        {
            return false;
        }
    }

    private async Task<ManagedDocument?> FindVisibleDocumentAsync(string documentId, UserContext user)
    {
        if (!Ids.IsValid(documentId))
        {
            return null;
        }

        var document = await _documents.FindAsync(documentId);

        return document is not null && DocumentAccessPolicy.CanView(document, user) ? document : null;
    }

    /// <summary>
    /// Loads a request with its document. Reviewers see the documents they must review, whatever their
    /// confidentiality: the request is how the document reaches them.
    /// </summary>
    private async Task<(ApprovalRequest? Request, ManagedDocument? Document)> FindRequestAsync(string requestId, UserContext user)
    {
        var request = Ids.IsValid(requestId) ? await _requests.FindAsync(requestId) : null;

        if (request is null)
        {
            return (null, null);
        }

        var document = await _documents.FindAsync(request.DocumentId);

        if (document is null)
        {
            return (null, null);
        }

        var isReviewer = request.Stages.Any(s => user.IsInRole(s.RequiredRole)) || request.Decisions.Any(d => d.UserId == user.UserId);

        return DocumentAccessPolicy.CanView(document, user) || isReviewer ? (request, document) : (null, null);
    }
}
