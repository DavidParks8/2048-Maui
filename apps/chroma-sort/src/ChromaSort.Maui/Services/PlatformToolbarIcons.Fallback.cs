#if !IOS && !MACCATALYST
namespace ChromaSort.Maui.Services;

public static partial class PlatformToolbarIcons
{
    public static partial ImageSource? CreateSettingsIcon(bool isDark) => null;
}
#endif
