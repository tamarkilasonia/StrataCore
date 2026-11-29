using System.Text;
using StrataCore.Application.Documents;
using StrataCore.Domain.Documents;
using StrataCore.Documents.Services;
using StrataCore.Tests.Fakes;

namespace StrataCore.Tests.Application;

public sealed class DocumentVersioningTests : IDisposable
{
    private static readonly byte[] s_pdf = Encoding.ASCII.GetBytes("%PDF-1.7\nfirst draft");
    private static readonly byte[] s_pdf2 = Encoding.ASCII.GetBytes("%PDF-1.7\nsecond draft");

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"stratacore-files-{Guid.NewGuid():n}");
    private readonly InMemoryDocumentRepository _repository = new();
    private readonly FakeCurrentUser _currentUser = new(TestUsers.Alice());
    private readonly FakeTimeProvider _clock = new();
    private readonly FileSystemDocumentContentStore _store;
    private readonly DocumentService _documents;
    private readonly DocumentVersioningService _versioning;

    public DocumentVersioningTests()
    {
        _store = new FileSystemDocumentContentStore(_folder);
        _documents = new DocumentService(_repository, _currentUser, new FakeUserDirectory(), new FakeUnitOfWork(), _clock);
        _versioning = new DocumentVersioningService(_documents, _store, _currentUser, _clock, new DocumentStorageOptions { MaxFileSizeBytes = 1024 });
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    private async Task<string> NewDocumentAsync()
        => (await _documents.CreateAsync(new DocumentDetails { Title = "Supplier agreement" })).Value.DocumentId;

    private Task<StrataCore.Domain.Common.Result<DocumentVersion>> UploadAsync(string id, byte[] content, string name = "agreement.pdf", bool checkIn = false)
        => _versioning.UploadAsync(id, name, content.Length, new MemoryStream(content), "comment", checkIn);

    [Fact]
    public async Task UploadAsync_ValidPdf_StoresMinorVersionsWithHash()
    {
        var id = await NewDocumentAsync();

        var first = await UploadAsync(id, s_pdf);
        var second = await UploadAsync(id, s_pdf2);

        Assert.Equal("0.1", first.Value.Number.ToString());
        Assert.Equal("0.2", second.Value.Number.ToString());
        Assert.Equal("application/pdf", first.Value.File.ContentType);
        Assert.Equal(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(s_pdf)), first.Value.File.Sha256);

        var (version, stream) = (await _versioning.OpenAsync(id, null, TestContext.Current.CancellationToken)).Value;
        await using (stream)
        {
            using var reader = new MemoryStream();
            await stream.CopyToAsync(reader, TestContext.Current.CancellationToken);
            Assert.Equal(s_pdf2, reader.ToArray());
            Assert.Equal(second.Value.Number, version.Number);
        }
    }

    [Fact]
    public async Task UploadAsync_SameContentTwice_ConflictsAndRemovesStoredCopy()
    {
        var id = await NewDocumentAsync();
        await UploadAsync(id, s_pdf);

        var result = await UploadAsync(id, s_pdf);

        Assert.Equal("Document.UnchangedContent", result.FirstError.Code);
        Assert.Single(Directory.GetFiles(Path.Combine(_folder, id)));
    }

    [Theory]
    [InlineData("malware.exe", "File.TypeNotAllowed")]
    [InlineData("page.html", "File.TypeNotAllowed")]
    [InlineData("fake.png", "File.ContentMismatch")]
    public async Task UploadAsync_RejectedFile_FailsValidation(string name, string code)
    {
        var id = await NewDocumentAsync();

        var result = await UploadAsync(id, s_pdf, name);

        Assert.Equal(code, result.FirstError.Code);
        Assert.False(Directory.Exists(Path.Combine(_folder, id)));
    }

    [Fact]
    public async Task UploadAsync_StreamLargerThanDeclared_IsStoppedAtLimit()
    {
        var id = await NewDocumentAsync();
        var big = s_pdf.Concat(new byte[2048]).ToArray();

        // The client claims a small length, but the stream holds more than the limit.
        var result = await _versioning.UploadAsync(id, "big.pdf", 10, new MemoryStream(big), null, false, TestContext.Current.CancellationToken);

        Assert.Equal("File.TooLarge", result.FirstError.Code);
        Assert.Empty(Directory.GetFiles(Path.Combine(_folder, id)));
    }

    [Fact]
    public async Task CheckOut_BlocksOtherUploaders_UntilCheckIn()
    {
        var id = await NewDocumentAsync();
        await _documents.ShareAsync(id, "bob");
        _currentUser.User = TestUsers.Manager();
        Assert.True((await _versioning.CheckOutAsync(id)).Succeeded);

        _currentUser.User = TestUsers.Alice();
        var blocked = await UploadAsync(id, s_pdf);

        _currentUser.User = TestUsers.Manager();
        var checkedIn = await UploadAsync(id, s_pdf, checkIn: true);
        _currentUser.User = TestUsers.Alice();
        var afterCheckIn = await UploadAsync(id, s_pdf2);

        Assert.Equal("Document.CheckedOut", blocked.FirstError.Code);
        Assert.True(checkedIn.Succeeded);
        Assert.True(afterCheckIn.Succeeded);
    }

    [Fact]
    public async Task CheckOut_Expires()
    {
        var id = await NewDocumentAsync();
        _currentUser.User = TestUsers.Manager();
        await _versioning.CheckOutAsync(id);

        _clock.Advance(TimeSpan.FromHours(9));
        _currentUser.User = TestUsers.Alice();

        Assert.True((await UploadAsync(id, s_pdf)).Succeeded);
    }

    [Fact]
    public async Task ReleaseCheckOut_OtherUsersLock_ForbiddenUnlessManager()
    {
        var id = await NewDocumentAsync();
        await _versioning.CheckOutAsync(id);
        await _documents.ShareAsync(id, "bob");

        _currentUser.User = TestUsers.Bob();
        var bob = await _versioning.ReleaseCheckOutAsync(id);
        _currentUser.User = TestUsers.Manager();
        var manager = await _versioning.ReleaseCheckOutAsync(id);

        Assert.Equal(StrataCore.Domain.Common.ErrorKind.Forbidden, bob.FirstError.Kind);
        Assert.True(manager.Succeeded);
    }

    [Fact]
    public async Task RestoreAsync_OldVersion_AddsNewVersionWithSameContent()
    {
        var id = await NewDocumentAsync();
        var first = (await UploadAsync(id, s_pdf)).Value;
        await UploadAsync(id, s_pdf2);

        var restored = await _versioning.RestoreAsync(id, first.Number);

        Assert.Equal("0.3", restored.Value.Number.ToString());
        Assert.Equal(first.File.Sha256, restored.Value.File.Sha256);
        Assert.Equal(DocumentActivityKind.VersionRestored, (await _repository.FindAsync(id))!.History[^1].Kind);
    }

    [Fact]
    public async Task OpenAsync_InvisibleDocument_IsNotFound()
    {
        var id = (await _documents.CreateAsync(new DocumentDetails { Title = "Board pack", Confidentiality = ConfidentialityLevel.Restricted })).Value.DocumentId;
        await UploadAsync(id, s_pdf);

        _currentUser.User = TestUsers.Bob();

        Assert.Equal(StrataCore.Domain.Common.ErrorKind.NotFound, (await _versioning.OpenAsync(id, null, TestContext.Current.CancellationToken)).FirstError.Kind);
    }

    [Theory]
    [InlineData("../../etc/passwd.txt", "passwd.txt")]
    [InlineData("C:\\temp\\report.pdf", "report.pdf")]
    [InlineData("bad<name>?.pdf", "bad_name__.pdf")]
    public void SanitizeFileName_RemovesFoldersAndReservedCharacters(string input, string expected)
    {
        Assert.Equal(expected, FileUploadPolicy.SanitizeFileName(input));
    }

    [Theory]
    [InlineData("1.0", true)]
    [InlineData("0.12", true)]
    [InlineData("0.0", false)]
    [InlineData("1", false)]
    [InlineData("-1.2", false)]
    public void VersionNumber_TryParse(string value, bool valid)
    {
        Assert.Equal(valid, VersionNumber.TryParse(value, out _));
    }

    [Fact]
    public async Task FileStore_RejectsTraversalKeys()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => _store.OpenReadAsync("../../secret", TestContext.Current.CancellationToken));
    }
}
