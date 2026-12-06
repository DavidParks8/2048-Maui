namespace ChromaSort.Core;

/// <summary>
/// Platform-agnostic ChromaSort game engine managing tubes, contiguous top-run moves,
/// unlimited undo, reset, win detection, stuck detection, and solver-backed hints.
/// </summary>
public sealed class ChromaSortGameEngine
{
    private readonly Tube[] _initialTubes;
    private readonly Tube[] _tubes;
    private readonly List<MoveRecord> _history = [];

    public long Seed { get; }

    public int ColorCount { get; }

    public int TubeCount => _tubes.Length;

    public int MoveCount => _history.Count;

    public bool CanUndo => _history.Count > 0;

    public ReadOnlySpan<Tube> Tubes => _tubes;

    public IReadOnlyList<MoveRecord> MoveHistory => _history;

    public bool IsWon => ChromaSortSolver.IsWon(_tubes);

    public ChromaSortGameEngine(LevelDefinition level)
    {
        ArgumentNullException.ThrowIfNull(level);
        if (level.InitialTubes.Length == 0)
        {
            throw new ArgumentException("Level must have at least one tube.", nameof(level));
        }

        Seed = level.Seed;
        ColorCount = level.ColorCount;
        _initialTubes = (Tube[])level.InitialTubes.Clone();
        _tubes = (Tube[])level.InitialTubes.Clone();
    }

    public static ChromaSortGameEngine FromSeed(long seed) => new(LevelGenerator.Generate(seed));

    public Tube GetTube(int index) => _tubes[index];

    public bool CanMove(int fromTube, int toTube, out MoveFailureReason reason)
    {
        if ((uint)fromTube >= (uint)_tubes.Length || (uint)toTube >= (uint)_tubes.Length)
        {
            reason = MoveFailureReason.InvalidIndex;
            return false;
        }

        if (fromTube == toTube)
        {
            reason = MoveFailureReason.SameTube;
            return false;
        }

        Tube source = _tubes[fromTube];
        if (source.IsEmpty)
        {
            reason = MoveFailureReason.SourceEmpty;
            return false;
        }

        Tube dest = _tubes[toTube];
        if (dest.IsFull)
        {
            reason = MoveFailureReason.DestinationFull;
            return false;
        }

        if (!dest.IsEmpty && dest.TopColor != source.TopColor)
        {
            reason = MoveFailureReason.ColorMismatch;
            return false;
        }

        reason = MoveFailureReason.None;
        return true;
    }

    public MoveResult TryMove(int fromTube, int toTube)
    {
        if (!CanMove(fromTube, toTube, out MoveFailureReason reason))
        {
            return new MoveResult(false, default, reason, false, IsWon);
        }

        Tube source = _tubes[fromTube];
        Tube dest = _tubes[toTube];

        byte color = source.TopColor;
        int moveCount = Math.Min(source.TopRunLength, dest.FreeSlots);
        int fromStartSlot = source.Count - moveCount;
        int toStartSlot = dest.Count;

        Tube nextSource = source.Pop(moveCount);
        Tube nextDest = dest.Push(color, moveCount);

        _tubes[fromTube] = nextSource;
        _tubes[toTube] = nextDest;

        MoveRecord record = new(fromTube, toTube, color, moveCount, fromStartSlot, toStartSlot);
        _history.Add(record);

        bool destinationCompleted = !dest.IsComplete && nextDest.IsComplete;
        bool isLevelWon = IsWon;

        return new MoveResult(
            true,
            record,
            MoveFailureReason.None,
            destinationCompleted,
            isLevelWon
        );
    }

    public bool TryUndo(out MoveRecord undoneMove)
    {
        if (_history.Count == 0)
        {
            undoneMove = default;
            return false;
        }

        int lastIndex = _history.Count - 1;
        MoveRecord last = _history[lastIndex];
        _history.RemoveAt(lastIndex);

        _tubes[last.ToTube] = _tubes[last.ToTube].Pop(last.Count);
        _tubes[last.FromTube] = _tubes[last.FromTube].Push(last.Color, last.Count);

        undoneMove = last;
        return true;
    }

    public void Reset()
    {
        Array.Copy(_initialTubes, _tubes, _initialTubes.Length);
        _history.Clear();
    }

    /// <summary>
    /// Returns true if at least one productive legal move exists (excluding pointless swaps
    /// of a monochrome tube into an empty tube or moves out of completed tubes).
    /// </summary>
    public bool HasAnyProductiveMove()
    {
        for (int from = 0; from < _tubes.Length; from++)
        {
            Tube source = _tubes[from];
            if (source.IsEmpty || source.IsComplete)
            {
                continue;
            }

            byte color = source.TopColor;
            bool sourceMonochrome = source.IsMonochrome;

            for (int to = 0; to < _tubes.Length; to++)
            {
                if (to == from)
                {
                    continue;
                }

                Tube dest = _tubes[to];
                if (dest.IsFull)
                {
                    continue;
                }

                if (dest.IsEmpty)
                {
                    if (!sourceMonochrome)
                    {
                        return true;
                    }
                }
                else if (dest.TopColor == color)
                {
                    return true;
                }
            }
        }

        return false;
    }

    public SolverResult FindHint(int maxExpandedStates = ChromaSortSolver.DefaultHintBudget) =>
        ChromaSortSolver.Solve(_tubes, maxExpandedStates);

    public GameSaveDto CreateSaveDto()
    {
        var moves = new MoveDto[_history.Count];
        for (int i = 0; i < _history.Count; i++)
        {
            MoveRecord m = _history[i];
            moves[i] = new MoveDto(m.FromTube, m.ToTube);
        }

        return new GameSaveDto(Seed, moves);
    }

    /// <summary>
    /// Restores a saved game by regenerating the deterministic level for <paramref name="dto"/>.Seed
    /// and replaying validated moves so corrupted saves can never create impossible states.
    /// </summary>
    public static ChromaSortGameEngine? TryRestore(GameSaveDto? dto)
    {
        if (dto is null || dto.Seed < LevelGenerator.MinSeed || dto.Seed > LevelGenerator.MaxSeed)
        {
            return null;
        }

        ChromaSortGameEngine engine = FromSeed(dto.Seed);
        if (dto.Moves is null)
        {
            return engine;
        }

        for (int i = 0; i < dto.Moves.Length; i++)
        {
            MoveDto move = dto.Moves[i];
            MoveResult result = engine.TryMove(move.FromTube, move.ToTube);
            if (!result.Succeeded)
            {
                // Truncate invalid/stale history cleanly and keep the valid prefix or reset.
                engine.Reset();
                return engine;
            }
        }

        return engine;
    }
}
