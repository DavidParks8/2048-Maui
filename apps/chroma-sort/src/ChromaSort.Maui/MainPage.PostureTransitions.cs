namespace ChromaSort.Maui;

public partial class MainPage
{
    private const string BoardPostureAnimation = "ChromaBoardPosture";

    private Rect? _pendingBoardPostureBounds;
    private bool _isBoardPostureTransitioning;
    private int _boardPostureRevision;

    partial void PreparePostureLayout();

    private void BeginBoardPostureTransition()
    {
        Rect previous = new(
            BoardContainer.X,
            BoardContainer.Y,
            BoardContainer.Width,
            BoardContainer.Height
        );
        double scale = BoardContainer.Scale;
        previous = new Rect(
            previous.Center.X + BoardContainer.TranslationX - (previous.Width * scale / 2),
            previous.Center.Y + BoardContainer.TranslationY - (previous.Height * scale / 2),
            previous.Width * scale,
            previous.Height * scale
        );

        EndBoardPostureTransition();
        _animator.CancelFlightAndSnap();

        if (previous.IsEmpty || _viewModel.EffectiveReduceMotion)
        {
            return;
        }

        _pendingBoardPostureBounds = previous;
        _isBoardPostureTransitioning = true;
        BoardContainer.InputTransparent = true;
        ActionsContainer.InputTransparent = true;
        int revision = _boardPostureRevision;
        Dispatcher.Dispatch(() => StartBoardPostureTransition(revision));
    }

    private void StartBoardPostureTransition(int revision)
    {
        if (revision != _boardPostureRevision || _pendingBoardPostureBounds is not Rect previous)
        {
            return;
        }

        PreparePostureLayout();
        if (revision != _boardPostureRevision || !_isBoardPostureTransitioning)
        {
            return;
        }

        Rect target = new(
            BoardContainer.X,
            BoardContainer.Y,
            BoardContainer.Width,
            BoardContainer.Height
        );
        _pendingBoardPostureBounds = null;
        if (
            target.IsEmpty
            || previous == target
            || target.Width <= 0
            || _viewModel.EffectiveReduceMotion
        )
        {
            EndBoardPostureTransition();
            return;
        }

        double offsetX = previous.Center.X - target.Center.X;
        double offsetY = previous.Center.Y - target.Center.Y;
        double initialScale = Math.Clamp(previous.Width / target.Width, 0.5, 2.0);
        SetProgress(0);

        Animation anim = new(SetProgress);
        anim.Commit(
            BoardContainer,
            BoardPostureAnimation,
            length: 220,
            easing: Easing.CubicOut,
            finished: (_, _) =>
            {
                if (revision == _boardPostureRevision)
                {
                    EndBoardPostureTransition();
                }
            }
        );

        void SetProgress(double progress)
        {
            BoardContainer.TranslationX = offsetX * (1 - progress);
            BoardContainer.TranslationY = offsetY * (1 - progress);
            BoardContainer.Scale = 1 + ((initialScale - 1) * (1 - progress));
        }
    }

    private void EndBoardPostureTransition()
    {
        _boardPostureRevision++;
        _pendingBoardPostureBounds = null;
        BoardContainer.AbortAnimation(BoardPostureAnimation);
        BoardContainer.TranslationX = 0;
        BoardContainer.TranslationY = 0;
        BoardContainer.Scale = 1;
        if (_isBoardPostureTransitioning)
        {
            _isBoardPostureTransitioning = false;
            BoardContainer.InputTransparent = false;
            ActionsContainer.InputTransparent = false;
        }
    }
}
