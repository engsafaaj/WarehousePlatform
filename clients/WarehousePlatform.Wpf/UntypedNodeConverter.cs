using System.Globalization;
using System.Windows.Data;
using Microsoft.Kiota.Abstractions.Serialization;
using WarehousePlatform.Sdk.Client;

namespace WarehousePlatform.Wpf;

/// <summary>Displays the API's untyped numeric balance fields (see ApiReads.Show).</summary>
public sealed class UntypedNodeConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        ApiReads.Show(value as UntypedNode);

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
