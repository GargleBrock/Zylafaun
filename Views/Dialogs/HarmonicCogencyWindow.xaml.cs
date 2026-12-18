using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using SonoritySequence;
using Zylafaun.Models;
using Zylafaun.Services.Analysis.Cogency;
using Zylafaun.ViewModels;

namespace Zylafaun.Views.Dialogs
{
    /// <summary>
    /// The C91 Harmonic Flow Analysis window: the harmonic-flow measures of ONE composition,
    /// computed by <see cref="HarmonicCogencyService"/> against the shipped
    /// corpus-trained tables and shown as named step curves over the composition
    /// (<see cref="Controls.CogencyPlotControl"/>), with a fixed-row value column
    /// filled for the event under the pointer. Mode and final are explicit picks
    /// (the ruling's limitation: nothing is measured until both are picked);
    /// picking either measures at once, and Remeasure re-runs the same picks
    /// after the composition has been edited. One solo button per curve;
    /// no combined-total series exists until he rules one. The readout's row
    /// wording and the two generated help cards draw on the same table the
    /// Annotations tab uses (<see cref="Views.EventPropertiesDialog.AnalysisRowDescription"/>),
    /// so the words cannot drift apart.
    /// </summary>
    public partial class HarmonicCogencyWindow : DialogLiteWindow
    {
        /// <summary>The plot's series, in its drawing order — toggle row order too.</summary>
        static readonly string[] SeriesNames =
        {
            "Prospect", "Retrospect", "Revelation", "Piece so far", "Authority", "Root strength",
        };

        /// <summary>The value column's rows, fixed in this order for every event —
        /// "—" where a value does not exist — so values hold their positions.</summary>
        static readonly string[] ReadoutLabels =
        {
            "Bar", "Root", "Degree", "Authority", "Hindemith", "Dissonance release",
            "Dissonant capture", "Prospect", "Retrospect", "Revelation", "Piece so far",
            "Events to close",
        };

        static readonly int ReadoutLabelWidth = ReadoutLabels.Max(l => l.Length);

        /// <summary>The untransposed final of each mode the tables name — the
        /// anomalous-final remark's reference points (his word 2026-09-07: a
        /// final other than the conventional one is not always obvious and is
        /// to be stated). "unclassified" and "unknown" have no conventional
        /// final and get no remark. One table, the service's, shared with the
        /// corpus tool's composition titles.</summary>
        static System.Collections.Generic.IReadOnlyDictionary<string, int> UntransposedFinalPc
            => HarmonicCogencyService.UntransposedFinalPc;

        static readonly Brush DimValueBrush = MakeFrozen(Color.FromRgb(0xAA, 0xAA, 0xAA));

        static Brush MakeFrozen(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        private readonly Composition _composition;
        private CogencyMeasurement? _measurement;

        /// <summary>At most one Harmonic Flow Analysis window exists (the D212
        /// mechanism; his word 2026-09-07): constructing a second closes the
        /// first, on screen or parked. The menu handler restores the live one
        /// instead when it already shows the piano roll's composition.</summary>
        protected override bool IsSingleInstance => true;

        /// <summary>The composition this window measures, bound at construction.
        /// The menu handler reads it to tell reuse from replacement.</summary>
        public Composition MeasuredComposition => _composition;

        public HarmonicCogencyWindow(Composition composition)
        {
            _composition = composition ?? throw new ArgumentNullException(nameof(composition));
            InitializeComponent();

            ModeList.ItemsSource = HarmonicCogencyService.KnownModes;
            FinalList.ItemsSource = Enumerable.Range(0, 12).Select(SkeletonBuilder.NameOfPc).ToList();

            // SelectedItemChanged fires only on a user pick, so filling the lists
            // above cannot start a measurement with half the picks missing.
            ModeList.SelectedItemChanged += (_, _) => { UpdateFinalRemark(); MeasureNow(); };
            FinalList.SelectedItemChanged += (_, _) => { UpdateFinalRemark(); MeasureNow(); };

            BuildToggleRow();
            Plot.HoveredEventChanged += (_, index) => OnPointerEvent(index);
            Plot.HoveredBlankChanged += (_, chronon) => OnPointerBlank(chronon);
            Plot.PlaybackEventChanged += (_, index) => ShowEvent(index);
            Plot.ScaleColumnClicked += (_, column) => SoloScaleGroup(column);
            SetGeneratedHelpCards();

            // Mode and final are determined from the composition itself where they can
            // be (his order 2026-09-07): the declared key fields, a stored analysis
            // annotation, or analysis of the notes. Only the undetermined case leaves
            // the picks to the user; either pick stays free to change.
            if (HarmonicCogencyService.DetermineModeAndFinal(composition) is { } determined)
            {
                ModeList.SelectedItem = determined.Mode;
                FinalList.SelectedIndex = determined.FinalPc;
                UpdateFinalRemark();
                MeasureNow();
            }
        }

        protected override void OnHelpRequested()
        {
            Help.HelpService.Show("harmonic-flow-analysis", this);
        }

        // ── Piano-roll sync (C91 fourth amendment, his order 2026-09-07): hovering
        //    an event moves the roll's cursor there and sounds the event's opening
        //    voicing; while the transport runs, the plot's highlight follows the
        //    playhead and the view scrolls the roll's way. Sync engages only while
        //    the roll shows THIS composition on its composition timeline. ──

        private PianoRollView? _roll;

        /// <summary>Wires this window to the piano roll it synchronizes with; the
        /// wiring detaches itself when the window closes. Null wires nothing.</summary>
        internal void AttachRollSync(PianoRollView? roll)
        {
            _roll = roll;
            if (roll is null) return;
            roll.PlaybackFrameChronon += OnRollPlaybackFrame;
            roll.PlaybackRunStateChanged += OnRollRunStateChanged;
            Closed += (_, _) =>
            {
                roll.PlaybackFrameChronon -= OnRollPlaybackFrame;
                roll.PlaybackRunStateChanged -= OnRollRunStateChanged;
                roll.EndVoicingAudition();
            };
        }

        /// <summary>True while the wired roll is showing this window's composition on
        /// the composition timeline — the only state either sync direction acts in.</summary>
        private bool RollShowsThisComposition
            => _roll is { } roll
               && !roll.IsWorkspaceTimelineActive
               && roll.DataContext is PianoRollViewModel vm
               && ReferenceEquals(vm.Composition, _composition);

        /// <summary>The pointer's event: fill the value column, and — transport
        /// stopped — move the roll's cursor to the event and, while the lane's speaker
        /// button is on, sound its opening voicing, the same first sounding voicing the
        /// Hindemith reading is taken from. Off every event, the voicing is silenced;
        /// over a stretch with no event the cursor still moves (<see cref="OnPointerBlank"/>),
        /// off the plot it stays.</summary>
        private void OnPointerEvent(int index)
        {
            ShowEvent(index);

            if (_roll is not { } roll || roll.IsTransportRunning || !RollShowsThisComposition)
                return;

            if (_measurement is null || index < 0 || index >= _measurement.Events.Count)
            {
                roll.EndVoicingAudition();
                return;
            }

            var e = _measurement.Events[index];
            roll.SeekToTicks(e.StartChronon, silenceNotes: false, manual: false);
            if (HoverSoundOn) roll.AuditionVoicingAt(e.StartChronon);
        }

        /// <summary>The pointer over a stretch where no event was measured (C91 fourteenth
        /// amendment, his report 2026-11-02: the roll did not follow the pointer there):
        /// transport stopped, the roll's cursor goes to the bar under the pointer, as it
        /// does over an event. Nothing sounds there and the value column stays empty
        /// (session's choices).</summary>
        private void OnPointerBlank(ulong? chronon)
        {
            if (chronon is not { } c || _roll is not { } roll || roll.IsTransportRunning
                || !RollShowsThisComposition)
                return;
            roll.SeekToTicks(c, silenceNotes: false, manual: false);
        }

        /// <summary>Whether hovering an event sounds its voicing: the lane's speaker
        /// button (C91 twelfth amendment, his order 2026-11-01), OFF each time the
        /// window opens. The cursor follows the pointer either way (session's choice:
        /// his order names the playing alone).</summary>
        private bool HoverSoundOn => SoundToggle.IsChecked == true;

        /// <summary>Turning the speaker off silences a voicing already sounding.</summary>
        private void SoundToggle_Unchecked(object sender, RoutedEventArgs e)
            => _roll?.EndVoicingAudition();

        private void OnRollPlaybackFrame(object? sender, double chronons)
        {
            if (_measurement is null || !RollShowsThisComposition) return;
            Plot.SetPlaybackChronon(chronons);
        }

        private void OnRollRunStateChanged(object? sender, bool running)
        {
            if (running) _roll?.EndVoicingAudition();
            else Plot.SetPlaybackChronon(null);
        }

        private void Remeasure_Click(object sender, RoutedEventArgs e) => MeasureNow();

        /// <summary>The right-edge strip's drag stretches the window sideways only (his
        /// order 2026-10-31; the borderless DialogLite has no edges of its own to drag);
        /// the height stays sized to the content. Never narrower than the opening width,
        /// below which the lane's remark and the button row would be cut off
        /// (session's choice).</summary>
        private void WidthGrip_DragDelta(object sender, System.Windows.Controls.Primitives.DragDeltaEventArgs e)
            => Width = Math.Max(MinWidth, Width + e.HorizontalChange);

        /// <summary>A curve button's state (C91 eighth amendment, his order 2026-10-31).
        /// A click solos the curve until it is clicked again, and any number can be
        /// soloed together. The Root strength button alone has a third state: its
        /// second click keeps the solo but draws the curve translucent, so it does not
        /// dominate, and its third click returns it to normal.</summary>
        private enum CurveSolo { Normal, Soloed, Translucent }

        private readonly Dictionary<string, CurveSolo> _curveSolo = new();

        /// <summary>The one curve whose button cycles through the translucent state.</summary>
        private const string TranslucentCycleCurve = "Root strength";

        /// <summary>A translucent curve's label opacity, about 40% — kept above the
        /// curve's own 20% so the label stays readable (C91 eighth amendment, first
        /// amendment; session's choice).</summary>
        private const byte TranslucentLabelAlpha = 0x66;

        /// <summary>A soloed button's border width, in WPF pixels (2.25 screen pixels
        /// each on his displays); the style's own border is 1. The padding gives back
        /// the difference, so the button keeps its size.</summary>
        private const double SoloBorderWidth = 2;

        /// <summary>One OnOffTextToggle per curve, none soloed at the start (every curve
        /// drawn). The label lights in ITS CURVE'S OWN drawing color while that curve is
        /// drawn and is white while it is not (the D46 state-by-label-color rule, the
        /// on-color per curve by his 2026-09-07 order); a translucent curve's label dims.
        /// A soloed button's border is highlighted in its curve's color (his order
        /// 2026-10-31, the eighth amendment's first). The earlier hover preview and right-click hold are
        /// retired with this amendment (session's choice: click-to-solo does both jobs,
        /// and a hover preview would hide the combined solo while the pointer is still on
        /// the button just clicked). One help card on the row's panel covers all six.</summary>
        private void BuildToggleRow()
        {
            foreach (string name in SeriesNames)
            {
                _curveSolo[name] = CurveSolo.Normal;
                var toggle = new ToggleButton
                {
                    Content = name,
                    Tag = name,
                    Style = (Style)FindResource("OnOffTextToggle"),
                    Margin = new Thickness(0, 0, 6, 0),
                };
                toggle.Click += Toggle_Click;
                Help.HelpCard.SetTitle(toggle, name);
                Help.HelpCard.SetText(toggle, CurveCard(name));
                Help.HelpCard.SetSuppressionKey(toggle,
                    "harmonic-flow-curve-" + name.ToLowerInvariant().Replace(' ', '-'));
                Help.HelpCard.SetIsGenerated(toggle, true);
                TogglesPanel.Children.Add(toggle);
            }
            RefreshToggleLabels();
        }

        private void Toggle_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not ToggleButton { Tag: string name }) return;
            var next = _curveSolo[name] switch
            {
                CurveSolo.Normal => CurveSolo.Soloed,
                CurveSolo.Soloed when name == TranslucentCycleCurve => CurveSolo.Translucent,
                _ => CurveSolo.Normal,
            };
            SetCurveSolo(name, next);
            RefreshToggleLabels();
        }

        private void SetCurveSolo(string name, CurveSolo state)
        {
            _curveSolo[name] = state;
            Plot.SetSolo(name, state != CurveSolo.Normal);
            Plot.SetTranslucent(name, state == CurveSolo.Translucent);
        }

        /// <summary>A click in a scale column solos every curve that reads against that
        /// scale — the left column the bits curves, the right the 0-to-1 curves — and
        /// releases every other curve (C91 eleventh amendment, his order 2026-10-31). A
        /// curve of the group already translucent stays translucent, being soloed
        /// already. Clicked again while exactly that group stands soloed, the column
        /// releases every solo and all curves are drawn (session's choice: the column
        /// works as the buttons do, a second click undoing the first).</summary>
        private void SoloScaleGroup(Controls.CogencyPlotControl.ScaleColumn column)
        {
            bool wantUnit = column == Controls.CogencyPlotControl.ScaleColumn.Right;
            bool InGroup(string name) => Controls.CogencyPlotControl.IsUnitScale(name) == wantUnit;
            bool groupAlreadySoloed = ScaleGroupExactlySoloed(wantUnit);

            foreach (string name in SeriesNames)
            {
                var state = groupAlreadySoloed || !InGroup(name) ? CurveSolo.Normal
                    : _curveSolo[name] == CurveSolo.Translucent ? CurveSolo.Translucent
                    : CurveSolo.Soloed;
                SetCurveSolo(name, state);
            }
            RefreshToggleLabels();
        }

        /// <summary>True when the soloed curves are exactly one scale's curves — the
        /// 0-to-1 curves (unit true) or the bits curves (unit false) — however the solo
        /// was reached, by the column or by the buttons; a translucent curve counts as
        /// soloed.</summary>
        private bool ScaleGroupExactlySoloed(bool unit)
            => SeriesNames.All(name =>
                (Controls.CogencyPlotControl.IsUnitScale(name) == unit)
                == (_curveSolo[name] != CurveSolo.Normal));

        /// <summary>Sets every button's checked state (soloed or not), its label color
        /// (the curve's color while the curve is drawn, dimmed while translucent; the
        /// style's white while it is not drawn) and its border (the curve's color, wider,
        /// while soloed; the style's own otherwise); and keeps the plot's scale column
        /// highlighted while exactly its curves stand soloed.</summary>
        private void RefreshToggleLabels()
        {
            Plot.SetActiveScaleColumn(
                ScaleGroupExactlySoloed(unit: false) ? Controls.CogencyPlotControl.ScaleColumn.Left
                : ScaleGroupExactlySoloed(unit: true) ? Controls.CogencyPlotControl.ScaleColumn.Right
                : null);

            foreach (var child in TogglesPanel.Children)
            {
                if (child is not ToggleButton { Tag: string name } toggle) continue;
                var state = _curveSolo[name];
                var curveColor = Controls.CogencyPlotControl.ColorOf(name);
                toggle.IsChecked = state != CurveSolo.Normal;
                if (Plot.IsSeriesVisible(name) && curveColor is { } color)
                {
                    if (state == CurveSolo.Translucent)
                        color = Color.FromArgb(TranslucentLabelAlpha, color.R, color.G, color.B);
                    toggle.Foreground = Frozen(color);
                }
                else
                {
                    toggle.ClearValue(ForegroundProperty);
                }

                if (state != CurveSolo.Normal && curveColor is { } edge)
                {
                    toggle.BorderBrush = Frozen(edge);
                    toggle.BorderThickness = new Thickness(SoloBorderWidth);
                    double give = SoloBorderWidth - 1;
                    toggle.Padding = new Thickness(8 - give, 4 - give, 8 - give, 4 - give);
                }
                else
                {
                    toggle.ClearValue(BorderBrushProperty);
                    toggle.ClearValue(BorderThicknessProperty);
                    toggle.ClearValue(PaddingProperty);
                }
            }

            static SolidColorBrush Frozen(Color c)
            {
                var brush = new SolidColorBrush(c);
                brush.Freeze();
                return brush;
            }
        }

        /// <summary>States an anomalous final (his word 2026-09-07): with both
        /// picked, a final other than the mode's untransposed one is named in
        /// the lane — the standard one-flat transposition as such, any other
        /// final as non-standard. The untransposed case, a half-picked row, and
        /// a mode with no conventional final all show nothing.</summary>
        private void UpdateFinalRemark()
        {
            FinalRemark.Text =
                ModeList.SelectedItem is string mode
                && FinalList.SelectedIndex is int finalPc and >= 0
                && UntransposedFinalPc.TryGetValue(mode, out int untransposedPc)
                && finalPc != untransposedPc
                    ? BuildFinalRemark(mode, finalPc, untransposedPc)
                    : "";
        }

        private static string BuildFinalRemark(string mode, int finalPc, int untransposedPc)
        {
            string final = SkeletonBuilder.NameOfPc(finalPc);
            string untransposed = SkeletonBuilder.NameOfPc(untransposedPc);
            int oneFlatPc = (untransposedPc + 5) % 12;
            return finalPc == oneFlatPc
                ? $"final {final} = {mode}'s standard one-flat transposition (untransposed: {untransposed})"
                : $"final {final} is not a standard {mode} final (untransposed: {untransposed}; one-flat transposition: {SkeletonBuilder.NameOfPc(oneFlatPc)})";
        }

        /// <summary>Measures with the current picks. Nothing happens until BOTH mode
        /// and final are picked (the C91 limitation); a composition the service
        /// refuses (no notes, a polyphonic channel) gets a NotificationWindow and
        /// the previous plot stands.</summary>
        private void MeasureNow()
        {
            if (ModeList.SelectedItem is not string mode || FinalList.SelectedIndex < 0) return;

            var channels = HarmonicCogencyService.DefaultChannelIndices(_composition);
            if (channels.Count == 0)
            {
                NotificationWindow.Show(
                    "No surface channel of this composition holds a note, so there is nothing to measure.",
                    null, "", this);
                return;
            }

            try
            {
                _measurement = HarmonicCogencyService.Measure(
                    _composition, channels, mode, FinalList.SelectedIndex);
            }
            catch (InvalidOperationException ex)
            {
                NotificationWindow.Show(ex.Message, null, "", this);
                return;
            }

            Plot.SetMeasurement(_measurement, _composition.TotalDuration,
                _composition.Measures.Select(m => (m.StartTime, m.MeasureNumber)).ToList());
            ReadoutBlock.Inlines.Clear();
        }

        /// <summary>How many Consolas characters fit one line of the value column
        /// (264px border, 1px borders, 8px margins, ~6.6px per character).</summary>
        const int ReadoutLineCapacity = 37;

        /// <summary>The continuation line's leading spaces — fixed, so a folded
        /// value's second line holds the same position event to event.</summary>
        const int ReadoutFoldIndent = 4;

        /// <summary>Fills the value column for the plot's hovered event: the fixed
        /// 12 rows in the Annotations tab's exact terse formats, labels padded to
        /// one shared column (the block's font is monospace) so every value holds
        /// its position event to event. The three rows whose values can outrun the
        /// column — Root, Degree, Hindemith — each carry a PERMANENT second line
        /// the value folds into (his order 2026-09-07): the line is emitted empty
        /// when unused, so the column is always 15 lines and nothing ever moves.
        /// -1 clears the column.</summary>
        private void ShowEvent(int index)
        {
            var inlines = ReadoutBlock.Inlines;
            inlines.Clear();
            if (_measurement is null || index < 0 || index >= _measurement.Events.Count) return;
            var e = _measurement.Events[index];

            AddRow("Bar", $"m. {e.Measure} beat {e.Beat:0.#}");
            AddRow("Root", $"{e.RootName} {e.Quality}, {e.Position} in bass"
                + $"{(e.FifthPresent ? "" : ", no 5th")} ({e.Kind})");
            AddRow("Degree", $"+{e.Degree} semitones over the final");
            AddRow("Authority", $"{e.Authority:0.00}");
            AddRow("Hindemith", e.HindemithRootPc >= 0
                ? $"{SkeletonBuilder.NameOfPc(e.HindemithRootPc)} "
                  + $"{(e.HindemithRootPc == e.RootPc ? "agrees" : "DIFFERS")}, rank {e.HindemithRank:0.#}, "
                  + $"strength {e.HindemithStrength:0.00}"
                : "—");
            AddRow("Dissonance release", e.DissonanceRelease ? e.DissonanceReleaseKind : "—");
            AddRow("Dissonant capture", e.DissonantCapture ? "released next" : "—");
            AddRow("Prospect", FitBits(e.Prospect));
            AddRow("Retrospect", FitBits(e.Retrospect));
            AddRow("Revelation", Bits(e.Revelation));
            AddRow("Piece so far", FitBits(e.PieceSoFar));
            AddRow("Events to close", $"{e.EventsToClose}, pause");

            void AddRow(string label, string value)
            {
                bool folded = label is "Root" or "Degree" or "Hindemith";
                string head = value, tail = "";
                int firstCapacity = ReadoutLineCapacity - ReadoutLabelWidth - 2;
                if (folded && value.Length > firstCapacity)
                {
                    int cut = value.LastIndexOf(' ', System.Math.Min(firstCapacity, value.Length - 1));
                    if (cut <= 0) cut = firstCapacity;
                    head = value[..cut].TrimEnd();
                    tail = value[cut..].TrimStart();
                }

                inlines.Add(new Run(label.PadRight(ReadoutLabelWidth) + "  "));
                inlines.Add(new Run(head) { Foreground = DimValueBrush });
                inlines.Add(new LineBreak());
                if (folded)
                {
                    if (tail.Length > 0)
                        inlines.Add(new Run(new string(' ', ReadoutFoldIndent) + tail)
                        { Foreground = DimValueBrush });
                    inlines.Add(new LineBreak());
                }
            }

            static string Bits(double v) => double.IsNaN(v) ? "—" : $"{v:0.0} bits";
            // Fit over chance, signed (C91 ninth amendment); short, to fit the column.
            static string FitBits(double surprisal) => double.IsNaN(surprisal) ? "—"
                : $"{HarmonicCogencyService.Fit(surprisal):+0.0;-0.0;0.0} bits";
        }

        // ── The two generated help cards (D292 form: one bold heading per entry,
        //    the description of the displayed value indented under it). Shared
        //    labels take their wording from the Annotations tab's table, the one
        //    wording source; only "Bar", "Root strength" (absent from that table)
        //    and the app-side events-to-close pause note are worded here. ──

        private void SetGeneratedHelpCards()
        {
            Help.HelpCard.SetText(Plot, BuildPlotCard());
            Help.HelpCard.SetText(ReadoutBorder, BuildReadoutCard());
            // The button row carries no card of its own (C91 eighth amendment's third:
            // what the buttons do is obvious, his words); each button's card says what
            // its dimension is.
        }

        /// <summary>Each curve button's own card: what that DIMENSION is and what it
        /// represents — not what the button does (his orders 2026-10-31, C91 eighth
        /// amendment's second and third). The framing is his commission's (2026-09-06):
        /// harmonic flow carried by expectation, by surprise and revelation, by the
        /// piece's own norms, and by which tone is felt as the root and how strongly.
        /// The typical values are the middle 80% of the corpus's events in the
        /// 2026-10-31 battery (harmonic_cogency_events.csv); a battery rerun that moves
        /// them should rewrite them here.</summary>
        private static string CurveCard(string name)
        {
            return name switch
            {
                "Prospect" =>
                    "EXPECTATION: how well this harmony fits what a listener steeped in " +
                    "Palestrina's style anticipates at the moment it arrives. High is the harmony " +
                    "the style leads the ear to expect; low is a surprise.\n\n" +
                    "It is how much likelier this root is, given the two roots before it, than a " +
                    "blind guess among the twelve possible roots — judged by Palestrina's own " +
                    "music in the same mode, with roots counted by their height above the final. " +
                    "In bits over chance: 0 is no better than a guess, each added bit doubles the " +
                    "likelihood, and below 0 the harmony is rarer than chance. Most events in the " +
                    "corpus lie between −0.3 and +2.1 bits (middle value 1.2).",
                "Retrospect" =>
                    "HINDSIGHT: how well the harmony fits once the ear has heard where it leads. " +
                    "A harmony can surprise on arrival and still make perfect sense a moment " +
                    "later; this is that second hearing.\n\n" +
                    "It is the same root's fit given both its surroundings — the two roots before " +
                    "it and the one or two after — in Palestrina's music in the same mode, in bits " +
                    "over chance as for Prospect; higher means it fits its surroundings better. " +
                    "Most events in the corpus lie between −0.3 and +2.5 bits (middle value 1.5).",
                "Revelation" =>
                    "REVELATION: the moment of \"so that is where it was going\" — a harmony that " +
                    "surprises when it arrives and is then justified by what follows. Harmonic " +
                    "flow is carried not only by the expected but by surprise that turns out to " +
                    "have been prepared.\n\n" +
                    "It is how much hindsight raises the fit: Retrospect minus Prospect, in bits. " +
                    "High: surprising, then made sense of. Near zero: hindsight changes little. " +
                    "Below zero: what follows makes the harmony seem stranger than it did. In " +
                    "Palestrina it peaks one or two events before a cadence; most events lie " +
                    "between −0.7 and +1.1 bits (middle value 0.3), the strongest near 8.7.",
                "Piece so far" =>
                    "THE PIECE'S OWN HABITS: how the music trains the ear as it goes. Each piece " +
                    "sets up its own ways of moving from root to root, and once heard they shape " +
                    "what the listener expects, apart from the style at large.\n\n" +
                    "It is how well this root move fits the moves this piece has made so far, " +
                    "counted as the piece is heard, in bits over chance; higher means the piece " +
                    "has made the move familiar. In Palestrina it rises steadily through a " +
                    "movement (from about 0.4 to 0.9) while Prospect stays level near 1.0 — the " +
                    "piece teaches its own norms. It begins once the piece has made 20 root " +
                    "moves. Most events in the corpus lie between −1.0 and +1.9 bits (middle " +
                    "value 0.8).",
                "Authority" =>
                    "CERTAINTY OF THE ROOT: how plainly the sound itself names the root the " +
                    "analysis traces through the piece. A full chord leaves no doubt; a bare " +
                    "third or sixth is open to two readings, and only its context decides.\n\n" +
                    "It runs from 0 to 1. A full triad, or an open fifth or fourth, with or " +
                    "without an added tone, is 1. A bare third or sixth is how often, in " +
                    "Palestrina's music, the reading taken is borne out in the same situation — " +
                    "about 0.8 on average. A third with an added tone is 0. About four events in " +
                    "five in the corpus stand at 1.",
                "Root strength" =>
                    "HOW STRONGLY A ROOT IS FELT, by Hindemith's account: the force with which " +
                    "the chord's own intervals make one tone sound like its foundation. It is a " +
                    "second, independent reading of the root, kept beside the traced root because " +
                    "which tone is felt as the root, and how strongly, matters to modal " +
                    "harmony.\n\n" +
                    "It runs from 0 to 1 and comes from the chord's strongest interval in " +
                    "Hindemith's ranking (the fifth first, then the fourth, the thirds and sixths, " +
                    "the seconds and sevenths last): a major triad or bare fifth 1.00, a minor " +
                    "triad 0.88, a bare major third 0.60, a minor third 0.50, chords that divide " +
                    "the octave evenly (the augmented triad, the diminished seventh) near 0. It is " +
                    "read from the event's first sounding chord. Its root can differ from the " +
                    "traced root; the value column's Hindemith row says whether they agree. In " +
                    "Palestrina the middle value is 0.88, and it is weakest just before a cadence.",
                _ => string.Empty,
            };
        }

        private static string BuildPlotCard()
        {
            var card = new System.Text.StringBuilder(
                "Each curve is one measure of the composition, drawn as a step that holds across " +
                "its root event's span. The curves in bits (Prospect, Retrospect, Revelation, " +
                "Piece so far) read against the LEFT scale; the 0-to-1 curves (Authority, Root " +
                "strength) read against the RIGHT scale, which runs from −1 to +1 so that both " +
                "scales share the zero line across the middle. The scales extend equally above " +
                "and below zero and stay fixed while curves are soloed: the bits scale ends one " +
                "bit beyond the largest value, positive or negative, of any bits curve in this " +
                "piece, so no curve touches the top or bottom of the plot. " +
                "A click in the left scale column solos all the bits curves; a click in the right " +
                "scale column solos the two 0-to-1 curves; either releases every other curve, and " +
                "a second click in the same column releases them all. A scale column highlights under " +
                "the pointer and stays highlighted while exactly its curves stand soloed. Dragging " +
                "the window's right edge widens the plot. The numbers along the bottom are bar " +
                "numbers. A break in a curve means the value does not exist there — a stretch's " +
                "opening events have no prospect, its closing events no retrospect, and the piece " +
                "teaches nothing until it has been heard. Where no curve is drawn at all, no chord " +
                "was read there: one voice sounds alone, or the voices sound one pitch in unison " +
                "or octaves. Resting the pointer on an event bands " +
                "its span and fills the value column at the right; the buttons below solo " +
                "curves.\n\n" +
                "Holding W and turning the mouse wheel expands or compresses the measure widths, " +
                "anchored at the pointer; holding Q and turning the wheel scrolls the view " +
                "horizontally. The whole-composition width is the narrowest the view goes.");
            // The card ends here (C91 eleventh amendment, third amendment, his order
            // 2026-11-01): the playback paragraph and the per-curve entries that followed
            // it are gone; each curve button carries its own card.
            return card.ToString();
        }

        private static string BuildReadoutCard()
        {
            var card = new System.Text.StringBuilder(
                "The values of the event under the pointer in the plot at the left — the same " +
                "12 rows for every event, in the same order, with \"—\" standing where a value " +
                "does not exist. The column is empty until the pointer rests on an event.");
            foreach (string label in ReadoutLabels)
                AppendCardEntry(card, label, label switch
                {
                    "Bar" =>
                        "The bar and quarter-note beat where the event starts, in the " +
                        "composition's own measure numbering.",
                    "Events to close" =>
                        "How many events remain before the phrase closes. In this window every " +
                        "close is a pause — a moment where the whole texture falls silent.",
                    _ => Views.EventPropertiesDialog.AnalysisRowDescription(label),
                });
            return card.ToString();
        }

        private static void AppendCardEntry(System.Text.StringBuilder card, string heading, string description)
            => card.Append("\n\n**").Append(heading).Append("**\n  ").Append(description);
    }
}
