namespace ChromaSort.Maui.Components;

public enum LiquidGlassEffectType
{
    None = 0,
    Regular = 1,
    Clear = 2,
    Modal = 3,
}

/// <summary>
/// Attached properties that apply native Apple Liquid Glass (iOS/MacCatalyst 26+ UIGlassEffect)
/// to controls and floating surfaces, gracefully ignored on non-Apple platforms.
/// </summary>
public static class LiquidGlass
{
    internal const string MappingName = "ChromaLiquidGlass";

    public static readonly BindableProperty EffectTypeProperty = BindableProperty.CreateAttached(
        "EffectType",
        typeof(LiquidGlassEffectType),
        typeof(LiquidGlass),
        LiquidGlassEffectType.None,
        propertyChanged: OnLiquidGlassPropertyChanged
    );

    public static readonly BindableProperty CornerRadiusProperty = BindableProperty.CreateAttached(
        "CornerRadius",
        typeof(double),
        typeof(LiquidGlass),
        20d,
        propertyChanged: OnLiquidGlassPropertyChanged
    );

    public static readonly BindableProperty EnableShadowEffectProperty =
        BindableProperty.CreateAttached(
            "EnableShadowEffect",
            typeof(bool),
            typeof(LiquidGlass),
            true,
            propertyChanged: OnLiquidGlassPropertyChanged
        );

    public static readonly BindableProperty IsInteractiveProperty = BindableProperty.CreateAttached(
        "IsInteractive",
        typeof(bool),
        typeof(LiquidGlass),
        false,
        propertyChanged: OnLiquidGlassPropertyChanged
    );

    public static readonly BindableProperty TintColorProperty = BindableProperty.CreateAttached(
        "TintColor",
        typeof(Color),
        typeof(LiquidGlass),
        null,
        propertyChanged: OnLiquidGlassPropertyChanged
    );

    public static LiquidGlassEffectType GetEffectType(BindableObject view) =>
        (LiquidGlassEffectType)view.GetValue(EffectTypeProperty);

    public static void SetEffectType(BindableObject view, LiquidGlassEffectType value) =>
        view.SetValue(EffectTypeProperty, value);

    public static double GetCornerRadius(BindableObject view) =>
        (double)view.GetValue(CornerRadiusProperty);

    public static void SetCornerRadius(BindableObject view, double value) =>
        view.SetValue(CornerRadiusProperty, value);

    public static bool GetEnableShadowEffect(BindableObject view) =>
        (bool)view.GetValue(EnableShadowEffectProperty);

    public static void SetEnableShadowEffect(BindableObject view, bool value) =>
        view.SetValue(EnableShadowEffectProperty, value);

    public static bool GetIsInteractive(BindableObject view) =>
        (bool)view.GetValue(IsInteractiveProperty);

    public static void SetIsInteractive(BindableObject view, bool value) =>
        view.SetValue(IsInteractiveProperty, value);

    public static Color? GetTintColor(BindableObject view) =>
        (Color?)view.GetValue(TintColorProperty);

    public static void SetTintColor(BindableObject view, Color? value) =>
        view.SetValue(TintColorProperty, value);

    private static void OnLiquidGlassPropertyChanged(
        BindableObject bindable,
        object oldValue,
        object newValue
    )
    {
        if (bindable is VisualElement element && element.Handler is not null)
        {
            element.Handler.UpdateValue(MappingName);
        }
    }
}
