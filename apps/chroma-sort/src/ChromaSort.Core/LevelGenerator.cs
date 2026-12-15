using System.Collections.Immutable;

namespace ChromaSort.Core;

/// <summary>
/// Deterministically generates solvable ChromaSort levels from any positive numeric seed.
/// Level number N maps directly to Seed N across all platforms.
/// </summary>
public static class LevelGenerator
{
    public const long MinSeed = 1;
    public const long MaxSeed = 999_999_999;

    private const int MaxRandomDealAttempts = 32;
    private const int MaxFallbackPerturbations = 16;

    public static LevelSpec GetSpec(long seed)
    {
        ValidateSeed(seed);

        int colors = seed switch
        {
            1 => 3,
            <= 3 => 4,
            <= 6 => 5,
            <= 10 => 6,
            <= 16 => 7,
            <= 25 => 8,
            <= 40 => 9,
            >= 50 when seed % 10 == 0 => 12,
            >= 50 when seed % 5 == 0 => 11,
            _ => 10,
        };

        bool hasHiddenBars = seed >= 4 && seed % 4 == 0;
        return new LevelSpec(colors, EmptyTubeCount: 2, hasHiddenBars);
    }

    internal static void FillInitialHiddenCounts(
        ReadOnlySpan<Tube> tubes,
        bool hasHiddenBars,
        Span<byte> destination
    )
    {
        if (!hasHiddenBars)
        {
            destination.Clear();
            return;
        }

        for (int i = 0; i < tubes.Length; i++)
        {
            Tube tube = tubes[i];
            destination[i] = tube.IsEmpty || tube.IsComplete ? (byte)0 : (byte)(tube.Count - 1);
        }
    }

    public static LevelDefinition Generate(long seed)
    {
        ValidateSeed(seed);

        LevelSpec spec = GetSpec(seed);
        ulong mixedSeed = unchecked((ulong)seed * 0x9E3779B97F4A7C15UL) ^ 0xD1B54A32D192ED03UL;
        SplitMix64 rng = new(mixedSeed);

        Span<byte> barPool = stackalloc byte[spec.ColorCount * Tube.Capacity];
        Span<Tube> tubes = stackalloc Tube[spec.TotalTubeCount];
        Span<byte> hiddenCounts = stackalloc byte[spec.TotalTubeCount];

        for (int attempt = 0; attempt < MaxRandomDealAttempts; attempt++)
        {
            FillPool(barPool, spec.ColorCount);
            rng.Shuffle(barPool);

            DealFullTubes(barPool, spec.ColorCount, tubes);
            tubes[spec.ColorCount..].Clear();

            if (IsTrivialStart(tubes, spec.ColorCount))
            {
                continue;
            }

            FillInitialHiddenCounts(tubes, spec.HasHiddenBars, hiddenCounts);
            SolverResult verification = ChromaSortSolver.Solve(
                tubes,
                ChromaSortSolver.DefaultVerifyBudget,
                hiddenCounts
            );

            if (verification.Status == SolverStatus.Solved && verification.SolutionDepth >= 2)
            {
                return new LevelDefinition(
                    seed,
                    spec.ColorCount,
                    ImmutableArray.Create(tubes),
                    spec.HasHiddenBars
                );
            }
        }

        ImmutableArray<Tube> fallback = BuildVerifiedFallback(spec, ref rng);
        return new LevelDefinition(seed, spec.ColorCount, fallback, spec.HasHiddenBars);
    }

    internal static ImmutableArray<Tube> BuildVerifiedFallback(LevelSpec spec, ref SplitMix64 rng)
    {
        Span<Tube> tubes = stackalloc Tube[spec.TotalTubeCount];
        Span<byte> bars = stackalloc byte[Tube.Capacity];
        Span<byte> hiddenCounts = stackalloc byte[spec.TotalTubeCount];

        // Deterministic cyclic distribution permuted per tube and verified solvable.
        for (int attempt = 0; attempt < MaxFallbackPerturbations; attempt++)
        {
            for (int t = 0; t < spec.ColorCount; t++)
            {
                for (int slot = 0; slot < Tube.Capacity; slot++)
                {
                    bars[slot] = (byte)((t + slot) % spec.ColorCount);
                }

                rng.Shuffle(bars);
                tubes[t] = Tube.FromColors(bars);
            }

            tubes[spec.ColorCount..].Clear();
            FillInitialHiddenCounts(tubes, spec.HasHiddenBars, hiddenCounts);

            SolverResult verified = ChromaSortSolver.Solve(
                tubes,
                ChromaSortSolver.DefaultHintBudget,
                hiddenCounts
            );
            if (verified.Status == SolverStatus.Solved)
            {
                return ImmutableArray.Create(tubes);
            }
        }

        return BuildPairwiseFallback(spec);
    }

    internal static ImmutableArray<Tube> BuildPairwiseFallback(LevelSpec spec)
    {
        // Unconditional solvable fallback: adjacent-color 2-bar pair rotation across solved tubes.
        Span<Tube> tubes = stackalloc Tube[spec.TotalTubeCount];
        Span<byte> bars = stackalloc byte[Tube.Capacity];
        for (int t = 0; t < spec.ColorCount; t++)
        {
            byte primary = (byte)t;
            byte swapped = (byte)((t + 1) % spec.ColorCount);
            bars[0] = primary;
            bars[1] = primary;
            bars[2] = swapped;
            bars[3] = swapped;
            tubes[t] = Tube.FromColors(bars);
        }

        tubes[spec.ColorCount..].Clear();
        return ImmutableArray.Create(tubes);
    }

    private static void ValidateSeed(long seed)
    {
        if (seed < MinSeed || seed > MaxSeed)
        {
            throw new ArgumentOutOfRangeException(
                nameof(seed),
                seed,
                $"Seed must be between {MinSeed} and {MaxSeed}."
            );
        }
    }

    private static void FillPool(Span<byte> barPool, int colorCount)
    {
        int idx = 0;
        for (byte color = 0; color < colorCount; color++)
        {
            for (int copy = 0; copy < Tube.Capacity; copy++)
            {
                barPool[idx++] = color;
            }
        }
    }

    private static void DealFullTubes(ReadOnlySpan<byte> barPool, int colorCount, Span<Tube> tubes)
    {
        for (int t = 0; t < colorCount; t++)
        {
            tubes[t] = Tube.FromColors(barPool.Slice(t * Tube.Capacity, Tube.Capacity));
        }
    }

    private static bool IsTrivialStart(ReadOnlySpan<Tube> tubes, int colorCount)
    {
        int threeRuns = 0;
        for (int i = 0; i < colorCount; i++)
        {
            Tube tube = tubes[i];
            if (tube.IsComplete)
            {
                return true;
            }

            if (tube.TopRunLength >= 3)
            {
                threeRuns++;
            }
        }

        return colorCount >= 5 && threeRuns > 1;
    }
}
