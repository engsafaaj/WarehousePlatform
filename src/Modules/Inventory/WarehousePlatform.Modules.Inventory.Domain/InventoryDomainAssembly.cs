namespace WarehousePlatform.Modules.Inventory.Domain;

/// <summary>
/// Assembly marker for the Inventory domain. Real aggregates (the inventory ledger, stock balance)
/// arrive in PHASE-04 — this module is intentionally empty of logic now and exists to establish
/// the module project shape and to anchor architecture tests.
/// </summary>
public sealed class InventoryDomainAssembly;
