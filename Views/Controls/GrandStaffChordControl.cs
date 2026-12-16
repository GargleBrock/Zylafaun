using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// A grand staff (treble staff above, bass staff below, joined by a brace and a system
    /// barline) displaying ONE chord as stemless black noteheads — the standard-notation
    /// counterpart of <see cref="ChordKeyboardControl"/>, whose <c>ChordPitches</c> list is
    /// this control's input. Display-only: a chord is a SET of MIDI pitches with no time,
    /// so there are no stems, rests, meters, or barlines beyond the system barline.
    ///
    /// <para><b>Staff split:</b> middle C (MIDI 60) and above draw on the treble staff,
    /// everything below on the bass staff. EVERY listed note draws (user ruling D91,
    /// 2026-08-02: the sounding column shows the notes exactly as they stand in the
    /// composition, nothing folded or dropped): where the content reaches past the
    /// former C2..B5 frame, the staff's headroom and footroom grow so the ledger lines
    /// carry to it, and the measured height grows with them. Content inside C2..B5
    /// keeps the frame's fixed minimums, so such a display is unchanged.</para>
    ///
    /// <para><b>Spelling — two inputs:</b> when <see cref="SpelledChord"/> is set, each
    /// note carries its own letter and accidental (the harmonic analyzer's key-aware
    /// spellings), the staff position follows the LETTER (C♭4 sits on the C position,
    /// not on B), and <see cref="ChordPitches"/> is ignored. When only
    /// <see cref="ChordPitches"/> is set, black-key pitches draw as sharps, matching the
    /// chord keyboard's pitch-name labels (C#, D#, …).</para>
    ///
    /// <para><b>Key signature (user ruling 2026-07-25 — the display observes it):</b>
    /// when <see cref="KeySignature"/> is set, its sharps/flats draw after each clef at
    /// the standard staff positions, and every accidental becomes signature-relative: a
    /// note whose spelling matches the signature for its letter draws a bare head; a
    /// note contradicting it draws its accidental, a NATURAL SIGN when the note itself
    /// is natural. With no signature the plain rule applies — Flat/Sharp/doubles draw
    /// their glyph, Natural/None draw bare.</para>
    ///
    /// <para><b>Collision rules:</b> within one staff, a notehead a second (or an
    /// enharmonic unison) from its lower neighbor is offset to the right of it — never two
    /// offset heads in a row. Accidentals sit left of the noteheads, staggered across up
    /// to three columns so vertically close accidentals do not overlap.</para>
    ///
    /// <para><b>Root-position display:</b> when <see cref="RootPositionChord"/> is set,
    /// those notes draw as translucent noteheads (<see cref="RootPositionBrush"/>) in a
    /// second column to the right of the sounding chord, behind its own accidental zone.
    /// With <see cref="RootPositionOutlineBrush"/> set (ruling D162, 2026-08-13), each
    /// head carries a closed border of that ink at its own edge — the colored fill
    /// shrinks inside it, the footprint unchanged — and the column's ledger lines draw
    /// in <see cref="StaffLineBrush"/> instead of the head's color.
    /// The whole column draws on ONE staff, completing there on ledger lines instead of
    /// crossing to the other staff (user ruling D59, 2026-07-31: G B D with the G on the
    /// bass clef draws the D above the B on the bass staff, the middle-C ledger line
    /// shown) — the staff needing fewer ledger lines, and on a tie the staff the stack's
    /// lowest note falls on by the middle-C split (D409, 2026-10-26).
    /// Its accidentals follow the succession rule (user ruling 2026-07-25): the two
    /// columns read like two chords following one another in a measure. A root note in
    /// the SAME note lane (same staff, same line or space) as a given-chord note does
    /// not re-draw a carried-over accidental; where its accidental differs it is drawn,
    /// with a natural sign when the root note is natural; a lane the given chord does
    /// not use is judged against the key signature (or, with none, against bare
    /// naturals).</para>
    ///
    /// <para><b>Sizing:</b> every drawn length is linear in the staff space, so the
    /// control fits itself to whatever size the host gives (the largest staff space whose
    /// full drawing fits), and centers the drawing in any leftover room. An unbounded host
    /// uses <see cref="StaffSpace"/> directly — the same scheme as
    /// <see cref="VoiceStaffControl"/>. <see cref="StaffScale"/> (D59 amendment,
    /// 2026-07-31) draws the whole staff at a fraction of that fitted size: the control
    /// keeps its full width and its staff lines run all the way across it, the drawing
    /// anchors left, and the control's height shrinks by the same fraction.</para>
    /// </summary>
    public class GrandStaffChordControl : FrameworkElement
    {
        #region Bravura glyphs

        // The shipped SMuFL font (a loose file beside the exe): one em = one staff height
        // (4 spaces), glyphs registered on the baseline at their attachment point. File
        // URI, not a pack URI, so it also resolves in offscreen render harnesses (same
        // lesson as VoiceStaffControl and SeriesStaffLaneControl).
        private static readonly FontFamily BravuraFamily =
            new(new Uri(AppContext.BaseDirectory), "./Resources/Fonts/#Bravura");
        private static readonly Typeface BravuraTypeface =
            new(BravuraFamily, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

        private const string GlyphBrace = "\uE000";
        private const string GlyphClefG = "\uE050";           // reference loop on the G4 line
        private const string GlyphClefF = "\uE062";           // reference dots around the F3 line
        private const string GlyphNoteheadBlack = "\uE0A4";
        private const string GlyphAccidentalFlat = "\uE260";
        private const string GlyphAccidentalNatural = "\uE261";
        private const string GlyphAccidentalSharp = "\uE262";
        private const string GlyphAccidentalDoubleSharp = "\uE263";
        private const string GlyphAccidentalDoubleFlat = "\uE264";

        #endregion

        #region Pitch mapping

        /// <summary>Lowest drawable pitch (C2) — the chord keyboard's bottom row.</summary>
        public const int LowestMidiPitch = ChordKeyboardControl.LowestMidiPitch;

        /// <summary>Count of drawable semitones (C2..B5) — the chord keyboard's row count.</summary>
        public const int PitchRowCount = ChordKeyboardControl.PitchRowCount;

        // Diatonic letter step of each pitch class (C=0 … B=6); the sharped classes sit on
        // their natural's step and carry the sharp accidental.
        private static readonly int[] LetterStepOfPitchClass =
            { 0, 0, 1, 1, 2, 3, 3, 4, 4, 5, 5, 6 };

        private static readonly bool[] IsSharpPitchClass =
            { false, true, false, true, false, false, true, false, true, false, true, false };

        // Bottom staff line as an absolute diatonic index (octave*7 + letter step):
        // treble bottom line = E4, bass bottom line = G2 (same values as VoiceStaffControl).
        private const int TrebleBottomDiatonic = 30;
        private const int BassBottomDiatonic = 18;

        // Standard key-signature staff positions on the TREBLE staff, indexed by letter
        // step (C=0 … B=6); the bass staff uses the same values minus 2 (a third lower).
        // Sharps sit at F5 C5 G5 D5 A4 E5 B4; flats at B4 E5 A4 D5 G4 C5 F4.
        private static readonly int[] SharpSignatureTreblePosByLetter = { 5, 6, 7, 8, 9, 3, 4 };
        private static readonly int[] FlatSignatureTreblePosByLetter = { 5, 6, 7, 1, 2, 3, 4 };

        /// <summary>Absolute diatonic index (octave*7 + letter step) of a MIDI pitch.</summary>
        private static int DiatonicOfPitch(int pitch) =>
            (pitch / 12 - 1) * 7 + LetterStepOfPitchClass[pitch % 12];

        /// <summary>Semitones a spelled accidental raises (+) or lowers (−) its letter.</summary>
        private static int MidiOffsetOf(SpelledAccidental a) => a switch
        {
            SpelledAccidental.Flat => -1,
            SpelledAccidental.Sharp => 1,
            SpelledAccidental.DoubleFlat => -2,
            SpelledAccidental.DoubleSharp => 2,
            _ => 0
        };

        /// <summary>Glyph a spelled accidental draws, or null for a bare notehead.</summary>
        private static string? AccidentalGlyphOf(SpelledAccidental a) => a switch
        {
            SpelledAccidental.Flat => GlyphAccidentalFlat,
            SpelledAccidental.Sharp => GlyphAccidentalSharp,
            SpelledAccidental.DoubleFlat => GlyphAccidentalDoubleFlat,
            SpelledAccidental.DoubleSharp => GlyphAccidentalDoubleSharp,
            _ => null
        };

        #endregion

        #region Vertical frame (staff spaces from the drawing's top edge)

        // MINIMUM headroom above the treble top line: B5 sits 1.5 spaces above it (its
        // ledger line is A5's). MINIMUM footroom below the bass bottom line: C2 sits 2
        // spaces below it, on the second ledger line. The gap between the staves leaves
        // middle C's ledger line (1 space below the treble staff) clear of the bass staff.
        // A note past either minimum grows the room to its own ledger position plus one
        // clear space (user ruling D91, 2026-08-02: every listed note draws).
        private const double MinSpacesAboveTrebleTop = 2.5;
        private const double StaffGapSpaces = 4.0;
        private const double MinSpacesBelowBassBottom = 3.0;

        private static double ContentHeightSpaces(double headroom, double footroom) =>
            headroom + 4.0 + StaffGapSpaces + 4.0 + footroom;

        private static double TrebleBottomLineY(double sp, double y0, double headroom) => y0 + (headroom + 4.0) * sp;
        private static double BassBottomLineY(double sp, double y0, double headroom) => y0 + (headroom + 8.0 + StaffGapSpaces) * sp;

        /// <summary>
        /// The vertical room the current content needs: headroom above the treble top
        /// line and footroom below the bass bottom line, in staff spaces — the fixed
        /// minimums, grown to one clear space past the farthest notehead (given chord
        /// and root-position column both). Content-dependent, which is why the three
        /// note-list properties affect measure.
        /// </summary>
        private (double Headroom, double Footroom) VerticalRoomSpaces()
        {
            double headroom = MinSpacesAboveTrebleTop;
            double footroom = MinSpacesBelowBassBottom;
            var (heads, ghostHeads) = PlaceContent();
            foreach (var h in heads.Concat(ghostHeads))
            {
                // Bass top line to treble top line = 4 staff spaces + the gap; the same
                // distance separates the two bottom lines.
                double crossStaff = StaffGapSpaces + 4.0;
                double aboveTrebleTop = (h.StaffPosition - 8) / 2.0 - (h.OnTreble ? 0.0 : crossStaff);
                double belowBassBottom = -h.StaffPosition / 2.0 - (h.OnTreble ? crossStaff : 0.0);
                headroom = Math.Max(headroom, aboveTrebleTop + 1.0);
                footroom = Math.Max(footroom, belowBassBottom + 1.0);
            }
            return (headroom, footroom);
        }

        #endregion

        #region Public surface

        /// <summary>
        /// The displayed chord as MIDI pitch values (order irrelevant — a chord is a set;
        /// <see cref="ChordKeyboardControl.ChordPitches"/> can be assigned directly). Null
        /// or empty shows the bare grand staff. Every pitch draws — the staff grows ledger
        /// room to reach it (D91) — so the content affects measure.
        /// </summary>
        public static readonly DependencyProperty ChordPitchesProperty =
            DependencyProperty.Register(
                nameof(ChordPitches),
                typeof(IReadOnlyList<int>),
                typeof(GrandStaffChordControl),
                new FrameworkPropertyMetadata(null,
                    FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

        /// <inheritdoc cref="ChordPitchesProperty"/>
        public IReadOnlyList<int>? ChordPitches
        {
            get => (IReadOnlyList<int>?)GetValue(ChordPitchesProperty);
            set => SetValue(ChordPitchesProperty, value);
        }

        /// <summary>Accidental of a spelled note. None and Natural are one spelling state
        /// (a natural note); whether any glyph draws depends on the key signature and, for
        /// the root-position column, the succession rule (see class notes).</summary>
        public enum SpelledAccidental { None, Natural, Flat, Sharp, DoubleFlat, DoubleSharp }

        /// <summary>One spelled chord note: the sounding MIDI pitch, the letter step of
        /// its spelling (0 = C … 6 = B), and its accidental. The staff position follows
        /// the spelling: C♭4 (MIDI 59) sits on the C position, not on B.</summary>
        /// <summary>One spelled note for the staff. <paramref name="NoteColor"/>
        /// (D100, 2026-08-04): the color of the channel HOLDING this tone —
        /// the root-position column draws the notehead in it so each tone of
        /// the set maps back to the voice that sounds it; null keeps the
        /// column's own ink. In the given-chord column a color marks the ROOT
        /// (ruling D250, 2026-08-27): the head draws in it with the
        /// root-position column's translucency and border; unmarked heads pass
        /// null and stay the column's solid ink.</summary>
        public readonly record struct SpelledChordNote(
            int MidiPitch, int LetterStep, SpelledAccidental Accidental,
            Color? NoteColor = null);

        /// <summary>
        /// The displayed chord as spelled notes (letter + accidental per note — the
        /// harmonic analyzer's key-aware spellings). When non-null this is what the staff
        /// draws and <see cref="ChordPitches"/> is ignored; a host sets it back to null to
        /// return to MIDI-only display. Every note draws — the staff grows ledger room to
        /// reach it (D91) — so the content affects measure.
        /// </summary>
        public static readonly DependencyProperty SpelledChordProperty =
            DependencyProperty.Register(
                nameof(SpelledChord),
                typeof(IReadOnlyList<SpelledChordNote>),
                typeof(GrandStaffChordControl),
                new FrameworkPropertyMetadata(null,
                    FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

        /// <inheritdoc cref="SpelledChordProperty"/>
        public IReadOnlyList<SpelledChordNote>? SpelledChord
        {
            get => (IReadOnlyList<SpelledChordNote>?)GetValue(SpelledChordProperty);
            set => SetValue(SpelledChordProperty, value);
        }

        /// <summary>One key-signature accidental: the letter it applies to (0 = C … 6 = B)
        /// and the accidental (Sharp or Flat; doubles accepted). List order is the drawing
        /// order after each clef.</summary>
        public readonly record struct KeySignatureAccidental(int LetterStep, SpelledAccidental Accidental);

        /// <summary>
        /// The key signature: drawn after each clef at the standard staff positions, and
        /// the baseline every accidental is judged against (see class notes). Null or
        /// empty = no signature. Changes the layout width (the signature takes a slot),
        /// so it affects measure.
        /// </summary>
        public static readonly DependencyProperty KeySignatureProperty =
            DependencyProperty.Register(
                nameof(KeySignature),
                typeof(IReadOnlyList<KeySignatureAccidental>),
                typeof(GrandStaffChordControl),
                new FrameworkPropertyMetadata(null,
                    FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

        /// <inheritdoc cref="KeySignatureProperty"/>
        public IReadOnlyList<KeySignatureAccidental>? KeySignature
        {
            get => (IReadOnlyList<KeySignatureAccidental>?)GetValue(KeySignatureProperty);
            set => SetValue(KeySignatureProperty, value);
        }

        /// <summary>
        /// The analyzer's ROOT-POSITION arrangement of the chord, drawn as translucent
        /// noteheads (<see cref="RootPositionBrush"/>) in a second column right of the
        /// sounding chord, with accidentals under the succession rule (see class notes).
        /// Null or empty draws nothing. Every note draws — the staff grows ledger room
        /// to reach it (D91) — so the content affects measure.
        /// </summary>
        public static readonly DependencyProperty RootPositionChordProperty =
            DependencyProperty.Register(
                nameof(RootPositionChord),
                typeof(IReadOnlyList<SpelledChordNote>),
                typeof(GrandStaffChordControl),
                new FrameworkPropertyMetadata(null,
                    FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

        /// <inheritdoc cref="RootPositionChordProperty"/>
        public IReadOnlyList<SpelledChordNote>? RootPositionChord
        {
            get => (IReadOnlyList<SpelledChordNote>?)GetValue(RootPositionChordProperty);
            set => SetValue(RootPositionChordProperty, value);
        }

        // Default root-position ink: the app's teal highlight (#1DB8C0) at 60% opacity.
        private static readonly SolidColorBrush DefaultRootPositionBrush =
            new(Color.FromArgb(0x99, 0x1D, 0xB8, 0xC0));

        static GrandStaffChordControl()
        {
            DefaultRootPositionBrush.Freeze();
        }

        /// <summary>Brush for the root-position noteheads and their ledger lines: a partly
        /// transparent version of the app's teal highlight.</summary>
        public static readonly DependencyProperty RootPositionBrushProperty = DependencyProperty.Register(
            nameof(RootPositionBrush), typeof(Brush), typeof(GrandStaffChordControl),
            new FrameworkPropertyMetadata(DefaultRootPositionBrush, FrameworkPropertyMetadataOptions.AffectsRender));
        public Brush RootPositionBrush { get => (Brush)GetValue(RootPositionBrushProperty); set => SetValue(RootPositionBrushProperty, value); }

        /// <summary>
        /// Border ink for the root-position noteheads (ruling D162, 2026-08-13; the
        /// cursor-chord window sets black). When set, each root-position notehead draws a
        /// CLOSED border of this brush at the head's own edge WITHOUT growing it — the
        /// head's colored ink is the same glyph shrunk inside the border, so the head's
        /// footprint and the layout are exactly the plain glyph's — and the column's
        /// ledger lines draw in <see cref="StaffLineBrush"/> like the staff's own lines,
        /// not in the head's color. Null (the default) keeps the older rendering: plain
        /// borderless heads, ledger lines in the head's ink (the Harmonic Analyzer
        /// Studio's dark plate keeps this).
        /// </summary>
        public static readonly DependencyProperty RootPositionOutlineBrushProperty = DependencyProperty.Register(
            nameof(RootPositionOutlineBrush), typeof(Brush), typeof(GrandStaffChordControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        public Brush? RootPositionOutlineBrush { get => (Brush?)GetValue(RootPositionOutlineBrushProperty); set => SetValue(RootPositionOutlineBrushProperty, value); }

        /// <summary>Staff-space height in device-independent pixels, used only when the host
        /// puts no bound on the control's size; a bounded host refits it (see class notes).</summary>
        public static readonly DependencyProperty StaffSpaceProperty = DependencyProperty.Register(
            nameof(StaffSpace), typeof(double), typeof(GrandStaffChordControl),
            new FrameworkPropertyMetadata(8.0,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));
        public double StaffSpace { get => (double)GetValue(StaffSpaceProperty); set => SetValue(StaffSpaceProperty, value); }

        /// <summary>
        /// Fraction of the fitted size the staff draws at (D59 amendment, 2026-07-31;
        /// clamped to 0.05..1.0). Below 1.0 the whole drawing — staff spacing, clefs,
        /// noteheads — is that fraction of the size the width fit would give, the drawing
        /// anchors at the left edge, the staff lines still run the control's full width,
        /// and the control's measured height shrinks by the same fraction. 1.0 (the
        /// default) is the unchanged fit-and-center behavior.
        /// </summary>
        public static readonly DependencyProperty StaffScaleProperty = DependencyProperty.Register(
            nameof(StaffScale), typeof(double), typeof(GrandStaffChordControl),
            new FrameworkPropertyMetadata(1.0,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));
        public double StaffScale { get => (double)GetValue(StaffScaleProperty); set => SetValue(StaffScaleProperty, value); }

        private double ClampedStaffScale() => Math.Clamp(StaffScale, 0.05, 1.0);

        /// <summary>Brush for the clefs, brace, noteheads, accidentals, and system barline.</summary>
        public static readonly DependencyProperty NotationBrushProperty = DependencyProperty.Register(
            nameof(NotationBrush), typeof(Brush), typeof(GrandStaffChordControl),
            new FrameworkPropertyMetadata(new SolidColorBrush(Color.FromRgb(0xDD, 0xDD, 0xDD)), FrameworkPropertyMetadataOptions.AffectsRender));
        public Brush NotationBrush { get => (Brush)GetValue(NotationBrushProperty); set => SetValue(NotationBrushProperty, value); }

        /// <summary>Brush for the ten staff lines and the ledger lines.</summary>
        public static readonly DependencyProperty StaffLineBrushProperty = DependencyProperty.Register(
            nameof(StaffLineBrush), typeof(Brush), typeof(GrandStaffChordControl),
            new FrameworkPropertyMetadata(new SolidColorBrush(Color.FromRgb(0x96, 0x96, 0x96)), FrameworkPropertyMetadataOptions.AffectsRender));
        public Brush StaffLineBrush { get => (Brush)GetValue(StaffLineBrushProperty); set => SetValue(StaffLineBrushProperty, value); }

        #endregion

        #region Horizontal frame (constant ratios: DIPs per staff space)

        // Every glyph advance width scales linearly with the font size, so each width is a
        // constant multiple of the staff space. Measured once at a reference size.
        private static double _headWPerSp, _accRegularMaxWPerSp, _gClefWPerSp, _fClefWPerSp;
        private static double _braceNaturalWPerSp, _braceNaturalHPerSp, _braceBoundsTopPerSp;
        private static bool _ratiosReady;

        // Fixed horizontal slots, in staff spaces (left to right): brace, staff-line start
        // (= system barline), clefs, accidental zone (three stagger columns), notehead base
        // column, offset-head room, right pad.
        private const double BraceGapSpaces = 0.3;      // brace right edge → system barline
        private const double ClefIndentSpaces = 0.8;    // barline → clef left edge
        // Widest clef right edge → accidental zone. Tightened 1.2 → 0.4 → 0.2 by the
        // user's 2026-07-25 rulings ("closer to the clefs", then "slide a bit left").
        private const double ClefToAccZoneSpaces = 0.2;
        // Given chord's offset-head column → the root-position column's accidental zone.
        private const double ChordToRootGapSpaces = 0.5;
        private const double AccColumnGapSpaces = 0.25; // gap between accidental stagger columns
        private const double RightPadSpaces = 1.2;
        // Key-signature slot: lead-in from the clef, then one step per signature accidental.
        private const double SignatureLeadSpaces = 0.3;
        private const double SignatureStepSpaces = 1.05;

        private static void EnsureRatios()
        {
            if (_ratiosReady) return;
            const double refSp = 8.0;

            _headWPerSp = MeasureGlyphWidth(GlyphNoteheadBlack, refSp) / refSp;
            // The accidental stagger columns are sized to the regular accidentals; the
            // rare double flat right-aligns in its column and may overhang a little left.
            _accRegularMaxWPerSp = new[]
            {
                MeasureGlyphWidth(GlyphAccidentalFlat, refSp),
                MeasureGlyphWidth(GlyphAccidentalSharp, refSp),
                MeasureGlyphWidth(GlyphAccidentalDoubleSharp, refSp)
            }.Max() / refSp;
            _gClefWPerSp = MeasureGlyphWidth(GlyphClefG, refSp) / refSp;
            _fClefWPerSp = MeasureGlyphWidth(GlyphClefF, refSp) / refSp;

            // The brace glyph's natural ink bounds (it is drawn scaled to span the system,
            // so the layout needs its aspect, not its advance width).
            var braceGeo = BuildGlyphGeometry(GlyphBrace, refSp, 0, 0);
            if (braceGeo != null && !braceGeo.Bounds.IsEmpty && braceGeo.Bounds.Height > 0)
            {
                _braceNaturalWPerSp = braceGeo.Bounds.Width / refSp;
                _braceNaturalHPerSp = braceGeo.Bounds.Height / refSp;
                _braceBoundsTopPerSp = braceGeo.Bounds.Top / refSp;
            }
            else
            {
                // Font missing (should not happen): keep layout sane, skip the brace ink.
                _braceNaturalWPerSp = 0.5;
                _braceNaturalHPerSp = 4.0;
                _braceBoundsTopPerSp = -4.0;
            }

            _ratiosReady = true;
        }

        // System height the brace spans: treble top line → bass bottom line = 12 spaces.
        private static double BraceScaledWPerSp() => _braceNaturalWPerSp * (12.0 / _braceNaturalHPerSp);
        private static double StaffLineStartXPerSp() => BraceScaledWPerSp() + BraceGapSpaces;
        private static double AccZoneWidthPerSp() => 3 * (_accRegularMaxWPerSp + AccColumnGapSpaces);
        private static double ClefRightXPerSp() =>
            StaffLineStartXPerSp() + ClefIndentSpaces + Math.Max(_gClefWPerSp, _fClefWPerSp);

        // The layout width depends on the key signature (0..7 accidentals wide), so the
        // slots from the signature rightward are per-instance, not cached ratios.
        private double SignatureWidthPerSp()
        {
            int count = KeySignature?.Count ?? 0;
            return count == 0 ? 0 : SignatureLeadSpaces + count * SignatureStepSpaces;
        }
        private double ChordColumnXPerSp() =>
            ClefRightXPerSp() + SignatureWidthPerSp() + ClefToAccZoneSpaces + AccZoneWidthPerSp();
        // The root-position display's column: right of the given chord's two head columns
        // and behind its own three-column accidental zone (slid right, ruling 2026-07-25).
        private double RootColumnXPerSp() =>
            ChordColumnXPerSp() + 2 * _headWPerSp + ChordToRootGapSpaces + AccZoneWidthPerSp();
        private double ContentWidthPerSp() => RootColumnXPerSp() + 2 * _headWPerSp + RightPadSpaces;

        #endregion

        #region Sizing

        protected override Size MeasureOverride(Size availableSize)
        {
            EnsureRatios();
            var (headroom, footroom) = VerticalRoomSpaces();
            double contentHeightSp = ContentHeightSpaces(headroom, footroom);
            double sp = FitSp(availableSize, contentHeightSp);
            // The width claims the FULL fitted layout even under a StaffScale below 1.0 —
            // the staff lines run all the way across it — while the height shrinks with
            // the scaled drawing.
            return new Size(ContentWidthPerSp() * sp, contentHeightSp * sp * ClampedStaffScale());
        }

        // The UNSCALED fit: the largest staff space whose full-width drawing fits the box,
        // judged with the height the SCALED drawing will occupy at the current content's
        // vertical room. Drawing lengths use FitSp(...) * ClampedStaffScale().
        private double FitSp(Size box, double contentHeightSp)
        {
            double byWidth = double.IsInfinity(box.Width) ? double.PositiveInfinity : box.Width / ContentWidthPerSp();
            double byHeight = double.IsInfinity(box.Height)
                ? double.PositiveInfinity
                : box.Height / (contentHeightSp * ClampedStaffScale());
            double sp = Math.Min(byWidth, byHeight);
            if (double.IsInfinity(sp)) sp = StaffSpace;
            return Math.Clamp(sp, 2.0, 200.0);
        }

        #endregion

        #region Render

        // One drawn notehead: pitch, staff position, resolved coordinates.
        private sealed class HeadPlacement
        {
            public int Pitch;
            public bool OnTreble;
            public int StaffPosition;      // half-space steps above the staff's bottom line
            public double X;               // notehead left edge
            public double Y;               // notehead vertical center (= baseline)
            public bool OffsetSide;        // second/unison cluster: head sits right of the base column
            public SpelledAccidental Accidental; // the spelling (drives the lane succession rule)
            public string? AccidentalGlyph; // null = bare notehead
            public double AccidentalX;     // meaningful only when AccidentalGlyph is set
            public Color? NoteColor;       // D100: the holding channel's color; null = the column's ink
        }

        /// <summary>Staff placement of one spelled note: the LETTER decides the staff
        /// position (the letter's natural pitch decides its octave), the accidental
        /// decides the glyph; the staff split follows the sounding pitch.</summary>
        private static HeadPlacement PlaceSpelledNote(SpelledChordNote n) =>
            PlaceSpelledNoteOnStaff(n, n.MidiPitch >= 60);

        /// <summary>The same placement with the staff CHOSEN by the caller — the
        /// root-position column puts its whole stack on one staff (ruling D59; which
        /// one, D409), so notes above middle C can sit on the bass staff on ledger
        /// lines, and vice versa.
        private static HeadPlacement PlaceSpelledNoteOnStaff(SpelledChordNote n, bool onTreble)
        {
            int letter = Math.Clamp(n.LetterStep, 0, 6);
            int naturalMidi = n.MidiPitch - MidiOffsetOf(n.Accidental);
            int diatonic = (naturalMidi / 12 - 1) * 7 + letter;
            return new HeadPlacement
            {
                Pitch = n.MidiPitch,
                OnTreble = onTreble,
                StaffPosition = diatonic - (onTreble ? TrebleBottomDiatonic : BassBottomDiatonic),
                Accidental = n.Accidental,
                AccidentalGlyph = AccidentalGlyphOf(n.Accidental),
                NoteColor = n.NoteColor
            };
        }

        /// <summary>Lane accidental state a spelled note establishes: a bare head means
        /// natural, so None and Natural are the same state.</summary>
        private static SpelledAccidental EffectiveAccidental(SpelledAccidental a) =>
            a == SpelledAccidental.None ? SpelledAccidental.Natural : a;

        /// <summary>Letter step (0 = C … 6 = B) of a placed head, from its staff position.</summary>
        private static int LetterOf(HeadPlacement h)
        {
            int diatonic = h.StaffPosition + (h.OnTreble ? TrebleBottomDiatonic : BassBottomDiatonic);
            return ((diatonic % 7) + 7) % 7;
        }

        /// <summary>Accidental glyph a note needs against an established accidental state
        /// (a key-signature letter state or a carried-over lane state): matching state ⇒
        /// none; differing ⇒ the note's own glyph, a natural sign when the note itself is
        /// natural.</summary>
        private static string? GlyphAgainst(SpelledAccidental establishedState, SpelledAccidental noteAccidental)
        {
            var eff = EffectiveAccidental(noteAccidental);
            if (eff == establishedState) return null;
            return eff == SpelledAccidental.Natural ? GlyphAccidentalNatural : AccidentalGlyphOf(eff);
        }

        /// <summary>
        /// Cluster rule per staff, walking ascending staff position (spelling can reorder
        /// positions relative to MIDI order): a head a second (or a unison position) above
        /// its neighbor moves right of the base column; never two offset heads in a row.
        /// Same rule as VoiceStaffControl.
        /// </summary>
        private static void ApplyClusterOffsets(List<HeadPlacement> heads)
        {
            foreach (var staffHeads in new[]
            {
                heads.Where(h => !h.OnTreble).OrderBy(h => h.StaffPosition).ThenBy(h => h.Pitch).ToList(),
                heads.Where(h => h.OnTreble).OrderBy(h => h.StaffPosition).ThenBy(h => h.Pitch).ToList()
            })
                for (int i = 1; i < staffHeads.Count; i++)
                    if (staffHeads[i].StaffPosition - staffHeads[i - 1].StaffPosition <= 1 && !staffHeads[i - 1].OffsetSide)
                        staffHeads[i].OffsetSide = true;
        }

        /// <summary>
        /// Staff placement (staff choice and staff position; no coordinates yet) of the
        /// current content — the given chord and the root-position column. Shared by the
        /// measure pass, whose vertical room depends on how far the content reaches
        /// (ruling D91: every listed note draws), and the render pass.
        /// </summary>
        private (List<HeadPlacement> Heads, List<HeadPlacement> GhostHeads) PlaceContent()
        {
            List<HeadPlacement> heads;
            var spelled = SpelledChord;
            if (spelled != null && spelled.Count > 0)
            {
                // Spelled path: placement per PlaceSpelledNote (letter decides position).
                heads = spelled
                    .Where(n => n.MidiPitch is >= 0 and <= 127)
                    .Select(PlaceSpelledNote)
                    .ToList();
            }
            else
            {
                // MIDI-only path: sharp-default spelling, matching the chord keyboard's labels.
                heads = (ChordPitches ?? Array.Empty<int>())
                    .Where(p => p is >= 0 and <= 127)
                    .Distinct()
                    .OrderBy(p => p)
                    .Select(p =>
                    {
                        bool onTreble = p >= 60;
                        bool sharp = IsSharpPitchClass[p % 12];
                        return new HeadPlacement
                        {
                            Pitch = p,
                            OnTreble = onTreble,
                            StaffPosition = DiatonicOfPitch(p) - (onTreble ? TrebleBottomDiatonic : BassBottomDiatonic),
                            Accidental = sharp ? SpelledAccidental.Sharp : SpelledAccidental.None,
                            AccidentalGlyph = sharp ? GlyphAccidentalSharp : null
                        };
                    })
                    .ToList();
            }

            var ghostNotes = (RootPositionChord ?? Array.Empty<SpelledChordNote>())
                .Where(n => n.MidiPitch is >= 0 and <= 127)
                .ToList();
            bool ghostOnTreble = RootPositionStackOnTreble(ghostNotes);
            var ghostHeads = ghostNotes
                .Select(n => PlaceSpelledNoteOnStaff(n, ghostOnTreble))
                .ToList();
            return (heads, ghostHeads);
        }

        /// <summary>
        /// The staff the root-position stack draws on. D59: the whole stack completes on
        /// ONE staff, on ledger lines if need be. D409 (2026-10-26, his Mozart 39 bar-4
        /// report: B♭3 D4 F4 A♭4 climbed three ledger lines up from the bass staff, every
        /// note between the staves): that staff is the one needing FEWER ledger lines;
        /// on a tie, the staff the lowest note falls on by the middle-C split (D59's
        /// rule as it stood).
        /// </summary>
        internal static bool RootPositionStackOnTreble(IReadOnlyList<SpelledChordNote> notes)
        {
            if (notes.Count == 0) return false;
            int onTreble = LedgerLinesNeeded(notes, onTreble: true);
            int onBass = LedgerLinesNeeded(notes, onTreble: false);
            if (onTreble != onBass) return onTreble < onBass;
            return notes.Min(n => n.MidiPitch) >= 60;
        }

        /// <summary>The ledger lines the notes need together on the given staff: the
        /// deepest head below sets those under the staff, the highest head above sets
        /// those over it (the same lines <c>DrawLedgers</c> draws).</summary>
        internal static int LedgerLinesNeeded(IReadOnlyList<SpelledChordNote> notes, bool onTreble)
        {
            int below = 0, above = 0;
            foreach (var n in notes)
            {
                int pos = PlaceSpelledNoteOnStaff(n, onTreble).StaffPosition;
                if (pos <= -2) below = Math.Max(below, -pos / 2);
                if (pos >= 10) above = Math.Max(above, (pos - 8) / 2);
            }
            return below + above;
        }

        protected override void OnRender(DrawingContext dc)
        {
            EnsureRatios();
            double scale = ClampedStaffScale();
            var (headroom, footroom) = VerticalRoomSpaces();
            double contentHeightSp = ContentHeightSpaces(headroom, footroom);
            double sp = FitSp(new Size(ActualWidth, ActualHeight), contentHeightSp) * scale;
            // Below full scale the drawing anchors left (the staff lines continue to the
            // right edge — see lineEndX); at full scale it centers as always.
            double x0 = scale < 1.0 ? 0 : Math.Max(0, (ActualWidth - ContentWidthPerSp() * sp) / 2);
            double y0 = Math.Max(0, (ActualHeight - contentHeightSp * sp) / 2);
            double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            var ink = NotationBrush;

            double trebleBottomY = TrebleBottomLineY(sp, y0, headroom);
            double bassBottomY = BassBottomLineY(sp, y0, headroom);
            double YOf(bool onTreble, int pos) => (onTreble ? trebleBottomY : bassBottomY) - pos * (sp / 2.0);

            double lineStartX = x0 + StaffLineStartXPerSp() * sp;
            double lineEndX = scale < 1.0 ? ActualWidth : x0 + ContentWidthPerSp() * sp;
            double headW = _headWPerSp * sp;
            double chordColumnX = x0 + ChordColumnXPerSp() * sp;

            // Ledger lines a head needs, centered on the head, in the given pen.
            void DrawLedgers(HeadPlacement h, Pen pen)
            {
                double headCenterX = h.X + headW / 2.0;
                double ledgerHalf = headW * 0.85;
                for (int lp = -2; lp >= h.StaffPosition; lp -= 2)
                {
                    double ly = YOf(h.OnTreble, lp);
                    dc.DrawLine(pen, new Point(headCenterX - ledgerHalf, ly), new Point(headCenterX + ledgerHalf, ly));
                }
                for (int lp = 10; lp <= h.StaffPosition; lp += 2)
                {
                    double ly = YOf(h.OnTreble, lp);
                    dc.DrawLine(pen, new Point(headCenterX - ledgerHalf, ly), new Point(headCenterX + ledgerHalf, ly));
                }
            }

            var staffPen = new Pen(StaffLineBrush, 0.13 * sp);
            var ledgerPen = new Pen(StaffLineBrush, 0.16 * sp);
            var barlinePen = new Pen(ink, 0.16 * sp);

            // Crisp staff lines and system barline.
            var guidelines = new GuidelineSet();
            for (int line = 0; line <= 8; line += 2)
            {
                guidelines.GuidelinesY.Add(YOf(true, line) + staffPen.Thickness / 2);
                guidelines.GuidelinesY.Add(YOf(false, line) + staffPen.Thickness / 2);
            }
            guidelines.GuidelinesX.Add(lineStartX + barlinePen.Thickness / 2);
            dc.PushGuidelineSet(guidelines);

            for (int line = 0; line <= 8; line += 2)
            {
                double ty = YOf(true, line);
                double by = YOf(false, line);
                dc.DrawLine(staffPen, new Point(lineStartX, ty), new Point(lineEndX, ty));
                dc.DrawLine(staffPen, new Point(lineStartX, by), new Point(lineEndX, by));
            }
            // System barline: treble top line down to bass bottom line.
            dc.DrawLine(barlinePen, new Point(lineStartX, YOf(true, 8)), new Point(lineStartX, YOf(false, 0)));
            dc.Pop();

            // The brace, scaled to span exactly from the treble top line to the bass bottom line.
            DrawBrace(dc, ink, x0, YOf(true, 8), 12.0 * sp);

            // Clefs: G clef baseline on the G4 line (treble position 2), F clef baseline on
            // the F3 line (bass position 6).
            double clefX = lineStartX + ClefIndentSpaces * sp;
            DrawGlyph(dc, GlyphClefG, clefX, YOf(true, 2), sp, ink, pixelsPerDip);
            DrawGlyph(dc, GlyphClefF, clefX, YOf(false, 6), sp, ink, pixelsPerDip);

            // ------------------------------------------------------------ key signature
            // Drawn after each clef at the standard positions; also folded into a
            // per-letter state table that the accidental rules below judge against.
            var signature = KeySignature;
            var signatureByLetter = new SpelledAccidental[7];
            Array.Fill(signatureByLetter, SpelledAccidental.Natural);
            if (signature != null && signature.Count > 0)
            {
                double sigX = x0 + (ClefRightXPerSp() + SignatureLeadSpaces) * sp;
                foreach (var entry in signature)
                {
                    int letter = Math.Clamp(entry.LetterStep, 0, 6);
                    string? glyph = AccidentalGlyphOf(entry.Accidental);
                    if (glyph == null) continue;
                    signatureByLetter[letter] = EffectiveAccidental(entry.Accidental);
                    bool flatFamily = entry.Accidental is SpelledAccidental.Flat or SpelledAccidental.DoubleFlat;
                    int treblePos = (flatFamily ? FlatSignatureTreblePosByLetter : SharpSignatureTreblePosByLetter)[letter];
                    DrawGlyph(dc, glyph, sigX, YOf(true, treblePos), sp, ink, pixelsPerDip);
                    DrawGlyph(dc, glyph, sigX, YOf(false, treblePos - 2), sp, ink, pixelsPerDip);
                    sigX += SignatureStepSpaces * sp;
                }
            }

            // ---------------------------------------------------------------- the chord
            // Laid out FIRST (drawn last): the root-position display's accidental rule
            // needs to know which note lanes the given chord occupies. The placement
            // (shared with the measure pass) is in PlaceContent.
            var (heads, ghostHeads) = PlaceContent();

            ApplyClusterOffsets(heads);
            foreach (var h in heads)
            {
                h.Y = YOf(h.OnTreble, h.StaffPosition);
                h.X = chordColumnX + (h.OffsetSide ? headW : 0);
                // Signature-relative accidental (with no signature every letter state is
                // Natural, which reproduces the plain rule the placement assigned).
                h.AccidentalGlyph = GlyphAgainst(signatureByLetter[LetterOf(h)], h.Accidental);
            }
            AssignAccidentalColumns(heads, chordColumnX - AccColumnGapSpaces * sp, sp);

            // -------------------------------------------------- root-position display
            if (ghostHeads.Count > 0)
            {
                double rootColumnX = x0 + RootColumnXPerSp() * sp;
                ApplyClusterOffsets(ghostHeads);
                foreach (var h in ghostHeads)
                {
                    h.Y = YOf(h.OnTreble, h.StaffPosition);
                    h.X = rootColumnX + (h.OffsetSide ? headW : 0);
                }

                // Accidental succession rule (user ruling 2026-07-25): the two columns
                // read like two chords following one another in a measure. A root note in
                // the SAME note lane (same staff, same line or space) as a given-chord
                // note inherits that lane's accidental state: the same accidental carries
                // over and is not re-drawn; a different one is drawn, with a NATURAL sign
                // where the root note is natural. A lane holding several different
                // accidentals in the given chord (an enharmonic-unison cluster) settles
                // nothing, so the root note's accidental is drawn explicitly. A lane the
                // given chord does not use is judged against the key signature for its
                // letter (Natural everywhere when there is no signature).
                var laneAccidentals = new Dictionary<(bool OnTreble, int StaffPosition), HashSet<SpelledAccidental>>();
                foreach (var m in heads)
                {
                    var lane = (m.OnTreble, m.StaffPosition);
                    if (!laneAccidentals.TryGetValue(lane, out var set))
                        laneAccidentals[lane] = set = new HashSet<SpelledAccidental>();
                    set.Add(EffectiveAccidental(m.Accidental));
                }
                foreach (var g in ghostHeads)
                {
                    var eff = EffectiveAccidental(g.Accidental);
                    if (laneAccidentals.TryGetValue((g.OnTreble, g.StaffPosition), out var laneState))
                        g.AccidentalGlyph =
                            laneState.Count == 1 && laneState.Contains(eff) ? null   // carried over
                            : eff == SpelledAccidental.Natural ? GlyphAccidentalNatural
                            : AccidentalGlyphOf(eff);
                    else
                        g.AccidentalGlyph = GlyphAgainst(signatureByLetter[LetterOf(g)], g.Accidental);
                }

                AssignAccidentalColumns(ghostHeads, rootColumnX - AccColumnGapSpaces * sp, sp);

                // Ghost ink first, so the given chord's solid ink draws over it if they touch.
                // D100 (2026-08-04): a head carrying its holding channel's color draws in
                // that color at the column's own translucency, so each tone of the
                // root-position set maps back to the voice sounding it; a head with no
                // color keeps the column's teal.
                var ghostBrush = RootPositionBrush;
                byte ghostAlpha = (ghostBrush as SolidColorBrush)?.Color.A ?? 0x99;
                Brush BrushFor(HeadPlacement h)
                {
                    if (h.NoteColor is not Color c) return ghostBrush;
                    var b = new SolidColorBrush(Color.FromArgb(ghostAlpha, c.R, c.G, c.B));
                    b.Freeze();
                    return b;
                }
                // D162: with an outline brush set, the column's ledger lines are staff
                // furniture — the staff-line ink — not note color.
                var outline = RootPositionOutlineBrush;
                foreach (var h in ghostHeads)
                    DrawLedgers(h, outline != null ? ledgerPen : new Pen(BrushFor(h), 0.16 * sp));
                foreach (var h in ghostHeads)
                {
                    var headBrush = BrushFor(h);
                    if (h.AccidentalGlyph != null)
                        DrawGlyph(dc, h.AccidentalGlyph, h.AccidentalX, h.Y, sp, headBrush, pixelsPerDip);
                    if (outline != null)
                        DrawBorderedNotehead(dc, h.X, h.Y, sp, headBrush, outline, pixelsPerDip);
                    else
                        DrawGlyph(dc, GlyphNoteheadBlack, h.X, h.Y, sp, headBrush, pixelsPerDip);
                }
            }

            // Given chord: ledger lines first, then accidentals, then the noteheads.
            // A given-chord head carrying a color (ruling D250, 2026-08-27: the
            // cursor-chord window marks the ROOT's sounding heads) draws exactly as the
            // root-position column draws its heads — the color at that column's
            // translucency, its accidental in the same ink, the head bordered by
            // RootPositionOutlineBrush when that is set. A head with no color keeps the
            // column's solid ink; its ledger lines are staff furniture either way.
            byte markAlpha = (RootPositionBrush as SolidColorBrush)?.Color.A ?? 0x99;
            Brush GivenBrush(HeadPlacement h)
            {
                if (h.NoteColor is not Color c) return ink;
                var b = new SolidColorBrush(Color.FromArgb(markAlpha, c.R, c.G, c.B));
                b.Freeze();
                return b;
            }
            foreach (var h in heads)
                DrawLedgers(h, ledgerPen);
            foreach (var h in heads)
            {
                var headBrush = GivenBrush(h);
                if (h.AccidentalGlyph != null)
                    DrawGlyph(dc, h.AccidentalGlyph, h.AccidentalX, h.Y, sp, headBrush, pixelsPerDip);
                if (h.NoteColor != null && RootPositionOutlineBrush is Brush outlineInk)
                    DrawBorderedNotehead(dc, h.X, h.Y, sp, headBrush, outlineInk, pixelsPerDip);
                else
                    DrawGlyph(dc, GlyphNoteheadBlack, h.X, h.Y, sp, headBrush, pixelsPerDip);
            }
        }

        /// <summary>
        /// Accidental stagger for one column of heads: walk top-down; each accidental
        /// takes the rightmost of three columns whose previous occupant is at least 3
        /// staff spaces above it (a glyph is about 2.5 spaces tall); all full ⇒ the
        /// column with the most room. Each glyph right-aligns toward the noteheads;
        /// the first column's right edge is <paramref name="firstColumnRightEdge"/>.
        /// </summary>
        private static void AssignAccidentalColumns(List<HeadPlacement> heads, double firstColumnRightEdge, double sp)
        {
            double colStep = (_accRegularMaxWPerSp + AccColumnGapSpaces) * sp;
            var lastYInColumn = new double[] { double.NegativeInfinity, double.NegativeInfinity, double.NegativeInfinity };
            foreach (var h in heads.OrderBy(x => x.Y))
            {
                if (h.AccidentalGlyph == null) continue;
                int column = -1;
                for (int c = 0; c < 3 && column < 0; c++)
                    if (h.Y - lastYInColumn[c] >= 3.0 * sp) column = c;
                if (column < 0)
                {
                    column = 0;
                    for (int c = 1; c < 3; c++)
                        if (lastYInColumn[c] < lastYInColumn[column]) column = c;
                }
                lastYInColumn[column] = h.Y;
                h.AccidentalX = firstColumnRightEdge - column * colStep - MeasureGlyphWidth(h.AccidentalGlyph, sp);
            }
        }

        /// <summary>Draws the brace with its ink scaled to exactly the given height, its top at
        /// <paramref name="topY"/> and its left edge at <paramref name="leftX"/>.</summary>
        private void DrawBrace(DrawingContext dc, Brush ink, double leftX, double topY, double targetHeight)
        {
            var geo = BuildGlyphGeometry(GlyphBrace, 8.0, 0, 0);
            if (geo == null || geo.Bounds.IsEmpty || geo.Bounds.Height <= 0) return;

            double scale = targetHeight / geo.Bounds.Height;
            var t = new TransformGroup();
            t.Children.Add(new TranslateTransform(-geo.Bounds.X, -geo.Bounds.Y));
            t.Children.Add(new ScaleTransform(scale, scale));
            t.Children.Add(new TranslateTransform(leftX, topY));
            var placed = geo.Clone();
            placed.Transform = t;
            placed.Freeze();
            dc.DrawGeometry(ink, null, placed);
        }

        private static void DrawGlyph(DrawingContext dc, string glyph, double x, double baselineY,
            double sp, Brush brush, double pixelsPerDip)
        {
            var ft = new FormattedText(glyph, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                BravuraTypeface, 4 * sp, brush, pixelsPerDip);
            dc.DrawText(ft, new Point(x, baselineY - ft.Baseline));
        }

        // D162: the border's width, in staff spaces (floored at one device pixel so it
        // never vanishes at small staff sizes). It is INSIDE the head's footprint.
        private const double HeadBorderSpaces = 0.15;

        /// <summary>
        /// A notehead with a closed border that does not grow it (ruling D162): the
        /// glyph's own ink geometry is stroked in <paramref name="outline"/> and filled
        /// with <paramref name="fill"/>, CLIPPED to the glyph — the stroke's outer half
        /// falls outside the clip and is cut away, so the border lies entirely inside
        /// the head's normal edge and the colored fill is what shrinks to make room.
        /// The head's footprint, and so the layout, are exactly the plain glyph's.
        /// </summary>
        private static void DrawBorderedNotehead(DrawingContext dc, double x, double baselineY,
            double sp, Brush fill, Brush outline, double pixelsPerDip)
        {
            var ft = new FormattedText(GlyphNoteheadBlack, CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight, BravuraTypeface, 4 * sp, fill, pixelsPerDip);
            var geo = ft.BuildGeometry(new Point(x, baselineY - ft.Baseline));
            if (geo == null || geo.Bounds.IsEmpty)
            {
                dc.DrawText(ft, new Point(x, baselineY - ft.Baseline));
                return;
            }

            double border = Math.Max(HeadBorderSpaces * sp, 1.0);
            var pen = new Pen(outline, 2.0 * border) { LineJoin = PenLineJoin.Round };
            dc.PushClip(geo);
            dc.DrawGeometry(fill, pen, geo);
            dc.Pop();
        }

        private static double MeasureGlyphWidth(string glyph, double sp)
        {
            var ft = new FormattedText(glyph, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                BravuraTypeface, 4 * sp, Brushes.Black, 1.0);
            return ft.WidthIncludingTrailingWhitespace;
        }

        /// <summary>Ink geometry of a glyph at staff space <paramref name="sp"/>, origin at the
        /// text position — used where exact ink bounds matter (the brace).</summary>
        private static Geometry? BuildGlyphGeometry(string glyph, double sp, double x, double y)
        {
            var ft = new FormattedText(glyph, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                BravuraTypeface, 4 * sp, Brushes.Black, 1.0);
            return ft.BuildGeometry(new Point(x, y));
        }

        #endregion
    }
}
