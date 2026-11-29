using StrataCore.Application.Common;
using StrataCore.Domain.Common;

namespace StrataCore.Tests.Fakes;

/// <summary>
/// A current user that tests can switch between calls.
/// </summary>
public sealed class FakeCurrentUser : ICurrentUserAccessor
{
    public FakeCurrentUser(UserContext user)
    {
        User = user;
    }

    public UserContext User { get; set; }

    public Task<UserContext> GetCurrentUserAsync() => Task.FromResult(User);
}

/// <summary>
/// A user directory holding the <see cref="TestUsers"/>.
/// </summary>
public sealed class FakeUserDirectory : IUserDirectory
{
    private readonly List<Actor> _users =
    [
        TestUsers.AliceActor,
        TestUsers.BobActor,
        TestUsers.CarolActor,
        TestUsers.ManagerActor,
    ];

    public Task<Actor?> FindByNameAsync(string userNameOrEmail)
        => Task.FromResult(_users.FirstOrDefault(u => string.Equals(u.UserName, userNameOrEmail, StringComparison.OrdinalIgnoreCase)));

    public Task<Actor?> FindByIdAsync(string userId)
        => Task.FromResult(_users.FirstOrDefault(u => u.UserId == userId));
}

/// <summary>
/// A clock that only moves when a test advances it.
/// </summary>
public sealed class FakeTimeProvider : TimeProvider
{
    private DateTimeOffset _now = new(2026, 6, 1, 9, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan duration) => _now = _now.Add(duration);
}

/// <summary>
/// A unit of work for the in-memory repositories, which store changes immediately.
/// </summary>
public sealed class FakeUnitOfWork : IUnitOfWork
{
    public int Commits { get; private set; }

    public Task CommitAsync()
    {
        Commits++;

        return Task.CompletedTask;
    }
}
