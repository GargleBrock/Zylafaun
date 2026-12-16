using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services;
using Zylafaun.Services.Generators.ByzantineChant;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Playback;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Views
{
    /// <summary>
    /// The Byzantine chant studio (D580): makes a chant from the recorded formulas of the St
    /// Anthony library. What the studio does is <see cref="ByzantineChantDraft"/>'s; this window
    /// shows the draft, hands it what the user asks, and plays it.
    /// </summary>
    public partial class ByzantineChantStudioWindow : DialogLiteWindow
    {
        private const string StudioName = "Byzantine Chant Studio";
        private const string FreeCadence = "Free";
        private const string ClosingCadence = "Final";

        private static ByzantineChantStudioWindow? _instance;
        private static ByzantineFormulaLibrary? _library;

        private readonly ByzantineFormulaLibrary _formulas;
        private readonly SoundfontPlayer? _player;
        private readonly Action? _restoreTuning;
        private readonly ObservableCollection<PhraseRow> _rows = new();
        private Composition? _composition;
        private ByzantineChantDraft _draft;
        private List<ByzantineModeForm> _listedForms = new();
        private bool _filling;                       // the lists are being filled, not picked from
        private bool _unsaved;
        private string? _lastGenerated;              // what the last Generate was asked, seed included
        private string? _savedName;
        private (int Phrase, int Formula)? _chosen;
        private CancellationTokenSource? _playing;
        private ByzantineChantTreeRoot? _tree;
        private (int Phrase, int Formula)? _litInTree;

        public static ByzantineChantStudioWindow? Instance => _instance;

        /// <summary>The chant's tree as the Navigator is given it (D582); null until the chant
        /// is generated, opened, or its tree asked for.</summary>
        public ByzantineChantTreeRoot? Tree => _tree;

        /// <summary>The formula library, read once; null where it is not on this machine.</summary>
        internal static ByzantineFormulaLibrary? SharedLibrary() => _library ??= ByzantineFormulaLibraryFolder.TryLoad();

        /// <summary>Raised after a chant is saved or exported.</summary>
        public event EventHandler? AssetSaved;

        /// <summary>Single-instance: it carries a corner minus button and parks in the lane.</summary>
        protected override bool IsSingleInstance => true;

        /// <summary>The chant shown.</summary>
        public ByzantineChantDraft Draft => _draft;

        /// <summary>
        /// Opens the studio, or brings the open one forward. Null, with a message to the user,
        /// where the formula library is not on this machine.
        /// </summary>
        /// <param name="restoreTuning">Puts the tuning of what the piano roll shows back on the
        /// shared player; called when the studio stops playing.</param>
        public static ByzantineChantStudioWindow? ShowOrActivate(
            Window? owner, Composition? composition, SoundfontPlayer? player, Action? restoreTuning)
        {
            if (_instance == null)
            {
                try { SharedLibrary(); }
                catch (Exception ex)
                {
                    MessageBoxLite.Show($"The Byzantine formula library could not be read.\n\n{ex.Message}", StudioName, owner);
                    return null;
                }
                if (_library == null)
                {
                    MessageBoxLite.Show($"The Byzantine formula library was not found in {ByzantineFormulaLibraryFolder.Resolve()}.", StudioName, owner);
                    return null;
                }
                _instance = new ByzantineChantStudioWindow(_library, player, restoreTuning) { Owner = owner };
                _instance.Closed += (_, _) => _instance = null;
            }
            _instance.TakeComposition(composition);

            if (MinimizedDialogManager.IsMinimized(_instance)) MinimizedDialogManager.Restore(_instance);
            else if (!_instance.IsVisible) _instance.Show();
            else _instance.Activate();
            return _instance;
        }

        public ByzantineChantStudioWindow(ByzantineFormulaLibrary library, SoundfontPlayer? player = null, Action? restoreTuning = null)
        {
            _formulas = library;
            _player = player;
            _restoreTuning = restoreTuning;
            _draft = new ByzantineChantDraft(StartingForm(library));
            _filling = true;                         // the sliders report their first values
            InitializeComponent();
            DialogTitle = StudioName;

            PutInDrawer(ModeContent, ModeBar);
            PutInDrawer(FormContent, FormBar);
            ModeBar.IsOpen = true;
            FormBar.IsOpen = true;
            Loaded += (_, _) => Top = SystemParameters.WorkArea.Top + ScreenMargin;
            GivePhrasesTheRoomLeft();
            DependencyPropertyDescriptor.FromProperty(DropdownBar.IsOpenProperty, typeof(DropdownBar))
                .AddValueChanged(ModeBar, (_, _) => GivePhrasesTheRoomLeft());

            ResourceStorageControl.Seed = NewSeed();
            ResourceStorageControl.RandomizeSeedCommand = new ViewModels.RelayCommand(_ => ResourceStorageControl.Seed = NewSeed());
            ResourceStorageControl.SaveRequested += (_, _) => Save(withRecipe: true);
            ResourceStorageControl.ExportRequested += (_, _) => Save(withRecipe: false);
            ResourceStorageControl.ResetRequested += (_, _) => ResetClear();

            TempoSlider.Minimum = ByzantineChantDraft.MinBeatsPerMinute;
            TempoSlider.Maximum = ByzantineChantDraft.MaxBeatsPerMinute;
            PhraseRows.ItemsSource = _rows;

            PartList.ItemsSource = Parts.Select(p => p.Name).ToList();
            PartList.SelectedIndex = 1;
            ModeList.ItemsSource = Enumerable.Range(1, 8).Select(ByzantineFormulaLibrary.ModeName).ToList();
            ModeList.SelectedItemChanged += (_, _) => PickForm(ModeList.SelectedIndex + 1, _draft.Form.Kind, null);
            KindList.SelectedItemChanged += (_, _) =>
            {
                if (KindList.SelectedItem is ByzantineChantKind kind) PickForm(_draft.Form.Mode, kind, null);
            };
            FormList.SelectedItemChanged += (_, _) =>
            {
                if (FormList.SelectedIndex >= 0) PickForm(_draft.Form.Mode, _draft.Form.Kind, _listedForms[FormList.SelectedIndex]);
            };
            PartList.SelectedItemChanged += (_, _) => FillFormulaList();

            ShowDraft();
        }

        private const double ScreenMargin = 10;

        // The phrases scroll in the height the rest of the window leaves them on the screen, so
        // that the lane under them is never off its end.
        private void GivePhrasesTheRoomLeft()
        {
            const double restOfWindow = 260, modeDrawer = 300;
            double room = SystemParameters.WorkArea.Height - 2 * ScreenMargin - restOfWindow - (ModeBar.IsOpen ? modeDrawer : 0);
            PhraseScroll.MaxHeight = Math.Max(150, room);
        }

        private static int NewSeed() => Random.Shared.Next(1, int.MaxValue);

        // The studio opens on the First Mode sticheraric document, the one the book works through.
        private static ByzantineModeForm StartingForm(ByzantineFormulaLibrary library)
            => library.PreferredFormOf("main/Formula1") ?? library.Forms[0];

        private static void PutInDrawer(FrameworkElement content, DropdownBar bar)
        {
            ((Panel)content.Parent).Children.Remove(content);
            bar.DrawerContent = content;
        }

        private void TakeComposition(Composition? composition)
        {
            _composition = composition;
            if (composition == null) ResourceStorageControl.SelectedScope = ResourceStorageScope.System;
        }

        // ── Showing the draft ────────────────────────────────────────────────

        private void ShowDraft()
        {
            _filling = true;
            try
            {
                ModeList.SelectedIndex = _draft.Form.Mode - 1;
                KindList.ItemsSource = _formulas.Forms.Where(f => f.Mode == _draft.Form.Mode).Select(f => f.Kind).Distinct().ToList();
                KindList.SelectedItem = _draft.Form.Kind;
                _listedForms = _formulas.Forms.Where(f => f.Mode == _draft.Form.Mode && f.Kind == _draft.Form.Kind).ToList();
                FormList.ItemsSource = _listedForms.Select(FormName).ToList();
                FormList.SelectedIndex = _listedForms.IndexOf(_draft.Form);

                MaxFormulasSlider.Value = _draft.MaxFormulasPerPhrase;
                RepeatDistanceSlider.Value = _draft.RepeatDistance;
                RestBeatsSlider.Value = _draft.RestBeatsBetweenPhrases;
                StrictAccentsCheck.IsChecked = _draft.StrictAccents;
                ReciteCheck.IsChecked = _draft.ReciteLeadingSyllables;
                TempoSlider.Value = _draft.BeatsPerMinute;
                ShowSliderValues();
            }
            finally { _filling = false; }
            FillBasicProperties();
            FillFormulaList();
            ShowPhrases();
        }

        private static string ScaleName(ByzantineModeForm form)
            => ByzantineChantSurface.ScaleOf(form).Name.ToLowerInvariant() + (ByzantineChantSurface.ScaleIsAssumed(form) ? " (assumed)" : "");

        private static string FormName(ByzantineModeForm form)
            => $"{form.FinalName}, {ScaleName(form)} ({form.Document[(form.Document.LastIndexOf('/') + 1)..]})";

        private void FillBasicProperties()
        {
            var form = _draft.Form;
            var scale = _draft.Scale;
            var used = Parts.SelectMany(p => _draft.FormulasOf(p.Role)).ToList();
            string DegreeAt(int i) => ByzantineScale.DegreeNames[(scale.BaseStepFromNi + i) % 7];
            var lines = new (string Label, string Value)[]
            {
                ("Final", form.FinalName),
                ("Scale", ScaleName(form) + ", counted from " + DegreeAt(0)),
                ("Steps in moria", string.Join(", ", scale.StepsMoria.Select((m, i) => $"{DegreeAt(i)}-{DegreeAt(i + 1)} {m}"))),
                ("Range", used.Count == 0 ? "" : $"{_draft.NameOf(used.Min(f => f.LowestDegree))} to {_draft.NameOf(used.Max(f => f.HighestDegree))}"),
                ("Cadence pitches", string.Join(", ", _draft.CadenceDegrees().Select(_draft.NameOf))),
                ("Formulas", string.Join(", ", Parts.Select(p => $"{_draft.FormulasOf(p.Role).Count} {p.Name.ToLowerInvariant()}"))),
                ("Book document", form.Document),
            };
            BasicProperties.Children.Clear();
            BasicProperties.RowDefinitions.Clear();
            BasicProperties.ColumnDefinitions.Clear();
            BasicProperties.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) });
            BasicProperties.ColumnDefinitions.Add(new ColumnDefinition());
            for (int i = 0; i < lines.Length; i++)
            {
                BasicProperties.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var label = new TextBlock { Text = lines[i].Label, Style = (Style)FindResource("LaneLabel"), Margin = new Thickness(0, 4, 6, 4) };
                var value = new TextBlock { Text = lines[i].Value, Style = (Style)FindResource("ValueText"), Margin = new Thickness(0, 4, 0, 4) };
                Grid.SetRow(label, i);
                Grid.SetRow(value, i);
                Grid.SetColumn(value, 1);
                BasicProperties.Children.Add(label);
                BasicProperties.Children.Add(value);
            }
        }

        private static readonly (string Name, ByzantineFormulaRole Role)[] Parts =
        {
            ("Opening", ByzantineFormulaRole.Opening),
            ("Medial", ByzantineFormulaRole.Medial),
            ("Semi-final", ByzantineFormulaRole.SemiFinal),
            ("Final", ByzantineFormulaRole.Final),
        };

        private void FillFormulaList()
        {
            int part = Math.Max(0, PartList.SelectedIndex);
            FormulaList.ItemsSource = _draft.FormulasOf(Parts[part].Role).Select(f => new FormulaRow(this, f)).ToList();
        }

        // The rows stay the same objects while the number of phrases does, so that a control
        // being clicked is never replaced under the pointer.
        private void ShowPhrases()
        {
            while (_rows.Count > _draft.Phrases.Count) _rows.RemoveAt(_rows.Count - 1);
            while (_rows.Count < _draft.Phrases.Count) _rows.Add(new PhraseRow(this, _rows.Count));
            foreach (var row in _rows) row.Refresh();
            if (_chosen is { } c && (c.Phrase >= _rows.Count || c.Formula >= _rows[c.Phrase].Formulas.Count)) _chosen = null;
            ShowChosen();
            _tree?.Rebuild(_draft, ResourceStorageControl.ResourceTitle);
            PlayButton.IsEnabled = _draft.IsBuilt && _player != null;
            ResourceStorageControl.AreAssetActionsAllowed = _draft.IsBuilt;
        }

        private void ShowChosen()
        {
            foreach (var row in _rows)
                foreach (var block in row.Formulas)
                    block.IsChosen = _chosen == (row.Index, block.Index);
            HearFormulaButton.IsEnabled = _chosen != null && _player != null;
            OtherFormulaButton.IsEnabled = false;
            FormulaDetail.Text = string.Empty;
            if (_chosen is not { } c) return;
            var formula = _draft.Phrases[c.Phrase].Built!.Formulas[c.Formula];
            int others = _draft.AlternativesTo(c.Phrase, c.Formula).Count;
            OtherFormulaButton.IsEnabled = others > 0 && !_draft.Phrases[c.Phrase].IsLocked;
            string page = PageOf(formula);
            FormulaDetail.Text = $"{formula.Section}{(formula.Subsection is { } sub ? ", " + sub : "")}{(page.Length > 0 ? ", " + page : "")}. "
                + $"{BeatsOf(formula)}, accents {formula.AccentPattern}, ends on {_draft.NameOf(formula.ExitDegree)}. "
                + (others == 0 ? "No other formula fits here." : $"{others} other{(others == 1 ? "" : "s")} could stand here.");
        }

        // ── The chant's tree in the Navigator (D582) ─────────────────────────

        private void Tree_Click(object sender, RoutedEventArgs e) => ShowTree();

        // Puts the chant's tree in the Navigator and brings the Navigator forward.
        private void ShowTree()
        {
            if (_tree == null) _tree = new ByzantineChantTreeRoot(_draft, ResourceStorageControl.ResourceTitle);
            else _tree.Rebuild(_draft, ResourceStorageControl.ResourceTitle);
            (Owner as MainWindow)?.ShowDeepStructure(_tree);
        }

        private void LightInTree((int Phrase, int Formula)? place)
        {
            if (_tree == null || place == _litInTree) return;
            _litInTree = place;
            (Owner as MainWindow)?.HighlightNavigatorPosition(_tree, place is { } p ? _tree.NodeAt(p.Phrase, p.Formula) : null);
        }

        /// <summary>A node of the chant's tree was clicked in the Navigator: its phrase is
        /// scrolled into view, and a formula is chosen as a click on it here chooses it.</summary>
        public void RevealPlace(ByzantineTreePlace place)
        {
            if (place.Phrase is not int phrase || phrase >= _rows.Count) return;
            (PhraseRows.ItemContainerGenerator.ContainerFromIndex(phrase) as FrameworkElement)?.BringIntoView();
            _chosen = place.Formula is int formula && formula >= 0 && formula < _rows[phrase].Formulas.Count ? (phrase, formula) : null;
            _litInTree = _chosen;
            ShowChosen();
        }

        protected override void OnClosed(EventArgs e)
        {
            if (_tree != null) (Owner as MainWindow)?.ReleaseByzantineTree(_tree);
            base.OnClosed(e);
        }

        private static string BeatsOf(ByzantineFormula formula)
            => $"{formula.TotalBeats:0.##} {(formula.TotalBeats == 1 ? "beat" : "beats")}";

        // "PDF:0027:013" is page 27, line 13 of the book.
        private static string PageOf(ByzantineFormula formula)
        {
            var parts = (formula.PrintedLine ?? string.Empty).Split(':');
            return parts.Length >= 2 && int.TryParse(parts[1], out int page) ? $"page {page}" : string.Empty;
        }

        /// <summary>A formula's notes by name: the notes of one syllable joined by hyphens, the
        /// octave above Ni marked ʹ, the octave below a comma.</summary>
        private string NotesOf(ByzantineFormula formula)
        {
            var starts = formula.SyllableStarts.ToHashSet();
            var text = new System.Text.StringBuilder();
            for (int n = 0; n < formula.Degrees.Length; n++)
            {
                if (n > 0) text.Append(starts.Contains(n) ? "  " : "-");
                int step = _draft.Form.FinalStepFromNi + formula.Degrees[n];
                int octave = (int)Math.Floor(step / 7.0);
                text.Append(ByzantineScale.DegreeNames[step - 7 * octave]);
                if (octave > 0) text.Append('ʹ', octave);
                if (octave < 0) text.Append(',', -octave);
            }
            return text.ToString();
        }

        // ── Mode, chant kind and final ───────────────────────────────────────

        private void PickForm(int mode, ByzantineChantKind kind, ByzantineModeForm? form)
        {
            if (_filling) return;
            if (form == null)
            {
                var ofMode = _formulas.Forms.Where(f => f.Mode == mode).ToList();
                var ofKind = ofMode.Where(f => f.Kind == kind).ToList();
                form = _formulas.PreferredFormOf((ofKind.Count > 0 ? ofKind : ofMode)[0].Document)!;
            }
            if (form.ProfileId == _draft.Form.ProfileId) return;
            if (MayDiscard())
            {
                StopPlaying();
                _draft.SelectForm(form);
                ForgetSavedState();
            }
            ShowDraft();   // also puts the lists back when the chant is kept
        }

        private void ForgetSavedState()
        {
            _unsaved = false;
            _lastGenerated = null;
            _chosen = null;
            _savedName = null;
        }

        /// <summary>Asks before a chant that was not saved is lost. True: go on.</summary>
        private bool MayDiscard()
        {
            if (!_unsaved || _draft.Phrases.All(p => p.Built == null)) return true;
            return SaveClearConfirmDialog.Show(this) switch
            {
                SaveClearChoice.SaveAndClear => Save(withRecipe: true),
                SaveClearChoice.ClearWithoutSave => true,
                _ => false,
            };
        }

        private void ResetClear()
        {
            if (!MayDiscard()) return;
            StopPlaying();
            _draft = new ByzantineChantDraft(_draft.Form);
            ForgetSavedState();
            ResourceStorageControl.ResourceTitle = string.Empty;
            ShowDraft();
        }

        // ── Formulas and assembler settings ──────────────────────────────────

        private void AllowAll_Click(object sender, RoutedEventArgs e) => SetAllListed(true);
        private void RuleOutAll_Click(object sender, RoutedEventArgs e) => SetAllListed(false);

        private void SetAllListed(bool allowed)
        {
            foreach (var row in FormulaList.Items.OfType<FormulaRow>()) _draft.SetAllowed(row.Formula, allowed);
            FillFormulaList();
            FillBasicProperties();
            ShowPhrases();
        }

        private void HearListedFormula_Click(object sender, RoutedEventArgs e)
        {
            if (FormulaList.SelectedItem is FormulaRow row) PlayFormulas(new[] { (row.Formula, -1, -1) });
        }

        private void AssemblerSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_filling) return;
            _draft.MaxFormulasPerPhrase = (int)MaxFormulasSlider.Value;
            _draft.RepeatDistance = (int)RepeatDistanceSlider.Value;
            _draft.RestBeatsBetweenPhrases = (int)RestBeatsSlider.Value;
            ShowSliderValues();
        }

        private void AssemblerCheck_Click(object sender, RoutedEventArgs e)
        {
            _draft.StrictAccents = StrictAccentsCheck.IsChecked == true;
            _draft.ReciteLeadingSyllables = ReciteCheck.IsChecked == true;
            ShowChosen();
        }

        private void ResetAssembler_Click(object sender, RoutedEventArgs e)
        {
            _draft.ResetSettings();
            ShowDraft();
        }

        private void TempoSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_filling) return;
            _draft.BeatsPerMinute = (int)TempoSlider.Value;
            ShowSliderValues();
        }

        private void ShowSliderValues()
        {
            MaxFormulasValue.Text = _draft.MaxFormulasPerPhrase.ToString();
            RepeatDistanceValue.Text = _draft.RepeatDistance.ToString();
            RestBeatsValue.Text = _draft.RestBeatsBetweenPhrases.ToString();
            TempoValue.Text = _draft.BeatsPerMinute.ToString();
        }

        // ── The phrases ──────────────────────────────────────────────────────

        // Everything that decides what Generate makes, and what it made, so that pressing it
        // again can tell "nothing changed" from "make it with what I have just set".
        private string WhatGenerateIsAsked()
        {
            var recipe = _draft.ToRecipe(ResourceStorageControl.Seed);
            recipe.BeatsPerMinute = recipe.RestBeatsBetweenPhrases = 0;
            return System.Text.Json.JsonSerializer.Serialize(recipe);
        }

        private void Generate_Click(object sender, RoutedEventArgs e)
        {
            if (_lastGenerated != null && _lastGenerated == WhatGenerateIsAsked())
                ResourceStorageControl.Seed = NewSeed();
            int seed = ResourceStorageControl.Seed;
            if (!Report(_draft.Generate(seed))) return;
            _lastGenerated = WhatGenerateIsAsked();
            ShowTree();
            TraceLogger.LogInspectorEvent("ByzantineChant",
                $"{_draft.Form.DisplayName}, seed {seed}: {_draft.Phrases.Count} phrases, {_draft.Phrases.Sum(p => p.Built!.Formulas.Length)} formulas, {_draft.Notes().Count} notes.");
        }

        // Shows the outcome of an operation on the draft: the reason it was not carried out, or
        // the chant as it now stands.
        private bool Report(string? failure)
        {
            if (failure != null)
            {
                MessageBoxLite.Show(failure, StudioName, this);
                return false;
            }
            StopPlaying();
            _unsaved = true;
            ShowPhrases();
            return true;
        }

        private void AddPhrase_Click(object sender, RoutedEventArgs e) => Report(_draft.AddPhrase());

        private void RegeneratePhrase_Click(object sender, RoutedEventArgs e)
            => Report(_draft.RegeneratePhrase(RowOf(sender).Index, NewSeed()));

        private void DeletePhrase_Click(object sender, RoutedEventArgs e)
        {
            var row = RowOf(sender);
            if (row.IsBuilt && MessageBoxLite.ShowConfirmOverride($"Delete phrase {row.Index + 1} and its formulas?", StudioName, this, "Delete", "Cancel") != true) return;
            _chosen = null;
            Report(_draft.RemovePhrase(row.Index));
        }

        private static PhraseRow RowOf(object sender) => (PhraseRow)((FrameworkElement)sender).DataContext;

        private void FormulaBlock_Click(object sender, RoutedEventArgs e)
        {
            var block = (FormulaBlockRow)((FrameworkElement)sender).DataContext;
            _chosen = (block.Phrase, block.Index);
            ShowChosen();
            _litInTree = null;                       // the Navigator may have been sent elsewhere since
            LightInTree(_chosen);
        }

        private void OtherFormula_Click(object sender, RoutedEventArgs e)
        {
            if (_chosen is { } c) Report(_draft.RegenerateFormula(c.Phrase, c.Formula, NewSeed()));
        }

        // ── Playing ──────────────────────────────────────────────────────────

        private void Play_Click(object sender, RoutedEventArgs e)
        {
            if (_playing != null) StopPlaying();
            else Play(_draft.Notes());
        }

        private void HearPhrase_Click(object sender, RoutedEventArgs e)
        {
            int phrase = RowOf(sender).Index;
            if (_draft.IsBuilt) Play(_draft.Notes().Where(n => n.Source.PhraseIndex == phrase).ToList());
            else PlayFormulas(_draft.Phrases[phrase].Built!.Formulas.Select((f, i) => (f, phrase, i)));
        }

        private void HearFormula_Click(object sender, RoutedEventArgs e)
        {
            if (_chosen is { } c)
                PlayFormulas(new[] { (_draft.Phrases[c.Phrase].Built!.Formulas[c.Formula], c.Phrase, c.Formula) });
        }

        private void PlayFormulas(IEnumerable<(ByzantineFormula Formula, int Phrase, int Index)> formulas)
        {
            var notes = new List<ByzantineSurfaceNote>();
            ulong cursor = 0;
            foreach (var (formula, phrase, index) in formulas)
                for (int n = 0; n < formula.Degrees.Length; n++)
                {
                    ulong length = ChrononTime.CHRONONS_PER_QUARTER_NOTE * (ulong)formula.Durations[n].Numerator / (ulong)formula.Durations[n].Denominator;
                    notes.Add(new ByzantineSurfaceNote(cursor, length, ByzantineScale.KeyOfStep(_draft.Form.FinalStepFromNi + formula.Degrees[n]),
                        new ByzantineChantNote(formula.Degrees[n], formula.Durations[n], phrase, index, false, false)));
                    cursor += length;
                }
            Play(notes);
        }

        private async void Play(IReadOnlyList<ByzantineSurfaceNote> notes)
        {
            StopPlaying();
            PlayButton.IsChecked = false;
            if (_player?.IsInitialized != true || notes.Count == 0) return;

            double secondsPerChronon = 60.0 / _draft.BeatsPerMinute / ChrononTime.CHRONONS_PER_QUARTER_NOTE;
            ulong origin = notes[0].StartChronons;
            var scheduled = notes.Select(n => new ScheduledNote(0, n.Key, 90,
                System.TimeSpan.FromSeconds((n.StartChronons - origin) * secondsPerChronon),
                System.TimeSpan.FromSeconds(n.LengthChronons * secondsPerChronon))).ToList();

            var playing = _playing = new CancellationTokenSource();
            PlayButton.IsChecked = true;
            _player.SoundInTuning(_draft.Scale.BuildTuning());
            try
            {
                await _player.PlayScheduledAsync(scheduled, playing.Token,
                    i => Dispatcher.BeginInvoke(() => { if (_playing == playing) ShowSounding(notes[i].Source); }));
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { TraceLogger.LogInspectorEvent("ByzantineChant", $"Playing stopped: {ex.Message}"); }
            if (_playing == playing) StopPlaying();
        }

        private void StopPlaying()
        {
            var playing = _playing;
            if (playing == null) return;
            _playing = null;
            playing.Cancel();
            _player?.AllNotesOff();
            _restoreTuning?.Invoke();
            PlayButton.IsChecked = false;
            ShowSounding(null);
        }

        private void ShowSounding(ByzantineChantNote? note)
        {
            foreach (var row in _rows)
                foreach (var block in row.Formulas)
                    block.IsSounding = note is { } n && n.PhraseIndex == row.Index && n.FormulaIndex == block.Index;
            // A formula heard from the Formulas tab stands nowhere in the chant (phrase -1).
            if (note is not { PhraseIndex: < 0 }) LightInTree(note is { } s ? (s.PhraseIndex, s.FormulaIndex) : _chosen);
        }

        // ── Saving ───────────────────────────────────────────────────────────

        /// <summary>Saves the chant as a melody asset where the storage row says; without its
        /// recipe it is a plain melody, which opens in the piano roll only.</summary>
        private bool Save(bool withRecipe)
        {
            string label = withRecipe ? "Save Asset" : "Export Melody";
            string name = ResourceStorageControl.ResourceTitle?.Trim() ?? string.Empty;
            if (name.Length == 0)
            {
                MessageBoxLite.Show("Enter a Configuration Name ID before saving.", label, this);
                return false;
            }
            if (!_draft.IsBuilt)
            {
                MessageBoxLite.Show("Generate the chant before saving it.", label, this);
                return false;
            }
            var scope = ResourceStorageControl.SelectedScope;
            if (scope != ResourceStorageScope.System && _composition == null)
            {
                MessageBoxLite.Show("No composition is loaded, so the chant is saved as a system asset.", label, this);
                scope = ResourceStorageScope.System;
            }
            if ((!withRecipe || name != _savedName) && NameIsTaken(name, scope))
            {
                string free = NextFreeName(name, scope);
                switch (AssetNameCollisionDialog.Show(this, name, free))
                {
                    case AssetNameCollisionChoice.Overwrite: break;
                    case AssetNameCollisionChoice.SaveSequenced:
                        name = free;
                        if (withRecipe) ResourceStorageControl.ResourceTitle = free;
                        break;
                    default: return false;
                }
            }
            try
            {
                var asset = _draft.BuildAsset(name, ResourceStorageControl.Seed);
                if (!withRecipe) asset = asset with { ByzantineRecipe = null };
                if (scope is ResourceStorageScope.System or ResourceStorageScope.Both) MelodyAssetManager.Instance.Register(asset);
                if (scope is ResourceStorageScope.Local or ResourceStorageScope.Both) _composition!.RegisterMelodyAsset(asset);
            }
            catch (Exception ex)
            {
                MessageBoxLite.Show($"{label} failed: {ex.Message}", label, this);
                return false;
            }
            if (withRecipe)
            {
                _savedName = name;
                _unsaved = false;
                _tree?.Rebuild(_draft, name);
            }
            AssetSaved?.Invoke(this, EventArgs.Empty);
            return true;
        }

        private bool NameIsTaken(string name, ResourceStorageScope scope)
            => (scope != ResourceStorageScope.Local && MelodyAssetManager.Instance.Get(name) != null)
               || (scope != ResourceStorageScope.System && _composition != null && _composition.HoldsMelodyAsset(name));

        private string NextFreeName(string name, ResourceStorageScope scope)
        {
            int n = 2;
            while (NameIsTaken($"{name}-{n}", scope)) n++;
            return $"{name}-{n}";
        }

        /// <summary>Opens a chant saved by this studio, with its phrases as they were. False,
        /// with a message, when the library does not hold its formulas, or when the user keeps
        /// the unsaved chant now shown.</summary>
        public bool OpenAsset(MelodyAsset asset)
        {
            if (asset.ByzantineRecipe is not { } recipe || !MayDiscard()) return false;
            var draft = ByzantineChantDraft.FromRecipe(_formulas, recipe, out string? failure);
            if (draft == null)
            {
                MessageBoxLite.Show($"'{asset.ResourceNameId}' cannot be opened in the studio. {failure}", StudioName, this);
                return false;
            }
            StopPlaying();
            _draft = draft;
            ForgetSavedState();
            _savedName = asset.ResourceNameId;
            ResourceStorageControl.ResourceTitle = asset.ResourceNameId;
            ResourceStorageControl.Seed = recipe.Seed;
            ShowDraft();
            ShowTree();
            return true;
        }

        protected override void Accept() => Close();
        protected override void Cancel() => Close();

        protected override void OnClosing(CancelEventArgs e)
        {
            if (MayDiscard()) StopPlaying();
            else e.Cancel = true;
            base.OnClosing(e);
        }

        // ── What the lists show ──────────────────────────────────────────────

        private abstract class ShownRow : INotifyPropertyChanged
        {
            public event PropertyChangedEventHandler? PropertyChanged;
            protected void Changed(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }

        private sealed class FormulaRow
        {
            private readonly ByzantineChantStudioWindow _studio;
            public FormulaRow(ByzantineChantStudioWindow studio, ByzantineFormula formula) { _studio = studio; Formula = formula; }
            public ByzantineFormula Formula { get; }
            public string CadencePitch => _studio._draft.NameOf(Formula.ExitDegree);
            public string Notes => _studio.NotesOf(Formula);
            public string Accents => Formula.AccentPattern;
            public string Beats => BeatsOf(Formula);
            public string Page => PageOf(Formula);
            public bool IsAllowed
            {
                get => _studio._draft.IsAllowed(Formula);
                set
                {
                    _studio._draft.SetAllowed(Formula, value);
                    _studio.FillBasicProperties();
                    _studio.ShowPhrases();
                }
            }
        }

        private sealed class FormulaBlockRow : ShownRow
        {
            private bool _isChosen, _isSounding;
            public FormulaBlockRow(int phrase, int index, string notes) { Phrase = phrase; Index = index; Notes = notes; }
            public int Phrase { get; }
            public int Index { get; }
            public string Notes { get; }
            public bool IsChosen { get => _isChosen; set { if (_isChosen != value) { _isChosen = value; Changed(nameof(IsChosen)); } } }
            public bool IsSounding { get => _isSounding; set { if (_isSounding != value) { _isSounding = value; Changed(nameof(IsSounding)); } } }
        }

        /// <summary>The row of the phrase at one place of the chant. <see cref="Refresh"/> reads
        /// the phrase now standing there.</summary>
        private sealed class PhraseRow : ShownRow
        {
            private readonly ByzantineChantStudioWindow _studio;
            private List<int> _cadences = new();
            private ByzantinePhrase? _shown;

            public PhraseRow(ByzantineChantStudioWindow studio, int index) { _studio = studio; Index = index; }

            private ByzantineDraftPhrase Phrase => _studio._draft.Phrases[Index];

            public int Index { get; }
            public string Title => $"Phrase {Index + 1}";
            public bool IsClosing => Index == _studio._draft.Phrases.Count - 1;
            public bool IsBuilt => Phrase.Built != null;
            public bool IsUnlocked => !Phrase.IsLocked;
            public bool CanChooseCadence => !IsClosing && IsUnlocked;
            public List<string> CadenceNames { get; private set; } = new();
            public List<FormulaBlockRow> Formulas { get; private set; } = new();

            public void Refresh()
            {
                _cadences = _studio._draft.CadenceDegrees().ToList();
                if (Phrase.CadenceDegree is int asked && !_cadences.Contains(asked)) _cadences.Add(asked);
                var names = IsClosing ? new List<string> { ClosingCadence }
                    : _cadences.Select(_studio._draft.NameOf).Prepend(FreeCadence).ToList();
                if (!names.SequenceEqual(CadenceNames))
                {
                    CadenceNames = names;
                    Changed(nameof(CadenceNames));
                }
                if (!ReferenceEquals(_shown, Phrase.Built) || (Phrase.Built == null) != (Formulas.Count == 0))
                {
                    _shown = Phrase.Built;
                    Formulas = _shown?.Formulas.Select((f, i) => new FormulaBlockRow(Index, i, _studio.NotesOf(f))).ToList() ?? new();
                    Changed(nameof(Formulas));
                }
                foreach (string name in new[] { nameof(CadenceName), nameof(AccentPattern), nameof(IsLocked), nameof(IsBuilt), nameof(IsUnlocked), nameof(CanChooseCadence) })
                    Changed(name);
            }

            public string CadenceName
            {
                get => IsClosing ? ClosingCadence : Phrase.CadenceDegree is int d ? _studio._draft.NameOf(d) : FreeCadence;
                set
                {
                    int at = CadenceNames.IndexOf(value ?? string.Empty);
                    if (IsClosing || at < 0 || value == CadenceName) return;
                    _studio._draft.SetCadence(Index, at == 0 ? null : _cadences[at - 1]);
                    _studio.PhraseWasSet();
                }
            }

            public string AccentPattern
            {
                get => Phrase.AccentPattern ?? string.Empty;
                set
                {
                    if ((value ?? string.Empty) == AccentPattern) return;
                    if (_studio._draft.SetAccentPattern(Index, value) is { } failure) _studio.SayLater(failure);
                    else _studio.PhraseWasSet();
                }
            }

            public bool IsLocked
            {
                get => Phrase.IsLocked;
                set
                {
                    _studio._draft.SetLocked(Index, value);
                    _studio.PhraseWasSet();
                }
            }
        }

        // The rows are read again after the control that changed one has finished with it.
        private void PhraseWasSet()
        {
            _unsaved = true;
            Dispatcher.BeginInvoke(ShowPhrases);
        }

        private void SayLater(string message) => Dispatcher.BeginInvoke(() =>
        {
            ShowPhrases();
            MessageBoxLite.Show(message, StudioName, this);
        });
    }
}
