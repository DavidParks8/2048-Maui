using ChromaSort.Core;
using ChromaSort.ViewModels;
using ChromaSort.ViewModels.Services;
using NSubstitute;

namespace ChromaSort.ViewModels.Tests;

[TestClass]
public sealed class GameAndSubViewModelTests
{
    private static (
        GameViewModel Game,
        SettingsStore Settings,
        GameProgressStore Progress,
        IScreenReaderService ScreenReader,
        IHapticService Haptics,
        IAccessibilitySettingsService Accessibility,
        INavigationService Navigation,
        IThemeService Theme
    ) CreateFixture()
    {
        InMemoryPreferencesService prefs = new();
        IThemeService theme = Substitute.For<IThemeService>();
        SettingsStore settings = new(prefs, theme);
        GameProgressStore progress = new(prefs);
        IScreenReaderService screenReader = Substitute.For<IScreenReaderService>();
        IHapticService haptics = Substitute.For<IHapticService>();
        haptics.IsSupported.Returns(true);
        IAccessibilitySettingsService accessibility =
            Substitute.For<IAccessibilitySettingsService>();
        INavigationService navigation = Substitute.For<INavigationService>();
        TestLocalizationService localization = new();

        GameViewModel game = new(
            settings,
            progress,
            screenReader,
            haptics,
            accessibility,
            localization,
            navigation
        );
        return (game, settings, progress, screenReader, haptics, accessibility, navigation, theme);
    }

    [TestMethod]
    public void TapTube_SelectMoveAndUndo_EmitsAnimationEventsAndAnnouncements()
    {
        var (game, _, _, screenReader, haptics, _, _, _) = CreateFixture();
        using var _ = game;

        List<BarMoveAnimationEventArgs> moveEvents = [];
        game.MoveAnimated += (_, e) => moveEvents.Add(e);

        // Seed 1 has 3 filled tubes (0..2) and 2 empty tubes (3..4).
        game.TapTubeCommand.Execute(0);
        Assert.AreEqual(0, game.SelectedTubeIndex);
        Assert.IsTrue(game.Tubes[0].IsSelected);
        Assert.IsTrue(game.Tubes[3].IsValidTarget);
        StringAssert.Contains(game.Tubes[3].SemanticHint, "Valid move");

        game.TapTubeCommand.Execute(3);
        Assert.AreEqual(-1, game.SelectedTubeIndex);
        Assert.AreEqual(1, game.MoveCount);
        Assert.IsTrue(game.CanUndo);
        Assert.HasCount(1, moveEvents);
        Assert.IsFalse(moveEvents[0].IsUndo);
        Assert.AreEqual(0, moveEvents[0].FromTube);
        Assert.AreEqual(3, moveEvents[0].ToTube);

        game.UndoCommand.Execute(null);
        Assert.AreEqual(0, game.MoveCount);
        Assert.HasCount(2, moveEvents);
        Assert.IsTrue(moveEvents[1].IsUndo);
        Assert.AreEqual(3, moveEvents[1].FromTube);
        Assert.AreEqual(0, moveEvents[1].ToTube);

        haptics.Received().Perform(HapticPattern.Select);
        haptics.Received().Perform(HapticPattern.Move);
        screenReader.Received().Announce(Arg.Is<string>(s => s.Contains("Selected Tube 1")));
        screenReader.Received().Announce(Arg.Is<string>(s => s.Contains("Moved")));
        screenReader.Received().Announce(Arg.Is<string>(s => s.Contains("Undid")));
    }

    [TestMethod]
    public void TapTube_FullDestination_EmitsInvalidMoveEventAndAnnounces()
    {
        var (game, _, _, screenReader, haptics, _, _, _) = CreateFixture();
        using var _ = game;

        List<InvalidMoveEventArgs> invalidEvents = [];
        game.InvalidMoveAttempted += (_, e) => invalidEvents.Add(e);

        // Tubes 0 and 1 are both full at start of Seed 1.
        game.TapTubeCommand.Execute(0);
        game.TapTubeCommand.Execute(1);

        Assert.HasCount(1, invalidEvents);
        Assert.AreEqual(1, invalidEvents[0].TubeIndex);
        Assert.AreEqual(MoveFailureReason.DestinationFull, invalidEvents[0].Reason);
        Assert.AreEqual(-1, game.SelectedTubeIndex);
        haptics.Received().Perform(HapticPattern.InvalidMove);
        screenReader.Received().Announce(Arg.Is<string>(s => s.Contains("full")));
    }

    [TestMethod]
    public void RequestHint_FollowToVictory_MarksCompletedAndRaisesWinAnimation()
    {
        var (game, _, progress, screenReader, haptics, _, _, _) = CreateFixture();
        using var _ = game;

        BarMoveAnimationEventArgs? winEvent = null;
        game.MoveAnimated += (_, e) =>
        {
            if (e.IsLevelWon)
            {
                winEvent = e;
            }
        };

        int guard = 40;
        while (!game.IsLevelCleared && guard-- > 0)
        {
            game.RequestHintCommand.Execute(null);
            Assert.IsTrue(game.HasStatusBanner);

            int from = game.Tubes.First(t => t.IsHintSource).Index;
            int to = game.Tubes.First(t => t.IsHintDestination).Index;
            game.TapTubeCommand.Execute(from);
            game.TapTubeCommand.Execute(to);
        }

        Assert.IsTrue(game.IsLevelCleared);
        Assert.IsTrue(game.IsCurrentLevelCompleted);
        Assert.IsTrue(progress.IsCompleted(1));
        Assert.IsNotNull(winEvent);
        haptics.Received().Perform(HapticPattern.LevelComplete);
        screenReader.Received().Announce(Arg.Is<string>(s => s.Contains("Level 1 cleared")));
    }

    [TestMethod]
    public void SettingsViewModel_UpdatesPersistenceSemanticsAndEffectiveReduceMotion()
    {
        var (game, settings, _, _, _, accessibility, _, theme) = CreateFixture();
        using var _ = game;
        using SettingsViewModel settingsVm = new(settings, accessibility);

        settingsVm.SelectedPaletteIndex = (int)ColorPaletteKind.ColorblindSafe;
        settingsVm.ShowPatterns = true;
        settingsVm.SelectedLabelModeIndex = (int)BarLabelMode.Letters;
        settingsVm.HighContrastBorders = true;
        settingsVm.SelectedAppearanceIndex = (int)AppAppearanceMode.Dark;

        Assert.AreEqual(ColorPaletteKind.ColorblindSafe, settings.Current.Palette);
        Assert.IsTrue(settings.Current.ShowPatterns);
        Assert.AreEqual(BarLabelMode.Letters, settings.Current.LabelMode);
        Assert.IsTrue(settings.Current.HighContrastBorders);
        theme.Received(1).ApplyAppearance(AppAppearanceMode.Dark);
        // Semantic description should now include letter cues (A/B/C) for Seed 1 tubes.
        Assert.IsTrue(
            game.Tubes[0].SemanticDescription.Contains(" A")
                || game.Tubes[0].SemanticDescription.Contains(" B")
                || game.Tubes[0].SemanticDescription.Contains(" C")
        );

        accessibility.ShouldReduceMotion().Returns(true);
        accessibility.AccessibilitySettingsChanged += Raise.Event();
        Assert.IsTrue(settingsVm.OsReduceMotionEnabled);
        Assert.IsTrue(settingsVm.EffectiveReduceMotion);
        Assert.IsTrue(game.EffectiveReduceMotion);
    }

    [TestMethod]
    public async Task LevelsViewModel_ValidatesJumpToSeedAndNavigates()
    {
        var (game, _, progress, _, _, _, navigation, _) = CreateFixture();
        using var _ = game;
        LevelsViewModel levelsVm = new(game, progress, new TestLocalizationService(), navigation);

        levelsVm.SeedInputText = "0";
        await levelsVm.JumpToSeedCommand.ExecuteAsync(null);
        Assert.IsTrue(levelsVm.HasValidationError);
        Assert.AreEqual(1, game.CurrentSeed);

        levelsVm.SeedInputText = "42042";
        await levelsVm.JumpToSeedCommand.ExecuteAsync(null);
        Assert.IsFalse(levelsVm.HasValidationError);
        Assert.AreEqual(42042, game.CurrentSeed);
        await navigation.Received(1).GoBackAsync();
    }
}
