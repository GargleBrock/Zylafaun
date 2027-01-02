using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Playback;
using Zylafaun.Services.Settings;
using Zylafaun.Views;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.ViewModels
{
    /// <summary>
    /// ViewModel for the Piano Roll Editor
    /// MVVM state and commands; immediate-mode drawing remains in the view.
    /// </summary>
    public partial class PianoRollViewModel : INotifyPropertyChanged
    {
        /// <summary>
        /// Piano roll operating modes
        /// </summary>
        public enum PianoRollMode
        {
            Composition,  // Normal composition editing
            Performance,  // Performance/playback mode
            Asset         // Asset creation mode (standalone workspace)
        }

        private string _statusText = "Ready";
        private Composition? _composition;
        private ZyNote? _selectedNote;
        private bool _showOpenDeepChannelsLane;
        private ICommand? _openDeepChannelsCommand;

        // Debug: show StartEx label in marker/top lane
        private bool _showStartExDebug;
        private ICommand? _toggleStartExDebugCommand;

        // Unified mode system
        private PianoRollMode _mode = PianoRollMode.Composition;

        // Asset mode workspace
        private InputWorkspace? _assetWorkspace;
        private ICommand? _clearWorkspaceCommand;
        private ICommand? _saveAssetCommand;
        private int _assetTempo = 120;

        // Source of the asset currently loaded into the workspace, if any.
        // The workspace holds a working copy; Save writes back to this template
        // (preserving its metadata) under the (possibly edited) workspace Name.
        private MelodyAsset? _sourceAssetTemplate;

        /// <summary>
        /// The asset the workspace was loaded from, read-only — the D142 pitch
        /// context reads its Mode and FinalisMidi in asset mode. Null when the
        /// workspace is a fresh creation, which declares no mode.
        /// </summary>
        public MelodyAsset? SourceAssetTemplate => _sourceAssetTemplate;

        /// <summary>
        /// True while a chant stands in the roll in Asset mode. A chant holds no chords (D616): the
        /// keypad builds none on its notes, a take recorded into it keeps one note of those struck
        /// together, and a copy holding a chord is not pasted into it.
        /// </summary>
        public bool AssetInRollIsAChant => IsAssetMode && _sourceAssetTemplate is { IsChant: true };

        /// <summary>Why a chord is refused in a chant, for the status line.</summary>
        public const string ChantHoldsNoChords = "A chant is monophonic: it holds no chords.";

        /// <summary>
        /// Responsorial sections (A22) of the asset currently shown in asset mode, on its
        /// absolute chronon timeline; null when no asset is loaded or the asset carries none.
        /// The annotation lane in the asset piano roll renders these.
        /// </summary>
        public IReadOnlyList<Zylafaun.Models.ResponsorialSectionSpan>? AssetResponsorialSections =>
            _sourceAssetTemplate is { ResponsorialSections.IsDefaultOrEmpty: false }
                ? _sourceAssetTemplate.ResponsorialSections
                : null;

        // Generator/editor window (if any) that loaded the current asset into the
        // piano roll for editing. Held as a weak reference so the VM does not keep
        // a closed/disposed window alive. Cleared by ClearWorkspace, which also
        // closes the window so the generator parameters cannot be edited against an
        // asset that is no longer present.
        private WeakReference<Window>? _owningGeneratorWindow;

        // Meter registry for asset mode
        private static readonly MeterRegistry _meterRegistry = MeterRegistry.Instance;

        // Duration selection for note input
        private MetricLength _selectedNoteDuration = MetricLength.Quarter;

        // Channel sets
        private ObservableCollection<ChannelSet> _channelSets = new();
        private ChannelSet? _selectedChannelSet;
        private ICommand? _createChannelSetCommand;
        private ICommand? _deleteChannelSetCommand;
        private ICommand? _saveChannelSetsCommand;
        private ICommand? _loadChannelSetsCommand;
        private ICommand? _openChannelViewSetsCommand;

        // Keypad support
        private KeypadModeDefinition? _keypadMode;
        public KeypadModeDefinition? KeypadMode
        {
            get => _keypadMode;
            set
            {
                if (_keypadMode != value)
                {
                    _keypadMode = value;
                    OnPropertyChanged(nameof(KeypadMode));
                }
            }
        }

        public event EventHandler? OpenChannelViewSetsRequested;
        public event EventHandler? AssetModeChanged;
        public event EventHandler? TupletStripRequested;
        public event EventHandler? WorkspaceCleared;

        public PianoRollViewModel()
        {
            InitializeDefaultChannelSets();
            InitializeAudio();
            InitializeKeypadModes();
        }

        /// <summary>
        /// The view model of a piano roll that stands behind a window holding its own small piece
        /// (ruling C204, thirty-fourth amendment: the Figure window). It sounds through
        /// <paramref name="player"/>, a synthesizer already open, or not at all, and opens none. Its
        /// playback positions and its marked span are its own, so neither that window nor the main
        /// window's piano roll and Notation moves the other's cursor or marks the other's music.
        /// </summary>
        public PianoRollViewModel(SoundfontPlayer? player)
        {
            PlaybackPositions = new PlaybackPositionFeed();
            EditSpan = new Models.Spans.MarkedSpan(Models.Spans.MarkedSpans.EditSpanName);
            InitializeDefaultChannelSets();
            SoundfontPlayer = player;
            InitializeKeypadModes();
        }

        /// <summary>Where the positions of this roll's playback are sent and read: the program's one feed, unless the roll stands behind a window.</summary>
        public PlaybackPositionFeed PlaybackPositions { get; } = PlaybackPositionFeed.Instance;

        /// <summary>The span marked on this roll's material: the program's one edit span, unless the roll stands behind a window.</summary>
        public Models.Spans.MarkedSpan EditSpan { get; } = Models.Spans.MarkedSpans.EditSpan;

        private void InitializeAudio()
        {
            try
            {
                var settings = new SharedSettingsStore().Load();

                // The stops the user has turned on sound together (his ruling of
                // 2026-08-10). An empty set means every stop is off or every stop's
                // file is missing, and there is nothing to initialize.
                var stopSet = Services.Playback.SoundfontStopSet.FromSharedSettings(settings);
                if (!stopSet.IsEmpty)
                {
                    _soundfontPlayer = new SoundfontPlayer();
                    if (_soundfontPlayer.Initialize(stopSet))
                    {
                        _soundfontPlayer.SetProgram(0, settings.DefaultProgram);
                        // Initialize scheduled playback service
                        _scheduledPlayback = new ScheduledPlaybackService(_soundfontPlayer);
                    }
                }
            }
            catch { }
        }

        /// <summary>
        /// Initialize sensible default channel sets for new users.
        /// Creates sets for common scenarios (all notes, individual voices, functions, etc.)
        /// </summary>
        private void InitializeDefaultChannelSets()
        {
            var defaultSet = ChannelSet.CreateDefaultAllChannels(Array.Empty<int>());
            ChannelSets = new ObservableCollection<ChannelSet> { defaultSet };
            SelectedChannelSet = defaultSet;
        }

        private void SyncChannelSetsFromComposition()
        {
            if (_composition == null)
            {
                InitializeDefaultChannelSets();
                return;
            }

            _composition.EnsureDefaultChannelSet();
            ChannelSets = _composition.ChannelSets;
            SelectedChannelSet = ChannelSets.FirstOrDefault();
        }

        public event EventHandler<FunctionCurveChangedEventArgs>? FunctionCurveChanged;

        public ObservableCollection<ChannelSet> ChannelSets
        {
            get => _channelSets;
            set => SetProperty(ref _channelSets, value);
        }

        public ChannelSet? SelectedChannelSet
        {
            get => _selectedChannelSet;
            set
            {
                if (SetProperty(ref _selectedChannelSet, value))
                {
                    // Notify view to rebuild channel viewers (notes/functions/tempo lanes)
                    OnPropertyChanged(nameof(SelectedChannelIndices));
                    StatusText = value != null ? $"Channel set selected: {value.Name}" : "No channel set";
                }
            }
        }

        public IReadOnlyList<int> SelectedChannelIndices => _selectedChannelSet != null ? (IReadOnlyList<int>)_selectedChannelSet.ChannelIndices : Array.Empty<int>();

        private IReadOnlyList<int> _transferDestinationChannels = Array.Empty<int>();

        /// <summary>
        /// The channels a drag on the note area writes its events to (ruling D219).
        /// EMPTY means no destination is named and a drag is the ordinary in-place
        /// move (or, with Ctrl held, an in-place copy) that leaves every event on the
        /// channel it started on.
        ///
        /// <para>Written by the Velocity / Aftertouch lane's circle channel buttons
        /// while that lane stands in its A state with no solo running: the channels picked there
        /// ARE the destinations. Where a click there solos (the S state, and A while
        /// a solo runs, D183 first amendment) no destinations are named and this list is empty.</para>
        ///
        /// <para>It lives on the view model rather than inside either lane because two
        /// separate controls read and write it, and because an operation with no window
        /// must be able to set it before asking for a transfer (D78).</para>
        /// </summary>
        public IReadOnlyList<int> TransferDestinationChannels
        {
            get => _transferDestinationChannels;
            set => SetProperty(ref _transferDestinationChannels,
                value ?? (IReadOnlyList<int>)Array.Empty<int>());
        }

        public IReadOnlyList<ChannelMetadata> AvailableChannels => _composition == null
            ? Array.Empty<ChannelMetadata>()
            : _composition.ChannelMetadata.Values
                .OrderBy(c => c.HierarchyLevel)
                .ThenBy(c => c.IsSurface ? c.ScoreOrder ?? int.MaxValue : int.MaxValue)
                .ThenBy(c => c.ChannelIndex)
                .ToList();

        private void InitializeKeypadModes()
        {
            SetKeypadMode("NOTES");
        }

        /// <summary>
        /// The rests palette, which carries the artifacts again and is named for both
        /// (D380 first amendment, his order 2026-11-03: "In an earlier iteration, we had the
        /// artifacts on the same page as rests. We need to restore that and remove the
        /// artifacts page."). From 2026-08-08 it had been "Rests/Artifacts"; D380
        /// (2026-10-19) took the artifacts off and named it Rests. One string serves the
        /// drop list entry, the letter button's tooltip and the mode name, so they cannot
        /// disagree; the mode name is the upper-case form of it.
        /// </summary>
        private const string RestsPaletteName = "Rests/Artifacts";
        private const string RestsPaletteMode = "RESTS/ARTIFACTS";

        /// <summary>
        /// The articulations page (D431, his order 2026-11-03: "create a page to hold the
        /// articulations ... Except for the fermata, leave that one on the notes page", and
        /// "I intended the articulations alone"). One string serves the drop list, the
        /// letter button and the mode name, as for the rests palette.
        /// </summary>
        private const string ArticulationsPaletteName = "Articulations";
        private const string ArticulationsPaletteMode = "ARTICULATIONS";

        /// <summary>
        /// The MIDI recording page, named MIDI by D382 (2026-10-19); from 2026-10-06 it had
        /// been named Record. The one string is the drop list entry, the keypad title and
        /// the mode name, as for the rests palette.
        /// </summary>
        private const string MidiPaletteName = "MIDI";

        /// <summary>
        /// The Pitches page (D555, his order 2026-11-28: "Add the letter option P, Pitches, to
        /// the keypad's Title Bar Menu"): the letters A to G and the five accidentals. One
        /// string serves the drop list, the letter button and the mode name, as for the rests
        /// palette.
        /// </summary>
        private const string PitchesPaletteName = "Pitches";
        private const string PitchesPaletteMode = "PITCHES";

        /// <summary>
        /// D439: the keypad lane's drop list — Insert, Insert all, Resize, Resize all,
        /// Overwrite, Decompose, the row pad's terms — with the piano roll's saved entry
        /// shown chosen. A pick is saved; a pick that cannot be saved puts the list back.
        /// </summary>
        private KeypadLaneList BuildStreamLaneList()
        {
            var list = new KeypadLaneList
            {
                Entries = Array.ConvertAll(Services.Settings.RowStreamModeSetting.Entries, e => e.Name),
                Selected = Services.Settings.RowStreamModeSetting.NameOf(Services.Settings.PianoRollStreamModeSetting.Read()),
                ToolTip = "What a length key or a rest key does to the notes after the selected one.",
            };
            list.Picked = entry =>
            {
                if (!Services.Settings.RowStreamModeSetting.TryParseName(entry, out var picked)) return;
                if (picked == Services.Settings.PianoRollStreamModeSetting.Read()) return;
                if (!Services.Settings.PianoRollStreamModeSetting.Write(picked))
                {
                    // Rebuilt from the setting, so the list shows what is in force.
                    if (KeypadMode?.Name is string name) SetKeypadMode(name);
                    return;
                }
                list.Selected = entry;
                Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                    "Keypad", $"Keypad list: {entry}.");
            };
            return list;
        }

        /// <summary>
        /// Shows the entry in force in the list at the keypad's foot, after it was chosen on another keypad
        /// that has the same list (the Figure window's).
        /// </summary>
        internal void ShowStreamListEntryInForce()
        {
            if (KeypadMode is not { LaneList: { Selected: { } shown } list } mode) return;
            string inForce = Services.Settings.RowStreamModeSetting.NameOf(Services.Settings.PianoRollStreamModeSetting.Read());
            if (shown != inForce && list.Entries.Contains(inForce)) SetKeypadMode(mode.Name);
        }

        private void SetKeypadMode(string modeName)
        {
            var mode = new KeypadModeDefinition { Name = modeName };

            // The five palettes the keypad can be switched to. These are no longer
            // buttons: the KeypadControl builds its house drop list from them, taking
            // each entry's wording from the Content here (ruling D115, 2026-08-08).
            mode.KeyDefinitions[KeypadKey.FuncN] = new KeypadButtonDefinition { Content = "Notes", Command = new RelayCommand(_ => SetKeypadMode("NOTES")) };
            mode.KeyDefinitions[KeypadKey.FuncR] = new KeypadButtonDefinition { Content = RestsPaletteName, Command = new RelayCommand(_ => SetKeypadMode(RestsPaletteMode)) };
            // The Artifacts page is gone (D380 first amendment): its keys are on the rests
            // palette. Its place in the list is the articulations page's (D431).
            mode.KeyDefinitions[KeypadKey.FuncA] = new KeypadButtonDefinition { Content = ArticulationsPaletteName, Command = new RelayCommand(_ => SetKeypadMode(ArticulationsPaletteMode)) };
            mode.KeyDefinitions[KeypadKey.FuncH] = new KeypadButtonDefinition { Content = "Chords", Command = new RelayCommand(_ => SetKeypadMode("CHORDS")) };
            // The fifth entry: the MIDI recording page (D317 — "the controls for this on
            // a keypad page"), named MIDI by D382; its letter is M.
            mode.KeyDefinitions[KeypadKey.FuncM] = new KeypadButtonDefinition { Content = MidiPaletteName, Command = new RelayCommand(_ => SetKeypadMode(MidiPaletteName)) };
            // The sixth: the Pitches page (D555), letter P, last so the others keep their places.
            mode.KeyDefinitions[KeypadKey.FuncP] = new KeypadButtonDefinition { Content = PitchesPaletteName, Command = new RelayCommand(_ => SetKeypadMode(PitchesPaletteMode)) };

            switch (modeName)
            {
                case PitchesPaletteMode:
                    InitializePitchPalette(mode);
                    break;
                case "NOTES":
                    InitializeNoteDurationMode(mode);
                    break;
                case RestsPaletteMode:
                    InitializeRestPalette(mode);
                    break;
                case ArticulationsPaletteMode:
                    InitializeArticulationPalette(mode);
                    break;
                case "CHORDS":
                    InitializeChordMode(mode);
                    break;
                case "MARKERS":
                    InitializeMarkerMode(mode);
                    break;
                case MidiPaletteName:
                    InitializeRecordMode(mode);
                    break;
            }

            // D439 (his order 2026-11-04: "What I want is that droplist to replace the one in
            // the piano roll keypad"): the row pad's list of six stream terms stands in the
            // lane where the three buttons stood — every page but Chords, whose lane holds its
            // two analysis buttons (D381 second amendment).
            if (modeName != "CHORDS")
                mode.LaneList = BuildStreamLaneList();

            KeypadMode = mode;

            // D351: the Chords palette shows the session's keys lit; every other palette
            // shows none of them.
            NotifyChordKeypad();

            // The MIDI page lights the key of the mode in force (D331); on every other
            // page that key is something else and must not stay lit. The channels chosen
            // for recording are NOT put out on leaving: they show as dots on the piano
            // roll's bottom bar (D332), and only the MIDI page's Start key begins a take.
            RecordModeKeypadKey = modeName == MidiPaletteName ? KeyOfRecordMode(_recordMode) : null;

            // Selecting any non-marker keypad function button exits marker-insertion mode
            // (design: "cancelled by selecting one of the other keypad function buttons").
            if (modeName != "MARKERS" && CurrentMarkerMode != MarkerMode.Off)
                ExitMarkerMode();
        }

        // \u2500\u2500 The keypad's duration glyphs \u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500\u2500
        //
        // Where each duration sits is HIS layout (ruling D115, 2026-08-08) and lives in
        // Models/KeypadDurationLayout \u2014 the Rhythm Studio's keypad draws the same
        // arrangement, so it belongs to neither host.

        /// <summary>
        /// The colour the artifact palette's rests are drawn in \u2014 a fairly bright
        /// purple, his word, and the one thing telling an artifact key from a rest key
        /// since both carry the same rest glyph.
        /// </summary>
        private static readonly Brush ArtifactGlyphBrush = MakeFrozenBrush(Color.FromRgb(0xCC, 0x4D, 0xFF));

        private static Brush MakeFrozenBrush(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        private static TextBlock KeyGlyph(string text, Brush? foreground = null)
        {
            var block = new TextBlock
            {
                Text = text,
                FontSize = 28,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            if (foreground != null) block.Foreground = foreground;
            return block;
        }

        /// <summary>
        /// An inversion key's face: its figured-bass figure. A one-numeral figure (6, 7) is
        /// one large numeral; a two-numeral figure (5–3, 6–4, 6–5, 4–3, 4–2) stacks the two
        /// the way figured bass writes them, upper over lower, in a smaller size so both
        /// fit the key — his explicit leave, 2026-08-15: "use as small a font as you need."
        /// No Foreground is set anywhere here, so the keypad's press-flash recoloring
        /// reaches the numerals by inheritance exactly as it reaches every other key face.
        /// </summary>
        private static TextBlock InversionKeyFace(Services.Chords.ChordInversionKey key)
        {
            var block = new TextBlock
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                TextAlignment = TextAlignment.Center,
            };
            // Over 12 words, so it is a D95 help card, not a plain tooltip. Its words stand in a
            // help page, so that he can edit them on the card (his order 2026-12-19).
            Views.Help.HelpCard.SetTitle(block, key.Name);
            Views.Help.HelpCard.SetParts(block, () => new[]
            {
                Views.Help.HelpPageCardWords.Part("inversion-key-cards.md",
                    key.NoteCount == 3 ? "TriadInversion" : "SeventhChordInversion"),
            });

            if (key.FigureBottom == null)
            {
                block.Text = key.FigureTop;
                block.FontSize = 26;
                return block;
            }

            block.FontSize = 15;
            block.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
            block.LineHeight = 15;
            block.Inlines.Add(new System.Windows.Documents.Run(key.FigureTop));
            block.Inlines.Add(new System.Windows.Documents.LineBreak());
            block.Inlines.Add(new System.Windows.Documents.Run(key.FigureBottom));
            return block;
        }

        /// <summary>
        /// Dots waiting to be spent on the NEXT duration key pressed: 0, 1 from the
        /// decimal key, or 2 from the Insert key. A duration key spends them and this
        /// returns to 0, so one dot press covers exactly one value and never carries into
        /// the note after it (his ruling D166, 2026-08-13).
        ///
        /// It is used only when NO note is selected. With a note selected the dot keys
        /// act on that note at once and nothing waits here.
        /// </summary>
        private int _pendingDots;

        /// <summary>
        /// Raised when a duration key is pressed while a note is selected, carrying the
        /// length that note should take. The view finds the lane holding the note and
        /// applies it, because changing a placed note's length is a lane operation: the
        /// room-making, the artifact fill and the undo scope all live there.
        /// </summary>
        public event EventHandler<MetricLength>? SelectedNoteLengthChangeRequested;

        /// <summary>
        /// D352 (his order 2026-10-10): raised when a duration or dot key is pressed while
        /// a chord is selected whole, carrying the length the WHOLE chord should take. The
        /// view finds the lane holding the chord and applies it there, as for a note.
        /// </summary>
        public event EventHandler<MetricLength>? SelectedChordLengthChangeRequested;

        /// <summary>
        /// D352, second sentence (his reading 2026-10-10): raised when a rest or artifact
        /// key is pressed while a chord is selected whole, carrying the length and whether
        /// the key was an artifact's. The lane holding the chord replaces it with a single
        /// rest or artifact of that length.
        /// </summary>
        public event EventHandler<(MetricLength Length, bool Artifact)>? SelectedChordReplaceRequested;

        /// <summary>
        /// His order 2026-10-13 (closing D352 item 4): raised when a rest or artifact key
        /// is pressed while a NOTE is selected, carrying the length and whether the key
        /// was an artifact's. The lane holding the note turns the note's front into a
        /// rest or artifact of that length and leaves the remainder a note.
        /// </summary>
        public event EventHandler<(MetricLength Length, bool Artifact)>? SelectedNoteRestRequested;

        /// <summary>What a key pressed with a rest or an artifact selected turns it into.</summary>
        public enum RestKeyTarget { Note, Rest, Artifact }

        /// <summary>
        /// His report 2026-11-04 ("I cannot change an artifact from the keypad. I can't
        /// convert it into a rest or a note"): raised when a duration key (Notes page) or a
        /// rest or artifact key (Rests/Artifacts page) is pressed while a REST or an
        /// ARTIFACT is selected alone, carrying the length and what the key makes. The lane
        /// holding it does the change (<see cref="Views.Controls.NoteChannelLane.TryRetypeRest"/>).
        /// </summary>
        public event EventHandler<(MetricLength Length, RestKeyTarget Target)>? SelectedRestRetypeRequested;

        /// <summary>
        /// A duration key: 1 whole, 2 half, 4 quarter, and so on. It spends whatever dots
        /// are pending, then clears them.
        ///
        /// With a note SELECTED it sets that note's length. Pending dots are 0 in the
        /// ordinary case, so pressing a duration key on a dotted note gives it that
        /// length with NO dots — which is how dots are taken off a note (his ruling
        /// D166): select the note, press its length again.
        ///
        /// With NOTHING selected it sets the length the next placed note will take, so
        /// writing a dotted quarter is the dot key then the quarter key and nothing
        /// further — there is no confirming press.
        ///
        /// With a REST or an ARTIFACT selected alone (D433, 2026-11-04) it turns it into a
        /// note of that length, and also sets the next note's length — under every entry of
        /// the keypad's list, Decompose included (D439 third amendment, 2026-11-23).
        ///
        /// Every path that chooses a duration comes through here — each palette's keys
        /// and the asset-mode number-row shortcuts — so notes, rests and artifacts all
        /// behave alike and no caller has to know the dots exist.
        /// </summary>
        public void ArmDuration(int baseNote)
        {
            var length = new MetricLength(baseNote, _pendingDots);
            _pendingDots = 0;

            SelectedNoteDuration = length;

            // D542 second amendment: with one whole tuplet selected, a length key as long as the
            // tuplet replaces it with one note.
            if (WholeTupletReplaceRequested?.Invoke(length, RestKeyTarget.Note) == true)
                return;

            // D439: with a note selected, the list at the keypad's foot says what the key
            // means — Insert and Insert all put a note of this length before it, Decompose
            // splits it, the others give it this length.
            var stream = Services.Settings.PianoRollStreamModeSetting.Read();
            // D439 first amendment: under Decompose, a GROUP of selected notes is decomposed
            // whole — every note longer than the key's length — before the one-note route.
            if (Services.Settings.RowStreamModeSetting.Decomposes(stream)
                && SelectionDecomposeRequested?.Invoke(length) == true)
                return;
            // D439 fifth amendment (his order 2026-12-24, "yes, all selected notes"): under the
            // other entries a length key acts on every selected note as well.
            if (!Services.Settings.RowStreamModeSetting.Decomposes(stream)
                && SelectionLengthRequested?.Invoke(length) == true)
                return;
            if (SelectedNote != null && Services.Settings.RowStreamModeSetting.Inserts(stream))
                SelectedNoteInsertRequested?.Invoke(this, (length, RestKeyTarget.Note));
            else if (SelectedNote != null && Services.Settings.RowStreamModeSetting.Decomposes(stream))
                SelectedNoteDecomposeRequested?.Invoke(this, length);
            else if (SelectedNote != null)
                SelectedNoteLengthChangeRequested?.Invoke(this, length);
            else if (SelectedChord != null)
                SelectedChordLengthChangeRequested?.Invoke(this, length);   // D352: the whole chord
            else if (SelectedRest != null)
                // D433 — under Decompose as well (D439 third amendment): a length key is never
                // of a rest's or an artifact's own kind, so it makes the note and does not split.
                SelectedRestRetypeRequested?.Invoke(this, (length, RestKeyTarget.Note));
        }

        /// <summary>
        /// D439 second amendment (his report 2026-11-22, "Decompose isn't working on rests"),
        /// narrowed by its third (his report 2026-11-23, "I can't replace either a rest or an
        /// artifact with a note using the keypad", the list standing on Decompose): raised when
        /// a key OF ITS OWN KIND is pressed under Decompose with a rest or an artifact selected
        /// alone — a rest key on a rest, an artifact key on an artifact: it splits into pieces
        /// of its own kind of that length
        /// (<see cref="Views.Controls.NoteChannelLane.TryDecomposeRest"/>). A key of another
        /// kind changes its kind there as under Overwrite
        /// (<see cref="SelectedRestRetypeRequested"/>).
        /// </summary>
        public event EventHandler<MetricLength>? SelectedRestDecomposeRequested;

        /// <summary>
        /// D542 second amendment: set by the piano roll view — with exactly one whole tuplet
        /// selected, a key whose plain length is the tuplet's whole span replaces the tuplet with
        /// one note, rest or artifact (<see cref="Views.Controls.NoteChannelLane.TryReplaceSelectedTuplet"/>).
        /// True when it did; false sends the key on its other ways.
        /// </summary>
        public Func<MetricLength, RestKeyTarget, bool>? WholeTupletReplaceRequested { get; set; }

        /// <summary>
        /// A rest or artifact duration key, from the Rests/Artifacts
        /// palette. It spends pending dots and sets the input duration exactly as
        /// <see cref="ArmDuration"/> does, with one difference, which is the second
        /// sentence of D352 as he read it for me ("If a rest or artifact is selected, it
        /// should reduce to a single rest or artifact", his reading "two": the chord is
        /// the thing selected, the key names what it becomes): with a CHORD selected
        /// whole, the chord is REPLACED by a single rest or artifact of that length, not
        /// lengthened. With a NOTE selected (his order 2026-10-13, closing D352 item 4)
        /// the front of the note becomes a rest or artifact of that length and the
        /// remainder stays a note of the same pitch; until that day the key set the
        /// note's length. With a REST or an ARTIFACT selected alone (D433, 2026-11-04) it
        /// becomes a rest or an artifact, as the key names, of that length — except under
        /// Decompose with a key of its own kind (a rest key on a rest, an artifact key on an
        /// artifact), which splits it (D439 second and third amendments).
        /// </summary>
        public void ArmRestDuration(int baseNote, bool artifact)
        {
            // D542 second amendment: with one whole tuplet selected, a rest or artifact key as long
            // as the tuplet replaces it with one rest or artifact.
            var wholeKey = new MetricLength(baseNote, _pendingDots);
            if (WholeTupletReplaceRequested?.Invoke(wholeKey, artifact ? RestKeyTarget.Artifact : RestKeyTarget.Rest) == true)
            {
                _pendingDots = 0;
                SelectedNoteDuration = wholeKey;
                return;
            }

            // D439 sixth amendment (his order 2026-12-24, "yes, rest and artifact keys too"): with
            // several selected the key does to every one of them what it does to one.
            if (SelectionRestRequested?.Invoke(wholeKey, artifact) == true)
            {
                _pendingDots = 0;
                SelectedNoteDuration = wholeKey;
                return;
            }

            if (SelectedChord == null && SelectedNote == null)
            {
                if (SelectedRest != null)
                {
                    // D433: a selected rest or artifact becomes what the key names.
                    var restLength = new MetricLength(baseNote, _pendingDots);
                    _pendingDots = 0;
                    SelectedNoteDuration = restLength;
                    // D439 second and third amendments: under Decompose a key of its OWN kind (a
                    // rest key on a rest, an artifact key on an artifact) splits it instead; a
                    // key of the other kind changes its kind, as under Overwrite.
                    if (artifact == (SelectedRest is ZyArtifact)
                        && Services.Settings.RowStreamModeSetting.Decomposes(Services.Settings.PianoRollStreamModeSetting.Read()))
                    {
                        SelectedRestDecomposeRequested?.Invoke(this, restLength);
                        return;
                    }
                    SelectedRestRetypeRequested?.Invoke(this,
                        (restLength, artifact ? RestKeyTarget.Artifact : RestKeyTarget.Rest));
                    return;
                }
                ArmDuration(baseNote);
                return;
            }

            var length = new MetricLength(baseNote, _pendingDots);
            _pendingDots = 0;
            SelectedNoteDuration = length;
            // D439: under Insert and Resize (and their "all") a rest or artifact key puts a
            // rest or artifact BEFORE the selected note, what follows moving, as on the row
            // pad; under Overwrite and Decompose it takes the note's front (2026-10-13).
            if (SelectedNote != null
                && Services.Settings.RowStreamModeSetting.ScopeOf(Services.Settings.PianoRollStreamModeSetting.Read())
                   != Services.Settings.LengthenMode.Overwrite)
                SelectedNoteInsertRequested?.Invoke(this, (length, artifact ? RestKeyTarget.Artifact : RestKeyTarget.Rest));
            else if (SelectedNote != null)
                SelectedNoteRestRequested?.Invoke(this, (length, artifact));
            else
                SelectedChordReplaceRequested?.Invoke(this, (length, artifact));
        }

        /// <summary>
        /// D439: raised when a key is to put a note (a length key under Insert or Insert
        /// all), a rest or an artifact (a rest or artifact key under Insert, Resize and their
        /// "all") directly before the selected note, what follows moving
        /// (<see cref="Views.Controls.NoteChannelLane.TryInsertBeforeNote"/>).
        /// </summary>
        public event EventHandler<(MetricLength Length, RestKeyTarget Kind)>? SelectedNoteInsertRequested;

        /// <summary>
        /// D439: raised when a length key is pressed under Decompose with a note selected:
        /// the note becomes notes of that length (<see cref="Views.Controls.NoteChannelLane.TryDecomposeNote"/>).
        /// </summary>
        public event EventHandler<MetricLength>? SelectedNoteDecomposeRequested;

        /// <summary>
        /// D439 first amendment: set by the piano roll view — decomposes the selected GROUP of
        /// notes at a length key under Decompose, and answers true when a lane held a group of
        /// two or more selected notes (whether or not any was long enough to change); false
        /// sends the key on to the one-note route.
        /// </summary>
        public Func<MetricLength, bool>? SelectionDecomposeRequested { get; set; }

        /// <summary>
        /// D439 fifth amendment: set by the piano roll view. With several notes selected, a length
        /// key under Insert, Insert all, Resize, Resize all or Overwrite acts on every one of them
        /// (<see cref="Views.Controls.NoteChannelLane.TrySetSelectionLength"/>). True when a group
        /// was selected, changed or not; false sends the key on to the one-note routes.
        /// </summary>
        public Func<MetricLength, bool>? SelectionLengthRequested { get; set; }

        /// <summary>
        /// D439 sixth amendment: the same for a rest key, or an artifact key when the second value
        /// is true, under every entry of the list
        /// (<see cref="Views.Controls.NoteChannelLane.TryGiveSelectionRests"/>).
        /// </summary>
        public Func<MetricLength, bool, bool>? SelectionRestRequested { get; set; }

        /// <summary>
        /// D439 fifth amendment: the same for a dot key
        /// (<see cref="Views.Controls.NoteChannelLane.TryToggleSelectionDots"/>).
        /// </summary>
        public Func<int, bool>? SelectionDotsRequested { get; set; }

        /// <summary>Whether several notes, chords, rests or artifacts are selected; the tied parts of one note are one.</summary>
        private bool IsGroupSelected => Services.Editing.SelectedGroup.IsGroup(SelectedEvents);

        /// <summary>
        /// A dot key: one dot from the decimal key, two from the Insert key (his layout,
        /// ruling D115). What it does depends on whether a note is selected \u2014 the two
        /// cases are his ruling D166.
        ///
        /// With a note SELECTED it SETS that note's dot count, keeping the note's own
        /// base value: a note with no dots takes one, and a note with two takes one,
        /// because the key names the count it means. A note that already carries that
        /// many LOSES them (his order 2026-10-30, D166 first amendment, following the row
        /// keypad's D390 fourteenth amendment: "When I select a dotted note and then hit
        /// that same dot value again, it should remove the dot"). The duration keys still
        /// take dots off as well.
        ///
        /// With NOTHING selected it holds the count for the next duration key, which
        /// spends it. Pressing the same key again while it waits clears it \u2014 the only way
        /// to take back a mis-pressed dot before a duration is chosen; pressing the other
        /// dot key switches straight to that count.
        ///
        /// The tuplet is preserved in both cases: dots and tuplets are independent in
        /// <see cref="MetricLength"/>, and a dotted note inside a triplet is an ordinary
        /// thing to write. The length itself is that type's dot arithmetic \u2014 each dot
        /// adds half of what the dot before it added \u2014 so nothing here computes a length.
        /// </summary>
        private void SetDots(int dots)
        {
            // D439 fifth amendment: with several notes selected the key acts on every one of
            // them; under Decompose the dots wait for the length key.
            bool group = IsGroupSelected;
            bool decomposes = Services.Settings.RowStreamModeSetting.Decomposes(Services.Settings.PianoRollStreamModeSetting.Read());
            if (group && !decomposes && SelectionDotsRequested?.Invoke(dots) == true) return;
            bool wait = group && decomposes;

            // D439: under Decompose the dots wait for the length key, so a half may be
            // decomposed into dotted quarters, as on the row pad — except the LIT dot key,
            // the count the note already carries, which takes them off under every entry
            // of the list (D547: "Clicking the highlighted ... dot, or double dot, would
            // undo those").
            if (!wait && SelectedNote is { } note)
            {
                MetricLength current = note.GetMetricLengthSynced() ?? SelectedNoteDuration;
                if (current.Dots == dots || !decomposes)
                {
                    SelectedNoteLengthChangeRequested?.Invoke(this, ToggledDots(current, dots));
                    return;
                }
            }

            // D352: a chord selected whole takes the dot the same way, as a whole.
            if (!wait && SelectedChord is { } chord)
            {
                MetricLength current = chord.MetricLength ?? chord.GetMetricLengthSynced() ?? SelectedNoteDuration;
                SelectedChordLengthChangeRequested?.Invoke(this, ToggledDots(current, dots));
                return;
            }

            _pendingDots = _pendingDots == dots ? 0 : dots;

            // Show the waiting count on the duration readout, so a dot pressed before its
            // value is visible rather than silent. _pendingDots is what the next duration
            // key actually spends; this only reflects it.
            MetricLength shown = SelectedNoteDuration;
            SelectedNoteDuration = new MetricLength(
                shown.BaseNote, _pendingDots, shown.TupletDivisor, shown.TupletNotes);
        }

        /// <summary>
        /// The length a selected note or chord of <paramref name="current"/> takes when a
        /// dot key of <paramref name="dots"/> is pressed (D166 first amendment): the same
        /// value and tuplet with no dots when it already carries that many, otherwise with
        /// that many.
        /// </summary>
        internal static MetricLength ToggledDots(MetricLength current, int dots)
            => new MetricLength(current.BaseNote, current.Dots == dots ? 0 : dots,
                current.TupletDivisor, current.TupletNotes);

        /// <summary>
        /// The dot and double-dot keys, which every duration palette carries: one dot
        /// on the decimal key, two on the Insert key (his ruling D115).
        ///
        /// The length each writes is <see cref="MetricLength"/>'s own dot arithmetic \u2014
        /// each dot adds half of what the dot before it added \u2014 applied by
        /// <see cref="ChrononTime.GetNoteLength"/> when the note is placed. Nothing here
        /// computes a length; these keys only say how many dots the next value carries.
        /// </summary>
        // ── The CHORDS palette (his rulings D174 and 2026-08-15) ────────────────────────
        //
        // A chord is built on a SELECTED note by superposition of thirds: each quality key
        // adds a triad of that quality rooted on the third of the chord the press before it
        // built. The stack under construction lives here; Enter commits it.

        /// <summary>
        /// The quality keys pressed so far on the chord being built, in order. Empty when
        /// nothing is under construction.
        /// </summary>
        private readonly List<Services.Chords.TriadQuality> _chordPresses = new();

        /// <summary>The note the chord under construction is rooted on, or null.</summary>
        private ZyNote? _chordRoot;

        // ── The chord-building SESSION (his order 2026-10-10, D351) ──
        //
        // A session begins with the first quality key pressed on a selected note and
        // lasts until he clicks blank space or selects another note. Enter does not end
        // it: the placed chord stays selected and the keypad keeps acting on it, a later
        // Enter REPLACING the chord placed before. The root's facts are copied at the
        // start, because the first Enter removes the root note from its bar and a
        // detached note no longer knows where it stood.
        private readonly record struct ChordRootFacts(
            int Midi, int Velocity, int Channel, ulong StartTime, ulong AbsoluteStartTime,
            ulong? MetricChronons, MetricLength? MetricLength);
        private ChordRootFacts? _chordRootFacts;
        /// <summary>A position key has been pressed for the chord in hand — Enter's second condition.</summary>
        private bool _chordPositionChosen;
        /// <summary>The chord this session has written into the roll; null before its first Enter.</summary>
        private ZyChord? _chordCommitted;
        /// <summary>Set while the view re-selects the placed chord, so that re-selection does not read as him moving on.</summary>
        private bool _chordSessionSelecting;

        /// <summary>The chord this session has written into the roll, for the view to replace on the next Enter; null before the first.</summary>
        public ZyChord? ChordSessionCommitted => _chordCommitted;

        private bool ChordSessionActive => _chordRoot != null && _chordPresses.Count > 0;

        /// <summary>
        /// Raised whenever the keys the Chords palette should show lit change — every
        /// quality pressed into the chord in hand and the position chosen (D351: "its
        /// content should highlight so the user can keep track of what kind of chord
        /// they have selected to build"). Empty off that palette or outside a session.
        /// </summary>
        public event EventHandler<IReadOnlyCollection<KeypadKey>>? ChordKeypadLitKeysChanged;

        public IReadOnlyCollection<KeypadKey> ChordKeypadLitKeys
        {
            get
            {
                // D547: on the Notes page the lit keys are the selected note's state; this
                // event is raised at every palette change, so it must not put them out.
                if (KeypadMode?.Name == "NOTES") return NoteKeypadLitKeys;
                if (KeypadMode?.Name == PitchesPaletteMode) return PitchKeypadLitKeys;   // D555 first amendment

                var lit = new List<KeypadKey>();
                if (KeypadMode?.Name != "CHORDS") return lit;

                // D381, D178 second amendment: a chord placed in the roll — in Edit Chord, or
                // selected whole outside a building session — lights its state: the key of
                // its triad's quality and the key of its position; none when it is not a
                // standard triad or seventh chord. Another quality or position key changes
                // the chord to it.
                if (ChordOnKeypad is { } placed)
                {
                    if (Services.Chords.ChordRecognition.Recognize(
                            placed.Notes.Select(n => n.MidiNoteNum).ToList()) is { } read)
                    {
                        lit.Add(QualityKeyOf(read.Presses[0]));
                        if (PositionKeyFor(read.Size, read.Inversion) is int key)
                            lit.Add(NumberKey(key));
                    }
                    return lit;
                }

                if (!ChordSessionActive) return lit;
                foreach (var quality in _chordPresses.Distinct())
                    lit.Add(QualityKeyOf(quality));
                if (_chordPositionChosen && ChordUnderConstruction != null
                    && PositionKeyFor(ChordUnderConstruction.Notes.Count, _chordInversion) is int number)
                    lit.Add(NumberKey(number));
                return lit;
            }
        }

        /// <summary>
        /// D178 second amendment: the chord placed in the roll that the Chords palette shows and
        /// changes — the chord in Edit Chord, else the chord selected whole while no chord is
        /// being built on the keypad. Null otherwise.
        /// </summary>
        public ZyChord? ChordOnKeypad
            => ChordInEdit ?? (ChordSessionActive ? null : SelectedChord);

        /// <summary>
        /// D178 second amendment: a quality or position key pressed on <see cref="ChordOnKeypad"/>
        /// asks for this change, worked out already; the view routes it to the lane holding the
        /// chord's channel, which writes it in one undo step.
        /// </summary>
        public sealed record ChordChangeRequest(ZyChord Chord, Services.Chords.ChangedChord Change, string Description);

        /// <summary>Raised when a quality or position key changes a placed chord (D178 second amendment).</summary>
        public event EventHandler<ChordChangeRequest>? ChordChangeRequested;

        // The tones of a placed chord, in the chord's order, for the change to run parallel to.
        private static (List<int> Pitches, List<Accidental> Spellings) TonesOf(ZyChord chord)
            => (chord.Notes.Select(n => n.MidiNoteNum).ToList(), chord.Notes.Select(n => n.Accidental).ToList());

        private static KeypadKey QualityKeyOf(Services.Chords.TriadQuality quality) => quality switch
        {
            Services.Chords.TriadQuality.Major => KeypadKey.Add,
            Services.Chords.TriadQuality.Minor => KeypadKey.Subtract,
            Services.Chords.TriadQuality.Augmented => KeypadKey.Multiply,
            _ => KeypadKey.Divide,
        };

        /// <summary>The number key whose figure names this size and rotation, or null when none does.</summary>
        private static int? PositionKeyFor(int noteCount, int inversion)
        {
            foreach (var pair in Services.Chords.ChordInversionKeys.All)
                if (pair.Value.NoteCount == noteCount && pair.Value.Inversion == inversion) return pair.Key;
            return null;
        }

        /// <summary>True when the keypad offers position keys for a chord of this size (triads and seventh chords, D174).</summary>
        private static bool PositionKeysApplyTo(int noteCount)
        {
            foreach (var pair in Services.Chords.ChordInversionKeys.All)
                if (pair.Value.NoteCount == noteCount) return true;
            return false;
        }

        /// <summary>D178 second amendment: a placed chord changed in place; the keypad's lit keys and its chord name follow.</summary>
        public void NotifyPlacedChordChanged() => NotifyChordKeypad();

        private void NotifyChordKeypad()
        {
            ChordKeypadLitKeysChanged?.Invoke(this, ChordKeypadLitKeys);
            KeypadChordNameChanged?.Invoke(this, KeypadChordName);
            CommandManager.InvalidateRequerySuggested();
        }

        /// <summary>
        /// D381: the chord a lane has in Edit Chord mode, or null. The lane sets it on
        /// entering the mode, reports each change of a tone with
        /// <see cref="NotifyChordInEditChanged"/>, and clears it on leaving.
        /// </summary>
        public ZyChord? ChordInEdit { get; private set; }

        /// <summary>Raised when a chord enters or leaves Edit Chord mode, or its tones change while in it.</summary>
        public event EventHandler<ZyChord?>? ChordInEditChanged;

        public void SetChordInEdit(ZyChord? chord)
        {
            if (ReferenceEquals(ChordInEdit, chord)) return;
            ChordInEdit = chord;
            NotifyChordInEditChanged();
        }

        /// <summary>D381: puts the keypad on its Chords palette, where the chord in edit is named.</summary>
        public void ShowChordsPalette()
        {
            if (KeypadMode?.Name != "CHORDS") SetKeypadMode("CHORDS");
        }

        public void NotifyChordInEditChanged()
        {
            ChordInEditChanged?.Invoke(this, ChordInEdit);
            NotifyChordKeypad();
        }

        /// <summary>
        /// D381: the chord name the Chords palette shows in its wide key (where 0 and the
        /// decimal key were), on two lines; empty when the chord is not a standard triad or
        /// seventh chord, or there is no chord. Read from the chord in edit first, then the
        /// chord being built on the keypad, then a chord selected whole.
        /// </summary>
        public string KeypadChordName
        {
            get
            {
                var chord = ChordInEdit ?? ChordUnderConstruction ?? SelectedChord;
                if (chord == null) return string.Empty;
                var read = Services.Chords.ChordRecognition.Recognize(
                    chord.Notes.Select(n => n.MidiNoteNum).ToList());
                if (read == null) return string.Empty;
                KeySignature? key = KeyOnChannelAt(chord.Channel, chord.AbsoluteStartTime);
                return Services.Chords.ChordRecognition.DisplayName(read, key);
            }
        }

        /// <summary>
        /// The key a chord on a channel is named and spelled in: the one its own staff stands in,
        /// in Asset mode the asset's own (D399 sixth amendment; before it, the key of the master
        /// channel alone, which the dialogs never write).
        /// </summary>
        public KeySignature? KeyOnChannelAt(int channel, ulong at)
            => IsAssetMode && InputWorkspace is { } workspace
                ? Services.Editing.StaffLetterMap.MarkerOnAsset(workspace.Measures, channel, at)?.Key
                : Services.Editing.KeyInForce.On(_composition, channel, at);

        /// <summary>Raised whenever <see cref="KeypadChordName"/> may have changed.</summary>
        public event EventHandler<string>? KeypadChordNameChanged;

        private void BeginChordSession(ZyNote root)
        {
            _chordRoot = root;
            _chordRootFacts = new ChordRootFacts(
                root.MidiNoteNum, root.Velocity, root.Channel, root.StartTime, root.AbsoluteStartTime,
                root.MetricChronons, root.GetMetricLengthSynced());
            _chordPresses.Clear();
            _chordInversion = 0;
            _chordPositionChosen = false;
            _chordCommitted = null;
        }

        private void EndChordSession()
        {
            if (_chordRoot == null && _chordPresses.Count == 0 && _chordCommitted == null) return;
            _chordRoot = null;
            _chordRootFacts = null;
            _chordPresses.Clear();
            _chordInversion = 0;
            _chordPositionChosen = false;
            _chordCommitted = null;
            ChordUnderConstruction = null;
            ChordUnderConstructionChanged?.Invoke(this, null);
            NotifyChordKeypad();
        }

        /// <summary>
        /// The session's subject is the root note before the first Enter and the placed
        /// chord after it. The session ends when neither is selected any longer — his
        /// words: "only when the user closes the selection of the note by clicking in a
        /// blank space or on selecting another note in the piano roll."
        /// </summary>
        private void EndChordSessionIfSubjectDeselected()
        {
            if (_chordSessionSelecting || !ChordSessionActive) return;
            bool rootSelected = _chordRoot != null && ReferenceEquals(SelectedNote, _chordRoot);
            bool chordSelected = _chordCommitted != null && ReferenceEquals(SelectedChord, _chordCommitted);
            if (!rootSelected && !chordSelected) EndChordSession();
        }

        /// <summary>
        /// Enter is live once BOTH a quality and a position have been chosen (his order
        /// 2026-10-10) and the chord in hand is not the one already placed. A stack of
        /// nine notes or more has no position keys (D174), so for it a quality is enough.
        /// </summary>
        private bool CanCommitChord()
        {
            var chord = ChordUnderConstruction;
            if (chord == null || AssetInRollIsAChant) return false;   // D616
            if (ReferenceEquals(chord, _chordCommitted)) return false;
            return _chordPositionChosen || !PositionKeysApplyTo(chord.Notes.Count);
        }

        /// <summary>
        /// A quality press changes the chord's size. A position chosen for the old size
        /// is kept where a key names the same rotation at the new size, and otherwise
        /// given up, so Enter waits for a position to be chosen again.
        /// </summary>
        private void ReconcileChordPositionWithSize()
        {
            if (!_chordPositionChosen || ChordUnderConstruction == null) return;
            int count = ChordUnderConstruction.Notes.Count;
            if (PositionKeyFor(count, _chordInversion) == null && PositionKeysApplyTo(count))
            {
                _chordPositionChosen = false;
                _chordInversion = 0;
                RebuildChordUnderConstruction();
                StatusText = "The chord changed size; choose its position again.";
            }
        }

        /// <summary>
        /// The COMMITTED chord selected whole in a lane, or null. The lane writes it in
        /// step with the selection (D178) — it is what lets the keypad's + add a doubling
        /// to a selected chord, and unlike Composition.CurrentSelection it works in
        /// workspace mode too, where there is no composition to carry a selection.
        /// </summary>
        public ZyChord? SelectedChord
        {
            get => _selectedChord;
            set
            {
                if (ReferenceEquals(_selectedChord, value)) return;
                _selectedChord = value;
                if (value != null) { SelectedRest = null; SelectedChordTone = null; }   // D433: one thing selected at a time; D445 second amendment
                EndChordSessionIfSubjectDeselected();   // D351
                KeypadChordNameChanged?.Invoke(this, KeypadChordName);   // D381
                // D350: the keypad's keys re-ask what they can do.
                CommandManager.InvalidateRequerySuggested();
            }
        }
        private ZyChord? _selectedChord;

        /// <summary>
        /// The metric rest or artifact selected alone in a lane, or null (D433, his report
        /// 2026-11-04). The lane writes it in step with the selection, as it does
        /// <see cref="SelectedNote"/> and <see cref="SelectedChord"/>; selecting a note or a
        /// chord anywhere clears it. With it set, a duration key turns it into a note and a
        /// rest or artifact key into a rest or an artifact
        /// (<see cref="SelectedRestRetypeRequested"/>).
        /// </summary>
        public ChannelEvent? SelectedRest
        {
            get => _selectedRest;
            set
            {
                var rest = value is ZyRest or ZyArtifact ? value : null;
                if (ReferenceEquals(_selectedRest, rest)) return;
                _selectedRest = rest;
                CommandManager.InvalidateRequerySuggested();
                // C124 second amendment (his 2026-11-08 "I still can't select rests"): the
                // change is announced, so the Notation engraves the rest teal and the piano
                // roll lights a rest selected in the Notation. Without it both stayed unaware.
                OnPropertyChanged(nameof(SelectedRest));
            }
        }
        private ChannelEvent? _selectedRest;

        /// <summary>
        /// Raised when + is pressed with a committed chord selected whole (D178): the
        /// chord gets a DOUBLING — another note whose pitch class it already holds. The
        /// view routes it to the lane holding the chord's channel, the lane owning the
        /// operation and its undo scope, as with a commit.
        /// </summary>
        public event EventHandler<ZyChord>? ChordDoublingRequested;

        /// <summary>The inversion asked for by keys 1-7, or 0 for root position.</summary>
        private int _chordInversion;

        /// <summary>
        /// The chord as it stands, for the readout to show and for Enter to commit. Null
        /// when nothing is under construction.
        /// </summary>
        public ZyChord? ChordUnderConstruction { get; private set; }

        /// <summary>Raised when the chord under construction changes, or is committed and cleared.</summary>
        public event EventHandler<ZyChord?>? ChordUnderConstructionChanged;

        /// <summary>
        /// Raised when Enter commits a chord. The view places it, placing being a lane
        /// operation — the chord goes on the channel its root sits on and holds that channel
        /// exclusively for its own duration (his ruling 2026-08-15).
        /// </summary>
        public event EventHandler<ZyChord>? ChordCommitRequested;

        private void InitializeChordMode(KeypadModeDefinition mode)
        {
            AddChordQualityKey(mode, KeypadKey.Add, "+", Services.Chords.TriadQuality.Major, "major");
            AddChordQualityKey(mode, KeypadKey.Subtract, "−", Services.Chords.TriadQuality.Minor, "minor");
            AddChordQualityKey(mode, KeypadKey.Multiply, "×", Services.Chords.TriadQuality.Augmented, "augmented");
            AddChordQualityKey(mode, KeypadKey.Divide, "÷", Services.Chords.TriadQuality.Diminished, "diminished");

            // Inversions on the number keys 1-7, his order: a triad's three positions, then
            // a seventh chord's four. 8, 9 and 0 carry nothing. Each key's FACE is the
            // inversion's own figured-bass figure (his amendment 2026-08-15: "I want each
            // inversion on a key" — the bare digit faces had him typing a positional index
            // to get a 6 chord). A two-numeral figure stacks its numerals the way figured
            // bass writes them; the font shrinks to fit, on his explicit leave.
            foreach (var pair in Services.Chords.ChordInversionKeys.All)
            {
                int captured = pair.Key;
                mode.KeyDefinitions[NumberKey(captured)] = new KeypadButtonDefinition
                {
                    Content = InversionKeyFace(pair.Value),
                    ToolTip = $"{Capitalized(pair.Value.Name)}: puts the chord into this position.",
                    Command = new RelayCommand(_ => ApplyChordInversion(captured), _ => CanApplyChordInversion(captured))
                };
            }

            mode.KeyDefinitions[KeypadKey.Enter] = new KeypadButtonDefinition
            {
                Content = KeyGlyph("⏎"),
                ToolTip = "Writes the chord in hand to the root's channel; needs a quality and a position.",
                Command = new RelayCommand(_ => CommitChord(), _ => CanCommitChord())
            };

            // D178 second amendment: the lit keys follow the selection, so a chord selected in
            // the roll shows its state as soon as it is selected.
            mode.LitKeys = () => ChordKeypadLitKeys;
        }

        // D350 (his order 2026-10-10): a key is live exactly when pressing it would do
        // something, and the keypad grays the rest. These answer that for the Chords
        // palette, reading the same state the presses read, so a grayed key and a
        // refused press can never disagree.

        /// <summary>Mirror of <see cref="PressChordQuality"/>'s refusals.</summary>
        private bool CanPressChordQuality(Services.Chords.TriadQuality quality)
        {
            if (AssetInRollIsAChant) return false;   // D616
            if (ChordSessionActive)
                return (ChordUnderConstruction?.Notes.Count ?? 0) < ZyChord.MaxNotes;
            if (ChordOnKeypad is { } placed)
            {
                // D178 second amendment: the chord's own quality key adds a doubling, another
                // key changes the triad to that quality; a chord the keypad cannot name takes
                // only + (the doubling, D178).
                var read = Services.Chords.ChordRecognition.Recognize(placed.Notes.Select(n => n.MidiNoteNum).ToList());
                if (read == null || read.Presses[0] == quality)
                    return (read != null || quality == Services.Chords.TriadQuality.Major)
                           && placed.Notes.Count < ZyChord.MaxNotes;
                var (pitches, spellings) = TonesOf(placed);
                return Services.Chords.ChordQualityAndPosition.WithQuality(pitches, spellings, quality, out _) != null;
            }
            return SelectedNote != null;
        }

        /// <summary>Mirror of <see cref="ApplyChordInversion"/>'s refusals: a chord in hand that the figure fits.</summary>
        private bool CanApplyChordInversion(int numberKey)
        {
            if (!ChordSessionActive && ChordOnKeypad is { } placed)
            {
                var (tones, spellings) = TonesOf(placed);
                return Services.Chords.ChordQualityAndPosition.InPosition(tones, spellings, numberKey, out _) != null;
            }
            if (ChordUnderConstruction == null) return false;
            var pitches = ChordUnderConstruction.Notes.Select(n => n.MidiNoteNum).ToList();
            return Services.Chords.ChordInversionKeys.TryInvert(pitches, numberKey, out _) != null;
        }

        private static string Capitalized(string text)
            => string.IsNullOrEmpty(text) ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);

        /// <summary>The written name of a duration key's value, for its tooltip.</summary>
        private static string DurationName(int baseNote) => baseNote switch
        {
            1 => "whole",
            2 => "half",
            4 => "quarter",
            8 => "eighth",
            16 => "sixteenth",
            32 => "thirty-second",
            64 => "sixty-fourth",
            _ => $"1/{baseNote}",
        };

        private static KeypadKey NumberKey(int digit) => digit switch
        {
            1 => KeypadKey.Num1,
            2 => KeypadKey.Num2,
            3 => KeypadKey.Num3,
            4 => KeypadKey.Num4,
            5 => KeypadKey.Num5,
            6 => KeypadKey.Num6,
            7 => KeypadKey.Num7,
            8 => KeypadKey.Num8,
            9 => KeypadKey.Num9,
            _ => KeypadKey.Num0,
        };

        private void AddChordQualityKey(
            KeypadModeDefinition mode, KeypadKey key, string glyph, Services.Chords.TriadQuality quality, string qualityName)
        {
            mode.KeyDefinitions[key] = new KeypadButtonDefinition
            {
                Content = KeyGlyph(glyph),
                // D178 second amendment: on a placed chord it makes the triad of this quality.
                ToolTip = $"Builds a {qualityName} triad, stacks a third, or makes a chord {qualityName}.",
                Command = new RelayCommand(_ => PressChordQuality(quality), _ => CanPressChordQuality(quality))
            };
        }

        /// <summary>
        /// A quality key. The first press builds a triad of that quality on the selected
        /// note; each press after it stacks another third on the chord already standing.
        /// </summary>
        private void PressChordQuality(Services.Chords.TriadQuality quality)
        {
            if (AssetInRollIsAChant)
            {
                StatusText = ChantHoldsNoChords;
                return;
            }

            if (!ChordSessionActive)
            {
                // D178: a chord PLACED in the roll (selected whole, or in Edit Chord), outside
                // a building session. D178 second amendment (his order 2026-12-17: "allow me to
                // click the minus button to change it to a minor chord"): the key of its own
                // triad's quality adds a doubling, a note of a pitch class the chord already
                // holds; another quality key makes its triad of that quality. A chord the
                // keypad cannot name takes only +, the doubling.
                if (ChordOnKeypad is { } committed)
                {
                    var read = Services.Chords.ChordRecognition.Recognize(committed.Notes.Select(n => n.MidiNoteNum).ToList());
                    if (read == null || read.Presses[0] == quality)
                    {
                        if (read != null || quality == Services.Chords.TriadQuality.Major)
                            ChordDoublingRequested?.Invoke(this, committed);
                        else
                            StatusText = "This chord is not a standard triad or seventh chord; + adds a doubling, the other quality keys do nothing.";
                        return;
                    }
                    var (pitches, spellings) = TonesOf(committed);
                    var change = Services.Chords.ChordQualityAndPosition.WithQuality(pitches, spellings, quality, out string reason);
                    if (change == null) StatusText = reason;
                    else ChordChangeRequested?.Invoke(this, new ChordChangeRequest(committed, change, reason));
                    return;
                }

                if (SelectedNote is not { } selected)
                {
                    StatusText = "Select a note in the piano roll to be the chord's root.";
                    return;
                }

                // A session ends when its subject is deselected (D351), so a press with
                // none running is always the first press on this note.
                BeginChordSession(selected);
            }

            _chordPresses.Add(quality);
            RebuildChordUnderConstruction();

            if (ChordUnderConstruction == null)
            {
                // Past twelve notes: take the press back rather than leave the chord half built.
                _chordPresses.RemoveAt(_chordPresses.Count - 1);
                RebuildChordUnderConstruction();
                StatusText = $"A chord holds at most {ZyChord.MaxNotes} notes.";
            }

            ReconcileChordPositionWithSize();
            NotifyChordKeypad();
        }

        /// <summary>
        /// An inversion key, 1 to 7. A key that does not fit the chord in hand does nothing
        /// and says why — which seventh to add is the quality keys' business.
        /// </summary>
        private void ApplyChordInversion(int numberKey)
        {
            // D178 second amendment: on a chord placed in the roll the key puts it into that
            // position, written at once.
            if (!ChordSessionActive && ChordOnKeypad is { } placed)
            {
                var (tones, spellings) = TonesOf(placed);
                var change = Services.Chords.ChordQualityAndPosition.InPosition(tones, spellings, numberKey, out string why);
                if (change == null) StatusText = why;
                else ChordChangeRequested?.Invoke(this, new ChordChangeRequest(placed, change, why));
                return;
            }

            if (ChordUnderConstruction == null)
            {
                StatusText = "Build a chord first — press a quality key on a selected note.";
                return;
            }

            var pitches = ChordUnderConstruction.Notes.Select(n => n.MidiNoteNum).ToList();
            if (Services.Chords.ChordInversionKeys.TryInvert(pitches, numberKey, out string reason) == null)
            {
                StatusText = reason;
                return;
            }

            _chordInversion = Services.Chords.ChordInversionKeys.For(numberKey)!.Value.Inversion;
            _chordPositionChosen = true;
            RebuildChordUnderConstruction();
            StatusText = reason;
            NotifyChordKeypad();
        }

        /// <summary>
        /// Rebuilds the chord from the presses recorded, spelled against the key in force at
        /// the root, and tells whoever is showing it. Rebuilding from the press list rather
        /// than editing the chord in place is what keeps the two in step.
        /// </summary>
        private void RebuildChordUnderConstruction()
        {
            if (_chordRoot == null || _chordRootFacts is not { } root || _chordPresses.Count == 0)
            {
                ChordUnderConstruction = null;
                ChordUnderConstructionChanged?.Invoke(this, null);
                CommandManager.InvalidateRequerySuggested();
                return;
            }

            // Built from the facts copied at the session's start, not from the root note
            // itself: after the first Enter that note is out of its bar (the chord holds
            // its place) and no longer knows where it stood.
            KeySignature? key = KeyOnChannelAt(root.Channel, root.AbsoluteStartTime);

            var chord = Services.Chords.ChordSuperposition.Build(
                root.Midi, _chordPresses,
                velocity: root.Velocity,
                channel: root.Channel,
                key: key);

            if (chord != null)
            {
                chord.StartTime = root.StartTime;
                chord.AbsoluteStartTime = root.AbsoluteStartTime;
                chord.MetricChronons = root.MetricChronons;
                chord.MetricLength = root.MetricLength;
                chord.Inversion = _chordInversion;

                if (_chordInversion > 0)
                {
                    var inverted = Services.Chords.ChordSuperposition.Invert(
                        chord.Notes.Select(n => n.MidiNoteNum).ToList(), _chordInversion);

                    // The notes keep their spelling and velocity; only their octaves move.
                    for (int i = 0; i < chord.Notes.Count && i < inverted.Count; i++)
                        chord.Notes[i].MidiNoteNum = inverted[i];
                }
            }

            ChordUnderConstruction = chord;
            ChordUnderConstructionChanged?.Invoke(this, chord);
            CommandManager.InvalidateRequerySuggested();
        }

        /// <summary>
        /// Enter commits the chord (his ruling 2026-08-15). The view places it and the
        /// keypad is left ready for the next one.
        /// </summary>
        private void CommitChord()
        {
            if (ChordUnderConstruction is not { } chord)
            {
                StatusText = "Nothing to commit — press a quality key on a selected note.";
                return;
            }
            if (!CanCommitChord())
            {
                StatusText = ReferenceEquals(chord, _chordCommitted)
                    ? "This chord is already placed; change it before pressing Enter again."
                    : "Choose a position for the chord before pressing Enter.";
                return;
            }

            // The view places it — replacing this session's earlier chord if there is one
            // — and selects the placed chord whole, which keeps the session's subject
            // selected. The guard keeps that re-selection from reading as him moving on
            // (D351: the keypad stays connected to the chord until he clicks blank space
            // or another note).
            _chordSessionSelecting = true;
            try { ChordCommitRequested?.Invoke(this, chord); }
            finally { _chordSessionSelecting = false; }

            if (ReferenceEquals(SelectedChord, chord))
            {
                _chordCommitted = chord;
                StatusText = "Chord committed; the keypad still acts on it.";
            }
            else
            {
                StatusText = "No lane holds the root's channel; the chord was not placed.";
            }
            NotifyChordKeypad();
        }

        private void AddDotKeys(KeypadModeDefinition mode, Brush? foreground = null)
        {
            mode.KeyDefinitions[KeypadKey.Decimal] = new KeypadButtonDefinition
            {
                Content = KeyGlyph("\u00B7", foreground),
                ToolTip = "One dot on the next value or selected note; again removes it.",
                Command = new RelayCommand(_ => SetDots(1))
            };
            mode.KeyDefinitions[KeypadKey.Num0] = new KeypadButtonDefinition
            {
                Content = KeyGlyph("\u00B7\u00B7", foreground),
                ToolTip = "Two dots on the next value or selected note; again removes them.",
                Command = new RelayCommand(_ => SetDots(2))
            };
        }

        private void InitializeNoteDurationMode(KeypadModeDefinition mode)
        {
            AddDotKeys(mode);

            // D547: the page lights the selected note's length, dots and ties.
            mode.LitKeys = () => NoteKeypadLitKeys;

            foreach (var entry in KeypadDurationLayout.Notes)
            {
                int captured = entry.BaseNote;
                KeypadKey key = entry.Key;
                mode.KeyDefinitions[entry.Key] = new KeypadButtonDefinition
                {
                    Content = KeyGlyph(entry.Glyph),
                    ToolTip = $"Input duration: {DurationName(captured)} note. A selected note: as the list below says; lit, it offers Convert to rest. A selected chord takes this length; a selected rest or artifact becomes such a note.",
                    Command = new RelayCommand(_ => PressNoteLengthKey(key, captured))
                };
            }

            mode.KeyDefinitions[KeypadKey.Num5] = new KeypadButtonDefinition
            {
                Content = new TextBlock { Text = "}", FontSize = 28, LayoutTransform = new RotateTransform(-90), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
                ToolTip = "Opens the tuplet dialog for the input duration.",
                Command = new RelayCommand(_ => ShowTupletDialog())
            };

            // Of the marks, only the fermata stays here (D431); the others are on the
            // Articulations page.
            AddArticulationKeys(mode, fermataOnly: true);
            AddTieKeys(mode);
        }

        /// <summary>
        /// D547 (his order 2026-11-25): "When the keypad is in the note mode and a note is
        /// clicked its state should appear as highlighted buttons on the keypad. If it's a
        /// dotted quarter, the dot would highlight, and the quarter would highlight in our
        /// highlight color. If it was tied right, the tied-right button would highlight. The
        /// same with tied left." The keys lit on the Notes page for the note selected alone:
        /// the length key of its written value (a tuplet member's plain value, D454), the dot
        /// or the double-dot key for its dots, and each tie key whose side it is tied on.
        /// Empty off the Notes page, with no note selected alone, and for a value the pad does
        /// not carry.
        /// </summary>
        public IReadOnlyCollection<KeypadKey> NoteKeypadLitKeys
        {
            get
            {
                var lit = new List<KeypadKey>();
                if (KeypadMode?.Name != "NOTES" || SelectedNote is not { } note || IsGroupSelected) return lit;

                if (LengthKeyOf(note) is KeypadKey lengthKey) lit.Add(lengthKey);
                if (WrittenLengthOf(note) is { } written)
                {
                    if (written.Dots == 1) lit.Add(KeypadKey.Decimal);
                    else if (written.Dots == 2) lit.Add(KeypadKey.Num0);
                }
                foreach (var tie in KeypadDurationLayout.Ties)
                    if ((note.Tie & tie.Side) != 0) lit.Add(tie.Key);
                return lit;
            }
        }

        /// <summary>The written value of <paramref name="note"/> (a tuplet member's read inside its brace), or null when it has none.</summary>
        private static MetricLength? WrittenLengthOf(ZyNote note)
        {
            try { return note.WrittenValue; }
            catch { return null; }
        }

        /// <summary>D547: the Notes page's length key for <paramref name="note"/>'s written value, or null.</summary>
        private static KeypadKey? LengthKeyOf(ZyNote note)
        {
            if (WrittenLengthOf(note) is not { } written) return null;
            foreach (var entry in KeypadDurationLayout.Notes)
                if (entry.BaseNote == written.BaseNote) return entry.Key;
            return null;
        }

        /// <summary>
        /// D547: set by the piano roll view. With a note selected alone, a press of the LIT
        /// length key — the note's own value — opens the one-entry menu "Convert to rest"
        /// beside that key; true when it did. False (the keypad shut) sends the key on its
        /// ordinary way.
        /// </summary>
        public Func<KeypadKey, bool>? SelectedNoteKeyMenuRequested { get; set; }

        /// <summary>
        /// A length key on the Notes page (D547, his order 2026-11-25: "Clicking the note
        /// would raise a single menu item that would say 'Convert to rest'"). The key lit for
        /// the selected note's value opens the menu, under every entry of the keypad's list;
        /// with dots waiting (under Decompose) it goes its usual way, as does every other key.
        /// </summary>
        private void PressNoteLengthKey(KeypadKey key, int baseNote)
        {
            if (_pendingDots == 0
                && SelectedNote is { } note
                && LengthKeyOf(note) == key
                && !IsGroupSelected
                && SelectedNoteKeyMenuRequested?.Invoke(key) == true)
                return;
            ArmDuration(baseNote);
        }

        /// <summary>
        /// D547: raised when "Convert to rest" is picked with a note selected alone. The view
        /// finds the lane holding the note, which puts a rest of the note's length in its place.
        /// </summary>
        public event EventHandler<ZyNote>? SelectedNoteConvertToRestRequested;

        /// <summary>D547: the menu's one entry, picked — the selected note becomes a rest.</summary>
        public void ConvertSelectedNoteToRest()
        {
            if (SelectedNote is { } note) SelectedNoteConvertToRestRequested?.Invoke(this, note);
        }

        /// <summary>
        /// The size a tie glyph is drawn at (D431 first amendment). His drawings put the stem and head in about
        /// 1/1.21 of their height, the tie arc above taking the rest; at 24 the stem and head
        /// stand 19.9 tall and the head 6.5 wide — MEASURED to match the note glyphs beside
        /// them (Segoe UI at 28: ink 19.9 tall, the quarter's head 6.4 wide).
        /// </summary>
        private const double TieGlyphHeight = 24;

        /// <summary>
        /// The tie keys, on the Notes page only, drawn from his SVG files (D431 first
        /// amendment) and wired by its second amendment (his order 2026-11-03): TieLeft is
        /// live when the selected note has a note of the same pitch just before it, and ties
        /// the two; TieRight the same with the note just after it. Pressed where the note is
        /// already tied on that side, the key unties it (his word the same evening). Grayed
        /// otherwise (D350).
        /// </summary>
        private void AddTieKeys(KeypadModeDefinition mode)
        {
            foreach (var entry in KeypadDurationLayout.Ties)
            {
                TieFlags side = entry.Side;
                mode.KeyDefinitions[entry.Key] = new KeypadButtonDefinition
                {
                    Content = Views.Controls.SvgKeyGlyph.Create(entry.GlyphFile, TieGlyphHeight),
                    ToolTip = side == TieFlags.Left
                        ? "Ties or unties the selected note and the same-pitch note before it."
                        : "Ties or unties the selected note and the same-pitch note after it.",
                    Command = new RelayCommand(_ => TieSelectedNote(side), _ => CanTieSelectedNote(side))
                };
            }
        }

        /// <summary>
        /// Raised when a tie key is pressed with a note selected that it can act on (D431
        /// second amendment). The view finds the lane holding the note, which ties or unties
        /// it in one undo step, as a length change is applied.
        /// </summary>
        public event EventHandler<TieFlags>? SelectedNoteTieRequested;

        /// <summary>
        /// Whether a tie key can act: a note is selected, and either it is already tied on
        /// that side (the key unties it) or a note of the same pitch on its channel ends
        /// exactly where it begins (<see cref="TieFlags.Left"/>) or begins exactly where it
        /// ends (<see cref="TieFlags.Right"/>) (the key ties them). Read from the document in
        /// use — the asset being entered in Asset mode, otherwise the composition — so it
        /// needs no window (D78).
        /// </summary>
        public bool CanTieSelectedNote(TieFlags side)
        {
            IEnumerable<Measure>? measures = IsInputMode && InputWorkspace != null
                ? InputWorkspace.Measures
                : Composition?.Measures;
            if (measures == null) return false;
            if (SelectedNote is { } note)
            {
                var ordered = Services.Editing.NoteTies.OrderedNotesOnChannel(measures, note.Channel);
                var chords = Services.Editing.NoteTies.OrderedChordsOnChannel(measures, note.Channel);   // D445 first amendment
                return Services.Editing.NoteTies.CanToggle(note, ordered, side, chords);
            }
            // D445 second amendment: one note of a chord, selected by itself (double-click).
            if (SelectedChordTone is { } sel)
            {
                int channel = sel.Chord.Channel;
                var ordered = Services.Editing.NoteTies.OrderedNotesOnChannel(measures, channel);
                var chords = Services.Editing.NoteTies.OrderedChordsOnChannel(measures, channel);
                return Services.Editing.NoteTies.CanToggleChordTone(sel.Chord, sel.Tone, ordered, side, chords);
            }
            return false;
        }

        private (ZyChord Chord, ZyNote Tone)? _selectedChordTone;

        /// <summary>
        /// One note of a committed chord selected by itself (D178, by a double-click since
        /// D460's first amendment), or null. Kept apart from <see cref="SelectedNote"/> on
        /// purpose: the tone is the chord's own data, not a note in a bar, and the keypad's
        /// note commands must not act on it as though it were one. Only the tie keys read
        /// it (D445 second amendment, his "chord note tying", 2026-11-08). The piano-roll
        /// lane holding the chord sets and clears it.
        /// </summary>
        public (ZyChord Chord, ZyNote Tone)? SelectedChordTone
        {
            get => _selectedChordTone;
            set
            {
                var before = _selectedChordTone;
                _selectedChordTone = value;
                bool same = before is { } b && value is { } v
                    ? ReferenceEquals(b.Chord, v.Chord) && ReferenceEquals(b.Tone, v.Tone)
                    : before == null && value == null;
                if (same) return;
                OnPropertyChanged(nameof(SelectedChordTone));
                CommandManager.InvalidateRequerySuggested();   // D350: the keypad re-asks its keys
            }
        }

        private void TieSelectedNote(TieFlags side)
        {
            if (!CanTieSelectedNote(side)) return;
            SelectedNoteTieRequested?.Invoke(this, side);
        }

        /// <summary>
        /// The Articulations page (D431, his order 2026-11-03: "create a page to hold the
        /// articulations ... Except for the fermata, leave that one on the notes page" — "I
        /// intended the articulations alone"). The marks other than the fermata, on the keys
        /// they had on the Notes page, and nothing else: no durations, so no dots either.
        /// </summary>
        private void InitializeArticulationPalette(KeypadModeDefinition mode)
        {
            AddArticulationKeys(mode, fermataOnly: false);
        }

        // ── The Pitches page (D555) ──

        /// <summary>
        /// D555: set by the piano roll view — a letter key (0 = C … 6 = B) turns every
        /// selected note, rest and artifact into a note of that letter, each keeping its
        /// length (<see cref="Views.Controls.NoteChannelLane.ApplyPitchLetter"/>). True when
        /// any changed.
        /// </summary>
        public Func<int, bool>? SelectionPitchLetterRequested { get; set; }

        /// <summary>
        /// D555: set by the piano roll view — an accidental key (−2 double flat … +2 double
        /// sharp) writes every selected note with that accidental on its own letter
        /// (<see cref="Views.Controls.NoteChannelLane.ApplyAccidental"/>).
        /// </summary>
        public Func<int, bool>? SelectionAccidentalRequested { get; set; }

        /// <summary>D555: set by the view — whether the selection holds a note, a rest or an artifact (the letter keys' targets).</summary>
        public Func<bool>? SelectionHasPitchLetterTargets { get; set; }

        /// <summary>D555: set by the view — whether the selection holds a note (the accidental keys' targets).</summary>
        public Func<bool>? SelectionHasNotes { get; set; }

        /// <summary>
        /// D555 first and second amendments: set by the view — how a selected note is written,
        /// as the Notation draws it: its letter (0 = C … 6 = B) and the accidental applied to it
        /// (−2 … +2, null for none); null when its lane is not found.
        /// </summary>
        public Func<ZyNote, (int Letter, int? Accidental)?>? WrittenNameOfNote { get; set; }

        /// <summary>The letter keys of the Pitches page, by letter (0 = C … 6 = B).</summary>
        private static readonly KeypadKey[] PitchLetterKeysByLetter =
        {
            KeypadKey.Num4, KeypadKey.Num5, KeypadKey.Num6,   // C D E
            KeypadKey.Num2, KeypadKey.Num3,                   // F G
            KeypadKey.Num8, KeypadKey.Num9,                   // A B
        };

        /// <summary>The accidental keys of the Pitches page, by semitones (−2 double flat … +2 double sharp).</summary>
        private static KeypadKey? PitchAccidentalKey(int semitones) => semitones switch
        {
            -2 => KeypadKey.Divide,
            -1 => KeypadKey.Num1,
            0 => KeypadKey.Subtract,
            1 => KeypadKey.Num7,
            2 => KeypadKey.Multiply,
            _ => null,
        };

        /// <summary>
        /// D555 first amendment (his order 2026-11-29: "A selected note's name letter should
        /// highlight on the page") and second amendment (the same day: "The flat, sharp or
        /// natural keys should light if they are applied to the note"): the keys lit on the
        /// Pitches page for the note selected alone — the letter it is written on and the
        /// accidental applied to it, in the same lit look as the Notes page's length key (D547).
        /// Empty off the Pitches page, with no note selected alone, and when the note's spelling
        /// cannot be read.
        /// </summary>
        public IReadOnlyCollection<KeypadKey> PitchKeypadLitKeys
        {
            get
            {
                var lit = new List<KeypadKey>();
                if (KeypadMode?.Name != PitchesPaletteMode || SelectedNote is not { } note) return lit;
                (int Letter, int? Accidental)? name = null;
                try { name = WrittenNameOfNote?.Invoke(note); } catch { }
                if (name is not { } written) return lit;
                if (written.Letter >= 0 && written.Letter < PitchLetterKeysByLetter.Length)
                    lit.Add(PitchLetterKeysByLetter[written.Letter]);
                if (written.Accidental is int sign && PitchAccidentalKey(sign) is KeypadKey signKey)
                    lit.Add(signKey);
                return lit;
            }
        }

        /// <summary>
        /// D555 first amendment (his order 2026-11-29: "Reduce the font size of the note names"):
        /// the letters A to G on the Pitches page are drawn at this size, smaller than the 28 of
        /// the other keys' faces.
        /// </summary>
        internal const double PitchLetterFontSize = 20;

        /// <summary>
        /// The Pitches page (D555, his order 2026-11-28), on the keys he named: 8 A, 9 B;
        /// 4 C, 5 D, 6 E; 2 F, 3 G; 1 flat, 7 sharp; divide double flat, times double sharp;
        /// minus natural. The other keys (Num Lock, plus, Enter, 0, the decimal point) are
        /// blank. A letter key is grayed until a note, a rest or an artifact is selected; an
        /// accidental key until a note is (D350, and his words "The accidental keys are
        /// disabled unless a pitched note event is selected").
        /// </summary>
        private void InitializePitchPalette(KeypadModeDefinition mode)
        {
            // D555 first amendment: the selected note's letter key is lit.
            mode.LitKeys = () => PitchKeypadLitKeys;

            void Letter(KeypadKey key, int letter)
            {
                string name = Services.Editing.PitchLetterKeys.NameOf(letter);
                var face = KeyGlyph(name);
                face.FontSize = PitchLetterFontSize;   // D555 first amendment
                mode.KeyDefinitions[key] = new KeypadButtonDefinition
                {
                    Content = face,
                    ToolTip = $"Selected notes, rests and artifacts become {name}, lengths kept.",
                    Command = new RelayCommand(_ => SelectionPitchLetterRequested?.Invoke(letter),
                        _ => SelectionHasPitchLetterTargets?.Invoke() == true)
                };
            }
            void Sign(KeypadKey key, int semitones)
            {
                string name = Services.Editing.PitchLetterKeys.AccidentalName(semitones);
                var face = KeyGlyph(Services.Editing.PitchLetterKeys.SignOf(semitones));
                face.FontFamily = new FontFamily("Segoe UI Symbol");
                mode.KeyDefinitions[key] = new KeypadButtonDefinition
                {
                    Content = face,
                    ToolTip = semitones == 0
                        ? "Writes the selected notes with a natural on their letters. While this key is lit for a single selected note, a press takes the natural off: the note takes the sharp or flat of the key signature, or of an earlier note of its bar."
                        : $"Writes the selected notes with a {name} on their letters. While this key is lit for a single selected note, a press takes the {name} off and leaves the letter's natural.",
                    Command = new RelayCommand(_ => SelectionAccidentalRequested?.Invoke(semitones),
                        _ => SelectionHasNotes?.Invoke() == true)
                };
            }

            Letter(KeypadKey.Num8, 5);   // A
            Letter(KeypadKey.Num9, 6);   // B
            Letter(KeypadKey.Num4, 0);   // C
            Letter(KeypadKey.Num5, 1);   // D
            Letter(KeypadKey.Num6, 2);   // E
            Letter(KeypadKey.Num2, 3);   // F
            Letter(KeypadKey.Num3, 4);   // G
            Sign(KeypadKey.Num1, -1);
            Sign(KeypadKey.Num7, 1);
            Sign(KeypadKey.Divide, -2);
            Sign(KeypadKey.Multiply, 2);
            Sign(KeypadKey.Subtract, 0);
        }

        /// <summary>
        /// The articulation marks, on the keys he named (2026-08-08), split between two
        /// pages since D431: <paramref name="fermataOnly"/> puts the fermata alone (the
        /// Notes page), otherwise every mark but the fermata (the Articulations page).
        /// NOT WIRED: an
        /// articulation is a note attribute and there is no path to set one from here;
        /// he asked for the glyphs, as with the dots and the rest palettes, and the
        /// behavior is his to specify. In LOOSE_ENDS.
        ///
        /// A COMBINING MARK IS DRAWN PLAIN — no margin, no enlargement. This looks like
        /// a detail and is not: these marks carry no advance width, so the layout gives
        /// their TextBlock a box of almost nothing, and a TextBlock clips its text to
        /// its own box. Anything that shifts or enlarges the ink pushes it out of that
        /// box and the mark DISAPPEARS ENTIRELY — it does not overflow, it is not
        /// clipped at the edges, there is simply nothing on the key.
        ///
        /// Both were learned the hard way, on his screen: a FontSize of 40 lost three
        /// marks outright, and a 10-unit bottom margin — which survived a 240-wide test
        /// keypad — lost four of them at the 200 the piano roll actually hosts. The
        /// fermata is the survivor of both, being an ordinary standalone symbol rather
        /// than a combining mark, which is exactly what makes a broken keypad look
        /// half-working instead of obviously wrong.
        ///
        /// So: plain, at the same 28 as every other key. Verify any change to these two
        /// figures by RENDERING THE KEYPAD AT ITS HOSTED WIDTH (200, from
        /// PianoRollView.xaml) and looking at it. A wider test proves nothing.
        /// </summary>
        private void AddArticulationKeys(KeypadModeDefinition mode, bool fermataOnly)
        {
            foreach (var entry in KeypadDurationLayout.Articulations)
            {
                if ((entry == KeypadDurationLayout.Fermata) != fermataOnly) continue;
                mode.KeyDefinitions[entry.Key] = new KeypadButtonDefinition
                {
                    Content = entry.Shape == KeypadDurationLayout.ArticulationShape.FontGlyph
                        ? new TextBlock
                        {
                            Text = entry.Glyph,
                            FontSize = 28,
                            HorizontalAlignment = HorizontalAlignment.Center,
                            VerticalAlignment = VerticalAlignment.Center,
                        }
                        : DrawArticulation(entry.Shape),
                    ToolTip = "Articulation mark: not built yet, so it cannot be applied from here.",
                    // D350: a key that would do nothing is grayed; this one is not wired.
                    Command = new RelayCommand(_ => { /* articulation — not built */ }, _ => false)
                };
            }
        }

        /// <summary>
        /// Draws an articulation mark as shapes on a 24×24 field, scaled to the key by a
        /// Viewbox. Drawing rather than typing is what gives the size, the orientation
        /// and the centring that the font glyph refused.
        ///
        /// All four are in the ABOVE-THE-NOTE orientation, which is the way up he asked
        /// for; the font drew them the other way. Where a mark has two parts, the
        /// staccato dot is the part nearer the note — so it sits BELOW the wedge, the
        /// accent and the tenuto line, all of which stand further from the notehead.
        /// </summary>
        /// <summary>
        /// The side, in device-independent units, of the box a drawn articulation is
        /// scaled into. It is set so a drawn mark carries about as much ink as the two
        /// font glyphs beside it — tenuto and fermata, typed at FontSize 28 — because he
        /// asked for that on 2026-08-08: "they're just a little bit too big now. Try to
        /// make them closer to the size of the fermata and the tenuto marks."
        ///
        /// A drawn shape fills its box; a typed character fills only part of its em, so
        /// the two cannot be matched by giving them the same number. This figure was
        /// arrived at by rendering the keypad at its hosted width and comparing.
        /// </summary>
        private const double DrawnArticulationSize = 20;

        // Internal since 2026-10-21: the row keypad draws the same marks (D390).
        internal static UIElement DrawArticulation(KeypadDurationLayout.ArticulationShape shape)
        {
            var field = new Canvas { Width = 24, Height = 24 };
            Brush ink = Brushes.White;

            switch (shape)
            {
                case KeypadDurationLayout.ArticulationShape.Staccato:
                    field.Children.Add(Dot(ink, 12, 12, 3.6));
                    break;

                case KeypadDurationLayout.ArticulationShape.Staccatissimo:
                    // A filled wedge, point toward the note below it.
                    field.Children.Add(new Polygon
                    {
                        Fill = ink,
                        Points = new PointCollection { new(7.5, 5), new(16.5, 5), new(12, 19) },
                    });
                    break;

                case KeypadDurationLayout.ArticulationShape.MarcatoStaccato:
                    // Accent above, staccato dot below it.
                    field.Children.Add(new Polyline
                    {
                        Stroke = ink,
                        StrokeThickness = 2,
                        StrokeStartLineCap = PenLineCap.Round,
                        StrokeEndLineCap = PenLineCap.Round,
                        StrokeLineJoin = PenLineJoin.Miter,
                        Points = new PointCollection { new(5, 12), new(12, 4), new(19, 12) },
                    });
                    field.Children.Add(Dot(ink, 12, 18.5, 3.2));
                    break;

                case KeypadDurationLayout.ArticulationShape.MezzoStaccato:
                    // Tenuto line above, staccato dot below it.
                    field.Children.Add(new Rectangle
                    {
                        Fill = ink, Width = 16, Height = 2.2,
                        RenderTransform = new TranslateTransform(4, 7),
                    });
                    field.Children.Add(Dot(ink, 12, 16, 3.2));
                    break;
            }

            return new Viewbox
            {
                Child = field,
                Stretch = Stretch.Uniform,
                Width = DrawnArticulationSize,
                Height = DrawnArticulationSize,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
        }

        private static Ellipse Dot(Brush ink, double cx, double cy, double r)
        {
            var dot = new Ellipse { Fill = ink, Width = r * 2, Height = r * 2 };
            Canvas.SetLeft(dot, cx - r);
            Canvas.SetTop(dot, cy - r);
            return dot;
        }

        /// <summary>
        /// The Rests/Artifacts palette: the rest durations on the same keys as the notes
        /// palette, and the ARTIFACT durations beside them on the keys the rests leave
        /// free. Both are drawn as standard notation rests; an artifact is told from a rest
        /// by its colour, the artifact purple. So it was from 2026-08-08 (D115 fourth
        /// amendment) until D380 (2026-10-19) took the artifacts off; D380's first
        /// amendment (2026-11-03) put them back and removed the separate Artifacts page,
        /// which had carried the rest durations alone in purple on the numbered keys.
        ///
        /// The keys set the input duration, exactly as the note keys do \u2014 that much is
        /// the same mechanism. Placing a rest or an artifact from the keypad is NOT
        /// built, with the three exceptions he ordered: a key pressed with a chord selected
        /// whole replaces the chord with a single rest or artifact of that length (D352,
        /// second sentence), a key pressed with a note selected turns the note's front
        /// into one (2026-10-13), and a key pressed with a rest or artifact selected turns
        /// it into one (D433, 2026-11-04) — <see cref="ArmRestDuration"/>. Otherwise he asked
        /// for the glyphs, and inventing the entry behavior would be deciding something
        /// he has not.
        /// </summary>
        private void InitializeRestPalette(KeypadModeDefinition mode)
        {
            // The dot and the double dot — his amendment of 2026-08-08: "both the rests
            // and the artifacts need a dot and a double dot on the delete and insert keys,
            // respectively." What "remove all the accent and duration-affecting marks"
            // takes off this palette is the ARTICULATION marks (which were already
            // absent); a dotted rest is an ordinary rest value and belongs here. The dot
            // is on Delete (the numpad's decimal key) and the double dot on Insert (its
            // zero key), which is where they already sat.
            AddDotKeys(mode, null);

            foreach (var entry in KeypadDurationLayout.Rests)
            {
                int captured = entry.BaseNote;
                mode.KeyDefinitions[entry.Key] = new KeypadButtonDefinition
                {
                    Content = KeyGlyph(entry.Glyph, null),
                    ToolTip = $"Input duration: {DurationName(captured)} rest. A selected note: one goes before it, or takes its front, as the list below says. A selected chord, rest or artifact becomes one.",
                    Command = new RelayCommand(_ => ArmRestDuration(captured, artifact: false))
                };
            }

            foreach (var entry in KeypadDurationLayout.Artifacts)
            {
                int captured = entry.BaseNote;
                mode.KeyDefinitions[entry.Key] = new KeypadButtonDefinition
                {
                    Content = KeyGlyph(entry.Glyph, ArtifactGlyphBrush),
                    ToolTip = $"Input duration: {DurationName(captured)} (artifact). A selected note: one goes before it, or takes its front, as the list below says. A selected chord, rest or artifact becomes one.",
                    Command = new RelayCommand(_ => ArmRestDuration(captured, artifact: true))
                };
            }
        }

        #region MIDI recording (rulings D314–D317, D326, D329, D331, D332)

        // The state of the keypad's MIDI page. It lives here, not in the keypad or the
        // roll, so that a take can be set up and driven with no window (D78). It is not
        // composition data and is not saved.

        private IReadOnlyList<int> _recordArmedChannels = Array.Empty<int>();
        private Services.Midi.Recording.TakeWriteMode _recordMode = Services.Midi.Recording.TakeWriteMode.Add;
        private bool _recordClickOn = true;
        private bool _recordMusicOn = true;
        private bool _isRecordingTake;
        private KeypadKey? _recordModeKeypadKey;

        /// <summary>
        /// The channels chosen to record into (D332), in channel order; empty when none
        /// is. They are chosen from the list the MIDI page's Enter key opens and shown
        /// as dots on the piano roll's bottom bar. A take is written to every one of them.
        /// </summary>
        public IReadOnlyList<int> RecordArmedChannels
        {
            get => _recordArmedChannels;
            private set => SetProperty(ref _recordArmedChannels, value ?? (IReadOnlyList<int>)Array.Empty<int>());
        }

        /// <summary>
        /// What a take does to the music already in the channel (D331): ADD cuts only
        /// what each played note lands on, REPLACE clears the whole stretch played first,
        /// PUSH moves what follows later to make room.
        /// </summary>
        public Services.Midi.Recording.TakeWriteMode RecordMode
        {
            get => _recordMode;
            set
            {
                if (!SetProperty(ref _recordMode, value)) return;
                if (KeypadMode?.Name == MidiPaletteName) RecordModeKeypadKey = KeyOfRecordMode(value);
            }
        }

        /// <summary>
        /// The MIDI page key lit for the mode in force — 7, 8 or 9 — while that page is
        /// showing, and null on every other page; the view latches it.
        /// </summary>
        public KeypadKey? RecordModeKeypadKey
        {
            get => _recordModeKeypadKey;
            private set => SetProperty(ref _recordModeKeypadKey, value);
        }

        /// <summary>D315: whether the metronome click sounds during a take.</summary>
        public bool RecordClickOn
        {
            get => _recordClickOn;
            set => SetProperty(ref _recordClickOn, value);
        }

        private int? _recordClickLevel;

        /// <summary>
        /// How loud the recording click is, in steps of 0 (silent) to 10 (D337). Set
        /// from the MIDI page's Softer and Louder keys, kept in the settings file,
        /// and applied to the click by the roll.
        /// </summary>
        public int RecordClickLevel
        {
            get
            {
                if (_recordClickLevel == null)
                {
                    try { _recordClickLevel = new Services.Settings.SharedSettingsStore().Load().RecordClickLevel; }
                    catch { _recordClickLevel = Services.Playback.MetronomeClickSampleProvider.DefaultLevelStep; }
                    _recordClickLevel = Math.Clamp(_recordClickLevel.Value, 0, Services.Playback.MetronomeClickSampleProvider.LevelSteps);
                }
                return _recordClickLevel.Value;
            }
            set
            {
                int level = Math.Clamp(value, 0, Services.Playback.MetronomeClickSampleProvider.LevelSteps);
                bool changed = level != RecordClickLevel;
                _recordClickLevel = level;
                if (changed)
                {
                    try
                    {
                        var store = new Services.Settings.SharedSettingsStore();
                        var settings = store.Load();
                        settings.RecordClickLevel = level;
                        store.Save(settings);
                    }
                    catch { }
                }
                // Raised even at the top or bottom step, so the roll sounds the click
                // and the key is seen to have been answered.
                OnPropertyChanged(nameof(RecordClickLevel));
                StatusText = level == 0
                    ? "Click level 0 of 10: silent."
                    : $"Click level {level} of {Services.Playback.MetronomeClickSampleProvider.LevelSteps}.";
                if (KeypadMode?.Name == MidiPaletteName) SetKeypadMode(MidiPaletteName);
            }
        }

        /// <summary>
        /// D315: whether the composition sounds during a take. Off, a take runs against
        /// the click alone. It has no effect on ordinary playback.
        /// </summary>
        public bool RecordMusicOn
        {
            get => _recordMusicOn;
            set => SetProperty(ref _recordMusicOn, value);
        }

        /// <summary>
        /// True from the press of the MIDI page's Start key — while the take waits for
        /// its first note (D329) and while it runs — until it ends. Set by the roll.
        /// </summary>
        public bool IsRecordingTake
        {
            get => _isRecordingTake;
            private set => SetProperty(ref _isRecordingTake, value);
        }

        /// <summary>Raised by the MIDI page's Start / Stop key; the roll begins or ends a take.</summary>
        public event EventHandler? RecordTakeToggleRequested;

        /// <summary>Raised by the MIDI page's Enter key; the roll opens the channel list at the keypad.</summary>
        public event EventHandler? RecordChannelListRequested;

        /// <summary>The metric voice channels a take can be recorded into, in channel order.</summary>
        public IReadOnlyList<int> RecordableChannels()
        {
            if (_composition == null) return Array.Empty<int>();
            return _composition.ChannelMetadata.Values
                .Where(m => m.ChannelKind == ChannelKind.MetricPitchSurface
                         || m.ChannelKind == ChannelKind.MetricIndefPitchSurface)
                .Select(m => m.ChannelIndex)
                .OrderBy(c => c)
                .ToList();
        }

        /// <summary>
        /// Adds a channel to the ones recorded into, or takes it out if it is already
        /// one. A channel that is not a metric voice channel of the open composition is
        /// refused and nothing changes.
        /// </summary>
        public void ToggleRecordChannel(int channelIndex)
        {
            if (!RecordableChannels().Contains(channelIndex)) return;
            var chosen = _recordArmedChannels.ToList();
            if (!chosen.Remove(channelIndex)) chosen.Add(channelIndex);
            chosen.Sort();
            RecordArmedChannels = chosen;
            StatusText = chosen.Count == 0
                ? "No channel is chosen for recording."
                : "Recording into " + string.Join(", ", chosen.Select(c => $"Voice {c + 1}")) + ".";
        }

        /// <summary>Empties the list of channels recorded into.</summary>
        public void ClearRecordChannels() => RecordArmedChannels = Array.Empty<int>();

        /// <summary>Opens the keypad's MIDI page.</summary>
        public void EnterRecordMode() => SetKeypadMode(MidiPaletteName);

        /// <summary>
        /// Told by the roll when a take begins (waiting for its first note counts) and
        /// when it ends, so the Start / Stop key reads the right way round and the word
        /// on the piano roll's bottom bar turns red.
        /// </summary>
        public void NotifyRecordingTake(bool recording)
        {
            if (_isRecordingTake == recording) return;
            IsRecordingTake = recording;
            if (KeypadMode?.Name == MidiPaletteName) SetKeypadMode(MidiPaletteName);
        }

        private static KeypadKey KeyOfRecordMode(Services.Midi.Recording.TakeWriteMode mode) => mode switch
        {
            Services.Midi.Recording.TakeWriteMode.Replace => KeypadKey.Num8,
            Services.Midi.Recording.TakeWriteMode.Push => KeypadKey.Num9,
            _ => KeypadKey.Num7,
        };

        private static TextBlock RecordKeyLabel(string text) => new TextBlock
        {
            Text = text,
            FontSize = 11,
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };

        /// <summary>
        /// Builds the MIDI page, to his layout of 2026-10-06 (D331): 7 8 9 are Add,
        /// Replace and Push, of which one is in force and lit; Enter opens the list of
        /// channels (D332); 0 starts and stops a take; minus leaves the page. Num Lock
        /// and the star are the click and the music, each naming the state it is in.
        /// </summary>
        private void InitializeRecordMode(KeypadModeDefinition mode)
        {
            void ModeKey(KeypadKey key, string label, Services.Midi.Recording.TakeWriteMode value, string toolTip) =>
                mode.KeyDefinitions[key] = new KeypadButtonDefinition
                {
                    Content = RecordKeyLabel(label),
                    ToolTip = toolTip,
                    Command = new RelayCommand(_ => RecordMode = value)
                };
            ModeKey(KeypadKey.Num7, "Add", Services.Midi.Recording.TakeWriteMode.Add,
                "Take mode: each note played cuts only what it lands on.");
            ModeKey(KeypadKey.Num8, "Replace", Services.Midi.Recording.TakeWriteMode.Replace,
                "Take mode: the stretch played is cleared first, silences included.");
            ModeKey(KeypadKey.Num9, "Push", Services.Midi.Recording.TakeWriteMode.Push,
                "Take mode: the music from your first note on moves later.");

            mode.KeyDefinitions[KeypadKey.NumLock] = new KeypadButtonDefinition
            {
                Content = RecordKeyLabel(RecordClickOn ? "Click on" : "Click off"),
                ToolTip = "Turns the metronome click heard during a take on or off.",
                Command = new RelayCommand(_ => { RecordClickOn = !RecordClickOn; SetKeypadMode(MidiPaletteName); })
            };
            mode.KeyDefinitions[KeypadKey.Multiply] = new KeypadButtonDefinition
            {
                Content = RecordKeyLabel(RecordMusicOn ? "Music on" : "Music off"),
                ToolTip = "Turns the composition's sound during a take on or off.",
                Command = new RelayCommand(_ => { RecordMusicOn = !RecordMusicOn; SetKeypadMode(MidiPaletteName); })
            };
            // The click's loudness (D337): softer and louder either side of the level.
            mode.KeyDefinitions[KeypadKey.Num4] = new KeypadButtonDefinition
            {
                Content = RecordKeyLabel("Click softer"),
                ToolTip = "Makes the click one step softer and sounds it once.",
                Command = new RelayCommand(_ => RecordClickLevel--)
            };
            mode.KeyDefinitions[KeypadKey.Num5] = new KeypadButtonDefinition
            {
                Content = RecordKeyLabel($"Click level {RecordClickLevel}"),
                ToolTip = "The click's level, 0 to 10; pressing sounds the click once.",
                Command = new RelayCommand(_ => RecordClickLevel = RecordClickLevel)
            };
            mode.KeyDefinitions[KeypadKey.Num6] = new KeypadButtonDefinition
            {
                Content = RecordKeyLabel("Click louder"),
                ToolTip = "Makes the click one step louder and sounds it once.",
                Command = new RelayCommand(_ => RecordClickLevel++)
            };
            mode.KeyDefinitions[KeypadKey.Subtract] = new KeypadButtonDefinition
            {
                Content = RecordKeyLabel("End"),
                ToolTip = "Leaves the MIDI page; the keypad returns to Notes.",
                Command = new RelayCommand(_ => SetKeypadMode("NOTES"))
            };
            mode.KeyDefinitions[KeypadKey.Enter] = new KeypadButtonDefinition
            {
                Content = RecordKeyLabel("Channels"),
                ToolTip = "Opens the list of channels the take is recorded into.",
                Command = new RelayCommand(_ => RecordChannelListRequested?.Invoke(this, EventArgs.Empty))
            };
            mode.KeyDefinitions[KeypadKey.Num0] = new KeypadButtonDefinition
            {
                Content = RecordKeyLabel(_isRecordingTake ? "Stop" : "Start"),
                ToolTip = "Starts a take, or stops the take running.",
                Command = new RelayCommand(_ => RecordTakeToggleRequested?.Invoke(this, EventArgs.Empty))
            };
        }

        #endregion

        #region Marker Insertion (context/meta markers)

        private MarkerMode _markerMode = MarkerMode.Off;
        private int _markerTargetChannel = -1;
        private MarkerKind _armedMarkerKind = MarkerKind.TimeSignature;
        private ulong _cursorChronon;

        /// <summary>Current marker-insertion mode (Off / Channel). The third, Master, whose keys
        /// dropped a time signature, key or tempo at the cursor, is withdrawn (D399 sixth
        /// amendment, his "We no longer need those markers").</summary>
        public MarkerMode CurrentMarkerMode
        {
            get => _markerMode;
            private set { if (SetProperty(ref _markerMode, value)) OnPropertyChanged(nameof(IsInMarkerMode)); }
        }

        /// <summary>True while placing markers.</summary>
        public bool IsInMarkerMode => _markerMode != MarkerMode.Off;

        /// <summary>The voice channel channel-marker mode targets (-1 = none).</summary>
        public int MarkerTargetChannel { get => _markerTargetChannel; private set => SetProperty(ref _markerTargetChannel, value); }

        /// <summary>The marker kind currently armed on the keypad (mirrors SelectedNoteDuration).</summary>
        public MarkerKind ArmedMarkerKind { get => _armedMarkerKind; set => SetProperty(ref _armedMarkerKind, value); }

        private KeypadKey? _armedMarkerKeypadKey;
        /// <summary>The keypad key whose marker kind is currently armed (null = nothing armed).
        /// The view latches that button's highlight until marker mode ends.</summary>
        public KeypadKey? ArmedMarkerKeypadKey { get => _armedMarkerKeypadKey; private set => SetProperty(ref _armedMarkerKeypadKey, value); }

        /// <summary>Latest cursor (playhead) position in chronons; the view keeps this current.</summary>
        public ulong CursorChronon { get => _cursorChronon; set => SetProperty(ref _cursorChronon, value); }

        /// <summary>Raised when marker mode is entered or exited, so the view can dim the other voices.</summary>
        public event EventHandler? MarkerModeChanged;

        /// <summary>Raised after a marker is stored (channel or root), so the view can redraw the MarkerLane.</summary>
        public event EventHandler? MarkersChanged;

        /// <summary>Enter channel-marker mode for a specific voice channel (via Alt-Click on one of its notes).</summary>
        public void EnterChannelMarkerMode(int channelIndex)
        {
            MarkerTargetChannel = channelIndex;
            CurrentMarkerMode = MarkerMode.Channel;
            SetKeypadMode("MARKERS");
            StatusText = $"Marker mode - channel {channelIndex}: arm a marker on the keypad, click the lane to place. Pick another keypad function to exit.";
            MarkerModeChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Leave marker mode. Does not itself change the keypad mode (the caller does).</summary>
        public void ExitMarkerMode()
        {
            if (_markerMode == MarkerMode.Off) return;
            CurrentMarkerMode = MarkerMode.Off;
            MarkerTargetChannel = -1;
            ArmedMarkerKeypadKey = null;
            StatusText = "Ready";
            MarkerModeChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Build the MARKERS keypad palette: the marks of one voice that no dialog sets.
        /// In a composition Key and Clef are not among them (D399 sixth amendment, 2026-12-12):
        /// the measure numbers' signatures window sets them, as it does the time signature. That
        /// window does not open on an asset, so in Asset mode the two keys stay.</summary>
        private void InitializeMarkerMode(KeypadModeDefinition mode)
        {
            if (IsAssetMode)
            {
                AddMarkerKey(mode, KeypadKey.Num1, "Key", MarkerKind.KeySignature);
                AddMarkerKey(mode, KeypadKey.Num2, "Clef", MarkerKind.Clef);
            }
            AddMarkerKey(mode, KeypadKey.Num3, "Tup", MarkerKind.Tuplet);
            AddMarkerKey(mode, KeypadKey.Num4, "Slur", MarkerKind.Slur);
            AddMarkerKey(mode, KeypadKey.Num5, "Hair", MarkerKind.Hairpin);
            AddMarkerKey(mode, KeypadKey.Num6, "8va", MarkerKind.Ottava);
            AddMarkerKey(mode, KeypadKey.Num7, "Ped", MarkerKind.Pedal);

            // Bottom-left (wide zero) key = the explicit way OUT of marker mode. Needed because
            // the whole lane is a placement surface while marking, so a blank-space click places
            // a marker instead of deselecting the mode.
            mode.KeyDefinitions[KeypadKey.Num0] = new KeypadButtonDefinition
            {
                Content = new TextBlock
                {
                    Text = "End Marking",
                    FontSize = 12,
                    TextWrapping = TextWrapping.Wrap,
                    TextAlignment = TextAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                },
                ToolTip = "Leaves marker mode; the keypad returns to Notes.",
                Command = new RelayCommand(_ => SetKeypadMode("NOTES"))
            };
        }

        private void AddMarkerKey(KeypadModeDefinition mode, KeypadKey key, string label, MarkerKind kind)
        {
            mode.KeyDefinitions[key] = new KeypadButtonDefinition
            {
                Content = new TextBlock { Text = label, FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
                ToolTip = $"Arms a {MarkerKindName(kind)} marker; click the channel to place it.",
                Command = new RelayCommand(_ => OnMarkerKeyPressed(kind, key))
            };
        }

        /// <summary>The written name of a marker kind, for a key's tooltip.</summary>
        private static string MarkerKindName(MarkerKind kind) => kind switch
        {
            MarkerKind.TimeSignature => "time signature",
            MarkerKind.KeySignature => "key signature",
            MarkerKind.TempoChange => "tempo",
            MarkerKind.Clef => "clef",
            MarkerKind.Tuplet => "tuplet",
            MarkerKind.Slur => "slur",
            MarkerKind.Hairpin => "hairpin",
            MarkerKind.Ottava => "ottava",
            MarkerKind.Pedal => "pedal",
            _ => kind.ToString().ToLowerInvariant(),
        };

        /// <summary>A marker key was pressed: arm the kind and latch its keypad key; the
        /// crosshair-click on the channel places it.</summary>
        private void OnMarkerKeyPressed(MarkerKind kind, KeypadKey key)
        {
            ArmedMarkerKind = kind;
            ArmedMarkerKeypadKey = key;
        }

        /// <summary>
        /// D408 seventh amendment (his rule 2026-11-22: "in a modal piece, all staves share the
        /// same mode"): a key marker placed where the staves stand in a chant mode starts in
        /// that mode, not in C major, so placing it leaves the staves sharing; its Edit dialog
        /// then changes the mode on every staff.
        /// </summary>
        private void TakeTheSharedMode(ChronLine marker, ulong chronon, int? channelIndex)
        {
            if (marker is not ZyKeySignature key || IsAssetMode || _composition == null) return;
            if (Services.Editing.ModalStaves.ModeOfOtherStaves(_composition, chronon, channelIndex) is { } shared)
                key.Signature = shared;
            // D592 second amendment: where no key stands and a style's or a placed Mode attribute
            // gives the mode, the marker starts in that mode, so that placing it changes nothing.
            else if (channelIndex is int staff && Services.Editing.KeyMeetsMode.StandingAt(_composition, staff, chronon) is { } standing)
                key.Signature = IdiomSignature.FromKey(standing.Key, standing.Plagal ? ModeAmbitus.Plagal : ModeAmbitus.Authentic);
        }

        /// <summary>Channel-marker placement — the roll calls this on a crosshair-click. Builds the real
        /// marker and stores it inline in the target voice channel via <see cref="InputWorkspace.AddMarker"/>
        /// (which maps the absolute chronon to a measure and stamps the positional fields). Falls back to a
        /// log-only "would place" if no workspace is loaded to store into.</summary>
        public void PlaceChannelMarkerAt(int channelIndex, ulong chronon)
        {
            // D400: one time signature for all staves — polymeter is not supported, so a
            // time-signature marker is never placed on one voice channel: the signatures
            // window's editor sets it.
            if (ArmedMarkerKind == MarkerKind.TimeSignature)
            {
                Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                    "MarkerPlacement",
                    $"REFUSED TimeSignature -> channel {channelIndex} @ chronon {chronon}: one time signature serves every channel (D400).");
                StatusText = "No marker is chosen: press a marker key on the keypad first. (A time signature is set from the measure numbers' signatures window.)";
                return;
            }

            var marker = MarkerFactory.Create(ArmedMarkerKind, chronon, channelIndex);
            TakeTheSharedMode(marker, chronon, channelIndex);
            var measures = ActiveDocumentMeasures();
            ChronLine? placed = measures != null
                ? MarkerPlacement.PlaceMarker(measures, chronon, marker, channelIndex)
                : null;
            LogMarkerPlacement(marker, $"channel {channelIndex}", chronon, stored: placed != null);
            if (placed == null) return;
            // One undo step, and in the composition a change not yet saved.
            if (ActiveDocument() is { } document)
                Services.Editing.MarkerEdits.RecordPlaced(document, measures!, IsAssetMode ? null : _composition, placed, NotifyMarkersChanged);
            MarkersChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>The document the roll holds, as the note lanes record their edits
        /// against it: the asset's workspace in asset mode, else the composition.</summary>
        internal object? ActiveDocument() => IsAssetMode && InputWorkspace != null ? InputWorkspace : _composition;

        /// <summary>The measures of the document the roll currently holds — the asset InputWorkspace in
        /// asset mode, else the live Composition. A marker belongs to whatever is loaded; placement must
        /// not privilege one surface (CONTEXT_META_MARKERS_DESIGN.md §7).</summary>
        private System.Collections.Generic.IReadOnlyList<Models.Measure>? ActiveDocumentMeasures()
        {
            if (IsAssetMode && InputWorkspace != null) return InputWorkspace.Measures;
            return _composition?.Measures;
        }

        /// <summary>Raises <see cref="MarkersChanged"/> for a change made outside this class —
        /// the marker lane's value edits and deletions — so every marker listener (the lane
        /// redraw, the cursor-chord window) refreshes through the one event.</summary>
        public void NotifyMarkersChanged() => MarkersChanged?.Invoke(this, EventArgs.Empty);

        private void LogMarkerPlacement(ChronLine marker, string target, ulong chronon, bool stored)
        {
            string verb = stored ? "PLACED" : "WOULD PLACE";
            Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                "MarkerPlacement",
                $"{verb} {marker.EventType} -> {target} @ chronon {chronon}  [{marker}]");
            StatusText = stored
                ? $"Marker: {marker.EventType} -> {target} @ {chronon}"
                : $"Marker: {marker.EventType} -> {target} @ {chronon} (stub - not yet stored)";
        }

        #endregion

        public ICommand CreateChannelSetCommand => _createChannelSetCommand ??= new RelayCommand(_ => CreateChannelSet());
        public ICommand DeleteChannelSetCommand => _deleteChannelSetCommand ??= new RelayCommand(_ => DeleteSelectedChannelSet(), _ => SelectedChannelSet != null && !(SelectedChannelSet?.IsSystemDefault ?? false));
        public ICommand SaveChannelSetsCommand => _saveChannelSetsCommand ??= new RelayCommand(_ => SaveChannelSets());
        public ICommand LoadChannelSetsCommand => _loadChannelSetsCommand ??= new RelayCommand(_ => LoadChannelSets());
        public ICommand OpenChannelViewSetsCommand => _openChannelViewSetsCommand ??= new RelayCommand(_ => OnOpenChannelViewSets());
        public ICommand ClearWorkspaceCommand => _clearWorkspaceCommand ??= new RelayCommand(
            _ => ClearWorkspace(),
            _ => AssetWorkspace != null
                 || Composition != null
                 || DiatonicModalMonophonyStudioWindow.Instance != null
        );

        /// <summary>
        /// Saves the current asset workspace back to the system melody-asset library.
        /// Builds a fresh <see cref="MelodyAsset"/> from the working copy in the workspace
        /// and registers it via <see cref="MelodyAssetManager"/>. Metadata from the source
        /// asset template (if any) is preserved; the workspace's edited <see cref="InputWorkspace.Name"/>
        /// becomes the saved <c>ResourceNameId</c>.
        /// </summary>
        public ICommand SaveAssetCommand => _saveAssetCommand ??= new RelayCommand(
            param => SaveCurrentAsset(renameInPlace: param is bool b && b),
            _ => AssetWorkspace != null && Mode == PianoRollMode.Asset
        );

        private void CreateChannelSet()
        {
            var targetCollection = ChannelSets;
            var name = $"Set {targetCollection.Count + 1}";
            IEnumerable<int> seedChannels = SelectedChannelSet?.ChannelIndices
                ?? _composition?.ChannelSets.FirstOrDefault(cs => cs.IsSystemDefault)?.ChannelIndices
                ?? new List<int>();
            var set = new ChannelSet(name, seedChannels)
            {
                IsSystemDefault = false
            };
            targetCollection.Add(set);
            SelectedChannelSet = set;
        }

        private void DeleteSelectedChannelSet()
        {
            if (SelectedChannelSet == null) return;
            if (SelectedChannelSet.IsSystemDefault)
            {
                StatusText = "The default channel set cannot be deleted.";
                return;
            }

            var idx = ChannelSets.IndexOf(SelectedChannelSet);
            ChannelSets.Remove(SelectedChannelSet);
            SelectedChannelSet = ChannelSets.ElementAtOrDefault(Math.Max(0, idx - 1));
        }

        private void SaveChannelSets()
        {
            StatusText = "Channel sets are saved automatically with the composition.";
        }

        private void LoadChannelSets()
        {
            if (_composition == null)
            {
                StatusText = "Open a composition to import legacy channel sets.";
                return;
            }

            var store = new ChannelSetStore();
            var imported = store.ImportIntoComposition(_composition);
            if (imported > 0)
            {
                ChannelSets = _composition.ChannelSets;
                SelectedChannelSet ??= ChannelSets.FirstOrDefault();
                StatusText = $"Imported {imported} legacy channel set(s).";
            }
            else
            {
                StatusText = "No legacy channel sets were found to import.";
            }
        }

        private void OnOpenChannelViewSets()
        {
            if (_composition != null)
            {
                _composition.EnsureDefaultChannelSet();
                ChannelSets = _composition.ChannelSets;
                SelectedChannelSet ??= ChannelSets.FirstOrDefault();
            }
            else if (ChannelSets.Count == 0)
            {
                InitializeDefaultChannelSets();
            }
            StatusText = "Channel View Sets opened";
            OpenChannelViewSetsRequested?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Current piano roll mode (Composition, Performance, or Asset).
        /// </summary>
        public PianoRollMode Mode
        {
            get => _mode;
            set
            {
                if (SetProperty(ref _mode, value))
                {
                    OnPropertyChanged(nameof(IsCompositionMode));
                    OnPropertyChanged(nameof(IsPerformanceMode));
                    OnPropertyChanged(nameof(IsAssetMode));
                    OnPropertyChanged(nameof(ModeName));
                    OnPropertyChanged(nameof(ModeDescription));
                    OnPropertyChanged(nameof(LoadedItemName));

                    // Create asset workspace when entering asset mode
                    if (_mode == PianoRollMode.Asset && _assetWorkspace == null)
                    {
                        // Use composition's PPQ if available, otherwise use default 480
                        int ppq = _composition?.TicksPerQuarterNote ?? 480;
                        ZyMeter? meter = MeterLookup.SharedMeter(_composition?.Measures.FirstOrDefault())
                                      ?? _meterRegistry.GetDefaultResourceMeter();

                        // Use the property setter to ensure proper notifications
                        _sourceAssetTemplate = null;
                        _owningGeneratorWindow = null;
                        AssetWorkspace = NewBlankAssetWorkspace(ppq, meter);
                        StatusText = "Asset workspace ready - click to add notes";
                    }

                    UpdateStatusForMode();

                    // Fire AssetModeChanged AFTER workspace is created
                    if (_mode == PianoRollMode.Asset || _assetWorkspace != null)
                    {
                        AssetModeChanged?.Invoke(this, EventArgs.Empty);
                    }

                    // D478: the Save button's light follows the content now shown.
                    RefreshSaveLight();
                    SoundInTuningOfWhatIsShown();   // D580
                }
            }
        }

        /// <summary>
        /// Convenience binding for Composition mode.
        /// </summary>
        public bool IsCompositionMode
        {
            get => Mode == PianoRollMode.Composition;
            set { if (value) Mode = PianoRollMode.Composition; }
        }

        /// <summary>
        /// Convenience binding for Performance mode.
        /// </summary>
        public bool IsPerformanceMode
        {
            get => Mode == PianoRollMode.Performance;
            set { if (value) Mode = PianoRollMode.Performance; }
        }

        /// <summary>
        /// Convenience binding for Asset mode.
        /// </summary>
        public bool IsAssetMode
        {
            get => Mode == PianoRollMode.Asset;
            set { if (value) Mode = PianoRollMode.Asset; }
        }

        /// <summary>
        /// Display string for the current mode.
        /// </summary>
        public string ModeName => Mode.ToString();

        /// <summary>
        /// Description of current mode for UI display.
        /// </summary>
        public string ModeDescription => Mode switch
        {
            PianoRollMode.Composition => "Composition - Edit your piece",
            PianoRollMode.Performance => "Performance - Play and perform",
            PianoRollMode.Asset => "Asset - Create reusable patterns",
            _ => "Unknown"
        };

        // Snap-to metric time options (UI dropdown)
        public sealed record SnapOption(string Symbol, string Label)
        {
            public override string ToString() => $"{Symbol} {Label}";
        }

        private static readonly SnapOption[] _snapToOptions = new[]
        {
            new SnapOption("\uD834\uDD5D", "Whole"),
            new SnapOption("\uD834\uDD5E", "1/2"),
            new SnapOption("\uD834\uDD5F", "1/4"),
            new SnapOption("\uD834\uDD60", "1/8"),
            new SnapOption("\uD834\uDD61", "1/16")
        };
        public IReadOnlyList<SnapOption> SnapToOptions => _snapToOptions;

        private SnapOption _selectedSnapTo = _snapToOptions[2];
        public SnapOption SelectedSnapTo
        {
            get => _selectedSnapTo;
            set => SetProperty(ref _selectedSnapTo, value);
        }

        // D495 (his order 2026-11-12): Snap is ON by default and whenever the program opens
        // (it was off, so function/tempo lanes would not quantize new anchors unasked). It is
        // not saved; each run begins with it on.
        private bool _snapEnabled = true;
        public bool SnapEnabled
        {
            get => _snapEnabled;
            set
            {
                if (SetProperty(ref _snapEnabled, value))
                {
                    StatusText = _snapEnabled ? $"Snap: On ({SelectedSnapTo.Label})" : "Snap: Off";
                }
            }
        }

        /// <summary>
        /// Returns the grid division corresponding to the current snap selection.
        /// Whole = 1, 1/2 = 2, 1/4 = 4, 1/8 = 8, 1/16 = 16.
        /// Returns 0 when snap is disabled.
        /// </summary>
        public int SnapToGridDivision => !_snapEnabled ? 0 : SelectedSnapTo.Label switch
        {
            "Whole" => 1,
            "1/2" => 2,
            "1/4" => 4,
            "1/8" => 8,
            "1/16" => 16,
            _ => 4
        };

        /// <summary>
        /// Status text displayed in the piano roll
        /// </summary>
        public string StatusText
        {
            get => _statusText;
            set => SetProperty(ref _statusText, value);
        }

        private void OnCompositionTitleChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(Models.Composition.Title) && !IsAssetMode)
                OnPropertyChanged(nameof(LoadedItemName));
            // D478: a composition change or save lights or clears the roll's Save button.
            if (e.PropertyName == nameof(Models.Composition.HasUnsavedChanges))
                RefreshSaveLight();
            if (e.PropertyName == nameof(Models.Composition.Tuning))
                SoundInTuningOfWhatIsShown();
        }

        /// <summary>
        /// The tuning of what the piano roll shows (D580): in Asset mode the asset's own,
        /// otherwise the composition's. Null is standard equal temperament.
        /// </summary>
        public Models.Resources.Tunings.TuningAsset? TuningOfWhatIsShown
            => IsAssetMode ? _sourceAssetTemplate?.Tuning : _composition?.Tuning;

        // Playback, the cursor drag and the sounding of a clicked note all go through the one
        // player, so the tuning is put on it whenever what is shown changes.
        // A window that plays in a tuning of its own calls this when it stops.
        internal void SoundInTuningOfWhatIsShown() => _soundfontPlayer?.SoundInTuning(TuningOfWhatIsShown);

        /// <summary>
        /// The composition currently loaded into the editor. When changed, the view should re-render notes.
        /// </summary>
        public Composition? Composition
        {
            get => _composition;
            set
            {
                if (ReferenceEquals(_composition, value)) return;

                var previous = _composition;
                if (SetProperty(ref _composition, value))
                {
                    if (previous != null)
                    {
                        previous.FunctionCurveChanged -= OnCompositionFunctionCurveChanged;
                        previous.PropertyChanged -= OnCompositionTitleChanged;
                    }
                    if (value != null)
                    {
                        value.FunctionCurveChanged -= OnCompositionFunctionCurveChanged;
                        value.FunctionCurveChanged += OnCompositionFunctionCurveChanged;
                        // A title given after the load — the save box naming a new
                        // composition (D446) — reaches the name readout too.
                        value.PropertyChanged -= OnCompositionTitleChanged;
                        value.PropertyChanged += OnCompositionTitleChanged;
                    }
                    // Show the lane when a composition is present
                    ShowOpenDeepChannelsLane = value != null;
                    OnPropertyChanged(nameof(HasComposition));
                    OnPropertyChanged(nameof(ActiveDataChannels)); // Notify active channels on composition change
                    OnPropertyChanged(nameof(AvailableChannels));
                    OnPropertyChanged(nameof(LoadedItemName));
                    SyncChannelSetsFromComposition();
                    RefreshSaveLight();   // D478
                    SoundInTuningOfWhatIsShown();   // D580

                    // D143 is checked at the door: whatever produced this material,
                    // it arrives here, so one check covers every generator, every
                    // file and every future producer without trusting any of them.
                    if (value != null)
                    {
                        Services.Editing.MetricEventSpanValidator.CheckAndReport(
                            value.Measures,
                            $"Composition '{value.Title}' loaded into the piano roll",
                            channel => value.GetChannelMetadata(channel)?.ChannelKind
                                       == ChannelKind.AmetricPitchSurface);
                    }

                    // D422 first amendment: a composition loaded while an asset is being
                    // entered puts the roll in Composition mode. An asset holding unsaved
                    // notes is set aside as it stands, and the view says how to resume it.
                    // Performance mode is kept.
                    if (value != null && Mode == PianoRollMode.Asset)
                    {
                        bool setAside = HasUnsavedAssetWork;
                        string assetName = _assetWorkspace?.Name?.Trim() ?? string.Empty;
                        Mode = PianoRollMode.Composition;
                        if (setAside)
                            AssetSetAsideForComposition?.Invoke(this,
                                new AssetSetAsideEventArgs(assetName, value.Title ?? string.Empty));
                    }
                }
            }
        }

        /// <summary>
        /// Whether a composition is currently loaded (non-null).
        /// </summary>
        public bool HasComposition => _composition != null;

        /// <summary>
        /// The currently selected note, tracked independently of Composition.CurrentSelection
        /// so that keypad commands work in both composition and asset modes.
        /// </summary>
        public ZyNote? SelectedNote
        {
            get => _selectedNote;
            set
            {
                if (SetProperty(ref _selectedNote, value))
                {
                    if (value != null) { SelectedRest = null; SelectedChordTone = null; }   // D433: one thing selected at a time; D445 second amendment
                    EndChordSessionIfSubjectDeselected();          // D351
                    CommandManager.InvalidateRequerySuggested();   // D350: the keypad re-asks its keys
                }
            }
        }

        /// <summary>
        /// Whether to show the bottom lane prompting users to open deep channels.
        /// </summary>
        public bool ShowOpenDeepChannelsLane
        {
            get => _showOpenDeepChannelsLane;
            set => SetProperty(ref _showOpenDeepChannelsLane, value);
        }

        /// <summary>
        /// Command to open deep channels UI.
        /// </summary>
        public ICommand OpenDeepChannelsCommand => _openDeepChannelsCommand ??= new RelayCommand(_ => OnOpenDeepChannels());

        private void OnOpenDeepChannels()
        {
            // Placeholder: toggle flag; actual UI hookup can be implemented later
            ShowOpenDeepChannelsLane = false;
            StatusText = "Deep channels opened";
        }

        /// <summary>
        /// Debug toggle: show StartEx label near playhead in lane
        /// </summary>
        public bool ShowStartExDebug
        {
            get => _showStartExDebug;
            set => SetProperty(ref _showStartExDebug, value);
        }

        /// <summary>
        /// Command to toggle the StartEx debug overlay.
        /// </summary>
        public ICommand ToggleStartExDebugCommand => _toggleStartExDebugCommand ??= new RelayCommand(_ => ShowStartExDebug = !ShowStartExDebug);

        public IEnumerable<int> AllNoteChannels => Enumerable.Range(0, 16);

        // Channels with data in current composition
        public IEnumerable<int> ActiveDataChannels => _composition == null
            ? Enumerable.Empty<int>()
            // ISS-159: SoundingNotes, so a channel carrying only chords counts as active.
            : _composition.Measures
                .SelectMany(m => m.GetAllEvents())
                .SoundingNotes()
                .Select(n => n.Channel)
                .Distinct()
                .OrderBy(c => c);

        public void NotifyChannelSetsEdited()
        {
            _composition?.TouchChannelSets();
            OnPropertyChanged(nameof(SelectedChannelIndices));
        }

        #region INotifyPropertyChanged
        public event PropertyChangedEventHandler? PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

        protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value))
                return false;
            field = value;
            OnPropertyChanged(propertyName);
            return true;
        }

        private void OnCompositionFunctionCurveChanged(object? sender, FunctionCurveChangedEventArgs e)
        {
            FunctionCurveChanged?.Invoke(this, e);
        }
        #endregion

        /// <summary>
        /// The asset workspace (8-measure scratch space for creating reusable patterns).
        /// Only available in Asset mode.
        /// </summary>
        public InputWorkspace? AssetWorkspace
        {
            get => _assetWorkspace;
            private set
            {
                if (SetProperty(ref _assetWorkspace, value))
                {
                    // D383: the workspace as it stands when it arrives (blank, or a loaded
                    // asset) is the baseline that leaving it is measured against.
                    _assetSavedFingerprint = value?.ContentFingerprint();
                    // D520 fifth amendment: the lanes are not built yet; the view takes
                    // the curves' baseline when it lays them (TakeAssetCurvesBaseline).
                    _assetCurvesSavedReading = null;
                    OnPropertyChanged(nameof(LoadedItemName));
                    RefreshSaveLight();   // D478
                    SoundInTuningOfWhatIsShown();   // D580
                }
            }
        }

        private string? _assetSavedFingerprint;

        /// <summary>
        /// Ruling D383: true when the asset in the workspace holds notes that have
        /// changed since it was begun, loaded or last saved, so leaving asset mode would
        /// lose them. A blank asset, or one left as it was saved, holds no unsaved work.
        /// </summary>
        public bool HasUnsavedAssetWork
            => _assetWorkspace != null
               && _assetWorkspace.HoldsSoundingEvents()
               && (_assetWorkspace.ContentFingerprint() != _assetSavedFingerprint
                   || AssetCurvesChangedSinceSave);

        // D520 fifth amendment (his report 2026-11-18: in an asset the Save button did not
        // light after tempo points were moved). An asset's function lanes (the Tempo lane)
        // edit curves held by the view's stand-in composition, outside the workspace, so the
        // workspace's fingerprint never saw them. Their reading is taken when the view lays
        // the lanes and at every save, and compared with the reading now.
        private string? _assetCurvesSavedReading;

        /// <summary>
        /// One text naming every value of the asset's function-lane curves (each one's control
        /// points, spans and range scale); null when the view has no function lanes laid.
        /// </summary>
        private string? AssetCurvesReading()
        {
            IReadOnlyList<(string Name, Models.Curves.IPiecewiseMeteredCurve Curve)>? curves;
            try { curves = AssetFunctionCurveCapture?.Invoke(); }
            catch { return null; }
            // No lanes laid (the roll shows a composition, or is between layouts): nothing to
            // compare, and an asset set aside counts by its notes alone.
            if (curves == null || curves.Count == 0) return null;
            var sb = new System.Text.StringBuilder();
            foreach (var (name, curve) in curves.OrderBy(c => c.Name, StringComparer.Ordinal))
                sb.Append(name).Append('=').Append(Services.Editing.CurveSnapshot.Capture(curve).Reading).Append('\n');
            return sb.ToString();
        }

        private bool AssetCurvesChangedSinceSave
            => _assetCurvesSavedReading != null
               && AssetCurvesReading() is { } now
               && now != _assetCurvesSavedReading;

        /// <summary>
        /// D520 fifth amendment: called by the view when it has laid an asset's function lanes
        /// (from the curves the asset was saved with, or the default line): the curves as they
        /// stand now are the ones a Save would write unchanged.
        /// </summary>
        public void TakeAssetCurvesBaseline()
        {
            _assetCurvesSavedReading = AssetCurvesReading();
            RefreshSaveLight();
        }

        /// <summary>
        /// Ruling D478 (2026-11-09): the piano roll's Save button is tied to the content the
        /// roll shows. In Asset mode its red edge is lit when the asset holds unsaved notes
        /// (<see cref="HasUnsavedAssetWork"/>) or the Diatonic Modal Monophony Studio holds
        /// structural edits not yet written (<see cref="StudioHoldsUnsavedEdits"/>); in
        /// Composition and Performance mode it is lit when the composition holds unsaved
        /// changes. A change of mode re-reads it: an asset's unsaved notes light nothing
        /// while the roll shows an unchanged composition, and light it again when the asset
        /// is shown.
        /// <para>D506 (his order 2026-11-15): the button is ENABLED only while this is true,
        /// and its icon, not a red edge, shows it. So an asset holding notes whose Name box
        /// now differs from the name it was saved under counts too — otherwise the D496 save
        /// under a new name could not be reached from the button.</para>
        /// </summary>
        public bool SaveLightLit
            => IsAssetMode
               ? HasUnsavedAssetWork || StudioHoldsUnsavedEdits || AssetNameChangedSinceSave
               : _composition?.HasUnsavedChanges == true;

        /// <summary>D506: the asset holds notes and the Name box holds a name other than the
        /// one it was loaded or last saved under (<see cref="Services.Editing.SaveNameChange.MustAsk"/>).</summary>
        private bool AssetNameChangedSinceSave
            => _assetWorkspace != null
               && _assetWorkspace.HoldsSoundingEvents()
               && Services.Editing.SaveNameChange.MustAsk(LoadedItemName, SavedAssetName);

        private bool _saveLightAnnounced;
        private bool _studioHoldsUnsavedEdits;

        /// <summary>
        /// The chant studio's structural edits (a Navigator delete or regeneration) not yet
        /// saved; set by the main window. The studio's chant is the asset in the roll, so it
        /// counts on the asset's side of <see cref="SaveLightLit"/> (D478).
        /// </summary>
        public bool StudioHoldsUnsavedEdits
        {
            get => _studioHoldsUnsavedEdits;
            set { if (SetProperty(ref _studioHoldsUnsavedEdits, value)) RefreshSaveLight(); }
        }

        /// <summary>
        /// Re-reads <see cref="SaveLightLit"/> and announces it when it differs from what was
        /// last announced. Called at every change of mode, composition, workspace and save,
        /// and by the view on a timer while an asset is shown, since the asset's notes
        /// announce no change of their own (D478).
        /// </summary>
        public void RefreshSaveLight()
        {
            bool lit = SaveLightLit;
            if (lit == _saveLightAnnounced) return;
            _saveLightAnnounced = lit;
            OnPropertyChanged(nameof(SaveLightLit));
        }

        /// <summary>
        /// Alias for AssetWorkspace to maintain compatibility with existing code.
        /// </summary>
        public InputWorkspace? InputWorkspace => AssetWorkspace;

        /// <summary>
        /// Display/edit name of the item currently loaded in the piano roll:
        /// the composition Title in Composition mode, or the asset workspace Name in Asset mode.
        /// </summary>
        public string LoadedItemName
        {
            get
            {
                if (IsAssetMode && _assetWorkspace != null)
                {
                    return _assetWorkspace.Name ?? string.Empty;
                }
                return _composition?.Title ?? string.Empty;
            }
            set
            {
                var newValue = value ?? string.Empty;
                if (IsAssetMode && _assetWorkspace != null)
                {
                    if (_assetWorkspace.Name != newValue)
                    {
                        _assetWorkspace.Name = newValue;
                        OnPropertyChanged();
                    }
                }
                else if (_composition != null)
                {
                    if (_composition.Title != newValue)
                    {
                        _composition.Title = newValue;
                        OnPropertyChanged();
                    }
                }
            }
        }

        /// <summary>
        /// True when the named melody asset is the current source for the asset
        /// workspace shown in the piano roll.
        /// </summary>
        public bool IsEditingAsset(string resourceNameId)
            => !string.IsNullOrWhiteSpace(resourceNameId)
               && _sourceAssetTemplate is { } template
               && string.Equals(template.ResourceNameId, resourceNameId, StringComparison.Ordinal);

        /// <summary>
        /// Clears the piano-roll workspace if it is showing the deleted melody asset.
        /// </summary>
        public bool ClearWorkspaceForDeletedAsset(string resourceNameId)
        {
            if (!IsEditingAsset(resourceNameId))
                return false;

            ClearWorkspace();
            return true;
        }

        /// <summary>
        /// Tempo (BPM) used for asset-mode playback. Defaults to 120.
        /// </summary>
        public int AssetTempo
        {
            get => _assetTempo;
            set
            {
                if (SetProperty(ref _assetTempo, Math.Clamp(value, 20, 300)))
                {
                    StatusText = $"Asset tempo: {_assetTempo} BPM";
                }
            }
        }

        /// <summary>
        /// True if currently in Asset mode (compatibility property).
        /// </summary>
        public bool IsInputMode => IsAssetMode;

        /// <summary>
        /// True if can enter asset mode (compatibility property).
        /// </summary>
        public bool CanEnterInputMode => true; // Always available now

        /// <summary>
        /// Selected note duration for note input.
        /// </summary>
        public MetricLength SelectedNoteDuration
        {
            get => _selectedNoteDuration;
            set
            {
                if (SetProperty(ref _selectedNoteDuration, value))
                {
                    OnPropertyChanged(nameof(SelectedNoteDurationName));
                }
            }
        }

        /// <summary>
        /// Display name for selected note duration.
        /// </summary>
        public string SelectedNoteDurationName => _selectedNoteDuration.GetDescription();

        /// <summary>
        /// Available note durations for toolbar selection.
        /// </summary>
        public IReadOnlyList<MetricLength> AvailableNoteDurations { get; } = new[]
        {
            MetricLength.Whole,
            MetricLength.Half,
            MetricLength.Quarter,
            MetricLength.Eighth,
            MetricLength.Sixteenth
        };

        /// <summary>
        /// Available modes for the mode selector dropdown.
        /// </summary>
        public IReadOnlyList<PianoRollMode> AvailableModes { get; } = new[]
        {
            PianoRollMode.Composition,
            PianoRollMode.Performance,
            PianoRollMode.Asset
        };

        // ── Mode menu (the Mode drop list, ruling D422) ──
        //
        // Three entries: Composition, Performance, and Asset (named "Asset Creation"
        // until D422 third amendment). Asset is a submenu of the five asset kinds;
        // picking one asks for the new asset's name (the view's NewAssetNameDialog) and
        // then calls BeginAssetCreation. While the roll is in Asset mode the closed list
        // shows Asset.
        public const string ModeMenuComposition = "Composition";
        public const string ModeMenuPerformance = "Performance";
        public const string ModeMenuAsset = "Asset";

        /// <summary>One entry of the Asset submenu: a kind and the name it is
        /// shown by (the Musica Semina folder's own names for its four).</summary>
        public sealed record AssetKindMenuEntry(AssetKind Kind, string Display, string SingularName)
        {
            public override string ToString() => Display;
        }

        /// <summary>The Asset submenu's entries, top to bottom: Melody, then
        /// the Musica Semina folder's four members in the order that folder shows them
        /// (the order of D334's dialog).</summary>
        public static IReadOnlyList<AssetKindMenuEntry> AssetKindMenuEntries { get; } = new[]
        {
            new AssetKindMenuEntry(AssetKind.Melody, "Melody", "melody"),
            new AssetKindMenuEntry(AssetKind.Motif, Services.SententiaeMusicae.Motifs, "motif"),
            new AssetKindMenuEntry(AssetKind.Row, Services.SententiaeMusicae.Rows, "row"),
            new AssetKindMenuEntry(AssetKind.IdeeFixe, Services.SententiaeMusicae.IdeeFixe, "idée fixe"),
            new AssetKindMenuEntry(AssetKind.Leitmotif, Services.SententiaeMusicae.Leitmotifs, "leitmotif"),
        };

        /// <summary>The words of the button that returns to an asset set aside
        /// (D422 first amendment), "Resume '<name>'". Since D422 third amendment it is a
        /// button of the box the Mode list's Asset entry brings up, no longer a line of
        /// the submenu.</summary>
        public sealed record ResumeAssetMenuEntry(string AssetName)
        {
            public override string ToString()
                => string.IsNullOrWhiteSpace(AssetName) ? "Resume the asset" : $"Resume '{AssetName}'";
        }

        private Views.Controls.DropListSubmenu? _modeMenuAssetEntry;
        private IReadOnlyList<object>? _modeMenuOptions;

        /// <summary>The Mode list's Asset entry: its submenu is the asset kinds. While
        /// <see cref="HasSetAsideAsset"/> the view asks about the set-aside asset in its
        /// place (D422 third amendment).</summary>
        public Views.Controls.DropListSubmenu ModeMenuAssetEntry
            => _modeMenuAssetEntry ??= new(ModeMenuAsset, AssetKindMenuEntries);

        public IReadOnlyList<object> ModeMenuOptions
            => _modeMenuOptions ??= new object[] { ModeMenuComposition, ModeMenuPerformance, ModeMenuAssetEntry };

        /// <summary>
        /// D422 first amendment: an asset holding unsaved notes, kept as it stands while
        /// the roll is out of Asset mode — set aside when a composition was loaded over
        /// it, or kept as work in progress at D383's question when the Mode list or
        /// Ctrl+R left it (D422 second amendment). The Mode list's Asset entry then asks
        /// whether to resume it or discard it (D422 third amendment).
        /// </summary>
        public bool HasSetAsideAsset => !IsAssetMode && HasUnsavedAssetWork;

        /// <summary>Returns to the asset set aside (<see cref="HasSetAsideAsset"/>), its
        /// notes, name and kind as they were. Returns whether there was one.</summary>
        public bool ResumeSetAsideAsset()
        {
            if (!HasSetAsideAsset) return false;
            Mode = PianoRollMode.Asset;
            StatusText = $"Asset resumed: {_assetWorkspace?.Name}";
            return true;
        }

        /// <summary>Drops the notes of an asset the roll is no longer showing (D383's
        /// "Leave and discard it", D422 first amendment): the workspace kept for Asset
        /// mode becomes blank, so nothing set aside comes back on a later return.</summary>
        public void DiscardSetAsideAsset()
        {
            if (IsAssetMode || _assetWorkspace == null) return;
            int ppq = _assetWorkspace.TicksPerQuarterNote;
            ZyMeter meter = _assetWorkspace.Meter;
            _sourceAssetTemplate = null;
            AssetWorkspace = NewBlankAssetWorkspace(ppq, meter);
        }

        /// <summary>
        /// Raised when a composition is loaded while the asset being entered holds
        /// unsaved notes (D422 first amendment): the roll has gone to Composition mode and
        /// the asset stands set aside. The view tells the user how to return to it.
        /// </summary>
        public event EventHandler<AssetSetAsideEventArgs>? AssetSetAsideForComposition;

        public sealed class AssetSetAsideEventArgs : EventArgs
        {
            public AssetSetAsideEventArgs(string assetName, string compositionTitle)
            {
                AssetName = assetName;
                CompositionTitle = compositionTitle;
            }

            public string AssetName { get; }

            public string CompositionTitle { get; }
        }

        /// <summary>
        /// Why <paramref name="name"/> cannot name a new asset, or null when it can: a
        /// blank name, or one a saved asset already carries (letter case ignored). Every
        /// kind is saved as a melody asset, so the melody store is the one checked
        /// (ruling D422).
        /// </summary>
        public static string? NewAssetNameRefusal(string? name)
            => NewAssetNameRefusal(name, MelodyAssetManager.Instance.HasAssetNamed);

        /// <inheritdoc cref="NewAssetNameRefusal(string?)"/>
        /// <param name="isTaken">Whether a saved asset carries the (trimmed) name.</param>
        internal static string? NewAssetNameRefusal(string? name, Func<string, bool> isTaken)
        {
            string trimmed = (name ?? string.Empty).Trim();
            if (trimmed.Length == 0) return "A name is required.";
            if (isTaken(trimmed))
                return $"An asset named '{trimmed}' already exists.";
            return null;
        }

        /// <summary>
        /// Enters Asset mode for the requested kind. Today only Melody is
        /// supported; additional kinds will be wired in as they come online.
        /// </summary>
        public void BeginAssetCreation(AssetKind kind, string? name = null, ZyMeter? meter = null, KeySignature? key = null,
            ChromaticSpelling spelling = ChromaticSpelling.Flats)
        {
            // Every kind is entered the same way (ruling D334): a blank asset workspace
            // in the piano roll, carrying the name given in the new-asset name dialog (D422).
            // Drop any existing workspace so the new asset starts blank.
            // D475: the window also gives the asset's meter and key — the workspace is
            // built in that meter and the key stands at its start; Save keeps both.
            bool built = false;
            if (_assetWorkspace != null)
            {
                int ppq = _assetWorkspace.TicksPerQuarterNote;
                ZyMeter kept = meter ?? _assetWorkspace.Meter;
                _sourceAssetTemplate = null;
                _owningGeneratorWindow = null;
                AssetWorkspace = NewBlankAssetWorkspace(ppq, kept, key, spelling);
                built = true;
            }
            // Entering Asset mode with no workspace makes one in the composition's meter;
            // a meter or key asked for replaces it at once with one built in them.
            Mode = PianoRollMode.Asset;
            if (_assetWorkspace == null || (!built && (meter != null || key != null)))
                AssetWorkspace = NewBlankAssetWorkspace(_assetWorkspace?.TicksPerQuarterNote, meter ?? _assetWorkspace?.Meter, key, spelling);
            AssetCreationKind = kind;
            if (!string.IsNullOrWhiteSpace(name))
                LoadedItemName = name.Trim();

            string kindName = kind switch
            {
                AssetKind.Motif => "motif",
                AssetKind.Row => "row",
                AssetKind.IdeeFixe => "idée fixe",
                AssetKind.Leitmotif => "leitmotif",
                _ => "melody",
            };
            // All five are entered the same way and STORED the same way, as a melody
            // asset under this name. What differs is where Save files it in the Assets
            // window: the four Musica Semina kinds each go to their own folder there
            // (ruling D335, FileSavedAssetUnderMusicaSemina).
            StatusText = MusicaSeminaFolderOf(kind) is { } folder
                ? $"Creating {kindName} asset — click to add notes, or record from the keypad's MIDI page. " +
                  $"Save files it under {Services.SententiaeMusicae.DisplayName} > {folder}."
                : "Creating melody asset — click to add notes, or record from the keypad's MIDI page.";
        }

        /// <summary>
        /// A blank eight-measure asset workspace whose channel is filled with rests, one
        /// to a measure (his order 2026-10-13: a channel has no undefined region — "there
        /// must be an event filling every duration. In this case, a rest"). Every blank
        /// workspace is made here; a workspace built to receive a loaded asset is not.
        /// </summary>
        private static InputWorkspace NewBlankAssetWorkspace(int? ticksPerQuarterNote = null, ZyMeter? meter = null, KeySignature? key = null,
            ChromaticSpelling spelling = ChromaticSpelling.Flats)
        {
            var workspace = new InputWorkspace(measureCount: 8, ticksPerQuarterNote: ticksPerQuarterNote, meter: meter);
            workspace.FillChannelWithRests(workspace.DefaultChannel);
            // D475: the key asked when the asset was begun stands at its start, before
            // the workspace is handed over, so the D383 baseline includes it.
            if (key is { } startKey)
                workspace.AddMarker(0, new ZyKeySignature(startKey) { ChromaticSpelling = spelling }, workspace.DefaultChannel);
            return workspace;
        }

        /// <summary>
        /// The key signature standing at the start of the asset's channel (D475): the one
        /// asked when it was begun, or one the user placed there since. Null when none.
        /// </summary>
        internal static KeySignature? AssetStartKey(InputWorkspace workspace)
        {
            var first = workspace.Measures.FirstOrDefault();
            var bar = first?.GetChannelBar(workspace.DefaultChannel);
            return bar?.Events.OfType<ZyKeySignature>().FirstOrDefault(k => k.StartTime == 0)?.Key;
        }

        /// <summary>
        /// The chromatic spelling of the key marker at the asset's start (D475 second
        /// amendment) — flats or sharps for a pitch outside the key. Null when no marker stands there.
        /// </summary>
        internal static ChromaticSpelling? AssetStartSpelling(InputWorkspace workspace)
        {
            var first = workspace.Measures.FirstOrDefault();
            var bar = first?.GetChannelBar(workspace.DefaultChannel);
            return bar?.Events.OfType<ZyKeySignature>().FirstOrDefault(k => k.StartTime == 0)?.ChromaticSpelling;
        }

        /// <summary>
        /// The kind picked under the Mode list's Asset entry (D422) for the asset now being entered
        /// (ruling D334). Remembered so that Save can file each kind in its own place
        /// once that place exists; today every kind is saved as a melody asset.
        /// </summary>
        public AssetKind AssetCreationKind { get; private set; } = AssetKind.Melody;

        private void ClearWorkspace()
        {
            // Close any owning generator window (set when an asset was opened
            // for editing, or whenever a generator window is bound to the
            // piano-roll content). Held as a weak reference, so it may already
            // be gone — TryGetTarget handles that.
            if (_owningGeneratorWindow != null &&
                _owningGeneratorWindow.TryGetTarget(out var ownerWin))
            {
                try { ownerWin.Close(); } catch { }
            }
            _owningGeneratorWindow = null;

            // Close the singleton Diatonic Modal Monophony Studio if it is open. The studio
            // edits chant content that is shown in the piano roll; clearing
            // here removes its tree from the 3D Navigator on close.
            try { DiatonicModalMonophonyStudioWindow.Instance?.Close(); } catch { }

            // Close the Harmonic Cogency window (his order 2026-09-07): it measures
            // the composition being cleared, and its plot would outlive its subject.
            try
            {
                Zylafaun.Views.Dialogs.DialogLiteWindow
                    .LiveSingleInstance<Zylafaun.Views.Dialogs.HarmonicCogencyWindow>()?.Close();
            }
            catch { }

            ClearWorkspaceContent();
        }

        /// <summary>
        /// Clears the piano-roll workspace content and fires WorkspaceCleared without
        /// closing any generator windows. Called by the Diatonic Modal Monophony Studio's Reset/Clear
        /// so the piano roll empties while the studio remains open.
        /// </summary>
        public void ClearWorkspaceContent()
        {
            if (_assetWorkspace != null)
            {
                // Preserve PPQ and meter from current workspace.
                int ppq = _assetWorkspace.TicksPerQuarterNote;
                ZyMeter meter = _assetWorkspace.Meter;

                _sourceAssetTemplate = null;
                AssetWorkspace = NewBlankAssetWorkspace(ppq, meter);

                // Notify the view so the piano roll re-renders against the empty workspace.
                AssetModeChanged?.Invoke(this, EventArgs.Empty);
            }

            // The loaded composition is one of the views being cleared (user ruling
            // 2026-07-20). Before this, Clear replaced only the asset workspace, so a
            // piece loaded as a COMPOSITION — an audited counterpoint result, a piece
            // opened from file — stayed on screen and the button appeared to do
            // nothing. Nulling it here also empties the Navigator, the lanes (the
            // ChannelSetHost binds to this property), and the sketch surface.
            Composition = null;
            IsActiveAssetAmetric = false;
            IsActiveAssetGregorian = false;

            // Always return to Composition mode and refresh the loaded-item readout.
            Mode = PianoRollMode.Composition;
            OnPropertyChanged(nameof(LoadedItemName));

            StatusText = "All views cleared";
            WorkspaceCleared?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Supplies the live asset-mode function-lane curves (name + curve) at save
        /// time. Set by the View, which owns the shadow composition the lanes edit.
        /// Returns an empty list when no function lanes are present.
        /// </summary>
        public Func<IReadOnlyList<(string Name, Models.Curves.IPiecewiseMeteredCurve Curve)>>? AssetFunctionCurveCapture { get; set; }

        /// <summary>
        /// Returns the persisted function curve for <paramref name="curveName"/> from the
        /// currently-loaded asset template, or null if none was saved. Used by the View to
        /// restore an asset's function lane instead of re-seeding defaults.
        /// </summary>
        public Models.Curves.IPiecewiseMeteredCurve? GetSavedAssetFunctionCurve(string curveName)
        {
            if (_sourceAssetTemplate == null || string.IsNullOrEmpty(curveName)) return null;
            if (_sourceAssetTemplate.FunctionCurves.IsDefaultOrEmpty) return null;
            foreach (var fc in _sourceAssetTemplate.FunctionCurves)
                if (string.Equals(fc.CurveName, curveName, StringComparison.Ordinal)) return fc.Curve;
            return null;
        }

        /// <summary>
        /// Persists the current asset workspace as a <see cref="MelodyAsset"/> in the system library.
        /// The working copy in the workspace is converted into immutable bar data and registered
        /// (or overwritten) via <see cref="MelodyAssetManager"/>.
        /// </summary>
        /// <summary>
        /// The bar an asset saves for one measure of its workspace: copies of its notes, its
        /// chords (D613), its rests and artifacts, and — D458 stage 3 (his report 2026-11-11:
        /// a saved asset came back with no tuplet marks and no group to select) — its tuplet
        /// braces' marks.
        /// </summary>
        internal static ChannelBar_Voice SnapshotAssetBar(Measure measure)
        {
            var src = measure.GetChannelBar(0);
            var snapshot = new ChannelBar_Voice(0, measure.MeasureNumber);
            if (src == null) return snapshot;

            foreach (var evt in src.Events)
            {
                ChannelEvent? clone = evt switch
                {
                    ZyNote n => (ChannelEvent)n.Clone(),
                    ZyChord c => (ChannelEvent)c.Clone(),
                    ZyRest r => (ChannelEvent)r.Clone(),
                    ZyArtifact a => (ChannelEvent)a.Clone(),
                    ZyTuplet t => Services.Editing.TupletGroups.CopyMark(t),
                    _ => null
                };
                if (clone != null)
                {
                    clone.Channel = 0;
                    snapshot.AddEventDirect(clone);
                }
            }
            return snapshot;
        }

        /// <summary>
        /// Everything Save stores of a workspace's events: the bars, and the length to the end of
        /// the last note or chord. An a-metric asset gets a-metric bars (ISS-282: it was stored
        /// with the kinds of events the roll shows, which an a-metric bar refuses, so the asset
        /// could not be read again). Such a bar holds no chord, and none can be entered in a
        /// chant (D616); one that stood there all the same would throw, so that Save fails and
        /// says so and nothing of the stored asset is touched.
        /// </summary>
        internal static (System.Collections.Immutable.ImmutableArray<ChannelBar> Bars, ulong TotalChronons) SnapshotAsset(
            InputWorkspace workspace, SurfaceBarKind kind, TimeSignature? signature)
        {
            bool ametric = kind == SurfaceBarKind.Ametric;
            var bars = new List<(ulong Start, ChannelBar Bar)>();
            // Total = full measures before the last note-bearing measure, plus
            // that measure's note-content end (ISS-112: the old sum of ALL
            // measure durations always padded to the final barline, so a
            // recipe-bearing asset saved here violated the CF-partition
            // invariant whenever its last note ended mid-measure).
            ulong total = 0;
            ulong measureStart = 0;
            foreach (var measure in workspace.Measures)
            {
                var snapshot = SnapshotAssetBar(measure);
                bars.Add((measureStart, snapshot));
                ulong noteEnd = Services.ChantStudio.MergedBarTotals.NoteContentChronons(snapshot);
                if (noteEnd > 0) total = measureStart + noteEnd;
                measureStart += measure.Duration;
            }
            return ametric
                ? (Services.Editing.AmetricAssetBars.Of(bars, AssetBarWidth(signature)), total)
                : (System.Collections.Immutable.ImmutableArray.CreateRange(bars.Select(b => b.Bar)), total);
        }

        /// <summary>The length of an asset's bars: its time signature's, a whole note when it has none.</summary>
        private static ulong AssetBarWidth(TimeSignature? signature) => signature is { } ts
            ? SchematicSurfaceEmitter.BarWidthForSignature(ts.Numerator, ts.Denominator)
            : ChrononTime.CHRONONS_PER_WHOLE_NOTE;

        /// <summary>
        /// The library name the asset in the workspace was loaded or last saved under; null for
        /// an asset never saved. Ruling D496: a Save that finds the Name box holding another
        /// name asks whether to save a new asset or rename this one.
        /// </summary>
        public string? SavedAssetName => _sourceAssetTemplate?.ResourceNameId;

        public bool SaveCurrentAsset(bool renameInPlace = false)
        {
            if (_assetWorkspace == null || Mode != PianoRollMode.Asset)
            {
                StatusText = "Save is only available in Asset mode.";
                return false;
            }

            string nameId = string.IsNullOrWhiteSpace(_assetWorkspace.Name)
                ? (_sourceAssetTemplate?.ResourceNameId ?? string.Empty)
                : _assetWorkspace.Name.Trim();

            if (string.IsNullOrWhiteSpace(nameId))
            {
                StatusText = "Cannot save asset: a name is required.";
                return false;
            }

            // If this is a rename-in-place and the source entry exists under a
            // different name, remove the old library entry first so the asset
            // is moved (renamed) instead of duplicated.
            string? originalName = _sourceAssetTemplate?.ResourceNameId;
            bool isRename = renameInPlace
                            && !string.IsNullOrWhiteSpace(originalName)
                            && !string.Equals(originalName, nameId, StringComparison.Ordinal);

            try
            {
                // Build immutable bar snapshots from the workspace measures.
                // Each working ChannelBar_Voice is cloned (events deep-copied) so the
                // saved asset is fully decoupled from the workspace.
                var (bars, totalChronons) = SnapshotAsset(
                    _assetWorkspace, _sourceAssetTemplate?.BarKind ?? SurfaceBarKind.Metric, _sourceAssetTemplate?.TimeSignature);

                // Capture the live function-lane curves (e.g. tempo) so edits persist.
                // Falls back to the previous template's curves if the View has no provider.
                var functionCurves = System.Collections.Immutable.ImmutableArray<MelodyFunctionCurve>.Empty;
                try
                {
                    var captured = AssetFunctionCurveCapture?.Invoke();
                    if (captured is { Count: > 0 })
                    {
                        var fcBuilder = System.Collections.Immutable.ImmutableArray.CreateBuilder<MelodyFunctionCurve>(captured.Count);
                        foreach (var (name, curve) in captured)
                            if (!string.IsNullOrWhiteSpace(name) && curve != null)
                                fcBuilder.Add(new MelodyFunctionCurve(name, curve));
                        functionCurves = fcBuilder.ToImmutable();
                    }
                    else if (_sourceAssetTemplate is { } t && !t.FunctionCurves.IsDefaultOrEmpty)
                    {
                        functionCurves = t.FunctionCurves;
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[PianoRollViewModel] Capturing function curves failed: {ex}");
                }

                // Velocity and aftertouch are note data (D104): the saved bars carry
                // them on the notes themselves. VelocityEnvelope stays unset — the
                // snapshot is a legacy pre-D104 load format only.
                var template = _sourceAssetTemplate;
                // ISS-282: a chant saved from the roll is still a chant. (A tone row's mark is not
                // carried: the row store takes over any melody that has it.)
                bool chant = template?.GeneratorProvenance is MelodyAsset.GeneratorGregorian or MelodyAsset.GeneratorByzantine;
                var saved = new MelodyAsset
                {
                    Bars = bars,
                    BarKind = template?.BarKind ?? SurfaceBarKind.Metric,
                    RhythmApproach = template?.RhythmApproach ?? default,
                    ChannelKey = template?.ChannelKey ?? 0,
                    ResourceNameId = nameId,
                    Mode = template?.Mode,
                    FinalisMidi = template?.FinalisMidi,
                    DefaultTempoBpm = template?.DefaultTempoBpm ?? AssetTempo,
                    TotalChronons = totalChronons,
                    Recipe = template?.Recipe,
                    Tuning = template?.Tuning,
                    ByzantineRecipe = template?.ByzantineRecipe,
                    GeneratorProvenance = chant ? template!.GeneratorProvenance : null,
                    GeneratedUtc = chant ? template!.GeneratedUtc : null,
                    ResponsorialSections = chant
                        ? template!.ResponsorialSections
                        : System.Collections.Immutable.ImmutableArray<ResponsorialSectionSpan>.Empty,
                    FunctionCurves = functionCurves,
                    // D520 fifth amendment: the voice's velocity range scale.
                    VelocityRangeScale = Services.Editing.VelocityRangeScale.Of(_assetWorkspace.VoiceRecord),
                    // D475: the time signature and key are kept. An asset with no saved
                    // form was built in its workspace's meter (asked when it was begun);
                    // a loaded one keeps the signature it came with. The key is the one
                    // standing at the asset's start, else the one it came with.
                    TimeSignature = template != null ? template.TimeSignature : _assetWorkspace.Meter.Signature,
                    KeySignature = AssetStartKey(_assetWorkspace) ?? template?.KeySignature,
                    ChromaticSpelling = AssetStartSpelling(_assetWorkspace) ?? template?.ChromaticSpelling ?? ChromaticSpelling.Flats,
                };

                // Renamed: the entry under the old name goes only now, when the bars are made and
                // nothing before the new entry can fail.
                if (isRename) MelodyAssetManager.Instance.Remove(originalName!);
                MelodyAssetManager.Instance.Register(saved);

                // Use the freshly registered asset as the new template so subsequent
                // saves overwrite the same entry and preserve any new metadata.
                _sourceAssetTemplate = saved;

                string filing = FileSavedAssetUnderMusicaSemina(nameId, isRename ? originalName : null);

                StatusText = (isRename
                    ? $"Renamed asset '{originalName}' \u2192 '{nameId}' ({saved.EventCount} events)."
                    : $"Saved asset '{nameId}' ({saved.EventCount} events).") + filing;
                _assetSavedFingerprint = _assetWorkspace.ContentFingerprint();   // D383
                _assetCurvesSavedReading = AssetCurvesReading();   // D520 fifth amendment
                RefreshSaveLight();   // D478
                return true;
            }
            catch (Exception ex)
            {
                StatusText = $"Save failed: {ex.Message}";
                System.Diagnostics.Debug.WriteLine($"[PianoRollViewModel] SaveCurrentAsset failed: {ex}");
                return false;
            }
        }

        /// <summary>
        /// The Musica Semina folder each kind under the Mode list's Asset is filed in
        /// (ruling D335), or null for a melody, which is not filed there.
        /// </summary>
        public static string? MusicaSeminaFolderOf(AssetKind kind) => kind switch
        {
            AssetKind.Motif => Services.SententiaeMusicae.Motifs,
            AssetKind.Row => Services.SententiaeMusicae.Rows,
            AssetKind.IdeeFixe => Services.SententiaeMusicae.IdeeFixe,
            AssetKind.Leitmotif => Services.SententiaeMusicae.Leitmotifs,
            _ => null,
        };

        /// <summary>
        /// Files a just-saved asset in the Assets window (ruling D335). An asset begun
        /// as a motif, row, idée fixe or leitmotif goes into that folder of Musica
        /// Semina. An asset RENAMED on this save keeps the Musica Semina folder its old
        /// name stood in. A melody is left where melodies stand. Returns a sentence for
        /// the status line saying where it went — or why it could not go there, as when
        /// Idée Fixe already holds the one asset it takes — and empty for a melody.
        /// </summary>
        private string FileSavedAssetUnderMusicaSemina(string nameId, string? renamedFrom)
        {
            try
            {
                var registry = Services.AssetFolderRegistry.Instance;
                string category = Services.SententiaeMusicae.CategoryKey;

                string? folder = MusicaSeminaFolderOf(AssetCreationKind);
                if (folder == null && renamedFrom != null)
                {
                    string old = registry.GetAssetFolder(category, renamedFrom);
                    if (old.Length > 0) folder = old;
                }
                if (renamedFrom != null)
                    registry.ForgetAsset(category, renamedFrom);
                if (folder == null) return string.Empty;

                if (!registry.CanAssign(category, nameId, folder, out string refusal))
                    return $" NOT filed under {Services.SententiaeMusicae.DisplayName} > {folder}: {refusal} It stands with the melodies.";

                registry.SetAssetFolder(category, nameId, folder);
                return $" Filed under {Services.SententiaeMusicae.DisplayName} > {folder}.";
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[PianoRollViewModel] Filing under Musica Semina failed: {ex}");
                return string.Empty;
            }
        }

        /// <summary>
        /// Loads a melody asset into the asset workspace for viewing/editing.
        /// Switches to Asset mode and populates the workspace with the melody's bars.
        /// 
        /// <para>Notes that cross bar boundaries are split into separate segments so that
        /// each bar contains only the portion of the note within its time span.  No tie
        /// metadata is applied yet (tie flags will be added in a future pass).</para>
        ///
        /// All events are inserted via AddEventDirect to bypass ChannelBar_Voice's
        /// temporal-exclusivity logic (SubtractIncomingRangeFromExisting) which would
        /// otherwise truncate the merged notes.
        /// </summary>
        public void LoadMelodyAsset(MelodyAsset melody) => LoadMelodyAsset(melody, owningGeneratorWindow: null);

        /// <summary>
        /// Same as <see cref="LoadMelodyAsset(MelodyAsset)"/> but also records the
        /// generator/editor window that owns the asset (i.e. the window holding the
        /// recipe / parameters that produced it). When the user later clears the
        /// piano roll workspace, that window is closed so its parameters cannot be
        /// edited against an asset that is no longer present.
        /// </summary>
        /// <summary>
        /// True when the asset currently loaded into the workspace is an a-metric
        /// channel (Solesmes / Semiological). Its notes were converted to ZyNote for
        /// editing and split at the bar guides for offset bookkeeping, but they are
        /// conceptually a-metric: ties are not real ties, and deleting one yields a
        /// single rest spanning the guides rather than per-bar rests.
        /// </summary>
        public bool IsActiveAssetAmetric { get; private set; }

        /// <summary>
        /// True when the asset currently loaded into the workspace was produced by the
        /// Gregorian generator — i.e. it carries a generator <see cref="ChantGenerationRecipe"/>
        /// (the "with generator" provenance). Plain exported melodies (no recipe) are false.
        /// The composition-mode equivalent is <see cref="Composition.IsGregorianStyle"/>.
        /// </summary>
        public bool IsActiveAssetGregorian { get; private set; }

        /// <summary>
        /// ResourceNameId of the melody asset currently loaded into the workspace,
        /// or null when not in asset mode. Used by the regenerate flow (ISS-033) to
        /// re-fetch and reload the asset after the studio rebuilds it.
        /// </summary>
        public string? ActiveAssetNameId => _sourceAssetTemplate?.ResourceNameId;

        /// <summary>
        /// Names the window that produced what is now in the piano roll, so Clear
        /// closes it along with the content (the same treatment a melody asset's
        /// generator window gets through <see cref="LoadMelodyAsset"/>). Held
        /// weakly; pass null to detach.
        /// </summary>
        public void SetOwningGeneratorWindow(Window? window)
            => _owningGeneratorWindow = window != null ? new WeakReference<Window>(window) : null;

        public void LoadMelodyAsset(MelodyAsset melody, Window? owningGeneratorWindow)
        {
            if (melody.Bars.IsDefaultOrEmpty) return;

            bool isAmetric = melody.BarKind == SurfaceBarKind.Ametric;
            IsActiveAssetAmetric = isAmetric;
            // Asset-mode provenance gate. Primary signal is the explicit generator
            // stamp (present on every Gregorian melody — draft, saved, or exported);
            // the Recipe fallback keeps chant assets saved before the stamp existed working.
            IsActiveAssetGregorian =
                string.Equals(melody.GeneratorProvenance, MelodyAsset.GeneratorGregorian, StringComparison.Ordinal)
                || melody.Recipe != null;

            _owningGeneratorWindow = owningGeneratorWindow != null
                ? new WeakReference<Window>(owningGeneratorWindow)
                : null;

            int barCount = GetRenderableMelodyBarCount(melody);
            int ppq = _composition?.TicksPerQuarterNote ?? 480;
            // Prefer the asset's own time signature so the editing workspace's bar
            // grid + guides match what was generated; fall back to the composition's
            // meter, then the default 4/4 resource meter.
            ZyMeter? meter = melody.TimeSignature is { } assetTs
                ? _meterRegistry.GetOrCreateMeter(assetTs.Numerator, assetTs.Denominator)
                : (MeterLookup.SharedMeter(_composition?.Measures.FirstOrDefault())
                   ?? _meterRegistry.GetDefaultResourceMeter());

            // ?? 1. Build source bar timeline ????????????????????????????
            // Bars are uniform width = the asset's time signature (the same grid the
            // emitter sliced/guided on); defaults to one whole note (4/4) for legacy
            // assets. Inter-chant gaps are encoded as dead space in the absolute
            // timeline (no separator bars); the gap-fill step below inserts rests.
            ulong barWidth = AssetBarWidth(melody.TimeSignature);
            var sourceBarDurations = new ulong[barCount];
            var sourceBarStarts = new ulong[barCount];
            ulong runningBarStart = 0;
            for (int i = 0; i < barCount; i++)
            {
                sourceBarStarts[i] = runningBarStart;

                if (i < barCount - 1)
                {
                    sourceBarDurations[i] = barWidth;
                }
                else
                {
                    // Last bar. Metric assets always get a FULL measure so the final bar
                    // is complete in its time signature — the trailing gap is rest-filled
                    // below and the closing bar line lands on the meter boundary, not on
                    // wherever the notes happened to stop. A-metric assets have no metric
                    // completion, so they keep just the remaining content span (capped at
                    // the guide width).
                    sourceBarDurations[i] = isAmetric
                        ? (melody.TotalChronons > runningBarStart
                            ? Math.Min(barWidth, melody.TotalChronons - runningBarStart)
                            : barWidth)
                        : barWidth;
                }

                runningBarStart += sourceBarDurations[i];
            }

            // ?? 2. Collect all source notes with absolute times ?????????????
            // Rebase each source note's AbsoluteStartTime from the bar timeline
            // so MergeTiedSegments can find contiguous chains across bars.
            var allSourceNotes = new List<ZyNote>();
            var allSourceChords = new List<ZyChord>();   // D613
            var allSourceRests = new List<ZyRest>();
            var allSourceArtifacts = new List<ZyArtifact>();
            // D458 stage 3: the tuplet braces' marks, by the bar they stand in.
            var sourceTupletMarks = new List<(int Bar, ZyTuplet Mark)>();

            for (int i = 0; i < barCount && i < melody.Bars.Length; i++)
            {
                var sourceBar = melody.Bars[i];
                ulong barOrigin = sourceBarStarts[i];

                foreach (var evt in sourceBar.Events)
                {
                    if (evt is ZyTuplet srcMark)
                    {
                        sourceTupletMarks.Add((i, srcMark));
                    }
                    else if (evt is ZyNote srcNote)
                    {
                        var clone = (ZyNote)srcNote.Clone();
                        clone.Channel = 0;
                        clone.AbsoluteStartTime = barOrigin + srcNote.StartTime;
                        allSourceNotes.Add(clone);
                    }
                    else if (evt is ZyChord srcChord)
                    {
                        var clone = (ZyChord)srcChord.Clone();
                        clone.Channel = 0;
                        clone.AbsoluteStartTime = barOrigin + srcChord.StartTime;
                        allSourceChords.Add(clone);
                    }
                    else if (evt is ZyAMNote srcAM)
                    {
                        var converted = new ZyNote(
                            startTime: srcAM.StartTime,
                            duration: srcAM.MetricChronons ?? 1UL,
                            pitch: srcAM.MidiNoteNum,
                            velocity: srcAM.Velocity,
                            channel: 0,
                            sourceKind: EventSourceKind.Generated);
                        converted.AbsoluteStartTime = barOrigin + srcAM.StartTime;
                        converted.ProgenitorLink = srcAM.ProgenitorLink;
                        // D483: the chant role record travels with the note, or the
                        // Annotations tab is gray on every a-metric note shown here.
                        converted.Role = srcAM.Role;
                        converted.SetVelocity = srcAM.SetVelocity;   // D520 fifth amendment
                        // ISS-282: what was done to the note by hand in the roll before the last save.
                        converted.OffVelocity = srcAM.OffVelocity;
                        converted.IsMuted = srcAM.IsMuted;
                        converted.AlteredByUser = srcAM.AlteredByUser;
                        converted.RestoreAftertouch(srcAM.AftertouchAnchors, srcAM.AftertouchSegmentKinds);
                        if (srcAM.HandSpelling.HasPitch)
                        {
                            converted.Accidental = srcAM.HandSpelling.Accidental;
                            converted.IsSpellingManual = true;
                            converted.Notated = converted.Notated.WithPitchOf(srcAM.HandSpelling);
                        }
                        allSourceNotes.Add(converted);
                    }
                    else if (evt is ZyRest srcRest)
                    {
                        var clone = (ZyRest)srcRest.Clone();
                        clone.Channel = 0;
                        clone.AbsoluteStartTime = barOrigin + srcRest.StartTime;
                        allSourceRests.Add(clone);
                    }
                    else if (evt is ZyAMRest srcAMRest)
                    {
                        var converted = new ZyRest(
                            startTime: srcAMRest.StartTime,
                            duration: srcAMRest.MetricChronons ?? 1UL,
                            channel: 0,
                            sourceKind: EventSourceKind.Generated);
                        converted.AbsoluteStartTime = barOrigin + srcAMRest.StartTime;
                        // Carry the rest's word link across the a-metric→metric
                        // display conversion, exactly as the ZyAMNote branch above
                        // does for notes (ISS-075). Without this, a Solesmes breath
                        // rest renders with no provenance and cannot resolve to its
                        // node.
                        converted.ProgenitorLink = srcAMRest.ProgenitorLink;
                        allSourceRests.Add(converted);
                    }
                    else if (evt is ZyArtifact srcArt)
                    {
                        var clone = (ZyArtifact)srcArt.Clone();
                        clone.Channel = 0;
                        clone.AbsoluteStartTime = barOrigin + srcArt.StartTime;
                        allSourceArtifacts.Add(clone);
                    }
                    else if (evt is ZyAMArtifact srcAMArt)
                    {
                        var converted = new ZyArtifact(
                            startTime: srcAMArt.StartTime,
                            duration: srcAMArt.MetricChronons ?? 1UL,
                            channel: 0);
                        converted.AbsoluteStartTime = barOrigin + srcAMArt.StartTime;
                        allSourceArtifacts.Add(converted);
                    }
                }
            }

            // Notes already split at bar boundaries by emitter with TieFlags
            // metadata preserved. No merging - keep segments split for display.
            // Playback merging handled by ScheduledPlaybackService.

            var workspace = new InputWorkspace(measureCount: barCount, ticksPerQuarterNote: ppq, meter: meter);
            workspace.Name = melody.ResourceNameId ?? string.Empty;

            // Resize measures to source bar durations and set correct start times.
            ulong runningStart = 0;
            for (int i = 0; i < barCount && i < workspace.Measures.Count; i++)
            {
                var measure = workspace.Measures[i];
                measure.StartTime = runningStart;
                measure.Duration = sourceBarDurations[i];
                runningStart += sourceBarDurations[i];
            }

            ulong renderableEnd = runningStart;

            // Place each source note into its correct measure bar.
            // Notes that were already split at bar boundaries by the emitter
            // will each land in their own bar.  For notes that still span
            // multiple bars (e.g. from legacy data or a-metric conversion),
            // split them here with tie metadata.
            foreach (var note in allSourceNotes)
            {
                ulong absStart = note.AbsoluteStartTime;
                ulong dur = note.MetricChronons ?? 0UL;
                if (dur == 0) continue;
                if (absStart >= renderableEnd) continue;
                ulong absEnd = absStart + dur;
                if (absEnd > renderableEnd)
                    absEnd = renderableEnd;
                dur = absEnd - absStart;
                if (dur == 0) continue;

                // Find the starting measure.
                int startingMeasure = -1;
                for (int i = 0; i < barCount && i < workspace.Measures.Count; i++)
                {
                    ulong mStart = workspace.Measures[i].StartTime;
                    ulong mEnd = mStart + workspace.Measures[i].Duration;
                    if (absStart >= mStart && absStart < mEnd)
                    {
                        startingMeasure = i;
                        break;
                    }
                }
                if (startingMeasure < 0) continue;

                // Find the ending measure. A-metric notes float uncut across the bar
                // guides — never split them: each stays as a single note in its start
                // bar (extending past the line), and the overflow-aware gap-fill below
                // covers the overhang so it isn't rest-filled. Metric notes still split
                // + tie (real offset bookkeeping).
                int endingMeasure = startingMeasure;
                if (!isAmetric)
                {
                    ulong mEnd = workspace.Measures[startingMeasure].StartTime
                               + workspace.Measures[startingMeasure].Duration;
                    if (absEnd > mEnd)
                    {
                        for (int i = startingMeasure + 1; i < barCount && i < workspace.Measures.Count; i++)
                        {
                            endingMeasure = i;
                            ulong iEnd = workspace.Measures[i].StartTime + workspace.Measures[i].Duration;
                            if (absEnd <= iEnd) break;
                        }
                    }
                }

                if (startingMeasure == endingMeasure)
                {
                    // Note fits within one bar.
                    var measure = workspace.Measures[startingMeasure];
                    var targetBar = measure.GetChannelBar(0);
                    ulong localStart = absStart - measure.StartTime;

                    var placed = new ZyNote(localStart, dur, note.MidiNoteNum, note.Velocity, 0, note.SourceKind)
                    {
                        OffVelocity = note.OffVelocity,
                        IsMuted = note.IsMuted,
                        AbsoluteStartTime = measure.StartTime + localStart,
                        ProgenitorLink = note.ProgenitorLink,
                        // D483: the note's records travel with it (role, source pointer,
                        // generation and analysis records); dropping them here left the
                        // Annotations tab gray on every generated note an asset shows.
                        Role = note.Role,
                        Provenance = note.Provenance,
                        Annotation = note.Annotation,
                        AnalysisAnnotation = note.AnalysisAnnotation,
                        // Carry the semiological dynamic offset onto the placed note;
                        // the velocity lane seeds from it (Velocity + offset) and the
                        // Dynamics dialog composer reads it. Dropping it here is what
                        // flattened every onset to the bare emitter velocity.
                        SemiologicalOffset = note.SemiologicalOffset,
                        // D520 fifth amendment: the velocity the note was set to, kept while
                        // the voice's range scale is away from 0.
                        SetVelocity = note.SetVelocity,
                    };
                    // The tie, and — the length unchanged — the written value as it stands.
                    placed.Tie = note.Tie;
                    if (note.MetricChronons == dur)
                        placed.MetricLength = note.WrittenValue;
                    CarryHandWork(note, placed, 0UL);

                    targetBar.AddEventDirect(placed);
                }
                else
                {
                    // Note crosses bar boundaries - split into segments with tie flags
                    // so playback merges them into a single sustained note.
                    for (int seg = startingMeasure; seg <= endingMeasure; seg++)
                    {
                        var measure = workspace.Measures[seg];
                        var targetBar = measure.GetChannelBar(0);
                        ulong mStart = measure.StartTime;
                        ulong mDur = measure.Duration;

                        ulong segStart, segDuration;
                        if (seg == startingMeasure)
                        {
                            segStart = absStart - mStart;
                            segDuration = mDur - segStart;
                        }
                        else if (seg == endingMeasure)
                        {
                            segStart = 0;
                            segDuration = absEnd - mStart;
                        }
                        else
                        {
                            segStart = 0;
                            segDuration = mDur;
                        }

                        if (segDuration == 0) continue;

                        var segNote = new ZyNote(segStart, segDuration, note.MidiNoteNum, note.Velocity, 0, note.SourceKind)
                        {
                            OffVelocity = note.OffVelocity,
                            IsMuted = note.IsMuted,
                            AbsoluteStartTime = mStart + segStart,
                            ProgenitorLink = note.ProgenitorLink,
                            // D483: every tie segment keeps the note's records.
                            Role = note.Role,
                            Provenance = note.Provenance,
                            Annotation = note.Annotation,
                            AnalysisAnnotation = note.AnalysisAnnotation,
                            // Tie segments share the source note's offset so a
                            // bar-crossing note keeps its dynamic shape on every segment.
                            SemiologicalOffset = note.SemiologicalOffset,
                            SetVelocity = note.SetVelocity,   // D520 fifth amendment
                        };

                        // Assign tie flags: Right for first, Both for middle, Left for last.
                        TieFlags tie;
                        if (seg == startingMeasure)
                            tie = TieFlags.Right;
                        else if (seg == endingMeasure)
                            tie = TieFlags.Left;
                        else
                            tie = TieFlags.Both;
                        ApplyTieToSegment(segNote, tie);
                        CarryHandWork(note, segNote, mStart + segStart - absStart);

                        targetBar.AddEventDirect(segNote);
                    }
                }
            }
            // D613: the chords stand again where they were, each in its own bar.
            PlaceAssetChords(workspace, allSourceChords);

            // ── 5. Gap-fill with rests (overflow-aware) ──────────────────────
            // Insert ZyRest for empty spans between notes and chords. Coverage is tracked on the
            // ABSOLUTE timeline and carried across bars (coveredAbsEnd): an a-metric
            // note placed uncut overflows its bar, and its overhang must suppress rests
            // in the region of the next bar it already covers — otherwise the next
            // bar's start gets rest-filled over the note (the ISS-031 truncation).
            // Metric notes are split at boundaries and never overflow, so coveredAbsEnd
            // stays at the bar start for them and this reduces to per-bar fill.
            //
            // HOLE spans (deleted metric slots, absolute chronons) split a rest-fill so
            // their region materializes as ZyArtifact instead of ZyRest. Sorted for a
            // single-pass walk; empty for a-metric and no-hole assets (then the filler
            // degenerates to the legacy single ZyRest).
            var holeSpans = melody.HoleSpans.IsDefaultOrEmpty
                ? (IReadOnlyList<ChrononSpan>)Array.Empty<ChrononSpan>()
                : melody.HoleSpans.OrderBy(h => h.Start).ToList();
            ulong coveredAbsEnd = 0;
            // ISS-076: the word whose note last sounded before the current cursor — the
            // owner of any rest that fills the gap after it. Carried across bars (parallel
            // to coveredAbsEnd) so an inter-unit / phrase-boundary gap that opens at a bar
            // start is still attributed to the prior unit/phrase's terminal word.
            ProgenitorLink? lastNoteLink = null;
            for (int i = 0; i < barCount && i < workspace.Measures.Count; i++)
            {
                var measure = workspace.Measures[i];
                var targetBar = measure.GetChannelBar(0);
                ulong barStart = measure.StartTime;
                ulong barEnd = barStart + measure.Duration;

                // Notes and chords starting in this bar (an overflowing note lives in its
                // start bar, not here — its coverage arrives via coveredAbsEnd).
                var barNotes = targetBar.Events
                    .Where(e => e is ZyNote or ZyChord)
                    .OrderBy(n => n.StartTime)
                    .ToList();

                // Begin past any overhang from a previous bar's note.
                ulong absCursor = Math.Max(barStart, coveredAbsEnd);

                foreach (var n in barNotes)
                {
                    ulong nAbsStart = barStart + n.StartTime;
                    ulong nAbsEnd = nAbsStart + (n.MetricChronons ?? 0);
                    if (nAbsStart > absCursor)
                    {
                        // Empty span before this note, clamped to the bar → rest (hole
                        // regions within it become ZyArtifact). The rest belongs to the
                        // note that just ended, not to this upcoming one (ISS-076).
                        ulong gapEnd = Math.Min(nAbsStart, barEnd);
                        if (gapEnd > absCursor)
                            EmitFillerWithHoles(targetBar, barStart, absCursor, gapEnd, holeSpans,
                                ProgenitorLink.ForTrailingRest(lastNoteLink));
                    }
                    if (nAbsEnd > absCursor)
                        absCursor = nAbsEnd;
                    // A chord built on a word's note belongs to the word of the note it was built on.
                    lastNoteLink = n is ZyChord chord
                        ? chord.Notes.Select(t => t.ProgenitorLink).FirstOrDefault(link => link is not null)
                        : n.ProgenitorLink;
                }

                coveredAbsEnd = Math.Max(coveredAbsEnd, absCursor);

                // Trailing gap within this bar (skipped when an overhang already
                // covers it). Non-last bars are always rest-filled. The last bar is
                // rest-filled too for metric assets, so the measure is completed in its
                // time signature; a-metric assets keep an undefined-region artifact
                // because they have no metric measure to complete.
                if (absCursor < barEnd)
                {
                    ulong trailLen = barEnd - absCursor;
                    if (i < barCount - 1 || !isAmetric)
                    {
                        // Metric (any bar) or a-metric non-last → rest, with hole regions
                        // rendered as ZyArtifact. The trailing rest — including the verse-end
                        // breath and the final-measure completion — belongs to the last word
                        // that sounded (ISS-076): this is how the unit's terminal word comes
                        // to own its closing rest.
                        EmitFillerWithHoles(targetBar, barStart, absCursor, barEnd, holeSpans,
                            ProgenitorLink.ForTrailingRest(lastNoteLink));
                    }
                    else
                    {
                        // A-metric last bar has no metric measure to complete → the trailing
                        // undefined region is a single artifact.
                        var artifact = new ZyArtifact(absCursor - barStart, trailLen, 0);
                        artifact.AbsoluteStartTime = absCursor;
                        targetBar.AddEventDirect(artifact);
                    }
                }
            }

            // ?? 6. Activate asset mode ??????????????????????????????????????
            bool wasAlreadyAsset = _mode == PianoRollMode.Asset;
            _sourceAssetTemplate = melody;
            // An asset opened from the Assets window keeps the place it already stands in;
            // only one begun through Create Asset is filed by its kind (D335).
            AssetCreationKind = AssetKind.Melody;

            // Legacy pre-D104 assets persisted velocity-lane edits in a separate
            // snapshot keyed by absolute onset chronon. Velocity is note data now:
            // apply the snapshot's values ONTO the workspace notes once, so no
            // previously saved edit is lost. New saves never write the snapshot.
            if (melody.VelocityEnvelope is { } velSnap && !velSnap.IsEmpty)
                ApplyLegacyVelocitySnapshotToNotes(workspace, velSnap);

            // D520 fifth amendment: the voice's velocity range scale comes back onto the
            // workspace's voice record (each note brought its set velocity with it above),
            // before the workspace is handed over, so the D383 baseline includes it.
            if (melody.VelocityRangeScale != 0.0)
                workspace.VoiceRecord.SetParameter(Services.Editing.VelocityRangeScale.ParameterKey,
                    Math.Clamp(melody.VelocityRangeScale, -1.0, 1.0));

            // D475: the asset's key stands at its start again, before the workspace is
            // handed over, so the D383 baseline includes it.
            if (melody.KeySignature is { } assetKey)
                workspace.AddMarker(0, new ZyKeySignature(assetKey) { ChromaticSpelling = melody.ChromaticSpelling }, workspace.DefaultChannel);

            // D458 stage 3 (his report 2026-11-11): the tuplet braces stand again where they
            // were, each mark in its own bar, and their members — made afresh above — are
            // written as their plain values inside them, so the group selects and the
            // Notation reads it as before the save.
            if (!isAmetric && sourceTupletMarks.Count > 0)
            {
                var bracedBars = new HashSet<ChannelBar>();
                foreach (var (barIndex, mark) in sourceTupletMarks)
                {
                    if (barIndex >= workspace.Measures.Count) continue;
                    var measure = workspace.Measures[barIndex];
                    var bar = measure.GetChannelBar(0);
                    if (bar == null) continue;
                    var copy = Services.Editing.TupletGroups.CopyMark(mark);
                    copy.Channel = 0;
                    copy.MeasureNumber = measure.MeasureNumber;
                    copy.AbsoluteStartTime = measure.StartTime + mark.StartTime;
                    bar.AddEvent(copy);
                    bracedBars.Add(bar);
                }
                foreach (var bar in bracedBars) Services.Editing.TupletGroups.NotateMembers(bar);
            }

            AssetWorkspace = workspace;

            // D143 at the door, the asset half: an a-metric asset is exempt whole,
            // its notes running over the bar lines by ruling D112.
            if (!isAmetric)
            {
                Services.Editing.MetricEventSpanValidator.CheckAndReport(
                    workspace.Measures,
                    $"Asset '{melody.ResourceNameId}' loaded into the piano roll");
            }

            if (melody.DefaultTempoBpm is int assetTempo && assetTempo > 0)
                AssetTempo = assetTempo;

            Mode = PianoRollMode.Asset;
            if (wasAlreadyAsset)
            {
                AssetModeChanged?.Invoke(this, EventArgs.Empty);
            }
            StatusText = $"Asset: {melody.ResourceNameId} ({melody.EventCount} events)";
        }

        /// <summary>
        /// One-time migration of a pre-D104 velocity-lane snapshot onto the notes it
        /// described. Velocity entries land as the note's EFFECTIVE velocity (base
        /// Velocity is set so Velocity + SemiologicalOffset equals the saved value);
        /// aftertouch entries become per-note anchors at (saved chronon − note onset).
        /// Entries whose onset matches no note (the old model also kept entries for
        /// rests) are skipped.
        /// </summary>
        private static void ApplyLegacyVelocitySnapshotToNotes(
            InputWorkspace workspace, Models.Curves.VelocityEnvelopeSnapshot snap)
        {
            var notesByOnset = new Dictionary<ulong, ZyNote>();
            foreach (var n in workspace.GetAllNotes())
                notesByOnset[n.AbsoluteStartTime] = n;

            foreach (var v in snap.Velocities)
            {
                if (!notesByOnset.TryGetValue(v.Chronon, out var note)) continue;
                int effective = (int)Math.Round(Math.Clamp(v.Velocity, 0.0, 1.0) * 127.0);
                note.Velocity = effective - (note.SemiologicalOffset ?? 0);
            }

            foreach (var group in snap.Aftertouch.GroupBy(a => a.OwnerChronon))
            {
                if (!notesByOnset.TryGetValue(group.Key, out var note)) continue;
                foreach (var a in group.OrderBy(x => x.Chronon))
                {
                    if (a.Chronon <= group.Key) continue;
                    note.InsertAftertouchAnchor(
                        a.Chronon - group.Key,
                        (int)Math.Round(Math.Clamp(a.Velocity, 0.0, 1.0) * 127.0));
                }
            }

            foreach (var k in snap.SegmentKinds)
            {
                if (!notesByOnset.TryGetValue(k.OwnerChronon, out var note)) continue;
                note.SetAftertouchSegmentKind(k.SubIndex, k.Kind);
            }
        }

        /// <summary>
        /// Gives a note placed in the workspace what the user did by hand to the asset's note it
        /// is made from (ISS-282: an asset opened again had lost it): its spelling, its mark as
        /// altered, and the aftertouch points that fall inside it. <paramref name="partStart"/> is
        /// how far into the asset's note the placed one begins — 0 but for a note cut at a bar line.
        /// </summary>
        private static void CarryHandWork(ZyNote from, ZyNote to, ulong partStart)
        {
            to.AlteredByUser = from.AlteredByUser;
            if (from.IsSpellingManual) Services.Editing.PitchLetterKeys.CopySpelling(from, to);

            var anchors = from.AftertouchAnchors;
            if (anchors.Count == 0) return;
            ulong partEnd = partStart + (to.MetricChronons ?? 0UL);
            int first = anchors.TakeWhile(a => a.OffsetChronons <= partStart).Count();
            var inside = anchors.Skip(first).TakeWhile(a => a.OffsetChronons < partEnd)
                .Select(a => new NoteAftertouchAnchor(a.OffsetChronons - partStart, a.Value)).ToList();
            to.RestoreAftertouch(inside, from.GetAftertouchSegmentKinds().Skip(first).Take(inside.Count + 1));
        }

        /// <summary>
        /// Ruling D613: an asset's chords in the bars of its workspace, each chord one event as
        /// it was saved, its notes, spelling, velocities and ties with it. A chord that runs over
        /// a bar line is written as one segment a bar, tied; a chord that ends in its own bar, as
        /// every chord saved from the piano roll does, comes back as it stood.
        /// </summary>
        private static void PlaceAssetChords(InputWorkspace workspace, IReadOnlyList<ZyChord> chords)
        {
            foreach (var chord in chords)
            {
                ulong start = chord.AbsoluteStartTime;
                ulong end = start + (chord.MetricChronons ?? 0UL);
                var under = workspace.Measures
                    .Where(m => m.StartTime < end && m.StartTime + m.Duration > start)
                    .ToList();
                for (int i = 0; i < under.Count; i++)
                {
                    var measure = under[i];
                    if (measure.GetChannelBar(0) is not { } bar) continue;
                    ulong from = Math.Max(start, measure.StartTime);
                    ulong to = Math.Min(end, measure.StartTime + measure.Duration);

                    var segment = under.Count == 1 ? chord : (ZyChord)chord.Clone();
                    segment.StartTime = from - measure.StartTime;
                    segment.AbsoluteStartTime = from;
                    if (segment.MetricChronons != to - from) segment.MetricChronons = to - from;
                    if (i > 0) segment.TiedLeft = true;
                    if (i < under.Count - 1) segment.TiedRight = true;
                    bar.AddEventDirect(segment);
                }
            }
        }

        /// <summary>
        /// How many measures the roll makes for an asset: every one up to the end of its music
        /// (ISS-283: no more than 128 were made, and Save then stored no more than those).
        /// </summary>
        private static int GetRenderableMelodyBarCount(MelodyAsset melody)
        {
            int persistedBarCount = Math.Max(1, melody.Bars.Length);
            if (melody.TotalChronons == 0)
                return persistedBarCount;

            // Bar width follows the asset's time signature (the grid the emitter used),
            // not a hardcoded whole note — otherwise non-4/4 meters miscount bars and
            // the load grid desyncs from the events (overlaps / stray rests).
            ulong barWidth = AssetBarWidth(melody.TimeSignature);
            ulong barsNeeded = (melody.TotalChronons + barWidth - 1) / barWidth;
            if (barsNeeded == 0)
                return 1;

            return (int)Math.Max(1UL, Math.Min((ulong)persistedBarCount, barsNeeded));
        }

        /// <summary>
        /// Fills the absolute span <c>[absStart, absEnd)</c> into <paramref name="targetBar"/>
        /// (bar-local times computed against <paramref name="barStart"/>) as <see cref="ZyRest"/>,
        /// except sub-spans covered by a HOLE — a deleted metric slot — which become a
        /// <see cref="ZyArtifact"/> (an undefined region). <paramref name="holeSpans"/> must be
        /// sorted by <see cref="ChrononSpan.Start"/> and non-overlapping; when none intersect
        /// (a-metric or no-hole assets) this emits one <see cref="ZyRest"/>, matching the legacy
        /// fill. Holes only ever fall in gaps (a hole word emits no notes).
        /// </summary>
        private static void EmitFillerWithHoles(
            ChannelBar targetBar, ulong barStart, ulong absStart, ulong absEnd,
            IReadOnlyList<ChrononSpan> holeSpans, ProgenitorLink? restLink)
        {
            ulong cursor = absStart;
            while (cursor < absEnd)
            {
                // Find the first hole not yet passed: it either covers the cursor or lies ahead.
                ChrononSpan? covering = null;
                ulong nextHoleStart = absEnd;
                foreach (var h in holeSpans)
                {
                    if (h.End <= cursor) continue;       // already behind the cursor
                    if (h.Start >= absEnd) break;        // beyond this span (list is sorted)
                    if (h.Start <= cursor) { covering = h; }
                    else { nextHoleStart = h.Start; }
                    break;
                }

                if (covering is { } hv)
                {
                    ulong segEnd = Math.Min(hv.End, absEnd);
                    var art = new ZyArtifact(cursor - barStart, segEnd - cursor, 0);
                    art.AbsoluteStartTime = cursor;
                    targetBar.AddEventDirect(art);
                    cursor = segEnd;
                }
                else
                {
                    ulong segEnd = Math.Min(nextHoleStart, absEnd);
                    var rest = new ZyRest(cursor - barStart, segEnd - cursor, 0, EventSourceKind.Generated);
                    rest.AbsoluteStartTime = cursor;
                    // ISS-076: the regenerated breath belongs to the word that just sounded
                    // (the note immediately before this gap). Carrying its link here is what
                    // makes "rests are parts of words" survive a save → reload; the saved
                    // asset stores notes only, so without this the rest is anonymous filler.
                    rest.ProgenitorLink = restLink;
                    targetBar.AddEventDirect(rest);
                    cursor = segEnd;
                }
            }
        }

        private void UpdateStatusForMode()
        {
            StatusText = $"Mode: {ModeName} | {ModeDescription}";
        }

        private ICommand? _playCommand;
        private ICommand? _stopCommand;
        private bool _isPlaying;
        private CancellationTokenSource? _playbackCancellation;
        private SoundfontPlayer? _soundfontPlayer;
        private ScheduledPlaybackService? _scheduledPlayback;

        public ICommand PlayCommand => _playCommand ??= new RelayCommand(async _ => await PlayAsync(), _ => CanPlay());
        public ICommand StopCommand => _stopCommand ??= new RelayCommand(_ => Stop(), _ => _isPlaying);

        public bool IsPlaying
        {
            get => _isPlaying;
            private set
            {
                if (SetProperty(ref _isPlaying, value))
                {
                    CommandManager.InvalidateRequerySuggested();
                }
            }
        }

        /// <summary>
        /// Optional injection point for the shared app soundfont player.
        /// If not set, Piano Roll will create its own instance (no sound until initialized).
        /// </summary>
        public SoundfontPlayer? SoundfontPlayer
        {
            get => _soundfontPlayer;
            set
            {
                if (SetProperty(ref _soundfontPlayer, value))
                {
                    SoundInTuningOfWhatIsShown();   // D580
                    _scheduledPlayback = _soundfontPlayer != null ? new ScheduledPlaybackService(_soundfontPlayer) : null;
                    CommandManager.InvalidateRequerySuggested();
                }
            }
        }

        /// <summary>
        /// Apply reverb to the live player (used for the Audio Settings live
        /// preview). No-op if no player is initialized.
        /// </summary>
        public void ApplyReverb(Services.Playback.ReverbSettings settings)
            => _soundfontPlayer?.ApplyReverb(settings);

        private bool CanPlay()
        {
            if (IsPlaying) return false;
            if (SoundfontPlayer?.IsInitialized != true) return false;

            // Workspace mode: check workspace notes (ISS-159: sounding, so a workspace
            // holding only chords still has something to play)
            if (IsAssetMode && AssetWorkspace != null)
                return AssetWorkspace.GetSoundingNotes().Any(n => n.MetricChronons.HasValue && n.MetricChronons.Value > 0);

            // Composition mode: check composition notes
            if (Composition == null) return false;
            // ISS-159: a composition holding only chords still has something to play.
            return Composition.Measures
                .SelectMany(m => m.GetAllEvents())
                .SoundingNotes()
                .Any(n => n.MetricChronons.HasValue && n.MetricChronons.Value > 0);
        }

        private async Task PlayAsync()
        {
            if (Composition == null && !(IsAssetMode && AssetWorkspace != null))
            {
                StatusText = "No composition loaded.";
                return;
            }

            if (SoundfontPlayer?.IsInitialized != true || _scheduledPlayback == null)
            {
                StatusText = "No soundfont loaded.";
                return;
            }

            if (IsPlaying)
                return;

            List<ZyNote> notes;
            if (IsAssetMode && AssetWorkspace != null)
            {
                // ISS-159 second face: this branch runs first, so in workspace mode the
                // composition-side expansion below never gathered and a committed chord
                // played silence. Sounding notes here too.
                notes = AssetWorkspace.GetSoundingNotes()
                    .Where(n => n.MetricChronons.HasValue && n.MetricChronons.Value > 0)
                    .OrderBy(n => n.AbsoluteStartTime)
                    .ToList();
            }
            else
            {
                // ISS-159: SoundingNotes, so a committed chord plays every tone it holds.
                notes = Composition!.Measures
                    .SelectMany(m => m.GetAllEvents())
                    .SoundingNotes()
                    .Where(n => n.MetricChronons.HasValue && n.MetricChronons.Value > 0)
                    .OrderBy(n => n.AbsoluteStartTime)
                    .ToList();
            }

            if (notes.Count == 0)
            {
                StatusText = "No notes to play.";
                return;
            }

            _playbackCancellation?.Cancel();
            _playbackCancellation = new CancellationTokenSource();
            IsPlaying = true;
            StatusText = $"Playing {notes.Count} note(s)...";

            try
            {
                if (IsAssetMode && AssetWorkspace != null)
                {
                    // Velocity is note data (D104): each note plays at its own
                    // EffectiveVelocity — no envelope to forward.
                    await _scheduledPlayback.PlayWorkspaceNotesAsync(
                        notes,
                        _assetTempo,
                        _playbackCancellation.Token);
                }
                else
                {
                    await _scheduledPlayback.PlayNotesAsync(notes, Composition!, _playbackCancellation.Token);
                }
            }
            catch (OperationCanceledException)
            {
                // ignore
            }
            finally
            {
                SoundfontPlayer.Stop();
                IsPlaying = false;
                StatusText = "Ready";
            }
        }

        private void Stop()
        {
            _playbackCancellation?.Cancel();
            SoundfontPlayer?.Stop();
            IsPlaying = false;
            StatusText = "Stopped";
        }

        private void ShowTupletDialog()
        {
            if (_selectedNote == null)
            {
                RefuseTuplet("Select a note first, then press the tuplet key.");
                return;
            }

            TupletStripRequested?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// A refusal of the tuplet key: the reason on the status line, and a beep (his order
        /// 2026-11-11, on the refused third level: "Add a beep to that process"). Every refusal
        /// of the key beeps, the third level among them. Tests may silence it.
        /// </summary>
        private void RefuseTuplet(string reason)
        {
            StatusText = reason;
            if (RefusalBeep) System.Media.SystemSounds.Beep.Play();
        }

        /// <summary>Whether a refusal of the tuplet key beeps; true but in tests.</summary>
        internal static bool RefusalBeep { get; set; } = true;

        /// <summary>
        /// Subdivides the given note into <paramref name="n"/> equal-duration tuplet notes.
        /// Removes the original note and replaces it with n clones, each with Duration/n chronons.
        /// A whole note is 2^13 x 3^4 x 5^2 x 7 x 11 x 13 x 17 x 19 x 23 chronons (D458 third
        /// amendment), so every prime to 23 divides it once; a split that does not divide the
        /// note's length exactly is refused (D458 second amendment) — 7 within 7, or 13 within
        /// 13, among them.
        /// <para>D454 second amendment, built as part one of D458 stage 3 (2026-11-11): the n
        /// notes are a BRACED GROUP — a tuplet span's open and close marks stand around them
        /// ("n in the time of m", <see cref="Services.Editing.TupletGroups.TryPlan"/>) and each
        /// note is written as its plain value, holding the group's number. A note that is
        /// itself a member makes a group inside its group; a member of an inner group is
        /// refused (two tuplet levels only, limitation (g) of the plan). When the note is a
        /// whole number of plain values already (a dotted quarter in three: three eighths), no
        /// group is needed and none is placed.</para>
        /// </summary>
        public void ApplyTuplet(int n, ZyNote originalNote)
        {
            if (n < 2) return;
            if (!originalNote.MetricChronons.HasValue || originalNote.MetricChronons.Value == 0) return;
            if (originalNote.MetricChronons.Value % (ulong)n != 0)
            {
                RefuseTuplet($"A {n}-tuplet cannot divide this note exactly; nothing was changed.");
                return;
            }

            // The span's WRITTEN length: a member's plain value (its group's count not applied),
            // otherwise its own length.
            var written = originalNote.Notated;
            int outerTuplet = written.HasLength ? written.Tuplet : 0;
            if (written.HasLength && written.InnerTuplet != 0)
            {
                RefuseTuplet("This note stands in a tuplet inside a tuplet; a third level is not allowed. Nothing was changed.");
                return;
            }
            ulong spanWritten = written.WrittenChronons ?? originalNote.MetricChronons.Value;
            if (!written.HasLength && Services.Editing.TupletGroups.GroupOf(originalNote) != null)
            {
                RefuseTuplet("This note's written value is not known inside its tuplet; nothing was changed.");
                return;
            }
            if (!Services.Editing.TupletGroups.TryPlan(spanWritten, n, out int memberBaseNote, out int normal, out bool braced))
            {
                RefuseTuplet($"A {n}-tuplet of this note would need values shorter than a 128th; nothing was changed.");
                return;
            }

            // The note's own bar first: in Asset mode a composition may stand loaded behind the
            // asset, and its bar of the same number is not where the note is. Otherwise the
            // measure by number, from the composition or the asset workspace.
            var bar = originalNote.OwningBar;
            if (bar == null)
            {
                Measure? measure = _composition?.GetMeasure(originalNote.MeasureNumber);
                if (measure == null && _assetWorkspace != null)
                {
                    measure = _assetWorkspace.Measures.FirstOrDefault(m => m.MeasureNumber == originalNote.MeasureNumber);
                }
                if (measure == null) return;
                bar = measure.GetChannelBar(originalNote.Channel);
            }
            if (bar == null) return;

            // His report 2026-11-12: Ctrl+Z after a tuplet left its marks standing. The tuplet
            // key was no undo step of its own, so Ctrl+Z undid the gesture before it, and the
            // marker lane was never told to redraw. Now the whole tuplet — the note out, the
            // marks and the notes in — is one undo step, and its undo and redo redraw the marks.
            var edit = BeginTupletEdit(n, bar.ChannelIndex);

            ulong origDuration = originalNote.MetricChronons.Value;
            ulong tupletDuration = origDuration / (ulong)n;
            if (tupletDuration == 0) return;

            ulong origStartTime = originalNote.StartTime;
            ulong origAbsoluteStart = originalNote.AbsoluteStartTime;
            int pitch = originalNote.MidiNoteNum;
            int velocity = originalNote.Velocity;
            int channel = originalNote.Channel;
            int measureNumber = originalNote.MeasureNumber;
            var sourceKind = originalNote.SourceKind;

            // Remove the original note first (before adding subdivisions)
            bar.RemoveEvent(originalNote);
            if (_composition != null) _composition.CurrentSelection = null;
            SelectedNote = null;

            // The group's number on each member: the outer level, or the inner one inside a group.
            int memberOuter = braced ? (outerTuplet != 0 ? outerTuplet : n) : outerTuplet;
            int memberInner = braced && outerTuplet != 0 ? n : 0;
            var memberLength = NotatedValue.None.WithLength(memberBaseNote, 0, memberOuter, memberInner);

            // The brace first, so the notes go in between its marks.
            if (braced)
            {
                ulong barStart = origAbsoluteStart - origStartTime;
                Services.Editing.TupletGroups.Place(bar, barStart, measureNumber,
                    origStartTime, origStartTime + origDuration, n, normal, _composition);
            }

            // Create n tuplet notes
            for (int i = 0; i < n; i++)
            {
                var tupletNote = new ZyNote
                {
                    StartTime = origStartTime + (ulong)i * tupletDuration,
                    MetricChronons = tupletDuration,
                    AbsoluteStartTime = origAbsoluteStart + (ulong)i * tupletDuration,
                    MidiNoteNum = pitch,
                    Velocity = velocity,
                    Channel = channel,
                    MeasureNumber = measureNumber,
                    SourceKind = sourceKind,
                    // D141: applying a tuplet is the user's alteration; the
                    // replacement notes keep the original's creation kind and
                    // carry the altered mark.
                    AlteredByUser = true
                };
                // Written as its plain value, holding the group's number (set after the
                // length, which empties the notated length when it is set).
                tupletNote.Notated = tupletNote.Notated.WithLengthOf(memberLength);
                bar.AddEvent(tupletNote, _composition);
            }
            edit?.Commit();

            string value = memberBaseNote switch
            {
                1 => "whole notes", 2 => "halves", 4 => "quarters", 8 => "eighths", 16 => "sixteenths",
                32 => "32nds", 64 => "64ths", _ => "128ths"
            };
            StatusText = braced
                ? $"Applied a {n}-tuplet: {n} {value} in the time of {normal}, braced as one group."
                : $"Split into {n} {value}; they fill the note exactly, so no tuplet group is needed.";
            // His report 2026-11-11: no marks showed in the marker lane — it redraws on this
            // event, which the tuplet key never raised.
            if (braced) MarkersChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Raised after an undo or a redo of a tuplet puts its bars back, so the view redraws
        /// its note lanes and drops their selection (the restored events are fresh objects).
        /// </summary>
        public event EventHandler? TupletEditRestored;

        /// <summary>
        /// Starts recording the tuplet key's change to <paramref name="channel"/> as one undo
        /// step, against the material being edited — the asset workspace in Asset mode, the
        /// composition otherwise (the same document the note lanes record against, so the one
        /// history is not emptied). Null when there is nothing to record against.
        /// </summary>
        private Services.Editing.UndoableEdit? BeginTupletEdit(int n, int channel)
        {
            bool asset = IsInputMode && InputWorkspace != null;
            object? document = asset ? InputWorkspace : _composition;
            IReadOnlyList<Measure>? measures = asset ? InputWorkspace!.Measures.ToList() : _composition?.Measures.ToList();
            return Services.Editing.UndoableEdit.Begin($"Apply a {n}-tuplet", document, measures,
                new[] { channel }, AfterTupletRestore);
        }

        /// <summary>After a tuplet's undo or redo: no stale selection; the marks and the lanes redrawn.</summary>
        private void AfterTupletRestore()
        {
            if (_composition != null) _composition.CurrentSelection = null;
            SelectedNote = null;
            MarkersChanged?.Invoke(this, EventArgs.Empty);
            TupletEditRestored?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Puts the tie marks on a split note segment in the asset-import split path; the
        /// segment's length is untouched.
        /// </summary>
        private static void ApplyTieToSegment(ZyNote note, TieFlags tie) => note.Tie = tie;
    }
}
