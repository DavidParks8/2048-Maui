namespace ChromaSort.Maui.Services;

/// <summary>
/// Provides native SF Symbol icons on Apple platforms for native Liquid Glass toolbar items,
/// returning null on other platforms so text labels render cleanly without extra assets.
/// </summary>
public static partial class PlatformToolbarIcons
{
    public static partial ImageSource? CreateSettingsIcon(bool isDark);
}
