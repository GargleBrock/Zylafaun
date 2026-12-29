using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Zylafaun.Models;
using Zylafaun.Services.ChantStudio;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Navigation;
using Zylafaun.Services.Generators.GregorianChant.Stochastic;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;
using Zylafaun.Services.Infrastructure.StochasticChant.UI;
using Zylafaun.Services.Settings;
using Zylafaun.Views;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Views.Controls
{
    public partial class ChantFormControl : UserControl
    {
        private readonly EditingContext _editingContext;
        private bool _creationHasBegun;
        private bool _suppressRhythmDialog;

        /// <summary>True between a mouse release on an entry of the Rhythm list and the list
        /// closing (D479): a pick, which opens that rhythm's tuning page even when the entry
        /// was already shown. A list closed by a click outside, or on the box, has none.</summary>
        private bool _rhythmEntryPicked;
        private EventHandler? _modeSyncHandler;
        private ModeProfileEditorControl? _modeSyncEditor;

        public event EventHandler? FormModePresetChanged;

        /// <summary>
        /// Raised when the user confirms a full studio reset via the Reset/Clear button.
        /// The hosting window should clear the Asset Storage ResourceTitle field.
        /// </summary>
        public event EventHandler? StudioReset;

        /// <summary>
        /// Raised when the StructuralTimeline needs the user to enter a NameID.
        /// The hosting window should focus the Asset Storage title text field.
        /// </summary>
        public event EventHandler? FocusNameIdRequested;

        /// <summary>
        /// Raised when the dialog updates the composition NameID.
        /// The hosting window should sync this back to the ResourceTitle field.
        /// </summary>
        public event EventHandler? CompositionNameIdUpdated;

        /// <summary>
        /// Sets the StructuralTimeline's CompositionNameId (pass-through from the
        /// Asset Storage control's ResourceTitle field).
        /// </summary>
        public string CompositionNameId
        {
            get => StructuralTimeline?.CompositionNameId ?? string.Empty;
            set
            {
                if (StructuralTimeline != null)
                    StructuralTimeline.CompositionNameId = value;
                UpdateBeginCreationReadiness();
            }
        }

        public ChantFormControl()
        {
            InitializeComponent();

            // Move the Form content grid and the Extrema map control into their
            // DropdownBars' drawers. Both are declared as SIBLINGS in XAML because
            // WPF forbids x:Name on elements nested inside a UserControl instance
            // (MC3093 — each bar owns its own namescope). Pinning this control's
            // name scope on the moved elements keeps their ElementName bindings
            // resolving after the reparent. The extrema map fills its drawer
            // directly (no inset border), per the user's 2026-07-17 direction.
            var scope = NameScope.GetNameScope(this);
            NameScope.SetNameScope(FormContent, scope);
            NameScope.SetNameScope(ExtremaFunctionEditor, scope);
            ((Panel)ExtremaFunctionEditor.Parent).Children.Remove(ExtremaFunctionEditor);
            ExtremaBar.DrawerContent = ExtremaFunctionEditor;
            ((Panel)FormContent.Parent).Children.Remove(FormContent);
            FormBar.DrawerContent = FormContent;

            // Both bars' "?" help is declared in the XAML (HelpTopic attributes).

            // Register the time-signature picker's click with handledEventsToo:true so
            // it fires even if a parent control marked the press handled during routing
            // (the reason a plain MouseLeftButtonUp/PreviewMouseLeftButtonDown handler
            // never fired). Done in code-behind because XAML can't set handledEventsToo.
            EditableTimeSignatureDisplay.AddHandler(
                UIElement.PreviewMouseLeftButtonDownEvent,
                new MouseButtonEventHandler(EditableTimeSignatureDisplay_Click),
                handledEventsToo: true);

            // Initialize the editing context for the structural timeline
            _editingContext = new EditingContext();
            StructuralTimeline.EditingContext = _editingContext;

            Loaded += ChantFormControl_Loaded;
            FormModePresetsSource = ModePresetCatalog.All;

            // Auto-refresh navigator when timeline structure changes
            StructuralTimeline.StructureChanged += OnTimelineStructureChanged;

            // When "Begin Creation" is clicked, ensure the navigator opens
            StructuralTimeline.CreationBegun += OnCreationBegun;

            // Forward NameID focus requests to the parent window
            StructuralTimeline.FocusNameIdRequested += (_, _) => FocusNameIdRequested?.Invoke(this, EventArgs.Empty);

            // Provide readiness check (Mode + Rhythm) and forward focus requests
            StructuralTimeline.IsModeSelectedCheck = IsReadyForCreation;
            StructuralTimeline.FocusModeRequested += (_, _) => FormModeComboBox?.Focus();

            // The suite root node now drives Begin Creation: when the user clicks
            // the suite rectangle in the timeline (only enabled once Mode + Rhythm
            // are set), the timeline raises this event and we run the same flow
            // that the old Begin Creation button used to run.
            StructuralTimeline.BeginCreationRequested += (_, _) => HandleBeginCreation();

            // Forward title sync-back from dialog to parent
            StructuralTimeline.CompositionNameIdUpdated += (_, _) => CompositionNameIdUpdated?.Invoke(this, EventArgs.Empty);

            UpdateLengthUi();

            AskForLength = AskForLengthInMessageBox;
            AskToDrawAgain = () => MessageBoxLite.ShowConfirmOverride(
                "Generate All draws the phrases and words of every chant unit again, in place of those there now. A unit with a lock in it stays as it is.",
                "Generate All", Window.GetWindow(this), "Generate All");

            // The conjunct-dominance and repercussion dials moved to the Chant Suite
            // Properties dialog (suite defaults) with per-unit overrides on the unit
            // dialog. They are no longer surfaced on the chant form.
        }

        /// <summary>
        /// Rolls the Form drawer's DropdownBar closed. Used by the host window
        /// when opening a tall sibling area (such as the Cells editor)
        /// so the studio doesn't truncate at the bottom of the work area.
        /// </summary>
        public void CollapseFormDrawer()
        {
            if (FormBar != null)
                FormBar.IsOpen = false;
        }

        /// <summary>
        /// Removes the Mode/Rhythm lane (the mode-tools button, the Mode box, the
        /// Rhythm box and the time-signature display) from the Form drawer and hands
        /// it to the caller, which places it in its own surface — the studio window
        /// puts it in the top lane of the "Mode &amp; Mode Framework" drop bar
        /// (2026-08-23). The lane's controls stay fields of this control, so every
        /// handler and every reader of FormModeComboBox / RhythmDropList keeps
        /// working; this control's name scope is pinned on the lane so the
        /// time-signature popup's ElementName binding still resolves after the move.
        /// Calling it twice returns the same lane without moving it again.
        /// </summary>
        public UIElement DetachModeRhythmLane()
        {
            if (ModeRhythmLane.Parent is Panel parent)
            {
                NameScope.SetNameScope(ModeRhythmLane, NameScope.GetNameScope(this));
                parent.Children.Remove(ModeRhythmLane);
            }
            return ModeRhythmLane;
        }

        private void ChantFormControl_Loaded(object sender, RoutedEventArgs e)
        {
            // Ensure mode options are populated if they haven't been already
            if (FormModeComboBox != null && FormModeComboBox.ItemsSource == null)
            {
                FormModeComboBox.ItemsSource = ModePresetCatalog.All;
            }

            UpdateBeginCreationReadiness();

            if (FormModeComboBox?.SelectedItem is ModePresetCatalog.ModePresetItem preset)
            {
                ApplyModeToExtremaEditor(preset);
            }

            // The Profile / Walker button follows the suite's word maker, which an opened
            // melody's recipe may set (D294 ninety-sixth amendment).
            if (StructuralTimeline?.TimelineViewModel?.ChantSuiteRoot is { } suite && !_wordMakerWatched)
            {
                suite.PropertyChanged += (_, args) =>
                {
                    if (args.PropertyName == nameof(Zylafaun.ViewModels.ChantStudio.ChantSuiteNode.WordMaker))
                        RefreshWordMakerToggle();
                };
                _wordMakerWatched = true;
            }
            RefreshWordMakerToggle();
        }

        private bool _wordMakerWatched;

        /// <summary>
        /// Profile / Walker (D294 ninety-sixth amendment): flips what makes the suite's words.
        /// The choice lives on the suite (<see cref="Zylafaun.ViewModels.ChantStudio.ChantSuiteNode.WordMaker"/>), read at the
        /// next Generate and kept in the recipe; the button only shows and sets it.
        /// </summary>
        private void WordMakerToggle_Click(object sender, RoutedEventArgs e)
        {
            if (StructuralTimeline?.TimelineViewModel?.ChantSuiteRoot is not { } suite) return;
            suite.WordMaker = suite.WordMaker == ChantWordMaker.Profile
                ? ChantWordMaker.Walker
                : ChantWordMaker.Profile;
            RefreshWordMakerToggle();
            Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                "WordProfile", $"Words made by: {suite.WordMaker} (takes effect at the next Generate).");
        }

        private void RefreshWordMakerToggle()
        {
            if (WordMakerToggle is null) return;
            bool profile = StructuralTimeline?.TimelineViewModel?.ChantSuiteRoot?.WordMaker != ChantWordMaker.Walker;
            SplitBorderToggle.SetState(WordMakerToggle,
                profile ? SplitBorderToggleState.Initial : SplitBorderToggleState.Alternate);
            WordMakerToggle.Content = profile ? "Profile" : "Walker";
        }

        public Composition? Composition
        {
            get => StructuralTimeline?.Composition;
            set
            {
                if (StructuralTimeline != null)
                    StructuralTimeline.Composition = value;
                SyncRhythmComboFromModel();
            }
        }

        /// <summary>
        /// Synchronizes the RhythmDropList selection from the Composition model.
        /// </summary>
        private void SyncRhythmComboFromModel()
        {
            if (RhythmDropList == null || Composition == null) return;

            _suppressRhythmDialog = true;
            RhythmDropList.SelectedIndex = Composition.RhythmApproach switch
            {
                // PseudoMetric splits into two dropdown items — Strict (0) and Free (1) —
                // distinguished by the metered-gradient realization (Intermixed vs Extended).
                RhythmApproach.PseudoMetric => ModelIsFreeMetric() ? 1 : 0,
                RhythmApproach.Solesmes => 2,
                RhythmApproach.Semiological => 3,
                _ => 0
            };
            _suppressRhythmDialog = false;
        }

        /// <summary>
        /// Whether the active pseudo-metric tuning is "Free" (Extended / thirty-second
        /// graduation) rather than "Strict" (Intermixed / standard metric lengths).
        /// The pseudo-metric mode now stands in for the old Intermixed↔Extended slider, so
        /// the slider's value (<see cref="RhythmRealizationParameters.GradientRealization"/>)
        /// is the discriminator: ≥ 0.5 = Free, else Strict.
        /// </summary>
        private static bool ModelIsFreeMetric()
            => PseudoMetricRhythmAllocator.Parameters.GradientRealization >= 0.5;

        /// <summary>
        /// Returns the currently selected <see cref="RhythmApproach"/> from the
        /// Rhythm drop list, independent of whether a Composition is loaded.
        /// </summary>
        public RhythmApproach SelectedRhythmApproach
        {
            get => RhythmDropList?.SelectedIndex switch
            {
                0 => RhythmApproach.PseudoMetric,   // Pseudo-metric
                1 => RhythmApproach.PseudoMetric,   // Free Metric
                2 => RhythmApproach.Solesmes,
                3 => RhythmApproach.Semiological,
                _ => RhythmApproach.PseudoMetric
            };
            set
            {
                if (RhythmDropList == null) return;
                _suppressRhythmDialog = true;
                RhythmDropList.SelectedIndex = value switch
                {
                    // PseudoMetric resolves to Strict (0) or Free (1) from the active
                    // tuning; callers that restore tuning must do so before setting this.
                    RhythmApproach.PseudoMetric => ModelIsFreeMetric() ? 1 : 0,
                    RhythmApproach.Solesmes => 2,
                    RhythmApproach.Semiological => 3,
                    _ => 0
                };
                _suppressRhythmDialog = false;
            }
        }

        /// <summary>
        /// The time signature chosen in the form's meter picker (beside the Rhythm
        /// combo). Drives the bar grid for all chant rhythm generation. Defaults to
        /// 4/4 until the user picks a meter asset.
        /// </summary>
        public TimeSignature SelectedTimeSignature { get; private set; } = new(4, 4);

        /// <summary>
        /// Sets the meter picker's signature programmatically (display + value) —
        /// used when a recipe is rehydrated so regeneration reproduces the bar grid.
        /// </summary>
        public void SetTimeSignature(int numerator, int denominator)
        {
            if (numerator <= 0 || denominator <= 0) return;
            SelectedTimeSignature = new TimeSignature(numerator, denominator);
            if (EditableTimeSigNumerator != null)
                EditableTimeSigNumerator.Text = numerator.ToString();
            if (EditableTimeSigDenominator != null)
                EditableTimeSigDenominator.Text = denominator.ToString();
        }

        public ExtremaFunctionEditorControl ExtremaFunctionEditorControl => ExtremaFunctionEditor;

        public System.Collections.IEnumerable? FormModePresetsSource
        {
            get => FormModeComboBox?.ItemsSource;
            set
            {
                if (FormModeComboBox != null)
                {
                    FormModeComboBox.ItemsSource = value;
                }
            }
        }

        public object? SelectedFormModePreset
        {
            get => FormModeComboBox?.SelectedItem;
            set
            {
                if (FormModeComboBox != null)
                {
                    // Ensure the items source is populated before assigning the
                    // selected item; otherwise WPF silently drops the selection
                    // because the value isn't part of the (null) item collection.
                    // This matters when ApplyRecipe runs before the Loaded handler.
                    if (FormModeComboBox.ItemsSource == null)
                    {
                        FormModeComboBox.ItemsSource = ModePresetCatalog.All;
                    }
                    FormModeComboBox.SelectedItem = value;
                }
            }
        }

        private void RhythmDropList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdateLengthUi();
            UpdateBeginCreationReadiness();

            if (Composition != null && RhythmDropList != null)
            {
                Composition.RhythmApproach = RhythmDropList.SelectedIndex switch
                {
                    0 => RhythmApproach.PseudoMetric,   // Pseudo-metric
                    1 => RhythmApproach.PseudoMetric,   // Free Metric
                    2 => RhythmApproach.Solesmes,
                    3 => RhythmApproach.Semiological,
                    _ => RhythmApproach.PseudoMetric
                };
            }

            // When the selection actually changed via the list (not a programmatic
            // sync), apply the chosen pseudo-metric mode.
            if (!_suppressRhythmDialog && IsLoaded)
            {
                int idx = RhythmDropList?.SelectedIndex ?? 0;
                if (idx == 0 || idx == 1)
                {
                    // The mode replaces the Intermixed↔Extended slider: Strict pins it to
                    // Intermixed (0.0, standard metric lengths), Free to Extended (1.0,
                    // graduation by added thirty-seconds). Both run the metered gradient.
                    PseudoMetricRhythmAllocator.Parameters = PseudoMetricRhythmAllocator.Parameters with
                    {
                        EnableMeteredGradient = true,
                        GradientRealization = idx == 1 ? 1.0 : 0.0
                    };
                }
            }
        }

        /// <summary>A mouse release on an entry of the Rhythm list: marks the pick, read
        /// when the list closes. Seen before the entry turns the release into a selection,
        /// so it marks the entry already shown as well as a new one.</summary>
        private void RhythmEntry_Released(object sender, MouseButtonEventArgs e)
            => _rhythmEntryPicked = true;

        private void RhythmDropList_DropDownClosed(object sender, EventArgs e)
        {
            // Only a pick opens the tuning page (D479): the house drop list also closes on a
            // click outside it and on a second click on its box, and neither is a pick.
            bool picked = _rhythmEntryPicked;
            _rhythmEntryPicked = false;
            if (!picked || _suppressRhythmDialog || !IsLoaded) return;

            int idx = RhythmDropList?.SelectedIndex ?? 0;
            var owner = Window.GetWindow(this);

            // Pseudo-metric, Free Metric, Solesmes and Semiological each have their own
            // bespoke tuning dialog. The two pseudo-metric modes share the PseudoMetric allocator
            // but open the tuning dialog in their respective mode (the mode stands in for the
            // former Intermixed↔Extended slider). Semiological's page since D479 first amendment.
            if (idx == 0 || idx == 1)
            {
                var mode = idx == 1 ? PseudoMetricMode.FreeMetric : PseudoMetricMode.PseudoMetric;
                var dialog = new RhythmTuningDialog(mode);
                if (owner != null) dialog.Owner = owner;
                dialog.ShowDialog();
            }
            else if (idx == 2)
            {
                var dialog = new SolesmesRhythmTuningDialog();
                if (owner != null) dialog.Owner = owner;
                dialog.ShowDialog();
            }
            else if (idx == 3)
            {
                // D479 first amendment: Semiological has its own page.
                var dialog = new SemiologicalRhythmTuningDialog();
                if (owner != null) dialog.Owner = owner;
                dialog.ShowDialog();
            }
        }

        /// <summary>
        /// Opens the meter-asset picker beside the Rhythm drop list. Lists each
        /// registered meter asset by <b>signature only</b> (e.g. 4/4, 6/8) —
        /// distinct numerator/denominator pairs, ordered; rhythmic partitioning
        /// (accent grouping) is intentionally not shown here. Populated live from
        /// <see cref="MeterRegistry"/> each time it opens.
        /// </summary>
        private void EditableTimeSignatureDisplay_Click(object sender, MouseButtonEventArgs e)
        {
            if (TimeSignatureMenuPanel == null || TimeSignaturePopup == null)
                return;

            e.Handled = true;

            try
            {
                TimeSignatureMenuPanel.Children.Clear();

                // Match the meter asset list: only registered meters (those with
                // accent data). We show the signature only — distinct numerator/
                // denominator pairs, ordered; the rhythmic partitioning is ignored.
                var signatures = Zylafaun.Services.MeterRegistry.Instance.GetAllMeters()
                    .Where(m => m.BeatMap.AccentsBySubdivision.Count > 0)
                    .Select(m => (Numerator: m.Signature.Numerator, Denominator: m.Signature.Denominator))
                    .Distinct()
                    .OrderBy(s => s.Numerator)
                    .ThenBy(s => s.Denominator)
                    .ToList();

                if (signatures.Count == 0)
                {
                    TimeSignatureMenuPanel.Children.Add(new TextBlock
                    {
                        Text = "No meter assets",
                        Foreground = System.Windows.Media.Brushes.Gray,
                        FontSize = 11,
                        Margin = new Thickness(8, 4, 8, 4),
                        HorizontalAlignment = HorizontalAlignment.Center
                    });
                }
                else
                {
                    foreach (var (numerator, denominator) in signatures)
                    {
                        var item = new Button
                        {
                            Content = $"{numerator}/{denominator}",
                            Tag = (numerator, denominator),
                        };
                        item.Click += TimeSignatureMenuItem_Click;
                        TimeSignatureMenuPanel.Children.Add(item);
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ChantFormControl] Time-signature menu build failed: {ex.Message}");
            }

            // Defer opening to after this click fully completes. Opening a
            // StaysOpen=False popup synchronously inside the mouse-up makes WPF
            // treat the triggering click as a click-outside and dismiss it
            // immediately — the "nothing happens" symptom.
            Dispatcher.BeginInvoke(
                new Action(() => { TimeSignaturePopup.IsOpen = true; }),
                System.Windows.Threading.DispatcherPriority.Input);
        }

        /// <summary>
        /// Applies the chosen meter signature to the clickable display. (Feeding it
        /// into rhythm generation / persistence is the next wiring step.)
        /// </summary>
        private void TimeSignatureMenuItem_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button { Tag: (int numerator, int denominator) })
            {
                SelectedTimeSignature = new TimeSignature(numerator, denominator);
                if (EditableTimeSigNumerator != null)
                    EditableTimeSigNumerator.Text = numerator.ToString();
                if (EditableTimeSigDenominator != null)
                    EditableTimeSigDenominator.Text = denominator.ToString();
            }

            if (TimeSignaturePopup != null)
                TimeSignaturePopup.IsOpen = false;
        }

        private void FormModeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            FormModePresetChanged?.Invoke(this, EventArgs.Empty);
            UpdateBeginCreationReadiness();

            // D223 first amendment (2026-08-23): the Rhythm box is disabled until a
            // mode is entered, and entering one rolls the remainder of the
            // "Mode & Mode Framework" drawer open (the Mode/Framework pane appears
            // beneath the lane). A cleared mode disables Rhythm again; the pane is
            // left as it is.
            bool hasMode = FormModeComboBox?.SelectedItem != null;
            if (RhythmDropList != null)
                RhythmDropList.IsEnabled = hasMode;
            if (hasMode
                && Window.GetWindow(this) is DiatonicModalMonophonyStudioWindow studio)
            {
                studio.ShowModeFrameworkPane();
            }

            // Propagate mode number into the timeline node tree so every node
            // carries its mode specification (inheriting from the root unless
            // explicitly overridden at a deeper level).
            if (FormModeComboBox?.SelectedItem is ModePresetCatalog.ModePresetItem preset)
            {
                var vm = StructuralTimeline?.TimelineViewModel;
                if (vm != null)
                {
                    int modeNumber = preset.Profile.ModeNumber;
                    // The initially-selected mode IS the Chant Suite Framing Mode:
                    // the first unit's mode and the default for newly-created units.
                    // Units carry null Mode (inherit) and receive it via PropagateMode;
                    // a unit with an explicit Mode is a deliberate override.
                    vm.ChantSuiteRoot.FramingMode = modeNumber;
                    vm.ChantSuiteRoot.Mode = modeNumber;
                    vm.ChantSuiteRoot.PropagateMode(modeNumber);
                }

                ApplyModeToExtremaEditor(preset);
            }
        }

        private void ApplyModeToExtremaEditor(ModePresetCatalog.ModePresetItem preset)
        {
            if (preset?.Profile == null)
                return;

            var settings = new SharedSettingsStore().Load();
            int basePitch = Math.Clamp(settings.ChantBasePitch, 0, 127);

            const int ambitusPadding = 5;
            int finalMidi = Math.Clamp(basePitch + preset.Profile.Final, 0, 127);
            int ambitusHighMidi = Math.Clamp(finalMidi + preset.Profile.AmbitusHigh, 0, 127);
            int ambitusLowMidi = Math.Clamp(finalMidi + preset.Profile.AmbitusLow, 0, 127);
            int topMidi = Math.Clamp(ambitusHighMidi + ambitusPadding, 0, 127);
            int bottomMidi = Math.Clamp(ambitusLowMidi - ambitusPadding, 0, 127);

            ExtremaFunctionEditor.ApplyModeContext(
                preset.Profile.ModeNumber,
                preset.Profile.ModeName,
                preset.Profile.IsAuthentic,
                finalMidi,
                topMidi,
                bottomMidi,
                ambitusHighMidi,
                ambitusLowMidi);
        }

        private void UpdateLengthUi()
        {
            if (LengthLabel == null || LengthValueTextBox == null || RhythmDropList == null)
                return;

            bool isPseudoMetric = RhythmDropList.SelectedIndex == 0 || RhythmDropList.SelectedIndex == 1;
            LengthLabel.Text = isPseudoMetric ? "Msrs:" : "Secs:";
        }

        // ── The Msrs box (ruling C215) ──────────────────────────────────────────

        /// <summary>The number of measures in the Msrs box; null when it holds none.</summary>
        internal int? MeasuresAskedFor
            => int.TryParse(LengthValueTextBox?.Text, out int measures) && measures > 0 ? measures : null;

        /// <summary>Shows the length a piece was given in the Msrs box; empty when it was given none.</summary>
        public void ShowMeasuresAskedFor(WantedMeasures? wanted)
            => LengthValueTextBox.Text = wanted?.Count.ToString() ?? string.Empty;

        /// <summary>The question put when no antiphon of the wanted length was found: the length and
        /// the measures the user chose, or null when they cancelled.</summary>
        internal Func<AntiphonLengthsFound, (int Length, MeasuresTaken Taken)?> AskForLength { get; set; }

        /// <summary>The question put before Generate All draws phrases and words anew over those
        /// there now.</summary>
        internal Func<bool> AskToDrawAgain { get; set; }

        /// <summary>How many longer lengths the question offers: the nearest ones.</summary>
        private const int LongerLengthsOffered = 12;

        /// <summary>
        /// Gives the antiphon just laid out the length in the Msrs box (ruling C215): lays it out
        /// again from a seed that ends in that measure, and returns that seed. Where there is none,
        /// the user is asked. Null when nothing was changed: the box is empty, the suite is not one
        /// antiphon, its rhythm is not written in measures, or the user cancelled.
        /// </summary>
        /// <param name="recipe">The studio's settings as they stand, for the search.</param>
        internal int? GiveAntiphonItsLength(Func<Models.Resources.Melodies.ChantGenerationRecipe> recipe)
        {
            var vm = StructuralTimeline?.TimelineViewModel;
            if (vm?.ChantSuiteRoot is not { } suite) return null;
            suite.WantedMeasures = null;
            if (MeasuresAskedFor is not int wanted || !AntiphonLength.CanBeGiven(suite, SelectedRhythmApproach))
                return null;

            // The search lays the antiphon out anew each time, so the phrases and words there now
            // are not carried into it.
            var settings = recipe();
            settings.Suite.Children[0].Children.Clear();
            AntiphonLengthsFound found;
            using (Services.Infrastructure.LongRunningWork.Begin($"Chant studio: looking for an antiphon of {wanted} measures"))
                found = AntiphonLength.Find(settings, wanted, suite.Children[0].NodeSeed ?? vm.Seed);

            if (found.Seed is int seed)
                return TakeAntiphon(vm, suite, seed, new WantedMeasures(wanted));
            if (found.SeedOfLength.Count == 0 || AskForLength(found) is not { } answer)
                return null;
            if (answer.Taken == MeasuresTaken.All)
                LengthValueTextBox.Text = answer.Length.ToString();
            return TakeAntiphon(vm, suite, found.SeedOfLength[answer.Length],
                new WantedMeasures(answer.Taken == MeasuresTaken.All ? answer.Length : wanted, answer.Taken));
        }

        private int TakeAntiphon(ViewModels.ChantStudio.StructuralTimelineViewModel vm,
            ViewModels.ChantStudio.ChantSuiteNode suite, int seed, WantedMeasures wanted)
        {
            // An open phrase is one of those about to go; its antiphon stays open.
            if (vm.CurrentLevel == EditingLevel.Phrase) vm.DrillUp();
            suite.WantedMeasures = wanted;
            AntiphonLength.DrawAgain(vm, suite, seed);
            StructuralTimeline.RaiseStructureChanged();
            return seed;
        }

        private (int Length, MeasuresTaken Taken)? AskForLengthInMessageBox(AntiphonLengthsFound found)
        {
            var owner = Window.GetWindow(this);
            string Measures(int n) => n == 1 ? "1 measure" : $"{n} measures";
            if (found.Longer.Count == 0)
            {
                int only = MessageBoxLite.ShowChoices(
                    $"No antiphon of {Measures(found.Wanted)} was found. The longest has {found.Longest}.",
                    "Msrs", owner, [$"Make an antiphon of {Measures(found.Longest)}"]);
                return only == 0 ? (found.Longest, MeasuresTaken.All) : null;
            }

            var longer = found.Longer.Take(LongerLengthsOffered).ToList();
            int nearest = longer[0], wanted = found.Wanted;
            var choices = LengthChoices(wanted, nearest);
            string message = $"No antiphon of {Measures(wanted)} was found. The "
                + (found.Shortest > wanted ? "shortest" : "next longer one") + $" has {nearest}.";
            var (choice, entry) = MessageBoxLite.ShowChoicesWithList(message, "Msrs", owner,
                "Make an antiphon of", longer.Select(l => l.ToString()).ToList(), "measures",
                choices.Select(c => c.Text).ToList());
            if (choice < 0) return null;
            if (choice == 0) return entry >= 0 ? (longer[entry], MeasuresTaken.All) : null;
            return (nearest, choices[choice - 1].Taken);
        }

        /// <summary>The choices that fill the wanted number from an antiphon of
        /// <paramref name="generated"/> measures; both ends only where there are two to fill.</summary>
        internal static IReadOnlyList<(string Text, MeasuresTaken Taken)> LengthChoices(int wanted, int generated)
        {
            string Measures(int n) => n == 1 ? "measure" : $"{n} measures";
            var choices = new List<(string, MeasuresTaken)>
            {
                ($"Take the first {Measures(wanted)} of {generated}, from the first one forward", MeasuresTaken.FromTheFirst),
                ($"Take the last {Measures(wanted)} of {generated}, from the last one backward", MeasuresTaken.FromTheLast),
            };
            if (wanted > 1)
                choices.Add(($"Take from both ends of {generated} until they meet: first {(wanted + 1) / 2}, last {wanted / 2}", MeasuresTaken.FromBothEnds));
            return choices;
        }

        private void LengthValueTextBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            e.Handled = !e.Text.All(char.IsDigit);
        }

        private void LengthValueTextBox_OnPaste(object sender, DataObjectPastingEventArgs e)
        {
            if (!e.SourceDataObject.GetDataPresent(DataFormats.Text, true))
            {
                e.CancelCommand();
                return;
            }

            var text = e.SourceDataObject.GetData(DataFormats.Text) as string ?? string.Empty;
            if (!text.All(char.IsDigit))
            {
                e.CancelCommand();
            }
        }

        /// <summary>
        /// True when the user has set everything required to begin creation:
        /// a Mode preset and a Rhythm approach. The Asset Name ID is intentionally
        /// not part of this gate — it is enforced separately when needed.
        /// </summary>
        private bool IsReadyForCreation()
        {
            bool hasMode = FormModeComboBox?.SelectedItem != null;
            bool hasRhythm = RhythmDropList != null && RhythmDropList.SelectedIndex >= 0;
            return hasMode && hasRhythm;
        }

        /// <summary>
        /// Pushes current readiness state into the timeline so the suite root
        /// node can enable/disable its click-to-begin affordance accordingly.
        /// </summary>
        private void UpdateBeginCreationReadiness()
        {
            StructuralTimeline?.SetCreationReady(!_creationHasBegun && IsReadyForCreation());
        }

        private void HandleBeginCreation()
        {
            DetachModeSync();

            var vm = StructuralTimeline?.TimelineViewModel;
            if (vm == null) return;

            var suiteNode = vm.ChantSuiteRoot;
            if (suiteNode == null) return;

            // Sync NameID into the cycle node title
            if (!string.IsNullOrWhiteSpace(CompositionNameId))
                suiteNode.Title = CompositionNameId;

            // The creation-gate suite dialog exposes the "Auto-complete structure
            // on close" checkbox (ISS-020); capture it so we can build the tree
            // below. Defaults to false when the dialog isn't shown (already
            // configured) — in that case only the legacy recipe flag can drive it.
            bool autoCompleteOnClose = false;

            // If the realization vector is still at (0,0,0), the user hasn't
            // configured it yet — open the properties dialog before proceeding.
            if (suiteNode.RealizationAlpha == 0.0
                && suiteNode.RealizationBeta == 0.0
                && suiteNode.RealizationGamma == 0.0)
            {
                var dialog = new Dialogs.ChantSuitePropertiesDialog(suiteNode, CompositionNameId)
                {
                    Owner = Window.GetWindow(this),
                    WindowStartupLocation = WindowStartupLocation.CenterOwner
                };

                if (dialog.ShowDialog() != true)
                    return; // User cancelled — abort creation.

                autoCompleteOnClose = dialog.AutoCompleteOnClose;
            }

            // Build the tree when the user ticked "Auto-complete structure on
            // close" in the gate dialog, or when a rehydrated recipe set the
            // legacy creation-time flag. CompleteSubtreePreservingLayout mirrors
            // the timeline/navigator path (ISS-020): predefined nodes fill
            // silently; incomplete user-defined (Inventio/Ficta) nodes are
            // completed stochastically here (no prompt — the suite starts empty
            // during creation, so the assemblage template seeds defined units).
            if (autoCompleteOnClose || suiteNode.IsAutocompleteEnabled)
            {
                int created = vm.CompleteSubtreePreservingLayout(suiteNode, includeUserDefined: true);
                System.Diagnostics.Debug.WriteLine($"[BeginCreation] Autocomplete: {created} nodes created, assemblage={suiteNode.Assemblage}");
            }

            StructuralTimeline.RaiseCreationBegun();
            vm.DrillDownIntoNode(suiteNode);
            StructuralTimeline.RaiseStructureChanged();

            // Creation has started: lock the suite-root click affordance and
            // reveal Generate All. The post-creation Reset/Clear role lives on
            // the always-on Reset/Clear button in the Asset Storage control.
            _creationHasBegun = true;
            UpdateBeginCreationReadiness();
            GenerateAllButton.Visibility = Visibility.Visible;
        }

        /// <summary>
        /// Public entry point for an externally-triggered Reset/Clear. The
        /// hosting studio window shows the Save &amp; Clear / Clear / Cancel
        /// choice dialog and only invokes this method when the user has chosen
        /// to proceed (with or without saving first). This method itself
        /// performs the clear unconditionally — no confirmation prompt.
        /// </summary>
        public void RequestResetClear()
        {
            ResetStudio();
        }

        /// <summary>
        /// Wipes the studio clean: resets the cycle node, clears the timeline,
        /// navigates back to the composition root, and restores the Begin Creation button.
        /// </summary>
        private void ResetStudio()
        {
            var vm = StructuralTimeline?.TimelineViewModel;
            if (vm == null) return;

            // Navigate back to composition root before clearing
            while (vm.CurrentLevel != EditingLevel.CompositionRoot)
                vm.DrillUp();

            // Reset the cycle node to default state
            vm.ChantSuiteRoot?.ResetToDefaults();
            // A cleared studio starts a new piece, and a new studio piece is the
            // profile's (D294 ninety-fifth and ninety-sixth amendments).
            if (vm.ChantSuiteRoot is { } clearedSuite)
                clearedSuite.WordMaker = ChantWordMaker.Profile;

            // Clear the timeline (at root level this resets to the default Chant Suite node)
            vm.ClearNodes();

            // Clear the NameID
            CompositionNameId = string.Empty;

            // A new piece has no length asked for.
            ShowMeasuresAskedFor(null);

            // Reset mode and rhythm selections so creation is gated again
            if (FormModeComboBox != null)
                FormModeComboBox.SelectedIndex = -1;
            if (RhythmDropList != null)
                RhythmDropList.SelectedIndex = -1;

            _creationHasBegun = false;
            GenerateAllButton.Visibility = Visibility.Collapsed;

            // Clear the latch so the readiness gate can again disable the
            // timeline lane until Mode/Rhythm are reselected.
            StructuralTimeline?.ResetCreationStarted();

            UpdateBeginCreationReadiness();

            // Notify the hosting window to clear the ResourceTitle field
            StudioReset?.Invoke(this, EventArgs.Empty);

            StructuralTimeline.RaiseStructureChanged();

            // Remove this control's tree from the 3D Navigator and reset the
            // re-open latch so a subsequent StructureChanged (from edits made
            // before the next Begin Creation) does not auto-rebuild the tree.
            ReleaseNavigatorTree();
            _navigatorWasOpen = false;
        }

        // The tree root currently shown in the navigator by this control (for toggle tracking)
        private INavigableTreeRoot? _navigatorTreeRoot;

        // Tracks whether the navigator was showing our tree before a clear operation
        // so we can rebuild the tree when the user adds new nodes after clearing.
        private bool _navigatorWasOpen;

        /// <summary>
        /// Handles "Begin Creation" — marks the navigator as needing to open
        /// so that the subsequent StructureChanged event builds and shows the tree.
        /// </summary>
        private void OnCreationBegun(object? sender, EventArgs e)
        {
            _navigatorWasOpen = true;
        }

        private void OnTimelineStructureChanged(object? sender, EventArgs e)
        {
            System.Diagnostics.Debug.WriteLine($"[OnTimelineStructureChanged] _navigatorTreeRoot={_navigatorTreeRoot != null}, _navigatorWasOpen={_navigatorWasOpen}");

            // A navigator click reveals the node in the timeline by drilling to its
            // level, which mutates the timeline Nodes and fires this event synchronously.
            // But the navigator's tree projection is drill-level-dependent, so rebuilding
            // it here would re-scope the tree and move the highlight off the node the user
            // just clicked (onto a neighbour, or off-screen entirely). The navigator has
            // already highlighted the clicked node directly; leave its scene untouched.
            if (StructuralTimeline.IsRevealingFromNavigator)
            {
                System.Diagnostics.Debug.WriteLine("[OnTimelineStructureChanged] EARLY RETURN — navigator-originated reveal in progress");
                return;
            }

            // Only auto-refresh the navigator if this control's tree is currently displayed
            // (or was recently displayed before a clear operation).
            if (_navigatorTreeRoot == null && !_navigatorWasOpen)
            {
                System.Diagnostics.Debug.WriteLine("[OnTimelineStructureChanged] EARLY RETURN — navigator not open");
                return;
            }

            var mainWindow = FindMainWindow();
            if (mainWindow == null)
            {
                System.Diagnostics.Debug.WriteLine("[OnTimelineStructureChanged] EARLY RETURN — FindMainWindow returned null");
                return;
            }

            // Always use ChantTimelineTreeRoot which projects the timeline node tree
            // (populated by FinishTree/autocomplete) into a navigable deep structure.
            // When a Composition is bound, BuildTree uses it as the visual root and
            // adds the Chant Suite as a lateral branch — but the timeline nodes are the
            // authoritative source of children, NOT the Composition's RootSheaf.

            // Reuse the same ChantTimelineTreeRoot instance if possible.
            if (_navigatorTreeRoot is ChantTimelineTreeRoot existingTree)
            {
                // Rebuild in-place — the Navigator will detect the RootNode PropertyChanged
                // and call Refresh(), preserving selection via _selectedNodeId.
                bool ok = existingTree.Rebuild(StructuralTimeline.TimelineViewModel);
                System.Diagnostics.Debug.WriteLine($"[OnTimelineStructureChanged] Rebuild in-place ok={ok}");

                if (!ok)
                {
                    // Timeline was cleared — remove the stale tree from the navigator.
                    mainWindow.HideDeepStructure(existingTree);
                    _navigatorTreeRoot = null;
                    System.Diagnostics.Debug.WriteLine("[OnTimelineStructureChanged] Tree cleared from navigator");
                }
                return;
            }

            // First time or after a clear: create a new shared instance.
            var treeRoot = ChantTimelineTreeRoot.FromViewModel(StructuralTimeline.TimelineViewModel);
            System.Diagnostics.Debug.WriteLine($"[OnTimelineStructureChanged] treeRoot={treeRoot != null} (type={treeRoot?.GetType().Name})");

            if (treeRoot != null)
            {
                _navigatorTreeRoot = treeRoot;
                _navigatorWasOpen = true;
                mainWindow.ShowDeepStructure(treeRoot);
                System.Diagnostics.Debug.WriteLine("[OnTimelineStructureChanged] ShowDeepStructure called");
            }
            else
            {
                _navigatorTreeRoot = null;
                System.Diagnostics.Debug.WriteLine("[OnTimelineStructureChanged] No tree to show");
            }
        }

        private void GenerateAllButton_Click(object sender, RoutedEventArgs e)
        {
            var vm = StructuralTimeline?.TimelineViewModel;
            var suiteNode = vm?.ChantSuiteRoot;
            if (suiteNode == null) return;

            // Use the studio's visible/editable seed (synced onto the timeline VM)
            // so the same seed + same parameters reproduce exactly the same melody.
            // Previously this picked a fresh Random.Shared seed each press, which
            // broke the studio's seed-reproducibility contract.
            int generationSeed = vm!.Seed;

            // C215: the units stay, and each is laid out again from the seed. Until then the
            // units themselves were cleared and, automatic completion being off, nothing was
            // put back: the button emptied the piece.
            if (suiteNode.Children.Count == 0) return;
            if (suiteNode.Children.Any(u => u.Children.Count > 0 && !AntiphonLength.HoldsLock(u)) && !AskToDrawAgain())
                return;

            // Navigate back to root to cleanly release current drill level
            while (vm.CurrentLevel != EditingLevel.CompositionRoot)
                vm.DrillUp();

            AntiphonLength.DrawAgain(vm, suiteNode, generationSeed);

            // Generate melodies — thread the user-controlled seed so the same
            // seed reliably reproduces the same melody.
            try
            {
                int seed = generationSeed;
                var generationRng = new Random(seed);
                var results = new ChantGenerationCoordinator().GenerateMelodies(
                    suiteNode, fragmentPicker: null, rng: generationRng);
                int totalNotes = results.Sum(r => r.Words.Sum(w => w.Schematic.Degrees.Length));
                System.Diagnostics.Debug.WriteLine($"[GenerateAll] {results.Count} units, {totalNotes} total notes");
                // The Extrema Map is drawn by the studio's draft rebuild, which the structure
                // change below schedules (SyncExtremaMapFromPiece, from the piece itself).
            }
            catch (Exception ex)
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show($"Generation failed: {ex.Message}",
                    "Generate All", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // Drill back down to show the new structure
            vm.DrillDownIntoNode(suiteNode);
            StructuralTimeline.RaiseStructureChanged();
        }

        /// <summary>
        /// Draws the Extrema Map from the generated piece itself: its emissions placed on the
        /// piece's timeline exactly as the studio's merge places them (each unit after the last
        /// note of the one before plus its verse-end rest), so the map's time, its bar scale and
        /// its unit and phrase lines agree with the score (his answer 2026-11-08). Before this
        /// the map was drawn from a separate preview emission under a random seed, laid end to
        /// end without the rests, so its places drifted from the score's.
        /// </summary>
        public void SyncExtremaMapFromPiece(
            IReadOnlyList<ChantMelodyGenerator.ChantUnitResult> unitResults,
            IReadOnlyList<SurfaceEmission> emissions,
            ulong barWidth,
            ulong interChantRest,
            MeasureSelection? selection = null)
        {
            var piece = ExtremaMapPiece.From(unitResults, emissions, barWidth, interChantRest);
            if (piece is null)
                return;
            // C215: where only some of its measures make the piece, the map shows those.
            if (selection is not null) piece = piece.Taken(selection);

            var editor = ExtremaFunctionEditor;
            double total = piece.TotalChronons;
            var points = new List<ExtremaPoint> { new(0.0, editor.FinalMidiNote, ExtremaPointKind.Endpoint) };
            points.AddRange(piece.Maxima
                .Select(m => new ExtremaPoint(
                    XPercent: Math.Clamp(m.Start / total, 0.0, 1.0),
                    MidiNote: m.Midi,
                    Kind: ExtremaPointKind.Maxima))
                .Where(p => p.XPercent > 0.0 && p.XPercent < 1.0)
                .OrderBy(p => p.XPercent));
            points.Add(new ExtremaPoint(1.0, editor.FinalMidiNote, ExtremaPointKind.Endpoint));
            editor.SetTypedPoints(points);
            editor.SetPieceTimeline(piece.TotalChronons, barWidth, piece.UnitStarts, piece.PhraseEnds);
        }

        private void ModeToolsButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.ContextMenu != null)
            {
                button.ContextMenu.PlacementTarget = button;
                button.ContextMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
                button.ContextMenu.IsOpen = true;
            }
        }

        private void ModeTools_Defaults_Click(object sender, RoutedEventArgs e)
        {
        }

        private void ModeTools_CustomizeOctoechos_Click(object sender, RoutedEventArgs e)
        {
            var studioWindow = Window.GetWindow(this) as DiatonicModalMonophonyStudioWindow;
            if (studioWindow == null) return;

            // If the Form drawer has a mode selected, push it into the Mode/Framework tab's combo
            if (FormModeComboBox?.SelectedItem is ModePresetCatalog.ModePresetItem preset)
            {
                studioWindow.ModeProfileEditor.SelectedModePreset = preset;
            }

            // Show the Mode/Framework pane in the "Mode & Mode Framework" drawer. (The
            // pane-selector toggles that used to do this were deleted 2026-08-23.)
            studioWindow.ShowModeFrameworkPane();

            // Ensure the ModeProfileEditor is expanded and select the Basic Properties tab
            studioWindow.ModeProfileEditor.IsExpanded = true;
            studioWindow.ModeProfileEditor.SelectBasicPropertiesTab();

            // If no mode was selected, auto-open the mode combo box on the Mode/Framework tab
            if (FormModeComboBox?.SelectedItem == null)
            {
                Dispatcher.BeginInvoke(() =>
                {
                    studioWindow.ModeProfileEditor.OpenModeCombo();
                });
            }

            // Keep syncing selections from the Basic Properties mode combo back to the Form drawer
            // until Begin Creation is clicked.
            DetachModeSync();
            _modeSyncEditor = studioWindow.ModeProfileEditor;
            _modeSyncHandler = (_, _) =>
            {
                if (_modeSyncEditor?.SelectedModePreset is ModePresetCatalog.ModePresetItem selected)
                {
                    FormModeComboBox.SelectedItem = selected;
                }
            };
            _modeSyncEditor.ModePresetChanged += _modeSyncHandler;
        }

        private void DetachModeSync()
        {
            if (_modeSyncEditor != null && _modeSyncHandler != null)
            {
                _modeSyncEditor.ModePresetChanged -= _modeSyncHandler;
            }
            _modeSyncHandler = null;
            _modeSyncEditor = null;
        }

        private void ModeTools_SelectCustomizedMode_Click(object sender, RoutedEventArgs e)
        {
        }

        private void ModeTools_CreateNewMode_Click(object sender, RoutedEventArgs e)
        {
        }

        private void OpenNavigator_Click(object sender, RoutedEventArgs e)
        {
            var mainWindow = FindMainWindow();
            if (mainWindow == null) return;

            // Toggle OFF only when the navigator is GENUINELY on screen showing our
            // tree. The auto-open machinery (Begin Creation / structure change) sets
            // _navigatorTreeRoot even when the panel is hidden, collapsed, or showing
            // something else; toggling on that field alone made this button hide-
            // nothing instead of opening the chant. Gate the hide on real visibility.
            if (_navigatorTreeRoot != null && mainWindow.IsDeepStructureVisible(_navigatorTreeRoot))
            {
                mainWindow.HideDeepStructure(_navigatorTreeRoot);
                _navigatorTreeRoot = null;
                _navigatorWasOpen = false;
                return;
            }

            // Otherwise SHOW the current chant. Refresh the existing tree in place when
            // we still hold one (keeps navigator selection/state); rebuild from the
            // timeline VM when it was cleared or never built. Always uses
            // ChantTimelineTreeRoot, which projects the timeline node tree (including
            // autocomplete-populated children) and handles the Composition-present case.
            if (_navigatorTreeRoot is ChantTimelineTreeRoot existing
                && existing.Rebuild(StructuralTimeline.TimelineViewModel))
            {
                _navigatorWasOpen = true;
                mainWindow.ShowDeepStructure(existing);
                return;
            }

            INavigableTreeRoot? treeRoot = ChantTimelineTreeRoot.FromViewModel(StructuralTimeline.TimelineViewModel);

            if (treeRoot == null)
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show("Add elements to the timeline first, or create a composition.",
                    "Nothing to Navigate", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            _navigatorTreeRoot = treeRoot;
            _navigatorWasOpen = true;
            mainWindow.ShowDeepStructure(treeRoot);
        }

        /// <summary>
        /// Walks the Owner chain to find the MainWindow.
        /// ChantFormControl lives inside DiatonicModalMonophonyStudioWindow, whose Owner is the MainWindow.
        /// </summary>
        private MainWindow? FindMainWindow()
        {
            var window = Window.GetWindow(this);
            while (window != null)
            {
                if (window is MainWindow mw)
                    return mw;
                window = window.Owner;
            }
            return null;
        }

        /// <summary>
        /// Removes this control's tree from the 3D Navigator.
        /// Called when the hosting window closes to prevent orphaned trees.
        /// </summary>
        public void ReleaseNavigatorTree()
        {
            if (_navigatorTreeRoot == null) return;

            var mainWindow = FindMainWindow();
            mainWindow?.HideDeepStructure(_navigatorTreeRoot);
            _navigatorTreeRoot = null;
        }
    }
}
