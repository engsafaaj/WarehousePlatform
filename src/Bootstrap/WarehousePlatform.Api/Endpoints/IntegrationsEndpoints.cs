using Microsoft.EntityFrameworkCore;
using WarehousePlatform.BuildingBlocks.Application;
using WarehousePlatform.BuildingBlocks.Web;
using WarehousePlatform.Persistence;
using WarehousePlatform.Persistence.Integrations;

namespace WarehousePlatform.Api.Endpoints;

internal static class IntegrationsEndpoints
{
    public static void MapIntegrationsEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/integrations/webhooks");

        group.MapGet("/", (WarehouseDbContext db, CancellationToken ct) =>
            db.WebhookSubscriptions.OrderBy(w => w.Url)
                .Select(w => new WebhookResponse(w.Id, w.Url, w.EventTypes, w.IsActive))
                .ToListAsync(ct))
            .RequirePermission(Permissions.IntegrationsWebhookManage);

        group.MapPost("/", async (CreateWebhookRequest request, IntegrationsService svc, CancellationToken ct) =>
        {
            var result = await svc.CreateWebhookAsync(request.Url, request.Secret, request.EventTypes ?? "*", ct);
            return result.IsSuccess
                ? Results.Created($"/api/v1/integrations/webhooks/{result.Value.Id}", new { result.Value.Id })
                : InventoryProblem.From(result.Error);
        }).RequirePermission(Permissions.IntegrationsWebhookManage);

        group.MapDelete("/{id:guid}", async (Guid id, WarehouseDbContext db, CancellationToken ct) =>
        {
            var subscription = await db.WebhookSubscriptions.FirstOrDefaultAsync(w => w.Id == id, ct);
            if (subscription is null)
            {
                return Results.NotFound();
            }

            subscription.SetActive(false);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequirePermission(Permissions.IntegrationsWebhookManage);

        group.MapPost("/{id:guid}/rotate-secret", async (Guid id, RotateSecretRequest request, WarehouseDbContext db, CancellationToken ct) =>
        {
            var subscription = await db.WebhookSubscriptions.FirstOrDefaultAsync(w => w.Id == id, ct);
            if (subscription is null)
            {
                return Results.NotFound();
            }

            subscription.RotateSecret(request.Secret);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequirePermission(Permissions.IntegrationsWebhookManage);

        group.MapGet("/deliveries", (WarehouseDbContext db, CancellationToken ct) =>
            db.WebhookDeliveries.OrderByDescending(d => d.Id).Take(200)
                .Select(d => new DeliveryResponse(d.Id, d.SubscriptionId, d.OutboxMessageId, d.Status.ToString(), d.Attempts, d.ResponseCode))
                .ToListAsync(ct))
            .RequirePermission(Permissions.IntegrationsWebhookManage);

        // Ops/worker trigger: dispatch pending outbox messages (the HTTP send worker is runtime-gated).
        app.MapPost("/api/v1/integrations/outbox/dispatch", async (IntegrationsService svc, CancellationToken ct) =>
            Results.Ok(new { dispatched = await svc.DispatchPendingAsync(ct) }))
            .RequirePermission(Permissions.IntegrationsWebhookManage);
    }
}

internal sealed record CreateWebhookRequest(string Url, string Secret, string? EventTypes);
internal sealed record WebhookResponse(Guid Id, string Url, string EventTypes, bool IsActive);
internal sealed record RotateSecretRequest(string Secret);
internal sealed record DeliveryResponse(Guid Id, Guid SubscriptionId, Guid OutboxMessageId, string Status, int Attempts, int? ResponseCode);
