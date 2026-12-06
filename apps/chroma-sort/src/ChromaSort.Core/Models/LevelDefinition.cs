using System.Collections.Immutable;

namespace ChromaSort.Core;

public readonly record struct LevelSpec(int ColorCount, int EmptyTubeCount)
{
    public int TotalTubeCount => ColorCount + EmptyTubeCount;
}

public sealed record LevelDefinition(long Seed, int ColorCount, ImmutableArray<Tube> InitialTubes);
