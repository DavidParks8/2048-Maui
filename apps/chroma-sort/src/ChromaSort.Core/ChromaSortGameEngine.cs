namespace ChromaSort.Core;

/// <summary>
/// Platform-agnostic ChromaSort game engine managing tubes, contiguous top-run moves,
/// unlimited undo, reset, win detection, stuck detection, and solver-backed hints.
/// </summary>
public sealed class ChromaSortGameEngine
{
    public const int MaxPersistedMoves = 10_000;

    private readonly Tube[] _initialTubes;
    private readonly Tube[] _tubes;
    private readonly byte[] _initialHiddenCounts;
    private readonly byte[] _hiddenCounts;
    private readonly List<MoveRecord> _history = [];

    public long Seed { get; }

    public bool HasHiddenBars { get; }

    public int TubeCount => _tubes.Length;

    public int MoveCount => _history.Count;

    public bool CanUndo => _history.Count > 0;

    public ReadOnlySpan<Tube> Tubes => _tubes;

    public bool IsWon => ChromaSortSolver.IsWon(_tubes);

    public ChromaSortGameEngine(LevelDefinition level)
    {
        ArgumentNullException.ThrowIfNull(level);
        if (level.InitialTubes.IsDefaultOrEmpty)
        {
            throw new ArgumentException("Level must have at least one tube.", nameof(level));
        }

        Seed = level.Seed;
        HasHiddenBars = level.HasHiddenBars;
        _initialTubes = [.. level.InitialTubes];
        _tubes = [.. level.InitialTubes];
        _initialHiddenCounts = new byte[_tubes.Length];
        _hiddenCounts = new byte[_tubes.Length];
        LevelGenerator.FillInitialHiddenCounts(_tubes, HasHiddenBars, _initialHiddenCounts);
        Array.Copy(_initialHiddenCounts, _hiddenCounts, _hiddenCounts.Length);
    }

    public static ChromaSortGameEngine FromSeed(long seed) => new(LevelGenerator.Generate(seed));

    public Tube GetTube(int index) => _tubes[index];

    public int GetHiddenCount(int index) => _hiddenCounts[index];

    public int GetExposedTopRunLength(int index)
    {
        Tube tube = _tubes[index];
        return tube.IsEmpty ? 0 : Math.Min(tube.TopRunLength, tube.Count - _hiddenCounts[index]);
    }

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
        byte prevFromHidden = _hiddenCounts[fromTube];
        byte prevToHidden = _hiddenCounts[toTube];

        byte color = source.TopColor;
        int exposedRun = Math.Min(source.TopRunLength, source.Count - prevFromHidden);
        int moveCount = Math.Min(exposedRun, dest.FreeSlots);
        int fromStartSlot = source.Count - moveCount;
        int toStartSlot = dest.Count;

        Tube nextSource = source.Pop(moveCount);
        Tube nextDest = dest.Push(color, moveCount);

        byte nextFromHidden =
            nextSource.Count > 0 && nextSource.Count == prevFromHidden
                ? (byte)(prevFromHidden - 1)
                : prevFromHidden;
        byte nextToHidden = nextDest.IsComplete ? (byte)0 : prevToHidden;

        _tubes[fromTube] = nextSource;
        _tubes[toTube] = nextDest;
        _hiddenCounts[fromTube] = nextFromHidden;
        _hiddenCounts[toTube] = nextToHidden;

        MoveRecord record = new(
            fromTube,
            toTube,
            color,
            moveCount,
            fromStartSlot,
            toStartSlot,
            prevFromHidden,
            prevToHidden
        );
        _history.Add(record);

        bool destinationCompleted = !dest.IsComplete && nextDest.IsComplete;
        bool isLevelWon = IsWon;
        int revealedSlot = nextFromHidden < prevFromHidden ? nextSource.Count - 1 : -1;
        byte revealedColor = revealedSlot >= 0 ? nextSource.TopColor : (byte)0;

        return new MoveResult(
            true,
            record,
            MoveFailureReason.None,
            destinationCompleted,
            isLevelWon,
            revealedSlot,
            revealedColor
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
        _hiddenCounts[last.FromTube] = last.PreviousFromHiddenCount;
        _hiddenCounts[last.ToTube] = last.PreviousToHiddenCount;

        undoneMove = last;
        return true;
    }

    public void Reset()
    {
        Array.Copy(_initialTubes, _tubes, _initialTubes.Length);
        Array.Copy(_initialHiddenCounts, _hiddenCounts, _initialHiddenCounts.Length);
        _history.Clear();
    }

    /// <summary>
    /// Returns true if at least one productive legal move exists (excluding pointless swaps
    /// of a fully-revealed monochrome tube into an equal-sized empty tube or moves out of completed tubes).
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
            bool sourceMonochrome = _hiddenCounts[from] == 0 && source.IsMonochrome;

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
                    if (!sourceMonochrome || dest.Capacity != source.Capacity)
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
        ChromaSortSolver.Solve(_tubes, maxExpandedStates, _hiddenCounts);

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
        if (dto.Moves is null || dto.Moves.Length > MaxPersistedMoves)
        {
            return engine;
        }

        for (int i = 0; i < dto.Moves.Length; i++)
        {
            MoveDto? move = dto.Moves[i];
            if (move is null || !engine.TryMove(move.FromTube, move.ToTube).Succeeded)
            {
                engine.Reset();
                return engine;
            }
        }

        return engine;
    }
}
