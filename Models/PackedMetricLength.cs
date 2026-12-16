using System;
using System.Runtime.InteropServices;
using System.Numerics;

namespace Zylafaun.Models
{
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public readonly struct PackedMetricLength : IEquatable<PackedMetricLength>
    {
        private readonly uint _data;

        // Layout (little-endian independent; bitfield):
        //  0..3   BasePow2 (denominator = 1 << BasePow2)
        //  4..7   Dots (0..15)
        //  8..15  TupletP (1..255)
        // 16..23  TupletQ (1..255)
        // 24..31  Flags/Reserved

        public PackedMetricLength(int basePow2, int dots, int tupletP, int tupletQ, byte flags = 0)
        {
            if ((uint)basePow2 > 15) throw new ArgumentOutOfRangeException(nameof(basePow2));
            if ((uint)dots > 15) throw new ArgumentOutOfRangeException(nameof(dots));
            if ((uint)tupletP is 0 or > 255) throw new ArgumentOutOfRangeException(nameof(tupletP));
            if ((uint)tupletQ is 0 or > 255) throw new ArgumentOutOfRangeException(nameof(tupletQ));

            _data = ((uint)basePow2 & 0xFu)
                | (((uint)dots & 0xFu) << 4)
                | (((uint)tupletP & 0xFFu) << 8)
                | (((uint)tupletQ & 0xFFu) << 16)
                | ((uint)flags << 24);
        }

        private PackedMetricLength(uint raw) => _data = raw;

        public uint Raw => _data;

        public int BasePow2 => (int)(_data & 0xFu);
        public int BaseNote => 1 << BasePow2;
        public int Dots => (int)((_data >> 4) & 0xFu);
        public int TupletP => (int)((_data >> 8) & 0xFFu);
        public int TupletQ => (int)((_data >> 16) & 0xFFu);
        public byte Flags => (byte)((_data >> 24) & 0xFFu);

        public static PackedMetricLength FromRaw(uint raw) => new(raw);

        public static PackedMetricLength FromComponents(int baseNote, int dots, int tupletDivisor, int tupletNotes, byte flags = 0)
        {
            if (baseNote <= 0 || (baseNote & (baseNote - 1)) != 0) throw new ArgumentOutOfRangeException(nameof(baseNote));
            int pow2 = BitOperations.Log2((uint)baseNote);
            return new PackedMetricLength(pow2, dots, tupletDivisor, tupletNotes, flags);
        }

        public bool Equals(PackedMetricLength other) => _data == other._data;
        public override bool Equals(object? obj) => obj is PackedMetricLength other && Equals(other);
        public override int GetHashCode() => _data.GetHashCode();
        public static bool operator ==(PackedMetricLength left, PackedMetricLength right) => left.Equals(right);
        public static bool operator !=(PackedMetricLength left, PackedMetricLength right) => !(left == right);

        public override string ToString()
            => $"1/{BaseNote} dots={Dots} tuplet={TupletP}:{TupletQ} flags=0x{Flags:X2}";
    }
}
