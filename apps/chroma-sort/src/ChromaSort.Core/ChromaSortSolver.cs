using System.Runtime.CompilerServices;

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
/// Bounded heuristic solver using zero-allocation inline tube buffers and canonical
/// tube-sorted state deduplication. Powers level-generator verification, Hints, and
/// dead-end detection.
/// </summary>
public static class ChromaSortSolver
{
    public const int MaxSupportedTubes = 16;
    public const int DefaultHintBudget = 25_000;
    public const int DefaultVerifyBudget = 12_000;
    private const int MaxRetainedCapacity = 4_096;

    [ThreadStatic]
    private static HashSet<CanonicalStateKey>? t_visited;

    [ThreadStatic]
    private static PriorityQueue<SearchNode, int>? t_queue;

    public static SolverResult Solve(
        ReadOnlySpan<Tube> tubes,
        int maxExpandedStates = DefaultHintBudget,
        ReadOnlySpan<byte> hiddenCounts = default
    )
    {
        if (tubes.Length > MaxSupportedTubes)
        {
            throw new ArgumentOutOfRangeException(
                nameof(tubes),
                $"Solver supports at most {MaxSupportedTubes} tubes."
            );
        }

        if (maxExpandedStates <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxExpandedStates));
        }

        if (!hiddenCounts.IsEmpty && hiddenCounts.Length != tubes.Length)
        {
            throw new ArgumentException(
                "Hidden counts length must match tubes length.",
                nameof(hiddenCounts)
            );
        }

        if (IsWon(tubes))
        {
            return new SolverResult(SolverStatus.Solved, null, 0, 0);
        }

        int tubeCount = tubes.Length;
        TubePack16 initial = default;
        ulong initialHiddenMask = 0;
        for (int i = 0; i < tubeCount; i++)
        {
            Tube tube = tubes[i];
            initial[i] = tube.Packed;
            if (!hiddenCounts.IsEmpty && !tube.IsEmpty && !tube.IsComplete)
            {
                int clamped = Math.Clamp(hiddenCounts[i], 0, tube.Count - 1);
                initialHiddenMask |= (ulong)clamped << (i * 4);
            }
        }

        HashSet<CanonicalStateKey> visited = t_visited ??= new HashSet<CanonicalStateKey>(256);
        PriorityQueue<SearchNode, int> queue = t_queue ??= new PriorityQueue<SearchNode, int>(256);
        visited.Clear();
        queue.Clear();

        try
        {
            return SolveCore(
                in initial,
                initialHiddenMask,
                tubeCount,
                maxExpandedStates,
                visited,
                queue
            );
        }
        finally
        {
            if (visited.Count > MaxRetainedCapacity)
            {
                t_visited = null;
            }
            else
            {
                visited.Clear();
            }

            if (queue.Count > MaxRetainedCapacity)
            {
                t_queue = null;
            }
            else
            {
                queue.Clear();
            }
        }
    }

    private static SolverResult SolveCore(
        in TubePack16 initial,
        ulong initialHiddenMask,
        int tubeCount,
        int maxExpandedStates,
        HashSet<CanonicalStateKey> visited,
        PriorityQueue<SearchNode, int> queue
    )
    {
        visited.Add(CanonicalStateKey.Create(in initial, initialHiddenMask, tubeCount));
        queue.Enqueue(
            new SearchNode(initial, initialHiddenMask, FirstMove: null, Depth: 0),
            ComputeHeuristic(in initial, tubeCount) * 4
        );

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
                int sourceHidden = GetHidden(current.HiddenMask, from);
                int exposedRun = Math.Min(source.TopRunLength, source.Count - sourceHidden);
                bool sourceIsVisibleMonochrome = sourceHidden == 0 && exposedRun == source.Count;
                ulong? triedEmptyDestination = null;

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
                        // Relocating a lone color only helps when the empty tube is a different size.
                        if (
                            (sourceIsVisibleMonochrome && dest.Capacity == source.Capacity)
                            || triedEmptyDestination == dest.Packed
                        )
                        {
                            continue;
                        }

                        triedEmptyDestination = dest.Packed;
                    }
                    else if (dest.TopColor != color)
                    {
                        continue;
                    }

                    int moveCount = Math.Min(exposedRun, dest.FreeSlots);

                    // Value-type copy of packed tubes avoids per-state heap array allocations.
                    TubePack16 nextTubes = current.Tubes;
                    Tube nextSource = source.Pop(moveCount);
                    Tube nextDest = dest.Push(color, moveCount);
                    nextTubes[from] = nextSource.Packed;
                    nextTubes[to] = nextDest.Packed;

                    int destHidden = GetHidden(current.HiddenMask, to);
                    int nextSourceHidden =
                        nextSource.Count > 0 && nextSource.Count == sourceHidden
                            ? sourceHidden - 1
                            : sourceHidden;
                    int nextDestHidden = nextDest.IsComplete ? 0 : destHidden;

                    ulong nextHiddenMask = current.HiddenMask;
                    if (nextSourceHidden != sourceHidden)
                    {
                        nextHiddenMask = SetHidden(nextHiddenMask, from, nextSourceHidden);
                    }

                    if (nextDestHidden != destHidden)
                    {
                        nextHiddenMask = SetHidden(nextHiddenMask, to, nextDestHidden);
                    }

                    MoveRecord firstMove =
                        current.FirstMove
                        ?? new MoveRecord(
                            from,
                            to,
                            color,
                            moveCount,
                            source.Count - moveCount,
                            dest.Count,
                            (byte)sourceHidden,
                            (byte)destHidden
                        );

                    if (IsWon(in nextTubes, tubeCount))
                    {
                        return new SolverResult(
                            SolverStatus.Solved,
                            firstMove,
                            current.Depth + 1,
                            expanded
                        );
                    }

                    CanonicalStateKey key = CanonicalStateKey.Create(
                        in nextTubes,
                        nextHiddenMask,
                        tubeCount
                    );
                    if (!visited.Add(key))
                    {
                        continue;
                    }

                    int nextDepth = current.Depth + 1;
                    int heuristic = ComputeHeuristic(in nextTubes, tubeCount);
                    int bonus = nextDest.IsComplete
                        ? -6
                        : (!dest.IsEmpty && dest.IsMonochrome && destHidden == 0 ? -2 : 0);
                    if (nextSourceHidden < sourceHidden)
                    {
                        bonus -= 1;
                    }

                    int priority = nextDepth + (heuristic * 4) + bonus;
                    queue.Enqueue(
                        new SearchNode(nextTubes, nextHiddenMask, firstMove, nextDepth),
                        priority
                    );
                }
            }
        }

        return new SolverResult(SolverStatus.Unsolvable, null, 0, expanded);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int GetHidden(ulong hiddenMask, int index) =>
        (int)((hiddenMask >> (index * 4)) & 0xFu);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ulong SetHidden(ulong hiddenMask, int index, int value)
    {
        int shift = index * 4;
        return (hiddenMask & ~(0xFUL << shift)) | ((ulong)value << shift);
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

    private static bool IsWon(in TubePack16 packedTubes, int tubeCount)
    {
        for (int i = 0; i < tubeCount; i++)
        {
            Tube tube = new(packedTubes[i]);
            if (!tube.IsEmpty && !tube.IsComplete)
            {
                return false;
            }
        }

        return true;
    }

    private static int ComputeHeuristic(in TubePack16 packedTubes, int tubeCount)
    {
        int score = 0;
        for (int i = 0; i < tubeCount; i++)
        {
            Tube tube = new(packedTubes[i]);
            if (tube.IsEmpty || tube.IsComplete)
            {
                continue;
            }

            int count = tube.Count;
            uint bars = (uint)tube.Packed;
            uint prev = bars & 0xFu;
            int transitions = 0;
            for (int slot = 1; slot < count; slot++)
            {
                uint cur = (bars >> (slot * 4)) & 0xFu;
                if (cur != prev)
                {
                    transitions++;
                    prev = cur;
                }
            }

            score += (transitions * 2) + 1;
        }

        return score;
    }

    [InlineArray(MaxSupportedTubes)]
    private struct TubePack16
    {
        private ulong _element0;
    }

    private readonly record struct SearchNode(
        TubePack16 Tubes,
        ulong HiddenMask,
        MoveRecord? FirstMove,
        int Depth
    );

    private readonly struct CanonicalStateKey : IEquatable<CanonicalStateKey>
    {
        private readonly TubePack16 _sortedTubes;
        private readonly int _count;
        private readonly int _hash;

        private CanonicalStateKey(in TubePack16 sortedTubes, int count, int hash)
        {
            _sortedTubes = sortedTubes;
            _count = count;
            _hash = hash;
        }

        public static CanonicalStateKey Create(in TubePack16 tubes, ulong hiddenMask, int count)
        {
            TubePack16 sorted = tubes;
            if (hiddenMask != 0)
            {
                // Tube.Packed never uses its top 4 bits, so coupling each tube's hidden count
                // there stays allocation-free across sorting.
                for (int i = 0; i < count; i++)
                {
                    sorted[i] |= ((hiddenMask >> (i * 4)) & 0xFUL) << 60;
                }
            }

            // Insertion sort over <= 16 inline ulongs with zero heap allocation.
            for (int i = 1; i < count; i++)
            {
                ulong key = sorted[i];
                int j = i - 1;
                while (j >= 0 && sorted[j] > key)
                {
                    sorted[j + 1] = sorted[j];
                    j--;
                }

                sorted[j + 1] = key;
            }

            HashCode hash = new();
            for (int i = 0; i < count; i++)
            {
                hash.Add(sorted[i]);
            }

            return new CanonicalStateKey(in sorted, count, hash.ToHashCode());
        }

        public bool Equals(CanonicalStateKey other)
        {
            if (_hash != other._hash || _count != other._count)
            {
                return false;
            }

            for (int i = 0; i < _count; i++)
            {
                if (_sortedTubes[i] != other._sortedTubes[i])
                {
                    return false;
                }
            }

            return true;
        }

        public override bool Equals(object? obj) => obj is CanonicalStateKey other && Equals(other);

        public override int GetHashCode() => _hash;
    }
}
