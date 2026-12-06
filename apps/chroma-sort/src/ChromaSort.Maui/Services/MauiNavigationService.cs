using ChromaSort.ViewModels.Services;

namespace ChromaSort.Maui.Services;

public sealed class MauiNavigationService : INavigationService
{
    public Task GoToLevelsAsync() => Shell.Current.GoToAsync(nameof(LevelsPage));

    public Task GoToSettingsAsync() => Shell.Current.GoToAsync(nameof(SettingsPage));

    public Task GoBackAsync() => Shell.Current.GoToAsync("..");
}
