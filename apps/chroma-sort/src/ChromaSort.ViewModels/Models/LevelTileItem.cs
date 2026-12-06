namespace ChromaSort.ViewModels;

public sealed record LevelTileItem(
    long Seed,
    bool IsCompleted,
    bool IsCurrent,
    bool IsLocked,
    int? BestMoves,
    string MovesBadgeText,
    string SemanticDescription
)
{
    public bool HasMovesBadge => !string.IsNullOrEmpty(MovesBadgeText);
}
