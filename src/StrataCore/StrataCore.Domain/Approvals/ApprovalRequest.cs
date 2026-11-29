using System.Text.Json.Serialization;
using StrataCore.Domain.Common;

namespace StrataCore.Domain.Approvals;

public enum ApprovalStatus
{
    Pending = 0,
    Approved = 1,
    Rejected = 2,
    Cancelled = 3,
}

/// <summary>
/// What a decision did to its request.
/// </summary>
public enum ApprovalOutcome
{
    /// <summary>The approval was recorded, the stage needs more approvals.</summary>
    Recorded,

    /// <summary>The stage got its approvals and the request moved to the next stage.</summary>
    StageCompleted,

    /// <summary>The last stage got its approvals: the document is approved.</summary>
    Approved,

    /// <summary>The document was rejected.</summary>
    Rejected,
}

public sealed record ApprovalDecision(int StageIndex, string UserId, string UserName, bool Approved, string? Comment, DateTime DecidedUtc);

/// <summary>
/// A document going through an approval workflow. The request enforces the rules of the review:
/// only users holding the role of the current stage decide, the submitter can't review their own
/// document (segregation of duties), each reviewer decides once per stage, and a rejection is explained.
/// </summary>
public sealed class ApprovalRequest
{
    public const int CommentMaxLength = 1000;

    [JsonInclude]
    [JsonPropertyName("Stages")]
    private List<ApprovalStage> _stages = [];

    [JsonInclude]
    [JsonPropertyName("Decisions")]
    private List<ApprovalDecision> _decisions = [];

    [JsonConstructor]
    private ApprovalRequest()
    {
    }

    [JsonInclude]
    public string RequestId { get; private set; } = string.Empty;

    [JsonInclude]
    public string DocumentId { get; private set; } = string.Empty;

    [JsonInclude]
    public string DocumentTitle { get; private set; } = string.Empty;

    [JsonInclude]
    public string WorkflowId { get; private set; } = string.Empty;

    [JsonInclude]
    public string WorkflowName { get; private set; } = string.Empty;

    [JsonInclude]
    public ApprovalStatus Status { get; private set; }

    [JsonInclude]
    public int CurrentStageIndex { get; private set; }

    [JsonInclude]
    public string SubmittedById { get; private set; } = string.Empty;

    [JsonInclude]
    public string SubmittedByName { get; private set; } = string.Empty;

    [JsonInclude]
    public DateTime SubmittedUtc { get; private set; }

    [JsonInclude]
    public DateTime StageStartedUtc { get; private set; }

    [JsonInclude]
    public DateTime? CompletedUtc { get; private set; }

    [JsonIgnore]
    public IReadOnlyList<ApprovalStage> Stages => _stages;

    [JsonIgnore]
    public IReadOnlyList<ApprovalDecision> Decisions => _decisions;

    [JsonIgnore]
    public bool IsPending => Status == ApprovalStatus.Pending;

    [JsonIgnore]
    public ApprovalStage? CurrentStage => IsPending ? _stages[CurrentStageIndex] : null;

    [JsonIgnore]
    public DateTime? CurrentStageDueUtc => CurrentStage is { } stage ? StageStartedUtc.AddHours(stage.DueInHours) : null;

    public bool IsOverdue(DateTime utcNow) => CurrentStageDueUtc is { } due && utcNow > due;

    /// <summary>
    /// Returns whether a user can decide on the current stage now.
    /// </summary>
    public bool CanDecide(string userId, IReadOnlySet<string> roles)
        => IsPending &&
           userId != SubmittedById &&
           roles.Contains(CurrentStage!.RequiredRole) &&
           !_decisions.Any(d => d.StageIndex == CurrentStageIndex && d.UserId == userId);

    public static ApprovalRequest Start(ApprovalWorkflow workflow, string documentId, string documentTitle, Actor submitter, DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(workflow);
        ArgumentNullException.ThrowIfNull(submitter);

        return new ApprovalRequest
        {
            RequestId = Ids.New(),
            DocumentId = documentId,
            DocumentTitle = documentTitle,
            WorkflowId = workflow.WorkflowId,
            WorkflowName = workflow.Name,
            _stages = [.. workflow.Stages],
            Status = ApprovalStatus.Pending,
            SubmittedById = submitter.UserId,
            SubmittedByName = submitter.UserName,
            SubmittedUtc = utcNow,
            StageStartedUtc = utcNow,
        };
    }

    public Result<ApprovalOutcome> Decide(Actor reviewer, IReadOnlySet<string> roles, bool approve, string? comment, DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(reviewer);
        ArgumentNullException.ThrowIfNull(roles);

        if (!IsPending)
        {
            return Error.Conflict("Approval.Closed", $"The request is already {Status.ToString().ToLowerInvariant()}.");
        }

        if (reviewer.UserId == SubmittedById)
        {
            return Error.Forbidden("Approval.OwnSubmission", "You can't review a document you submitted.");
        }

        var stage = CurrentStage!;

        if (!roles.Contains(stage.RequiredRole))
        {
            return Error.Forbidden("Approval.RoleRequired", $"The stage '{stage.Name}' is reviewed by the '{stage.RequiredRole}' role.");
        }

        if (_decisions.Any(d => d.StageIndex == CurrentStageIndex && d.UserId == reviewer.UserId))
        {
            return Error.Conflict("Approval.AlreadyDecided", "You already decided on this stage.");
        }

        var validComment = Text.Optional(comment, "comment", "Approval.Comment", CommentMaxLength);

        if (validComment.Failed)
        {
            return Result<ApprovalOutcome>.From(validComment);
        }

        if (!approve && validComment.Value is null)
        {
            return Error.Validation("Approval.ReasonRequired", "Explain why the document is rejected.");
        }

        _decisions.Add(new ApprovalDecision(CurrentStageIndex, reviewer.UserId, reviewer.UserName, approve, validComment.Value, utcNow));

        if (!approve)
        {
            Close(ApprovalStatus.Rejected, utcNow);

            return ApprovalOutcome.Rejected;
        }

        var approvals = _decisions.Count(d => d.StageIndex == CurrentStageIndex && d.Approved);

        if (approvals < stage.RequiredApprovals)
        {
            return ApprovalOutcome.Recorded;
        }

        if (CurrentStageIndex == _stages.Count - 1)
        {
            Close(ApprovalStatus.Approved, utcNow);

            return ApprovalOutcome.Approved;
        }

        CurrentStageIndex++;
        StageStartedUtc = utcNow;

        return ApprovalOutcome.StageCompleted;
    }

    public Result Cancel(DateTime utcNow)
    {
        if (!IsPending)
        {
            return Error.Conflict("Approval.Closed", $"The request is already {Status.ToString().ToLowerInvariant()}.");
        }

        Close(ApprovalStatus.Cancelled, utcNow);

        return Result.Success();
    }

    private void Close(ApprovalStatus status, DateTime utcNow)
    {
        Status = status;
        CompletedUtc = utcNow;
    }
}
