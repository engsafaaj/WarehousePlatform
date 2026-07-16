using WarehousePlatform.BuildingBlocks.Domain;

namespace WarehousePlatform.Modules.IdentityAccess.Domain;

/// <summary>
/// A local record of an external OIDC principal within one organization. Never stores a password —
/// authentication is delegated to the external IdP; this maps (issuer, subject) to a tenant + roles.
/// </summary>
public sealed class User : AggregateRoot<Guid>, ITenantOwned, IAuditable, IConcurrencyVersioned
{
    private User() : base(default!) { Issuer = null!; Subject = null!; DisplayName = null!; } // EF

    private User(Guid id, Guid organizationId, string issuer, string subject, string displayName, string? email)
        : base(id)
    {
        OrganizationId = organizationId;
        Issuer = issuer;
        Subject = subject;
        DisplayName = displayName;
        Email = email;
        IsActive = true;
    }

    public Guid OrganizationId { get; private set; }
    public string Issuer { get; private set; }
    public string Subject { get; private set; }
    public string DisplayName { get; private set; }
    public string? Email { get; private set; }
    public bool IsActive { get; private set; }
    public int Version { get; private set; }

    public static User Provision(Guid organizationId, string issuer, string subject, string displayName, string? email) =>
        new(Guid.NewGuid(), organizationId, issuer.Trim(), subject.Trim(), displayName.Trim(), email?.Trim());

    public void SetActive(bool active) => IsActive = active;

    public void Rename(string displayName) => DisplayName = displayName.Trim();
}
