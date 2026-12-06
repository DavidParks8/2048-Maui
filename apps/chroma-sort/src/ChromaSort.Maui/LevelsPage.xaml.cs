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
        _viewModel.RefreshForCurrentSeed();
        UpdateSpanForWidth(Width);
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        UpdateSpanForWidth(width);
    }

    private void UpdateSpanForWidth(double width)
    {
        if (width <= 0)
        {
            return;
        }

        int span = width switch
        {
            >= 900 => 8,
            >= 680 => 6,
            >= 500 => 5,
            _ => 4,
        };

        if (LevelsGridLayout.Span != span)
        {
            LevelsGridLayout.Span = span;
        }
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
        if (e.Parameter is long seed)
        {
            _viewModel.SelectLevelCommand.Execute(seed);
        }
    }
}
