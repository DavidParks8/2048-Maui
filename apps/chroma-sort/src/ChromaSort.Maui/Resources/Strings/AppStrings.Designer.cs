// Manually maintained strongly typed accessors for AppStrings.resx.
#nullable enable

using System.CodeDom.Compiler;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Resources;

namespace ChromaSort.Maui.Resources.Strings;

[GeneratedCode("System.Resources.Tools.StronglyTypedResourceBuilder", "10.0.0.0")]
[DebuggerNonUserCode]
public static class AppStrings
{
    private static ResourceManager? resourceMan;
    private static CultureInfo? resourceCulture;

    public static ResourceManager ResourceManager
    {
        get
        {
            resourceMan ??= new ResourceManager(
                "ChromaSort.Maui.Resources.Strings.AppStrings",
                typeof(AppStrings).Assembly
            );
            return resourceMan;
        }
    }

    [EditorBrowsable(EditorBrowsableState.Advanced)]
    public static CultureInfo? Culture
    {
        get => resourceCulture;
        set => resourceCulture = value;
    }

    public static string AppTitle => Get(nameof(AppTitle));
    public static string LevelsButtonHint => Get(nameof(LevelsButtonHint));
    public static string SettingsButton => Get(nameof(SettingsButton));
    public static string SettingsButtonHint => Get(nameof(SettingsButtonHint));
    public static string UndoButton => Get(nameof(UndoButton));
    public static string UndoButtonHint => Get(nameof(UndoButtonHint));
    public static string HintButton => Get(nameof(HintButton));
    public static string HintButtonHint => Get(nameof(HintButtonHint));
    public static string ResetButton => Get(nameof(ResetButton));
    public static string ResetButtonHint => Get(nameof(ResetButtonHint));

    public static string LevelTitleFormat => Get(nameof(LevelTitleFormat));
    public static string MovesCountFormat => Get(nameof(MovesCountFormat));
    public static string MovesCountSingular => Get(nameof(MovesCountSingular));
    public static string CompletedBadgeText => Get(nameof(CompletedBadgeText));
    public static string MysteryBadgeText => Get(nameof(MysteryBadgeText));

    public static string LevelClearedTitle => Get(nameof(LevelClearedTitle));
    public static string LevelClearedSummaryFormat => Get(nameof(LevelClearedSummaryFormat));
    public static string LevelClearedSummarySingularFormat =>
        Get(nameof(LevelClearedSummarySingularFormat));
    public static string NextLevelButton => Get(nameof(NextLevelButton));
    public static string ReplayButton => Get(nameof(ReplayButton));

    public static string LevelsPageTitle => Get(nameof(LevelsPageTitle));
    public static string JumpToSeedSection => Get(nameof(JumpToSeedSection));
    public static string SeedInputPlaceholder => Get(nameof(SeedInputPlaceholder));
    public static string PlaySeedButton => Get(nameof(PlaySeedButton));
    public static string SeedHelpCaption => Get(nameof(SeedHelpCaption));
    public static string BrowseLevelsSection => Get(nameof(BrowseLevelsSection));
    public static string LevelRangeFormat => Get(nameof(LevelRangeFormat));
    public static string PreviousPageButton => Get(nameof(PreviousPageButton));
    public static string NextPageButton => Get(nameof(NextPageButton));
    public static string InvalidSeedFormat => Get(nameof(InvalidSeedFormat));
    public static string LevelLockedErrorFormat => Get(nameof(LevelLockedErrorFormat));
    public static string LevelTileDescriptionFormat => Get(nameof(LevelTileDescriptionFormat));
    public static string LevelTileCompletedSuffix => Get(nameof(LevelTileCompletedSuffix));
    public static string LevelTileCompletedWithMovesSuffixFormat =>
        Get(nameof(LevelTileCompletedWithMovesSuffixFormat));
    public static string LevelTileCurrentSuffix => Get(nameof(LevelTileCurrentSuffix));
    public static string LevelTileLockedSuffix => Get(nameof(LevelTileLockedSuffix));
    public static string LevelTileMysterySuffix => Get(nameof(LevelTileMysterySuffix));

    public static string SettingsPageTitle => Get(nameof(SettingsPageTitle));
    public static string PreviewSection => Get(nameof(PreviewSection));
    public static string PreviewAccessibilityDescription =>
        Get(nameof(PreviewAccessibilityDescription));
    public static string VisualAccessibilitySection => Get(nameof(VisualAccessibilitySection));
    public static string ColorPaletteLabel => Get(nameof(ColorPaletteLabel));
    public static string PaletteVibrant => Get(nameof(PaletteVibrant));
    public static string PaletteColorblindSafe => Get(nameof(PaletteColorblindSafe));
    public static string PaletteHighContrast => Get(nameof(PaletteHighContrast));
    public static string BarPatternsLabel => Get(nameof(BarPatternsLabel));
    public static string BarPatternsDescription => Get(nameof(BarPatternsDescription));
    public static string BarLabelsLabel => Get(nameof(BarLabelsLabel));
    public static string LabelModeNone => Get(nameof(LabelModeNone));
    public static string LabelModeNumbers => Get(nameof(LabelModeNumbers));
    public static string LabelModeLetters => Get(nameof(LabelModeLetters));
    public static string HighContrastBordersLabel => Get(nameof(HighContrastBordersLabel));
    public static string HighContrastBordersDescription =>
        Get(nameof(HighContrastBordersDescription));

    public static string SensorySection => Get(nameof(SensorySection));
    public static string ReduceMotionLabel => Get(nameof(ReduceMotionLabel));
    public static string ReduceMotionDescription => Get(nameof(ReduceMotionDescription));
    public static string OsReduceMotionActiveNotice => Get(nameof(OsReduceMotionActiveNotice));
    public static string HapticsLabel => Get(nameof(HapticsLabel));
    public static string HapticsDescription => Get(nameof(HapticsDescription));

    public static string AppearanceSection => Get(nameof(AppearanceSection));
    public static string ThemeLabel => Get(nameof(ThemeLabel));
    public static string AppearanceSystem => Get(nameof(AppearanceSystem));
    public static string AppearanceLight => Get(nameof(AppearanceLight));
    public static string AppearanceDark => Get(nameof(AppearanceDark));

    public static string Color0 => Get(nameof(Color0));
    public static string Color1 => Get(nameof(Color1));
    public static string Color2 => Get(nameof(Color2));
    public static string Color3 => Get(nameof(Color3));
    public static string Color4 => Get(nameof(Color4));
    public static string Color5 => Get(nameof(Color5));
    public static string Color6 => Get(nameof(Color6));
    public static string Color7 => Get(nameof(Color7));
    public static string Color8 => Get(nameof(Color8));
    public static string Color9 => Get(nameof(Color9));
    public static string Color10 => Get(nameof(Color10));
    public static string Color11 => Get(nameof(Color11));

    public static string TubeEmptyFormat => Get(nameof(TubeEmptyFormat));
    public static string TubeCompleteFormat => Get(nameof(TubeCompleteFormat));
    public static string TubeContentsFormat => Get(nameof(TubeContentsFormat));
    public static string HiddenBarSingular => Get(nameof(HiddenBarSingular));
    public static string HiddenBarsCountFormat => Get(nameof(HiddenBarsCountFormat));
    public static string TubeSelectedPrefixFormat => Get(nameof(TubeSelectedPrefixFormat));
    public static string TubeHintSourcePrefixFormat => Get(nameof(TubeHintSourcePrefixFormat));
    public static string TubeHintDestPrefixFormat => Get(nameof(TubeHintDestPrefixFormat));
    public static string TubeSelectedHint => Get(nameof(TubeSelectedHint));
    public static string TubeValidTargetHintFormat => Get(nameof(TubeValidTargetHintFormat));
    public static string TubeInvalidTargetHintFormat => Get(nameof(TubeInvalidTargetHintFormat));
    public static string TubeDefaultHint => Get(nameof(TubeDefaultHint));

    public static string AnnounceSelectedFormat => Get(nameof(AnnounceSelectedFormat));
    public static string AnnounceSelectedRunFormat => Get(nameof(AnnounceSelectedRunFormat));
    public static string AnnounceDeselectedFormat => Get(nameof(AnnounceDeselectedFormat));
    public static string AnnounceMoveSingleFormat => Get(nameof(AnnounceMoveSingleFormat));
    public static string AnnounceMoveMultipleFormat => Get(nameof(AnnounceMoveMultipleFormat));
    public static string AnnounceBarRevealedFormat => Get(nameof(AnnounceBarRevealedFormat));
    public static string AnnounceTubeCompletedFormat => Get(nameof(AnnounceTubeCompletedFormat));
    public static string AnnounceInvalidFullFormat => Get(nameof(AnnounceInvalidFullFormat));
    public static string AnnounceInvalidMismatchFormat => Get(nameof(AnnounceInvalidMismatchFormat));
    public static string AnnounceInvalidEmptySourceFormat =>
        Get(nameof(AnnounceInvalidEmptySourceFormat));
    public static string AnnounceUndoSingleFormat => Get(nameof(AnnounceUndoSingleFormat));
    public static string AnnounceUndoMultipleFormat => Get(nameof(AnnounceUndoMultipleFormat));
    public static string AnnounceResetFormat => Get(nameof(AnnounceResetFormat));
    public static string HintBannerFormat => Get(nameof(HintBannerFormat));
    public static string AnnounceHintFormat => Get(nameof(AnnounceHintFormat));
    public static string HintUnavailableBanner => Get(nameof(HintUnavailableBanner));
    public static string StuckBanner => Get(nameof(StuckBanner));
    public static string AnnounceStuck => Get(nameof(AnnounceStuck));
    public static string AnnounceLevelClearedFormat => Get(nameof(AnnounceLevelClearedFormat));
    public static string AnnounceLevelClearedSingularFormat =>
        Get(nameof(AnnounceLevelClearedSingularFormat));

    private static string Get(string name) =>
        ResourceManager.GetString(name, resourceCulture) ?? name;
}
