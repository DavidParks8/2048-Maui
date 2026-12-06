using ChromaSort.ViewModels;
using ChromaSort.ViewModels.Services;
using Microsoft.Extensions.Logging;

namespace ChromaSort.Maui.Services;

public sealed partial class MauiScreenReaderService(ILogger<MauiScreenReaderService> logger)
    : IScreenReaderService
{
    public void Announce(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        MainThread.BeginInvokeOnMainThread(() =>
        {
            try
            {
                SemanticScreenReader.Announce(message);
            }
            catch (Exception ex)
            {
                LogAnnounceFailed(logger, ex, message);
            }
        });
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Failed to announce message to screen reader: {Message}"
    )]
    private static partial void LogAnnounceFailed(ILogger logger, Exception ex, string message);
}

public sealed class MauiHapticService : IHapticService
{
    public bool IsSupported => HapticFeedback.Default.IsSupported;

    public void Perform(HapticPattern pattern)
    {
        if (!IsSupported)
        {
            return;
        }

        HapticFeedbackType feedback = pattern switch
        {
            HapticPattern.LevelComplete or HapticPattern.TubeComplete =>
                HapticFeedbackType.LongPress,
            _ => HapticFeedbackType.Click,
        };

        try
        {
            HapticFeedback.Default.Perform(feedback);
        }
        catch
        {
            // Ignore platform haptic availability failures.
        }
    }
}

public sealed class MauiPreferencesService : IPreferencesService
{
    public string? GetString(string key, string? defaultValue = null) =>
        Preferences.Default.Get<string?>(key, defaultValue);

    public void SetString(string key, string value) => Preferences.Default.Set(key, value);

    public bool GetBool(string key, bool defaultValue = false) =>
        Preferences.Default.Get(key, defaultValue);

    public void SetBool(string key, bool value) => Preferences.Default.Set(key, value);

    public int GetInt(string key, int defaultValue = 0) =>
        Preferences.Default.Get(key, defaultValue);

    public void SetInt(string key, int value) => Preferences.Default.Set(key, value);

    public long GetLong(string key, long defaultValue = 0) =>
        Preferences.Default.Get(key, defaultValue);

    public void SetLong(string key, long value) => Preferences.Default.Set(key, value);

    public void Remove(string key) => Preferences.Default.Remove(key);
}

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

public sealed class MauiNavigationService : INavigationService
{
    public Task GoToLevelsAsync() => Shell.Current.GoToAsync(nameof(LevelsPage));

    public Task GoToSettingsAsync() => Shell.Current.GoToAsync(nameof(SettingsPage));

    public Task GoBackAsync() => Shell.Current.GoToAsync("..");
}
