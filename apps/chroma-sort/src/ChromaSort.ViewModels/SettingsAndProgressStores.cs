using System.Text.Json;
using ChromaSort.Core;
using ChromaSort.ViewModels.Services;

namespace ChromaSort.ViewModels;

public enum ColorPaletteKind
{
    Vibrant = 0,
    ColorblindSafe = 1,
    HighContrast = 2,
}

public enum BarLabelMode
{
    None = 0,
    Numbers = 1,
    Letters = 2,
}

public enum AppAppearanceMode
{
    System = 0,
    Light = 1,
    Dark = 2,
}

public sealed record ChromaSortSettings(
    ColorPaletteKind Palette,
    bool ShowPatterns,
    BarLabelMode LabelMode,
    bool HighContrastBorders,
    bool ReduceMotion,
    bool HapticsEnabled,
    AppAppearanceMode Appearance
)
{
    public static ChromaSortSettings Default { get; } =
        new(
            Palette: ColorPaletteKind.Vibrant,
            ShowPatterns: false,
            LabelMode: BarLabelMode.None,
            HighContrastBorders: false,
            ReduceMotion: false,
            HapticsEnabled: true,
            Appearance: AppAppearanceMode.System
        );

    public static string GetBarLabel(byte colorId, BarLabelMode mode) =>
        mode switch
        {
            BarLabelMode.Numbers => (colorId + 1).ToString(
                System.Globalization.CultureInfo.InvariantCulture
            ),
            BarLabelMode.Letters when colorId < 26 => ((char)('A' + colorId)).ToString(),
            _ => string.Empty,
        };
}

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

public sealed class GameProgressStore
{
    private const string KeySavedGame = "chromasort.progress.currentGame";
    private const string KeyCompletedSeeds = "chromasort.progress.completedSeeds";
    private const string KeyLastSeed = "chromasort.progress.lastSeed";
    private const int MaxStoredCompletedSeeds = 10_000;

    private readonly IPreferencesService _preferences;
    private readonly HashSet<long> _completedSeeds;

    public GameProgressStore(IPreferencesService preferences)
    {
        _preferences = preferences;
        _completedSeeds = LoadCompletedSeeds();
    }

    public bool IsCompleted(long seed) => _completedSeeds.Contains(seed);

    public int CompletedCount => _completedSeeds.Count;

    public void MarkCompleted(long seed)
    {
        if (!_completedSeeds.Add(seed))
        {
            return;
        }

        long[] ordered = _completedSeeds.Order().TakeLast(MaxStoredCompletedSeeds).ToArray();
        if (ordered.Length < _completedSeeds.Count)
        {
            _completedSeeds.Clear();
            foreach (long s in ordered)
            {
                _completedSeeds.Add(s);
            }
        }

        string json = JsonSerializer.Serialize(
            new CompletedSeedsDto(ordered),
            ChromaSortJsonContext.Default.CompletedSeedsDto
        );
        _preferences.SetString(KeyCompletedSeeds, json);
    }

    public void SaveCurrentGame(ChromaSortGameEngine engine)
    {
        _preferences.SetLong(KeyLastSeed, engine.Seed);
        string json = JsonSerializer.Serialize(
            engine.CreateSaveDto(),
            ChromaSortJsonContext.Default.GameSaveDto
        );
        _preferences.SetString(KeySavedGame, json);
    }

    public ChromaSortGameEngine LoadOrCreateInitialGame()
    {
        string? json = _preferences.GetString(KeySavedGame);
        if (!string.IsNullOrWhiteSpace(json))
        {
            try
            {
                GameSaveDto? dto = JsonSerializer.Deserialize(
                    json,
                    ChromaSortJsonContext.Default.GameSaveDto
                );
                ChromaSortGameEngine? restored = ChromaSortGameEngine.TryRestore(dto);
                if (restored is not null)
                {
                    return restored;
                }
            }
            catch (JsonException)
            {
                // Corrupt save falls back cleanly to last valid seed.
            }
        }

        long seed = Math.Clamp(
            _preferences.GetLong(KeyLastSeed, LevelGenerator.MinSeed),
            LevelGenerator.MinSeed,
            LevelGenerator.MaxSeed
        );
        return ChromaSortGameEngine.FromSeed(seed);
    }

    private HashSet<long> LoadCompletedSeeds()
    {
        HashSet<long> result = [];
        string? json = _preferences.GetString(KeyCompletedSeeds);
        if (string.IsNullOrWhiteSpace(json))
        {
            return result;
        }

        try
        {
            CompletedSeedsDto? dto = JsonSerializer.Deserialize(
                json,
                ChromaSortJsonContext.Default.CompletedSeedsDto
            );
            if (dto?.Seeds is not null)
            {
                foreach (long seed in dto.Seeds)
                {
                    if (seed >= LevelGenerator.MinSeed && seed <= LevelGenerator.MaxSeed)
                    {
                        result.Add(seed);
                    }
                }
            }
        }
        catch (JsonException)
        {
            // Ignore malformed history.
        }

        return result;
    }
}
