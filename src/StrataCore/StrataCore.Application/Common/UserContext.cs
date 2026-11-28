using StrataCore.Domain.Common;

namespace StrataCore.Application.Common;

/// <summary>
/// Describes the user running a use case: who they are and what they are allowed to do.
/// The application layer makes its authorization decisions from this context only, so that
/// the rules can be tested without a web host.
/// </summary>
public sealed class UserContext
{
    public UserContext(
        Actor actor,
        bool isAuthenticated,
        IEnumerable<string>? roles = null,
        IEnumerable<string>? capabilities = null,
        IEnumerable<string>? departmentIds = null)
    {
        ArgumentNullException.ThrowIfNull(actor);

        Actor = actor;
        IsAuthenticated = isAuthenticated;
        Roles = new HashSet<string>(roles ?? [], StringComparer.OrdinalIgnoreCase);
        Capabilities = new HashSet<string>(capabilities ?? [], StringComparer.Ordinal);
        DepartmentIds = new HashSet<string>(departmentIds ?? [], StringComparer.Ordinal);
    }

    /// <summary>
    /// The context of an anonymous visitor.
    /// </summary>
    public static UserContext Anonymous { get; } = new(new Actor(string.Empty, "Anonymous"), isAuthenticated: false);

    public Actor Actor { get; }

    public string UserId => Actor.UserId;

    public bool IsAuthenticated { get; }

    /// <summary>
    /// The names of the roles of the user.
    /// </summary>
    public IReadOnlySet<string> Roles { get; }

    /// <summary>
    /// The <see cref="Capability"/> names granted to the user.
    /// </summary>
    public IReadOnlySet<string> Capabilities { get; }

    /// <summary>
    /// The identifiers of the departments the user is a member of.
    /// </summary>
    public IReadOnlySet<string> DepartmentIds { get; }

    public bool Has(string capability) => Capabilities.Contains(capability);

    /// <summary>
    /// Returns a copy of this context granting additional capabilities.
    /// </summary>
    public UserContext WithCapabilities(IEnumerable<string> capabilities)
    {
        ArgumentNullException.ThrowIfNull(capabilities);

        return new UserContext(Actor, IsAuthenticated, Roles, Capabilities.Concat(capabilities), DepartmentIds);
    }

    /// <summary>
    /// Returns a copy of this context with the departments the user is a member of.
    /// </summary>
    public UserContext WithDepartments(IEnumerable<string> departmentIds)
    {
        ArgumentNullException.ThrowIfNull(departmentIds);

        return new UserContext(Actor, IsAuthenticated, Roles, Capabilities, departmentIds);
    }

    public bool IsInRole(string role) => Roles.Contains(role);
}
