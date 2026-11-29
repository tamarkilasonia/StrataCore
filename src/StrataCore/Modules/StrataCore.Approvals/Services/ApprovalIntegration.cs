using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Localization;
using OrchardCore.Localization;
using OrchardCore.Navigation;
using OrchardCore.Security.Permissions;
using StrataCore.Application.Approvals;
using StrataCore.Application.Common;
using StrataCore.Application.Documents;
using StrataCore.Documents.Services;
using StrataCore.Documents.ViewModels;
using StrataCore.Domain.Approvals;
using StrataCore.Domain.Documents;
using StrataCore.Workspace;
using StrataCore.Workspace.Navigation;
using StrataCore.Workspace.Services;

namespace StrataCore.Approvals.Services;

public static class ApprovalPermissions
{
    public static readonly Permission ManageApprovalWorkflows = new(
        Capability.ManageApprovalWorkflows,
        LocalizationSource.Create("Manage approval workflows", typeof(ApprovalPermissions)));
}

public sealed class ApprovalPermissionProvider : IPermissionProvider
{
    public Task<IEnumerable<Permission>> GetPermissionsAsync()
        => Task.FromResult<IEnumerable<Permission>>([ApprovalPermissions.ManageApprovalWorkflows]);

    public IEnumerable<PermissionStereotype> GetDefaultStereotypes() =>
    [
        new PermissionStereotype
        {
            Name = OrchardCore.OrchardCoreConstants.Roles.Administrator,
            Permissions = [ApprovalPermissions.ManageApprovalWorkflows],
        },
    ];
}

public sealed class ApprovalUserContextEnricher : IUserContextEnricher
{
    private readonly IAuthorizationService _authorizationService;

    public ApprovalUserContextEnricher(IAuthorizationService authorizationService)
    {
        _authorizationService = authorizationService;
    }

    public async Task<UserContext> EnrichAsync(ClaimsPrincipal principal, UserContext context)
        => await _authorizationService.AuthorizeAsync(principal, ApprovalPermissions.ManageApprovalWorkflows)
            ? context.WithCapabilities([Capability.ManageApprovalWorkflows])
            : context;
}

public sealed class ApprovalNavigation : NamedNavigationProvider
{
    internal readonly IStringLocalizer S;

    public ApprovalNavigation(IStringLocalizer<ApprovalNavigation> localizer)
        : base(WorkspaceNavigation.MenuName)
    {
        S = localizer;
    }

    protected override ValueTask BuildAsync(NavigationBuilder builder)
    {
        builder.Add(S["Approvals"], "3", item => item
            .Action("Index", "Approvals", "StrataCore.Approvals")
            .Permission(StrataPermissions.AccessWorkspace)
            .Id("strata-approvals"));

        return ValueTask.CompletedTask;
    }
}

/// <summary>
/// The Approvals tile of the workspace, showing how many requests wait for the user.
/// </summary>
public sealed class ApprovalsSection : IWorkspaceSection
{
    private readonly ApprovalService _approvals;
    internal readonly IStringLocalizer S;

    public ApprovalsSection(ApprovalService approvals, IStringLocalizer<ApprovalsSection> localizer)
    {
        _approvals = approvals;
        S = localizer;
    }

    public string Title => S["Approvals"];

    public string Description => S["Documents waiting for your review."];

    public int Position => 20;

    public string Area => "StrataCore.Approvals";

    public string Controller => "Approvals";

    public string Action => "Index";

    public bool IsVisibleTo(UserContext user) => user.Has(Capability.AccessWorkspace);

    public async Task<string> GetMetricAsync(UserContext user)
        => (await _approvals.InboxAsync()).Count.ToString(System.Globalization.CultureInfo.CurrentCulture);
}

public sealed class ApprovalPanelViewModel
{
    public ManagedDocument Document { get; set; }

    public IReadOnlyList<ApprovalRequest> Requests { get; set; } = [];

    public IReadOnlyList<ApprovalWorkflow> Workflows { get; set; } = [];

    public bool CanSubmit { get; set; }

    public string CurrentUserId { get; set; }

    public bool CanCancelAny { get; set; }

    public DateTime UtcNow { get; set; }
}

/// <summary>
/// Shows the approval requests of a document on its page, with the form submitting it to a workflow.
/// </summary>
public sealed class ApprovalPanelProvider : IDocumentPanelProvider
{
    private readonly ApprovalService _approvals;
    private readonly TimeProvider _timeProvider;

    public ApprovalPanelProvider(ApprovalService approvals, TimeProvider timeProvider)
    {
        _approvals = approvals;
        _timeProvider = timeProvider;
    }

    public async Task<IEnumerable<DocumentPanel>> GetPanelsAsync(ManagedDocument document, UserContext user)
    {
        var requests = await _approvals.ListForDocumentAsync(document.DocumentId);
        var now = _timeProvider.GetUtcNow().UtcDateTime;

        var model = new ApprovalPanelViewModel
        {
            Document = document,
            Requests = requests.Succeeded ? requests.Value : [],
            Workflows = (await _approvals.ListWorkflowsAsync()).Where(w => w.IsActive).ToList(),
            CanSubmit = DocumentAccessPolicy.CanEdit(document, user) &&
                document.CurrentVersion is not null &&
                DocumentLifecycle.CanTransition(document.Status, DocumentStatus.InReview) &&
                !document.IsCheckedOutByOther(user.UserId, now),
            CurrentUserId = user.UserId,
            CanCancelAny = user.Has(Capability.ManageAllDocuments),
            UtcNow = now,
        };

        return [new DocumentPanel("/Areas/StrataCore.Approvals/Views/Approvals/_DocumentPanel.cshtml", model, 20)];
    }
}
