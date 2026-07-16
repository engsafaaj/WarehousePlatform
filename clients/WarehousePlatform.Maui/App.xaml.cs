using Microsoft.Extensions.DependencyInjection;

namespace WarehousePlatform.Maui;

public partial class App : Application
{
	public App()
	{
		InitializeComponent();
	}

	protected override Window CreateWindow(IActivationState? activationState)
	{
		// Resolve the page via DI so the view-model (SDK client, token store, offline queue) is injected.
		var page = IPlatformApplication.Current!.Services.GetRequiredService<MainPage>();
		return new Window(page);
	}
}