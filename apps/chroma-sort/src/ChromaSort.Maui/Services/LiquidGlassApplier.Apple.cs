#if IOS || MACCATALYST
using System.Runtime.CompilerServices;
using ChromaSort.Maui.Components;
using ChromaSort.ViewModels.Services;
using CoreAnimation;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Platform;
using UIKit;

namespace ChromaSort.Maui.Services;

internal sealed class LiquidGlassApplier(IAccessibilitySettingsService accessibilitySettings)
{
    private readonly ConditionalWeakTable<UIView, GlassState> _states = [];
    private readonly HashSet<UIView> _applying = [];

    private sealed class GlassState(UIVisualEffectView effectView)
    {
        public UIVisualEffectView EffectView { get; } = effectView;
        public LiquidGlassEffectType LastType { get; set; }
        public bool LastInteractive { get; set; }
        public Color? LastTintColor { get; set; }
        public nfloat LastAppliedRadius { get; set; }
        public VisualElement? SubscribedElement { get; set; }
    }

    public void Apply(IViewHandler handler, IView view)
    {
        if (handler.PlatformView is not UIView root || view is not BindableObject bindable)
        {
            return;
        }

        if (!_applying.Add(root))
        {
            return;
        }

        try
        {
            ApplyCore(root, view, bindable);
        }
        finally
        {
            _applying.Remove(root);
        }
    }

    private void ApplyCore(UIView root, IView view, BindableObject bindable)
    {
        LiquidGlassEffectType effectType = LiquidGlass.GetEffectType(bindable);
        if (effectType == LiquidGlassEffectType.None)
        {
            Remove(root);
            return;
        }

        root.Opaque = false;
        root.BackgroundColor = UIColor.Clear;
        root.Layer.BackgroundColor = UIColor.Clear.CGColor;

        bool enableShadow = LiquidGlass.GetEnableShadowEffect(bindable);
        root.ClipsToBounds = !enableShadow;

        if (view is VisualElement ve && ve.Background is not null)
        {
            ve.Background = null;
        }

        if (view is Border border)
        {
            border.BackgroundColor = Colors.Transparent;
        }

        bool isInteractive = LiquidGlass.GetIsInteractive(bindable);
        Color? tintColor = LiquidGlass.GetTintColor(bindable);
        bool reduceMotion = accessibilitySettings.ShouldReduceMotion();

        GlassState state = EnsureEffect(root, effectType, isInteractive, tintColor);
        if (view is VisualElement element && !ReferenceEquals(state.SubscribedElement, element))
        {
            UnsubscribeElement(state);
            state.SubscribedElement = element;
            element.SizeChanged += OnHostSizeChanged;
            element.HandlerChanging += OnHostHandlerChanging;
        }

        UpdateCornerRadius(root, view, state, reduceMotion, enableShadow);
        UpdateShadow(root, view, enableShadow);

        // Suppress cross-platform fallback border stroke when Liquid Glass provides the native rim.
        root.Layer.BorderWidth = 0;
        root.Layer.BorderColor = UIColor.Clear.CGColor;
    }

    private void OnHostSizeChanged(object? sender, EventArgs e)
    {
        if (sender is VisualElement ve && ve.Handler is not null)
        {
            ve.Handler.UpdateValue(LiquidGlass.MappingName);
        }
    }

    private void OnHostHandlerChanging(object? sender, HandlerChangingEventArgs e)
    {
        if (e.NewHandler is null && e.OldHandler?.PlatformView is UIView root)
        {
            Remove(root);
        }
    }

    private void UnsubscribeElement(GlassState state)
    {
        if (state.SubscribedElement is null)
        {
            return;
        }

        state.SubscribedElement.SizeChanged -= OnHostSizeChanged;
        state.SubscribedElement.HandlerChanging -= OnHostHandlerChanging;
        state.SubscribedElement = null;
    }

    private GlassState EnsureEffect(
        UIView root,
        LiquidGlassEffectType effectType,
        bool isInteractive,
        Color? tintColor
    )
    {
        if (_states.TryGetValue(root, out GlassState? existing))
        {
            if (
                existing.LastType != effectType
                || existing.LastInteractive != isInteractive
                || !Equals(existing.LastTintColor, tintColor)
            )
            {
                existing.EffectView.Effect = CreateEffect(
                    effectType,
                    isInteractive,
                    ToPlatformTint(tintColor)
                );
                existing.LastType = effectType;
                existing.LastInteractive = isInteractive;
                existing.LastTintColor = tintColor;
            }

            return existing;
        }

        UIVisualEffectView effectView = new(
            CreateEffect(effectType, isInteractive, ToPlatformTint(tintColor))
        )
        {
            TranslatesAutoresizingMaskIntoConstraints = false,
            UserInteractionEnabled = false,
        };
        effectView.Layer.MasksToBounds = true;

        root.InsertSubview(effectView, 0);
        NSLayoutConstraint.ActivateConstraints([
            effectView.TopAnchor.ConstraintEqualTo(root.TopAnchor),
            effectView.LeadingAnchor.ConstraintEqualTo(root.LeadingAnchor),
            effectView.TrailingAnchor.ConstraintEqualTo(root.TrailingAnchor),
            effectView.BottomAnchor.ConstraintEqualTo(root.BottomAnchor),
        ]);

        GlassState state = new(effectView)
        {
            LastType = effectType,
            LastInteractive = isInteractive,
            LastTintColor = tintColor,
        };
        _states.Add(root, state);
        return state;
    }

    private void Remove(UIView root)
    {
        if (!_states.TryGetValue(root, out GlassState? state))
        {
            return;
        }

        UnsubscribeElement(state);

        state.EffectView.RemoveFromSuperview();
        state.EffectView.Dispose();
        _states.Remove(root);

        root.Layer.CornerRadius = 0;
        root.Layer.ShadowOpacity = 0;
        root.Layer.ShadowPath = null;
    }

    private static UIVisualEffect CreateEffect(
        LiquidGlassEffectType effectType,
        bool isInteractive,
        UIColor tint
    )
    {
        if (UIDevice.CurrentDevice.CheckSystemVersion(26, 0))
        {
            UIGlassEffectStyle style =
                effectType == LiquidGlassEffectType.Clear
                    ? UIGlassEffectStyle.Clear
                    : UIGlassEffectStyle.Regular;
            UIGlassEffect glass = UIGlassEffect.Create(style);
            glass.TintColor = tint;
            glass.Interactive = isInteractive;
            return glass;
        }

        return UIBlurEffect.FromStyle(UIBlurEffectStyle.SystemMaterial);
    }

    private static UIColor ToPlatformTint(Color? tint) =>
        tint is not null ? tint.ToPlatform() : UIColor.Clear;

    private static void UpdateCornerRadius(
        UIView root,
        IView view,
        GlassState state,
        bool reduceMotion,
        bool enableShadow
    )
    {
        double radius = ResolveCornerRadius(view);
        if (radius <= 0)
        {
            return;
        }

        nfloat r = (nfloat)radius;
        CoreGraphics.CGRect bounds = root.Bounds;
        if (bounds.Width > 0 && bounds.Height > 0)
        {
            double max = Math.Min(bounds.Width, bounds.Height) / 2.0;
            r = (nfloat)Math.Min(radius, max);
        }

        bool animate = !reduceMotion && state.LastAppliedRadius > 0 && state.LastAppliedRadius != r;
        state.LastAppliedRadius = r;

        void ApplyRadius()
        {
            state.EffectView.Layer.CornerRadius = r;
            state.EffectView.Layer.CornerCurve = CACornerCurve.Continuous;
            root.Layer.CornerRadius = r;
            root.Layer.CornerCurve = CACornerCurve.Continuous;
            root.Layer.MasksToBounds = !enableShadow;

            foreach (CALayer sublayer in root.Layer.Sublayers ?? [])
            {
                sublayer.CornerRadius = r;
                sublayer.CornerCurve = CACornerCurve.Continuous;
                sublayer.MasksToBounds = true;
            }
        }

        if (!animate)
        {
            ApplyRadius();
        }
        else
        {
            CATransaction.Begin();
            CATransaction.AnimationDuration = 0.15;
            ApplyRadius();
            CATransaction.Commit();
        }
    }

    private static double ResolveCornerRadius(IView view)
    {
        if (view is BindableObject bindable)
        {
            double attached = LiquidGlass.GetCornerRadius(bindable);
            if (attached > 0)
            {
                return attached;
            }
        }

        if (view is Border border && border.StrokeShape is RoundRectangle round)
        {
            CornerRadius cr = round.CornerRadius;
            return Math.Max(
                Math.Max(cr.TopLeft, cr.TopRight),
                Math.Max(cr.BottomLeft, cr.BottomRight)
            );
        }

        return 0;
    }

    private static void UpdateShadow(UIView root, IView view, bool enableShadow)
    {
        if (!enableShadow)
        {
            root.Layer.ShadowOpacity = 0;
            root.Layer.ShadowPath = null;
            return;
        }

        root.ClipsToBounds = false;
        root.Layer.MasksToBounds = false;
        root.Layer.ShadowColor = UIColor.Black.CGColor;
        root.Layer.ShadowOpacity = 0.10f;
        root.Layer.ShadowRadius = 14;
        root.Layer.ShadowOffset = new(0, 6);

        nfloat radius = (nfloat)ResolveCornerRadius(view);
        if (root.Bounds.Width > 0 && root.Bounds.Height > 0 && radius > 0)
        {
            nfloat clamped = (nfloat)
                Math.Min(radius, Math.Min(root.Bounds.Width, root.Bounds.Height) / 2.0);
            root.Layer.ShadowPath = UIBezierPath.FromRoundedRect(root.Bounds, clamped).CGPath;
        }
        else
        {
            root.Layer.ShadowPath = null;
        }
    }
}

internal sealed class LiquidGlassInitializer(LiquidGlassApplier applier) : IMauiInitializeService
{
    public void Initialize(IServiceProvider services)
    {
        BorderHandler.Mapper.AppendToMapping(
            LiquidGlass.MappingName,
            (handler, view) => applier.Apply(handler, view)
        );
        BorderHandler.Mapper.AppendToMapping(
            nameof(IView.Background),
            (handler, view) =>
            {
                if (
                    view is BindableObject b
                    && LiquidGlass.GetEffectType(b) != LiquidGlassEffectType.None
                )
                {
                    applier.Apply(handler, view);
                }
            }
        );
        ContentViewHandler.Mapper.AppendToMapping(
            LiquidGlass.MappingName,
            (handler, view) => applier.Apply(handler, view)
        );
    }
}
#endif
