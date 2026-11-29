using StrataCore.Approvals.Services;
using StrataCore.Domain.Approvals;
using StrataCore.Domain.Common;
using StrataCore.Tests.Fakes;

namespace StrataCore.Tests.Integration;

public sealed class YesSqlApprovalRepositoryTests : IAsyncLifetime
{
    private static readonly DateTime s_now = new(2026, 8, 1, 9, 0, 0, DateTimeKind.Utc);

    private TestDatabase _database = null!;

    public async ValueTask InitializeAsync()
    {
        _database = await TestDatabase.CreateAsync(
            [ApprovalCollections.Approvals],
            [new ApprovalIndexProvider(), new ApprovalRequestIndexProvider()],
            [builder => new ApprovalMigrations(null!) { SchemaBuilder = builder }.CreateAsync()]);
    }

    public async ValueTask DisposeAsync() => await _database.DisposeAsync();

    private YesSqlApprovalRepository NewRepository() => new(_database.CreateSession());

    private async Task SaveAsync(Func<YesSqlApprovalRepository, Task> save)
    {
        var session = _database.CreateSession();
        await save(new YesSqlApprovalRepository(session));
        await new StrataCore.Documents.Services.YesSqlUnitOfWork(session).CommitAsync();
    }

    private static ApprovalRequest Request(ApprovalWorkflow workflow, int dueOffsetHours)
        => ApprovalRequest.Start(workflow, Ids.New(), "Document", TestUsers.AliceActor, s_now.AddHours(dueOffsetHours));

    [Fact]
    public async Task ListPendingForRolesAsync_FiltersByCurrentRoleAndStatus_OrderedByDueDate()
    {
        var legal = ApprovalWorkflow.Create("Legal review", null, [new ApprovalStage("Legal", "Legal", 1, 24)], s_now).Value;
        var board = ApprovalWorkflow.Create("Board review", null, [new ApprovalStage("Board", "Board", 1, 24)], s_now).Value;
        await SaveAsync(r => r.SaveAsync(legal));
        await SaveAsync(r => r.SaveAsync(board));

        var later = Request(legal, 5);
        var sooner = Request(legal, 1);
        var boardRequest = Request(board, 0);
        var approved = Request(legal, 0);
        approved.Decide(TestUsers.BobActor, new HashSet<string> { "Legal" }, true, null, s_now);

        foreach (var request in new[] { later, sooner, boardRequest, approved })
        {
            await SaveAsync(r => r.SaveAsync(request));
        }

        var inbox = await NewRepository().ListPendingForRolesAsync(["Legal", "Marketing"]);
        var workflows = await NewRepository().ListAsync(activeOnly: true);

        Assert.Equal([sooner.RequestId, later.RequestId], inbox.Select(r => r.RequestId));
        Assert.Equal(["Board review", "Legal review"], workflows.Select(w => w.Name));
        Assert.Equal(ApprovalStatus.Approved, (await NewRepository().FindAsync(approved.RequestId))!.Status);
        Assert.Null(await NewRepository().FindPendingForDocumentAsync(approved.DocumentId));
    }
}
