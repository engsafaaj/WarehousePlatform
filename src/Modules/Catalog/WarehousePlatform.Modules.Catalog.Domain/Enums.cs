namespace WarehousePlatform.Modules.Catalog.Domain;

public enum ItemStatus
{
    Active = 1,
    Blocked = 2,
    Discontinued = 3,
}

public enum BarcodeType
{
    Internal = 1,
    Ean13 = 2,
    Upc = 3,
    Code128 = 4,
    QrCode = 5,
}

public enum ReasonCodeType
{
    Movement = 1,
    Adjustment = 2,
    Scrap = 3,
    Return = 4,
    Putaway = 5,
    Pick = 6,
}
