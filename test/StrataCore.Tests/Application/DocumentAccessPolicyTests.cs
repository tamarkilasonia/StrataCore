using StrataCore.Application.Common;
using StrataCore.Application.Documents;
using StrataCore.Domain.Common;
using StrataCore.Domain.Documents;
using StrataCore.Tests.Fakes;

namespace StrataCore.Tests.Application;

public sealed class DocumentAccessPolicyTests
{
    private static readonly DateTime s_now = new(2026, 6, 1, 9, 0, 0, DateTimeKind.Utc);
    private static readonly string s_finance = Ids.New();
    private static readonly string s_legal = Ids.New();

    private static ManagedDocument Document(ConfidentialityLevel level, string? department = null, Actor? sharedWith = null)
    {
        var document = ManagedDocument.Create(
            new DocumentDetails { Title = $"{level} document", Confidentiality = level, DepartmentId = department },
            TestUsers.AliceActor,
            s_now).Value;

        if (sharedWith is not null)
        {
            document.ShareWith(sharedWith, TestUsers.AliceActor, s_now);
        }

        return document;
    }

    [Theory]
    [InlineData(ConfidentialityLevel.Public, true)]
    [InlineData(ConfidentialityLevel.Internal, true)]
    [InlineData(ConfidentialityLevel.Confidential, false)]
    [InlineData(ConfidentialityLevel.Restricted, false)]
    public void CanView_WorkspaceUser_SeesOpenDocumentsOnly(ConfidentialityLevel level, bool expected)
    {
        Assert.Equal(expected, DocumentAccessPolicy.CanView(Document(level), TestUsers.Bob()));
    }

    [Fact]
    public void CanView_Confidential_VisibleToDepartmentMembersOnly()
    {
        var document = Document(ConfidentialityLevel.Confidential, s_finance);

        Assert.True(DocumentAccessPolicy.CanView(document, TestUsers.Bob(s_finance)));
        Assert.False(DocumentAccessPolicy.CanView(document, TestUsers.Bob(s_legal)));
    }

    [Fact]
    public void CanView_Restricted_VisibleWhenShared()
    {
        Assert.True(DocumentAccessPolicy.CanView(Document(ConfidentialityLevel.Restricted, sharedWith: TestUsers.BobActor), TestUsers.Bob()));
    }

    [Fact]
    public void CanView_Anonymous_SeesNothing()
    {
        Assert.False(DocumentAccessPolicy.CanView(Document(ConfidentialityLevel.Public), UserContext.Anonymous));
    }

    [Fact]
    public void CanEdit_OnlyOwnerOrManager()
    {
        var document = Document(ConfidentialityLevel.Public);

        Assert.True(DocumentAccessPolicy.CanEdit(document, TestUsers.Alice()));
        Assert.True(DocumentAccessPolicy.CanEdit(document, TestUsers.Manager()));
        Assert.False(DocumentAccessPolicy.CanEdit(document, TestUsers.Bob()));
    }

    /// <summary>
    /// The stores filter their queries with <see cref="DocumentAccessPolicy.VisibilityFor"/>, so it must
    /// always agree with <see cref="DocumentAccessPolicy.CanView"/>.
    /// </summary>
    [Fact]
    public void VisibilityFor_AgreesWithCanView_ForEveryCombination()
    {
        var users = new[]
        {
            TestUsers.Alice(), TestUsers.Bob(), TestUsers.Bob(s_finance), TestUsers.Carol(s_legal),
            TestUsers.Manager(), UserContext.Anonymous,
            new UserContext(new Actor("noworkspaceuseruuuuuuuuuuu", "nobody"), isAuthenticated: true),
        };

        foreach (var level in Enum.GetValues<ConfidentialityLevel>())
        {
            foreach (var department in new[] { null, s_finance, s_legal })
            {
                foreach (var shared in new[] { null, TestUsers.BobActor })
                {
                    var document = Document(level, department, shared);

                    foreach (var user in users)
                    {
                        Assert.True(
                            DocumentAccessPolicy.CanView(document, user) ==
                            InMemoryDocumentRepository.IsVisible(document, DocumentAccessPolicy.VisibilityFor(user)),
                            $"Mismatch for {user.Actor.UserName} on a {level} document of department {department} shared with {shared?.UserName}.");
                    }
                }
            }
        }
    }
}
