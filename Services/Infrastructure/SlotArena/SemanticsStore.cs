using System;

namespace Zylafaun.Services.Infrastructure.SlotArena
{
 /// <summary>
 /// Side arrays for cold semantic data keyed by node slot. Generation arrays
 /// provide cheap validity checks without clearing on recycle.
 /// NOT WIRED TO ANYTHING — see the note on <see cref="ZyListNode"/> and ISS-149.
 ///
 /// This is the parallel-array (one array per field) alternative to
 /// <see cref="ZyListNode"/>'s whole-record overlay. A pass that reads ONE field
 /// across many records is far cheaper here; a pass that reads most fields of one
 /// record is cheaper there. Graded candidate scoring is the first kind.
 /// </summary>
 public sealed class SemanticsStore
 {
 private readonly int _capacity;

 // Chord semantics
 private readonly byte[] _chordQuality; // e.g. major/minor/etc.
 private readonly ushort[] _chordExtensions; // bitmask of9/11/13 alterations
 private readonly uint[] _chordVoicingHash; // fingerprint
 private readonly ushort[] _chordGen; // generation stamp
 private readonly byte[] _chordDirty; // bit0 = dirty

 // Interval semantics
 private readonly byte[] _intervalQuality; // simple quality code
 private readonly byte[] _intervalSteps; // diatonic steps count
 private readonly ushort[] _intervalGen;
 private readonly byte[] _intervalDirty;

 public SemanticsStore(int capacity)
 {
 _capacity = capacity;
 _chordQuality = new byte[capacity];
 _chordExtensions = new ushort[capacity];
 _chordVoicingHash = new uint[capacity];
 _chordGen = new ushort[capacity];
 _chordDirty = new byte[capacity];

 _intervalQuality = new byte[capacity];
 _intervalSteps = new byte[capacity];
 _intervalGen = new ushort[capacity];
 _intervalDirty = new byte[capacity];
 }

 public void MarkChordDirty(int slot)
 {
 _chordDirty[slot] |=0x01;
 }

 public void MarkIntervalDirty(int slot)
 {
 _intervalDirty[slot] |=0x01;
 }

 public bool TryGetChord(int slot, ushort nodeGeneration,
 out byte quality, out ushort extensions, out uint voicingHash)
 {
 if (_chordGen[slot] != nodeGeneration || _chordQuality[slot] ==0)
 {
 quality =0; extensions =0; voicingHash =0; return false;
 }
 quality = _chordQuality[slot];
 extensions = _chordExtensions[slot];
 voicingHash = _chordVoicingHash[slot];
 return true;
 }

 public bool TryGetInterval(int slot, ushort nodeGeneration,
 out byte quality, out byte steps)
 {
 if (_intervalGen[slot] != nodeGeneration || _intervalQuality[slot] ==0)
 {
 quality =0; steps =0; return false;
 }
 quality = _intervalQuality[slot];
 steps = _intervalSteps[slot];
 return true;
 }

 public void ComputeChord(int slot, ushort nodeGeneration, Func<int,(byte quality, ushort extensions, uint voicingHash)> computer)
 {
 if (computer == null) throw new ArgumentNullException(nameof(computer));
 var (quality, extensions, hash) = computer(slot);
 _chordQuality[slot] = quality;
 _chordExtensions[slot] = extensions;
 _chordVoicingHash[slot] = hash;
 _chordGen[slot] = nodeGeneration;
 _chordDirty[slot] &= unchecked((byte)~0x01);
 }

 public void ComputeInterval(int slot, ushort nodeGeneration, Func<int,(byte quality, byte steps)> computer)
 {
 if (computer == null) throw new ArgumentNullException(nameof(computer));
 var (quality, steps) = computer(slot);
 _intervalQuality[slot] = quality;
 _intervalSteps[slot] = steps;
 _intervalGen[slot] = nodeGeneration;
 _intervalDirty[slot] &= unchecked((byte)~0x01);
 }
 }
}
