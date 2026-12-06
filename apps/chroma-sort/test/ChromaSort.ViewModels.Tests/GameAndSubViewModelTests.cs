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
        InMemoryPreferencesService Prefs,
        IScreenReaderService ScreenReader,
        IHapticService Haptics,
        IAccessibilitySettingsService Accessibility,
        INavigationService Navigation,
        IThemeService Theme
    ) CreateFixture(
        ChromaSortGameEngine? initialEngine = null,
        int hintBudget = ChromaSortSolver.DefaultHintBudget
    )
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
            navigation,
            initialEngine,
            hintBudget
        );
        return (
            game,
            settings,
            progress,
            prefs,
            screenReader,
            haptics,
            accessibility,
            navigation,
            theme
        );
    }

    [TestMethod]
    public void TapTube_SelectMoveAndUndo_EmitsAnimationEventsAndAnnouncements()
    {
        var (game, _, _, _, screenReader, haptics, _, _, _) = CreateFixture();
        using var _ = game;

        List<BarMoveAnimationEventArgs> moveEvents = [];
        game.MoveAnimated += (_, e) => moveEvents.Add(e);

        // Seed 1 has 3 filled tubes (0..2) and 2 empty tubes (3..4).
        game.TapTubeCommand.Execute(0);
        Assert.AreEqual(0, game.SelectedTubeIndex);
        Assert.IsTrue(game.Tubes[0].IsSelected);
        Assert.IsTrue(game.Tubes[3].IsValidTarget);
        StringAssert.Contains(game.Tubes[3].SemanticHint, "Valid move");

        // Tapping same tube deselects.
        game.TapTubeCommand.Execute(0);
        Assert.AreEqual(-1, game.SelectedTubeIndex);
        screenReader.Received().Announce(Arg.Is<string>(s => s.Contains("Deselected Tube 1")));

        // Tapping an empty tube with no selection announces empty source.
        game.TapTubeCommand.Execute(3);
        Assert.AreEqual(-1, game.SelectedTubeIndex);
        screenReader.Received().Announce(Arg.Is<string>(s => s.Contains("Tube 4 is empty")));

        // Out-of-bounds tap is ignored safely.
        game.TapTubeCommand.Execute(-1);
        game.TapTubeCommand.Execute(99);

        // Select and move into empty tube 3, then undo.
        game.TapTubeCommand.Execute(0);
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

        // Undo with empty history is a safe no-op.
        game.UndoCommand.Execute(null);
        Assert.AreEqual(0, game.MoveCount);

        haptics.Received().Perform(HapticPattern.Select);
        haptics.Received().Perform(HapticPattern.Move);
        screenReader.Received().Announce(Arg.Is<string>(s => s.Contains("Selected Tube 1")));
        screenReader.Received().Announce(Arg.Is<string>(s => s.Contains("Moved")));
        screenReader.Received().Announce(Arg.Is<string>(s => s.Contains("Undid")));
    }

    [TestMethod]
    public void TapTube_FullAndColorMismatchTargets_EmitsInvalidMoveEventAndAnnounces()
    {
        ChromaSortGameEngine custom = new(
            new LevelDefinition(
                1,
                2,
                [
                    Tube.FromColors([0, 1]),
                    Tube.FromColors([1, 0]),
                    Tube.FromColors([0, 0, 0, 0]),
                    Tube.Empty,
                ]
            )
        );
        var (game, _, _, _, screenReader, haptics, _, _, _) = CreateFixture(custom);
        using var _ = game;

        List<InvalidMoveEventArgs> invalidEvents = [];
        game.InvalidMoveAttempted += (_, e) => invalidEvents.Add(e);

        // Full destination.
        game.TapTubeCommand.Execute(0);
        game.TapTubeCommand.Execute(2);
        Assert.HasCount(1, invalidEvents);
        Assert.AreEqual(MoveFailureReason.DestinationFull, invalidEvents[0].Reason);
        screenReader.Received().Announce(Arg.Is<string>(s => s.Contains("full")));

        // Color mismatch destination.
        game.TapTubeCommand.Execute(0);
        game.TapTubeCommand.Execute(1);
        Assert.HasCount(2, invalidEvents);
        Assert.AreEqual(MoveFailureReason.ColorMismatch, invalidEvents[1].Reason);
        screenReader.Received().Announce(Arg.Is<string>(s => s.Contains("on top")));
        haptics.Received(2).Perform(HapticPattern.InvalidMove);
    }

    [TestMethod]
    public void RequestHint_FollowToVictoryResetReplayAndNextLevel_WorkEndToEnd()
    {
        var (game, _, progress, _, screenReader, haptics, _, navigation, _) = CreateFixture();
        using var _ = game;

        // Reset at clean initial state is a no-op.
        int reloads = 0;
        game.BoardReloaded += (_, _) => reloads++;
        game.ResetCommand.Execute(null);
        Assert.AreEqual(0, reloads);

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
        StringAssert.Contains(game.LevelHeaderSemanticDescription, "completed");
        StringAssert.Contains(game.LevelHeaderSemanticDescription, "Moves:");
        Assert.IsTrue(progress.IsCompleted(1));
        Assert.IsNotNull(winEvent);
        haptics.Received().Perform(HapticPattern.LevelComplete);
        screenReader.Received().Announce(Arg.Is<string>(s => s.Contains("Level 1 cleared")));

        // Tapping tubes or requesting Hint while cleared is ignored.
        game.TapTubeCommand.Execute(0);
        game.RequestHintCommand.Execute(null);

        // ReplayLevel resets cleared level; NextLevel advances to Seed 2.
        game.ReplayLevelCommand.Execute(null);
        Assert.IsFalse(game.IsLevelCleared);
        Assert.AreEqual(0, game.MoveCount);
        Assert.AreEqual(1, reloads);

        game.NextLevelCommand.Execute(null);
        Assert.AreEqual(2, game.CurrentSeed);
        Assert.AreEqual(2, reloads);

        // Navigation commands delegate cleanly.
        game.OpenLevelsCommand.Execute(null);
        game.OpenSettingsCommand.Execute(null);
        navigation.Received(1).GoToLevelsAsync();
        navigation.Received(1).GoToSettingsAsync();

        // Reset after making a move clears state.
        game.TapTubeCommand.Execute(0);
        game.TapTubeCommand.Execute(4);
        Assert.AreEqual(1, game.MoveCount);
        game.ResetCommand.Execute(null);
        Assert.AreEqual(0, game.MoveCount);
    }

    [TestMethod]
    public void RequestHint_UnsolvableAndBudgetExceededAndPassiveStuck_AnnouncesAppropriately()
    {
        // 1. Deadlocked board -> passive stuck on load AND unsolvable hint banner.
        ChromaSortGameEngine deadlocked = new(
            new LevelDefinition(
                1,
                2,
                [Tube.FromColors([0, 1, 0, 1]), Tube.FromColors([1, 0, 1, 0])]
            )
        );
        var (stuckGame, _, _, _, stuckReader, _, _, _, _) = CreateFixture(deadlocked);
        using var _1 = stuckGame;

        Assert.IsTrue(stuckGame.IsStuck);
        Assert.IsTrue(stuckGame.HasStatusBanner);

        stuckGame.RequestHintCommand.Execute(null);
        Assert.IsTrue(stuckGame.IsStuck);
        stuckReader.Received().Announce(Arg.Is<string>(s => s.Contains("No moves")));

        // 2. Move that leads into a passive stuck state announces stuck alongside move.
        ChromaSortGameEngine oneMoveToDeadlock = new(
            new LevelDefinition(
                1,
                2,
                [Tube.FromColors([0, 1, 0, 1]), Tube.FromColors([1, 0, 1]), Tube.FromColors([0, 1])]
            )
        );
        var (toDeadlock, _, _, _, deadlockReader, _, _, _, _) = CreateFixture(oneMoveToDeadlock);
        using var _2 = toDeadlock;
        toDeadlock.TapTubeCommand.Execute(2);
        toDeadlock.TapTubeCommand.Execute(1);
        Assert.IsTrue(toDeadlock.IsStuck);
        deadlockReader.Received().Announce(Arg.Is<string>(s => s.Contains("No moves")));

        // 3. BudgetExceeded hint shows calm fallback banner.
        ChromaSortGameEngine hard = ChromaSortGameEngine.FromSeed(50);
        var (cappedGame, _, _, _, cappedReader, _, _, _, _) = CreateFixture(hard, hintBudget: 1);
        using var _3 = cappedGame;
        cappedGame.RequestHintCommand.Execute(null);
        Assert.IsFalse(cappedGame.IsStuck);
        Assert.IsTrue(cappedGame.HasStatusBanner);
        cappedReader.Received().Announce(Arg.Is<string>(s => s.Contains("unavailable")));

        // Double Dispose is idempotent.
        cappedGame.Dispose();
        cappedGame.Dispose();
    }

    [TestMethod]
    public void SettingsStoreAndViewModel_HandlesValidationPersistenceAndAccessibilityEvents()
    {
        var (game, settings, _, prefs, _, haptics, accessibility, _, theme) = CreateFixture();
        using var _ = game;
        using SettingsViewModel settingsVm = new(settings, accessibility);

        settingsVm.SelectedPaletteIndex = (int)ColorPaletteKind.ColorblindSafe;
        settingsVm.ShowPatterns = true;
        settingsVm.SelectedLabelModeIndex = (int)BarLabelMode.Letters;
        settingsVm.HighContrastBorders = true;
        settingsVm.ReduceMotion = true;
        settingsVm.HapticsEnabled = false;
        settingsVm.SelectedAppearanceIndex = (int)AppAppearanceMode.Dark;

        Assert.AreEqual(ColorPaletteKind.ColorblindSafe, settings.Current.Palette);
        Assert.IsTrue(settings.Current.ShowPatterns);
        Assert.AreEqual(BarLabelMode.Letters, settings.Current.LabelMode);
        Assert.IsTrue(settings.Current.HighContrastBorders);
        Assert.IsTrue(settings.Current.ReduceMotion);
        Assert.IsFalse(settings.Current.HapticsEnabled);
        Assert.IsTrue(game.EffectiveReduceMotion);
        theme.Received(1).ApplyAppearance(AppAppearanceMode.Dark);

        // Haptics disabled suppresses haptic calls.
        haptics.ClearReceivedCalls();
        game.TapTubeCommand.Execute(0);
        haptics.DidNotReceive().Perform(Arg.Any<HapticPattern>());

        // No-op Update with equal settings does not fire duplicate events.
        int changeEvents = 0;
        settings.SettingsChanged += (_, _) => changeEvents++;
        settings.Update(settings.Current);
        Assert.AreEqual(0, changeEvents);

        // Out-of-range picker indices fall back cleanly to defaults.
        settingsVm.SelectedPaletteIndex = 99;
        settingsVm.SelectedLabelModeIndex = 99;
        settingsVm.SelectedAppearanceIndex = 99;
        Assert.AreEqual(ColorPaletteKind.Vibrant, settings.Current.Palette);
        Assert.AreEqual(BarLabelMode.None, settings.Current.LabelMode);
        Assert.AreEqual(AppAppearanceMode.System, settings.Current.Appearance);

        // Loading out-of-range enum ints from preferences falls back to defaults.
        InMemoryPreferencesService corruptPrefs = new();
        corruptPrefs.SetInt("chromasort.settings.palette", 999);
        corruptPrefs.SetInt("chromasort.settings.labels", -1);
        corruptPrefs.SetInt("chromasort.settings.appearance", 42);
        SettingsStore reloaded = new(corruptPrefs, theme);
        reloaded.ApplyCurrentTheme();
        Assert.AreEqual(ChromaSortSettings.Default, reloaded.Current);

        // Numbers & out-of-bounds color IDs in GetBarLabel.
        Assert.AreEqual("1", ChromaSortSettings.GetBarLabel(0, BarLabelMode.Numbers));
        Assert.AreEqual("L", ChromaSortSettings.GetBarLabel(11, BarLabelMode.Letters));
        Assert.AreEqual(string.Empty, ChromaSortSettings.GetBarLabel(99, BarLabelMode.Letters));

        // OS Reduce Motion notification updates EffectiveReduceMotion.
        accessibility.ShouldReduceMotion().Returns(true);
        accessibility.AccessibilitySettingsChanged += Raise.Event();
        Assert.IsTrue(settingsVm.OsReduceMotionEnabled);
        Assert.IsTrue(settingsVm.EffectiveReduceMotion);
        game.RefreshAccessibilityState();

        settingsVm.Dispose();
        settingsVm.Dispose();
    }

    [TestMethod]
    public void GameProgressStore_RestoresSavesCapsCompletedSeedsAndRecoversFromCorruptJson()
    {
        InMemoryPreferencesService prefs = new();
        GameProgressStore store = new(prefs, maxStoredCompletedSeeds: 3);

        // Save an active game with one move and verify reload restores it.
        ChromaSortGameEngine engine = ChromaSortGameEngine.FromSeed(5);
        engine.TryMove(0, 5);
        store.SaveCurrentGame(engine);

        GameProgressStore reopened = new(prefs, maxStoredCompletedSeeds: 3);
        ChromaSortGameEngine restored = reopened.LoadOrCreateInitialGame();
        Assert.AreEqual(5, restored.Seed);
        Assert.AreEqual(1, restored.MoveCount);

        // Completed seeds dedupe, cap at maxStoredCompletedSeeds, and reload.
        reopened.MarkCompleted(1);
        reopened.MarkCompleted(1); // duplicate no-op
        reopened.MarkCompleted(2);
        reopened.MarkCompleted(3);
        reopened.MarkCompleted(4); // trims seed 1
        Assert.AreEqual(3, reopened.CompletedCount);
        Assert.IsFalse(reopened.IsCompleted(1));
        Assert.IsTrue(reopened.IsCompleted(4));

        GameProgressStore reloadedCompleted = new(prefs, maxStoredCompletedSeeds: 3);
        Assert.AreEqual(3, reloadedCompleted.CompletedCount);
        Assert.IsTrue(reloadedCompleted.IsCompleted(4));

        // Corrupt JSON falls back cleanly to clamped lastSeed.
        prefs.SetString(GameProgressStore.KeySavedGame, "{not valid json");
        prefs.SetString(GameProgressStore.KeyCompletedSeeds, "{also invalid");
        prefs.SetLong(GameProgressStore.KeyLastSeed, 17);

        GameProgressStore recovered = new(prefs);
        Assert.AreEqual(0, recovered.CompletedCount);
        ChromaSortGameEngine fallbackEngine = recovered.LoadOrCreateInitialGame();
        Assert.AreEqual(17, fallbackEngine.Seed);
        Assert.AreEqual(0, fallbackEngine.MoveCount);

        // Valid JSON with invalid seed falls back to lastSeed too.
        prefs.SetString(GameProgressStore.KeySavedGame, "{\"seed\":0,\"moves\":[]}");
        Assert.AreEqual(17, recovered.LoadOrCreateInitialGame().Seed);
    }

    [TestMethod]
    public async Task LevelsViewModel_ValidatesJumpToSeedPagesAndSelectsLevel()
    {
        var (game, _, progress, _, _, _, _, navigation, _) = CreateFixture();
        using var _ = game;
        LevelsViewModel levelsVm = new(game, progress, new TestLocalizationService(), navigation);

        // Page 1 boundaries.
        Assert.AreEqual(1, levelsVm.PageStartSeed);
        Assert.IsFalse(levelsVm.CanPreviousPage);
        Assert.IsTrue(levelsVm.CanNextPage);
        levelsVm.PreviousPageCommand.Execute(null);
        Assert.AreEqual(1, levelsVm.PageStartSeed);

        // NextPage & PreviousPage stepping.
        levelsVm.NextPageCommand.Execute(null);
        Assert.AreEqual(51, levelsVm.PageStartSeed);
        Assert.IsTrue(levelsVm.CanPreviousPage);
        levelsVm.PreviousPageCommand.Execute(null);
        Assert.AreEqual(1, levelsVm.PageStartSeed);

        // Invalid seeds (0, negative, non-numeric, > MaxSeed).
        foreach (string bad in new[] { "0", "-10", "abc", "1000000000" })
        {
            levelsVm.SeedInputText = bad;
            await levelsVm.JumpToSeedCommand.ExecuteAsync(null);
            Assert.IsTrue(levelsVm.HasValidationError, $"Expected validation error for '{bad}'");
        }

        // Valid jump to max seed + NextPage boundary check.
        levelsVm.SeedInputText = LevelGenerator.MaxSeed.ToString();
        await levelsVm.JumpToSeedCommand.ExecuteAsync(null);
        Assert.IsFalse(levelsVm.HasValidationError);
        Assert.AreEqual(LevelGenerator.MaxSeed, game.CurrentSeed);
        await navigation.Received(1).GoBackAsync();

        levelsVm.RefreshForCurrentSeed();
        Assert.IsFalse(levelsVm.CanNextPage);
        long lastPageStart = levelsVm.PageStartSeed;
        levelsVm.NextPageCommand.Execute(null);
        Assert.AreEqual(lastPageStart, levelsVm.PageStartSeed);

        // SelectLevelCommand loads seed and navigates back.
        await levelsVm.SelectLevelCommand.ExecuteAsync(42);
        Assert.AreEqual(42, game.CurrentSeed);
        await navigation.Received(2).GoBackAsync();
    }
}
