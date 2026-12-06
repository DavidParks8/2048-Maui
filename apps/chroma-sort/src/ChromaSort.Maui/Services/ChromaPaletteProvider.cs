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
    private static readonly Color[] VibrantFills =
    [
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
    ];

    // Tuned for protanopia/deuteranopia/tritanopia separation using luminance + hue contrast.
    private static readonly Color[] ColorblindSafeFills =
    [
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
    ];

    private static readonly Color[] HighContrastFills =
    [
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
    ];

    public static BarColors GetBarColors(byte colorId, ColorPaletteKind palette)
    {
        Color[] table = palette switch
        {
            ColorPaletteKind.ColorblindSafe => ColorblindSafeFills,
            ColorPaletteKind.HighContrast => HighContrastFills,
            _ => VibrantFills,
        };

        Color fill = table[colorId % table.Length];
        double luminance = (0.2126 * fill.Red) + (0.7152 * fill.Green) + (0.0722 * fill.Blue);
        bool useDarkInk = luminance > 0.54;

        Color textInk = useDarkInk ? Color.FromArgb("#0B1020") : Colors.White;
        Color patternInk = useDarkInk
            ? Color.FromRgba(11, 16, 32, 92)
            : Color.FromRgba(255, 255, 255, 96);
        Color pillFill = useDarkInk
            ? Color.FromRgba(255, 255, 255, 200)
            : Color.FromRgba(11, 16, 32, 165);

        return new BarColors(fill, patternInk, textInk, pillFill);
    }

    public static Color GetTubeBackground(bool isDark, bool highContrast) =>
        (isDark, highContrast) switch
        {
            (true, true) => Color.FromArgb("#050814"),
            (true, false) => Color.FromRgba(28, 36, 56, 178),
            (false, true) => Colors.White,
            (false, false) => Color.FromRgba(255, 255, 255, 214),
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
            return isDark ? Color.FromArgb("#0A84FF") : Color.FromArgb("#007AFF");
        }

        if (isHintSource)
        {
            return isDark ? Color.FromArgb("#FF9F0A") : Color.FromArgb("#FF9500");
        }

        if (isHintDestination)
        {
            return isDark ? Color.FromArgb("#30D158") : Color.FromArgb("#34C759");
        }

        if (isComplete)
        {
            return isDark ? Color.FromArgb("#30D158") : Color.FromArgb("#34C759");
        }

        return (isDark, highContrast) switch
        {
            (true, true) => Color.FromArgb("#E2E8F0"),
            (true, false) => Color.FromRgba(255, 255, 255, 42),
            (false, true) => Color.FromArgb("#0F172A"),
            (false, false) => Color.FromRgba(15, 23, 42, 34),
        };
    }

    public static Color GetEmptySlotStroke(bool isDark, bool highContrast) =>
        (isDark, highContrast) switch
        {
            (true, true) => Color.FromRgba(226, 232, 240, 120),
            (true, false) => Color.FromRgba(148, 163, 184, 52),
            (false, true) => Color.FromRgba(15, 23, 42, 110),
            (false, false) => Color.FromRgba(100, 116, 139, 55),
        };
}
