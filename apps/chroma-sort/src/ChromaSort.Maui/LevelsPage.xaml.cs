using System.ComponentModel;
using ChromaSort.ViewModels;

namespace ChromaSort.Maui;

public partial class LevelsPage : ContentPage
{
    private readonly LevelsViewModel _viewModel;

    public LevelsPage(LevelsViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = viewModel;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        _viewModel.RefreshForCurrentSeed();
        UpdateSpanForWidth(Width);
    }

    protected override void OnDisappearing()
    {
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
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

    private void OnLevelTileTapped(object? sender, TappedEventArgs e)
    {
        if (e.Parameter is long seed && _viewModel.SelectLevelCommand.CanExecute(seed))
        {
            _viewModel.SelectLevelCommand.Execute(seed);
        }
    }
}
