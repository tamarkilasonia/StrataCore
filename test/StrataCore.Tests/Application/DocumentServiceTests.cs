using StrataCore.Application.Common;
using StrataCore.Application.Documents;
using StrataCore.Domain.Common;
using StrataCore.Domain.Documents;
using StrataCore.Tests.Fakes;

namespace StrataCore.Tests.Application;

public sealed class DocumentServiceTests
{
    private readonly InMemoryDocumentRepository _repository = new();
    private readonly FakeCurrentUser _currentUser = new(TestUsers.Alice());
    private readonly FakeTimeProvider _clock = new();
    private readonly DocumentService _service;

    public DocumentServiceTests()
    {
        _service = new DocumentService(_repository, _currentUser, new FakeUserDirectory(), new FakeUnitOfWork(), _clock);
    }

    private async Task<ManagedDocument> CreateAsync(string title, ConfidentialityLevel level = ConfidentialityLevel.Internal, params string[] tags)
        => (await _service.CreateAsync(new DocumentDetails { Title = title, Confidentiality = level, Tags = tags })).Value;

    [Fact]
    public async Task CreateAsync_Contributor_SavesDraft()
    {
        var document = await CreateAsync("Employee handbook");

        Assert.Equal(1, _repository.Count);
        Assert.Equal(TestUsers.AliceActor.UserId, (await _repository.FindAsync(document.DocumentId))!.OwnerId);
    }

    [Fact]
    public async Task CreateAsync_ReaderWithoutContribute_IsForbidden()
    {
        _currentUser.User = TestUsers.Carol();

        var result = await _service.CreateAsync(new DocumentDetails { Title = "Not allowed" });

        Assert.Equal(DocumentErrors.CreateForbidden, result.FirstError);
        Assert.Equal(0, _repository.Count);
    }

    [Fact]
    public async Task GetAsync_RestrictedDocumentOfSomeoneElse_IsNotFound()
    {
        var document = await CreateAsync("Board minutes", ConfidentialityLevel.Restricted);
        _currentUser.User = TestUsers.Bob();

        var result = await _service.GetAsync(document.DocumentId);

        Assert.Equal(ErrorKind.NotFound, result.FirstError.Kind);
    }

    [Theory]
    [InlineData("")]
    [InlineData("../../etc/passwd")]
    public async Task GetAsync_MalformedId_IsNotFound(string id)
    {
        Assert.Equal(DocumentErrors.NotFound, (await _service.GetAsync(id)).FirstError);
    }

    [Fact]
    public async Task UpdateDetailsAsync_VisibleButNotOwned_IsForbidden()
    {
        var document = await CreateAsync("Travel policy");
        _currentUser.User = TestUsers.Bob();

        var result = await _service.UpdateDetailsAsync(document.DocumentId, new DocumentDetails { Title = "Hijacked" });

        Assert.Equal(DocumentErrors.EditForbidden, result.FirstError);
        Assert.Equal("Travel policy", (await _repository.FindAsync(document.DocumentId))!.Title);
    }

    [Fact]
    public async Task UpdateDetailsAsync_Manager_CanEditAnyDocument()
    {
        var document = await CreateAsync("Travel policy", ConfidentialityLevel.Restricted);
        _currentUser.User = TestUsers.Manager();

        var result = await _service.UpdateDetailsAsync(document.DocumentId, new DocumentDetails { Title = "Travel and expenses policy" });

        Assert.True(result.Succeeded);
        Assert.Equal("Travel and expenses policy", (await _repository.FindAsync(document.DocumentId))!.Title);
    }

    [Fact]
    public async Task ShareAsync_RestrictedDocument_BecomesVisibleToTarget()
    {
        var document = await CreateAsync("Salary review", ConfidentialityLevel.Restricted);

        var shared = await _service.ShareAsync(document.DocumentId, "BOB");
        _currentUser.User = TestUsers.Bob();

        Assert.True(shared.Succeeded);
        Assert.True((await _service.GetAsync(document.DocumentId)).Succeeded);
    }

    [Fact]
    public async Task ShareAsync_UnknownUser_FailsValidation()
    {
        var document = await CreateAsync("Salary review", ConfidentialityLevel.Restricted);

        var result = await _service.ShareAsync(document.DocumentId, "mallory");

        Assert.Equal("Document.ShareUserNotFound", result.FirstError.Code);
    }

    [Fact]
    public async Task UnshareAsync_RemovesAccess()
    {
        var document = await CreateAsync("Salary review", ConfidentialityLevel.Restricted);
        await _service.ShareAsync(document.DocumentId, "bob");

        await _service.UnshareAsync(document.DocumentId, TestUsers.BobActor.UserId);
        _currentUser.User = TestUsers.Bob();

        Assert.True((await _service.GetAsync(document.DocumentId)).Failed);
    }

    [Fact]
    public async Task SearchAsync_FiltersByVisibilityTextTagAndArchive()
    {
        await CreateAsync("Security policy", ConfidentialityLevel.Internal, "security");
        await CreateAsync("Security incident report", ConfidentialityLevel.Restricted, "security");
        var archived = await CreateAsync("Old security policy", ConfidentialityLevel.Public, "security");
        await _service.ArchiveAsync(archived.DocumentId);
        await CreateAsync("Expense guide", ConfidentialityLevel.Public, "finance");

        _currentUser.User = TestUsers.Bob();

        var visible = await _service.SearchAsync(new DocumentSearchCriteria { Text = "SECURITY", Tag = "security" }, new PageRequest());
        var withArchived = await _service.SearchAsync(new DocumentSearchCriteria { Tag = "security", IncludeArchived = true }, new PageRequest());

        Assert.Equal(["Security policy"], visible.Items.Select(d => d.Title));
        Assert.Equal(2, withArchived.TotalCount);
    }

    [Fact]
    public async Task SearchAsync_Paging_ReturnsRequestedPage()
    {
        for (var i = 0; i < 25; i++)
        {
            _clock.Advance(TimeSpan.FromMinutes(1));
            await CreateAsync($"Document {i:00}");
        }

        var page = await _service.SearchAsync(new DocumentSearchCriteria(), new PageRequest(page: 2, size: 10));

        Assert.Equal(25, page.TotalCount);
        Assert.Equal(3, page.PageCount);
        Assert.Equal("Document 14", page.Items[0].Title);
        Assert.True(page.HasNextPage);
    }

    [Fact]
    public async Task ArchiveAsync_RecordsActorAndTime()
    {
        var document = await CreateAsync("Retention schedule");
        _clock.Advance(TimeSpan.FromHours(2));
        _currentUser.User = TestUsers.Manager();

        var archived = (await _service.ArchiveAsync(document.DocumentId)).Value;

        var entry = archived.History[^1];
        Assert.Equal(DocumentActivityKind.Archived, entry.Kind);
        Assert.Equal("manager", entry.UserName);
        Assert.Equal(_clock.GetUtcNow().UtcDateTime, entry.OccurredUtc);
    }

    [Fact]
    public void PageRequest_ClampsBounds()
    {
        var page = new PageRequest(page: -3, size: 10_000);

        Assert.Equal(1, page.Page);
        Assert.Equal(PageRequest.MaxSize, page.Size);
    }
}
