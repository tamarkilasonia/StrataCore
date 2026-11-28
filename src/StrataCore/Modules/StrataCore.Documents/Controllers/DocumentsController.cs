using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using StrataCore.Application.Common;
using StrataCore.Application.Documents;
using StrataCore.Documents.Services;
using StrataCore.Documents.ViewModels;
using StrataCore.Domain.Documents;
using StrataCore.Workspace.Mvc;

namespace StrataCore.Documents.Controllers;

/// <summary>
/// The document screens of the workspace.
/// </summary>
[Route("documents")]
public sealed class DocumentsController : WorkspaceController
{
    private static readonly string[] s_formFields = ["Title", "Description", "Category", "Confidentiality", "Department", "Tag"];

    private readonly DocumentService _documentService;
    private readonly ICurrentUserAccessor _currentUserAccessor;
    private readonly IUserDirectory _userDirectory;
    private readonly IEnumerable<IDocumentPanelProvider> _panelProviders;
    private readonly IEnumerable<IDocumentFormEnricher> _formEnrichers;
    internal readonly IStringLocalizer S;

    public DocumentsController(
        DocumentService documentService,
        ICurrentUserAccessor currentUserAccessor,
        IUserDirectory userDirectory,
        IEnumerable<IDocumentPanelProvider> panelProviders,
        IEnumerable<IDocumentFormEnricher> formEnrichers,
        IStringLocalizer<DocumentsController> localizer)
    {
        _documentService = documentService;
        _currentUserAccessor = currentUserAccessor;
        _userDirectory = userDirectory;
        _panelProviders = panelProviders;
        _formEnrichers = formEnrichers;
        S = localizer;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(DocumentListViewModel model, int page = 1)
    {
        var user = await _currentUserAccessor.GetCurrentUserAsync();

        if (!user.Has(Capability.AccessWorkspace))
        {
            return Forbid();
        }

        var criteria = new DocumentSearchCriteria
        {
            Text = model.Q,
            Status = model.Status,
            Confidentiality = model.Confidentiality,
            Tag = model.Tag,
            OwnerId = model.Mine ? user.UserId : null,
            IncludeArchived = model.IncludeArchived,
            Sort = model.Sort,
        };

        model.Results = await _documentService.SearchAsync(criteria, new PageRequest(page));
        model.CanCreate = DocumentAccessPolicy.CanCreate(user);

        return View(model);
    }

    [HttpGet("new")]
    public async Task<IActionResult> Create()
    {
        var user = await _currentUserAccessor.GetCurrentUserAsync();

        if (!DocumentAccessPolicy.CanCreate(user))
        {
            return Forbid();
        }

        return View(await EnrichAsync(new DocumentFormViewModel()));
    }

    [HttpPost("new")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(DocumentFormViewModel model)
    {
        if (ModelState.IsValid)
        {
            var result = await _documentService.CreateAsync(model.ToDetails());

            if (result.Succeeded)
            {
                Confirm(S["The document '{0}' was created.", result.Value.Title]);

                return RedirectToAction(nameof(Details), new { id = result.Value.DocumentId });
            }

            if (result.FirstError.Kind == Domain.Common.ErrorKind.Forbidden)
            {
                return Forbid();
            }

            ModelState.AddErrors(result, s_formFields);
        }

        return View(await EnrichAsync(model));
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> Details(string id)
    {
        var result = await _documentService.GetAsync(id);

        if (result.Failed)
        {
            return ErrorResult(result.FirstError);
        }

        var document = result.Value;
        var user = await _currentUserAccessor.GetCurrentUserAsync();

        var sharedWith = new Dictionary<string, string>();

        foreach (var userId in document.SharedWithUserIds)
        {
            sharedWith[userId] = (await _userDirectory.FindByIdAsync(userId))?.UserName ?? S["(disabled user)"];
        }

        var model = new DocumentDetailsViewModel
        {
            Document = document,
            CanEdit = DocumentAccessPolicy.CanEdit(document, user),
            SharedWith = sharedWith,
        };

        foreach (var provider in _panelProviders)
        {
            foreach (var panel in await provider.GetPanelsAsync(document, user))
            {
                model.Panels.Add(panel);
            }
        }

        foreach (var enricher in _formEnrichers)
        {
            model.DepartmentName ??= await enricher.GetDepartmentNameAsync(document.DepartmentId);
        }

        return View(model);
    }

    [HttpGet("{id}/edit")]
    public async Task<IActionResult> Edit(string id)
    {
        var result = await _documentService.GetAsync(id);

        if (result.Failed)
        {
            return ErrorResult(result.FirstError);
        }

        var user = await _currentUserAccessor.GetCurrentUserAsync();

        if (!DocumentAccessPolicy.CanEdit(result.Value, user))
        {
            return Forbid();
        }

        return View(await EnrichAsync(DocumentFormViewModel.From(result.Value)));
    }

    [HttpPost("{id}/edit")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(string id, DocumentFormViewModel model)
    {
        model.DocumentId = id;

        if (ModelState.IsValid)
        {
            var result = await _documentService.UpdateDetailsAsync(id, model.ToDetails());

            if (result.Succeeded)
            {
                Confirm(S["The document was saved."]);

                return RedirectToAction(nameof(Details), new { id });
            }

            if (result.FirstError.Kind is Domain.Common.ErrorKind.NotFound or Domain.Common.ErrorKind.Forbidden)
            {
                return ErrorResult(result.FirstError);
            }

            ModelState.AddErrors(result, s_formFields);
        }

        return View(await EnrichAsync(model));
    }

    [HttpPost("{id}/archive")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Archive(string id)
        => RedirectWithResult(await _documentService.ArchiveAsync(id), S["The document was archived."], nameof(Details), new { id });

    [HttpPost("{id}/unarchive")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Unarchive(string id)
        => RedirectWithResult(await _documentService.UnarchiveAsync(id), S["The document was restored as a draft."], nameof(Details), new { id });

    [HttpPost("{id}/share")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Share(string id, string user)
        => RedirectWithResult(await _documentService.ShareAsync(id, user), S["The document was shared."], nameof(Details), new { id });

    [HttpPost("{id}/unshare")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Unshare(string id, string userId)
        => RedirectWithResult(await _documentService.UnshareAsync(id, userId), S["The document is no longer shared with this user."], nameof(Details), new { id });

    private async Task<DocumentFormViewModel> EnrichAsync(DocumentFormViewModel model)
    {
        foreach (var enricher in _formEnrichers)
        {
            await enricher.EnrichAsync(model);
        }

        return model;
    }
}
