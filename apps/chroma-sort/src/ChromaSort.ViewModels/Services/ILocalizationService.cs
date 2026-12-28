namespace ChromaSort.ViewModels.Services;

public interface ILocalizationService
{
    string GetColorName(byte colorId);
    string FormatColorWithLabel(byte colorId, BarLabelMode labelMode);
    string FormatLevelTitle(long seed);
    string FormatMovesCount(int moves);
    string FormatLevelClearedSummary(long seed, int moves);
    string FormatTubeEmpty(int tubeNumber, int capacity);
    string FormatTubeComplete(int tubeNumber, string colorLabel);
    string FormatTubeContents(int tubeNumber, int count, int capacity, string topToBottomSummary);
    string FormatHiddenBarsSummary(int hiddenCount);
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
    string FormatBarRevealedAnnouncement(string colorLabel, int tubeNumber);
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
    string FormatLevelTileDescription(
        long seed,
        bool isCompleted,
        bool isCurrent,
        int? bestMoves = null,
        bool isLocked = false,
        bool isMystery = false
    );
    string FormatInvalidSeedError(long minSeed, long maxSeed);
    string FormatLevelLockedError(long level, long maxUnlockedLevel);
}
