using ChromaSort.Core;
using ChromaSort.Maui.Components;
using ChromaSort.ViewModels;
using Microsoft.Maui.Graphics;

namespace ChromaSort.Maui.Services;

/// <summary>
/// Orchestrates bar-swap/transfer parabolic flights, invalid-tap shakes, single-tube
/// completion bursts, and level-cleared confetti + staggered wave celebrations on a
/// single pre-allocated GraphicsView overlay. Rapid taps safely cancel and snap.
/// </summary>
public sealed class BoardAnimationCoordinator
{
    private const string FlightAnimationName = "ChromaBarFlight";
    private const string BurstAnimationName = "ChromaTubeBurst";
    private const string ConfettiAnimationName = "ChromaWinConfetti";
    private const string WaveAnimationName = "ChromaWinWave";
    private const string ShakeAnimationName = "ChromaInvalidShake";

    private readonly GraphicsView _overlayView;
    private readonly BoardOverlayDrawable _drawable;
    private readonly RectF[] _flightStarts = new RectF[BoardOverlayDrawable.MaxFlyingBars];
    private readonly RectF[] _flightEnds = new RectF[BoardOverlayDrawable.MaxFlyingBars];
    private readonly float[] _flightPeaks = new float[BoardOverlayDrawable.MaxFlyingBars];

    private TubeView? _activeDestinationTube;
    private int _flightRevision;
    private int _confettiRevision;
    private bool _flightActive;

    public BoardAnimationCoordinator(GraphicsView overlayView, BoardOverlayDrawable drawable)
    {
        _overlayView = overlayView;
        _drawable = drawable;
    }

    public void CancelFlightAndSnap()
    {
        _flightRevision++;
        _flightActive = false;
        _overlayView.AbortAnimation(FlightAnimationName);
        _overlayView.AbortAnimation(BurstAnimationName);
        _drawable.ClearFlyingBars();
        _drawable.BurstRing = default;

        if (_activeDestinationTube is not null)
        {
            _activeDestinationTube.SetHiddenTopBarsCount(0);
            _activeDestinationTube = null;
        }

        SyncOverlayVisibility();
        if (_overlayView.Opacity > 0)
        {
            _overlayView.Invalidate();
        }
    }

    public void CancelAll(IReadOnlyList<TubeView> tubes)
    {
        CancelFlightAndSnap();
        _confettiRevision++;
        _overlayView.AbortAnimation(ConfettiAnimationName);
        _overlayView.AbortAnimation(WaveAnimationName);
        _drawable.ClearAll();

        for (int i = 0; i < tubes.Count; i++)
        {
            tubes[i].SetHiddenTopBarsCount(0);
            tubes[i].CancelReveal();
            tubes[i].AbortAnimation(ShakeAnimationName);
            tubes[i].TranslationX = 0;
            tubes[i].Scale = 1;
        }

        _overlayView.Opacity = 0;
    }

    private void SyncOverlayVisibility()
    {
        // Use Opacity (not IsVisible) so toggling idle state never triggers a Grid re-layout
        // on frame 0 and preserves valid overlay dimensions for confetti/flight coordinates.
        double target =
            _flightActive || _drawable.BurstRing.Active || _drawable.IsConfettiActive ? 1 : 0;
        if (_overlayView.Opacity != target)
        {
            _overlayView.Opacity = target;
        }
    }

    public void AnimateMove(
        BarMoveAnimationEventArgs e,
        IReadOnlyList<TubeView> tubes,
        ColorPaletteKind palette,
        bool reduceMotion,
        Action? onVictoryModalReady
    )
    {
        // Rapid taps cleanly finish the previous in-flight transfer first.
        CancelFlightAndSnap();

        if (
            (uint)e.FromTube >= (uint)tubes.Count
            || (uint)e.ToTube >= (uint)tubes.Count
            || e.Count <= 0
        )
        {
            if (e.IsLevelWon)
            {
                onVictoryModalReady?.Invoke();
            }

            return;
        }

        TubeView fromView = tubes[e.FromTube];
        TubeView toView = tubes[e.ToTube];

        if (
            reduceMotion
            || fromView.Width <= 1
            || fromView.Height <= 1
            || toView.Width <= 1
            || toView.Height <= 1
        )
        {
            toView.SetHiddenTopBarsCount(0);
            if (e.IsLevelWon)
            {
                onVictoryModalReady?.Invoke();
            }

            return;
        }

        int revision = ++_flightRevision;
        int barCount = Math.Min(e.Count, BoardOverlayDrawable.MaxFlyingBars);

        // Pre-compute start and destination rectangles in BoardContainer/Overlay coordinate space.
        // Top-most bar of the moved run flies first so bars cascade naturally.
        for (int i = 0; i < barCount; i++)
        {
            int sourceSlot = e.FromStartSlot + (barCount - 1 - i);
            int destSlot = e.ToStartSlot + i;

            RectF localStart = fromView.GetSlotRectLocal(
                sourceSlot,
                (float)fromView.Width,
                (float)fromView.Height
            );
            RectF localEnd = toView.GetSlotRectLocal(
                destSlot,
                (float)toView.Width,
                (float)toView.Height
            );

            RectF start = new(
                (float)fromView.X + localStart.X,
                (float)fromView.Y + localStart.Y,
                localStart.Width,
                localStart.Height
            );
            RectF end = new(
                (float)toView.X + localEnd.X,
                (float)toView.Y + localEnd.Y,
                localEnd.Width,
                localEnd.Height
            );

            _flightStarts[i] = start;
            _flightEnds[i] = end;

            float highestTop = MathF.Min((float)fromView.Y, (float)toView.Y);
            float liftHeight = MathF.Max(22f, start.Height * 0.9f);
            _flightPeaks[i] = MathF.Max(4f, highestTop - liftHeight);
        }

        _activeDestinationTube = toView;
        _flightActive = true;
        SyncOverlayVisibility();
        toView.SetHiddenTopBarsCount(barCount);

        if (e.RevealedSourceSlot >= 0 && !e.IsUndo)
        {
            fromView.PlayBarReveal(e.RevealedSourceSlot, reduceMotion);
        }

        const double perBarDurationMs = 230;
        const double staggerMs = 42;
        double totalDurationMs = perBarDurationMs + ((barCount - 1) * staggerMs);
        float tiltDirection = _flightEnds[0].Center.X >= _flightStarts[0].Center.X ? 1f : -1f;

        Animation flight = new(
            progress =>
            {
                if (revision != _flightRevision)
                {
                    return;
                }

                double elapsedMs = progress * totalDurationMs;
                int stillInFlight = 0;
                Span<BoardOverlayDrawable.FlyingBarState> flying = _drawable.FlyingBars;

                for (int i = 0; i < barCount; i++)
                {
                    double localT = (elapsedMs - (i * staggerMs)) / perBarDurationMs;
                    if (localT < 0)
                    {
                        flying[i] = new BoardOverlayDrawable.FlyingBarState
                        {
                            Active = true,
                            ColorId = e.Color,
                            CurrentRect = _flightStarts[i],
                            RotationDegrees = 0f,
                            Opacity = 1f,
                        };
                        stillInFlight++;
                        continue;
                    }

                    if (localT >= 1.0)
                    {
                        flying[i].Active = false;
                        continue;
                    }

                    stillInFlight++;
                    float t = (float)EaseInOutCubic(localT);
                    float inv = 1f - t;

                    RectF startRect = _flightStarts[i];
                    RectF endRect = _flightEnds[i];
                    float peakY = _flightPeaks[i];

                    // Quadratic Bezier arc from source slot -> lifted midpoint -> destination slot.
                    float midX = (startRect.X + endRect.X) * 0.5f;
                    float x =
                        (inv * inv * startRect.X) + (2f * inv * t * midX) + (t * t * endRect.X);
                    float y =
                        (inv * inv * startRect.Y) + (2f * inv * t * peakY) + (t * t * endRect.Y);
                    float w = startRect.Width + ((endRect.Width - startRect.Width) * t);
                    float h = startRect.Height + ((endRect.Height - startRect.Height) * t);

                    // Subtle aerodynamic tilt mid-arc that flattens on landing.
                    float tilt = MathF.Sin(t * MathF.PI) * 5.5f * tiltDirection;

                    flying[i] = new BoardOverlayDrawable.FlyingBarState
                    {
                        Active = true,
                        ColorId = e.Color,
                        CurrentRect = new RectF(x, y, w, h),
                        RotationDegrees = tilt,
                        Opacity = 1f,
                    };
                }

                // Reveal each bar on the destination tube the moment it lands!
                toView.SetHiddenTopBarsCount(stillInFlight);
                _overlayView.Invalidate();
            },
            0,
            1
        );

        flight.Commit(
            _overlayView,
            FlightAnimationName,
            length: (uint)totalDurationMs,
            finished: (_, _) =>
            {
                if (revision != _flightRevision)
                {
                    return;
                }

                _flightActive = false;
                _drawable.ClearFlyingBars();
                toView.SetHiddenTopBarsCount(0);
                _activeDestinationTube = null;

                if (e.DestinationCompleted && !e.IsUndo)
                {
                    PlayTubeCompleteBurst(toView, e.Color, palette, reduceMotion: false);
                }

                if (e.IsLevelWon)
                {
                    PlayLevelVictoryCelebration(tubes, palette, onVictoryModalReady);
                }

                SyncOverlayVisibility();
                if (_overlayView.Opacity > 0)
                {
                    _overlayView.Invalidate();
                }
            }
        );
    }

    public void AnimateInvalidMove(TubeView target, bool reduceMotion)
    {
        target.AbortAnimation(ShakeAnimationName);
        target.TranslationX = 0;
        if (reduceMotion)
        {
            return;
        }

        Animation shake = new();
        shake.Add(0.0, 0.25, new Animation(v => target.TranslationX = v, 0, -6));
        shake.Add(0.25, 0.55, new Animation(v => target.TranslationX = v, -6, 6));
        shake.Add(0.55, 0.80, new Animation(v => target.TranslationX = v, 6, -3));
        shake.Add(0.80, 1.0, new Animation(v => target.TranslationX = v, -3, 0));
        shake.Commit(target, ShakeAnimationName, length: 180);
    }

    private void PlayTubeCompleteBurst(
        TubeView completedTube,
        byte colorId,
        ColorPaletteKind palette,
        bool reduceMotion
    )
    {
        completedTube.PlayCompletionPop(reduceMotion);
        if (reduceMotion)
        {
            return;
        }

        BarColors colors = ChromaPaletteProvider.GetBarColors(colorId, palette);
        _drawable.BurstRing = new BoardOverlayDrawable.BurstRingState
        {
            Active = true,
            CenterX = (float)(completedTube.X + (completedTube.Width * 0.5)),
            CenterY = (float)(completedTube.Y + (completedTube.Height * 0.5)),
            BaseRadius = (float)(Math.Max(completedTube.Width, completedTube.Height) * 0.42),
            Progress = 0f,
            Color = colors.Fill,
        };
        SyncOverlayVisibility();

        int revision = _flightRevision;
        Animation burst = new(
            p =>
            {
                if (revision != _flightRevision)
                {
                    return;
                }

                _drawable.BurstRing.Progress = (float)p;
                _overlayView.Invalidate();
            },
            0,
            1,
            Easing.CubicOut
        );
        burst.Commit(
            _overlayView,
            BurstAnimationName,
            length: 280,
            finished: (_, _) =>
            {
                if (revision == _flightRevision)
                {
                    _drawable.BurstRing.Active = false;
                    SyncOverlayVisibility();
                    if (_overlayView.Opacity > 0)
                    {
                        _overlayView.Invalidate();
                    }
                }
            }
        );
    }

    private void PlayLevelVictoryCelebration(
        IReadOnlyList<TubeView> tubes,
        ColorPaletteKind palette,
        Action? onVictoryModalReady
    )
    {
        int revision = ++_confettiRevision;
        _overlayView.AbortAnimation(ConfettiAnimationName);
        _overlayView.AbortAnimation(WaveAnimationName);

        // Deterministic single-timeline staggered wave across completed tubes (no fire-and-forget tasks).
        int completedCount = 0;
        for (int i = 0; i < tubes.Count; i++)
        {
            if (tubes[i].IsComplete)
            {
                completedCount++;
            }
        }

        if (completedCount > 0)
        {
            const double popDurationMs = 240;
            const double stepDelayMs = 32;
            double totalWaveMs = popDurationMs + ((completedCount - 1) * stepDelayMs);
            Animation wave = new();
            int step = 0;

            for (int i = 0; i < tubes.Count; i++)
            {
                TubeView tube = tubes[i];
                if (!tube.IsComplete)
                {
                    continue;
                }

                double start = (step * stepDelayMs) / totalWaveMs;
                double mid = ((step * stepDelayMs) + (popDurationMs * 0.45)) / totalWaveMs;
                double end = Math.Min(1.0, ((step * stepDelayMs) + popDurationMs) / totalWaveMs);
                wave.Add(
                    start,
                    mid,
                    new Animation(v => tube.Scale = v, 1.0, 1.07, Easing.CubicOut)
                );
                wave.Add(
                    mid,
                    end,
                    new Animation(v => tube.Scale = v, 1.07, 1.0, Easing.CubicInOut)
                );
                step++;
            }

            wave.Commit(_overlayView, WaveAnimationName, length: (uint)totalWaveMs);
        }

        // Seed deterministic bar-shaped confetti burst from board center in active palette colors.
        float width = (float)Math.Max(200, _overlayView.Width);
        float height = (float)Math.Max(200, _overlayView.Height);
        float originX = width * 0.5f;
        float originY = height * 0.42f;

        SplitMix64 rng = new(0xC0FFEE_2048UL ^ (ulong)revision);
        Span<BoardOverlayDrawable.ConfettiParticle> particles = _drawable.Confetti;

        for (int i = 0; i < particles.Length; i++)
        {
            float angle =
                ((float)i / particles.Length) * MathF.PI * 2f + ((rng.NextInt(100) - 50) * 0.004f);
            float speed = 150f + rng.NextInt(240);
            particles[i] = new BoardOverlayDrawable.ConfettiParticle
            {
                X = originX + (rng.NextInt(60) - 30),
                Y = originY + (rng.NextInt(40) - 20),
                Vx = MathF.Cos(angle) * speed,
                Vy = (MathF.Sin(angle) * speed) - 140f,
                Width = 10f + rng.NextInt(10),
                Height = 4.5f + rng.NextInt(4),
                Angle = rng.NextInt(360),
                Spin = (rng.NextInt(2) == 0 ? 1f : -1f) * (160f + rng.NextInt(260)),
                ColorId = (byte)rng.NextInt(Tube.MaxColorCount),
            };
        }

        _drawable.IsConfettiActive = true;
        _drawable.ConfettiAlpha = 1f;
        SyncOverlayVisibility();

        const double durationSec = 1.65;
        double lastTimeSec = 0;
        bool modalTriggered = false;

        Animation confetti = new(
            progress =>
            {
                if (revision != _confettiRevision)
                {
                    return;
                }

                double nowSec = progress * durationSec;
                float dt = (float)Math.Clamp(nowSec - lastTimeSec, 0, 0.05);
                lastTimeSec = nowSec;

                Span<BoardOverlayDrawable.ConfettiParticle> span = _drawable.Confetti;
                for (int i = 0; i < span.Length; i++)
                {
                    span[i].Vy += 480f * dt; // gravity
                    span[i].Vx *= 1f - (0.55f * dt); // gentle air drag
                    span[i].X += span[i].Vx * dt;
                    span[i].Y += span[i].Vy * dt;
                    span[i].Angle += span[i].Spin * dt;
                }

                // Fade cleanly during final 35% of the burst.
                _drawable.ConfettiAlpha =
                    progress > 0.65 ? (float)Math.Clamp((1.0 - progress) / 0.35, 0, 1) : 1f;
                _overlayView.Invalidate();

                if (!modalTriggered && nowSec >= 0.38)
                {
                    modalTriggered = true;
                    onVictoryModalReady?.Invoke();
                }
            },
            0,
            1
        );

        confetti.Commit(
            _overlayView,
            ConfettiAnimationName,
            length: (uint)(durationSec * 1000),
            finished: (_, _) =>
            {
                if (revision != _confettiRevision)
                {
                    return;
                }

                _drawable.IsConfettiActive = false;
                _drawable.ConfettiAlpha = 0f;
                SyncOverlayVisibility();
                if (_overlayView.Opacity > 0)
                {
                    _overlayView.Invalidate();
                }
                if (!modalTriggered)
                {
                    modalTriggered = true;
                    onVictoryModalReady?.Invoke();
                }
            }
        );
    }

    private static double EaseInOutCubic(double t) =>
        t < 0.5 ? 4 * t * t * t : 1 - Math.Pow(-2 * t + 2, 3) / 2;
}
