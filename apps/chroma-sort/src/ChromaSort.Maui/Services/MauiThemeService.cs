using ChromaSort.ViewModels;
using ChromaSort.ViewModels.Services;

namespace ChromaSort.Maui.Services;

public sealed class MauiThemeService : IThemeService
{
    public void ApplyAppearance(AppAppearanceMode mode)
    {
        if (Application.Current is null)
        {
            return;
        }

        Application.Current.UserAppTheme = mode switch
        {
            AppAppearanceMode.Light => AppTheme.Light,
            AppAppearanceMode.Dark => AppTheme.Dark,
            _ => AppTheme.Unspecified,
        };
    }
}
