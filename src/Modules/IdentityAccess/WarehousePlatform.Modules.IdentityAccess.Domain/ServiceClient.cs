using WarehousePlatform.BuildingBlocks.Domain;

namespace WarehousePlatform.Modules.IdentityAccess.Domain;

/// <summary>
/// A server-to-server identity authenticating via OAuth2 client-credentials at the external IdP.
/// Carries its own permission set and organization. The actual secret lives in the IdP/secret store;
/// only a reference is kept here — never the secret itself.
/// </summary>
public sealed class ServiceClient : AggregateRoot<Guid>, ITenantOwned, IAuditable, IConcurrencyVersioned
{
    private readonly List<ServiceClientPermission> _permissions = [];

    private ServiceClient() : base(default!) { ClientId = null!; DisplayName = null!; } // EF

    private ServiceClient(Guid id, Guid organizationId, string clientId, string displayName, string? secretRef) : base(id)
    {
        OrganizationId = organizationId;
        ClientId = clientId;
        DisplayName = displayName;
        SecretRef = secretRef;
        IsActive = true;
    }

    public Guid OrganizationId { get; private set; }
    public string ClientId { get; private set; }
    public string DisplayName { get; private set; }

    /// <summary>Opaque reference to the secret in the IdP/vault. Never the secret value.</summary>
    public string? SecretRef { get; private set; }
    public bool IsActive { get; private set; }
    public int Version { get; private set; }

    public IReadOnlyCollection<ServiceClientPermission> Permissions => _permissions.AsReadOnly();

    public static ServiceClient Create(Guid organizationId, string clientId, string displayName, IEnumerable<string> permissionCodes)
    {
        var client = new ServiceClient(Guid.NewGuid(), organizationId, clientId.Trim(), displayName.Trim(), secretRef: null);
        client.SetPermissions(permissionCodes);
        return client;
    }

    public void SetPermissions(IEnumerable<string> permissionCodes)
    {
        _permissions.Clear();
        foreach (var code in permissionCodes.Distinct())
        {
            _permissions.Add(new ServiceClientPermission(Id, code));
        }
    }

    /// <summary>Records that the secret was rotated in the IdP; stores only the new reference.</summary>
    public void RotateSecretRef(string secretRef) => SecretRef = secretRef;
}

/// <summary>Join row: a permission code granted to a service client. Keyed by (ServiceClientId, PermissionCode).</summary>
public sealed class ServiceClientPermission
{
    private ServiceClientPermission() { PermissionCode = null!; } // EF

    internal ServiceClientPermission(Guid serviceClientId, string permissionCode)
    {
        ServiceClientId = serviceClientId;
        PermissionCode = permissionCode;
    }

    public Guid ServiceClientId { get; private set; }
    public string PermissionCode { get; private set; }
}
