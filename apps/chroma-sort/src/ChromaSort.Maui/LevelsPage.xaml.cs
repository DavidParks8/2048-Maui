using System.ComponentModel;
using ChromaSort.Maui.Components;
using ChromaSort.ViewModels;

namespace ChromaSort.Maui;

public partial class LevelsPage : ContentPage
{
    private readonly LevelsViewModel _viewModel;
    private readonly Action<long> _onLevelSelected;

    public LevelsPage(LevelsViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _onLevelSelected = OnLevelSelected;

        // Pre-compute Span before ItemsSource binds so wide windows (Mac Catalyst / iPad)
        // avoid an initial Span=4 layout followed by a full re-layout on OnSizeAllocated.
        double initialWidth = Application.Current?.Windows.FirstOrDefault()?.Width ?? 0;
        if (initialWidth > 0)
        {
            UpdateSpanForWidth(initialWidth);
        }

        LevelsCollectionView.ItemTemplate = new DataTemplate(() =>
            new LevelTileView(_onLevelSelected, IsDarkTheme)
        );

        BindingContext = viewModel;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        if (Application.Current is not null)
        {
            Application.Current.RequestedThemeChanged -= OnRequestedThemeChanged;
            Application.Current.RequestedThemeChanged += OnRequestedThemeChanged;
        }

        _viewModel.RefreshForCurrentSeed();
        UpdateSpanForWidth(Width);
    }

    protected override void OnDisappearing()
    {
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        if (Application.Current is not null)
        {
            Application.Current.RequestedThemeChanged -= OnRequestedThemeChanged;
        }

        base.OnDisappearing();
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        UpdateSpanForWidth(width);
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LevelsViewModel.PageEndSeed))
        {
            UpdateSpanForWidth(Width);
        }
    }

    private void OnRequestedThemeChanged(object? sender, AppThemeChangedEventArgs e)
    {
        // Re-bind visible tiles so LevelTileView brushes reflect the new Light/Dark theme.
        IReadOnlyList<LevelTileItem> current = _viewModel.Levels;
        LevelsCollectionView.ItemsSource = null;
        LevelsCollectionView.ItemsSource = current;
    }

    private void UpdateSpanForWidth(double width)
    {
        if (width <= 0)
        {
            return;
        }

        double gridWidth = Math.Max(0, width - 32);
        int span = ChromaLayoutCalculator.ComputeLevelsGridSpan(
            gridWidth,
            _viewModel.PageEndSeed,
            GetCurrentFontScale()
        );

        if (LevelsGridLayout.Span != span)
        {
            LevelsGridLayout.Span = span;
        }
    }

    private static double GetCurrentFontScale()
    {
#if IOS || MACCATALYST
        return UIKit.UIFontMetrics.DefaultMetrics.GetScaledValue(16f) / 16.0;
#elif ANDROID
        return Android.App.Application.Context?.Resources?.Configuration?.FontScale ?? 1.0;
#else
        return 1.0;
#endif
    }

    private void OnSeedEntryCompleted(object? sender, EventArgs e)
    {
        if (_viewModel.JumpToSeedCommand.CanExecute(null))
        {
            _viewModel.JumpToSeedCommand.Execute(null);
        }
    }

    private void OnLevelSelected(long seed)
    {
        if (_viewModel.SelectLevelCommand.CanExecute(seed))
        {
            _viewModel.SelectLevelCommand.Execute(seed);
        }
    }

    private static bool IsDarkTheme()
    {
        if (Application.Current is null)
        {
            return false;
        }

        return Application.Current.UserAppTheme switch
        {
            AppTheme.Dark => true,
            AppTheme.Light => false,
            _ => Application.Current.RequestedTheme == AppTheme.Dark,
        };
    }
}
