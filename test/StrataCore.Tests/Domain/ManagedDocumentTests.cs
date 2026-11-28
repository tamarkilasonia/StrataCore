using System.Text.Json;
using StrataCore.Domain.Common;
using StrataCore.Domain.Documents;
using StrataCore.Tests.Fakes;

namespace StrataCore.Tests.Domain;

public sealed class ManagedDocumentTests
{
    private static readonly DateTime s_now = new(2026, 6, 1, 9, 0, 0, DateTimeKind.Utc);

    private static DocumentDetails ValidDetails => new()
    {
        Title = "  Information   Security Policy ",
        Description = "How we protect data.",
        Category = "Policy",
        Confidentiality = ConfidentialityLevel.Internal,
        Tags = ["Security", "ISO 27001", "security"],
    };

    private static ManagedDocument NewDocument() => ManagedDocument.Create(ValidDetails, TestUsers.AliceActor, s_now).Value;

    [Fact]
    public void Create_ValidDetails_CreatesNormalizedDraft()
    {
        var result = ManagedDocument.Create(ValidDetails, TestUsers.AliceActor, s_now);

        Assert.True(result.Succeeded);
        var document = result.Value;
        Assert.True(Ids.IsValid(document.DocumentId));
        Assert.Equal("Information Security Policy", document.Title);
        Assert.Equal(DocumentStatus.Draft, document.Status);
        Assert.Equal(TestUsers.AliceActor.UserId, document.OwnerId);
        Assert.Equal(["iso-27001", "security"], document.Tags);
        Assert.Equal(DocumentActivityKind.Created, Assert.Single(document.History).Kind);
        Assert.Equal(s_now, document.ModifiedUtc);
    }

    [Fact]
    public void Create_InvalidDetails_ReportsEveryError()
    {
        var result = ManagedDocument.Create(
            new DocumentDetails { Title = "ab", Tags = ["bad/tag"], Confidentiality = (ConfidentialityLevel)42, DepartmentId = "nope" },
            TestUsers.AliceActor,
            s_now);

        Assert.True(result.Failed);
        Assert.Equal(
            ["Document.TitleLength", "Document.TagInvalid", "Document.ConfidentialityInvalid", "Document.DepartmentInvalid"],
            result.Errors.Select(e => e.Code));
    }

    [Fact]
    public void Create_TooManyTags_Fails()
    {
        var tags = Enumerable.Range(0, DocumentTags.MaxTags + 1).Select(i => $"tag{i}").ToList();

        var result = ManagedDocument.Create(ValidDetails with { Tags = tags }, TestUsers.AliceActor, s_now);

        Assert.Equal("Document.TooManyTags", result.FirstError.Code);
    }

    [Fact]
    public void UpdateDetails_Archived_FailsAndKeepsDetails()
    {
        var document = NewDocument();
        document.Archive(TestUsers.AliceActor, s_now);

        var result = document.UpdateDetails(ValidDetails with { Title = "Changed" }, TestUsers.AliceActor, s_now);

        Assert.Equal(DocumentErrors.Archived, result.FirstError);
        Assert.Equal("Information Security Policy", document.Title);
    }

    [Fact]
    public void UpdateDetails_InvalidTitle_KeepsPreviousDetails()
    {
        var document = NewDocument();

        var result = document.UpdateDetails(ValidDetails with { Title = "", Category = "Other" }, TestUsers.AliceActor, s_now);

        Assert.True(result.Failed);
        Assert.Equal("Policy", document.Category);
    }

    [Fact]
    public void ShareWith_Twice_Conflicts()
    {
        var document = NewDocument();

        Assert.True(document.ShareWith(TestUsers.BobActor, TestUsers.AliceActor, s_now).Succeeded);
        var second = document.ShareWith(TestUsers.BobActor, TestUsers.AliceActor, s_now);

        Assert.Equal("Document.AlreadyShared", second.FirstError.Code);
        Assert.Equal([TestUsers.BobActor.UserId], document.SharedWithUserIds);
    }

    [Fact]
    public void ShareWith_Owner_Fails()
    {
        var result = NewDocument().ShareWith(TestUsers.AliceActor, TestUsers.AliceActor, s_now);

        Assert.Equal("Document.ShareWithOwner", result.FirstError.Code);
    }

    [Fact]
    public void Unshare_NotShared_ReturnsNotFound()
    {
        var result = NewDocument().Unshare(TestUsers.BobActor, TestUsers.AliceActor, s_now);

        Assert.Equal(ErrorKind.NotFound, result.FirstError.Kind);
    }

    [Fact]
    public void ArchiveThenUnarchive_ReturnsToDraft()
    {
        var document = NewDocument();

        Assert.True(document.Archive(TestUsers.AliceActor, s_now).Succeeded);
        Assert.True(document.IsArchived);
        Assert.True(document.Unarchive(TestUsers.AliceActor, s_now).Succeeded);

        Assert.Equal(DocumentStatus.Draft, document.Status);
        Assert.Equal(
            [DocumentActivityKind.Created, DocumentActivityKind.Archived, DocumentActivityKind.Unarchived],
            document.History.Select(h => h.Kind));
    }

    [Fact]
    public void Unarchive_NotArchived_Conflicts()
    {
        Assert.Equal("Document.NotArchived", NewDocument().Unarchive(TestUsers.AliceActor, s_now).FirstError.Code);
    }

    [Fact]
    public void History_IsCapped()
    {
        var document = NewDocument();

        for (var i = 0; i < ManagedDocument.MaxHistoryEntries + 10; i++)
        {
            document.UpdateDetails(ValidDetails, TestUsers.AliceActor, s_now.AddMinutes(i));
        }

        Assert.Equal(ManagedDocument.MaxHistoryEntries, document.History.Count);
        Assert.Equal(DocumentActivityKind.DetailsUpdated, document.History[0].Kind);
    }

    [Fact]
    public void Serialization_RoundTrip_KeepsState()
    {
        var document = NewDocument();
        document.ShareWith(TestUsers.BobActor, TestUsers.AliceActor, s_now);

        var copy = JsonSerializer.Deserialize<ManagedDocument>(JsonSerializer.Serialize(document))!;

        Assert.Equal(document.DocumentId, copy.DocumentId);
        Assert.Equal(document.Title, copy.Title);
        Assert.Equal(document.Tags, copy.Tags);
        Assert.Equal(document.SharedWithUserIds, copy.SharedWithUserIds);
        Assert.Equal(document.History, copy.History);
        Assert.Equal(document.Confidentiality, copy.Confidentiality);
    }

    [Theory]
    [InlineData(DocumentStatus.Draft, DocumentStatus.InReview, true)]
    [InlineData(DocumentStatus.Draft, DocumentStatus.Approved, false)]
    [InlineData(DocumentStatus.InReview, DocumentStatus.Archived, false)]
    [InlineData(DocumentStatus.InReview, DocumentStatus.Approved, true)]
    [InlineData(DocumentStatus.Archived, DocumentStatus.InReview, false)]
    [InlineData(DocumentStatus.Rejected, DocumentStatus.InReview, true)]
    public void Lifecycle_Transitions_FollowStateMachine(DocumentStatus from, DocumentStatus to, bool allowed)
    {
        Assert.Equal(allowed, DocumentLifecycle.CanTransition(from, to));
    }
}
