using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace Zylafaun.Models.Resources.Melodies
{
    /// <summary>
    /// A twelve-tone row as an object of its own (his ruling 2026-08-05: a tone
    /// row asset REPLACES the melody asset the Row Studio's Save used to write —
    /// a row is not a melody, and storing it as note events in a bar asserted a
    /// rhythm, a time signature and a bar that the row does not have).
    ///
    /// The parts, separated by their natures:
    ///
    /// 1. IDENTITY — <see cref="Row"/>: the twelve pitch classes (0..11), one
    ///    per order position, each appearing exactly once. This is what the row
    ///    IS; it is validated on construction and never derived.
    /// 2. DISPLAY — <see cref="Octaves"/>: the octave placement per order
    ///    position, a presentation choice separate from the identity (his
    ///    ruling). Empty means the default placement (every note in octave 4).
    /// 3. AUTHORED DATA — <see cref="Markers"/>: the row's point and span
    ///    markers. Stored literally, like the pitch classes; they are the
    ///    user's hand and are not the output of any process.
    /// 4. PROVENANCE — <see cref="Recipe"/>: the generator settings the row
    ///    began from. It answers "where did this row come from", NOT "what is
    ///    this row": the seed reproduces only the initial generated trial, and
    ///    every hand edit after generation (a dragged note, an inversion of the
    ///    locked group) is outside it — so the literal fields above are always
    ///    authoritative and this is metadata. Null for hand-built rows and for
    ///    rows converted from the legacy melody format.
    /// </summary>
    public sealed record ToneRowResource(ImmutableArray<int> Row)
    {
        /// <summary>
        /// Octave number per order position (C4 = octave 4, so MIDI =
        /// 12 * (octave + 1) + pitch class). Empty = every note in octave 4.
        /// </summary>
        public ImmutableArray<int> Octaves { get; init; } = ImmutableArray<int>.Empty;

        /// <summary>The row's point and span markers, on order positions (D42).</summary>
        public ImmutableArray<RowMarker> Markers { get; init; } = ImmutableArray<RowMarker>.Empty;

        /// <summary>The generator settings the row began from; null when unknown.</summary>
        public ToneRowRecipe? Recipe { get; init; }

        /// <summary>The name the row is stored under. Empty for pre-2026-08-05 payloads.</summary>
        public string ResourceNameId { get; init; } = string.Empty;

        /// <summary>UTC time the row was saved; null for older payloads.</summary>
        public DateTime? GeneratedUtc { get; init; }

        public static ToneRowResource Create(IEnumerable<int> row)
        {
            if (row == null) throw new ArgumentNullException(nameof(row));
            var arr = row.ToImmutableArray();
            Validate(arr);
            return new ToneRowResource(arr);
        }

        /// <summary>
        /// Builds a row from the twelve MIDI pitches a studio surface shows:
        /// the pitch classes become the identity, the octave numbers the
        /// display placement.
        /// </summary>
        public static ToneRowResource FromMidiPitches(IReadOnlyList<int> midiPitches)
        {
            if (midiPitches == null) throw new ArgumentNullException(nameof(midiPitches));
            var pcs = midiPitches.Select(p => ((p % 12) + 12) % 12).ToImmutableArray();
            Validate(pcs);
            return new ToneRowResource(pcs)
            {
                Octaves = midiPitches.Select(p => p / 12 - 1).ToImmutableArray(),
            };
        }

        /// <summary>
        /// Converts a row saved in the LEGACY melody format — the note-event
        /// rendering the Row Studio's Save wrote before 2026-08-05 — into the
        /// row object (his order: convert on load, save in the new format).
        /// The bar's notes in time order give the pitch classes and the octave
        /// placement; the markers were already stamped on the asset (D42) and
        /// carry over; the recipe is null, because the legacy format never
        /// stored one. Returns null when the melody is not a well-formed row
        /// (not twelve notes, or a pitch class repeated) — the caller keeps
        /// such an asset as the melody it is.
        /// </summary>
        public static ToneRowResource? FromLegacyMelody(MelodyAsset melody)
        {
            if (melody == null || melody.Bars.IsDefaultOrEmpty) return null;

            var midi = melody.Bars
                .SelectMany(bar => bar.GetEventsOfType<ZyNote>())
                .OrderBy(note => note.StartTime)
                .Select(note => note.MidiNoteNum)
                .ToArray();

            try
            {
                return FromMidiPitches(midi) with
                {
                    Markers = melody.RowMarkers.IsDefaultOrEmpty
                        ? ImmutableArray<RowMarker>.Empty
                        : melody.RowMarkers,
                    ResourceNameId = melody.ResourceNameId,
                    GeneratedUtc = melody.GeneratedUtc,
                };
            }
            catch (ArgumentException)
            {
                // Covers ArgumentOutOfRangeException too (its subtype): not
                // twelve notes, a pitch class repeated or out of range.
                return null;
            }
        }

        /// <summary>
        /// The row as MIDI pitches at its stored octave placement, one per
        /// order position. With no stored placement every note sounds in
        /// octave 4 (60..71).
        /// </summary>
        public int[] MidiPitches()
        {
            var pitches = new int[Row.Length];
            for (int i = 0; i < Row.Length; i++)
            {
                int octave = !Octaves.IsDefaultOrEmpty && i < Octaves.Length ? Octaves[i] : 4;
                pitches[i] = 12 * (octave + 1) + Row[i];
            }
            return pitches;
        }

        public static void Validate(ImmutableArray<int> row)
        {
            if (row.IsDefaultOrEmpty || row.Length != 12)
                throw new ArgumentException("Tone row must contain exactly 12 pitch classes.", nameof(row));

            var seen = new bool[12];
            for (int i = 0; i < row.Length; i++)
            {
                int pc = row[i];
                if (pc < 0 || pc > 11)
                    throw new ArgumentOutOfRangeException(nameof(row), pc, "Pitch classes must be in range 0..11.");
                if (seen[pc])
                    throw new ArgumentException($"Tone row cannot contain duplicate pitch class {pc}.", nameof(row));
                seen[pc] = true;
            }
        }

        public override string ToString() => string.Join(",", Row);
    }

    /// <summary>
    /// The Row Studio settings a generated row began from — provenance, not
    /// identity (see <see cref="ToneRowResource"/>). All values are read off
    /// the studio at the moment the trial is accepted into the Trial Rows list.
    /// </summary>
    public sealed record ToneRowRecipe
    {
        /// <summary>The seed of the LAST generation before the trial was
        /// accepted; null when the row was never generated (built by hand).</summary>
        public int? Seed { get; init; }

        /// <summary>Order positions that were locked when the trial was accepted.</summary>
        public ImmutableArray<int> LockedPositions { get; init; } = ImmutableArray<int>.Empty;

        /// <summary>The Range slider's value (semitone steps narrowed from each end).</summary>
        public int RangeSteps { get; init; }

        /// <summary>The Prefer list's interval entry as displayed; null for no preference.</summary>
        public string? PreferInterval { get; init; }

        /// <summary>The preference-binding slider's value, 0..1.</summary>
        public double PreferBinding { get; init; }
    }
}
