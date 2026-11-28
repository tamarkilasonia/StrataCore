using OrchardCore;
using OrchardCore.Security.Permissions;

namespace StrataCore.Workspace;

public sealed class StrataPermissionProvider : IPermissionProvider
{
    private readonly IEnumerable<Permission> _allPermissions = StrataPermissions.ByCapability.Values;

    public Task<IEnumerable<Permission>> GetPermissionsAsync()
        => Task.FromResult(_allPermissions);

    public IEnumerable<PermissionStereotype> GetDefaultStereotypes() =>
    [
        new PermissionStereotype
        {
            Name = OrchardCoreConstants.Roles.Administrator,
            Permissions = _allPermissions,
        },
        new PermissionStereotype
        {
            Name = OrchardCoreConstants.Roles.Editor,
            Permissions = [StrataPermissions.ManageAllDocuments],
        },
        new PermissionStereotype
        {
            Name = OrchardCoreConstants.Roles.Author,
            Permissions = [StrataPermissions.ContributeDocuments],
        },
        new PermissionStereotype
        {
            Name = OrchardCoreConstants.Roles.Contributor,
            Permissions = [StrataPermissions.ContributeDocuments],
        },
        new PermissionStereotype
        {
            Name = OrchardCoreConstants.Roles.Authenticated,
            Permissions = [StrataPermissions.AccessWorkspace],
        },
    ];
}
