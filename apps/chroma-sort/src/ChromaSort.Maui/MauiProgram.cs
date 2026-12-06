using ChromaSort.Maui.Components;
using ChromaSort.Maui.Services;
using ChromaSort.ViewModels;
using ChromaSort.ViewModels.Services;
using Microsoft.Extensions.Logging;

namespace ChromaSort.Maui;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        MauiAppBuilder builder = MauiApp.CreateBuilder();
#if DEBUG
        builder.Logging.AddDebug();
#endif
        builder
            .UseMauiApp<App>()
            .ConfigureMauiHandlers(handlers =>
            {
#if IOS
                handlers.AddHandler<AdaptiveGameLayout, Platforms.iOS.AdaptiveGameLayoutHandler>();
#endif
            });

        // Platform services
        builder.Services.AddSingleton<IPreferencesService, MauiPreferencesService>();
        builder.Services.AddSingleton<IScreenReaderService, MauiScreenReaderService>();
        builder.Services.AddSingleton<IHapticService, MauiHapticService>();
        builder.Services.AddSingleton<
            IAccessibilitySettingsService,
            AccessibilitySettingsService
        >();
        builder.Services.AddSingleton<IThemeService, MauiThemeService>();
        builder.Services.AddSingleton<ILocalizationService, MauiLocalizationService>();
        builder.Services.AddSingleton<INavigationService, MauiNavigationService>();

#if IOS || MACCATALYST
        builder.Services.AddSingleton<LiquidGlassApplier>();
        builder.Services.AddSingleton<IMauiInitializeService, LiquidGlassInitializer>();
#endif

        // Stores & ViewModels (singleton GameViewModel shared cleanly across MainPage & LevelsPage)
        builder.Services.AddSingleton<SettingsStore>();
        builder.Services.AddSingleton<GameProgressStore>();
        builder.Services.AddSingleton<GameViewModel>();
        builder.Services.AddTransient<LevelsViewModel>();
        builder.Services.AddTransient<SettingsViewModel>();

        // Pages
        builder.Services.AddTransient<MainPage>();
        builder.Services.AddTransient<LevelsPage>();
        builder.Services.AddTransient<SettingsPage>();

        return builder.Build();
    }
}
