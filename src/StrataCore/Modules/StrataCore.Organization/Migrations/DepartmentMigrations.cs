using OrchardCore.Data.Migration;
using StrataCore.Domain.Common;
using StrataCore.Domain.Organization;
using StrataCore.Organization.Indexes;
using YesSql.Sql;

namespace StrataCore.Organization.Migrations;

public sealed class DepartmentMigrations : DataMigration
{
    public async Task<int> CreateAsync()
    {
        await SchemaBuilder.CreateMapIndexTableAsync<StrataDepartmentIndex>(table => table
            .Column<string>(nameof(StrataDepartmentIndex.DepartmentKey), column => column.WithLength(Ids.Length))
            .Column<string>(nameof(StrataDepartmentIndex.Code), column => column.WithLength(Department.CodeMaxLength))
            .Column<string>(nameof(StrataDepartmentIndex.Name), column => column.WithLength(Department.NameMaxLength)),
            collection: OrganizationCollections.Departments);

        await SchemaBuilder.AlterIndexTableAsync<StrataDepartmentIndex>(table => table
            .CreateIndex("IDX_StrataDepartmentIndex_DepartmentKey", "DepartmentKey"),
            collection: OrganizationCollections.Departments);

        await SchemaBuilder.AlterIndexTableAsync<StrataDepartmentIndex>(table => table
            .CreateIndex("IDX_StrataDepartmentIndex_Code", "Code"),
            collection: OrganizationCollections.Departments);

        await SchemaBuilder.CreateMapIndexTableAsync<StrataDepartmentMemberIndex>(table => table
            .Column<string>(nameof(StrataDepartmentMemberIndex.DepartmentKey), column => column.WithLength(Ids.Length))
            .Column<string>(nameof(StrataDepartmentMemberIndex.UserId), column => column.WithLength(Ids.Length)),
            collection: OrganizationCollections.Departments);

        await SchemaBuilder.AlterIndexTableAsync<StrataDepartmentMemberIndex>(table => table
            .CreateIndex("IDX_StrataDepartmentMemberIndex_UserId", "UserId", "DepartmentKey"),
            collection: OrganizationCollections.Departments);

        return 1;
    }
}
