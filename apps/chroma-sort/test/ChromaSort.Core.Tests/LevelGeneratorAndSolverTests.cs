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

        seedsToCheck.AddRange([500, 1_000, 42_042, 777_777, 999_999_990, 999_999_996, 999_999_999]);

        Span<int> counts = stackalloc int[Tube.MaxColorCount];
        Span<byte> hiddenCounts = stackalloc byte[ChromaSortSolver.MaxSupportedTubes];

        foreach (long seed in seedsToCheck)
        {
            LevelDefinition level = LevelGenerator.Generate(seed);
            LevelSpec spec = LevelGenerator.GetSpec(seed);

            Assert.AreEqual(seed >= 4 && seed % 4 == 0, spec.HasHiddenBars);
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

            // Verify exact conservation of 4 bars per color.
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
                    Tube.Capacity,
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
        // Play Seed 45 (standard 10-color) and Seed 12 (mystery 7-color hidden-bar) strictly via FindHint().
        foreach (long seed in new[] { 45L, 12L })
        {
            ChromaSortGameEngine engine = ChromaSortGameEngine.FromSeed(seed);
            int safetyLimit = 140;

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
}
