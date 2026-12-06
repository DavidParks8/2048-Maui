using System.Collections.ObjectModel;
using System.Globalization;
using ChromaSort.Core;
using ChromaSort.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ChromaSort.ViewModels;

public sealed record LevelTileItem(
    long Seed,
    bool IsCompleted,
    bool IsCurrent,
    string SemanticDescription
);

public sealed partial class LevelsViewModel : ObservableObject
{
    public const int PageSize = 50;

    private readonly GameViewModel _gameViewModel;
    private readonly GameProgressStore _progressStore;
    private readonly ILocalizationService _localization;
    private readonly INavigationService _navigation;

    public ObservableCollection<LevelTileItem> Levels { get; } = [];

    [ObservableProperty]
    private long _pageStartSeed = LevelGenerator.MinSeed;

    [ObservableProperty]
    private string _pageRangeTitle = string.Empty;

    [ObservableProperty]
    private bool _canPreviousPage;

    [ObservableProperty]
    private bool _canNextPage;

    [ObservableProperty]
    private string _seedInputText = string.Empty;

    [ObservableProperty]
    private string _seedValidationError = string.Empty;

    [ObservableProperty]
    private bool _hasValidationError;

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
        long pageIndex = (current - LevelGenerator.MinSeed) / PageSize;
        PageStartSeed = LevelGenerator.MinSeed + (pageIndex * PageSize);
        SeedInputText = current.ToString(CultureInfo.InvariantCulture);
        SeedValidationError = string.Empty;
        HasValidationError = false;
        RebuildPage();
    }

    [RelayCommand]
    private async Task JumpToSeedAsync()
    {
        string trimmed = (SeedInputText ?? string.Empty).Trim();
        if (
            !long.TryParse(
                trimmed,
                NumberStyles.Integer,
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

        SeedValidationError = string.Empty;
        HasValidationError = false;
        _gameViewModel.LoadSeed(seed);
        await _navigation.GoBackAsync();
    }

    [RelayCommand]
    private async Task SelectLevelAsync(long seed)
    {
        _gameViewModel.LoadSeed(seed);
        await _navigation.GoBackAsync();
    }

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
        if (nextStart > LevelGenerator.MaxSeed)
        {
            return;
        }

        PageStartSeed = nextStart;
        RebuildPage();
    }

    private void RebuildPage()
    {
        long endSeed = Math.Min(LevelGenerator.MaxSeed, PageStartSeed + PageSize - 1);
        PageRangeTitle = _localization.FormatLevelRangeTitle(PageStartSeed, endSeed);
        CanPreviousPage = PageStartSeed > LevelGenerator.MinSeed;
        CanNextPage = endSeed < LevelGenerator.MaxSeed;

        Levels.Clear();
        long currentSeed = _gameViewModel.CurrentSeed;
        for (long seed = PageStartSeed; seed <= endSeed; seed++)
        {
            bool completed = _progressStore.IsCompleted(seed);
            bool current = seed == currentSeed;
            Levels.Add(
                new LevelTileItem(
                    seed,
                    completed,
                    current,
                    _localization.FormatLevelTileDescription(seed, completed, current)
                )
            );
        }
    }
}
