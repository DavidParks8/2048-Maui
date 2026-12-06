namespace ChromaSort.ViewModels;

public readonly record struct LayoutRect(double X, double Y, double Width, double Height)
{
    public double Left => X;
    public double Top => Y;
    public double Right => X + Width;
    public double Bottom => Y + Height;
    public double CenterX => X + (Width / 2);
    public double CenterY => Y + (Height / 2);
    public bool IsEmpty => Width <= 0 || Height <= 0;

    public LayoutRect Intersect(LayoutRect other)
    {
        double left = Math.Max(Left, other.Left);
        double top = Math.Max(Top, other.Top);
        double right = Math.Min(Right, other.Right);
        double bottom = Math.Min(Bottom, other.Bottom);
        return right > left && bottom > top
            ? new LayoutRect(left, top, right - left, bottom - top)
            : default;
    }
}

public readonly record struct LayoutSize(double Width, double Height);

public enum ChromaLayoutKind
{
    Stacked = 0,
    SideBySide = 1,
    SplitVertical = 2,
    SplitHorizontal = 3,
}

public readonly record struct ChromaBoardGridSpec(
    int Columns,
    int Rows,
    double TubeWidth,
    double TubeHeight,
    double HorizontalGap,
    double VerticalGap
)
{
    public double TotalWidth => Columns * TubeWidth + Math.Max(0, Columns - 1) * HorizontalGap;
    public double TotalHeight => Rows * TubeHeight + Math.Max(0, Rows - 1) * VerticalGap;
}

public readonly record struct ChromaPageLayout(
    ChromaLayoutKind Kind,
    LayoutRect BoardArea,
    LayoutRect HeaderArea,
    LayoutRect StatusArea,
    LayoutRect ActionsArea,
    ChromaBoardGridSpec GridSpec,
    LayoutRect? BoardPane = null,
    LayoutRect? ConsolePane = null
);

/// <summary>
/// Pure, platform-agnostic responsive layout calculator supporting portrait phones,
/// wide tablets/desktops, open iPhone Duo, folded iPhone Duo (vertical book &amp; horizontal
/// tabletop creases), and camera occlusions.
/// </summary>
public static class ChromaLayoutCalculator
{
    public const double GroupGap = 14;
    public const double MinTubeWidth = 44;
    public const double MaxTubeWidth = 108;
    public const double IdealTubeAspect = 2.15;
    public const double MinTubeAspect = 1.65;
    public const double MaxTubeAspect = 2.55;

    public static LayoutRect ExcludeReservedRegion(LayoutRect bounds, LayoutRect region)
    {
        LayoutRect intersection = bounds.Intersect(region);
        if (intersection.IsEmpty)
        {
            return bounds;
        }

        LayoutRect largest = new(
            bounds.Left,
            bounds.Top,
            bounds.Width,
            intersection.Top - bounds.Top
        );
        Consider(
            new LayoutRect(
                bounds.Left,
                intersection.Bottom,
                bounds.Width,
                bounds.Bottom - intersection.Bottom
            )
        );
        Consider(
            new LayoutRect(bounds.Left, bounds.Top, intersection.Left - bounds.Left, bounds.Height)
        );
        Consider(
            new LayoutRect(
                intersection.Right,
                bounds.Top,
                bounds.Right - intersection.Right,
                bounds.Height
            )
        );
        return largest;

        void Consider(LayoutRect candidate)
        {
            if (candidate.Width * candidate.Height > largest.Width * largest.Height)
            {
                largest = candidate;
            }
        }
    }

    public static ChromaPageLayout Arrange(
        LayoutRect bounds,
        LayoutRect? fold,
        int tubeCount,
        LayoutSize headerSize,
        LayoutSize statusSize,
        LayoutSize actionsSize,
        ChromaLayoutKind? previous = null
    )
    {
        if (
            fold is LayoutRect division
            && TrySplit(bounds, division, tubeCount, headerSize, statusSize, actionsSize)
                is { } split
        )
        {
            return split;
        }

        // If a fold exists but console cannot fit cleanly in its pane (e.g. huge Dynamic Type),
        // stay entirely inside the largest clear non-crease region.
        LayoutRect effectiveBounds = fold is LayoutRect activeFold
            ? ExcludeReservedRegion(bounds, activeFold)
            : bounds;

        ChromaPageLayout stacked = ArrangeStacked(
            effectiveBounds,
            tubeCount,
            headerSize,
            statusSize,
            actionsSize
        );
        ChromaPageLayout? sideBySide = TryArrangeSideBySide(
            effectiveBounds,
            tubeCount,
            headerSize,
            statusSize,
            actionsSize
        );

        if (sideBySide is not { } wide)
        {
            return stacked;
        }

        double stackedArea = stacked.GridSpec.TubeWidth * stacked.GridSpec.TubeHeight;
        double wideArea = wide.GridSpec.TubeWidth * wide.GridSpec.TubeHeight;
        double deadBand = previous == ChromaLayoutKind.SideBySide ? -0.06 : 0.06;
        return wideArea > stackedArea * (1 + deadBand) ? wide : stacked;
    }

    public static ChromaBoardGridSpec ComputeTubeGrid(
        double boardWidth,
        double boardHeight,
        int tubeCount
    )
    {
        if (tubeCount <= 0 || boardWidth <= 0 || boardHeight <= 0)
        {
            return new ChromaBoardGridSpec(1, 1, 0, 0, 0, 0);
        }

        int minCols = Math.Min(tubeCount, 3);
        int maxCols = Math.Min(tubeCount, 7);

        ChromaBoardGridSpec best = default;
        double bestScore = -1;

        for (int cols = minCols; cols <= maxCols; cols++)
        {
            int rows = (tubeCount + cols - 1) / cols;
            double hGap = Math.Clamp(boardWidth * 0.025, 8, 18);
            double vGap = Math.Clamp(boardHeight * 0.028, 10, 20);

            double maxW = (boardWidth - (cols - 1) * hGap) / cols;
            double maxH = (boardHeight - (rows - 1) * vGap) / rows;
            if (maxW <= 0 || maxH <= 0)
            {
                continue;
            }

            // Constrain tube aspect ratio so bars stay clearly rectangular and readable.
            double widthFromIdeal = maxH / IdealTubeAspect;
            double tubeWidth = Math.Min(
                Math.Min(maxW, MaxTubeWidth),
                Math.Max(widthFromIdeal, Math.Min(maxW, maxH / MinTubeAspect))
            );
            double tubeHeight = Math.Min(maxH, tubeWidth * MaxTubeAspect);
            tubeWidth = Math.Min(tubeWidth, tubeHeight / MinTubeAspect);

            if (tubeWidth <= 0 || tubeHeight <= 0)
            {
                continue;
            }

            // Prefer larger tubes, slight bonus for fewer unbalanced orphan cells on last row.
            int emptyCells = (cols * rows) - tubeCount;
            double balancePenalty = 1.0 - (emptyCells * 0.025);
            double aspectDelta = Math.Abs((tubeHeight / tubeWidth) - IdealTubeAspect);
            double aspectBonus = 1.0 / (1.0 + aspectDelta * 0.25);
            double score = (tubeWidth * tubeHeight) * balancePenalty * aspectBonus;

            if (score > bestScore)
            {
                bestScore = score;
                best = new ChromaBoardGridSpec(cols, rows, tubeWidth, tubeHeight, hGap, vGap);
            }
        }

        return best;
    }

    private static ChromaPageLayout ArrangeStacked(
        LayoutRect bounds,
        int tubeCount,
        LayoutSize headerSize,
        LayoutSize statusSize,
        LayoutSize actionsSize
    )
    {
        double statusSpace = statusSize.Height > 0 ? statusSize.Height + 8 : 0;
        double headerH = Math.Max(48, headerSize.Height);
        double actionsH = Math.Max(52, actionsSize.Height);

        double contentWidth = Math.Min(bounds.Width, 680);
        double left = bounds.CenterX - (contentWidth / 2);

        LayoutRect headerRect = new(left, bounds.Top, contentWidth, headerH);
        LayoutRect statusRect =
            statusSize.Height > 0
                ? new LayoutRect(left, headerRect.Bottom + 8, contentWidth, statusSize.Height)
                : new LayoutRect(left, headerRect.Bottom, contentWidth, 0);

        double boardTop = headerRect.Bottom + statusSpace + GroupGap;
        double boardMaxH = Math.Max(0, bounds.Bottom - actionsH - GroupGap - boardTop);
        ChromaBoardGridSpec grid = ComputeTubeGrid(contentWidth, boardMaxH, tubeCount);

        double actualBoardW = Math.Min(contentWidth, Math.Max(grid.TotalWidth, contentWidth * 0.7));
        double actualBoardH = Math.Min(boardMaxH, grid.TotalHeight);
        LayoutRect boardRect = new(
            bounds.CenterX - (actualBoardW / 2),
            boardTop + Math.Max(0, (boardMaxH - actualBoardH) / 2),
            actualBoardW,
            actualBoardH
        );

        LayoutRect actionsRect = new(left, bounds.Bottom - actionsH, contentWidth, actionsH);

        return new ChromaPageLayout(
            ChromaLayoutKind.Stacked,
            boardRect,
            headerRect,
            statusRect,
            actionsRect,
            grid
        );
    }

    private static ChromaPageLayout? TryArrangeSideBySide(
        LayoutRect bounds,
        int tubeCount,
        LayoutSize headerSize,
        LayoutSize statusSize,
        LayoutSize actionsSize
    )
    {
        // Only consider SideBySide on genuinely wide viewports (open iPhone Duo, landscape tablet/desktop).
        if (bounds.Width < bounds.Height * 1.15 || bounds.Width < 560)
        {
            return null;
        }

        double consoleW = Math.Clamp(
            Math.Max(headerSize.Width, Math.Max(actionsSize.Width, 220)),
            220,
            Math.Min(320, bounds.Width * 0.36)
        );
        double boardAvailW = bounds.Width - consoleW - GroupGap;
        if (boardAvailW < 260)
        {
            return null;
        }

        double headerH = Math.Max(52, headerSize.Height);
        double statusH = statusSize.Height;
        double actionsH = Math.Max(56, actionsSize.Height);
        double consoleTotalH =
            headerH + (statusH > 0 ? statusH + GroupGap : 0) + GroupGap + actionsH;
        if (consoleTotalH > bounds.Height)
        {
            return null;
        }

        ChromaBoardGridSpec grid = ComputeTubeGrid(boardAvailW, bounds.Height, tubeCount);
        if (grid.TubeWidth < MinTubeWidth)
        {
            return null;
        }

        LayoutRect boardPane = new(bounds.Left, bounds.Top, boardAvailW, bounds.Height);
        LayoutRect consolePane = new(
            boardPane.Right + GroupGap,
            bounds.Top,
            consoleW,
            bounds.Height
        );

        LayoutRect boardRect = new(
            boardPane.CenterX - (grid.TotalWidth / 2),
            boardPane.CenterY - (grid.TotalHeight / 2),
            grid.TotalWidth,
            grid.TotalHeight
        );

        double consoleTop = consolePane.CenterY - (consoleTotalH / 2);
        LayoutRect headerRect = new(consolePane.Left, consoleTop, consoleW, headerH);
        LayoutRect statusRect =
            statusH > 0
                ? new LayoutRect(consolePane.Left, headerRect.Bottom + GroupGap, consoleW, statusH)
                : new LayoutRect(consolePane.Left, headerRect.Bottom, consoleW, 0);
        double actionsTop = (statusH > 0 ? statusRect.Bottom : headerRect.Bottom) + GroupGap;
        LayoutRect actionsRect = new(consolePane.Left, actionsTop, consoleW, actionsH);

        return new ChromaPageLayout(
            ChromaLayoutKind.SideBySide,
            boardRect,
            headerRect,
            statusRect,
            actionsRect,
            grid,
            boardPane,
            consolePane
        );
    }

    private static ChromaPageLayout? TrySplit(
        LayoutRect bounds,
        LayoutRect fold,
        int tubeCount,
        LayoutSize headerSize,
        LayoutSize statusSize,
        LayoutSize actionsSize
    )
    {
        LayoutRect division = bounds.Intersect(fold);
        if (division.IsEmpty)
        {
            return null;
        }

        bool horizontal = division.Width >= division.Height;
        LayoutRect boardPane = horizontal
            ? new LayoutRect(bounds.Left, bounds.Top, bounds.Width, division.Top - bounds.Top)
            : new LayoutRect(bounds.Left, bounds.Top, division.Left - bounds.Left, bounds.Height);
        LayoutRect consolePane = horizontal
            ? new LayoutRect(
                bounds.Left,
                division.Bottom,
                bounds.Width,
                bounds.Bottom - division.Bottom
            )
            : new LayoutRect(
                division.Right,
                bounds.Top,
                bounds.Right - division.Right,
                bounds.Height
            );

        if (boardPane.Width < 180 || boardPane.Height < 140)
        {
            return null;
        }

        double headerH = Math.Max(48, headerSize.Height);
        double statusH = statusSize.Height;
        double actionsH = Math.Max(52, actionsSize.Height);
        double consoleBlockH =
            headerH + (statusH > 0 ? statusH + GroupGap : 0) + GroupGap + actionsH;
        double minConsoleW = Math.Min(
            consolePane.Width,
            Math.Max(headerSize.Width, actionsSize.Width)
        );

        if (
            consoleBlockH > consolePane.Height
            || consolePane.Width < 180
            || minConsoleW > consolePane.Width
        )
        {
            return null;
        }

        ChromaBoardGridSpec grid = ComputeTubeGrid(boardPane.Width, boardPane.Height, tubeCount);
        if (grid.TubeWidth <= 0 || grid.TubeHeight <= 0)
        {
            return null;
        }

        LayoutRect boardRect = new(
            boardPane.CenterX - (grid.TotalWidth / 2),
            boardPane.CenterY - (grid.TotalHeight / 2),
            grid.TotalWidth,
            grid.TotalHeight
        );

        double consoleW = Math.Min(consolePane.Width, 560);
        double consoleLeft = consolePane.CenterX - (consoleW / 2);
        double consoleTop = consolePane.CenterY - (consoleBlockH / 2);

        LayoutRect headerRect = new(consoleLeft, consoleTop, consoleW, headerH);
        LayoutRect statusRect =
            statusH > 0
                ? new LayoutRect(consoleLeft, headerRect.Bottom + GroupGap, consoleW, statusH)
                : new LayoutRect(consoleLeft, headerRect.Bottom, consoleW, 0);
        double actionsTop = (statusH > 0 ? statusRect.Bottom : headerRect.Bottom) + GroupGap;
        LayoutRect actionsRect = new(consoleLeft, actionsTop, consoleW, actionsH);

        return new ChromaPageLayout(
            horizontal ? ChromaLayoutKind.SplitHorizontal : ChromaLayoutKind.SplitVertical,
            boardRect,
            headerRect,
            statusRect,
            actionsRect,
            grid,
            boardPane,
            consolePane
        );
    }
}
