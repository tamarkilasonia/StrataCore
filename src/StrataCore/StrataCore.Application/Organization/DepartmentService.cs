using StrataCore.Application.Common;
using StrataCore.Domain.Common;
using StrataCore.Domain.Organization;

namespace StrataCore.Application.Organization;

/// <summary>
/// Stores the departments.
/// </summary>
public interface IDepartmentRepository
{
    Task<Department?> FindAsync(string departmentId);

    Task<Department?> FindByCodeAsync(string code);

    Task<IReadOnlyList<Department>> ListAsync();

    /// <summary>Returns the identifiers of the departments a user is a member of.</summary>
    Task<IReadOnlyList<string>> ListIdsForMemberAsync(string userId);

    Task SaveAsync(Department department);

    Task DeleteAsync(Department department);
}

/// <summary>
/// The use cases of the departments. Every workspace user can list them; only holders of
/// <see cref="Capability.ManageDepartments"/> can change them.
/// </summary>
public sealed class DepartmentService
{
    public static readonly Error NotFound = Error.NotFound("Department.NotFound", "The department doesn't exist.");
    public static readonly Error Forbidden = Error.Forbidden("Department.Forbidden", "You are not allowed to manage departments.");

    private readonly IDepartmentRepository _repository;
    private readonly ICurrentUserAccessor _currentUserAccessor;
    private readonly IUserDirectory _userDirectory;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public DepartmentService(
        IDepartmentRepository repository,
        ICurrentUserAccessor currentUserAccessor,
        IUserDirectory userDirectory,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _currentUserAccessor = currentUserAccessor;
        _userDirectory = userDirectory;
        _timeProvider = timeProvider;
    }

    private DateTime UtcNow => _timeProvider.GetUtcNow().UtcDateTime;

    public async Task<Result<IReadOnlyList<Department>>> ListAsync()
    {
        var user = await _currentUserAccessor.GetCurrentUserAsync();

        if (!user.Has(Capability.AccessWorkspace))
        {
            return Error.Forbidden("Department.ListForbidden", "You can't access the workspace.");
        }

        var departments = await _repository.ListAsync();

        return Result.Success<IReadOnlyList<Department>>(departments.OrderBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase).ToList());
    }

    public async Task<Result<Department>> GetAsync(string departmentId)
    {
        var user = await _currentUserAccessor.GetCurrentUserAsync();

        if (!user.Has(Capability.AccessWorkspace))
        {
            return NotFound;
        }

        return await FindAsync(departmentId);
    }

    public async Task<Result<Department>> CreateAsync(string? name, string? code, string? description)
    {
        if (!await CanManageAsync())
        {
            return Forbidden;
        }

        var created = Department.Create(name, code, description, UtcNow);

        if (created.Failed)
        {
            return created;
        }

        if (await _repository.FindByCodeAsync(created.Value.Code) is not null)
        {
            return DuplicateCode(created.Value.Code);
        }

        await _repository.SaveAsync(created.Value);
        await _unitOfWork.CommitAsync();

        return created;
    }

    public Task<Result<Department>> UpdateAsync(string departmentId, string? name, string? code, string? description)
        => ChangeAsync(departmentId, async department =>
        {
            var updated = department.Update(name, code, description, UtcNow);

            if (updated.Succeeded && await _repository.FindByCodeAsync(department.Code) is { } other && other.DepartmentId != department.DepartmentId)
            {
                return DuplicateCode(department.Code);
            }

            return updated;
        });

    public async Task<Result> DeleteAsync(string departmentId)
    {
        if (!await CanManageAsync())
        {
            return Forbidden;
        }

        var found = await FindAsync(departmentId);

        if (found.Failed)
        {
            return found;
        }

        await _repository.DeleteAsync(found.Value);
        await _unitOfWork.CommitAsync();

        return Result.Success();
    }

    public async Task<Result<Department>> AddMemberAsync(string departmentId, string userNameOrEmail)
    {
        var member = await _userDirectory.FindByNameAsync(userNameOrEmail?.Trim() ?? string.Empty);

        if (member is null)
        {
            return Error.Validation("Department.UserNotFound", $"No active user is named '{userNameOrEmail}'.");
        }

        return await ChangeAsync(departmentId, d => Task.FromResult(d.AddMember(member.UserId, UtcNow)));
    }

    public Task<Result<Department>> RemoveMemberAsync(string departmentId, string userId)
        => ChangeAsync(departmentId, d => Task.FromResult(d.RemoveMember(userId, UtcNow)));

    public async Task<Result<Department>> AssignManagerAsync(string departmentId, string? userNameOrEmail)
    {
        string? managerId = null;

        if (!string.IsNullOrWhiteSpace(userNameOrEmail))
        {
            var manager = await _userDirectory.FindByNameAsync(userNameOrEmail.Trim());

            if (manager is null)
            {
                return Error.Validation("Department.UserNotFound", $"No active user is named '{userNameOrEmail}'.");
            }

            managerId = manager.UserId;
        }

        return await ChangeAsync(departmentId, d => Task.FromResult(d.AssignManager(managerId, UtcNow)));
    }

    private async Task<Result<Department>> ChangeAsync(string departmentId, Func<Department, Task<Result>> change)
    {
        if (!await CanManageAsync())
        {
            return Forbidden;
        }

        var found = await FindAsync(departmentId);

        if (found.Failed)
        {
            return found;
        }

        var changed = await change(found.Value);

        if (changed.Failed)
        {
            return Result<Department>.From(changed);
        }

        await _repository.SaveAsync(found.Value);

        try
        {
            await _unitOfWork.CommitAsync();
        }
        catch (ConcurrencyConflictException)
        {
            return Error.Conflict("Department.ConcurrentChange", "The department was changed by someone else in the meantime. Reload it and try again.");
        }

        return found;
    }

    private async Task<Result<Department>> FindAsync(string departmentId)
    {
        if (!Ids.IsValid(departmentId))
        {
            return NotFound;
        }

        var department = await _repository.FindAsync(departmentId);

        return department is null ? NotFound : department;
    }

    private async Task<bool> CanManageAsync()
        => (await _currentUserAccessor.GetCurrentUserAsync()).Has(Capability.ManageDepartments);

    private static Error DuplicateCode(string code)
        => Error.Conflict("Department.CodeTaken", $"Another department already uses the code '{code}'.");
}
