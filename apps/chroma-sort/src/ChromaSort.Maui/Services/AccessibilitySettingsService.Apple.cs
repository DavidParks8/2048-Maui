#if IOS || MACCATALYST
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
        using NSString reduceMotionNotification = new(
            "UIAccessibilityReduceMotionStatusDidChangeNotification"
        );
        _reduceMotionObserver = NSNotificationCenter.DefaultCenter.AddObserver(
            reduceMotionNotification,
            _ => NotifyChangedOnMainThread()
        );
        _appDidBecomeActiveObserver = NSNotificationCenter.DefaultCenter.AddObserver(
            UIApplication.DidBecomeActiveNotification,
            _ => NotifyChangedOnMainThread()
        );
    }

    public bool ShouldReduceMotion() => UIAccessibility.IsReduceMotionEnabled;

    private void NotifyChangedOnMainThread() =>
        MainThread.BeginInvokeOnMainThread(() =>
            AccessibilitySettingsChanged?.Invoke(this, EventArgs.Empty)
        );

    public void Dispose()
    {
        if (_reduceMotionObserver is not null)
        {
            NSNotificationCenter.DefaultCenter.RemoveObserver(_reduceMotionObserver);
            _reduceMotionObserver.Dispose();
        }

        if (_appDidBecomeActiveObserver is not null)
        {
            NSNotificationCenter.DefaultCenter.RemoveObserver(_appDidBecomeActiveObserver);
            _appDidBecomeActiveObserver.Dispose();
        }
    }
}
#endif
