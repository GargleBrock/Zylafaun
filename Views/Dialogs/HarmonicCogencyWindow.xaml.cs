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
    /// no combined-total series exists until he rules one. The help cards' words
    /// stand in <see cref="CardPage"/>; the value column's rows that the Annotations tab has
    /// too take that tab's words (<see cref="Views.EventPropertiesDialog.AnalysisRowWords"/>),
    /// so the two cannot drift apart.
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
            GiveHelpCards();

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
                Help.HelpCard.SetSuppressionKey(toggle,
                    "harmonic-flow-curve-" + name.ToLowerInvariant().Replace(' ', '-'));
                Help.HelpPageCardWords.GiveCard(toggle, name, CardPage, "Curve/" + KeyOf(name));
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

        // ── The help cards (D595: every card can be edited on the card). Their words stand
        //    in the page named here, each under a key; the value column's card is in the
        //    D292 form, one bold heading per row with the words indented under it. ──

        /// <summary>The page the window's cards are written in.</summary>
        internal const string CardPage = "harmonic-flow-cards.md";

        /// <summary>The name a curve or a row is written under: "Piece so far" is PieceSoFar.</summary>
        private static string KeyOf(string label) => string.Concat(
            label.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(w => char.ToUpperInvariant(w[0]) + w[1..]));

        /// <summary>
        /// The plot's card and the value column's; each curve button's own card, given where the
        /// button is made, says what that DIMENSION is and what it represents, not what the
        /// button does (his orders 2026-10-31, C91 eighth amendment's second and third). The
        /// typical values in the curves' words are the middle 80% of the corpus's events in the
        /// 2026-10-31 battery (harmonic_cogency_events.csv); a battery rerun that moves them
        /// should rewrite them in the page.
        /// </summary>
        private void GiveHelpCards()
        {
            Help.HelpPageCardWords.GiveCard(Plot, Help.HelpCard.GetTitle(Plot), CardPage, "Plot");
            Help.HelpCard.SetParts(ReadoutBorder, ReadoutCard);
        }

        private static System.Collections.Generic.IReadOnlyList<Help.HelpCardPart> ReadoutCard() =>
            ReadoutLabels.Select(label => (label is "Bar" or "Events to close"
                    ? Help.HelpPageCardWords.Part(CardPage, "Values/" + KeyOf(label))
                    : Views.EventPropertiesDialog.AnalysisRowWords(label))
                .AsEntry(label, opensSection: true))
            .Prepend(Help.HelpPageCardWords.Part(CardPage, "Values"))
            .ToList();
    }
}
