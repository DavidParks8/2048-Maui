namespace ChromaSort.ViewModels;

public sealed record LevelTileItem(
    long Seed,
    bool IsCompleted,
    bool IsCurrent,
    string SemanticDescription
);
