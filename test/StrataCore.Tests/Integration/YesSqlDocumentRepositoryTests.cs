using StrataCore.Application.Common;
using StrataCore.Application.Documents;
using StrataCore.Documents;
using StrataCore.Documents.Indexes;
using StrataCore.Documents.Migrations;
using StrataCore.Documents.Services;
using StrataCore.Domain.Common;
using StrataCore.Domain.Documents;
using StrataCore.Tests.Fakes;

namespace StrataCore.Tests.Integration;

public sealed class YesSqlDocumentRepositoryTests : IAsyncLifetime
{
    private static readonly DateTime s_now = new(2026, 6, 1, 9, 0, 0, DateTimeKind.Utc);
    private static readonly string s_finance = Ids.New();
    private static readonly string s_legal = Ids.New();

    private TestDatabase _database = null!;

    public async ValueTask InitializeAsync()
    {
        _database = await TestDatabase.CreateAsync(
            [StrataCollections.Documents],
            [new StrataDocumentIndexProvider()],
            [TestDatabase.Migration<DocumentMigrations>(m => m.CreateAsync())]);
    }

    public async ValueTask DisposeAsync() => await _database.DisposeAsync();

    private YesSqlDocumentRepository NewRepository() => new(_database.CreateSession());

    /// <summary>Saves a document in its own unit of work.</summary>
    private async Task SaveAsync(ManagedDocument document)
    {
        var session = _database.CreateSession();
        await new YesSqlDocumentRepository(session).SaveAsync(document);
        await new YesSqlUnitOfWork(session).CommitAsync();
    }

    private static ManagedDocument NewDocument(
        string title,
        ConfidentialityLevel level = ConfidentialityLevel.Internal,
        string? department = null,
        Actor? owner = null,
        Actor? sharedWith = null,
        int minutes = 0,
        params string[] tags)
    {
        var document = ManagedDocument.Create(
            new DocumentDetails { Title = title, Confidentiality = level, DepartmentId = department, Tags = tags },
            owner ?? TestUsers.AliceActor,
            s_now.AddMinutes(minutes)).Value;

        if (sharedWith is not null)
        {
            document.ShareWith(sharedWith, TestUsers.AliceActor, s_now.AddMinutes(minutes));
        }

        return document;
    }

    private async Task SaveAllAsync(params ManagedDocument[] documents)
    {
        foreach (var document in documents)
        {
            await SaveAsync(document);
        }
    }

    [Fact]
    public async Task SaveAsync_ThenFindAsync_RoundTripsAggregate()
    {
        var document = NewDocument("Data retention policy", tags: ["retention", "gdpr"]);
        document.ShareWith(TestUsers.BobActor, TestUsers.AliceActor, s_now);

        await SaveAsync(document);
        var loaded = await NewRepository().FindAsync(document.DocumentId);

        Assert.NotNull(loaded);
        Assert.Equal(document.Title, loaded.Title);
        Assert.Equal(["gdpr", "retention"], loaded.Tags);
        Assert.Equal([TestUsers.BobActor.UserId], loaded.SharedWithUserIds);
        Assert.Equal(document.History.Count, loaded.History.Count);
    }

    [Fact]
    public async Task FindAsync_Unknown_ReturnsNull()
    {
        Assert.Null(await NewRepository().FindAsync(Ids.New()));
    }

    [Fact]
    public async Task SaveAsync_ConcurrentChange_ThrowsConflict()
    {
        var document = NewDocument("Procurement guide");
        await SaveAsync(document);

        var firstSession = _database.CreateSession();
        var secondSession = _database.CreateSession();
        var copy1 = (await new YesSqlDocumentRepository(firstSession).FindAsync(document.DocumentId))!;
        var copy2 = (await new YesSqlDocumentRepository(secondSession).FindAsync(document.DocumentId))!;

        copy1.UpdateDetails(new DocumentDetails { Title = "Procurement guide v2" }, TestUsers.AliceActor, s_now);
        await new YesSqlDocumentRepository(firstSession).SaveAsync(copy1);
        await new YesSqlUnitOfWork(firstSession).CommitAsync();

        copy2.UpdateDetails(new DocumentDetails { Title = "Procurement guide v3" }, TestUsers.AliceActor, s_now);
        await new YesSqlDocumentRepository(secondSession).SaveAsync(copy2);

        await Assert.ThrowsAsync<ConcurrencyConflictException>(() => new YesSqlUnitOfWork(secondSession).CommitAsync());
    }

    [Fact]
    public async Task SearchAsync_TextTagStatusAndSort_FilterInDatabase()
    {
        var policy = NewDocument("Security Policy", minutes: 1, tags: ["security"]);
        var report = NewDocument("Security incident report", minutes: 2, tags: ["security", "incident"]);
        var guide = NewDocument("Expense guide", minutes: 3, tags: ["finance"]);
        var archived = NewDocument("Old security policy", minutes: 4, tags: ["security"]);
        archived.Archive(TestUsers.AliceActor, s_now.AddMinutes(5));
        await SaveAllAsync(policy, report, guide, archived);

        var repository = NewRepository();
        var everything = DocumentVisibility.Everything;

        var bySecurityTag = await repository.SearchAsync(new DocumentSearchCriteria { Tag = "SECURITY" }, everything, new PageRequest());
        var byText = await repository.SearchAsync(new DocumentSearchCriteria { Text = "security", Sort = DocumentSort.Title }, everything, new PageRequest());
        var archivedOnly = await repository.SearchAsync(new DocumentSearchCriteria { Status = DocumentStatus.Archived }, everything, new PageRequest());

        Assert.Equal(["Security incident report", "Security Policy"], bySecurityTag.Items.Select(d => d.Title));
        Assert.Equal(["Security incident report", "Security Policy"], byText.Items.Select(d => d.Title));
        Assert.Equal([archived.DocumentId], archivedOnly.Items.Select(d => d.DocumentId));
    }

    [Fact]
    public async Task SearchAsync_Paging_CountsAllAndReturnsPage()
    {
        await SaveAllAsync(Enumerable.Range(0, 12).Select(i => NewDocument($"Document {i:00}", minutes: i)).ToArray());

        var page = await NewRepository().SearchAsync(new DocumentSearchCriteria(), DocumentVisibility.Everything, new PageRequest(page: 2, size: 5));

        Assert.Equal(12, page.TotalCount);
        Assert.Equal(["Document 06", "Document 05", "Document 04", "Document 03", "Document 02"], page.Items.Select(d => d.Title));
    }

    /// <summary>
    /// The visibility filter runs in SQL: it must return exactly the documents the access policy allows.
    /// </summary>
    [Fact]
    public async Task SearchAsync_VisibilityFilter_MatchesAccessPolicyForEveryUser()
    {
        var documents = new List<ManagedDocument>();
        var minutes = 0;

        foreach (var level in Enum.GetValues<ConfidentialityLevel>())
        {
            foreach (var department in new[] { null, s_finance, s_legal })
            {
                documents.Add(NewDocument($"{level} {department ?? "none"} alice", level, department, minutes: minutes++));
                documents.Add(NewDocument($"{level} {department ?? "none"} shared", level, department, sharedWith: TestUsers.BobActor, minutes: minutes++));
                documents.Add(NewDocument($"{level} {department ?? "none"} carol", level, department, owner: TestUsers.CarolActor, minutes: minutes++));
            }
        }

        await SaveAllAsync([.. documents]);

        var users = new[]
        {
            TestUsers.Alice(), TestUsers.Bob(), TestUsers.Bob(s_finance), TestUsers.Carol(s_legal, s_finance),
            TestUsers.Manager(), UserContext.Anonymous,
            new UserContext(TestUsers.BobActor, isAuthenticated: true),
        };

        foreach (var user in users)
        {
            var expected = documents
                .Where(d => DocumentAccessPolicy.CanView(d, user))
                .Select(d => d.DocumentId)
                .Order()
                .ToList();

            var actual = (await NewRepository().SearchAsync(
                new DocumentSearchCriteria(), DocumentAccessPolicy.VisibilityFor(user), new PageRequest(1, PageRequest.MaxSize)))
                .Items.Select(d => d.DocumentId).Order().ToList();

            Assert.True(expected.SequenceEqual(actual), $"The visible documents of {user.Actor.UserName} differ: expected {expected.Count}, got {actual.Count}.");
        }
    }
}
