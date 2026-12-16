using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Models
{
    /// <summary>
    /// The Motivic Row Studio's OUTPUT OBJECT (his order 2026-08-18, D197): a
    /// DIVISION — a complete work, or one movement of a larger work made of
    /// multiple divisions — structurally identical with a sketch division
    /// (D196). "For now, it just captures and persists all the data in the
    /// Motivic tone row" — so this object is a faithful snapshot of everything
    /// the Motivic Row Studio tab holds: the row (the division's only deep
    /// structure today is the ROOT, which contains the row), the
    /// transformation switches, the spans staff's spans, the Repetitions
    /// count, the placement counts, the span sequence being assembled, and
    /// every completed span sequence with its name and direction of play.
    ///
    /// NOT YET HERE, by his order: the transformation tree ("eventually, we
    /// will track all the transformations... We can do that retroactively"),
    /// the sketch-window integration ("I'll show you how that's going to
    /// integrate once we get something usable working"), and the staff
    /// association — each span lane will map onto ONE STAFF of the score, the
    /// row giving that staff's pitch sequence, with rhythms added and runs of
    /// row notes sometimes collapsed into an interval or a chord. None of
    /// that mapping is represented yet.
    /// </summary>
    public sealed class MotivicRowDivision
    {
        /// <summary>The name of the saved tone row the studio was working on —
        /// the ROOT's row, looked up in the assets. Null when no row was
        /// loaded.</summary>
        public string? RowResourceName { get; set; }

        /// <summary>The row's pitches as they stood on the staves (MIDI, index
        /// = order position) — kept with the division so it stays readable if
        /// the named asset is later renamed or deleted.</summary>
        public List<int> RowPitches { get; set; } = new();

        /// <summary>The spans standing on the spans staff when captured — the
        /// row's own saved spans, or a 12 Tone Composition Set's.</summary>
        public List<MotivicRowDivisionMarker> SpanStaffMarkers { get; set; } = new();

        /// <summary>The row display's reading-order switch ("←" when true).</summary>
        public bool RowIsReversed { get; set; }

        /// <summary>The row display's interval switch ("↓" when true).</summary>
        public bool RowIsInverted { get; set; }

        /// <summary>The spans lane (D406, 2026-10-25): every span in lane order, the
        /// complete and the still-building alike, each with its own repetitions and
        /// its motifs. Replaces the three fields below, which only a file written
        /// before D406 holds and which the studio reads once and then stops writing.</summary>
        public List<MotivicRowSpanSequence> Spans { get; set; } = new();

        /// <summary>The lane position of the selected span, or -1 when none is.</summary>
        public int SelectedSpanIndex { get; set; } = -1;

        /// <summary>The ordinal of the identification letter the next new span takes
        /// (D406 fifth amendment; 0 = A, 26 = AA). A deleted span's letter is not given
        /// out again; Clear starts the lettering over at A.</summary>
        public int NextSpanLetter { get; set; }

        /// <summary>BEFORE D406: the one Repetitions count in force for the strip (D181).
        /// Read only to migrate an older file; each span carries its own now.</summary>
        public int RowRepetitions { get; set; } = 1;

        /// <summary>BEFORE D406: the placement counts of the sequence being assembled.
        /// No longer written — a span's counts are read off its motifs.</summary>
        public List<MotivicRowSpanPlacement> SpanPlacements { get; set; } = new();

        /// <summary>BEFORE D406: the span sequence still being assembled in the strip.
        /// Read only to migrate an older file.</summary>
        public MotivicRowSpanSequence? BuildingSequence { get; set; }

        /// <summary>BEFORE D406: the completed span sequences in their sequences-lane
        /// order (D195). Read only to migrate an older file.</summary>
        public List<MotivicRowSpanSequence> CompletedSequences { get; set; } = new();

        /// <summary>BEFORE D406: fed the "Span Sequence N" default names. Unused —
        /// a span is named by its lane position.</summary>
        public int SequenceOrdinal { get; set; }
    }

    /// <summary>A <see cref="RowMarker"/> in plain persistable fields — the
    /// same four values, mirroring the DTO discipline the composition file
    /// uses rather than serializing the record directly.</summary>
    public sealed class MotivicRowDivisionMarker
    {
        public RowMarkerKind Kind { get; set; }
        public int FirstColumn { get; set; }
        public int LastColumn { get; set; }
        public string TextId { get; set; } = "";

        public static MotivicRowDivisionMarker From(RowMarker marker) => new()
        {
            Kind = marker.Kind,
            FirstColumn = marker.FirstColumn,
            LastColumn = marker.LastColumn,
            TextId = marker.TextId,
        };

        public RowMarker ToRowMarker() => new(Kind, FirstColumn, LastColumn, TextId);
    }

    /// <summary>One span's placement count in the sequence being assembled.</summary>
    public sealed class MotivicRowSpanPlacement
    {
        public MotivicRowDivisionMarker Span { get; set; } = new();
        public int Count { get; set; }
    }

    /// <summary>One span of the spans lane (D406; a "span sequence" before it): its
    /// optional name tag, its repetitions, whether it is complete, the composition set it
    /// was defined under, and its motifs.</summary>
    public sealed class MotivicRowSpanSequence
    {
        /// <summary>The span's optional name tag (D406); empty when none was given.
        /// Before D406 the sequence's required name, kept as its tag.</summary>
        public string Name { get; set; } = "";

        /// <summary>The span's identification letter (D406 fifth amendment): A, B …
        /// Z, AA …, given when the span is defined and kept wherever it moves. Empty
        /// in a file written before the letters; such a span is lettered on reading.</summary>
        public string Letter { get; set; } = "";

        /// <summary>How many row repetitions the span holds (D406): it is complete when
        /// every motif on the spans staff stands in it this many times.</summary>
        public int Repetitions { get; set; } = 1;

        /// <summary>True for a span that closed complete (D181).</summary>
        public bool IsComplete { get; set; }

        /// <summary>The 12 Tone Composition Set the span was defined under (D406 seventh
        /// amendment), written as its button is labelled ("4, 5, 3"); the span takes only
        /// that set's motifs. Empty in a file written before the span carried its set —
        /// such a span is given one on reading when its motifs allow.</summary>
        public string CompositionSet { get; set; } = "";

        /// <summary>The lane node's direction of play (D195): true = reversed.</summary>
        public bool IsPlayReversed { get; set; }

        /// <summary>The span's transposition in semitones, -9 to 9 (D453, the span box's
        /// Trans field): applied to its notes when it plays and when it is written out on
        /// the rhythm staff; the motifs' own notes are not changed. 0 in a file written
        /// before the span box.</summary>
        public int Transposition { get; set; }

        /// <summary>The sequence's parts in order — frozen span copies (D156)
        /// and any dropped whole rows (D154).</summary>
        public List<MotivicRowSequencePart> Parts { get; set; } = new();
    }

    /// <summary>
    /// One part of a span sequence. A SPAN part is a persisted
    /// <see cref="DroppedSpanCopy"/>: the span marker, its notes in the span's
    /// own forward order, its flow direction, and the row transformation in
    /// force when it was dragged. A ROW part (IsRow true) is a whole row
    /// dropped into the sequence: its pitches as shown and the two switch
    /// states its button's arrows name.
    /// </summary>
    public sealed class MotivicRowSequencePart
    {
        /// <summary>False = a span copy; true = a dropped whole row.</summary>
        public bool IsRow { get; set; }

        /// <summary>The span marker this part copies — null for a row part.</summary>
        public MotivicRowDivisionMarker? Span { get; set; }

        /// <summary>A span part's notes in the span's own forward order; a row
        /// part's pitches as they were shown when dragged.</summary>
        public List<int> BasePitches { get; set; } = new();

        /// <summary>A span part's flow direction: true = reversed (its
        /// <see cref="DroppedSpanCopy.IsReversed"/>). Unused for a row part.</summary>
        public bool IsReversed { get; set; }

        /// <summary>The row reading-order switch in force when dragged.</summary>
        public bool RowIsReversed { get; set; }

        /// <summary>The row interval switch in force when dragged.</summary>
        public bool RowIsInverted { get; set; }

        public static MotivicRowSequencePart FromSpanCopy(DroppedSpanCopy copy) => new()
        {
            IsRow = false,
            Span = MotivicRowDivisionMarker.From(copy.Span),
            BasePitches = copy.BasePitches.ToList(),
            IsReversed = copy.IsReversed,
            RowIsReversed = copy.RowIsReversed,
            RowIsInverted = copy.RowIsInverted,
        };

        /// <summary>The frozen copy this span part persists. Null for a row
        /// part, which is not a span copy.</summary>
        public DroppedSpanCopy? ToSpanCopy()
        {
            if (IsRow || Span == null) return null;
            return new DroppedSpanCopy(
                Span.ToRowMarker(),
                System.Collections.Immutable.ImmutableArray.CreateRange(BasePitches),
                IsReversed, RowIsReversed, RowIsInverted);
        }
    }
}
