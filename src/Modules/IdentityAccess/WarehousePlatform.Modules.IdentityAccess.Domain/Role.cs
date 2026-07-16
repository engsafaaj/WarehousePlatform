using WarehousePlatform.BuildingBlocks.Domain;

namespace WarehousePlatform.Modules.IdentityAccess.Domain;

/// <summary>A named bundle of permissions within one organization.</summary>
public sealed class Role : AggregateRoot<Guid>, ITenantOwned, IAuditable, IConcurrencyVersioned
{
    private readonly List<RolePermission> _permissions = [];

    private Role() : base(default!) { Name = null!; } // EF

    private Role(Guid id, Guid organizationId, string name, string? description, bool isSystem) : base(id)
    {
        OrganizationId = organizationId;
        Name = name;
        Description = description;
        IsSystem = isSystem;
    }

    public Guid OrganizationId { get; private set; }
    public string Name { get; private set; }
    public string? Description { get; private set; }

    /// <summary>System roles are seeded defaults; they may be assigned but not deleted.</summary>
    public bool IsSystem { get; private set; }
    public int Version { get; private set; }

    public IReadOnlyCollection<RolePermission> Permissions => _permissions.AsReadOnly();

    public static Role Create(Guid organizationId, string name, string? description, IEnumerable<string> permissionCodes) =>
        CreateInternal(organizationId, name, description, permissionCodes, isSystem: false);

    public static Role CreateSystem(Guid organizationId, string name, IEnumerable<string> permissionCodes) =>
        CreateInternal(organizationId, name, name, permissionCodes, isSystem: true);

    public void SetPermissions(IEnumerable<string> permissionCodes)
    {
        _permissions.Clear();
        foreach (var code in permissionCodes.Distinct())
        {
            _permissions.Add(new RolePermission(Id, code));
        }
    }

    private static Role CreateInternal(Guid organizationId, string name, string? description, IEnumerable<string> codes, bool isSystem)
    {
        var role = new Role(Guid.NewGuid(), organizationId, name.Trim(), description?.Trim(), isSystem);
        role.SetPermissions(codes);
        return role;
    }
}
