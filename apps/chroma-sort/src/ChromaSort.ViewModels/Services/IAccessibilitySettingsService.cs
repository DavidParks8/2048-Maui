namespace ChromaSort.ViewModels.Services;

public interface IAccessibilitySettingsService
{
    event EventHandler? AccessibilitySettingsChanged;
    bool ShouldReduceMotion();
}
