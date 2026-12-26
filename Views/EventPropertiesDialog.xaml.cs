﻿using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.Figures;
using Zylafaun.Services.Generators.Counterpoint.NoteRoles;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Settings;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Views
{
    public partial class EventPropertiesDialog : DialogLiteWindow
    {
        /// <summary>
        /// Raised when the user presses Left or Right arrow key to navigate events.
        /// The int argument is -1 (previous) or +1 (next).
        /// </summary>
        public event EventHandler<int>? NavigationRequested;

        /// <summary>
        /// Raised when the user edits a property (pitch, velocity, ties) so the
        /// owner can re-render the affected note visuals.
        /// </summary>
        public event EventHandler<ChannelEvent>? EventPropertyChanged;

        /// <summary>
        /// Raised when the user picks a kind (Note/Rest/Artifact) in the Type list: the events
        /// to change — the one event shown, or every event of the group shown (D452) — and the
        /// kind asked for. The owner makes the change (<see cref="EventKindChange"/>), records
        /// it as one undo step, and points this window at what stands afterwards with
        /// <see cref="UpdateEvent"/> or <see cref="ShowGroup"/>; an event left as it was is
        /// shown again, which puts the list back.
        /// </summary>
        public event EventHandler<(IReadOnlyList<ChannelEvent> Events, EventKind Target)>? KindChangeRequested;

        /// <summary>
        /// Raised when shortening an event's duration creates a gap that must be filled with a rest.
        /// </summary>
        public event EventHandler<ChannelEvent>? RestInsertRequested;

        /// <summary>
        /// Raised when lengthening an event's duration requires consuming adjacent rest space.
        /// The tuple carries (the modified event, the chronon amount to consume from the next rest).
        /// </summary>
        public event EventHandler<(ChannelEvent Event, ulong ChrononsDelta)>? RestConsumeRequested;

        /// <summary>
        /// Raised just BEFORE an edit made in this window changes the event, naming the
        /// edit and the event it is about to change (his order 2026-10-11, D354: an edit
        /// here lands at once and is one undo step; the Commit and Revert buttons are
        /// gone). The owner opens an undo scope on it and closes the scope on
        /// <see cref="EditEnded"/>, once everything the edit entails — a rest inserted
        /// behind a shortened event, a tie partner's flag, a type conversion's swap —
        /// has been applied.
        /// </summary>
        public event EventHandler<(string What, ChannelEvent Event)>? EditBeginning;

        /// <summary>
        /// Raised after an edit announced by <see cref="EditBeginning"/> is complete,
        /// carrying the event as it now stands (a different object after a conversion).
        /// </summary>
        public event EventHandler<ChannelEvent>? EditEnded;

        /// <summary>Announces an edit about to change the current event (see <see cref="EditBeginning"/>).</summary>
        private void BeginUserEdit(string what)
        {
            if (_currentEvent != null) EditBeginning?.Invoke(this, (what, _currentEvent));
        }

        /// <summary>Announces that the edit begun with <see cref="BeginUserEdit"/> is complete.</summary>
        private void EndUserEdit(ChannelEvent evt) => EditEnded?.Invoke(this, evt);

        private ChannelEvent? _currentEvent;
        private IReadOnlyList<ChannelEvent>? _group;
        private bool _populating;

        /// <summary>
        /// The event the dialog is currently displaying. The owner reads this to
        /// know which channel to search when re-targeting the dialog to the event
        /// under the moving piano-roll cursor. Null while a group is shown (D452).
        /// </summary>
        public ChannelEvent? CurrentEvent => _currentEvent;

        /// <summary>The selected events shown together (D452), or null when one event is shown.</summary>
        public IReadOnlyList<ChannelEvent>? CurrentGroup => _group;

        /// <summary>
        /// Optional delegate that finds the immediate same-pitch <see cref="ZyNote"/>
        /// neighbor of a given note in a specified direction (+1 = forward, -1 = backward).
        /// Returns null if no same-pitch neighbor exists.
        /// Set by the dialog owner (e.g. PianoRollView) to enable tie validation
        /// when <see cref="ChannelEvent.Composition"/> is not available (asset mode).
        /// </summary>
        public Func<ZyNote, int, ZyNote?>? FindNeighborNote { get; set; }

        /// <summary>
        /// Optional lookup of a channel's name by its number, set by the dialog owner (the
        /// note lane hands it the composition's channel names). When it is null, or gives no
        /// name, the event's own <see cref="ChannelEvent.Composition"/> is asked; in asset
        /// mode, where that can be null, the channel is shown by its number alone.
        /// His order 2026-11-28: "the Event Properties dialog needs its channel name added
        /// to it. Right now, it only shows the channel number."
        /// </summary>
        public Func<int, string?>? ChannelNameOf { get; set; }

        /// <summary>
        /// Optional delegate that finds, when no plain note touches a note in a direction,
        /// the one note of a CHORD touching it there at the same pitch (D445 first
        /// amendment: "the chord may end while one of its notes continues by way of a
        /// tie"). Used only for the Tied left / Tied right boxes — a chord's note is never
        /// part of a note's chain for its length.
        /// </summary>
        public Func<ZyNote, int, ZyNote?>? FindChordToneNeighbor { get; set; }

        /// <summary>
        /// Optional provider for a note's <i>effective</i> velocity — the shaped
        /// velocity-envelope value that actually sounds (the same source playback
        /// and the velocity lane use), rather than the note's intrinsic
        /// <see cref="ZyNote.Velocity"/>. For a-metric Solesmes the intrinsic value
        /// is the raw baked <c>64 + semiological offset</c>, which differs from what
        /// plays; showing it made the dialog disagree with the lane and previews.
        /// When null the dialog falls back to <see cref="ZyNote.Velocity"/>.
        /// </summary>
        public Func<ZyNote, int>? EffectiveVelocityProvider { get; set; }

        /// <summary>
        /// Optional sink for velocity edits. When set, an edit is routed here
        /// (typically writing the shaped envelope, matching the velocity lane) so
        /// the change is coherent with what <see cref="EffectiveVelocityProvider"/>
        /// reports back and with playback. When null, the edit writes
        /// <see cref="ZyNote.Velocity"/> directly (legacy behavior).
        /// </summary>
        public Action<ZyNote, int>? EffectiveVelocitySetter { get; set; }

        /// <summary>
        /// When true, the event belongs to an a-metric channel, so the tie checkboxes
        /// are replaced by an "Ametric Event" label (an a-metric note's bar-line split
        /// is offset bookkeeping, not a real tie). Set before the dialog populates.
        /// </summary>
        public bool IsAmetricEvent { get; set; }

        private static readonly FontFamily SymbolFontFamily = new("Segoe UI Symbol");
        private const double SymbolFontSize = 24;

        // Length/offset wording is rendered in this dim gray: a debugging read-out that
        // should sit quietly behind the note glyphs rather than compete with them.
        private static readonly SolidColorBrush DimDescriptionBrush = new(Color.FromRgb(0x88, 0x88, 0x88));

        /// <summary>Single-instance: it carries a corner minus button and parks in the lane.</summary>
        protected override bool IsSingleInstance => true;

        public EventPropertiesDialog(ChannelEvent evt)
        {
            InitializeComponent();
            RestorePosition();
            WireEditableHandlers();
            PopulateControls(evt);
            ShowTabLastChosen();
            SectionTabs.SelectionChanged += SectionTabs_SelectionChanged;
            PreviewKeyDown += OnPreviewKeyDown;
            Closed += OnClosed;
        }

        /// <summary>
        /// D138 second amendment (his order 2026-12-15): "If I open the Attributes tab on that
        /// dialog, it should remain on that tab regardless of my changing of note or coming back
        /// later. It should only change tabs when I change them manually." True = the Annotations
        /// tab was the last one chosen by hand, in any of these windows; kept in the settings.
        /// </summary>
        private static bool? _annotationsChosen;

        /// <summary>Puts the window on the tab last chosen by hand. Called when the window is
        /// made and when it is opened again, never when it is turned to another event.</summary>
        internal void ShowTabLastChosen()
        {
            if (_annotationsChosen is null)
            {
                try { _annotationsChosen = new SharedSettingsStore().Load().EventDataShowsAnnotations; }
                catch { _annotationsChosen = false; }
            }
            SectionTabs.SelectedItem = _annotationsChosen == true ? NoteAnnotationsTab : PropertiesTab;
        }

        /// <summary>Remembers the tab chosen. A window never shown (a test's) remembers nothing.</summary>
        private void SectionTabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // The event also rises from the lists inside the tabs.
            if (!ReferenceEquals(e.OriginalSource, SectionTabs) || !IsVisible) return;
            bool annotations = ReferenceEquals(SectionTabs.SelectedItem, NoteAnnotationsTab);
            if (_annotationsChosen == annotations) return;
            _annotationsChosen = annotations;
            try
            {
                var store = new SharedSettingsStore();
                var settings = store.Load();
                settings.EventDataShowsAnnotations = annotations;
                store.Save(settings);
            }
            catch { }
        }

        /// <summary>The Annotations tab with no record to show: one line saying why. The tab
        /// stays open and selected (D138 second amendment).</summary>
        private void ShowNoAnnotations(string line, string card)
        {
            var inlines = NoteAnnotationsParagraph.Inlines;
            inlines.Clear();
            inlines.Add(new Run(line) { Foreground = DimDescriptionBrush });
            FitAnnotationsPageWidth();
            Help.HelpCard.SetText(NoteAnnotationsTab, card);
        }

        /// <summary>
        /// Updates the dialog content to display a different event without closing.
        /// </summary>
        public void UpdateEvent(ChannelEvent evt)
        {
            PopulateControls(evt);
        }

        // ────────────────────────────────────────────────────────────
        //  Wiring
        // ────────────────────────────────────────────────────────────

        private void WireEditableHandlers()
        {
            TypeCombo.SelectionChanged += TypeCombo_SelectionChanged;
            TypeCombo.PreviewKeyDown += TypeCombo_PreviewKeyDown;
            PitchBox.LostFocus += PitchBox_LostFocus;
            PitchBox.KeyDown += (_, e) => { if (e.Key == Key.Enter) { PitchBox_LostFocus(PitchBox, e); e.Handled = true; } };
            VelocityBox.LostFocus += VelocityBox_LostFocus;
            VelocityBox.KeyDown += (_, e) => { if (e.Key == Key.Enter) { VelocityBox_LostFocus(VelocityBox, e); e.Handled = true; } };
            TiedLeftCheck.Checked += TieCheck_Changed;
            TiedLeftCheck.Unchecked += TieCheck_Changed;
            TiedRightCheck.Checked += TieCheck_Changed;
            TiedRightCheck.Unchecked += TieCheck_Changed;
        }

        // ────────────────────────────────────────────────────────────
        //  Population
        // ────────────────────────────────────────────────────────────

        /// <summary>
        /// D452 (his order 2026-11-06: "when I group-select notes and then open the
        /// Properties dialog, I should be able to change all the selected events from notes
        /// to rests or artifacts"). Shows several selected events at once: the Type list,
        /// set to their kind when they share one and blank when they do not, and below it
        /// how many of each kind there are, on which channels and in which measures. Pitch,
        /// velocity, ties, length and the Annotations tab belong to one event and are not
        /// shown. A kind picked in the list is asked of every event shown
        /// (<see cref="KindChangeRequested"/>).
        /// </summary>
        public void ShowGroup(IReadOnlyList<ChannelEvent> group)
        {
            if (group == null || group.Count == 0) return;
            _populating = true;
            _currentEvent = null;
            _group = group.ToList();
            try
            {
                ShowNoteFields(false);
                var kinds = _group.Select(EventKindChange.KindOf).Distinct().ToList();
                PopulateTypeCombo(kinds.Count == 1 && kinds[0] is EventKind k ? KindName(k) : null);

                var inlines = ReadOnlyBlock.Inlines;
                inlines.Clear();
                inlines.Add(new Run($"Selected: {_group.Count} events"));
                inlines.Add(new LineBreak());
                void CountLine(string label, int n)
                {
                    if (n == 0) return;
                    inlines.Add(new Run($"{label}: {n}"));
                    inlines.Add(new LineBreak());
                }
                CountLine("Notes", _group.Count(e => e is ZyNote));
                CountLine("Chords", _group.Count(e => e is ZyChord));
                CountLine("Rests", _group.Count(e => e is ZyRest or ZyAMRest));
                CountLine("Artifacts", _group.Count(e => e is ZyArtifact or ZyAMArtifact));
                // Each channel by its number and its name ("2, Alto"); a semicolon parts one
                // channel from the next, since a comma already parts a number from its name.
                inlines.Add(new Run("Channels: " + string.Join("; ", _group
                    .GroupBy(e => e.Channel).OrderBy(g => g.Key).Select(g => ChannelText(g.First())))));
                inlines.Add(new LineBreak());
                int firstBar = _group.Min(e => e.MeasureNumber);
                int lastBar = _group.Max(e => e.MeasureNumber);
                inlines.Add(new Run(firstBar == lastBar ? $"Measure: {firstBar}" : $"Measures: {firstBar} to {lastBar}"));

                DurationButtonsPanel.Children.Clear();

                ShowNoAnnotations("Several events are selected. Annotations belong to one event.",
                    "Several events are shown, and annotations belong to one event. Select one event to read its record.");
            }
            finally
            {
                _populating = false;
            }
        }

        /// <summary>
        /// D452 second amendment: the group the window showed has been deselected and nothing
        /// is selected. The window shows no event: the Type list grey and empty, nothing
        /// under it, the Annotations tab saying that no event is selected. The next event or group selected is shown.
        /// </summary>
        public void ShowNothing()
        {
            _populating = true;
            _currentEvent = null;
            _group = null;
            try
            {
                ShowNoteFields(false);
                PopulateTypeCombo(null);
                TypeCombo.IsEnabled = false;
                ReadOnlyBlock.Inlines.Clear();
                DurationButtonsPanel.Children.Clear();

                ShowNoAnnotations("No event is selected.",
                    "Nothing is selected in the piano roll, so the window shows no event. Select an event to read its record.");
            }
            finally
            {
                _populating = false;
            }
        }

        private static string KindName(EventKind kind) => kind switch
        {
            EventKind.Note => "Note",
            EventKind.Rest => "Rest",
            _ => "Artifact"
        };

        private void PopulateControls(ChannelEvent evt)
        {
            _populating = true;
            _currentEvent = evt;
            _group = null;

            try
            {
                switch (evt)
                {
                    case ZyNote note:
                        ShowNoteFields(true);
                        PopulateTypeCombo("Note");
                        PopulateNoteFields(note);
                        break;
                    case ZyRest:
                        ShowNoteFields(false);
                        PopulateTypeCombo("Rest");
                        break;
                    case ZyArtifact:
                        ShowNoteFields(false);
                        PopulateTypeCombo("Artifact");
                        break;
                    default:
                        ShowEditableSection(false);
                        break;
                }

                BuildReadOnlyInlines(evt);
                BuildDurationButtons(evt);
                PopulateNoteAnnotationsTab(evt);
            }
            finally
            {
                _populating = false;
            }
        }

        private void ShowEditableSection(bool visible)
        {
            var vis = visible ? Visibility.Visible : Visibility.Collapsed;
            TypeCombo.Visibility = vis;
            PitchBox.Visibility = vis;
            PitchLabel.Visibility = vis;
            VelocityBox.Visibility = vis;
            TiedLeftCheck.Visibility = vis;
            TiedRightCheck.Visibility = vis;

            // Hide every direct child of the editable grid in lockstep.
            foreach (var child in EditableGrid.Children)
            {
                if (child is UIElement uie)
                    uie.Visibility = vis;
            }
        }

        /// <summary>
        /// Shows the TypeCombo row but hides note-specific fields (pitch, velocity, ties)
        /// when displaying a rest or artifact.
        /// </summary>
        private void ShowNoteFields(bool isNote)
        {
            // Make the whole editable grid visible
            foreach (var child in EditableGrid.Children)
            {
                if (child is UIElement uie)
                    uie.Visibility = Visibility.Visible;
            }

            // Show/hide note-specific fields
            var noteVis = isNote ? Visibility.Visible : Visibility.Collapsed;
            PitchBox.Visibility = noteVis;
            PitchLabel.Visibility = noteVis;
            VelocityBox.Visibility = noteVis;
            // A-metric-channel notes have no real ties (the bar-line split is offset
            // bookkeeping); show an "Ametric Event" label in place of the checkboxes.
            bool tieControlsVisible = isNote && !IsAmetricEvent;
            TiedLeftCheck.Visibility = tieControlsVisible ? Visibility.Visible : Visibility.Collapsed;
            TiedRightCheck.Visibility = tieControlsVisible ? Visibility.Visible : Visibility.Collapsed;
            AmetricEventLabel.Visibility = (isNote && IsAmetricEvent) ? Visibility.Visible : Visibility.Collapsed;

            // Hide the label TextBlocks for pitch/velocity/ties rows when not a note
            foreach (var child in EditableGrid.Children)
            {
                if (child is TextBlock tb && Grid.GetColumn(tb) == 0)
                {
                    int row = Grid.GetRow(tb);
                    // Row 0 = Type (always visible), Rows 1-3 = note-specific
                    if (row >= 1)
                        tb.Visibility = noteVis;
                }
                else if (child is StackPanel sp)
                {
                    int row = Grid.GetRow(sp);
                    if (row >= 1)
                        sp.Visibility = noteVis;
                }
            }
        }

        private void PopulateTypeCombo(string? selectedType)
        {
            TypeCombo.IsEnabled = true;   // ShowNothing greys it
            TypeCombo.Items.Clear();
            TypeCombo.Items.Add("Note");
            TypeCombo.Items.Add("Rest");
            TypeCombo.Items.Add("Artifact");
            TypeCombo.SelectedItem = selectedType;
        }

        private void PopulateNoteFields(ZyNote note)
        {
            // Pitch
            PitchBox.Text = note.MidiNoteNum.ToString();
            PitchLabel.Text = note.GetNoteNameUnicode();

            // Velocity — show the effective (envelope) value so the dialog agrees
            // with the velocity lane and playback, not the raw intrinsic velocity.
            VelocityBox.Text = (EffectiveVelocityProvider?.Invoke(note) ?? note.Velocity).ToString();

            // Ties
            var tie = note.Tie;
            TiedLeftCheck.IsChecked = tie.HasFlag(TieFlags.Left);
            TiedRightCheck.IsChecked = tie.HasFlag(TieFlags.Right);
        }

        // ────────────────────────────────────────────────────────────
        //  Read-only area (Channel, Measure, Offset, Duration)
        // ────────────────────────────────────────────────────────────

        private void BuildReadOnlyInlines(ChannelEvent evt)
        {
            var inlines = ReadOnlyBlock.Inlines;
            inlines.Clear();

            switch (evt)
            {
                case ZyNote note:
                    BuildNoteReadOnly(inlines, note, IsAmetricEvent);
                    break;
                case ZyRest rest:
                    BuildRestReadOnly(inlines, rest, ChannelText(rest), IsAmetricEvent);
                    break;
                case ZyArtifact artifact:
                    BuildArtifactReadOnly(inlines, artifact, ChannelText(artifact), IsAmetricEvent);
                    break;
                default:
                    BuildGenericReadOnly(inlines, evt, ChannelText(evt), IsAmetricEvent);
                    break;
            }
        }

        /// <summary>
        /// The channel as the read-only lines show it: its number, then its name when it has
        /// one ("3, Violoncello"); the number alone when no name is found (his order
        /// 2026-11-28, ruling D553).
        /// </summary>
        private string ChannelText(ChannelEvent evt)
            => FormatChannel(evt.Channel, ChannelNameOf?.Invoke(evt.Channel)
                ?? evt.Composition?.GetChannelMetadata(evt.Channel)?.Name);

        /// <summary>A channel number and its name as "3, Violoncello"; the number alone when the name is empty.</summary>
        public static string FormatChannel(int channel, string? name)
            => string.IsNullOrWhiteSpace(name) ? channel.ToString() : $"{channel}, {name.Trim()}";

        private void BuildNoteReadOnly(InlineCollection inlines, ZyNote note, bool showChronons)
        {
            // Channel
            inlines.Add(new Run($"Channel: {ChannelText(note)}"));
            inlines.Add(new LineBreak());

            // Measure
            inlines.Add(new Run($"Measure: {note.MeasureNumber}"));
            inlines.Add(new LineBreak());

            // Offset
            AppendOffset(inlines, note.StartTime, showChronons);

            // Duration (tie-aware: shows the whole note across any bar line it crosses)
            AppendNoteDuration(inlines, note, showChronons);
        }

        private static void BuildRestReadOnly(InlineCollection inlines, ZyRest rest, string channelText, bool showChronons)
        {
            // Channel
            inlines.Add(new Run($"Channel: {channelText}"));
            inlines.Add(new LineBreak());

            // Measure
            inlines.Add(new Run($"Measure: {rest.MeasureNumber}"));
            inlines.Add(new LineBreak());

            // Offset
            AppendOffset(inlines, rest.StartTime, showChronons);

            // Duration (use rest symbols instead of note symbols)
            AppendDuration(inlines, rest.MetricChronons, showChronons, useRestSymbol: true);
        }

        private static void BuildArtifactReadOnly(InlineCollection inlines, ZyArtifact artifact, string channelText, bool showChronons)
        {
            // Channel
            inlines.Add(new Run($"Channel: {channelText}"));
            inlines.Add(new LineBreak());

            // Measure
            inlines.Add(new Run($"Measure: {artifact.MeasureNumber}"));
            inlines.Add(new LineBreak());

            // Offset
            AppendOffset(inlines, artifact.StartTime, showChronons);

            // Duration
            AppendDuration(inlines, artifact.MetricChronons, showChronons);
        }

        private static void BuildGenericReadOnly(InlineCollection inlines, ChannelEvent evt, string channelText, bool showChronons)
        {
            inlines.Add(new Run($"Type: {evt.EventType}"));
            inlines.Add(new LineBreak());

            inlines.Add(new Run($"Channel: {channelText}"));
            inlines.Add(new LineBreak());

            inlines.Add(new Run($"Measure: {evt.MeasureNumber}"));
            inlines.Add(new LineBreak());

            AppendOffset(inlines, evt.StartTime, showChronons);
            AppendDuration(inlines, evt.MetricChronons, showChronons);
        }

        private static void AppendOffset(InlineCollection inlines, ulong startTime, bool showChronons)
        {
            inlines.Add(new Run("Offset: "));
            if (startTime == 0)
            {
                inlines.Add(new Run("0") { Foreground = DimDescriptionBrush });
                if (showChronons)
                {
                    inlines.Add(new Run(" ") { Foreground = DimDescriptionBrush });
                    inlines.Add(new Run("ct") { FontStyle = FontStyles.Italic, Foreground = DimDescriptionBrush });
                }
            }
            else
            {
                var timing = FormatOffsetDisplay(startTime);
                if (!string.IsNullOrEmpty(timing.Symbol))
                    inlines.Add(new Run(timing.Symbol) { FontSize = SymbolFontSize, FontFamily = SymbolFontFamily, BaselineAlignment = BaselineAlignment.Center });
                // The length wording is dim gray: a debugging read-out, not the main display.
                inlines.Add(new Run($" {timing.Description}") { Foreground = DimDescriptionBrush });
                // The raw chronon count is an implementation detail for metric events,
                // where the symbol/fraction already names the value exactly; show it only
                // for a-metric events, whose free durations have no tidy note value.
                if (showChronons)
                {
                    inlines.Add(new Run($" ({startTime:N0} ") { Foreground = DimDescriptionBrush });
                    inlines.Add(new Run("ct") { FontStyle = FontStyles.Italic, Foreground = DimDescriptionBrush });
                    inlines.Add(new Run(")") { Foreground = DimDescriptionBrush });
                }
            }
            inlines.Add(new LineBreak());
        }

        private static void AppendDuration(InlineCollection inlines, ulong? duration, bool showChronons, bool useRestSymbol = false)
        {
            if (duration.HasValue)
            {
                var timing = FormatDurationDisplay(duration.Value, useRestSymbol);
                inlines.Add(new Run("Duration: "));
                if (!string.IsNullOrEmpty(timing.Symbol))
                    inlines.Add(new Run(timing.Symbol) { FontSize = SymbolFontSize, FontFamily = SymbolFontFamily, BaselineAlignment = BaselineAlignment.Center });
                inlines.Add(new Run($" {timing.Description}"));
                // Chronon counts only clarify a-metric (free-rhythm) events; for metric
                // events the note value already states the length exactly.
                if (showChronons)
                {
                    inlines.Add(new Run($" ({duration.Value:N0} "));
                    inlines.Add(new Run("ct") { FontStyle = FontStyles.Italic });
                    inlines.Add(new Run(")"));
                }
            }
        }


        private static Run SymbolRun(string text) =>
            new(text) { FontSize = SymbolFontSize, FontFamily = SymbolFontFamily, BaselineAlignment = BaselineAlignment.Center };

        /// <summary>
        /// Returns the run of same-pitch notes tied to <paramref name="note"/>, earliest
        /// first and including the note itself. A note with no ties yields a single-element
        /// list. Walks left while a left-tie is present, then right while a right-tie is,
        /// using the same neighbor lookup as the tie editor.
        /// </summary>
        private List<ZyNote> GatherTieChain(ZyNote note)
        {
            const int maxChain = 32; // guard against a malformed cyclic tie
            var chain = new List<ZyNote> { note };

            var cursor = note;
            while (chain.Count < maxChain && cursor.Tie.HasFlag(TieFlags.Left))
            {
                var prev = GetSamePitchNeighbor(cursor, -1);
                if (prev == null || chain.Contains(prev)) break;
                chain.Insert(0, prev);
                cursor = prev;
            }

            cursor = note;
            while (chain.Count < maxChain && cursor.Tie.HasFlag(TieFlags.Right))
            {
                var next = GetSamePitchNeighbor(cursor, +1);
                if (next == null || chain.Contains(next)) break;
                chain.Add(next);
                cursor = next;
            }

            return chain;
        }

        /// <summary>
        /// Breaks one segment's duration into the note glyphs needed to write it: a single
        /// element for an exact plain/dotted/double-dotted value, otherwise its tied-note series.
        /// </summary>
        private static List<MetricLength> DecomposeSegment(ulong chronons)
        {
            var metric = ChrononTime.ToMetricLength(chronons);
            if (metric.GetDurationInChronons() == chronons)
                return new List<MetricLength> { metric };

            var series = ChrononTime.DecomposeIntoTiedNotes(chronons);
            return series != null ? new List<MetricLength>(series) : new List<MetricLength> { metric };
        }

        /// <summary>
        /// Renders the Duration line for a note. A note tied to same-pitch neighbors (e.g.
        /// one split across a bar line) is shown whole: every segment's note glyphs, joined
        /// by underties, with a vertical bar dropped in at each bar line the note crosses,
        /// and the wording stating the note's full (summed) length. A standalone note is
        /// shown as its own value. Each glyph is its own Run — mixing an astral note glyph
        /// and the following separator in a single Run corrupts WPF's glyph shaping.
        /// </summary>
        private void AppendNoteDuration(InlineCollection inlines, ZyNote note, bool showChronons)
        {
            var chain = GatherTieChain(note);
            var segments = new List<ulong>(chain.Count);
            foreach (var seg in chain)
                segments.Add(seg.MetricChronons ?? 0UL);

            var (tokens, lengthText, isTied, total) = BuildTiedNoteGlyphs(segments);

            inlines.Add(new Run("Duration: "));
            // Each glyph is its own Run — mixing an astral note glyph and the following
            // separator in a single Run corrupts WPF's glyph shaping (the tail vanishes).
            foreach (var token in tokens)
                inlines.Add(SymbolRun(token));
            if (isTied)
                inlines.Add(new Run(" (tied)"));
            // The length wording is kept as a dim-gray debugging aid behind the glyphs.
            inlines.Add(new Run($" {lengthText}") { Foreground = DimDescriptionBrush });

            if (showChronons)
            {
                inlines.Add(new Run($" ({total:N0} ") { Foreground = DimDescriptionBrush });
                inlines.Add(new Run("ct") { FontStyle = FontStyles.Italic, Foreground = DimDescriptionBrush });
                inlines.Add(new Run(")") { Foreground = DimDescriptionBrush });
            }
        }

        /// <summary>
        /// Builds the Duration glyphs and length wording for a note from its tied segments
        /// (each segment's length in chronons, earliest first). Returns the note's full
        /// length as glyph tokens (a single note, or a tied-note series), a clean length
        /// descriptor for the dim debugging text (the note name when exact, else the
        /// quarter-unit fraction), whether the note is tied (more than one segment, e.g.
        /// split across a bar line), and the total in chronons. Pure and static so the logic
        /// is unit-testable without the WPF dialog.
        /// </summary>
        private static (List<string> Tokens, string LengthText, bool IsTied, ulong Total) BuildTiedNoteGlyphs(
            IReadOnlyList<ulong> segments)
        {
            ulong total = 0;
            foreach (var chronons in segments)
                total += chronons;

            // The note's full length, written as a single note or its tied-note series.
            var tokens = new List<string>();
            var parts = DecomposeSegment(total);
            for (int p = 0; p < parts.Count; p++)
            {
                if (p > 0) tokens.Add(UndertieSymbol);
                tokens.Add(parts[p].GetUnicodeSymbol());
            }

            var metric = ChrononTime.ToMetricLength(total);
            string lengthText = metric.GetDurationInChronons() == total
                ? metric.GetDescription()
                : FormatQuarterUnitFraction(total);

            return (tokens, lengthText, segments.Count > 1, total);
        }

        private static (string Symbol, string Description) FormatExactChrononValue(ulong chronons, bool useRestSymbol)
        {
            var metric = ChrononTime.ToMetricLength(chronons);
            if (metric.GetDurationInChronons() == chronons)
            {
                var symbol = useRestSymbol ? metric.GetUnicodeRestSymbol() : metric.GetUnicodeSymbol();
                return (symbol, metric.GetDescription());
            }

            return (string.Empty, FormatQuarterUnitFraction(chronons));
        }

        /// <summary>U+203F UNDERTIE — a tie-arc that sits beneath two adjacent glyphs, binding them together.</summary>
        private const string UndertieSymbol = "‿";

        /// <summary>
        /// Formats a note/rest <i>duration</i> for the read-only display. Like
        /// <see cref="FormatExactChrononValue"/> it shows a single glyph for an exact
        /// plain/dotted/double-dotted value, but when the duration needs more than one
        /// note it is written as a series of tied notes — the glyphs joined by underties
        /// drawn beneath them (rests are written one after another, since rests don't tie).
        /// Offsets keep using <see cref="FormatExactChrononValue"/> (a position is not a
        /// duration to be notated), so this lives apart from that method.
        /// </summary>
        private static (string Symbol, string Description) FormatDurationDisplay(ulong chronons, bool useRestSymbol)
        {
            var metric = ChrononTime.ToMetricLength(chronons);
            if (metric.GetDurationInChronons() == chronons)
            {
                var single = useRestSymbol ? metric.GetUnicodeRestSymbol() : metric.GetUnicodeSymbol();
                return (single, metric.GetDescription());
            }

            var series = ChrononTime.DecomposeIntoTiedNotes(chronons);
            if (series is { Count: >= 2 })
            {
                // Notes are bound with an undertie placed beneath each pair; rests are
                // simply laid out one after another (rests are never tied).
                string separator = useRestSymbol ? " " : UndertieSymbol;
                var symbol = new System.Text.StringBuilder();
                var names = new List<string>();

                for (int i = 0; i < series.Count; i++)
                {
                    if (i > 0) symbol.Append(separator);
                    symbol.Append(useRestSymbol ? series[i].GetUnicodeRestSymbol() : series[i].GetUnicodeSymbol());
                    names.Add(series[i].GetDescription());
                }

                string joined = string.Join(" + ", names);
                string description = useRestSymbol ? joined : $"{joined} (tied)";
                return (symbol.ToString(), description);
            }

            return (string.Empty, FormatQuarterUnitFraction(chronons));
        }

        /// <summary>
        /// Formats an event offset (its position within the measure) for the read-only
        /// display. An exact note value shows its single glyph; a compound position is
        /// written as a series of note glyphs that sum to it, laid out side by side (a
        /// position is not a sounding note, so the glyphs are not tied), while the wording
        /// stays the precise quarter-unit fraction.
        /// </summary>
        private static (string Symbol, string Description) FormatOffsetDisplay(ulong chronons)
        {
            var (symbol, description) = FormatExactChrononValue(chronons, useRestSymbol: false);
            if (!string.IsNullOrEmpty(symbol))
                return (symbol, description);

            var series = ChrononTime.DecomposeIntoTiedNotes(chronons);
            if (series is { Count: >= 2 })
            {
                var glyphs = new System.Text.StringBuilder();
                for (int i = 0; i < series.Count; i++)
                {
                    if (i > 0) glyphs.Append(' ');
                    glyphs.Append(series[i].GetUnicodeSymbol());
                }
                return (glyphs.ToString(), description);
            }

            return (symbol, description);
        }

        private static string FormatQuarterUnitFraction(ulong chronons)
        {
            ulong quarter = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
            ulong wholeQuarters = chronons / quarter;
            ulong remainder = chronons % quarter;

            if (remainder == 0)
                return wholeQuarters == 1 ? "1 quarter-note unit" : $"{wholeQuarters:N0} quarter-note units";

            ulong divisor = GreatestCommonDivisor(remainder, quarter);
            ulong numerator = remainder / divisor;
            ulong denominator = quarter / divisor;
            string unit = wholeQuarters == 0 ? "quarter-note unit" : "quarter-note units";

            return wholeQuarters == 0
                ? $"{numerator:N0}/{denominator:N0} {unit}"
                : $"{wholeQuarters:N0} {numerator:N0}/{denominator:N0} {unit}";
        }

        private static ulong GreatestCommonDivisor(ulong a, ulong b)
        {
            while (b != 0)
            {
                ulong remainder = a % b;
                a = b;
                b = remainder;
            }

            return a;
        }

        // ────────────────────────────────────────────────────────────
        //  Note annotations: the D124 role record and provenance, read-only. Named
        //  NoteAnnotation* throughout to keep them apart from the composition's
        //  annotation channel (D137/D139), whose tags sit along the timeline.
        // ────────────────────────────────────────────────────────────

        // Section headings on the Note Annotations tab are drawn in the app's teal so the two
        // records read apart at a glance; the values keep the dialog's near-white.
        private static readonly SolidColorBrush NoteAnnotationHeadingBrush =
            new(Color.FromRgb(0x5E, 0xFC, 0xFF));

        /// <summary>Flat note names for a bare MIDI number — the frozen source
        /// tones are plain pitch integers with no spelling of their own, so they
        /// are named the way an untouched <see cref="ZyNote"/> is.</summary>
        private static readonly string[] FlatPitchNames =
        {
            "C", "D♭", "D", "E♭", "E", "F", "G♭",
            "G", "A♭", "A", "B♭", "B"
        };

        /// <summary>
        /// True when this event carries note annotations the tab can show: a role
        /// record written by some describing vocabulary, or a provenance pointer
        /// into the composition's frozen source. False for every hand-drawn or
        /// imported note, every rest and artifact, and every note written before
        /// the record existed — for those the tab says there is none.
        /// </summary>
        private static bool HasNoteAnnotations(ChannelEvent evt)
            => IsSetByUser(evt)
               || (evt is ZyNote note
                   && (!note.Role.IsUntagged || note.Provenance.HasSource
                       || note.Annotation is not null
                       || note.AnalysisAnnotation is not null))
               // D483: an a-metric chant note (Solesmes, Semiological) carries the same
               // chant role record as a metric one and shows it the same way.
               || (evt is ZyAMNote amNote && !amNote.Role.IsUntagged);

        /// <summary>The ONE user-set state (D141 fourth amendment: created by
        /// the user and altered by the user are not differentiated).</summary>
        private static bool IsSetByUser(ChannelEvent evt)
            => evt.SourceKind == EventSourceKind.User || evt.AlteredByUser;

        /// <summary>
        /// The Annotations tab's help card, assembled WHILE the tab's lines are
        /// written (D292: the card is context-specific — it holds exactly the
        /// entries this event's tab shows). Each written line adds its heading
        /// and, indented under it, a brief description of the value displayed;
        /// the card text is put onto the tab when population finishes. Null
        /// outside a population pass.
        /// </summary>
        private System.Text.StringBuilder? _annotationCard;

        /// <summary>One card entry: the on-screen heading in bold, and indented
        /// under it the description of the displayed value (D292 form). A
        /// section heading takes a blank line above it.</summary>
        private void CardEntry(string heading, string? description, bool section = false)
        {
            if (_annotationCard == null || description == null) return;
            if (_annotationCard.Length > 0)
            {
                _annotationCard.Append('\n');
                if (section) _annotationCard.Append('\n');
            }
            _annotationCard.Append("**").Append(heading).Append("**\n  ").Append(description);
        }

        private void PopulateNoteAnnotationsTab(ChannelEvent evt)
        {
            var inlines = NoteAnnotationsParagraph.Inlines;
            inlines.Clear();

            bool hasData = HasNoteAnnotations(evt);
            if (!hasData)
            {
                ShowNoAnnotations("This event has no annotations.",
                    "The event carries no annotation record: the case for every imported note, and every rest and artifact the program made.");
                return;
            }

            _annotationCard = new System.Text.StringBuilder();

            bool wroteSection = false;
            if (IsSetByUser(evt))
            {
                AppendNoteAnnotationLine(inlines, "Set by user", "yes",
                    "The event was drawn by hand, or has been altered by hand since the composing process wrote it.");
                wroteSection = true;
            }

            if (evt is ZyAMNote amNote && !amNote.Role.IsUntagged)
            {
                if (wroteSection)
                    inlines.Add(new LineBreak());
                AppendRoleSection(inlines, amNote.Role, null, amNote.ProgenitorLink);
                FinishAnnotationCard();
                return;
            }

            if (evt is not ZyNote note) { FinishAnnotationCard(); return; }

            if (!note.Role.IsUntagged)
            {
                if (wroteSection)
                {
                    inlines.Add(new LineBreak());
                }
                AppendRoleSection(inlines, note.Role, note.Composition?.ThemeTable, note.ProgenitorLink,
                    cadenceToldBelow: note.Annotation?.Cadence is not null,
                    againstASuspension: note.Annotation?.Charges.Any(c => c.AgainstHeldTone) == true);
                wroteSection = true;
            }

            if (note.Annotation is { } placed)
            {
                if (placed.AboveFinal >= 0)
                {
                    if (wroteSection) inlines.Add(new LineBreak());
                    AppendPlaceSection(inlines, placed);
                    wroteSection = true;
                }
                if (placed.Cadence is { } cadence)
                {
                    if (wroteSection) inlines.Add(new LineBreak());
                    AppendCadenceSection(inlines, note, cadence, CounterpointNoteRole.Read(note.Role)?.Cadence);
                    wroteSection = true;
                }
            }

            if (note.Provenance.HasSource)
            {
                if (wroteSection)
                {
                    inlines.Add(new LineBreak());
                    inlines.Add(new LineBreak());
                }
                AppendProvenanceSection(inlines, note);
                wroteSection = true;
            }

            if (note.Annotation is { } annotation)
            {
                if (wroteSection)
                {
                    inlines.Add(new LineBreak());
                }
                AppendGenerationRecordSection(inlines, note, annotation);
                wroteSection = true;
            }

            if (note.AnalysisAnnotation is { } analysis)
            {
                if (wroteSection)
                {
                    inlines.Add(new LineBreak());
                    inlines.Add(new LineBreak());
                }
                AppendAnalysisSection(inlines, analysis);
            }

            FinishAnnotationCard();
        }

        /// <summary>Puts the assembled context-specific card onto the tab (its
        /// Title, SuppressionKey and IsGenerated stand in the XAML).</summary>
        private void FinishAnnotationCard()
        {
            FitAnnotationsPageWidth();
            if (_annotationCard == null) return;
            _annotationCard.Insert(0,
                "Any of this text can be selected with the pointer and copied from the right-click menu.\n\n");
            Help.HelpCard.SetText(NoteAnnotationsTab, _annotationCard.ToString());
            _annotationCard = null;
        }

        /// <summary>D429: the document's page is made exactly as wide as its
        /// longest line, so the lines stay unwrapped (his reading order,
        /// 2026-09-06: a wrapped line would move every value below it) and the
        /// horizontal bar appears only when the window is narrower than that.</summary>
        private void FitAnnotationsPageWidth()
        {
            var family = NoteAnnotationsDocument.FontFamily;
            var plain = new Typeface(family, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
            var bold = new Typeface(family, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
            double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            double widest = 0, line = 0;
            foreach (var inline in NoteAnnotationsParagraph.Inlines)
            {
                if (inline is LineBreak) { widest = Math.Max(widest, line); line = 0; continue; }
                if (inline is not Run run || run.Text.Length == 0) continue;
                var measured = new FormattedText(run.Text,
                    System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                    run.FontWeight == FontWeights.Bold ? bold : plain,
                    NoteAnnotationsDocument.FontSize, Brushes.White, pixelsPerDip);
                line += measured.WidthIncludingTrailingWhitespace;
            }
            widest = Math.Max(widest, line);
            var padding = NoteAnnotationsDocument.PagePadding;
            NoteAnnotationsDocument.PageWidth = Math.Ceiling(widest + padding.Left + padding.Right + 4);
        }

        /// <summary>
        /// The C90 generic analysis annotation's section: the provenance line
        /// naming the battery and run that wrote it, then the stored
        /// label-and-value lines VERBATIM — the record is display-shaped by
        /// ruling, so no wording lives here. Labels are padded to one shared
        /// column (the block's font is monospace), so every value starts at
        /// the same position and holds it from note to note — a writer that
        /// emits the same row set for every note gets stable columns (his
        /// order 2026-09-06 after scanning the cogency excerpts).
        /// </summary>
        private void AppendAnalysisSection(
            InlineCollection inlines, AnalysisAnnotation analysis)
        {
            AppendNoteAnnotationHeading(inlines, "Analysis",
                $"Rows written onto the note by an analysis run — this one by {analysis.Provenance}.");
            inlines.Add(new Run(analysis.Provenance) { Foreground = DimDescriptionBrush });
            inlines.Add(new LineBreak());
            int width = 0;
            foreach (var line in analysis.Lines)
                width = Math.Max(width, line.Label.Length);
            foreach (var line in analysis.Lines)
            {
                inlines.Add(new Run(line.Label.PadRight(width) + "  "));
                inlines.Add(new Run(line.Value) { Foreground = DimDescriptionBrush });
                inlines.Add(new LineBreak());
                CardEntry(line.Label, AnalysisRowDescription(line.Label));
            }
        }

        /// <summary>
        /// The card description of one analysis row, by its label. The rows are
        /// written by an analysis battery outside this dialog (C90 stores them
        /// display-shaped, labels included), so the descriptions here are a
        /// view-side table keyed by label — currently the harmonic-cogency
        /// battery's fixed row set, worded from that battery's own definitions.
        /// A label with no entry gets the loud no-description line, the same
        /// convention as the drawer help's missing-explanation bullet.
        /// </summary>
        internal static string AnalysisRowDescription(string label) => label switch
        {
            "Source" =>
                "The corpus passage the excerpt comes from: movement, measure and beat, and its mode on its final.",
            "Root" =>
                "The sonority's root as the root-authority reading hears it: pitch, quality, position in the bass, and the sonority's kind.",
            "Degree" =>
                "The root's height above the mode's final, in semitones.",
            "Authority" =>
                "How firmly the sonority's own construction names the sounding root, 0 to 1 — a complete sonority names its root outright, a bare dyad only as firmly as the corpus measured that dyad to imply it. Grades the score-read root above, not Hindemith's.",
            "Hindemith" =>
                "The root by Hindemith's interval-series method, whether it agrees with the authority reading, the rank of the interval it was read from (lower is felt more strongly), and its numeric strength.",
            "Dissonance release" =>
                "The kind of dissonance (suspension or appoggiatura) captured in the event before and released in this one; — when none is.",
            "Dissonant capture" =>
                "Whether a dissonance sounding in this event is released in the next one; — when none is. A dissonance released later, or within this same event, is not marked.",
            "Prospect" =>
                "How well this event fits what the style leads the ear to expect, given the two degrees before it, in bits over chance — higher fits better; 0 is no better than a blind guess among the twelve roots.",
            "Retrospect" =>
                "The same event's fit once what follows it is also known, in bits over chance — higher fits better.",
            "Revelation" =>
                "How much hindsight raises the fit (Retrospect minus Prospect), in bits: high means unexpected on arrival yet coherent once its consequences are heard.",
            "Piece so far" =>
                "The event's fit against the habits this piece itself has set up so far, in bits over chance — higher means the piece has made the move familiar.",
            "Events to close" =>
                "How many events remain before the phrase closes, and whether that close is a cadence or a pause.",
            _ => "No description is written for this entry yet.",
        };

        // ── C50 fifth amendment (2026-12-15): the note's place and its cadence ──

        /// <summary>Where the note stands: its phrase, its height above the mode's final, and
        /// above the lowest voice sounding when it is struck.</summary>
        private void AppendPlaceSection(InlineCollection inlines, NoteAnnotationRecord annotation)
        {
            AppendNoteAnnotationHeading(inlines, "Place in the music",
                "Where the note stands in the piece, in the [mode](glossary:modal-mode-modality-church-mode) and against the other voices.");
            if (annotation.Phrase > 0)
                AppendNoteAnnotationLine(inlines, "Phrase", annotation.Phrase.ToString(),
                    "The [phrase](glossary:phrase) of the piece the note lies in, counted from 1.");
            if (annotation.AboveFinal >= 0)
                AppendNoteAnnotationLine(inlines, "In the mode",
                    annotation.AboveFinal == 0 ? "the final" : $"{IntervalName(annotation.AboveFinal)} above the final",
                    "The note's height above the mode's [final](glossary:final-finalis), octaves left out.");
            if (annotation.AboveLowestVoice >= -1 || annotation.AboveLowestVoice == -3)
                AppendNoteAnnotationLine(inlines, "Against the lowest voice", annotation.AboveLowestVoice switch
                {
                    -3 => "no other voice sounds",
                    -1 => "this note is the lowest",
                    0 => "a unison",
                    var up when up % 12 == 0 => up == 12 ? "an octave above" : $"{up / 12} octaves above",
                    var up when up > 12 => $"{IntervalName(up % 12)} above, and {(up / 12 == 1 ? "an octave" : $"{up / 12} octaves")}",
                    var up => $"{IntervalName(up)} above",
                }, "The interval from the lowest voice sounding, when the note is struck, up to the note.");
        }

        /// <summary>The cadence the note stands in: where in it, and which kind it is.</summary>
        private void AppendCadenceSection(InlineCollection inlines, ZyNote note, NoteCadenceRecord cadence, CadenceRole? plannedRole)
        {
            string goal = CadenceGoalName(cadence);
            AppendNoteAnnotationHeading(inlines, "Cadence",
                "The [cadence](glossary:cadence-cadential-cadence-pattern-cadential-turn) the note stands in, read from the notes as they were generated.");
            AppendNoteAnnotationLine(inlines, "This note", CadencePlaceText(cadence), cadence.Place switch
            {
                NoteCadencePlace.Arrival => "The note is struck at the cadence's final event, the arrival.",
                NoteCadencePlace.HeldOverArrival => "The note was struck before the arrival and still sounds at it.",
                NoteCadencePlace.LastBeforeArrival => "The note leads straight to the arrival, the cadence's final event.",
                NoteCadencePlace.AfterArrival => "The note is struck after the arrival, while the cadence's last measure still runs.",
                _ => "The note belongs to the music that leads to the arrival, the cadence's final event.",
            });
            AppendNoteAnnotationLine(inlines, "Kind of cadence", CadenceKindText(cadence), CadenceKindDescription(cadence));
            AppendNoteAnnotationLine(inlines, "Lowest voice", cadence.Kind switch
            {
                NoteCadenceKind.LowestFromTheFifth => $"comes to {goal} from its fifth",
                NoteCadenceKind.LowestFromTheFourth => $"comes to {goal} from its fourth",
                NoteCadenceKind.LowestStepsDownAWholeTone => $"steps down a whole tone to {goal}",
                NoteCadenceKind.LowestStepsDownASemitone => $"steps down a semitone to {goal}",
                NoteCadenceKind.LowestRisesByStep => $"rises by step to {goal}",
                NoteCadenceKind.LowestByAnotherWay => $"comes to {goal} in another way",
                _ => $"does not come to {goal}",
            }, "How the lowest voice at the arrival comes to it.");
            AppendNoteAnnotationLine(inlines, "Goal note",
                cadence.GoalAboveFinal == 0 ? $"{goal}, the mode's final"
                    : $"{goal}, {IntervalName(cadence.GoalAboveFinal)} above the mode's final",
                "The note the cadence is directed to.");
            string where = cadence.EndsThePiece ? "the piece's last cadence"
                : cadence.AtALineEnding ? "where a voice's line ends, inside the piece"
                : "at the end of a phrase, inside the piece";
            AppendNoteAnnotationLine(inlines, "Where",
                ArrivalMeasure(note, cadence) is int measure ? $"arrives in measure {measure}, {where}" : where,
                "The measure of the arrival, and what ends there.");
            AppendNoteAnnotationLine(inlines, "Planned as",
                cadence.AtALineEnding ? "the close of one line" : cadence.Full ? "a full cadence" : "a light cadence",
                "How conclusive the cadence plan meant the cadence to be.");
            AppendNoteAnnotationLine(inlines, "This voice", CadenceVoicePartText(cadence, goal)
                + (cadence.SingsThrough ? ", and sings on" : ""),
                "What the note's voice does at the arrival.");
            if (plannedRole is { } role)
                AppendNoteAnnotationLine(inlines, "Planned role", CadenceRoleName(role),
                    CadenceRoleDescription(role, closes: false));
        }

        /// <summary>The name of the note a cadence is directed to.</summary>
        internal static string CadenceGoalName(NoteCadenceRecord cadence)
            => FlatPitchNames[((cadence.GoalPitchClass % 12) + 12) % 12];

        internal static string CadencePlaceText(NoteCadenceRecord cadence) => cadence.Place switch
        {
            NoteCadencePlace.Arrival => "the arrival (the final cadential event)",
            NoteCadencePlace.HeldOverArrival => "held over the arrival",
            NoteCadencePlace.LastBeforeArrival => "the approach, last note before the arrival",
            NoteCadencePlace.AfterArrival => "just after the arrival",
            _ => $"the approach, {cadence.NotesBeforeArrival} notes before the arrival",
        };

        /// <summary>The kind of cadence by its name alone.</summary>
        internal static string CadenceKindName(NoteCadenceRecord cadence)
            => cadence.Evaded ? "evaded cadence" : cadence.Kind switch
            {
                NoteCadenceKind.LowestFromTheFifth => "authentic cadence",
                NoteCadenceKind.LowestFromTheFourth => "plagal cadence",
                NoteCadenceKind.LowestStepsDownAWholeTone => "stepwise cadence (clausula vera)",
                NoteCadenceKind.LowestStepsDownASemitone => "Phrygian cadence",
                NoteCadenceKind.LowestRisesByStep => "cadence with the rising step lowest",
                NoteCadenceKind.LowestByAnotherWay => "of no standard kind",
                _ => "planned, but not completed",
            };

        /// <summary>Whether the cadence is weakened by a missing rising step. A plagal cadence has
        /// none; the others are weaker without it.</summary>
        private static bool LacksTheRisingStep(NoteCadenceRecord cadence)
            => !cadence.Suspension && !cadence.Evaded && !cadence.AVoiceRisesByStep
                && cadence.Kind is NoteCadenceKind.LowestFromTheFifth
                    or NoteCadenceKind.LowestStepsDownAWholeTone or NoteCadenceKind.LowestStepsDownASemitone;

        internal static string CadenceKindText(NoteCadenceRecord cadence)
            => CadenceKindName(cadence) + (cadence.Suspension ? ", with a suspension"
                : LacksTheRisingStep(cadence) ? ", no voice rising by step" : "");

        /// <summary>The cadence's name, linked to the Glossary entry that tells of it in the sense
        /// meant here. The word "cadence" by itself is not linked (D567 second amendment, his
        /// words: "a very common term, and we really don't need that linked here"); the whole
        /// name is, where the Glossary has an entry for it.</summary>
        private static string LinkedCadenceName(NoteCadenceRecord cadence, string name)
        {
            // D567 fourth amendment: the evaded cadence has an entry of its own.
            if (cadence.Evaded)
                return $"[{name}](glossary:evaded-cadence)";
            if (!cadence.Evaded && cadence.Kind == NoteCadenceKind.LowestFromTheFifth)
                return $"[{name}](glossary:authentic-cadence)";
            if (!cadence.Evaded && cadence.Kind == NoteCadenceKind.LowestStepsDownASemitone)
                return $"[{name}](glossary:phrygian-phrygian-dominant-phrygian-close)";
            if (!cadence.Evaded && cadence.Kind == NoteCadenceKind.LowestFromTheFourth)
                return $"[{name}](glossary:plagal)";
            return name.Replace("clausula vera", "[clausula vera](glossary:clausula-clausula-vera)");
        }

        /// <summary>The cadence in a few lines, as its box in the piano roll names it (C50 eighth
        /// amendment): its kind, goal note and measure; where in the piece it stands; its goal
        /// note's place in the mode; and the suspension before it, in the measure it stands in.
        /// Glossary words are written as links (<see cref="Help.GlossaryLinkedText"/>).</summary>
        internal static IReadOnlyList<string> CadenceLines(CompositionCadence found)
        {
            var cadence = found.Cadence;
            string goal = CadenceGoalName(cadence);
            bool reached = !cadence.Evaded && cadence.Kind is not (NoteCadenceKind.NotCompleted or NoteCadenceKind.LowestGoesElsewhere);
            string name = cadence.Kind == NoteCadenceKind.LowestByAnotherWay && reached
                ? "cadence of no standard kind" : CadenceKindName(cadence);
            var lines = new List<string>
            {
                $"{LinkedCadenceName(cadence, char.ToUpperInvariant(name[0]) + name[1..])}{(reached ? " on " : ", directed to ")}{goal}, measure {found.MeasureNumber}",
                cadence.EndsThePiece ? "The piece's last cadence"
                    : cadence.AtALineEnding ? "Inside the piece, where a voice's line ends"
                    : "Inside the piece, at the end of a [phrase](glossary:phrase)",
                cadence.GoalAboveFinal == 0 ? $"{goal} is the mode's [final](glossary:final-finalis)"
                    : $"{goal} is {IntervalName(cadence.GoalAboveFinal)} above the mode's [final](glossary:final-finalis), "
                        + FlatPitchNames[(((cadence.GoalPitchClass - cadence.GoalAboveFinal) % 12) + 12) % 12],
            };
            if (found.Suspension is { } held)
                lines.Add($"Prepared by a {(held.Figure is { } figure ? figure + " " : "")}[suspension](glossary:suspension) in measure {held.MeasureNumber}");
            else if (LacksTheRisingStep(cadence))
                lines.Add("No voice rises by step to " + goal);
            return lines;
        }

        private static string CadenceKindDescription(NoteCadenceRecord cadence) => cadence.Evaded
            ? "The cadence was prepared, and at the arrival it is turned away from its goal note."
            : cadence.Kind switch
            {
                NoteCadenceKind.LowestFromTheFifth => "The lowest voice falls a fifth or rises a fourth onto the goal note.",
                NoteCadenceKind.LowestFromTheFourth => "The lowest voice falls a fourth or rises a fifth onto the goal note.",
                NoteCadenceKind.LowestStepsDownAWholeTone => "The lowest voice steps down a whole tone onto the goal note.",
                NoteCadenceKind.LowestStepsDownASemitone => "The lowest voice steps down a semitone onto the goal note.",
                NoteCadenceKind.LowestRisesByStep => "The voice that rises by step onto the goal note is the lowest.",
                NoteCadenceKind.LowestByAnotherWay => "The lowest voice reaches the goal note, but not by one of the usual motions.",
                _ => "A cadence was planned here, and the notes generated do not make it.",
            };

        internal static string CadenceVoicePartText(NoteCadenceRecord cadence, string goal)
        {
            string arrives = cadence.ArrivalAboveGoal == 0 ? goal : $"{IntervalName(Math.Max(0, cadence.ArrivalAboveGoal))} above {goal}";
            return cadence.VoicePart switch
            {
                NoteCadenceVoicePart.RisesByStep => $"rises by step to {goal}",
                NoteCadenceVoicePart.FallsByStep => $"falls by step to {goal}",
                NoteCadenceVoicePart.ReachesTheGoal => $"arrives on {goal}",
                NoteCadenceVoicePart.StrikesAnotherNote => $"arrives on {arrives}",
                NoteCadenceVoicePart.HoldsOver => $"holds {arrives} over the arrival",
                _ => "rests at the arrival",
            };
        }

        /// <summary>The measure the cadence arrives in: that of the nearest note struck at this
        /// cadence's arrival in any voice. Null where the window knows no composition.</summary>
        private static int? ArrivalMeasure(ZyNote note, NoteCadenceRecord cadence)
        {
            if ((note.Composition ?? note.OwningBar?.OwningMeasure?.Composition) is not { } composition) return null;
            ZyNote? nearest = null;
            ulong least = ulong.MaxValue;
            foreach (var measure in composition.Measures)
                foreach (var other in measure.GetAllEvents().OfType<ZyNote>())
                {
                    if (other.Annotation?.Cadence is not { Place: NoteCadencePlace.Arrival } there
                        || there.Number != cadence.Number || there.GoalPitchClass != cadence.GoalPitchClass
                        || other.Tie.HasFlag(TieFlags.Left)) continue;
                    ulong apart = other.AbsoluteStartTime > note.AbsoluteStartTime
                        ? other.AbsoluteStartTime - note.AbsoluteStartTime : note.AbsoluteStartTime - other.AbsoluteStartTime;
                    if (apart < least) { least = apart; nearest = other; }
                }
            return nearest?.MeasureNumber;
        }

        /// <summary>The name of an interval of 0 to 11 semitones.</summary>
        private static string IntervalName(int semitones) => semitones switch
        {
            0 => "a unison",
            1 => "a minor second",
            2 => "a major second",
            3 => "a minor third",
            4 => "a major third",
            5 => "a fourth",
            6 => "a tritone",
            7 => "a fifth",
            8 => "a minor sixth",
            9 => "a major sixth",
            10 => "a minor seventh",
            _ => "a major seventh",
        };

        /// <summary>
        /// The C50 full annotation record's sections. The field classification
        /// of the second amendment lives HERE: the "Generation record" lines
        /// are the PEDAGOGICAL subset (why the note is placed where it is);
        /// the "Debugging" lines are the debugging fields, to be switched off
        /// in display when the debugging regime ends — the store never
        /// changes. The record describes the note AS GENERATED (third
        /// amendment): an edited note keeps its record, and the disagreement
        /// is shown, not repaired.
        /// </summary>
        private void AppendGenerationRecordSection(
            InlineCollection inlines, ZyNote note, NoteAnnotationRecord annotation)
        {
            AppendNoteAnnotationHeading(inlines, "Generation record",
                "Why the counterpoint engine placed the note as it did.");
            AppendNoteAnnotationLine(inlines, "Pitch binding", annotation.Binding switch
            {
                NoteBindingKind.CadencePin => "fixed by the cadence plan",
                NoteBindingKind.CadenceFormula => "a note of the cadence's formula",
                NoteBindingKind.ImitationPin => "fixed by the imitation plan",
                _ => "chosen freely by the search",
            }, annotation.Binding switch
            {
                NoteBindingKind.CadencePin =>
                    "The pitch was fixed in advance by the cadence plan; the search could not choose it.",
                NoteBindingKind.CadenceFormula =>
                    "The cadence's formula named the note; the search chose its octave or its rhythm.",
                NoteBindingKind.ImitationPin =>
                    "The pitch was fixed in advance by the imitation plan; the search could not choose it.",
                _ => "The pitch was the engine's own choice among the admissible candidates.",
            });
            if (annotation.WrittenAgainstGiven >= 0)
                AppendNoteAnnotationLine(inlines, "Written against",
                    $"given note {annotation.WrittenAgainstGiven + 1}",
                    "The note of the [given voice](glossary:given-voice) this note was composed against, counted from 1.");
            if (annotation.ShapeDrawn != 255)
                AppendNoteAnnotationLine(inlines, "Rhythm shape",
                    RhythmShapeName(annotation.ShapeDrawn),
                    "The rhythm figure the engine drew for this voice over that given note.");

            inlines.Add(new LineBreak());
            AppendNoteAnnotationHeading(inlines, "Debugging",
                "The engine's working numbers, kept while it is being tuned.");
            AppendNoteAnnotationLine(inlines, "Tension at admission",
                $"{annotation.TensionAtAdmission:F2} (ceiling {annotation.TensionCeiling:F2})",
                "The harmonic [tension](glossary:tension) measured when the note was accepted, beside the ceiling then in force.");
            if (annotation.Charges.Count == 0)
            {
                AppendNoteAnnotationLine(inlines, "Grammar charges", "none",
                    "The note was accepted carrying no rule penalties.");
            }
            else
            {
                AppendNoteAnnotationLine(inlines, "Grammar charges",
                    string.Join("; ", annotation.Charges
                        .Select(c => c.AgainstHeldTone
                            ? $"{c.RuleId} {c.Penalty:F2} (this note's strike against another voice's held tone — that tone's suspension, priced here)"
                            : $"{c.RuleId} {c.Penalty:F2}")),
                    "The rule penalties the note was accepted carrying: each rule's identifier and its price. A charge marked as a strike against another voice's held tone is that voice's suspension, whose price the striking note paid; the suspension itself is written on the held note.");
            }
            long currentStart = checked((long)note.AbsoluteStartTime);
            // Only a note the user has altered (2026-12-15): the later parts of a note tied over
            // a bar line stand after the start recorded, and read as changed until then.
            if (IsSetByUser(note) && annotation.DisagreesWith(note.MidiNoteNum, currentStart))
            {
                string generatedName =
                    $"{FlatPitchNames[((annotation.GeneratedPitch % 12) + 12) % 12]}"
                    + $"{(annotation.GeneratedPitch / 12) - 1}";
                AppendNoteAnnotationLine(inlines, "Changed since generation",
                    $"generated as {generatedName}, starting at "
                    + FormatQuarterUnitFraction((ulong)annotation.GeneratedStartChronons),
                    "The note has been edited since the engine wrote it; the pitch and start shown are what the engine generated.");
            }
        }

        /// <summary>The plain name of the engine's rhythm-shape value stored
        /// in the record's ShapeDrawn byte.</summary>
        private static string RhythmShapeName(byte shape) =>
            (Services.Generators.Counterpoint.JointVoiceSearch.GivenNoteRhythm)shape switch
            {
                Services.Generators.Counterpoint.JointVoiceSearch.GivenNoteRhythm.SingleNote => "one note on the given note",
                Services.Generators.Counterpoint.JointVoiceSearch.GivenNoteRhythm.TwoNotes => "two equal notes",
                Services.Generators.Counterpoint.JointVoiceSearch.GivenNoteRhythm.ThreeNotes => "three equal notes",
                Services.Generators.Counterpoint.JointVoiceSearch.GivenNoteRhythm.FourNotes => "four equal notes",
                Services.Generators.Counterpoint.JointVoiceSearch.GivenNoteRhythm.SuspensionAttack => "suspension attack (struck at the midpoint, held over)",
                Services.Generators.Counterpoint.JointVoiceSearch.GivenNoteRhythm.TwoNotesTied => "two minims, the second tied over (suspension preparation)",
                Services.Generators.Counterpoint.JointVoiceSearch.GivenNoteRhythm.RestThenNote => "rest, then one note struck at the midpoint",
                var other => other.ToString(),
            };

        private void AppendNoteAnnotationHeading(InlineCollection inlines, string text, string? describe = null)
        {
            inlines.Add(new Run(text) { Foreground = NoteAnnotationHeadingBrush, FontWeight = FontWeights.Bold });
            inlines.Add(new LineBreak());
            CardEntry(text, describe, section: true);
        }

        private void AppendNoteAnnotationLine(InlineCollection inlines, string label, string value, string? describe = null)
        {
            inlines.Add(new Run($"{label}: "));
            inlines.Add(new Run(value) { Foreground = DimDescriptionBrush });
            inlines.Add(new LineBreak());
            CardEntry(label, describe);
        }

        /// <summary>D483: one entry whose value runs over several short lines (the tab
        /// never wraps, D429); the lines after the first are indented under it.</summary>
        private void AppendNoteAnnotationLines(InlineCollection inlines, string label,
            System.Collections.Generic.IReadOnlyList<string> values, string? describe = null)
        {
            if (values.Count == 0) return;
            inlines.Add(new Run($"{label}: "));
            for (int i = 0; i < values.Count; i++)
            {
                if (i > 0) inlines.Add(new Run("        "));
                inlines.Add(new Run(values[i]) { Foreground = DimDescriptionBrush });
                inlines.Add(new LineBreak());
            }
            CardEntry(label, describe);
        }

        /// <summary>
        /// Writes the role record's own section. The payload bytes are read only
        /// through the vocabulary that wrote them (D124): the counterpoint view
        /// below, or the chant view (the chant half of the registry, drafted
        /// 2026-08-26). A figure membership is resolved against the
        /// composition's frozen theme table (D141) when that table is at hand,
        /// so the line names the theme itself; without it (asset mode, a legacy
        /// file) the line falls back to the bare ID.
        /// </summary>
        private void AppendRoleSection(
            InlineCollection inlines, NoteRoleRecord role,
            System.Collections.Generic.IReadOnlyList<ThemeTableEntry>? themeTable,
            ProgenitorLink? progenitorLink = null, bool cadenceToldBelow = false, bool againstASuspension = false)
        {
            AppendNoteAnnotationHeading(inlines, "Functional analysis",
                "The role the note plays in the musical grammar that composed it.");
            AppendNoteAnnotationLine(inlines, "Vocabulary", VocabularyName(role.Vocabulary),
                $"The entries of this section are read in the {VocabularyName(role.Vocabulary)} grammar's terms.");

            if (Services.Generators.GregorianChant.NoteRoles.ChantNoteRole.Read(role) is { } chantView)
            {
                AppendChantRoleLines(inlines, chantView, progenitorLink);
                return;
            }

            if (CounterpointNoteRole.Read(role) is not { } view)
                return;

            AppendNoteAnnotationLine(inlines, "Dissonance treatment",
                againstASuspension && view.Dissonance == DissonanceRole.None
                    ? "consonant, struck against a suspension" : DissonanceRoleMap.DisplayName(view.Dissonance),
                againstASuspension && view.Dissonance == DissonanceRole.None
                    ? "The note clashes only with a note another voice holds over; that note is the suspension."
                    : DissonanceDescription(view.Dissonance));

            // C50 fifth amendment: a note with a Cadence section has these told there.
            if (!cadenceToldBelow && view.Cadence is { } cadenceRole)
            {
                AppendNoteAnnotationLine(inlines, "Cadence role",
                    view.ClosesTheCadence
                        ? $"{CadenceRoleName(cadenceRole)} — {CadenceCloseName(cadenceRole)}"
                        : CadenceRoleName(cadenceRole),
                    CadenceRoleDescription(cadenceRole, view.ClosesTheCadence));
                AppendNoteAnnotationLine(inlines, "Cadence device",
                    view.Device == CadenceDevice.Suspension ? "suspension" : "none",
                    view.Device == CadenceDevice.Suspension
                        ? "The cadence is made with a suspension — a tone held over and resolved by step."
                        : "The cadence carries no suspension.");
            }

            if (view.Figure is { } figureKind)
            {
                int id = view.FigureIndex;
                AppendNoteAnnotationLine(inlines, "Theme member",
                    themeTable != null && id >= 0 && id < themeTable.Count
                        ? $"{FigureKindName(figureKind)} — {themeTable[id].Name} (theme ID {id})"
                        : $"{FigureKindName(figureKind)} (theme ID {id})",
                    "The theme whose statement this note belongs to, and the part of the statement it sits in.");
            }

            // Ruling C106 and its first amendment: the point of imitation the
            // note belongs to identifies itself here.
            if (view.Entry is { } entry)
            {
                string place = entry.PreStatement
                    ? "the pre-statement in the breath before the point"
                    : entry.Distance == 0
                        ? "the first entry, at the point's start"
                        : $"entry {entry.Ordinal + 1} of {entry.Count}, entering {entry.Distance} given note{(entry.Distance == 1 ? "" : "s")} after the point's start";
                AppendNoteAnnotationLine(inlines, "Point of imitation",
                    $"point {entry.Point} — {place}"
                    + (entry.FirstAppearance ? "; the soggetto's first appearance in the piece" : ""),
                    "Which [point of imitation](glossary:imitation-point-of-imitation-subject-fugal) this note was planned in, which of the point's entries it belongs to, and how far after the point's start that entry comes.");
                string became = entry.State switch
                {
                    ImitationEntryState.Realized => "realized as planned",
                    ImitationEntryState.Abandoned =>
                        $"abandoned — {RefusalCodes.DisplayName(entry.Refusal)}; the voice sings freely here",
                    ImitationEntryState.Unrealized => "the entry stands, but its statement was not realized as planned",
                    _ => "",
                };
                AppendNoteAnnotationLine(inlines, "Statement", became,
                    "What became of the planned statement: realized (every planned tone at its planned pitch), abandoned (with the rule that refused its pinned tone, or the search death that gave it up), or standing with some planned tone's pitch changed.");
            }
        }

        /// <summary>The card description of the displayed dissonance-treatment
        /// value (D292: describe the value shown, not the entry in general).</summary>
        private static string DissonanceDescription(DissonanceRole role) => role switch
        {
            DissonanceRole.PassingTone =>
                "A [passing tone](glossary:passing-tone): a [dissonance](glossary:consonance-consonant-dissonance-dissonant) crossed by step between two consonances.",
            DissonanceRole.NeighborTone =>
                "A [neighbor tone](glossary:neighbor-tone-passing-tone-anticipation): a stepwise [dissonance](glossary:consonance-consonant-dissonance-dissonant) that leaves a consonance and returns to the same tone.",
            DissonanceRole.Cambiata =>
                "The dissonant second tone of the [nota cambiata](glossary:cambiata-nota-cambiata) figure, left by a downward third and repaired by step.",
            DissonanceRole.EscapeTone =>
                "An [escape tone](glossary:escape-tone): a [dissonance](glossary:consonance-consonant-dissonance-dissonant) approached by step and left by leap in the opposite direction.",
            DissonanceRole.Anticipation =>
                "An [anticipation](glossary:neighbor-tone-passing-tone-anticipation): the note sounds, early, the consonant tone its voice is about to arrive on — dissonant until the harmony changes under it.",
            DissonanceRole.Suspension76 or DissonanceRole.Suspension43
                or DissonanceRole.Suspension23 or DissonanceRole.Suspension98 =>
                "A [suspension](glossary:suspension): the tone is held over from the previous consonance, or struck again at the same pitch, sounds the first-named interval as a dissonance against the voice that strikes or stands under it, and resolves by step to the second.",
            DissonanceRole.Unlicensed =>
                "A [dissonance](glossary:consonance-consonant-dissonance-dissonant) matching none of the sanctioned figures, admitted carrying its grammar charge.",
            DissonanceRole.CadentialTritone =>
                "One of the two notes of the cadence's [tritone](glossary:tritone): the cadence's leading note, or the note of another voice that sounds a tritone from the leading note while it sounds. The leading note goes up a semitone onto the closing tone.",
            _ => "The note is [consonant](glossary:consonance-consonant-dissonance-dissonant) against the voices sounding with it.",
        };

        /// <summary>The card description of the displayed cadence-role value.</summary>
        private static string CadenceRoleDescription(CadenceRole role, bool closes)
        {
            string voice = role switch
            {
                CadenceRole.Cantizans =>
                    "The cadence voice that rises by step onto the final (the clausula [cantizans](glossary:cantizans)).",
                CadenceRole.Basizans =>
                    "The bass cadence voice, leaping onto the final (the clausula [basizans](glossary:basizans)).",
                CadenceRole.Altizans =>
                    "The cadence voice arriving on the tone that completes the final sonority, normally the fifth (the clausula altizans).",
                CadenceRole.StepClose =>
                    "A voice closing on the final by plain stepwise arrival, without the cantizans's own figure.",
                _ => "The melodic function this note carries inside the cadence.",
            };
            return closes ? voice + " This note is the arrival itself." : voice;
        }

        /// <summary>
        /// Writes the chant vocabulary's role lines: melodic function, supply
        /// origin, cadential standing (with the position inside an authored
        /// formula when the note sits in one), the repercussion-repetition
        /// mark, and the note's structural flags. All wording is regenerated
        /// from the enums at read time — nothing textual is stored (D124).
        /// </summary>
        private void AppendChantRoleLines(
            InlineCollection inlines,
            Services.Generators.GregorianChant.NoteRoles.ChantNoteRole view,
            ProgenitorLink? progenitorLink = null)
        {
            // D483: where the note came from and why it was chosen, first, in plain words.
            AppendNoteAnnotationLine(inlines, "Source",
                Services.Generators.GregorianChant.NoteRoles.ChantNoteExplanation.Source(view, progenitorLink),
                "Where the note came from: which of the chant engine's supplies made it, and in what kind of word.");
            AppendNoteAnnotationLines(inlines, "Why chosen",
                Services.Generators.GregorianChant.NoteRoles.ChantNoteExplanation.Why(view, progenitorLink),
                "What the note does in the music: the cadence it arrives at, leads into, approaches or ornaments; "
                + "what it is in the mode (the final, the reciting tone); the word accent it carries; the opening it "
                + "begins; the final it steps on to; the note it strikes again. Not shown when the note has none of these.");

            AppendNoteAnnotationLine(inlines, "Melodic function", view.Function switch
            {
                Services.Generators.GregorianChant.NoteRoles.ChantMelodicFunction.RecitationTone => "recitation tone",
                Services.Generators.GregorianChant.NoteRoles.ChantMelodicFunction.OpeningTone => "opening tone",
                Services.Generators.GregorianChant.NoteRoles.ChantMelodicFunction.CadenceTone => "cadence tone",
                _ => "free tone",
            }, view.Function switch
            {
                Services.Generators.GregorianChant.NoteRoles.ChantMelodicFunction.RecitationTone =>
                    "The tone recites: it carries the text on the mode's reciting pitch.",
                Services.Generators.GregorianChant.NoteRoles.ChantMelodicFunction.OpeningTone =>
                    "A tone of the phrase's opening figure.",
                Services.Generators.GregorianChant.NoteRoles.ChantMelodicFunction.CadenceTone =>
                    "A tone of the phrase's cadence.",
                _ => "A tone bound to no recitation, opening, or cadence function.",
            });

            AppendNoteAnnotationLine(inlines, "Origin", view.Origin switch
            {
                Services.Generators.GregorianChant.NoteRoles.ChantNoteOrigin.StochasticWalker => "stochastic walker",
                Services.Generators.GregorianChant.NoteRoles.ChantNoteOrigin.AuthoredCell => "authored cell",
                Services.Generators.GregorianChant.NoteRoles.ChantNoteOrigin.CorpusFragment => "corpus fragment (centonization)",
                Services.Generators.GregorianChant.NoteRoles.ChantNoteOrigin.CorpusWordQuery => "word store",
                Services.Generators.GregorianChant.NoteRoles.ChantNoteOrigin.FormulaMemoryReplay => "formula-memory replay",
                Services.Generators.GregorianChant.NoteRoles.ChantNoteOrigin.CanonicalCadenceDescent => "canonical cadence descent",
                Services.Generators.GregorianChant.NoteRoles.ChantNoteOrigin.ElaborationInserted
                    => view.IsQuickDeliveryOrnament
                        ? "elaboration-inserted ornament (quick delivery)"
                        : "elaboration-inserted ornament (syllable-paced)",
                Services.Generators.GregorianChant.NoteRoles.ChantNoteOrigin.WordProfile => "word profile",
                Services.Generators.GregorianChant.NoteRoles.ChantNoteOrigin.FinalisBridge => "step to the final (added)",
                Services.Generators.GregorianChant.NoteRoles.ChantNoteOrigin.CorpusClosingWord => "closing word of a real antiphon",
                _ => "not recorded",
            }, view.Origin switch
            {
                Services.Generators.GregorianChant.NoteRoles.ChantNoteOrigin.StochasticWalker =>
                    "The tone was produced by the stochastic walker, the engine's interval-governed melodic walk.",
                Services.Generators.GregorianChant.NoteRoles.ChantNoteOrigin.AuthoredCell =>
                    "The tone comes from one of the authored melodic cells.",
                Services.Generators.GregorianChant.NoteRoles.ChantNoteOrigin.CorpusFragment =>
                    "The tone comes from a corpus fragment placed whole (centonization).",
                Services.Generators.GregorianChant.NoteRoles.ChantNoteOrigin.CorpusWordQuery =>
                    "The word is a real chant word drawn whole from the word store (the Realization Vector's Centonization end).",
                Services.Generators.GregorianChant.NoteRoles.ChantNoteOrigin.FormulaMemoryReplay =>
                    "The tone replays a formula this chant has already sung.",
                Services.Generators.GregorianChant.NoteRoles.ChantNoteOrigin.CanonicalCadenceDescent =>
                    "The tone belongs to the canonical stepwise descent onto the cadence.",
                Services.Generators.GregorianChant.NoteRoles.ChantNoteOrigin.ElaborationInserted =>
                    "The tone was inserted by the elaboration pass as an ornament, at the pacing named.",
                Services.Generators.GregorianChant.NoteRoles.ChantNoteOrigin.WordProfile =>
                    "The tone was made from the word profile measured from the real chants: its word's shape, its fill and, in a cadence word, its closing figure.",
                Services.Generators.GregorianChant.NoteRoles.ChantNoteOrigin.FinalisBridge =>
                    "The tone was added after the word's own notes, by step, so that a word that must end on the final does.",
                Services.Generators.GregorianChant.NoteRoles.ChantNoteOrigin.CorpusClosingWord =>
                    "The closing word is written as a real antiphon wrote it: drawn from the corpus's closing words of the mode that follow the same note the word before ends on (D529 first amendment).",
                _ =>"Which of the chant engine's supplies produced the tone was not recorded.",
            });

            if (view.CadentialRole is { } cadentialRole)
            {
                AppendNoteAnnotationLine(inlines, "Cadential standing", cadentialRole switch
                {
                    Services.Generators.GregorianChant.Cadence.CadentialEventRole.Mediatio => "mediatio (principal medial articulation)",
                    Services.Generators.GregorianChant.Cadence.CadentialEventRole.Terminatio => "terminatio (final resolution)",
                    _ => "internal cadential event",
                }, cadentialRole switch
                {
                    Services.Generators.GregorianChant.Cadence.CadentialEventRole.Mediatio =>
                        "The tone stands in the mediatio, the principal articulation at the phrase's midpoint.",
                    Services.Generators.GregorianChant.Cadence.CadentialEventRole.Terminatio =>
                        "The tone stands in the terminatio, the phrase's final resolution.",
                    _ => "The tone stands in a cadential event inside the phrase, neither its mediatio nor its terminatio.",
                });
            }

            if (view.FormulaPosition > 0)
                AppendNoteAnnotationLine(inlines, "Formula position",
                    view.Origin == Services.Generators.GregorianChant.NoteRoles.ChantNoteOrigin.WordProfile
                        ? $"note {view.FormulaPosition} of the closing figure"
                        : $"note {view.FormulaPosition} of the authored cadence formula",
                    "Where the tone stands, counted from 1, inside the authored cadence formula or the closing figure it was placed from.");

            if (view.IsRepercussionRepetition)
                AppendNoteAnnotationLine(inlines, "Repercussion",
                    "repetition sounding (bistropha/tristropha tail), not a new skeleton pitch",
                    "The tone re-strikes the pitch before it as a repercussion, not a new melodic step.");

            if (view.NoteFlags != DataAnalytics.Tonal.ChantNoteFlags.None)
                AppendNoteAnnotationLine(inlines, "Structural flags",
                    ChantNoteFlagsText(view.NoteFlags),
                    "The boundary and accent marks the analysis stamped on the tone; every mark named is set.");
        }

        /// <summary>Readable listing of the set ChantNoteFlags bits, in the
        /// enum's own order.</summary>
        private static string ChantNoteFlagsText(DataAnalytics.Tonal.ChantNoteFlags flags)
        {
            var parts = new System.Collections.Generic.List<string>();
            void Add(DataAnalytics.Tonal.ChantNoteFlags bit, string name)
            {
                if ((flags & bit) != 0) parts.Add(name);
            }
            Add(DataAnalytics.Tonal.ChantNoteFlags.StartOfNeume, "starts a neume");
            Add(DataAnalytics.Tonal.ChantNoteFlags.StartOfSyllable, "starts a syllable");
            Add(DataAnalytics.Tonal.ChantNoteFlags.StartOfWord, "starts a word");
            Add(DataAnalytics.Tonal.ChantNoteFlags.StartOfPhrase, "starts a phrase");
            Add(DataAnalytics.Tonal.ChantNoteFlags.AccentWord, "word accent");
            Add(DataAnalytics.Tonal.ChantNoteFlags.AccentPhrase, "phrase accent");
            Add(DataAnalytics.Tonal.ChantNoteFlags.AccentMelodic, "melodic accent");
            Add(DataAnalytics.Tonal.ChantNoteFlags.CadenceFinal, "final cadence");
            Add(DataAnalytics.Tonal.ChantNoteFlags.CadenceConfinal, "confinal cadence");
            Add(DataAnalytics.Tonal.ChantNoteFlags.CadenceInternal, "internal cadence");
            Add(DataAnalytics.Tonal.ChantNoteFlags.Liquescent, "liquescent");
            Add(DataAnalytics.Tonal.ChantNoteFlags.Quilisma, "quilisma");
            Add(DataAnalytics.Tonal.ChantNoteFlags.Oriscus, "oriscus");
            Add(DataAnalytics.Tonal.ChantNoteFlags.MelodyPeak, "melody peak");
            Add(DataAnalytics.Tonal.ChantNoteFlags.MelodyValley, "melody valley");
            Add(DataAnalytics.Tonal.ChantNoteFlags.CadenceTenor, "tenor cadence");
            return string.Join(", ", parts);
        }

        /// <summary>
        /// Writes the provenance section: the intended relation to the source
        /// tone, and the tone itself out of the composition's frozen source list
        /// when that list is at hand (it is absent in asset mode, where the note
        /// has no owning composition).
        /// </summary>
        private void AppendProvenanceSection(InlineCollection inlines, ZyNote note)
        {
            AppendNoteAnnotationHeading(inlines, "Provenance",
                "Which tone of the composition's frozen source melody this note descends from.");
            AppendNoteAnnotationLine(inlines, "Relation to source", RelationName(note.Provenance.Relation),
                RelationDescription(note.Provenance.Relation));

            int index = note.Provenance.SourceIndex;
            var source = note.Composition?.CantusSource;
            if (source == null || index < 0 || index >= source.Count)
            {
                AppendNoteAnnotationLine(inlines, "Source tone", $"index {index}",
                    "The source tone's position in the frozen source list; the tone itself is not at hand here.");
                return;
            }

            var tone = source[index];
            string pitchName = $"{FlatPitchNames[((tone.Pitch % 12) + 12) % 12]}{(tone.Pitch / 12) - 1}";
            // The frozen source carries no bar structure, so the tone is placed by
            // its distance from the start in quarter-note units rather than by a
            // measure number, and raw chronon counts are kept out of the reading.
            var length = FormatDurationDisplay(tone.DurationChronons, useRestSymbol: false);
            string lengthText = string.IsNullOrEmpty(length.Symbol)
                ? FormatQuarterUnitFraction(tone.DurationChronons)
                : length.Description;
            AppendNoteAnnotationLine(inlines, "Source tone",
                $"index {index} — {pitchName}, {lengthText}, starting at "
                + FormatQuarterUnitFraction(tone.StartChronons),
                "The source tone itself: its position in the source list, its pitch, its length, and where it starts, in quarter-note units.");
        }

        /// <summary>The card description of the displayed relation-to-source value.</summary>
        private static string RelationDescription(SourceRelationKind relation) => relation switch
        {
            SourceRelationKind.Identical =>
                "The note keeps its source tone's pitch unchanged.",
            SourceRelationKind.Rescaled =>
                "The note keeps its source tone's pitch; its length was rescaled.",
            SourceRelationKind.Transposed =>
                "The note carries its source tone moved to another pitch.",
            SourceRelationKind.Elaborated =>
                "The note was added around its source tone by elaboration.",
            SourceRelationKind.ModifiedAtDeadEnd =>
                "The note was altered away from its source tone when the search reached a dead end.",
            SourceRelationKind.Merged =>
                "The note stands for a run of repeated source tones merged into one.",
            SourceRelationKind.LengthenedForCadence =>
                "The note keeps its source tone's pitch; it was lengthened to a semibreve so that the cadence's suspension is sung against it.",
            SourceRelationKind.LengthenedBeforeCadence =>
                "The note keeps its source tone's pitch; it was lengthened to a minim or a semibreve so that the next note, which the cadence's suspension is sung against, begins a bar.",
            _ => "How the note relates to the source tone it descends from.",
        };

        private static string VocabularyName(RoleVocabulary vocabulary) => vocabulary switch
        {
            RoleVocabulary.Chant => "chant",
            RoleVocabulary.Counterpoint => "counterpoint",
            _ => "untagged",
        };

        /// <summary>What the tone a plan CLOSES ON is, per role (his ruling
        /// 2026-08-21): the cantizans, the bass close and the stepwise close
        /// all arrive on the cadence's final, so their arrival reads "target
        /// final"; the altizans arrives on the tone completing the final
        /// sonority — normally the fifth — which is not the final, so its
        /// arrival is named for what it is instead.</summary>
        private static string CadenceCloseName(CadenceRole role) => role switch
        {
            CadenceRole.Altizans => "arrival tone, completing the final sonority",
            _ => "target final",
        };

        private static string CadenceRoleName(CadenceRole role) => role switch
        {
            CadenceRole.Cantizans => "cantizans",
            CadenceRole.Basizans => "basizans",
            CadenceRole.Altizans => "altizans",
            CadenceRole.StepClose => "step close",
            _ => role.ToString(),
        };

        private static string FigureKindName(FigureKind kind) => kind switch
        {
            FigureKind.Soggetto => "soggetto",
            FigureKind.HeadCell => "head cell",
            FigureKind.TailCell => "tail cell",
            FigureKind.InteriorSegment => "interior segment",
            _ => kind.ToString(),
        };

        private static string RelationName(SourceRelationKind relation) => relation switch
        {
            SourceRelationKind.Identical => "identical",
            SourceRelationKind.Rescaled => "rescaled",
            SourceRelationKind.Transposed => "transposed",
            SourceRelationKind.Elaborated => "elaborated",
            SourceRelationKind.ModifiedAtDeadEnd => "modified at a dead end",
            SourceRelationKind.Merged => "merged run of repeated tones",
            SourceRelationKind.LengthenedForCadence => "lengthened for the cadence's suspension",
            SourceRelationKind.LengthenedBeforeCadence => "lengthened to bring the cadence's suspension to a bar's start",
            _ => "none",
        };

        // ────────────────────────────────────────────────────────────
        //  Duration buttons
        // ────────────────────────────────────────────────────────────

        private static readonly (int BaseNote, string Label)[] DurationValues =
        [
            (128, "\U0001D163"),  // 128th
            (64,  "\U0001D162"),  // 64th
            (32,  "\U0001D161"),  // 32nd
            (16,  "\U0001D160"),  // 16th
            (8,   "\u266A"),      // 8th
            (4,   "\u2669"),      // Quarter
            (2,   "\U0001D15E"),  // Half
            (1,   "\U0001D15D"),  // Whole
        ];

        // Standard duration-button colors. The selected button is indicated by
        // swapping its border to the app's standard highlight color.
        private static readonly SolidColorBrush DurationButtonBackground =
            new(Color.FromRgb(0, 0, 0));
        private static readonly SolidColorBrush DurationButtonBorder =
            new(Color.FromRgb(80, 80, 80));
        private static readonly SolidColorBrush DurationButtonSelectedBorder =
            new(Color.FromRgb(0x3C, 0xAB, 0xAD));

        private void BuildDurationButtons(ChannelEvent evt)
        {
            DurationButtonsPanel.Children.Clear();

            var currentChronons = evt.MetricChronons ?? 0UL;
            var currentMetric = ChrononTime.ToMetricLength(currentChronons);

            foreach (var (baseNote, label) in DurationValues)
            {
                var metric = new MetricLength(baseNote);
                bool isSelected = baseNote == currentMetric.BaseNote;
                var btn = new Button
                {
                    Content = label,
                    Tag = metric,
                    FontFamily = SymbolFontFamily,
                    FontSize = 16,
                    Width = 28,
                    Height = 28,
                    Margin = new Thickness(2),
                    Padding = new Thickness(0),
                    Background = DurationButtonBackground,
                    Foreground = Brushes.White,
                    BorderBrush = isSelected ? DurationButtonSelectedBorder : DurationButtonBorder,
                    BorderThickness = new Thickness(isSelected ? 2 : 1),
                };
                btn.Click += DurationButton_Click;
                DurationButtonsPanel.Children.Add(btn);
            }

            // Single dot button
            var dot1Btn = new Button
            {
                Content = "·",
                Tag = 1,
                FontFamily = SymbolFontFamily,
                FontSize = 16,
                Width = 28,
                Height = 28,
                Margin = new Thickness(2),
                Padding = new Thickness(0),
                Background = DurationButtonBackground,
                Foreground = Brushes.White,
                BorderBrush = DurationButtonBorder,
                BorderThickness = new Thickness(1),
            };
            dot1Btn.Click += DotButton_Click;
            DurationButtonsPanel.Children.Add(dot1Btn);

            // Double dot button
            var dot2Btn = new Button
            {
                Content = "··",
                Tag = 2,
                FontFamily = SymbolFontFamily,
                FontSize = 16,
                Width = 28,
                Height = 28,
                Margin = new Thickness(2),
                Padding = new Thickness(0),
                Background = DurationButtonBackground,
                Foreground = Brushes.White,
                BorderBrush = DurationButtonBorder,
                BorderThickness = new Thickness(1),
            };
            dot2Btn.Click += DotButton_Click;
            DurationButtonsPanel.Children.Add(dot2Btn);

            HighlightActiveDotButton(currentChronons);
        }

        private void DurationButton_Click(object sender, RoutedEventArgs e)
        {
            if (_currentEvent == null || sender is not Button btn || btn.Tag is not MetricLength metric) return;

            // Check if a dot button is active
            int dots = GetActiveDots();
            var dottedMetric = dots > 0 ? new MetricLength(metric.BaseNote, dots) : metric;
            ulong newChronons = dottedMetric.GetDurationInChronons();
            if (newChronons == 0) return;

            BeginUserEdit("Change duration");
            ulong oldChronons = _currentEvent.MetricChronons ?? 0UL;

            _currentEvent.MetricChronons = newChronons;
            if (newChronons != oldChronons)
                _currentEvent.AlteredByUser = true; // D141

            if (newChronons < oldChronons)
            {
                var filler = BuildGapFiller(newChronons, oldChronons);
                RestInsertRequested?.Invoke(this, filler);
            }
            else if (newChronons > oldChronons)
            {
                RestConsumeRequested?.Invoke(this, (_currentEvent, newChronons - oldChronons));
            }

            _populating = true;
            try { BuildReadOnlyInlines(_currentEvent); BuildDurationButtons(_currentEvent); }
            finally { _populating = false; }
            EventPropertyChanged?.Invoke(this, _currentEvent);
            EndUserEdit(_currentEvent);
        }

        private void DotButton_Click(object sender, RoutedEventArgs e)
        {
            if (_currentEvent == null || sender is not Button btn || btn.Tag is not int dots) return;

            // Toggle: if already active, deactivate
            int currentDots = GetActiveDots();
            int newDots = currentDots == dots ? 0 : dots;

            // Re-apply with the currently selected base note
            var currentMetric = ChrononTime.ToMetricLength(_currentEvent.MetricChronons ?? 0UL);
            var newMetric = newDots > 0 ? new MetricLength(currentMetric.BaseNote, newDots) : new MetricLength(currentMetric.BaseNote);
            ulong newChronons = newMetric.GetDurationInChronons();
            if (newChronons == 0) return;

            BeginUserEdit("Change dots");
            ulong oldChronons = _currentEvent.MetricChronons ?? 0UL;
            _currentEvent.MetricChronons = newChronons;
            if (newChronons != oldChronons)
                _currentEvent.AlteredByUser = true; // D141

            if (newChronons < oldChronons)
            {
                var filler = BuildGapFiller(newChronons, oldChronons);
                RestInsertRequested?.Invoke(this, filler);
            }
            else if (newChronons > oldChronons)
            {
                RestConsumeRequested?.Invoke(this, (_currentEvent, newChronons - oldChronons));
            }

            _populating = true;
            try { BuildReadOnlyInlines(_currentEvent); BuildDurationButtons(_currentEvent); }
            finally { _populating = false; }
            EventPropertyChanged?.Invoke(this, _currentEvent);
            EndUserEdit(_currentEvent);
        }

        /// <summary>
        /// Builds a properly-positioned <see cref="ZyArtifact"/> to fill the gap left
        /// behind when the current event's duration shrinks from <paramref name="oldChronons"/>
        /// down to <paramref name="newChronons"/>. The filler is placed immediately after
        /// the (now-shorter) current event, in the same channel and measure.
        /// </summary>
        private ZyArtifact BuildGapFiller(ulong newChronons, ulong oldChronons)
        {
            ulong gapDuration = oldChronons - newChronons;
            ulong gapAbsStart = _currentEvent!.AbsoluteStartTime + newChronons;
            ulong gapRelStart = _currentEvent.StartTime + newChronons;
            return new ZyArtifact(gapRelStart, gapDuration, _currentEvent.Channel)
            {
                AbsoluteStartTime = gapAbsStart,
                MeasureNumber = _currentEvent.MeasureNumber,
                Composition = _currentEvent.Composition
            };
        }

        private int GetActiveDots()
        {
            foreach (var child in DurationButtonsPanel.Children)
            {
                if (child is Button btn && btn.Tag is int dots)
                {
                    if (btn.BorderBrush is SolidColorBrush scb &&
                        scb.Color == DurationButtonSelectedBorder.Color)
                        return dots;
                }
            }
            return 0;
        }

        private void HighlightActiveDotButton(ulong currentChronons)
        {
            var currentMetric = ChrononTime.ToMetricLength(currentChronons);
            int activeDots = currentMetric.Dots;

            foreach (var child in DurationButtonsPanel.Children)
            {
                if (child is Button btn && btn.Tag is int dots)
                {
                    bool isSelected = dots == activeDots && activeDots > 0;
                    btn.BorderBrush = isSelected ? DurationButtonSelectedBorder : DurationButtonBorder;
                    btn.BorderThickness = new Thickness(isSelected ? 2 : 1);
                }
            }
        }

        // ────────────────────────────────────────────────────────────
        //  Edit handlers
        // ────────────────────────────────────────────────────────────

        private void TypeCombo_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            // The TypeCombo must not respond to Left/Right; those keys are reserved
            // for navigating between events via the dialog's outer key handler.
            if (e.Key == Key.Left || e.Key == Key.Right)
                e.Handled = true;
        }

        /// <summary>
        /// A kind picked in the Type list is asked of the event shown, or of every event of
        /// the group shown (D452); the owner makes the change and points this window at the
        /// result. Since D452 the window builds no replacement itself: a rest or an artifact
        /// becomes a note at the pitch of the note before it on its channel, else of the first
        /// note after it, else middle C (fourth amendment; until D452 it always became middle
        /// C, velocity 100).
        /// </summary>
        private void TypeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_populating) return;
            if (TypeCombo.SelectedItem is not string selectedType) return;
            EventKind target = selectedType switch
            {
                "Note" => EventKind.Note,
                "Rest" => EventKind.Rest,
                _ => EventKind.Artifact
            };

            IReadOnlyList<ChannelEvent>? events = _group
                ?? (_currentEvent != null ? new[] { _currentEvent } : null);
            if (events == null || events.Count == 0) return;
            if (_group == null && EventKindChange.KindOf(_currentEvent!) == target) return;

            KindChangeRequested?.Invoke(this, (events, target));
        }

        private void PitchBox_LostFocus(object sender, RoutedEventArgs e)
        {
            if (_populating || _currentEvent is not ZyNote note) return;
            if (int.TryParse(PitchBox.Text, out int pitch))
            {
                pitch = Math.Clamp(pitch, 0, 127);
                BeginUserEdit("Change pitch");
                if (pitch != note.MidiNoteNum)
                    note.AlteredByUser = true; // D141
                note.MidiNoteNum = pitch;
                PitchBox.Text = pitch.ToString();
                PitchLabel.Text = note.GetNoteNameUnicode();
                EventPropertyChanged?.Invoke(this, note);
                EndUserEdit(note);
            }
            else
            {
                PitchBox.Text = note.MidiNoteNum.ToString();
            }
        }

        private void VelocityBox_LostFocus(object sender, RoutedEventArgs e)
        {
            if (_populating || _currentEvent is not ZyNote note) return;
            if (int.TryParse(VelocityBox.Text, out int velocity))
            {
                velocity = Math.Clamp(velocity, 0, 127);
                BeginUserEdit("Change velocity");
                // Route the edit to the shaped envelope when available (matching the
                // velocity lane) so display, lane, and playback stay in agreement;
                // otherwise write the intrinsic velocity (legacy).
                int before = EffectiveVelocityProvider?.Invoke(note) ?? note.Velocity;
                if (EffectiveVelocitySetter is { } setVelocity)
                    setVelocity(note, velocity);
                else
                    note.Velocity = velocity;
                int after = EffectiveVelocityProvider?.Invoke(note) ?? note.Velocity;
                if (after != before)
                    note.AlteredByUser = true; // D141: no change, no mark
                VelocityBox.Text = after.ToString();
                EventPropertyChanged?.Invoke(this, note);
                EndUserEdit(note);
            }
            else
            {
                VelocityBox.Text = (EffectiveVelocityProvider?.Invoke(note) ?? note.Velocity).ToString();
            }
        }

        private void TieCheck_Changed(object sender, RoutedEventArgs e)
        {
            if (_populating || _currentEvent is not ZyNote note) return;
            BeginUserEdit("Change tie");

            // Validate: if tying right, a same-pitch note must follow;
            // if tying left, a same-pitch note must precede.
            bool wantLeft = TiedLeftCheck.IsChecked == true;
            bool wantRight = TiedRightCheck.IsChecked == true;

            if (wantRight && !HasSamePitchNeighbor(note, direction: +1))
            {
                _populating = true;
                TiedRightCheck.IsChecked = false;
                _populating = false;
                wantRight = false;
            }

            if (wantLeft && !HasSamePitchNeighbor(note, direction: -1))
            {
                _populating = true;
                TiedLeftCheck.IsChecked = false;
                _populating = false;
                wantLeft = false;
            }

            TieFlags newTie = TieFlags.None;
            if (wantLeft) newTie |= TieFlags.Left;
            if (wantRight) newTie |= TieFlags.Right;

            var existing = note.Tie;
            note.Tie = newTie;

            // ── Reciprocal tie propagation ──
            // When tying right, the neighbor to the right must have TieLeft.
            // When tying left, the neighbor to the left must have TieRight.
            // When un-tying, remove the reciprocal flag from the neighbor.
            PropagateReciprocalTie(note, direction: +1, wantRight);
            PropagateReciprocalTie(note, direction: -1, wantLeft);

            // D141: the user's tie edit alters this note (the reciprocal
            // neighbor is the same sound and is marked in the propagation);
            // re-affirming the tie state it already had marks nothing.
            if (newTie != existing)
                note.AlteredByUser = true;

            EventPropertyChanged?.Invoke(this, note);
            EndUserEdit(note);
        }

        /// <summary>
        /// Finds the immediate same-pitch <see cref="ZyNote"/> adjacent to
        /// <paramref name="note"/> in the given <paramref name="direction"/>
        /// (+1 = forward / right, -1 = backward / left).
        /// Uses <see cref="FindNeighborNote"/> delegate first, then falls back
        /// to composition-based linked-list navigation.
        /// Returns <c>null</c> if no same-pitch neighbor exists.
        /// </summary>
        private ZyNote? GetSamePitchNeighbor(ZyNote note, int direction)
        {
            // Try the delegate first (works in both asset and composition mode)
            if (FindNeighborNote != null)
                return FindNeighborNote(note, direction);

            // Composition-based navigation
            if (note.Composition == null) return null;

            ChannelEvent? cursor = direction > 0 ? note.NextEvent() : note.PreviousEvent();

            // Walk through adjacent events looking for a same-pitch ZyNote.
            // Skip rests and artifacts; stop after a reasonable number of hops.
            const int maxHops = 20;
            for (int hop = 0; hop < maxHops && cursor != null; hop++)
            {
                if (cursor is ZyNote neighbor)
                {
                    return neighbor.MidiNoteNum == note.MidiNoteNum ? neighbor : null;
                }
                // A chord stands between: no plain note is the neighbour (its own note may
                // be, through FindChordToneNeighbor — D445 first amendment).
                if (cursor is ZyChord) return null;
                cursor = direction > 0 ? cursor.NextEvent() : cursor.PreviousEvent();
            }

            return null;
        }

        private bool HasSamePitchNeighbor(ZyNote note, int direction)
            => TiePartner(note, direction) != null;

        /// <summary>
        /// The note a tie on this side would join: the touching same-pitch note, else the
        /// touching same-pitch note of a chord (D445 first amendment).
        /// </summary>
        private ZyNote? TiePartner(ZyNote note, int direction)
            => GetSamePitchNeighbor(note, direction) ?? FindChordToneNeighbor?.Invoke(note, direction);

        /// <summary>
        /// Sets or clears the reciprocal tie flag on the same-pitch neighbor note.
        /// <paramref name="direction"/> is +1 (right neighbor) or -1 (left neighbor).
        /// When <paramref name="wantTie"/> is true the reciprocal flag is added;
        /// when false it is removed.
        /// </summary>
        private void PropagateReciprocalTie(ZyNote note, int direction, bool wantTie)
        {
            var neighbor = TiePartner(note, direction);
            if (neighbor == null) return;

            // The reciprocal flag: right tie on source → left tie on neighbor, and vice versa.
            TieFlags reciprocalFlag = direction > 0 ? TieFlags.Left : TieFlags.Right;
            TieFlags existingTie = neighbor.Tie;
            TieFlags updatedTie;

            if (wantTie)
                updatedTie = existingTie | reciprocalFlag;
            else
                updatedTie = existingTie & ~reciprocalFlag;

            if (updatedTie == existingTie) return; // no change needed

            neighbor.Tie = updatedTie;

            neighbor.AlteredByUser = true; // D141: one sound, one mark

            EventPropertyChanged?.Invoke(this, neighbor);
        }

        // ────────────────────────────────────────────────────────────
        //  Dialog chrome
        // ────────────────────────────────────────────────────────────

        protected override void Accept()
        {
            // The title bar's green check closes the window. It had meant Commit and
            // close; since D354 (2026-10-11) every edit has already landed and sits on
            // the undo stack, so there is nothing left to commit.
            if (IsVisible) Close();
        }

        protected override void Cancel()
        {
            if (IsVisible) Close();
        }

        private void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            // Don't intercept keys when a TextBox or ComboBox has focus
            if (e.OriginalSource is TextBox || e.OriginalSource is ComboBox)
                return;

            if (e.Key == Key.Space || e.Key == Key.Escape)
            {
                e.Handled = true;
                Close();
            }
            // D452: a group shown, or no event (second amendment), has no one event to step
            // from; the arrows do nothing then.
            else if (e.Key == Key.Left)
            {
                if (_currentEvent != null) NavigationRequested?.Invoke(this, -1);
                e.Handled = true;
            }
            else if (e.Key == Key.Right)
            {
                if (_currentEvent != null) NavigationRequested?.Invoke(this, 1);
                e.Handled = true;
            }
        }

        private void RestorePosition()
        {
            try
            {
                var settings = new SharedSettingsStore().Load();
                double left = settings.NotePropertiesDialogLeft;
                double top = settings.NotePropertiesDialogTop;
                if (double.IsNaN(left) || double.IsNaN(top)) return;

                // A stored spot that is no longer on any connected screen is
                // discarded rather than obeyed. Without this the window opens
                // where it cannot be seen and a double-click reads as doing
                // nothing at all — which is exactly how it read on 2026-08-11,
                // after a stored -10000,-10000 reached the settings file.
                if (!IsReachableOnScreen(left, top)) return;

                WindowStartupLocation = WindowStartupLocation.Manual;
                Left = left;
                Top = top;
            }
            catch { }
        }

        private void SavePosition()
        {
            try
            {
                // Refuse to store a position the next open would have to discard,
                // so an off-screen placement never reaches the settings file.
                if (double.IsNaN(Left) || double.IsNaN(Top)) return;
                if (!IsReachableOnScreen(Left, Top)) return;

                var store = new SharedSettingsStore();
                var settings = store.Load();
                settings.NotePropertiesDialogLeft = Left;
                settings.NotePropertiesDialogTop = Top;
                store.Save(settings);
            }
            catch { }
        }

        /// <summary>
        /// True when a window placed at this top-left corner would land on the
        /// desktop the user actually has, with enough of its title bar inside the
        /// screen area to be grabbed and dragged. The bounds are the whole virtual
        /// desktop, so a second monitor counts while it is connected and stops
        /// counting once it is not.
        /// </summary>
        private static bool IsReachableOnScreen(double left, double top)
        {
            // How much of the window must lie inside the desktop for its title bar
            // to be grabbable.
            const double reachableMargin = 80;

            double screenLeft = SystemParameters.VirtualScreenLeft;
            double screenTop = SystemParameters.VirtualScreenTop;
            double screenRight = screenLeft + SystemParameters.VirtualScreenWidth;
            double screenBottom = screenTop + SystemParameters.VirtualScreenHeight;

            return left >= screenLeft - reachableMargin
                && left <= screenRight - reachableMargin
                && top >= screenTop
                && top <= screenBottom - reachableMargin;
        }

        private void OnClosed(object? sender, EventArgs e) => SavePosition();
    }
}
