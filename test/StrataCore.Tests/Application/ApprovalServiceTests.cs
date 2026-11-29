using StrataCore.Application.Approvals;
using StrataCore.Application.Common;
using StrataCore.Application.Documents;
using StrataCore.Domain.Approvals;
using StrataCore.Domain.Common;
using StrataCore.Domain.Documents;
using StrataCore.Tests.Fakes;

namespace StrataCore.Tests.Application;

public sealed class ApprovalServiceTests
{
    private static readonly ApprovalStage[] s_twoStages =
    [
        new("Legal review", "Legal", RequiredApprovals: 1, DueInHours: 24),
        new("Board sign-off", "Board", RequiredApprovals: 2, DueInHours: 48),
    ];

    private readonly InMemoryDocumentRepository _documents = new();
    private readonly InMemoryApprovalRepository _approvals = new();
    private readonly FakeCurrentUser _currentUser = new(TestUsers.Alice());
    private readonly FakeTimeProvider _clock = new();
    private readonly DocumentService _documentService;
    private readonly ApprovalService _service;

    public ApprovalServiceTests()
    {
        _documentService = new DocumentService(_documents, _currentUser, new FakeUserDirectory(), new FakeUnitOfWork(), _clock);
        _service = new ApprovalService(_approvals, _approvals, _documents, _currentUser, new FakeUnitOfWork(), _clock);
    }

    private static UserContext Reviewer(Actor actor, params string[] roles)
        => new(actor, isAuthenticated: true, roles, [Capability.AccessWorkspace]);

    private static UserContext WorkflowAdmin()
        => new(TestUsers.ManagerActor, isAuthenticated: true, ["Administrator"], [Capability.AccessWorkspace, Capability.ManageApprovalWorkflows, Capability.ManageAllDocuments]);

    private async Task<string> WorkflowAsync(params ApprovalStage[] stages)
    {
        var previous = _currentUser.User;
        _currentUser.User = WorkflowAdmin();
        var workflow = await _service.CreateWorkflowAsync("Contract approval", null, stages.Length > 0 ? stages : s_twoStages);
        _currentUser.User = previous;

        return workflow.Value.WorkflowId;
    }

    /// <summary>Creates a document owned by Alice with one file.</summary>
    private async Task<string> DocumentWithFileAsync(ConfidentialityLevel level = ConfidentialityLevel.Internal)
    {
        _currentUser.User = TestUsers.Alice();
        var document = (await _documentService.CreateAsync(new DocumentDetails { Title = "Master services agreement", Confidentiality = level })).Value;
        document.AddVersion(new StoredFile("msa.pdf", "application/pdf", 10, "hash1", $"{document.DocumentId}/{Ids.New()}"), null, TestUsers.AliceActor, DateTime.UtcNow);
        await _documents.SaveAsync(document);

        return document.DocumentId;
    }

    private async Task<string> SubmitAsync(string documentId, string workflowId)
    {
        _currentUser.User = TestUsers.Alice();

        return (await _service.SubmitAsync(documentId, workflowId)).Value.RequestId;
    }

    private async Task<Result<ApprovalOutcome>> DecideAsAsync(UserContext user, string requestId, bool approve, string? comment = null)
    {
        _currentUser.User = user;

        return await _service.DecideAsync(requestId, approve, comment);
    }

    [Fact]
    public async Task FullApproval_TwoStages_PublishesMajorVersion()
    {
        var requestId = await SubmitAsync(await DocumentWithFileAsync(), await WorkflowAsync());
        var lawyer = Reviewer(TestUsers.BobActor, "Legal");
        var director1 = Reviewer(TestUsers.CarolActor, "Board");
        var director2 = Reviewer(TestUsers.ManagerActor, "Board");

        Assert.Equal(ApprovalOutcome.StageCompleted, (await DecideAsAsync(lawyer, requestId, true)).Value);
        Assert.Equal(ApprovalOutcome.Recorded, (await DecideAsAsync(director1, requestId, true)).Value);
        Assert.Equal(ApprovalOutcome.Approved, (await DecideAsAsync(director2, requestId, true, "Signed")).Value);

        var request = (await _approvals.FindAsync(requestId))!;
        var document = (await _documents.FindAsync(request.DocumentId))!;
        Assert.Equal(ApprovalStatus.Approved, request.Status);
        Assert.Equal(DocumentStatus.Approved, document.Status);
        Assert.Equal("1.0", document.PublishedVersion!.Number.ToString());
        Assert.Equal(document.Versions[0].File.Sha256, document.PublishedVersion.File.Sha256);
    }

    [Fact]
    public async Task Submit_FreezesDocument_AndRejectsSecondSubmission()
    {
        var documentId = await DocumentWithFileAsync();
        var workflowId = await WorkflowAsync();
        await SubmitAsync(documentId, workflowId);

        var edit = await _documentService.UpdateDetailsAsync(documentId, new DocumentDetails { Title = "Changed in review" });
        var second = await _service.SubmitAsync(documentId, workflowId);

        Assert.Equal(DocumentErrors.InReview, edit.FirstError);
        Assert.Equal("Approval.AlreadyPending", second.FirstError.Code);
    }

    [Fact]
    public async Task Submit_WithoutFile_Conflicts()
    {
        var document = (await _documentService.CreateAsync(new DocumentDetails { Title = "Empty document" })).Value;

        var result = await _service.SubmitAsync(document.DocumentId, await WorkflowAsync());

        Assert.Equal("Document.NoFile", result.FirstError.Code);
    }

    [Fact]
    public async Task Decide_Submitter_CannotApproveOwnDocument()
    {
        var requestId = await SubmitAsync(await DocumentWithFileAsync(), await WorkflowAsync());

        var result = await DecideAsAsync(Reviewer(TestUsers.AliceActor, "Legal", "Author"), requestId, true);

        Assert.Equal("Approval.OwnSubmission", result.FirstError.Code);
    }

    [Fact]
    public async Task Decide_WrongRole_IsForbidden_AndSameReviewerDecidesOnce()
    {
        var requestId = await SubmitAsync(await DocumentWithFileAsync(), await WorkflowAsync(new ApprovalStage("Board", "Board", 2, 24)));

        var wrongRole = await DecideAsAsync(Reviewer(TestUsers.BobActor, "Legal"), requestId, true);
        var first = await DecideAsAsync(Reviewer(TestUsers.CarolActor, "Board"), requestId, true);
        var twice = await DecideAsAsync(Reviewer(TestUsers.CarolActor, "Board"), requestId, true);

        Assert.Equal("Approval.RoleRequired", wrongRole.FirstError.Code);
        Assert.Equal(ApprovalOutcome.Recorded, first.Value);
        Assert.Equal("Approval.AlreadyDecided", twice.FirstError.Code);
    }

    [Fact]
    public async Task Reject_RequiresReason_AndRejectsDocument()
    {
        var requestId = await SubmitAsync(await DocumentWithFileAsync(), await WorkflowAsync());
        var lawyer = Reviewer(TestUsers.BobActor, "Legal");

        var withoutReason = await DecideAsAsync(lawyer, requestId, false, "  ");
        var rejected = await DecideAsAsync(lawyer, requestId, false, "Liability clause missing");

        var request = (await _approvals.FindAsync(requestId))!;
        var document = (await _documents.FindAsync(request.DocumentId))!;
        Assert.Equal("Approval.ReasonRequired", withoutReason.FirstError.Code);
        Assert.Equal(ApprovalOutcome.Rejected, rejected.Value);
        Assert.Equal(DocumentStatus.Rejected, document.Status);
        Assert.Equal("Liability clause missing", document.History[^1].Details);
    }

    [Fact]
    public async Task Inbox_ShowsOnlyRequestsTheUserCanDecide_MostUrgentFirst()
    {
        var urgentWorkflow = await WorkflowAsync(new ApprovalStage("Quick legal", "Legal", 1, 2));
        var slowWorkflow = await WorkflowAsync(new ApprovalStage("Slow legal", "Legal", 1, 72));
        var slow = await SubmitAsync(await DocumentWithFileAsync(), slowWorkflow);
        var urgent = await SubmitAsync(await DocumentWithFileAsync(), urgentWorkflow);

        _currentUser.User = Reviewer(TestUsers.BobActor, "Legal");
        var bobInbox = await _service.InboxAsync();
        _currentUser.User = Reviewer(TestUsers.AliceActor, "Legal");
        var submitterInbox = await _service.InboxAsync();

        Assert.Equal([urgent, slow], bobInbox.Select(r => r.RequestId));
        Assert.Empty(submitterInbox);
    }

    [Fact]
    public async Task Reviewer_SeesRestrictedDocumentThroughRequest_ButOthersDoNot()
    {
        var requestId = await SubmitAsync(await DocumentWithFileAsync(ConfidentialityLevel.Restricted), await WorkflowAsync());

        _currentUser.User = Reviewer(TestUsers.BobActor, "Legal");
        var reviewer = await _service.GetAsync(requestId);
        _currentUser.User = Reviewer(TestUsers.CarolActor, "Marketing");
        var outsider = await _service.GetAsync(requestId);

        Assert.True(reviewer.Succeeded);
        Assert.Equal(ApprovalService.RequestNotFound, outsider.FirstError);
    }

    [Fact]
    public async Task Cancel_BySubmitter_ReturnsDocumentToDraft()
    {
        var documentId = await DocumentWithFileAsync();
        var requestId = await SubmitAsync(documentId, await WorkflowAsync());

        var result = await _service.CancelAsync(requestId);

        Assert.True(result.Succeeded);
        Assert.Equal(DocumentStatus.Draft, (await _documents.FindAsync(documentId))!.Status);
        Assert.Equal(ApprovalStatus.Cancelled, (await _approvals.FindAsync(requestId))!.Status);
    }

    [Fact]
    public async Task Overdue_IsComputedFromStageDueTime()
    {
        var requestId = await SubmitAsync(await DocumentWithFileAsync(), await WorkflowAsync());
        var request = (await _approvals.FindAsync(requestId))!;

        Assert.False(request.IsOverdue(_clock.GetUtcNow().UtcDateTime.AddHours(23)));
        Assert.True(request.IsOverdue(_clock.GetUtcNow().UtcDateTime.AddHours(25)));
    }

    [Fact]
    public async Task CreateWorkflow_Validation_ReportsStageErrors()
    {
        _currentUser.User = WorkflowAdmin();

        var result = await _service.CreateWorkflowAsync("Ba", null, [new ApprovalStage("A", "", 0, 0), new ApprovalStage("A", "Legal", 1, 1)]);

        Assert.Equal(
            ["Workflow.NameLength", "Workflow.StageNameLength", "Workflow.StageRoleRequired", "Workflow.StageApprovals", "Workflow.StageDue", "Workflow.StageNameLength"],
            result.Errors.Select(e => e.Code));
    }

    [Fact]
    public async Task CreateWorkflow_WithoutCapability_IsForbidden()
    {
        Assert.Equal(ApprovalService.ManageForbidden, (await _service.CreateWorkflowAsync("Contract approval", null, s_twoStages)).FirstError);
    }
}
