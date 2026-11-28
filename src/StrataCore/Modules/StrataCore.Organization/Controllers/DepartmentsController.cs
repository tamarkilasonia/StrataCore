using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using StrataCore.Application.Common;
using StrataCore.Application.Organization;
using StrataCore.Workspace.Mvc;

namespace StrataCore.Organization.Controllers;

[Route("departments")]
public sealed class DepartmentsController : WorkspaceController
{
    private readonly DepartmentService _departments;
    private readonly ICurrentUserAccessor _currentUserAccessor;
    private readonly IUserDirectory _userDirectory;
    internal readonly IStringLocalizer S;

    public DepartmentsController(
        DepartmentService departments,
        ICurrentUserAccessor currentUserAccessor,
        IUserDirectory userDirectory,
        IStringLocalizer<DepartmentsController> localizer)
    {
        _departments = departments;
        _currentUserAccessor = currentUserAccessor;
        _userDirectory = userDirectory;
        S = localizer;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        var result = await _departments.ListAsync();

        if (result.Failed)
        {
            return Forbid();
        }

        var user = await _currentUserAccessor.GetCurrentUserAsync();
        var names = new Dictionary<string, string>();

        foreach (var userId in result.Value.SelectMany(d => d.MemberUserIds).Distinct())
        {
            names[userId] = (await _userDirectory.FindByIdAsync(userId))?.UserName ?? S["(disabled user)"];
        }

        ViewData["UserNames"] = names;
        ViewData["CanManage"] = user.Has(Capability.ManageDepartments);
        ViewData["MyDepartments"] = user.DepartmentIds;

        return View(result.Value);
    }

    [HttpPost("")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(string name, string code, string description)
        => RedirectWithResult(await _departments.CreateAsync(name, code, description), S["The department was created."], nameof(Index), null);

    [HttpPost("{id}/delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(string id)
        => RedirectWithResult(await _departments.DeleteAsync(id), S["The department was deleted."], nameof(Index), null);

    [HttpPost("{id}/members")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddMember(string id, string user)
        => RedirectWithResult(await _departments.AddMemberAsync(id, user), S["The member was added."], nameof(Index), null);

    [HttpPost("{id}/members/{userId}/remove")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveMember(string id, string userId)
        => RedirectWithResult(await _departments.RemoveMemberAsync(id, userId), S["The member was removed."], nameof(Index), null);

    [HttpPost("{id}/manager")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignManager(string id, string user)
        => RedirectWithResult(await _departments.AssignManagerAsync(id, user), S["The manager was assigned."], nameof(Index), null);
}
