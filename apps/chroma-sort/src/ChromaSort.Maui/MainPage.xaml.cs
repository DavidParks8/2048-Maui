using System.ComponentModel;
using ChromaSort.Maui.Components;
using ChromaSort.Maui.Services;
using ChromaSort.ViewModels;
using Microsoft.Maui.Layouts;

namespace ChromaSort.Maui;

public partial class MainPage : ContentPage
{
    private const double OuterPadding = 16;
    private const string VictoryModalAnimName = "ChromaVictoryModal";

    private readonly GameViewModel _viewModel;
    private readonly List<TubeView> _tubeViews = [];
    private readonly Stack<TubeView> _tubeViewPool = [];
    private readonly BoardOverlayDrawable _overlayDrawable;
    private readonly BoardAnimationCoordinator _animator;
    private readonly Func<ChromaSortSettings> _getSettings;
    private readonly Func<bool> _getReduceMotion;
    private readonly Action<int> _onTubeTapped;

    private ChromaLayoutKind? _lastLayoutKind;
    private ChromaPageLayout _currentLayout;
    private Rect _lastLayoutBounds;
    private Rect? _lastLayoutFold;
    private int _lastLayoutTubeCount = -1;
    private bool _lastLayoutHasStatus;
    private string? _lastLayoutStatusText;
    private bool _hasComputedLayout;
    private bool _isVictoryModalShown;
    private bool? _lastToolbarIsDark;

    partial void ConnectDisplayRegions();

    partial void DisconnectDisplayRegions();

    partial void UpdateDisplayRegions();

    partial void GetDisplayRegions(ref Rect bounds, ref Rect? fold);

    public MainPage(GameViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = viewModel;

        _getSettings = () => _viewModel.CurrentSettings;
        _getReduceMotion = () => _viewModel.EffectiveReduceMotion;
        _onTubeTapped = index => _viewModel.TapTubeCommand.Execute(index);

        _overlayDrawable = new BoardOverlayDrawable(_getSettings, IsDarkTheme);
        BoardAnimationOverlay.Drawable = _overlayDrawable;
        _animator = new BoardAnimationCoordinator(BoardAnimationOverlay, _overlayDrawable);

        RootLayout.SizeChanged += OnRootLayoutSizeChanged;
        RootLayout.NativeLayoutUpdated += OnNativeLayoutUpdated;
        RootLayout.HandlerChanged += OnRootLayoutHandlerChanged;
        Unloaded += OnPageUnloaded;

        SubscribeRuntimeEvents();
        SyncTubeViewsFromViewModel();
        UpdateToolbarIcons();
        SyncVictoryModalVisibility(animate: false);
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _viewModel.RefreshAccessibilityState();
        SubscribeRuntimeEvents();
        ConnectDisplayRegions();
        UpdateToolbarIcons();
        bool needsRebind =
            _tubeViews.Count != _viewModel.Tubes.Count
            || (_tubeViews.Count > 0 && !_tubeViews[0].IsBoundTo(_viewModel.Tubes[0]));

        if (needsRebind)
        {
            _animator.CancelAll(_tubeViews);
            HideVictoryModalImmediate();
            SyncTubeViewsFromViewModel();
        }
        else
        {
            RefreshAllTubesVisuals();
        }

        SyncVictoryModalVisibility(animate: false);
        UpdateResponsiveLayout();
    }

    protected override void OnDisappearing()
    {
        EndBoardPostureTransition();
        _animator.CancelAll(_tubeViews);
        base.OnDisappearing();
    }

    private void OnPageUnloaded(object? sender, EventArgs e)
    {
        UnsubscribeRuntimeEvents();
        EndBoardPostureTransition();
        _animator.CancelAll(_tubeViews);
        DisconnectDisplayRegions();
    }

    private void SubscribeRuntimeEvents()
    {
        UnsubscribeRuntimeEvents();
        _viewModel.MoveAnimated += OnMoveAnimated;
        _viewModel.InvalidMoveAttempted += OnInvalidMoveAttempted;
        _viewModel.BoardReloaded += OnBoardReloaded;
        _viewModel.VisualSettingsChanged += OnVisualSettingsChanged;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;

        if (Application.Current is not null)
        {
            Application.Current.RequestedThemeChanged += OnRequestedThemeChanged;
        }
    }

    private void UnsubscribeRuntimeEvents()
    {
        _viewModel.MoveAnimated -= OnMoveAnimated;
        _viewModel.InvalidMoveAttempted -= OnInvalidMoveAttempted;
        _viewModel.BoardReloaded -= OnBoardReloaded;
        _viewModel.VisualSettingsChanged -= OnVisualSettingsChanged;
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;

        if (Application.Current is not null)
        {
            Application.Current.RequestedThemeChanged -= OnRequestedThemeChanged;
        }
    }

    private void OnRootLayoutHandlerChanged(object? sender, EventArgs e)
    {
        if (RootLayout.Handler is not null)
        {
            ConnectDisplayRegions();
            UpdateDisplayRegions();
        }
        else
        {
            DisconnectDisplayRegions();
        }
    }

    private void OnNativeLayoutUpdated(object? sender, EventArgs e)
    {
        UpdateDisplayRegions();
    }

    private void OnRootLayoutSizeChanged(object? sender, EventArgs e)
    {
        UpdateDisplayRegions();
        UpdateResponsiveLayout();
    }

    private void OnRequestedThemeChanged(object? sender, AppThemeChangedEventArgs e)
    {
        UpdateToolbarIcons();
        RefreshAllTubesVisuals();
        if (BoardAnimationOverlay.Opacity > 0)
        {
            BoardAnimationOverlay.Invalidate();
        }
    }

    private void OnVisualSettingsChanged(object? sender, EventArgs e)
    {
        UpdateToolbarIcons();
        RefreshAllTubesVisuals();
        if (BoardAnimationOverlay.Opacity > 0)
        {
            BoardAnimationOverlay.Invalidate();
        }
    }

    private void UpdateToolbarIcons()
    {
        bool isDark = IsDarkTheme();
        if (_lastToolbarIsDark == isDark)
        {
            return;
        }

        _lastToolbarIsDark = isDark;
        ImageSource? settingsIcon = PlatformToolbarIcons.CreateSettingsIcon(isDark);
        if (settingsIcon is not null)
        {
            ToolbarSettingsItem.IconImageSource = settingsIcon;
        }
    }

    private void OnLevelPillTapped(object? sender, TappedEventArgs e)
    {
        if (_viewModel.OpenLevelsCommand.CanExecute(null))
        {
            _viewModel.OpenLevelsCommand.Execute(null);
        }
    }

    private void OnUndoTapped(object? sender, TappedEventArgs e)
    {
        if (!_viewModel.CanUndo)
        {
            return;
        }

        PulseElement(UndoButton);
        _viewModel.UndoCommand.Execute(null);
    }

    private void OnHintTapped(object? sender, TappedEventArgs e)
    {
        if (!_viewModel.CanRequestHint)
        {
            return;
        }

        PulseElement(HintButton);
        _viewModel.RequestHintCommand.Execute(null);
    }

    private void OnResetTapped(object? sender, TappedEventArgs e)
    {
        if (!_viewModel.CanReset)
        {
            return;
        }

        PulseElement(ResetButton);
        _viewModel.ResetCommand.Execute(null);
    }

    private void PulseElement(VisualElement element)
    {
        if (_viewModel.EffectiveReduceMotion)
        {
            return;
        }

        const string animName = "GlassTapPulse";
        element.AbortAnimation(animName);
        Animation pulse = new();
        pulse.Add(0.0, 0.45, new Animation(v => element.Scale = v, 1.0, 0.93, Easing.CubicOut));
        pulse.Add(0.45, 1.0, new Animation(v => element.Scale = v, 0.93, 1.0, Easing.CubicOut));
        pulse.Commit(element, animName, length: 140);
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (
            e.PropertyName
            is nameof(GameViewModel.HasStatusBanner)
                or nameof(GameViewModel.StatusBannerText)
        )
        {
            UpdateResponsiveLayout();
        }
        else if (
            e.PropertyName == nameof(GameViewModel.IsLevelCleared)
            && !_viewModel.IsLevelCleared
        )
        {
            HideVictoryModalImmediate();
        }
    }

    private void OnBoardReloaded(object? sender, EventArgs e)
    {
        _animator.CancelAll(_tubeViews);
        HideVictoryModalImmediate();
        SyncTubeViewsFromViewModel();
        UpdateResponsiveLayout(force: true);
    }

    private void OnMoveAnimated(object? sender, BarMoveAnimationEventArgs e)
    {
        _animator.AnimateMove(
            e,
            _tubeViews,
            _viewModel.CurrentSettings.Palette,
            _viewModel.EffectiveReduceMotion,
            onVictoryModalReady: () =>
            {
                bool isCurrentPage =
                    Shell.Current is null || ReferenceEquals(Shell.Current.CurrentPage, this);
                if (isCurrentPage && _viewModel.IsLevelCleared)
                {
                    SyncVictoryModalVisibility(animate: !_viewModel.EffectiveReduceMotion);
                }
            }
        );
    }

    private void OnInvalidMoveAttempted(object? sender, InvalidMoveEventArgs e)
    {
        if ((uint)e.TubeIndex < (uint)_tubeViews.Count)
        {
            _animator.AnimateInvalidMove(_tubeViews[e.TubeIndex], _viewModel.EffectiveReduceMotion);
        }
    }

    private void SyncTubeViewsFromViewModel()
    {
        int targetCount = _viewModel.Tubes.Count;

        // Return excess TubeViews to the pool instead of recreating controls on every reset/level change.
        while (_tubeViews.Count > targetCount)
        {
            int lastIndex = _tubeViews.Count - 1;
            TubeView removed = _tubeViews[lastIndex];
            removed.Detach();
            TubesLayer.Children.Remove(removed);
            _tubeViews.RemoveAt(lastIndex);
            _tubeViewPool.Push(removed);
        }

        while (_tubeViews.Count < targetCount)
        {
            TubeView view = _tubeViewPool.Count > 0 ? _tubeViewPool.Pop() : new TubeView();
            _tubeViews.Add(view);
            TubesLayer.Children.Add(view);
        }

        for (int i = 0; i < targetCount; i++)
        {
            _tubeViews[i]
                .Bind(
                    _viewModel.Tubes[i],
                    _getSettings,
                    IsDarkTheme,
                    _getReduceMotion,
                    _onTubeTapped
                );
        }
    }

    private void RefreshAllTubesVisuals()
    {
        for (int i = 0; i < _tubeViews.Count; i++)
        {
            _tubeViews[i].RefreshVisuals();
        }
    }

    private void UpdateResponsiveLayout(bool force = false)
    {
        double width = RootLayout.Width;
        double height = RootLayout.Height;
        if (width <= 0 || height <= 0 || _tubeViews.Count == 0)
        {
            return;
        }

        Rect bounds = new(0, 0, width, height);
        Rect? fold = null;
        GetDisplayRegions(ref bounds, ref fold);

        bool hasStatus = _viewModel.HasStatusBanner;
        string? statusText = hasStatus ? _viewModel.StatusBannerText : null;
        if (
            !force
            && _hasComputedLayout
            && _lastLayoutBounds == bounds
            && _lastLayoutFold == fold
            && _lastLayoutTubeCount == _tubeViews.Count
            && _lastLayoutHasStatus == hasStatus
            && string.Equals(_lastLayoutStatusText, statusText, StringComparison.Ordinal)
        )
        {
            return;
        }

        // Apply outer safe padding inside the clear bounds.
        Rect padded = new(
            bounds.Left + OuterPadding,
            bounds.Top + OuterPadding,
            Math.Max(0, bounds.Width - (OuterPadding * 2)),
            Math.Max(0, bounds.Height - (OuterPadding * 2))
        );
        if (padded.Width <= 0 || padded.Height <= 0)
        {
            return;
        }

        _hasComputedLayout = true;
        _lastLayoutBounds = bounds;
        _lastLayoutFold = fold;
        _lastLayoutTubeCount = _tubeViews.Count;
        _lastLayoutHasStatus = hasStatus;
        _lastLayoutStatusText = statusText;

        double maxMeasureWidth = Math.Min(padded.Width, 680);
        Size headerMeasured = HeaderContainer.Measure(maxMeasureWidth, padded.Height);
        Size statusMeasured = hasStatus
            ? StatusBanner.Measure(maxMeasureWidth, padded.Height)
            : Size.Zero;
        Size actionsMeasured = ActionsContainer.Measure(maxMeasureWidth, padded.Height);

        LayoutRect? foldRect = fold is Rect f ? new LayoutRect(f.X, f.Y, f.Width, f.Height) : null;

        _currentLayout = ChromaLayoutCalculator.Arrange(
            new LayoutRect(padded.X, padded.Y, padded.Width, padded.Height),
            foldRect,
            _tubeViews.Count,
            new LayoutSize(headerMeasured.Width, headerMeasured.Height),
            new LayoutSize(statusMeasured.Width, statusMeasured.Height),
            new LayoutSize(actionsMeasured.Width, actionsMeasured.Height),
            _lastLayoutKind
        );
        _lastLayoutKind = _currentLayout.Kind;

        SetBounds(HeaderHost, _currentLayout.HeaderArea);
        SetBounds(StatusHost, _currentLayout.StatusArea);
        SetBounds(BoardContainer, _currentLayout.BoardArea);
        SetBounds(ActionsHost, _currentLayout.ActionsArea);

        // Anchor the Victory modal to the BoardPane when split across an iPhone Duo fold,
        // or to the full clear bounds when unsplit.
        LayoutRect modalHostRect =
            _currentLayout.BoardPane
            ?? new LayoutRect(bounds.X, bounds.Y, bounds.Width, bounds.Height);
        SetBounds(VictoryModalHost, modalHostRect);

        PositionTubesInBoard(_currentLayout.GridSpec, _currentLayout.BoardArea);
    }

    private void PositionTubesInBoard(ChromaBoardGridSpec grid, LayoutRect boardArea)
    {
        if (grid.Columns <= 0 || grid.TubeWidth <= 0 || grid.TubeHeight <= 0)
        {
            return;
        }

        double startY = Math.Max(0, (boardArea.Height - grid.TotalHeight) / 2);

        for (int i = 0; i < _tubeViews.Count; i++)
        {
            int row = i / grid.Columns;
            int col = i % grid.Columns;

            int itemsInRow = Math.Min(grid.Columns, _tubeViews.Count - (row * grid.Columns));
            double rowWidth =
                (itemsInRow * grid.TubeWidth) + (Math.Max(0, itemsInRow - 1) * grid.HorizontalGap);
            double rowStartX = Math.Max(0, (boardArea.Width - rowWidth) / 2);

            double x = rowStartX + (col * (grid.TubeWidth + grid.HorizontalGap));
            double y = startY + (row * (grid.TubeHeight + grid.VerticalGap));

            SetBounds(_tubeViews[i], new LayoutRect(x, y, grid.TubeWidth, grid.TubeHeight));
        }
    }

    private static void SetBounds(View view, LayoutRect rect)
    {
        Rect next = new(rect.X, rect.Y, Math.Max(0, rect.Width), Math.Max(0, rect.Height));
        if (AbsoluteLayout.GetLayoutFlags(view) == AbsoluteLayoutFlags.None)
        {
            Rect existing = AbsoluteLayout.GetLayoutBounds(view);
            if (
                Math.Abs(existing.X - next.X) < 0.25
                && Math.Abs(existing.Y - next.Y) < 0.25
                && Math.Abs(existing.Width - next.Width) < 0.25
                && Math.Abs(existing.Height - next.Height) < 0.25
            )
            {
                return;
            }
        }

        AbsoluteLayout.SetLayoutFlags(view, AbsoluteLayoutFlags.None);
        AbsoluteLayout.SetLayoutBounds(view, next);
    }

    private void SyncVictoryModalVisibility(bool animate)
    {
        if (!_viewModel.IsLevelCleared)
        {
            HideVictoryModalImmediate();
            return;
        }

        if (_isVictoryModalShown)
        {
            return;
        }

        _isVictoryModalShown = true;
        SetBackgroundAccessibilityHidden(hidden: true);
        VictoryModalHost.AbortAnimation(VictoryModalAnimName);
        VictoryModalHost.IsVisible = true;

        if (!animate || _viewModel.EffectiveReduceMotion)
        {
            VictoryModalHost.Opacity = 1;
            VictoryModalCard.Opacity = 1;
            VictoryModalCard.Scale = 1;
            return;
        }

        VictoryModalHost.Opacity = 0;
        VictoryModalCard.Opacity = 0;
        VictoryModalCard.Scale = 0.90;

        Animation show = new();
        show.Add(0.0, 1.0, new Animation(v => VictoryModalHost.Opacity = v, 0, 1, Easing.CubicOut));
        show.Add(0.0, 1.0, new Animation(v => VictoryModalCard.Opacity = v, 0, 1, Easing.CubicOut));
        show.Add(
            0.0,
            1.0,
            new Animation(v => VictoryModalCard.Scale = v, 0.90, 1.0, Easing.CubicOut)
        );
        show.Commit(VictoryModalHost, VictoryModalAnimName, length: 260);
    }

    private void HideVictoryModalImmediate()
    {
        _isVictoryModalShown = false;
        SetBackgroundAccessibilityHidden(hidden: false);
        VictoryModalHost.AbortAnimation(VictoryModalAnimName);
        VictoryModalHost.IsVisible = false;
        VictoryModalHost.Opacity = 0;
        VictoryModalCard.Opacity = 0;
        VictoryModalCard.Scale = 1;
    }

    private void SetBackgroundAccessibilityHidden(bool hidden)
    {
        AutomationProperties.SetExcludedWithChildren(HeaderHost, hidden);
        AutomationProperties.SetExcludedWithChildren(StatusHost, hidden);
        AutomationProperties.SetExcludedWithChildren(BoardContainer, hidden);
        AutomationProperties.SetExcludedWithChildren(ActionsHost, hidden);
    }

    private bool IsDarkTheme()
    {
        if (Application.Current is null)
        {
            return false;
        }

        return Application.Current.UserAppTheme switch
        {
            AppTheme.Dark => true,
            AppTheme.Light => false,
            _ => Application.Current.RequestedTheme == AppTheme.Dark,
        };
    }
}
