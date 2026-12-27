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
    public void MixedTubeLevel_DescribesEachTubeSizeAndSurvivesSaveRestore()
    {
        ChromaSortGameEngine engine = ChromaSortGameEngine.FromSeed(2_001);
        var (game, _, _, prefs, _, _, _, _, _) = CreateFixture(engine);
        using var _ = game;
        prefs.SetLong(GameProgressStore.KeyMaxUnlockedLevel, 2_001);

        Assert.AreEqual(8, game.TallestTubeCapacity);
        StringAssert.Contains(game.Tubes[^2].SemanticDescription, "Empty, holds 7");
        StringAssert.Contains(game.Tubes[^1].SemanticDescription, "Empty, holds 4");
        Assert.IsTrue(game.Tubes.Any(t => t.SemanticDescription.Contains("8 of 8")));

        game.TapTubeCommand.Execute(0);
        game.TapTubeCommand.Execute(game.Tubes.Count - 1);

        ChromaSortGameEngine restored = new GameProgressStore(prefs).LoadOrCreateInitialGame();
        Assert.AreEqual(2_001, restored.Seed);
        CollectionAssert.AreEqual(engine.Tubes.ToArray(), restored.Tubes.ToArray());
        Assert.AreEqual(1, restored.MoveCount);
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
        Assert.IsFalse(game.CanUndo);
        Assert.IsTrue(game.CanAdvanceToNextLevel);
        int winningMoves = game.MoveCount;
        game.UndoCommand.Execute(null); // Undo must be ignored while level is cleared.
        Assert.IsTrue(game.IsLevelCleared);
        Assert.AreEqual(winningMoves, game.MoveCount);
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
    public async Task SettingsStoreAndViewModel_HandlesValidationPersistenceAndAccessibilityEvents()
    {
        var (game, settings, _, prefs, _, haptics, accessibility, navigation, theme) =
            CreateFixture();
        using var _ = game;
        using SettingsViewModel settingsVm = new(settings, accessibility, navigation);

        await settingsVm.GoBackCommand.ExecuteAsync(null);
        await navigation.Received(1).GoBackAsync();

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

        // Changing label mode refreshes cached TubeViewModel descriptions immediately.
        Assert.IsTrue(game.Tubes[0].SemanticDescription.Contains("B"));
        settingsVm.SelectedLabelModeIndex = (int)BarLabelMode.None;
        Assert.IsFalse(game.Tubes[0].SemanticDescription.Contains(" B,"));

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

        // OS Reduce Motion notification updates OsReduceMotionEnabled & GameViewModel.EffectiveReduceMotion.
        accessibility.ShouldReduceMotion().Returns(true);
        accessibility.AccessibilitySettingsChanged += Raise.Event();
        Assert.IsTrue(settingsVm.OsReduceMotionEnabled);
        Assert.IsTrue(game.EffectiveReduceMotion);
        game.RefreshAccessibilityState();

        settingsVm.Dispose();
        settingsVm.Dispose();
    }

    [TestMethod]
    public void GameProgressStore_RestoresSavesCapsCompletedSeedsAndRecoversFromCorruptJson()
    {
        InMemoryPreferencesService prefs = new();
        GameProgressStore store = new(prefs, maxStoredCompletedSeeds: 3);

        // Save an active game on an unlocked level (seed 1) with one move and verify reload restores it.
        ChromaSortGameEngine engine = ChromaSortGameEngine.FromSeed(1);
        engine.TryMove(0, 3);
        store.SaveCurrentGame(engine);

        GameProgressStore reopened = new(prefs, maxStoredCompletedSeeds: 3);
        Assert.AreEqual(1, reopened.GetMaxUnlockedLevel());
        Assert.IsTrue(reopened.IsUnlocked(1));
        Assert.IsFalse(reopened.IsUnlocked(2));

        ChromaSortGameEngine restored = reopened.LoadOrCreateInitialGame();
        Assert.AreEqual(1, restored.Seed);
        Assert.AreEqual(1, restored.MoveCount);

        // Completed levels track best (fewest) moves, advance sequential unlocks, cap at maxStoredCompletedSeeds, and reload.
        reopened.MarkCompleted(1, 14);
        Assert.AreEqual(2, reopened.GetMaxUnlockedLevel());
        reopened.MarkCompleted(1, 20); // worse move count ignored
        Assert.AreEqual(14, reopened.GetBestMoves(1));
        reopened.MarkCompleted(1, 10); // better move count updates
        Assert.AreEqual(10, reopened.GetBestMoves(1));
        reopened.MarkCompleted(2, 12);
        Assert.AreEqual(3, reopened.GetMaxUnlockedLevel());
        reopened.MarkCompleted(3); // legacy 0 moves -> completed, null best moves
        Assert.AreEqual(4, reopened.GetMaxUnlockedLevel());
        Assert.IsNull(reopened.GetBestMoves(3));
        reopened.MarkCompleted(3, 9); // fills in moves for legacy completion
        Assert.AreEqual(9, reopened.GetBestMoves(3));
        reopened.MarkCompleted(4, 8); // trims seed 1, advances unlock to 5
        Assert.IsFalse(reopened.IsCompleted(1));
        Assert.IsTrue(reopened.IsCompleted(2));
        Assert.IsTrue(reopened.IsCompleted(3));
        Assert.IsTrue(reopened.IsCompleted(4));
        Assert.AreEqual(8, reopened.GetBestMoves(4));
        Assert.AreEqual(5, reopened.GetMaxUnlockedLevel());

        GameProgressStore reloadedCompleted = new(prefs, maxStoredCompletedSeeds: 3);
        Assert.IsFalse(reloadedCompleted.IsCompleted(1));
        Assert.IsTrue(reloadedCompleted.IsCompleted(2));
        Assert.IsTrue(reloadedCompleted.IsCompleted(4));
        Assert.AreEqual(8, reloadedCompleted.GetBestMoves(4));
        Assert.AreEqual(9, reloadedCompleted.GetBestMoves(3));
        Assert.AreEqual(5, reloadedCompleted.GetMaxUnlockedLevel());

        // Legacy completed-seeds JSON (without levels array or maxUnlocked) only unlocks sequentially from 1.
        InMemoryPreferencesService legacyPrefs = new();
        legacyPrefs.SetString(GameProgressStore.KeyCompletedSeeds, "{\"seeds\":[1,7]}");
        GameProgressStore legacyStore = new(legacyPrefs);
        Assert.IsTrue(legacyStore.IsCompleted(1));
        Assert.IsTrue(legacyStore.IsCompleted(7));
        Assert.AreEqual(2, legacyStore.GetMaxUnlockedLevel());
        Assert.IsTrue(legacyStore.IsUnlocked(2));
        Assert.IsFalse(legacyStore.IsUnlocked(3));
        Assert.IsNull(legacyStore.GetBestMoves(7));

        // Restoring an already-won saved game backfills its move count and unlocks the next level.
        ChromaSortGameEngine wonEngine = ChromaSortGameEngine.FromSeed(1);
        while (!wonEngine.IsWon)
        {
            SolverResult hint = wonEngine.FindHint();
            Assert.IsTrue(hint.FirstMove.HasValue);
            wonEngine.TryMove(hint.FirstMove.Value.FromTube, hint.FirstMove.Value.ToTube);
        }

        legacyStore.SaveCurrentGame(wonEngine);
        ChromaSortGameEngine restoredWon = legacyStore.LoadOrCreateInitialGame();
        Assert.IsTrue(restoredWon.IsWon);
        Assert.AreEqual(wonEngine.MoveCount, legacyStore.GetBestMoves(1));

        // Corrupt JSON falls back cleanly to clamped unlocked level.
        prefs.SetString(GameProgressStore.KeySavedGame, "{not valid json");
        prefs.SetString(GameProgressStore.KeyCompletedSeeds, "{also invalid");
        prefs.SetLong(GameProgressStore.KeyMaxUnlockedLevel, 20);
        prefs.SetLong(GameProgressStore.KeyLastSeed, 17);

        GameProgressStore recovered = new(prefs);
        Assert.IsFalse(recovered.IsCompleted(1));
        Assert.IsFalse(recovered.IsCompleted(4));
        ChromaSortGameEngine fallbackEngine = recovered.LoadOrCreateInitialGame();
        Assert.AreEqual(17, fallbackEngine.Seed);
        Assert.AreEqual(0, fallbackEngine.MoveCount);

        // Saved game on a locked level falls back cleanly to highest unlocked level.
        prefs.SetLong(GameProgressStore.KeyMaxUnlockedLevel, 2);
        prefs.SetLong(GameProgressStore.KeyLastSeed, 17);
        prefs.SetString(GameProgressStore.KeySavedGame, "{\"seed\":17,\"moves\":[]}");
        GameProgressStore clampedStore = new(prefs);
        Assert.AreEqual(2, clampedStore.LoadOrCreateInitialGame().Seed);

        // Valid JSON with invalid seed falls back to clamped lastSeed too.
        prefs.SetString(GameProgressStore.KeySavedGame, "{\"seed\":0,\"moves\":[]}");
        Assert.AreEqual(2, clampedStore.LoadOrCreateInitialGame().Seed);
    }

    [TestMethod]
    public async Task LevelsViewModel_EnforcesSequentialUnlocksAndShowsMoveCounts()
    {
        var (game, _, progress, _, _, _, _, navigation, _) = CreateFixture();
        using var _ = game;
        LevelsViewModel levelsVm = new(game, progress, new TestLocalizationService(), navigation);

        // Initially only Level 1 is unlocked; Jump-to-Level and Pagination stay hidden until >50 unlocked.
        Assert.AreEqual(1, levelsVm.PageStartSeed);
        Assert.AreEqual(50, levelsVm.PageEndSeed);
        Assert.IsFalse(levelsVm.ShowJumpToLevel);
        Assert.IsFalse(levelsVm.ShowPaginationControls);
        Assert.IsFalse(levelsVm.CanPreviousPage);
        Assert.IsFalse(levelsVm.CanNextPage);
        Assert.IsFalse(levelsVm.Levels[0].IsLocked);
        Assert.IsTrue(levelsVm.Levels[0].IsUnlocked);
        Assert.IsTrue(levelsVm.Levels[1].IsLocked);
        Assert.IsFalse(levelsVm.Levels[1].IsUnlocked);
        StringAssert.Contains(levelsVm.Levels[1].SemanticDescription, "locked");

        // Redundant RefreshForCurrentSeed with unchanged state preserves the existing Levels list reference (zero rebuild).
        IReadOnlyList<LevelTileItem> initialSnapshot = levelsVm.Levels;
        levelsVm.RefreshForCurrentSeed();
        Assert.AreSame(initialSnapshot, levelsVm.Levels);

        // NextPage does not advance into pages whose levels are all locked.
        levelsVm.NextPageCommand.Execute(null);
        Assert.AreEqual(1, levelsVm.PageStartSeed);

        // Selecting a locked level is a no-op and does not navigate.
        await levelsVm.SelectLevelCommand.ExecuteAsync(2);
        Assert.AreEqual(1, game.CurrentSeed);
        await navigation.DidNotReceive().GoBackAsync();

        // LoadSeed also refuses locked levels directly.
        game.LoadSeed(2);
        Assert.AreEqual(1, game.CurrentSeed);

        // Back button command navigates back cleanly.
        await levelsVm.GoBackCommand.ExecuteAsync(null);
        await navigation.Received(1).GoBackAsync();

        // Attempting to jump to a locked level reports a locked validation error.
        levelsVm.SeedInputText = "2";
        await levelsVm.JumpToSeedCommand.ExecuteAsync(null);
        Assert.IsTrue(levelsVm.HasValidationError);
        StringAssert.Contains(levelsVm.SeedValidationError, "locked");

        // Complete Levels 1..55 sequentially so Jump-to-Level and Pagination become visible and Level 56 unlocks.
        for (long level = 1; level <= 55; level++)
        {
            progress.MarkCompleted(level, 10 + (int)(level % 5));
        }

        levelsVm.RefreshForCurrentSeed();
        Assert.IsTrue(levelsVm.ShowJumpToLevel);
        Assert.IsTrue(levelsVm.ShowPaginationControls);
        Assert.IsTrue(levelsVm.CanNextPage);
        Assert.AreEqual(56, progress.GetMaxUnlockedLevel());

        // PreviousPage / NextPage stepping stops once the last unlocked page is reached.
        levelsVm.PreviousPageCommand.Execute(null);
        Assert.AreEqual(1, levelsVm.PageStartSeed);
        levelsVm.NextPageCommand.Execute(null);
        Assert.AreEqual(51, levelsVm.PageStartSeed);
        Assert.AreEqual(100, levelsVm.PageEndSeed);
        Assert.IsTrue(levelsVm.CanPreviousPage);
        Assert.IsFalse(levelsVm.CanNextPage);
        // RefreshForCurrentSeed snaps back to CurrentSeed's page even when seed & version didn't change.
        levelsVm.RefreshForCurrentSeed();
        Assert.AreEqual(1, levelsVm.PageStartSeed);
        levelsVm.NextPageCommand.Execute(null);
        Assert.AreEqual(51, levelsVm.PageStartSeed);
        levelsVm.PreviousPageCommand.Execute(null);
        Assert.AreEqual(1, levelsVm.PageStartSeed);

        // Invalid level numbers (0, negative, non-numeric, > MaxSeed).
        foreach (string bad in new[] { "0", "-10", "abc", "1000000000" })
        {
            levelsVm.SeedInputText = bad;
            await levelsVm.JumpToSeedCommand.ExecuteAsync(null);
            Assert.IsTrue(levelsVm.HasValidationError, $"Expected validation error for '{bad}'");
        }

        // Valid jump to an unlocked level (42) succeeds and navigates back.
        levelsVm.SeedInputText = "42";
        await levelsVm.JumpToSeedCommand.ExecuteAsync(null);
        Assert.IsFalse(levelsVm.HasValidationError);
        Assert.AreEqual(42, game.CurrentSeed);
        await navigation.Received(2).GoBackAsync();

        // SelectLevelCommand loads unlocked level 56 and navigates back.
        await levelsVm.SelectLevelCommand.ExecuteAsync(56);
        Assert.AreEqual(56, game.CurrentSeed);
        await navigation.Received(3).GoBackAsync();

        // Comma-formatted level numbers and MaxSeed NextLevel visibility boundary.
        InMemoryPreferencesService maxPrefs = new();
        maxPrefs.SetLong(GameProgressStore.KeyMaxUnlockedLevel, LevelGenerator.MaxSeed);
        maxPrefs.SetLong(GameProgressStore.KeyLastSeed, LevelGenerator.MaxSeed);
        GameProgressStore maxProgress = new(maxPrefs);
        using GameViewModel maxGame = new(
            new SettingsStore(maxPrefs, Substitute.For<IThemeService>()),
            maxProgress,
            Substitute.For<IScreenReaderService>(),
            Substitute.For<IHapticService>(),
            Substitute.For<IAccessibilitySettingsService>(),
            new TestLocalizationService(),
            navigation
        );
        Assert.AreEqual(LevelGenerator.MaxSeed, maxGame.CurrentSeed);
        Assert.IsFalse(maxGame.CanAdvanceToNextLevel);

        LevelsViewModel maxLevelsVm = new(
            maxGame,
            maxProgress,
            new TestLocalizationService(),
            navigation
        );
        maxLevelsVm.SeedInputText = "1,000";
        await maxLevelsVm.JumpToSeedCommand.ExecuteAsync(null);
        Assert.IsFalse(maxLevelsVm.HasValidationError);
        Assert.AreEqual(1000, maxGame.CurrentSeed);
        Assert.IsTrue(maxGame.CanAdvanceToNextLevel);

        // Completed level tiles expose their best move count badge; unlocked-incomplete tiles do not.
        levelsVm.RefreshForCurrentSeed();
        LevelTileItem completedTile = levelsVm.Levels.Single(item => item.Seed == 55);
        Assert.IsTrue(completedTile.IsCompleted);
        Assert.IsFalse(completedTile.IsLocked);
        Assert.IsTrue(completedTile.HasMovesBadge);
        StringAssert.Contains(completedTile.MovesBadgeText, "10");
        StringAssert.Contains(completedTile.SemanticDescription, "10 moves");

        LevelTileItem unlockedIncompleteTile = levelsVm.Levels.Single(item => item.Seed == 56);
        Assert.IsFalse(unlockedIncompleteTile.IsCompleted);
        Assert.IsFalse(unlockedIncompleteTile.IsLocked);
        Assert.IsFalse(unlockedIncompleteTile.HasMovesBadge);

        LevelTileItem lockedTile = levelsVm.Levels.Single(item => item.Seed == 57);
        Assert.IsTrue(lockedTile.IsLocked);
        Assert.IsFalse(lockedTile.HasMovesBadge);
        Assert.IsFalse(lockedTile.IsMystery);

        // Every 4th level (e.g., 56) is flagged as a Mystery level; others (55, 57) are not.
        Assert.IsTrue(unlockedIncompleteTile.IsMystery);
        StringAssert.Contains(unlockedIncompleteTile.SemanticDescription, "mystery");
        Assert.IsFalse(completedTile.IsMystery);
    }

    [TestMethod]
    public void GameViewModel_MysteryLevel_HidesColorsFromSemanticsRevealsOnExposureAndRehidesOnUndo()
    {
        // Tube 0: [2, 1, 0, 0] -> top is Color0, slot 2 is Color0 (hidden), slots 0..1 are Color2/Color1 (hidden).
        LevelDefinition mystery = new(
            Seed: 4,
            ColorCount: 3,
            InitialTubes:
            [
                Tube.FromColors([2, 1, 0, 0]),
                Tube.FromColors([0, 0, 1, 1]),
                Tube.FromColors([1, 2, 2, 2]),
                Tube.Empty,
                Tube.Empty,
            ],
            HasHiddenBars: true
        );
        var (game, _, _, _, screenReader, _, _, _, _) = CreateFixture(
            initialEngine: new ChromaSortGameEngine(mystery)
        );
        using var _ = game;

        Assert.IsTrue(game.IsMysteryLevel);
        StringAssert.Contains(game.LevelHeaderSemanticDescription, "mystery");

        // Initial Tube 0 description shows ONLY top Color0 and "3 hidden" — never leaks Color1 or Color2!
        TubeViewModel t0 = game.Tubes[0];
        Assert.AreEqual(3, t0.HiddenCount);
        Assert.AreEqual(1, t0.ExposedTopRunLength);
        StringAssert.Contains(t0.SemanticDescription, "Color0");
        StringAssert.Contains(t0.SemanticDescription, "3 hidden");
        Assert.IsFalse(t0.SemanticDescription.Contains("Color1"));
        Assert.IsFalse(t0.SemanticDescription.Contains("Color2"));

        // Selecting Tube 0 announces 1 exposed bar (NOT 2, even though hidden slot 2 is also Color0).
        game.TapTubeCommand.Execute(0);
        screenReader.Received().Announce("Selected Tube 1, Color0.");

        List<BarMoveAnimationEventArgs> moveEvents = [];
        game.MoveAnimated += (_, e) => moveEvents.Add(e);

        // Moving Color0 -> Tube 3 exposes slot 2 (Color0), triggers reveal event & announcement!
        game.TapTubeCommand.Execute(3);
        Assert.HasCount(1, moveEvents);
        Assert.AreEqual(2, moveEvents[0].RevealedSourceSlot);
        Assert.AreEqual(2, t0.HiddenCount);
        StringAssert.Contains(t0.SemanticDescription, "2 hidden");
        screenReader
            .Received()
            .Announce(Arg.Is<string>(s => s.Contains("Revealed Color0 in Tube 1.")));

        // Undo re-hides slot 2 and refreshes cached semantic description back to "3 hidden".
        game.UndoCommand.Execute(null);
        Assert.AreEqual(3, t0.HiddenCount);
        StringAssert.Contains(t0.SemanticDescription, "3 hidden");
    }
}
