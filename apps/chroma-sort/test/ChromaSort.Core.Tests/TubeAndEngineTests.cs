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
        Assert.IsTrue(empty.CanAccept(0));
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
        Assert.IsTrue(one.CanAccept(2));
        Assert.IsFalse(one.CanAccept(3));

        Tube two = one.Push(2, 1);
        Assert.AreEqual(2, two.Count);
        Tube three = two.Push(4, 1);
        Assert.AreEqual(3, three.Count);
        Assert.IsFalse(three.IsMonochrome);
        Tube four = three.Push(4, 1);
        Assert.AreEqual(4, four.Count);
        Assert.IsTrue(four.IsFull);
        Assert.IsFalse(four.CanAccept(4));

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
        Assert.AreEqual(0, four.CompareTo(duplicate));
        Assert.IsGreaterThan(0, four.CompareTo(empty));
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
        Assert.HasCount(1, engine.MoveHistory);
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
        for (int i = 0; i < engine.TubeCount; i++)
        {
            Assert.AreEqual(engine.GetTube(i), restored.GetTube(i));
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
}
