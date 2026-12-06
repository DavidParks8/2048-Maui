using System.Text.Json;
using ChromaSort.Core;

namespace ChromaSort.Core.Tests;

[TestClass]
public sealed class TubeAndEngineTests
{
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
    public void HasAnyProductiveMove_DeadlockedBoard_ReturnsFalseAndSolverProvesUnsolvable()
    {
        // All tubes full, different top colors — zero legal moves.
        LevelDefinition level = new(
            Seed: 1,
            ColorCount: 2,
            InitialTubes: [Tube.FromColors([0, 1, 0, 1]), Tube.FromColors([1, 0, 1, 0])]
        );
        ChromaSortGameEngine engine = new(level);

        Assert.IsFalse(engine.HasAnyProductiveMove());
        SolverResult hint = engine.FindHint();
        Assert.AreEqual(SolverStatus.Unsolvable, hint.Status);
        Assert.IsNull(hint.FirstMove);
    }

    [TestMethod]
    public void CreateSaveDtoAndTryRestore_RoundTripsBoardAndUndoHistoryViaSourceGenJson()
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
    }
}
