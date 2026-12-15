namespace ChromaSort.ViewModels;

public sealed record LevelTileItem(
    long Seed,
    bool IsCompleted,
    bool IsCurrent,
    bool IsLocked,
    bool IsMystery,
    string MovesBadgeText,
    string SemanticDescription
)
{
    public bool IsUnlocked => !IsLocked;

    public bool HasMovesBadge => !string.IsNullOrEmpty(MovesBadgeText);
}
