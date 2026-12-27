using System.Globalization;
using ChromaSort.Maui.Resources.Strings;
using ChromaSort.ViewModels;
using ChromaSort.ViewModels.Services;

namespace ChromaSort.Maui.Services;

public sealed class MauiLocalizationService : ILocalizationService
{
    public string GetColorName(byte colorId) =>
        colorId switch
        {
            0 => AppStrings.Color0,
            1 => AppStrings.Color1,
            2 => AppStrings.Color2,
            3 => AppStrings.Color3,
            4 => AppStrings.Color4,
            5 => AppStrings.Color5,
            6 => AppStrings.Color6,
            7 => AppStrings.Color7,
            8 => AppStrings.Color8,
            9 => AppStrings.Color9,
            10 => AppStrings.Color10,
            11 => AppStrings.Color11,
            _ => AppStrings.Color0,
        };

    public string FormatColorWithLabel(byte colorId, BarLabelMode labelMode)
    {
        string name = GetColorName(colorId);
        string label = ChromaSortSettings.GetBarLabel(colorId, labelMode);
        return string.IsNullOrEmpty(label) ? name : $"{name} {label}";
    }

    public string FormatLevelTitle(long seed) =>
        string.Format(CultureInfo.CurrentCulture, AppStrings.LevelTitleFormat, seed);

    public string FormatMovesCount(int moves) =>
        moves == 1
            ? AppStrings.MovesCountSingular
            : string.Format(CultureInfo.CurrentCulture, AppStrings.MovesCountFormat, moves);

    public string FormatLevelClearedSummary(long seed, int moves) =>
        moves == 1
            ? string.Format(
                CultureInfo.CurrentCulture,
                AppStrings.LevelClearedSummarySingularFormat,
                seed
            )
            : string.Format(
                CultureInfo.CurrentCulture,
                AppStrings.LevelClearedSummaryFormat,
                seed,
                moves
            );

    public string FormatTubeEmpty(int tubeNumber, int capacity) =>
        string.Format(CultureInfo.CurrentCulture, AppStrings.TubeEmptyFormat, tubeNumber, capacity);

    public string FormatTubeComplete(int tubeNumber, string colorLabel) =>
        string.Format(
            CultureInfo.CurrentCulture,
            AppStrings.TubeCompleteFormat,
            tubeNumber,
            colorLabel
        );

    public string FormatTubeContents(
        int tubeNumber,
        int count,
        int capacity,
        string topToBottomSummary
    ) =>
        string.Format(
            CultureInfo.CurrentCulture,
            AppStrings.TubeContentsFormat,
            tubeNumber,
            count,
            capacity,
            topToBottomSummary
        );

    public string FormatHiddenBarsSummary(int hiddenCount) =>
        hiddenCount == 1
            ? AppStrings.HiddenBarSingular
            : string.Format(
                CultureInfo.CurrentCulture,
                AppStrings.HiddenBarsCountFormat,
                hiddenCount
            );

    public string FormatTubeSelectedPrefix(string baseDescription) =>
        string.Format(
            CultureInfo.CurrentCulture,
            AppStrings.TubeSelectedPrefixFormat,
            baseDescription
        );

    public string FormatTubeHintSourcePrefix(string baseDescription) =>
        string.Format(
            CultureInfo.CurrentCulture,
            AppStrings.TubeHintSourcePrefixFormat,
            baseDescription
        );

    public string FormatTubeHintDestinationPrefix(string baseDescription) =>
        string.Format(
            CultureInfo.CurrentCulture,
            AppStrings.TubeHintDestPrefixFormat,
            baseDescription
        );

    public string FormatTubeSelectedHint() => AppStrings.TubeSelectedHint;

    public string FormatTubeValidTargetHint(string movingColorLabel) =>
        string.Format(
            CultureInfo.CurrentCulture,
            AppStrings.TubeValidTargetHintFormat,
            movingColorLabel
        );

    public string FormatTubeInvalidTargetHint(string movingColorLabel) =>
        string.Format(
            CultureInfo.CurrentCulture,
            AppStrings.TubeInvalidTargetHintFormat,
            movingColorLabel
        );

    public string FormatTubeDefaultHint() => AppStrings.TubeDefaultHint;

    public string FormatSelectedAnnouncement(int tubeNumber, string topColorLabel, int runLength) =>
        runLength > 1
            ? string.Format(
                CultureInfo.CurrentCulture,
                AppStrings.AnnounceSelectedRunFormat,
                tubeNumber,
                runLength,
                topColorLabel
            )
            : string.Format(
                CultureInfo.CurrentCulture,
                AppStrings.AnnounceSelectedFormat,
                tubeNumber,
                topColorLabel
            );

    public string FormatDeselectedAnnouncement(int tubeNumber) =>
        string.Format(CultureInfo.CurrentCulture, AppStrings.AnnounceDeselectedFormat, tubeNumber);

    public string FormatMoveAnnouncement(int count, string colorLabel, int fromTube, int toTube) =>
        count == 1
            ? string.Format(
                CultureInfo.CurrentCulture,
                AppStrings.AnnounceMoveSingleFormat,
                colorLabel,
                fromTube,
                toTube
            )
            : string.Format(
                CultureInfo.CurrentCulture,
                AppStrings.AnnounceMoveMultipleFormat,
                count,
                colorLabel,
                fromTube,
                toTube
            );

    public string FormatBarRevealedAnnouncement(string colorLabel, int tubeNumber) =>
        string.Format(
            CultureInfo.CurrentCulture,
            AppStrings.AnnounceBarRevealedFormat,
            colorLabel,
            tubeNumber
        );

    public string FormatTubeCompletedAnnouncement(int tubeNumber, string colorLabel) =>
        string.Format(
            CultureInfo.CurrentCulture,
            AppStrings.AnnounceTubeCompletedFormat,
            tubeNumber,
            colorLabel
        );

    public string FormatInvalidFullAnnouncement(int toTube) =>
        string.Format(CultureInfo.CurrentCulture, AppStrings.AnnounceInvalidFullFormat, toTube);

    public string FormatInvalidMismatchAnnouncement(int toTube, string destTopLabel) =>
        string.Format(
            CultureInfo.CurrentCulture,
            AppStrings.AnnounceInvalidMismatchFormat,
            toTube,
            destTopLabel
        );

    public string FormatInvalidEmptySourceAnnouncement(int tubeNumber) =>
        string.Format(
            CultureInfo.CurrentCulture,
            AppStrings.AnnounceInvalidEmptySourceFormat,
            tubeNumber
        );

    public string FormatUndoAnnouncement(int count, string colorLabel, int restoredTube) =>
        count == 1
            ? string.Format(
                CultureInfo.CurrentCulture,
                AppStrings.AnnounceUndoSingleFormat,
                colorLabel,
                restoredTube
            )
            : string.Format(
                CultureInfo.CurrentCulture,
                AppStrings.AnnounceUndoMultipleFormat,
                count,
                colorLabel,
                restoredTube
            );

    public string FormatResetAnnouncement(long seed) =>
        string.Format(CultureInfo.CurrentCulture, AppStrings.AnnounceResetFormat, seed);

    public string FormatHintBanner(int fromTube, int toTube, string colorLabel) =>
        string.Format(
            CultureInfo.CurrentCulture,
            AppStrings.HintBannerFormat,
            colorLabel,
            fromTube,
            toTube
        );

    public string FormatHintAnnouncement(int fromTube, int toTube, string colorLabel) =>
        string.Format(
            CultureInfo.CurrentCulture,
            AppStrings.AnnounceHintFormat,
            colorLabel,
            fromTube,
            toTube
        );

    public string FormatHintUnavailableBanner() => AppStrings.HintUnavailableBanner;

    public string FormatStuckBanner() => AppStrings.StuckBanner;

    public string FormatStuckAnnouncement() => AppStrings.AnnounceStuck;

    public string FormatLevelClearedAnnouncement(long seed, int moves) =>
        moves == 1
            ? string.Format(
                CultureInfo.CurrentCulture,
                AppStrings.AnnounceLevelClearedSingularFormat,
                seed
            )
            : string.Format(
                CultureInfo.CurrentCulture,
                AppStrings.AnnounceLevelClearedFormat,
                seed,
                moves
            );

    public string FormatLevelRangeTitle(long startSeed, long endSeed) =>
        string.Format(CultureInfo.CurrentCulture, AppStrings.LevelRangeFormat, startSeed, endSeed);

    public string FormatLevelTileDescription(
        long seed,
        bool isCompleted,
        bool isCurrent,
        int? bestMoves = null,
        bool isLocked = false,
        bool isMystery = false
    )
    {
        string text = string.Format(
            CultureInfo.CurrentCulture,
            AppStrings.LevelTileDescriptionFormat,
            seed
        );
        if (isMystery)
        {
            text += AppStrings.LevelTileMysterySuffix;
        }

        if (isCompleted)
        {
            text += bestMoves is int moves
                ? string.Format(
                    CultureInfo.CurrentCulture,
                    AppStrings.LevelTileCompletedWithMovesSuffixFormat,
                    FormatMovesCount(moves)
                )
                : AppStrings.LevelTileCompletedSuffix;
        }
        else if (isLocked)
        {
            text += AppStrings.LevelTileLockedSuffix;
        }

        if (isCurrent)
        {
            text += AppStrings.LevelTileCurrentSuffix;
        }

        return text;
    }

    public string FormatInvalidSeedError(long minSeed, long maxSeed) =>
        string.Format(CultureInfo.CurrentCulture, AppStrings.InvalidSeedFormat, minSeed, maxSeed);

    public string FormatLevelLockedError(long level, long maxUnlockedLevel) =>
        string.Format(
            CultureInfo.CurrentCulture,
            AppStrings.LevelLockedErrorFormat,
            level,
            maxUnlockedLevel
        );
}
