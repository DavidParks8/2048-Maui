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
            CollectionAssert.AreEqual(first.InitialTubes, second.InitialTubes);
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
    public void Generate_Seeds1Through120AndLargeChallengeSeeds_AllValidNonTrivialAndSolvable()
    {
        List<long> seedsToCheck = [];
        for (long s = 1; s <= 120; s++)
        {
            seedsToCheck.Add(s);
        }

        seedsToCheck.AddRange([500, 1_000, 42_042, 777_777, 999_999_990, 999_999_999]);

        Span<int> counts = stackalloc int[Tube.MaxColorCount];

        foreach (long seed in seedsToCheck)
        {
            LevelDefinition level = LevelGenerator.Generate(seed);
            LevelSpec spec = LevelGenerator.GetSpec(seed);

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
                ChromaSortSolver.IsWon(level.InitialTubes),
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

            SolverResult solved = ChromaSortSolver.Solve(level.InitialTubes);
            Assert.AreEqual(
                SolverStatus.Solved,
                solved.Status,
                $"Seed {seed} ({level.ColorCount} colors) failed to solve (status={solved.Status}, expanded={solved.ExpandedStates})."
            );
            Assert.IsNotNull(solved.FirstMove, $"Seed {seed} returned null FirstMove.");
        }
    }

    [TestMethod]
    public void FindHint_FollowHintsToCompletion_WinsLevel()
    {
        // Play Seed 45 (10 colors, 12 tubes) all the way to victory strictly via FindHint().
        ChromaSortGameEngine engine = ChromaSortGameEngine.FromSeed(45);
        int safetyLimit = 120;

        while (!engine.IsWon && safetyLimit-- > 0)
        {
            SolverResult hint = engine.FindHint();
            Assert.AreEqual(SolverStatus.Solved, hint.Status);
            Assert.IsNotNull(hint.FirstMove);

            MoveResult move = engine.TryMove(
                hint.FirstMove.Value.FromTube,
                hint.FirstMove.Value.ToTube
            );
            Assert.IsTrue(move.Succeeded);
        }

        Assert.IsTrue(engine.IsWon, "Following hints should reach victory cleanly.");
    }
}
