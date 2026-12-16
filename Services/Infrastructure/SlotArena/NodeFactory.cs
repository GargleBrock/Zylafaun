using Zylafaun.Models.Theory;

namespace Zylafaun.Services.Infrastructure.SlotArena
{
 /// <summary>
 /// Factory utilities for building nodes from surface objects.
 /// Keeps hot struct initialization centralized.
 /// NOT WIRED TO ANYTHING — see the note on <see cref="ZyListNode"/> and ISS-149.
 /// </summary>
 public static class NodeFactory
 {
 public static ZyListNode CreateFromNote(Zylafaun.Models.ZyNote note, int slot, int generation,
 long chrononStart, long chrononLength,
 ushort localOffset128ths, ushort duration128ths)
 {
 var node = new ZyListNode
 {
 ChrononStart = chrononStart,
 ChrononLength = chrononLength,
 DataHandle = PackedHandle.From(slot, generation),
 MeasureHandle = default,
 Prev =0xFFFF,
 Next =0xFFFF,
 Type = ZyNodeType.Note,
 Flags =0,
 NodeGeneration = (ushort)generation,
 Note = new NotePayload
 {
 Pitch = (byte)note.MidiNoteNum,
 Velocity = (byte)note.Velocity,
 Channel = (byte)note.Channel,
 Articulation =0,
 LocalOffset128ths = localOffset128ths,
 Duration128ths = duration128ths,
 TieFlags =0,
 OrnamentFlags =0,
 TupletSizeStart =0,
 TupletIndexStart =0,
 Accidental = note.Accidental,
 SpellingFlags = SpellingUtil.SetManual(0, note.IsSpellingManual),
 ReservedA =0,
 ReservedB =0,
 ReservedC =0
 }
 };
 return node;
 }

 public static ZyListNode CreateIntervalNode(PackedHandle noteAHandle, PackedHandle noteBHandle,
 byte lowerMidi, byte upperMidi, int slot, int generation)
 {
 var node = new ZyListNode
 {
 ChrononStart =0, // interval temporal span can be derived later
 ChrononLength =0,
 DataHandle = PackedHandle.From(slot, generation),
 MeasureHandle = default,
 Prev =0xFFFF,
 Next =0xFFFF,
 Type = ZyNodeType.Interval,
 Flags =0,
 NodeGeneration = (ushort)generation,
 Interval = new IntervalPayload
 {
 NoteA = noteAHandle,
 NoteB = noteBHandle,
 LowerMidi = lowerMidi,
 UpperMidi = upperMidi,
 IntervalFlags =0,
 Reserved0 =0,
 ReservedA =0,
 ReservedB =0,
 ReservedC =0,
 ReservedD =0,
 ReservedE =0
 }
 };
 return node;
 }

 public static ZyListNode CreateChordNode(ReadOnlySpan<byte> pitches, ReadOnlySpan<byte> velocities,
 byte rootPc, byte bassPc, byte inversion, ushort pcMask, ushort kindCode, ushort extAltFlags, ushort spread,
 int slot, int generation)
 {
 var node = new ZyListNode
 {
 ChrononStart =0,
 ChrononLength =0,
 DataHandle = PackedHandle.From(slot, generation),
 MeasureHandle = default,
 Prev =0xFFFF,
 Next =0xFFFF,
 Type = ZyNodeType.Chord,
 Flags =0,
 NodeGeneration = (ushort)generation,
 Chord = new ChordPayload
 {
 Count = (byte)Math.Min(pitches.Length,8),
 RootPc = rootPc,
 BassPc = bassPc,
 Inversion = inversion,
 PcMask = pcMask,
 KindCode = kindCode,
 ExtAltFlags = extAltFlags,
 Spread = spread,
 P0 = GetPitch(pitches,0), P1 = GetPitch(pitches,1), P2 = GetPitch(pitches,2), P3 = GetPitch(pitches,3),
 P4 = GetPitch(pitches,4), P5 = GetPitch(pitches,5), P6 = GetPitch(pitches,6), P7 = GetPitch(pitches,7),
 V0 = GetVel(velocities,0), V1 = GetVel(velocities,1), V2 = GetVel(velocities,2), V3 = GetVel(velocities,3),
 V4 = GetVel(velocities,4), V5 = GetVel(velocities,5), V6 = GetVel(velocities,6), V7 = GetVel(velocities,7),
 VoicingHash = ComputeVoicingHash(pitches)
 }
 };
 return node;
 }

 private static byte GetPitch(ReadOnlySpan<byte> pitches, int idx) => idx < pitches.Length ? pitches[idx] : (byte)0;
 private static byte GetVel(ReadOnlySpan<byte> velocities, int idx) => idx < velocities.Length ? velocities[idx] : (byte)0;

 private static uint ComputeVoicingHash(ReadOnlySpan<byte> pitches)
 {
 unchecked
 {
 uint hash =2166136261u;
 for (int i=0;i<pitches.Length && i<8;i++)
 {
 hash ^= pitches[i];
 hash *=16777619u;
 }
 return hash;
 }
 }

 // ---- Mutation helpers ----
 public static void UpdateNoteSpelling(ref ZyListNode node, Zylafaun.Models.ZyNote note)
 {
 if (node.Type != ZyNodeType.Note) return;
 node.Note.Accidental = note.Accidental;
 node.Note.SpellingFlags = SpellingUtil.SetManual(node.Note.SpellingFlags, note.IsSpellingManual);
 }

 public static void UpdateChordVoicing(ref ZyListNode node, ReadOnlySpan<byte> pitches, ReadOnlySpan<byte> velocities, SemanticsStore? semantics, int slot)
 {
 if (node.Type != ZyNodeType.Chord) return;
 node.Chord.Count = (byte)Math.Min(pitches.Length,8);
 node.Chord.P0 = GetPitch(pitches,0); node.Chord.P1 = GetPitch(pitches,1); node.Chord.P2 = GetPitch(pitches,2); node.Chord.P3 = GetPitch(pitches,3);
 node.Chord.P4 = GetPitch(pitches,4); node.Chord.P5 = GetPitch(pitches,5); node.Chord.P6 = GetPitch(pitches,6); node.Chord.P7 = GetPitch(pitches,7);
 node.Chord.V0 = GetVel(velocities,0); node.Chord.V1 = GetVel(velocities,1); node.Chord.V2 = GetVel(velocities,2); node.Chord.V3 = GetVel(velocities,3);
 node.Chord.V4 = GetVel(velocities,4); node.Chord.V5 = GetVel(velocities,5); node.Chord.V6 = GetVel(velocities,6); node.Chord.V7 = GetVel(velocities,7);
 node.Chord.VoicingHash = ComputeVoicingHash(pitches);
 if (semantics != null) semantics.MarkChordDirty(slot);
 }

 public static void UpdateIntervalPitches(ref ZyListNode node, byte lowerMidi, byte upperMidi, SemanticsStore? semantics, int slot)
 {
 if (node.Type != ZyNodeType.Interval) return;
 node.Interval.LowerMidi = lowerMidi;
 node.Interval.UpperMidi = upperMidi;
 node.Interval.IntervalFlags |=0x02; // mark dirty bit1 maybe
 if (semantics != null) semantics.MarkIntervalDirty(slot);
 }

 public static void SyncBackToNote(in ZyListNode node, Zylafaun.Models.ZyNote note)
 {
 if (node.Type != ZyNodeType.Note) return;
 note.Accidental = node.Note.Accidental;
 note.IsSpellingManual = SpellingUtil.IsManual(node.Note.SpellingFlags);
 }
 }
}
