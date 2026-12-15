using System.Globalization;
using ChromaSort.Core;
using ChromaSort.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ChromaSort.ViewModels;

public sealed partial class LevelsViewModel : ObservableObject
{
    public const int PageSize = 50;

    private readonly GameViewModel _gameViewModel;
    private readonly GameProgressStore _progressStore;
    private readonly ILocalizationService _localization;
    private readonly INavigationService _navigation;

    private long _lastSyncedSeed = -1;
    private int _lastSyncedProgressVersion = -1;

    [ObservableProperty]
    private IReadOnlyList<LevelTileItem> _levels = [];

    [ObservableProperty]
    private long _pageStartSeed = LevelGenerator.MinSeed;

    [ObservableProperty]
    private long _pageEndSeed = PageSize;

    [ObservableProperty]
    private string _pageRangeTitle = string.Empty;

    [ObservableProperty]
    private bool _canPreviousPage;

    [ObservableProperty]
    private bool _canNextPage;

    [ObservableProperty]
    private bool _showPaginationControls;

    [ObservableProperty]
    private string _seedInputText = string.Empty;

    [ObservableProperty]
    private string _seedValidationError = string.Empty;

    [ObservableProperty]
    private bool _hasValidationError;

    [ObservableProperty]
    private bool _showJumpToLevel;

    public LevelsViewModel(
        GameViewModel gameViewModel,
        GameProgressStore progressStore,
        ILocalizationService localization,
        INavigationService navigation
    )
    {
        _gameViewModel = gameViewModel;
        _progressStore = progressStore;
        _localization = localization;
        _navigation = navigation;

        RefreshForCurrentSeed();
    }

    public void RefreshForCurrentSeed()
    {
        long current = _gameViewModel.CurrentSeed;
        int progressVersion = _progressStore.Version;
        long pageIndex = (current - LevelGenerator.MinSeed) / PageSize;
        long expectedPageStart = LevelGenerator.MinSeed + (pageIndex * PageSize);

        if (
            _lastSyncedSeed == current
            && _lastSyncedProgressVersion == progressVersion
            && PageStartSeed == expectedPageStart
            && Levels.Count > 0
        )
        {
            return;
        }

        _lastSyncedSeed = current;
        _lastSyncedProgressVersion = progressVersion;

        PageStartSeed = expectedPageStart;
        SeedInputText = current.ToString(CultureInfo.InvariantCulture);
        SeedValidationError = string.Empty;
        HasValidationError = false;
        ShowJumpToLevel = _progressStore.GetMaxUnlockedLevel() > PageSize;
        RebuildPage();
    }

    [RelayCommand]
    private async Task JumpToSeedAsync()
    {
        string trimmed = (SeedInputText ?? string.Empty).Trim();
        if (
            !long.TryParse(
                trimmed,
                NumberStyles.Integer | NumberStyles.AllowThousands,
                CultureInfo.InvariantCulture,
                out long seed
            )
            || seed < LevelGenerator.MinSeed
            || seed > LevelGenerator.MaxSeed
        )
        {
            SeedValidationError = _localization.FormatInvalidSeedError(
                LevelGenerator.MinSeed,
                LevelGenerator.MaxSeed
            );
            HasValidationError = true;
            return;
        }

        long maxUnlocked = _progressStore.GetMaxUnlockedLevel();
        if (seed > maxUnlocked)
        {
            SeedValidationError = _localization.FormatLevelLockedError(seed, maxUnlocked);
            HasValidationError = true;
            return;
        }

        SeedValidationError = string.Empty;
        HasValidationError = false;
        _gameViewModel.LoadSeed(seed);
        await _navigation.GoBackAsync();
    }

    [RelayCommand]
    private async Task SelectLevelAsync(long seed)
    {
        if (!_progressStore.IsUnlocked(seed))
        {
            return;
        }

        _gameViewModel.LoadSeed(seed);
        await _navigation.GoBackAsync();
    }

    [RelayCommand]
    private Task GoBackAsync() => _navigation.GoBackAsync();

    [RelayCommand]
    private void PreviousPage()
    {
        if (PageStartSeed <= LevelGenerator.MinSeed)
        {
            return;
        }

        PageStartSeed = Math.Max(LevelGenerator.MinSeed, PageStartSeed - PageSize);
        RebuildPage();
    }

    [RelayCommand]
    private void NextPage()
    {
        long nextStart = PageStartSeed + PageSize;
        if (nextStart > LevelGenerator.MaxSeed || nextStart > _progressStore.GetMaxUnlockedLevel())
        {
            return;
        }

        PageStartSeed = nextStart;
        RebuildPage();
    }

    private void RebuildPage()
    {
        long maxUnlocked = _progressStore.GetMaxUnlockedLevel();
        long endSeed = Math.Min(LevelGenerator.MaxSeed, PageStartSeed + PageSize - 1);
        PageEndSeed = endSeed;
        PageRangeTitle = _localization.FormatLevelRangeTitle(PageStartSeed, endSeed);
        CanPreviousPage = PageStartSeed > LevelGenerator.MinSeed;
        CanNextPage = endSeed < LevelGenerator.MaxSeed && endSeed < maxUnlocked;
        ShowPaginationControls = CanPreviousPage || CanNextPage;

        int count = (int)(endSeed - PageStartSeed + 1);
        LevelTileItem[] items = new LevelTileItem[count];
        long currentSeed = _gameViewModel.CurrentSeed;
        for (int i = 0; i < count; i++)
        {
            long seed = PageStartSeed + i;
            bool completed = _progressStore.IsCompleted(seed);
            bool locked = seed > maxUnlocked;
            bool current = seed == currentSeed;
            bool isMystery = LevelGenerator.GetSpec(seed).HasHiddenBars;
            int? bestMoves = completed ? _progressStore.GetBestMoves(seed) : null;
            string movesBadgeText = bestMoves is int moves
                ? _localization.FormatMovesCount(moves)
                : string.Empty;
            items[i] = new LevelTileItem(
                seed,
                completed,
                current,
                locked,
                isMystery,
                movesBadgeText,
                _localization.FormatLevelTileDescription(
                    seed,
                    completed,
                    current,
                    bestMoves,
                    locked,
                    isMystery
                )
            );
        }

        // Single atomic swap avoids 51 incremental ObservableCollection notifications into UICollectionView.
        Levels = items;
    }
}
