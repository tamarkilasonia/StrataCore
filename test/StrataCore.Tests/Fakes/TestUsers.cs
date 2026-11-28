using StrataCore.Application.Common;
using StrataCore.Domain.Common;

namespace StrataCore.Tests.Fakes;

/// <summary>
/// Ready-made users with the capabilities of the default roles.
/// </summary>
public static class TestUsers
{
    public static readonly Actor AliceActor = new("aliceaaaaaaaaaaaaaaaaaaaaa", "alice");
    public static readonly Actor BobActor = new("bobbbbbbbbbbbbbbbbbbbbbbbb", "bob");
    public static readonly Actor CarolActor = new("carolccccccccccccccccccccc", "carol");
    public static readonly Actor ManagerActor = new("managermmmmmmmmmmmmmmmmmmm", "manager");

    /// <summary>A contributor (Author role).</summary>
    public static UserContext Alice(params string[] departments) => Contributor(AliceActor, departments);

    public static UserContext Bob(params string[] departments) => Contributor(BobActor, departments);

    /// <summary>A workspace reader who can't create documents.</summary>
    public static UserContext Carol(params string[] departments) => new(
        CarolActor,
        isAuthenticated: true,
        roles: ["Authenticated"],
        capabilities: [Capability.AccessWorkspace],
        departmentIds: departments);

    /// <summary>A records manager (Editor role), with classified access.</summary>
    public static UserContext Manager() => new(
        ManagerActor,
        isAuthenticated: true,
        roles: ["Editor"],
        capabilities: [Capability.AccessWorkspace, Capability.ContributeDocuments, Capability.ManageAllDocuments, Capability.AccessClassifiedDocuments]);

    private static UserContext Contributor(Actor actor, string[] departments) => new(
        actor,
        isAuthenticated: true,
        roles: ["Author"],
        capabilities: [Capability.AccessWorkspace, Capability.ContributeDocuments],
        departmentIds: departments);
}
