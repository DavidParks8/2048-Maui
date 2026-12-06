using System.ComponentModel;
using ChromaSort.Maui.Components;
using ChromaSort.Maui.Resources.Strings;
using ChromaSort.ViewModels;
using Microsoft.Maui.Graphics;

namespace ChromaSort.Maui;

public partial class SettingsPage : ContentPage
{
    private static readonly string[] PaletteOptions =
    [
        AppStrings.PaletteVibrant,
        AppStrings.PaletteColorblindSafe,
        AppStrings.PaletteHighContrast,
    ];

    private static readonly string[] LabelModeOptions =
    [
        AppStrings.LabelModeNone,
        AppStrings.LabelModeNumbers,
        AppStrings.LabelModeLetters,
    ];

    private static readonly string[] AppearanceOptions =
    [
        AppStrings.AppearanceSystem,
        AppStrings.AppearanceLight,
        AppStrings.AppearanceDark,
    ];

    private readonly SettingsViewModel _viewModel;
    private bool _hasAppeared;

    public SettingsPage(SettingsViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;

        // Populate localized picker items before assigning BindingContext so SelectedIndex binds cleanly.
        PalettePicker.ItemsSource = PaletteOptions;
        LabelModePicker.ItemsSource = LabelModeOptions;
        AppearancePicker.ItemsSource = AppearanceOptions;

        BindingContext = viewModel;
        PreviewCanvas.Drawable = new SettingsPreviewDrawable(viewModel);
        Unloaded += OnUnloaded;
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

        if (_hasAppeared)
        {
            _viewModel.LoadFromStore();
            PreviewCanvas.Invalidate();
        }
        else
        {
            _hasAppeared = true;
        }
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

    private void OnUnloaded(object? sender, EventArgs e)
    {
        Unloaded -= OnUnloaded;
        _viewModel.Dispose();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SettingsViewModel.PreviewVersion))
        {
            PreviewCanvas.Invalidate();
        }
    }

    private void OnRequestedThemeChanged(object? sender, AppThemeChangedEventArgs e)
    {
        PreviewCanvas.Invalidate();
    }

    private sealed class SettingsPreviewDrawable(SettingsViewModel viewModel) : IDrawable
    {
        public void Draw(ICanvas canvas, RectF dirtyRect)
        {
            if (dirtyRect.Width <= 8f || dirtyRect.Height <= 8f)
            {
                return;
            }

            ChromaSortSettings settings = viewModel.CurrentSettings;
            bool isDark = Application.Current?.UserAppTheme switch
            {
                AppTheme.Dark => true,
                AppTheme.Light => false,
                _ => Application.Current?.RequestedTheme == AppTheme.Dark,
            };

            // Render 6 representative bars (2 rows x 3 cols) showing colors, patterns, labels & borders.
            const int cols = 3;
            const int rows = 2;
            const float gap = 10f;

            float barW = (dirtyRect.Width - (gap * (cols - 1))) / cols;
            float barH = (dirtyRect.Height - (gap * (rows - 1))) / rows;

            for (byte color = 0; color < 6; color++)
            {
                int col = color % cols;
                int row = color / cols;
                RectF rect = new(
                    dirtyRect.X + (col * (barW + gap)),
                    dirtyRect.Y + (row * (barH + gap)),
                    barW,
                    barH
                );
                BarPatternDrawer.DrawBar(canvas, rect, color, settings, isDark);
            }
        }
    }
}
