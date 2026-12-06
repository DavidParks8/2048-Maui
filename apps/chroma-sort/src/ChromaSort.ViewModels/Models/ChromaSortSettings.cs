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
    private static readonly string[] NumberLabels =
    [
        "1",
        "2",
        "3",
        "4",
        "5",
        "6",
        "7",
        "8",
        "9",
        "10",
        "11",
        "12",
    ];

    private static readonly string[] LetterLabels =
    [
        "A",
        "B",
        "C",
        "D",
        "E",
        "F",
        "G",
        "H",
        "I",
        "J",
        "K",
        "L",
    ];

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

    /// <summary>
    /// Returns a pre-allocated bar label string for 60/120 FPS draw paths without heap allocation.
    /// </summary>
    public static string GetBarLabel(byte colorId, BarLabelMode mode) =>
        mode switch
        {
            BarLabelMode.Numbers when colorId < NumberLabels.Length => NumberLabels[colorId],
            BarLabelMode.Letters when colorId < LetterLabels.Length => LetterLabels[colorId],
            _ => string.Empty,
        };
}
