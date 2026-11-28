using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StrataCore.Application.Common;
using StrataCore.Workspace.ViewModels;

namespace StrataCore.Workspace.Controllers;

/// <summary>
/// The landing page of the workspace, listing the sections the current user can open.
/// </summary>
[Authorize]
public sealed class HomeController : Controller
{
    private readonly ICurrentUserAccessor _currentUserAccessor;
    private readonly IEnumerable<IWorkspaceSection> _sections;

    public HomeController(ICurrentUserAccessor currentUserAccessor, IEnumerable<IWorkspaceSection> sections)
    {
        _currentUserAccessor = currentUserAccessor;
        _sections = sections;
    }

    public async Task<IActionResult> Index()
    {
        var user = await _currentUserAccessor.GetCurrentUserAsync();

        if (!user.Has(Capability.AccessWorkspace))
        {
            return Forbid();
        }

        var sections = new List<WorkspaceSectionViewModel>();

        foreach (var section in _sections.OrderBy(s => s.Position))
        {
            if (section.IsVisibleTo(user))
            {
                sections.Add(new WorkspaceSectionViewModel
                {
                    Title = section.Title,
                    Description = section.Description,
                    Url = Url.Action(section.Action, section.Controller, new { area = section.Area }),
                    Metric = await section.GetMetricAsync(user),
                });
            }
        }

        return View(new WorkspaceHomeViewModel
        {
            UserName = user.Actor.UserName,
            Sections = sections,
        });
    }
}
