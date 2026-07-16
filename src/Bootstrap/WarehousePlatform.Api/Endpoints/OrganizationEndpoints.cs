using Microsoft.EntityFrameworkCore;
using WarehousePlatform.BuildingBlocks.Application;
using WarehousePlatform.BuildingBlocks.Web;
using WarehousePlatform.Modules.IdentityAccess.Domain;
using WarehousePlatform.Modules.Organizations.Domain;
using WarehousePlatform.Persistence;

namespace WarehousePlatform.Api.Endpoints;

internal static class OrganizationEndpoints
{
    public static void MapOrganizationEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/organizations");

        group.MapGet("/", (WarehouseDbContext db, CancellationToken ct) =>
            db.Organizations.OrderBy(o => o.Code)
                .Select(o => new OrganizationResponse(o.Id, o.Code, o.Name, o.IsActive))
                .ToListAsync(ct))
            .RequirePermission(Permissions.OrganizationsRead);

        group.MapPost("/", async (CreateOrganizationRequest request, WarehouseDbContext db, CancellationToken ct) =>
        {
            if (await db.Organizations.IgnoreQueryFilters().AnyAsync(o => o.Code == request.Code, ct))
            {
                return Results.Problem(statusCode: StatusCodes.Status409Conflict,
                    title: "An organization with this code already exists.",
                    extensions: new Dictionary<string, object?> { ["code"] = "organization.code_conflict" });
            }

            var organization = Organization.Create(request.Code, request.Name);
            db.Organizations.Add(organization);

            // Seed the default system roles for the new tenant.
            foreach (var (roleName, permissionCodes) in DefaultRoles.Definitions)
            {
                db.Roles.Add(Role.CreateSystem(organization.Id, roleName, permissionCodes));
            }

            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/v1/organizations/{organization.Id}",
                new OrganizationResponse(organization.Id, organization.Code, organization.Name, organization.IsActive));
        })
            .RequirePermission(Permissions.OrganizationsWrite)
            .RequireRateLimiting(WebSecurityExtensions.SensitiveRateLimitPolicy);
    }
}

internal sealed record CreateOrganizationRequest(string Code, string Name);

internal sealed record OrganizationResponse(Guid Id, string Code, string Name, bool IsActive);
