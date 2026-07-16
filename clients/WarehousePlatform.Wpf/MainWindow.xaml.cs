using System.Windows;
using WarehousePlatform.Wpf.ViewModels;

namespace WarehousePlatform.Wpf;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm = new();

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _vm;
    }

    // PasswordBox does not support binding (by design); push the value to the view-model on change.
    private void PwdBox_PasswordChanged(object sender, System.Windows.RoutedEventArgs e)
        => _vm.Password = PwdBox.Password;
}
