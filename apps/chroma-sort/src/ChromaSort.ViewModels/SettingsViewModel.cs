using ChromaSort.ViewModels.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ChromaSort.ViewModels;

public sealed partial class SettingsViewModel : ObservableObject, IDisposable
{
    private readonly SettingsStore _settingsStore;
    private readonly IAccessibilitySettingsService _accessibilitySettings;
    private readonly INavigationService _navigation;
    private bool _isInitializing;
    private bool _disposed;

    [ObservableProperty]
    private int _selectedPaletteIndex;

    [ObservableProperty]
    private bool _showPatterns;

    [ObservableProperty]
    private int _selectedLabelModeIndex;

    [ObservableProperty]
    private bool _highContrastBorders;

    [ObservableProperty]
    private bool _reduceMotion;

    [ObservableProperty]
    private bool _hapticsEnabled;

    [ObservableProperty]
    private int _selectedAppearanceIndex;

    [ObservableProperty]
    private bool _osReduceMotionEnabled;

    [ObservableProperty]
    private int _previewVersion;

    public ChromaSortSettings CurrentSettings => _settingsStore.Current;

    public bool EffectiveReduceMotion => ReduceMotion || OsReduceMotionEnabled;

    public SettingsViewModel(
        SettingsStore settingsStore,
        IAccessibilitySettingsService accessibilitySettings,
        INavigationService navigation
    )
    {
        _settingsStore = settingsStore;
        _accessibilitySettings = accessibilitySettings;
        _navigation = navigation;
        _accessibilitySettings.AccessibilitySettingsChanged += OnAccessibilityChanged;

        LoadFromStore();
    }

    [RelayCommand]
    private Task GoBackAsync() => _navigation.GoBackAsync();

    public void LoadFromStore()
    {
        _isInitializing = true;
        try
        {
            ChromaSortSettings current = _settingsStore.Current;
            SelectedPaletteIndex = (int)current.Palette;
            ShowPatterns = current.ShowPatterns;
            SelectedLabelModeIndex = (int)current.LabelMode;
            HighContrastBorders = current.HighContrastBorders;
            ReduceMotion = current.ReduceMotion;
            HapticsEnabled = current.HapticsEnabled;
            SelectedAppearanceIndex = (int)current.Appearance;
            OsReduceMotionEnabled = _accessibilitySettings.ShouldReduceMotion();
        }
        finally
        {
            _isInitializing = false;
        }

        OnPropertyChanged(nameof(CurrentSettings));
        OnPropertyChanged(nameof(EffectiveReduceMotion));
        PreviewVersion++;
    }

    partial void OnSelectedPaletteIndexChanged(int value) => PersistIfReady();

    partial void OnShowPatternsChanged(bool value) => PersistIfReady();

    partial void OnSelectedLabelModeIndexChanged(int value) => PersistIfReady();

    partial void OnHighContrastBordersChanged(bool value) => PersistIfReady();

    partial void OnReduceMotionChanged(bool value)
    {
        OnPropertyChanged(nameof(EffectiveReduceMotion));
        PersistIfReady();
    }

    partial void OnHapticsEnabledChanged(bool value) => PersistIfReady();

    partial void OnSelectedAppearanceIndexChanged(int value) => PersistIfReady();

    private void PersistIfReady()
    {
        if (_isInitializing)
        {
            return;
        }

        ColorPaletteKind palette = Enum.IsDefined(typeof(ColorPaletteKind), SelectedPaletteIndex)
            ? (ColorPaletteKind)SelectedPaletteIndex
            : ColorPaletteKind.Vibrant;

        BarLabelMode labelMode = Enum.IsDefined(typeof(BarLabelMode), SelectedLabelModeIndex)
            ? (BarLabelMode)SelectedLabelModeIndex
            : BarLabelMode.None;

        AppAppearanceMode appearance = Enum.IsDefined(
            typeof(AppAppearanceMode),
            SelectedAppearanceIndex
        )
            ? (AppAppearanceMode)SelectedAppearanceIndex
            : AppAppearanceMode.System;

        _settingsStore.Update(
            new ChromaSortSettings(
                Palette: palette,
                ShowPatterns: ShowPatterns,
                LabelMode: labelMode,
                HighContrastBorders: HighContrastBorders,
                ReduceMotion: ReduceMotion,
                HapticsEnabled: HapticsEnabled,
                Appearance: appearance
            )
        );

        OnPropertyChanged(nameof(CurrentSettings));
        PreviewVersion++;
    }

    private void OnAccessibilityChanged(object? sender, EventArgs e)
    {
        OsReduceMotionEnabled = _accessibilitySettings.ShouldReduceMotion();
        OnPropertyChanged(nameof(EffectiveReduceMotion));
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _accessibilitySettings.AccessibilitySettingsChanged -= OnAccessibilityChanged;
    }
}
