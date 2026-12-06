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
            >= 900 => 10,
            >= 680 => 8,
            >= 500 => 6,
            _ => 5,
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

    private void OnLevelTileClicked(object? sender, EventArgs e)
    {
        if (sender is Button button && button.CommandParameter is long seed)
        {
            _viewModel.SelectLevelCommand.Execute(seed);
        }
    }
}
