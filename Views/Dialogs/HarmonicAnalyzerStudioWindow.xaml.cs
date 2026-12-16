using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Zylafaun.Services.Analysis.Harmony;
using Zylafaun.Views.Controls;

namespace Zylafaun.Views.Dialogs
{
    /// <summary>
    /// The Harmonic Analyzer Studio (ruling D21): the create/edit surface for a Harmonic
    /// Analyzer asset — a configured harmonic evaluator (a <see cref="DissonanceProfile"/>).
    /// The left column holds the key/mode picker with the grand-staff notation display under
    /// it; the right column shows the full harmonic readout; below them runs the exploration
    /// workbench, a click-to-toggle horizontal <see cref="ChordKeyboardControl"/> strip (keys
    /// along its bottom edge, C2 at the left) whose entry is analyzed live by the ported
    /// engine — two different pitches analyze as an interval, three or more pitch classes as
    /// a chord (ruling D24); the four drop bars at the bottom are the evaluator's tunable
    /// tables (built by <see cref="DissonanceProfileEditor"/>). Editing any parameter, moving
    /// the key, or changing the notes re-analyzes immediately. Save stores the evaluator
    /// through <see cref="DissonanceProfileManager"/>, where it appears in the Assets panel
    /// under the Harmonic Analyzers category. The Default analyzer holds the original tested
    /// values (plus the drafted D24 resonance table) and is read-only (save a variant under
    /// a new name).
    /// </summary>
    public partial class HarmonicAnalyzerStudioWindow : DialogLiteWindow
    {
        private readonly DissonanceProfileEditor _editor = new(drawerContentWidth: 444);
        private bool _ready;

        // The house teal (the keyboard's chord bars and the staff's root-position column
        // use the same ink): marks the root method whose result the analysis used.
        private static readonly Brush WinnerHighlightBrush = MakeFrozen(0x1D, 0xB8, 0xC0);
        private static readonly Brush LabelDefaultBrush = MakeFrozen(0xB0, 0xB0, 0xB0);
        private static readonly Brush ValueDefaultBrush = Brushes.White;

        private static Brush MakeFrozen(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }

        public HarmonicAnalyzerStudioWindow(DissonanceProfile? assetToEdit = null)
        {
            InitializeComponent();

            HelpButtonToolTipText =
                "The Harmonic Analyzer Studio builds a harmonic evaluator you can apply to a " +
                "composition. Click note lanes on the keyboard strip to explore how the " +
                "current parameters analyze an interval or chord — the grand staff under the " +
                "key picker shows the notes in standard notation, spelled for the selected " +
                "key; tune the four parameter tables at the bottom; then Save the result as " +
                "a Harmonic Analyzer asset.";

            // The four tunable-table drawers (interval weights, octave spread + slope,
            // root finder, resonance).
            WeightsBar.DrawerContent = _editor.BuildWeightsDrawer();
            SpreadBar.DrawerContent = _editor.BuildSpreadDrawer();
            RootBar.DrawerContent = _editor.BuildRootFinderDrawer();
            ResonanceBar.DrawerContent = _editor.BuildResonanceDrawer();

            PopulateKeyControls();

            // Load the evaluator being edited (or the Default values for a new one).
            var source = assetToEdit ?? DissonanceProfileManager.Instance.GetProfile(DissonanceProfile.DefaultName)
                ?? DissonanceProfile.CreateDefault();
            _editor.LoadProfile(source);
            NameBox.Text = assetToEdit != null ? assetToEdit.Name : string.Empty;

            _editor.ParametersChanged += (_, _) => Analyze();
            ChordBoard.ChordChanged += (_, _) => Analyze();

            // A seed chord (C major) so the readout is populated on open.
            _ready = true;
            ChordBoard.SetChord(new[] { 60, 64, 67 });
        }

        // ------------------------------------------------------------------ key controls

        private void PopulateKeyControls()
        {
            foreach (var tone in new[] { ToneName.C, ToneName.D, ToneName.E, ToneName.F, ToneName.G, ToneName.A, ToneName.B })
                ToneCombo.Items.Add(tone);
            ToneCombo.SelectedItem = ToneName.A;

            // No accidental (natural) is shown intentionally blank; sharp/flat use the
            // Unicode music symbols U+266F (sharp) and U+266D (flat).
            AccidentalCombo.Items.Add(new ComboBoxItem { Content = string.Empty, Tag = Accidental.None });
            AccidentalCombo.Items.Add(new ComboBoxItem { Content = "♯", Tag = Accidental.Sharp }); // sharp
            AccidentalCombo.Items.Add(new ComboBoxItem { Content = "♭", Tag = Accidental.Flat });  // flat
            AccidentalCombo.SelectedIndex = 0;

            // The diatonic mode symbols are the contiguous block Major .. PhrygianDominant.
            foreach (Symbol mode in Enum.GetValues(typeof(Symbol)))
                if (mode >= Symbol.Major && mode <= Symbol.PhrygianDominant)
                    ModeCombo.Items.Add(mode);
            ModeCombo.SelectedItem = Symbol.Minor;
        }

        private ToneName SelectedTone => ToneCombo.SelectedItem is ToneName t ? t : ToneName.A;

        private Accidental SelectedAccidental =>
            (AccidentalCombo.SelectedItem as ComboBoxItem)?.Tag is Accidental a ? a : Accidental.None;

        private Symbol SelectedMode => ModeCombo.SelectedItem is Symbol s ? s : Symbol.Minor;

        private void Key_SelectionChanged(object sender, SelectionChangedEventArgs e) => Analyze();

        // ------------------------------------------------------------------ analysis

        private void Analyze()
        {
            if (!_ready) return;

            var midi = ChordBoard.ChordPitches.ToArray();

            // The notation display follows the keyboard unconditionally — it shows one or
            // two notes too, where the analysis below needs at least three pitch classes.
            UpdateChordStaff(midi);

            // D24: two different pitches are a valid interval (an octave included); the
            // keyboard cannot produce a unison, so two clicked lanes always qualify.
            if (midi.Length < 2)
            {
                ClearReadouts();
                StatusText.Text = "Click at least two different pitches — an interval or a chord.";
                return;
            }

            try
            {
                HarmonicAnalysisService.EnsureInitialized();
                HarmonicAnalyzer.SelectedAnalyticBias = _editor.SelectedBias;
                // Apply the in-studio parameters to the engine so the analysis reflects the
                // evaluator being edited (not a hidden global 'active' profile).
                Intervals.ApplyProfile(_editor.CollectInto("(preview)"));

                KeyDiatonic key = HarmonicAnalysisService.CreateKey(SelectedTone, SelectedAccidental, SelectedMode);
                Note[] notes = ChordNoteListParser.NotesFromMidi(midi, key);
                var analyzer = new HarmonicAnalyzer(notes, key) { ForceEnharmonicThirds = _editor.ForceEnharmonicThirds };
                analyzer.AnalyzeChord(notes); // re-run with the flag, bias, and profile all in effect

                PopulateReadouts(analyzer);
                StatusText.Text = string.Empty;
            }
            catch (HarmonicAnalysisException ex)
            {
                ClearReadouts();
                StatusText.Text = ex.Message;
            }
            catch (Exception ex)
            {
                ClearReadouts();
                StatusText.Text = "Analysis error: " + ex.Message;
            }
        }

        /// <summary>
        /// Shows the keyboard's chord on the grand staff, spelled by the analyzer for the
        /// selected key (the same spellings the readout shows). If spelling fails, the
        /// staff falls back to its MIDI-only sharp-default display rather than blanking.
        /// </summary>
        private void UpdateChordStaff(int[] midi)
        {
            // The key signature shows whenever a key is selected, chord or no chord —
            // the staff observes the key (his 2026-07-25 ruling), and the control turns
            // its accidental rules signature-relative from this input.
            KeyDiatonic? key = null;
            try
            {
                HarmonicAnalysisService.EnsureInitialized();
                key = HarmonicAnalysisService.CreateKey(SelectedTone, SelectedAccidental, SelectedMode);
                ChordStaff.KeySignature = BuildKeySignature(key);
            }
            catch
            {
                ChordStaff.KeySignature = null;
            }

            if (midi.Length == 0)
            {
                ChordStaff.SpelledChord = null;
                ChordStaff.ChordPitches = null;
                ChordBoard.SpelledNoteNames = null;
                return;
            }
            try
            {
                if (key == null) throw new HarmonicAnalysisException("No key.");
                Note[] notes = ChordNoteListParser.NotesFromMidi(midi, key);

                var spelledNotes = new List<GrandStaffChordControl.SpelledChordNote>(notes.Length);
                var laneNames = new Dictionary<int, string>(notes.Length);
                foreach (Note n in notes)
                {
                    Pitch p = n.m_pitch;
                    if (p == null || p.ToneName == ToneName.X)
                        throw new HarmonicAnalysisException("Unspellable pitch.");
                    spelledNotes.Add(new GrandStaffChordControl.SpelledChordNote(
                        p.Midi, (int)p.ToneName, SpelledAccidentalOf(p.PitchAccidental)));
                    laneNames[p.Midi] = HarmonicAnalysisReadouts.SpelledNoteName(p);
                }
                ChordStaff.ChordPitches = null;
                ChordStaff.SpelledChord = spelledNotes;
                ChordBoard.SpelledNoteNames = laneNames;
            }
            catch
            {
                ChordStaff.SpelledChord = null;
                ChordStaff.ChordPitches = midi;
                ChordBoard.SpelledNoteNames = null;
            }
        }

        /// <summary>
        /// The key's signature in standard drawing order (sharps F C G D A E B, then
        /// flats B E A D G C F), read from the key's per-letter spelling table — so it
        /// is exactly the baseline the analyzer spells against. Null for a key with no
        /// signature accidentals or a non-seven-tone key.
        /// </summary>
        private static List<GrandStaffChordControl.KeySignatureAccidental>? BuildKeySignature(KeyDiatonic key)
        {
            if (key.Cardinality != 7) return null;

            var byLetter = new Accidental[7];
            for (int i = 0; i < byLetter.Length; i++) byLetter[i] = Accidental.None;
            foreach (KeyPitch kp in key.m_keyCardinalTable_n)
            {
                if (kp == null) continue;
                int letter = (int)kp.ToneName;
                if (letter is >= 0 and < 7) byLetter[letter] = kp.PitchAccidental;
            }

            int[] sharpOrder = { 3, 0, 4, 1, 5, 2, 6 };   // F C G D A E B
            int[] flatOrder = { 6, 2, 5, 1, 4, 0, 3 };    // B E A D G C F
            var signature = new List<GrandStaffChordControl.KeySignatureAccidental>();
            foreach (int letter in sharpOrder)
                if (byLetter[letter] is Accidental.Sharp or Accidental.DoubleSharp)
                    signature.Add(new GrandStaffChordControl.KeySignatureAccidental(letter, SpelledAccidentalOf(byLetter[letter])));
            foreach (int letter in flatOrder)
                if (byLetter[letter] is Accidental.Flat or Accidental.DoubleFlat)
                    signature.Add(new GrandStaffChordControl.KeySignatureAccidental(letter, SpelledAccidentalOf(byLetter[letter])));
            return signature.Count > 0 ? signature : null;
        }

        private static GrandStaffChordControl.SpelledAccidental SpelledAccidentalOf(Accidental a) => a switch
        {
            Accidental.Flat => GrandStaffChordControl.SpelledAccidental.Flat,
            Accidental.Sharp => GrandStaffChordControl.SpelledAccidental.Sharp,
            Accidental.DoubleFlat => GrandStaffChordControl.SpelledAccidental.DoubleFlat,
            Accidental.DoubleSharp => GrandStaffChordControl.SpelledAccidental.DoubleSharp,
            Accidental.Natural => GrandStaffChordControl.SpelledAccidental.Natural,
            _ => GrandStaffChordControl.SpelledAccidental.None
        };

        private void PopulateReadouts(HarmonicAnalyzer an)
        {
            // D24: the stacked-thirds products describe a CHORD; for an interval (two pitch
            // classes) the stack holds interpolated tones that are not sounding, and for an
            // octave (one pitch class) it never ran — those rows stay blank there.
            bool isChord = an.PCSCardinality >= 3;
            bool hasIntervalContent = an.PCSCardinality >= 2;

            // D164: through the SHARED converter (one definition per its class notes) —
            // the selected root's row, sounding tones only (D163). The window's private
            // copy had drifted: it read ChordRootIdx as a row number and kept the
            // interpolated stack tones on display.
            ChordStaff.RootPositionChord = isChord
                ? HarmonicAnalysisToGrandStaff.BuildRootPositionChord(an) : null;
            ChordNameValue.Text = an.ChordName;
            RootHindemithValue.Text = HarmonicAnalysisReadouts.HindemithRootName(an);
            RootThirdsValue.Text = hasIntervalContent ? HarmonicAnalysisReadouts.ThirdsRootName(an) : string.Empty;

            // His 2026-07-26 request: the winning root method shows the highlight color —
            // the row(s) whose candidate row the analysis actually selected. Both light
            // when the two methods agree; an octave has no contest, so neither lights.
            RootMethodUsed method = TotalAnalysisRecord.RootMethodOf(an);
            SetRootMethodHighlight(
                hindemithWon: method is RootMethodUsed.Hindemith or RootMethodUsed.Both,
                thirdsWon: method is RootMethodUsed.StackedThirds or RootMethodUsed.Both);
            TurbulenceValue.Text = an.Turbulence.ToString("F2");
            ResonanceValue.Text = an.Resonance.ToString("F2");
            TotalTensionValue.Text = an.TotalTension.ToString("F2");
            RootPositionValue.Text = isChord ? SafeCall(an.ChordRootPositionString) : string.Empty;
            ChordCodeValue.Text = isChord ? an.ChordCode : string.Empty;
            RankingsValue.Text = hasIntervalContent ? HarmonicAnalysisReadouts.Rankings(an) : string.Empty;
            TritonesValue.Text = hasIntervalContent ? HarmonicAnalysisReadouts.Tritones(an) : "none";
            TritoneCountsValue.Text =
                $"unique {an.TritoneUniqueCount}   simple {an.TritoneSimpleCount}   total {an.TritoneTotalCount}";
            StackedThirdsValue.Text = isChord ? HarmonicAnalysisReadouts.StackedThirds(an) : string.Empty;
        }

        private void SetRootMethodHighlight(bool hindemithWon, bool thirdsWon)
        {
            RootHindemithLabel.Foreground = hindemithWon ? WinnerHighlightBrush : LabelDefaultBrush;
            RootHindemithValue.Foreground = hindemithWon ? WinnerHighlightBrush : ValueDefaultBrush;
            RootThirdsLabel.Foreground = thirdsWon ? WinnerHighlightBrush : LabelDefaultBrush;
            RootThirdsValue.Foreground = thirdsWon ? WinnerHighlightBrush : ValueDefaultBrush;
        }

        private void ClearReadouts()
        {
            ChordStaff.RootPositionChord = null;
            SetRootMethodHighlight(hindemithWon: false, thirdsWon: false);
            foreach (var tb in new[]
            {
                ChordNameValue, RootHindemithValue, RootThirdsValue, TurbulenceValue, ResonanceValue,
                TotalTensionValue, RootPositionValue, ChordCodeValue, RankingsValue, TritonesValue,
                TritoneCountsValue, StackedThirdsValue,
            })
                tb.Text = string.Empty;
        }

        private static string SafeCall(Func<string> f)
        {
            try { return f() ?? string.Empty; } catch { return string.Empty; }
        }

        // The readout text builders (spelled note names, root names, rankings, tritones,
        // stacked thirds) live in HarmonicAnalysisReadouts, shared with TotalAnalysisRecord
        // so the D25 asset calls return exactly what this window shows.

        // ------------------------------------------------------------------ chord entry lane

        // Clears the keyboard chord. Kept intact but currently wired to no control — the
        // Clear button was removed; this action will be attached to another button later.
        private void Clear_Click(object sender, RoutedEventArgs e) => ChordBoard.Clear();

        // ------------------------------------------------------------------ save as asset

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            string name = NameBox.Text.Trim();
            if (name.Length == 0)
            {
                StatusText.Text = "Type a name for this analyzer first.";
                return;
            }
            if (string.Equals(name, DissonanceProfile.DefaultName, StringComparison.Ordinal))
            {
                StatusText.Text = "The Default analyzer is read-only — save under a new name.";
                return;
            }

            try
            {
                DissonanceProfileManager.Instance.SaveProfile(_editor.CollectInto(name));
                StatusText.Text = $"Saved '{name}'.";
            }
            catch (Exception ex)
            {
                StatusText.Text = "Could not save: " + ex.Message;
            }
        }

        protected override void OnClosed(EventArgs e)
        {
            // The studio applied its in-progress parameters to the shared engine while
            // exploring; restore the stored active profile so other analysis is unaffected.
            try { DissonanceProfileManager.Instance.ApplyActiveProfile(); } catch { }
            base.OnClosed(e);
        }
    }
}
