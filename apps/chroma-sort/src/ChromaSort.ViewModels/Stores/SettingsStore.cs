using ChromaSort.ViewModels.Services;

namespace ChromaSort.ViewModels;

public sealed class SettingsStore
{
    private const string KeyPalette = "chromasort.settings.palette";
    private const string KeyPatterns = "chromasort.settings.patterns";
    private const string KeyLabels = "chromasort.settings.labels";
    private const string KeyHighContrast = "chromasort.settings.highContrastBorders";
    private const string KeyReduceMotion = "chromasort.settings.reduceMotion";
    private const string KeyHaptics = "chromasort.settings.haptics";
    private const string KeyAppearance = "chromasort.settings.appearance";

    private readonly IPreferencesService _preferences;
    private readonly IThemeService _themeService;

    public ChromaSortSettings Current { get; private set; }

    public event EventHandler? SettingsChanged;

    public SettingsStore(IPreferencesService preferences, IThemeService themeService)
    {
        _preferences = preferences;
        _themeService = themeService;
        Current = Load();
    }

    public void ApplyCurrentTheme() => _themeService.ApplyAppearance(Current.Appearance);

    public void Update(ChromaSortSettings updated)
    {
        if (updated == Current)
        {
            return;
        }

        bool appearanceChanged = updated.Appearance != Current.Appearance;
        Current = updated;

        _preferences.SetInt(KeyPalette, (int)updated.Palette);
        _preferences.SetBool(KeyPatterns, updated.ShowPatterns);
        _preferences.SetInt(KeyLabels, (int)updated.LabelMode);
        _preferences.SetBool(KeyHighContrast, updated.HighContrastBorders);
        _preferences.SetBool(KeyReduceMotion, updated.ReduceMotion);
        _preferences.SetBool(KeyHaptics, updated.HapticsEnabled);
        _preferences.SetInt(KeyAppearance, (int)updated.Appearance);

        if (appearanceChanged)
        {
            _themeService.ApplyAppearance(updated.Appearance);
        }

        SettingsChanged?.Invoke(this, EventArgs.Empty);
    }

    private ChromaSortSettings Load()
    {
        int palette = _preferences.GetInt(KeyPalette, (int)ChromaSortSettings.Default.Palette);
        if (!Enum.IsDefined(typeof(ColorPaletteKind), palette))
        {
            palette = (int)ChromaSortSettings.Default.Palette;
        }

        int labelMode = _preferences.GetInt(KeyLabels, (int)ChromaSortSettings.Default.LabelMode);
        if (!Enum.IsDefined(typeof(BarLabelMode), labelMode))
        {
            labelMode = (int)ChromaSortSettings.Default.LabelMode;
        }

        int appearance = _preferences.GetInt(
            KeyAppearance,
            (int)ChromaSortSettings.Default.Appearance
        );
        if (!Enum.IsDefined(typeof(AppAppearanceMode), appearance))
        {
            appearance = (int)ChromaSortSettings.Default.Appearance;
        }

        return new ChromaSortSettings(
            Palette: (ColorPaletteKind)palette,
            ShowPatterns: _preferences.GetBool(
                KeyPatterns,
                ChromaSortSettings.Default.ShowPatterns
            ),
            LabelMode: (BarLabelMode)labelMode,
            HighContrastBorders: _preferences.GetBool(
                KeyHighContrast,
                ChromaSortSettings.Default.HighContrastBorders
            ),
            ReduceMotion: _preferences.GetBool(
                KeyReduceMotion,
                ChromaSortSettings.Default.ReduceMotion
            ),
            HapticsEnabled: _preferences.GetBool(
                KeyHaptics,
                ChromaSortSettings.Default.HapticsEnabled
            ),
            Appearance: (AppAppearanceMode)appearance
        );
    }
}
