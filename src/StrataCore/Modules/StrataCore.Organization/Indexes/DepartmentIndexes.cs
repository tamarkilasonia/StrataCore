using StrataCore.Domain.Organization;
using YesSql.Indexes;

namespace StrataCore.Organization.Indexes;

public sealed class StrataDepartmentIndex : MapIndex
{
    public string DepartmentKey { get; set; }

    public string Code { get; set; }

    public string Name { get; set; }
}

/// <summary>
/// One row per member of a department, to find the departments of a user.
/// </summary>
public sealed class StrataDepartmentMemberIndex : MapIndex
{
    public string DepartmentKey { get; set; }

    public string UserId { get; set; }
}

public sealed class StrataDepartmentIndexProvider : IndexProvider<Department>
{
    public StrataDepartmentIndexProvider()
    {
        CollectionName = OrganizationCollections.Departments;
    }

    public override void Describe(DescribeContext<Department> context)
    {
        context.For<StrataDepartmentIndex>()
            .ExclusiveToDocumentType()
            .SingleRecordPerDocument()
            .Map(department => new StrataDepartmentIndex
            {
                DepartmentKey = department.DepartmentId,
                Code = department.Code,
                Name = department.Name,
            });

        context.For<StrataDepartmentMemberIndex>()
            .ExclusiveToDocumentType()
            .Map(department => department.MemberUserIds.Select(userId => new StrataDepartmentMemberIndex
            {
                DepartmentKey = department.DepartmentId,
                UserId = userId,
            }));
    }
}

public static class OrganizationCollections
{
    public const string Departments = "StrataDepartments";
}
