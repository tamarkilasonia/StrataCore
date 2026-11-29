using OrchardCore.Data.Migration;
using StrataCore.Application.Approvals;
using StrataCore.Domain.Approvals;
using StrataCore.Domain.Common;
using YesSql;
using YesSql.Indexes;
using YesSql.Services;
using YesSql.Sql;

namespace StrataCore.Approvals.Services;

public static class ApprovalCollections
{
    public const string Approvals = "StrataApprovals";
}

public sealed class StrataWorkflowIndex : MapIndex
{
    public string WorkflowKey { get; set; }

    public string Name { get; set; }

    public bool IsActive { get; set; }
}

public sealed class StrataApprovalRequestIndex : MapIndex
{
    public string RequestKey { get; set; }

    public string DocumentKey { get; set; }

    public string WorkflowKey { get; set; }

    public int Status { get; set; }

    /// <summary>The role reviewing the current stage, null once the request is closed.</summary>
    public string CurrentRole { get; set; }

    public string SubmittedById { get; set; }

    public DateTime SubmittedUtc { get; set; }

    public DateTime? DueUtc { get; set; }

    public DateTime? CompletedUtc { get; set; }
}

public sealed class ApprovalIndexProvider : IndexProvider<ApprovalWorkflow>
{
    public ApprovalIndexProvider()
    {
        CollectionName = ApprovalCollections.Approvals;
    }

    public override void Describe(DescribeContext<ApprovalWorkflow> context)
        => context.For<StrataWorkflowIndex>()
            .ExclusiveToDocumentType()
            .SingleRecordPerDocument()
            .Map(w => new StrataWorkflowIndex { WorkflowKey = w.WorkflowId, Name = w.Name, IsActive = w.IsActive });
}

public sealed class ApprovalRequestIndexProvider : IndexProvider<ApprovalRequest>
{
    public ApprovalRequestIndexProvider()
    {
        CollectionName = ApprovalCollections.Approvals;
    }

    public override void Describe(DescribeContext<ApprovalRequest> context)
        => context.For<StrataApprovalRequestIndex>()
            .ExclusiveToDocumentType()
            .SingleRecordPerDocument()
            .Map(r => new StrataApprovalRequestIndex
            {
                RequestKey = r.RequestId,
                DocumentKey = r.DocumentId,
                WorkflowKey = r.WorkflowId,
                Status = (int)r.Status,
                CurrentRole = r.CurrentStage?.RequiredRole,
                SubmittedById = r.SubmittedById,
                SubmittedUtc = r.SubmittedUtc,
                DueUtc = r.CurrentStageDueUtc,
                CompletedUtc = r.CompletedUtc,
            });
}

/// <summary>
/// Creates the approval tables, and a default single-stage workflow reviewed by the Editor role.
/// </summary>
public sealed class ApprovalMigrations : DataMigration
{
    private readonly ISession _session;

    public ApprovalMigrations(ISession session)
    {
        _session = session;
    }

    public async Task<int> CreateAsync()
    {
        await SchemaBuilder.CreateMapIndexTableAsync<StrataWorkflowIndex>(table => table
            .Column<string>(nameof(StrataWorkflowIndex.WorkflowKey), c => c.WithLength(Ids.Length))
            .Column<string>(nameof(StrataWorkflowIndex.Name), c => c.WithLength(100))
            .Column<bool>(nameof(StrataWorkflowIndex.IsActive)),
            collection: ApprovalCollections.Approvals);

        await SchemaBuilder.AlterIndexTableAsync<StrataWorkflowIndex>(table => table
            .CreateIndex("IDX_StrataWorkflowIndex_WorkflowKey", "WorkflowKey"),
            collection: ApprovalCollections.Approvals);

        await SchemaBuilder.CreateMapIndexTableAsync<StrataApprovalRequestIndex>(table => table
            .Column<string>(nameof(StrataApprovalRequestIndex.RequestKey), c => c.WithLength(Ids.Length))
            .Column<string>(nameof(StrataApprovalRequestIndex.DocumentKey), c => c.WithLength(Ids.Length))
            .Column<string>(nameof(StrataApprovalRequestIndex.WorkflowKey), c => c.WithLength(Ids.Length))
            .Column<int>(nameof(StrataApprovalRequestIndex.Status))
            .Column<string>(nameof(StrataApprovalRequestIndex.CurrentRole), c => c.Nullable().WithLength(100))
            .Column<string>(nameof(StrataApprovalRequestIndex.SubmittedById), c => c.WithLength(Ids.Length))
            .Column<DateTime>(nameof(StrataApprovalRequestIndex.SubmittedUtc))
            .Column<DateTime>(nameof(StrataApprovalRequestIndex.DueUtc), c => c.Nullable())
            .Column<DateTime>(nameof(StrataApprovalRequestIndex.CompletedUtc), c => c.Nullable()),
            collection: ApprovalCollections.Approvals);

        await SchemaBuilder.AlterIndexTableAsync<StrataApprovalRequestIndex>(table => table
            .CreateIndex("IDX_StrataApprovalRequestIndex_RequestKey", "RequestKey"),
            collection: ApprovalCollections.Approvals);

        await SchemaBuilder.AlterIndexTableAsync<StrataApprovalRequestIndex>(table => table
            .CreateIndex("IDX_StrataApprovalRequestIndex_Document", "DocumentKey", "Status"),
            collection: ApprovalCollections.Approvals);

        // The inbox: pending requests by reviewing role, the most urgent first.
        await SchemaBuilder.AlterIndexTableAsync<StrataApprovalRequestIndex>(table => table
            .CreateIndex("IDX_StrataApprovalRequestIndex_Inbox", "Status", "CurrentRole", "DueUtc"),
            collection: ApprovalCollections.Approvals);

        if (_session is not null)
        {
            var workflow = ApprovalWorkflow.Create(
                "Standard review",
                "A single review by a records manager.",
                [new ApprovalStage("Records review", "Editor", RequiredApprovals: 1, DueInHours: 72)],
                DateTime.UtcNow).Value;

            await _session.SaveAsync(workflow, collection: ApprovalCollections.Approvals);
        }

        return 1;
    }
}

public sealed class YesSqlApprovalRepository : IApprovalWorkflowRepository, IApprovalRequestRepository
{
    private const int Pending = (int)ApprovalStatus.Pending;

    private readonly ISession _session;

    public YesSqlApprovalRepository(ISession session)
    {
        _session = session;
    }

    Task<ApprovalWorkflow> IApprovalWorkflowRepository.FindAsync(string workflowId)
        => _session.Query<ApprovalWorkflow, StrataWorkflowIndex>(x => x.WorkflowKey == workflowId, collection: ApprovalCollections.Approvals).FirstOrDefaultAsync();

    public async Task<IReadOnlyList<ApprovalWorkflow>> ListAsync(bool activeOnly)
    {
        var query = _session.Query<ApprovalWorkflow, StrataWorkflowIndex>(collection: ApprovalCollections.Approvals);

        if (activeOnly)
        {
            query = query.Where(x => x.IsActive);
        }

        return (await query.OrderBy(x => x.Name).ListAsync()).ToList();
    }

    public async Task SaveAsync(ApprovalWorkflow workflow)
    {
        await _session.SaveAsync(workflow, checkConcurrency: true, collection: ApprovalCollections.Approvals);
    }

    public Task<ApprovalRequest> FindAsync(string requestId)
        => _session.Query<ApprovalRequest, StrataApprovalRequestIndex>(x => x.RequestKey == requestId, collection: ApprovalCollections.Approvals).FirstOrDefaultAsync();

    public Task<ApprovalRequest> FindPendingForDocumentAsync(string documentId)
        => _session.Query<ApprovalRequest, StrataApprovalRequestIndex>(x => x.DocumentKey == documentId && x.Status == Pending, collection: ApprovalCollections.Approvals).FirstOrDefaultAsync();

    public async Task<IReadOnlyList<ApprovalRequest>> ListForDocumentAsync(string documentId)
        => (await _session.Query<ApprovalRequest, StrataApprovalRequestIndex>(x => x.DocumentKey == documentId, collection: ApprovalCollections.Approvals)
            .OrderByDescending(x => x.SubmittedUtc)
            .ListAsync()).ToList();

    public async Task<IReadOnlyList<ApprovalRequest>> ListPendingForRolesAsync(IEnumerable<string> roles)
    {
        var roleNames = roles.ToArray();

        if (roleNames.Length == 0)
        {
            return [];
        }

        return (await _session.Query<ApprovalRequest, StrataApprovalRequestIndex>(
                x => x.Status == Pending && x.CurrentRole.IsIn(roleNames),
                collection: ApprovalCollections.Approvals)
            .OrderBy(x => x.DueUtc)
            .Take(200)
            .ListAsync()).ToList();
    }

    public async Task SaveAsync(ApprovalRequest request)
    {
        await _session.SaveAsync(request, checkConcurrency: true, collection: ApprovalCollections.Approvals);
    }
}
