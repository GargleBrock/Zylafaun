using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Zylafaun.Models.Theory;
using Zylafaun.Services.Notation;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// One lane of the bar-signatures window (D398, 2026-10-24): the channel's number in
    /// the channel's colour, then a staff just long enough for the channel's clef, its
    /// key signature and the time signature in effect over the measure, then the channel's
    /// name when it has one (D398 sixth amendment, 2026-11-28). A signature that
    /// comes into effect at the measure's start or inside it is drawn in the highlight
    /// colour. The glyphs are Bravura's, drawn through <see cref="RowStaffGlyphs"/> at
    /// one em per staff height. The number keeps its own size whatever the staff's
    /// (D398 first amendment: the staff shrunk by forty percent, the numbers not).
    /// </summary>
    public sealed class BarSignatureLaneControl : FrameworkElement
    {
        /// <summary>
        /// One staff space in WPF pixels. Eight gave a 32-pixel staff; his order of the
        /// first amendment took forty percent off it.
        /// </summary>
        public const double DefaultSpace = 4.8;

        /// <summary>The channel number's font size, fixed: it does not follow the staff.</summary>
        public const double NumberFontSize = 16.0;

        // Lane geometry in staff spaces. The staff's bottom line stands StaffBottom spaces
        // below the lane's top; the room above it holds a G clef's top (1.4 spaces above
        // the top line), the room below it the clef's tail (1.7 spaces below the bottom).
        private const double LaneHeightSpaces = 10.0;
        private const double StaffBottomSpaces = 7.0;
        private const double PadLeftSpaces = 0.6;
        private const double GapSpaces = 0.8;
        private const double AccidentalGapSpaces = 0.15;
        private const double PadRightSpaces = 0.8;

        // The number column in pixels: the room before the number, which is LEFT-aligned
        // so every number stands at the same distance, and the gap between the widest
        // number and the staff. With the chrome's 1-pixel border and the stack's 4-pixel
        // inset the number stands 10 pixels from the window's left side (his order, D398
        // third amendment, corrected by the fourth). The staff lines end where the longest
        // lane's signatures end (D398 sixth amendment, 2026-11-28: "The staff lines extend
        // out further to the right than needed, so reduce their width"; until then they ran
        // on to the lane's right end, at least 136 pixels wide, by the second and fourth
        // amendments). The channel's name stands NameGapPx to the right of the lines, in one
        // column for every lane, and the lane ends LaneRightPadPx after the name (or after
        // the lines, for a channel with no name).
        private const double NumberLeftPadPx = 5.0;
        private const double NumberGapPx = 7.0;
        private const double NameGapPx = 7.0;
        private const double LaneRightPadPx = 9.0;

        /// <summary>The channel name's font size, fixed like the number's.</summary>
        public const double NameFontSize = 12.0;

        private static readonly Pen StaffLinePen = Frozen(new Pen(new SolidColorBrush(Color.FromRgb(0x8A, 0x8A, 0x8A)), 1.0));
        private static readonly Brush GlyphBrush = Frozen(new SolidColorBrush(Color.FromRgb(0xE0, 0xE0, 0xE0)));
        /// <summary>The house highlight teal, the colour the keypad's current page shows in.</summary>
        private static readonly Brush HighlightBrush = Frozen(new SolidColorBrush(Color.FromRgb(0x1D, 0xDD, 0xE0)));
        private static readonly Typeface NumberTypeface = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
        private static readonly Typeface NameTypeface = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

        // SMuFL code points: the clefs, the two accidentals, the time-signature digits.
        private static readonly string GlyphGClef = char.ConvertFromUtf32(0xE050);
        private static readonly string GlyphGClef15mb = char.ConvertFromUtf32(0xE051);
        private static readonly string GlyphGClef8vb = char.ConvertFromUtf32(0xE052);
        private static readonly string GlyphGClef8va = char.ConvertFromUtf32(0xE053);
        private static readonly string GlyphGClef15ma = char.ConvertFromUtf32(0xE054);
        private static readonly string GlyphCClef = char.ConvertFromUtf32(0xE05C);
        private static readonly string GlyphFClef = char.ConvertFromUtf32(0xE062);
        private static readonly string GlyphFClef8vb = char.ConvertFromUtf32(0xE064);
        private static readonly string GlyphFClef8va = char.ConvertFromUtf32(0xE065);
        private static readonly string GlyphPercussionClef = char.ConvertFromUtf32(0xE069);
        private static readonly string GlyphFlat = char.ConvertFromUtf32(0xE260);
        private static readonly string GlyphSharp = char.ConvertFromUtf32(0xE262);
        private const int TimeSigDigitZero = 0xE080;

        /// <summary>
        /// Raised by a left click anywhere on the lane — the number, the staff or the name
        /// (D398 seventh amendment, 2026-11-28: the whole lane lights as the pointer comes
        /// over it, so the whole lane answers the click; before, the number column did not).
        /// The signatures window opens the editor on it (D399).
        /// </summary>
        public event EventHandler? StaffClicked;

        protected override void OnMouseLeftButtonUp(System.Windows.Input.MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonUp(e);
            if (Lane == null) return;
            e.Handled = true;
            StaffClicked?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// True while the pointer is over the lane: the staff lines and the channel's name are
        /// drawn in the house highlight colour, to say the lane can be clicked (D398 seventh
        /// amendment, his order 2026-11-28: "when the mouse pointer is over a channel in that
        /// list, its name should highlight ... name and staff should highlight in our highlight
        /// color to indicate that it is clickable"). The clef and the signatures keep their
        /// colours, so a signature new at this measure still shows in teal.
        /// </summary>
        public bool IsHighlighted { get; private set; }

        protected override void OnMouseEnter(System.Windows.Input.MouseEventArgs e)
        {
            base.OnMouseEnter(e);
            SetHighlighted(true);
        }

        protected override void OnMouseLeave(System.Windows.Input.MouseEventArgs e)
        {
            base.OnMouseLeave(e);
            SetHighlighted(false);
        }

        /// <summary>Lights or unlights the lane, as the pointer's coming and going does.</summary>
        public void SetHighlighted(bool highlighted)
        {
            if (IsHighlighted == highlighted) return;
            IsHighlighted = highlighted;
            InvalidateVisual();
        }

        /// <summary>
        /// The house highlight colour (ZySplitBorderHighlight, #02D1D4), the colour a menu
        /// item's text takes under the pointer. Read from its Color resource and made into a
        /// frozen brush of the lane's own, which any thread may draw with.
        /// </summary>
        private Brush HoverBrush
        {
            get
            {
                if (_hoverBrush != null) return _hoverBrush;
                var color = TryFindResource("ZySplitBorderHighlightColor") is Color c ? c : Color.FromRgb(0x02, 0xD1, 0xD4);
                return _hoverBrush = Frozen(new SolidColorBrush(color));
            }
        }

        private Brush? _hoverBrush;

        /// <summary>A transparent background, so a click on the empty staff reaches this element.</summary>
        protected override HitTestResult? HitTestCore(PointHitTestParameters hitTestParameters)
        {
            var bounds = new Rect(RenderSize);
            return bounds.Contains(hitTestParameters.HitPoint)
                ? new PointHitTestResult(this, hitTestParameters.HitPoint)
                : null;
        }

        public static readonly DependencyProperty LaneProperty = DependencyProperty.Register(
            nameof(Lane), typeof(BarSignatureLane), typeof(BarSignatureLaneControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

        /// <summary>What the lane shows.</summary>
        public BarSignatureLane? Lane
        {
            get => (BarSignatureLane?)GetValue(LaneProperty);
            set => SetValue(LaneProperty, value);
        }

        public static readonly DependencyProperty StaffWidthProperty = DependencyProperty.Register(
            nameof(StaffWidth), typeof(double), typeof(BarSignatureLaneControl),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

        /// <summary>
        /// The staff's length in pixels. Zero draws the staff just long enough for this
        /// lane's own content; the window sets every lane to the longest, so the column
        /// lines up.
        /// </summary>
        public double StaffWidth
        {
            get => (double)GetValue(StaffWidthProperty);
            set => SetValue(StaffWidthProperty, value);
        }

        public static readonly DependencyProperty NumberWidthProperty = DependencyProperty.Register(
            nameof(NumberWidth), typeof(double), typeof(BarSignatureLaneControl),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

        /// <summary>
        /// The width in pixels reserved for the channel number, right-aligned in it. Zero
        /// takes this lane's own number's width; the window sets every lane to the widest,
        /// so the staves start in one column.
        /// </summary>
        public double NumberWidth
        {
            get => (double)GetValue(NumberWidthProperty);
            set => SetValue(NumberWidthProperty, value);
        }

        public static readonly DependencyProperty SpaceProperty = DependencyProperty.Register(
            nameof(Space), typeof(double), typeof(BarSignatureLaneControl),
            new FrameworkPropertyMetadata(DefaultSpace, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

        /// <summary>One staff space in pixels.</summary>
        public double Space
        {
            get => (double)GetValue(SpaceProperty);
            set => SetValue(SpaceProperty, value);
        }

        /// <summary>
        /// The staff length this lane needs: clef, accidentals and time signature with
        /// their gaps and end padding. Measured from the glyphs themselves.
        /// </summary>
        public static double RequiredStaffWidth(BarSignatureLane lane, double sp)
        {
            double width = PadLeftSpaces * sp;
            width += RowStaffGlyphs.MeasureGlyphWidth(ClefGlyph(lane.Clef), sp);
            width += GapSpaces * sp;
            var positions = KeySignatureSpelling.StaffPositions(lane.KeyFifths, lane.Clef);
            if (positions.Count > 0)
            {
                string accidental = lane.KeyFifths > 0 ? GlyphSharp : GlyphFlat;
                double accidentalWidth = RowStaffGlyphs.MeasureGlyphWidth(accidental, sp);
                width += positions.Count * (accidentalWidth + AccidentalGapSpaces * sp);
                width += GapSpaces * sp;
            }
            width += TimeSignatureWidth(lane, sp);
            width += PadRightSpaces * sp;
            return Math.Ceiling(width);
        }

        /// <summary>
        /// One lane's height in pixels at the default staff space: the staff's ten spaces,
        /// never less than the number's height. The signatures window sizes its scroller to
        /// sixteen of these (D398 fifth amendment).
        /// </summary>
        public static double LaneHeightPx => LaneHeightFor(DefaultSpace);

        private static double LaneHeightFor(double sp)
            => Math.Ceiling(Math.Round(Math.Max(LaneHeightSpaces * sp, NumberFontSize * 1.6), 6));

        /// <summary>The width of a channel number drawn as the lane draws it.</summary>
        public static double NumberTextWidth(int channelIndex)
            => NumberText(channelIndex, Brushes.White, 1.0).WidthIncludingTrailingWhitespace;

        /// <summary>The channel's name as the lane writes it: trimmed; empty when it has none.</summary>
        public static string NameOf(BarSignatureLane lane) => (lane.ChannelName ?? string.Empty).Trim();

        /// <summary>The width of a channel name drawn as the lane draws it; zero for no name.</summary>
        public static double NameTextWidth(string name)
            => name.Length == 0 ? 0.0 : NameText(name, Brushes.White, 1.0).WidthIncludingTrailingWhitespace;

        /// <summary>
        /// Where the staff lines end, in pixels from the lane's left side: the number column,
        /// then the staff, no further (D398 sixth amendment). The channel's name begins
        /// <see cref="NameGapPx"/> after it.
        /// </summary>
        public double StaffRightPx
        {
            get
            {
                var lane = Lane;
                if (lane == null) return NumberLeftPadPx + NumberGapPx;
                double numberWidth = NumberWidth > 0 ? NumberWidth : NumberTextWidth(lane.ChannelIndex);
                double staff = StaffWidth > 0 ? StaffWidth : RequiredStaffWidth(lane, Space);
                return NumberLeftPadPx + numberWidth + NumberGapPx + staff;
            }
        }

        /// <summary>Where the channel's name begins, in pixels from the lane's left side.</summary>
        public double NameLeftPx => StaffRightPx + NameGapPx;

        protected override Size MeasureOverride(Size availableSize)
        {
            double sp = Space;
            var lane = Lane;
            if (lane == null) return new Size(NumberLeftPadPx + NumberGapPx, LaneHeightSpaces * sp);
            double height = LaneHeightFor(sp);
            double nameWidth = NameTextWidth(NameOf(lane));
            double width = nameWidth > 0
                ? NameLeftPx + nameWidth + LaneRightPadPx
                : StaffRightPx + LaneRightPadPx;
            return new Size(Math.Ceiling(width), height);
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            var lane = Lane;
            if (lane == null) return;

            double sp = Space;
            double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            double laneHeight = LaneHeightFor(sp);
            double bottom = (laneHeight - LaneHeightSpaces * sp) / 2.0 + StaffBottomSpaces * sp;
            double numberWidth = NumberWidth > 0 ? NumberWidth : NumberTextWidth(lane.ChannelIndex);
            double staffLeft = NumberLeftPadPx + numberWidth + NumberGapPx;
            double staffWidth = StaffWidth > 0 ? StaffWidth : RequiredStaffWidth(lane, sp);

            // The channel's number, in its colour, left-aligned at the lane's pad and
            // centred on the staff's middle line.
            var numberBrush = Frozen(new SolidColorBrush(NoteChannelColors.FillColor(lane.ChannelIndex)));
            var number = NumberText(lane.ChannelIndex, numberBrush, pixelsPerDip);
            double middleY = bottom - 2.0 * sp;
            dc.DrawText(number, new Point(NumberLeftPadPx, middleY - number.Height / 2.0));

            // The staff. Its lines end where the longest lane's signatures end, every lane
            // alike (D398 sixth amendment; the second amendment's lines to the window's
            // right side withdrawn).
            double staffRight = staffLeft + staffWidth;
            // D398 seventh amendment: under the pointer the lines and the name light up.
            Brush hover = HoverBrush;
            Pen linePen = IsHighlighted ? Frozen(new Pen(hover, 1.0)) : StaffLinePen;
            for (int line = 0; line < 5; line++)
            {
                double y = Math.Round(bottom - line * sp) + 0.5;
                dc.DrawLine(linePen, new Point(staffLeft, y), new Point(staffRight, y));
            }

            // The channel's name, right of the lines, centred on the staff's middle line,
            // in the glyphs' colour (D398 sixth amendment), lit under the pointer (seventh).
            string name = NameOf(lane);
            if (name.Length > 0)
            {
                var nameText = NameText(name, IsHighlighted ? hover : GlyphBrush, pixelsPerDip);
                dc.DrawText(nameText, new Point(staffRight + NameGapPx, middleY - nameText.Height / 2.0));
            }

            // The clef, on its reference line.
            double x = staffLeft + PadLeftSpaces * sp;
            string clefGlyph = ClefGlyph(lane.Clef);
            double clefY = bottom - KeySignatureSpelling.ClefLinePosition(lane.Clef) * (sp / 2.0);
            RowStaffGlyphs.DrawGlyph(dc, clefGlyph, x, clefY, sp, pixelsPerDip, GlyphBrush);
            x += RowStaffGlyphs.MeasureGlyphWidth(clefGlyph, sp) + GapSpaces * sp;

            // The key signature.
            var positions = KeySignatureSpelling.StaffPositions(lane.KeyFifths, lane.Clef);
            if (positions.Count > 0)
            {
                string accidental = lane.KeyFifths > 0 ? GlyphSharp : GlyphFlat;
                double accidentalWidth = RowStaffGlyphs.MeasureGlyphWidth(accidental, sp);
                Brush brush = lane.KeyIsNew ? HighlightBrush : GlyphBrush;
                foreach (int position in positions)
                {
                    double y = bottom - position * (sp / 2.0);
                    RowStaffGlyphs.DrawGlyph(dc, accidental, x, y, sp, pixelsPerDip, brush);
                    x += accidentalWidth + AccidentalGapSpaces * sp;
                }
                x += GapSpaces * sp;
            }

            // The time signature: the numerator centred on the fourth line, the
            // denominator on the second — the SMuFL digits are drawn centred on their
            // baseline, two spaces tall — both centred on one column.
            {
                string numerator = DigitGlyphs(lane.Time.BeatsPerMeasure);
                string denominator = DigitGlyphs(lane.Time.BeatUnit);
                double numeratorWidth = RowStaffGlyphs.MeasureGlyphWidth(numerator, sp);
                double denominatorWidth = RowStaffGlyphs.MeasureGlyphWidth(denominator, sp);
                double column = Math.Max(numeratorWidth, denominatorWidth);
                Brush brush = lane.TimeIsNew ? HighlightBrush : GlyphBrush;
                RowStaffGlyphs.DrawGlyph(dc, numerator, x + (column - numeratorWidth) / 2.0, bottom - 3.0 * sp, sp, pixelsPerDip, brush);
                RowStaffGlyphs.DrawGlyph(dc, denominator, x + (column - denominatorWidth) / 2.0, bottom - 1.0 * sp, sp, pixelsPerDip, brush);
            }
        }

        private static FormattedText NumberText(int channelIndex, Brush brush, double pixelsPerDip)
            => new(
                channelIndex.ToString(CultureInfo.InvariantCulture),
                CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                NumberTypeface, NumberFontSize, brush, pixelsPerDip);

        private static FormattedText NameText(string name, Brush brush, double pixelsPerDip)
            => new(
                name,
                CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                NameTypeface, NameFontSize, brush, pixelsPerDip);

        private static double TimeSignatureWidth(BarSignatureLane lane, double sp)
            => Math.Max(
                RowStaffGlyphs.MeasureGlyphWidth(DigitGlyphs(lane.Time.BeatsPerMeasure), sp),
                RowStaffGlyphs.MeasureGlyphWidth(DigitGlyphs(lane.Time.BeatUnit), sp));

        private static string DigitGlyphs(int value)
        {
            string digits = Math.Max(0, value).ToString(CultureInfo.InvariantCulture);
            var text = new System.Text.StringBuilder(digits.Length * 2);
            foreach (char d in digits)
                text.Append(char.ConvertFromUtf32(TimeSigDigitZero + (d - '0')));
            return text.ToString();
        }

        private static string ClefGlyph(ClefType clef) => clef switch
        {
            ClefType.TrebleG => GlyphGClef,
            ClefType.TrebleG_OctaveUp => GlyphGClef8va,
            ClefType.TrebleG_DoubleOctaveUp => GlyphGClef15ma,
            ClefType.TrebleG_OctaveDown => GlyphGClef8vb,
            ClefType.TrebleG_DoubleOctaveDown => GlyphGClef15mb,
            ClefType.AltoC or ClefType.TenorC or ClefType.SopranoC => GlyphCClef,
            ClefType.BassF or ClefType.BaritoneF => GlyphFClef,
            ClefType.BassF_OctaveUp => GlyphFClef8va,
            ClefType.BassF_OctaveDown => GlyphFClef8vb,
            _ => GlyphPercussionClef
        };

        private static T Frozen<T>(T freezable) where T : Freezable
        {
            freezable.Freeze();
            return freezable;
        }
    }
}
