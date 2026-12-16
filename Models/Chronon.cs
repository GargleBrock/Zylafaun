using System;
using System.Globalization;

namespace Zylafaun.Models
{
 /// <summary>
 /// Fixed-precision unsigned time unit type that wraps a <see cref="ulong"/>.
 /// Designed to represent Chronon values with the same semantics as <see cref="ulong"/>.
 ///
 /// Notes on performance and batching:
 /// - Chronons-per-whole-note is fixed at the document/policy level. All arithmetic should use this integer grid.
 /// - Proposal to add an additional "lightweight value form for batching" is deferred. This type already is a
 /// small readonly value type and should be sufficient. Revisit only if profiling shows GC pressure from
 /// allocating higher-level domain objects (e.g., Duration classes) on hot paths.
 /// - If introduced later, keep it allocation-free and map to/from domain objects only at the boundaries.
 /// </summary>
 public readonly record struct Chronon(ulong Value) : IComparable<Chronon>, IEquatable<Chronon>, IFormattable
 {
 public static readonly Chronon Zero = new(0UL);
 public static readonly Chronon One = new(1UL);
 public static readonly Chronon MaxValue = new(ulong.MaxValue);
 public static readonly Chronon MinValue = new(ulong.MinValue);

 // Formatting
 public override string ToString() => Value.ToString(CultureInfo.CurrentCulture);
 public string ToString(string? format, IFormatProvider? formatProvider) => Value.ToString(format, formatProvider);

 // Parsing helpers
 public static Chronon Parse(string s, IFormatProvider? provider = null)
 => new(ulong.Parse(s, NumberStyles.Integer, provider ?? CultureInfo.CurrentCulture));
 public static bool TryParse(string? s, out Chronon result)
 {
 if (ulong.TryParse(s, NumberStyles.Integer, CultureInfo.CurrentCulture, out var v))
 { result = new Chronon(v); return true; }
 result = default; return false;
 }

 // Comparisons
 public int CompareTo(Chronon other) => Value.CompareTo(other.Value);
 public bool Equals(Chronon other) => Value == other.Value;
 public override int GetHashCode() => Value.GetHashCode();

 // Ordering operators
 public static bool operator < (Chronon a, Chronon b) => a.Value < b.Value;
 public static bool operator > (Chronon a, Chronon b) => a.Value > b.Value;
 public static bool operator <=(Chronon a, Chronon b) => a.Value <= b.Value;
 public static bool operator >=(Chronon a, Chronon b) => a.Value >= b.Value;

 // Arithmetic
 public static Chronon operator +(Chronon a, Chronon b) => new(unchecked(a.Value + b.Value));
 public static Chronon operator -(Chronon a, Chronon b) => new(unchecked(a.Value - b.Value));
 public static Chronon operator *(Chronon a, Chronon b) => new(unchecked(a.Value * b.Value));
 public static Chronon operator /(Chronon a, Chronon b) => new(a.Value / b.Value);
 public static Chronon operator %(Chronon a, Chronon b) => new(a.Value % b.Value);
 public static Chronon operator ++(Chronon a) => new(unchecked(a.Value +1));
 public static Chronon operator --(Chronon a) => new(unchecked(a.Value -1));
 public static Chronon operator +(Chronon a) => a; // unary plus
 // No unary minus for unsigned semantics

 // Bitwise
 public static Chronon operator &(Chronon a, Chronon b) => new(a.Value & b.Value);
 public static Chronon operator |(Chronon a, Chronon b) => new(a.Value | b.Value);
 public static Chronon operator ^(Chronon a, Chronon b) => new(a.Value ^ b.Value);
 public static Chronon operator ~(Chronon a) => new(~a.Value);
 public static Chronon operator <<(Chronon a, int shift) => new(a.Value << shift);
 public static Chronon operator >>(Chronon a, int shift) => new(a.Value >> shift);

 // Numeric conversions
 public static implicit operator Chronon(ulong value) => new(value);
 public static implicit operator ulong(Chronon value) => value.Value;

 public static explicit operator Chronon(long value) => new(unchecked((ulong)value));
 public static explicit operator long(Chronon value) => unchecked((long)value.Value);

 public static implicit operator Chronon(uint value) => new(value);
 public static explicit operator uint(Chronon value) => unchecked((uint)value.Value);

 public static explicit operator Chronon(int value) => new(unchecked((ulong)value));
 public static explicit operator int(Chronon value) => unchecked((int)value.Value);

 public static explicit operator Chronon(ushort value) => new(value);
 public static explicit operator ushort(Chronon value) => unchecked((ushort)value.Value);

 public static explicit operator Chronon(byte value) => new(value);
 public static explicit operator byte(Chronon value) => unchecked((byte)value.Value);
 }
}
