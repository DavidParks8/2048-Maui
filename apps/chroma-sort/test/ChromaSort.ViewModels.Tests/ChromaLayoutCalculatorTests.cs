using ChromaSort.ViewModels;

namespace ChromaSort.ViewModels.Tests;

[TestClass]
public sealed class ChromaLayoutCalculatorTests
{
    [TestMethod]
    public void Arrange_PortraitPhone_StacksHeaderBoardAndActionsWithinBounds()
    {
        LayoutRect bounds = new(0, 0, 390, 760);
        ChromaPageLayout layout = ChromaLayoutCalculator.Arrange(
            bounds,
            fold: null,
            tubeCount: 12,
            headerSize: new LayoutSize(320, 56),
            statusSize: new LayoutSize(0, 0),
            actionsSize: new LayoutSize(320, 56)
        );

        Assert.AreEqual(ChromaLayoutKind.Stacked, layout.Kind);
        Assert.AreEqual(4, layout.GridSpec.Columns);
        Assert.AreEqual(3, layout.GridSpec.Rows);
        Assert.IsLessThanOrEqualTo(layout.BoardArea.Height, layout.GridSpec.TotalHeight);
        Assert.IsGreaterThanOrEqualTo(layout.HeaderArea.Bottom, layout.BoardArea.Top);
        Assert.IsLessThanOrEqualTo(layout.ActionsArea.Top, layout.BoardArea.Bottom);
    }

    [TestMethod]
    [DataRow(358, 660, 20)]
    [DataRow(730, 300, 15)]
    public void Arrange_TallestTubes_StayInsideCompactPhoneWithReadableBars(
        double width,
        double height,
        double minSlotHeight
    )
    {
        ChromaPageLayout layout = ChromaLayoutCalculator.Arrange(
            new LayoutRect(0, 0, width, height),
            fold: null,
            tubeCount: 14,
            headerSize: new LayoutSize(320, 56),
            statusSize: new LayoutSize(300, 36),
            actionsSize: new LayoutSize(320, 68),
            tubeCapacity: 8
        );
        ChromaBoardGridSpec grid = layout.GridSpec;

        Assert.IsLessThanOrEqualTo(layout.BoardArea.Height, grid.TotalHeight);
        Assert.IsGreaterThanOrEqualTo(40, grid.TubeWidth);
        Assert.IsGreaterThanOrEqualTo(minSlotHeight, grid.TubeHeight / 8);
    }

    [TestMethod]
    public void Arrange_WideOpenDuoOrTablet_SelectsSideBySideWhenTubesAreLarger()
    {
        LayoutRect bounds = new(0, 0, 960, 620);
        ChromaPageLayout layout = ChromaLayoutCalculator.Arrange(
            bounds,
            fold: null,
            tubeCount: 12,
            headerSize: new LayoutSize(260, 60),
            statusSize: new LayoutSize(0, 0),
            actionsSize: new LayoutSize(260, 60)
        );

        Assert.AreEqual(ChromaLayoutKind.SideBySide, layout.Kind);
        Assert.IsNotNull(layout.BoardPane);
        Assert.IsGreaterThanOrEqualTo(layout.BoardArea.Right, layout.HeaderArea.Left);
    }

    [TestMethod]
    public void Arrange_ActiveHorizontalFold_SeparatesBoardAndConsoleWithNothingInCrease()
    {
        LayoutRect bounds = new(0, 0, 600, 840);
        LayoutRect fold = new(0, 404, 600, 32); // horizontal hinge across center

        ChromaPageLayout layout = ChromaLayoutCalculator.Arrange(
            bounds,
            fold,
            tubeCount: 12,
            headerSize: new LayoutSize(320, 56),
            statusSize: new LayoutSize(300, 36),
            actionsSize: new LayoutSize(320, 56)
        );

        Assert.AreEqual(ChromaLayoutKind.SplitHorizontal, layout.Kind);
        Assert.IsTrue(layout.BoardArea.Intersect(fold).IsEmpty);
        Assert.IsTrue(layout.HeaderArea.Intersect(fold).IsEmpty);
        Assert.IsTrue(layout.StatusArea.Intersect(fold).IsEmpty);
        Assert.IsTrue(layout.ActionsArea.Intersect(fold).IsEmpty);
        Assert.IsLessThanOrEqualTo(fold.Top, layout.BoardArea.Bottom);
        Assert.IsGreaterThanOrEqualTo(fold.Bottom, layout.HeaderArea.Top);
    }

    [TestMethod]
    public void Arrange_ActiveVerticalFold_SeparatesBoardAndConsoleWithNothingInCrease()
    {
        LayoutRect bounds = new(0, 0, 840, 600);
        LayoutRect fold = new(404, 0, 32, 600); // vertical book hinge across center

        ChromaPageLayout layout = ChromaLayoutCalculator.Arrange(
            bounds,
            fold,
            tubeCount: 12,
            headerSize: new LayoutSize(280, 56),
            statusSize: new LayoutSize(0, 0),
            actionsSize: new LayoutSize(280, 56)
        );

        Assert.AreEqual(ChromaLayoutKind.SplitVertical, layout.Kind);
        Assert.IsTrue(layout.BoardArea.Intersect(fold).IsEmpty);
        Assert.IsTrue(layout.HeaderArea.Intersect(fold).IsEmpty);
        Assert.IsTrue(layout.ActionsArea.Intersect(fold).IsEmpty);
        Assert.IsLessThanOrEqualTo(fold.Left, layout.BoardArea.Right);
        Assert.IsGreaterThanOrEqualTo(fold.Right, layout.HeaderArea.Left);
    }

    [TestMethod]
    public void Arrange_FoldTooTightForConsole_FallsBackToLargestClearRegion()
    {
        LayoutRect bounds = new(0, 0, 600, 840);
        LayoutRect fold = new(0, 740, 600, 32); // only 68pt below crease -> console won't fit

        ChromaPageLayout layout = ChromaLayoutCalculator.Arrange(
            bounds,
            fold,
            tubeCount: 12,
            headerSize: new LayoutSize(320, 56),
            statusSize: new LayoutSize(0, 0),
            actionsSize: new LayoutSize(320, 56)
        );

        Assert.IsTrue(layout.BoardArea.Intersect(fold).IsEmpty);
        Assert.IsTrue(layout.HeaderArea.Intersect(fold).IsEmpty);
        Assert.IsTrue(layout.ActionsArea.Intersect(fold).IsEmpty);
        Assert.IsLessThanOrEqualTo(fold.Top, layout.ActionsArea.Bottom);
    }

    [TestMethod]
    public void ExcludeReservedRegion_CameraOcclusion_ReturnsLargestClearRect()
    {
        LayoutRect bounds = new(0, 0, 400, 800);
        LayoutRect camera = new(140, 0, 120, 44);

        LayoutRect clear = ChromaLayoutCalculator.ExcludeReservedRegion(bounds, camera);

        Assert.IsTrue(clear.Intersect(camera).IsEmpty);
        Assert.AreEqual(44, clear.Top);
        Assert.AreEqual(756, clear.Height);

        // Non-intersecting region leaves bounds unchanged.
        LayoutRect outside = new(500, 0, 100, 100);
        Assert.AreEqual(bounds, ChromaLayoutCalculator.ExcludeReservedRegion(bounds, outside));

        // Right-edge occlusion (iPhone Duo outer display island) picks left region.
        LayoutRect rightIsland = new(340, 100, 60, 180);
        LayoutRect leftClear = ChromaLayoutCalculator.ExcludeReservedRegion(bounds, rightIsland);
        Assert.AreEqual(0, leftClear.Left);
        Assert.AreEqual(340, leftClear.Width);
    }

    [TestMethod]
    public void ComputeTubeGridAndArrange_EdgeCasesAndDeadBandHysteresis_HandleGracefully()
    {
        // Zero/empty inputs return safe empty grid.
        ChromaBoardGridSpec zero = ChromaLayoutCalculator.ComputeTubeGrid(0, 500, 12);
        Assert.AreEqual(0, zero.TubeWidth);
        Assert.AreEqual(0, ChromaLayoutCalculator.ComputeTubeGrid(400, 500, 0).TubeWidth);

        // Stacked with active status banner.
        ChromaPageLayout stackedStatus = ChromaLayoutCalculator.Arrange(
            new LayoutRect(0, 0, 390, 760),
            fold: null,
            tubeCount: 5,
            headerSize: new LayoutSize(260, 50),
            statusSize: new LayoutSize(280, 36),
            actionsSize: new LayoutSize(260, 60)
        );
        Assert.AreEqual(ChromaLayoutKind.Stacked, stackedStatus.Kind);
        Assert.AreEqual(36, stackedStatus.StatusArea.Height);

        // SideBySide with status banner and previous hysteresis.
        ChromaPageLayout wideStatus = ChromaLayoutCalculator.Arrange(
            new LayoutRect(0, 0, 960, 620),
            fold: null,
            tubeCount: 12,
            headerSize: new LayoutSize(260, 60),
            statusSize: new LayoutSize(260, 36),
            actionsSize: new LayoutSize(260, 60),
            previous: ChromaLayoutKind.SideBySide
        );
        Assert.AreEqual(ChromaLayoutKind.SideBySide, wideStatus.Kind);
        Assert.AreEqual(36, wideStatus.StatusArea.Height);

        // Non-intersecting fold falls back cleanly to normal layout.
        ChromaPageLayout nonIntersectingFold = ChromaLayoutCalculator.Arrange(
            new LayoutRect(0, 0, 390, 760),
            fold: new LayoutRect(500, 0, 20, 760),
            tubeCount: 6,
            headerSize: new LayoutSize(260, 50),
            statusSize: new LayoutSize(0, 0),
            actionsSize: new LayoutSize(260, 60)
        );
        Assert.AreEqual(ChromaLayoutKind.Stacked, nonIntersectingFold.Kind);

        // Fold leaving console too narrow for required console width falls back cleanly.
        ChromaPageLayout narrowConsoleFold = ChromaLayoutCalculator.Arrange(
            new LayoutRect(0, 0, 600, 700),
            fold: new LayoutRect(380, 0, 20, 700),
            tubeCount: 8,
            headerSize: new LayoutSize(280, 50),
            statusSize: new LayoutSize(0, 0),
            actionsSize: new LayoutSize(280, 60)
        );
        Assert.IsTrue(
            narrowConsoleFold.BoardArea.Intersect(new LayoutRect(380, 0, 20, 700)).IsEmpty
        );
    }

    [TestMethod]
    public void ComputeLevelsGridSpan_AdaptsToWidthDigitCountAndDynamicType()
    {
        // Standard phone width with <=4 digits keeps 4 crisp columns.
        Assert.AreEqual(4, ChromaLayoutCalculator.ComputeLevelsGridSpan(370, 50, fontScale: 1.0));

        // 5-6 digits and 7-9 digits widen tiles so 9-digit level numbers never truncate.
        Assert.AreEqual(
            3,
            ChromaLayoutCalculator.ComputeLevelsGridSpan(370, 50_000, fontScale: 1.0)
        );
        Assert.AreEqual(
            3,
            ChromaLayoutCalculator.ComputeLevelsGridSpan(370, 999_999_999, fontScale: 1.0)
        );

        // Extreme Accessibility Dynamic Type drops to 2 columns so move badges stay readable.
        Assert.AreEqual(2, ChromaLayoutCalculator.ComputeLevelsGridSpan(370, 50, fontScale: 2.0));

        // Wide iPad / desktop clamps at 8 columns; non-positive width returns default 4; ultra-narrow returns 1.
        Assert.AreEqual(8, ChromaLayoutCalculator.ComputeLevelsGridSpan(1400, 50, fontScale: 1.0));
        Assert.AreEqual(4, ChromaLayoutCalculator.ComputeLevelsGridSpan(0, 50, fontScale: 1.0));
        Assert.AreEqual(1, ChromaLayoutCalculator.ComputeLevelsGridSpan(180, 50, fontScale: 2.0));
    }
}
