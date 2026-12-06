using ChromaSort.Maui.Components;
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Platform;

namespace ChromaSort.Maui.Platforms.iOS;

public class AdaptiveGameLayoutHandler : LayoutHandler
{
    protected override LayoutView CreatePlatformView() =>
        new NativeGameLayout((AdaptiveGameLayout)VirtualView) { CrossPlatformLayout = VirtualView };

    private sealed class NativeGameLayout(AdaptiveGameLayout layout) : LayoutView
    {
        public override void LayoutSubviews()
        {
            base.LayoutSubviews();
            layout.NotifyNativeLayoutUpdated();
        }
    }
}
