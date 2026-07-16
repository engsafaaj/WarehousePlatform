namespace WarehousePlatform.Modules.Inventory.Domain;

/// <summary>The kind of stock movement recorded by a ledger entry.</summary>
public enum MovementType
{
    Receipt = 1,
    Issue = 2,
    Move = 3,
    Reserve = 4,
    ReleaseReservation = 5,
    ConfirmReservation = 6,
    Block = 7,
    Unblock = 8,
    Quarantine = 9,
    ReleaseQuarantine = 10,
    Adjust = 11,
    Reversal = 12,
}

/// <summary>An inventory status bucket / serial state.</summary>
public enum StockStatus
{
    Available = 1,
    Reserved = 2,
    Blocked = 3,
    Quarantined = 4,
    Damaged = 5,
    InTransit = 6,
    Issued = 7,
}

/// <summary>Lifecycle of a reservation.</summary>
public enum ReservationStatus
{
    Active = 1,
    Confirmed = 2,
    Released = 3,
}
