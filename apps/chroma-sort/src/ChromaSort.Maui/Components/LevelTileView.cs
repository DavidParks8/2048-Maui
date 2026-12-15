using System.Globalization;
using ChromaSort.Maui.Resources.Strings;
using ChromaSort.ViewModels;
using Microsoft.Maui.Controls.Shapes;

namespace ChromaSort.Maui.Components;

/// <summary>
/// Lightweight zero-trigger level tile used inside LevelsPage's CollectionView.
/// Replaces per-cell XAML DataTriggers, AppThemeBindings, and repeated SVG parsing
/// with direct property updates and reusable brushes so all 50 tiles render cleanly
/// without navigation stutter.
/// </summary>
public sealed class LevelTileView : Border
{
    private static readonly Color CellBgLight = Color.FromArgb("#FFFFFF");
    private static readonly Color CellBgDark = Color.FromArgb("#1C1C1E");
    private static readonly Color BorderLight = Color.FromArgb("#D1D1D6");
    private static readonly Color BorderDark = Color.FromArgb("#38383A");
    private static readonly Color SuccessLight = Color.FromArgb("#34C759");
    private static readonly Color SuccessDark = Color.FromArgb("#30D158");
    private static readonly Color AccentLight = Color.FromArgb("#007AFF");
    private static readonly Color AccentDark = Color.FromArgb("#0A84FF");
    private static readonly Color SecondaryTextLight = Color.FromArgb("#636366");
    private static readonly Color SecondaryTextDark = Color.FromArgb("#AEAEB2");
    private static readonly Color LockStrokeColor = Color.FromArgb("#8E8E93");
    private static readonly SolidColorBrush LockStrokeBrush = new(LockStrokeColor);
    private static readonly Geometry? LockGeometry =
        new PathGeometryConverter().ConvertFromInvariantString(
            "M3.5,5.5 V3.8 A2.5,2.5 0 0 1 8.5,3.8 V5.5 M2,5.5 H10 V11 H2 Z"
        ) as Geometry;

    private readonly Action<long> _onSelected;
    private readonly Func<bool> _getIsDark;
    private readonly SolidColorBrush _bgBrush = new(Colors.Transparent);
    private readonly SolidColorBrush _strokeBrush = new(Colors.Transparent);
    private readonly Grid _root;
    private readonly VerticalStackLayout _stack;
    private readonly Label _seedLabel;
    private readonly Label _movesLabel;
    private Microsoft.Maui.Controls.Shapes.Path? _lockIcon;
    private Label? _mysteryBadge;

    private Color? _lastBg;
    private Color? _lastStroke;
    private double _lastStrokeThickness = -1;

    public LevelTileView(Action<long> onSelected, Func<bool> getIsDark)
    {
        _onSelected = onSelected;
        _getIsDark = getIsDark;

        StrokeShape = new RoundRectangle { CornerRadius = 14 };
        StrokeThickness = 1;
        Background = _bgBrush;
        Stroke = _strokeBrush;
        MinimumHeightRequest = 64;
        VerticalOptions = LayoutOptions.Fill;
        Padding = new Thickness(6, 8);
        AutomationProperties.SetIsInAccessibleTree(this, true);

        TapGestureRecognizer tap = new();
        tap.Tapped += (_, _) =>
        {
            if (BindingContext is LevelTileItem { IsUnlocked: true } item)
            {
                _onSelected(item.Seed);
            }
        };
        GestureRecognizers.Add(tap);

        _seedLabel = new Label
        {
            FontSize = 16,
            FontAttributes = FontAttributes.Bold,
            HorizontalTextAlignment = TextAlignment.Center,
            LineBreakMode = LineBreakMode.TailTruncation,
        };
        AutomationProperties.SetIsInAccessibleTree(_seedLabel, false);

        _movesLabel = new Label
        {
            FontSize = 11,
            HorizontalTextAlignment = TextAlignment.Center,
            LineBreakMode = LineBreakMode.TailTruncation,
            IsVisible = false,
        };
        AutomationProperties.SetIsInAccessibleTree(_movesLabel, false);

        _stack = new VerticalStackLayout
        {
            Spacing = 2,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
            InputTransparent = true,
            Children = { _seedLabel, _movesLabel },
        };

        _root = new Grid { InputTransparent = true, Children = { _stack } };

        Content = _root;
    }

    protected override void OnBindingContextChanged()
    {
        base.OnBindingContextChanged();
        if (BindingContext is LevelTileItem item)
        {
            ApplyItem(item, _getIsDark());
        }
    }

    private void ApplyItem(LevelTileItem item, bool isDark)
    {
        IsEnabled = item.IsUnlocked;
        Opacity = item.IsLocked ? 0.42 : 1.0;
        SemanticProperties.SetDescription(this, item.SemanticDescription);

        Color bg = item.IsCurrent
            ? (isDark ? AccentDark : AccentLight)
            : (isDark ? CellBgDark : CellBgLight);
        if (_lastBg != bg)
        {
            _lastBg = bg;
            _bgBrush.Color = bg;
        }

        Color stroke =
            item.IsCurrent ? Colors.Transparent
            : item.IsCompleted ? (isDark ? SuccessDark : SuccessLight)
            : (isDark ? BorderDark : BorderLight);
        if (_lastStroke != stroke)
        {
            _lastStroke = stroke;
            _strokeBrush.Color = stroke;
        }

        double thickness =
            item.IsCurrent ? 0
            : item.IsCompleted ? 2
            : 1;
        if (Math.Abs(_lastStrokeThickness - thickness) > 0.01)
        {
            _lastStrokeThickness = thickness;
            StrokeThickness = thickness;
        }

        _seedLabel.Text = item.Seed.ToString(CultureInfo.InvariantCulture);
        _seedLabel.TextColor =
            item.IsCurrent ? Colors.White
            : item.IsCompleted ? (isDark ? SuccessDark : SuccessLight)
            : (isDark ? Colors.White : Colors.Black);

        if (item.HasMovesBadge)
        {
            _movesLabel.Text = item.MovesBadgeText;
            _movesLabel.TextColor = item.IsCurrent
                ? Colors.White
                : (isDark ? SecondaryTextDark : SecondaryTextLight);
            _movesLabel.Opacity = item.IsCurrent ? 0.88 : 1.0;
            _movesLabel.IsVisible = true;
        }
        else if (_movesLabel.IsVisible)
        {
            _movesLabel.IsVisible = false;
        }

        if (item.IsLocked)
        {
            if (_lockIcon is null)
            {
                _lockIcon = CreatePadlockIcon();
                _stack.Children.Add(_lockIcon);
            }
            else if (!_lockIcon.IsVisible)
            {
                _lockIcon.IsVisible = true;
            }
        }
        else if (_lockIcon is not null && _lockIcon.IsVisible)
        {
            _lockIcon.IsVisible = false;
        }

        if (item.IsMystery)
        {
            if (_mysteryBadge is null)
            {
                _mysteryBadge = new Label
                {
                    Text = AppStrings.MysteryBadgeText,
                    FontSize = 10,
                    FontAttributes = FontAttributes.Bold,
                    FontAutoScalingEnabled = false,
                    HorizontalOptions = LayoutOptions.End,
                    VerticalOptions = LayoutOptions.Start,
                    Margin = new Thickness(0, -4, -1, 0),
                    InputTransparent = true,
                };
                AutomationProperties.SetIsInAccessibleTree(_mysteryBadge, false);
                _root.Children.Add(_mysteryBadge);
            }

            _mysteryBadge.TextColor =
                item.IsCurrent ? Colors.White
                : item.IsLocked ? LockStrokeColor
                : (isDark ? AccentDark : AccentLight);
            _mysteryBadge.Opacity = item.IsCurrent ? 0.85 : 1.0;
            _mysteryBadge.IsVisible = true;
        }
        else if (_mysteryBadge is not null && _mysteryBadge.IsVisible)
        {
            _mysteryBadge.IsVisible = false;
        }
    }

    private static Microsoft.Maui.Controls.Shapes.Path CreatePadlockIcon()
    {
        Microsoft.Maui.Controls.Shapes.Path icon = new()
        {
            Data = LockGeometry,
            Stroke = LockStrokeBrush,
            StrokeThickness = 1.3,
            StrokeLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            WidthRequest = 12,
            HeightRequest = 13,
            HorizontalOptions = LayoutOptions.Center,
        };
        AutomationProperties.SetIsInAccessibleTree(icon, false);
        return icon;
    }
}
