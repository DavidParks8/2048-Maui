namespace ChromaSort.Maui.Components;

/// <summary>
/// AbsoluteLayout subclass whose native iOS handler reports post-LayoutSubviews updates
/// so iPhone Duo reserved regions (hinge/fold divisions and camera occlusions) are queried
/// once UIKit settles frame bounds.
/// </summary>
public class AdaptiveGameLayout : AbsoluteLayout
{
    public event EventHandler? NativeLayoutUpdated;

    internal void NotifyNativeLayoutUpdated() => NativeLayoutUpdated?.Invoke(this, EventArgs.Empty);
}
