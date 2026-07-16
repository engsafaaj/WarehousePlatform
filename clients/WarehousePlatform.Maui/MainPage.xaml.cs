using WarehousePlatform.Maui.ViewModels;

namespace WarehousePlatform.Maui;

public partial class MainPage : ContentPage
{
	public MainPage(MainViewModel vm)
	{
		InitializeComponent();
		BindingContext = vm;
	}
}
