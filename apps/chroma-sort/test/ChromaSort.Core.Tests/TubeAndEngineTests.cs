using System.Collections.Immutable;
using System.Text.Json;
using ChromaSort.Core;

namespace ChromaSort.Core.Tests;

[TestClass]
public sealed class TubeAndEngineTests
{
    [TestMethod]
    public void Tube_FromColorsOperationsAndEquality_EnforcesCapacityColorBoundsAndPacking()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Tube.FromColors([0, 1, 2, 3, 4]));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            Tube.FromColors([Tube.MaxColorCount])
        );

        Tube empty = Tube.Empty;
        Assert.AreEqual(0, empty.Count);
        Assert.IsTrue(empty.IsEmpty);
        Assert.IsFalse(empty.IsFull);
        Assert.IsFalse(empty.IsMonochrome);
        Assert.AreEqual(0, empty.TopRunLength);
        Assert.ThrowsExactly<InvalidOperationException>(() => _ = empty.TopColor);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => _ = empty[0]);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => empty.Pop(1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => empty.Push(Tube.MaxColorCount, 1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => empty.Push(0, 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => empty.Push(0, 5));

        Tube one = empty.Push(2, 1);
        Assert.AreEqual(1, one.Count);
        Assert.AreEqual((byte)2, one[0]);
        Assert.IsTrue(one.IsMonochrome);

        Tube two = one.Push(2, 1);
        Assert.AreEqual(2, two.Count);
        Tube three = two.Push(4, 1);
        Assert.AreEqual(3, three.Count);
        Assert.IsFalse(three.IsMonochrome);
        Tube four = three.Push(4, 1);
        Assert.AreEqual(4, four.Count);
        Assert.IsTrue(four.IsFull);

        Assert.AreEqual(three, four.Pop(1));
        Assert.AreEqual(two, four.Pop(2));
        Assert.AreEqual(one, four.Pop(3));
        Assert.AreEqual(empty, four.Pop(4));

        Tube duplicate = Tube.FromColors([2, 2, 4, 4]);
        Assert.IsTrue(four == duplicate);
        Assert.IsFalse(four != duplicate);
        Assert.IsTrue(four.Equals((object)duplicate));
        Assert.IsFalse(four.Equals("not a tube"));
        Assert.AreEqual(four.GetHashCode(), duplicate.GetHashCode());
    }

    [TestMethod]
    public void Tube_SizedDifferentlyFromBarsPerColor_CompletesOnlyWhenWholeColorIsGathered()
    {
        Tube small = Tube.CreateEmpty(capacity: 3, barsPerColor: 5).Push(1, 3);
        Assert.IsTrue(small.IsFull);
        Assert.IsTrue(small.IsMonochrome);
        Assert.IsFalse(small.IsComplete);

        Tube tall = Tube.CreateEmpty(capacity: 8, barsPerColor: 7).Push(11, 7);
        Assert.IsTrue(tall.IsComplete);
        Assert.AreEqual(1, tall.FreeSlots);
        Assert.IsFalse(tall.Push(11, 1).IsComplete);
        Assert.AreEqual(8, tall.Pop(7).Capacity);
        Assert.IsTrue(tall.Pop(7).IsEmpty);

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => small.Push(1, 1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Tube.CreateEmpty(9, 5));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Tube.CreateEmpty(5, 0));
    }

    [TestMethod]
    public void MixedTubes_LoneColorMovesOutOfSmallTubeToFinishInBigOne()
    {
        // The only way to win is to move color 0 out of the small tube into the empty big one.
        Tube big = Tube.CreateEmpty(capacity: 5, barsPerColor: 5);
        Tube small = Tube.CreateEmpty(capacity: 3, barsPerColor: 5);
        LevelDefinition level = new(1, 1, [small.Push(0, 3), small.Push(0, 2), big]);
        ChromaSortGameEngine engine = new(level);

        Assert.IsFalse(engine.IsWon);
        Assert.IsTrue(engine.HasAnyProductiveMove());
        while (!engine.IsWon)
        {
            MoveRecord hint = engine.FindHint().FirstMove!.Value;
            Assert.IsTrue(engine.TryMove(hint.FromTube, hint.ToTube).Succeeded);
            Assert.IsLessThanOrEqualTo(4, engine.MoveCount);
        }

        Assert.AreEqual(5, engine.GetTube(2).Count);
    }

    [TestMethod]
    public void Constructor_NullOrEmptyTubes_Throws()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => new ChromaSortGameEngine(null!));
        Assert.ThrowsExactly<ArgumentException>(() =>
            new ChromaSortGameEngine(new LevelDefinition(1, 0, ImmutableArray<Tube>.Empty))
        );
        Assert.ThrowsExactly<ArgumentException>(() =>
            new ChromaSortGameEngine(new LevelDefinition(1, 0, default))
        );
    }

    [TestMethod]
    public void TryMove_ContiguousMatchingTopRun_MovesAllBarsThatFit()
    {
        // Tube 0: [1, 0, 0] (top run: two 0s); Tube 1: [0, 0, 0] (1 free slot)
        LevelDefinition level = new(
            Seed: 1,
            ColorCount: 2,
            InitialTubes:
            [
                Tube.FromColors([1, 0, 0]),
                Tube.FromColors([0, 0, 0]),
                Tube.FromColors([1, 1, 1]),
                Tube.Empty,
            ]
        );
        ChromaSortGameEngine engine = new(level);

        MoveResult result = engine.TryMove(0, 1);

        Assert.IsTrue(result.Succeeded);
        Assert.AreEqual(1, result.Move.Count);
        Assert.AreEqual((byte)0, result.Move.Color);
        Assert.AreEqual(2, result.Move.FromStartSlot);
        Assert.AreEqual(3, result.Move.ToStartSlot);
        Assert.IsTrue(result.DestinationCompleted);
        Assert.IsFalse(result.IsLevelWon);
        Assert.AreEqual(2, engine.GetTube(0).Count);
        Assert.IsTrue(engine.GetTube(1).IsComplete);
        Assert.AreEqual(1, engine.MoveCount);
        Assert.AreEqual(4, engine.Tubes.Length);
    }

    [TestMethod]
    public void TryMove_MultipleContiguousBarsToEmptyTube_MovesEntireRunAndUndoesAtomically()
    {
        LevelDefinition level = new(
            Seed: 1,
            ColorCount: 2,
            InitialTubes: [Tube.FromColors([1, 0, 0, 0]), Tube.FromColors([0, 1, 1, 1]), Tube.Empty]
        );
        ChromaSortGameEngine engine = new(level);

        Assert.IsFalse(engine.TryUndo(out _));

        MoveResult move = engine.TryMove(0, 2);

        Assert.IsTrue(move.Succeeded);
        Assert.AreEqual(3, move.Move.Count);
        Assert.AreEqual(1, move.Move.FromStartSlot);
        Assert.AreEqual(0, move.Move.ToStartSlot);
        Assert.AreEqual(1, engine.GetTube(0).Count);
        Assert.AreEqual(3, engine.GetTube(2).Count);
        Assert.AreEqual(1, engine.MoveCount);

        bool undone = engine.TryUndo(out MoveRecord undoneMove);

        Assert.IsTrue(undone);
        Assert.AreEqual(move.Move, undoneMove);
        Assert.AreEqual(4, engine.GetTube(0).Count);
        Assert.IsTrue(engine.GetTube(2).IsEmpty);
        Assert.AreEqual(0, engine.MoveCount);
    }

    [TestMethod]
    public void TryMove_InvalidTargets_ReturnsSpecificFailureReason()
    {
        LevelDefinition level = new(
            Seed: 1,
            ColorCount: 2,
            InitialTubes:
            [
                Tube.FromColors([0, 1]),
                Tube.FromColors([1, 0]),
                Tube.FromColors([0, 0, 0, 0]),
                Tube.Empty,
            ]
        );
        ChromaSortGameEngine engine = new(level);

        Assert.AreEqual(MoveFailureReason.SameTube, engine.TryMove(0, 0).FailureReason);
        Assert.AreEqual(MoveFailureReason.SourceEmpty, engine.TryMove(3, 0).FailureReason);
        Assert.AreEqual(MoveFailureReason.ColorMismatch, engine.TryMove(0, 1).FailureReason);
        Assert.AreEqual(MoveFailureReason.DestinationFull, engine.TryMove(1, 2).FailureReason);
        Assert.AreEqual(MoveFailureReason.InvalidIndex, engine.TryMove(-1, 0).FailureReason);
        Assert.AreEqual(MoveFailureReason.InvalidIndex, engine.TryMove(0, 99).FailureReason);
    }

    [TestMethod]
    public void TryMove_FinalCompletingMove_ReportsLevelWonAndResetRestoresInitial()
    {
        LevelDefinition level = new(
            Seed: 1,
            ColorCount: 2,
            InitialTubes:
            [
                Tube.FromColors([0, 0, 0]),
                Tube.FromColors([1, 1, 1, 0]),
                Tube.FromColors([1]),
                Tube.Empty,
            ]
        );
        ChromaSortGameEngine engine = new(level);

        MoveResult first = engine.TryMove(1, 0);
        Assert.IsTrue(first.Succeeded);
        Assert.IsTrue(first.DestinationCompleted);
        Assert.IsFalse(first.IsLevelWon);

        MoveResult second = engine.TryMove(2, 1);
        Assert.IsTrue(second.Succeeded);
        Assert.IsTrue(second.DestinationCompleted);
        Assert.IsTrue(second.IsLevelWon);
        Assert.IsTrue(engine.IsWon);

        engine.Reset();
        Assert.IsFalse(engine.IsWon);
        Assert.AreEqual(0, engine.MoveCount);
        Assert.AreEqual(3, engine.GetTube(0).Count);
        Assert.AreEqual(4, engine.GetTube(1).Count);
    }

    [TestMethod]
    public void HasAnyProductiveMove_CoversDeadlockMonochromeOnlyAndProductiveBranches()
    {
        // All tubes full, different top colors -> zero legal moves.
        ChromaSortGameEngine deadlocked = new(
            new LevelDefinition(
                1,
                2,
                [Tube.FromColors([0, 1, 0, 1]), Tube.FromColors([1, 0, 1, 0])]
            )
        );
        Assert.IsFalse(deadlocked.HasAnyProductiveMove());
        SolverResult hint = deadlocked.FindHint();
        Assert.AreEqual(SolverStatus.Unsolvable, hint.Status);
        Assert.IsNull(hint.FirstMove);

        // Monochrome tube + empty tube only -> pointless move is excluded.
        ChromaSortGameEngine onlyPointless = new(
            new LevelDefinition(
                1,
                2,
                [Tube.FromColors([0, 0, 0, 0]), Tube.FromColors([1, 1]), Tube.Empty]
            )
        );
        Assert.IsFalse(onlyPointless.HasAnyProductiveMove());

        // Mixed tube + empty tube -> productive.
        ChromaSortGameEngine mixedWithEmpty = new(
            new LevelDefinition(1, 2, [Tube.FromColors([0, 1]), Tube.Empty])
        );
        Assert.IsTrue(mixedWithEmpty.HasAnyProductiveMove());

        // Matching non-full tubes -> productive.
        ChromaSortGameEngine matchingTop = new(
            new LevelDefinition(1, 2, [Tube.FromColors([0, 1]), Tube.FromColors([1, 1])])
        );
        Assert.IsTrue(matchingTop.HasAnyProductiveMove());
    }

    [TestMethod]
    public void CreateSaveDtoAndTryRestore_HandlesValidNullInvalidAndCompletedSeedsJson()
    {
        ChromaSortGameEngine engine = ChromaSortGameEngine.FromSeed(12);
        SolverResult hint = engine.FindHint();
        Assert.AreEqual(SolverStatus.Solved, hint.Status);
        Assert.IsNotNull(hint.FirstMove);

        Assert.IsTrue(
            engine.TryMove(hint.FirstMove.Value.FromTube, hint.FirstMove.Value.ToTube).Succeeded
        );

        GameSaveDto dto = engine.CreateSaveDto();
        string json = JsonSerializer.Serialize(dto, ChromaSortJsonContext.Default.GameSaveDto);
        GameSaveDto? parsed = JsonSerializer.Deserialize(
            json,
            ChromaSortJsonContext.Default.GameSaveDto
        );

        ChromaSortGameEngine? restored = ChromaSortGameEngine.TryRestore(parsed);
        Assert.IsNotNull(restored);
        Assert.AreEqual(engine.Seed, restored.Seed);
        Assert.AreEqual(engine.MoveCount, restored.MoveCount);
        Assert.AreEqual(engine.HasHiddenBars, restored.HasHiddenBars);
        for (int i = 0; i < engine.TubeCount; i++)
        {
            Assert.AreEqual(engine.GetTube(i), restored.GetTube(i));
            Assert.AreEqual(engine.GetHiddenCount(i), restored.GetHiddenCount(i));
        }

        // Invalid DTOs return null or reset cleanly without throwing.
        Assert.IsNull(ChromaSortGameEngine.TryRestore(null));
        Assert.IsNull(ChromaSortGameEngine.TryRestore(new GameSaveDto(0, [])));
        Assert.IsNull(
            ChromaSortGameEngine.TryRestore(new GameSaveDto(LevelGenerator.MaxSeed + 1, []))
        );

        ChromaSortGameEngine? nullMoves = ChromaSortGameEngine.TryRestore(
            new GameSaveDto(1, null!)
        );
        Assert.IsNotNull(nullMoves);
        Assert.AreEqual(0, nullMoves.MoveCount);

        ChromaSortGameEngine? invalidMove = ChromaSortGameEngine.TryRestore(
            new GameSaveDto(1, [new MoveDto(0, 0)])
        );
        Assert.IsNotNull(invalidMove);
        Assert.AreEqual(0, invalidMove.MoveCount);

        ChromaSortGameEngine? nullMoveItem = ChromaSortGameEngine.TryRestore(
            new GameSaveDto(1, [null!])
        );
        Assert.IsNotNull(nullMoveItem);
        Assert.AreEqual(0, nullMoveItem.MoveCount);

        // CompletedSeedsDto round-trips cleanly via source-generated JSON context.
        CompletedSeedsDto completed = new(
            [1, 5, 42],
            [
                new CompletedLevelDto(1, 10),
                new CompletedLevelDto(5, 18),
                new CompletedLevelDto(42, 24),
            ]
        );
        string completedJson = JsonSerializer.Serialize(
            completed,
            ChromaSortJsonContext.Default.CompletedSeedsDto
        );
        CompletedSeedsDto? roundTripped = JsonSerializer.Deserialize(
            completedJson,
            ChromaSortJsonContext.Default.CompletedSeedsDto
        );
        Assert.IsNotNull(roundTripped);
        CollectionAssert.AreEqual(completed.Seeds, roundTripped.Seeds);
        CollectionAssert.AreEqual(completed.Levels, roundTripped.Levels);
    }

    [TestMethod]
    public void HiddenBars_MoveRevealsOnlyExposedRunAutoRevealsCompleteTubeAndRollsBackOnUndoReset()
    {
        // Tube 0: [1, 1, 0, 0] -> top two bars match (0, 0), but slot 2 is initially hidden!
        // Tube 1: [0, 0, 1, 1] -> top two bars match (1, 1), slot 2 initially hidden.
        // Tube 2: Empty
        LevelDefinition level = new(
            Seed: 4,
            ColorCount: 2,
            InitialTubes:
            [
                Tube.FromColors([1, 1, 0, 0]),
                Tube.FromColors([0, 0, 1, 1]),
                Tube.Empty,
            ],
            HasHiddenBars: true
        );
        ChromaSortGameEngine engine = new(level);

        Assert.IsTrue(engine.HasHiddenBars);
        Assert.AreEqual(3, engine.GetHiddenCount(0));
        Assert.AreEqual(3, engine.GetHiddenCount(1));
        Assert.AreEqual(0, engine.GetHiddenCount(2));
        Assert.AreEqual(1, engine.GetExposedTopRunLength(0));
        Assert.AreEqual(0, engine.GetExposedTopRunLength(2));

        // Move 1: Only the 1 exposed top bar (slot 3) moves, exposing slot 2 (color 0).
        MoveResult m1 = engine.TryMove(0, 2);
        Assert.IsTrue(m1.Succeeded);
        Assert.AreEqual(1, m1.Move.Count);
        Assert.AreEqual(2, engine.GetHiddenCount(0));
        Assert.AreEqual(2, m1.RevealedSourceSlot);
        Assert.AreEqual((byte)0, m1.RevealedSourceColor);

        // Move 2: Move newly revealed color 0 (slot 2) to Tube 2, revealing slot 1 (color 1).
        MoveResult m2 = engine.TryMove(0, 2);
        Assert.IsTrue(m2.Succeeded);
        Assert.AreEqual(1, m2.Move.Count);
        Assert.AreEqual(1, engine.GetHiddenCount(0));
        Assert.AreEqual(1, m2.RevealedSourceSlot);
        Assert.AreEqual((byte)1, m2.RevealedSourceColor);

        // Tube 0 is now [hidden 1, exposed 1]; moving to empty Tube would be productive because slot 0 is hidden!
        ChromaSortGameEngine hiddenMono = new(
            new LevelDefinition(4, 1, [Tube.FromColors([0, 0, 0]), Tube.Empty], HasHiddenBars: true)
        );
        Assert.IsTrue(hiddenMono.HasAnyProductiveMove());

        // Pouring exposed 1s from Tube 1 onto Tube 0 completes Tube 0 and auto-reveals its hidden slot 0!
        MoveResult m3 = engine.TryMove(1, 0);
        Assert.IsTrue(m3.Succeeded);
        Assert.AreEqual(1, engine.GetHiddenCount(0)); // not complete yet (3 of 4)
        Assert.AreEqual(2, engine.GetHiddenCount(1)); // exposed slot 2 (color 1)

        MoveResult m4 = engine.TryMove(1, 0);
        Assert.IsTrue(m4.Succeeded);
        Assert.IsTrue(m4.DestinationCompleted);
        Assert.AreEqual(0, engine.GetHiddenCount(0)); // auto-revealed on completion!
        Assert.AreEqual(1, engine.GetHiddenCount(1)); // exposed slot 1 (color 0)

        // Undo m4 re-hides Tube 0's slot 0 AND Tube 1's slot 1!
        Assert.IsTrue(engine.TryUndo(out _));
        Assert.AreEqual(1, engine.GetHiddenCount(0));
        Assert.AreEqual(2, engine.GetHiddenCount(1));

        // Reset restores initial hidden counts.
        engine.Reset();
        Assert.AreEqual(3, engine.GetHiddenCount(0));
        Assert.AreEqual(3, engine.GetHiddenCount(1));
        Assert.AreEqual(0, engine.GetHiddenCount(2));
    }
}
