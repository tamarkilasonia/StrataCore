using StrataCore.Application.Organization;
using StrataCore.Domain.Organization;
using StrataCore.Organization.Indexes;
using YesSql;

namespace StrataCore.Organization.Services;

public sealed class YesSqlDepartmentRepository : IDepartmentRepository
{
    private readonly ISession _session;

    public YesSqlDepartmentRepository(ISession session)
    {
        _session = session;
    }

    public Task<Department> FindAsync(string departmentId)
        => _session.Query<Department, StrataDepartmentIndex>(x => x.DepartmentKey == departmentId, collection: OrganizationCollections.Departments)
            .FirstOrDefaultAsync();

    public Task<Department> FindByCodeAsync(string code)
    {
        var normalized = code?.Trim().ToUpperInvariant();

        return _session.Query<Department, StrataDepartmentIndex>(x => x.Code == normalized, collection: OrganizationCollections.Departments)
            .FirstOrDefaultAsync();
    }

    public async Task<IReadOnlyList<Department>> ListAsync()
        => (await _session.Query<Department, StrataDepartmentIndex>(collection: OrganizationCollections.Departments)
            .OrderBy(x => x.Name)
            .ListAsync()).ToList();

    public async Task<IReadOnlyList<string>> ListIdsForMemberAsync(string userId)
        => (await _session.QueryIndex<StrataDepartmentMemberIndex>(x => x.UserId == userId, collection: OrganizationCollections.Departments)
            .ListAsync()).Select(x => x.DepartmentKey).ToList();

    public async Task SaveAsync(Department department)
    {
        await _session.SaveAsync(department, collection: OrganizationCollections.Departments);
        await _session.SaveChangesAsync();
    }

    public async Task DeleteAsync(Department department)
    {
        _session.Delete(department, OrganizationCollections.Departments);
        await _session.SaveChangesAsync();
    }
}
