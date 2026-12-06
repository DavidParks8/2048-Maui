using ChromaSort.ViewModels.Services;

namespace ChromaSort.Maui.Services;

public sealed class MauiNavigationService : INavigationService
{
    private int _isNavigating;

    public Task GoToLevelsAsync() => NavigateExclusiveAsync(nameof(LevelsPage));

    public Task GoToSettingsAsync() => NavigateExclusiveAsync(nameof(SettingsPage));

    public Task GoBackAsync() => NavigateExclusiveAsync("..");

    private async Task NavigateExclusiveAsync(string route)
    {
        if (Interlocked.Exchange(ref _isNavigating, 1) != 0)
        {
            return;
        }

        try
        {
            if (Shell.Current is not null)
            {
                await Shell.Current.GoToAsync(route);
            }
        }
        finally
        {
            Volatile.Write(ref _isNavigating, 0);
        }
    }
}
