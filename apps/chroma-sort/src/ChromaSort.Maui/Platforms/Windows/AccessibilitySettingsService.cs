using ChromaSort.ViewModels.Services;
using Windows.UI.ViewManagement;

namespace ChromaSort.Maui.Services;

public sealed class AccessibilitySettingsService : IAccessibilitySettingsService, IDisposable
{
    private readonly UISettings _uiSettings = new();

    public event EventHandler? AccessibilitySettingsChanged;

    public AccessibilitySettingsService()
    {
        _uiSettings.AnimationsEnabledChanged += OnChanged;
    }

    public bool ShouldReduceMotion()
    {
        try
        {
            return !_uiSettings.AnimationsEnabled;
        }
        catch
        {
            return false;
        }
    }

    private void OnChanged(UISettings sender, object args) =>
        MainThread.BeginInvokeOnMainThread(() =>
            AccessibilitySettingsChanged?.Invoke(this, EventArgs.Empty)
        );

    public void Dispose() => _uiSettings.AnimationsEnabledChanged -= OnChanged;
}
