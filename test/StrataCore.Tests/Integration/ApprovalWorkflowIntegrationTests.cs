using StrataCore.Application.Approvals;
using StrataCore.Application.Common;
using StrataCore.Application.Documents;
using StrataCore.Approvals.Services;
using StrataCore.Documents;
using StrataCore.Documents.Indexes;
using StrataCore.Documents.Migrations;
using StrataCore.Documents.Services;
using StrataCore.Domain.Approvals;
using StrataCore.Domain.Common;
using StrataCore.Domain.Documents;
using StrataCore.Tests.Fakes;

namespace StrataCore.Tests.Integration;

/// <summary>
/// Runs the approval use cases on the real database, one session per request, as the host does.
/// </summary>
public sealed class ApprovalWorkflowIntegrationTests : IAsyncLifetime
{
    private readonly FakeCurrentUser _currentUser = new(TestUsers.Alice());
    private TestDatabase _database = null!;

    public async ValueTask InitializeAsync()
    {
        _database = await TestDatabase.CreateAsync(
            [StrataCollections.Documents, ApprovalCollections.Approvals],
            [new StrataDocumentIndexProvider(), new ApprovalIndexProvider(), new ApprovalRequestIndexProvider()],
            [
                TestDatabase.Migration<DocumentMigrations>(m => m.CreateAsync()),
                builder => new ApprovalMigrations(null!) { SchemaBuilder = builder }.CreateAsync(),
            ]);
    }

    public async ValueTask DisposeAsync() => await _database.DisposeAsync();

    /// <summary>Returns the services of a new request.</summary>
    private (DocumentService Documents, ApprovalService Approvals) NewRequest()
    {
        var session = _database.CreateSession();
        var unitOfWork = new YesSqlUnitOfWork(session);
        var documents = new YesSqlDocumentRepository(session);
        var approvals = new YesSqlApprovalRepository(session);

        return (
            new DocumentService(documents, _currentUser, new FakeUserDirectory(), unitOfWork, TimeProvider.System),
            new ApprovalService(approvals, approvals, documents, _currentUser, unitOfWork, TimeProvider.System));
    }

    /// <summary>
    /// A regression test: when each repository committed on its own, saving the request then the document
    /// inserted the document a second time.
    /// </summary>
    [Fact]
    public async Task SubmitThenApprove_ChangesBothAggregates_WithoutDuplicates()
    {
        _currentUser.User = new UserContext(TestUsers.ManagerActor, true, ["Administrator"], [Capability.ManageApprovalWorkflows]);
        var workflow = (await NewRequest().Approvals.CreateWorkflowAsync("Review", null, [new ApprovalStage("Legal", "Legal", 1, 24)])).Value;

        _currentUser.User = TestUsers.Alice();
        var document = (await NewRequest().Documents.CreateAsync(new DocumentDetails { Title = "Supplier code of conduct" })).Value;
        await NewRequest().Documents.EditAsync(document.DocumentId, (d, u) =>
            d.AddVersion(new StoredFile("code.pdf", "application/pdf", 1, "hash", $"{d.DocumentId}/{Ids.New()}"), null, u.Actor, DateTime.UtcNow));

        var request = (await NewRequest().Approvals.SubmitAsync(document.DocumentId, workflow.WorkflowId)).Value;

        _currentUser.User = new UserContext(TestUsers.BobActor, true, ["Legal"], [Capability.AccessWorkspace]);
        var outcome = await NewRequest().Approvals.DecideAsync(request.RequestId, true, null);

        _currentUser.User = TestUsers.Manager();
        var all = await NewRequest().Documents.SearchAsync(new DocumentSearchCriteria { IncludeArchived = true }, new PageRequest());

        Assert.Equal(ApprovalOutcome.Approved, outcome.Value);
        var stored = Assert.Single(all.Items);
        Assert.Equal(DocumentStatus.Approved, stored.Status);
        Assert.Equal("1.0", stored.PublishedVersion!.Number.ToString());
    }
}
