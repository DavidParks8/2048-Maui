using ChromaSort.ViewModels;
using Microsoft.Maui.Platform;
using UIKit;

namespace ChromaSort.Maui;

public partial class MainPage
{
    private Rect? _clearDisplayBounds;
    private Rect? _activeFoldBounds;
    private bool _hasFoldableDisplay;
    private UIHingeInteraction? _hingeInteraction;
    private IUITraitChangeRegistration? _contentSizeRegistration;
    private UIView? _displayRegionView;

    partial void ConnectDisplayRegions()
    {
        if (RootLayout.Handler?.PlatformView is not UIView view || _displayRegionView == view)
        {
            return;
        }

        DisconnectDisplayRegions();
        _displayRegionView = view;

        _contentSizeRegistration =
            view.RegisterForTraitChanges<UITraitPreferredContentSizeCategory>(
                (_, _) => UpdateResponsiveLayout(force: true)
            );

        if (OperatingSystem.IsIOSVersionAtLeast(27, 1))
        {
            _hingeInteraction = new UIHingeInteraction(
                (_, _) => Dispatcher.Dispatch(() => _displayRegionView?.SetNeedsLayout())
            );
            view.AddInteraction(_hingeInteraction);
        }
    }

    partial void DisconnectDisplayRegions()
    {
        if (_contentSizeRegistration is not null)
        {
            _displayRegionView?.UnregisterForTraitChanges(_contentSizeRegistration);
            _contentSizeRegistration = null;
        }

        if (OperatingSystem.IsIOSVersionAtLeast(27, 1) && _hingeInteraction is not null)
        {
            _displayRegionView?.RemoveInteraction(_hingeInteraction);
            _hingeInteraction.Dispose();
            _hingeInteraction = null;
        }

        _displayRegionView = null;
    }

    partial void UpdateDisplayRegions()
    {
        if (
            !OperatingSystem.IsIOSVersionAtLeast(27, 1)
            || RootLayout.Handler?.PlatformView is not UIView view
            || view.Bounds.Width <= 0
            || view.Bounds.Height <= 0
        )
        {
            return;
        }

        Rect available = view.Bounds.ToRectangle();
        Rect? fold = null;

        using UIViewReservedRegionKind divisionKind = UIViewReservedRegionKind.CreateDivision();
        using UIViewReservedRegionKind occlusionKind = UIViewReservedRegionKind.CreateOcclusion();

        UIViewReservedRegion[] divisions = view.GetReservedRegions(
            divisionKind,
            UIViewReservedRegionQueryOptions.IncludeInactive
        );
        bool hasFoldableDisplay = divisions.Length > 0;
        foreach (UIViewReservedRegion region in divisions)
        {
            if (region.Active)
            {
                fold = GetReservedBounds(region);
                break;
            }
        }

        foreach (UIViewReservedRegion region in view.GetReservedRegions(occlusionKind))
        {
            if (region.Active)
            {
                Rect occluded = GetReservedBounds(region);
                LayoutRect clear = ChromaLayoutCalculator.ExcludeReservedRegion(
                    new LayoutRect(available.X, available.Y, available.Width, available.Height),
                    new LayoutRect(occluded.X, occluded.Y, occluded.Width, occluded.Height)
                );
                available = new Rect(clear.X, clear.Y, clear.Width, clear.Height);
            }
        }

        if (
            _clearDisplayBounds == available
            && _activeFoldBounds == fold
            && _hasFoldableDisplay == hasFoldableDisplay
        )
        {
            return;
        }

        if (
            _hasFoldableDisplay
            && hasFoldableDisplay
            && _activeFoldBounds.HasValue != fold.HasValue
        )
        {
            BeginBoardPostureTransition();
        }

        _animator.CancelFlightAndSnap();
        _clearDisplayBounds = available;
        _activeFoldBounds = fold;
        _hasFoldableDisplay = hasFoldableDisplay;
        UpdateResponsiveLayout();
    }

    partial void PreparePostureLayout()
    {
        _displayRegionView?.SetNeedsLayout();
        _displayRegionView?.LayoutIfNeeded();
    }

    partial void GetDisplayRegions(ref Rect bounds, ref Rect? fold)
    {
        if (_clearDisplayBounds is Rect clear)
        {
            bounds = bounds.Intersect(clear);
        }

        fold = _activeFoldBounds;
    }

    [System.Runtime.Versioning.SupportedOSPlatform("ios27.1")]
    private static Rect GetReservedBounds(UIViewReservedRegion region)
    {
        CoreGraphics.CGRect frame = region.Frame;
        UIEdgeInsets margins = region.Margins;
        return new Rect(
            frame.X - margins.Left,
            frame.Y - margins.Top,
            frame.Width + margins.Left + margins.Right,
            frame.Height + margins.Top + margins.Bottom
        );
    }
}
