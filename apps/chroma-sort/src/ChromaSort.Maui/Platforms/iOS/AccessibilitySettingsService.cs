using ChromaSort.ViewModels.Services;
using Foundation;
using UIKit;

namespace ChromaSort.Maui.Services;

public sealed class AccessibilitySettingsService : IAccessibilitySettingsService, IDisposable
{
    private readonly NSObject? _reduceMotionObserver;
    private readonly NSObject? _appDidBecomeActiveObserver;

    public event EventHandler? AccessibilitySettingsChanged;

    public AccessibilitySettingsService()
    {
        _reduceMotionObserver = AddObserverBestEffort(
            "UIAccessibilityReduceMotionStatusDidChangeNotification"
        );
        _appDidBecomeActiveObserver = NSNotificationCenter.DefaultCenter.AddObserver(
            UIApplication.DidBecomeActiveNotification,
            _ => AccessibilitySettingsChanged?.Invoke(this, EventArgs.Empty)
        );
    }

    public bool ShouldReduceMotion() => UIAccessibility.IsReduceMotionEnabled;

    private NSObject? AddObserverBestEffort(string notificationName)
    {
        try
        {
            return NSNotificationCenter.DefaultCenter.AddObserver(
                new NSString(notificationName),
                _ => AccessibilitySettingsChanged?.Invoke(this, EventArgs.Empty)
            );
        }
        catch
        {
            return null;
        }
    }

    public void Dispose()
    {
        if (_reduceMotionObserver is not null)
        {
            NSNotificationCenter.DefaultCenter.RemoveObserver(_reduceMotionObserver);
        }

        if (_appDidBecomeActiveObserver is not null)
        {
            NSNotificationCenter.DefaultCenter.RemoveObserver(_appDidBecomeActiveObserver);
        }
    }
}
