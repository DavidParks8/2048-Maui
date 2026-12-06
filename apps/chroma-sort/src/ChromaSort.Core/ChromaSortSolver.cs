namespace ChromaSort.Core;

public enum SolverStatus
{
    Solved = 0,
    Unsolvable = 1,
    BudgetExceeded = 2,
}

public readonly record struct SolverResult(
    SolverStatus Status,
    MoveRecord? FirstMove,
    int SolutionDepth,
    int ExpandedStates
);

/// <summary>
/// Bounded heuristic solver using canonical tube-sorted state deduplication.
/// Powers both level-generator solvability verification and gameplay Hint / dead-end detection.
/// </summary>
public static class ChromaSortSolver
{
    public const int DefaultHintBudget = 25_000;
    public const int DefaultVerifyBudget = 12_000;

    public static SolverResult Solve(
        ReadOnlySpan<Tube> tubes,
        int maxExpandedStates = DefaultHintBudget
    )
    {
        if (IsWon(tubes))
        {
            return new SolverResult(SolverStatus.Solved, null, 0, 0);
        }

        int tubeCount = tubes.Length;
        var initialPacked = new uint[tubeCount];
        for (int i = 0; i < tubeCount; i++)
        {
            initialPacked[i] = tubes[i].Packed;
        }

        var visited = new HashSet<CanonicalStateKey>();
        var queue = new PriorityQueue<SearchNode, int>();

        var rootKey = CanonicalStateKey.Create(initialPacked);
        visited.Add(rootKey);

        int rootH = ComputeHeuristic(initialPacked);
        queue.Enqueue(new SearchNode(initialPacked, FirstMove: null, Depth: 0), rootH * 4);

        int expanded = 0;

        while (queue.Count > 0)
        {
            if (expanded >= maxExpandedStates)
            {
                return new SolverResult(SolverStatus.BudgetExceeded, null, 0, expanded);
            }

            SearchNode current = queue.Dequeue();
            expanded++;

            for (int from = 0; from < tubeCount; from++)
            {
                Tube source = new(current.Tubes[from]);
                if (source.IsEmpty || source.IsComplete)
                {
                    continue;
                }

                byte color = source.TopColor;
                int run = source.TopRunLength;
                bool sourceIsMonochrome = run == source.Count;
                bool triedEmptyDestination = false;

                for (int to = 0; to < tubeCount; to++)
                {
                    if (to == from)
                    {
                        continue;
                    }

                    Tube dest = new(current.Tubes[to]);
                    if (dest.IsFull)
                    {
                        continue;
                    }

                    if (dest.IsEmpty)
                    {
                        if (sourceIsMonochrome || triedEmptyDestination)
                        {
                            continue;
                        }

                        triedEmptyDestination = true;
                    }
                    else if (dest.TopColor != color)
                    {
                        continue;
                    }

                    int moveCount = Math.Min(run, dest.FreeSlots);

                    // Avoid useless partial transfer into a non-empty tube when the full run doesn't fit
                    // and doesn't complete the destination tube, only if we have better options — wait:
                    // partial transfer that completes dest is always great; keep all legal non-redundant moves
                    // so we never falsely report Unsolvable!
                    var nextTubes = new uint[tubeCount];
                    Array.Copy(current.Tubes, nextTubes, tubeCount);

                    Tube nextSource = source.Pop(moveCount);
                    Tube nextDest = dest.Push(color, moveCount);
                    nextTubes[from] = nextSource.Packed;
                    nextTubes[to] = nextDest.Packed;

                    MoveRecord firstMove =
                        current.FirstMove
                        ?? new MoveRecord(
                            from,
                            to,
                            color,
                            moveCount,
                            source.Count - moveCount,
                            dest.Count
                        );

                    if (IsWon(nextTubes))
                    {
                        return new SolverResult(
                            SolverStatus.Solved,
                            firstMove,
                            current.Depth + 1,
                            expanded
                        );
                    }

                    var key = CanonicalStateKey.Create(nextTubes);
                    if (!visited.Add(key))
                    {
                        continue;
                    }

                    int nextDepth = current.Depth + 1;
                    int heuristic = ComputeHeuristic(nextTubes);
                    int bonus = 0;
                    if (nextDest.IsComplete)
                    {
                        bonus -= 6;
                    }
                    else if (!dest.IsEmpty && dest.IsMonochrome)
                    {
                        bonus -= 2;
                    }

                    int priority = nextDepth + (heuristic * 4) + bonus;
                    queue.Enqueue(new SearchNode(nextTubes, firstMove, nextDepth), priority);
                }
            }
        }

        return new SolverResult(SolverStatus.Unsolvable, null, 0, expanded);
    }

    public static bool IsWon(ReadOnlySpan<Tube> tubes)
    {
        for (int i = 0; i < tubes.Length; i++)
        {
            if (!tubes[i].IsEmpty && !tubes[i].IsComplete)
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsWon(uint[] packedTubes)
    {
        for (int i = 0; i < packedTubes.Length; i++)
        {
            Tube tube = new(packedTubes[i]);
            if (!tube.IsEmpty && !tube.IsComplete)
            {
                return false;
            }
        }

        return true;
    }

    private static int ComputeHeuristic(uint[] packedTubes)
    {
        int score = 0;
        for (int i = 0; i < packedTubes.Length; i++)
        {
            uint packed = packedTubes[i];
            if (packed == 0)
            {
                continue;
            }

            Tube tube = new(packed);
            if (tube.IsComplete)
            {
                continue;
            }

            // Count color transitions inside the tube + reward bottom monochrome anchor.
            int count = tube.Count;
            uint prev = packed & 0xFFu;
            int transitions = 0;
            for (int slot = 1; slot < count; slot++)
            {
                uint cur = (packed >> (slot * 8)) & 0xFFu;
                if (cur != prev)
                {
                    transitions++;
                    prev = cur;
                }
            }

            // Each transition requires at least one move to uncover; incomplete monochrome stacks need >= 1 merge.
            score += (transitions * 2) + 1;
        }

        return score;
    }

    private readonly record struct SearchNode(uint[] Tubes, MoveRecord? FirstMove, int Depth);

    private readonly struct CanonicalStateKey : IEquatable<CanonicalStateKey>
    {
        private readonly uint[] _sortedTubes;
        private readonly int _hash;

        private CanonicalStateKey(uint[] sortedTubes, int hash)
        {
            _sortedTubes = sortedTubes;
            _hash = hash;
        }

        public static CanonicalStateKey Create(uint[] tubes)
        {
            var sorted = new uint[tubes.Length];
            Array.Copy(tubes, sorted, tubes.Length);

            // Insertion sort is faster than Array.Sort for <= 14 tubes.
            for (int i = 1; i < sorted.Length; i++)
            {
                uint key = sorted[i];
                int j = i - 1;
                while (j >= 0 && sorted[j] > key)
                {
                    sorted[j + 1] = sorted[j];
                    j--;
                }

                sorted[j + 1] = key;
            }

            HashCode hash = new();
            for (int i = 0; i < sorted.Length; i++)
            {
                hash.Add(sorted[i]);
            }

            return new CanonicalStateKey(sorted, hash.ToHashCode());
        }

        public bool Equals(CanonicalStateKey other)
        {
            if (_hash != other._hash || _sortedTubes.Length != other._sortedTubes.Length)
            {
                return false;
            }

            return _sortedTubes.AsSpan().SequenceEqual(other._sortedTubes);
        }

        public override bool Equals(object? obj) => obj is CanonicalStateKey other && Equals(other);

        public override int GetHashCode() => _hash;
    }
}
