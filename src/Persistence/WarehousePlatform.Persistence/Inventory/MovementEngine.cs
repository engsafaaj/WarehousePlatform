using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WarehousePlatform.BuildingBlocks.Application;
using WarehousePlatform.BuildingBlocks.Domain;
using WarehousePlatform.Modules.Catalog.Domain;
using WarehousePlatform.Modules.Inventory.Domain;

namespace WarehousePlatform.Persistence.Inventory;

/// <summary>
/// The single entry point for every stock change. Appends immutable ledger entries and maintains the
/// stock-balance projection atomically, with idempotency and optimistic concurrency. Negative stock is
/// forbidden by default. See ADR-0008.
/// </summary>
public sealed class MovementEngine(WarehouseDbContext db, ICurrentUser currentUser, IClock clock)
{
    private const bool AllowNegative = false;

    public async Task<Result<MovementResult>> PostMovementAsync(PostMovementCommand command, CancellationToken ct)
    {
        if (currentUser.OrganizationId is not { } org)
        {
            return Result.Failure<MovementResult>(new Error("no_organization_context", "No organization context."));
        }

        var replay = await TryReplayAsync<MovementResult>(org, "movement", command.IdempotencyKey, Hash(command), ct);
        if (replay is not null)
        {
            return replay;
        }

        var item = await db.Items.FirstOrDefaultAsync(i => i.Id == command.ItemId, ct);
        if (item is null)
        {
            return Result.Failure<MovementResult>(new Error("inventory.item_not_found", "Item not found."));
        }

        if (command.Quantity <= 0)
        {
            return Result.Failure<MovementResult>(new Error("inventory.quantity_invalid", "Quantity must be greater than zero."));
        }

        var prepared = await PrepareTrackingAsync(item, command, ct);
        if (prepared.IsFailure)
        {
            return Result.Failure<MovementResult>(prepared.Error);
        }

        var (lotId, serial) = prepared.Value;
        var transactions = new List<InventoryTransaction>();
        var balances = new List<StockBalance>();

        var applied = await ApplyMovementAsync(org, item, command, lotId, serial, transactions, balances, ct);
        if (applied.IsFailure)
        {
            return Result.Failure<MovementResult>(applied.Error);
        }

        db.InventoryTransactions.AddRange(transactions);

        var result = new MovementResult(
            transactions.Select(t => t.Id).ToList(),
            balances.Select(ToSnapshot).ToList());

        StoreIdempotency(org, "movement", command.IdempotencyKey, Hash(command), result);
        return await CommitAsync(org, "movement", command.IdempotencyKey, result, ct);
    }

    private async Task<Result> ApplyMovementAsync(
        Guid org, Item item, PostMovementCommand command, Guid? lotId, SerialUnit? serial,
        List<InventoryTransaction> transactions, List<StockBalance> balances, CancellationToken ct)
    {
        var serialId = serial?.Id;
        switch (command.MovementType)
        {
            case MovementType.Receipt:
            {
                var location = Require(command.ToLocationId, "destination location");
                if (location is null)
                {
                    return LocationRequired();
                }

                if (serial is not null)
                {
                    serial.SetStatus(StockStatus.Available);
                    serial.MoveTo(location.Value);
                }

                var balance = await GetOrCreateBalanceAsync(org, command.WarehouseId, item.Id, location.Value, lotId, serialId, ct);
                balance.Receive(command.Quantity);
                balances.Add(balance);
                transactions.Add(BuildTransaction(org, command, item.Id, null, location, lotId, serialId, StockStatus.Available));
                return Result.Success();
            }

            case MovementType.Issue:
            case MovementType.ConfirmReservation when false: // confirm handled separately
            {
                var location = Require(command.FromLocationId, "source location");
                if (location is null)
                {
                    return LocationRequired();
                }

                var balance = await GetBalanceAsync(org, command.WarehouseId, item.Id, location.Value, lotId, serialId, ct);
                if (balance is null)
                {
                    return NoStock();
                }

                var issue = balance.Issue(command.Quantity, command.AllowNegative);
                if (issue.IsFailure)
                {
                    return issue;
                }

                if (serial is not null)
                {
                    var serialIssue = serial.Issue();
                    if (serialIssue.IsFailure)
                    {
                        return serialIssue;
                    }
                }

                balances.Add(balance);
                transactions.Add(BuildTransaction(org, command, item.Id, location, null, lotId, serialId, StockStatus.Issued));
                return Result.Success();
            }

            case MovementType.Move:
            {
                var from = Require(command.FromLocationId, "source location");
                var to = Require(command.ToLocationId, "destination location");
                if (from is null || to is null)
                {
                    return LocationRequired();
                }

                var fromBalance = await GetBalanceAsync(org, command.WarehouseId, item.Id, from.Value, lotId, serialId, ct);
                if (fromBalance is null)
                {
                    return NoStock();
                }

                var issue = fromBalance.Issue(command.Quantity, command.AllowNegative);
                if (issue.IsFailure)
                {
                    return issue;
                }

                var toBalance = await GetOrCreateBalanceAsync(org, command.WarehouseId, item.Id, to.Value, lotId, serialId, ct);
                toBalance.Receive(command.Quantity);
                serial?.MoveTo(to.Value);

                balances.Add(fromBalance);
                balances.Add(toBalance);
                transactions.Add(BuildTransaction(org, command, item.Id, from, to, lotId, serialId, null));
                return Result.Success();
            }

            case MovementType.Adjust:
            {
                var location = Require(command.ToLocationId ?? command.FromLocationId, "location");
                if (location is null)
                {
                    return LocationRequired();
                }

                var balance = await GetOrCreateBalanceAsync(org, command.WarehouseId, item.Id, location.Value, lotId, serialId, ct);
                var adjust = balance.Adjust(command.Quantity, command.AllowNegative);
                if (adjust.IsFailure)
                {
                    return adjust;
                }

                balances.Add(balance);
                transactions.Add(BuildTransaction(org, command, item.Id, null, location, lotId, serialId, null));
                return Result.Success();
            }

            case MovementType.Block:
            case MovementType.Unblock:
            case MovementType.Quarantine:
            case MovementType.ReleaseQuarantine:
                return await ApplyStatusShiftAsync(org, command, item.Id, lotId, serialId, balances, transactions, ct);

            default:
                return Result.Failure(new Error("inventory.movement_unsupported", $"Movement type {command.MovementType} is not posted directly."));
        }
    }

    private async Task<Result> ApplyStatusShiftAsync(
        Guid org, PostMovementCommand command, Guid itemId, Guid? lotId, Guid? serialId,
        List<StockBalance> balances, List<InventoryTransaction> transactions, CancellationToken ct)
    {
        var location = Require(command.ToLocationId ?? command.FromLocationId, "location");
        if (location is null)
        {
            return LocationRequired();
        }

        var balance = await GetBalanceAsync(org, command.WarehouseId, itemId, location.Value, lotId, serialId, ct);
        if (balance is null)
        {
            return NoStock();
        }

        var (result, from, to) = command.MovementType switch
        {
            MovementType.Block => (balance.Block(command.Quantity), StockStatus.Available, StockStatus.Blocked),
            MovementType.Unblock => (balance.Unblock(command.Quantity), StockStatus.Blocked, StockStatus.Available),
            MovementType.Quarantine => (balance.Quarantine(command.Quantity), StockStatus.Available, StockStatus.Quarantined),
            _ => (balance.ReleaseQuarantine(command.Quantity), StockStatus.Quarantined, StockStatus.Available),
        };

        if (result.IsFailure)
        {
            return result;
        }

        balances.Add(balance);
        var txn = BuildTransaction(org, command, itemId, location, location, lotId, serialId, to);
        transactions.Add(txn);
        return Result.Success();
    }

    // ---- Reservations ----

    public async Task<Result<ReservationResult>> ReserveAsync(ReserveCommand command, CancellationToken ct)
    {
        if (currentUser.OrganizationId is not { } org)
        {
            return Result.Failure<ReservationResult>(new Error("no_organization_context", "No organization context."));
        }

        var replay = await TryReplayAsync<ReservationResult>(org, "reservation", command.IdempotencyKey, Hash(command), ct);
        if (replay is not null)
        {
            return replay;
        }

        var item = await db.Items.FirstOrDefaultAsync(i => i.Id == command.ItemId, ct);
        if (item is null)
        {
            return Result.Failure<ReservationResult>(new Error("inventory.item_not_found", "Item not found."));
        }

        Guid? lotId = null;
        if (command.LotNumber is not null)
        {
            var lot = await db.Lots.FirstOrDefaultAsync(l => l.ItemId == item.Id && l.LotNumber == command.LotNumber.Trim(), ct);
            lotId = lot?.Id;
        }

        var balance = await GetBalanceAsync(org, command.WarehouseId, item.Id, command.LocationId, lotId, null, ct);
        if (balance is null)
        {
            return Result.Failure<ReservationResult>(new Error("inventory.insufficient_stock", "No available stock to reserve."));
        }

        var reserve = balance.Reserve(command.Quantity);
        if (reserve.IsFailure)
        {
            return Result.Failure<ReservationResult>(reserve.Error);
        }

        var reservation = Reservation.Create(org, command.WarehouseId, item.Id, command.LocationId, lotId, null, command.Quantity, command.DocumentRef);
        db.Reservations.Add(reservation);
        db.InventoryTransactions.Add(InventoryTransaction.Post(
            org, command.WarehouseId, item.Id, command.LocationId, command.LocationId, lotId, null,
            MovementType.Reserve, StockStatus.Available, StockStatus.Reserved, command.Quantity, null, null,
            "Reservation", reservation.Id, null, command.IdempotencyKey, currentUser.CorrelationId,
            clock.UtcNow, clock.UtcNow, currentUser.Subject ?? "system"));

        var result = new ReservationResult(reservation.Id, ToSnapshot(balance));
        StoreIdempotency(org, "reservation", command.IdempotencyKey, Hash(command), result);
        return await CommitAsync(org, "reservation", command.IdempotencyKey, result, ct);
    }

    public async Task<Result<ReservationResult>> ReleaseReservationAsync(Guid reservationId, CancellationToken ct) =>
        await ChangeReservationAsync(reservationId, release: true, ct);

    public async Task<Result<ReservationResult>> ConfirmReservationAsync(Guid reservationId, CancellationToken ct) =>
        await ChangeReservationAsync(reservationId, release: false, ct);

    private async Task<Result<ReservationResult>> ChangeReservationAsync(Guid reservationId, bool release, CancellationToken ct)
    {
        if (currentUser.OrganizationId is not { } org)
        {
            return Result.Failure<ReservationResult>(new Error("no_organization_context", "No organization context."));
        }

        var reservation = await db.Reservations.FirstOrDefaultAsync(r => r.Id == reservationId, ct);
        if (reservation is null)
        {
            return Result.Failure<ReservationResult>(new Error("inventory.reservation_not_found", "Reservation not found."));
        }

        var balance = await GetBalanceAsync(org, reservation.WarehouseId, reservation.ItemId, reservation.LocationId, reservation.LotId, null, ct);
        if (balance is null)
        {
            return Result.Failure<ReservationResult>(new Error("inventory.reservation_balance_missing", "Reservation balance missing."));
        }

        var lifecycle = release ? reservation.Release() : reservation.Confirm();
        if (lifecycle.IsFailure)
        {
            return Result.Failure<ReservationResult>(lifecycle.Error);
        }

        var balanceChange = release ? balance.ReleaseReservation(reservation.Quantity) : balance.ConfirmReservation(reservation.Quantity);
        if (balanceChange.IsFailure)
        {
            return Result.Failure<ReservationResult>(balanceChange.Error);
        }

        db.InventoryTransactions.Add(InventoryTransaction.Post(
            org, reservation.WarehouseId, reservation.ItemId, reservation.LocationId, release ? reservation.LocationId : null,
            reservation.LotId, null, release ? MovementType.ReleaseReservation : MovementType.ConfirmReservation,
            StockStatus.Reserved, release ? StockStatus.Available : StockStatus.Issued, reservation.Quantity, null, null,
            "Reservation", reservation.Id, null, null, currentUser.CorrelationId,
            clock.UtcNow, clock.UtcNow, currentUser.Subject ?? "system"));

        var result = new ReservationResult(reservation.Id, ToSnapshot(balance));
        return await CommitAsync(org, "reservation-change", null, result, ct);
    }

    // ---- FEFO selection (earliest expiry first) ----

    /// <summary>Selects lot allocations to satisfy a quantity, earliest expiry first (nulls last).</summary>
    public async Task<IReadOnlyList<(Guid LotId, Guid LocationId, decimal Quantity)>> SelectFefoAsync(
        Guid warehouseId, Guid itemId, decimal requiredQuantity, CancellationToken ct)
    {
        var candidates = await (
            from balance in db.StockBalances
            join lot in db.Lots on balance.LotId equals lot.Id
            where balance.WarehouseId == warehouseId && balance.ItemId == itemId && balance.Available > 0
            orderby lot.ExpiryDate == null, lot.ExpiryDate
            select new { LotId = lot.Id, balance.LocationId, balance.Available })
            .ToListAsync(ct);

        var allocations = new List<(Guid, Guid, decimal)>();
        var remaining = requiredQuantity;
        foreach (var candidate in candidates)
        {
            if (remaining <= 0)
            {
                break;
            }

            var take = Math.Min(remaining, candidate.Available);
            allocations.Add((candidate.LotId, candidate.LocationId, take));
            remaining -= take;
        }

        return allocations;
    }

    // ---- Reversal ----

    public async Task<Result<MovementResult>> ReverseAsync(Guid transactionId, Guid? reasonCodeId, string? idempotencyKey, CancellationToken ct)
    {
        if (currentUser.OrganizationId is not { } org)
        {
            return Result.Failure<MovementResult>(new Error("no_organization_context", "No organization context."));
        }

        var replay = await TryReplayAsync<MovementResult>(org, "reversal", idempotencyKey, transactionId.ToString(), ct);
        if (replay is not null)
        {
            return replay;
        }

        var original = await db.InventoryTransactions.FirstOrDefaultAsync(t => t.Id == transactionId, ct);
        if (original is null)
        {
            return Result.Failure<MovementResult>(new Error("inventory.transaction_not_found", "Transaction not found."));
        }

        if (await db.InventoryTransactions.AnyAsync(t => t.ReversesTransactionId == transactionId, ct))
        {
            return Result.Failure<MovementResult>(new Error("inventory.already_reversed", "Transaction is already reversed."));
        }

        var balances = new List<StockBalance>();
        var reverse = await ReverseBalanceEffectAsync(org, original, balances, ct);
        if (reverse.IsFailure)
        {
            return Result.Failure<MovementResult>(reverse.Error);
        }

        var compensating = InventoryTransaction.Post(
            org, original.WarehouseId, original.ItemId, original.ToLocationId, original.FromLocationId,
            original.LotId, original.SerialId, MovementType.Reversal, original.StatusTo, original.StatusFrom,
            original.Quantity, original.UnitCost, reasonCodeId, original.DocumentType, original.DocumentId,
            transactionId, idempotencyKey, currentUser.CorrelationId, clock.UtcNow, clock.UtcNow, currentUser.Subject ?? "system");
        db.InventoryTransactions.Add(compensating);

        var result = new MovementResult([compensating.Id], balances.Select(ToSnapshot).ToList());
        StoreIdempotency(org, "reversal", idempotencyKey, transactionId.ToString(), result);
        return await CommitAsync(org, "reversal", idempotencyKey, result, ct);
    }

    private async Task<Result> ReverseBalanceEffectAsync(Guid org, InventoryTransaction original, List<StockBalance> balances, CancellationToken ct)
    {
        // Undo the original effect: receipts are issued back, issues are received back, etc.
        switch (original.MovementType)
        {
            case MovementType.Receipt:
            {
                var balance = await GetBalanceAsync(org, original.WarehouseId, original.ItemId, original.ToLocationId!.Value, original.LotId, original.SerialId, ct);
                if (balance is null || balance.Issue(original.Quantity, AllowNegative).IsFailure)
                {
                    return Result.Failure(new Error("inventory.reversal_insufficient", "Cannot reverse: stock already moved."));
                }

                balances.Add(balance);
                return Result.Success();
            }

            case MovementType.Issue:
            {
                var balance = await GetOrCreateBalanceAsync(org, original.WarehouseId, original.ItemId, original.FromLocationId!.Value, original.LotId, original.SerialId, ct);
                balance.Receive(original.Quantity);
                balances.Add(balance);
                return Result.Success();
            }

            case MovementType.Adjust:
            {
                var balance = await GetOrCreateBalanceAsync(org, original.WarehouseId, original.ItemId, original.ToLocationId!.Value, original.LotId, original.SerialId, ct);
                var adjust = balance.Adjust(-original.Quantity, AllowNegative);
                if (adjust.IsFailure)
                {
                    return adjust;
                }

                balances.Add(balance);
                return Result.Success();
            }

            case MovementType.Quarantine:
            case MovementType.Block:
            {
                var balance = await GetBalanceAsync(org, original.WarehouseId, original.ItemId, original.ToLocationId!.Value, original.LotId, original.SerialId, ct);
                var release = balance is null
                    ? Result.Failure(new Error("inventory.reversal_insufficient", "Cannot reverse: balance missing."))
                    : original.MovementType == MovementType.Quarantine ? balance.ReleaseQuarantine(original.Quantity) : balance.Unblock(original.Quantity);
                if (release.IsFailure)
                {
                    return release;
                }

                balances.Add(balance!);
                return Result.Success();
            }

            case MovementType.Move:
            {
                var toBalance = await GetBalanceAsync(org, original.WarehouseId, original.ItemId, original.ToLocationId!.Value, original.LotId, original.SerialId, ct);
                if (toBalance is null || toBalance.Issue(original.Quantity, AllowNegative).IsFailure)
                {
                    return Result.Failure(new Error("inventory.reversal_insufficient", "Cannot reverse move: stock already moved."));
                }

                var fromBalance = await GetOrCreateBalanceAsync(org, original.WarehouseId, original.ItemId, original.FromLocationId!.Value, original.LotId, original.SerialId, ct);
                fromBalance.Receive(original.Quantity);
                balances.Add(toBalance);
                balances.Add(fromBalance);
                return Result.Success();
            }

            default:
                return Result.Failure(new Error("inventory.reversal_unsupported", $"Reversal of {original.MovementType} is not supported."));
        }
    }

    // ---- Helpers ----

    private async Task<Result<(Guid? LotId, SerialUnit? Serial)>> PrepareTrackingAsync(Item item, PostMovementCommand command, CancellationToken ct)
    {
        Guid? lotId = null;
        if (item.LotTracked)
        {
            if (string.IsNullOrWhiteSpace(command.LotNumber))
            {
                return Result.Failure<(Guid?, SerialUnit?)>(new Error("inventory.lot_required", "A lot number is required for a lot-tracked item."));
            }

            var lot = await db.Lots.FirstOrDefaultAsync(l => l.ItemId == item.Id && l.LotNumber == command.LotNumber.Trim(), ct);
            if (lot is null)
            {
                lot = Lot.Create(item.OrganizationId, item.Id, command.LotNumber, command.LotExpiry, null, null);
                db.Lots.Add(lot);
            }

            lotId = lot.Id;
        }

        SerialUnit? serial = null;
        if (item.SerialTracked)
        {
            if (string.IsNullOrWhiteSpace(command.SerialNumber))
            {
                return Result.Failure<(Guid?, SerialUnit?)>(new Error("inventory.serial_required", "A serial number is required for a serial-tracked item."));
            }

            if (command.Quantity != 1)
            {
                return Result.Failure<(Guid?, SerialUnit?)>(new Error("inventory.serial_quantity", "Serial-tracked movements move exactly one unit."));
            }

            var existing = await db.SerialUnits.FirstOrDefaultAsync(s => s.ItemId == item.Id && s.SerialNumber == command.SerialNumber.Trim(), ct);
            if (command.MovementType == MovementType.Receipt)
            {
                var received = SerialUnit.Receive(existing, item.OrganizationId, item.Id, command.SerialNumber, command.ToLocationId ?? Guid.Empty, lotId);
                if (received.IsFailure)
                {
                    return Result.Failure<(Guid?, SerialUnit?)>(received.Error);
                }

                serial = received.Value;
                if (existing is null)
                {
                    db.SerialUnits.Add(serial);
                }
            }
            else
            {
                if (existing is null)
                {
                    return Result.Failure<(Guid?, SerialUnit?)>(new Error("inventory.serial_not_found", "Serial not found."));
                }

                serial = existing;
            }
        }

        return Result.Success<(Guid?, SerialUnit?)>((lotId, serial));
    }

    private InventoryTransaction BuildTransaction(
        Guid org, PostMovementCommand command, Guid itemId, Guid? fromLocation, Guid? toLocation,
        Guid? lotId, Guid? serialId, StockStatus? statusTo) =>
        InventoryTransaction.Post(
            org, command.WarehouseId, itemId, fromLocation, toLocation, lotId, serialId,
            command.MovementType, null, statusTo, command.Quantity, command.UnitCost, command.ReasonCodeId,
            command.DocumentType, command.DocumentId, null, command.IdempotencyKey, currentUser.CorrelationId,
            clock.UtcNow, clock.UtcNow, currentUser.Subject ?? "system");

    private async Task<StockBalance> GetOrCreateBalanceAsync(Guid org, Guid warehouseId, Guid itemId, Guid locationId, Guid? lotId, Guid? serialId, CancellationToken ct)
    {
        var balance = await GetBalanceAsync(org, warehouseId, itemId, locationId, lotId, serialId, ct);
        if (balance is null)
        {
            balance = StockBalance.CreateEmpty(org, warehouseId, itemId, locationId, lotId, serialId);
            db.StockBalances.Add(balance);
        }

        return balance;
    }

    private Task<StockBalance?> GetBalanceAsync(Guid org, Guid warehouseId, Guid itemId, Guid locationId, Guid? lotId, Guid? serialId, CancellationToken ct) =>
        db.StockBalances.FirstOrDefaultAsync(b =>
            b.WarehouseId == warehouseId && b.ItemId == itemId && b.LocationId == locationId
            && b.LotId == lotId && b.SerialId == serialId, ct);

    private async Task<Result<T>?> TryReplayAsync<T>(Guid org, string operation, string? key, string requestHash, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return null;
        }

        var record = await db.IdempotencyRecords.FirstOrDefaultAsync(r => r.Operation == operation && r.Key == key, ct);
        if (record is null)
        {
            return null;
        }

        if (record.RequestHash != requestHash)
        {
            return Result.Failure<T>(new Error("inventory.idempotency_conflict", "Idempotency key reused with a different request."));
        }

        return Result.Success(JsonSerializer.Deserialize<T>(record.ResponseSnapshot)!);
    }

    private void StoreIdempotency<T>(Guid org, string operation, string? key, string requestHash, T result)
    {
        if (!string.IsNullOrWhiteSpace(key))
        {
            db.IdempotencyRecords.Add(IdempotencyRecord.Create(org, key, operation, requestHash, JsonSerializer.Serialize(result), clock.UtcNow));
        }
    }

    private async Task<Result<T>> CommitAsync<T>(Guid org, string operation, string? key, T result, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return Result.Success(result);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result.Failure<T>(new Error("inventory.concurrency_conflict", "The stock changed concurrently; retry the operation."));
        }
        catch (DbUpdateException ex) when (ex.InnerException?.Message.Contains("ck_stock_balances_non_negative", StringComparison.Ordinal) == true)
        {
            // The per-warehouse allow-negative policy is honoured by the balance logic, but the PHASE-04
            // DB floor forbids persisting a negative balance. Relaxing that floor is deferred (KI-005 / ADR-0010).
            return Result.Failure<T>(new Error("inventory.negative_stock_forbidden", "This movement would drive stock negative, which the ledger currently forbids."));
        }
    }

    private static BalanceSnapshot ToSnapshot(StockBalance b) =>
        new(b.Id, b.WarehouseId, b.ItemId, b.LocationId, b.LotId, b.SerialId,
            b.OnHand, b.Available, b.Reserved, b.Blocked, b.Quarantined, b.Version);

    private static Guid? Require(Guid? value, string _) => value;

    private static Result LocationRequired() => Result.Failure(new Error("inventory.location_required", "A location is required for this movement."));

    private static Result NoStock() => Result.Failure(new Error("inventory.insufficient_stock", "No stock at the specified location."));

    private static string Hash(object command)
    {
        var json = JsonSerializer.Serialize(command);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
    }
}
