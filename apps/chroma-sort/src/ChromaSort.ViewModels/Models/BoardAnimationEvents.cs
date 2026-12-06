using ChromaSort.Core;

namespace ChromaSort.ViewModels;

public readonly record struct BarMoveAnimationEventArgs(
    int FromTube,
    int ToTube,
    byte Color,
    int Count,
    int FromStartSlot,
    int ToStartSlot,
    bool IsUndo,
    bool DestinationCompleted,
    bool IsLevelWon
);

public readonly record struct InvalidMoveEventArgs(int TubeIndex, MoveFailureReason Reason);
