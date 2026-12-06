using System.Numerics;

namespace ChromaSort.Core;

/// <summary>
/// Compact, immutable 4-slot tube packed into a single 32-bit unsigned integer.
/// Slot 0 is the bottom of the tube; slot <see cref="Count"/> - 1 is the movable top.
/// Each byte stores (colorId + 1), with 0 representing an empty slot.
/// </summary>
public readonly record struct Tube
{
    public const int Capacity = 4;
    public const int MaxColorCount = 12;

    public uint Packed { get; }

    internal Tube(uint packed)
    {
        Packed = packed;
    }

    public static Tube Empty => default;

    public static Tube FromColors(ReadOnlySpan<byte> bottomToTopColors)
    {
        if (bottomToTopColors.Length > Capacity)
        {
            throw new ArgumentOutOfRangeException(
                nameof(bottomToTopColors),
                $"A tube holds at most {Capacity} bars."
            );
        }

        uint packed = 0;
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

            packed |= (uint)(color + 1) << (i * 8);
        }

        return new Tube(packed);
    }

    public int Count => Packed == 0 ? 0 : (32 - BitOperations.LeadingZeroCount(Packed) + 7) >> 3;

    public bool IsEmpty => Packed == 0;

    public bool IsFull => (Packed & 0xFF00_0000u) != 0;

    public int FreeSlots => Capacity - Count;

    public byte this[int index]
    {
        get
        {
            int count = Count;
            if ((uint)index >= (uint)count)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            return (byte)(((Packed >> (index * 8)) & 0xFFu) - 1u);
        }
    }

    public byte TopColor
    {
        get
        {
            int count = Count;
            if (count == 0)
            {
                throw new InvalidOperationException("Tube is empty.");
            }

            return (byte)(((Packed >> ((count - 1) * 8)) & 0xFFu) - 1u);
        }
    }

    public int TopRunLength
    {
        get
        {
            int count = Count;
            if (count == 0)
            {
                return 0;
            }

            uint topEncoded = (Packed >> ((count - 1) * 8)) & 0xFFu;
            int run = 1;
            for (int i = count - 2; i >= 0; i--)
            {
                if (((Packed >> (i * 8)) & 0xFFu) == topEncoded)
                {
                    run++;
                }
                else
                {
                    break;
                }
            }

            return run;
        }
    }

    public bool IsMonochrome
    {
        get
        {
            int count = Count;
            return count > 0 && TopRunLength == count;
        }
    }

    public bool IsComplete => Count == Capacity && TopRunLength == Capacity;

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

        uint packed = Packed;
        uint encoded = (uint)(color + 1);
        for (int i = 0; i < count; i++)
        {
            packed |= encoded << ((currentCount + i) * 8);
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

        int remaining = currentCount - count;
        uint mask = remaining switch
        {
            0 => 0x0000_0000u,
            1 => 0x0000_00FFu,
            2 => 0x0000_FFFFu,
            _ => 0x00FF_FFFFu,
        };

        return new Tube(Packed & mask);
    }
}
