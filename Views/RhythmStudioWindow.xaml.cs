using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Zylafaun.Views.Controls;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Rhythms;
using Zylafaun.Services;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.ViewModels;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Views
{
    /// <summary>
    /// Rhythm Studio: manual creation of rhythm assets (no generator). The first
    /// input method is the accent-level bar strip (<see cref="Controls.RhythmAccentBarControl"/>):
    /// pick a meter, pick how many bars the rhythm covers (default 1), the strip fills
    /// with the meter's accent map replicated per bar, and Shift+wheel sculpts it into
    /// a rhythm. Save stores a <see cref="RhythmAsset"/> — a percussion channel in the
    /// abstract — in <see cref="RhythmAssetRegistry"/>.
    /// <para>Modeless singleton, same pattern as the Diatonic Modal Monophony Studio.</para>
    /// </summary>
    public partial class RhythmStudioWindow : DialogLiteWindow, Controls.IKeypadHost
    {
        private const int MaxBars = 16;

        // Singleton: only one Rhythm Studio at a time.
        private static RhythmStudioWindow? _instance;
        public static RhythmStudioWindow? Instance => _instance;

        /// <summary>
        /// Returns the live singleton Rhythm Studio, creating and showing it
        /// (modeless) if necessary; restores it from the minimized lane if parked.
        /// </summary>
        public static RhythmStudioWindow ShowOrActivate(Window? owner)
        {
            if (_instance == null)
            {
                _instance = new RhythmStudioWindow
                {
                    Owner = owner
                };
                _instance.Closed += (_, __) => _instance = null;
            }

            if (MinimizedDialogManager.IsMinimized(_instance))
            {
                MinimizedDialogManager.Restore(_instance);
            }
            else if (!_instance.IsVisible)
            {
                _instance.Show();
            }
            else
            {
                _instance.Activate();
            }

            // Every ordinary open is an open for WORK, so a standing read-only
            // display (D276) ends here; DisplayAssetReadOnly re-enters it after
            // this when a palette button is what is opening the studio.
            _instance.SetReadOnlyDisplay(false);

            return _instance;
        }

        /// <summary>
        /// Opens the studio displaying <paramref name="asset"/> read-only (D276, the
        /// palette button's right-click): the rhythm stands on the display lane and
        /// only playing works — Play, its loop button and its tempo slider. Every
        /// entering and saving control is off until the studio is closed or opened
        /// again for work. Refused, with a message, while an unsaved rhythm stands.
        /// </summary>
        public static void ShowAssetReadOnly(Window? owner, RhythmAsset asset)
        {
            ShowOrActivate(owner).DisplayAssetReadOnly(asset);
        }

        private ZyMeter? _selectedMeter;
        private TimeSignature? _signature;

        // One measure of meter accent levels; replicated to seed newly added bars.
        private int[] _fillPattern = Array.Empty<int>();

        // Guards BarCountCombo.SelectionChanged during programmatic changes.
        private bool _suppressBarCountRebuild;

        // The last auto-generated name we put in the name box. Auto-naming only
        // overwrites the box while its content is still ours (never user text).
        private string _lastAutoName = string.Empty;

        // ── Input method 2 state (percussion line + keypad) ──
        // Written durations per grid position (null = no written duration: the
        // attack lasts to the next attack). Always kept the same length as the
        // accent control's level strip.
        private int?[] _durations = Array.Empty<int?>();

        // Grid position where the next keypad symbol lands (the teal caret).
        private int _writePos;

        // Dots pending for the next duration key (0, 1 or 2); auto-clears after use.
        private int _dotsPending;

        private bool _restEntryMode;

        private sealed record WriteOp(int Start, int Length, int[] PrevLevels, int?[] PrevDurations);
        private readonly List<WriteOp> _writeOps = new();

        public RhythmStudioWindow()
        {
            InitializeComponent();

            DialogTitle = "Rhythm Studio";
            Controls.KeypadCoordinator.Register(this);
            HelpRequested += (_, _) => Help.HelpService.Show("rhythm-studio", this);

            _suppressBarCountRebuild = true;
            for (int i = 1; i <= MaxBars; i++)
                BarCountCombo.Items.Add(new ComboBoxItem { Content = i.ToString() });
            BarCountCombo.SelectedIndex = 0;
            _suppressBarCountRebuild = false;

            // The five input-method panels all live in the same grid row and only
            // the open one is visible; the pseudo-tab lane above them decides which.
            SyncTabLane();
            IsVisibleChanged += (_, _) => SyncKeypadPopup();

            EntryKeypad.CurrentMode = BuildKeypadMode(rests: false);
            RhythmBars.LevelsChanged += OnAccentLevelsChanged;
            EntryBars.LevelsChanged += OnAccentLevelsChanged;

            // Culling the lesser beats changes the rhythm the strip is showing, so the
            // display lane at the top follows the filter as well as the levels.
            RhythmBars.MinAccentLevelChanged += OnDisplayLevelChanged;
            EntryBars.MinAccentLevelChanged += OnDisplayLevelChanged;

            // Box-select and drag on the strip belong to keypad writing (D268), so the
            // Keypad panel's own copy takes them and the Accent Bars panel's does not.
            EntryBars.EventEditingEnabled = true;
            EntryBars.EventMoveRequested += OnStripEventMoveRequested;

            SeedGeneratorPreview();
            InitTraditionalDrawer();
            InitTemplateDrawer();
            InitCellularPalette();

            // Delete removes the selected plate from the cell line (2026-08-24).
            PreviewKeyDown += OnRhythmStudioPreviewKeyDown;
        }

        /// <summary>Floating keypad is visible exactly while the keypad panel is open.</summary>
        private void SyncKeypadPopup()
        {
            KeypadPopup.IsOpen = IsVisible && _openPanel == InputPanel.Keypad;
        }

        /// <inheritdoc/>
        public bool IsKeypadAvailable => KeypadTab != null && KeypadPopup != null;

        /// <summary>
        /// D175: the `k` key's answer in this window. The keypad here is not opened
        /// directly — it is visible exactly while the keypad method's panel is open — so
        /// the key opens THAT panel and the popup follows it. Opening a method panel is
        /// refused without a meter, and refused again while an unsaved rhythm stands in
        /// another panel; both refusals stand — the key does not go around them.
        /// An already-open keypad is left alone, as D175 requires.
        /// </summary>
        public void OpenKeypad()
        {
            try
            {
                if (KeypadTab == null || KeypadPopup == null) return;
                if (KeypadPopup.IsOpen) return;
                // D392: set aside by another window's keypad, its panel still open.
                if (_openPanel == InputPanel.Keypad) { SyncKeypadPopup(); return; }
                RequestPanel(InputPanel.Keypad);
            }
            catch { }
        }

        /// <summary>
        /// D541 fourth amendment (a piano-roll order, program-wide): K with the pad open does
        /// what a click on the lit Keypad tab does — the keypad panel closes and the pad with
        /// it, or, with an unsaved rhythm standing, the same "not been saved" notice and
        /// nothing closes.
        /// </summary>
        public void CloseKeypad()
        {
            try
            {
                if (KeypadPopup?.IsOpen != true) return;
                if (_openPanel != InputPanel.Keypad) { KeypadPopup.IsOpen = false; return; }
                if (_hasUnsavedRhythm) { RequestPanel(InputPanel.Keypad); return; }
                OpenPanel(InputPanel.None);
            }
            catch { }
        }

        /// <inheritdoc/>
        public bool IsKeypadOpen => KeypadPopup?.IsOpen == true;

        /// <inheritdoc/>
        public System.Windows.Controls.Primitives.Popup? HostedKeypadPopup => KeypadPopup;

        /// <summary>D392: another window's keypad takes over. Only the popup is shut; the
        /// keypad panel stays open, and K or a click back here shows the pad again.</summary>
        public void SetKeypadAsideForHandoff()
        {
            try { if (KeypadPopup != null) KeypadPopup.IsOpen = false; }
            catch { }
        }

        /// <summary>
        /// D175 second part: the palette letters and the numpad keys reach this studio's
        /// keypad from anywhere in the window. Until 2026-08-15 this pad answered the
        /// pointer only — it had no keyboard route of any kind — so this is new here rather
        /// than widened.
        ///
        /// <para>Only while the pad is on screen: it is shown exactly while the keypad
        /// input method's drawer is open, and a press meant for a pad that is not there
        /// would be writing rhythm the user cannot see. And only for the keys this studio's
        /// palettes actually carry — it has Notes and Rests and no others, so `H` and `U`
        /// are declined and left to whatever else wants them.</para>
        /// </summary>
        public bool TryExecuteKeypadKey(Models.KeypadKey key)
        {
            try
            {
                if (KeypadPopup?.IsOpen != true || EntryKeypad == null) return false;
                if (EntryKeypad.CurrentMode?.KeyDefinitions.ContainsKey(key) != true) return false;
                EntryKeypad.ExecuteKey(key);
                return true;
            }
            catch { return false; }
        }

        // ── The pseudo-tab lane (his ruling 2026-08-21) ──

        /// <summary>The five input methods, and "none open".</summary>
        private enum InputPanel { None, AccentBars, Keypad, Generator, Traditional, Cellular, Template }

        /// <summary>Which panel is showing; None while the lane's buttons all stand unlit.</summary>
        private InputPanel _openPanel = InputPanel.None;

        /// <summary>
        /// True while the open panel holds a rhythm that has not been saved. The whole
        /// lane refuses while it stands: no other method may be reached and the open
        /// panel may not be closed, so the rhythm must be saved (Save Asset) or thrown
        /// away (Clear) first. Both of those clear the panel, close it and lower this.
        /// </summary>
        private bool _hasUnsavedRhythm;

        private ToggleButton TabOf(InputPanel panel) => panel switch
        {
            InputPanel.AccentBars => AccentBarsTab,
            InputPanel.Keypad => KeypadTab,
            InputPanel.Generator => GeneratorTab,
            InputPanel.Traditional => TraditionalTab,
            InputPanel.Cellular => CellularTab,
            _ => TemplateTab
        };

        private FrameworkElement ContentOf(InputPanel panel) => panel switch
        {
            InputPanel.AccentBars => Method1Content,
            InputPanel.Keypad => Method2Content,
            InputPanel.Generator => GeneratorContent,
            InputPanel.Traditional => TraditionalContent,
            InputPanel.Cellular => CellularContent,
            _ => TemplateContent
        };

        /// <summary>The help page each panel's "?" shows (the topics the bars used to name).</summary>
        private static string HelpTopicOf(InputPanel panel) => panel switch
        {
            InputPanel.AccentBars => "rhythm-accent-bars",
            InputPanel.Keypad => "rhythm-keypad-entry",
            InputPanel.Generator => "rhythm-generator",
            InputPanel.Traditional => "traditional-rhythms",
            InputPanel.Cellular => "cellular-rhythms",
            InputPanel.Template => "rhythm-templates",
            _ => "rhythm-studio"
        };

        private static readonly InputPanel[] AllPanels =
        {
            InputPanel.AccentBars, InputPanel.Keypad, InputPanel.Generator,
            InputPanel.Traditional, InputPanel.Cellular, InputPanel.Template
        };

        private InputPanel PanelOfTab(object tab) =>
            AllPanels.FirstOrDefault(p => ReferenceEquals(TabOf(p), tab));

        /// <summary>
        /// A click on any tab button. The button has already flipped its own lit state,
        /// so every path here ends by writing the lane back from <see cref="_openPanel"/>.
        /// Three refusals, each with its own notice: no meter chosen yet; an unsaved
        /// rhythm standing in the open panel; nothing else.
        /// </summary>
        private void OnTabClick(object sender, RoutedEventArgs e)
        {
            var wanted = PanelOfTab(sender);
            if (wanted == InputPanel.None) { SyncTabLane(); return; }

            if (wanted == _openPanel && !_hasUnsavedRhythm)
            {
                OpenPanel(InputPanel.None);
                return;
            }

            RequestPanel(wanted);
        }

        /// <summary>
        /// Opens <paramref name="wanted"/> if the lane allows it, and says why when it
        /// does not. This is the one door into the panels: the `k` key comes through it
        /// too, so neither refusal can be walked around.
        /// </summary>
        private void RequestPanel(InputPanel wanted)
        {
            if (_hasUnsavedRhythm)
            {
                SyncTabLane();
                Dispatcher.BeginInvoke(new Action(() =>
                    MessageBoxLite.Show(
                        "The rhythm now standing has not been saved. Save it with Save Asset, or throw it away with Clear, before opening another input method.",
                        "Unsaved Rhythm", this)));
                return;
            }

            // The "Meter Required" gate is GONE (ruling D214 first amendment). It refused
            // every panel until a meter had been chosen on the header line — and that line
            // no longer exists: the meter control now stands INSIDE the panels that take
            // one, so gating a panel on a meter would make the meter unreachable. A panel
            // that needs a meter opens with an empty strip and fills the moment one is
            // picked; Traditional Rhythms and Rhythm Templates never needed one, each
            // rhythm and each template carrying its own.

            OpenPanel(wanted);
        }

        /// <summary>
        /// Shows one panel and hides the rest (or hides them all for
        /// <see cref="InputPanel.None"/>), then lets the panel that just opened reclaim
        /// the playable rhythm — Play and Save follow the open panel. The Rhythm
        /// Generator is the exception: it opens with the resultant lane blank and draws
        /// nothing until one of its own controls is moved.
        /// </summary>
        private void OpenPanel(InputPanel panel)
        {
            _openPanel = panel;
            _generatorDrawn = false;
            SyncTabLane();
            SyncKeypadPopup();

            if (panel == InputPanel.Generator) ClearGeneratorOutput();
            else if (panel == InputPanel.Traditional) RefreshTraditionalSequence();
            else if (panel == InputPanel.Cellular) { RebuildCellLinePlates(); RefreshCellularRhythm(); }
            else if (panel == InputPanel.Template) RefreshTemplateOnsets();
            else
            {
                // Accent Bars, Keypad, or none: the strip is the rhythm, and the header's
                // display lane shows it. With no panel open the lane keeps whatever the
                // last panel produced.
                if (panel is InputPanel.AccentBars or InputPanel.Keypad)
                    ShowStripOnDisplayLane();
                ShowPlayState();
            }
        }

        /// <summary>Writes the lane and the panels from <see cref="_openPanel"/>.</summary>
        private void SyncTabLane()
        {
            foreach (var panel in AllPanels)
            {
                TabOf(panel).IsChecked = panel == _openPanel;
                ContentOf(panel).Visibility =
                    panel == _openPanel ? Visibility.Visible : Visibility.Collapsed;
            }

            PlaceMeterLine(_openPanel);
        }

        // ── The Meter / Bars / Cycle line: one line, moved between the panels ──
        //
        // Ruling D214 and its first amendment (2026-08-22). The three fields used to
        // stand on a permanent line in the header. They now belong to the OPEN PANEL,
        // because each is an input on some tabs and an output on others, and the header
        // holds only the rhythm display. There is still exactly ONE line of controls: it
        // is parked collapsed in MeterLineParking and re-parented into the open panel's
        // own host at each switch, so no handler, no state and no help text is duplicated.

        /// <summary>The host inside each panel that the line moves into, or null for a
        /// panel that shows none of the three fields.</summary>
        private Border? MeterHostOf(InputPanel panel) => panel switch
        {
            InputPanel.AccentBars => AccentBarsMeterHost,
            InputPanel.Keypad => KeypadMeterHost,
            InputPanel.Generator => GeneratorMeterHost,
            InputPanel.Traditional => TraditionalMeterHost,
            InputPanel.Cellular => CellularMeterHost,
            InputPanel.Template => TemplateMeterHost,
            _ => null
        };

        /// <summary>
        /// Whether the panel takes its meter FROM THE USER. False where the rhythm brings
        /// its own — Traditional Rhythms (each rhythm carries the meter it is written in)
        /// and Rhythm Templates (a realization is in its template's meter, whatever the
        /// window has been set to).
        /// </summary>
        private static bool TakesMeterAsInput(InputPanel panel) =>
            panel is InputPanel.AccentBars or InputPanel.Keypad or InputPanel.Generator
                  or InputPanel.Cellular;

        /// <summary>
        /// Whether the panel lets the user CHOOSE the bar count. False where the number of
        /// bars is built rather than chosen: a two-bar clave brings two bars with it, and a
        /// template's realization runs to the template's own bar count.
        /// </summary>
        private static bool TakesBarCountAsInput(InputPanel panel) =>
            panel is InputPanel.AccentBars or InputPanel.Keypad or InputPanel.Generator;

        /// <summary>
        /// Whether Cycle is shown at all. It is shown only where it says something the bar
        /// count does not: the Rhythm Generator's clocks come back into line on their own
        /// schedule, a traditional sequence's total length is the sum of its picks, and a
        /// template declares its own cycle. On the two hand-entry panels the cycle is
        /// inherently the bar count, so the field is redundant and does not appear (D214).
        /// </summary>
        private static bool ShowsCycle(InputPanel panel) =>
            panel is InputPanel.Generator or InputPanel.Traditional or InputPanel.Template;

        /// <summary>
        /// Moves the one Meter/Bars/Cycle line into the open panel and sets each field to
        /// the mode that panel wants. With no panel open the line returns to its parking
        /// host, where it is collapsed and takes no space.
        /// </summary>
        private void PlaceMeterLine(InputPanel panel)
        {
            var line = CurrentMeterLine();
            if (line == null) return;

            var host = MeterHostOf(panel) ?? MeterLineParking;
            if (!ReferenceEquals(line.Parent, host))
            {
                if (line.Parent is Border previous)
                    previous.Child = null;
                host.Child = line;
            }

            ApplyMeterLineModes(panel);
        }

        /// <summary>The line itself, wherever it is now parented.</summary>
        private FrameworkElement? CurrentMeterLine() =>
            MeterLineParking.Child as FrameworkElement
            ?? AccentBarsMeterHost.Child as FrameworkElement
            ?? KeypadMeterHost.Child as FrameworkElement
            ?? GeneratorMeterHost.Child as FrameworkElement
            ?? TraditionalMeterHost.Child as FrameworkElement
            ?? CellularMeterHost.Child as FrameworkElement
            ?? TemplateMeterHost.Child as FrameworkElement;

        /// <summary>
        /// Shows each of the three fields as the open panel needs it: an editable control
        /// where the panel takes the value from the user, a readout where the panel
        /// produces it, and nothing at all where the field says nothing (D214's table).
        /// </summary>
        private void ApplyMeterLineModes(InputPanel panel)
        {
            bool meterIn = TakesMeterAsInput(panel);
            bool barsIn = TakesBarCountAsInput(panel);
            bool cycle = ShowsCycle(panel);

            MeterDisplay.Visibility = meterIn ? Visibility.Visible : Visibility.Collapsed;
            MeterReadoutText.Visibility = meterIn ? Visibility.Collapsed : Visibility.Visible;

            BarCountCombo.Visibility = barsIn ? Visibility.Visible : Visibility.Collapsed;
            BarCountReadoutText.Visibility = barsIn ? Visibility.Collapsed : Visibility.Visible;

            CycleLabel.Visibility = cycle ? Visibility.Visible : Visibility.Collapsed;
            CycleLengthText.Visibility = cycle ? Visibility.Visible : Visibility.Collapsed;

            // A panel that produces its meter and bars starts them blank; they are written
            // when that panel actually produces something.
            if (!meterIn) MeterReadoutText.Text = "—";
            if (!barsIn) BarCountReadoutText.Text = "—";
        }

        /// <summary>
        /// Writes the two output readouts for a panel that produces its own meter and bar
        /// count. <paramref name="meters"/> may name several, which the Traditional Rhythms
        /// sequence does when its picks are in different meters: they are shown in order,
        /// separated by commas (D214).
        /// </summary>
        private void ShowProducedMeterAndBars(IEnumerable<TimeSignature> meters, int bars)
        {
            var named = meters
                .Select(m => m.ToString())
                .ToList();

            // Consecutive repeats say nothing: a sequence of three 4/4 rhythms is "4/4".
            var collapsed = new List<string>();
            foreach (var name in named)
                if (collapsed.Count == 0 || collapsed[^1] != name)
                    collapsed.Add(name);

            MeterReadoutText.Text = collapsed.Count == 0 ? "—" : string.Join(", ", collapsed);
            BarCountReadoutText.Text = bars > 0 ? bars.ToString() : "—";
        }

        /// <summary>
        /// Called the moment the open panel has made a rhythm: from here the lane
        /// refuses every button until the rhythm is saved or thrown away.
        /// </summary>
        private void MarkRhythmCreated()
        {
            if (_openPanel == InputPanel.None || _hasUnsavedRhythm) return;
            _hasUnsavedRhythm = true;
            TraceLogger.LogInspectorEvent("RhythmStudio",
                $"{_openPanel} holds an unsaved rhythm — the tab lane is closed until it is saved or cleared.");
        }

        /// <summary>
        /// The rhythm is disposed of — saved or thrown away. The panel that held it is
        /// emptied and closed, and the lane opens again (his ruling 2026-08-21).
        /// </summary>
        private void ReleaseRhythm()
        {
            var held = _openPanel;
            _hasUnsavedRhythm = false;
            ClearPanelContent(held);
            OpenPanel(InputPanel.None);
        }

        /// <summary>
        /// Empties one panel's own work, leaving the meter and bar count standing. The
        /// hand-drawn strip goes back to what its panel opens a fresh meter on: the
        /// meter's accent fill on Accent Bars, an EMPTY strip on Keypad (his report
        /// 2026-08-28 — a meter implies no events there; RebuildStrip makes the choice).
        /// </summary>
        private void ClearPanelContent(InputPanel panel)
        {
            switch (panel)
            {
                case InputPanel.AccentBars:
                case InputPanel.Keypad:
                    _writePos = 0;
                    _dotsPending = 0;
                    _writeOps.Clear();
                    UndoNoteButton.IsEnabled = false;
                    EntryStatusText.Text = string.Empty;
                    RebuildStrip(preserveEdits: false);
                    break;

                case InputPanel.Generator:
                    ClearGeneratorOutput();
                    break;

                case InputPanel.Traditional:
                    _traditionalSequence.Clear();
                    TraditionalSequenceBar.Children.Clear();
                    TraditionalStatusText.Text = string.Empty;
                    RefreshTraditionalSequence();
                    break;

                case InputPanel.Cellular:
                    ClearCellularLine();
                    RefreshCellularRhythm();
                    break;

                case InputPanel.Template:
                    _templateRealization = null;
                    _templateParameters = null;
                    _realizedTemplate = null;
                    TemplateLane.Clear();
                    TemplateStatusText.Text = string.Empty;
                    break;
            }

            RhythmNameBox.Text = string.Empty;
            ShowPlayState();
        }

        /// <summary>The lane's one "?": the open panel's help page, with that panel's
        /// control list assembled under it. With no panel open it is the window's own
        /// page.</summary>
        private void OnTabHelpClick(object sender, RoutedEventArgs e)
        {
            if (_openPanel == InputPanel.None)
                Help.HelpService.Show("rhythm-studio", this);
            else
                Help.HelpService.ShowForElement(HelpTopicOf(_openPanel), ContentOf(_openPanel), this);
        }

        // ── Rhythm Generator: impulse clocks → displayed rhythm ──

        // Starting MIDI note for each clock's row, then for the resultant row. These
        // are note numbers, which a drum map reads as instruments — here the General
        // MIDI wood blocks, bongos and congas for the clocks and claves for the
        // resultant, each a single-strike instrument. Spare entries sit above the
        // current clock count so a clock added later still gets a note of its own.
        private static readonly int[] DefaultClockNotes = { 76, 77, 60, 61, 62, 63, 64 };
        private const int DefaultResultantNote = 75;

        // The live note of each lane row: one per clock, in order, then the resultant
        // last. The user reassigns any of them from the drum-map key strip, so this is
        // the studio's own copy rather than a constant.
        private readonly List<int> _laneNotes = new();

        // Guards RegenerateFromClocks against re-entry when it clamps a wheel's rate.
        private bool _suppressClockRegen;

        // The resultant of the last generated pattern, ready to play: each onset as its
        // grid position, carrying the velocity its accent gives it. Positions, not times:
        // the tempo turns them into times at Play, so moving the tempo slider needs no
        // regeneration and cannot disturb what is drawn.
        private readonly List<(int Step, int Velocity)> _resultantOnsets = new();

        // How much of a beat one grid position lasts under the meter now chosen — the
        // other half of the position → time conversion.
        private double _beatsPerGridStep = 0.5;

        // The length of one pass of that rhythm in grid steps — the bars it covers, or
        // further where the rhythm runs past them. Loop repeats on this, not on the
        // last strike, so the closing rests are kept and the repeat lands on the downbeat.
        private int _playSpanSteps;

        // Chronons per grid position in the display lane's current drawing; a strike's
        // step × this names the lane event to light when it sounds.
        private ulong _lanePositionChronons;

        // Plays that resultant on the Windows General MIDI synth. Created on first use.
        private Services.Playback.WindowsGeneralMidiRhythmPlayer? _player;

        // The run now sounding, frozen at Play: the grid step of each strike (by the
        // index the player reports) and the lane's chronons per step at that moment,
        // so a regeneration during the run cannot misdirect the lighting.
        private int[] _playingSteps = Array.Empty<int>();
        private ulong _playingPositionChronons;

        // The strikes lit on the display lane right now, each with the moment it was
        // struck; a timer takes each one down after LitHoldMilliseconds.
        private readonly List<(ulong Start, DateTime StruckAt)> _litStrikes = new();
        private System.Windows.Threading.DispatcherTimer? _litTimer;
        private const int LitHoldMilliseconds = 160;

        // How far each step down the meter's accent map drops the sound, in decibels.
        // His figure, offered as a guess (2026-08-01) — tune here. Decibels, not
        // velocity numbers: velocity is not a loudness, so the conversion runs through
        // the standard curve in MidiVelocity.
        private const double MetricAccentDropDbPerLevel = 5.0;

        // What every event sounds at when no position is accented above another — the
        // a-metric reading. The same value CoincidenceVelocity gives a lone clock, so
        // an unaccented rhythm sits where an unaccented strike always has.
        private const int UnaccentedVelocity = 96;

        /// <summary>
        /// Builds the Rhythm Generator drawer's clock row (whose wheels drive the
        /// rhythm). The display fills once a meter is chosen — the generator runs on
        /// the studio's own meter and bar count.
        /// </summary>
        private void SeedGeneratorPreview()
        {
            GeneratorLane.RowNoteChanged += OnLaneRowNoteChanged;
            SeedAccentPatterns();
            InitPipelineEditor();
            SeedClockRow();
            RenderGeneratorRhythm();
        }

        /// <summary>
        /// Fills the accent-pattern list from the patterns on offer. Metric stands
        /// first and is the studio's opening choice: the studio is built on an assigned
        /// meter, so the meter's own accent map is the reading that belongs to it.
        /// </summary>
        private void SeedAccentPatterns()
        {
            AccentPatternCombo.Items.Clear();
            foreach (var pattern in RhythmAccentPatterns.Available)
                AccentPatternCombo.Items.Add(RhythmAccentPatterns.DisplayName(pattern));
            AccentPatternCombo.SelectedIndex = 0;
        }

        /// <summary>The accent pattern now chosen, or Metric before the list is filled.</summary>
        private RhythmAccentPattern SelectedAccentPattern()
        {
            int index = AccentPatternCombo.SelectedIndex;
            return index >= 0 && index < RhythmAccentPatterns.Available.Count
                ? RhythmAccentPatterns.Available[index]
                : RhythmAccentPattern.Metric;
        }

        private void AccentPatternCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
            => RegenerateFromClocks();

        /// <summary>
        /// Takes a row's new drum-map pitch from the lane. Two rows on one note would be
        /// a single drum-map instrument sounding both, and the lane keys its rows by
        /// note, so when the note asked for is already held the two rows TRADE notes:
        /// every row keeps a note of its own and nothing the user set is discarded.
        /// </summary>
        private void OnLaneRowNoteChanged(object? sender, Controls.PercussionRowNoteChangedEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= _laneNotes.Count) return;
            if (_laneNotes[e.RowIndex] == e.MidiNote) return;

            int alreadyHolding = _laneNotes.IndexOf(e.MidiNote);
            if (alreadyHolding >= 0) _laneNotes[alreadyHolding] = _laneNotes[e.RowIndex];
            _laneNotes[e.RowIndex] = e.MidiNote;

            RegenerateFromClocks();
        }

        /// <summary>
        /// Fills the clock row with one big-digit + knurled-wheel control per impulse
        /// clock, distributed in equal columns across the width. Each wheel regenerates
        /// the displayed rhythm on change. The wheel maxima are set later, from the
        /// chosen meter's grid span.
        /// </summary>
        private void SeedClockRow()
        {
            // Five clocks, ALL opening at rate 0 — every clock silent (his order
            // 2026-08-25, D241 (was D236), replacing the provisional 2/3/4/5/7 starting rates).
            // The generator begins generating and drawing the moment any wheel is
            // dialed off zero; the wheels keep their rates for the rest of the
            // session once used (Clear does not touch them).
            int[] rates = { 0, 0, 0, 0, 0 };

            ClockRow.Children.Clear();
            ClockRow.ColumnDefinitions.Clear();
            _laneNotes.Clear();

            for (int i = 0; i < rates.Length; i++)
            {
                ClockRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                var clock = new Controls.ImpulseClockRateControl
                {
                    Minimum = 0, // 0 = silent: the clock stays, and strikes nothing
                    Maximum = 64, // provisional; RegenerateFromClocks sets it to the grid span
                    Rate = rates[i],
                    VerticalAlignment = VerticalAlignment.Center
                };
                clock.RateChanged += (_, _) => { if (!_suppressClockRegen) RegenerateFromClocks(); };
                Grid.SetColumn(clock, i);
                ClockRow.Children.Add(clock);

                _laneNotes.Add(DefaultClockNotes[i % DefaultClockNotes.Length]);
            }

            _laneNotes.Add(DefaultResultantNote); // the resultant's row, last
        }

        /// <summary>
        /// True once the user has moved one of the generator's own controls. The panel
        /// opens with the resultant lane blank — the generator draws nothing of itself —
        /// and this rises at that first move (his ruling 2026-08-21). Opening any panel
        /// lowers it again.
        /// </summary>
        private bool _generatorDrawn;

        /// <summary>
        /// A generator control was moved by the user: the generator draws from here on,
        /// and what it draws is a rhythm that has not been saved, so the tab lane closes
        /// until it is saved or thrown away.
        /// </summary>
        private void RegenerateFromClocks()
        {
            if (_openPanel == InputPanel.Generator)
                _generatorDrawn = true;

            RenderGeneratorRhythm();

            if (_openPanel == InputPanel.Generator && _resultantOnsets.Count > 0)
                MarkRhythmCreated();
        }

        /// <summary>Empties the generator's output: blank lane, no cycle, nothing to play or save.</summary>
        private void ClearGeneratorOutput()
        {
            GeneratorLane.Clear();
            ShowCycleLength(null, 1, 1);
            _resultantOnsets.Clear();
            _generatorRhythm = null;
            _generatorRecipe = null;
            GeneratorStatusText.Text = string.Empty;
            ShowPlayState();
        }

        /// <summary>
        /// Runs the periodicity engine over the current clock rates, on the studio's
        /// chosen meter and bar count. Each clock draws on its own row and their
        /// resultant on the composite row — all single-strike X's — with coincidences
        /// struck loudest. Draws nothing while the generator panel is closed, while no
        /// generator control has yet been moved, or while no meter is chosen.
        /// </summary>
        private void RenderGeneratorRhythm()
        {
            if (ClockRow.Children.Count == 0) return;

            // With another panel open the display lane is THAT panel's: the strip
            // draws on it from RebuildStrip, and the generator must not wipe it.
            // (It did, until 2026-08-23 — every bar-count change on Accent Bars or
            // Keypad blanked the lane.) The generator's own output is cleared when
            // its panel opens, in OpenPanel.
            if (_openPanel != InputPanel.Generator) return;

            if (!_generatorDrawn)
            {
                ClearGeneratorOutput();
                return;
            }

            if (_signature is not { } sig || _fillPattern.Length == 0)
            {
                ClearGeneratorOutput();
                // A dial has been moved (the guard above says so) but there is no
                // meter to strike on: say why nothing appears, in the live status
                // readout, exactly as the Cellular panel does for the same lack.
                GeneratorStatusText.Text = "Choose a meter — the clocks strike on its eighth-note grid.";
                return;
            }

            // Lattice = an eighth-note grid taken from the chosen meter's signature
            // (NOT the meter's fine internal accent resolution, which is far too dense
            // to read a clock rate against). So a clock strikes every N eighths.
            int res = Math.Max(1, 8 * sig.Numerator / sig.Denominator);
            int barCount = SelectedBarCount();
            int span = res * barCount;

            // Clock periods live in the studio's grid positions. Cap each wheel at the
            // span (a period past it would strike only the downbeat) and clamp its rate;
            // the guard stops the clamp's RateChanged from re-entering this method.
            var clocks = new List<Services.Generators.Periodicity.ImpulseClock>();
            _suppressClockRegen = true;
            try
            {
                foreach (var child in ClockRow.Children)
                {
                    if (child is not Controls.ImpulseClockRateControl c) continue;
                    c.Maximum = span;
                    if (c.Rate > span) c.Rate = span;
                    clocks.Add(new Services.Generators.Periodicity.ImpulseClock(c.Rate));
                }
            }
            finally
            {
                _suppressClockRegen = false;
            }

            var pattern = Services.Generators.Periodicity.PeriodicityRhythm.Generate(clocks, span);

            ulong measureChronons =
                (ulong)sig.BeatsPerMeasure * (ChrononTime.CHRONONS_PER_WHOLE_NOTE / (ulong)sig.BeatUnit);
            ulong positionChronons = measureChronons / (ulong)res;
            _lanePositionChronons = positionChronons;
            _playSpanSteps = span;

            // One row per clock, then the composite/resultant row. Every row here is a
            // single-strike instrument (X heads, no bar): a struck percussion note is an
            // attack that rings-and-decays, not a held sound — even a bass drum, with its
            // long decay, is notated as a strike. The sustain bar (diamond head) is
            // reserved for genuine ROLLS (snare roll, triangle roll), which the generator
            // does not emit.
            var rows = new List<Controls.PercussionLaneRow>();
            for (int i = 0; i < clocks.Count; i++)
            {
                int note = LaneNote(i);
                rows.Add(new Controls.PercussionLaneRow(
                    note, InstrumentName(note), Sustains: false));
            }
            int resultantNote = LaneNote(clocks.Count);
            rows.Add(new Controls.PercussionLaneRow(
                resultantNote, InstrumentName(resultantNote), Sustains: false, IsResultant: true));

            var notes = new List<Controls.PercussionLaneNote>();

            // Where the accents come from is the CHOSEN accent pattern's business, not
            // the timing's (D86). Metric reads them off the assigned meter's accent map,
            // strongest on each measure's downbeat. A-metric gives the barline no stress
            // of its own and takes them from the events — here the coincidence depth,
            // the accent language the 2026-07-10 ruling described.
            int maxCoin = Math.Max(1, pattern.MaxCoincidence);
            var coincidenceAt = new Dictionary<int, int>();
            for (int k = 0; k < pattern.Onsets.Count; k++)
                coincidenceAt[pattern.Onsets[k]] = pattern.Coincidence[k];

            var accentPattern = SelectedAccentPattern();
            int strongestLevel = _fillPattern.Length > 0 ? _fillPattern.Max() : 8;

            int VelocityAt(int position) => accentPattern switch
            {
                RhythmAccentPattern.Metric => MetricVelocity(position, res, strongestLevel),
                RhythmAccentPattern.CoincidenceDepth =>
                    CoincidenceVelocity(coincidenceAt.GetValueOrDefault(position, 1), maxCoin),
                _ => UnaccentedVelocity   // a-metric: no position is stressed above another
            };

            // Clock rows: each clock's own strikes, taking the accent of their instant.
            for (int i = 0; i < clocks.Count; i++)
            {
                int note = LaneNote(i);
                foreach (int pos in pattern.ClockOnsets[i])
                    notes.Add(new(note, (ulong)pos * positionChronons, positionChronons, VelocityAt(pos)));
            }

            // Resultant row: the union of the clocks, run through the TRANSFORM
            // PIPELINE (plan phase 7a). The seed resultant — each onset an event
            // lasting to the next attack, accented by its coincidence depth — passes
            // through the authored steps and the constraint filter; what comes out is
            // what this row draws, what Play sounds, and what Save keeps (with the
            // recipe attached). With no steps and no constraints the seed passes
            // through unchanged and the row is exactly what it was before the
            // pipeline existed. A failed run leaves the row EMPTY and says why in the
            // status line: a failure is an answer, nothing is silently adjusted.
            _resultantOnsets.Clear();
            _generatorRhythm = null;
            _generatorRecipe = null;
            _beatsPerGridStep = sig.BeatsPerMeasure / (double)res;
            string status = string.Empty;

            var (steps, buildError) = TryBuildPipeline();
            var (constraints, constraintError) = TryBuildConstraints();
            if (buildError != null || constraintError != null)
            {
                status = buildError ?? constraintError!;
            }
            else
            {
                var recipe = new Services.Generators.Periodicity.RhythmRecipe
                {
                    Sources = new[]
                    {
                        new Services.Generators.Periodicity.RhythmSourceSet
                        {
                            Clocks = clocks
                                .Select(c => new Services.Generators.Periodicity.PeriodicSourceSpec(c.Period))
                                .ToArray(),
                            SpanPositions = span
                        }
                    },
                    Pipeline = steps!,
                    Constraints = constraints,
                    Seed = _generatorSeed
                };

                var run = Services.Generators.Periodicity.RhythmRecipeRunner.Generate(recipe);
                if (!run.Success)
                {
                    status = run.FailureReason ?? "Generation failed.";
                }
                else
                {
                    _generatorRhythm = run.Rhythm;
                    _generatorRecipe = recipe;

                    // The finished rhythm's own accents drive the coincidence-depth
                    // reading (pre-pipeline they ARE the coincidence depths; accent
                    // steps may since have rewritten them).
                    int maxAccent = Math.Max(1, run.Rhythm!.Events.Count == 0
                        ? 1
                        : run.Rhythm.Events.Max(ev => ev.Accent));
                    int FinalVelocityAt(int position, int accent) => accentPattern switch
                    {
                        RhythmAccentPattern.Metric => MetricVelocity(position, res, strongestLevel),
                        RhythmAccentPattern.CoincidenceDepth =>
                            CoincidenceVelocity(Math.Max(1, accent), maxAccent),
                        _ => UnaccentedVelocity
                    };

                    // A displace step opens silence at the front: the first attack
                    // lands the lead-in later, and everything follows from there.
                    int pos = run.Rhythm.LeadInPositions;
                    foreach (var ev in run.Rhythm.Events)
                    {
                        int velocity = FinalVelocityAt(pos, ev.Accent);

                        // The lane shows the studio's bars; an event past them is
                        // heard and saved but not drawn, and the status line says so.
                        if (pos < span)
                        {
                            int lengthSteps = Services.Generators.Periodicity.ResultantEventLength.InGridSteps(
                                Math.Min(ev.Duration, span - pos), ResultantLengths);
                            notes.Add(new(resultantNote, (ulong)pos * positionChronons,
                                (ulong)lengthSteps * positionChronons, velocity));
                        }

                        _resultantOnsets.Add((pos, velocity));
                        pos += ev.Duration;
                    }

                    if (pos > span)
                    {
                        status = $"The rhythm runs {pos - span} grid steps past the shown bars; Play and Save carry all of it.";
                        _playSpanSteps = pos; // a loop repeats on the whole rhythm, not the shown bars
                    }
                }
            }

            GeneratorStatusText.Text = status;
            GeneratorLane.Render(sig, barCount, rows, notes);
            ShowCycleLength(pattern, res, sig.BeatsPerMeasure);
            ShowPlayState();
        }

        // ── Transform pipeline editor (plan phase 7a) ──

        // The stored seed of the drawer's recipe, drawn fresh each time the studio
        // opens and captured into every saved recipe. Only the seeded steps (Permute
        // by seed) read it; the two-tier-seed rule stands — the user never types a
        // seed, it is captured after the fact so a saved rhythm regenerates exactly.
        private ulong _generatorSeed = (ulong)Random.Shared.NextInt64();

        // The last successful pipeline result and the recipe that produced it — what
        // Save keeps. Null while the last run failed or no meter is chosen.
        private Services.Generators.Periodicity.Rhythm? _generatorRhythm;
        private Services.Generators.Periodicity.RhythmRecipe? _generatorRecipe;

        /// <summary>One authored step row: its operation key and its named parameter controls.</summary>
        private sealed class StepRow
        {
            public required string OpKey { get; init; }
            public required Border Root { get; init; }
            public required TextBlock Header { get; init; }
            public Dictionary<string, Control> Fields { get; } = new();
        }

        private readonly List<StepRow> _stepRows = new();

        /// <summary>One field of a step row: control name, on-screen label, kind, starting text, tooltip.</summary>
        private sealed record PipelineField(string Name, string Label, string Kind, string Initial, string Tip);

        /// <summary>
        /// One operation as the editor offers it. The KEYS mirror the closed table in
        /// RhythmTransforms.cs; the editor is a view of that table, never a wider one.
        /// </summary>
        private sealed record PipelineOp(string Key, string Display, string Tip, PipelineField[] Fields);

        private static readonly PipelineField[] NoFields = Array.Empty<PipelineField>();

        private static readonly PipelineOp[] PipelineOps =
        {
            new("rotate", "Rotate",
                "Acts on the rhythm arriving from the step above. Moves every event left by the offset, the ones pushed off the front rejoining at the back; a negative offset moves them right. Durations and accents travel together.",
                new[] { new PipelineField("offset", "offset", "int", "1", "Events to move by; negative moves the other way.") }),
            new("displace", "Displace",
                "Moves the whole arriving rhythm this many grid positions LATER against the meter, silence opening before its first attack — the events themselves are unchanged. A negative offset moves it back toward the grid start, and fails if it would pass it. Rotate, above, is different: it reorders the events and opens no silence.",
                new[] { new PipelineField("offset", "offset", "int", "1", "Grid positions to move by; negative moves earlier.") }),
            new("retrograde", "Retrograde",
                "Reverses the event order of the rhythm arriving from the step above. With the box checked each accent reverses with its event; unchecked, the durations reverse but each position keeps the accent it had.",
                new[] { new PipelineField("reverse", "accents move too", "bool", "1", "Checked: accents reverse with their events.") }),
            new("mirror", "Mirror",
                "Appends the arriving rhythm's own retrograde to its end, so the result reads the same forward and backward — a rhythmic palindrome (a non-retrogradable rhythm). With the box checked the final event is stated again as the reflection begins; unchecked, the final event is the shared middle and sounds once. Accents mirror with their events.",
                new[] { new PipelineField("repeatAxis", "repeat the middle", "bool", "0", "Checked: the final event sounds twice at the turn.") }),
            new("permute", "Permute by order",
                "Reorders the events of the arriving rhythm by the order box: a comma-separated list naming, for each new position, which old event (counted from 0) lands there. The list must name every event exactly once, or the run fails.",
                new[] { new PipelineField("order", "order", "list", "", "Comma-separated old indices, one per new position, from 0.") }),
            new("randomPermute", "Permute by seed",
                "Reorders the arriving rhythm's events by the recipe's stored seed. The same seed always gives the same order, so a saved recipe regenerates exactly.",
                NoFields),
            new("split", "Split an event",
                "Replaces one event of the arriving rhythm — the one at 'event', counted from 0 — with the parts listed, which must each be at least 1 and sum exactly to that event's length, or the run fails. The first part keeps the event's accent; the added attacks are unaccented.",
                new[]
                {
                    new PipelineField("index", "event", "int", "0", "Which event to split, counted from 0."),
                    new PipelineField("parts", "parts", "list", "", "Comma-separated lengths summing to that event's length.")
                }),
            new("syncopate", "Syncopate",
                "Ties across the listed grid positions (comma-separated, counted from 0): at each one, the event starting exactly there is merged into the event before it, so the earlier attack is held through that beat and the on-beat attack disappears into its length. A listed position where nothing starts, or where the starting event is the first, is left alone; if no listed position ties anything, the run fails. Name the meter's strong positions to syncopate the beats.",
                new[] { new PipelineField("positions", "beats at", "list", "", "Comma-separated grid positions to tie across, from 0.") }),
            new("merge", "Merge events",
                "Replaces a run of adjacent events — 'count' of them, starting at 'from' (counted from 0) — with one event as long as all of them together. The run must lie inside the rhythm, or this fails. The first event's accent survives; the later attacks disappear into its length.",
                new[]
                {
                    new PipelineField("start", "from", "int", "0", "First event of the run, counted from 0."),
                    new PipelineField("count", "count", "int", "2", "How many events the run merges.")
                }),
            new("scale", "Scale all",
                "Multiplies every duration of the arriving rhythm by numerator over denominator — augmentation above 1, diminution below it. Every result must come out a whole count of grid steps, or the run fails; nothing is rounded.",
                new[]
                {
                    new PipelineField("num", "×", "int", "2", "Multiplies every duration."),
                    new PipelineField("den", "÷", "int", "1", "Divides after multiplying; results must stay whole.")
                }),
            new("scaleSelected", "Scale selected",
                "Scales only selected events of the arriving rhythm: those at the listed indices (counted from 0), every event whose duration equals the 'equals' box, or both. At least one selector must be filled, and every scaled duration must come out whole, or the run fails.",
                new[]
                {
                    new PipelineField("num", "×", "int", "2", "Multiplies every selected duration."),
                    new PipelineField("den", "÷", "int", "1", "Divides after multiplying; results must stay whole."),
                    new PipelineField("indices", "events", "list", "", "Comma-separated event indices to scale, from 0."),
                    new PipelineField("equals", "equals", "optint", "", "Also scale every event of exactly this length.")
                }),
            new("repeat", "Repeat",
                "Concatenates this many copies of the arriving rhythm, end to end.",
                new[] { new PipelineField("count", "copies", "int", "2", "How many copies, end to end.") }),
            new("repeatToDuration", "Repeat to length",
                "Appends whole copies of the arriving rhythm until its total reaches at least this many grid steps. Add a Truncate step after it to cut the excess.",
                new[] { new PipelineField("target", "steps", "int", "16", "Append copies until the total reaches this.") }),
            new("phase", "Phase copies",
                "Concatenates this many statements of the arriving rhythm, each one shifted 'shift by' more grid positions than the last around its own cycle — a phase rhythm written out. Silence a shift opens before a copy's first attack is held through by the previous copy's final event. With a shift of 0 this is Repeat.",
                new[]
                {
                    new PipelineField("increment", "shift by", "int", "1", "Extra grid positions each copy is shifted."),
                    new PipelineField("copies", "copies", "int", "2", "How many statements, end to end.")
                }),
            new("truncate", "Truncate",
                "Cuts the arriving rhythm to at most 'events' events and at most 'steps' total grid steps; at least one must be filled. When an event would CROSS the step limit the policy box decides: blank or Fail fails the run, Shorten final event trims that event to land exactly on the limit, Allow overshoot keeps it whole.",
                new[]
                {
                    new PipelineField("maxEvents", "events", "optint", "", "Keep at most this many events."),
                    new PipelineField("maxSteps", "steps", "optint", "", "Keep at most this many grid steps."),
                    new PipelineField("policy", "crossing", "policy", "", "What happens when an event crosses the step limit; blank fails.")
                }),
            new("subsequence", "Keep a run",
                "Keeps the run of 'count' events starting at 'from' (counted from 0) and drops the rest of the arriving rhythm. The run must lie inside the rhythm, or this fails.",
                new[]
                {
                    new PipelineField("start", "from", "int", "0", "First kept event, counted from 0."),
                    new PipelineField("count", "count", "int", "1", "How many events are kept.")
                }),
            new("selectEvents", "Keep listed events",
                "Keeps only the events of the arriving rhythm at the listed indices, counted from 0, in rising order — this selects, it does not reorder (Permute by order reorders). An index out of range or out of order fails the run.",
                new[] { new PipelineField("indices", "keep", "list", "", "Comma-separated indices to keep, rising, from 0.") }),
            new("concatenate", "Append the seed",
                "Appends the clocks' seed resultant — the untransformed interference pattern — to the end of the arriving rhythm. The source box names which clock set; this drawer has only set 0.",
                new[] { new PipelineField("source", "source", "int", "0", "Which clock set's seed to append; here only 0.") }),
            new("setAccents", "Set accents",
                "Writes the whole accent layer of the arriving rhythm from the list: one value per event, 0 meaning unaccented, in order — exactly as many values as the rhythm has events, or the run fails. Durations are untouched.",
                new[] { new PipelineField("accents", "accents", "list", "", "Comma-separated accents, one per event; 0 is unaccented.") }),
            new("accentEvery", "Accent every Nth",
                "Gives every Nth attack of the arriving rhythm the accent 'level', counting attacks (not grid steps) and starting from attack 'from'. Other attacks keep the accents they had; add Clear accents first for a clean layer.",
                new[]
                {
                    new PipelineField("period", "every", "int", "2", "Every Nth attack takes the accent."),
                    new PipelineField("phase", "from", "int", "0", "First accented attack, counted from 0."),
                    new PipelineField("level", "level", "int", "1", "The accent value those attacks take.")
                }),
            new("regroup", "Regroup accents",
                "Gives the accent 'level' to every event whose attack FALLS ON a multiple of 'group' grid positions (offset by 'from'), counting positions where Accent every Nth counts attacks. This is the hemiola: six units regrouped 3+3 against a meter's 2+2+2, or 2+2+2 against 3+3, with the meter itself untouched. Other events keep the accents they had; add Clear accents first for a clean layer.",
                new[]
                {
                    new PipelineField("group", "group", "int", "3", "Grid positions per group; attacks on group boundaries take the accent."),
                    new PipelineField("phase", "from", "int", "0", "Grid position the first group starts at."),
                    new PipelineField("level", "level", "int", "2", "The accent value those attacks take.")
                }),
            new("rotateAccents", "Rotate accents",
                "Moves the accent layer of the arriving rhythm by the offset while the durations stay put — the same timing under a shifted stress pattern.",
                new[] { new PipelineField("offset", "offset", "int", "1", "Events to move the accents by.") }),
            new("clearAccents", "Clear accents",
                "Sets every accent of the arriving rhythm to 0, leaving the durations untouched.",
                NoFields),
        };

        /// <summary>Fills the add-step list and hooks the constraint boxes. Called once, from SeedGeneratorPreview.</summary>
        private void InitPipelineEditor()
        {
            foreach (var op in PipelineOps)
                AddStepList.Items.Add(op.Display);

            // SelectedItemChanged fires on USER picks only, so resetting the list to
            // blank afterwards cannot loop.
            AddStepList.SelectedItemChanged += (_, _) =>
            {
                int index = AddStepList.SelectedIndex;
                if (index < 0 || index >= PipelineOps.Length) return;
                AddStepRow(PipelineOps[index]);
                AddStepList.SelectedIndex = -1;
                RegenerateFromClocks();
            };

            foreach (var box in ConstraintBoxes())
                box.TextChanged += (_, _) => RegenerateFromClocks();
        }

        private TextBox[] ConstraintBoxes() => new[]
        {
            ConExactEvents, ConMinEvents, ConMaxEvents,
            ConExactDuration, ConMinDuration, ConMaxDuration,
            ConMinEventDuration, ConMaxEventDuration
        };

        /// <summary>Builds one step row — header, parameter fields, move/remove buttons — and appends it.</summary>
        private void AddStepRow(PipelineOp op)
        {
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var header = new TextBlock
            {
                FontSize = 12,
                Width = 128,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(header, 0);
            grid.Children.Add(header);

            var fieldPanel = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(fieldPanel, 1);
            grid.Children.Add(fieldPanel);

            var root = new Border
            {
                Background = new System.Windows.Media.SolidColorBrush(
                    System.Windows.Media.Color.FromRgb(0x23, 0x23, 0x27)),
                Padding = new Thickness(6, 3, 6, 3),
                Margin = new Thickness(0, 2, 0, 0),
                Child = grid
            };
            Help.HelpCard.SetTitle(root, op.Display);
            Help.HelpCard.SetText(root, op.Tip);

            var row = new StepRow { OpKey = op.Key, Root = root, Header = header };

            foreach (var field in op.Fields)
            {
                fieldPanel.Children.Add(new TextBlock
                {
                    Text = field.Label,
                    FontSize = 11,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 4, 0)
                });

                Control control;
                switch (field.Kind)
                {
                    case "bool":
                        var check = new CheckBox
                        {
                            IsChecked = field.Initial == "1",
                            VerticalAlignment = VerticalAlignment.Center,
                            ToolTip = field.Tip
                        };
                        check.Checked += (_, _) => RegenerateFromClocks();
                        check.Unchecked += (_, _) => RegenerateFromClocks();
                        control = check;
                        break;

                    case "policy":
                        var policyList = new Controls.DropList
                        {
                            Width = 138,
                            VerticalAlignment = VerticalAlignment.Center,
                            ToolTip = field.Tip
                        };
                        policyList.Items.Add("Fail");
                        policyList.Items.Add("Shorten final event");
                        policyList.Items.Add("Allow overshoot");
                        policyList.SelectedItemChanged += (_, _) => RegenerateFromClocks();
                        control = policyList;
                        break;

                    default: // int, optint, list
                        var box = new TextBox
                        {
                            Text = field.Initial,
                            Width = field.Kind == "list" ? 90 : 34,
                            Height = 22,
                            VerticalContentAlignment = VerticalAlignment.Center,
                            VerticalAlignment = VerticalAlignment.Center,
                            ToolTip = field.Tip
                        };
                        box.TextChanged += (_, _) => RegenerateFromClocks();
                        control = box;
                        break;
                }

                control.Margin = new Thickness(0, 0, 10, 0);
                row.Fields[field.Name] = control;
                fieldPanel.Children.Add(control);
            }

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            buttons.Children.Add(StepRowButton("▲", "Move this step one earlier in the pipeline.", () => MoveStepRow(row, -1)));
            buttons.Children.Add(StepRowButton("▼", "Move this step one later in the pipeline.", () => MoveStepRow(row, +1)));
            buttons.Children.Add(StepRowButton("✕", "Remove this step from the pipeline.", () => RemoveStepRow(row)));
            Grid.SetColumn(buttons, 2);
            grid.Children.Add(buttons);

            _stepRows.Add(row);
            StepRowsHost.Children.Add(root);
            RenumberStepRows();
        }

        private Button StepRowButton(string glyph, string tip, Action action)
        {
            var button = new Button
            {
                Content = glyph,
                Style = (Style)FindResource("OneShotIconButton"),
                ToolTip = tip,
                Margin = new Thickness(4, 0, 0, 0)
            };
            button.Click += (_, _) => action();
            return button;
        }

        /// <summary>Step headers say their 1-based place in the pipeline; renumbered on every move or removal.</summary>
        private void RenumberStepRows()
        {
            for (int i = 0; i < _stepRows.Count; i++)
                _stepRows[i].Header.Text = $"{i + 1}. {DisplayOf(_stepRows[i].OpKey)}";
        }

        private static string DisplayOf(string opKey) =>
            PipelineOps.FirstOrDefault(op => op.Key == opKey)?.Display ?? opKey;

        private void MoveStepRow(StepRow row, int delta)
        {
            int index = _stepRows.IndexOf(row);
            int target = index + delta;
            if (index < 0 || target < 0 || target >= _stepRows.Count) return;

            _stepRows.RemoveAt(index);
            _stepRows.Insert(target, row);
            StepRowsHost.Children.Remove(row.Root);
            StepRowsHost.Children.Insert(target, row.Root);
            RenumberStepRows();
            RegenerateFromClocks();
        }

        private void RemoveStepRow(StepRow row)
        {
            _stepRows.Remove(row);
            StepRowsHost.Children.Remove(row.Root);
            RenumberStepRows();
            RegenerateFromClocks();
        }

        // ── Reading the rows back into recipe objects ──

        /// <summary>
        /// The authored rows as transform steps, or which row could not be read and
        /// why. Reading here catches only box-level faults (a non-number where a
        /// number belongs); whether a step can APPLY is the engine's judgment, made
        /// when the recipe runs.
        /// </summary>
        private (IReadOnlyList<Services.Generators.Periodicity.RhythmTransformStep>? Steps, string? Error) TryBuildPipeline()
        {
            var steps = new List<Services.Generators.Periodicity.RhythmTransformStep>(_stepRows.Count);
            for (int i = 0; i < _stepRows.Count; i++)
            {
                try
                {
                    steps.Add(BuildStep(_stepRows[i]));
                }
                catch (FormatException ex)
                {
                    return (null, $"Step {i + 1} ({DisplayOf(_stepRows[i].OpKey)}): {ex.Message}");
                }
            }
            return (steps, null);
        }

        private Services.Generators.Periodicity.RhythmTransformStep BuildStep(StepRow row) => row.OpKey switch
        {
            "rotate" => new Services.Generators.Periodicity.RotateStep(ReqInt(row, "offset", "offset")),
            "retrograde" => new Services.Generators.Periodicity.RetrogradeStep(BoolOf(row, "reverse")),
            "permute" => new Services.Generators.Periodicity.PermuteStep(ListOf(row, "order", "order")),
            "randomPermute" => new Services.Generators.Periodicity.RandomPermuteStep(),
            "split" => new Services.Generators.Periodicity.SplitStep(
                ReqInt(row, "index", "event"), ListOf(row, "parts", "parts")),
            "merge" => new Services.Generators.Periodicity.MergeStep(
                ReqInt(row, "start", "from"), ReqInt(row, "count", "count")),
            "scale" => new Services.Generators.Periodicity.ScaleStep(
                ReqInt(row, "num", "×"), ReqInt(row, "den", "÷")),
            "scaleSelected" => new Services.Generators.Periodicity.ScaleSelectedStep(
                ReqInt(row, "num", "×"), ReqInt(row, "den", "÷"),
                NullIfEmpty(ListOf(row, "indices", "events")), OptIntOf(row, "equals", "equals")),
            "repeat" => new Services.Generators.Periodicity.RepeatStep(ReqInt(row, "count", "copies")),
            "repeatToDuration" => new Services.Generators.Periodicity.RepeatToDurationStep(ReqInt(row, "target", "steps")),
            "truncate" => new Services.Generators.Periodicity.TruncateStep(
                OptIntOf(row, "maxEvents", "events"), OptIntOf(row, "maxSteps", "steps"), PolicyOf(row, "policy")),
            "subsequence" => new Services.Generators.Periodicity.SubsequenceStep(
                ReqInt(row, "start", "from"), ReqInt(row, "count", "count")),
            "selectEvents" => new Services.Generators.Periodicity.SelectEventsStep(ListOf(row, "indices", "keep")),
            "concatenate" => new Services.Generators.Periodicity.ConcatenateStep(ReqInt(row, "source", "source")),
            "setAccents" => new Services.Generators.Periodicity.SetAccentsStep(ListOf(row, "accents", "accents")),
            "accentEvery" => new Services.Generators.Periodicity.AccentEveryStep(
                ReqInt(row, "period", "every"), ReqInt(row, "phase", "from"), ReqInt(row, "level", "level")),
            "rotateAccents" => new Services.Generators.Periodicity.RotateAccentsStep(ReqInt(row, "offset", "offset")),
            "clearAccents" => new Services.Generators.Periodicity.ClearAccentsStep(),
            "displace" => new Services.Generators.Periodicity.DisplaceStep(ReqInt(row, "offset", "offset")),
            "mirror" => new Services.Generators.Periodicity.MirrorStep(BoolOf(row, "repeatAxis")),
            "syncopate" => new Services.Generators.Periodicity.SyncopateStep(ListOf(row, "positions", "beats at")),
            "regroup" => new Services.Generators.Periodicity.RegroupStep(
                ReqInt(row, "group", "group"), ReqInt(row, "phase", "from"), ReqInt(row, "level", "level")),
            "phase" => new Services.Generators.Periodicity.PhaseStep(
                ReqInt(row, "increment", "shift by"), ReqInt(row, "copies", "copies")),
            _ => throw new FormatException("unknown operation.")
        };

        /// <summary>
        /// The constraint boxes as a filter, or which box could not be read. All
        /// empty → null (no filter at all).
        /// </summary>
        private (Services.Generators.Periodicity.RhythmConstraints? Constraints, string? Error) TryBuildConstraints()
        {
            try
            {
                var constraints = new Services.Generators.Periodicity.RhythmConstraints
                {
                    ExactEvents = OptIntBox(ConExactEvents, "events ="),
                    MinimumEvents = OptIntBox(ConMinEvents, "events min"),
                    MaximumEvents = OptIntBox(ConMaxEvents, "events max"),
                    ExactDuration = OptIntBox(ConExactDuration, "steps ="),
                    MinimumDuration = OptIntBox(ConMinDuration, "steps min"),
                    MaximumDuration = OptIntBox(ConMaxDuration, "steps max"),
                    MinimumEventDuration = OptIntBox(ConMinEventDuration, "event min"),
                    MaximumEventDuration = OptIntBox(ConMaxEventDuration, "event max")
                };

                bool any = constraints.ExactEvents != null || constraints.MinimumEvents != null
                    || constraints.MaximumEvents != null || constraints.ExactDuration != null
                    || constraints.MinimumDuration != null || constraints.MaximumDuration != null
                    || constraints.MinimumEventDuration != null || constraints.MaximumEventDuration != null;
                return (any ? constraints : null, null);
            }
            catch (FormatException ex)
            {
                return (null, ex.Message);
            }
        }

        private static int? OptIntBox(TextBox box, string label)
        {
            string text = box.Text.Trim();
            if (text.Length == 0) return null;
            if (!int.TryParse(text, out int value))
                throw new FormatException($"Constraints: the '{label}' box needs a whole number or nothing.");
            return value;
        }

        private static string TextOf(StepRow row, string name) => ((TextBox)row.Fields[name]).Text.Trim();

        private static int ReqInt(StepRow row, string name, string label)
        {
            if (!int.TryParse(TextOf(row, name), out int value))
                throw new FormatException($"the '{label}' box needs a whole number.");
            return value;
        }

        private static int? OptIntOf(StepRow row, string name, string label)
        {
            string text = TextOf(row, name);
            if (text.Length == 0) return null;
            if (!int.TryParse(text, out int value))
                throw new FormatException($"the '{label}' box needs a whole number or nothing.");
            return value;
        }

        private static int[] ListOf(StepRow row, string name, string label)
        {
            string text = TextOf(row, name);
            if (text.Length == 0) return Array.Empty<int>();

            var parts = text.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var values = new int[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                if (!int.TryParse(parts[i], out values[i]))
                    throw new FormatException($"the '{label}' box needs whole numbers separated by commas.");
            }
            return values;
        }

        private static int[]? NullIfEmpty(int[] values) => values.Length == 0 ? null : values;

        private static bool BoolOf(StepRow row, string name) => ((CheckBox)row.Fields[name]).IsChecked == true;

        private static Services.Generators.Periodicity.TruncationPolicy PolicyOf(StepRow row, string name) =>
            ((Controls.DropList)row.Fields[name]).SelectedIndex switch
            {
                1 => Services.Generators.Periodicity.TruncationPolicy.ShortenFinalEvent,
                2 => Services.Generators.Periodicity.TruncationPolicy.AllowOvershoot,
                _ => Services.Generators.Periodicity.TruncationPolicy.Reject // blank = the Reject default
            };

        /// <summary>
        /// How the resultant's attacks become written lengths on the Indefinite
        /// Percussion Line. FIRST CUT, and the plain reading: each event lasts until the
        /// next attack, rounded down to a value writable as one note. Held here, in one
        /// place, so the settings can be moved onto controls when the user rules on them.
        /// </summary>
        private static readonly Services.Generators.Periodicity.ResultantLengthPolicy ResultantLengths =
            Services.Generators.Periodicity.ResultantLengthPolicy.Default;

        /// <summary>
        /// The MIDI note of a lane row — clocks in order, then the resultant. Falls back
        /// to the starting note when a clock has been added past what the list holds.
        /// </summary>
        private int LaneNote(int rowIndex) =>
            rowIndex >= 0 && rowIndex < _laneNotes.Count
                ? _laneNotes[rowIndex]
                : DefaultClockNotes[Math.Max(0, rowIndex) % DefaultClockNotes.Length];

        /// <summary>The General MIDI drum-map instrument a note names, or its pitch when it names none.</summary>
        private static string InstrumentName(int midiNote) =>
            Models.Theory.GeneralMidiPercussion.NameFor(midiNote) ?? $"MIDI note {midiNote}";

        /// <summary>Coincidence count → velocity: one clock is soft, all clocks at once is loudest.</summary>
        private static int CoincidenceVelocity(int coincidence, int maxCoincidence)
        {
            if (maxCoincidence <= 1) return 96;
            double t = (coincidence - 1) / (double)(maxCoincidence - 1); // 0..1
            return 70 + (int)Math.Round(t * 54); // 70 (one clock) → 124 (all)
        }

        // ── Cycle length ──

        /// <summary>
        /// Shows how long the clocks take to come back into line — the pattern's true
        /// repeat length — in measures and beats of the chosen meter. This is NOT the
        /// bar count: a cycle can be shorter than the bars shown, or run far past them.
        /// With no clock striking there is nothing to repeat, so the readout clears.
        /// </summary>
        private void ShowCycleLength(
            Services.Generators.Periodicity.PeriodicityPattern? pattern,
            int stepsPerMeasure,
            int beatsPerMeasure)
        {
            CycleLengthText.Text = pattern == null || pattern.MaxCoincidence == 0
                ? "—"
                : FormatCycleLength(pattern.CycleLength, stepsPerMeasure, beatsPerMeasure);
        }

        /// <summary>
        /// A cycle length in lattice positions, written as measures and beats. The
        /// beats can come out fractional — a cycle is the least common multiple of the
        /// clock rates and owes the beat nothing — so a part beat is shown as it is
        /// rather than rounded away.
        /// </summary>
        private static string FormatCycleLength(int steps, int stepsPerMeasure, int beatsPerMeasure)
        {
            if (steps < 1 || stepsPerMeasure < 1 || beatsPerMeasure < 1) return "—";

            int measures = steps / stepsPerMeasure;
            int leftover = steps % stepsPerMeasure;
            double beats = leftover * beatsPerMeasure / (double)stepsPerMeasure;

            string measurePart = measures == 1 ? "1 measure" : $"{measures} measures";
            string beatPart = Math.Abs(beats - 1.0) < 0.0005
                ? "1 beat"
                : $"{beats.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)} beats";

            if (measures == 0) return beatPart;
            return beats < 0.0005 ? measurePart : $"{measurePart} {beatPart}";
        }

        // ── Audition: the resultant on the Windows General MIDI snare ──

        /// <summary>
        /// The velocity a position takes under the METRIC accent pattern: read the
        /// assigned meter's own accent map at that point in the measure, and sound it
        /// that many levels below the measure's strongest position — the downbeat.
        /// <para>The drop is stated in DECIBELS per level, because that is what an
        /// accent step is. Velocity is not a loudness, so the decibels go through the
        /// standard MIDI curve rather than being subtracted from the velocity number.</para>
        /// <para>The meter's map is stored at a far finer resolution than the clock
        /// lattice, so the position is scaled into it rather than indexed directly.</para>
        /// </summary>
        private int MetricVelocity(int gridPosition, int stepsPerMeasure, int strongestLevel)
        {
            if (_fillPattern.Length == 0 || stepsPerMeasure < 1) return Models.Theory.MidiVelocity.Loudest;

            int inMeasure = ((gridPosition % stepsPerMeasure) + stepsPerMeasure) % stepsPerMeasure;
            int index = (int)((long)inMeasure * _fillPattern.Length / stepsPerMeasure);
            index = Math.Clamp(index, 0, _fillPattern.Length - 1);

            int levelsDown = Math.Max(0, strongestLevel - _fillPattern[index]);
            return Models.Theory.MidiVelocity.FromAttenuationDb(levelsDown * MetricAccentDropDbPerLevel);
        }

        private void OnPlayClick(object sender, RoutedEventArgs e)
        {
            if (_player is { IsPlaying: true })
            {
                _player.Stop();
                ClearLitStrikes();
                ShowPlayState();
                return;
            }

            if (_resultantOnsets.Count == 0) return;

            if (_player == null)
            {
                _player = new Services.Playback.WindowsGeneralMidiRhythmPlayer();
                // Finished and Struck arrive off the UI thread, whether the run ended on
                // its own or was stopped.
                _player.Finished += (_, _) => Dispatcher.BeginInvoke(new Action(ShowPlayState));
                _player.Struck += (_, index) => Dispatcher.BeginInvoke(new Action<int>(OnStrikeSounded), index);
            }

            // The grid positions become times here, at the tempo the slider stands at
            // now — which is why a tempo change costs no regeneration, and why a run
            // already sounding keeps the tempo it started at.
            double bpm = TempoSlider.Value;
            double msPerStep = 60_000.0 / bpm * _beatsPerGridStep;
            var strikes = new Services.Playback.RhythmStrike[_resultantOnsets.Count];
            _playingSteps = new int[_resultantOnsets.Count];
            for (int i = 0; i < strikes.Length; i++)
            {
                strikes[i] = new Services.Playback.RhythmStrike(
                    _resultantOnsets[i].Step * msPerStep, _resultantOnsets[i].Velocity);
                _playingSteps[i] = _resultantOnsets[i].Step;
            }
            _playingPositionChronons = _lanePositionChronons;

            // One pass is the rhythm's bars, so a loop repeats on the downbeat.
            int spanSteps = Math.Max(_playSpanSteps, _resultantOnsets.Max(o => o.Step) + 1);
            _player.Loop = LoopToggle.IsChecked == true;
            _player.Play(strikes, loopPeriodMs: spanSteps * msPerStep);
            TraceLogger.LogInspectorEvent("RhythmStudio",
                $"Audition: {strikes.Length} strikes on the GM snare at {bpm:0} bpm" +
                (_player.Loop ? $", looping every {spanSteps} grid steps." : "."));
            ShowPlayState();
        }

        /// <summary>
        /// The ⟳ button moved: the player follows it at once, so a run already sounding
        /// starts or stops repeating at the end of its pass under way.
        /// </summary>
        private void OnLoopToggled(object sender, RoutedEventArgs e)
        {
            if (_player != null) _player.Loop = LoopToggle.IsChecked == true;
        }

        /// <summary>
        /// Export MIDI (his order 2026-08-25): writes the display lane's rhythm — the
        /// same strikes Play sounds, on the General MIDI snare (note 38, channel 10) —
        /// to a Standard MIDI File, through the house Export MIDI dialog
        /// (<see cref="MidiExportDialog"/>), which takes the destination path and the
        /// tempo; the tempo it offers first is the slider's value. Each strike is
        /// written one grid step long — on the General MIDI percussion channel a note's
        /// length changes nothing in the sound. Saving to the Rhythms assets is a
        /// separate act (Save Asset) and is untouched here.
        /// </summary>
        private void OnExportMidiClick(object sender, RoutedEventArgs e)
        {
            if (_resultantOnsets.Count == 0 || _lanePositionChronons == 0) return;

            var notes = new List<MidiExporter.ExportNote>(_resultantOnsets.Count);
            foreach (var (step, velocity) in _resultantOnsets.OrderBy(o => o.Step))
                notes.Add(new MidiExporter.ExportNote(
                    Services.Playback.WindowsGeneralMidiRhythmPlayer.AcousticSnareNote,
                    velocity,
                    10,                       // the General MIDI percussion channel, counting from one
                    (ulong)step * _lanePositionChronons,
                    _lanePositionChronons));

            var dialog = new MidiExportDialog(
                notes, (int)Math.Round(TempoSlider.Value), "Rhythm Studio display lane")
            {
                Owner = this
            };
            dialog.ShowDialog();
            TraceLogger.LogInspectorEvent("RhythmStudio",
                $"Export MIDI dialog closed: {notes.Count} strikes offered at {TempoSlider.Value:0} bpm.");
        }

        /// <summary>
        /// A strike has just sounded (marshalled here from the player's thread): its
        /// event on the display lane lights in its accent color, and stays lit for
        /// <see cref="LitHoldMilliseconds"/>. Every head at that position lights — on
        /// the Drum Map reading that is the resultant's head and each clock's.
        /// </summary>
        private void OnStrikeSounded(int index)
        {
            if (index < 0 || index >= _playingSteps.Length) return;
            if (_player is not { IsPlaying: true }) return;

            ulong start = (ulong)_playingSteps[index] * _playingPositionChronons;
            _litStrikes.Add((start, DateTime.UtcNow));
            RedrawLitStrikes();

            _litTimer ??= new System.Windows.Threading.DispatcherTimer(
                System.Windows.Threading.DispatcherPriority.Render)
            {
                Interval = System.TimeSpan.FromMilliseconds(30)
            };
            _litTimer.Tick -= OnLitTimerTick;
            _litTimer.Tick += OnLitTimerTick;
            if (!_litTimer.IsEnabled) _litTimer.Start();
        }

        private void OnLitTimerTick(object? sender, EventArgs e)
        {
            var now = DateTime.UtcNow;
            _litStrikes.RemoveAll(s => (now - s.StruckAt).TotalMilliseconds >= LitHoldMilliseconds);
            RedrawLitStrikes();
            if (_litStrikes.Count == 0) _litTimer?.Stop();
        }

        private void RedrawLitStrikes()
        {
            // With the last strike gone out, the lane goes back to whatever the cell
            // line's selection is lighting — nothing, when no plate is selected.
            if (_litStrikes.Count == 0) { LightSelectedCellOnDisplayLane(); return; }
            GeneratorLane.LightAttacks(_litStrikes.Select(s => s.Start).ToHashSet());
        }

        /// <summary>Takes every lit strike down at once — Stop, and the end of a run.</summary>
        private void ClearLitStrikes()
        {
            _litStrikes.Clear();
            _litTimer?.Stop();
            GeneratorLane.ClearLit();
            LightSelectedCellOnDisplayLane();
        }

        /// <summary>
        /// The tempo slider moved: show the rate it now stands at. Nothing else follows
        /// from it — the resultant is held as grid positions and timed at Play, so the
        /// drawing, the accents and a run already sounding are all left alone.
        /// </summary>
        private void TempoSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (TempoReadout == null) return; // fires once while the window is being built
            TempoReadout.Text = $"{e.NewValue:0} BPM";
        }

        /// <summary>
        /// Puts the play button in step with the player: it says Stop while sounding
        /// and Play otherwise, and is available only when there is something to play
        /// on a machine that offers a MIDI output at all.
        /// </summary>
        private void ShowPlayState()
        {
            bool sounding = _player is { IsPlaying: true };
            PlayButton.Content = sounding ? "Stop" : "Play";
            PlayButton.IsEnabled = sounding
                || (_resultantOnsets.Count > 0
                    && Services.Playback.WindowsGeneralMidiRhythmPlayer.IsAvailable);
            // Export MIDI follows the same rhythm Play sounds, but not the synth:
            // writing a file needs no playback device.
            ExportMidiButton.IsEnabled = _resultantOnsets.Count > 0;
        }

        // The studio is a modeless work window: both chrome paths just close it.
        protected override void Accept()
        {
            if (IsVisible) Close();
        }

        protected override void Cancel()
        {
            if (IsVisible) Close();
        }

        /// <summary>
        /// Closing the studio silences any audition and gives the MIDI output back —
        /// a held device would keep the synth to itself after the window is gone.
        /// </summary>
        protected override void OnClosed(EventArgs e)
        {
            _player?.Dispose();
            _player = null;
            base.OnClosed(e);
        }

        // ── Meter selection ──

        /// <summary>
        /// Opens the meter-asset picker: one row per registered meter (only meters
        /// with accent data), listed live from <see cref="MeterRegistry"/> each open.
        /// </summary>
        private void MeterDisplay_Click(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;

            MeterMenuPanel.Children.Clear();

            var meters = MeterRegistry.Instance.GetAllMeters()
                .Where(m => m.BeatMap.AccentsBySubdivision.Count > 0)
                .OrderBy(m => m.Signature.Numerator)
                .ThenBy(m => m.Signature.Denominator)
                .ThenBy(m => m.Label ?? string.Empty)
                .ToList();

            if (meters.Count == 0)
            {
                MeterMenuPanel.Children.Add(new TextBlock
                {
                    Text = "No meter assets — create one under Asset Creation ▸ Meters",
                    Foreground = System.Windows.Media.Brushes.Gray,
                    FontSize = 11,
                    Margin = new Thickness(8, 4, 8, 4)
                });
            }
            else
            {
                foreach (var meter in meters)
                {
                    var item = new Button
                    {
                        Content = MeterMenuText(meter),
                        Tag = meter
                    };
                    item.Click += MeterMenuItem_Click;
                    MeterMenuPanel.Children.Add(item);
                }
            }

            // Defer opening past this click: opening a StaysOpen=False popup
            // synchronously inside the mouse-up makes WPF treat the triggering
            // click as a click-outside and dismiss it immediately.
            Dispatcher.BeginInvoke(
                new Action(() => { MeterPopup.IsOpen = true; }),
                System.Windows.Threading.DispatcherPriority.Input);
        }

        private static string MeterMenuText(ZyMeter meter)
        {
            string text = meter.Signature.ToString();
            string? grouping = ExtractGroupingFromLabel(meter.Label);
            if (grouping != null)
                text += $"  ({grouping})";
            return text;
        }

        /// <summary>"5-4_2plus3" → "2+3"; standard/compound labels → null.</summary>
        private static string? ExtractGroupingFromLabel(string? label)
        {
            if (string.IsNullOrWhiteSpace(label))
                return null;

            int underscoreIndex = label.IndexOf('_');
            if (underscoreIndex < 0)
                return null;

            string groupingPart = label.Substring(underscoreIndex + 1);
            if (groupingPart is "Standard" or "Compound" or "Irregular")
                return null;

            return groupingPart.Replace("plus", "+");
        }

        private void MeterMenuItem_Click(object sender, RoutedEventArgs e)
        {
            MeterPopup.IsOpen = false;

            if (sender is not Button { Tag: ZyMeter meter })
                return;

            ApplyMeter(meter);
        }

        private void ApplyMeter(ZyMeter meter)
        {
            _selectedMeter = meter;
            _signature = meter.Signature;
            _fillPattern = MeterFillLevels(meter);

            MeterNumeratorText.Text = meter.Signature.Numerator.ToString();
            MeterDenominatorText.Text = meter.Signature.Denominator.ToString();
            BarCountCombo.IsEnabled = true;
            EmptyBarsButton.IsEnabled = true;
            SaveButton.IsEnabled = true;

            // RebuildStrip also computes the displayed level from the meter (his order
            // 2026-08-22) and redraws the line and the display lane.
            RebuildStrip(preserveEdits: false);

            UpdateAutoName();

            // A cell takes its accents from the meter (D213 point 5), so a meter chosen
            // while the Cellular Rhythms panel is open recolors every plate on the line and
            // rewrites the rhythm it comes to.
            if (_openPanel == InputPanel.Cellular)
            {
                RebuildCellLinePlates();
                RefreshCellularRhythm();
            }
        }

        /// <summary>
        /// One measure of the meter's accent map as 0-8 levels, at the meter's
        /// highest stored resolution (same choice the Meter dialog makes when
        /// loading a system meter into its editor).
        /// </summary>
        private static int[] MeterFillLevels(ZyMeter meter)
        {
            double[]? accents = meter.BeatMap.AccentsBySubdivision.Count > 0
                ? meter.BeatMap.AccentsBySubdivision.OrderByDescending(kvp => kvp.Key).First().Value
                : BeatMap.CreateDefault(meter.Signature).GetAccents(4);

            var levels = new int[accents.Length];
            for (int i = 0; i < accents.Length; i++)
                levels[i] = Math.Clamp((int)Math.Round(accents[i] * 8.0), 0, 8);
            return levels;
        }

        // ── Bar count ──

        private int SelectedBarCount() => Math.Max(1, BarCountCombo.SelectedIndex + 1);

        private void BarCountCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppressBarCountRebuild || _signature == null || _fillPattern.Length == 0)
                return;

            // Growing keeps existing edits and seeds new bars from the meter fill;
            // shrinking truncates.
            RebuildStrip(preserveEdits: true);
            UpdateAutoName();
        }

        /// <summary>
        /// Rebuilds the strip for the current meter and bar count. With
        /// <paramref name="preserveEdits"/> the existing strip content is kept where
        /// it overlaps (same meter grid only); added positions are seeded per panel.
        /// Keypad write history is cleared (the region snapshots would no longer align).
        /// <para>The seed depends on which panel is open (his report 2026-08-28: on
        /// the Keypad panel a chosen meter implies NO events). Accent Bars seeds the
        /// meter's accent fill — editing that seeded map is that panel's whole method.
        /// Keypad seeds EMPTY: the rhythm there is made of the written values alone,
        /// the meter supplying only the accent an entered note takes at its position,
        /// and the display lane shows the entered events and nothing else.</para>
        /// </summary>
        private void RebuildStrip(bool preserveEdits)
        {
            if (_signature is not { } sig || _fillPattern.Length == 0)
                return;

            int res = _fillPattern.Length;
            int barCount = SelectedBarCount();
            int total = res * barCount;

            bool seedEmpty = _openPanel == InputPanel.Keypad;

            bool overlapKept = preserveEdits
                               && RhythmBars.HasContent
                               && RhythmBars.GridResolution == res
                               && RhythmBars.Signature.Equals(sig);
            int[] old = overlapKept ? RhythmBars.GetLevels() : Array.Empty<int>();
            int?[] oldDurations = overlapKept ? _durations : Array.Empty<int?>();

            var levels = new int[total];
            var durations = new int?[total];
            for (int i = 0; i < total; i++)
            {
                levels[i] = i < old.Length ? old[i] : seedEmpty ? 0 : _fillPattern[i % res];
                durations[i] = i < oldDurations.Length ? oldDurations[i] : null;
            }

            _durations = durations;
            _writePos = Math.Min(_writePos, total);
            if (!overlapKept)
                _writePos = 0;
            _writeOps.Clear();
            UndoNoteButton.IsEnabled = false;

            // The displayed level: a bar-count change keeps the level now standing (the
            // user may have set it by hand); a new meter, or Clear, COMPUTES it from the
            // meter — not "show everything" (his order 2026-08-22). On the Keypad panel
            // the strip starts EMPTY and holds only what was entered, so the filter
            // starts at 0: every entered event shows, whatever accent the meter gives
            // it. Load resets the strips' filter to 0, so the level is written back
            // after it.
            int displayLevel = overlapKept
                ? RhythmBars.MinAccentLevel
                : seedEmpty ? 0 : MetricAccentMap.ChooseDisplayLevel(_fillPattern);

            RhythmBars.Load(sig, res, barCount, levels);
            EntryBars.Load(sig, res, barCount, levels);
            RhythmBars.MinAccentLevel = displayLevel;
            EntryBars.MinAccentLevel = displayLevel;
            RhythmBars.MinimumEventPositions = MinimumEventPositions();
            EntryBars.MinimumEventPositions = RhythmBars.MinimumEventPositions;
            RefreshLine();
            RenderGeneratorRhythm(); // the generator runs on the current meter + bar count
            TraceLogger.LogInspectorEvent("RhythmStudio",
                $"Strip built: {sig} × {barCount} bar{(barCount == 1 ? "" : "s")}, grid {res}/measure.");
        }

        /// <summary>
        /// The fewest grid positions a drag on the rhythm map may leave an event
        /// sounding for: the length of the shortest value the display lane's Indefinite
        /// Percussion Line can write (D270, 2026-08-30). An event shorter than that has
        /// no written form, and the lane drew nothing at all where one stood — the
        /// rhythm map held the event and the line showed nothing, which is what he
        /// reported. On a grid too coarse to express that value the answer is one
        /// position, which is the rule as D268 first stood.
        /// </summary>
        private int MinimumEventPositions()
        {
            if (_signature is not { } sig || !RhythmBars.HasContent)
                return 1;

            return RhythmNotationMath.DurationPositions(
                       sig, RhythmBars.GridResolution,
                       Controls.PercussionChannelLane.ShortestWrittenDenominator, dots: 0)
                   ?? 1;
        }

        /// <summary>
        /// Writes one level strip into BOTH bar-graph instances (method 1's and the
        /// keypad method's own copy) so the two always show the same rhythm.
        /// </summary>
        private void SetLevels(int[] levels)
        {
            RhythmBars.UpdateLevels(levels);
            EntryBars.UpdateLevels(levels);
        }

        /// <summary>
        /// Re-renders the header's display lane from the shared rhythm grid while one of
        /// the two hand-editing panels is open — on those two the strip IS the rhythm,
        /// so the lane mirrors it.
        /// <para>Until 2026-08-28 this also rendered the Keypad panel's own percussion
        /// line. That control was deleted at his order, its function superseded by the
        /// display lane at the top of the window, so the lane is now the only place the
        /// written notation is read.</para>
        /// </summary>
        private void RefreshLine()
        {
            if (_openPanel is InputPanel.AccentBars or InputPanel.Keypad)
                ShowStripOnDisplayLane();
        }

        /// <summary>
        /// The minimum-level display filter moved on one strip: mirror it onto the other so
        /// the two hand-editing panels always show the same reading, and redraw the display
        /// lane, which shows the events that survive the filter.
        /// </summary>
        private void OnDisplayLevelChanged(object? sender, EventArgs e)
        {
            var source = ReferenceEquals(sender, EntryBars) ? EntryBars : RhythmBars;
            var other = ReferenceEquals(source, EntryBars) ? RhythmBars : EntryBars;

            if (other.MinAccentLevel != source.MinAccentLevel)
                other.MinAccentLevel = source.MinAccentLevel;   // no loop: the setter returns on no change

            if (_openPanel is InputPanel.AccentBars or InputPanel.Keypad)
                ShowStripOnDisplayLane();
        }

        /// <summary>
        /// Accent-bar edits (Shift+wheel) on EITHER bar-graph instance write through
        /// to that instance's level strip; here we keep the duration grid consistent
        /// (a zeroed attack loses its written duration), mirror the edit into the
        /// other instance, and re-render the line. UpdateLevels does not raise
        /// LevelsChanged, so mirroring cannot loop.
        /// </summary>
        private void OnAccentLevelsChanged(object? sender, EventArgs e)
        {
            var source = ReferenceEquals(sender, EntryBars) ? EntryBars : RhythmBars;
            var other = ReferenceEquals(source, EntryBars) ? RhythmBars : EntryBars;

            var levels = source.GetLevels();
            for (int i = 0; i < _durations.Length && i < levels.Length; i++)
            {
                if (levels[i] == 0)
                    _durations[i] = null;
            }
            if (other.HasContent && other.GetLevels().Length == levels.Length)
                other.UpdateLevels(levels);
            RefreshLine();

            // A wheel edit is the hand-editing panels' act of making a rhythm: the
            // event fires for user edits only (Load and UpdateLevels do not raise it),
            // so the lane closes here and nowhere else for these two panels.
            MarkRhythmCreated();
        }

        // ── Pointer editing of events on the Keypad panel's strip (D268) ──
        //
        // His order 2026-08-29: the events of the rhythm map can be box-selected and
        // deleted with the Delete key, and dragged along the strip — "a dragged event
        // is bounded by the events surrounding it. It cannot move past them. It cannot
        // move them." Deleting leaves silence and moves nothing else.
        //
        // The strip control raises the intent; the edit itself happens here, over the
        // levels AND the written durations together, through RhythmStripEditing.

        /// <summary>
        /// A drag finished on the Keypad panel's strip: shift the dragged events —
        /// one, or the whole selection when the press landed inside it — each carrying
        /// its own accent level and written duration. The bound was already applied
        /// while dragging; a move the rule refuses is dropped silently.
        /// </summary>
        private void OnStripEventMoveRequested(object? sender, RhythmEventMoveEventArgs e)
        {
            if (!EntryBars.HasContent) return;

            var levels = EntryBars.GetLevels();
            if (!RhythmStripEditing.MoveEvents(
                    levels, _durations, e.Positions, e.Shift, MinimumEventPositions()))
                return;

            // The selection follows the events it holds, so a moved group stays selected
            // and can be moved again without being boxed afresh.
            var stillSelected = new List<int>();
            foreach (int p in EntryBars.SelectedEventPositions)
                stillSelected.Add(e.Positions.Contains(p) ? p + e.Shift : p);

            int count = e.Positions.Count;
            string what = count == 1 ? "Event" : $"{count} events";
            string direction = e.Shift > 0 ? "later" : "earlier";
            ApplyPointerEdit(levels,
                $"{what} moved {Math.Abs(e.Shift)} position{(Math.Abs(e.Shift) == 1 ? "" : "s")} {direction}.");

            EntryBars.SetSelection(stillSelected);
        }

        /// <summary>
        /// The Delete key on the Keypad panel: every box-selected event goes silent in
        /// place — its span becomes rests and no other event moves (his ruling, option
        /// 1a of the two put to him 2026-08-29).
        /// </summary>
        private void DeleteSelectedStripEvents()
        {
            if (!EntryBars.HasContent || !EntryBars.HasSelection) return;

            var selected = EntryBars.SelectedEventPositions;
            var levels = EntryBars.GetLevels();
            if (!RhythmStripEditing.DeleteEvents(levels, _durations, selected))
                return;

            int count = selected.Count;
            EntryBars.ClearSelection();
            ApplyPointerEdit(levels,
                $"{count} event{(count == 1 ? "" : "s")} deleted — the time they held is silent.");
        }

        /// <summary>
        /// Writes a pointer edit of the strip through to both strips, the display lane
        /// and the unsaved-rhythm state.
        /// <para>The keypad's Undo Note stack is dropped here. It records written spans
        /// by grid position, and a moved or deleted event makes those positions wrong —
        /// undoing over an edited strip would restore stale content on top of it. The
        /// same reasoning already empties the stack when the meter or bar count changes.</para>
        /// </summary>
        private void ApplyPointerEdit(int[] levels, string status)
        {
            _writeOps.Clear();
            UndoNoteButton.IsEnabled = false;

            SetLevels(levels);
            RefreshLine();
            MarkRhythmCreated();
            UpdateEntryStatus(status);
            TraceLogger.LogInspectorEvent("RhythmStudio", status);
        }

        // ── Input method 2: keypad notation entry ──

        /// <summary>
        /// Studio-local keypad mode. The duration keys are the house layout from
        /// <see cref="KeypadDurationLayout"/> — 1 whole, 2 half, 3 sixty-fourth,
        /// 4 quarter, 6 thirty-second, 8 eighth, 9 sixteenth — which this studio shares
        /// with the piano roll on his word (2026-08-08): "the rhythm studio keypad
        /// should share the same layout with the exception that undefined regions or
        /// artifacts are not an option." So: the same keys, and only the Notes and
        /// Rests palettes, artifacts being nothing this studio writes.
        ///
        /// The decimal key arms one dot for the next value and the Insert key two. Both
        /// were wired on 2026-08-13, when `RhythmNotationMath.DurationPositions` stopped
        /// taking a single `dotted` flag and started taking a dot count — that flag was
        /// the whole reason the double dot could not be written here.
        ///
        /// A double dot needs a grid twice as fine as a single dot does, the second dot
        /// adding a quarter of the plain value; where the grid cannot express it the key
        /// says so on the status line rather than writing a wrong length.
        /// </summary>
        private KeypadModeDefinition BuildKeypadMode(bool rests)
        {
            var mode = new KeypadModeDefinition { Name = rests ? "RHYTHM · RESTS" : "RHYTHM · NOTES" };

            // The two palettes this studio offers. Since D115 these are entries in the
            // keypad's bottom-row drop list, not buttons, so the Content is the word
            // shown in that list. The studio's mode names carry a "RHYTHM · " prefix;
            // the control matches an entry against the END of the mode name, so
            // "RHYTHM · RESTS" still points the list at "Rests".
            mode.KeyDefinitions[KeypadKey.FuncN] = new KeypadButtonDefinition
            {
                Content = "Notes",
                Command = new RelayCommand(_ => SwitchEntryMode(rests: false))
            };
            mode.KeyDefinitions[KeypadKey.FuncR] = new KeypadButtonDefinition
            {
                Content = "Rests",
                Command = new RelayCommand(_ => SwitchEntryMode(rests: true))
            };

            foreach (var entry in rests ? KeypadDurationLayout.Rests : KeypadDurationLayout.Notes)
                AddDurationKey(mode, entry, rests);

            // The dots are on both palettes — his amendment of 2026-08-08 put them back
            // on rests, a dotted rest being an ordinary rest value. D115 binds this
            // keypad to the piano roll's layout, so the two carry them alike.
            mode.KeyDefinitions[KeypadKey.Decimal] = new KeypadButtonDefinition
            {
                Content = MakeKeyGlyph("·", 28),
                Command = new RelayCommand(_ => ToggleDots(1))
            };
            mode.KeyDefinitions[KeypadKey.Num0] = new KeypadButtonDefinition
            {
                Content = MakeKeyGlyph("··", 28),
                Command = new RelayCommand(_ => ToggleDots(2))
            };
            mode.KeyDefinitions[KeypadKey.Subtract] = new KeypadButtonDefinition
            {
                Content = MakeKeyGlyph("⌫", 16),
                Command = new RelayCommand(_ => UndoLastSymbol())
            };

            return mode;
        }

        private void AddDurationKey(KeypadModeDefinition mode, KeypadDurationLayout.DurationKey entry, bool rests)
        {
            int denominator = entry.BaseNote;
            mode.KeyDefinitions[entry.Key] = new KeypadButtonDefinition
            {
                Content = MakeKeyGlyph(entry.Glyph, rests ? 20 : 26),
                Command = new RelayCommand(_ => AppendSymbol(denominator))
            };
        }

        private static TextBlock MakeKeyGlyph(string text, double fontSize) => new()
        {
            Text = text,
            FontFamily = new System.Windows.Media.FontFamily("Segoe UI Symbol"),
            FontSize = fontSize,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };

        // The glyph tables that stood here are gone: they are the house layout now, in
        // Models/KeypadDurationLayout, shared with the piano roll's keypad so the two
        // cannot drift apart.

        private void SwitchEntryMode(bool rests)
        {
            _restEntryMode = rests;
            EntryKeypad.CurrentMode = BuildKeypadMode(rests);
            UpdateEntryStatus(rests ? "Rest entry." : "Note entry.");
        }

        /// <summary>
        /// Arms <paramref name="dots"/> dots for the next value written, or clears them
        /// when that count is already armed — so each dot key turns its own count on and
        /// off, and pressing the other one switches straight to it.
        /// </summary>
        private void ToggleDots(int dots)
        {
            _dotsPending = _dotsPending == dots ? 0 : dots;
            UpdateEntryStatus(_dotsPending switch
            {
                1 => "Dot armed for the next value.",
                2 => "Double dot armed for the next value.",
                _ => "Dots cleared."
            });
        }

        private void UpdateEntryStatus(string message)
        {
            string dots = _dotsPending > 0
                ? "  " + new string('·', _dotsPending) + (_dotsPending == 1 ? "  dot armed" : "  double dot armed")
                : string.Empty;
            EntryStatusText.Text = message + dots;
        }

        /// <summary>
        /// Writes one note or rest of the given denomination at the caret,
        /// overwriting whatever the grid held there. Notes get their accent level
        /// from the meter map at that position (never below 1, so a syncopated
        /// attack on an unmarked position still exists); rests just clear and
        /// advance.
        /// </summary>
        private void AppendSymbol(int denominator)
        {
            if (_signature is not { } sig || !RhythmBars.HasContent)
            {
                UpdateEntryStatus("Choose a meter first.");
                return;
            }

            int res = RhythmBars.GridResolution;
            int dots = _dotsPending;

            if (RhythmNotationMath.DurationPositions(sig, res, denominator, dots) is not int length)
            {
                UpdateEntryStatus($"A {DotWord(dots)}{ValueName(denominator).ToLowerInvariant()} is not representable on this meter's grid.");
                return;
            }

            var levels = RhythmBars.GetLevels();
            if (_writePos + length > levels.Length)
            {
                UpdateEntryStatus("No room left — raise the bar count.");
                return;
            }

            var prevLevels = new int[length];
            var prevDurations = new int?[length];
            Array.Copy(levels, _writePos, prevLevels, 0, length);
            Array.Copy(_durations, _writePos, prevDurations, 0, length);
            _writeOps.Add(new WriteOp(_writePos, length, prevLevels, prevDurations));

            for (int i = 0; i < length; i++)
            {
                levels[_writePos + i] = 0;
                _durations[_writePos + i] = null;
            }

            if (!_restEntryMode)
            {
                levels[_writePos] = Math.Max(1, _fillPattern.Length == res ? _fillPattern[_writePos % res] : 1);
                _durations[_writePos] = length;
            }

            _dotsPending = 0;
            _writePos += length;
            UndoNoteButton.IsEnabled = true;
            MarkRhythmCreated(); // a written symbol is a rhythm in progress

            SetLevels(levels);
            RefreshLine();
            string written = DotWord(dots);
            UpdateEntryStatus($"{(written.Length > 0 ? char.ToUpperInvariant(written[0]) + written[1..] : "")}{ValueName(denominator)}{(_restEntryMode ? " rest" : "")} written.");
        }

        private void UndoLastSymbol()
        {
            if (_writeOps.Count == 0)
            {
                UpdateEntryStatus("Nothing to undo.");
                return;
            }

            var op = _writeOps[^1];
            _writeOps.RemoveAt(_writeOps.Count - 1);

            var levels = RhythmBars.GetLevels();
            if (op.Start + op.Length <= levels.Length)
            {
                Array.Copy(op.PrevLevels, 0, levels, op.Start, op.Length);
                Array.Copy(op.PrevDurations, 0, _durations, op.Start, op.Length);
                SetLevels(levels);
            }

            _writePos = op.Start;
            UndoNoteButton.IsEnabled = _writeOps.Count > 0;
            RefreshLine();
            UpdateEntryStatus("Last symbol removed.");
        }

        private void OnUndoNoteClick(object sender, RoutedEventArgs e) => UndoLastSymbol();

        /// <summary>
        /// Blanks the whole strip (all levels 0, durations cleared) so a rhythm can
        /// be written from scratch on the percussion line. Meter, grid and bar count
        /// stay as they are.
        /// </summary>
        private void OnEmptyBarsClick(object sender, RoutedEventArgs e)
        {
            if (!RhythmBars.HasContent)
                return;

            var levels = new int[RhythmBars.GetLevels().Length];
            _durations = new int?[levels.Length];
            _writePos = 0;
            _writeOps.Clear();
            UndoNoteButton.IsEnabled = false;

            SetLevels(levels);
            RefreshLine();
            UpdateEntryStatus("Bars emptied — write with the keypad.");
        }

        /// <summary>
        /// The readable name of a duration, for the status line. The sixteenth and
        /// below are spelled out: the fallback below produced "32th" and, once the
        /// layout brought the sixty-fourth key, would have produced "64th" beside it.
        /// </summary>
        private static string ValueName(int denominator) => denominator switch
        {
            1 => "Whole",
            2 => "Half",
            4 => "Quarter",
            8 => "Eighth",
            16 => "Sixteenth",
            32 => "Thirty-second",
            64 => "Sixty-fourth",
            _ => $"1/{denominator}",
        };

        /// <summary>
        /// The dot count as the word that goes in front of a value name, with its
        /// trailing space, or an empty string for none. Lower case, so the caller may
        /// capitalize it when it starts a sentence.
        /// </summary>
        private static string DotWord(int dots) => dots switch
        {
            1 => "dotted ",
            2 => "double-dotted ",
            _ => string.Empty,
        };

        // ── Naming ──

        private void UpdateAutoName()
        {
            string current = RhythmNameBox.Text.Trim();
            if (current.Length > 0 && !string.Equals(current, _lastAutoName, StringComparison.Ordinal))
                return; // the user typed a name; leave it alone

            _lastAutoName = GenerateAutoName();
            RhythmNameBox.Text = _lastAutoName;
        }

        private string GenerateAutoName()
        {
            if (_signature is not { } sig)
                return "Rhythm";

            string baseName = $"Rhythm {sig.Numerator}-{sig.Denominator} x{SelectedBarCount()}";
            var registry = RhythmAssetRegistry.Instance;
            if (registry.Get(baseName) == null)
                return baseName;

            for (int k = 2; ; k++)
            {
                string candidate = $"{baseName} ({k})";
                if (registry.Get(candidate) == null)
                    return candidate;
            }
        }

        // ── Save / Clear ──

        /// <summary>
        /// Save Asset. It follows the open panel, and a save that lands is also the
        /// way out of the lane's lock: the panel that held the rhythm is emptied and
        /// closed and every tab becomes available again (his ruling 2026-08-21). A save
        /// that does nothing — nothing generated, an empty sequence, an empty strip —
        /// changes nothing and leaves the panel exactly as it stood.
        /// </summary>
        private void OnSaveClick(object sender, RoutedEventArgs e)
        {
            if (SaveOpenPanelRhythm())
                ReleaseRhythm();
        }

        /// <summary>
        /// Registers the asset in the Rhythms assets — unless its name is already
        /// saved there, in which case a message box puts the two choices (D251):
        /// Try a Different Name (the safe default — nothing is saved, the window
        /// stands as it was, the Name box awaits a new name) or Overwrite (the
        /// saved rhythm under that name is replaced). Every other close path —
        /// Esc, Space, the corner X — counts as Try a Different Name, so the
        /// overwrite happens only on a deliberate click. Returns true when the
        /// asset was registered.
        /// </summary>
        private bool RegisterRhythmAsset(RhythmAsset asset)
        {
            if (RhythmAssetRegistry.Instance.Get(asset.ResourceNameId) != null)
            {
                bool overwrite = Dialogs.MessageBoxLite.ShowConfirmOverride(
                    $"A rhythm named '{asset.ResourceNameId}' is already saved in the Rhythms assets.\n\n" +
                    "Try a different name in the Name box, or overwrite the saved rhythm with this one.",
                    "Name Already Saved",
                    this,
                    overrideButtonText: "Overwrite",
                    cancelButtonText: "Try a Different Name",
                    mode: Dialogs.MessageBoxLiteMode.OptionSelection);
                if (!overwrite)
                    return false;
            }

            RhythmAssetRegistry.Instance.Register(asset);
            return true;
        }

        /// <summary>Saves whatever the open panel holds; false when there was nothing to save.</summary>
        private bool SaveOpenPanelRhythm()
        {
            // Save follows the open panel: the generator keeps its finished rhythm
            // with its recipe (D198 point 4), the traditional panel its joined
            // sequence, the template panel its merged realization; the hand-drawn
            // strip otherwise.
            if (_openPanel == InputPanel.Generator)
                return SaveGeneratedRhythm();
            if (_openPanel == InputPanel.Traditional)
                return SaveTraditionalSequence();
            if (_openPanel == InputPanel.Cellular)
                return SaveCellularRhythm();
            if (_openPanel == InputPanel.Template)
                return SaveTemplateRealization();

            if (!RhythmBars.HasContent || _signature is not { } sig)
                return false;

            string name = RhythmNameBox.Text.Trim();
            if (name.Length == 0)
                name = GenerateAutoName();

            var asset = RhythmAsset.FromLevelGrid(
                name,
                sig,
                RhythmBars.BarCount,
                RhythmBars.GridResolution,
                RhythmBars.GetLevels(),
                _selectedMeter?.Id,
                _selectedMeter?.Label,
                DateTime.UtcNow,
                _durations);

            if (!RegisterRhythmAsset(asset))
                return false;

            RhythmNameBox.Text = asset.ResourceNameId;
            TraceLogger.LogInspectorEvent("RhythmStudio",
                $"Saved rhythm '{asset.ResourceNameId}' ({sig} × {asset.BarCount} bars, {asset.Onsets.Length} attacks, grid {asset.GridResolution}/measure)");
            return true;
        }

        /// <summary>
        /// Saves the generator's finished rhythm — the resultant after the pipeline —
        /// as a RhythmAsset with its full recipe attached (D198 point 4). The grid is
        /// the generator's own eighth lattice; the bar count grows to hold the whole
        /// rhythm, which a repeat step may have carried past the shown bars. Does
        /// nothing while the last run failed (there is no finished rhythm to keep).
        /// </summary>
        private bool SaveGeneratedRhythm()
        {
            if (_signature is not { } sig || _generatorRhythm is not { } rhythm
                || _generatorRecipe == null || rhythm.Events.Count == 0)
                return false;

            int res = Math.Max(1, 8 * sig.Numerator / sig.Denominator);
            int barCount = Math.Max(1, (rhythm.TotalDuration + res - 1) / res);

            // Accent values → grid levels 1–8. Two accent conventions arrive here:
            // coincidence-style values start at 1 (one clock = the floor), authored
            // vectors start at 0 (0 = unaccented). DRAFT mapping, pending his ruling:
            // when the rhythm's smallest accent is ≥ 1 the values are levels directly;
            // when any accent is 0, every value moves up one so 0 becomes level 1 and
            // no distinction is lost. Either way the result clamps to the grid's 1–8.
            bool zeroBased = rhythm.Events.Any(ev => ev.Accent == 0);
            int LevelOf(int accent) => Math.Clamp(zeroBased ? accent + 1 : accent, 1, 8);

            var levels = new int[barCount * res];
            int pos = 0;
            foreach (var ev in rhythm.Events)
            {
                if (pos < levels.Length)
                    levels[pos] = LevelOf(ev.Accent);
                pos += ev.Duration;
            }

            string name = RhythmNameBox.Text.Trim();
            if (name.Length == 0)
                name = GenerateAutoName();

            var asset = RhythmAsset.FromLevelGrid(
                name, sig, barCount, res, levels,
                _selectedMeter?.Id, _selectedMeter?.Label, DateTime.UtcNow)
                with
            { Recipe = _generatorRecipe };

            if (!RegisterRhythmAsset(asset))
                return false;

            RhythmNameBox.Text = asset.ResourceNameId;
            TraceLogger.LogInspectorEvent("RhythmStudio",
                $"Saved generated rhythm '{asset.ResourceNameId}' with its recipe " +
                $"({sig} × {asset.BarCount} bars, {asset.Onsets.Length} attacks, " +
                $"{_generatorRecipe.Pipeline.Count} pipeline steps, seed {_generatorRecipe.Seed})");
            return true;
        }

        // ── Traditional Rhythms drawer: the compiled cell library, in sequence ──

        // The picked cells, in order; index-aligned with the sequence bar's plates.
        private readonly List<RhythmAsset> _traditionalSequence = new();

        /// <summary>Sixteenth positions in one measure of a signature (the cells' lattice).</summary>
        private static int SixteenthsPerMeasure(TimeSignature sig) =>
            Math.Max(1, 16 * sig.Numerator / sig.Denominator);

        /// <summary>A grid level as an audition velocity: level 1 = the unaccented floor, 8 = the loudest.</summary>
        private static int LevelVelocity(int level) =>
            level <= 1 ? UnaccentedVelocity : CoincidenceVelocity(Math.Min(level, 8), 8);

        /// <summary>Fills the library list. Called once, from the constructor.</summary>
        private void InitTraditionalDrawer()
        {
            foreach (var rhythm in SystemTraditionalRhythms.All)
                TraditionalCellList.Items.Add(rhythm.ResourceNameId);

            // SelectedItemChanged fires on USER picks only, so the reset to blank
            // cannot loop. Every pick APPENDS — picking twice is two entries.
            TraditionalCellList.SelectedItemChanged += (_, _) =>
            {
                int index = TraditionalCellList.SelectedIndex;
                if (index < 0) return;
                AddTraditionalPick(SystemTraditionalRhythms.All[index]);
                TraditionalCellList.SelectedIndex = -1;
            };
        }

        /// <summary>Appends one cell to the sequence and its name plate to the bar.</summary>
        private void AddTraditionalPick(RhythmAsset cell)
        {
            var plate = new Border
            {
                Background = new System.Windows.Media.SolidColorBrush(
                    System.Windows.Media.Color.FromRgb(0x00, 0x00, 0x00)),
                BorderBrush = (System.Windows.Media.Brush)FindResource("ZyPassiveOutline"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(8, 3, 4, 3),
                Margin = new Thickness(0, 0, 6, 4)
            };

            var content = new StackPanel { Orientation = Orientation.Horizontal };
            content.Children.Add(new TextBlock
            {
                Text = cell.ResourceNameId,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center
            });
            var remove = new Button
            {
                Content = "✕",
                Style = (Style)FindResource("OneShotIconButton"),
                Margin = new Thickness(6, 0, 0, 0),
                ToolTip = "Remove this entry from the sequence (this entry only)."
            };
            remove.Click += (_, _) =>
            {
                int index = TraditionalSequenceBar.Children.IndexOf(plate);
                if (index < 0) return;
                TraditionalSequenceBar.Children.RemoveAt(index);
                _traditionalSequence.RemoveAt(index);
                RefreshTraditionalSequence();
            };
            content.Children.Add(remove);
            plate.Child = content;

            _traditionalSequence.Add(cell);
            TraditionalSequenceBar.Children.Add(plate);
            MarkRhythmCreated(); // a picked sequence is a rhythm in progress
            RefreshTraditionalSequence();
        }

        /// <summary>
        /// The sequence, joined end to end on the sixteenth lattice, as the playable
        /// rhythm and the status line. Runs on every add/remove and when the drawer
        /// opens (Play and Save follow the open drawer).
        /// </summary>
        private void RefreshTraditionalSequence()
        {
            var (onsets, totalSixteenths) = JoinTraditionalSequence();

            TraditionalStatusText.Text = _traditionalSequence.Count == 0
                ? string.Empty
                : $"{_traditionalSequence.Count} rhythm{(_traditionalSequence.Count == 1 ? "" : "s")}, {totalSixteenths} sixteenths.";

            if (_openPanel != InputPanel.Traditional) return;

            // Meter and Bars are OUTPUTS on this tab (D214): they come from the rhythms
            // picked, not from the user. A sequence in more than one meter shows the
            // succession, comma-separated.
            ShowProducedMeterAndBars(
                _traditionalSequence.Select(r => r.Signature),
                TraditionalSequenceBarCount(totalSixteenths));

            // Cycle here is the joined sequence's own length, which is what repeats.
            CycleLengthText.Text = TraditionalSequenceSignature() is { } cycleSig && totalSixteenths > 0
                ? FormatCycleLength(totalSixteenths, SixteenthsPerMeasure(cycleSig), cycleSig.BeatsPerMeasure)
                : "—";

            _resultantOnsets.Clear();
            if (TraditionalSequenceSignature() is { } sig)
            {
                int resolution = SixteenthsPerMeasure(sig);
                _beatsPerGridStep = sig.BeatsPerMeasure / (double)resolution;
                foreach (var (position, level) in onsets)
                    _resultantOnsets.Add((position, LevelVelocity(level)));

                ShowRhythmOnDisplayLane(
                    sig, TraditionalSequenceBarCount(totalSixteenths), resolution, _resultantOnsets);
            }
            else
            {
                GeneratorLane.Clear();
            }
            ShowPlayState();
        }

        /// <summary>
        /// The meter the sequence is read and written on: the FIRST picked rhythm's, since
        /// that is the meter the sequence starts in. Null while nothing is picked.
        /// <para>A RhythmAsset carries one signature, so a sequence that changes meter
        /// part-way is stored on this one — the attacks all land where they belong, being
        /// joined on a common sixteenth lattice, but the saved asset's barlines follow the
        /// first rhythm's meter throughout. The Meter readout still shows the true
        /// succession.</para>
        /// </summary>
        private TimeSignature? TraditionalSequenceSignature() =>
            _traditionalSequence.Count > 0 ? _traditionalSequence[0].Signature : null;

        /// <summary>Bars the joined sequence runs to, on the meter of <see cref="TraditionalSequenceSignature"/>.</summary>
        private int TraditionalSequenceBarCount(int totalSixteenths)
        {
            if (TraditionalSequenceSignature() is not { } sig || totalSixteenths <= 0) return 0;
            int perMeasure = Math.Max(1, SixteenthsPerMeasure(sig));
            return Math.Max(1, (totalSixteenths + perMeasure - 1) / perMeasure);
        }

        /// <summary>
        /// Sixteenths spanned by ONE lattice position of a cell. The library's cells
        /// are not all on a sixteenth lattice — the claves are two 4/4 bars of
        /// eighths, the metric feet are bars of 3/8, 5/8 or 6/8, the Charleston is a
        /// 4/4 bar of eighths — so joining them needs each cell's own position width
        /// expressed in the common sixteenth unit. A position lasts
        /// (numerator / denominator / gridResolution) of a whole note, and a
        /// sixteenth is 1/16 of one, giving 16 · numerator / (denominator · grid).
        /// Every catalog cell divides exactly; a hypothetical finer one falls back
        /// to 1 rather than to 0.
        /// </summary>
        private static int SixteenthsPerPosition(RhythmAsset cell)
        {
            int denom = cell.Signature.BeatUnit * Math.Max(1, cell.GridResolution);
            int numer = 16 * cell.Signature.BeatsPerMeasure;
            return denom > 0 ? Math.Max(1, numer / denom) : 1;
        }

        /// <summary>Every picked cell's onsets, offset by the cells before it, plus the joined length.</summary>
        private (List<(int Position, int Level)> Onsets, int TotalSixteenths) JoinTraditionalSequence()
        {
            var onsets = new List<(int, int)>();
            int offset = 0;
            foreach (var cell in _traditionalSequence)
            {
                int scale = SixteenthsPerPosition(cell);
                foreach (var onset in cell.Onsets)
                    onsets.Add((offset + onset.Index * scale, onset.Level));
                offset += cell.TotalPositions * scale;
            }
            return (onsets, offset);
        }

        /// <summary>
        /// Saves the joined sequence as a RhythmAsset on the studio meter's sixteenth
        /// grid, the bar count grown to hold the whole sequence. Does nothing while
        /// the sequence is empty.
        /// </summary>
        private bool SaveTraditionalSequence()
        {
            // The meter is the SEQUENCE's, not the studio's: this tab takes no meter from
            // the user (D214), so the first picked rhythm's meter is what the asset is
            // written on.
            if (TraditionalSequenceSignature() is not { } sig || _traditionalSequence.Count == 0)
                return false;

            var (onsets, totalSixteenths) = JoinTraditionalSequence();
            int res = SixteenthsPerMeasure(sig);
            int barCount = Math.Max(1, (totalSixteenths + res - 1) / res);

            var levels = new int[barCount * res];
            foreach (var (position, level) in onsets)
                if (position < levels.Length)
                    levels[position] = Math.Clamp(level, 1, 8);

            string name = RhythmNameBox.Text.Trim();
            if (name.Length == 0)
                name = GenerateAutoName();

            var asset = RhythmAsset.FromLevelGrid(
                name, sig, barCount, res, levels,
                _selectedMeter?.Id, _selectedMeter?.Label, DateTime.UtcNow);
            if (!RegisterRhythmAsset(asset))
                return false;

            RhythmNameBox.Text = asset.ResourceNameId;
            TraceLogger.LogInspectorEvent("RhythmStudio",
                $"Saved traditional sequence '{asset.ResourceNameId}' " +
                $"({string.Join(" + ", _traditionalSequence.Select(c => c.ResourceNameId))}, {totalSixteenths} sixteenths)");
            return true;
        }

        // ── Rhythm Templates drawer: stage-1 template realization ──

        // The template whose realization stands, the realization, and the seed the
        // next slider move re-realizes under. Generate rolls a fresh seed (a fresh
        // take); a slider move keeps the seed so its effect shows in place.
        private Services.Generators.Periodicity.RhythmTemplate? _realizedTemplate;
        private Services.Generators.Periodicity.RhythmTemplateRealization? _templateRealization;
        private ulong _templateSeed = (ulong)Random.Shared.NextInt64();

        /// <summary>The slider parameters the standing realization was drawn under —
        /// stored at realization time so the saved template recipe (D242) records
        /// exactly what produced the rhythm. Cleared with the realization.</summary>
        private Services.Generators.Periodicity.RhythmTemplateParameters? _templateParameters;

        /// <summary>Fills the template list. Called once, from the constructor.</summary>
        /// <summary>
        /// The accent rules this panel offers, in the order they are offered (D274 —
        /// his answer was that both be offered and the user pick). The program's one
        /// accent-rule vocabulary is reused rather than a second one coined; the third
        /// entry of that vocabulary, A-metric, is not offered here because he named
        /// these two.
        /// </summary>
        private static readonly RhythmAccentPattern[] TemplateAccentSources =
        {
            RhythmAccentPattern.Metric,
            RhythmAccentPattern.CoincidenceDepth
        };

        private RhythmAccentPattern SelectedTemplateAccentSource()
        {
            int index = TemplateAccentCombo.SelectedIndex;
            return index >= 0 && index < TemplateAccentSources.Length
                ? TemplateAccentSources[index]
                : RhythmAccentPattern.Metric;
        }

        /// <summary>
        /// The accent rule changed: re-realize on the SAME seed, so the rule's effect
        /// is watched on the take now standing rather than on a fresh one — the way a
        /// slider move behaves.
        /// </summary>
        private void TemplateAccentCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (TemplateStatusText == null) return;   // fires while the window is being built
            if (TemplateList.SelectedIndex >= 0)
                RealizeTemplate();
        }

        private void InitTemplateDrawer()
        {
            foreach (var template in Services.Generators.Periodicity.SystemRhythmTemplates.All)
                TemplateList.Items.Add(template.Name);

            foreach (var source in TemplateAccentSources)
                TemplateAccentCombo.Items.Add(RhythmAccentPatterns.DisplayName(source));
            TemplateAccentCombo.SelectedIndex = 0;

            TemplateList.SelectedItemChanged += (_, _) => RealizeTemplate();
        }

        private void OnTemplateGenerateClick(object sender, RoutedEventArgs e)
        {
            if (TemplateList.SelectedIndex < 0)
            {
                TemplateStatusText.Text = "Pick a template first.";
                return;
            }

            _templateSeed = (ulong)Random.Shared.NextInt64();
            RealizeTemplate();

            if (_templateRealization is { } realization)
                TraceLogger.LogInspectorEvent("RhythmStudio",
                    $"Template realization: {string.Join(" | ", realization.Trace)}");
        }

        private void TemplateSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (TemplateStatusText == null) return; // fires while the window is being built
            if (TemplateList.SelectedIndex >= 0)
                RealizeTemplate();
        }

        /// <summary>
        /// Draws one realization of the chosen template under the sliders' settings
        /// and the standing seed, renders it one row per role plus the union row,
        /// and hands the union to Play. A role whose hard constraints no candidate
        /// can satisfy fails with the reason on the status line.
        /// </summary>
        private void RealizeTemplate()
        {
            int index = TemplateList.SelectedIndex;
            var templates = Services.Generators.Periodicity.SystemRhythmTemplates.All;
            if (index < 0 || index >= templates.Count) return;
            var template = templates[index];

            var parameters = new Services.Generators.Periodicity.RhythmTemplateParameters
            {
                Density = TemplateDensitySlider.Value / 100.0,
                Syncopation = TemplateSyncopationSlider.Value / 100.0,
                CellFidelity = TemplateFidelitySlider.Value / 100.0,
                StyleStrength = TemplateStyleStrengthSlider.Value / 100.0,
                ChoiceFreedom = TemplateFreedomSlider.Value / 100.0,
                AccentSource = SelectedTemplateAccentSource()
            };

            try
            {
                _templateRealization = Services.Generators.Periodicity.RhythmTemplateRealizer.Realize(
                    template, parameters, _templateSeed,
                    // A template quotes a CELL by name (D218's "quote a cell" operation). A
                    // cell is a length sequence, so its attack positions are the running
                    // totals of those lengths — RhythmCell.Onsets.
                    cellOnsetsByName: name => SystemRhythmCells.ByName(name)?.Onsets.ToArray());
                _realizedTemplate = template;
                _templateParameters = parameters;
            }
            catch (InvalidOperationException ex)
            {
                _templateRealization = null;
                _templateParameters = null;
                _realizedTemplate = null;
                TemplateLane.Clear();
                TemplateStatusText.Text = ex.Message;
                RefreshTemplateOnsets();
                return;
            }

            RenderTemplateRealization(template, _templateRealization);
            MarkRhythmCreated(); // a drawn realization is a rhythm in progress
            // The status line names the EVENTS and their accents, which is the whole of
            // what a template produces (D274). It listed the roles apart until then.
            TemplateStatusText.Text =
                $"{template.Name} ({template.Signature}): " +
                $"{_templateRealization.Onsets.Count} event" +
                $"{(_templateRealization.Onsets.Count == 1 ? "" : "s")} " +
                $"[{string.Join(" ", _templateRealization.Onsets)}], accents " +
                $"[{string.Join(" ", _templateRealization.Accents)}] " +
                $"({RhythmAccentPatterns.DisplayName(SelectedTemplateAccentSource())})" +
                $" — score {_templateRealization.Score:0.00}, seed {_templateRealization.Seed}";
            RefreshTemplateOnsets();
        }

        /// <summary>
        /// Draws the realization on the panel's own lane: ONE row, the events with
        /// their accents, and nothing else (D274 — no orchestration at this level).
        /// Until then this drew one row per named role with their union below them.
        /// <para>Each event lasts to the next, the last to the end of the cycle, so the
        /// notation reading has lengths to write rather than a row of shortest values.</para>
        /// </summary>
        private void RenderTemplateRealization(
            Services.Generators.Periodicity.RhythmTemplate template,
            Services.Generators.Periodicity.RhythmTemplateRealization realization)
        {
            ulong measureChronons =
                (ulong)template.Signature.BeatsPerMeasure
                * (ChrononTime.CHRONONS_PER_WHOLE_NOTE / (ulong)template.Signature.BeatUnit);
            ulong unitChronons = measureChronons / (ulong)template.UnitsPerBar;

            var rows = new List<Controls.PercussionLaneRow>
            {
                new(DefaultResultantNote, InstrumentName(DefaultResultantNote),
                    Sustains: false, IsResultant: true)
            };

            var notes = new List<Controls.PercussionLaneNote>();
            for (int i = 0; i < realization.Onsets.Count; i++)
            {
                int next = i + 1 < realization.Onsets.Count
                    ? realization.Onsets[i + 1]
                    : realization.CycleUnits;
                int length = Math.Max(1, next - realization.Onsets[i]);
                notes.Add(new(DefaultResultantNote,
                    (ulong)realization.Onsets[i] * unitChronons,
                    (ulong)length * unitChronons,
                    LevelVelocity(realization.Accents[i])));
            }

            TemplateLane.Render(template.Signature, template.Bars, rows, notes);
        }

        /// <summary>Hands the standing realization's union to Play while this drawer is open.</summary>
        private void RefreshTemplateOnsets()
        {
            if (_openPanel != InputPanel.Template) return;

            // Meter and Bars are OUTPUTS on this tab (D214): the template owns both, and a
            // realization is in the template's meter whatever the rest of the window says.
            ShowProducedMeterAndBars(
                _realizedTemplate is { } shown ? new[] { shown.Signature } : Array.Empty<TimeSignature>(),
                _realizedTemplate?.Bars ?? 0);

            // Cycle here is the template's declared cycle. It is redundant whenever it
            // equals the bar count, which every shipped template's does today; it is shown
            // because a multi-bar template need not repeat on its bar count (D214).
            CycleLengthText.Text = _realizedTemplate is { } cycled
                ? FormatCycleLength(cycled.CycleUnits, cycled.UnitsPerBar, cycled.Signature.BeatsPerMeasure)
                : "—";

            _resultantOnsets.Clear();
            if (_realizedTemplate is { } template && _templateRealization is { } realization)
            {
                _beatsPerGridStep = 1.0 / template.UnitsPerBeat;
                for (int i = 0; i < realization.Onsets.Count; i++)
                    _resultantOnsets.Add((realization.Onsets[i], LevelVelocity(realization.Accents[i])));

                // Both lanes now show the one thing a template produces — the events
                // with their accents (D274) — in the template's own meter.
                ShowRhythmOnDisplayLane(
                    template.Signature, template.Bars, template.UnitsPerBar, _resultantOnsets);
            }
            else
            {
                GeneratorLane.Clear();
            }
            ShowPlayState();
        }

        /// <summary>
        /// Saves the standing realization's rows merged onto one channel, in the
        /// TEMPLATE'S meter (spec §6: meter belongs to the template) on its own grid,
        /// with its TEMPLATE RECIPE — the template's name, the slider parameters and
        /// the seed, everything a re-realization needs (D242, 2026-08-25; until then
        /// none of that was stored). Does nothing while nothing has been generated.
        /// STAGE-1 limitation that remains: the per-role structure is not stored —
        /// the merged surface is the asset's grid.
        /// </summary>
        private bool SaveTemplateRealization()
        {
            if (_realizedTemplate is not { } template || _templateRealization is not { } realization
                || _templateParameters is not { } parameters)
                return false;

            if (realization.Onsets.Count == 0) return false;

            var levels = new int[template.CycleUnits];
            for (int i = 0; i < realization.Onsets.Count; i++)
                if (realization.Onsets[i] < levels.Length)
                    levels[realization.Onsets[i]] = Math.Clamp(realization.Accents[i], 1, 8);

            string name = RhythmNameBox.Text.Trim();
            if (name.Length == 0)
                name = GenerateAutoName();

            var asset = RhythmAsset.FromLevelGrid(
                name, template.Signature, template.Bars, template.UnitsPerBar, levels,
                meterId: null, meterLabel: null, DateTime.UtcNow)
                with
            {
                TemplateRecipe = new Services.Generators.Periodicity.RhythmTemplateRecipe
                {
                    TemplateName = template.Name,
                    Parameters = parameters,
                    Seed = realization.Seed
                }
            };
            if (!RegisterRhythmAsset(asset))
                return false;

            RhythmNameBox.Text = asset.ResourceNameId;
            TraceLogger.LogInspectorEvent("RhythmStudio",
                $"Saved template realization '{asset.ResourceNameId}' with its template recipe " +
                $"({template.Name}, {template.Signature}, seed {realization.Seed}, merged onto one channel)");
            return true;
        }

        /// <summary>
        /// Returns the studio to its opening state. It is also the way a rhythm is
        /// thrown away rather than saved: an unsaved rhythm goes with it, the panel
        /// that held it closes, and every tab in the lane becomes available again
        /// (his ruling 2026-08-21).
        /// </summary>
        private void OnClearClick(object sender, RoutedEventArgs e)
        {
            _hasUnsavedRhythm = false;
            OpenPanel(InputPanel.None);

            _selectedMeter = null;
            _signature = null;
            _fillPattern = Array.Empty<int>();
            _lastAutoName = string.Empty;
            _durations = Array.Empty<int?>();
            _writePos = 0;
            _dotsPending = 0;
            _writeOps.Clear();

            RhythmBars.Clear();
            EntryBars.Clear();
            // The header's display lane holds whatever the last panel drew; the opening
            // state has it blank (it kept the rhythm through Clear until 2026-08-23).
            ClearGeneratorOutput();
            RhythmNameBox.Text = string.Empty;
            MeterNumeratorText.Text = "–";
            MeterDenominatorText.Text = "–";

            _suppressBarCountRebuild = true;
            BarCountCombo.SelectedIndex = 0;
            _suppressBarCountRebuild = false;
            BarCountCombo.IsEnabled = false;
            EmptyBarsButton.IsEnabled = false;
            UndoNoteButton.IsEnabled = false;
            SaveButton.IsEnabled = false;

            EntryStatusText.Text = string.Empty;

            // The traditional sequence, the cell line and the standing template
            // realization are work in the window too, so Clear takes them with it.
            _traditionalSequence.Clear();
            TraditionalSequenceBar.Children.Clear();
            TraditionalStatusText.Text = string.Empty;
            ClearCellularLine();
            _templateRealization = null;
            _templateParameters = null;
            _realizedTemplate = null;
            TemplateLane.Clear();
            TemplateStatusText.Text = string.Empty;
        }

        // ── Re-editing a saved asset ──

        /// <summary>
        /// Loads a saved rhythm asset for re-editing (Asset Explorer edit path).
        /// If the seeding meter asset still exists it is re-attached so bar-count
        /// growth keeps drawing from the meter fill; otherwise the asset's own first
        /// measure serves as the fill pattern.
        /// </summary>
        public void LoadAsset(RhythmAsset asset)
        {
            ArgumentNullException.ThrowIfNull(asset);

            _selectedMeter = asset.MeterId != null ? MeterRegistry.Instance.GetMeter(asset.MeterId) : null;
            _signature = asset.Signature;

            var grid = asset.ToLevelGrid();

            _fillPattern = _selectedMeter != null && MeterFillLevels(_selectedMeter).Length == asset.GridResolution
                ? MeterFillLevels(_selectedMeter)
                : grid.Take(asset.GridResolution).ToArray();

            MeterNumeratorText.Text = asset.Signature.Numerator.ToString();
            MeterDenominatorText.Text = asset.Signature.Denominator.ToString();

            _suppressBarCountRebuild = true;
            BarCountCombo.SelectedIndex = Math.Clamp(asset.BarCount, 1, MaxBars) - 1;
            _suppressBarCountRebuild = false;
            BarCountCombo.IsEnabled = true;
            EmptyBarsButton.IsEnabled = true;
            SaveButton.IsEnabled = true;

            RhythmBars.Load(asset.Signature, asset.GridResolution, asset.BarCount, grid);
            EntryBars.Load(asset.Signature, asset.GridResolution, asset.BarCount, grid);
            RhythmBars.MinimumEventPositions = MinimumEventPositions();
            EntryBars.MinimumEventPositions = RhythmBars.MinimumEventPositions;

            _durations = asset.ToDurationGrid();
            _writePos = 0;
            _dotsPending = 0;
            _writeOps.Clear();
            UndoNoteButton.IsEnabled = false;
            RefreshLine();

            _lastAutoName = string.Empty;
            RhythmNameBox.Text = asset.ResourceNameId;
            TraceLogger.LogInspectorEvent("RhythmStudio",
                $"Editing rhythm '{asset.ResourceNameId}' ({asset.BarCount} bar{(asset.BarCount == 1 ? "" : "s")}, {asset.Onsets.Length} attacks).");
        }

        // ── Read-only display (D276): a palette button's right-click shows its rhythm ──

        /// <summary>True while the studio is only displaying a rhythm (D276).</summary>
        private bool _readOnlyDisplay;

        /// <summary>
        /// Loads <paramref name="asset"/> and puts the studio into the read-only
        /// display state: any open panel closes, the rhythm stands on the display
        /// lane, and <see cref="SetReadOnlyDisplay"/> turns off everything but
        /// playing. An unsaved rhythm standing in the window refuses this — the
        /// display must not throw the user's work away.
        /// </summary>
        public void DisplayAssetReadOnly(RhythmAsset asset)
        {
            ArgumentNullException.ThrowIfNull(asset);

            if (_hasUnsavedRhythm)
            {
                MessageBoxLite.Show(
                    "The rhythm now standing has not been saved. Save it with Save Asset, or throw it away " +
                    "with Clear, before a palette button can display its rhythm here.",
                    "Unsaved Rhythm", this);
                return;
            }

            OpenPanel(InputPanel.None);
            LoadAsset(asset);
            // With no panel open, LoadAsset's RefreshLine draws nothing — the lane
            // is drawn here so the displayed rhythm actually shows and Play takes it.
            ShowStripOnDisplayLane();
            SetReadOnlyDisplay(true);
            TraceLogger.LogInspectorEvent("RhythmStudio",
                $"Displaying rhythm '{asset.ResourceNameId}' read-only.");
        }

        /// <summary>
        /// The read-only state itself: on, the pseudo-tab lane, Clear, the meter
        /// display, the bar count, the name box, Export MIDI and Save Asset all
        /// refuse, leaving Play, Loop and Tempo the only working controls. Off, each
        /// control returns to the state its own rules give it.
        /// </summary>
        private void SetReadOnlyDisplay(bool on)
        {
            if (_readOnlyDisplay == on) return;
            _readOnlyDisplay = on;

            TabLane.IsEnabled = !on;
            ClearButton.IsEnabled = !on;
            RhythmNameBox.IsEnabled = !on;
            MeterDisplay.IsHitTestVisible = !on;
            BarCountCombo.IsEnabled = !on && _signature is not null;
            EmptyBarsButton.IsEnabled = !on && _signature is not null;
            SaveButton.IsEnabled = !on && _signature is not null;

            if (on) ExportMidiButton.IsEnabled = false;
            else ShowPlayState();
        }

        // ── The display lane at the top: every input method draws on it ──
        //
        // Until 2026-08-22 the Rhythm Generator was the ONE method that called
        // GeneratorLane.Render, so with any other panel open the lane showed an empty
        // staff — a horizontal gray line that never changed. That was tolerable while the
        // lane sat under a meter line and a bar count; once D214's first amendment left it
        // as the header's only content it was the whole of what the header said, and it
        // said nothing. This is the one place a single-row rhythm is drawn there, and every
        // panel calls it.

        /// <summary>
        /// Draws a one-row rhythm on the header's display lane: one note per attack, each
        /// lasting to the next attack unless <paramref name="lengths"/> gives it a shorter
        /// written length, the last running to the end of the drawn bars.
        /// <para><paramref name="attacks"/> is (grid position, velocity) — the same pairs
        /// the panels already build for Play, so the lane and the sound cannot disagree.
        /// Attacks past the drawn bars are skipped here; Play and Save still carry
        /// them.</para>
        /// </summary>
        private void ShowRhythmOnDisplayLane(
            TimeSignature signature,
            int barCount,
            int gridResolution,
            IReadOnlyList<(int Position, int Velocity)> attacks,
            IReadOnlyList<int>? lengths = null)
        {
            if (barCount < 1 || gridResolution < 1 || attacks.Count == 0)
            {
                GeneratorLane.Clear();
                return;
            }

            ulong measureChronons =
                (ulong)signature.BeatsPerMeasure * (ChrononTime.CHRONONS_PER_WHOLE_NOTE / (ulong)signature.BeatUnit);
            ulong positionChronons = measureChronons / (ulong)gridResolution;
            if (positionChronons == 0)
            {
                GeneratorLane.Clear();
                return;
            }

            int span = gridResolution * barCount;
            _lanePositionChronons = positionChronons;
            _playSpanSteps = span;
            var rows = new List<Controls.PercussionLaneRow>
            {
                new(DefaultResultantNote, InstrumentName(DefaultResultantNote),
                    Sustains: false, IsResultant: true)
            };

            var ordered = attacks.OrderBy(a => a.Position).ToList();
            var notes = new List<Controls.PercussionLaneNote>();
            for (int i = 0; i < ordered.Count; i++)
            {
                int position = ordered[i].Position;
                if (position < 0 || position >= span) continue;

                int gapEnd = i + 1 < ordered.Count ? Math.Min(ordered[i + 1].Position, span) : span;
                int length = gapEnd - position;
                if (lengths != null && i < lengths.Count && lengths[i] > 0)
                    length = Math.Min(lengths[i], length);
                if (length < 1) length = 1;

                notes.Add(new(DefaultResultantNote, (ulong)position * positionChronons,
                    (ulong)length * positionChronons, ordered[i].Velocity));
            }

            GeneratorLane.Render(signature, barCount, rows, notes);
        }

        /// <summary>
        /// The accent-bar strip drawn on the display lane — what the Accent Bars and Keypad
        /// panels put there. The strip IS the rhythm on those two panels, so the lane simply
        /// mirrors it, written durations and all.
        /// </summary>
        private void ShowStripOnDisplayLane()
        {
            // The lane and Play carry the same rhythm (his order 2026-08-23: Play sounds
            // what the lane shows, and lights each strike as it sounds), so the strip
            // fills the playable onsets here, as every other panel does where it draws.
            _resultantOnsets.Clear();

            if (_signature is not { } signature || !RhythmBars.HasContent)
            {
                GeneratorLane.Clear();
                ShowPlayState();
                return;
            }

            // What the strip is SHOWING, not everything it holds: raising the displayed
            // level culls the lesser beats, and the lane draws the rhythm that leaves
            // (his order 2026-08-22).
            int[] levels = RhythmBars.GetVisibleLevels();
            int resolution = RhythmBars.GridResolution;
            if (resolution < 1 || levels.Length == 0)
            {
                GeneratorLane.Clear();
                ShowPlayState();
                return;
            }

            int barCount = Math.Max(1, levels.Length / resolution);
            var attacks = new List<(int, int)>();
            var lengths = new List<int>();
            for (int i = 0; i < levels.Length; i++)
            {
                if (levels[i] <= 0) continue;
                attacks.Add((i, LevelVelocity(levels[i])));
                lengths.Add(_durations != null && i < _durations.Length && _durations[i] is int written && written > 0
                    ? written
                    : 0);
            }

            _beatsPerGridStep = signature.BeatsPerMeasure / (double)resolution;
            _resultantOnsets.AddRange(attacks);
            ShowRhythmOnDisplayLane(signature, barCount, resolution, attacks, lengths);
            ShowPlayState();
        }

        // ── Cellular Rhythms panel: a rhythm built out of rhythm cells ──
        //
        // Rulings D213 (a cell is an event-length sequence with no meter and no accents),
        // D213 second amendment (the tab takes a meter; bars are built as cells are added;
        // an unfinished last bar is closed by the user's choice of extending the last event
        // or adding a rest), D213 point 6 (each PLACED cell carries its own unit value) and
        // D216 (⎆ enters the rhythm as completed).

        /// <summary>
        /// One cell placed on the line. The cell itself is shared and immutable; what
        /// belongs to the placement is the unit value — what one of the cell's length units
        /// is worth as a note — and, implicitly, where in the line it stands, which is what
        /// decides its accents.
        /// </summary>
        private sealed class PlacedCell
        {
            public required RhythmCell Cell { get; init; }
            public int UnitDenominator { get; set; }
        }

        /// <summary>
        /// A new placement of a cell: its unit opens at the unit the cell was AUTHORED
        /// at (D213 fifth amendment), so a cell sounds as written until the plate's
        /// fraction drop list re-values it. There is no common integer lattice any
        /// more — the line's arithmetic runs on chronons (ISS-197 step 2; the old
        /// 64-per-whole grid could not divide by 3).
        /// </summary>
        private static PlacedCell Place(RhythmCell cell) =>
            new() { Cell = cell, UnitDenominator = cell.AuthoredUnitDenominator };

        /// <summary>
        /// The note values one cell length unit may be worth, coarsest first. One entry
        /// per fraction picture in Resources (Fraction_1_2 … Fraction_1_16): the halves
        /// entry arrived with the pictures on 2026-08-24, when the plate's unit choice
        /// became the fraction drop list.
        /// </summary>
        private static readonly int[] CellUnitDenominators = { 2, 4, 8, 16 };

        private readonly List<PlacedCell> _cellularLine = new();

        /// <summary>Set by ⎆ when the line has been entered as completed (D216).</summary>
        private bool _cellularCompleted;

        /// <summary>
        /// How the last bar was closed when the line did not fill it. Null while the
        /// question has not arisen or has not been answered.
        /// </summary>
        private bool? _cellularExtendLastEvent;

        // ── Undo and redo of the cell line (his order 2026-08-26) ──

        /// <summary>
        /// One remembered state of the cellular panel: the line's placements (cell and
        /// unit value, in order) and the completed mark. One is pushed before every edit;
        /// Ctrl+Z walks back through them, Ctrl+Shift+Z walks forward again.
        /// </summary>
        private sealed record CellularState(
            (RhythmCell Cell, int UnitDenominator)[] Line,
            bool Completed,
            bool? ExtendLastEvent);

        private readonly Stack<CellularState> _cellularUndoStack = new();
        private readonly Stack<CellularState> _cellularRedoStack = new();

        private CellularState CaptureCellularState() => new(
            _cellularLine.Select(p => (p.Cell, p.UnitDenominator)).ToArray(),
            _cellularCompleted, _cellularExtendLastEvent);

        /// <summary>
        /// Called BEFORE each edit of the line — insert, move, delete, unit-value change,
        /// complete, clear — to remember the standing state for Ctrl+Z. A new edit makes
        /// the redo steps unreachable, so they are dropped.
        /// </summary>
        private void RecordCellularEdit()
        {
            _cellularUndoStack.Push(CaptureCellularState());
            _cellularRedoStack.Clear();
        }

        private void UndoCellularEdit()
        {
            if (_cellularUndoStack.Count == 0) return;
            _cellularRedoStack.Push(CaptureCellularState());
            RestoreCellularState(_cellularUndoStack.Pop());
        }

        private void RedoCellularEdit()
        {
            if (_cellularRedoStack.Count == 0) return;
            _cellularUndoStack.Push(CaptureCellularState());
            RestoreCellularState(_cellularRedoStack.Pop());
        }

        /// <summary>Puts the panel back into <paramref name="state"/> and redraws the
        /// plates, the display lane and the readouts.</summary>
        private void RestoreCellularState(CellularState state)
        {
            _cellularLine.Clear();
            foreach (var (cell, unit) in state.Line)
                _cellularLine.Add(new PlacedCell { Cell = cell, UnitDenominator = unit });
            _cellularCompleted = state.Completed;
            _cellularExtendLastEvent = state.ExtendLastEvent;
            _selectedPlacedIndex = null;
            RebuildCellLinePlates();
            RefreshCellularRhythm();
        }

        /// <summary>Fills the palette. Called once, from the constructor.</summary>
        private void InitCellularPalette()
        {
            foreach (var cell in SystemRhythmCells.All)
                CellPalettePanel.Children.Add(BuildPalettePlate(cell));
        }

        /// <summary>
        /// One palette entry: the cell drawn by its event lengths, with its name under it.
        /// Clicking appends it to the line; dragging carries its name to the line, where the
        /// drop position decides where it is inserted.
        /// </summary>
        private Border BuildPalettePlate(RhythmCell cell)
        {
            var strip = new RhythmCellStrip();
            // The palette draws each cell at the unit it was AUTHORED at — as written.
            strip.Show(cell, cell.AuthoredUnitDenominator);

            var stack = new StackPanel();
            stack.Children.Add(strip);

            // A tuplet-bearing cell shows NO name text (his order 2026-08-26 — the
            // notation says what the name would): the strip draws the tuplet brace
            // in the band the text occupies on the other plates. The tooltip keeps
            // the full name either way.
            if (!cell.HasTuplet)
            {
                // "Rhythmic Mode" is abbreviated to "R.M." on the plate only (his
                // ruling 2026-08-24) so every name fits on one line; the tooltip
                // keeps the full name, and the cell's Name itself is untouched.
                stack.Children.Add(new TextBlock
                {
                    Text = cell.Name.Replace("Rhythmic Mode", "R.M."),
                    FontSize = 10,
                    Foreground = new SolidColorBrush(Color.FromRgb(0xBB, 0xBB, 0xBB)),
                    TextWrapping = TextWrapping.NoWrap,
                    Margin = new Thickness(4, 0, 4, 2),
                    // Centered under the plate, on palette and placed plates alike
                    // (his order 2026-08-25, D230 second amendment).
                    HorizontalAlignment = HorizontalAlignment.Center
                });
            }

            var plate = new Border
            {
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x5A, 0x5A, 0x5A)),
                BorderThickness = new Thickness(1),
                Background = Brushes.Black,
                Margin = new Thickness(0, 0, 6, 6),
                Padding = new Thickness(2),
                Cursor = Cursors.Hand,
                Child = stack
            };
            Help.HelpCard.SetTitle(plate, cell.Name);
            Help.HelpCard.SetText(plate,
                $"The {cell.Name} cell: event lengths {cell.DescribeLengths()}. " +
                "Clicking it appends a copy to the cell line in the panel below the palette; " +
                "dragging it onto that line inserts the copy at a boundary between two plates or at either end — " +
                "the boundary widens to make room when the drag comes near it, and a release anywhere else drops nothing. " +
                "The palette entry itself never changes, and nothing on the cell line reaches back into it.");

            plate.MouseLeftButtonDown += (_, e) =>
            {
                _cellularDragStart = e.GetPosition(this);
                // Capture, so the release still arrives when the press point sits near
                // the plate's edge and the hand slides off before letting go. Without
                // it, a press on the name row or the padding lost its release to
                // whatever the pointer slid onto, and only the note strip's middle
                // reliably appended (his report, 2026-08-26 — the same repair the
                // placed plates received on 2026-08-25). The capture is released
                // before a drag begins and on the release either way. No ClickCount
                // gate: a second quick click appends a second copy instead of being
                // swallowed as a double-click.
                plate.CaptureMouse();
            };
            plate.MouseMove += (_, e) =>
            {
                if (e.LeftButton != MouseButtonState.Pressed || _cellularDragStart is not { } start) return;
                var now = e.GetPosition(this);
                if (Math.Abs(now.X - start.X) < 6 && Math.Abs(now.Y - start.Y) < 6) return;
                _cellularDragStart = null;
                plate.ReleaseMouseCapture();
                DragDrop.DoDragDrop(plate, new DataObject(PaletteDragFormat, cell.Name), DragDropEffects.Copy);
            };
            plate.MouseLeftButtonUp += (_, _) =>
            {
                plate.ReleaseMouseCapture();
                if (_cellularDragStart == null) return;
                _cellularDragStart = null;
                InsertCell(Place(cell), _cellularLine.Count);
            };

            return plate;
        }

        private const string PaletteDragFormat = "ZylafaunRhythmCellName";
        private const string PlacedDragFormat = "ZylafaunPlacedCellIndex";

        private Point? _cellularDragStart;

        /// <summary>Puts a cell into the line at <paramref name="index"/> and redraws.</summary>
        private void InsertCell(PlacedCell placed, int index)
        {
            index = Math.Clamp(index, 0, _cellularLine.Count);
            RecordCellularEdit();
            _cellularLine.Insert(index, placed);
            OnCellularLineEdited();
        }

        /// <summary>
        /// Everything that follows an edit of the line: a changed line is no longer a
        /// completed rhythm, the selection is dropped (its index may no longer name the
        /// same plate), the plates are rebuilt, the display lane and the readouts are
        /// written, and the lane is told an unsaved rhythm now stands.
        /// </summary>
        private void OnCellularLineEdited()
        {
            _cellularCompleted = false;
            _cellularExtendLastEvent = null;
            _selectedPlacedIndex = null;
            RebuildCellLinePlates();
            RefreshCellularRhythm();
            if (_cellularLine.Count > 0)
                MarkRhythmCreated();
        }

        /// <summary>
        /// Rebuilds the cell line's plates from <see cref="_cellularLine"/>. Each plate
        /// draws its cell in the accent colors the meter gives it where it now stands, so
        /// moving a plate visibly recolors it (his order 2026-08-26, D230 third amendment
        /// — the first amendment's white applies to the palette only). With NO meter
        /// chosen there are no accents yet, so the plates pass no levels and draw white
        /// like the palette — never the level-1 purple (his order, same day: "white
        /// before ... the meter is applied. The purple's hard to read").
        /// </summary>
        private void RebuildCellLinePlates()
        {
            CellLinePanel.Children.Clear();
            var levelsPerCell = _signature is null ? null : CellularAccentLevels();
            for (int i = 0; i < _cellularLine.Count; i++)
                CellLinePanel.Children.Add(BuildPlacedPlate(i, levelsPerCell?[i]));

            CellularCompleteButton.IsEnabled = _cellularLine.Count > 0;
        }

        /// <summary>The plate the user has selected on the cell line, if any; the Delete
        /// key removes it. Cleared whenever the line is edited, because indices shift.</summary>
        private int? _selectedPlacedIndex;

        /// <summary>The outline of the selected plate; every other plate stays passive.</summary>
        private static readonly Brush PlacedSelectedOutline = RhythmGlyphs.Frozen("#FF02D1D4");
        private static readonly Brush PlacedPassiveOutline = RhythmGlyphs.Frozen("#FF5A5A5A");

        /// <summary>
        /// One plate on the line, in the palette plate's form (his order 2026-08-24):
        /// the cell's notes on the line with its name under them — except extended at
        /// the left, where a drop list of the fraction pictures (Resources\Fraction_*.svg)
        /// stands at the far-left end of the rhythm and says what one of this cell's
        /// length units is worth. Clicking the plate selects it (clicking again
        /// deselects); the Delete key removes the selected plate.
        /// </summary>
        private Border BuildPlacedPlate(int index, IReadOnlyList<int>? levels)
        {
            var placed = _cellularLine[index];

            var strip = new RhythmCellStrip();
            strip.Show(placed.Cell, placed.UnitDenominator, levels);

            var unitList = new DropList
            {
                Width = 18,
                // The drop list stands at the plate's top-left corner, just inside the
                // plate's outline rectangle (his order 2026-08-26, nudged 1px down and
                // right the same day): -2 backs out the plate's 2px padding on each
                // axis, leaving the 1px border visible. 4px stays between the drop
                // list and the notes (his order 2026-08-25).
                Margin = new Thickness(-2, -2, 4, 0),
                VerticalAlignment = VerticalAlignment.Top,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                ItemTemplate = FractionItemTemplate(),
                ToolTip = "What one of this cell's length units is worth."
            };
            foreach (int denominator in CellUnitDenominators)
                unitList.Items.Add(denominator);
            unitList.SelectedItem = placed.UnitDenominator;
            unitList.SelectedItemChanged += (_, _) =>
            {
                if (unitList.SelectedItem is not int pick || pick == placed.UnitDenominator) return;
                RecordCellularEdit();
                placed.UnitDenominator = pick;
                // Deferred: the edit rebuilds every plate, and this drop list must not
                // be torn out of the tree while its own pick is still being processed.
                Dispatcher.BeginInvoke(new Action(OnCellularLineEdited));
            };

            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(unitList);
            row.Children.Add(strip);

            var stack = new StackPanel();
            stack.Children.Add(row);

            // As on the palette plate: a tuplet-bearing cell shows the tuplet brace
            // where the name text would stand, and no text (his order 2026-08-26).
            if (!placed.Cell.HasTuplet)
            {
                stack.Children.Add(new TextBlock
                {
                    Text = placed.Cell.Name.Replace("Rhythmic Mode", "R.M."),
                    FontSize = 10,
                    Foreground = new SolidColorBrush(Color.FromRgb(0xBB, 0xBB, 0xBB)),
                    TextWrapping = TextWrapping.NoWrap,
                    Margin = new Thickness(4, 0, 4, 2),
                    // Centered under the plate, matching the palette plate (his order
                    // 2026-08-25, D230 second amendment).
                    HorizontalAlignment = HorizontalAlignment.Center
                });
            }

            var plate = new Border
            {
                BorderBrush = _selectedPlacedIndex == index ? PlacedSelectedOutline : PlacedPassiveOutline,
                BorderThickness = new Thickness(1),
                Background = Brushes.Black,
                Margin = new Thickness(0, 0, 4, 0),
                Padding = new Thickness(2),
                // The finger pointer says "this plate takes clicks" (D243); the
                // left-right arrow appears only once a drag is under way.
                Cursor = Cursors.Hand,
                Child = stack,
                Tag = index,
                AllowDrop = true,
                // The plate keeps the palette plate's height (his order 2026-08-25):
                // without this it stretches to the cell line's MinHeight.
                VerticalAlignment = VerticalAlignment.Center
            };
            Help.HelpCard.SetTitle(plate, placed.Cell.Name);
            Help.HelpCard.SetText(plate,
                $"The {placed.Cell.Name} cell placed on the cell line: event lengths {placed.Cell.DescribeLengths()}, " +
                "drawn in the accent colors the meter gives the positions it stands on. " +
                "The fraction drop list at its top-left corner, sitting on the plate's outline, says what one of this cell's length units is worth as a note value; it belongs to this plate only." +
                "\n\nHold the mouse button on the plate and the pointer becomes the left-right arrow: the plate can then " +
                "be dragged along the line to another position. Carry it to a boundary between two plates (or to either " +
                "end of the line) — the boundary widens to accept it and the pointer shows the drop marker; releasing " +
                "anywhere else drops nothing. Where it lands, its accents are recomputed and recolored, and the display " +
                "lane at the top of the window shows the change. " +
                "Click the plate to select it — its outline lights, and on the display lane at the top of the window " +
                "the notes this cell put there light in their own accent colors, so it is plain which part of the line " +
                "the cell is. The Delete key then removes this plate only; " +
                "a cell placed twice keeps its other plate. Clicking a selected plate deselects it and takes that " +
                "lighting away. While Play is running the sounding strikes hold the lane's lighting, and the " +
                "selected cell's returns when the run ends.");

            plate.PreviewMouseLeftButtonDown += (_, e) =>
            {
                if (e.OriginalSource is DependencyObject source && IsInsideControl(source))
                    return;   // the fraction drop list takes its own clicks
                _cellularDragStart = e.GetPosition(this);
                // Click-and-HOLD begins the drag even without movement (D243): the
                // left-right arrow appears when this timer fires.
                StartPlacedHoldTimer(plate, index);
                // Capture, so the move events that cross the plate's edge before the
                // drag threshold is reached still arrive. Without it, a press near an
                // edge — the name row, the padding — slid off the plate and the drag
                // never started: only the note strip's middle worked as a grip
                // (his report, 2026-08-25). The capture is released before the drag
                // begins and on the release either way.
                plate.CaptureMouse();
            };
            plate.PreviewMouseMove += (_, e) =>
            {
                if (e.LeftButton != MouseButtonState.Pressed || _cellularDragStart is not { } start) return;
                var now = e.GetPosition(this);
                if (Math.Abs(now.X - start.X) < 6 && Math.Abs(now.Y - start.Y) < 6) return;
                _cellularDragStart = null;
                StopPlacedHoldTimer();
                plate.ReleaseMouseCapture();
                BeginPlacedDrag(plate, index);
            };
            plate.PreviewMouseLeftButtonUp += (_, e) =>
            {
                // A release with the drag start still pending is a plain click: no drag
                // began (neither movement nor the hold), so it toggles selection.
                StopPlacedHoldTimer();
                plate.ReleaseMouseCapture();
                if (_cellularDragStart == null) return;
                _cellularDragStart = null;
                if (e.OriginalSource is DependencyObject source && IsInsideControl(source))
                    return;
                _selectedPlacedIndex = _selectedPlacedIndex == index ? null : index;
                RepaintPlacedSelection();
            };

            return plate;
        }

        /// <summary>Milliseconds a still press holds before it becomes a drag (D243). Knob candidate.</summary>
        private const int PlacedHoldMilliseconds = 350;

        private System.Windows.Threading.DispatcherTimer? _placedHoldTimer;

        private void StartPlacedHoldTimer(Border plate, int index)
        {
            StopPlacedHoldTimer();
            _placedHoldTimer = new System.Windows.Threading.DispatcherTimer
            {
                Interval = System.TimeSpan.FromMilliseconds(PlacedHoldMilliseconds)
            };
            _placedHoldTimer.Tick += (_, _) =>
            {
                StopPlacedHoldTimer();
                if (_cellularDragStart == null || Mouse.LeftButton != MouseButtonState.Pressed) return;
                _cellularDragStart = null;
                plate.ReleaseMouseCapture();
                BeginPlacedDrag(plate, index);
            };
            _placedHoldTimer.Start();
        }

        private void StopPlacedHoldTimer()
        {
            _placedHoldTimer?.Stop();
            _placedHoldTimer = null;
        }

        /// <summary>
        /// Runs the reorder drag of one placed plate (D243). While the drag is over a
        /// seam the standard drop marker shows (the accept state); everywhere else the
        /// pointer is the left-right arrow, saying a drag is under way but nothing
        /// would be dropped here. However the drag ends, no seam is left standing open.
        /// </summary>
        private void BeginPlacedDrag(Border plate, int index)
        {
            plate.GiveFeedback += OnPlacedDragFeedback;
            try
            {
                DragDrop.DoDragDrop(plate, new DataObject(PlacedDragFormat, index), DragDropEffects.Move);
            }
            finally
            {
                plate.GiveFeedback -= OnPlacedDragFeedback;
                SetActiveSeam(null);
            }
        }

        private void OnPlacedDragFeedback(object? sender, GiveFeedbackEventArgs e)
        {
            if ((e.Effects & (DragDropEffects.Move | DragDropEffects.Copy)) != 0)
            {
                e.UseDefaultCursors = true;   // at a seam: the standard accept-drop marker
            }
            else
            {
                e.UseDefaultCursors = false;  // everywhere else: the left-right arrow
                Mouse.SetCursor(Cursors.SizeWE);
            }
            e.Handled = true;
        }

        /// <summary>
        /// Recolors every plate outline on the cell line from the selection, and lights
        /// the selected cell's own notes on the display lane at the top of the window.
        /// </summary>
        private void RepaintPlacedSelection()
        {
            foreach (var child in CellLinePanel.Children)
                if (child is Border plate && plate.Tag is int i)
                    plate.BorderBrush = _selectedPlacedIndex == i ? PlacedSelectedOutline : PlacedPassiveOutline;

            LightSelectedCellOnDisplayLane();
        }

        /// <summary>
        /// Lights, on the display lane, the heads of the events the SELECTED placed cell
        /// put there — each in its own accent-level color, the same halo a strike takes
        /// while it sounds (his order 2026-08-28: clicking a cell in the cell line
        /// highlights that cell's notes in the display at the top, in the cell's own
        /// highlighting). Nothing selected takes the lighting away.
        /// <para>
        /// A run owns the lane's lighting while it plays: with strikes lit, this stands
        /// aside and is put back the moment the run's last strike goes out.
        /// </para>
        /// </summary>
        private void LightSelectedCellOnDisplayLane()
        {
            if (_litStrikes.Count > 0) return;

            var starts = SelectedCellAttackStarts();
            if (starts.Count == 0)
            {
                GeneratorLane.ClearLit();
                return;
            }

            GeneratorLane.LightAttacks(starts);
        }

        /// <summary>
        /// Where the selected placed cell's events start, in the display lane's own
        /// chronon positions. Empty when the Cellular panel is not the open one, when
        /// no plate is selected, or when there is no meter to build the line from.
        /// <para>
        /// The line's attacks are built cell by cell in line order, so one cell's events
        /// are the run of attacks that follows the events of every cell before it; the
        /// reduction to the display lattice keeps that order and count.
        /// </para>
        /// </summary>
        private HashSet<ulong> SelectedCellAttackStarts()
        {
            var starts = new HashSet<ulong>();

            if (_openPanel != InputPanel.Cellular) return starts;
            if (_selectedPlacedIndex is not int selected) return starts;
            if (selected < 0 || selected >= _cellularLine.Count) return starts;
            if (_signature is not { } signature || _lanePositionChronons == 0) return starts;

            var (attacks, totalChronons) = BuildCellularAttacks();
            if (attacks.Count == 0) return starts;

            var (reduced, _, _) = ReduceCellularAttacks(attacks, totalChronons, signature);

            int first = 0;
            for (int i = 0; i < selected; i++)
                first += _cellularLine[i].Cell.Events.Length;
            int count = _cellularLine[selected].Cell.Events.Length;

            for (int i = first; i < first + count && i < reduced.Count; i++)
                starts.Add((ulong)reduced[i].Position * _lanePositionChronons);

            return starts;
        }

        /// <summary>
        /// The panel keys. On the Cellular Rhythms panel: Delete removes the selected
        /// plate (his ruling 2026-08-24, replacing the plate's ✕ button), Ctrl+Z undoes
        /// the last edit of the line and Ctrl+Shift+Z redoes it (his order 2026-08-26).
        /// On the Keypad Notation Entry panel: Delete removes the box-selected events of
        /// the rhythm map and Esc abandons a drag or drops the selection (D268). Each set
        /// acts only while its own panel is open, and none while a text box holds focus.
        /// </summary>
        private void OnRhythmStudioPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (Keyboard.FocusedElement is TextBoxBase) return;

            if (_openPanel == InputPanel.Keypad)
            {
                if (e.Key == Key.Delete)
                {
                    DeleteSelectedStripEvents();
                    e.Handled = true;
                }
                else if (e.Key == Key.Escape && (EntryBars.IsDragInProgress || EntryBars.HasSelection))
                {
                    // Only when there is something to abandon: Esc otherwise keeps its
                    // standing meaning for the window.
                    EntryBars.CancelDrag();
                    EntryBars.ClearSelection();
                    e.Handled = true;
                }
                return;
            }

            if (CellularContent.Visibility != Visibility.Visible) return;

            if (e.Key == Key.Delete)
            {
                if (_selectedPlacedIndex is not int index || index < 0 || index >= _cellularLine.Count) return;
                RecordCellularEdit();
                _cellularLine.RemoveAt(index);
                OnCellularLineEdited();
                e.Handled = true;
            }
            else if (e.Key == Key.Z && Keyboard.Modifiers == ModifierKeys.Control)
            {
                UndoCellularEdit();
                e.Handled = true;
            }
            else if (e.Key == Key.Z && Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift))
            {
                RedoCellularEdit();
                e.Handled = true;
            }
        }

        /// <summary>
        /// The item template for the fraction drop list: one fraction picture per unit
        /// value, drawn from Resources\Fraction_1_&lt;denominator&gt;.svg.
        /// </summary>
        private static DataTemplate FractionItemTemplate()
        {
            var image = new FrameworkElementFactory(typeof(SharpVectors.Converters.SvgViewbox));
            image.SetValue(HeightProperty, 16.0);
            image.SetBinding(SharpVectors.Converters.SvgViewbox.SourceProperty,
                new System.Windows.Data.Binding(".") { Converter = FractionUriConverter.Instance });
            return new DataTemplate { VisualTree = image };
        }

        /// <summary>Denominator (2, 4, 8, 16) to its fraction picture's pack URI.</summary>
        private sealed class FractionUriConverter : System.Windows.Data.IValueConverter
        {
            public static readonly FractionUriConverter Instance = new();

            public object? Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) =>
                value is int denominator
                    ? new Uri($"pack://application:,,,/Zylafaun;component/Resources/Fraction_1_{denominator}.svg")
                    : null;

            public object? ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) =>
                throw new NotSupportedException();
        }

        /// <summary>
        /// Whether the clicked element is the unit list or the remove button rather than
        /// the plate. The unit list's OPEN list lives in a popup, whose visual tree tops
        /// out at the popup root without ever reaching the DropList below it — so a click
        /// on an entry is known by the entry itself, and a click on the open list's frame
        /// by the element whose logical parent is the popup. Without those two cases the
        /// plate took a pick for its own click and stole the mouse capture, which closed
        /// the list before the entry could select (his report, 2026-08-26).
        /// </summary>
        private static bool IsInsideControl(DependencyObject source)
        {
            for (var node = source; node != null; node = VisualTreeHelper.GetParent(node))
            {
                if (node is ButtonBase or ComboBox or ComboBoxItem)
                    return true;
                if (node is FrameworkElement { Parent: Popup })
                    return true;
            }
            return false;
        }

        /// <summary>
        /// A drop lands only at a SEAM — a boundary between two plates, or either end
        /// of the line (D243, replacing drop-anywhere: "you can only drop it when it
        /// appears you're dropping it into another cell" was the defect). While the
        /// drag stands near a seam, that seam widens and the accept marker shows;
        /// over the body of a plate nothing accepts.
        /// </summary>
        private void OnCellLineDragOver(object sender, DragEventArgs e)
        {
            bool known = e.Data.GetDataPresent(PaletteDragFormat) || e.Data.GetDataPresent(PlacedDragFormat);
            if (!known)
            {
                e.Effects = DragDropEffects.None;
                e.Handled = true;
                return;
            }

            int? seam = SeamAt(e.GetPosition(CellLinePanel).X);
            SetActiveSeam(seam);
            e.Effects = seam == null
                ? DragDropEffects.None
                : e.Data.GetDataPresent(PaletteDragFormat) ? DragDropEffects.Copy : DragDropEffects.Move;
            e.Handled = true;
        }

        private void OnCellLineDragLeave(object sender, DragEventArgs e) => SetActiveSeam(null);

        /// <summary>
        /// A drop on the cell line, honored only at the active seam (D243). A cell
        /// dragged from the palette is inserted at the seam; a plate dragged from the
        /// line moves there. A release anywhere else changes nothing.
        /// </summary>
        private void OnCellLineDrop(object sender, DragEventArgs e)
        {
            int? seam = _activeSeam ?? SeamAt(e.GetPosition(CellLinePanel).X);
            SetActiveSeam(null);
            if (seam is not int target) return;

            if (e.Data.GetDataPresent(PaletteDragFormat)
                && e.Data.GetData(PaletteDragFormat) is string cellName
                && SystemRhythmCells.ByName(cellName) is { } cell)
            {
                InsertCell(Place(cell), target);
                e.Handled = true;
                return;
            }

            if (e.Data.GetDataPresent(PlacedDragFormat)
                && e.Data.GetData(PlacedDragFormat) is int from
                && from >= 0 && from < _cellularLine.Count)
            {
                var moved = _cellularLine[from];
                RecordCellularEdit();
                _cellularLine.RemoveAt(from);
                if (target > from) target--;
                _cellularLine.Insert(Math.Clamp(target, 0, _cellularLine.Count), moved);
                OnCellularLineEdited();
                e.Handled = true;
            }
        }

        /// <summary>How far, in pixels, either side of a plate boundary still counts as that seam.</summary>
        private const double SeamReach = 14;

        /// <summary>Extra width the active seam opens by, so the line visibly makes room.</summary>
        private const double SeamOpenWidth = 22;

        /// <summary>The seam now widened to accept a drop, as an insertion index (0 =
        /// before the first plate, count = after the last); null = none.</summary>
        private int? _activeSeam;

        /// <summary>
        /// The seam the pointer stands at, or null when it stands over the body of a
        /// plate. Seam i means "insert before plate i"; seam count means "after the
        /// last". An empty line is all seam 0. Positions are measured from the live
        /// layout, so a seam already widened keeps catching the pointer across its
        /// whole opened gap.
        /// </summary>
        private int? SeamAt(double x)
        {
            var edges = new List<(double Left, double Right)>(CellLinePanel.Children.Count);
            foreach (var child in CellLinePanel.Children)
            {
                if (child is not FrameworkElement plate) continue;
                double left = plate.TranslatePoint(new Point(0, 0), CellLinePanel).X;
                edges.Add((left, left + plate.ActualWidth));
            }
            if (edges.Count == 0) return 0;

            // The seam already standing open is tested FIRST, against its whole
            // widened gap: while the pointer stays anywhere inside it, no other
            // answer is considered. Order matters for stability — the widening
            // moves every plate to its right, and the decision must never flip
            // because of the very gap it opened.
            if (_activeSeam is int a && InSeamZone(a, x, edges)) return a;

            if (x <= edges[0].Left + SeamReach) return 0;
            if (x >= edges[^1].Right - SeamReach) return edges.Count;
            for (int i = 1; i < edges.Count; i++)
                if (InSeamZone(i, x, edges))
                    return i;
            return null;
        }

        /// <summary>Whether <paramref name="x"/> stands in seam <paramref name="i"/>'s
        /// zone — its plate boundary, or its opened gap, plus <see cref="SeamReach"/>
        /// on each side.</summary>
        private static bool InSeamZone(int i, double x, List<(double Left, double Right)> edges)
        {
            if (i <= 0) return x <= edges[0].Left + SeamReach;
            if (i >= edges.Count) return x >= edges[^1].Right - SeamReach;
            return x >= edges[i - 1].Right - SeamReach && x <= edges[i].Left + SeamReach;
        }

        /// <summary>
        /// Widens <paramref name="seam"/> and closes every other one, by the plates'
        /// margins: the plate after an interior seam takes the opening as left margin;
        /// the end seam opens as the last plate's right margin. Passing null restores
        /// every margin. The rebuilt plates (any line edit) start with no seam open.
        /// </summary>
        private void SetActiveSeam(int? seam)
        {
            if (_activeSeam == seam) return;
            _activeSeam = seam;

            int count = CellLinePanel.Children.Count;
            for (int i = 0; i < count; i++)
            {
                if (CellLinePanel.Children[i] is not Border plate) continue;
                double left = seam == i ? SeamOpenWidth : 0;
                double right = seam == count && i == count - 1 ? SeamOpenWidth + 4 : 4;
                plate.Margin = new Thickness(left, 0, right, 0);
            }

            // Re-arrange NOW. Without this, the drag-over events that arrive between
            // the margin change and the next layout pass read the plates' OLD
            // positions, judge the pointer to be past the seam, close it, read the
            // restored positions, open it again — the rapid open-and-close he saw
            // on 2026-08-25 entering a seam from the right.
            CellLinePanel.UpdateLayout();
        }

        // ── The rhythm the line comes to ──
        //
        // All of it runs on chronons (ISS-197 step 2, 2026-08-26): the old private
        // 64th-note lattice (CellularTicksPerWhole) is retired — it could not divide
        // by 3, which is what blocked the triplet cells. Chronon positions reduce to
        // an exact integer lattice only at the display/play boundary, by their
        // greatest common divisor with the measure.

        /// <summary>
        /// One event's chronons under this placement: the authored chronons re-valued
        /// by the ratio of the authored unit to the plate's chosen unit (D213 point 6).
        /// Both units are powers of two, so the scaling is exact.
        /// </summary>
        private static ulong PlacedEventChronons(PlacedCell placed, ulong authoredChronons) =>
            authoredChronons * (ulong)Math.Max(1, placed.Cell.AuthoredUnitDenominator)
                             / (ulong)Math.Max(1, placed.UnitDenominator);

        /// <summary>The whole placed cell's chronons under its unit choice.</summary>
        private static ulong PlacedTotalChronons(PlacedCell placed) =>
            PlacedEventChronons(placed, placed.Cell.TotalChronons);

        /// <summary>Chronons in one measure of the chosen meter.</summary>
        private static ulong MeasureChronons(TimeSignature signature) =>
            (ulong)Math.Max(1, signature.BeatsPerMeasure)
            * (ChrononTime.CHRONONS_PER_WHOLE_NOTE / (ulong)Math.Max(1, signature.BeatUnit));

        private static ulong GreatestCommonDivisor(ulong a, ulong b)
        {
            while (b != 0) (a, b) = (b, a % b);
            return a;
        }

        /// <summary>
        /// Every attack the line comes to, as (chronon, accent level) pairs, and the
        /// line's whole length in chronons. Accents are NOT the cells' — cells carry
        /// none — they are the meter's, read at the position each attack has landed on
        /// (D213 point 5).
        /// </summary>
        private (List<(ulong Chronon, int Level)> Attacks, ulong TotalChronons) BuildCellularAttacks()
        {
            var attacks = new List<(ulong, int)>();
            ulong position = 0;
            if (_signature is not { } signature || _fillPattern.Length == 0)
                return (attacks, 0);

            ulong measureChronons = MeasureChronons(signature);
            foreach (var placed in _cellularLine)
            {
                foreach (var cellEvent in placed.Cell.Events)
                {
                    attacks.Add((position, MetricLevelAt(position, measureChronons)));
                    position += PlacedEventChronons(placed, cellEvent.Chronons);
                }
            }
            return (attacks, position);
        }

        /// <summary>
        /// The accent level the meter gives at a chronon position: the meter's own
        /// accent map, read at the matching position of the measure it falls in. An
        /// attack never comes out silent, so a position the meter leaves at level 0
        /// still sounds at level 1.
        /// </summary>
        private int MetricLevelAt(ulong chronon, ulong measureChronons)
        {
            if (_fillPattern.Length == 0 || measureChronons == 0) return 1;
            ulong within = chronon % measureChronons;
            int index = (int)(within * (ulong)_fillPattern.Length / measureChronons);
            index = Math.Clamp(index, 0, _fillPattern.Length - 1);
            return Math.Max(1, _fillPattern[index]);
        }

        /// <summary>The accent levels of each placed cell's own events, for drawing its plate.</summary>
        private List<IReadOnlyList<int>> CellularAccentLevels()
        {
            var perCell = new List<IReadOnlyList<int>>();
            ulong position = 0;
            ulong measureChronons = _signature is { } signature ? MeasureChronons(signature) : 0;

            foreach (var placed in _cellularLine)
            {
                var levels = new List<int>();
                foreach (var cellEvent in placed.Cell.Events)
                {
                    levels.Add(measureChronons > 0 ? MetricLevelAt(position, measureChronons) : 1);
                    position += PlacedEventChronons(placed, cellEvent.Chronons);
                }
                perCell.Add(levels);
            }
            return perCell;
        }

        /// <summary>Bars the line runs to — built, never chosen (D213 second amendment).</summary>
        private int CellularBarCount(ulong totalChronons)
        {
            if (_signature is not { } signature || totalChronons == 0) return 0;
            ulong measureChronons = MeasureChronons(signature);
            return (int)Math.Max(1, (totalChronons + measureChronons - 1) / measureChronons);
        }

        /// <summary>
        /// Reduces the line's chronon attacks to the coarsest exact integer lattice —
        /// the greatest common divisor of the measure and every attack — for the
        /// display lane and the saved asset, which work on an integer grid. Returns
        /// the attacks as lattice positions, the lattice's resolution per measure,
        /// and one lattice step's chronons.
        /// </summary>
        private (List<(int Position, int Level)> Attacks, int Resolution, ulong StepChronons)
            ReduceCellularAttacks(
                List<(ulong Chronon, int Level)> attacks, ulong totalChronons, TimeSignature signature)
        {
            // The total is in the divisor too, so the line's END — and with it the
            // last event's length, the rest-closure of an unfinished bar — stays on
            // the lattice.
            ulong step = GreatestCommonDivisor(MeasureChronons(signature), totalChronons);
            foreach (var (chronon, _) in attacks)
                step = GreatestCommonDivisor(step, chronon);
            var reduced = new List<(int, int)>(attacks.Count);
            foreach (var (chronon, level) in attacks)
                reduced.Add(((int)(chronon / step), level));
            int resolution = (int)(MeasureChronons(signature) / step);
            return (reduced, resolution, step);
        }

        /// <summary>
        /// Writes the Bars readout, the status line, and the rhythm the line comes to onto
        /// the display lane and into Play. Runs after every edit and when the panel opens.
        /// </summary>
        private void RefreshCellularRhythm()
        {
            var (attacks, totalChronons) = BuildCellularAttacks();

            if (_openPanel != InputPanel.Cellular) return;

            int bars = CellularBarCount(totalChronons);
            ShowProducedMeterAndBars(Array.Empty<TimeSignature>(), bars);
            if (_signature is { } shownSignature)
                MeterReadoutText.Text = shownSignature.ToString();

            CellularStatusText.Text = _cellularLine.Count == 0
                ? string.Empty
                : _signature == null
                    ? "Choose a meter — a cell's accents come from it."
                    : $"{_cellularLine.Count} cell{(_cellularLine.Count == 1 ? "" : "s")}, " +
                      $"{attacks.Count} attack{(attacks.Count == 1 ? "" : "s")}, {bars} bar{(bars == 1 ? "" : "s")}" +
                      (_cellularCompleted ? ", entered as completed." : ".");

            _resultantOnsets.Clear();
            if (_signature is { } signature && attacks.Count > 0)
            {
                var (reduced, resolution, _) = ReduceCellularAttacks(attacks, totalChronons, signature);
                _beatsPerGridStep = signature.BeatsPerMeasure / (double)resolution;
                foreach (var (position, level) in reduced)
                    _resultantOnsets.Add((position, LevelVelocity(level)));

                ShowRhythmOnDisplayLane(signature, bars, resolution, _resultantOnsets);
            }
            else
            {
                GeneratorLane.Clear();
            }

            // The render rebuilt the lane's head anchors, so the selected cell's
            // lighting is put back on the heads as they now stand.
            LightSelectedCellOnDisplayLane();
            ShowPlayState();
        }

        /// <summary>
        /// ⎆ — enters the line as completed (D216). When the last cell does not finish its
        /// bar the user is asked which of the two ways to close it he wants, and nothing is
        /// completed until he answers (D213 second amendment).
        /// </summary>
        private void OnCellularCompleteClick(object sender, RoutedEventArgs e)
        {
            if (_cellularLine.Count == 0) return;

            if (_signature == null)
            {
                MessageBoxLite.Show(
                    "Choose a meter first — a cell carries no accents of its own, and its accents come from the meter and from where in the measure it falls.",
                    "Meter Required", this);
                return;
            }

            var (_, totalChronons) = BuildCellularAttacks();
            ulong measureChronons = MeasureChronons(_signature.Value);
            ulong remainder = totalChronons % measureChronons;

            if (remainder != 0)
            {
                int choice = MessageBoxLite.ShowChoices(
                    "The last cell does not finish its bar. Which way should it be closed?",
                    "Complete the Bar",
                    this,
                    new[] { "Extend the last event to fill the bar", "Follow the last event with a rest" });

                if (choice < 0) return;   // dismissed without answering: nothing is completed
                RecordCellularEdit();
                _cellularExtendLastEvent = choice == 0;
            }
            else
            {
                RecordCellularEdit();
                _cellularExtendLastEvent = null;
            }

            _cellularCompleted = true;
            RefreshCellularRhythm();
            TraceLogger.LogInspectorEvent("RhythmStudio",
                $"Cellular rhythm entered as completed: {_cellularLine.Count} cells, " +
                $"{CellularBarCount(totalChronons)} bars" +
                (remainder == 0 ? ", the last bar already full."
                 : _cellularExtendLastEvent == true ? ", last event extended to fill the bar."
                 : ", a rest completing the bar."));
        }

        /// <summary>
        /// Saves the line as a rhythm asset on the coarsest exact lattice its chronon
        /// positions reduce to (a triplet line reduces to a lattice divisible by 3),
        /// the bar count grown to hold the whole line. Does nothing while the line is
        /// empty or no meter has been chosen. The rhythm need not have been entered as
        /// completed; ⎆ settles how an unfinished last bar is closed, and with a full
        /// last bar there is nothing to settle.
        /// </summary>
        private bool SaveCellularRhythm()
        {
            if (_signature is not { } signature || _cellularLine.Count == 0) return false;

            var (chrononAttacks, totalChronons) = BuildCellularAttacks();
            if (chrononAttacks.Count == 0) return false;

            var (attacks, resolution, stepChronons) =
                ReduceCellularAttacks(chrononAttacks, totalChronons, signature);
            int barCount = CellularBarCount(totalChronons);

            var levels = new int[barCount * resolution];
            var durations = new int?[levels.Length];
            foreach (var (position, level) in attacks)
                if (position < levels.Length)
                    levels[position] = Math.Clamp(level, 1, 8);

            // Closing an unfinished last bar (D213 second amendment). Extending the last
            // event is the asset's own default — an attack with no written duration lasts to
            // the end of the strip — so only the rest needs saying: the last attack is given
            // its own written length, and the remainder of the bar is silence.
            ulong remainder = totalChronons % MeasureChronons(signature);
            if (remainder != 0 && _cellularExtendLastEvent == false)
            {
                var last = _cellularLine[^1];
                int lastPosition = attacks[^1].Position;
                ulong lastChronons = PlacedEventChronons(last, last.Cell.Events[^1].Chronons);
                if (lastPosition < durations.Length)
                    durations[lastPosition] = Math.Max(1, (int)(lastChronons / stepChronons));
            }

            string name = RhythmNameBox.Text.Trim();
            if (name.Length == 0) name = GenerateAutoName();

            var asset = RhythmAsset.FromLevelGrid(
                name, signature, barCount, resolution, levels,
                _selectedMeter?.Id, _selectedMeter?.Label, DateTime.UtcNow, durations);
            if (!RegisterRhythmAsset(asset))
                return false;

            RhythmNameBox.Text = asset.ResourceNameId;
            TraceLogger.LogInspectorEvent("RhythmStudio",
                $"Saved cellular rhythm '{asset.ResourceNameId}' " +
                $"({string.Join(" + ", _cellularLine.Select(p => p.Cell.Name))}, {barCount} bar{(barCount == 1 ? "" : "s")})");
            return true;
        }

        /// <summary>Empties the cell line — part of Clear (∅).</summary>
        private void ClearCellularLine()
        {
            // A clear of a standing line is an edit like any other: Ctrl+Z brings the
            // line back. An already-empty line records nothing.
            if (_cellularLine.Count > 0 || _cellularCompleted)
                RecordCellularEdit();
            _cellularLine.Clear();
            _cellularCompleted = false;
            _cellularExtendLastEvent = null;
            CellLinePanel.Children.Clear();
            CellularStatusText.Text = string.Empty;
            CellularCompleteButton.IsEnabled = false;
        }
    }
}
