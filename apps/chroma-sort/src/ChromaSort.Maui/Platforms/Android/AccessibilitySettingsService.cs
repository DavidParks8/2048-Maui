using Android.Content;
using Android.Provider;
using ChromaSort.ViewModels.Services;

namespace ChromaSort.Maui.Services;

public sealed class AccessibilitySettingsService : IAccessibilitySettingsService
{
    public event EventHandler? AccessibilitySettingsChanged
    {
        add { }
        remove { }
    }

    public bool ShouldReduceMotion()
    {
        Context? context = Platform.CurrentActivity ?? Android.App.Application.Context;
        if (context?.ContentResolver is null)
        {
            return false;
        }

        try
        {
            float scale = Settings.Global.GetFloat(
                context.ContentResolver,
                Settings.Global.AnimatorDurationScale,
                1f
            );
            return scale == 0f;
        }
        catch
        {
            return false;
        }
    }
}
