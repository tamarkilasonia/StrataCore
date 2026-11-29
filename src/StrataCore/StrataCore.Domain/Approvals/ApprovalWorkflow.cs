using System.Text.Json.Serialization;
using StrataCore.Domain.Common;

namespace StrataCore.Domain.Approvals;

/// <summary>
/// A stage of an approval workflow: the users of <see cref="RequiredRole"/> must give
/// <see cref="RequiredApprovals"/> approvals within <see cref="DueInHours"/>.
/// </summary>
public sealed record ApprovalStage(string Name, string RequiredRole, int RequiredApprovals, int DueInHours);

/// <summary>
/// The definition of an approval process: an ordered list of stages a document goes through.
/// Requests copy the stages when they start, so that changing a workflow never affects running requests.
/// </summary>
public sealed class ApprovalWorkflow
{
    public const int MaxStages = 10;
    public const int MaxApprovalsPerStage = 10;
    public const int MaxDueInHours = 24 * 30;

    [JsonInclude]
    [JsonPropertyName("Stages")]
    private List<ApprovalStage> _stages = [];

    [JsonConstructor]
    private ApprovalWorkflow()
    {
    }

    [JsonInclude]
    public string WorkflowId { get; private set; } = string.Empty;

    [JsonInclude]
    public string Name { get; private set; } = string.Empty;

    [JsonInclude]
    public string? Description { get; private set; }

    [JsonInclude]
    public bool IsActive { get; private set; }

    [JsonInclude]
    public DateTime ModifiedUtc { get; private set; }

    [JsonIgnore]
    public IReadOnlyList<ApprovalStage> Stages => _stages;

    public static Result<ApprovalWorkflow> Create(string? name, string? description, IReadOnlyList<ApprovalStage> stages, DateTime utcNow)
    {
        var workflow = new ApprovalWorkflow { WorkflowId = Ids.New(), IsActive = true };
        var updated = workflow.Update(name, description, stages, utcNow);

        return updated.Succeeded ? workflow : Result<ApprovalWorkflow>.From(updated);
    }

    public Result Update(string? name, string? description, IReadOnlyList<ApprovalStage>? stages, DateTime utcNow)
    {
        var errors = new List<Error>();
        var validName = Text.Required(name, "name", "Workflow.Name", 3, 100);
        var validDescription = Text.Optional(description, "description", "Workflow.Description", 1000);
        errors.AddRange(validName.Errors);
        errors.AddRange(validDescription.Errors);

        var normalized = new List<ApprovalStage>();

        if (stages is null || stages.Count == 0 || stages.Count > MaxStages)
        {
            errors.Add(Error.Validation("Workflow.StagesCount", $"A workflow has between 1 and {MaxStages} stages."));
        }
        else
        {
            foreach (var stage in stages)
            {
                var stageName = Text.Required(stage?.Name, "stage name", "Workflow.StageName", 2, 60);
                var role = Text.Required(stage?.RequiredRole, "stage role", "Workflow.StageRole", 1, 100);
                errors.AddRange(stageName.Errors);
                errors.AddRange(role.Errors);

                if (stage is null || stage.RequiredApprovals < 1 || stage.RequiredApprovals > MaxApprovalsPerStage)
                {
                    errors.Add(Error.Validation("Workflow.StageApprovals", $"A stage requires between 1 and {MaxApprovalsPerStage} approvals."));
                }

                if (stage is null || stage.DueInHours < 1 || stage.DueInHours > MaxDueInHours)
                {
                    errors.Add(Error.Validation("Workflow.StageDue", $"A stage is due within 1 to {MaxDueInHours} hours."));
                }

                if (stageName.Succeeded && role.Succeeded && stage is not null)
                {
                    normalized.Add(stage with { Name = stageName.Value, RequiredRole = role.Value });
                }
            }

            if (normalized.Select(s => s.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != normalized.Count)
            {
                errors.Add(Error.Validation("Workflow.StageNameDuplicate", "The names of the stages must be unique."));
            }
        }

        if (errors.Count > 0)
        {
            return Result.Failure(errors);
        }

        Name = validName.Value;
        Description = validDescription.Value;
        _stages = normalized;
        ModifiedUtc = utcNow;

        return Result.Success();
    }

    public void SetActive(bool isActive, DateTime utcNow)
    {
        IsActive = isActive;
        ModifiedUtc = utcNow;
    }
}
