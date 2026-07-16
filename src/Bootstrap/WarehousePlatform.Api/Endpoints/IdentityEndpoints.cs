using Microsoft.EntityFrameworkCore;
using WarehousePlatform.BuildingBlocks.Application;
using WarehousePlatform.BuildingBlocks.Web;
using WarehousePlatform.Modules.IdentityAccess.Domain;
using WarehousePlatform.Persistence;

namespace WarehousePlatform.Api.Endpoints;

internal static class IdentityEndpoints
{
    public static void MapIdentityEndpoints(this IEndpointRouteBuilder app)
    {
        MapUsers(app);
        MapRoles(app);
        MapServiceClients(app);
        MapWarehouseScope(app);
    }

    private static void MapUsers(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/users");

        group.MapGet("/", (WarehouseDbContext db, CancellationToken ct) =>
            db.Users.OrderBy(u => u.DisplayName)
                .Select(u => new UserResponse(u.Id, u.OrganizationId, u.Issuer, u.Subject, u.DisplayName, u.Email, u.IsActive))
                .ToListAsync(ct))
            .RequirePermission(Permissions.UsersRead);

        group.MapGet("/{id:guid}", async (Guid id, WarehouseDbContext db, CancellationToken ct) =>
        {
            var user = await db.Users.Where(u => u.Id == id)
                .Select(u => new UserResponse(u.Id, u.OrganizationId, u.Issuer, u.Subject, u.DisplayName, u.Email, u.IsActive))
                .FirstOrDefaultAsync(ct);
            return user is null ? Results.NotFound() : Results.Ok(user);
        }).RequirePermission(Permissions.UsersRead);

        group.MapPost("/", async (ProvisionUserRequest request, ICurrentUser current, WarehouseDbContext db, CancellationToken ct) =>
        {
            if (current.OrganizationId is not { } organizationId)
            {
                return NoOrganizationContext();
            }

            if (await db.Users.AnyAsync(u => u.Issuer == request.Issuer && u.Subject == request.Subject, ct))
            {
                return Results.Problem(statusCode: StatusCodes.Status409Conflict,
                    title: "A user for this external subject already exists.",
                    extensions: new Dictionary<string, object?> { ["code"] = "user.subject_conflict" });
            }

            var user = User.Provision(organizationId, request.Issuer, request.Subject, request.DisplayName, request.Email);
            db.Users.Add(user);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/v1/users/{user.Id}",
                new UserResponse(user.Id, user.OrganizationId, user.Issuer, user.Subject, user.DisplayName, user.Email, user.IsActive));
        })
            .RequirePermission(Permissions.UsersWrite)
            .RequireRateLimiting(WebSecurityExtensions.SensitiveRateLimitPolicy);

        group.MapPost("/{id:guid}/roles", async (Guid id, AssignRoleRequest request, ICurrentUser current, WarehouseDbContext db, CancellationToken ct) =>
        {
            if (current.OrganizationId is not { } organizationId)
            {
                return NoOrganizationContext();
            }

            if (!await db.Users.AnyAsync(u => u.Id == id, ct))
            {
                return Results.NotFound();
            }

            if (!await db.Roles.AnyAsync(r => r.Id == request.RoleId, ct))
            {
                return Results.Problem(statusCode: StatusCodes.Status400BadRequest,
                    title: "Role not found in this organization.",
                    extensions: new Dictionary<string, object?> { ["code"] = "role.not_found" });
            }

            if (!await db.UserRoles.AnyAsync(ur => ur.UserId == id && ur.RoleId == request.RoleId, ct))
            {
                db.UserRoles.Add(new UserRole(organizationId, id, request.RoleId));
                await db.SaveChangesAsync(ct);
            }

            return Results.NoContent();
        }).RequirePermission(Permissions.UsersWrite);

        group.MapPut("/{id:guid}/warehouse-access", async (Guid id, WarehouseAccessRequest request, ICurrentUser current, WarehouseDbContext db, CancellationToken ct) =>
        {
            if (current.OrganizationId is not { } organizationId)
            {
                return NoOrganizationContext();
            }

            if (!await db.Users.AnyAsync(u => u.Id == id, ct))
            {
                return Results.NotFound();
            }

            var existing = await db.UserWarehouseAccess.Where(a => a.UserId == id).ToListAsync(ct);
            db.UserWarehouseAccess.RemoveRange(existing);
            foreach (var warehouseId in request.WarehouseIds.Distinct())
            {
                db.UserWarehouseAccess.Add(new UserWarehouseAccess(organizationId, id, warehouseId));
            }

            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequirePermission(Permissions.WarehouseAccessWrite);
    }

    private static void MapRoles(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/roles");

        group.MapGet("/", (WarehouseDbContext db, CancellationToken ct) =>
            db.Roles.OrderBy(r => r.Name)
                .Select(r => new RoleResponse(r.Id, r.OrganizationId, r.Name, r.Description, r.IsSystem,
                    r.Permissions.Select(p => p.PermissionCode).ToArray()))
                .ToListAsync(ct))
            .RequirePermission(Permissions.RolesRead);

        group.MapPost("/", async (CreateRoleRequest request, ICurrentUser current, WarehouseDbContext db, CancellationToken ct) =>
        {
            if (current.OrganizationId is not { } organizationId)
            {
                return NoOrganizationContext();
            }

            var validCodes = await db.Permissions.Select(p => p.Code).ToListAsync(ct);
            var unknown = request.PermissionCodes.Except(validCodes).ToList();
            if (unknown.Count > 0)
            {
                return Results.Problem(statusCode: StatusCodes.Status400BadRequest,
                    title: $"Unknown permission codes: {string.Join(", ", unknown)}.",
                    extensions: new Dictionary<string, object?> { ["code"] = "role.unknown_permissions" });
            }

            var role = Role.Create(organizationId, request.Name, request.Description, request.PermissionCodes);
            db.Roles.Add(role);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/v1/roles/{role.Id}",
                new RoleResponse(role.Id, role.OrganizationId, role.Name, role.Description, role.IsSystem,
                    role.Permissions.Select(p => p.PermissionCode).ToArray()));
        })
            .RequirePermission(Permissions.RolesWrite)
            .RequireRateLimiting(WebSecurityExtensions.SensitiveRateLimitPolicy);
    }

    private static void MapServiceClients(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/service-clients");

        group.MapGet("/", (WarehouseDbContext db, CancellationToken ct) =>
            db.ServiceClients.OrderBy(s => s.ClientId)
                .Select(s => new ServiceClientResponse(s.Id, s.OrganizationId, s.ClientId, s.DisplayName, s.IsActive,
                    s.Permissions.Select(p => p.PermissionCode).ToArray()))
                .ToListAsync(ct))
            .RequirePermission(Permissions.ServiceClientsRead);

        group.MapPost("/", async (CreateServiceClientRequest request, ICurrentUser current, WarehouseDbContext db, CancellationToken ct) =>
        {
            if (current.OrganizationId is not { } organizationId)
            {
                return NoOrganizationContext();
            }

            var client = ServiceClient.Create(organizationId, request.ClientId, request.DisplayName, request.PermissionCodes);
            db.ServiceClients.Add(client);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/v1/service-clients/{client.Id}",
                new ServiceClientResponse(client.Id, client.OrganizationId, client.ClientId, client.DisplayName, client.IsActive,
                    client.Permissions.Select(p => p.PermissionCode).ToArray()));
        })
            .RequirePermission(Permissions.ServiceClientsWrite)
            .RequireRateLimiting(WebSecurityExtensions.SensitiveRateLimitPolicy);
    }

    private static void MapWarehouseScope(IEndpointRouteBuilder app)
    {
        // Object/warehouse-level authorization demonstrator. Real warehouse operations (PHASE-03+)
        // reuse ICurrentUser.CanAccessWarehouse to gate access to a specific warehouse's data.
        app.MapGet("/api/v1/warehouses/{warehouseId:guid}/access-check",
            (Guid warehouseId, ICurrentUser current) =>
                current.CanAccessWarehouse(warehouseId)
                    ? Results.Ok(new WarehouseAccessCheckResponse(warehouseId, true))
                    : Results.Forbid())
            .RequireAuthorization();
    }

    private static IResult NoOrganizationContext() =>
        Results.Problem(statusCode: StatusCodes.Status400BadRequest,
            title: "The request has no organization context.",
            extensions: new Dictionary<string, object?> { ["code"] = "no_organization_context" });
}

internal sealed record ProvisionUserRequest(string Issuer, string Subject, string DisplayName, string? Email);
internal sealed record UserResponse(Guid Id, Guid OrganizationId, string Issuer, string Subject, string DisplayName, string? Email, bool IsActive);
internal sealed record AssignRoleRequest(Guid RoleId);
internal sealed record WarehouseAccessRequest(IReadOnlyList<Guid> WarehouseIds);
internal sealed record CreateRoleRequest(string Name, string? Description, IReadOnlyList<string> PermissionCodes);
internal sealed record RoleResponse(Guid Id, Guid OrganizationId, string Name, string? Description, bool IsSystem, string[] Permissions);
internal sealed record CreateServiceClientRequest(string ClientId, string DisplayName, IReadOnlyList<string> PermissionCodes);
internal sealed record ServiceClientResponse(Guid Id, Guid OrganizationId, string ClientId, string DisplayName, bool IsActive, string[] Permissions);
internal sealed record WarehouseAccessCheckResponse(Guid WarehouseId, bool HasAccess);
