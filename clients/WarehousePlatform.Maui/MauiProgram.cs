using Microsoft.Extensions.Logging;
using WarehousePlatform.Maui.Services;
using WarehousePlatform.Maui.ViewModels;

namespace WarehousePlatform.Maui;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder
			.UseMauiApp<App>()
			.ConfigureFonts(fonts =>
			{
				fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
				fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
			});

		builder.Services.AddSingleton<MauiConfig>();
		builder.Services.AddSingleton<SecureTokenStore>();
		builder.Services.AddSingleton<PendingQueue>();
		builder.Services.AddSingleton<MauiApiClientProvider>();
		builder.Services.AddSingleton<MainViewModel>();
		builder.Services.AddSingleton<MainPage>();

#if DEBUG
		builder.Logging.AddDebug();
#endif

		return builder.Build();
	}
}
