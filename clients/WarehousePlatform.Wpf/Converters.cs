using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace WarehousePlatform.Wpf;

/// <summary>bool → Visibility (Visible/Collapsed).</summary>
public sealed class BoolToVis : IValueConverter
{
    public static readonly BoolToVis Instance = new();
    public object Convert(object value, Type t, object p, CultureInfo c) =>
        value is true ? Visibility.Visible : Visibility.Collapsed;
    public object ConvertBack(object value, Type t, object p, CultureInfo c) => throw new NotSupportedException();
}

/// <summary>bool → connection dot brush (green when connected, grey otherwise).</summary>
public sealed class BoolToBrush : IValueConverter
{
    public static readonly BoolToBrush Instance = new();
    private static readonly Brush On = new SolidColorBrush(Color.FromRgb(0x22, 0xAA, 0x55));
    private static readonly Brush Off = new SolidColorBrush(Color.FromRgb(0xBB, 0xBB, 0xBB));
    public object Convert(object value, Type t, object p, CultureInfo c) => value is true ? On : Off;
    public object ConvertBack(object value, Type t, object p, CultureInfo c) => throw new NotSupportedException();
}
