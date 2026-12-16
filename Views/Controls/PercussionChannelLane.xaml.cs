using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Zylafaun.Models;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// How the percussion channel is read, and so how the lane draws it.
    /// </summary>
    public enum PercussionLaneDisplayMode
    {
        /// <summary>
        /// Every row is a pitch. Each row carries its own note number, which a drum
        /// map turns into an instrument, and the rows are drawn one above another as
        /// separate note lanes. This is the lane's initial reading.
        /// </summary>
        DrumMap,

        /// <summary>
        /// The resultant alone, written on a percussion staff of one single line
        /// with a vertical line at each barline. No instrument is named and no pitch
        /// is meant — the line carries rhythm only.
        /// </summary>
        IndefinitePercussionLine
    }

    /// <summary>
    /// One display row of the percussion channel lane: an instrument slot (the
    /// number a note's <c>MidiNoteNum</c> will carry on a drum-map channel —
    /// General MIDI drum numbering), the instrument name (carried in the row's
    /// tooltip above the lanes), and whether the instrument <see cref="Sustains"/>.
    /// A sustaining instrument (claves, triangle) has real playing duration, so its
    /// attacks draw as diamond heads with a length bar; a single-strike instrument
    /// (wood block and the like) draws as an X with no bar.
    /// <para><see cref="IsResultant"/> marks the row carrying the combined pattern —
    /// the one the Indefinite Percussion Line writes on its single line. At most one
    /// row should set it; with none set, the last row is taken as the resultant.</para>
    /// </summary>
    public sealed record PercussionLaneRow(int Slot, string Label, bool Sustains, bool IsResultant = false);

    /// <summary>
    /// One display note of the percussion channel lane. Deliberately mirrors the
    /// channel-event essentials so wiring is a one-line map per note:
    /// <c>ZyNote.MidiNoteNum → Slot</c>, <c>StartTime → StartChronons</c>,
    /// <c>MetricChronons → DurationChronons</c>, <c>Velocity → Velocity</c> (0–127).
    /// </summary>
    public sealed record PercussionLaneNote(int Slot, ulong StartChronons, ulong DurationChronons, int Velocity);

    /// <summary>
    /// Carries a row's new drum-map pitch: which row (by index in the list handed to
    /// <see cref="PercussionChannelLane.Render"/>) and the MIDI note number its chosen
    /// chromatic pitch and octave name together.
    /// </summary>
    public sealed class PercussionRowNoteChangedEventArgs : EventArgs
    {
        public PercussionRowNoteChangedEventArgs(int rowIndex, int midiNote)
        {
            RowIndex = rowIndex;
            MidiNote = midiNote;
        }

        public int RowIndex { get; }
        public int MidiNote { get; }
    }

    /// <summary>
    /// Piano-roll-style lane view of a percussion channel (indefinite pitch):
    /// one row per instrument slot, numbered in the left gutter, with a numbered
    /// legend above the lanes naming each instrument. A sustaining instrument's
    /// attacks draw as diamond heads with a length bar; a single-strike instrument's
    /// draw as X heads with no bar. Velocity is colored on the same 9-level palette
    /// the accent bars use. That coloring belongs to the Drum Map reading alone —
    /// the Indefinite Percussion Line is written in plain ink, in real notation, and
    /// says how long an event is by its note value rather than by a color or a bar.
    /// <para>The measures WRAP: each stacked <em>Measure Lane</em> (a system) holds
    /// up to <see cref="MaxSlotsPerLane"/> measures across the control's width; when
    /// the piece has more measures than fit — or a measure is dense enough to want
    /// extra room — the overflow spills onto a fresh Measure Lane below and the
    /// measures redistribute. This is the engraver's system break.</para>
    /// <para>UNWIRED: a pure display surface. It knows nothing of channels,
    /// compositions, or generators — callers hand it rows and notes through
    /// <see cref="Render"/>. On wiring day an adapter converts real channel
    /// events to <see cref="PercussionLaneNote"/>s; nothing here changes.</para>
    /// </summary>
    public partial class PercussionChannelLane : UserControl
    {
        // ── Visual tuning constants (graphics only; fonts kept as they were) ──
        private const double RowHeight = 19.0;
        private const double GutterWidth = 30.0;         // just the lane number now
        private const double MeasureNumberStrip = 13.0;  // measure numbers atop each lane
        private const double LaneVGap = 16.0;            // gap between stacked Measure Lanes
        private const double SidePad = 8.0;
        private const double BottomPad = 6.0;
        private const double DiamondHalf = 3.0;          // notehead half-diagonal
        private const double XHalf = 3.0;                // single-strike X half-extent
        private const double XStroke = 1.5;
        private const double TailHeight = 3.0;           // duration length bar
        private const double TailYOffset = 3.0;          // length bar sits below head center

        // Wrapping: a Measure Lane holds this many measure "slots". A normal measure
        // costs one slot; a dense measure costs two (rendered double width, so its
        // packed events get room). DRAFT heuristic — a measure is dense when it holds
        // more than PackedOnsetThreshold notes — pending the user's tuning.
        private const int MaxSlotsPerLane = 4;
        private const int PackedOnsetThreshold = 8;

        private const double FallbackTimeWidth = 720.0;  // width used before first layout

        // ── Indefinite Percussion Line ──
        // A percussion staff of ONE single line, written in real notation with the
        // shipped SMuFL font. Measured in staff spaces, the way engraving is: the line
        // needs room above it for stems and flags, and a little below for the noteheads
        // and their dots. DRAFT constants pending the user's tuning.
        // The staff space is the notation's size unit — the em is four of them (see
        // DrawLineEvent) — so reducing it reduces the notation font. His order
        // 2026-08-28: reduce it, and give the height that frees to the space BELOW the
        // line, where the accent underlines are now drawn.
        private const double LineStaffSpaceBeforeReduction = 7.0;
        private const double LineNotationScale = 0.75;
        private const double LineStaffSpace = LineStaffSpaceBeforeReduction * LineNotationScale;

        private const double LineSpacesAboveLine = 5.0;  // stem (3.5) plus the flag's overhang
        private const double LineSpacesBelowLine = 1.5;  // notehead half-height plus a dot

        // The staff block keeps exactly the height it had, so nothing else in the lane
        // moves: the height is still measured at the pre-reduction staff space.
        private const double LineStaffHeight =
            (LineSpacesAboveLine + LineSpacesBelowLine) * LineStaffSpaceBeforeReduction;

        // The ascent the smaller notation no longer needs above the line. The line is
        // moved UP by exactly this much, so those pixels are added to the space below
        // the line rather than lost — and the stems' overhang into the measure-number
        // strip above stays exactly what it was.
        private const double LineFreedAscent =
            LineSpacesAboveLine * (LineStaffSpaceBeforeReduction - LineStaffSpace);
        private const double LineStrokeThickness = 1.0;
        private const double LineBarlineHalfSpaces = 1.5; // barline reach each side of the line
        private const double LineStemSpaces = 3.5;        // standard stem length
        private const double LineStemThickness = 1.0;
        private const double LineBeamSpaces = 0.5;        // beam thickness
        private const double LineBeamGapSpaces = 0.25;    // gap between stacked beams
        private const double LineBeamStubSpaces = 1.0;    // length of a partial beam

        // The clear space demanded between the ink of one written note and the head of
        // the next (his report 2026-08-30: short values close together "become
        // unreadable ... it will need to be expanded so that notes and dots don't
        // overlap"). A measure is WIDENED until every adjacent pair of its notes clears
        // this, up to a whole system; below a whole system the notation is exact, at a
        // whole system it is as wide as the lane can make it. Measured at the shipped
        // font: an X notehead is 6.09px wide and a dotted note's ink reaches 7.98px
        // right of its attack, so at the old fixed width consecutive sixty-fourths
        // (6.08px apart) drew one on top of another.
        private const double LineNoteAirSpaces = 0.5;
        // The measure numbers sit in this strip above the staff. It has to clear the
        // stems, which reach LineStemSpaces above the line — at 13 the stem tops ran
        // up into the numbers, which is what he saw.
        private const double LineMeasureNumberStrip = 22.0;

        // One ink for the whole staff — NO coloring on the line (his ruling). The line
        // is straight and plain and every mark on it is the same color, so the notation
        // alone says how long an event is; velocity coloring belongs to the Drum Map.
        private static readonly Brush StaffLineBrush = Frozen("#FFBBBBBB");
        private static readonly Brush StaffInkBrush = Frozen("#FFE6E6E6");

        // The shipped SMuFL font, reached by file URI rather than a pack URI so it also
        // resolves in an offscreen render harness — the pattern GrandStaffChordControl
        // and SeriesStaffLaneControl already use.
        private static readonly FontFamily BravuraFamily =
            new(new Uri(AppContext.BaseDirectory), "./Resources/Fonts/#Bravura");
        private static readonly Typeface BravuraTypeface =
            new(BravuraFamily, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

        // SMuFL noteheads and flags. The X notehead carries its own black / half /
        // whole / double-whole variants, and the font draws the longer values larger —
        // which is exactly what makes a whole note a bigger X carrying no stem.
        private const string GlyphNoteheadXBlack = "\uE0A9";
        private const string GlyphNoteheadXHalf = "\uE0A8";
        private const string GlyphNoteheadXWhole = "\uE0A7";
        private const string GlyphNoteheadXDoubleWhole = "\uE0A6";
        private const string GlyphFlag8thUp = "\uE240";
        private const string GlyphFlag16thUp = "\uE242";
        private const string GlyphFlag32ndUp = "\uE244";
        private const string GlyphFlag64thUp = "\uE246";
        private const string GlyphAugmentationDot = "\uE1E7";

        /// <summary>
        /// The shortest value the Indefinite Percussion Line can write: a sixty-fourth,
        /// the shortest the Rhythm Studio's keypad can write. Public because a caller
        /// that makes rhythms for this lane must not make an event shorter than the
        /// notation can express \u2014 the Rhythm Studio reads it to bound a drag on its
        /// rhythm map (D270).
        /// </summary>
        public const int ShortestWrittenDenominator = 64;

        // ── Drum-map row keys ──
        // The twelve chromatic pitches, sharp-spelled, and the octave range MIDI note
        // numbers 0–127 cover: note = (octave + 1) × 12 + pitch class, so C-1 is note 0
        // and G9 is note 127. Each row's pair is a CONCATENATION (ruling D87): the pitch
        // in a LeftEndDropList, the octave in a RightEndDropList, touching, so the two
        // read as one black rectangle under a single outline. The widths are the ones
        // the pair carried as chevron combos — they clear their longest text with room
        // to spare now that no chevron takes any of it.
        private static readonly string[] ChromaticPitchNames =
            { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };
        private const int LowestOctave = -1;
        private const int HighestOctave = 9;
        private const double PitchClassWidth = 58.0;
        private const double OctaveWidth = 54.0;
        private const double KeyComboHeight = 22.0;

        private const double TailOpacity = 0.5;
        private const double GutterNumberFontSize = 12.0;
        private const double LegendNumberFontSize = 12.0;
        private const double LegendNameFontSize = 12.0;
        private const double MeasureNumberFontSize = 10.0;

        private static readonly Brush LegendNumberBrush = Frozen("#FF1DDDE0");
        private static readonly Brush GutterNumberBrush = Frozen("#FF1DDDE0");

        private static readonly Brush RowBandEven = Frozen("#FF232327");
        private static readonly Brush RowBandOdd = Frozen("#FF1B1B1F");
        private static readonly Brush GutterBrush = Frozen("#FF17171A");
        private static readonly Brush RowSeparatorBrush = Frozen("#FF2E2E33");
        private static readonly Brush BeatLineBrush = Frozen("#FF33333A");
        private static readonly Brush BarlineBrush = Frozen("#FF60606A");
        private static readonly Brush LabelBrush = Frozen("#FFCCCCCC");
        private static readonly Brush MeasureNumberBrush = Frozen("#FFAAAAAA");
        private static readonly Brush HeadStrokeBrush = Frozen("#66000000");

        // Same 9-level palette as the accent bars / percussion line (level 0 unused).
        private static readonly Brush[] LevelBrushes =
        {
            Frozen("#FF000000"), Frozen("#FF7805AD"), Frozen("#FF007CCF"),
            Frozen("#FF02B59A"), Frozen("#FF02BA1B"), Frozen("#FFAAFF00"),
            Frozen("#FFF8FF1F"), Frozen("#FFFF6B21"), Frozen("#FFFF0A43")
        };

        private static Brush Frozen(string color)
        {
            var brush = (Brush)new BrushConverter().ConvertFromString(color)!;
            brush.Freeze();
            return brush;
        }

        // Cached last inputs so a width change (drawer/window resize) reflows the
        // measures across lanes. Reflow keys on width only, to avoid a height-driven
        // render loop (Render sets the canvas height).
        private TimeSignature _lastSignature;
        private int _lastBarCount;
        private IReadOnlyList<PercussionLaneRow>? _lastRows;
        private IReadOnlyList<PercussionLaneNote>? _lastNotes;

        // Where every drawn head sits, by the event's start, so a sounding strike can
        // be lit without re-running the layout. Rebuilt by each render.
        private readonly List<(ulong Start, double X, double Y, double Width, int Velocity, bool OnLine)>
            _headAnchors = new();

        /// <summary>Diameter of the lit halo drawn over a sounding strike's head.</summary>
        private const double LitHaloDiameter = 16.0;
        private const double LitHaloOpacity = 0.65;

        // ── The Indefinite Percussion Line's accent underline (his order 2026-08-28) ──
        // On the line a lit note is said by a BAR BELOW IT in the accent-level color,
        // running the note's own length — not by a colored dot over the notehead, which
        // he ruled unacceptable ("the dot coloring is not acceptable ... underlines that
        // run the length of the note and are in the accent colors ... below the notes").
        // The bar is inset a little at each end so two notes running together read as
        // one bar each rather than one continuous bar.
        private const double LitUnderlineDrop = 14.0;
        private const double LitUnderlineHeight = 3.0;
        private const double LitUnderlineInset = 1.0;
        private const double LitUnderlineMinWidth = 6.0;

        /// <summary>
        /// Lights the events starting at the given chronon positions — every row's head
        /// at that position — each in its own accent-level color. On the Indefinite
        /// Percussion Line the mark is an UNDERLINE below the note, running that note's
        /// length; on the Drum Map's instrument rows it is still the halo over the head.
        /// Replaces whatever was lit before; an empty set clears. Events not in the
        /// current drawing are ignored.
        /// </summary>
        public void LightAttacks(IReadOnlyCollection<ulong> startChronons)
        {
            LitCanvas.Children.Clear();
            if (startChronons == null || startChronons.Count == 0) return;

            foreach (var (start, x, y, width, velocity, onLine) in _headAnchors)
            {
                if (!startChronons.Contains(start)) continue;

                if (onLine)
                {
                    var bar = new Rectangle
                    {
                        Width = Math.Max(LitUnderlineMinWidth, width - LitUnderlineInset * 2),
                        Height = LitUnderlineHeight,
                        Fill = VelocityBrush(velocity)
                    };
                    Canvas.SetLeft(bar, x + LitUnderlineInset);
                    Canvas.SetTop(bar, y + LitUnderlineDrop);
                    LitCanvas.Children.Add(bar);
                    continue;
                }

                var halo = new Ellipse
                {
                    Width = LitHaloDiameter,
                    Height = LitHaloDiameter,
                    Fill = VelocityBrush(velocity),
                    Opacity = LitHaloOpacity
                };
                Canvas.SetLeft(halo, x - LitHaloDiameter / 2);
                Canvas.SetTop(halo, y - LitHaloDiameter / 2);
                LitCanvas.Children.Add(halo);
            }
        }

        /// <summary>Takes every lit halo away.</summary>
        public void ClearLit() => LitCanvas.Children.Clear();
        private double _lastRenderWidth = -1;

        // Set while the drum-map keys are being populated, so filling a drop list does
        // not read back as the user having chosen a pitch.
        private bool _buildingKeys;

        // The row notes the key strip is currently showing, so an unchanged render
        // leaves the drop lists alone. Null when the strip holds nothing.
        private int[]? _displayedRowNotes;

        public PercussionChannelLane()
        {
            InitializeComponent();
            SizeChanged += OnSizeChanged;
        }

        /// <summary>
        /// How the channel is read. Follows the two-state button at the top of the
        /// control; setting it in code moves the button too.
        /// </summary>
        public PercussionLaneDisplayMode DisplayMode
        {
            get => DisplayModeToggle.IsChecked == true
                ? PercussionLaneDisplayMode.IndefinitePercussionLine
                : PercussionLaneDisplayMode.DrumMap;
            set => DisplayModeToggle.IsChecked = value == PercussionLaneDisplayMode.IndefinitePercussionLine;
        }

        /// <summary>Raised after the display mode changes, whoever changed it.</summary>
        public event EventHandler? DisplayModeChanged;

        /// <summary>
        /// Raised when the user gives a row a different pitch in Drum Map, carrying the
        /// row's index and the MIDI note number the pitch and octave together name. The
        /// owner is what holds the rows, so it makes the change and renders again.
        /// </summary>
        public event EventHandler<PercussionRowNoteChangedEventArgs>? RowNoteChanged;

        private void OnDisplayModeToggled(object sender, RoutedEventArgs e)
        {
            // IsChecked="True" in this control's own XAML (D240: the Indefinite
            // Percussion Line is the initial state) raises Checked WHILE
            // InitializeComponent is still parsing the file, before the elements
            // below the button exist — LaneCanvas is null then and rendering would
            // throw, killing every window that hosts a lane. The XAML sets the
            // matching initial label, so skipping the event entirely is correct.
            if (LaneCanvas == null) return;

            // The style draws the lit edge and the glyph from IsChecked; the label is
            // the view's to keep in step with the state it is showing.
            DisplayModeToggle.Content = DisplayMode == PercussionLaneDisplayMode.IndefinitePercussionLine
                ? "Indefinite Percussion Line"
                : "Drum Map";

            RenderInternal();
            DisplayModeChanged?.Invoke(this, EventArgs.Empty);
        }

        private void OnSizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (_lastRows == null || _lastNotes == null)
                return;
            if (Math.Abs(e.NewSize.Width - _lastRenderWidth) < 0.5)
                return;
            RenderInternal();
        }

        /// <summary>Empties the lane back to its no-content state.</summary>
        public void Clear()
        {
            _lastRows = null;
            _lastNotes = null;
            _displayedRowNotes = null;
            LegendPanel.Children.Clear();
            LaneCanvas.Children.Clear();
            LitCanvas.Children.Clear();
            _headAnchors.Clear();
            LaneCanvas.Width = double.NaN;
            LaneCanvas.Height = double.NaN;
        }

        /// <summary>
        /// Rebuilds the display from a rhythm: the numbered legend, then the measures
        /// wrapped across as many stacked Measure Lanes as the width and density need,
        /// with each row's attacks drawn (diamond+bar when the instrument sustains, X
        /// otherwise) colored by velocity.
        /// </summary>
        public void Render(
            TimeSignature signature,
            int barCount,
            IReadOnlyList<PercussionLaneRow> rows,
            IReadOnlyList<PercussionLaneNote> notes)
        {
            _lastSignature = signature;
            _lastBarCount = barCount;
            _lastRows = rows;
            _lastNotes = notes;
            RenderInternal();
        }

        private void RenderInternal()
        {
            LaneCanvas.Children.Clear();
            LitCanvas.Children.Clear();
            _headAnchors.Clear();

            var signature = _lastSignature;
            int barCount = _lastBarCount;
            var rows = _lastRows;
            var notes = _lastNotes;

            if (rows == null || notes == null || barCount < 1 || rows.Count == 0
                || signature.BeatsPerMeasure < 1 || signature.BeatUnit < 1)
            {
                LegendPanel.Children.Clear();
                _displayedRowNotes = null;
                LaneCanvas.Width = double.NaN;
                LaneCanvas.Height = double.NaN;
                return;
            }

            // The drum-map keys belong to the Drum Map reading: the percussion line has
            // no rows to key, and no pitch is meant on it. Its space goes with it.
            if (DisplayMode == PercussionLaneDisplayMode.IndefinitePercussionLine)
            {
                LegendPanel.Children.Clear();
                LegendPanel.Visibility = Visibility.Collapsed;
                _displayedRowNotes = null;
                RenderPercussionLine(signature, barCount, rows, notes);
                return;
            }

            LegendPanel.Visibility = Visibility.Visible;
            BuildDrumMapKeys(rows);

            ulong measureChronons =
                (ulong)signature.BeatsPerMeasure * (ChrononTime.CHRONONS_PER_WHOLE_NOTE / (ulong)signature.BeatUnit);

            // Usable time width (excludes the gutter); one full lane holds four slots.
            double timeUsable = ActualWidth > 1 ? ActualWidth - GutterWidth - 2 * SidePad : FallbackTimeWidth;
            timeUsable = Math.Max(240, timeUsable);
            _lastRenderWidth = ActualWidth;
            double slotPx = timeUsable / MaxSlotsPerLane;

            var rowIndexBySlot = new Dictionary<int, int>();
            for (int r = 0; r < rows.Count; r++)
                rowIndexBySlot[rows[r].Slot] = r;

            // Per-measure slot cost + width (dense measures cost two slots, so wider).
            // Density is the busiest SINGLE row in the measure — attacks on different
            // instrument rows sit on separate lines and never crowd each other, so the
            // limiting factor is one row's own event count, not the sum across rows.
            int[] measureSlots = new int[barCount];
            double[] measureWidth = new double[barCount];
            int[,] rowOnsets = new int[barCount, rows.Count];
            foreach (var note in notes)
            {
                if (!rowIndexBySlot.TryGetValue(note.Slot, out int r)) continue;
                int m = (int)(note.StartChronons / measureChronons);
                if (m >= 0 && m < barCount) rowOnsets[m, r]++;
            }
            for (int m = 0; m < barCount; m++)
            {
                int busiest = 0;
                for (int r = 0; r < rows.Count; r++) busiest = Math.Max(busiest, rowOnsets[m, r]);
                measureSlots[m] = busiest > PackedOnsetThreshold ? 2 : 1;
                measureWidth[m] = slotPx * measureSlots[m];
            }

            // Greedy line-break: pack measures into lanes up to the slot budget.
            var lanes = new List<(int start, int count)>();
            int laneStart = 0, laneSlots = 0;
            for (int m = 0; m < barCount; m++)
            {
                if (m > laneStart && laneSlots + measureSlots[m] > MaxSlotsPerLane)
                {
                    lanes.Add((laneStart, m - laneStart));
                    laneStart = m;
                    laneSlots = 0;
                }
                laneSlots += measureSlots[m];
            }
            lanes.Add((laneStart, barCount - laneStart));

            double blockHeight = MeasureNumberStrip + RowHeight * rows.Count;
            double canvasWidth = 0;

            for (int li = 0; li < lanes.Count; li++)
            {
                var (start, count) = lanes[li];
                double yTop = li * (blockHeight + LaneVGap);
                double rowsTop = yTop + MeasureNumberStrip;
                double rowsHeight = RowHeight * rows.Count;

                double laneTimeWidth = 0;
                for (int m = start; m < start + count; m++) laneTimeWidth += measureWidth[m];
                canvasWidth = Math.Max(canvasWidth, GutterWidth + laneTimeWidth);

                // Gutter + row bands + gutter numbers + separators.
                AddRect(0, rowsTop, GutterWidth, rowsHeight, GutterBrush);
                for (int r = 0; r < rows.Count; r++)
                {
                    double y = rowsTop + r * RowHeight;
                    AddRect(GutterWidth, y, laneTimeWidth, RowHeight, r % 2 == 0 ? RowBandEven : RowBandOdd);

                    var number = new TextBlock
                    {
                        Text = (r + 1).ToString(),
                        Foreground = GutterNumberBrush,
                        FontSize = GutterNumberFontSize,
                        FontWeight = FontWeights.SemiBold,
                        Width = GutterWidth,
                        TextAlignment = TextAlignment.Center
                    };
                    Canvas.SetLeft(number, 0);
                    Canvas.SetTop(number, y + (RowHeight - GutterNumberFontSize) / 2 - 2);
                    LaneCanvas.Children.Add(number);

                    if (r > 0)
                        AddRect(0, y, GutterWidth + laneTimeWidth, 1, RowSeparatorBrush);
                }

                // Measures: beat gridlines, barlines, measure numbers.
                double mx = GutterWidth;
                for (int m = start; m < start + count; m++)
                {
                    double pxPerChronon = measureWidth[m] / measureChronons;
                    for (int b = 1; b < signature.BeatsPerMeasure; b++)
                    {
                        double bx = mx + b * (double)measureChronons / signature.BeatsPerMeasure * pxPerChronon;
                        AddRect(bx, rowsTop, 1, rowsHeight, BeatLineBrush);
                    }
                    AddRect(mx, rowsTop - 3, 1, rowsHeight + 3, BarlineBrush);

                    var num = new TextBlock
                    {
                        Text = (m + 1).ToString(),
                        Foreground = MeasureNumberBrush,
                        FontSize = MeasureNumberFontSize
                    };
                    Canvas.SetLeft(num, mx + 3);
                    Canvas.SetTop(num, yTop + 1);
                    LaneCanvas.Children.Add(num);

                    mx += measureWidth[m];
                }
                AddRect(mx, rowsTop - 3, 1, rowsHeight + 3, BarlineBrush);

                DrawLaneNotes(notes, rowIndexBySlot, rows, start, count,
                    measureChronons, measureWidth, rowsTop);
            }

            LaneCanvas.Width = canvasWidth + 1;
            LaneCanvas.Height = lanes.Count * blockHeight + (lanes.Count - 1) * LaneVGap + BottomPad;
        }

        /// <summary>
        /// Draws every note whose measure falls in this lane: length bars first
        /// (sustaining rows only), heads second, so no bar covers a neighbor's head.
        /// </summary>
        private void DrawLaneNotes(
            IReadOnlyList<PercussionLaneNote> notes,
            Dictionary<int, int> rowIndexBySlot,
            IReadOnlyList<PercussionLaneRow> rows,
            int start, int count,
            ulong measureChronons,
            double[] measureWidth,
            double rowsTop)
        {
            int end = start + count;

            // Prefix x-offset of each measure within this lane.
            double laneX0 = GutterWidth;
            double[] measureX = new double[end];
            double acc = laneX0;
            for (int m = start; m < end; m++) { measureX[m] = acc; acc += measureWidth[m]; }

            bool InLane(PercussionLaneNote n, out int r, out int m, out double x, out double pxPerChronon)
            {
                r = m = 0; x = pxPerChronon = 0;
                if (!rowIndexBySlot.TryGetValue(n.Slot, out r)) return false;
                m = (int)(n.StartChronons / measureChronons);
                if (m < start || m >= end) return false;
                pxPerChronon = measureWidth[m] / measureChronons;
                x = measureX[m] + (n.StartChronons - (ulong)m * measureChronons) * pxPerChronon;
                return true;
            }

            foreach (var note in notes)
            {
                if (!InLane(note, out int r, out int m, out double x, out double pxPerChronon)) continue;
                if (!rows[r].Sustains) continue;

                double cy = rowsTop + r * RowHeight + RowHeight / 2;
                // Clamp the bar to the end of its own measure (variable-width lanes).
                ulong measureEnd = (ulong)(m + 1) * measureChronons;
                ulong noteEnd = Math.Min(note.StartChronons + note.DurationChronons, measureEnd);
                double barWidth = (noteEnd - note.StartChronons) * pxPerChronon;

                var bar = new Rectangle
                {
                    Width = Math.Max(1, barWidth),
                    Height = TailHeight,
                    Fill = VelocityBrush(note.Velocity),
                    Opacity = TailOpacity
                };
                Canvas.SetLeft(bar, x);
                Canvas.SetTop(bar, cy - TailHeight / 2 + TailYOffset);
                LaneCanvas.Children.Add(bar);
            }

            foreach (var note in notes)
            {
                if (!InLane(note, out int r, out _, out double x, out _)) continue;

                double cy = rowsTop + r * RowHeight + RowHeight / 2;
                Brush fill = VelocityBrush(note.Velocity);
                if (rows[r].Sustains)
                    LaneCanvas.Children.Add(DiamondHead(x, cy, fill));
                else
                    AddXHead(x, cy, fill);
                _headAnchors.Add((note.StartChronons, x, cy, 0.0, note.Velocity, false));
            }
        }

        /// <summary>
        /// Draws the Indefinite Percussion Line: a percussion staff of one single line,
        /// with a vertical line at every barline, carrying the resultant alone. No pitch
        /// is meant, so every attack sits ON the line as an X head, and each event's
        /// written length — worked out upstream and arriving as the note's duration —
        /// shows as a bar running from the head toward the next attack.
        /// <para>The measures wrap across stacked systems exactly as the Drum Map rows
        /// do, so a long rhythm reads down the control rather than off its right edge.
        /// One line needs no density allowance: every event is on the same line, so a
        /// busy measure takes the wide slot.</para>
        /// </summary>
        private void RenderPercussionLine(
            TimeSignature signature,
            int barCount,
            IReadOnlyList<PercussionLaneRow> rows,
            IReadOnlyList<PercussionLaneNote> notes)
        {
            // The resultant row, or the last row when none is marked.
            int resultantSlot = rows[^1].Slot;
            foreach (var row in rows)
                if (row.IsResultant) { resultantSlot = row.Slot; break; }

            ulong measureChronons =
                (ulong)signature.BeatsPerMeasure * (ChrononTime.CHRONONS_PER_WHOLE_NOTE / (ulong)signature.BeatUnit);

            double timeUsable = ActualWidth > 1 ? ActualWidth - GutterWidth - 2 * SidePad : FallbackTimeWidth;
            timeUsable = Math.Max(240, timeUsable);
            _lastRenderWidth = ActualWidth;
            double slotPx = timeUsable / MaxSlotsPerLane;

            var written = WrittenPieces(notes, resultantSlot, measureChronons);

            double[] measureWidth =
                MeasureWidths(written, barCount, measureChronons, slotPx, timeUsable);

            // The measures wrap by WIDTH now rather than by a count of equal slots, a
            // widened measure taking as much of its system as it needs.
            var lanes = new List<(int start, int count)>();
            int laneStart = 0;
            double laneWidth = 0;
            for (int m = 0; m < barCount; m++)
            {
                if (m > laneStart && laneWidth + measureWidth[m] > timeUsable + 0.5)
                {
                    lanes.Add((laneStart, m - laneStart));
                    laneStart = m;
                    laneWidth = 0;
                }
                laneWidth += measureWidth[m];
            }
            lanes.Add((laneStart, barCount - laneStart));

            double blockHeight = LineMeasureNumberStrip + LineStaffHeight;
            double canvasWidth = 0;

            for (int li = 0; li < lanes.Count; li++)
            {
                var (start, count) = lanes[li];
                double yTop = li * (blockHeight + LaneVGap);
                // Moved up by the ascent the reduced notation no longer needs, so that
                // room lands below the line for the accent underlines (his order).
                double lineY = yTop + LineMeasureNumberStrip + LineStaffHeight / 2 - LineFreedAscent;

                double laneTimeWidth = 0;
                for (int m = start; m < start + count; m++) laneTimeWidth += measureWidth[m];
                canvasWidth = Math.Max(canvasWidth, GutterWidth + laneTimeWidth);

                // The staff line itself, running the width of this system.
                AddRect(GutterWidth, lineY - LineStrokeThickness / 2, laneTimeWidth,
                    LineStrokeThickness, StaffLineBrush);

                double barlineHalf = LineBarlineHalfSpaces * LineStaffSpace;
                double mx = GutterWidth;
                for (int m = start; m < start + count; m++)
                {
                    AddRect(mx, lineY - barlineHalf, 1, barlineHalf * 2, StaffLineBrush);

                    var num = new TextBlock
                    {
                        Text = (m + 1).ToString(),
                        Foreground = MeasureNumberBrush,
                        FontSize = MeasureNumberFontSize
                    };
                    Canvas.SetLeft(num, mx + 3);
                    Canvas.SetTop(num, yTop + 1);
                    LaneCanvas.Children.Add(num);

                    mx += measureWidth[m];
                }
                AddRect(mx, lineY - barlineHalf, 1, barlineHalf * 2, StaffLineBrush);

                double[] measureX = new double[start + count];
                double acc = GutterWidth;
                for (int m = start; m < start + count; m++) { measureX[m] = acc; acc += measureWidth[m]; }

                bool XAt(ulong startChronons, out double x, out double pxPerChronon, out int measure)
                {
                    x = 0;
                    pxPerChronon = 0;
                    measure = (int)(startChronons / measureChronons);
                    if (measure < start || measure >= start + count) return false;
                    pxPerChronon = measureWidth[measure] / measureChronons;
                    x = measureX[measure] + (startChronons - (ulong)measure * measureChronons) * pxPerChronon;
                    return true;
                }

                // The pieces belonging to this system, placed. No length bar and no
                // coloring: the notation carries the length now. Flagged values that
                // share a beam group are beamed rather than flagged, and a tuplet run
                // beams continuously with its digit.
                var placed = new List<LinePiece>();
                foreach (var piece in written)
                {
                    if (!XAt(piece.Start, out double x, out double pxPerChronon, out int m)) continue;
                    placed.Add(new LinePiece(x, piece.Start, piece.Written, piece.TieToNext));

                    // The line itself is uncolored; the accent UNDERLINE a lit note
                    // takes is the one place its accent color shows on this reading
                    // (his order 2026-08-28, replacing the halo). Only the ATTACK
                    // piece anchors it — a tied continuation is the same sounding,
                    // not a new strike — and the bar runs the note's own length,
                    // clamped to the end of the measure the attack falls in, the way
                    // the drum map's length bar already is.
                    if (piece.IsAttack)
                    {
                        ulong measureEnd = (ulong)(m + 1) * measureChronons;
                        ulong soundingEnd = Math.Min(piece.SoundingEnd, measureEnd);
                        double barWidth = (soundingEnd - piece.SoundingStart) * pxPerChronon;
                        _headAnchors.Add((piece.SoundingStart, x, lineY, barWidth, piece.Velocity, true));
                    }
                }
                DrawLineEvents(placed, lineY, signature, measureChronons);
            }

            LaneCanvas.Width = canvasWidth + 1;
            LaneCanvas.Height = lanes.Count * blockHeight + (lanes.Count - 1) * LaneVGap + BottomPad;
        }

        /// <summary>
        /// How one event is written: which X notehead, whether it carries a stem, how
        /// many flags, how many augmentation dots, and whether it is a tuplet member
        /// (1 = plain; 3 = triplet, written as its base value under a 3).
        /// </summary>
        private readonly record struct WrittenValue(
            string Notehead, bool HasStem, int Flags, int Dots, int TupletDivisor = 1);

        /// <summary>
        /// One written piece of a sounding event, placed on a system: its X, its
        /// chronon start, its written value, and whether a tie joins it to the next
        /// piece (the pieces of one event are tied into one sounding).
        /// </summary>
        private readonly record struct LinePiece(
            double X, ulong Start, WrittenValue Written, bool TieToNext);

        /// <summary>
        /// One written piece before it is placed on a system: what
        /// <see cref="DecomposeLineEvent"/> made of it, plus what the sounding event it
        /// came from needs later — whether this is the ATTACK piece (only that one
        /// anchors the accent underline), the event's own start and end, and its
        /// velocity. Held so the whole rhythm can be decomposed ONCE, before the
        /// measures are given their widths, since the written values are what decide
        /// how wide a measure has to be.
        /// </summary>
        private readonly record struct LineEventPiece(
            ulong Start, WrittenValue Written, bool TieToNext,
            bool IsAttack, ulong SoundingStart, ulong SoundingEnd, int Velocity);

        /// <summary>
        /// Written values by their EXACT chronon length, longest first — the plain and
        /// single-dotted values, and between them the triplet values (2/3 of their
        /// base), which the chronon base carries exactly. The X notehead has its own
        /// black / half / whole / double-whole variants in the font, so the longer
        /// values are drawn as the larger X the standard asks for, and the whole note
        /// carries no stem at all.
        /// <para>The table runs down to the SIXTY-FOURTH, plain and dotted, because
        /// that is the shortest value the Rhythm Studio's keypad writes. It stopped at
        /// the thirty-second until 2026-08-30, and <see cref="DecomposeLineEvent"/>
        /// silently swallows an event no entry fits — so every sixty-fourth written on
        /// the keypad stood in the rhythm map and was drawn nowhere on this line, which
        /// is what he reported. The dotted thirty-second was missing for the same
        /// reason and was being written as a plain one.</para>
        /// </summary>
        private static readonly (ulong Chronons, WrittenValue Written)[] LineValues = BuildLineValues();

        private static (ulong, WrittenValue)[] BuildLineValues()
        {
            ulong w = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
            return new (ulong, WrittenValue)[]
            {
                (2 * w,           new(GlyphNoteheadXDoubleWhole, false, 0, 0)),
                (w + w / 2,       new(GlyphNoteheadXWhole,       false, 0, 1)),
                (w,               new(GlyphNoteheadXWhole,       false, 0, 0)),
                (w / 2 + w / 4,   new(GlyphNoteheadXHalf,        true,  0, 1)),
                (w / 2,           new(GlyphNoteheadXHalf,        true,  0, 0)),
                (w / 4 + w / 8,   new(GlyphNoteheadXBlack,       true,  0, 1)),
                (w / 3,           new(GlyphNoteheadXHalf,        true,  0, 0, 3)),  // triplet half
                (w / 4,           new(GlyphNoteheadXBlack,       true,  0, 0)),
                (w / 8 + w / 16,  new(GlyphNoteheadXBlack,       true,  1, 1)),
                (w / 6,           new(GlyphNoteheadXBlack,       true,  0, 0, 3)),  // triplet quarter
                (w / 8,           new(GlyphNoteheadXBlack,       true,  1, 0)),
                (w / 16 + w / 32, new(GlyphNoteheadXBlack,       true,  2, 1)),
                (w / 12,          new(GlyphNoteheadXBlack,       true,  1, 0, 3)),  // triplet eighth
                (w / 16,          new(GlyphNoteheadXBlack,       true,  2, 0)),
                (w / 32 + w / 64, new(GlyphNoteheadXBlack,       true,  3, 1)),
                (w / 24,          new(GlyphNoteheadXBlack,       true,  2, 0, 3)),  // triplet sixteenth
                (w / 32,          new(GlyphNoteheadXBlack,       true,  3, 0)),
                (w / 64 + w / 128,new(GlyphNoteheadXBlack,       true,  4, 1)),
                (w / 48,          new(GlyphNoteheadXBlack,       true,  3, 0, 3)),  // triplet 32nd
                (w / 64,          new(GlyphNoteheadXBlack,       true,  4, 0))
            };
        }

        /// <summary>
        /// Parses one sounding event at the barlines and decomposes each measure's
        /// share into exact written values, longest first — a triplet-length share
        /// takes its triplet value, never the next-smaller plain one. Every piece but
        /// the last carries a tie to its successor, so the pieces read as one
        /// sounding. A residue smaller than the smallest written value (impossible
        /// for material authored on the chronon base) is swallowed silently rather
        /// than mis-written.
        /// </summary>
        private static List<(ulong Start, WrittenValue Written, bool TieToNext)> DecomposeLineEvent(
            ulong start, ulong duration, ulong measureChronons)
        {
            var pieces = new List<(ulong, WrittenValue, bool)>();
            ulong position = start;
            ulong remaining = duration;
            while (remaining > 0)
            {
                ulong roomToBarline = measureChronons - position % measureChronons;
                ulong segment = Math.Min(remaining, roomToBarline);
                remaining -= segment;
                while (segment > 0)
                {
                    bool found = false;
                    foreach (var (chronons, written) in LineValues)
                    {
                        if (chronons > segment) continue;
                        pieces.Add((position, written, true));
                        position += chronons;
                        segment -= chronons;
                        found = true;
                        break;
                    }
                    if (!found) { position += segment; segment = 0; }
                }
            }
            if (pieces.Count > 0)
            {
                var last = pieces[^1];
                pieces[^1] = (last.Item1, last.Item2, false);
            }
            return pieces;
        }

        /// <summary>
        /// The span of one beam group, in chronons. Flagged notes falling inside the
        /// same group are beamed together rather than flagged separately.
        /// <para>A simple meter groups by its beat. A COMPOUND meter — one whose beat
        /// divides in three, which is what a numerator divisible by three over an
        /// eighth or shorter unit means — groups in threes, so 6/8 beams as two groups
        /// of three eighths rather than six separate ones.</para>
        /// </summary>
        private static ulong BeamGroupChronons(TimeSignature signature, ulong measureChronons)
        {
            ulong beat = measureChronons / (ulong)signature.BeatsPerMeasure;
            bool compound = signature.Denominator >= 8 && signature.Numerator % 3 == 0;
            return compound ? beat * 3 : beat;
        }

        /// <summary>
        /// Writes the events of one system. A run of consecutive TUPLET members is
        /// drawn as its own group — beamed continuously across the whole run when its
        /// values carry flags, never mixed into a plain run's beam — with the tuplet
        /// digit above it (and a bracket when no beam carries the grouping). Plain
        /// flagged values that share a beam group are beamed; a note alone in its
        /// group keeps its own flag. Ties between the pieces of one parsed event are
        /// drawn last, as arcs below the line.
        /// </summary>
        private void DrawLineEvents(
            List<LinePiece> events,
            double lineY,
            TimeSignature signature,
            ulong measureChronons)
        {
            ulong group = Math.Max(1, BeamGroupChronons(signature, measureChronons));

            int i = 0;
            while (i < events.Count)
            {
                int runEnd = i;
                var written = events[i].Written;
                if (written.TupletDivisor > 1)
                {
                    // The tuplet run: every consecutive member of the same divisor.
                    while (runEnd + 1 < events.Count
                           && events[runEnd + 1].Written.TupletDivisor == written.TupletDivisor)
                        runEnd++;

                    bool beamable = runEnd > i;
                    for (int k = i; k <= runEnd && beamable; k++)
                        beamable = events[k].Written.Flags > 0;

                    if (beamable) DrawBeamedRun(events, i, runEnd, lineY);
                    else
                        for (int k = i; k <= runEnd; k++)
                            DrawLineEvent(events[k].X, lineY, events[k].Written, beamed: false);
                    DrawTupletMark(events, i, runEnd, lineY, written.TupletDivisor, bracket: !beamable);
                }
                else if (written.Flags > 0)
                {
                    // A plain beamable run: flagged, same beam group, and no tuplet
                    // member — the tuplet run above owns its own beam.
                    ulong groupOf = events[i].Start / group;
                    while (runEnd + 1 < events.Count
                           && events[runEnd + 1].Written.Flags > 0
                           && events[runEnd + 1].Written.TupletDivisor == 1
                           && events[runEnd + 1].Start / group == groupOf)
                        runEnd++;

                    if (runEnd > i) DrawBeamedRun(events, i, runEnd, lineY);
                    else DrawLineEvent(events[i].X, lineY, events[i].Written, beamed: false);
                }
                else
                {
                    DrawLineEvent(events[i].X, lineY, events[i].Written, beamed: false);
                }

                i = runEnd + 1;
            }

            for (int k = 0; k < events.Count; k++)
                if (events[k].TieToNext)
                    DrawLineTie(events[k], k + 1 < events.Count ? events[k + 1] : null, lineY);
        }

        /// <summary>
        /// The tuplet digit over the run's middle, above the stem tops (and the beam
        /// stack), plus — when no beam carries the grouping — a square bracket with
        /// end ticks dropping toward the notes.
        /// </summary>
        private void DrawTupletMark(
            List<LinePiece> events, int from, int to, double lineY, int divisor, bool bracket)
        {
            double stemTop = lineY - LineStemSpaces * LineStaffSpace;
            double markY = stemTop - 1.4 * LineStaffSpace;
            double left = StemXOf(events[from].X, events[from].Written) - HeadWidthOf(events[from].Written);
            double right = StemXOf(events[to].X, events[to].Written) + LineStemThickness;

            var digit = new TextBlock
            {
                Text = divisor.ToString(),
                Foreground = StaffInkBrush,
                FontSize = MeasureNumberFontSize,
                FontStyle = FontStyles.Italic
            };
            digit.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double mid = (left + right) / 2.0;
            Canvas.SetLeft(digit, mid - digit.DesiredSize.Width / 2.0);
            Canvas.SetTop(digit, markY - digit.DesiredSize.Height / 2.0);
            LaneCanvas.Children.Add(digit);

            if (bracket)
            {
                double gap = digit.DesiredSize.Width / 2.0 + 3.0;
                double tick = 0.6 * LineStaffSpace;
                AddRect(left, markY, Math.Max(1, mid - gap - left), 1, StaffInkBrush);
                AddRect(mid + gap, markY, Math.Max(1, right - mid - gap), 1, StaffInkBrush);
                AddRect(left, markY, 1, tick, StaffInkBrush);
                AddRect(right - 1, markY, 1, tick, StaffInkBrush);
            }
        }

        /// <summary>
        /// A tie between two pieces of one parsed event: a shallow arc below the
        /// line, head to head. When the continuation stands on the NEXT system (the
        /// event crossed a system break), the arc trails open toward the right edge,
        /// the way an engraver leaves a tie hanging at a break.
        /// </summary>
        private void DrawLineTie(LinePiece fromPiece, LinePiece? toPiece, double lineY)
        {
            double y = lineY + 1.0 * LineStaffSpace;
            double sag = 0.9 * LineStaffSpace;
            double x1 = fromPiece.X + HeadWidthOf(fromPiece.Written) / 2.0 + 1;
            double x2 = toPiece is { } next
                ? next.X - HeadWidthOf(next.Written) / 2.0 - 1
                : x1 + 2.5 * LineStaffSpace;
            if (x2 <= x1 + 2) x2 = x1 + 3;

            var figure = new PathFigure
            {
                StartPoint = new Point(x1, y),
                Segments =
                {
                    new QuadraticBezierSegment(
                        new Point((x1 + x2) / 2.0, y + sag), new Point(x2, y), isStroked: true)
                }
            };
            LaneCanvas.Children.Add(new System.Windows.Shapes.Path
            {
                Data = new PathGeometry { Figures = { figure } },
                Stroke = StaffInkBrush,
                StrokeThickness = 1.0,
                IsHitTestVisible = false
            });
        }

        /// <summary>
        /// Beams events <paramref name="from"/>..<paramref name="to"/> together: each
        /// takes a stem but no flag, and horizontal beams run across the stem tops.
        /// The noteheads all sit on the one line, so the beams are level — there is no
        /// pitch for them to slope with.
        /// </summary>
        private void DrawBeamedRun(
            List<LinePiece> events,
            int from, int to, double lineY)
        {
            double stemTop = lineY - LineStemSpaces * LineStaffSpace;
            double beamThickness = LineBeamSpaces * LineStaffSpace;

            double firstStemX = 0, lastStemX = 0;
            int fewestFlags = int.MaxValue;
            for (int k = from; k <= to; k++)
            {
                double stemX = DrawLineEvent(events[k].X, lineY, events[k].Written, beamed: true);
                if (k == from) firstStemX = stemX;
                if (k == to) lastStemX = stemX + LineStemThickness;
                fewestFlags = Math.Min(fewestFlags, events[k].Written.Flags);
            }

            // Full beams for the count every note in the run shares, stacked downward
            // from the stem top.
            for (int b = 0; b < fewestFlags; b++)
            {
                double y = stemTop + b * (beamThickness + LineBeamGapSpaces * LineStaffSpace);
                AddRect(firstStemX, y, Math.Max(1, lastStemX - firstStemX), beamThickness, StaffInkBrush);
            }

            // A note needing more beams than the run shares takes its extra ones as a
            // partial beam, pointing back toward the note it follows.
            for (int k = from; k <= to; k++)
            {
                int extra = events[k].Written.Flags - fewestFlags;
                if (extra <= 0) continue;

                double stemX = StemXOf(events[k].X, events[k].Written);
                double stubStart = k > from ? Math.Max(firstStemX, stemX - LineBeamStubSpaces * LineStaffSpace) : stemX;
                double stubEnd = k > from ? stemX + LineStemThickness : Math.Min(lastStemX, stemX + LineBeamStubSpaces * LineStaffSpace);
                for (int b = fewestFlags; b < fewestFlags + extra; b++)
                {
                    double y = stemTop + b * (beamThickness + LineBeamGapSpaces * LineStaffSpace);
                    AddRect(stubStart, y, Math.Max(1, stubEnd - stubStart), beamThickness, StaffInkBrush);
                }
            }
        }

        private static double HeadWidthOf(WrittenValue written) =>
            Glyph(written.Notehead, 4 * LineStaffSpace).Width;

        /// <summary>
        /// Every sounding event on the resultant row, parsed at the barlines and
        /// decomposed into written values — a note crossing a bar becomes tied notes,
        /// one per measure share, and a triplet-length share takes a triplet value,
        /// never the next-smaller plain one (his report 2026-08-26: a dotted whole rode
        /// across the barline, and triplet sixteenths were written as 32nds). Ordered by
        /// start.
        /// <para>This runs ONCE for the whole rhythm, before any measure is given its
        /// width, because it is the written VALUES — not the count of onsets — that
        /// decide how wide a measure has to be.</para>
        /// </summary>
        private static List<LineEventPiece> WrittenPieces(
            IReadOnlyList<PercussionLaneNote> notes, int resultantSlot, ulong measureChronons)
        {
            var written = new List<LineEventPiece>();
            foreach (var note in notes)
            {
                if (note.Slot != resultantSlot) continue;
                ulong sounding = Math.Max(1UL, note.DurationChronons);
                var parsed = DecomposeLineEvent(note.StartChronons, sounding, measureChronons);
                for (int p = 0; p < parsed.Count; p++)
                {
                    written.Add(new LineEventPiece(
                        parsed[p].Start, parsed[p].Written, parsed[p].TieToNext,
                        IsAttack: p == 0, note.StartChronons, note.StartChronons + sounding,
                        note.Velocity));
                }
            }
            written.Sort((a, b) => a.Start.CompareTo(b.Start));
            return written;
        }

        /// <summary>
        /// How wide each measure has to be drawn for its own notes to be legible: wide
        /// enough that between one note's attack and the next thing on the line — the
        /// following attack, or the closing barline — there is room for that note's ink
        /// (head, dots and flag), the next head's left half, and a clear gap.
        /// <para>His order 2026-08-30: "when short note lengths are placed close to each
        /// other, they become unreadable on the indefinite percussion staff, so it will
        /// need to be expanded so that notes and dots don't overlap and become
        /// illegible." Widening the MEASURE keeps the spacing strictly proportional to
        /// time inside it — a note twice as long still stands twice as far along — which
        /// is why this is not the engraver's usual answer of giving short values more
        /// space than their duration warrants.</para>
        /// <para>A measure never draws narrower than <paramref name="slotPx"/>, a quarter
        /// of a system, so an ordinary bar looks exactly as it did; and never wider than
        /// <paramref name="timeUsable"/>, a whole system, which is all the lane has.</para>
        /// <para>Static and windowless (ruling D78): the pieces, the widths and the
        /// bounds are all arguments, so the layout can be checked with no lane on
        /// screen.</para>
        /// </summary>
        private static double[] MeasureWidths(
            List<LineEventPiece> written,
            int barCount,
            ulong measureChronons,
            double slotPx,
            double timeUsable)
        {
            var widths = new double[barCount];
            for (int m = 0; m < barCount; m++) widths[m] = slotPx;

            int i = 0;
            while (i < written.Count)
            {
                int measure = (int)(written[i].Start / measureChronons);
                int end = i;
                while (end + 1 < written.Count
                       && (int)(written[end + 1].Start / measureChronons) == measure) end++;

                if (measure >= 0 && measure < barCount)
                {
                    double required = widths[measure];
                    for (int k = i; k <= end; k++)
                    {
                        double ink = InkRightOfAttack(written[k].Written)
                                     + LineNoteAirSpaces * LineStaffSpace;
                        ulong nextStart = k < end
                            ? written[k + 1].Start
                            : (ulong)(measure + 1) * measureChronons;
                        if (k < end) ink += HeadWidthOf(written[k + 1].Written) / 2;

                        ulong span = nextStart - written[k].Start;
                        if (span == 0) continue;
                        required = Math.Max(required, ink * measureChronons / span);
                    }
                    widths[measure] = Math.Min(required, timeUsable);
                }
                i = end + 1;
            }

            return widths;
        }

        /// <summary>
        /// The flag glyph a value's flag count uses. Held here as well as in
        /// <see cref="DrawLineEvent"/> so the width a flag needs and the flag actually
        /// drawn can never name two different glyphs.
        /// </summary>
        private static string FlagGlyphOf(int flags) => flags switch
        {
            1 => GlyphFlag8thUp,
            2 => GlyphFlag16thUp,
            3 => GlyphFlag32ndUp,
            _ => GlyphFlag64thUp
        };

        /// <summary>
        /// How far the ink of one written note reaches to the RIGHT of its attack: the
        /// notehead's own half, its augmentation dots, and its flag. This is what the
        /// next note has to stay clear of, and so what decides how wide a measure has
        /// to be drawn (his order 2026-08-30).
        /// <para>The flag is counted even where the note will be BEAMED and so draw no
        /// flag. Whether a note beams is settled later, by
        /// <see cref="DrawLineEvents"/>, from runs that are only known once the pieces
        /// are gathered per system; counting the flag always is the safe reading and
        /// leaves a beamed run a little airier than it strictly needs, which is what
        /// engraving gives short values anyway.</para>
        /// </summary>
        private static double InkRightOfAttack(WrittenValue written)
        {
            double em = 4 * LineStaffSpace;
            double half = HeadWidthOf(written) / 2;
            double reach = half;

            if (written.Dots > 0)
            {
                // The last dot sits at (0.35 + 0.45 × (dots − 1)) staff spaces past the
                // head's right edge — the same offsets DrawLineEvent writes them at.
                reach = Math.Max(reach,
                    half + (0.35 + (written.Dots - 1) * 0.45) * LineStaffSpace
                         + Glyph(GlyphAugmentationDot, em).Width);
            }

            if (written.HasStem && written.Flags > 0)
            {
                // The flag hangs from the stem, which stands at the head's right edge.
                reach = Math.Max(reach,
                    half - LineStemThickness + Glyph(FlagGlyphOf(written.Flags), em).Width);
            }

            return reach;
        }

        private static double StemXOf(double x, WrittenValue written)
        {
            double headWidth = HeadWidthOf(written);
            return x - headWidth / 2 + headWidth - LineStemThickness;
        }

        /// <summary>
        /// Writes one event on the single line: the X notehead centered on the attack,
        /// its stem running UP from the head's right side, the flags of its value at
        /// the stem's top, and any augmentation dot in the space above the line. A
        /// whole note or longer takes the larger X and no stem, as the standard has it.
        /// A beamed note takes its stem but no flag — the beam carries its value.
        /// Returns the x of the stem, which a beam needs to reach.
        /// </summary>
        private double DrawLineEvent(double x, double lineY, WrittenValue written, bool beamed)
        {
            double em = 4 * LineStaffSpace;    // one em is the four-space staff height

            var head = Glyph(written.Notehead, em);
            // SMuFL registers a notehead on the baseline at its left edge, so putting
            // the baseline on the line and the origin half a head to the left centers
            // the head on both the attack and the line.
            double headLeft = x - head.Width / 2;
            AddGlyph(head, headLeft, lineY);

            double stemX = headLeft + head.Width - LineStemThickness;
            if (written.HasStem)
            {
                double stemTop = lineY - LineStemSpaces * LineStaffSpace;
                AddRect(stemX, stemTop, LineStemThickness, lineY - stemTop, StaffInkBrush);

                if (written.Flags > 0 && !beamed)
                {
                    // Up-flags are registered at the stem's top on its own x, and the
                    // font's flag glyph already carries the stacking for its value.
                    AddGlyph(Glyph(FlagGlyphOf(written.Flags), em), stemX, stemTop);
                }
            }

            for (int d = 0; d < written.Dots; d++)
            {
                // A notehead sitting ON a line takes its dot in the space above it.
                var dot = Glyph(GlyphAugmentationDot, em);
                AddGlyph(dot,
                    headLeft + head.Width + (0.35 + d * 0.45) * LineStaffSpace,
                    lineY - 0.5 * LineStaffSpace);
            }

            return stemX;
        }

        private static FormattedText Glyph(string glyph, double em) =>
            new(glyph, System.Globalization.CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight, BravuraTypeface, em, StaffInkBrush, 1.0);

        /// <summary>
        /// Puts a music glyph on the canvas with its BASELINE at the given y — which
        /// is where SMuFL registers a glyph's attachment point, so the caller can
        /// position by the staff line rather than by a bounding box.
        /// </summary>
        private void AddGlyph(FormattedText text, double x, double baselineY)
        {
            var path = new System.Windows.Shapes.Path
            {
                Data = text.BuildGeometry(new Point(x, baselineY - text.Baseline)),
                Fill = StaffInkBrush
            };
            LaneCanvas.Children.Add(path);
        }

        /// <summary>Diamond notehead for a sustaining instrument.</summary>
        private static Polygon DiamondHead(double x, double cy, Brush fill) => new()
        {
            Points = new PointCollection
            {
                new Point(x, cy - DiamondHalf),
                new Point(x + DiamondHalf, cy),
                new Point(x, cy + DiamondHalf),
                new Point(x - DiamondHalf, cy)
            },
            Fill = fill,
            Stroke = HeadStrokeBrush,
            StrokeThickness = 0.75
        };

        /// <summary>X notehead (two crossing strokes) for a single-strike instrument.</summary>
        private void AddXHead(double x, double cy, Brush stroke)
        {
            LaneCanvas.Children.Add(new Line
            {
                X1 = x - XHalf, Y1 = cy - XHalf, X2 = x + XHalf, Y2 = cy + XHalf,
                Stroke = stroke, StrokeThickness = XStroke, StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            });
            LaneCanvas.Children.Add(new Line
            {
                X1 = x - XHalf, Y1 = cy + XHalf, X2 = x + XHalf, Y2 = cy - XHalf,
                Stroke = stroke, StrokeThickness = XStroke, StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            });
        }

        /// <summary>
        /// Fills the drum-map key strip: per row, its number (the same number the
        /// gutter shows) and the pitch that stands for its instrument, as a drop list
        /// of the twelve chromatic pitches beside a drop list of the octaves that
        /// pitch can take. The two together name a MIDI note number, which is what a
        /// drum map reads. The GM instrument that note names, if it names one, is on
        /// the entry's tooltip.
        /// </summary>
        private void BuildDrumMapKeys(IReadOnlyList<PercussionLaneRow> rows)
        {
            // Every render passes through here, but most renders (a clock rate turned,
            // a resize) leave the row notes alone. Rebuilding the drop lists anyway
            // would throw away the one the user is working in — closing an open list
            // under the pointer — so the strip is rebuilt only when its notes change.
            if (KeysAlreadyShow(rows)) return;

            _displayedRowNotes = rows.Select(row => row.Slot).ToArray();
            LegendPanel.Children.Clear();
            _buildingKeys = true;
            try
            {
                for (int r = 0; r < rows.Count; r++)
                {
                    var entry = new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Margin = new Thickness(0, 0, 14, 4)
                    };
                    entry.Children.Add(new TextBlock
                    {
                        Text = (r + 1).ToString(),
                        Foreground = LegendNumberBrush,
                        FontSize = LegendNumberFontSize,
                        FontWeight = FontWeights.SemiBold,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(0, 0, 5, 0)
                    });

                    int note = Math.Clamp(rows[r].Slot, 0, 127);
                    int pitchClass = note % 12;
                    int octave = note / 12 - 1;

                    // No margin between the two: they must touch, or the concatenation
                    // shows a gap where its single outline should run.
                    var pitchBox = MakeKeyDropList<LeftEndDropList>(PitchClassWidth, new Thickness(0));
                    foreach (string name in ChromaticPitchNames) pitchBox.Items.Add(name);
                    pitchBox.SelectedIndex = pitchClass;

                    var octaveBox = MakeKeyDropList<RightEndDropList>(OctaveWidth, new Thickness(0, 0, 4, 0));
                    FillOctaves(octaveBox, pitchClass, octave);

                    int rowIndex = r;
                    pitchBox.SelectionChanged += (_, _) =>
                    {
                        if (_buildingKeys || pitchBox.SelectedIndex < 0) return;
                        // A pitch class high enough to run off the top of the MIDI range
                        // in the standing octave shortens the octave list, so refill it
                        // and keep the nearest octave still available.
                        int keptOctave = CurrentOctave(octaveBox);
                        _buildingKeys = true;
                        try { FillOctaves(octaveBox, pitchBox.SelectedIndex, keptOctave); }
                        finally { _buildingKeys = false; }
                        RaiseRowNote(rowIndex, pitchBox.SelectedIndex, CurrentOctave(octaveBox), entry);
                    };
                    octaveBox.SelectionChanged += (_, _) =>
                    {
                        if (_buildingKeys || octaveBox.SelectedIndex < 0) return;
                        RaiseRowNote(rowIndex, pitchBox.SelectedIndex, CurrentOctave(octaveBox), entry);
                    };

                    entry.Children.Add(pitchBox);
                    entry.Children.Add(octaveBox);
                    entry.ToolTip = RowKeyToolTip(note);
                    LegendPanel.Children.Add(entry);
                }
            }
            finally
            {
                _buildingKeys = false;
            }
        }

        /// <summary>One half of a row's key pair. No Style is set: a DropList takes its
        /// look from its own default style, and which half it is — left end or right
        /// end — is the type.</summary>
        private static T MakeKeyDropList<T>(double width, Thickness margin) where T : DropList, new() =>
            new T
            {
                Width = width,
                Height = KeyComboHeight,
                Margin = margin,
                VerticalAlignment = VerticalAlignment.Center
            };

        /// <summary>
        /// Fills an octave drop list with every octave this pitch class can take
        /// without leaving the MIDI note range, and selects <paramref name="want"/> or
        /// the nearest octave still on the list.
        /// </summary>
        private static void FillOctaves(ComboBox box, int pitchClass, int want)
        {
            box.Items.Clear();
            int highest = HighestOctaveFor(pitchClass);
            for (int o = LowestOctave; o <= highest; o++) box.Items.Add(o.ToString());
            box.SelectedIndex = Math.Clamp(want, LowestOctave, highest) - LowestOctave;
        }

        private static int CurrentOctave(ComboBox box) =>
            box.SelectedIndex < 0 ? LowestOctave : LowestOctave + box.SelectedIndex;

        /// <summary>
        /// The top octave a pitch class fits in. MIDI stops at 127, which is G in the
        /// top octave, so pitch classes above G have one octave fewer than the rest.
        /// </summary>
        private static int HighestOctaveFor(int pitchClass) =>
            (HighestOctave + 1) * 12 + pitchClass <= 127 ? HighestOctave : HighestOctave - 1;

        private void RaiseRowNote(int rowIndex, int pitchClass, int octave, FrameworkElement entry)
        {
            if (pitchClass < 0) return;
            int midiNote = Math.Clamp((octave + 1) * 12 + pitchClass, 0, 127);
            entry.ToolTip = RowKeyToolTip(midiNote);

            // Posted rather than raised straight out: the owner answers by rendering
            // again, which rebuilds this strip, and that would pull the drop list out
            // from under the selection still being handled.
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
                RowNoteChanged?.Invoke(this, new PercussionRowNoteChangedEventArgs(rowIndex, midiNote))));
        }

        private bool KeysAlreadyShow(IReadOnlyList<PercussionLaneRow> rows)
        {
            if (_displayedRowNotes == null || _displayedRowNotes.Length != rows.Count) return false;
            if (LegendPanel.Children.Count != rows.Count) return false;
            for (int r = 0; r < rows.Count; r++)
                if (_displayedRowNotes[r] != rows[r].Slot) return false;
            return true;
        }

        private static string RowKeyToolTip(int midiNote)
        {
            string? instrument = Models.Theory.GeneralMidiPercussion.NameFor(midiNote);
            string pitch = ChromaticPitchNames[midiNote % 12] + (midiNote / 12 - 1);
            return instrument == null
                ? $"{pitch} — MIDI note {midiNote}. No General MIDI percussion instrument sits on this note."
                : $"{pitch} — MIDI note {midiNote}, {instrument} in the General MIDI drum map.";
        }

        /// <summary>
        /// Velocity (0–127) onto the 9-level accent palette: the same intensity
        /// language as the accent bars, so the lane and the bars read together.
        /// </summary>
        private static Brush VelocityBrush(int velocity)
        {
            int level = Math.Clamp((Math.Clamp(velocity, 0, 127) * 8 + 126) / 127, 1, 8);
            return LevelBrushes[level];
        }

        private void AddRect(double x, double y, double width, double height, Brush fill)
        {
            var rect = new Rectangle { Width = Math.Max(0, width), Height = Math.Max(0, height), Fill = fill };
            Canvas.SetLeft(rect, x);
            Canvas.SetTop(rect, y);
            LaneCanvas.Children.Add(rect);
        }
    }
}
