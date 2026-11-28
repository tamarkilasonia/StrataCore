namespace StrataCore.Domain.Common;

/// <summary>
/// The user performing an operation, recorded in the history of the aggregates.
/// </summary>
/// <param name="UserId">The identifier of the user.</param>
/// <param name="UserName">The name of the user, kept so that history stays readable after a user is renamed or deleted.</param>
public sealed record Actor(string UserId, string UserName)
{
    /// <summary>
    /// The actor of operations performed by the system itself, such as background tasks.
    /// </summary>
    public static readonly Actor System = new("system", "System");
}
