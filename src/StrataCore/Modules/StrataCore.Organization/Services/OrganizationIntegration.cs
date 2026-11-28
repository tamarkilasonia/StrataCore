using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using OrchardCore.Localization;
using OrchardCore.Security.Permissions;
using StrataCore.Application.Common;
using StrataCore.Application.Organization;
using StrataCore.Documents.Services;
using StrataCore.Documents.ViewModels;
using StrataCore.Workspace.Services;

namespace StrataCore.Organization.Services;

public static class OrganizationPermissions
{
    public static readonly Permission ManageDepartments = new(
        Capability.ManageDepartments,
        LocalizationSource.Create("Manage departments and their members", typeof(OrganizationPermissions)),
        isSecurityCritical: true);
}

public sealed class OrganizationPermissionProvider : IPermissionProvider
{
    public Task<IEnumerable<Permission>> GetPermissionsAsync()
        => Task.FromResult<IEnumerable<Permission>>([OrganizationPermissions.ManageDepartments]);

    public IEnumerable<PermissionStereotype> GetDefaultStereotypes() =>
    [
        new PermissionStereotype
        {
            Name = OrchardCore.OrchardCoreConstants.Roles.Administrator,
            Permissions = [OrganizationPermissions.ManageDepartments],
        },
    ];
}

/// <summary>
/// Adds the departments of the user and the department management capability to the user context,
/// which gives members access to the confidential documents of their departments.
/// </summary>
public sealed class DepartmentUserContextEnricher : IUserContextEnricher
{
    private readonly IDepartmentRepository _repository;
    private readonly IAuthorizationService _authorizationService;

    public DepartmentUserContextEnricher(IDepartmentRepository repository, IAuthorizationService authorizationService)
    {
        _repository = repository;
        _authorizationService = authorizationService;
    }

    public async Task<UserContext> EnrichAsync(ClaimsPrincipal principal, UserContext context)
    {
        if (await _authorizationService.AuthorizeAsync(principal, OrganizationPermissions.ManageDepartments))
        {
            context = context.WithCapabilities([Capability.ManageDepartments]);
        }

        return context.WithDepartments(await _repository.ListIdsForMemberAsync(context.UserId));
    }
}

/// <summary>
/// Lists the departments on the document form and names the department of a document.
/// </summary>
public sealed class DepartmentDocumentFormEnricher : IDocumentFormEnricher
{
    private readonly IDepartmentRepository _repository;

    public DepartmentDocumentFormEnricher(IDepartmentRepository repository)
    {
        _repository = repository;
    }

    public async Task EnrichAsync(DocumentFormViewModel model)
        => model.Departments = (await _repository.ListAsync()).ToDictionary(d => d.DepartmentId, d => $"{d.Name} ({d.Code})");

    public async Task<string> GetDepartmentNameAsync(string departmentId)
        => string.IsNullOrEmpty(departmentId) ? null : (await _repository.FindAsync(departmentId))?.Name;
}
