using ChromaSort.Core;

namespace ChromaSort.ViewModels.Services;

public enum HapticPattern
{
    Select = 0,
    Move = 1,
    TubeComplete = 2,
    InvalidMove = 3,
    LevelComplete = 4,
}

public interface IPreferencesService
{
    string? GetString(string key, string? defaultValue = null);
    void SetString(string key, string value);
    bool GetBool(string key, bool defaultValue = false);
    void SetBool(string key, bool value);
    int GetInt(string key, int defaultValue = 0);
    void SetInt(string key, int value);
    long GetLong(string key, long defaultValue = 0);
    void SetLong(string key, long value);
    void Remove(string key);
}

public interface IScreenReaderService
{
    void Announce(string message);
}

public interface IHapticService
{
    bool IsSupported { get; }
    void Perform(HapticPattern pattern);
}

public interface IAccessibilitySettingsService
{
    event EventHandler? AccessibilitySettingsChanged;
    bool ShouldReduceMotion();
}

public interface IThemeService
{
    void ApplyAppearance(AppAppearanceMode mode);
}

public interface INavigationService
{
    Task GoToLevelsAsync();
    Task GoToSettingsAsync();
    Task GoBackAsync();
}

public interface ILocalizationService
{
    string GetColorName(byte colorId);
    string FormatColorWithLabel(byte colorId, BarLabelMode labelMode);
    string FormatLevelTitle(long seed);
    string FormatMovesCount(int moves);
    string FormatLevelClearedSummary(long seed, int moves);
    string FormatTubeEmpty(int tubeNumber);
    string FormatTubeComplete(int tubeNumber, string colorLabel);
    string FormatTubeContents(int tubeNumber, int count, int capacity, string topToBottomSummary);
    string FormatTubeSelectedPrefix(string baseDescription);
    string FormatTubeHintSourcePrefix(string baseDescription);
    string FormatTubeHintDestinationPrefix(string baseDescription);
    string FormatTubeSelectedHint();
    string FormatTubeValidTargetHint(string movingColorLabel);
    string FormatTubeInvalidTargetHint(string movingColorLabel);
    string FormatTubeDefaultHint();
    string FormatSelectedAnnouncement(int tubeNumber, string topColorLabel, int runLength);
    string FormatDeselectedAnnouncement(int tubeNumber);
    string FormatMoveAnnouncement(int count, string colorLabel, int fromTube, int toTube);
    string FormatTubeCompletedAnnouncement(int tubeNumber, string colorLabel);
    string FormatInvalidFullAnnouncement(int toTube);
    string FormatInvalidMismatchAnnouncement(int toTube, string destTopLabel);
    string FormatInvalidEmptySourceAnnouncement(int tubeNumber);
    string FormatUndoAnnouncement(int count, string colorLabel, int restoredTube);
    string FormatResetAnnouncement(long seed);
    string FormatHintBanner(int fromTube, int toTube, string colorLabel);
    string FormatHintAnnouncement(int fromTube, int toTube, string colorLabel);
    string FormatHintUnavailableBanner();
    string FormatStuckBanner();
    string FormatStuckAnnouncement();
    string FormatLevelClearedAnnouncement(long seed, int moves);
    string FormatLevelRangeTitle(long startSeed, long endSeed);
    string FormatLevelTileDescription(long seed, bool isCompleted, bool isCurrent);
    string FormatInvalidSeedError(long minSeed, long maxSeed);
}
