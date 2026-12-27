using System.Numerics;

namespace ChromaSort.Core;

/// <summary>
/// Compact, immutable tube packed into a single 64-bit unsigned integer.
/// Slot 0 is the bottom of the tube; slot <see cref="Count"/> - 1 is the movable top.
/// Bits 0..31 hold eight 4-bit slots storing (colorId + 1), with 0 representing an empty slot.
/// Bits 32..35 and 36..39 hold <see cref="Capacity"/> and <see cref="BarsPerColor"/>, each XORed
/// with <see cref="StandardCapacity"/> so the default value is an empty standard tube.
/// </summary>
public readonly record struct Tube
{
    public const int StandardCapacity = 4;
    public const int MaxCapacity = 8;
    public const int MaxColorCount = 12;

    private const int CapacityShift = 32;
    private const int BarsPerColorShift = 36;

    public ulong Packed { get; }

    internal Tube(ulong packed)
    {
        Packed = packed;
    }

    public static Tube Empty => default;

    public static Tube CreateEmpty(int capacity, int barsPerColor)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(capacity, MaxCapacity);
        ArgumentOutOfRangeException.ThrowIfLessThan(barsPerColor, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(barsPerColor, MaxCapacity);
        return new Tube(
            ((ulong)(capacity ^ StandardCapacity) << CapacityShift)
                | ((ulong)(barsPerColor ^ StandardCapacity) << BarsPerColorShift)
        );
    }

    public static Tube FromColors(ReadOnlySpan<byte> bottomToTopColors) =>
        Empty.Fill(bottomToTopColors);

    /// <summary>Returns a tube of the same size holding exactly the given bars.</summary>
    public Tube Fill(ReadOnlySpan<byte> bottomToTopColors)
    {
        if (bottomToTopColors.Length > Capacity)
        {
            throw new ArgumentOutOfRangeException(
                nameof(bottomToTopColors),
                $"This tube holds at most {Capacity} bars."
            );
        }

        ulong packed = Packed & ~(ulong)uint.MaxValue;
        for (int i = 0; i < bottomToTopColors.Length; i++)
        {
            byte color = bottomToTopColors[i];
            if (color >= MaxColorCount)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(bottomToTopColors),
                    $"Color ID {color} must be between 0 and {MaxColorCount - 1}."
                );
            }

            packed |= (ulong)(color + 1) << (i * 4);
        }

        return new Tube(packed);
    }

    private uint Bars => (uint)Packed;

    public int Capacity => (int)((Packed >> CapacityShift) & 0xF) ^ StandardCapacity;

    /// <summary>How many bars of each color the level contains.</summary>
    public int BarsPerColor => (int)((Packed >> BarsPerColorShift) & 0xF) ^ StandardCapacity;

    public int Count => (32 - BitOperations.LeadingZeroCount(Bars) + 3) >> 2;

    public bool IsEmpty => Bars == 0;

    public bool IsFull => Count == Capacity;

    public int FreeSlots => Capacity - Count;

    public byte this[int index]
    {
        get
        {
            if ((uint)index >= (uint)Count)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            return (byte)(((Bars >> (index * 4)) & 0xFu) - 1u);
        }
    }

    public byte TopColor =>
        IsEmpty ? throw new InvalidOperationException("Tube is empty.") : this[Count - 1];

    public int TopRunLength
    {
        get
        {
            int count = Count;
            if (count == 0)
            {
                return 0;
            }

            uint topEncoded = (Bars >> ((count - 1) * 4)) & 0xFu;
            int run = 1;
            while (run < count && ((Bars >> ((count - 1 - run) * 4)) & 0xFu) == topEncoded)
            {
                run++;
            }

            return run;
        }
    }

    public bool IsMonochrome => !IsEmpty && TopRunLength == Count;

    /// <summary>
    /// True once every bar of one color is gathered here. A tube smaller than
    /// <see cref="BarsPerColor"/> can never complete; a larger one completes with room to spare.
    /// </summary>
    public bool IsComplete => Count == BarsPerColor && TopRunLength == BarsPerColor;

    public Tube Push(byte color, int count)
    {
        if (color >= MaxColorCount)
        {
            throw new ArgumentOutOfRangeException(nameof(color));
        }

        int currentCount = Count;
        if (count <= 0 || currentCount + count > Capacity)
        {
            throw new ArgumentOutOfRangeException(nameof(count));
        }

        ulong packed = Packed;
        ulong encoded = (ulong)(color + 1);
        for (int i = 0; i < count; i++)
        {
            packed |= encoded << ((currentCount + i) * 4);
        }

        return new Tube(packed);
    }

    public Tube Pop(int count)
    {
        int currentCount = Count;
        if (count <= 0 || count > currentCount)
        {
            throw new ArgumentOutOfRangeException(nameof(count));
        }

        ulong keep = (1UL << ((currentCount - count) * 4)) - 1;
        return new Tube(Packed & (~(ulong)uint.MaxValue | keep));
    }
}
