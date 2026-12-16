namespace Zylafaun.Models
{
    /// <summary>
    /// Chronon time system for exact metric composition.
    /// 1 Whole Note = 2^13 × 3^4 × 5^2 × 7 × 11 × 13 × 17 × 19 × 23 = 123,361,433,395,200
    /// Chronons (D458 third amendment, his "2 To the 13th it is", 2026-11-06). The twos cover
    /// every value to the 128th, double dots, and a tuplet standing in the time of 3 at both
    /// nesting levels (4 in the time of 3 inside 4 in the time of 3); 3^4 a 9 inside a 9; 5^2
    /// a 5 inside a 5; and every prime to 23 once, so every tuplet to 23 divides a whole note
    /// exactly (a 7 inside a 7 or a 13 inside a 13 does not, and is refused). A 64-bit count
    /// holds 149,534 whole notes. Until 2026-11-06 the whole note was
    /// 2^22 × 3^5 × 5^2 × 7 × 11 = 1,961,990,553,600 (D391), which took no prime above 11;
    /// a file saved with that whole note is rescaled when it is read
    /// (<see cref="RescaleFromWholeNote1961990553600"/>).
    ///
    /// A chronon count does not pass through a double (D391): a double is exact to 2^53,
    /// which is 73 whole notes at this scale. Products of chronons with other counts that
    /// can pass 64 bits are made in 128 bits.
    /// </summary>
    public static class ChrononTime
    {
        #region Constants

        /// <summary>
        /// Number of chronons in one whole note
        /// </summary>
        public const ulong CHRONONS_PER_WHOLE_NOTE = 123_361_433_395_200UL;

        /// <summary>The whole note before 2026-11-06 (D391), which older saved files count in.</summary>
        public const ulong FORMER_CHRONONS_PER_WHOLE_NOTE = 1_961_990_553_600UL;

        /// <summary>
        /// A chronon count from a file saved with the former whole note, in today's chronons:
        /// times 96,577 over 1,536 (the two whole notes' ratio, 13·17·19·23 over 2^9·3). Exact
        /// for every count the program wrote — every note value and tuplet it allowed, and
        /// every MIDI tick at 480 or 960 per quarter, is a multiple of 1,536 former chronons;
        /// a count that is not (a 13-, 17- or 23-tuplet the tuplet window made before
        /// 2026-11-06, already cut short then) is rounded to the nearest chronon.
        /// </summary>
        public static ulong RescaleFromWholeNote1961990553600(ulong formerChronons)
        {
            UInt128 scaled = (UInt128)formerChronons * 96_577UL;
            UInt128 whole = scaled / 1_536UL, rest = scaled % 1_536UL;
            if (rest * 2 >= 1_536UL) whole++;
            return whole > ulong.MaxValue ? ulong.MaxValue : (ulong)whole;
        }

        // Pre-calculated common note values
        public const ulong CHRONONS_PER_HALF_NOTE = CHRONONS_PER_WHOLE_NOTE / 2;
        public const ulong CHRONONS_PER_QUARTER_NOTE = CHRONONS_PER_WHOLE_NOTE / 4;
        public const ulong CHRONONS_PER_EIGHTH_NOTE = CHRONONS_PER_WHOLE_NOTE / 8;
        public const ulong CHRONONS_PER_SIXTEENTH_NOTE = CHRONONS_PER_WHOLE_NOTE / 16;
        public const ulong CHRONONS_PER_DOTTED_SIXTEENTH_NOTE = CHRONONS_PER_SIXTEENTH_NOTE + CHRONONS_PER_32ND_NOTE;
        public const ulong CHRONONS_PER_32ND_NOTE = CHRONONS_PER_WHOLE_NOTE / 32;
        public const ulong CHRONONS_PER_64TH_NOTE = CHRONONS_PER_WHOLE_NOTE / 64;
        public const ulong CHRONONS_PER_128TH_NOTE = CHRONONS_PER_WHOLE_NOTE / 128;

        #endregion

        #region Conversion Methods

        /// <summary>
        /// Converts chronons to MIDI ticks at a given PPQ (pulses per quarter note)
        /// </summary>
        public static long ChrononToMidiTicks(ulong chronons, int ppq = 480)
        {
            // 1 quarter note = CHRONONS_PER_QUARTER_NOTE chronons = ppq MIDI ticks. The product
            // is made in 128 bits: a chronon position times a PPQ passes 64 bits at about 300
            // whole notes.
            return (long)((UInt128)chronons * (ulong)ppq / CHRONONS_PER_QUARTER_NOTE);
        }

        /// <summary>
        /// Converts MIDI ticks to chronons at a given PPQ
        /// </summary>
        public static ulong MidiTicksToChronon(long midiTicks, int ppq = 480)
        {
            if (midiTicks <= 0) return 0;
            // In 128 bits: ticks times a quarter's chronons passes 64 bits at about 600,000 ticks.
            return (ulong)((UInt128)(ulong)midiTicks * CHRONONS_PER_QUARTER_NOTE / (ulong)ppq);
        }

        /// <summary>
        /// Gets the chronon value for a note length with optional tuplet
        /// </summary>
        /// <param name="baseNote">Base note type (1=whole, 2=half, 4=quarter, 8=eighth, etc.)</param>
        /// <param name="dotted">Number of dots (0, 1, or 2)</param>
        /// <param name="tupletDivisor">Tuplet divisor (e.g., 3 for triplet, 5 for quintuplet)</param>
        /// <param name="tupletNotes">Number of notes in tuplet space (e.g., 2 for triplet = 3 notes in space of 2)</param>
        public static ulong GetNoteLength(int baseNote, int dotted = 0, int tupletDivisor = 1, int tupletNotes = 1)
        {
            ulong chronons = CHRONONS_PER_WHOLE_NOTE / (ulong)baseNote;

            // Apply dots (each dot adds half of the previous value)
            if (dotted > 0)
            {
                ulong additionalValue = chronons / 2;
                for (int i = 0; i < dotted; i++)
                {
                    chronons += additionalValue;
                    additionalValue /= 2;
                }
            }

            // Apply tuplet
            if (tupletDivisor > 1)
            {
                chronons = (chronons * (ulong)tupletNotes) / (ulong)tupletDivisor;
            }

            return chronons;
        }

        #endregion

        #region Helper Methods

        /// <summary>
        /// Describes a chronon duration in human-readable format
        /// </summary>
        public static string DescribeDuration(ulong chronons)
        {
            if (chronons == CHRONONS_PER_WHOLE_NOTE) return "Whole Note";
            if (chronons == CHRONONS_PER_HALF_NOTE) return "Half Note";
            if (chronons == CHRONONS_PER_QUARTER_NOTE) return "Quarter Note";
            if (chronons == CHRONONS_PER_EIGHTH_NOTE) return "Eighth Note";
            if (chronons == CHRONONS_PER_SIXTEENTH_NOTE) return "16th Note";
            if (chronons == CHRONONS_PER_32ND_NOTE) return "32nd Note";
            if (chronons == CHRONONS_PER_64TH_NOTE) return "64th Note";
            if (chronons == CHRONONS_PER_128TH_NOTE) return "128th Note";

            // Check for dotted notes
            if (chronons == CHRONONS_PER_QUARTER_NOTE + CHRONONS_PER_EIGHTH_NOTE)
                return "Dotted Quarter Note";
            if (chronons == CHRONONS_PER_HALF_NOTE + CHRONONS_PER_QUARTER_NOTE)
                return "Dotted Half Note";

            // Check for triplets
            if (chronons == CHRONONS_PER_QUARTER_NOTE * 2 / 3)
                return "Quarter Note Triplet";
            if (chronons == CHRONONS_PER_EIGHTH_NOTE * 2 / 3)
                return "Eighth Note Triplet";

            return $"{chronons} Chronons";
        }

        /// <summary>
        /// Best-effort conversion from a chronon duration to a MetricLength.
        /// Exact-match for common note values/dots/tuplets; otherwise falls back to an approximation.
        /// This is used only to keep derived MetricLength in sync with authoritative chronon Duration.
        /// </summary>
        public static MetricLength ToMetricLength(ulong chronons)
        {
            if (chronons == 0) return MetricLength.Quarter;

            // Exact: the allowed set's shared object (plain notes, up to two dots, triplets —
            // the same values this method used to test one by one, making a new object).
            if (Duration.TryExactWrittenValue(chronons, out var exact)) return exact;

            // Approximate, for a length matching no allowed value (a note cut short by an
            // overwrite): by MIDI ticks at a default PPQ and MetricLength.FromTicks. Kept per
            // length (2026-11-05): a cut note read its written value afresh at every draw,
            // and this path allocated several hundred bytes each time. The lengths that reach
            // here in a session are few, so the cache stays small.
            return s_approximateByChronons.GetOrAdd(chronons,
                static c => MetricLength.FromTicks(ChrononToMidiTicks(c, 480), 480));
        }

        private static readonly System.Collections.Concurrent.ConcurrentDictionary<ulong, MetricLength> s_approximateByChronons = new();

        /// <summary>
        /// Decomposes a chronon duration into the series of tied note values needed to
        /// express it exactly, for durations that are NOT a single plain / dotted /
        /// double-dotted note. Each returned <see cref="MetricLength"/> is itself a plain,
        /// dotted, or double-dotted note; the series is built greedily largest-first so it
        /// uses the fewest notes (e.g. 1 3/8 quarter-notes → quarter + dotted 16th).
        /// Returns <c>null</c> when the duration cannot be expressed exactly as such a
        /// series — i.e. it is finer than a 128th note or carries a tuplet (non-binary)
        /// remainder — in which case the caller should fall back to a numeric description.
        /// </summary>
        public static IReadOnlyList<MetricLength>? DecomposeIntoTiedNotes(ulong chronons)
        {
            if (chronons == 0) return null;

            var result = new List<MetricLength>();
            ulong remaining = chronons;

            // Bounded so a pathological input can never spin; real durations resolve in a
            // handful of notes. Hitting the limit means "not cleanly notatable" → null.
            const int safetyLimit = 64;

            while (remaining > 0 && result.Count < safetyLimit)
            {
                bool matched = false;
                foreach (var (value, baseNote, dots) in TiedNoteUnits)
                {
                    if (value <= remaining)
                    {
                        result.Add(new MetricLength(baseNote, dots));
                        remaining -= value;
                        matched = true;
                        break;
                    }
                }

                // No unit fits the remainder: it is smaller than a 128th note (or a
                // non-binary tuplet residue), so it cannot be notated as tied notes.
                if (!matched) return null;
            }

            return remaining == 0 ? result : null;
        }

        /// <summary>
        /// The note values usable as links in a tied-note series, largest first. Only
        /// values that are an exact whole multiple of the 128th note are included, so the
        /// greedy decomposition in <see cref="DecomposeIntoTiedNotes"/> can never strand a
        /// remainder finer than the smallest notatable note (this excludes e.g. the
        /// double-dotted 64th, whose tail is a 256th).
        /// </summary>
        private static readonly (ulong Value, int BaseNote, int Dots)[] TiedNoteUnits = BuildTiedNoteUnits();

        private static (ulong Value, int BaseNote, int Dots)[] BuildTiedNoteUnits()
        {
            int[] baseNotes = { 1, 2, 4, 8, 16, 32, 64, 128 };
            var units = new List<(ulong Value, int BaseNote, int Dots)>();

            foreach (var b in baseNotes)
            {
                for (int dots = 0; dots <= 2; dots++)
                {
                    ulong value = GetNoteLength(b, dots);
                    if (value % CHRONONS_PER_128TH_NOTE == 0)
                        units.Add((value, b, dots));
                }
            }

            units.Sort((x, y) => y.Value.CompareTo(x.Value));
            return units.ToArray();
        }

        #endregion
    }
}