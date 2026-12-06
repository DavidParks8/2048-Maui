namespace ChromaSort.ViewModels.Services;

public interface INavigationService
{
    Task GoToLevelsAsync();
    Task GoToSettingsAsync();
    Task GoBackAsync();
}
