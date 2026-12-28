using ChromaSort.Core;
using ChromaSort.ViewModels;
using ChromaSort.ViewModels.Services;
using NSubstitute;

namespace ChromaSort.ViewModels.Tests;

internal sealed class InMemoryPreferencesService : IPreferencesService
{
    private readonly Dictionary<string, object> _values = [];

    public string? GetString(string key, string? defaultValue = null) =>
        _values.TryGetValue(key, out object? v) && v is string s ? s : defaultValue;

    public void SetString(string key, string value) => _values[key] = value;

    public bool GetBool(string key, bool defaultValue = false) =>
        _values.TryGetValue(key, out object? v) && v is bool b ? b : defaultValue;

    public void SetBool(string key, bool value) => _values[key] = value;

    public int GetInt(string key, int defaultValue = 0) =>
        _values.TryGetValue(key, out object? v) && v is int i ? i : defaultValue;

    public void SetInt(string key, int value) => _values[key] = value;

    public long GetLong(string key, long defaultValue = 0) =>
        _values.TryGetValue(key, out object? v) && v is long l ? l : defaultValue;

    public void SetLong(string key, long value) => _values[key] = value;
}

internal sealed class TestLocalizationService : ILocalizationService
{
    public string GetColorName(byte colorId) => $"Color{colorId}";

    public string FormatColorWithLabel(byte colorId, BarLabelMode labelMode)
    {
        string label = ChromaSortSettings.GetBarLabel(colorId, labelMode);
        return string.IsNullOrEmpty(label) ? $"Color{colorId}" : $"Color{colorId} {label}";
    }

    public string FormatLevelTitle(long seed) => $"Level {seed}";

    public string FormatMovesCount(int moves) => $"Moves: {moves}";

    public string FormatLevelClearedSummary(long seed, int moves) =>
        $"Level {seed} cleared in {moves} moves";

    public string FormatTubeEmpty(int tubeNumber, int capacity) =>
        $"Tube {tubeNumber}. Empty, holds {capacity}.";

    public string FormatTubeComplete(int tubeNumber, string colorLabel) =>
        $"Tube {tubeNumber}. Complete, all {colorLabel}.";

    public string FormatTubeContents(
        int tubeNumber,
        int count,
        int capacity,
        string topToBottomSummary
    ) => $"Tube {tubeNumber}. {count} of {capacity}: {topToBottomSummary}.";

    public string FormatHiddenBarsSummary(int hiddenCount) => $"{hiddenCount} hidden";

    public string FormatTubeSelectedPrefix(string baseDescription) =>
        $"Selected. {baseDescription}";

    public string FormatTubeHintSourcePrefix(string baseDescription) =>
        $"Hint source. {baseDescription}";

    public string FormatTubeHintDestinationPrefix(string baseDescription) =>
        $"Hint destination. {baseDescription}";

    public string FormatTubeSelectedHint() => "Double tap to deselect.";

    public string FormatTubeValidTargetHint(string movingColorLabel) =>
        $"Valid move for {movingColorLabel}.";

    public string FormatTubeInvalidTargetHint(string movingColorLabel) =>
        $"Cannot place {movingColorLabel} here.";

    public string FormatTubeDefaultHint() => "Double tap to select.";

    public string FormatSelectedAnnouncement(int tubeNumber, string topColorLabel, int runLength) =>
        runLength > 1
            ? $"Selected Tube {tubeNumber}, {runLength} {topColorLabel}."
            : $"Selected Tube {tubeNumber}, {topColorLabel}.";

    public string FormatDeselectedAnnouncement(int tubeNumber) => $"Deselected Tube {tubeNumber}.";

    public string FormatMoveAnnouncement(int count, string colorLabel, int fromTube, int toTube) =>
        $"Moved {count} {colorLabel} from Tube {fromTube} to Tube {toTube}.";

    public string FormatBarRevealedAnnouncement(string colorLabel, int tubeNumber) =>
        $"Revealed {colorLabel} in Tube {tubeNumber}.";

    public string FormatTubeCompletedAnnouncement(int tubeNumber, string colorLabel) =>
        $"Tube {tubeNumber} complete!";

    public string FormatInvalidFullAnnouncement(int toTube) => $"Tube {toTube} is full.";

    public string FormatInvalidMismatchAnnouncement(int toTube, string destTopLabel) =>
        $"Tube {toTube} has {destTopLabel} on top.";

    public string FormatInvalidEmptySourceAnnouncement(int tubeNumber) =>
        $"Tube {tubeNumber} is empty.";

    public string FormatUndoAnnouncement(int count, string colorLabel, int restoredTube) =>
        $"Undid {count} {colorLabel} to Tube {restoredTube}.";

    public string FormatResetAnnouncement(long seed) => $"Level {seed} reset.";

    public string FormatHintBanner(int fromTube, int toTube, string colorLabel) =>
        $"Move {colorLabel}: Tube {fromTube} -> Tube {toTube}";

    public string FormatHintAnnouncement(int fromTube, int toTube, string colorLabel) =>
        $"Hint: Move {colorLabel} from Tube {fromTube} to Tube {toTube}.";

    public string FormatHintUnavailableBanner() => "Hint unavailable.";

    public string FormatStuckBanner() => "No moves left. Undo or Reset.";

    public string FormatStuckAnnouncement() => "No moves left. Use Undo or Reset.";

    public string FormatLevelClearedAnnouncement(long seed, int moves) =>
        $"Level {seed} cleared in {moves} moves!";

    public string FormatLevelRangeTitle(long startSeed, long endSeed) =>
        $"Levels {startSeed} - {endSeed}";

    public string FormatLevelTileDescription(
        long seed,
        bool isCompleted,
        bool isCurrent,
        int? bestMoves = null,
        bool isLocked = false,
        bool isMystery = false
    ) =>
        $"Level {seed}{(isMystery ? ", mystery" : "")}{(isCompleted ? (bestMoves is int m ? $", completed in {m} moves" : ", completed") : (isLocked ? ", locked" : ""))}{(isCurrent ? ", current" : "")}";

    public string FormatInvalidSeedError(long minSeed, long maxSeed) =>
        $"Enter {minSeed} to {maxSeed}.";

    public string FormatLevelLockedError(long level, long maxUnlockedLevel) =>
        $"Level {level} is locked. Unlock up to {maxUnlockedLevel} first.";
}
