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
    private const string RevealAnimationName = "TubeBarReveal";
    private const float RimTopReserve = 12f;

    private readonly Border _frame;
    private readonly GraphicsView _canvasView;
    private readonly TubeDrawable _drawable;
    private readonly SolidColorBrush _backgroundBrush = new(Colors.Transparent);
    private readonly SolidColorBrush _strokeBrush = new(Colors.Transparent);

    private TubeViewModel? _viewModel;
    private Func<ChromaSortSettings>? _getSettings;
    private Func<bool>? _getIsDark;
    private Func<bool>? _getReduceMotion;
    private Action<int>? _onTapped;

    private Color? _lastBackgroundColor;
    private Color? _lastStrokeColor;
    private double _lastStrokeThickness = -1;
    private int _hiddenTopBarsCount;
    private float _liftProgress;
    private bool _wasSelected;
    private int _revealSlot = -1;
    private float _revealProgress = 1f;
    private float _cellHeight;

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
            Background = _backgroundBrush,
            Stroke = _strokeBrush,
            Padding = 0,
            Content = _canvasView,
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
        _revealSlot = -1;
        _revealProgress = 1f;
        _lastBackgroundColor = null;
        _lastStrokeColor = null;
        _lastStrokeThickness = -1;

        if (string.IsNullOrEmpty(_frame.AutomationId))
        {
            _frame.AutomationId = $"Tube_{viewModel.DisplayNumber}";
        }

        viewModel.PresentationUpdated += OnPresentationUpdated;

        SyncFrameAndSemantics();
        _canvasView.Invalidate();
    }

    public void Detach()
    {
        if (_viewModel is not null)
        {
            _viewModel.PresentationUpdated -= OnPresentationUpdated;
            _viewModel = null;
        }

        _getSettings = null;
        _getIsDark = null;
        _getReduceMotion = null;
        _onTapped = null;

        this.AbortAnimation(LiftAnimationName);
        this.AbortAnimation(CompletePopAnimationName);
        CancelReveal();
        TranslationX = 0;
        Scale = 1;
    }

    public void PlayBarReveal(int slotIndex, bool reduceMotion)
    {
        this.AbortAnimation(RevealAnimationName);
        if (reduceMotion || slotIndex < 0 || slotIndex >= Tube.MaxCapacity)
        {
            _revealSlot = -1;
            _revealProgress = 1f;
            _canvasView.Invalidate();
            return;
        }

        _revealSlot = slotIndex;
        _revealProgress = 0f;
        _canvasView.Invalidate();

        Animation reveal = new(
            v =>
            {
                _revealProgress = (float)v;
                _canvasView.Invalidate();
            },
            0,
            1,
            Easing.CubicOut
        );
        reveal.Commit(
            this,
            RevealAnimationName,
            length: 220,
            finished: (_, _) =>
            {
                _revealSlot = -1;
                _revealProgress = 1f;
                _canvasView.Invalidate();
            }
        );
    }

    public void CancelReveal()
    {
        this.AbortAnimation(RevealAnimationName);
        if (_revealSlot >= 0)
        {
            _revealSlot = -1;
            _revealProgress = 1f;
            _canvasView.Invalidate();
        }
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
    /// Sizes this tube for a board cell that exactly fits <paramref name="tallestCapacity"/> bars
    /// and returns its height, so bars are the same size in every tube on the board.
    /// </summary>
    public double FitToCell(double cellHeight, int tallestCapacity)
    {
        _cellHeight = (float)cellHeight;
        int missing = tallestCapacity - (_viewModel?.State.Capacity ?? tallestCapacity);
        (float padBottom, float gap) = GetVerticalSpacing(_cellHeight);
        float slotPitch = (_cellHeight - RimTopReserve - padBottom + gap) / tallestCapacity;
        return cellHeight - (missing * slotPitch);
    }

    private static (float PadBottom, float Gap) GetVerticalSpacing(float cellHeight) =>
        (MathF.Max(6f, cellHeight * 0.045f), MathF.Max(4f, cellHeight * 0.032f));

    /// <summary>
    /// Returns the bar rectangle for <paramref name="slotIndex"/> (0 = bottom)
    /// in this TubeView's local coordinate space.
    /// </summary>
    public RectF GetSlotRectLocal(int slotIndex, float width, float height)
    {
        float padX = MathF.Max(5f, width * 0.09f);
        (float padBottom, float gap) = GetVerticalSpacing(_cellHeight > 0 ? _cellHeight : height);
        float padTop = RimTopReserve;
        int capacity = _viewModel?.State.Capacity ?? Tube.StandardCapacity;

        float usableH = MathF.Max(16f, height - padTop - padBottom - (gap * (capacity - 1)));
        float barH = usableH / capacity;
        float barW = MathF.Max(12f, width - (padX * 2f));

        int fromTop = (capacity - 1) - slotIndex;
        float y = padTop + (fromTop * (barH + gap));
        return new RectF(padX, y, barW, barH);
    }

    private void OnPresentationUpdated(object? sender, bool selectionChanged)
    {
        if (_viewModel is null)
        {
            return;
        }

        if (selectionChanged)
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

        Color bgColor = ChromaPaletteProvider.GetTubeBackground(isDark, highContrast);
        if (_lastBackgroundColor != bgColor)
        {
            _lastBackgroundColor = bgColor;
            _backgroundBrush.Color = bgColor;
        }

        Color strokeColor = ChromaPaletteProvider.GetTubeBorder(
            isDark,
            highContrast,
            _viewModel.IsSelected,
            _viewModel.IsComplete,
            _viewModel.IsHintSource,
            _viewModel.IsHintDestination
        );
        if (_lastStrokeColor != strokeColor)
        {
            _lastStrokeColor = strokeColor;
            _strokeBrush.Color = strokeColor;
        }

        double thickness =
            _viewModel.IsSelected || _viewModel.IsHintSource || _viewModel.IsHintDestination
                ? (highContrast ? 3.5 : 3.0)
            : highContrast ? 2.5
            : _viewModel.IsComplete ? 2.2
            : 1.5;

        if (Math.Abs(_lastStrokeThickness - thickness) > 0.01)
        {
            _lastStrokeThickness = thickness;
            _frame.StrokeThickness = thickness;
        }

        SemanticProperties.SetDescription(_frame, _viewModel.SemanticDescription);
        SemanticProperties.SetHint(_frame, _viewModel.SemanticHint);
    }

    private sealed class TubeDrawable(TubeView owner) : IDrawable
    {
        private static readonly float[] EmptySlotDash = [5f, 4f];
        private static readonly Color BadgeCompleteDark = Color.FromArgb("#30D158");
        private static readonly Color BadgeCompleteLight = Color.FromArgb("#34C759");
        private static readonly Color BadgeCheckDarkInk = Color.FromArgb("#08101E");
        private static readonly Color BadgeHintSourceDark = Color.FromArgb("#FF9F0A");
        private static readonly Color BadgeHintSourceLight = Color.FromArgb("#FF9500");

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

            // Subtle dashed outlines for empty slots so tube capacity reads clearly.
            Color emptyStroke = ChromaPaletteProvider.GetEmptySlotStroke(isDark, highContrast);
            canvas.SaveState();
            canvas.StrokeColor = emptyStroke;
            canvas.StrokeSize = highContrast ? 1.5f : 1f;
            canvas.StrokeDashPattern = EmptySlotDash;

            for (int slot = visibleCount; slot < state.Capacity; slot++)
            {
                RectF emptyRect = owner.GetSlotRectLocal(slot, dirtyRect.Width, dirtyRect.Height);
                float r = MathF.Min(11f, emptyRect.Height * 0.34f);
                canvas.DrawRoundedRectangle(emptyRect, r);
            }

            canvas.RestoreState();

            // Determine which exposed top bars lift upward when selected (never lift hidden bars).
            int hiddenCount = owner._viewModel.HiddenCount;
            int topRun = owner._viewModel.ExposedTopRunLength;
            int liftStartSlot =
                owner._liftProgress > 0.001f ? Math.Max(0, state.Count - topRun) : state.Capacity;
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

                if (slot < hiddenCount)
                {
                    BarPatternDrawer.DrawHiddenBar(canvas, barRect, settings, isDark);
                }
                else if (slot == owner._revealSlot && owner._revealProgress < 1f)
                {
                    DrawFlippingBar(
                        canvas,
                        barRect,
                        state[slot],
                        owner._revealProgress,
                        settings,
                        isDark
                    );
                }
                else
                {
                    BarPatternDrawer.DrawBar(canvas, barRect, state[slot], settings, isDark);
                }
            }

            // Calm non-color-only checkmark badge at top-right rim when tube is complete.
            if (owner._viewModel.IsComplete && owner._hiddenTopBarsCount == 0)
            {
                DrawCompleteBadge(canvas, dirtyRect, isDark);
            }

            // Non-color-only directional chevron badge for Hint source / destination.
            if (owner._viewModel.IsHintSource || owner._viewModel.IsHintDestination)
            {
                DrawHintBadge(canvas, dirtyRect, owner._viewModel.IsHintSource, isDark);
            }
        }

        private static void DrawFlippingBar(
            ICanvas canvas,
            RectF barRect,
            byte colorId,
            float progress,
            ChromaSortSettings settings,
            bool isDark
        )
        {
            const float midPoint = 0.45f;
            bool showingHidden = progress < midPoint;
            float scaleY = showingHidden
                ? 1f - ((progress / midPoint) * 0.92f)
                : 0.08f + (((progress - midPoint) / (1f - midPoint)) * 0.92f);

            float scaledH = MathF.Max(2f, barRect.Height * scaleY);
            RectF flipRect = new(
                barRect.X,
                barRect.Center.Y - (scaledH * 0.5f),
                barRect.Width,
                scaledH
            );

            if (showingHidden)
            {
                BarPatternDrawer.DrawHiddenBar(canvas, flipRect, settings, isDark);
                return;
            }

            BarPatternDrawer.DrawBar(canvas, flipRect, colorId, settings, isDark);

            // Subtle white sheen pulse as the newly revealed bar settles in.
            float phase = (progress - midPoint) / (1f - midPoint);
            float sheenAlpha = (1f - phase) * 0.35f;
            if (sheenAlpha > 0.02f)
            {
                float radius = MathF.Min(11f, flipRect.Height * 0.34f);
                canvas.SaveState();
                canvas.Alpha = sheenAlpha;
                canvas.FillColor = Colors.White;
                canvas.FillRoundedRectangle(flipRect, radius);
                canvas.RestoreState();
            }
        }

        private static void DrawCompleteBadge(ICanvas canvas, RectF dirtyRect, bool isDark)
        {
            float badgeR = 7.5f;
            float cx = dirtyRect.Right - badgeR - 4f;
            float cy = badgeR + 2f;

            canvas.SaveState();
            canvas.FillColor = isDark ? BadgeCompleteDark : BadgeCompleteLight;
            canvas.FillCircle(cx, cy, badgeR);

            canvas.StrokeColor = isDark ? BadgeCheckDarkInk : Colors.White;
            canvas.StrokeSize = 2f;
            canvas.StrokeLineCap = LineCap.Round;
            canvas.DrawLine(cx - 3.2f, cy + 0.2f, cx - 0.8f, cy + 2.8f);
            canvas.DrawLine(cx - 0.8f, cy + 2.8f, cx + 3.6f, cy - 2.6f);
            canvas.RestoreState();
        }

        private static void DrawHintBadge(
            ICanvas canvas,
            RectF dirtyRect,
            bool isSource,
            bool isDark
        )
        {
            float halfW = 5.2f;
            float cx = dirtyRect.Center.X;
            float cy = 7f;

            canvas.SaveState();
            canvas.StrokeColor = isSource
                ? (isDark ? BadgeHintSourceDark : BadgeHintSourceLight)
                : (isDark ? BadgeCompleteDark : BadgeCompleteLight);
            canvas.StrokeSize = 2.4f;
            canvas.StrokeLineCap = LineCap.Round;

            if (isSource)
            {
                canvas.DrawLine(cx - halfW, cy + 2.5f, cx, cy - 2.8f);
                canvas.DrawLine(cx, cy - 2.8f, cx + halfW, cy + 2.5f);
            }
            else
            {
                canvas.DrawLine(cx - halfW, cy - 2.5f, cx, cy + 2.8f);
                canvas.DrawLine(cx, cy + 2.8f, cx + halfW, cy - 2.5f);
            }

            canvas.RestoreState();
        }
    }
}
