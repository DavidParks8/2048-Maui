using ChromaSort.Core;

namespace ChromaSort.ViewModels;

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
