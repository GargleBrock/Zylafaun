using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Generators.Counterpoint
{
    /// <summary>Ruling C202 (2026-12-24): the ranges of the voices in a style. The figures
    /// stood typed into MultiVoiceComposer.cs and are measured in Palestrina's 1,319 movements
    /// (PALESTRINA_ANALYSIS.md §21; rulings C62, C119, C120, C183). The defaults are his; a
    /// style that states no profile reads them through <see cref="PalestrinaCorpusProfiles"/>.
    /// Consumer: MultiVoiceComposer, which draws each generated voice's range once a piece: the
    /// tenor's lowest note against the mode's final and its span, then each other voice's
    /// lowest note against the tenor's and its span. A draw falls anywhere between the first
    /// and the last figure of its list, every step from one figure to the next as likely as
    /// another.</summary>
    /// <param name="LowestNote">The lowest note any voice may be given, as a MIDI note number.
    /// None of his movements goes under E2, 40.</param>
    /// <param name="HighestNote">The highest, G5, 79; one of his movements goes above it.</param>
    /// <param name="TenorMedianLowestNote">The median lowest note of his tenors, F3, 53: it
    /// chooses the octave of the mode's final from which the ranges are counted.</param>
    /// <param name="TenorLowestNoteOctaveFrom">The tenor's lowest note is moved by whole octaves
    /// until it lies in the octave from this note up: C3, 48 (in 488 of his 493 four-voice
    /// movements with a mode named).</param>
    public sealed record VoiceRangeProfile(
        int LowestNote = 40,
        int HighestNote = 79,
        int TenorMedianLowestNote = 53,
        int TenorLowestNoteOctaveFrom = 48)
    {
        /// <summary>Each part's lowest and highest note against the mode's final, by mode, in
        /// semitones (§21d). "The inner voice below the tenor" rests on 10 to 54 movements a
        /// mode.</summary>
        public IReadOnlyList<RangesOfMode> RangesByMode { get; init; } = PalestrinasRanges;

        /// <summary>Each part's lowest note against the tenor's lowest, in semitones, at the
        /// 10th, 20th … 90th percentile of his movements, all modes together (§21a).</summary>
        public FiguresByPart LowestNoteAgainstTheTenors { get; init; } = PalestrinasLowestNotes;

        /// <summary>Each part's span, from its lowest note to its highest, in semitones, at the
        /// same nine places (ambitus.csv; the tenor: 1,950 voices named so; the inner voices on
        /// either side of it share one row, 1,868).</summary>
        public FiguresByPart Spans { get; init; } = PalestrinasSpans;

        /// <summary>The middle of each part's range against the middle of the tenor's, in HALF
        /// semitones, at the same nine places: his 329 four-voice movements with one voice each
        /// named cantus, altus, tenor and bassus. Read where a given melody is the tenor. None
        /// of them has an inner voice below the tenor; such a voice is placed by its lowest
        /// note.</summary>
        public FiguresByPart MiddleAgainstTheTenorsHalfSemitones { get; init; } = PalestrinasMiddles;

        /// <summary>Ruling C209: the ranges by each voice's place from the top, in the style of
        /// a piece of five or of six voices; null in a style for four voices and fewer, whose
        /// voices take the ranges of their parts (above).</summary>
        public RangesByPlace? RangesByPlace { get; init; }

        /// <summary>The ranges of the named mode; null for a mode no line names.</summary>
        public RangesOfMode? RangesOf(string mode)
        {
            foreach (var line in RangesByMode)
                if (line.Mode == mode) return line;
            return null;
        }

        private static readonly RangesOfMode[] PalestrinasRanges =
        {
            new("Dorian", new(10, 24, 5, 29), new(3, 17, -2, 22), new(0, 14, -2, 19), new(-7, 7, -9, 7), new(-7, 7, -9, 14), 7),
            new("Mixolydian", new(12, 24, 5, 31), new(4, 17, 0, 24), new(0, 14, -2, 21), new(-4, 9, -7, 14), new(-7, 7, -8, 14), 5),
            new("Aeolian", new(10, 22, 3, 29), new(3, 15, -2, 24), new(0, 12, -9, 19), new(3, 16, -5, 19), new(-4, 10, -9, 15), 7),
            new("Lydian", new(12, 26, 7, 33), new(7, 19, 0, 26), new(0, 16, 0, 21), new(-6, 9, -7, 16), new(-7, 9, -8, 16), 7),
            new("Phrygian", new(10, 20, 7, 22), new(3, 15, -2, 17), new(-2, 12, -4, 13), new(5, 20, -9, 20), new(-7, 5, -9, 8), 1),
            new("Ionian", new(16, 31, 7, 31), new(7, 24, 5, 28), new(5, 21, -5, 21), new(0, 14, 0, 14), new(0, 12, -3, 14), 7),
        };
        private static readonly FiguresByPart PalestrinasLowestNotes = new(
            HighestVoice: new[] { 7, 9, 10, 11, 12, 12, 12, 12, 14 },
            InnerVoiceAboveTheTenor: new[] { 0, 0, 2, 2, 3, 5, 5, 7, 9 },
            InnerVoiceBelowTheTenor: new[] { -8, -7, -7, -7, -6, -5, -4, -2, -2 },
            LowestVoice: new[] { -9, -7, -7, -7, -7, -7, -6, -5, -5 });
        private static readonly FiguresByPart PalestrinasSpans = new(
            HighestVoice: new[] { 10, 12, 12, 12, 12, 14, 14, 14, 15 },
            InnerVoiceAboveTheTenor: new[] { 10, 12, 12, 13, 14, 14, 15, 16, 17 },
            Tenor: new[] { 10, 12, 13, 14, 14, 14, 15, 16, 16 },
            InnerVoiceBelowTheTenor: new[] { 10, 12, 12, 13, 14, 14, 15, 16, 17 },
            LowestVoice: new[] { 12, 12, 14, 14, 14, 15, 15, 16, 17 });
        private static readonly FiguresByPart PalestrinasMiddles = new(
            HighestVoice: new[] { 15, 17, 18, 19, 20, 21, 22, 22, 24 },
            InnerVoiceAboveTheTenor: new[] { 3, 3, 5, 5, 6, 7, 8, 10, 10 },
            LowestVoice: new[] { -16, -14, -14, -13, -12, -12, -11, -10, -9 });
    }

    /// <summary>One part's range in one mode, in semitones from the mode's final: the medians
    /// of its lowest and its highest note, then the lowest note at the 10th percentile of the
    /// movements and the highest at the 90th.</summary>
    public sealed record PartRange(int LowestNote, int HighestNote, int LowestNoteAt10th, int HighestNoteAt90th);

    /// <summary>The ranges of the five parts in one mode. The tenor's lowest note also has its
    /// 90th percentile: it is drawn between its 10th and its 90th, through the median.</summary>
    public sealed record RangesOfMode(
        string Mode, PartRange HighestVoice, PartRange InnerVoiceAboveTheTenor, PartRange Tenor,
        PartRange InnerVoiceBelowTheTenor, PartRange LowestVoice, int TenorLowestNoteAt90th)
    {
        /// <summary>The same figures in objects of their own.</summary>
        public RangesOfMode Copy() => this with
        {
            HighestVoice = HighestVoice with { }, InnerVoiceAboveTheTenor = InnerVoiceAboveTheTenor with { },
            Tenor = Tenor with { }, InnerVoiceBelowTheTenor = InnerVoiceBelowTheTenor with { },
            LowestVoice = LowestVoice with { },
        };
    }

    /// <summary>
    /// Ruling C209, stage 2 (2026-12-27): the ranges of the voices in a texture of five or six,
    /// by each voice's place from the top. The parts' figures give every voice between the top
    /// and the tenor one list, counted over Palestrina's movements for three to eight voices
    /// together; with two such voices both drew from it, and stood in one range or an octave
    /// apart by chance. In his 477 movements for five voices the third voice from the top is a
    /// second tenor (its middle pitch within a whole tone of the tenor's in 58 of 100) and the
    /// second an alto a fifth above; in his 215 for six the fourth is the second tenor and the
    /// second oftenest a second soprano. The outer voices stand farther apart than in four
    /// (their middles 19 semitones, against 15).
    /// <para>The tenor is the voice second from the bottom, as in ruling C62 (seventh
    /// amendment); its range is drawn against the final, so it has no figures here.</para>
    /// </summary>
    /// <param name="FourthVoiceFromTheTop">Null in the ranges of five voices, whose fourth voice
    /// is the tenor.</param>
    public sealed record RangesByPlace(
        PlaceRange HighestVoice, PlaceRange SecondVoiceFromTheTop, PlaceRange ThirdVoiceFromTheTop,
        PlaceRange? FourthVoiceFromTheTop, PlaceRange LowestVoice)
    {
        /// <summary>How many voices the ranges are for: five or six.</summary>
        internal int Voices => FourthVoiceFromTheTop is null ? 5 : 6;

        /// <summary>The figures of the place <paramref name="fromTheTop"/> (0 = the highest
        /// voice) in a texture of <paramref name="voices"/> voices; null for the tenor, and for
        /// a number of voices the ranges are not for.</summary>
        public PlaceRange? Of(int voices, int fromTheTop) =>
            voices != Voices || fromTheTop == voices - 2 ? null
            : fromTheTop == voices - 1 ? LowestVoice
            : fromTheTop switch
            {
                0 => HighestVoice,
                1 => SecondVoiceFromTheTop,
                2 => ThirdVoiceFromTheTop,
                _ => FourthVoiceFromTheTop,
            };
    }

    /// <summary>One place's range against the tenor's, each at the 10th, 20th … 90th percentile
    /// of the movements: its lowest note against the tenor's lowest and its span, in semitones;
    /// the middle of its range against the middle of the tenor's, in half semitones (read where
    /// a given melody is the tenor).</summary>
    public sealed record PlaceRange(
        IReadOnlyList<int> LowestNoteAgainstTheTenors, IReadOnlyList<int> Span,
        IReadOnlyList<int> MiddleAgainstTheTenorsHalfSemitones);

    /// <summary>Nine figures for each part of the texture. A part the table does not hold is
    /// null.</summary>
    public sealed record FiguresByPart(
        IReadOnlyList<int>? HighestVoice = null, IReadOnlyList<int>? InnerVoiceAboveTheTenor = null,
        IReadOnlyList<int>? Tenor = null, IReadOnlyList<int>? InnerVoiceBelowTheTenor = null,
        IReadOnlyList<int>? LowestVoice = null)
    {
        /// <summary>The same figures in lists of their own.</summary>
        public FiguresByPart Copy() => new(HighestVoice?.ToArray(), InnerVoiceAboveTheTenor?.ToArray(),
            Tenor?.ToArray(), InnerVoiceBelowTheTenor?.ToArray(), LowestVoice?.ToArray());
    }
}
