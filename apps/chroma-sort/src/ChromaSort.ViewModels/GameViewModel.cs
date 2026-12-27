using System.Collections.ObjectModel;
using System.Text;
using ChromaSort.Core;
using ChromaSort.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ChromaSort.ViewModels;

public sealed partial class GameViewModel : ObservableObject, IDisposable
{
    private readonly SettingsStore _settingsStore;
    private readonly GameProgressStore _progressStore;
    private readonly IScreenReaderService _screenReader;
    private readonly IHapticService _haptics;
    private readonly IAccessibilitySettingsService _accessibilitySettings;
    private readonly ILocalizationService _localization;
    private readonly INavigationService _navigation;
    private readonly StringBuilder _descriptionBuilder = new(64);
    private readonly int _hintBudget;

    private ChromaSortGameEngine _engine;
    private int _hintFromTube = -1;
    private int _hintToTube = -1;
    private bool _disposed;

    public ObservableCollection<TubeViewModel> Tubes { get; } = [];

    [ObservableProperty]
    private long _currentSeed;

    [ObservableProperty]
    private string _levelTitle = string.Empty;

    [ObservableProperty]
    private int _moveCount;

    [ObservableProperty]
    private string _movesText = string.Empty;

    [ObservableProperty]
    private string _levelHeaderSemanticDescription = string.Empty;

    [ObservableProperty]
    private bool _isCurrentLevelCompleted;

    [ObservableProperty]
    private bool _isMysteryLevel;

    [ObservableProperty]
    private int _selectedTubeIndex = -1;

    [ObservableProperty]
    private bool _canUndo;

    [ObservableProperty]
    private bool _canReset;

    [ObservableProperty]
    private bool _canRequestHint;

    [ObservableProperty]
    private bool _canAdvanceToNextLevel = true;

    [ObservableProperty]
    private string _statusBannerText = string.Empty;

    [ObservableProperty]
    private bool _hasStatusBanner;

    [ObservableProperty]
    private bool _isStuck;

    [ObservableProperty]
    private bool _isLevelCleared;

    [ObservableProperty]
    private string _levelClearedSummary = string.Empty;

    public ChromaSortSettings CurrentSettings => _settingsStore.Current;

    public bool EffectiveReduceMotion =>
        _settingsStore.Current.ReduceMotion || _accessibilitySettings.ShouldReduceMotion();

    public event EventHandler<BarMoveAnimationEventArgs>? MoveAnimated;

    public event EventHandler<InvalidMoveEventArgs>? InvalidMoveAttempted;

    public event EventHandler? BoardReloaded;

    public event EventHandler? VisualSettingsChanged;

    public int TallestTubeCapacity => Tubes.Max(tube => tube.State.Capacity);

    public GameViewModel(
        SettingsStore settingsStore,
        GameProgressStore progressStore,
        IScreenReaderService screenReader,
        IHapticService haptics,
        IAccessibilitySettingsService accessibilitySettings,
        ILocalizationService localization,
        INavigationService navigation
    )
        : this(
            settingsStore,
            progressStore,
            screenReader,
            haptics,
            accessibilitySettings,
            localization,
            navigation,
            initialEngine: null,
            hintBudget: ChromaSortSolver.DefaultHintBudget
        ) { }

    internal GameViewModel(
        SettingsStore settingsStore,
        GameProgressStore progressStore,
        IScreenReaderService screenReader,
        IHapticService haptics,
        IAccessibilitySettingsService accessibilitySettings,
        ILocalizationService localization,
        INavigationService navigation,
        ChromaSortGameEngine? initialEngine,
        int hintBudget
    )
    {
        _settingsStore = settingsStore;
        _progressStore = progressStore;
        _screenReader = screenReader;
        _haptics = haptics;
        _accessibilitySettings = accessibilitySettings;
        _localization = localization;
        _navigation = navigation;
        _hintBudget = hintBudget;

        _settingsStore.SettingsChanged += OnSettingsOrAccessibilityChanged;
        _accessibilitySettings.AccessibilitySettingsChanged += OnSettingsOrAccessibilityChanged;

        _engine = initialEngine ?? _progressStore.LoadOrCreateInitialGame();
        SyncFullBoardFromEngine(notifyReload: false);
    }

    public void RefreshAccessibilityState() => OnPropertyChanged(nameof(EffectiveReduceMotion));

    public void LoadSeed(long seed)
    {
        long clamped = Math.Clamp(seed, LevelGenerator.MinSeed, LevelGenerator.MaxSeed);
        if (!_progressStore.IsUnlocked(clamped))
        {
            return;
        }

        _engine = ChromaSortGameEngine.FromSeed(clamped);
        _progressStore.SaveCurrentGame(_engine);
        SyncFullBoardFromEngine(notifyReload: true);
    }

    [RelayCommand]
    private void TapTube(int tubeIndex)
    {
        if (IsLevelCleared || (uint)tubeIndex >= (uint)Tubes.Count)
        {
            return;
        }

        // First tap: select a non-empty tube.
        if (SelectedTubeIndex < 0)
        {
            Tube tapped = _engine.GetTube(tubeIndex);
            if (tapped.IsEmpty)
            {
                PerformHaptic(HapticPattern.InvalidMove);
                _screenReader.Announce(
                    _localization.FormatInvalidEmptySourceAnnouncement(tubeIndex + 1)
                );
                return;
            }

            SelectedTubeIndex = tubeIndex;
            PerformHaptic(HapticPattern.Select);
            RefreshTubePresentationStates();

            string topLabel = FormatColorLabel(tapped.TopColor);
            _screenReader.Announce(
                _localization.FormatSelectedAnnouncement(
                    tubeIndex + 1,
                    topLabel,
                    _engine.GetExposedTopRunLength(tubeIndex)
                )
            );
            return;
        }

        // Tapping the already-selected tube deselects it.
        if (SelectedTubeIndex == tubeIndex)
        {
            int deselected = SelectedTubeIndex;
            SelectedTubeIndex = -1;
            PerformHaptic(HapticPattern.Select);
            RefreshTubePresentationStates();
            _screenReader.Announce(_localization.FormatDeselectedAnnouncement(deselected + 1));
            return;
        }

        // Attempt to move from SelectedTubeIndex -> tubeIndex.
        int fromIndex = SelectedTubeIndex;
        MoveResult result = _engine.TryMove(fromIndex, tubeIndex);
        if (!result.Succeeded)
        {
            HandleFailedMove(tubeIndex, result.FailureReason);
            return;
        }

        SelectedTubeIndex = -1;
        ClearHintAndStatus();

        MoveRecord move = result.Move;

        if (result.IsLevelWon)
        {
            _progressStore.MarkCompleted(_engine.Seed, _engine.MoveCount);
            IsCurrentLevelCompleted = true;
            IsLevelCleared = true;
            LevelClearedSummary = _localization.FormatLevelClearedSummary(
                _engine.Seed,
                _engine.MoveCount
            );
            PerformHaptic(HapticPattern.LevelComplete);
        }
        else if (result.DestinationCompleted)
        {
            PerformHaptic(HapticPattern.TubeComplete);
        }
        else
        {
            PerformHaptic(HapticPattern.Move);
        }

        _progressStore.SaveCurrentGame(_engine);
        UpdateCommandFlagsAndCounters();
        CheckPassiveStuckState();
        RefreshTubePresentationStates();

        MoveAnimated?.Invoke(
            this,
            new BarMoveAnimationEventArgs(
                move.FromTube,
                move.ToTube,
                move.Color,
                move.Count,
                move.FromStartSlot,
                move.ToStartSlot,
                IsUndo: false,
                result.DestinationCompleted,
                result.IsLevelWon,
                result.RevealedSourceSlot
            )
        );

        AnnounceMoveOutcome(move, result);
    }

    [RelayCommand]
    private void Undo()
    {
        if (IsLevelCleared || !_engine.TryUndo(out MoveRecord undone))
        {
            return;
        }

        SelectedTubeIndex = -1;
        IsLevelCleared = false;
        ClearHintAndStatus();

        _progressStore.SaveCurrentGame(_engine);
        PerformHaptic(HapticPattern.Select);
        UpdateCommandFlagsAndCounters();
        RefreshTubePresentationStates();

        // Animate in reverse: from ToTube back to FromTube.
        MoveAnimated?.Invoke(
            this,
            new BarMoveAnimationEventArgs(
                FromTube: undone.ToTube,
                ToTube: undone.FromTube,
                Color: undone.Color,
                Count: undone.Count,
                FromStartSlot: undone.ToStartSlot,
                ToStartSlot: undone.FromStartSlot,
                IsUndo: true,
                DestinationCompleted: false,
                IsLevelWon: false
            )
        );

        _screenReader.Announce(
            _localization.FormatUndoAnnouncement(
                undone.Count,
                FormatColorLabel(undone.Color),
                undone.FromTube + 1
            )
        );
    }

    [RelayCommand]
    private void Reset()
    {
        if (_engine.MoveCount == 0 && !IsLevelCleared && SelectedTubeIndex < 0 && !HasStatusBanner)
        {
            return;
        }

        RestartCurrentLevel();
    }

    [RelayCommand]
    private void ReplayLevel() => RestartCurrentLevel();

    private void RestartCurrentLevel()
    {
        _engine.Reset();
        _progressStore.SaveCurrentGame(_engine);
        PerformHaptic(HapticPattern.Select);
        SyncFullBoardFromEngine(notifyReload: true);
        _screenReader.Announce(_localization.FormatResetAnnouncement(_engine.Seed));
    }

    [RelayCommand]
    private void RequestHint()
    {
        if (IsLevelCleared)
        {
            return;
        }

        SelectedTubeIndex = -1;
        SolverResult result = _engine.FindHint(_hintBudget);

        if (result.Status == SolverStatus.Solved && result.FirstMove is MoveRecord hint)
        {
            _hintFromTube = hint.FromTube;
            _hintToTube = hint.ToTube;
            IsStuck = false;

            string colorLabel = FormatColorLabel(hint.Color);
            StatusBannerText = _localization.FormatHintBanner(
                hint.FromTube + 1,
                hint.ToTube + 1,
                colorLabel
            );
            HasStatusBanner = true;

            PerformHaptic(HapticPattern.Select);
            RefreshTubePresentationStates();
            _screenReader.Announce(
                _localization.FormatHintAnnouncement(hint.FromTube + 1, hint.ToTube + 1, colorLabel)
            );
            return;
        }

        _hintFromTube = -1;
        _hintToTube = -1;

        if (result.Status == SolverStatus.Unsolvable)
        {
            IsStuck = true;
            StatusBannerText = _localization.FormatStuckBanner();
            HasStatusBanner = true;
            PerformHaptic(HapticPattern.InvalidMove);
            RefreshTubePresentationStates();
            _screenReader.Announce(_localization.FormatStuckAnnouncement());
        }
        else
        {
            IsStuck = false;
            StatusBannerText = _localization.FormatHintUnavailableBanner();
            HasStatusBanner = true;
            RefreshTubePresentationStates();
            _screenReader.Announce(StatusBannerText);
        }
    }

    [RelayCommand]
    private void NextLevel()
    {
        if (_engine.Seed < LevelGenerator.MaxSeed)
        {
            LoadSeed(_engine.Seed + 1);
        }
    }

    [RelayCommand]
    private Task OpenLevelsAsync() => _navigation.GoToLevelsAsync();

    [RelayCommand]
    private Task OpenSettingsAsync() => _navigation.GoToSettingsAsync();

    private void HandleFailedMove(int targetIndex, MoveFailureReason reason)
    {
        PerformHaptic(HapticPattern.InvalidMove);
        InvalidMoveAttempted?.Invoke(this, new InvalidMoveEventArgs(targetIndex, reason));

        if (reason == MoveFailureReason.DestinationFull)
        {
            _screenReader.Announce(_localization.FormatInvalidFullAnnouncement(targetIndex + 1));
        }
        else if (reason == MoveFailureReason.ColorMismatch)
        {
            Tube dest = _engine.GetTube(targetIndex);
            string destLabel = FormatColorLabel(dest.TopColor);
            _screenReader.Announce(
                _localization.FormatInvalidMismatchAnnouncement(targetIndex + 1, destLabel)
            );
        }

        // Deselect cleanly so the next tap starts fresh.
        SelectedTubeIndex = -1;
        RefreshTubePresentationStates();
    }

    private void SyncFullBoardFromEngine(bool notifyReload)
    {
        SelectedTubeIndex = -1;
        ClearHintAndStatus();

        CurrentSeed = _engine.Seed;
        LevelTitle = _localization.FormatLevelTitle(_engine.Seed);
        IsCurrentLevelCompleted = _progressStore.IsCompleted(_engine.Seed);
        IsMysteryLevel = _engine.HasHiddenBars;
        IsLevelCleared = _engine.IsWon;
        LevelClearedSummary = IsLevelCleared
            ? _localization.FormatLevelClearedSummary(_engine.Seed, _engine.MoveCount)
            : string.Empty;

        Tubes.Clear();
        for (int i = 0; i < _engine.TubeCount; i++)
        {
            Tubes.Add(new TubeViewModel(i, _engine.GetTube(i), _engine.GetHiddenCount(i)));
        }

        UpdateCommandFlagsAndCounters();
        CheckPassiveStuckState();
        RefreshTubePresentationStates();

        if (notifyReload)
        {
            BoardReloaded?.Invoke(this, EventArgs.Empty);
        }
    }

    private void UpdateCommandFlagsAndCounters()
    {
        MoveCount = _engine.MoveCount;
        MovesText = _localization.FormatMovesCount(_engine.MoveCount);
        LevelHeaderSemanticDescription =
            $"{_localization.FormatLevelTileDescription(_engine.Seed, IsCurrentLevelCompleted, isCurrent: false, isMystery: IsMysteryLevel)}, {MovesText}";
        CanUndo = _engine.CanUndo && !IsLevelCleared;
        CanReset = _engine.MoveCount > 0 || IsLevelCleared;
        CanRequestHint = !IsLevelCleared;
        CanAdvanceToNextLevel = _engine.Seed < LevelGenerator.MaxSeed;
    }

    private void CheckPassiveStuckState()
    {
        if (IsLevelCleared)
        {
            IsStuck = false;
            return;
        }

        if (!_engine.HasAnyProductiveMove())
        {
            IsStuck = true;
            StatusBannerText = _localization.FormatStuckBanner();
            HasStatusBanner = true;
        }
    }

    private void ClearHintAndStatus()
    {
        _hintFromTube = -1;
        _hintToTube = -1;
        IsStuck = false;
        StatusBannerText = string.Empty;
        HasStatusBanner = false;
    }

    private void RefreshTubePresentationStates(bool forceVisualRefresh = false)
    {
        bool hasSelection =
            SelectedTubeIndex >= 0
            && SelectedTubeIndex < Tubes.Count
            && !_engine.GetTube(SelectedTubeIndex).IsEmpty;

        string selectedHint = string.Empty;
        string validTargetHint = string.Empty;
        string invalidTargetHint = string.Empty;
        string defaultHint = string.Empty;

        if (hasSelection)
        {
            byte selectedColor = _engine.GetTube(SelectedTubeIndex).TopColor;
            string selectedColorLabel = FormatColorLabel(selectedColor);
            selectedHint = _localization.FormatTubeSelectedHint();
            validTargetHint = _localization.FormatTubeValidTargetHint(selectedColorLabel);
            invalidTargetHint = _localization.FormatTubeInvalidTargetHint(selectedColorLabel);
        }
        else
        {
            defaultHint = _localization.FormatTubeDefaultHint();
        }

        for (int i = 0; i < Tubes.Count; i++)
        {
            TubeViewModel vm = Tubes[i];
            Tube state = _engine.GetTube(i);
            int hiddenCount = _engine.GetHiddenCount(i);
            bool isSelected = i == SelectedTubeIndex;
            bool isHintSource = i == _hintFromTube;
            bool isHintDestination = i == _hintToTube;
            bool isValidTarget =
                hasSelection
                && i != SelectedTubeIndex
                && _engine.CanMove(SelectedTubeIndex, i, out _);

            if (
                forceVisualRefresh
                || !vm.HasCachedBaseDescription
                || vm.State != state
                || vm.HiddenCount != hiddenCount
            )
            {
                vm.CachedBaseDescription = BuildTubeDescription(i + 1, state, hiddenCount);
                vm.HasCachedBaseDescription = true;
            }

            string baseDesc = vm.CachedBaseDescription;
            if (isSelected)
            {
                baseDesc = _localization.FormatTubeSelectedPrefix(baseDesc);
            }
            else if (isHintSource)
            {
                baseDesc = _localization.FormatTubeHintSourcePrefix(baseDesc);
            }
            else if (isHintDestination)
            {
                baseDesc = _localization.FormatTubeHintDestinationPrefix(baseDesc);
            }

            string hint = hasSelection
                ? isSelected
                    ? selectedHint
                    : isValidTarget
                        ? validTargetHint
                        : invalidTargetHint
                : defaultHint;

            vm.ApplyPresentation(
                state,
                hiddenCount,
                isSelected,
                isHintSource,
                isHintDestination,
                baseDesc,
                hint,
                forceVisualRefresh
            );
        }
    }

    private string BuildTubeDescription(int tubeNumber, Tube tube, int hiddenCount)
    {
        if (tube.IsEmpty)
        {
            return _localization.FormatTubeEmpty(tubeNumber, tube.Capacity);
        }

        if (tube.IsComplete && hiddenCount == 0)
        {
            return _localization.FormatTubeComplete(tubeNumber, FormatColorLabel(tube.TopColor));
        }

        // Describe only exposed bars top-to-bottom so VoiceOver never leaks hidden colors.
        _descriptionBuilder.Clear();
        int idx = tube.Count - 1;
        while (idx >= hiddenCount)
        {
            byte color = tube[idx];
            int run = 1;
            while (idx - run >= hiddenCount && tube[idx - run] == color)
            {
                run++;
            }

            if (_descriptionBuilder.Length > 0)
            {
                _descriptionBuilder.Append(", ");
            }

            string label = FormatColorLabel(color);
            if (run > 1)
            {
                _descriptionBuilder.Append(run).Append(' ').Append(label);
            }
            else
            {
                _descriptionBuilder.Append(label);
            }

            idx -= run;
        }

        if (hiddenCount > 0)
        {
            if (_descriptionBuilder.Length > 0)
            {
                _descriptionBuilder.Append(", ");
            }

            _descriptionBuilder.Append(_localization.FormatHiddenBarsSummary(hiddenCount));
        }

        return _localization.FormatTubeContents(
            tubeNumber,
            tube.Count,
            tube.Capacity,
            _descriptionBuilder.ToString()
        );
    }

    private void AnnounceMoveOutcome(MoveRecord move, MoveResult result)
    {
        string colorLabel = FormatColorLabel(move.Color);
        if (result.IsLevelWon)
        {
            _screenReader.Announce(
                _localization.FormatLevelClearedAnnouncement(_engine.Seed, _engine.MoveCount)
            );
            return;
        }

        string announcement = _localization.FormatMoveAnnouncement(
            move.Count,
            colorLabel,
            move.FromTube + 1,
            move.ToTube + 1
        );

        if (result.RevealedSourceSlot >= 0)
        {
            string revealedLabel = FormatColorLabel(result.RevealedSourceColor);
            announcement =
                $"{announcement} {_localization.FormatBarRevealedAnnouncement(revealedLabel, move.FromTube + 1)}";
        }

        if (result.DestinationCompleted)
        {
            announcement =
                $"{announcement} {_localization.FormatTubeCompletedAnnouncement(move.ToTube + 1, colorLabel)}";
        }
        else if (IsStuck)
        {
            announcement = $"{announcement} {_localization.FormatStuckAnnouncement()}";
        }

        _screenReader.Announce(announcement);
    }

    private string FormatColorLabel(byte colorId) =>
        _localization.FormatColorWithLabel(colorId, _settingsStore.Current.LabelMode);

    private void PerformHaptic(HapticPattern pattern)
    {
        if (_settingsStore.Current.HapticsEnabled && _haptics.IsSupported)
        {
            _haptics.Perform(pattern);
        }
    }

    private void OnSettingsOrAccessibilityChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(CurrentSettings));
        OnPropertyChanged(nameof(EffectiveReduceMotion));
        RefreshTubePresentationStates(forceVisualRefresh: true);
        VisualSettingsChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _settingsStore.SettingsChanged -= OnSettingsOrAccessibilityChanged;
        _accessibilitySettings.AccessibilitySettingsChanged -= OnSettingsOrAccessibilityChanged;
    }
}
