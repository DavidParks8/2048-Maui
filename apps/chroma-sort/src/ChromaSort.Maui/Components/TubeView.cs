using System.ComponentModel;
using ChromaSort.Core;
using ChromaSort.Maui.Services;
using ChromaSort.ViewModels;
using Microsoft.Maui.Controls.Shapes;

namespace ChromaSort.Maui.Components;

/// <summary>
/// Accessible native tube container wrapping a single zero-allocation GraphicsView
/// for crisp vector bars, patterns, lift animation on selection, and completion badge.
/// Decorative canvas internals are hidden from screen readers so VoiceOver/TalkBack
/// reads each tube as one atomic button with a rich summary.
/// </summary>
public sealed class TubeView : ContentView
{
    private const string LiftAnimationName = "TubeLift";
    private const string CompletePopAnimationName = "TubeCompletePop";
    private const float RimTopReserve = 12f;

    private readonly Border _frame;
    private readonly GraphicsView _canvasView;
    private readonly TubeDrawable _drawable;

    private TubeViewModel? _viewModel;
    private Func<ChromaSortSettings>? _getSettings;
    private Func<bool>? _getIsDark;
    private Func<bool>? _getReduceMotion;
    private Action<int>? _onTapped;

    private int _hiddenTopBarsCount;
    private float _liftProgress;
    private bool _wasSelected;

    public int TubeIndex => _viewModel?.Index ?? -1;

    public bool IsComplete => _viewModel?.IsComplete == true;

    public bool IsBoundTo(TubeViewModel vm) => ReferenceEquals(_viewModel, vm);

    public TubeView()
    {
        _drawable = new TubeDrawable(this);
        _canvasView = new GraphicsView { Drawable = _drawable, InputTransparent = true };
        AutomationProperties.SetIsInAccessibleTree(_canvasView, false);

        _frame = new Border
        {
            StrokeThickness = 1.5,
            StrokeShape = new RoundRectangle { CornerRadius = 20 },
            Padding = 0,
            Content = _canvasView,
            Shadow = new Shadow
            {
                Brush = Brush.Black,
                Offset = new Point(0, 4),
                Radius = 12,
                Opacity = 0.08f,
            },
        };
        AutomationProperties.SetIsInAccessibleTree(_frame, true);

        TapGestureRecognizer tap = new();
        tap.Tapped += (_, _) =>
        {
            if (_viewModel is not null)
            {
                _onTapped?.Invoke(_viewModel.Index);
            }
        };
        _frame.GestureRecognizers.Add(tap);

        Content = _frame;
    }

    public void Bind(
        TubeViewModel viewModel,
        Func<ChromaSortSettings> getSettings,
        Func<bool> getIsDark,
        Func<bool> getReduceMotion,
        Action<int> onTapped
    )
    {
        Detach();

        _viewModel = viewModel;
        _getSettings = getSettings;
        _getIsDark = getIsDark;
        _getReduceMotion = getReduceMotion;
        _onTapped = onTapped;
        _hiddenTopBarsCount = 0;
        _wasSelected = viewModel.IsSelected;
        _liftProgress = viewModel.IsSelected ? 1f : 0f;

        _frame.AutomationId = $"Tube_{viewModel.DisplayNumber}";
        viewModel.PropertyChanged += OnViewModelPropertyChanged;

        SyncFrameAndSemantics();
        _canvasView.Invalidate();
    }

    public void Detach()
    {
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _viewModel = null;
        }

        this.AbortAnimation(LiftAnimationName);
        this.AbortAnimation(CompletePopAnimationName);
        TranslationX = 0;
        Scale = 1;
    }

    public void SetHiddenTopBarsCount(int count)
    {
        int clamped = Math.Max(0, count);
        if (_hiddenTopBarsCount == clamped)
        {
            return;
        }

        _hiddenTopBarsCount = clamped;
        _canvasView.Invalidate();
    }

    public void RefreshVisuals()
    {
        SyncFrameAndSemantics();
        _canvasView.Invalidate();
    }

    public void PlayCompletionPop(bool reduceMotion)
    {
        this.AbortAnimation(CompletePopAnimationName);
        Scale = 1;
        if (reduceMotion)
        {
            return;
        }

        Animation pop = new();
        pop.Add(0.0, 0.45, new Animation(v => Scale = v, 1.0, 1.07, Easing.CubicOut));
        pop.Add(0.45, 1.0, new Animation(v => Scale = v, 1.07, 1.0, Easing.CubicInOut));
        pop.Commit(this, CompletePopAnimationName, length: 240);
    }

    /// <summary>
    /// Returns the bar rectangle for <paramref name="slotIndex"/> (0 = bottom, 3 = top)
    /// in this TubeView's local coordinate space.
    /// </summary>
    public RectF GetSlotRectLocal(int slotIndex, float width, float height)
    {
        float padX = MathF.Max(5f, width * 0.09f);
        float padBottom = MathF.Max(6f, height * 0.045f);
        float padTop = RimTopReserve;
        float gap = MathF.Max(4f, height * 0.032f);

        float usableH = MathF.Max(16f, height - padTop - padBottom - (gap * (Tube.Capacity - 1)));
        float barH = usableH / Tube.Capacity;
        float barW = MathF.Max(12f, width - (padX * 2f));

        // Slot 0 rests at the bottom; slot 3 is at the top.
        int fromTop = (Tube.Capacity - 1) - slotIndex;
        float y = padTop + (fromTop * (barH + gap));
        return new RectF(padX, y, barW, barH);
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_viewModel is null)
        {
            return;
        }

        if (e.PropertyName == nameof(TubeViewModel.IsSelected))
        {
            AnimateLift(_viewModel.IsSelected);
        }

        SyncFrameAndSemantics();
        _canvasView.Invalidate();
    }

    private void AnimateLift(bool selected)
    {
        if (_wasSelected == selected)
        {
            return;
        }

        _wasSelected = selected;
        this.AbortAnimation(LiftAnimationName);

        float target = selected ? 1f : 0f;
        if (_getReduceMotion?.Invoke() == true)
        {
            _liftProgress = target;
            _canvasView.Invalidate();
            return;
        }

        float start = _liftProgress;
        Animation anim = new(
            v =>
            {
                _liftProgress = (float)v;
                _canvasView.Invalidate();
            },
            start,
            target,
            selected ? Easing.CubicOut : Easing.CubicIn
        );
        anim.Commit(this, LiftAnimationName, length: selected ? 120u : 95u);
    }

    private void SyncFrameAndSemantics()
    {
        if (_viewModel is null)
        {
            return;
        }

        ChromaSortSettings settings = _getSettings?.Invoke() ?? ChromaSortSettings.Default;
        bool isDark = _getIsDark?.Invoke() ?? false;
        bool highContrast =
            settings.HighContrastBorders || settings.Palette == ColorPaletteKind.HighContrast;

        _frame.Background = new SolidColorBrush(
            ChromaPaletteProvider.GetTubeBackground(isDark, highContrast)
        );
        _frame.Stroke = new SolidColorBrush(
            ChromaPaletteProvider.GetTubeBorder(
                isDark,
                highContrast,
                _viewModel.IsSelected,
                _viewModel.IsComplete,
                _viewModel.IsHintSource,
                _viewModel.IsHintDestination
            )
        );

        _frame.StrokeThickness =
            _viewModel.IsSelected || _viewModel.IsHintSource || _viewModel.IsHintDestination
                ? (highContrast ? 3.5 : 3.0)
            : highContrast ? 2.5
            : _viewModel.IsComplete ? 2.2
            : 1.5;

        SemanticProperties.SetDescription(_frame, _viewModel.SemanticDescription);
        SemanticProperties.SetHint(_frame, _viewModel.SemanticHint);
    }

    private sealed class TubeDrawable(TubeView owner) : IDrawable
    {
        private static readonly float[] EmptySlotDash = [5f, 4f];

        public void Draw(ICanvas canvas, RectF dirtyRect)
        {
            if (owner._viewModel is null || dirtyRect.Width <= 4f || dirtyRect.Height <= 4f)
            {
                return;
            }

            ChromaSortSettings settings =
                owner._getSettings?.Invoke() ?? ChromaSortSettings.Default;
            bool isDark = owner._getIsDark?.Invoke() ?? false;
            bool highContrast =
                settings.HighContrastBorders || settings.Palette == ColorPaletteKind.HighContrast;

            Tube state = owner._viewModel.State;
            int visibleCount = Math.Max(0, state.Count - owner._hiddenTopBarsCount);

            // Subtle dashed outlines for empty slots so tube capacity (4) reads clearly.
            Color emptyStroke = ChromaPaletteProvider.GetEmptySlotStroke(isDark, highContrast);
            canvas.SaveState();
            canvas.StrokeColor = emptyStroke;
            canvas.StrokeSize = highContrast ? 1.5f : 1f;
            canvas.StrokeDashPattern = EmptySlotDash;

            for (int slot = visibleCount; slot < Tube.Capacity; slot++)
            {
                RectF emptyRect = owner.GetSlotRectLocal(slot, dirtyRect.Width, dirtyRect.Height);
                float r = MathF.Min(11f, emptyRect.Height * 0.34f);
                canvas.DrawRoundedRectangle(emptyRect, r);
            }

            canvas.RestoreState();

            // Determine which top bars lift upward when selected.
            int topRun = state.TopRunLength;
            int liftStartSlot =
                owner._liftProgress > 0.001f ? Math.Max(0, state.Count - topRun) : Tube.Capacity;
            float liftOffset = owner._liftProgress * 8f;

            for (int slot = 0; slot < visibleCount; slot++)
            {
                RectF barRect = owner.GetSlotRectLocal(slot, dirtyRect.Width, dirtyRect.Height);
                if (slot >= liftStartSlot)
                {
                    barRect = new RectF(
                        barRect.X,
                        MathF.Max(2f, barRect.Y - liftOffset),
                        barRect.Width,
                        barRect.Height
                    );
                }

                BarPatternDrawer.DrawBar(canvas, barRect, state[slot], settings, isDark);
            }

            // Calm non-color-only checkmark badge at top-right rim when tube is complete.
            if (owner._viewModel.IsComplete && owner._hiddenTopBarsCount == 0)
            {
                DrawCompleteBadge(canvas, dirtyRect, isDark);
            }

            // Non-color-only badge for Hint source ("FROM") / destination ("TO").
            if (owner._viewModel.IsHintSource || owner._viewModel.IsHintDestination)
            {
                DrawHintBadge(canvas, dirtyRect, owner._viewModel.IsHintSource, isDark);
            }
        }

        private static void DrawCompleteBadge(ICanvas canvas, RectF dirtyRect, bool isDark)
        {
            float badgeR = 7.5f;
            float cx = dirtyRect.Right - badgeR - 4f;
            float cy = badgeR + 2f;

            canvas.SaveState();
            canvas.FillColor = isDark ? Color.FromArgb("#34D399") : Color.FromArgb("#16A34A");
            canvas.FillCircle(cx, cy, badgeR);

            canvas.StrokeColor = isDark ? Color.FromArgb("#08101E") : Colors.White;
            canvas.StrokeSize = 2f;
            canvas.StrokeLineCap = LineCap.Round;
            canvas.StrokeLineJoin = LineJoin.Round;

            PathF check = new();
            check.MoveTo(cx - 3.2f, cy + 0.2f);
            check.LineTo(cx - 0.8f, cy + 2.8f);
            check.LineTo(cx + 3.6f, cy - 2.6f);
            canvas.DrawPath(check);
            canvas.RestoreState();
        }

        private static void DrawHintBadge(
            ICanvas canvas,
            RectF dirtyRect,
            bool isSource,
            bool isDark
        )
        {
            float size = 10f;
            float cx = dirtyRect.Center.X;
            float cy = 7f;

            canvas.SaveState();
            canvas.FillColor = isSource
                ? (isDark ? Color.FromArgb("#FBBF24") : Color.FromArgb("#D97706"))
                : (isDark ? Color.FromArgb("#4ADE80") : Color.FromArgb("#16A34A"));

            PathF arrow = new();
            if (isSource)
            {
                // Upward chevron (pick from here)
                arrow.MoveTo(cx - (size * 0.55f), cy + 3f);
                arrow.LineTo(cx, cy - 3.5f);
                arrow.LineTo(cx + (size * 0.55f), cy + 3f);
            }
            else
            {
                // Downward chevron (drop here)
                arrow.MoveTo(cx - (size * 0.55f), cy - 3f);
                arrow.LineTo(cx, cy + 3.5f);
                arrow.LineTo(cx + (size * 0.55f), cy - 3f);
            }

            arrow.Close();
            canvas.FillPath(arrow);
            canvas.RestoreState();
        }
    }
}
