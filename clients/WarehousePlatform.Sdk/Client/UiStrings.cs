using System.Globalization;

namespace WarehousePlatform.Sdk.Client;

/// <summary>
/// Bilingual (English / Arabic) UI strings shared by every prototype, so the AR/EN + LTR/RTL wording
/// is defined once rather than three times. UI labels only — no business logic. <see cref="IsRtl"/>
/// tells a client to flip layout direction.
/// </summary>
public static class UiStrings
{
    public const string English = "en";
    public const string Arabic = "ar";

    /// <summary>True when the culture reads right-to-left (Arabic).</summary>
    public static bool IsRtl(string culture) =>
        culture.StartsWith(Arabic, StringComparison.OrdinalIgnoreCase);

    /// <summary>Look up a label for a culture, falling back to English then the key itself.</summary>
    public static string Get(string key, string culture)
    {
        var table = IsRtl(culture) ? Ar : En;
        return table.TryGetValue(key, out var v) ? v
            : En.TryGetValue(key, out var e) ? e : key;
    }

    /// <summary>Convenience overload using the current UI culture.</summary>
    public static string Get(string key) => Get(key, CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);

    private static readonly Dictionary<string, string> En = new(StringComparer.Ordinal)
    {
        ["AppTitle"] = "Warehouse Platform",
        ["Dashboard"] = "Dashboard",
        ["Items"] = "Items",
        ["Stock"] = "Stock",
        ["Warehouses"] = "Warehouses",
        ["Receive"] = "Receive",
        ["SignIn"] = "Sign in",
        ["SignOut"] = "Sign out",
        ["Username"] = "Username",
        ["Password"] = "Password",
        ["LoginFailed"] = "Invalid username or password.",
        ["Search"] = "Search",
        ["Sku"] = "SKU",
        ["Name"] = "Name",
        ["Status"] = "Status",
        ["OnHand"] = "On hand",
        ["Available"] = "Available",
        ["Reserved"] = "Reserved",
        ["Quarantined"] = "Quarantined",
        ["Blocked"] = "Blocked",
        ["TotalOnHand"] = "Total on hand",
        ["LedgerEntries"] = "Ledger entries",
        ["BelowMin"] = "Items below min",
        ["Warehouse"] = "Warehouse",
        ["Item"] = "Item",
        ["Quantity"] = "Quantity",
        ["Location"] = "Location",
        ["Submit"] = "Submit",
        ["Language"] = "العربية",
        ["Connected"] = "Connected",
        ["Disconnected"] = "Offline",
        ["SessionExpired"] = "Your session expired. Please sign in again.",
        ["NotAuthorized"] = "You are not authorized for this action.",
        ["ReceivePosted"] = "Receipt posted successfully.",
        ["Queued"] = "Offline — operation queued and will submit on reconnect.",
        ["ScanOrType"] = "Scan or type a barcode",
    };

    private static readonly Dictionary<string, string> Ar = new(StringComparer.Ordinal)
    {
        ["AppTitle"] = "منصة المستودعات",
        ["Dashboard"] = "لوحة المعلومات",
        ["Items"] = "الأصناف",
        ["Stock"] = "المخزون",
        ["Warehouses"] = "المستودعات",
        ["Receive"] = "استلام",
        ["SignIn"] = "تسجيل الدخول",
        ["SignOut"] = "تسجيل الخروج",
        ["Username"] = "اسم المستخدم",
        ["Password"] = "كلمة المرور",
        ["LoginFailed"] = "اسم المستخدم أو كلمة المرور غير صحيحة.",
        ["Search"] = "بحث",
        ["Sku"] = "الرمز",
        ["Name"] = "الاسم",
        ["Status"] = "الحالة",
        ["OnHand"] = "المتوفر",
        ["Available"] = "المتاح",
        ["Reserved"] = "المحجوز",
        ["Quarantined"] = "الحجر",
        ["Blocked"] = "المحظور",
        ["TotalOnHand"] = "إجمالي المتوفر",
        ["LedgerEntries"] = "قيود السجل",
        ["BelowMin"] = "أصناف تحت الحد الأدنى",
        ["Warehouse"] = "المستودع",
        ["Item"] = "الصنف",
        ["Quantity"] = "الكمية",
        ["Location"] = "الموقع",
        ["Submit"] = "إرسال",
        ["Language"] = "English",
        ["Connected"] = "متصل",
        ["Disconnected"] = "غير متصل",
        ["SessionExpired"] = "انتهت الجلسة. الرجاء تسجيل الدخول مرة أخرى.",
        ["NotAuthorized"] = "غير مصرّح لك بهذا الإجراء.",
        ["ReceivePosted"] = "تم ترحيل الاستلام بنجاح.",
        ["Queued"] = "غير متصل — تم وضع العملية في قائمة الانتظار وستُرسل عند إعادة الاتصال.",
        ["ScanOrType"] = "امسح أو اكتب الباركود",
    };
}
