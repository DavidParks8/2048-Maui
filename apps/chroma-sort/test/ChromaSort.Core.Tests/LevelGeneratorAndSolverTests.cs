using System.Collections.Immutable;
using ChromaSort.Core;

namespace ChromaSort.Core.Tests;

[TestClass]
public sealed class LevelGeneratorAndSolverTests
{
    [TestMethod]
    public void Generate_SameSeedRepeatedly_ProducesIdenticalBoards()
    {
        long[] seeds = [1, 2, 15, 42, 100, 123_456, 999_999_999];

        foreach (long seed in seeds)
        {
            LevelDefinition first = LevelGenerator.Generate(seed);
            LevelDefinition second = LevelGenerator.Generate(seed);

            Assert.AreEqual(first.Seed, second.Seed);
            Assert.AreEqual(first.ColorCount, second.ColorCount);
            CollectionAssert.AreEqual(first.InitialTubes.ToArray(), second.InitialTubes.ToArray());
        }
    }

    [TestMethod]
    public void Generate_InvalidSeed_ThrowsArgumentOutOfRangeException()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => LevelGenerator.Generate(0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => LevelGenerator.Generate(-5));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            LevelGenerator.Generate(LevelGenerator.MaxSeed + 1)
        );
    }

    [TestMethod]
    public void BuildVerifiedFallback_ProducesValidSolvableBoardAcrossColorCounts()
    {
        int[] colorCounts = [3, 6, 10, 12];
        foreach (int colors in colorCounts)
        {
            SplitMix64 rng = new((ulong)colors * 1337UL);
            LevelSpec spec = new(colors, EmptyTubeCount: 2);
            ImmutableArray<Tube> tubes = LevelGenerator.BuildVerifiedFallback(spec, ref rng);

            Assert.AreEqual(spec.TotalTubeCount, tubes.Length);
            Assert.IsFalse(ChromaSortSolver.IsWon(tubes.AsSpan()));
            SolverResult solved = ChromaSortSolver.Solve(tubes.AsSpan());
            Assert.AreEqual(SolverStatus.Solved, solved.Status);

            ImmutableArray<Tube> pairwise = LevelGenerator.BuildPairwiseFallback(spec);
            Assert.AreEqual(spec.TotalTubeCount, pairwise.Length);
            Assert.AreEqual(SolverStatus.Solved, ChromaSortSolver.Solve(pairwise.AsSpan()).Status);
        }
    }

    [TestMethod]
    public void Solve_AlreadyWonBudgetExceededAndValidationGuards_BehavePredictably()
    {
        Tube[] won = [Tube.FromColors([0, 0, 0, 0]), Tube.Empty];
        SolverResult wonResult = ChromaSortSolver.Solve(won);
        Assert.AreEqual(SolverStatus.Solved, wonResult.Status);
        Assert.IsNull(wonResult.FirstMove);
        Assert.AreEqual(0, wonResult.SolutionDepth);

        LevelDefinition hard = LevelGenerator.Generate(50);
        SolverResult capped = ChromaSortSolver.Solve(
            hard.InitialTubes.AsSpan(),
            maxExpandedStates: 1
        );
        Assert.AreEqual(SolverStatus.BudgetExceeded, capped.Status);
        Assert.IsNull(capped.FirstMove);

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            ChromaSortSolver.Solve(won, maxExpandedStates: 0)
        );
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            ChromaSortSolver.Solve(new Tube[ChromaSortSolver.MaxSupportedTubes + 1])
        );
        Assert.ThrowsExactly<ArgumentException>(() =>
            ChromaSortSolver.Solve(won, hiddenCounts: [0])
        );

        SplitMix64 rng = new(42);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => rng.NextInt(0));
    }

    [TestMethod]
    public void Generate_Seeds1Through120AndLargeChallengeSeeds_AllValidNonTrivialAndSolvable()
    {
        List<long> seedsToCheck = [];
        for (long s = 1; s <= 120; s++)
        {
            seedsToCheck.Add(s);
        }

        seedsToCheck.AddRange([
            500,
            700,
            750,
            751,
            900,
            1_000,
            1_201,
            1_400,
            1_801,
            2_001,
            2_350,
            42_042,
            777_777,
            999_999_990,
            999_999_996,
            999_999_999,
        ]);

        Span<int> counts = stackalloc int[Tube.MaxColorCount];
        Span<byte> hiddenCounts = stackalloc byte[ChromaSortSolver.MaxSupportedTubes];

        foreach (long seed in seedsToCheck)
        {
            LevelDefinition level = LevelGenerator.Generate(seed);
            LevelSpec spec = LevelGenerator.GetSpec(seed);

            if (seed < LevelGenerator.RampStart)
            {
                Assert.AreEqual(seed >= 4 && seed % 4 == 0, spec.HasHiddenBars);
            }

            Assert.AreEqual(spec.HasHiddenBars, level.HasHiddenBars);
            Assert.AreEqual(
                spec.ColorCount,
                level.ColorCount,
                $"Seed {seed} color count mismatch."
            );
            Assert.AreEqual(
                spec.TotalTubeCount,
                level.InitialTubes.Length,
                $"Seed {seed} tube count mismatch."
            );
            Assert.IsFalse(
                ChromaSortSolver.IsWon(level.InitialTubes.AsSpan()),
                $"Seed {seed} started solved."
            );

            // Verify exact conservation of bars per color.
            counts.Clear();
            foreach (Tube tube in level.InitialTubes)
            {
                for (int slot = 0; slot < tube.Count; slot++)
                {
                    counts[tube[slot]]++;
                }
            }

            for (int c = 0; c < level.ColorCount; c++)
            {
                Assert.AreEqual(
                    spec.BarsPerColor,
                    counts[c],
                    $"Seed {seed} color {c} bar count mismatch."
                );
            }

            Span<byte> activeHidden = hiddenCounts[..level.InitialTubes.Length];
            LevelGenerator.FillInitialHiddenCounts(
                level.InitialTubes.AsSpan(),
                level.HasHiddenBars,
                activeHidden
            );
            SolverResult solved = ChromaSortSolver.Solve(
                level.InitialTubes.AsSpan(),
                hiddenCounts: activeHidden
            );
            Assert.AreEqual(
                SolverStatus.Solved,
                solved.Status,
                $"Seed {seed} ({level.ColorCount} colors, hidden={level.HasHiddenBars}) failed to solve (status={solved.Status}, expanded={solved.ExpandedStates})."
            );
            Assert.IsNotNull(solved.FirstMove, $"Seed {seed} returned null FirstMove.");
        }
    }

    [TestMethod]
    public void FindHint_FollowHintsToCompletion_WinsStandardAndMysteryLevels()
    {
        // Play standard, mystery, mixed-size and late mystery seeds strictly via FindHint().
        foreach (long seed in new[] { 45L, 12L, 2_001L, 2_002L })
        {
            ChromaSortGameEngine engine = ChromaSortGameEngine.FromSeed(seed);
            int safetyLimit = 200;

            while (!engine.IsWon && safetyLimit-- > 0)
            {
                SolverResult hint = engine.FindHint();
                Assert.AreEqual(SolverStatus.Solved, hint.Status, $"Seed {seed} hint failed.");
                Assert.IsNotNull(hint.FirstMove);

                MoveResult move = engine.TryMove(
                    hint.FirstMove.Value.FromTube,
                    hint.FirstMove.Value.ToTube
                );
                Assert.IsTrue(move.Succeeded);
                Assert.AreEqual(hint.FirstMove.Value.Count, move.Move.Count);
            }

            Assert.IsTrue(engine.IsWon, $"Following hints on seed {seed} should reach victory.");
            for (int i = 0; i < engine.TubeCount; i++)
            {
                Assert.AreEqual(0, engine.GetHiddenCount(i));
            }
        }
    }

    [TestMethod]
    public void Generate_LevelsBeforeRamp_NeverChange()
    {
        // Players' saves replay moves against regenerated levels, so this hash must stay fixed.
        ulong hash = 14695981039346656037UL;
        for (long seed = 1; seed < LevelGenerator.RampStart; seed++)
        {
            LevelDefinition level = LevelGenerator.Generate(seed);
            Add(level.ColorCount);
            Add(level.HasHiddenBars ? 1 : 0);
            foreach (Tube tube in level.InitialTubes)
            {
                Assert.AreEqual(Tube.StandardCapacity, tube.Capacity);
                Add(tube.Count);
                for (int slot = 0; slot < tube.Count; slot++)
                {
                    Add(tube[slot]);
                }
            }
        }

        Assert.AreEqual(0x82AFD1A45DD57409UL, hash);

        void Add(int value)
        {
            hash ^= (byte)value;
            hash *= 1099511628211UL;
        }
    }

    [TestMethod]
    public void GetSpec_FromRampStart_OnlyEverGetsHarder()
    {
        LevelSpec previous = LevelGenerator.GetSpec(LevelGenerator.RampStart - 10);
        for (long seed = LevelGenerator.RampStart; seed <= 3_000; seed += 10)
        {
            LevelSpec spec = LevelGenerator.GetSpec(seed);
            Assert.IsGreaterThanOrEqualTo(previous.ColorCount, spec.ColorCount);
            Assert.IsGreaterThanOrEqualTo(previous.BarsPerColor, spec.BarsPerColor);
            Assert.IsGreaterThanOrEqualTo(previous.ShortEmptyBy, spec.ShortEmptyBy);
            Assert.IsGreaterThanOrEqualTo(previous.Candidates, spec.Candidates);
            previous = spec;
        }

        Assert.AreEqual(5, LevelGenerator.GetSpec(700).BarsPerColor);
        Assert.IsTrue(LevelGenerator.GetSpec(751).HasMixedTubes);
        Assert.AreEqual(7, LevelGenerator.GetSpec(LevelGenerator.MaxSeed).BarsPerColor);
    }

    [TestMethod]
    public void Generate_RampLevels_UseRequestedTubeSizesInsteadOfEasyFallback()
    {
        for (long seed = 901; seed < 4_000; seed += 31)
        {
            LevelSpec spec = LevelGenerator.GetSpec(seed);
            ImmutableArray<Tube> tubes = LevelGenerator.Generate(seed).InitialTubes;

            Assert.AreEqual(
                spec.BarsPerColor - spec.ShortEmptyBy,
                tubes[^1].Capacity,
                $"Seed {seed} used the fallback."
            );
            Assert.AreEqual(
                spec.HasMixedTubes ? 1 : 0,
                tubes.Count(tube => tube.Capacity > spec.BarsPerColor),
                $"Seed {seed} tall tube count."
            );
        }
    }

    [TestMethod]
    public void Generate_WithMoreCandidates_KeepsHardestDeal()
    {
        long single = 0;
        long scored = 0;
        for (long seed = 1; seed <= 20; seed++)
        {
            single += Explored(new LevelSpec(10, 2));
            scored += Explored(new LevelSpec(10, 2, Candidates: 8));

            int Explored(LevelSpec spec) =>
                ChromaSortSolver
                    .Solve(LevelGenerator.Generate(seed, spec).InitialTubes.AsSpan())
                    .ExpandedStates;
        }

        Assert.IsGreaterThan(single * 2, scored);
    }
}
