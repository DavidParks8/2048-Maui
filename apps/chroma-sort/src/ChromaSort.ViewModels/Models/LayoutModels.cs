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
