﻿namespace Zylafaun.Models
{
    /// <summary>
    /// Represents the metric length of a musical event (note, rest, etc.)
    /// Encapsulates base note value, dots, and tuplets for exact rhythmic representation.
    /// </summary>
    public class MetricLength : IEquatable<MetricLength>
    {
        #region Properties

        /// <summary>
        /// Base note value (1=whole, 2=half, 4=quarter, 8=eighth, 16=sixteenth, etc.)
        /// </summary>
        public int BaseNote { get; init; }

        /// <summary>
        /// Number of dots (0, 1, 2, or 3)
        /// Each dot adds half of the previous value
        /// </summary>
        public int Dots { get; init; }

        /// <summary>
        /// Tuplet divisor (e.g., 3 for triplet, 5 for quintuplet)
        /// 1 = no tuplet (normal)
        /// </summary>
        public int TupletDivisor { get; init; }

        /// <summary>
        /// Number of notes in tuplet space (usually TupletDivisor - 1)
        /// E.g., for triplet: 3 notes in space of 2 = TupletDivisor:3, TupletNotes:2
        /// </summary>
        public int TupletNotes { get; init; }

        // The four numbers are set at construction and never after (2026-11-05: nothing in
        // the program changed them after construction, and making that a rule lets one
        // object stand for a written value wherever it is read — the lookup table in
        // Duration hands out the same object for the same length and allocates nothing,
        // and the static values below are made once). A different written value is a
        // different object.

        /// <summary>
        /// Unicode symbol representing this metric length (for XAML bindings)
        /// </summary>
        public string UnicodeSymbol => GetUnicodeSymbol();

        /// <summary>
        /// Human-readable description (for XAML bindings)
        /// </summary>
        public string Description => GetDescription();

        #endregion

        #region Constructors

        /// <summary>
        /// Creates a standard metric length (no dots, no tuplet)
        /// </summary>
        public MetricLength(int baseNote)
        {
            BaseNote = baseNote;
            Dots = 0;
            TupletDivisor = 1;
            TupletNotes = 1;
        }

        /// <summary>
        /// Creates a metric length with dots
        /// </summary>
        public MetricLength(int baseNote, int dots) : this(baseNote)
        {
            Dots = Math.Clamp(dots, 0, 3);
        }

        /// <summary>
        /// Creates a metric length with tuplet
        /// </summary>
        public MetricLength(int baseNote, int dots, int tupletDivisor, int tupletNotes)
        {
            BaseNote = baseNote;
            Dots = Math.Clamp(dots, 0, 3);
            TupletDivisor = Math.Max(1, tupletDivisor);
            TupletNotes = Math.Max(1, tupletNotes);
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Calculates the duration in MIDI ticks at a given PPQ.
        /// LEGACY/MIDI EXPORT ONLY - Composition mode uses chronons (see GetDurationInChronons).
        /// This method converts metric length to MIDI performance ticks for playback/export.
        /// </summary>
        public long GetDurationInTicks(int ticksPerQuarterNote)
        {
            // Start with base note (quarter note = ticksPerQuarterNote)
            long ticks = (ticksPerQuarterNote * 4) / BaseNote;

            // Apply dots
            if (Dots > 0)
            {
                long additionalValue = ticks / 2;
                for (int i = 0; i < Dots; i++)
                {
                    ticks += additionalValue;
                    additionalValue /= 2;
                }
            }

            // Apply tuplet
            if (TupletDivisor > 1)
            {
                ticks = (ticks * TupletNotes) / TupletDivisor;
            }

            return ticks;
        }

        /// <summary>
        /// Calculates the duration in chronons using ChrononTime system
        /// </summary>
        public ulong GetDurationInChronons()
        {
            return ChrononTime.GetNoteLength(BaseNote, Dots, TupletDivisor, TupletNotes);
        }

        /// <summary>
        /// Gets Unicode music symbol for this note value
        /// </summary>
        public string GetUnicodeSymbol()
        {
            // Base note symbols (filled note heads)
            string baseSymbol = BaseNote switch
            {
                1 => "𝅝",   // Whole note (U+1D15D)
                2 => "\U0001D15E",   // Half note (U+1D15E)
                4 => "♩",   // Quarter note (U+2669)
                8 => "♪",   // Eighth note (U+266A)
                16 => "\U0001D161",  // Sixteenth note (U+1D161)
                32 => "\U0001D162",  // Thirty-second note (U+1D162)
                64 => "\U0001D163",  // Sixty-fourth note (U+1D163)
                128 => "\U0001D164", // 128th note (U+1D164)
                _ => $"1/{BaseNote}"
            };

            // Add dots
            string dotSymbol = Dots > 0 ? new string('·', Dots) : "";

            // Add tuplet indicator
            string tupletSymbol = TupletDivisor > 1 ? $"₍{TupletDivisor}₎" : "";

            return $"{baseSymbol}{dotSymbol}{tupletSymbol}";
        }

        /// <summary>
        /// Gets Unicode music rest symbol for this metric length value
        /// </summary>
        public string GetUnicodeRestSymbol()
        {
            string baseSymbol = BaseNote switch
            {
                1 => "𝄻",   // Whole rest (U+1D13B)
                2 => "𝄼",   // Half rest (U+1D13C)
                4 => "𝄽",   // Quarter rest (U+1D13D)
                8 => "𝄾",   // Eighth rest (U+1D13E)
                16 => "𝄿",  // Sixteenth rest (U+1D13F)
                32 => "𝅀",  // Thirty-second rest (U+1D140)
                64 => "𝅁",  // Sixty-fourth rest (U+1D141)
                128 => "𝅁", // 128th rest (approximate)
                _ => $"1/{BaseNote}"
            };

            string dotSymbol = Dots > 0 ? new string('·', Dots) : "";
            string tupletSymbol = TupletDivisor > 1 ? $"₍{TupletDivisor}₎" : "";

            return $"{baseSymbol}{dotSymbol}{tupletSymbol}";
        }

        /// <summary>
        /// Gets a human-readable description of this metric length
        /// </summary>
        public string GetDescription()
        {
            string baseDesc = BaseNote switch
            {
                1 => "Whole",
                2 => "Half",
                4 => "Quarter",
                8 => "Eighth",
                16 => "16th",
                32 => "32nd",
                64 => "64th",
                128 => "128th",
                _ => $"1/{BaseNote}"
            };

            string dotDesc = Dots switch
            {
                1 => " Dotted",
                2 => " Double-Dotted",
                3 => " Triple-Dotted",
                _ => ""
            };

            string tupletDesc = TupletDivisor > 1 
                ? $" {TupletDivisor}:{TupletNotes} Tuplet" 
                : "";

            return $"{dotDesc.TrimStart()}{baseDesc}{tupletDesc}".Trim();
        }

        /// <summary>
        /// Gets a compact description with Unicode symbol
        /// </summary>
        public string GetCompactDescription()
        {
            string symbol = GetUnicodeSymbol();
            string desc = GetDescription();
            return $"{symbol} {desc}";
        }

        /// <summary>
        /// Creates a MetricLength from a duration in ticks (best-fit approximation)
        /// </summary>
        public static MetricLength FromTicks(long durationTicks, int ticksPerQuarterNote)
        {
            // Try to find the best matching metric length
            // Priority: standard notes > dotted notes > tuplets

            // Check standard note values
            int[] standardNotes = StandardNotes;
            foreach (int note in standardNotes)
            {
                long noteTicks = (ticksPerQuarterNote * 4) / note;
                if (noteTicks == durationTicks)
                    return new MetricLength(note);

                // Check dotted
                long dottedTicks = noteTicks + (noteTicks / 2);
                if (dottedTicks == durationTicks)
                    return new MetricLength(note, 1);

                // Check double-dotted
                long doubleDottedTicks = noteTicks + (noteTicks / 2) + (noteTicks / 4);
                if (doubleDottedTicks == durationTicks)
                    return new MetricLength(note, 2);
            }

            // Check common tuplets (triplets)
            foreach (int note in standardNotes)
            {
                long noteTicks = (ticksPerQuarterNote * 4) / note;
                long tripletTicks = (noteTicks * 2) / 3;
                if (tripletTicks == durationTicks)
                    return new MetricLength(note, 0, 3, 2);
            }

            // Default: return closest standard note
            int closestNote = 4; // quarter note default
            long minDifference = long.MaxValue;
            
            foreach (int note in standardNotes)
            {
                long noteTicks = (ticksPerQuarterNote * 4) / note;
                long difference = Math.Abs(noteTicks - durationTicks);
                if (difference < minDifference)
                {
                    minDifference = difference;
                    closestNote = note;
                }
            }

            return new MetricLength(closestNote);
        }

        public bool Equals(MetricLength? other)
        {
            if (other is null) return false;
            return BaseNote == other.BaseNote 
                && Dots == other.Dots 
                && TupletDivisor == other.TupletDivisor 
                && TupletNotes == other.TupletNotes;
        }

        public override bool Equals(object? obj) => Equals(obj as MetricLength);

        public override int GetHashCode() => HashCode.Combine(BaseNote, Dots, TupletDivisor, TupletNotes);

        public override string ToString() => GetCompactDescription();

        #endregion

        #region Static Factory Methods

        private static readonly int[] StandardNotes = { 1, 2, 4, 8, 16, 32, 64, 128 };

        // One object each, made once (until 2026-11-05 each read made a new one, so every
        // new note and rest, which start as a quarter, allocated one).
        public static MetricLength Whole { get; } = new(1);
        public static MetricLength Half { get; } = new(2);
        public static MetricLength Quarter { get; } = new(4);
        public static MetricLength Eighth { get; } = new(8);
        public static MetricLength Sixteenth { get; } = new(16);

        public static MetricLength DottedHalf { get; } = new(2, 1);
        public static MetricLength DottedQuarter { get; } = new(4, 1);
        public static MetricLength DottedEighth { get; } = new(8, 1);

        public static MetricLength QuarterTriplet { get; } = new(4, 0, 3, 2);
        public static MetricLength EighthTriplet { get; } = new(8, 0, 3, 2);

        #endregion

        #region Packed conversions

        public PackedMetricLength ToPacked(byte flags = 0)
        {
            if (BaseNote <= 0 || (BaseNote & (BaseNote - 1)) != 0)
                throw new InvalidOperationException("MetricLength.BaseNote must be a power of two to pack.");

            return PackedMetricLength.FromComponents(
                baseNote: BaseNote,
                dots: Math.Clamp(Dots, 0, 15),
                tupletDivisor: Math.Clamp(TupletDivisor, 1, 255),
                tupletNotes: Math.Clamp(TupletNotes, 1, 255),
                flags: flags);
        }

        public static MetricLength FromPacked(PackedMetricLength packed)
            => new(
                baseNote: packed.BaseNote,
                dots: packed.Dots,
                tupletDivisor: packed.TupletP,
                tupletNotes: packed.TupletQ);

        #endregion
    }
}