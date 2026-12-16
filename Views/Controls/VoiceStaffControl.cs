using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Zylafaun.Models;
using Zylafaun.Models.Theory;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// Single-staff standard-notation display of ONE voice channel, ONE measure at a time:
    /// five staff lines, a clef, and note/rest glyphs (Bravura, the SMuFL music font shipped
    /// at Resources/Fonts) placed strictly in proportion to their time position within the
    /// measure. The mouse wheel pages measure by measure. Display-only in this first stage.
    ///
    /// <para><b>Duration bars, not font flags (user ruling 2026-07-17):</b> because there is
    /// no beaming yet, eighth-and-shorter values are marked with small filled bars projecting
    /// from the stem end toward the side a flag would fly, one bar per flag level — visually
    /// continuous with real beams if those come later.</para>
    ///
    /// <para><b>Beat-level lines:</b> vertical lines inside the measure mark the second,
    /// third, and fourth metric levels below the barline, one color per level. Level rule:
    /// 4/4 and 2/4 divide by halving (half → quarter → eighth); compound meters (6/8, 9/8,
    /// 12/8) divide into dotted beats, then eighths, then sixteenths; other meters divide
    /// into their beat count first, then halvings.</para>
    ///
    /// <para><b>Two-pass construction (deliberate, for later editing):</b> <c>SetSource</c>
    /// runs a LAYOUT pass that produces one <see cref="StaffEventLayout"/> record per source
    /// event — each record keeps a reference to its <see cref="ChannelEvent"/>, its computed
    /// position, and its bounding rectangle — and <c>OnRender</c> only draws those records.
    /// Editing later attaches as a third layer: hit-test the mouse against
    /// <see cref="Records"/>, follow the record back to its source event, change it, re-run
    /// the layout. Nothing here needs rewriting.</para>
    ///
    /// <para><b>Deliberately outside this limited scope:</b> beams, slurs, key/time
    /// signatures, multiple voices on one staff, and a-metric material (piano roll's job).
    /// Tuplets are marked with the divisor digit above the note rather than a bracket.</para>
    ///
    /// <para>Clef precedence: an inline <see cref="ZyClef"/> marker on the channel, else the
    /// caller-supplied metadata clef, else treble/bass chosen from the channel's average
    /// register (below A3 ⇒ bass — same rule as <c>CompositionToAlphaTab.ChooseClef</c>).</para>
    /// </summary>
    public class VoiceStaffControl : FrameworkElement
    {
        #region Layout record (the editing seam)

        /// <summary>
        /// One positioned event on the staff: the source event, where it landed, and its bounds.
        /// This list is the contract later editing code hit-tests against.
        /// </summary>
        public sealed class StaffEventLayout
        {
            /// <summary>The source <see cref="ZyNote"/> or <see cref="ZyRest"/> this record positions.</summary>
            public required ChannelEvent Source { get; init; }

            public bool IsRest { get; init; }

            /// <summary>Index into the measure list handed to <c>SetSource</c>.</summary>
            public int MeasureIndex { get; init; }

            /// <summary>Left edge of the notehead / rest glyph.</summary>
            public double X { get; internal set; }

            /// <summary>Vertical staff position: half-space steps above the bottom staff line
            /// (0 = bottom line, 1 = first space, 8 = top line). Rests use the middle line.</summary>
            public int StaffPosition { get; internal set; }

            /// <summary>Glyph baseline y — for a notehead this is its vertical center.</summary>
            public double BaselineY { get; internal set; }

            /// <summary>Hit-test rectangle of the notehead / rest glyph.</summary>
            public Rect Bounds { get; internal set; }

            // Render-pass internals (computed by layout so OnRender only draws).
            internal string Glyph = "";
            internal string? AccidentalGlyph;
            internal double AccidentalX;
            internal bool OffsetSide;       // second/unison cluster: head sits across the stem
            internal int Midi = -1;
            internal TieFlags Tie = TieFlags.None;
        }

        // One onset column: the events struck together, sharing stem/duration bars/dots.
        private sealed class Column
        {
            public readonly List<StaffEventLayout> Events = new();
            public int MeasureIndex;
            public double X;                // notehead base x (left edge of un-offset heads)
            public bool StemUp;
            public bool HasStem;
            public double StemX, StemTopY, StemBottomY;
            public int FlagLevels;          // 0 = none; 1 = 8th, 2 = 16th, … (drawn as bars)
            public int Dots;
            public int TupletDivisor = 1;
            public bool IsRest;
            public ulong StartTime;         // within the measure, chronons (D499 beaming)
            public ulong Length;            // the column's sounding length, chronons
            public bool Beamed;             // in a beamed group: no duration bars of its own
        }

        // One drawn beam segment (D499): a parallelogram between two stems, or a stub.
        private readonly record struct BeamQuad(Point A, Point B, Point C, Point D);

        #endregion

        #region Public surface

        /// <summary>All positioned events of the displayed measure, in time order.</summary>
        public IReadOnlyList<StaffEventLayout> Records => _records;

        /// <summary>The clef the current layout resolved to (marker → metadata → register).</summary>
        public ClefType ResolvedClef { get; private set; } = ClefType.TrebleG;

        /// <summary>Number of measures in the current source.</summary>
        public int MeasureCount => _measures?.Count ?? 0;

        /// <summary>Raised when the displayed measure changes (wheel paging or clamping).</summary>
        public event EventHandler? DisplayedMeasureChanged;

        /// <summary>Which measure of the source is displayed (0-based; the wheel pages it).</summary>
        public int DisplayedMeasureIndex
        {
            get => _displayedMeasureIndex;
            set
            {
                int max = Math.Max(0, (_measures?.Count ?? 1) - 1);
                int clamped = Math.Clamp(value, 0, max);
                if (clamped == _displayedMeasureIndex) return;
                _displayedMeasureIndex = clamped;
                Relayout();
                DisplayedMeasureChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        /// <summary>Base staff-space height in device-independent pixels, used when the host puts
        /// no bound on the control's size. When the host bounds it (the normal case), the staff
        /// space is refit to the given size and the whole drawing scales proportionally.</summary>
        public static readonly DependencyProperty StaffSpaceProperty = DependencyProperty.Register(
            nameof(StaffSpace), typeof(double), typeof(VoiceStaffControl),
            new FrameworkPropertyMetadata(8.0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender,
                (d, _) => ((VoiceStaffControl)d).Relayout()));
        public double StaffSpace { get => (double)GetValue(StaffSpaceProperty); set => SetValue(StaffSpaceProperty, value); }

        /// <summary>Brush for notation glyphs, stems, ties, barlines.</summary>
        public static readonly DependencyProperty NotationBrushProperty = DependencyProperty.Register(
            nameof(NotationBrush), typeof(Brush), typeof(VoiceStaffControl),
            new FrameworkPropertyMetadata(new SolidColorBrush(Color.FromRgb(0xDD, 0xDD, 0xDD)), FrameworkPropertyMetadataOptions.AffectsRender));
        public Brush NotationBrush { get => (Brush)GetValue(NotationBrushProperty); set => SetValue(NotationBrushProperty, value); }

        /// <summary>Brush for the five staff lines and ledger lines.</summary>
        public static readonly DependencyProperty StaffLineBrushProperty = DependencyProperty.Register(
            nameof(StaffLineBrush), typeof(Brush), typeof(VoiceStaffControl),
            new FrameworkPropertyMetadata(new SolidColorBrush(Color.FromRgb(0x96, 0x96, 0x96)), FrameworkPropertyMetadataOptions.AffectsRender));
        public Brush StaffLineBrush { get => (Brush)GetValue(StaffLineBrushProperty); set => SetValue(StaffLineBrushProperty, value); }

        /// <summary>Whether the colored beat-level lines are drawn inside the measure. On by
        /// default; a minimal use (the asset hover preview: clef, staff, and notes only)
        /// turns them off.</summary>
        public static readonly DependencyProperty ShowBeatLevelLinesProperty = DependencyProperty.Register(
            nameof(ShowBeatLevelLines), typeof(bool), typeof(VoiceStaffControl),
            new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender,
                (d, _) => ((VoiceStaffControl)d).Relayout()));
        public bool ShowBeatLevelLines { get => (bool)GetValue(ShowBeatLevelLinesProperty); set => SetValue(ShowBeatLevelLinesProperty, value); }

        /// <summary>Whether a chord (<see cref="ZyChord"/>) is drawn as its tones. Off by default,
        /// so the windows that used this control before keep their drawing; the bar-signatures
        /// editor turns it on so a chord can be clicked (D399 first amendment).</summary>
        public static readonly DependencyProperty IncludeChordTonesProperty = DependencyProperty.Register(
            nameof(IncludeChordTones), typeof(bool), typeof(VoiceStaffControl),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender,
                (d, _) => ((VoiceStaffControl)d).Relayout()));
        public bool IncludeChordTones { get => (bool)GetValue(IncludeChordTonesProperty); set => SetValue(IncludeChordTonesProperty, value); }

        /// <summary>
        /// D499 (his order 2026-11-13, the Assets window's melody preview: "There's no beaming,
        /// etc. Can we do something like that with beaming without resorting to our notation
        /// code?"): eighths and shorter standing together inside one beat are joined by beams —
        /// the beat a dotted quarter in 6/8, 9/8, 12/8 and 3/8 (the percussion lane's grouping,
        /// D84 amendment). A rest, a change in or out of a tuplet, or a beat's end breaks a group;
        /// a note alone in its beat keeps its duration bars (D10(a)). Off by default, so the Voice
        /// Staff window and the signatures editor draw as before; the asset preview turns it on.
        /// </summary>
        public static readonly DependencyProperty BeamNotesProperty = DependencyProperty.Register(
            nameof(BeamNotes), typeof(bool), typeof(VoiceStaffControl),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender,
                (d, _) => ((VoiceStaffControl)d).Relayout()));
        public bool BeamNotes { get => (bool)GetValue(BeamNotesProperty); set => SetValue(BeamNotesProperty, value); }

        /// <summary>The beamed groups of the displayed measure, each as its columns' start times (for a test).</summary>
        internal IReadOnlyList<IReadOnlyList<ulong>> BeamedGroupStarts => _beamGroups;

        /// <summary>
        /// Lay out one voice channel of the given measures. Works for a Composition's measures and
        /// an asset InputWorkspace's measures alike (both are measures of channel bars). The
        /// displayed-measure index is kept where possible (clamped to the new measure count).
        /// </summary>
        /// <param name="measures">Ordered measure list.</param>
        /// <param name="channelIndex">The voice channel to display.</param>
        /// <param name="metadataClef">Clef from channel metadata, used when no inline ZyClef marker exists.</param>
        public void SetSource(IReadOnlyList<Measure>? measures, int channelIndex, ClefType? metadataClef = null)
        {
            _measures = measures;
            _channelIndex = channelIndex;
            _metadataClef = metadataClef;

            int max = Math.Max(0, (measures?.Count ?? 1) - 1);
            bool indexMoved = _displayedMeasureIndex > max;
            if (indexMoved) _displayedMeasureIndex = max;

            Relayout();
            if (indexMoved) DisplayedMeasureChanged?.Invoke(this, EventArgs.Empty);
        }

        #endregion

        #region Bravura glyphs

        // The shipped SMuFL font (a loose file beside the exe): one em = one staff height
        // (4 spaces), glyphs registered on the baseline at their attachment point (notehead
        // center, clef reference line). File URI, not a pack URI, so it also resolves in
        // offscreen render harnesses that have no WPF Application resource assembly.
        private static readonly FontFamily BravuraFamily =
            new(new Uri(AppContext.BaseDirectory), "./Resources/Fonts/#Bravura");
        private static readonly Typeface BravuraTypeface = new(BravuraFamily, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

        private const string GlyphNoteheadWhole = "\uE0A2";
        private const string GlyphNoteheadHalf = "\uE0A3";
        private const string GlyphNoteheadBlack = "\uE0A4";
        private const string GlyphAugmentationDot = "\uE1E7";
        private const string GlyphAccidentalFlat = "\uE260";
        private const string GlyphAccidentalNatural = "\uE261";
        private const string GlyphAccidentalSharp = "\uE262";
        // Rests: consecutive codepoints from the whole rest.
        private const int GlyphRestBase = 0xE4E3;

        // (clef glyph, baseline staff position in half-space steps, diatonic index of the bottom line)
        private static (string glyph, int baselinePos, int bottomDiatonic) ClefSpec(ClefType clef) => clef switch
        {
            ClefType.TrebleG => ("", 2, 30),                 // G clef on line 2; bottom line E4
            ClefType.TrebleG_OctaveUp => ("", 2, 37),        // gClef8va
            ClefType.TrebleG_DoubleOctaveUp => ("", 2, 44),  // gClef15ma
            ClefType.TrebleG_OctaveDown => ("", 2, 23),      // gClef8vb
            ClefType.TrebleG_DoubleOctaveDown => ("", 2, 16),// gClef15mb
            ClefType.AltoC => ("", 4, 24),                   // C clef, middle line = C4; bottom F3
            ClefType.TenorC => ("", 6, 22),                  // C clef, line 4 = C4; bottom D3
            ClefType.SopranoC => ("", 0, 28),                // C clef, bottom line = C4
            ClefType.BaritoneF => ("", 4, 20),               // F clef, middle line = F3; bottom B2
            ClefType.BassF => ("", 6, 18),                   // F clef on line 4; bottom line G2
            ClefType.BassF_OctaveUp => ("", 6, 25),         // fClef8va; bottom line G3
            ClefType.BassF_OctaveDown => ("", 6, 11),       // fClef8vb; bottom line G1
            // Percussion has no pitch mapping; draw its clef and fall back to treble positions.
            ClefType.Percussion or ClefType.PercussionWithDrumMap => ("", 4, 30),
            _ => ("", 2, 30)
        };

        #endregion

        #region Layout state

        // The measure area is a fixed width in staff spaces; time maps onto it strictly
        // proportionally (position = time within the measure ÷ measure length × this width).
        private const double MeasureWidthInSpaces = 44.0;

        private IReadOnlyList<Measure>? _measures;
        private int _channelIndex;
        private ClefType? _metadataClef;
        private int _displayedMeasureIndex;

        private readonly List<StaffEventLayout> _records = new();
        private readonly List<Column> _columns = new();
        private readonly List<BeamQuad> _beams = new();
        private readonly List<IReadOnlyList<ulong>> _beamGroups = new();
        // Beat-level grid lines inside the measure: x position + level index (0 ⇒ 2nd metric
        // level below the barline, 1 ⇒ 3rd, 2 ⇒ 4th).
        private readonly List<(double X, int Level)> _beatLines = new();
        private double _contentWidth;
        private double _contentHeight;
        // Effective staff space the layout actually uses: the StaffSpace property refit to the
        // size the host gives (everything drawn is linear in this one number, so refitting it
        // scales clef, staff, glyphs, and content together).
        private double _layoutSp = 8.0;
        // Content width per unit of staff space (constant for a given clef); height is fixed.
        private double _contentWidthPerSp;
        private const double ContentHeightPerSp = 14.0;   // 4-space staff + 5 spaces pad each side
        private double _measureStartX;
        private double _measureWidth;
        private double _barlineX;
        private string _clefGlyph = "";
        private int _clefBaselinePos = 2;
        private double _clefX;

        // Vertical frame: 5 spaces of ledger/tie headroom above and below the 4-space staff.
        private double TopPad => 5 * _layoutSp;
        private double BottomLineY => TopPad + 4 * _layoutSp;
        private double PosToY(int halfSpacePos) => BottomLineY - halfSpacePos * (_layoutSp / 2.0);

        #endregion

        #region Layout pass

        private void Relayout()
        {
            RelayoutCore();
            InvalidateMeasure();
            InvalidateVisual();
        }

        // The layout pass proper, at the effective staff space. Deliberately does NOT invalidate
        // measure: the measure/arrange passes call it when the fitted staff space changes, and
        // invalidating measure from inside those would loop.
        private void RelayoutCore()
        {
            _records.Clear();
            _columns.Clear();
            _beatLines.Clear();
            _beams.Clear();
            _beamGroups.Clear();

            double sp = _layoutSp;
            _contentHeight = 4 * sp + 2 * TopPad;

            var measures = _measures;
            ResolvedClef = ResolveClef(measures, _channelIndex, _metadataClef);
            (_clefGlyph, _clefBaselinePos, _) = ClefSpec(ResolvedClef);
            int bottomDiatonic = ClefSpec(ResolvedClef).bottomDiatonic;

            _clefX = 0.8 * sp;
            double clefWidth = MeasureGlyph(_clefGlyph).Width;
            _measureStartX = _clefX + clefWidth + 2.0 * sp;
            _measureWidth = MeasureWidthInSpaces * sp;
            _barlineX = _measureStartX + _measureWidth;
            _contentWidth = _barlineX + 2 * sp;
            _contentWidthPerSp = _contentWidth / sp;

            if (measures == null || measures.Count == 0) return;

            int mi = Math.Clamp(_displayedMeasureIndex, 0, measures.Count - 1);
            _displayedMeasureIndex = mi;
            var measure = measures[mi];
            double measureDur = Math.Max(1.0, measure.Duration);
            double TimeToX(double t) => _measureStartX + _measureWidth * (t / measureDur);

            // Beat-level lines. Cumulative division walk: a position whose index is a multiple
            // of the level's own multiplier already belongs to a shallower level — skip it so
            // each line carries exactly one level's color.
            if (ShowBeatLevelLines)
            {
                var (m2, m3, m4) = BeatLevelDivisions(MeterLookup.Meter(measure, _channelIndex)?.Signature);
                Span<int> multipliers = stackalloc int[] { m2, m3, m4 };
                int divisions = 1;
                for (int level = 0; level < 3; level++)
                {
                    divisions *= multipliers[level];
                    for (int k = 1; k < divisions; k++)
                    {
                        if (k % multipliers[level] == 0) continue;
                        _beatLines.Add((_measureStartX + _measureWidth * k / divisions, level));
                    }
                }
            }

            double quarterChronons = (double)ChrononTime.GetNoteLength(4);
            double noteheadWidth = MeasureGlyph(GlyphNoteheadBlack).Width;

            var events = measure.GetChannelBar(_channelIndex)?.Events
                .SelectMany(e => IncludeChordTones && e is ZyChord c ? c.SoundingNotes().Cast<ChannelEvent>() : new[] { e })
                .Where(e => e is ZyNote or ZyRest)
                .OrderBy(e => e.StartTime)
                .ToList() ?? new List<ChannelEvent>();

            if (events.Count == 0)
            {
                // Empty measure: a whole rest centered in the measure area.
                var restRec = new StaffEventLayout
                {
                    Source = new ZyRest(0, (ulong)quarterChronons * 4, _channelIndex),
                    IsRest = true,
                    MeasureIndex = mi,
                    StaffPosition = 6,
                    Glyph = GlyphRestBase.ToGlyph()
                };
                var col = new Column
                {
                    MeasureIndex = mi,
                    X = _measureStartX + _measureWidth / 2 - MeasureGlyph(restRec.Glyph).Width / 2,
                    IsRest = true
                };
                PlaceRest(restRec, col);
                _columns.Add(col);
                _records.Add(restRec);
                return;
            }

            foreach (var group in events.GroupBy(e => e.StartTime).OrderBy(g => g.Key))
            {
                var first = group.First();
                var metric = MetricOf(first);
                double baseX = TimeToX(first.StartTime);

                var notes = group.OfType<ZyNote>().ToList();
                Column column;
                if (notes.Count == 0)
                {
                    var rest = (ZyRest)first;
                    var rec = new StaffEventLayout
                    {
                        Source = rest,
                        IsRest = true,
                        MeasureIndex = mi,
                        StaffPosition = metric.BaseNote == 1 ? 6 : 4,
                        Glyph = RestGlyph(metric.BaseNote)
                    };
                    column = new Column
                    {
                        MeasureIndex = mi,
                        X = baseX,
                        IsRest = true,
                        Dots = Math.Clamp(metric.Dots, 0, 3),
                        TupletDivisor = metric.TupletDivisor
                    };
                    PlaceRest(rec, column);
                    _records.Add(rec);
                }
                else
                {
                    column = LayoutNoteColumn(notes, metric, mi, baseX, bottomDiatonic, noteheadWidth);
                }

                column.StartTime = first.StartTime;
                column.Length = notes.Count > 0 ? (notes[0].MetricChronons ?? 0) : (first.MetricChronons ?? 0);
                _columns.Add(column);
            }

            if (BeamNotes)
                LayoutBeams(measure, noteheadWidth);
        }

        /// <summary>
        /// D499: the length of one beam group in <paramref name="measure"/> — one beat, or three
        /// beats (a dotted beat) when the meter is compound: an eighth-or-shorter beat unit and a
        /// beat count divisible by three. The percussion lane's rule (D84 amendment).
        /// </summary>
        internal static ulong BeamGroupChronons(TimeSignature? signature)
        {
            int beats = signature?.BeatsPerMeasure ?? 4;
            int unit = signature?.BeatUnit ?? 4;
            ulong beat = ChrononTime.CHRONONS_PER_WHOLE_NOTE / (ulong)Math.Max(1, unit);
            bool compound = unit >= 8 && beats % 3 == 0;
            return compound ? 3 * beat : beat;
        }

        /// <summary>
        /// D499: finds the runs of eighth-or-shorter note columns that share a beat (no rest
        /// between, the same tuplet standing), gives each run one stem direction — from the head
        /// furthest from the middle line — and one straight beam, its slope the first and last
        /// notes' step clamped to one staff space, every stem lengthened to meet it; then lays out
        /// the beams: the primary beam across the run, each further level across the columns that
        /// carry it, and a stub where one column alone carries it.
        /// </summary>
        private void LayoutBeams(Measure measure, double noteheadWidth)
        {
            ulong groupLength = BeamGroupChronons(MeterLookup.Meter(measure, _channelIndex)?.Signature);
            if (groupLength == 0) return;

            var runs = new List<List<Column>>();
            List<Column>? run = null;
            foreach (var col in _columns)
            {
                bool beamable = !col.IsRest && col.HasStem && col.FlagLevels > 0 && col.Length > 0
                                && col.StartTime / groupLength == (col.StartTime + col.Length - 1) / groupLength;
                if (beamable && run != null)
                {
                    var last = run[^1];
                    bool sameGroup = last.StartTime / groupLength == col.StartTime / groupLength;
                    bool sameTuplet = last.TupletDivisor == col.TupletDivisor;
                    bool touching = last.StartTime + last.Length == col.StartTime;
                    if (sameGroup && sameTuplet && touching) { run.Add(col); continue; }
                }
                if (run is { Count: > 1 }) runs.Add(run);
                run = beamable ? new List<Column> { col } : null;
            }
            if (run is { Count: > 1 }) runs.Add(run);

            double sp = _layoutSp;
            double stemThickness = 0.12 * sp;
            double beamThickness = 0.5 * sp;
            double beamStep = 0.75 * sp;
            const double MinStem = 3.0;    // spaces from the nearest head to the beam

            foreach (var group in runs)
            {
                // One direction for the run: the head furthest from the middle line decides.
                var furthest = group.SelectMany(c => c.Events).OrderByDescending(r => Math.Abs(r.StaffPosition - 4)).First();
                bool up = furthest.StaffPosition < 4;
                foreach (var col in group) SetStemDirection(col, up, noteheadWidth, stemThickness);

                // The head each stem starts from: the highest for an up stem, the lowest for down.
                double HeadY(Column c) => up ? c.Events[^1].BaselineY : c.Events[0].BaselineY;
                double x0 = group[0].StemX, x1 = group[^1].StemX;
                double span = Math.Max(1e-6, x1 - x0);
                double rise = Math.Clamp(HeadY(group[^1]) - HeadY(group[0]), -sp, sp);
                double slope = rise / span;

                // The beam stands at least MinStem spaces beyond every head of the run.
                double b = up ? double.PositiveInfinity : double.NegativeInfinity;
                foreach (var c in group)
                {
                    double need = up ? HeadY(c) - MinStem * sp : HeadY(c) + MinStem * sp;
                    double atStart = need - slope * (c.StemX - x0);
                    b = up ? Math.Min(b, atStart) : Math.Max(b, atStart);
                }
                double BeamY(double x) => b + slope * (x - x0);

                foreach (var c in group)
                {
                    c.Beamed = true;
                    if (up) c.StemTopY = BeamY(c.StemX);
                    else c.StemBottomY = BeamY(c.StemX);
                }

                // Beam quads: level 0 across the run; deeper levels across the columns carrying
                // them, a lone column getting a stub toward its neighbour.
                int maxLevel = group.Max(c => c.FlagLevels);
                double half = stemThickness / 2;
                for (int level = 0; level < maxLevel; level++)
                {
                    double offset = level * beamStep;
                    for (int i = 0; i < group.Count; )
                    {
                        if (group[i].FlagLevels <= level) { i++; continue; }
                        int j = i;
                        while (j + 1 < group.Count && group[j + 1].FlagLevels > level) j++;
                        double xa, xb;
                        if (j > i)
                        {
                            xa = group[i].StemX - half;
                            xb = group[j].StemX + half;
                        }
                        else
                        {
                            // A lone column's stub points into the group: right from the first
                            // column, left from any other (the sixteenth after a dotted eighth).
                            double stub = Math.Min(1.0 * sp, span / Math.Max(1, group.Count - 1) / 2);
                            bool toRight = i == 0;
                            xa = toRight ? group[i].StemX - half : group[i].StemX - stub;
                            xb = toRight ? group[i].StemX + stub : group[i].StemX + half;
                        }
                        double ya = BeamY(xa), yb = BeamY(xb);
                        if (up)
                            _beams.Add(new BeamQuad(new Point(xa, ya + offset), new Point(xb, yb + offset),
                                                    new Point(xb, yb + offset + beamThickness), new Point(xa, ya + offset + beamThickness)));
                        else
                            _beams.Add(new BeamQuad(new Point(xa, ya - offset - beamThickness), new Point(xb, yb - offset - beamThickness),
                                                    new Point(xb, yb - offset), new Point(xa, ya - offset)));
                        i = j + 1;
                    }
                }
                _beamGroups.Add(group.Select(c => c.StartTime).ToList());
            }
        }

        /// <summary>Sets a column's stem direction after layout: its stem's side and any head set across it.</summary>
        private void SetStemDirection(Column col, bool up, double noteheadWidth, double stemThickness)
        {
            if (col.StemUp == up) return;
            col.StemUp = up;
            double sp = _layoutSp;
            foreach (var rec in col.Events)
            {
                if (!rec.OffsetSide) continue;
                rec.X = col.X + (up ? noteheadWidth : -noteheadWidth);
                rec.Bounds = new Rect(rec.X, rec.BaselineY - 0.5 * sp, noteheadWidth, sp);
            }
            double lowY = col.Events[0].BaselineY;
            double highY = col.Events[^1].BaselineY;
            if (up)
            {
                col.StemX = col.X + noteheadWidth - stemThickness / 2;
                col.StemBottomY = lowY - 0.15 * sp;
                col.StemTopY = highY - 3.5 * sp;
            }
            else
            {
                col.StemX = col.X + stemThickness / 2;
                col.StemTopY = highY + 0.15 * sp;
                col.StemBottomY = lowY + 3.5 * sp;
            }
        }

        /// <summary>
        /// Metric-level multipliers below the barline: how the 2nd, 3rd, and 4th levels each
        /// divide the level above. 4/4 and 2/4 halve throughout; compound meters split into
        /// dotted beats, then thirds (the eighths), then halves; other meters split into their
        /// beat count first, then halve. (User-approved rule, 2026-07-17.)
        /// </summary>
        private static (int m2, int m3, int m4) BeatLevelDivisions(TimeSignature? sig)
        {
            int beats = sig?.BeatsPerMeasure ?? 4;
            int unit = sig?.BeatUnit ?? 4;
            if (beats is 4 or 2) return (2, 2, 2);
            if (beats > 3 && beats % 3 == 0 && unit == 8) return (beats / 3, 3, 2);   // 6/8, 9/8, 12/8
            if (beats == 3) return (3, 2, 2);
            return (beats, 2, 2);                                                     // 5/x, 7/x, …
        }

        /// <summary>Lays out one struck-together note group at its proportional x: staff
        /// positions, cluster offsets, leading accidentals, shared stem, bar levels, dots.</summary>
        private Column LayoutNoteColumn(List<ZyNote> notes, MetricLength metric, int measureIndex,
                                        double baseX, int bottomDiatonic, double noteheadWidth)
        {
            double sp = _layoutSp;
            var col = new Column
            {
                MeasureIndex = measureIndex,
                X = baseX,
                Dots = Math.Clamp(metric.Dots, 0, 3),
                TupletDivisor = metric.TupletDivisor
            };

            string headGlyph = metric.BaseNote switch
            {
                1 => GlyphNoteheadWhole,
                2 => GlyphNoteheadHalf,
                _ => GlyphNoteheadBlack
            };
            col.HasStem = metric.BaseNote >= 2;
            if (metric.BaseNote >= 8)
                col.FlagLevels = (int)Math.Round(Math.Log2(metric.BaseNote)) - 2;

            foreach (var zn in notes)
            {
                var (letterDiatonic, accGlyph) = SpellNote(zn);
                var rec = new StaffEventLayout
                {
                    Source = zn,
                    MeasureIndex = measureIndex,
                    StaffPosition = letterDiatonic - bottomDiatonic,
                    Glyph = headGlyph,
                    AccidentalGlyph = accGlyph,
                    Midi = zn.MidiNoteNum,
                    Tie = zn.Tie
                };
                col.Events.Add(rec);
            }
            col.Events.Sort((a, b) => a.StaffPosition.CompareTo(b.StaffPosition));

            // Stem direction from the column's mean position relative to the middle line (pos 4).
            double meanPos = col.Events.Average(r => (double)r.StaffPosition);
            col.StemUp = meanPos < 4;

            // Cluster rule: a head a second (or unison) from its already-placed neighbor moves to
            // the other side of the stem; never two offset heads in a row.
            for (int i = 1; i < col.Events.Count; i++)
            {
                if (col.Events[i].StaffPosition - col.Events[i - 1].StaffPosition <= 1 && !col.Events[i - 1].OffsetSide)
                    col.Events[i].OffsetSide = true;
            }

            // Accidentals sit immediately left of the notehead (the head keeps its exact
            // proportional time position).
            double accidentalX = baseX - MeasureGlyph(GlyphAccidentalFlat).Width - 0.25 * sp;

            foreach (var rec in col.Events)
            {
                rec.BaselineY = PosToY(rec.StaffPosition);
                double headX = col.X;
                if (rec.OffsetSide)
                    headX += col.StemUp ? noteheadWidth : -noteheadWidth;
                rec.X = headX;
                rec.Bounds = new Rect(headX, rec.BaselineY - 0.5 * sp, noteheadWidth, sp);
                if (rec.AccidentalGlyph != null)
                    rec.AccidentalX = accidentalX;
                _records.Add(rec);
            }

            if (col.HasStem)
            {
                double stemThickness = 0.12 * sp;
                double middleY = PosToY(4);
                double lowY = col.Events[0].BaselineY;                    // lowest head (largest y)
                double highY = col.Events[^1].BaselineY;                  // highest head (smallest y)
                if (col.StemUp)
                {
                    col.StemX = col.X + noteheadWidth - stemThickness / 2;
                    col.StemBottomY = lowY - 0.15 * sp;
                    col.StemTopY = Math.Min(highY - 3.5 * sp, middleY);   // reach at least the middle line
                }
                else
                {
                    col.StemX = col.X + stemThickness / 2;
                    col.StemTopY = highY + 0.15 * sp;
                    col.StemBottomY = Math.Max(lowY + 3.5 * sp, middleY);
                }
            }

            return col;
        }

        private void PlaceRest(StaffEventLayout rec, Column col)
        {
            rec.BaselineY = PosToY(rec.StaffPosition);
            rec.X = col.X;
            var size = MeasureGlyph(rec.Glyph);
            rec.Bounds = new Rect(col.X, rec.BaselineY - 1.5 * _layoutSp, size.Width, 3 * _layoutSp);
            col.Events.Add(rec);
        }

        /// <summary>Authored notation value when present, else the chronon length classified, else a quarter.</summary>
        private static MetricLength MetricOf(ChannelEvent e)
        {
            MetricLength? metric = e switch
            {
                ZyNote zn => zn.WrittenValue,
                ZyRest zr => zr.WrittenValue,
                _ => null
            };
            if (metric != null) return metric;
            if (e.MetricChronons is ulong c && c > 0) return ChrononTime.ToMetricLength(c);
            return MetricLength.Quarter;
        }

        private static string RestGlyph(int baseNote)
        {
            int idx = baseNote switch { 1 => 0, 2 => 1, 4 => 2, 8 => 3, 16 => 4, 32 => 5, 64 => 6, 128 => 7, 256 => 8, _ => 2 };
            return (GlyphRestBase + idx).ToGlyph();
        }

        /// <summary>
        /// Note spelling → (absolute diatonic index octave*7 + letter, accidental glyph or null).
        /// Uses the app's own tables: flat names by default, sharp names only when the note is
        /// explicitly spelled Sharp (see ZyNote.GetNoteName). Double accidentals fall back to
        /// their single form — the current repertoire never produces them.
        /// </summary>
        private static (int diatonic, string? accidentalGlyph) SpellNote(ZyNote zn)
        {
            // Letter index per pitch class (C=0 D=1 E=2 F=3 G=4 A=5 B=6).
            ReadOnlySpan<int> sharpLetters = stackalloc int[] { 0, 0, 1, 1, 2, 3, 3, 4, 4, 5, 5, 6 };
            ReadOnlySpan<int> flatLetters = stackalloc int[] { 0, 1, 1, 2, 2, 3, 4, 4, 5, 5, 6, 6 };

            int pc = zn.MidiNoteNum % 12;
            int octave = zn.MidiNoteNum / 12 - 1;
            bool black = pc is 1 or 3 or 6 or 8 or 10;
            bool sharpSpelling = zn.Accidental is Accidental.Sharp or Accidental.DoubleSharp;

            int letter = sharpSpelling ? sharpLetters[pc] : flatLetters[pc];
            string? glyph = black ? (sharpSpelling ? GlyphAccidentalSharp : GlyphAccidentalFlat)
                          : zn.Accidental == Accidental.Natural && zn.IsSpellingManual ? GlyphAccidentalNatural
                          : null;
            return (octave * 7 + letter, glyph);
        }

        private static ClefType ResolveClef(IReadOnlyList<Measure>? measures, int channelIndex, ClefType? metadataClef)
        {
            if (measures != null)
            {
                // Earliest inline clef marker on the channel wins (later changes: a follow-up).
                ZyClef? marker = null;
                foreach (var m in measures)
                {
                    var found = m.GetChannelBar(channelIndex)?.Events.OfType<ZyClef>()
                        .OrderBy(c => c.StartTime).FirstOrDefault();
                    if (found != null) { marker = found; break; }
                }
                if (marker != null) return marker.Clef;
            }

            if (metadataClef.HasValue) return metadataClef.Value;

            // Register rule shared with CompositionToAlphaTab: average below A3 ⇒ bass.
            long sum = 0; int n = 0;
            if (measures != null)
                foreach (var m in measures)
                {
                    var cb = m.GetChannelBar(channelIndex);
                    if (cb == null) continue;
                    foreach (var e in cb.Events)
                        if (e is ZyNote zn) { sum += zn.MidiNoteNum; n++; }
                }
            if (n == 0) return ClefType.TrebleG;
            return (double)sum / n < 57 ? ClefType.BassF : ClefType.TrebleG;
        }

        #endregion

        #region Input — wheel paging

        /// <summary>Mouse wheel pages measure by measure: wheel toward you = next measure.</summary>
        protected override void OnMouseWheel(MouseWheelEventArgs e)
        {
            if (e.Delta < 0) DisplayedMeasureIndex += 1;
            else if (e.Delta > 0) DisplayedMeasureIndex -= 1;
            e.Handled = true;
        }

        #endregion

        #region Render pass

        /// <summary>
        /// Fit-to-size sizing: every drawn length is linear in the staff space, so the effective
        /// staff space is the largest that lets the whole drawing (clef + one measure + barline,
        /// 14 spaces tall) fit the size the host offers. An unbounded host uses the StaffSpace
        /// property directly.
        /// </summary>
        protected override Size MeasureOverride(Size availableSize)
        {
            if (_contentWidthPerSp <= 0) RelayoutCore();
            ApplyFittedSp(FitSp(availableSize));
            return new Size(_contentWidth, _contentHeight);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            ApplyFittedSp(FitSp(finalSize));
            return finalSize;
        }

        private double FitSp(Size box)
        {
            double byWidth = double.IsInfinity(box.Width) ? double.PositiveInfinity : box.Width / _contentWidthPerSp;
            double byHeight = double.IsInfinity(box.Height) ? double.PositiveInfinity : box.Height / ContentHeightPerSp;
            double sp = Math.Min(byWidth, byHeight);
            if (double.IsInfinity(sp)) sp = StaffSpace;
            return Math.Clamp(sp, 2.0, 200.0);
        }

        private void ApplyFittedSp(double sp)
        {
            if (Math.Abs(sp - _layoutSp) < 0.005 * sp) return;
            _layoutSp = sp;
            RelayoutCore();
            InvalidateVisual();
        }

        // Beat-level line colors: the Meter Accent editor's 9-level accent palette, matched by
        // level — the barline/downbeat is accent level 8, so the 2nd/3rd/4th metric levels below
        // it carry that palette's levels 7/6/5 (see MeterAccentDialog.AccentColors).
        private static readonly SolidColorBrush[] BeatLevelBrushes =
        {
            new(Color.FromRgb(0xFF, 0x6B, 0x21)),   // 2nd level — accent level 7, orange
            new(Color.FromRgb(0xF8, 0xFF, 0x1F)),   // 3rd level — accent level 6, yellow
            new(Color.FromRgb(0xAA, 0xFF, 0x00))    // 4th level — accent level 5, yellow-green
        };

        static VoiceStaffControl()
        {
            foreach (var b in BeatLevelBrushes) b.Freeze();
        }

        protected override void OnRender(DrawingContext dc)
        {
            double sp = _layoutSp;
            double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            var ink = NotationBrush;
            var staffBrush = StaffLineBrush;

            // Transparent ground rectangle so the whole control area is hit-testable (the
            // wheel must page regardless of where the pointer sits over the staff).
            dc.DrawRectangle(Brushes.Transparent, null,
                new Rect(0, 0, Math.Max(_contentWidth, ActualWidth), Math.Max(_contentHeight, ActualHeight)));

            var staffPen = new Pen(staffBrush, 0.13 * sp);
            var ledgerPen = new Pen(staffBrush, 0.16 * sp);
            var stemPen = new Pen(ink, 0.12 * sp);
            var barlinePen = new Pen(ink, 0.16 * sp);
            var tiePen = new Pen(ink, 0.16 * sp) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            Pen[] beatPens =
            {
                new(BeatLevelBrushes[0], 0.14 * sp),
                new(BeatLevelBrushes[1], 0.12 * sp),
                new(BeatLevelBrushes[2], 0.10 * sp)
            };

            // Crisp staff lines, barline, and beat-level lines.
            var guidelines = new GuidelineSet();
            for (int line = 0; line <= 8; line += 2)
                guidelines.GuidelinesY.Add(PosToY(line) + staffPen.Thickness / 2);
            guidelines.GuidelinesX.Add(_barlineX + barlinePen.Thickness / 2);
            foreach (var (bx, level) in _beatLines)
                guidelines.GuidelinesX.Add(bx + beatPens[level].Thickness / 2);
            dc.PushGuidelineSet(guidelines);

            // Beat grid first, so the notation draws over it.
            foreach (var (bx, level) in _beatLines)
                dc.DrawLine(beatPens[level], new Point(bx, PosToY(8)), new Point(bx, PosToY(0)));

            for (int line = 0; line <= 8; line += 2)
            {
                double y = PosToY(line);
                dc.DrawLine(staffPen, new Point(0, y), new Point(_barlineX, y));
            }
            dc.DrawLine(barlinePen, new Point(_barlineX, PosToY(8)), new Point(_barlineX, PosToY(0)));
            dc.Pop();

            DrawGlyph(dc, _clefGlyph, _clefX, PosToY(_clefBaselinePos), ink, pixelsPerDip);

            double noteheadWidth = MeasureGlyph(GlyphNoteheadBlack).Width;

            foreach (var col in _columns)
            {
                foreach (var rec in col.Events)
                {
                    if (rec.IsRest)
                    {
                        DrawGlyph(dc, rec.Glyph, rec.X, rec.BaselineY, ink, pixelsPerDip);
                    }
                    else
                    {
                        // Ledger lines under/over the head (lines only: even positions).
                        if (rec.StaffPosition < -1 || rec.StaffPosition > 9)
                        {
                            double ext = 0.4 * sp;
                            int from = rec.StaffPosition < 0 ? -2 : 10;
                            int step = rec.StaffPosition < 0 ? -2 : 2;
                            for (int p = from; rec.StaffPosition < 0 ? p >= rec.StaffPosition : p <= rec.StaffPosition; p += step)
                            {
                                double ly = PosToY(p);
                                dc.DrawLine(ledgerPen, new Point(rec.X - ext, ly), new Point(rec.X + noteheadWidth + ext, ly));
                            }
                        }

                        if (rec.AccidentalGlyph != null)
                            DrawGlyph(dc, rec.AccidentalGlyph, rec.AccidentalX, rec.BaselineY, ink, pixelsPerDip);

                        DrawGlyph(dc, rec.Glyph, rec.X, rec.BaselineY, ink, pixelsPerDip);

                        // Augmentation dots: right of the head, lifted into the space when on a line.
                        for (int d = 0; d < col.Dots; d++)
                        {
                            double dy = rec.StaffPosition % 2 == 0 ? rec.BaselineY - sp / 2 : rec.BaselineY;
                            double dx = rec.X + noteheadWidth + (0.45 + d * 0.55) * sp;
                            DrawGlyph(dc, GlyphAugmentationDot, dx, dy, ink, pixelsPerDip);
                        }
                    }
                }

                if (col.HasStem && !col.IsRest)
                {
                    dc.DrawLine(stemPen, new Point(col.StemX, col.StemTopY), new Point(col.StemX, col.StemBottomY));

                    // Duration bars in place of font flags (user ruling: no flag glyphs while
                    // there is no beaming): one short filled bar per flag level, projecting
                    // right of the stem — at the stem top for up-stems, stem bottom for
                    // down-stems, stepping inward toward the notehead.
                    if (col.FlagLevels > 0 && !col.Beamed)
                    {
                        double barLength = 0.91 * sp;
                        double barThickness = 0.45 * sp;
                        double barStep = 0.85 * sp;
                        double barX = col.StemX - stemPen.Thickness / 2;
                        for (int b = 0; b < col.FlagLevels; b++)
                        {
                            double topY = col.StemUp
                                ? col.StemTopY + b * barStep
                                : col.StemBottomY - barThickness - b * barStep;
                            dc.DrawRectangle(ink, null, new Rect(barX, topY, barLength, barThickness));
                        }
                    }
                }

                if (col.TupletDivisor > 1)
                {
                    var digit = new FormattedText(col.TupletDivisor.ToString(), CultureInfo.InvariantCulture,
                        FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI"), FontStyles.Italic, FontWeights.SemiBold, FontStretches.Normal),
                        1.2 * sp, ink, pixelsPerDip);
                    double topY = col.IsRest
                        ? PosToY(8) - sp
                        : Math.Min(col.HasStem && col.StemUp ? col.StemTopY : col.Events[^1].BaselineY - sp, PosToY(8)) - 0.6 * sp;
                    dc.DrawText(digit, new Point(col.X + noteheadWidth / 2 - digit.Width / 2, topY - digit.Height));
                }
            }

            // D499: beams, as filled quadrilaterals between the stems they join.
            foreach (var beam in _beams)
            {
                var geo = new StreamGeometry();
                using (var ctx = geo.Open())
                {
                    ctx.BeginFigure(beam.A, true, true);
                    ctx.LineTo(beam.B, true, false);
                    ctx.LineTo(beam.C, true, false);
                    ctx.LineTo(beam.D, true, false);
                }
                geo.Freeze();
                dc.DrawGeometry(ink, null, geo);
            }

            DrawTies(dc, tiePen, noteheadWidth);
        }

        /// <summary>
        /// Ties: a record carrying TieFlags.Right arcs to the next same-pitch record carrying
        /// TieFlags.Left, on the notehead side opposite the stem. A tie whose partner lies in a
        /// measure not on display is drawn as a short arc running toward the display edge —
        /// the standard convention for a tie crossing a system break.
        /// </summary>
        private void DrawTies(DrawingContext dc, Pen tiePen, double noteheadWidth)
        {
            double sp = _layoutSp;
            for (int ci = 0; ci < _columns.Count; ci++)
            {
                var col = _columns[ci];
                double dir = col.HasStem ? (col.StemUp ? 1 : -1) : 1;   // below for up-stems, above for down-stems

                foreach (var rec in col.Events)
                {
                    if (rec.IsRest) continue;

                    // Outgoing half of a tie.
                    if ((rec.Tie & TieFlags.Right) != 0)
                    {
                        StaffEventLayout? target = null;
                        for (int cj = ci + 1; cj < _columns.Count && cj <= ci + 2 && target == null; cj++)
                            target = _columns[cj].Events.FirstOrDefault(r => !r.IsRest && r.Midi == rec.Midi && (r.Tie & TieFlags.Left) != 0);

                        double x0 = rec.X + noteheadWidth + 0.15 * sp;
                        double x1 = target?.X - 0.15 * sp ?? x0 + 1.7 * sp;   // partner off-display: stub toward the edge
                        if (x1 <= x0) x1 = x0 + 0.5 * sp;
                        DrawTieArc(dc, tiePen, x0, x1, rec.BaselineY + dir * 0.7 * sp, dir, sp);
                    }

                    // Incoming half whose origin lies in the previous (undisplayed) measure.
                    if ((rec.Tie & TieFlags.Left) != 0)
                    {
                        bool originDisplayed = false;
                        for (int cj = ci - 1; cj >= 0 && cj >= ci - 2 && !originDisplayed; cj--)
                            originDisplayed = _columns[cj].Events.Any(r => !r.IsRest && r.Midi == rec.Midi && (r.Tie & TieFlags.Right) != 0);
                        if (!originDisplayed)
                        {
                            double x1 = rec.X - 0.15 * sp;
                            DrawTieArc(dc, tiePen, x1 - 1.7 * sp, x1, rec.BaselineY + dir * 0.7 * sp, dir, sp);
                        }
                    }
                }
            }
        }

        private static void DrawTieArc(DrawingContext dc, Pen tiePen, double x0, double x1, double y, double dir, double sp)
        {
            var geo = new StreamGeometry();
            using (var ctx = geo.Open())
            {
                ctx.BeginFigure(new Point(x0, y), false, false);
                ctx.QuadraticBezierTo(new Point((x0 + x1) / 2, y + dir * 0.9 * sp), new Point(x1, y), true, false);
            }
            geo.Freeze();
            dc.DrawGeometry(null, tiePen, geo);
        }

        private void DrawGlyph(DrawingContext dc, string glyph, double x, double baselineY, Brush brush, double pixelsPerDip)
        {
            var ft = new FormattedText(glyph, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                BravuraTypeface, 4 * _layoutSp, brush, pixelsPerDip);
            dc.DrawText(ft, new Point(x, baselineY - ft.Baseline));
        }

        private Size MeasureGlyph(string glyph)
        {
            var ft = new FormattedText(glyph, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                BravuraTypeface, 4 * _layoutSp, Brushes.Black, 1.0);
            return new Size(ft.WidthIncludingTrailingWhitespace, ft.Height);
        }

        #endregion
    }

    internal static class GlyphCodepointExtensions
    {
        /// <summary>Codepoint (BMP) → its one-character glyph string.</summary>
        public static string ToGlyph(this int codepoint) => ((char)codepoint).ToString();
    }
}
