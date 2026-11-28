using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using StrataCore.Application.Common;
using StrataCore.Application.Organization;
using StrataCore.Domain.Organization;
using StrataCore.Workspace.Api;

namespace StrataCore.Organization.Api;

/// <summary>
/// The department endpoints of the REST API, under <c>api/strata/departments</c>.
/// </summary>
public static class DepartmentEndpoints
{
    public static IEndpointRouteBuilder MapDepartmentEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapStrataApiGroup("departments");

        group.MapGet(string.Empty, ListAsync).WithName("StrataListDepartments");
        group.MapGet("mine", ListMineAsync).WithName("StrataListMyDepartments");
        group.MapPost(string.Empty, CreateAsync).WithName("StrataCreateDepartment");
        group.MapGet("{id}", GetAsync).WithName("StrataGetDepartment");
        group.MapPut("{id}", UpdateAsync).WithName("StrataUpdateDepartment");
        group.MapDelete("{id}", DeleteAsync).WithName("StrataDeleteDepartment");
        group.MapPost("{id}/members", AddMemberAsync).WithName("StrataAddDepartmentMember");
        group.MapDelete("{id}/members/{userId}", RemoveMemberAsync).WithName("StrataRemoveDepartmentMember");
        group.MapPut("{id}/manager", AssignManagerAsync).WithName("StrataAssignDepartmentManager");

        return routes;
    }

    private static async Task<IResult> ListAsync(DepartmentService departments)
        => (await departments.ListAsync()).ToHttpResult(list => list.Select(DepartmentResponse.From).ToList());

    private static async Task<IResult> ListMineAsync(DepartmentService departments, ICurrentUserAccessor currentUser)
    {
        var user = await currentUser.GetCurrentUserAsync();

        return (await departments.ListAsync()).ToHttpResult(list => list
            .Where(d => user.DepartmentIds.Contains(d.DepartmentId))
            .Select(DepartmentResponse.From)
            .ToList());
    }

    private static async Task<IResult> CreateAsync(DepartmentRequest request, DepartmentService departments)
    {
        var result = await departments.CreateAsync(request?.Name, request?.Code, request?.Description);

        return result.Succeeded
            ? TypedResults.Created($"/{StrataApi.RoutePrefix}/departments/{result.Value.DepartmentId}", DepartmentResponse.From(result.Value))
            : result.ToProblem();
    }

    private static async Task<IResult> GetAsync(string id, DepartmentService departments)
        => (await departments.GetAsync(id)).ToHttpResult(DepartmentResponse.From);

    private static async Task<IResult> UpdateAsync(string id, DepartmentRequest request, DepartmentService departments)
        => (await departments.UpdateAsync(id, request?.Name, request?.Code, request?.Description)).ToHttpResult(DepartmentResponse.From);

    private static async Task<IResult> DeleteAsync(string id, DepartmentService departments)
        => (await departments.DeleteAsync(id)).ToHttpResult();

    private static async Task<IResult> AddMemberAsync(string id, MemberRequest request, DepartmentService departments)
        => (await departments.AddMemberAsync(id, request?.User)).ToHttpResult(DepartmentResponse.From);

    private static async Task<IResult> RemoveMemberAsync(string id, string userId, DepartmentService departments)
        => (await departments.RemoveMemberAsync(id, userId)).ToHttpResult(DepartmentResponse.From);

    private static async Task<IResult> AssignManagerAsync(string id, MemberRequest request, DepartmentService departments)
        => (await departments.AssignManagerAsync(id, request?.User)).ToHttpResult(DepartmentResponse.From);
}

public sealed class DepartmentRequest
{
    public string Name { get; set; }

    public string Code { get; set; }

    public string Description { get; set; }
}

public sealed class MemberRequest
{
    /// <summary>The user name or email of the user.</summary>
    public string User { get; set; }
}

public sealed record DepartmentResponse(string Id, string Name, string Code, string Description, string ManagerUserId, IReadOnlyList<string> MemberUserIds)
{
    public static DepartmentResponse From(Department department)
        => new(department.DepartmentId, department.Name, department.Code, department.Description, department.ManagerUserId, department.MemberUserIds);
}
