using System.Collections.Immutable;

namespace ChromaSort.Core;

/// <param name="BarsPerColor">Bars of each color, and the normal tube size.</param>
/// <param name="HasMixedTubes">One filled tube holds an extra bar and another holds one fewer.</param>
/// <param name="ShortEmptyBy">How many slots the last empty tube is missing.</param>
/// <param name="Candidates">Solvable deals to score; the hardest one is kept.</param>
public readonly record struct LevelSpec(
    int ColorCount,
    int EmptyTubeCount,
    bool HasHiddenBars = false,
    int BarsPerColor = Tube.StandardCapacity,
    bool HasMixedTubes = false,
    int ShortEmptyBy = 0,
    int Candidates = 1
)
{
    public int TotalTubeCount => ColorCount + EmptyTubeCount;
}

public sealed record LevelDefinition(
    long Seed,
    int ColorCount,
    ImmutableArray<Tube> InitialTubes,
    bool HasHiddenBars = false
);
