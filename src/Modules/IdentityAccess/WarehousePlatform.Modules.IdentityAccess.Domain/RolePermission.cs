namespace WarehousePlatform.Modules.IdentityAccess.Domain;

/// <summary>Join row: a permission code granted to a role. Keyed by (RoleId, PermissionCode).</summary>
public sealed class RolePermission
{
    private RolePermission() { PermissionCode = null!; } // EF

    internal RolePermission(Guid roleId, string permissionCode)
    {
        RoleId = roleId;
        PermissionCode = permissionCode;
    }

    public Guid RoleId { get; private set; }
    public string PermissionCode { get; private set; }
}
