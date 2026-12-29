using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Zylafaun.Models;
using Zylafaun.Models.Theory;
using Zylafaun.Services;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Notation;
using Zylafaun.Views.Controls;

namespace Zylafaun.Views.Dialogs
{
    /// <summary>
    /// The bar-signatures editor (his orders 2026-10-24, D399 with its amendments): one of
    /// the house dialogs, opened by a click on a staff in the signatures window. It holds the
    /// clef, left of the clicked staff, which is redrawn as the choices change; a drop list of
    /// all our meters with its switch To the next change / This measure only and the Start and
    /// End measures the meter is written over (third amendment); the key as three joined drop
    /// lists — letter A to G, then natural / sharp / flat, then the mode (Major, Minor, and
    /// since D399 fourth amendment the six modes drawn as letters, authentic and plagal) — with a
    /// switch, Start and End of its own, as the meter's (eleventh amendment), and its
    /// switches This staff / All staves and Start of the measure / Before the clicked note (the
    /// measure then appears under the staff and a click on one of its notes marks the point).
    /// Above the meter, with two or more styles in the composition, stands the style with the same
    /// switches, Start and End as the key's (D599 first amendment).
    /// OK (D399 tenth amendment) and the green check return the requested values in
    /// <see cref="Result"/> — refusing, with a message, what cannot be written — and Cancel and
    /// the red X return nothing. Writing them is <see cref="BarSignatureEditor"/>'s.
    /// </summary>
    public partial class BarSignatureEditDialog : DialogLiteWindow
    {
        private static readonly string[] Accidentals = { "♮", "♯", "♭" };

        /// <summary>One entry of the Mode list: the name shown, the key's mode name, and for a
        /// mode drawn as a letter its form, authentic or plagal.</summary>
        internal sealed record ModeChoice(string Display, string Mode, ModeAmbitus Ambitus)
        {
            public override string ToString() => Display;
        }

        /// <summary>
        /// The Mode list (D399 fourth amendment, his "For now, yes", 2026-12-12): Major and
        /// Minor, then the six modes drawn as letters, each authentic and then plagal under
        /// its Hypo- name: the entries of the Sketch's Key list, in its order and by its names
        /// (<see cref="Models.Sketch.SketchSignatures.KeyModes"/>), without Locrian, which has
        /// no letter.
        /// </summary>
        internal static readonly IReadOnlyList<ModeChoice> Modes = Zylafaun.Models.Sketch.SketchSignatures.KeyModes
            .Where(m => IdiomSignature.IsTonalMode(m.Mode) || IdiomSignature.IsLetteredMode(m.Mode))
            .Select(m => new ModeChoice(m.Display, m.Mode, m.Plagal ? ModeAmbitus.Plagal : ModeAmbitus.Authentic))
            .ToList();

        /// <summary>
        /// The Mode list's entry for a key in force: a mode drawn as a letter by its name and
        /// form; Major or Minor for a tonal key; none (−1, the list blank) for any other mode;
        /// Major where no key governs the staff.
        /// </summary>
        internal static int ModeIndexOf(KeySignature? key, ModeAmbitus? ambitus)
        {
            if (key is not { } k) return 0;
            if (IdiomSignature.IsLetteredMode(k.Mode))
            {
                var form = ambitus ?? ModeAmbitus.Authentic;
                for (int i = 0; i < Modes.Count; i++)
                    if (Modes[i].Mode == k.Mode && Modes[i].Ambitus == form) return i;
                return -1;
            }
            return KeySignatureSpelling.IsMinorMode(k.Mode) switch { false => 0, true => 1, null => -1 };
        }

        private static readonly (ClefType Clef, string Name)[] Clefs =
        {
            (ClefType.TrebleG, "Treble"),
            (ClefType.TrebleG_OctaveUp, "Treble 8va"),
            (ClefType.TrebleG_DoubleOctaveUp, "Treble 15ma"),
            (ClefType.TrebleG_OctaveDown, "Treble 8vb"),
            (ClefType.TrebleG_DoubleOctaveDown, "Treble 15mb"),
            (ClefType.SopranoC, "Soprano"),
            (ClefType.AltoC, "Alto"),
            (ClefType.TenorC, "Tenor"),
            (ClefType.BaritoneF, "Baritone"),
            (ClefType.BassF, "Bass"),
            (ClefType.BassF_OctaveUp, "Bass 8va"),
            (ClefType.BassF_OctaveDown, "Bass 8vb"),
            (ClefType.Percussion, "Percussion"),
        };

        private static readonly Brush HighlightBrush = Frozen(new SolidColorBrush(Color.FromRgb(0x1D, 0xDD, 0xE0)));

        private readonly BarSignatureLane _initial;
        private readonly Composition _composition;
        private readonly Measure _measure;
        private readonly IReadOnlyList<MeterChoice> _meters;
        private readonly int _initialMeterIndex;
        private readonly int _initialLetter;
        private readonly int _initialAlteration;
        private readonly int _initialModeIndex;

        /// <summary>The run of one meter that holds this measure, by measure number, when the dialog opened.</summary>
        private readonly int _runFirst, _runLast;

        private bool _loading;
        private bool _meterTouched, _keyTouched, _clefTouched;
        /// <summary>True once a number has been typed into Start or End; the boxes are then left as typed.</summary>
        private bool _spanTyped;
        private bool _throughNextChange = true;
        /// <summary>The measures the key in the lists stood in on this staff when the dialog opened
        /// (D399 eleventh amendment); the key lane's Start and End work as the meter's.</summary>
        private readonly int _keyRunFirst, _keyRunLast;
        private bool _keySpanTyped;
        private bool _keyThroughNextChange = true;
        private bool _allStaves;
        private bool _beforeNote;
        private ulong? _clickedOffset;
        private Rect? _clickedBounds;

        /// <summary>The composition's styles, offered when there are two or more and the channel is a voice.</summary>
        private readonly List<StyleChoice> _styles;
        private readonly bool _offersStyle;
        /// <summary>The style in force on this staff at the measure's end when the dialog opened, and the measures it stood in.</summary>
        private readonly int? _initialStyle;
        private readonly int _styleRunFirst, _styleRunLast;
        private bool _styleSpanTyped;
        private bool _styleThroughNextChange = true;
        private bool _styleAllStaves;
        private bool _styleBeforeNote;

        /// <summary>The requested values, valid after the dialog returns true.</summary>
        public BarSignatureEdit? Result { get; private set; }

        /// <param name="libraryMeters">The meter library to offer; null takes the app's
        /// (<see cref="MeterRegistry"/>). Tests pass their own.</param>
        public BarSignatureEditDialog(BarSignatureLane lane, Composition composition, Measure measure,
            IEnumerable<ZyMeter>? libraryMeters = null)
        {
            InitializeComponent();
            ConfineToScreen = true;
            _initial = lane ?? throw new ArgumentNullException(nameof(lane));
            _composition = composition ?? throw new ArgumentNullException(nameof(composition));
            _measure = measure ?? throw new ArgumentNullException(nameof(measure));
            DialogTitle = $"Signatures: Measure {measure.MeasureNumber}, Channel {lane.ChannelIndex}";   // D398 ninth amendment
            HelpButtonToolTipText =
                "Changes this channel's signatures at this measure. The staff at the top shows the " +
                "result as you choose. The style, shown when the composition has two or more, has its own Start and End and " +
                "goes on this staff or on all staves. The meter is one for all staves, written into every measure " +
                "from Start to End. The key has its own Start and End, and goes on this staff " +
                "or on all staves, at a measure's start or before a note you click. The clef is " +
                "this staff's. OK or the green check writes what you changed; Cancel or the red X leaves " +
                "everything as it was.";

            _meters = BarSignatureEditor.MeterChoices(composition, measure,
                libraryMeters ?? MeterRegistry.Instance.GetAllMeters(), out _initialMeterIndex);
            (_runFirst, _runLast) = composition.MeterRunAround(measure.MeasureNumber)
                ?? (measure.MeasureNumber, measure.MeasureNumber);

            // The lists open on the key in force at the measure's end, as the lane shows it.
            (_keyRunFirst, _keyRunLast) = KeySpans.RunAround(composition, lane.ChannelIndex,
                measure.StartTime + Math.Max(1UL, measure.Duration) - 1);

            _offersStyle = composition.Idioms.AssignedCount > 1 && ScoreStyles.VoiceChannels(composition).Contains(lane.ChannelIndex);
            _styles = _offersStyle ? ScoreStyles.Choices(composition.Idioms) : new List<StyleChoice>();
            ulong styleAt = measure.StartTime + Math.Max(1UL, measure.Duration) - 1;
            _initialStyle = _offersStyle ? ScoreStyles.InForce(composition, lane.ChannelIndex, styleAt)?.Id : null;
            (_styleRunFirst, _styleRunLast) = _offersStyle ? ScoreStyles.RunAround(composition, lane.ChannelIndex, styleAt) : (1, 1);

            var key = lane.Key ?? new KeySignature(0, "Major");
            (_initialLetter, _initialAlteration) = KeySignatureSpelling.SpellTonic(key);   // the stored name (D404)
            _initialModeIndex = ModeIndexOf(lane.Key, lane.KeyAmbitus);

            _loading = true;
            try
            {
                if (_offersStyle)
                {
                    StyleList.ItemsSource = _styles;
                    StyleList.Width = StyleList.WidthFor(_styles.Select(s => s.Name));
                    StyleList.SelectedIndex = _styles.FindIndex(s => s.Id == _initialStyle);
                    FillStyleSpan();
                }
                else
                {
                    foreach (UIElement e in new UIElement[] { StyleLabel, StyleList, StyleSpan, StyleSwitches })
                        e.Visibility = Visibility.Collapsed;
                }

                MeterList.ItemsSource = _meters;
                MeterList.SelectedIndex = _initialMeterIndex;
                FillSpan();

                LetterList.ItemsSource = KeySignatureSpelling.Letters;
                LetterList.SelectedIndex = _initialLetter;
                AccidentalList.ItemsSource = Accidentals;
                AccidentalList.SelectedIndex = _initialAlteration switch { 1 => 1, -1 => 2, _ => 0 };
                ModeList.ItemsSource = Modes;
                ModeList.SelectedIndex = _initialModeIndex;
                FillKeySpan();

                ClefList.ItemsSource = Clefs.Select(c => c.Name).ToList();
                int clefIndex = Array.FindIndex(Clefs, c => c.Clef == lane.Clef);
                if (clefIndex < 0) clefIndex = lane.Clef == ClefType.PercussionWithDrumMap ? Clefs.Length - 1 : 0;
                ClefList.SelectedIndex = clefIndex;

                // An unpitched channel has no key signature and no pitched clef to set.
                if (!lane.IsPitched)
                {
                    foreach (UIElement e in new UIElement[] { KeyLabel, KeyLists, KeySpan, KeySwitches, ClefLane })
                        e.Visibility = Visibility.Collapsed;
                }

                int index = IndexOf(composition.Measures, measure);
                MeasureStaff.SetSource(composition.Measures, lane.ChannelIndex, lane.Clef);
                MeasureStaff.DisplayedMeasureIndex = Math.Max(0, index);
            }
            finally { _loading = false; }

            UpdatePreview();
        }

        // ------------------------------------------------------------------ the choices

        private MeterChoice? ChosenMeter => MeterList.SelectedItem as MeterChoice;

        private bool MeterChangedFromInitial => _meterTouched && ChosenMeter != null && MeterList.SelectedIndex != _initialMeterIndex;

        /// <summary>The Start and End boxes as measure numbers; null while either is not a whole number.</summary>
        private (int First, int Last)? TypedSpan
            => int.TryParse(StartBox.Text.Trim(), out int first) && int.TryParse(EndBox.Text.Trim(), out int last)
                ? (first, last)
                : null;

        /// <summary>The boxes no longer show the run of the meter this measure stood in when the dialog opened.</summary>
        private bool SpanChangedFromInitial => _spanTyped && TypedSpan != (_runFirst, _runLast);

        /// <summary>A meter is to be written: another meter picked, or the span typed into Start and End.</summary>
        private bool MeterWriteRequested => ChosenMeter != null && (MeterChangedFromInitial || SpanChangedFromInitial);

        /// <summary>The staff at the top shows the picked meter when it is to be written into this measure.</summary>
        private bool TimeRequested
            => MeterChangedFromInitial
               && (TypedSpan is not { } span || (span.First <= _measure.MeasureNumber && _measure.MeasureNumber <= span.Last));

        private bool _filling;

        /// <summary>
        /// Fills Start and End, unless a number has been typed there. Before another meter is
        /// picked, with the switch at To the next change, they show where the meter now in this
        /// measure begins and ends. Otherwise Start is this measure, and End is the last measure
        /// before the meter already differs (To the next change) or this measure (This measure only).
        /// </summary>
        private void FillSpan()
        {
            if (_spanTyped) return;
            int here = _measure.MeasureNumber;
            (int first, int last) = !MeterChangedFromInitial && _throughNextChange
                ? (_runFirst, _runLast)
                : (here, _throughNextChange ? _runLast : here);
            _filling = true;
            try
            {
                StartBox.Text = first.ToString();
                EndBox.Text = last.ToString();
            }
            finally { _filling = false; }
        }

        /// <summary>The key lane's Start and End boxes as measure numbers; null while either is not a whole number.</summary>
        private (int First, int Last)? TypedKeySpan
            => int.TryParse(KeyStartBox.Text.Trim(), out int first) && int.TryParse(KeyEndBox.Text.Trim(), out int last)
                ? (first, last)
                : null;

        /// <summary>The key is written over the measures named in the boxes: numbers were typed there, or
        /// the switch stands at This measure only. Otherwise it stands to each staff's next change.</summary>
        private bool KeyMeasuresNamed => _keySpanTyped || !_keyThroughNextChange;

        private bool IsInPiece((int First, int Last) span)
            => span.First >= 1 && span.Last <= _composition.Measures.Count && span.First <= span.Last;

        /// <summary>
        /// Fills the key lane's Start and End as <see cref="FillSpan"/> does the meter's: as the key
        /// now stands until another one is asked for; then from this measure to the last measure before
        /// the staff's key changes again, or this measure alone. A key put before the clicked note
        /// begins in this measure, whatever was typed.
        /// </summary>
        private void FillKeySpan()
        {
            int here = _measure.MeasureNumber;
            KeyStartBox.IsEnabled = !_beforeNote;
            bool asItStands = _keyThroughNextChange && !KeyPicked && !_allStaves && !_beforeNote;
            (int first, int last) = asItStands
                ? (_keyRunFirst, _keyRunLast)
                : (here, _keyThroughNextChange ? KeySpans.RunAround(_composition, _initial.ChannelIndex, KeyPoint).Last : here);
            _filling = true;
            try
            {
                if (!_keySpanTyped || _beforeNote) KeyStartBox.Text = first.ToString();
                if (!_keySpanTyped) KeyEndBox.Text = last.ToString();
            }
            finally { _filling = false; }
        }

        // ------------------------------------------------------------------ the style (D599 first amendment)

        private int? ChosenStyle => (StyleList.SelectedItem as StyleChoice)?.Id;

        private bool StylePicked => ChosenStyle is int id && id != _initialStyle;

        /// <summary>The style lane's Start and End boxes as measure numbers; null while either is not a whole number.</summary>
        private (int First, int Last)? TypedStyleSpan
            => int.TryParse(StyleStartBox.Text.Trim(), out int first) && int.TryParse(StyleEndBox.Text.Trim(), out int last)
                ? (first, last)
                : null;

        /// <summary>The style is written over the measures named in the boxes, as <see cref="KeyMeasuresNamed"/>.</summary>
        private bool StyleMeasuresNamed => _styleSpanTyped || !_styleThroughNextChange;

        /// <summary>A style is requested when another was picked, or when the one shown is to go on all
        /// staves, before a note or over the measures typed.</summary>
        private bool StyleRequested
            => _offersStyle && ChosenStyle != null
               && (StylePicked || _styleAllStaves || _styleBeforeNote
                   || (_styleSpanTyped && TypedStyleSpan != (_styleRunFirst, _styleRunLast)));

        /// <summary>The point the style is to change at, in chronons from the piece's start.</summary>
        private ulong StylePoint => _measure.StartTime + (_styleBeforeNote && _clickedOffset is { } clicked ? clicked : 0);

        /// <summary>Fills the style lane's Start and End as <see cref="FillKeySpan"/> does the key's.</summary>
        private void FillStyleSpan()
        {
            if (!_offersStyle) return;
            int here = _measure.MeasureNumber;
            StyleStartBox.IsEnabled = !_styleBeforeNote;
            bool asItStands = _styleThroughNextChange && !StylePicked && !_styleAllStaves && !_styleBeforeNote;
            (int first, int last) = asItStands
                ? (_styleRunFirst, _styleRunLast)
                : (here, _styleThroughNextChange ? ScoreStyles.RunAround(_composition, _initial.ChannelIndex, StylePoint).Last : here);
            _filling = true;
            try
            {
                if (!_styleSpanTyped || _styleBeforeNote) StyleStartBox.Text = first.ToString();
                if (!_styleSpanTyped) StyleEndBox.Text = last.ToString();
            }
            finally { _filling = false; }
        }

        private void StyleList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_loading) FillStyleSpan();
        }

        private void StyleSpanBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (!_loading && !_filling) _styleSpanTyped = true;
        }

        private void StyleScopeToggle_Click(object sender, RoutedEventArgs e)
        {
            _styleThroughNextChange = !_styleThroughNextChange;
            SetSwitch(StyleScopeToggle, !_styleThroughNextChange, "To the next change", "This measure only");
            _styleSpanTyped = false;
            FillStyleSpan();
        }

        private void StyleStavesToggle_Click(object sender, RoutedEventArgs e)
        {
            _styleAllStaves = !_styleAllStaves;
            SetSwitch(StyleStavesToggle, _styleAllStaves, "This staff", "All staves");
            FillStyleSpan();
        }

        private void StyleAtToggle_Click(object sender, RoutedEventArgs e)
        {
            _styleBeforeNote = !_styleBeforeNote;
            SetSwitch(StyleAtToggle, _styleBeforeNote, "Start of the measure", "Before the clicked note");
            ShowMeasureToClick();
            FillStyleSpan();
        }

        /// <summary>The measure stands under the staff while the key or the style is to begin before a clicked note.</summary>
        private void ShowMeasureToClick()
        {
            MeasureHost.Visibility = _beforeNote || _styleBeforeNote ? Visibility.Visible : Visibility.Collapsed;
            DrawClickedNote();
        }

        // ------------------------------------------------------------------ the key

        /// <summary>The key part of what OK writes, as the dialog stands; the measures only where they are in the piece.</summary>
        private BarSignatureEdit KeyEdit(KeySignature? key)
        {
            var span = KeyMeasuresNamed && TypedKeySpan is { } typed && IsInPiece(typed) ? typed : ((int First, int Last)?)null;
            return new BarSignatureEdit(null, false, key, null,
                KeyAllStaves: _allStaves,
                KeyOffset: KeyPoint - _measure.StartTime,
                KeyAmbitus: ChosenAmbitus,
                KeyFirst: span?.First,
                KeyLast: span?.Last);
        }

        private KeySignature? ChosenKey
        {
            get
            {
                if (LetterList.SelectedIndex < 0 || ModeList.SelectedIndex < 0) return null;
                int alteration = AccidentalList.SelectedIndex switch { 1 => 1, 2 => -1, _ => 0 };
                // The letter and accidental chosen are kept as the tonic's name (D404).
                return KeySignatureSpelling.KeyOf(LetterList.SelectedIndex, alteration, Modes[ModeList.SelectedIndex].Mode);
            }
        }

        /// <summary>Authentic or plagal, as the Mode list's entry names it.</summary>
        private ModeAmbitus ChosenAmbitus
            => ModeList.SelectedIndex >= 0 ? Modes[ModeList.SelectedIndex].Ambitus : ModeAmbitus.Authentic;

        private bool KeyChangedFromInitial
            => LetterList.SelectedIndex != _initialLetter
               || (AccidentalList.SelectedIndex switch { 1 => 1, 2 => -1, _ => 0 }) != _initialAlteration
               || ModeList.SelectedIndex != _initialModeIndex;

        /// <summary>Another key than the one the dialog opened on has been picked in the lists.</summary>
        private bool KeyPicked => _keyTouched && KeyChangedFromInitial;

        /// <summary>A key is requested when the lists were changed, or when it is to go on all
        /// staves, before a note or over the measures typed — then even this staff's own key is
        /// written there.</summary>
        private bool KeyRequested
            => _initial.IsPitched
               && (KeyPicked || _allStaves || _beforeNote || (_keySpanTyped && TypedKeySpan != (_keyRunFirst, _keyRunLast)));

        private ClefType ChosenClef
            => ClefList.SelectedIndex >= 0 && ClefList.SelectedIndex < Clefs.Length
                ? Clefs[ClefList.SelectedIndex].Clef
                : _initial.Clef;

        private bool ClefRequested => _initial.IsPitched && _clefTouched && ChosenClef != _initial.Clef;

        // ------------------------------------------------------------------ handlers

        private void MeterList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            _meterTouched = true;
            FillSpan();
            UpdatePreview();
        }

        private void SpanBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_loading || _filling) return;
            _spanTyped = true;
            UpdatePreview();
        }

        private void KeyList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            _keyTouched = true;
            FillKeySpan();
            UpdatePreview();
        }

        private void KeySpanBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_loading || _filling) return;
            _keySpanTyped = true;
            UpdatePreview();
        }

        private void KeyScopeToggle_Click(object sender, RoutedEventArgs e)
        {
            _keyThroughNextChange = !_keyThroughNextChange;
            SetSwitch(KeyScopeToggle, !_keyThroughNextChange, "To the next change", "This measure only");
            _keySpanTyped = false;
            FillKeySpan();
            UpdatePreview();
        }

        private void ClefList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            _clefTouched = true;
            UpdatePreview();
        }

        private void ScopeToggle_Click(object sender, RoutedEventArgs e)
        {
            _throughNextChange = !_throughNextChange;
            SetSwitch(ScopeToggle, !_throughNextChange, "To the next change", "This measure only");
            // The switch fills Start and End again, over whatever was typed there.
            _spanTyped = false;
            FillSpan();
            UpdatePreview();
        }

        private void StavesToggle_Click(object sender, RoutedEventArgs e)
        {
            if (KeyGoesOnEveryStaffByRule) return;
            _allStaves = !_allStaves;
            FillKeySpan();
            UpdatePreview();
        }

        /// <summary>The point the key is to change at, in chronons from the piece's start.</summary>
        private ulong KeyPoint => _measure.StartTime + (_beforeNote && _clickedOffset is { } clicked ? clicked : 0);

        /// <summary>
        /// D408 seventh amendment (his rule 2026-11-22, "in a modal piece, all staves share the
        /// same mode"): the key in the lists goes on every pitched staff whatever the switch
        /// says, because it is a mode or because another staff stands in a mode at that point, or
        /// anywhere in the measures the key is written over.
        /// His report 2026-12-12 ("The 'this staff' toggle button does nothing. Changes are
        /// applied to every staff"): the switch then reads All staves and is not to be changed,
        /// so that it says what OK will do.
        /// </summary>
        internal bool KeyGoesOnEveryStaffByRule
        {
            get
            {
                if (!_initial.IsPitched) return false;
                var key = ChosenKey ?? new KeySignature(0, "Major");
                var edit = KeyEdit(key);
                return ModalStaves.KeyGoesOnEveryStaff(_composition,
                    BarSignatureEditor.KeyPointOf(_composition, _measure.MeasureNumber, edit),
                    IdiomSignature.FromKey(key, ChosenAmbitus),
                    except: _initial.ChannelIndex,
                    until: BarSignatureEditor.KeyEndOf(_composition, edit));
            }
        }

        /// <summary>The key goes on every pitched staff: chosen with the switch, or by the rule.</summary>
        private bool KeyOnAllStaves => _allStaves || KeyGoesOnEveryStaffByRule;

        /// <summary>The This staff / All staves switch as it stands: All staves, and fixed,
        /// while the rule puts the key on every staff; else as last chosen.</summary>
        private void ShowStavesSwitch()
        {
            bool byRule = KeyGoesOnEveryStaffByRule;
            SetSwitch(StavesToggle, _allStaves || byRule, "This staff", "All staves");
            StavesToggle.IsEnabled = !byRule;
        }

        private void AtToggle_Click(object sender, RoutedEventArgs e)
        {
            _beforeNote = !_beforeNote;
            SetSwitch(AtToggle, _beforeNote, "Start of the measure", "Before the clicked note");
            ShowMeasureToClick();
            FillKeySpan();
            UpdatePreview();
        }

        private static void SetSwitch(Button button, bool alternate, string initialLabel, string alternateLabel)
        {
            SplitBorderToggle.SetState(button, alternate ? SplitBorderToggleState.Alternate : SplitBorderToggleState.Initial);
            button.Content = alternate ? alternateLabel : initialLabel;
        }

        /// <summary>The wheel would page the measure staff to other measures; this dialog is about one.</summary>
        private void MeasureStaff_PreviewMouseWheel(object sender, MouseWheelEventArgs e) => e.Handled = true;

        /// <summary>
        /// A click on a note of the measure marks the point the change of key or style stands before: the
        /// note under the pointer, else the nearest note across, within reach. Rests are not taken.
        /// </summary>
        private void MeasureStaff_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (!_beforeNote && !_styleBeforeNote) return;
            var p = e.GetPosition(MeasureStaff);
            var notes = MeasureStaff.Records.Where(r => !r.IsRest).ToList();
            if (notes.Count == 0) return;

            var hit = notes.FirstOrDefault(r => Inflate(r.Bounds, 3).Contains(p))
                ?? notes.OrderBy(r => Math.Abs(r.Bounds.X + r.Bounds.Width / 2 - p.X)).First();
            if (Math.Abs(hit.Bounds.X + hit.Bounds.Width / 2 - p.X) > 24) return;

            // Every head of a chord column shares the onset; outline them all.
            ulong offset = hit.Source.StartTime;
            var column = notes.Where(r => r.Source.StartTime == offset).Select(r => r.Bounds).ToList();
            var box = column[0];
            foreach (var r in column.Skip(1)) box.Union(r);

            _clickedOffset = offset;
            _clickedBounds = box;
            e.Handled = true;
            DrawClickedNote();
            FillKeySpan();
            FillStyleSpan();
            UpdatePreview();
        }

        /// <summary>The clicked note's outline in the highlight colour, while the measure shows.</summary>
        private void DrawClickedNote()
        {
            MeasureOverlay.Children.Clear();
            if ((!_beforeNote && !_styleBeforeNote) || _clickedBounds is not { } b) return;
            var outline = new Rectangle
            {
                Width = b.Width + 6,
                Height = b.Height + 6,
                Stroke = HighlightBrush,
                StrokeThickness = 1.5,
                RadiusX = 3,
                RadiusY = 3
            };
            Canvas.SetLeft(outline, b.X - 3);
            Canvas.SetTop(outline, b.Y - 3);
            MeasureOverlay.Children.Add(outline);
        }

        /// <summary>The staff as it would read with the choices made: a changed signature in teal.</summary>
        private void UpdatePreview()
        {
            ShowStavesSwitch();
            // A key written over other measures than this one leaves this staff as it reads.
            bool keyRequested = KeyRequested && ChosenKey != null
                && (!KeyMeasuresNamed || TypedKeySpan is not { } keySpan
                    || (keySpan.First <= _measure.MeasureNumber && _measure.MeasureNumber <= keySpan.Last));
            var key = _initial.IsPitched ? (keyRequested ? ChosenKey : _initial.Key) : null;
            bool timeRequested = TimeRequested;
            var time = timeRequested ? ChosenMeter!.Meter.Signature : _initial.Time;
            Preview.Lane = _initial with
            {
                Clef = _initial.IsPitched ? ChosenClef : _initial.Clef,
                Key = key,
                KeyFifths = key is { } k ? KeySignatureSpelling.Fifths(k) : 0,
                KeyIsNew = keyRequested || _initial.KeyIsNew,
                Time = time,
                TimeIsNew = timeRequested || _initial.TimeIsNew
            };
        }

        /// <summary>OK does what the green check does (D399 tenth amendment).</summary>
        private void Ok_Click(object sender, RoutedEventArgs e) => Accept();

        protected override void Accept()
        {
            bool styleRequested = StyleRequested;
            if (styleRequested && StyleMeasuresNamed && (TypedStyleSpan is not { } styleSpan || !IsInPiece(styleSpan)))
            {
                ShowSpanMessage("Style");
                return;
            }
            if (styleRequested && _styleBeforeNote && _clickedOffset == null)
            {
                MessageBoxLite.Show("Click a note in the measure first: the change of style goes before the note you click.",
                    "Style", this);
                return;
            }

            bool keyRequested = KeyRequested;
            KeySignature? key = null;
            bool laterOnHeldStaves = false;
            if (keyRequested)
            {
                key = ChosenKey;
                if (key == null)
                {
                    MessageBoxLite.Show("Pick the key's letter and its mode first.", "Key signature", this);
                    return;
                }
                if (KeyMeasuresNamed && (TypedKeySpan is not { } keySpan || !IsInPiece(keySpan)))
                {
                    ShowSpanMessage("Key signature");
                    return;
                }
                if (_beforeNote)
                {
                    if (_clickedOffset == null)
                    {
                        MessageBoxLite.Show("Click a note in the measure first: the key change goes before the note you click.",
                            "Key signature", this);
                        return;
                    }
                    // All staves by the switch, or by the rule that a modal piece shares its
                    // mode on every staff: until 2026-12-12 the rule's case was not checked here,
                    // and the key was then left unwritten with a line in the status bar only.
                    // D399 eighth amendment (his ruling 2026-12-13): a staff in the middle of a
                    // note or a rest there takes the key at its next one, if the user agrees;
                    // else nothing is inserted and the dialog stays open.
                    if (KeyOnAllStaves)
                    {
                        var signature = IdiomSignature.FromKey(key.Value, ChosenAmbitus);
                        ulong? until = BarSignatureEditor.KeyEndOf(_composition, KeyEdit(key));
                        var held = KeyChangePoints.Held(_composition, KeyPoint,
                            BarSignatureEditor.PitchedStaves(_composition), signature, until);
                        if (held.Count > 0)
                        {
                            if (!AskAboutHeldStaves(KeyChangePoints.Question(
                                    _composition, KeyPoint, held, signature, "At the note you clicked", until), this)) return;
                            laterOnHeldStaves = true;
                        }
                    }
                }
            }

            bool meterRequested = MeterWriteRequested;
            (int First, int Last) span = (_measure.MeasureNumber, _measure.MeasureNumber);
            if (meterRequested)
            {
                if (TypedSpan is not { } typed || !IsInPiece(typed))
                {
                    ShowSpanMessage("Meter");
                    return;
                }
                span = typed;
            }

            // D592 second amendment: another mode standing there by an attribute. The question comes
            // last, so that nothing else can bring it twice; kept, the dialog stays open.
            bool keyOverMode = false;
            if (key is { } chosen)
            {
                var written = KeyEdit(chosen);
                ulong at = BarSignatureEditor.KeyPointOf(_composition, _measure.MeasureNumber, written);
                var met = KeyMeetsMode.InScore(_composition,
                    KeyOnAllStaves ? BarSignatureEditor.PitchedStaves(_composition) : new[] { _initial.ChannelIndex },
                    at, BarSignatureEditor.KeyEndOf(_composition, written), IdiomSignature.FromKey(chosen, ChosenAmbitus));
                if (met != null)
                {
                    if (!AskAboutStandingMode(met, $"the key signature at measure {KeyChangePoints.MeasureNumberAt(_composition, at)}", this)) return;
                    keyOverMode = true;
                }
            }

            Result = KeyEdit(key) with
            {
                TimeThroughNextChange = _throughNextChange,
                Clef = ClefRequested ? ChosenClef : null,
                Meter = meterRequested ? ChosenMeter!.Meter : null,
                MeterFirst = meterRequested ? span.First : null,
                MeterLast = meterRequested ? span.Last : null,
                KeyLaterOnHeldStaves = laterOnHeldStaves,
                KeyOverMode = keyOverMode,
                StyleId = styleRequested ? ChosenStyle : null,
                StyleAllStaves = _styleAllStaves,
                StyleOffset = StylePoint - _measure.StartTime,
                StyleFirst = styleRequested && StyleMeasuresNamed ? TypedStyleSpan!.Value.First : null,
                StyleLast = styleRequested && StyleMeasuresNamed ? TypedStyleSpan!.Value.Last : null
            };
            base.Accept();
        }

        /// <summary>The message for a Start and End that name no measures of the piece;
        /// <paramref name="title"/> says which lane's.</summary>
        private void ShowSpanMessage(string title)
            => MessageBoxLite.Show(
                $"Start and End are measure numbers from 1 to {_composition.Measures.Count}, and Start is not after End.",
                title, this);

        /// <summary>
        /// The message box shown before a key is inserted where a staff is in the middle of a note
        /// or a rest (D399 eighth amendment): true for "Insert the change", false for "Do not
        /// insert it" and for any other way of closing the box. Tests put their own answer here.
        /// </summary>
        internal static Func<string, Window?, bool> AskAboutHeldStaves { get; set; } = (text, owner)
            => MessageBoxLite.ShowConfirmOverride(text, "Key signature", owner,
                overrideButtonText: "Insert the change", cancelButtonText: "Do not insert it",
                mode: MessageBoxLiteMode.OptionSelection);

        /// <summary>
        /// The box "Mode and Key Signature" (D592 second amendment): a key signature is being set
        /// where another mode stands by an attribute. True to set it, false to keep the mode and for
        /// any other way of closing the box. The marker lane and the Sketch ask with the same box.
        /// Tests put their own answer here.
        /// </summary>
        internal static Func<KeyMeetsMode, string, Window?, bool> AskAboutStandingMode { get; set; } = (met, setting, owner)
            => MessageBoxLite.ShowChoices(met.Question(setting), "Mode and Key Signature", owner,
                new[] { met.SetText }, cancelButtonText: met.KeepText) == 0;

        // ------------------------------------------------------------------ helpers

        private static Rect Inflate(Rect r, double by)
        {
            r.Inflate(by, by);
            return r;
        }

        private static int IndexOf(IReadOnlyList<Measure> measures, Measure measure)
        {
            for (int i = 0; i < measures.Count; i++)
                if (ReferenceEquals(measures[i], measure)) return i;
            for (int i = 0; i < measures.Count; i++)
                if (measures[i].MeasureNumber == measure.MeasureNumber) return i;
            return -1;
        }

        private static T Frozen<T>(T freezable) where T : Freezable
        {
            freezable.Freeze();
            return freezable;
        }
    }
}
