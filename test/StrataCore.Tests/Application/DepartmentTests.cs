using StrataCore.Application.Common;
using StrataCore.Application.Organization;
using StrataCore.Domain.Common;
using StrataCore.Domain.Organization;
using StrataCore.Organization.Indexes;
using StrataCore.Organization.Migrations;
using StrataCore.Organization.Services;
using StrataCore.Tests.Fakes;
using StrataCore.Tests.Integration;

namespace StrataCore.Tests.Application;

public sealed class DepartmentTests : IAsyncLifetime
{
    private static readonly DateTime s_now = new(2026, 7, 1, 9, 0, 0, DateTimeKind.Utc);

    private readonly FakeCurrentUser _currentUser = new(Admin());
    private TestDatabase _database = null!;

    private static UserContext Admin() => new(
        TestUsers.ManagerActor,
        isAuthenticated: true,
        capabilities: [Capability.AccessWorkspace, Capability.ManageDepartments]);

    public async ValueTask InitializeAsync()
    {
        _database = await TestDatabase.CreateAsync(
            [OrganizationCollections.Departments],
            [new StrataDepartmentIndexProvider()],
            [TestDatabase.Migration<DepartmentMigrations>(m => m.CreateAsync())]);
    }

    public async ValueTask DisposeAsync() => await _database.DisposeAsync();

    // Each call gets a new session, as each request does.
    private DepartmentService NewService()
    {
        var session = _database.CreateSession();

        return new(new YesSqlDepartmentRepository(session), _currentUser, new FakeUserDirectory(), new StrataCore.Documents.Services.YesSqlUnitOfWork(session), new FakeTimeProvider());
    }

    [Theory]
    [InlineData("fin", "FIN", true)]
    [InlineData("F", null, false)]
    [InlineData("FIN-1", null, false)]
    [InlineData("TOOLONGCODE1", null, false)]
    public void Create_Code_IsNormalizedAndValidated(string code, string? expected, bool valid)
    {
        var result = Department.Create("Finance", code, null, s_now);

        Assert.Equal(valid, result.Succeeded);

        if (valid)
        {
            Assert.Equal(expected, result.Value.Code);
        }
    }

    [Fact]
    public void AssignManager_AddsMember_AndManagerCantBeRemoved()
    {
        var department = Department.Create("Finance", "FIN", null, s_now).Value;

        department.AssignManager(TestUsers.AliceActor.UserId, s_now);

        Assert.True(department.HasMember(TestUsers.AliceActor.UserId));
        Assert.Equal("Department.RemoveManager", department.RemoveMember(TestUsers.AliceActor.UserId, s_now).FirstError.Code);
    }

    [Fact]
    public async Task CreateAsync_DuplicateCode_Conflicts()
    {
        Assert.True((await NewService().CreateAsync("Finance", "FIN", null)).Succeeded);

        var duplicate = await NewService().CreateAsync("Financial Planning", "fin", null);

        Assert.Equal("Department.CodeTaken", duplicate.FirstError.Code);
    }

    [Fact]
    public async Task CreateAsync_WithoutCapability_IsForbidden()
    {
        _currentUser.User = TestUsers.Alice();

        Assert.Equal(DepartmentService.Forbidden, (await NewService().CreateAsync("Finance", "FIN", null)).FirstError);
    }

    [Fact]
    public async Task Members_AreFoundThroughTheMemberIndex()
    {
        var finance = (await NewService().CreateAsync("Finance", "FIN", null)).Value;
        var legal = (await NewService().CreateAsync("Legal", "LEG", null)).Value;

        await NewService().AddMemberAsync(finance.DepartmentId, "alice");
        await NewService().AddMemberAsync(legal.DepartmentId, "alice");
        await NewService().AddMemberAsync(legal.DepartmentId, "bob");
        await NewService().RemoveMemberAsync(legal.DepartmentId, TestUsers.AliceActor.UserId);

        var repository = new YesSqlDepartmentRepository(_database.CreateSession());

        Assert.Equal([finance.DepartmentId], await repository.ListIdsForMemberAsync(TestUsers.AliceActor.UserId));
        Assert.Equal([legal.DepartmentId], await repository.ListIdsForMemberAsync(TestUsers.BobActor.UserId));
    }

    [Fact]
    public async Task AddMemberAsync_UnknownUser_FailsValidation()
    {
        var finance = (await NewService().CreateAsync("Finance", "FIN", null)).Value;

        Assert.Equal(ErrorKind.Validation, (await NewService().AddMemberAsync(finance.DepartmentId, "mallory")).FirstError.Kind);
    }
}
