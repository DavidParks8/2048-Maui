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

    private sealed class GlassEffectView(UIVisualEffect effect) : UIVisualEffectView(effect)
    {
        private CoreGraphics.CGRect _lastBounds;
        private bool _lastUsesNativeGlass;
        private bool _lastEnableShadow;
        private bool _hasAppliedGeometry;

        public double CornerRadius { get; set; }
        public bool UsesNativeGlass { get; set; }
        public bool EnableShadow { get; set; }
        public nfloat LastAppliedRadius { get; set; }

        public override void LayoutSubviews()
        {
            base.LayoutSubviews();
            ApplyGeometry(animate: false);
        }

        public void ApplyGeometry(bool animate)
        {
            if (CornerRadius <= 0 || Bounds.Width <= 0 || Bounds.Height <= 0)
            {
                return;
            }

            double max = Math.Min(Bounds.Width, Bounds.Height) / 2.0;
            nfloat r = (nfloat)Math.Min(CornerRadius, max);

            if (
                _hasAppliedGeometry
                && _lastBounds == Bounds
                && LastAppliedRadius == r
                && _lastUsesNativeGlass == UsesNativeGlass
                && _lastEnableShadow == EnableShadow
            )
            {
                return;
            }

            bool shouldAnimate = animate && LastAppliedRadius > 0 && LastAppliedRadius != r;
            _hasAppliedGeometry = true;
            _lastBounds = Bounds;
            LastAppliedRadius = r;
            _lastUsesNativeGlass = UsesNativeGlass;
            _lastEnableShadow = EnableShadow;

            void Apply()
            {
                if (UsesNativeGlass && UIDevice.CurrentDevice.CheckSystemVersion(26, 0))
                {
                    Layer.MasksToBounds = false;
                    Layer.CornerRadius = 0;
                    CornerConfiguration = UICornerConfiguration.CreateCorners(
                        UICornerRadius.CreateFixed(r)
                    );
                }
                else
                {
                    Layer.CornerRadius = r;
                    Layer.CornerCurve = CACornerCurve.Continuous;
                    Layer.MasksToBounds = true;
                }

                if (Superview is UIView root)
                {
                    root.Layer.CornerRadius = r;
                    root.Layer.CornerCurve = CACornerCurve.Continuous;
                    root.Layer.MasksToBounds = !EnableShadow;

                    if (EnableShadow)
                    {
                        root.Layer.ShadowPath = UIBezierPath.FromRoundedRect(root.Bounds, r).CGPath;
                    }
                    else
                    {
                        root.Layer.ShadowPath = null;
                    }
                }
            }

            if (!shouldAnimate)
            {
                Apply();
            }
            else
            {
                CATransaction.Begin();
                CATransaction.AnimationDuration = 0.15;
                Apply();
                CATransaction.Commit();
            }
        }
    }

    private sealed class GlassState(GlassEffectView effectView)
    {
        public GlassEffectView EffectView { get; } = effectView;
        public LiquidGlassEffectType LastType { get; set; }
        public bool LastInteractive { get; set; }
        public Color? LastTintColor { get; set; }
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

        // On macOS/iOS 26+, UIGlassEffect uses UICornerConfiguration and must not have
        // MasksToBounds/CornerRadius forced onto its internal backdrop layers or child views.
        bool usesNativeGlass =
            effectType is LiquidGlassEffectType.Regular or LiquidGlassEffectType.Clear
            && UIDevice.CurrentDevice.CheckSystemVersion(26, 0);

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
            element.HandlerChanging += OnHostHandlerChanging;
        }

        state.EffectView.CornerRadius = ResolveCornerRadius(view);
        state.EffectView.UsesNativeGlass = usesNativeGlass;
        state.EffectView.EnableShadow = enableShadow;
        UpdateShadow(root, enableShadow);
        state.EffectView.ApplyGeometry(animate: !reduceMotion);

        root.Layer.BorderWidth = 0;
        root.Layer.BorderColor = UIColor.Clear.CGColor;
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
                ApplyEffectContentTint(existing.EffectView, effectType, tintColor);
                existing.LastType = effectType;
                existing.LastInteractive = isInteractive;
                existing.LastTintColor = tintColor;
            }

            // BorderHandler.MapContent calls ClearSubviews(), which removes our effectView
            // if Background mapped before Content. Re-attach at index 0 whenever detached.
            if (existing.EffectView.Superview != root)
            {
                AttachEffectView(root, existing.EffectView);
            }
            else if (root.Subviews.Length > 0 && root.Subviews[0] != existing.EffectView)
            {
                root.SendSubviewToBack(existing.EffectView);
            }

            return existing;
        }

        GlassEffectView effectView = new(
            CreateEffect(effectType, isInteractive, ToPlatformTint(tintColor))
        )
        {
            TranslatesAutoresizingMaskIntoConstraints = false,
            UserInteractionEnabled = false,
        };
        ApplyEffectContentTint(effectView, effectType, tintColor);
        AttachEffectView(root, effectView);

        GlassState state = new(effectView)
        {
            LastType = effectType,
            LastInteractive = isInteractive,
            LastTintColor = tintColor,
        };
        _states.Add(root, state);
        return state;
    }

    private static void AttachEffectView(UIView root, GlassEffectView effectView)
    {
        root.InsertSubview(effectView, 0);
        NSLayoutConstraint.ActivateConstraints([
            effectView.TopAnchor.ConstraintEqualTo(root.TopAnchor),
            effectView.LeadingAnchor.ConstraintEqualTo(root.LeadingAnchor),
            effectView.TrailingAnchor.ConstraintEqualTo(root.TrailingAnchor),
            effectView.BottomAnchor.ConstraintEqualTo(root.BottomAnchor),
        ]);
    }

    private static void ApplyEffectContentTint(
        UIVisualEffectView effectView,
        LiquidGlassEffectType effectType,
        Color? tintColor
    )
    {
        if (effectType == LiquidGlassEffectType.Modal)
        {
            effectView.ContentView.BackgroundColor =
                tintColor?.ToPlatform() ?? UIColor.SecondarySystemBackground.ColorWithAlpha(0.78f);
        }
        else if (!UIDevice.CurrentDevice.CheckSystemVersion(26, 0) && tintColor is not null)
        {
            effectView.ContentView.BackgroundColor = tintColor.ToPlatform();
        }
        else
        {
            effectView.ContentView.BackgroundColor = UIColor.Clear;
        }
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
        UIColor? tint
    )
    {
        if (effectType == LiquidGlassEffectType.Modal)
        {
            return UIBlurEffect.FromStyle(UIBlurEffectStyle.SystemThickMaterial);
        }

        if (UIDevice.CurrentDevice.CheckSystemVersion(26, 0))
        {
            UIGlassEffectStyle style =
                effectType == LiquidGlassEffectType.Clear
                    ? UIGlassEffectStyle.Clear
                    : UIGlassEffectStyle.Regular;
            UIGlassEffect glass = UIGlassEffect.Create(style);
            if (tint is not null)
            {
                glass.TintColor = tint;
            }

            glass.Interactive = isInteractive;
            return glass;
        }

        return UIBlurEffect.FromStyle(UIBlurEffectStyle.SystemMaterial);
    }

    private static UIColor? ToPlatformTint(Color? tint) => tint?.ToPlatform();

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

    private static void UpdateShadow(UIView root, bool enableShadow)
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
        root.Layer.ShadowOpacity = 0.14f;
        root.Layer.ShadowRadius = 16;
        root.Layer.ShadowOffset = new(0, 6);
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
        BorderHandler.Mapper.AppendToMapping(
            nameof(IBorderView.Content),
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
        BorderHandler.Mapper.AppendToMapping(
            nameof(IView.IsEnabled),
            (handler, view) =>
            {
                if (handler.PlatformView is UIView platformView)
                {
                    if (view.IsEnabled)
                    {
                        platformView.AccessibilityTraits &= ~UIAccessibilityTrait.NotEnabled;
                    }
                    else
                    {
                        platformView.AccessibilityTraits |= UIAccessibilityTrait.NotEnabled;
                    }
                }
            }
        );
        ContentViewHandler.Mapper.AppendToMapping(
            LiquidGlass.MappingName,
            (handler, view) => applier.Apply(handler, view)
        );
        PickerHandler.Mapper.AppendToMapping(
            "AppleSettingsPicker",
            (handler, _) =>
            {
                handler.PlatformView.BorderStyle = UITextBorderStyle.None;
                handler.PlatformView.BackgroundColor = UIColor.Clear;
            }
        );
    }
}
#endif
