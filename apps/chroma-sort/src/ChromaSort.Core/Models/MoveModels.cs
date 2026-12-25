namespace ChromaSort.Core;

public enum MoveFailureReason
{
    None = 0,
    InvalidIndex = 1,
    SameTube = 2,
    SourceEmpty = 3,
    DestinationFull = 4,
    ColorMismatch = 5,
}

public readonly record struct MoveRecord(
    int FromTube,
    int ToTube,
    byte Color,
    int Count,
    int FromStartSlot,
    int ToStartSlot,
    byte PreviousFromHiddenCount = 0,
    byte PreviousToHiddenCount = 0
);

public readonly record struct MoveResult(
    bool Succeeded,
    MoveRecord Move,
    MoveFailureReason FailureReason,
    bool DestinationCompleted,
    bool IsLevelWon,
    int RevealedSourceSlot = -1,
    byte RevealedSourceColor = 0
);
