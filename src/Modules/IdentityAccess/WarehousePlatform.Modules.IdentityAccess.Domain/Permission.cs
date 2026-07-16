namespace WarehousePlatform.Modules.IdentityAccess.Domain;

/// <summary>Global permission catalog entry (not tenant-owned). Seeded from the code catalog.</summary>
public sealed class Permission
{
    private Permission() { Code = null!; Description = null!; } // EF

    public Permission(string code, string description)
    {
        Code = code;
        Description = description;
    }

    public string Code { get; private set; }
    public string Description { get; private set; }
}
