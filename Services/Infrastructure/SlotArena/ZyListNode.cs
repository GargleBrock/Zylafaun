using System;
using System.Runtime.InteropServices;

namespace Zylafaun.Services.Infrastructure.SlotArena
{
 /// <summary>
 ///64-byte POD node for pooled, index-addressed records.
 /// Header (first32 bytes) holds traversal and scheduling data.
 /// Union region (last32 bytes) overlays type-specific hot payloads.
 /// No managed references; handles are compact32-bit packed (slot+generation).
 ///
 /// NOT WIRED TO ANYTHING. This file, <see cref="NodeFactory"/> and
 /// <see cref="SemanticsStore"/> are the retained seed of a slot arena for
 /// SEARCH-STATE records (candidates, obligations, rule evaluations) — see
 /// ISSUES.md ISS-149 and "Design, etc/EVENT_STORAGE_STRUCTURE_REVIEW.md".
 /// They were removed from the score model in Tier 1 (7b27bbe) and Tier 2:
 /// the ordered doubly-linked list through <see cref="Prev"/>/<see cref="Next"/>
 /// cost an O(n) splice walk per insert and had no reader. Those two fields
 /// are kept only as history; the arena, when built, does not use them.
 /// Do NOT reintroduce this as storage for ChannelEvents.
 /// </summary>
 [StructLayout(LayoutKind.Explicit, Size =64, Pack =1)]
 public struct ZyListNode
 {
 // ---- Header (32 bytes) ----
 [FieldOffset(0)] public long ChrononStart; // absolute start in Chronons
 [FieldOffset(8)] public long ChrononLength; // duration in Chronons (>0)

 // Packed handles:20-bit slot,12-bit generation
 [FieldOffset(16)] public PackedHandle DataHandle; // payload data handle
 [FieldOffset(20)] public PackedHandle MeasureHandle; // owning/anchor measure

 // Doubly-linked list indices (ushort;0xFFFF => none)
 [FieldOffset(24)] public ushort Prev;
 [FieldOffset(26)] public ushort Next;

 // Type and flags
 [FieldOffset(28)] public ZyNodeType Type; // event kind (byte)
 [FieldOffset(29)] public byte Flags; // bitfield (Active/Dirty/Selected/etc.)

 // Node generation for ABA protection when recycling slots
 [FieldOffset(30)] public ushort NodeGeneration;

 // ---- Union region (32 bytes @ offset32) ----
 [FieldOffset(32)] public NotePayload Note; // valid when Type == Note
 [FieldOffset(32)] public RestPayload Rest; // valid when Type == Rest
 [FieldOffset(32)] public IntervalPayload Interval;// valid when Type == Interval
 [FieldOffset(32)] public ChordPayload Chord; // valid when Type == Chord
 }

 public enum ZyNodeType : byte
 {
 Note =0,
 Interval =1,
 Chord =2,
 Rest =3,
 Sheaf =4,
 }

 /// <summary>
 /// Compact32-bit handle: lower20 bits = slot, upper12 bits = generation.
 ///0 means invalid.
 /// </summary>
 [StructLayout(LayoutKind.Sequential, Pack =1)]
 public readonly struct PackedHandle
 {
 public readonly uint Value;
 public PackedHandle(uint value) => Value = value;

 public static PackedHandle From(int slot, int generation)
 {
 uint v = (uint)((slot &0xFFFFF) | ((generation &0xFFF) <<20));
 return new PackedHandle(v);
 }

 public int Slot => (int)(Value &0xFFFFF);
 public int Generation => (int)((Value >>20) &0xFFF);
 public bool IsInvalid => Value ==0u;

 public override string ToString() => $"{Slot}:{Generation}";
 }

 // ---- Payloads (each exactly32 bytes) ----

 [StructLayout(LayoutKind.Sequential, Pack =1)]
 public struct NotePayload
 {
 public byte Pitch; // MIDI0..127
 public byte Velocity; //0..127
 public byte Channel; //0..15
 public byte Articulation; // enum/flags

 public ushort LocalOffset128ths;// start inside measure in1/128 notes
 public ushort Duration128ths; // length in1/128 notes (may cross measure if measureCount>0)

 public ushort TieFlags; // tie/slur flags
 public ushort OrnamentFlags; // ornaments

 public byte TupletSizeStart; //0 = none, else N in N-tuplet
 public byte TupletIndexStart; //0..N-1 within tuplet

 public Zylafaun.Models.Accidental Accidental; // spelling accidental only
 public byte SpellingFlags; // bit0=ManualOverride, others reserved

 // Reserved/padding to reach32 bytes
 public uint ReservedA;
 public uint ReservedB;
 public uint ReservedC;
 }

 [StructLayout(LayoutKind.Sequential, Pack =1)]
 public struct RestPayload
 {
 public ushort LocalOffset128ths; // start inside measure
 public ushort Duration128ths; // length
 public uint Flags; // rest-specific flags
 public ulong ReservedA;
 public ulong ReservedB;
 public ulong ReservedC; // total32 bytes
 }

 [StructLayout(LayoutKind.Sequential, Pack =1)]
 public struct IntervalPayload
 {
 // Two note handles (if note nodes exist); fast validity via generations
 public PackedHandle NoteA;
 public PackedHandle NoteB;

 // Cached MIDI for quick span without deref
 public byte LowerMidi;
 public byte UpperMidi;

 public byte IntervalFlags; // bit0=Harmonic, bit1=Melodic, bit2=Stale, others reserved
 public byte Reserved0;

 // Pad to32 bytes with reserved primitives
 public uint ReservedA;
 public uint ReservedB;
 public uint ReservedC;
 public uint ReservedD;
 public uint ReservedE;
 }

 /// <summary>
 /// Chord payload with up to8 notes and metadata, fixed32 bytes.
 /// </summary>
 [StructLayout(LayoutKind.Sequential, Pack =1)]
 public struct ChordPayload
 {
 public byte Count; //0..8
 public byte RootPc; //0..11
 public byte BassPc; //0..11
 public byte Inversion; //0..7

 public ushort PcMask; //12-bit pitch-class set
 public ushort KindCode; // quality/inversion taxonomy
 public ushort ExtAltFlags; // extensions/alterations
 public ushort Spread; // voicing spread metric

 //8 pitches +8 velocities =16 bytes
 public byte P0, P1, P2, P3, P4, P5, P6, P7;
 public byte V0, V1, V2, V3, V4, V5, V6, V7;

 public uint VoicingHash; // fingerprint
 }
}
