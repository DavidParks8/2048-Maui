using ChromaSort.ViewModels;

namespace ChromaSort.Maui.Services;

public readonly record struct BarColors(
    Color Fill,
    Color PatternInk,
    Color TextInk,
    Color PillFill
);

/// <summary>
/// Curated 12-color palettes across Vibrant, Colorblind Safe (Okabe-Ito / Tol inspired),
/// and High Contrast modes, each tuned for readable overlays and distinct luminance steps.
/// </summary>
public static class ChromaPaletteProvider
{
    private static readonly Color DarkInk = Color.FromArgb("#0B1020");
    private static readonly Color DarkPatternInk = Color.FromRgba(11, 16, 32, 92);
    private static readonly Color LightPatternInk = Color.FromRgba(255, 255, 255, 96);
    private static readonly Color LightPillFill = Color.FromRgba(255, 255, 255, 200);
    private static readonly Color DarkPillFill = Color.FromRgba(11, 16, 32, 165);

    private static readonly Color TubeBgDarkHighContrast = Color.FromArgb("#050814");
    private static readonly Color TubeBgDark = Color.FromRgba(28, 36, 56, 178);
    private static readonly Color TubeBgLight = Color.FromRgba(255, 255, 255, 214);

    private static readonly Color BorderSelectedDark = Color.FromArgb("#0A84FF");
    private static readonly Color BorderSelectedLight = Color.FromArgb("#007AFF");
    private static readonly Color BorderHintSourceDark = Color.FromArgb("#FF9F0A");
    private static readonly Color BorderHintSourceLight = Color.FromArgb("#FF9500");
    private static readonly Color BorderCompleteDark = Color.FromArgb("#30D158");
    private static readonly Color BorderCompleteLight = Color.FromArgb("#34C759");
    private static readonly Color BorderDefaultDarkHighContrast = Color.FromArgb("#E2E8F0");
    private static readonly Color BorderDefaultDark = Color.FromRgba(255, 255, 255, 42);
    private static readonly Color BorderDefaultLightHighContrast = Color.FromArgb("#0F172A");
    private static readonly Color BorderDefaultLight = Color.FromRgba(15, 23, 42, 34);

    private static readonly Color EmptySlotDarkHighContrast = Color.FromRgba(226, 232, 240, 120);
    private static readonly Color EmptySlotDark = Color.FromRgba(148, 163, 184, 52);
    private static readonly Color EmptySlotLightHighContrast = Color.FromRgba(15, 23, 42, 110);
    private static readonly Color EmptySlotLight = Color.FromRgba(100, 116, 139, 55);

    private static readonly BarColors[] VibrantColors = BuildTable([
        Color.FromArgb("#E63946"), // 0 Red
        Color.FromArgb("#2563EB"), // 1 Blue
        Color.FromArgb("#F5B700"), // 2 Amber
        Color.FromArgb("#16A34A"), // 3 Green
        Color.FromArgb("#7C3AED"), // 4 Purple
        Color.FromArgb("#0891B2"), // 5 Teal
        Color.FromArgb("#EA580C"), // 6 Orange
        Color.FromArgb("#EC4899"), // 7 Pink
        Color.FromArgb("#64748B"), // 8 Slate
        Color.FromArgb("#65A30D"), // 9 Lime
        Color.FromArgb("#3730A3"), // 10 Indigo
        Color.FromArgb("#FB7185"), // 11 Coral
    ]);

    // Tuned for protanopia/deuteranopia/tritanopia separation using luminance + hue contrast.
    private static readonly BarColors[] ColorblindSafeColors = BuildTable([
        Color.FromArgb("#D55E00"), // 0 Vermilion
        Color.FromArgb("#0072B2"), // 1 Deep Blue
        Color.FromArgb("#F0E442"), // 2 Bright Yellow
        Color.FromArgb("#009E73"), // 3 Bluish Green
        Color.FromArgb("#CC79A7"), // 4 Reddish Purple
        Color.FromArgb("#56B4E9"), // 5 Sky Blue
        Color.FromArgb("#E69F00"), // 6 Orange
        Color.FromArgb("#882255"), // 7 Wine
        Color.FromArgb("#4A5568"), // 8 Dark Slate
        Color.FromArgb("#999933"), // 9 Olive
        Color.FromArgb("#332288"), // 10 Deep Indigo
        Color.FromArgb("#44AA99"), // 11 Seafoam Teal
    ]);

    private static readonly BarColors[] HighContrastColors = BuildTable([
        Color.FromArgb("#C8102E"), // 0 Crimson
        Color.FromArgb("#0047AB"), // 1 Cobalt
        Color.FromArgb("#FFD400"), // 2 Pure Yellow
        Color.FromArgb("#007A3D"), // 3 Deep Green
        Color.FromArgb("#6A0DAD"), // 4 Deep Violet
        Color.FromArgb("#00A3C4"), // 5 Bright Cyan
        Color.FromArgb("#FF6A00"), // 6 Pure Orange
        Color.FromArgb("#D81B60"), // 7 Vivid Magenta
        Color.FromArgb("#334155"), // 8 Charcoal
        Color.FromArgb("#76B900"), // 9 High-Vis Lime
        Color.FromArgb("#1D2D6F"), // 10 Navy
        Color.FromArgb("#F8FAFC"), // 11 Crisp Ice White
    ]);

    private static BarColors[] BuildTable(Color[] fills)
    {
        var table = new BarColors[fills.Length];
        for (int i = 0; i < fills.Length; i++)
        {
            Color fill = fills[i];
            double luminance = (0.2126 * fill.Red) + (0.7152 * fill.Green) + (0.0722 * fill.Blue);
            bool useDarkInk = luminance > 0.54;
            table[i] = new BarColors(
                fill,
                useDarkInk ? DarkPatternInk : LightPatternInk,
                useDarkInk ? DarkInk : Colors.White,
                useDarkInk ? LightPillFill : DarkPillFill
            );
        }

        return table;
    }

    public static BarColors GetBarColors(byte colorId, ColorPaletteKind palette)
    {
        BarColors[] table = palette switch
        {
            ColorPaletteKind.ColorblindSafe => ColorblindSafeColors,
            ColorPaletteKind.HighContrast => HighContrastColors,
            _ => VibrantColors,
        };

        return table[colorId % table.Length];
    }

    public static Color GetTubeBackground(bool isDark, bool highContrast) =>
        (isDark, highContrast) switch
        {
            (true, true) => TubeBgDarkHighContrast,
            (true, false) => TubeBgDark,
            (false, true) => Colors.White,
            (false, false) => TubeBgLight,
        };

    public static Color GetTubeBorder(
        bool isDark,
        bool highContrast,
        bool isSelected,
        bool isComplete,
        bool isHintSource,
        bool isHintDestination
    )
    {
        if (isSelected)
        {
            return isDark ? BorderSelectedDark : BorderSelectedLight;
        }

        if (isHintSource)
        {
            return isDark ? BorderHintSourceDark : BorderHintSourceLight;
        }

        if (isHintDestination || isComplete)
        {
            return isDark ? BorderCompleteDark : BorderCompleteLight;
        }

        return (isDark, highContrast) switch
        {
            (true, true) => BorderDefaultDarkHighContrast,
            (true, false) => BorderDefaultDark,
            (false, true) => BorderDefaultLightHighContrast,
            (false, false) => BorderDefaultLight,
        };
    }

    public static Color GetEmptySlotStroke(bool isDark, bool highContrast) =>
        (isDark, highContrast) switch
        {
            (true, true) => EmptySlotDarkHighContrast,
            (true, false) => EmptySlotDark,
            (false, true) => EmptySlotLightHighContrast,
            (false, false) => EmptySlotLight,
        };
}
