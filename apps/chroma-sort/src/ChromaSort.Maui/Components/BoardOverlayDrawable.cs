using ChromaSort.Core;
using ChromaSort.Maui.Services;
using ChromaSort.ViewModels;
using Microsoft.Maui.Graphics;

namespace ChromaSort.Maui.Components;

/// <summary>
/// Single pre-allocated GraphicsView overlay drawable that renders:
/// 1) Parabolic flying bars during swaps/moves and Undo (one tube's worth at most)
/// 2) Expanding color-matched completion burst ring when a tube completes
/// 3) Zero-allocation bar-shaped confetti burst when the level is cleared.
/// </summary>
public sealed class BoardOverlayDrawable(Func<ChromaSortSettings> getSettings, Func<bool> getIsDark)
    : IDrawable
{
    public const int MaxFlyingBars = Tube.MaxCapacity;
    public const int ConfettiCount = 56;

    public struct FlyingBarState
    {
        public bool Active;
        public byte ColorId;
        public RectF CurrentRect;
        public float RotationDegrees;
        public float Opacity;
    }

    public struct BurstRingState
    {
        public bool Active;
        public float CenterX;
        public float CenterY;
        public float BaseRadius;
        public float Progress;
        public Color Color;
    }

    public struct ConfettiParticle
    {
        public float X;
        public float Y;
        public float Vx;
        public float Vy;
        public float Width;
        public float Height;
        public float Angle;
        public float Spin;
        public byte ColorId;
    }

    private readonly FlyingBarState[] _flyingBars = new FlyingBarState[MaxFlyingBars];
    private readonly ConfettiParticle[] _confetti = new ConfettiParticle[ConfettiCount];
    private BurstRingState _burstRing;
    private bool _confettiActive;
    private float _confettiAlpha;

    public Span<FlyingBarState> FlyingBars => _flyingBars;

    public ref BurstRingState BurstRing => ref _burstRing;

    public Span<ConfettiParticle> Confetti => _confetti;

    public bool IsConfettiActive
    {
        get => _confettiActive;
        set => _confettiActive = value;
    }

    public float ConfettiAlpha
    {
        get => _confettiAlpha;
        set => _confettiAlpha = value;
    }

    public void ClearFlyingBars()
    {
        Array.Clear(_flyingBars);
    }

    public void ClearAll()
    {
        Array.Clear(_flyingBars);
        _burstRing = default;
        _confettiActive = false;
        _confettiAlpha = 0f;
    }

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        ChromaSortSettings settings = getSettings();
        bool isDark = getIsDark();

        // 1. Per-tube completion burst ring.
        if (_burstRing.Active)
        {
            float p = Math.Clamp(_burstRing.Progress, 0f, 1f);
            float radius = _burstRing.BaseRadius * (0.65f + (p * 0.9f));
            float alpha = (1f - p) * 0.85f;
            canvas.SaveState();
            canvas.Alpha = alpha;
            canvas.StrokeColor = _burstRing.Color;
            canvas.StrokeSize = MathF.Max(1.5f, 5f * (1f - (p * 0.6f)));
            canvas.DrawCircle(_burstRing.CenterX, _burstRing.CenterY, radius);
            canvas.RestoreState();
        }

        // 2. Flying bars during transfer/undo.
        for (int i = 0; i < _flyingBars.Length; i++)
        {
            ref readonly FlyingBarState bar = ref _flyingBars[i];
            if (!bar.Active)
            {
                continue;
            }

            canvas.SaveState();
            if (MathF.Abs(bar.RotationDegrees) > 0.01f)
            {
                canvas.Rotate(
                    bar.RotationDegrees,
                    bar.CurrentRect.Center.X,
                    bar.CurrentRect.Center.Y
                );
            }

            BarPatternDrawer.DrawBar(
                canvas,
                bar.CurrentRect,
                bar.ColorId,
                settings,
                isDark,
                bar.Opacity
            );
            canvas.RestoreState();
        }

        // 3. Level-cleared bar confetti celebration.
        if (_confettiActive && _confettiAlpha > 0.01f)
        {
            for (int i = 0; i < _confetti.Length; i++)
            {
                ref readonly ConfettiParticle p = ref _confetti[i];
                BarColors colors = ChromaPaletteProvider.GetBarColors(p.ColorId, settings.Palette);

                canvas.SaveState();
                canvas.Alpha = _confettiAlpha;
                canvas.Translate(p.X, p.Y);
                canvas.Rotate(p.Angle);
                canvas.FillColor = colors.Fill;
                canvas.FillRoundedRectangle(-p.Width / 2f, -p.Height / 2f, p.Width, p.Height, 3f);
                canvas.RestoreState();
            }
        }
    }
}
