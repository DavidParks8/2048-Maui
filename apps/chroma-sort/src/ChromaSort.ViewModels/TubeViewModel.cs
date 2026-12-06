using ChromaSort.Core;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ChromaSort.ViewModels;

public sealed partial class TubeViewModel : ObservableObject
{
    public int Index { get; }

    public int DisplayNumber => Index + 1;

    [ObservableProperty]
    private Tube _state;

    [ObservableProperty]
    private bool _isSelected;

    [ObservableProperty]
    private bool _isComplete;

    [ObservableProperty]
    private bool _isHintSource;

    [ObservableProperty]
    private bool _isHintDestination;

    [ObservableProperty]
    private bool _isValidTarget;

    [ObservableProperty]
    private string _semanticDescription = string.Empty;

    [ObservableProperty]
    private string _semanticHint = string.Empty;

    [ObservableProperty]
    private int _visualVersion;

    public TubeViewModel(int index, Tube initialState)
    {
        Index = index;
        _state = initialState;
        _isComplete = initialState.IsComplete;
    }

    public void TouchVisual() => VisualVersion++;
}

public sealed class BarMoveAnimationEventArgs(
    int fromTube,
    int toTube,
    byte color,
    int count,
    int fromStartSlot,
    int toStartSlot,
    bool isUndo,
    bool destinationCompleted,
    bool isLevelWon
) : EventArgs
{
    public int FromTube { get; } = fromTube;
    public int ToTube { get; } = toTube;
    public byte Color { get; } = color;
    public int Count { get; } = count;
    public int FromStartSlot { get; } = fromStartSlot;
    public int ToStartSlot { get; } = toStartSlot;
    public bool IsUndo { get; } = isUndo;
    public bool DestinationCompleted { get; } = destinationCompleted;
    public bool IsLevelWon { get; } = isLevelWon;
}

public sealed class InvalidMoveEventArgs(int tubeIndex, MoveFailureReason reason) : EventArgs
{
    public int TubeIndex { get; } = tubeIndex;
    public MoveFailureReason Reason { get; } = reason;
}
