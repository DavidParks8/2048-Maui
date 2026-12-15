using ChromaSort.Maui.Services;
using ChromaSort.ViewModels;
using Microsoft.Maui.Graphics;

namespace ChromaSort.Maui.Components;

/// <summary>
/// Shared zero-dependency vector bar renderer used by stationary tubes, flying bars
/// during swap animations, and the live accessibility preview in Settings.
/// </summary>
public static class BarPatternDrawer
{
    private static readonly Color SpecularHighlight = Color.FromRgba(255, 255, 255, 36);
    private static readonly Color LightModeHighContrastStroke = Color.FromArgb("#0F172A");

    private static readonly Color HiddenFillDark = Color.FromArgb("#2B354B");
    private static readonly Color HiddenFillDarkHighContrast = Color.FromArgb("#1E293B");
    private static readonly Color HiddenFillLight = Color.FromArgb("#CBD5E1");
    private static readonly Color HiddenFillLightHighContrast = Color.FromArgb("#E2E8F0");
    private static readonly Color HiddenStrokeDark = Color.FromArgb("#475569");
    private static readonly Color HiddenStrokeLight = Color.FromArgb("#94A3B8");
    private static readonly Color HiddenInkDark = Color.FromArgb("#E2E8F0");
    private static readonly Color HiddenInkLight = Color.FromArgb("#334155");

    public static void DrawHiddenBar(
        ICanvas canvas,
        RectF rect,
        ChromaSortSettings settings,
        bool isDarkTheme,
        float opacity = 1f
    )
    {
        if (rect.Width <= 1f || rect.Height <= 1f)
        {
            return;
        }

        bool highContrast =
            settings.HighContrastBorders || settings.Palette == ColorPaletteKind.HighContrast;
        float radius = MathF.Min(11f, rect.Height * 0.34f);

        canvas.SaveState();
        canvas.Alpha = opacity;

        canvas.FillColor = (isDarkTheme, highContrast) switch
        {
            (true, true) => HiddenFillDarkHighContrast,
            (true, false) => HiddenFillDark,
            (false, true) => HiddenFillLightHighContrast,
            (false, false) => HiddenFillLight,
        };
        canvas.FillRoundedRectangle(rect, radius);

        if (!highContrast)
        {
            canvas.FillColor = SpecularHighlight;
            canvas.FillRoundedRectangle(
                rect.X + 1f,
                rect.Y + 1f,
                MathF.Max(0, rect.Width - 2f),
                MathF.Max(2f, rect.Height * 0.24f),
                MathF.Max(1f, radius - 1f)
            );
        }

        canvas.StrokeColor = highContrast
            ? (isDarkTheme ? Colors.White : LightModeHighContrastStroke)
            : (isDarkTheme ? HiddenStrokeDark : HiddenStrokeLight);
        canvas.StrokeSize = highContrast ? 2f : 1.2f;
        canvas.DrawRoundedRectangle(rect.Inflate(-0.75f, -0.75f), radius);

        if (rect.Height >= 10f)
        {
            float fontSize = Math.Clamp(rect.Height * 0.56f, 11f, 20f);
            canvas.Font = Microsoft.Maui.Graphics.Font.DefaultBold;
            canvas.FontSize = fontSize;
            canvas.FontColor = highContrast
                ? (isDarkTheme ? Colors.White : LightModeHighContrastStroke)
                : (isDarkTheme ? HiddenInkDark : HiddenInkLight);
            canvas.DrawString("?", rect, HorizontalAlignment.Center, VerticalAlignment.Center);
        }

        canvas.RestoreState();
    }

    public static void DrawBar(
        ICanvas canvas,
        RectF rect,
        byte colorId,
        ChromaSortSettings settings,
        bool isDarkTheme,
        float opacity = 1f
    )
    {
        if (rect.Width <= 1f || rect.Height <= 1f)
        {
            return;
        }

        BarColors colors = ChromaPaletteProvider.GetBarColors(colorId, settings.Palette);
        // Concentric with the 20pt outer tube corners minus ~7-9pt inner padding.
        float radius = MathF.Min(11f, rect.Height * 0.34f);

        canvas.SaveState();
        canvas.Alpha = opacity;

        // Main rounded bar fill.
        canvas.FillColor = colors.Fill;
        canvas.FillRoundedRectangle(rect, radius);

        // Subtle top highlight for tactile bar depth (disabled in High Contrast for crispness).
        if (!settings.HighContrastBorders && settings.Palette != ColorPaletteKind.HighContrast)
        {
            canvas.FillColor = SpecularHighlight;
            canvas.FillRoundedRectangle(
                rect.X + 1f,
                rect.Y + 1f,
                MathF.Max(0, rect.Width - 2f),
                MathF.Max(2f, rect.Height * 0.26f),
                MathF.Max(1f, radius - 1f)
            );
        }

        // Distinct geometric texture per color ID when Patterns is enabled.
        if (settings.ShowPatterns)
        {
            canvas.SaveState();
            // Inset clip keeps stripes/checks cleanly inside the rounded bar corners without allocating PathF.
            float clipInset = MathF.Min(2f, radius * 0.22f);
            canvas.ClipRectangle(rect.Inflate(-clipInset, -clipInset));
            DrawPattern(canvas, rect, colorId % 12, colors.PatternInk);
            canvas.RestoreState();
        }

        // Crisp high-contrast outline around each bar when enabled.
        if (settings.HighContrastBorders || settings.Palette == ColorPaletteKind.HighContrast)
        {
            canvas.StrokeColor = isDarkTheme ? Colors.White : LightModeHighContrastStroke;
            canvas.StrokeSize = 2f;
            canvas.DrawRoundedRectangle(rect.Inflate(-0.75f, -0.75f), radius);
        }

        // Optional numeric (1-12) or alphabetic (A-L) cue.
        string label = ChromaSortSettings.GetBarLabel(colorId, settings.LabelMode);
        if (!string.IsNullOrEmpty(label))
        {
            float fontSize = Math.Clamp(rect.Height * 0.56f, 11f, 20f);
            if (settings.ShowPatterns)
            {
                // Crisp pill backdrop keeps label 100% legible over geometric textures.
                float pillW = MathF.Min(rect.Width * 0.46f, MathF.Max(24f, fontSize * 1.9f));
                float pillH = MathF.Min(rect.Height * 0.78f, fontSize * 1.32f);
                RectF pillRect = new(
                    rect.Center.X - (pillW / 2f),
                    rect.Center.Y - (pillH / 2f),
                    pillW,
                    pillH
                );
                canvas.FillColor = colors.PillFill;
                canvas.FillRoundedRectangle(pillRect, pillH / 2f);
            }

            canvas.Font = Microsoft.Maui.Graphics.Font.DefaultBold;
            canvas.FontSize = fontSize;
            canvas.FontColor = colors.TextInk;
            canvas.DrawString(label, rect, HorizontalAlignment.Center, VerticalAlignment.Center);
        }

        canvas.RestoreState();
    }

    private static void DrawPattern(ICanvas canvas, RectF rect, int patternIndex, Color ink)
    {
        canvas.StrokeColor = ink;
        canvas.FillColor = ink;
        canvas.StrokeSize = 2f;

        switch (patternIndex)
        {
            case 0: // Polka dots
            {
                float step = MathF.Max(8f, rect.Height * 0.44f);
                float r = MathF.Max(1.8f, rect.Height * 0.085f);
                for (float y = rect.Y + (step * 0.45f); y < rect.Bottom; y += step)
                {
                    for (float x = rect.X + (step * 0.5f); x < rect.Right; x += step)
                    {
                        canvas.FillCircle(x, y, r);
                    }
                }
                break;
            }
            case 1: // Vertical stripes
            {
                float step = MathF.Max(8f, rect.Width * 0.14f);
                canvas.StrokeSize = MathF.Max(2.2f, step * 0.32f);
                for (float x = rect.X + (step * 0.5f); x < rect.Right; x += step)
                {
                    canvas.DrawLine(x, rect.Top, x, rect.Bottom);
                }
                break;
            }
            case 2: // Horizontal stripes
            {
                float step = MathF.Max(6f, rect.Height * 0.28f);
                canvas.StrokeSize = MathF.Max(2f, step * 0.32f);
                for (float y = rect.Y + (step * 0.5f); y < rect.Bottom; y += step)
                {
                    canvas.DrawLine(rect.Left, y, rect.Right, y);
                }
                break;
            }
            case 3: // Forward diagonal stripes (/)
            {
                float step = MathF.Max(9f, rect.Height * 0.42f);
                canvas.StrokeSize = 2.4f;
                for (float x = rect.Left - rect.Height; x < rect.Right + rect.Height; x += step)
                {
                    canvas.DrawLine(x, rect.Bottom, x + rect.Height, rect.Top);
                }
                break;
            }
            case 4: // Backward diagonal stripes (\)
            {
                float step = MathF.Max(9f, rect.Height * 0.42f);
                canvas.StrokeSize = 2.4f;
                for (float x = rect.Left - rect.Height; x < rect.Right + rect.Height; x += step)
                {
                    canvas.DrawLine(x, rect.Top, x + rect.Height, rect.Bottom);
                }
                break;
            }
            case 5: // Square grid
            {
                float step = MathF.Max(8f, rect.Height * 0.4f);
                canvas.StrokeSize = 1.5f;
                for (float x = rect.X + step; x < rect.Right; x += step)
                {
                    canvas.DrawLine(x, rect.Top, x, rect.Bottom);
                }
                for (float y = rect.Y + step; y < rect.Bottom; y += step)
                {
                    canvas.DrawLine(rect.Left, y, rect.Right, y);
                }
                break;
            }
            case 6: // Checkerboard
            {
                float cell = MathF.Max(7f, rect.Height * 0.36f);
                int row = 0;
                for (float y = rect.Top; y < rect.Bottom; y += cell, row++)
                {
                    int col = 0;
                    for (float x = rect.Left; x < rect.Right; x += cell, col++)
                    {
                        if (((row + col) & 1) == 0)
                        {
                            canvas.FillRectangle(x, y, cell, cell);
                        }
                    }
                }
                break;
            }
            case 7: // Hollow diamonds
            {
                float step = MathF.Max(12f, rect.Height * 0.62f);
                float half = step * 0.34f;
                float cy = rect.Center.Y;
                canvas.StrokeSize = 1.8f;
                for (float cx = rect.Left + (step * 0.5f); cx < rect.Right; cx += step)
                {
                    canvas.DrawLine(cx, cy - half, cx + half, cy);
                    canvas.DrawLine(cx + half, cy, cx, cy + half);
                    canvas.DrawLine(cx, cy + half, cx - half, cy);
                    canvas.DrawLine(cx - half, cy, cx, cy - half);
                }
                break;
            }
            case 8: // Chevrons (zig-zag wave)
            {
                float step = MathF.Max(10f, rect.Height * 0.5f);
                float halfStep = step * 0.5f;
                float amp = rect.Height * 0.22f;
                canvas.StrokeSize = 2f;
                canvas.StrokeLineCap = LineCap.Round;
                for (int band = 0; band < 2; band++)
                {
                    float baseY = rect.Top + (rect.Height * (band == 0 ? 0.34f : 0.72f));
                    float prevX = rect.Left - step;
                    float prevY = baseY - amp;
                    bool up = false;
                    for (float x = prevX + halfStep; x <= rect.Right + step; x += halfStep)
                    {
                        float y = up ? baseY - amp : baseY + amp;
                        canvas.DrawLine(prevX, prevY, x, y);
                        prevX = x;
                        prevY = y;
                        up = !up;
                    }
                }
                break;
            }
            case 9: // Rings / hollow circles
            {
                float step = MathF.Max(13f, rect.Height * 0.68f);
                float r = rect.Height * 0.24f;
                float cy = rect.Center.Y;
                canvas.StrokeSize = 2f;
                for (float cx = rect.Left + (step * 0.5f); cx < rect.Right; cx += step)
                {
                    canvas.DrawCircle(cx, cy, r);
                }
                break;
            }
            case 10: // Double inner border + center bar
            {
                canvas.StrokeSize = 2.2f;
                RectF inset = rect.Inflate(-4f, -4f);
                if (inset.Width > 4f && inset.Height > 4f)
                {
                    canvas.DrawRoundedRectangle(inset, 3f);
                }
                canvas.DrawLine(rect.Left + 8f, rect.Center.Y, rect.Right - 8f, rect.Center.Y);
                break;
            }
            default: // Crosshatch (X mesh)
            {
                float step = MathF.Max(11f, rect.Height * 0.55f);
                canvas.StrokeSize = 1.6f;
                for (float x = rect.Left - rect.Height; x < rect.Right + rect.Height; x += step)
                {
                    canvas.DrawLine(x, rect.Bottom, x + rect.Height, rect.Top);
                    canvas.DrawLine(x, rect.Top, x + rect.Height, rect.Bottom);
                }
                break;
            }
        }
    }
}
