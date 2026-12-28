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

    /// <summary>First level of the late-game difficulty ramp. Earlier levels never change.</summary>
    public const long RampStart = 700;

    private const int MaxRandomDealAttempts = 32;
    private const int ScoringBudget = 2_000;
    private const int TotalScoringBudget = 5_000;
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

        return seed >= RampStart
            ? GetRampSpec(seed, colors)
            : new LevelSpec(colors, EmptyTubeCount: 2, HasHiddenBars: seed >= 4 && seed % 4 == 0);
    }

    // Every knob only ever tightens. Screen size and generation time cap them all by level
    // 2350, after which difficulty holds steady.
    private static LevelSpec GetRampSpec(long seed, int baseColors)
    {
        int minColors = seed switch
        {
            < 1600 => 10,
            < 2200 => 11,
            _ => 12,
        };
        int mysteryEvery = seed switch
        {
            < 1000 => 4,
            < 2000 => 3,
            _ => 2,
        };

        return new LevelSpec(
            Math.Max(baseColors, minColors),
            EmptyTubeCount: 2,
            HasHiddenBars: seed % mysteryEvery == 0,
            BarsPerColor: seed switch
            {
                < 1200 => 5,
                < 1800 => 6,
                _ => 7,
            },
            HasMixedTubes: seed >= 750 && seed % 2 == 1,
            ShortEmptyBy: seed switch
            {
                < 900 => 0,
                < 1400 => 1,
                < 2000 => 2,
                _ => 3,
            },
            Candidates: (int)Math.Min(2 + ((seed - RampStart) / 75), 24)
        );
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

    public static LevelDefinition Generate(long seed) => Generate(seed, GetSpec(seed));

    internal static LevelDefinition Generate(long seed, LevelSpec spec)
    {
        ulong mixedSeed = unchecked((ulong)seed * 0x9E3779B97F4A7C15UL) ^ 0xD1B54A32D192ED03UL;
        SplitMix64 rng = new(mixedSeed);

        Span<byte> barPool = stackalloc byte[spec.ColorCount * spec.BarsPerColor];
        Span<byte> sizes = stackalloc byte[spec.ColorCount];
        Span<Tube> tubes = stackalloc Tube[spec.TotalTubeCount];
        Span<byte> hiddenCounts = stackalloc byte[spec.TotalTubeCount];
        ImmutableArray<Tube> hardest = default;
        int hardestScore = -1;
        int solved = 0;
        int explored = 0;
        int budget = spec.Candidates == 1 ? ChromaSortSolver.DefaultVerifyBudget : ScoringBudget;

        // Counting explored states, not time, bounds the wait while staying deterministic.
        for (
            int attempt = 0;
            attempt < MaxRandomDealAttempts
                && solved < spec.Candidates
                && (solved == 0 || explored < TotalScoringBudget);
            attempt++
        )
        {
            FillPool(barPool, spec);
            rng.Shuffle(barPool);
            FillSizes(sizes, spec, ref rng);

            DealFullTubes(barPool, sizes, spec.BarsPerColor, tubes);
            AddEmptyTubes(tubes, spec);

            if (IsTrivialStart(tubes, spec.ColorCount))
            {
                continue;
            }

            FillInitialHiddenCounts(tubes, spec.HasHiddenBars, hiddenCounts);
            SolverResult verification = ChromaSortSolver.Solve(tubes, budget, hiddenCounts);
            explored += verification.ExpandedStates;

            if (verification.Status == SolverStatus.Solved && verification.SolutionDepth >= 2)
            {
                solved++;

                // States the solver had to explore is a free, deterministic measure of how many
                // tempting wrong turns a deal offers.
                if (verification.ExpandedStates > hardestScore)
                {
                    hardestScore = verification.ExpandedStates;
                    hardest = ImmutableArray.Create(tubes);
                }
            }
        }

        return new LevelDefinition(
            seed,
            spec.ColorCount,
            hardest.IsDefault ? BuildVerifiedFallback(spec, ref rng) : hardest,
            spec.HasHiddenBars
        );
    }

    internal static ImmutableArray<Tube> BuildVerifiedFallback(LevelSpec spec, ref SplitMix64 rng)
    {
        Span<Tube> tubes = stackalloc Tube[spec.TotalTubeCount];
        Span<byte> bars = stackalloc byte[spec.BarsPerColor];
        Span<byte> hiddenCounts = stackalloc byte[spec.TotalTubeCount];

        // Fallbacks ignore mixed tube sizes: equal tubes keep them reliably solvable.
        tubes.Fill(Tube.CreateEmpty(spec.BarsPerColor, spec.BarsPerColor));

        // Deterministic cyclic distribution permuted per tube and verified solvable.
        for (int attempt = 0; attempt < MaxFallbackPerturbations; attempt++)
        {
            for (int t = 0; t < spec.ColorCount; t++)
            {
                for (int slot = 0; slot < spec.BarsPerColor; slot++)
                {
                    bars[slot] = (byte)((t + slot) % spec.ColorCount);
                }

                rng.Shuffle(bars);
                tubes[t] = tubes[t].Fill(bars);
            }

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
        // Unconditional solvable fallback: each tube's top half rotates to the next color.
        Span<Tube> tubes = stackalloc Tube[spec.TotalTubeCount];
        tubes.Fill(Tube.CreateEmpty(spec.BarsPerColor, spec.BarsPerColor));
        Span<byte> bars = stackalloc byte[spec.BarsPerColor];
        for (int t = 0; t < spec.ColorCount; t++)
        {
            byte primary = (byte)t;
            byte swapped = (byte)((t + 1) % spec.ColorCount);
            bars[..(spec.BarsPerColor / 2)].Fill(primary);
            bars[(spec.BarsPerColor / 2)..].Fill(swapped);
            tubes[t] = tubes[t].Fill(bars);
        }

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

    private static void FillPool(Span<byte> barPool, LevelSpec spec)
    {
        for (int i = 0; i < barPool.Length; i++)
        {
            barPool[i] = (byte)(i / spec.BarsPerColor);
        }
    }

    private static void FillSizes(Span<byte> sizes, LevelSpec spec, ref SplitMix64 rng)
    {
        sizes.Fill((byte)spec.BarsPerColor);
        if (spec.HasMixedTubes)
        {
            sizes[0]++;
            sizes[1]--;
            rng.Shuffle(sizes);
        }
    }

    private static void DealFullTubes(
        ReadOnlySpan<byte> barPool,
        ReadOnlySpan<byte> sizes,
        int barsPerColor,
        Span<Tube> tubes
    )
    {
        for (int t = 0; t < sizes.Length; t++)
        {
            tubes[t] = Tube.CreateEmpty(sizes[t], barsPerColor).Fill(barPool[..sizes[t]]);
            barPool = barPool[sizes[t]..];
        }
    }

    private static void AddEmptyTubes(Span<Tube> tubes, LevelSpec spec)
    {
        tubes[spec.ColorCount..].Fill(Tube.CreateEmpty(spec.BarsPerColor, spec.BarsPerColor));
        tubes[^1] = Tube.CreateEmpty(spec.BarsPerColor - spec.ShortEmptyBy, spec.BarsPerColor);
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
