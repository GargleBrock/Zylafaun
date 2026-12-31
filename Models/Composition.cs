using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Zylafaun.Models.Curves;
using Zylafaun.Models.Pitch;
using Zylafaun.Models.Resources;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Models.Resources.Pitch;
using Zylafaun.Models.Sketch;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Structure;

namespace Zylafaun.Models
{
    /// <summary>
    /// Root of the composition data model.
    /// Contains the hierarchical structure: Composition > Measures > ChannelBars > Events
    /// Also manages deep structure channels and their relationships to surface channels
    /// </summary>
    public partial class Composition : INotifyPropertyChanged, INavigableTreeRoot
    {
        #region Private Fields

        public const string TempoChannelFunctionName = "Tempo";
        public const string TempoCurveName = "tempo";

        // The tempo function lane's vertical axis is a FIXED ABSOLUTE range
        // (user ruling 2026-07-17): curve Y 0.0 = 40 BPM (lane bottom),
        // Y 1.0 = 208 BPM (lane top), independent of the composition's set
        // tempo. Every producer/consumer of the tempo curve must convert
        // through these two helpers — no other Y↔BPM mapping is permitted.
        public const double TempoLaneBpmMin = 40.0;
        public const double TempoLaneBpmMax = 208.0;

        /// <summary>Convert a tempo-curve Y value (0..1) to absolute BPM on the fixed 40..208 lane range.</summary>
        public static double TempoBpmFromCurveY(double curveY)
            => TempoLaneBpmMin + Math.Clamp(curveY, 0.0, 1.0) * (TempoLaneBpmMax - TempoLaneBpmMin);

        /// <summary>Convert an absolute BPM to a tempo-curve Y value (0..1) on the fixed 40..208 lane range.</summary>
        public static double CurveYFromTempoBpm(double bpm)
            => Math.Clamp((bpm - TempoLaneBpmMin) / (TempoLaneBpmMax - TempoLaneBpmMin), 0.0, 1.0);

        public const string PitchRangeChannelFunctionName = "PitchRange";
        public const string PitchRangeCurveName = "pitchRange";


        private string _compositionId;
        private string _title;
        private string _artist;
        private int _tempo;
        private int _ticksPerQuarterNote;
        private int _velocityCeiling = Services.Playback.AftertouchLevels.DefaultVelocityCeiling;
        private int _channelCount;
        private string? _generatorProvenance;
        private ChannelKeyManager _keyManager = new();
        private int _maxHierarchyLevel;
        private ObservableCollection<Measure> _measures;
        private Dictionary<int, ChannelMetadata> _channelMetadata;
        private DateTime _createdAt;
        private DateTime _modifiedAt;
        private ObservableCollection<CompositionMark> _marks = new();

        private AttributeIndex _attributes = new();
        private RhythmApproach _rhythmApproach = RhythmApproach.PseudoMetric;

        private ChannelEvent? _currentSelection; // track current selected surface event
        private readonly ObservableCollection<ChannelEvent> _selectedEvents = new();
        private ObservableCollection<ChannelSet> _channelSets = new();
        private readonly Dictionary<string, ZyMeter> _meters = new(StringComparer.Ordinal);
        // Function curve registry owned by the composition: channelId -> (curveName -> curve)
        private readonly Dictionary<int, Dictionary<string, Models.Curves.IPiecewiseMeteredCurve>> _channelCurves = new();
        // Event raised when a function curve is added/updated/removed
        public event EventHandler<FunctionCurveChangedEventArgs>? FunctionCurveChanged;

        // (The per-composition velocity envelope that lived here was retired by
        // ruling D104, 2026-08-05: velocity is note data — ZyNote.EffectiveVelocity
        // is what sounds; the velocity lane is a view of the notes.)

        // Deep structure tree root - the composition IS the root sheaf
        private Sheaf _rootSheaf;

        // Goal stack storing system state (blackboard pattern)
        // This IS the state of the system - active goals for sheaf completion
        private readonly List<Goal> _goalStack = new();

        private CompositionInitData? _definition;

        private DeepStructureNode? _selectedNode;
        private readonly HashSet<DeepStructureNode> _selectedDeepNodes = new();

        /// <summary>
        /// Last applied composition definition/initialization values from the composition definition dialog.
        /// Used to restore the dialog when re-opened.
        /// </summary>
        public CompositionInitData? Definition
        {
            get => _definition;
            private set => SetProperty(ref _definition, value);
        }

        /// <summary>
        /// Declares the composition's key fields (KeyNote/KeyMode) alone, without the
        /// full ApplyInitData pass: the stored Definition becomes the current state's
        /// snapshot with only the two key fields replaced, and it persists with the
        /// file. The cogency excerpt writer stamps the corpus source's mode and final
        /// this way (his order 2026-09-07), and the cogency window reads a declared
        /// mode from here before falling back to analysis.
        /// </summary>
        public void DeclareKey(string keyNote, string keyMode)
        {
            if (keyNote is null) throw new ArgumentNullException(nameof(keyNote));
            if (keyMode is null) throw new ArgumentNullException(nameof(keyMode));
            Definition = ToInitData() with { KeyNote = keyNote, KeyMode = keyMode };
        }

        /// <summary>
        /// Returns a best-effort init snapshot from current composition state.
        /// Prefers the persisted Definition if present.
        /// </summary>
        public CompositionInitData ToInitData()
        {
            if (Definition != null) return Definition;

            var firstMeasure = _measures.FirstOrDefault();
            var ts = MeterLookup.SharedMeter(firstMeasure)?.Signature;

            int beats = ts?.BeatsPerMeasure ?? 4;
            int unit = ts?.BeatUnit ?? 4;

            int surfaceCount = _channelMetadata.Values.Count(c => c.IsSurface);

            return new CompositionInitData(
                Title,
                Creator,
                Tempo,
                beats,
                unit,
                _measures.Count,
                TicksPerQuarterNote,
                KeyNote: "C",
                KeyMode: "Major",
                AutoFill: false,
                SurfaceChannelCount: surfaceCount,
                StrictMeasureCount: false,
                MeterMap: null,
                MeterSpecified: false,
                Idiom: Zylafaun.Models.Pitch.IdiomDefaults.DefaultCMajorLike());
        }

        /// <summary>
        /// Applies composition definition values (from the Composition Initialization
        /// dialog) to this composition: identity fields, core defaults, meters, and
        /// the measure list when the count changed. It creates NO surface channels
        /// (D165/D168) — staves are resources, materialized only by instantiation.
        /// </summary>
        public void ApplyInitData(CompositionInitData init)
        {
            if (init == null) throw new ArgumentNullException(nameof(init));

            // Persist snapshot for dialog restoration
            Definition = init;

            // Keep existing composition-level attributes (edited via CompositionDialog)
            // even when we rebuild measures/channels.

            Title = init.Title;
            Creator = init.Creator;
            Tempo = init.InitialTempo;
            TicksPerQuarterNote = init.Ppq;

            // Ensure a single global Idiom foundation is registered and referenced by spans.
            // (Multi-Idiom support will be added later.)
            var idiomRef = EnsureDefaultIdiomFoundationResource(init.Idiom);

            // Update meter palette if supplied
            if (init.MeterMap?.Meter != null)
            {
                try { RegisterMeter(init.MeterMap.Meter); } catch { }
            }

            // NO surface channels are created here (rulings D165/D168, 2026-08-14).
            // Until then this method rebuilt the whole channel table from the
            // dialog's channel list — definition WAS placement, and the rebuild
            // emptied the measure list on every apply. Staves are now RESOURCES
            // (ChannelResources), defined from the sketch window's channel drawer
            // and materialized into the score only where a division or first-level
            // section instantiates them (SyncSurfaceChannelsToInstantiations). A
            // composition with no staves is a normal working state, not a broken
            // one. Deep/foundation channels are untouched by this ruling and are
            // created by the constructor as before.

            // Rebuild measures if count differs; treat as definition-time structural reset.
            bool wantsMeasureRebuild = _measures.Count != init.MeasureCount;
            if (wantsMeasureRebuild)
            {
                _measures.Clear();
                for (int i = 0; i < Math.Max(1, init.MeasureCount); i++)
                {
                    var m = AddMeasure(init.BeatsPerBar, init.BeatUnit);
                    if (init.MeterMap?.Meter != null)
                    {
                        try { AssignMeterToMeasure(m.MeasureNumber, init.MeterMap.Meter.Id); } catch { }
                    }
                }
            }

            UpdateRootSheafLength();

            // Ensure global Idiom spans cover the composition duration and all surface channels.
            EnsureGlobalIdiomFoundationSpans(idiomRef);

            OnPropertyChanged(nameof(Measures));
            OnPropertyChanged(nameof(ChannelMetadata));
            OnPropertyChanged(nameof(ChannelCount));
            OnPropertyChanged(nameof(Attributes));
            EnsureDefaultChannelSet();
            UpdateModifiedTime();
        }

        #endregion

        #region Public Properties

        /// <summary>
        /// Unique identifier for this composition
        /// </summary>
        public string CompositionId
        {
            get => _compositionId;
            set => SetProperty(ref _compositionId, value);
        }

        /// <summary>
        /// Ruling C124 fifth amendment (2026-11-08): true for a piece the counterpoint
        /// search has not finished — an incomplete piece at a dead end, or a stretch
        /// written for approval. Runtime only, never saved (such a piece is view-only):
        /// the Notation then leaves the score's end open, with no final bar line.
        /// </summary>
        public bool IsUnfinished { get; set; }

        /// <summary>
        /// Ruling D503 (2026-11-14): the generative tree the piece came to be by, root at
        /// the bottom and growing upward, as the Navigator shows it. Set by whatever
        /// composed the piece; written to the file unless the save turns it off; null when
        /// none was recorded. Setting it does not mark the composition changed.
        /// </summary>
        public DeepStructureNode? GenerativeTree { get; set; }

        /// <summary>
        /// Title of the composition
        /// </summary>
        public string Title
        {
            get => _title;
            set
            {
                if (SetProperty(ref _title, value))
                {
                    UpdateModifiedTime();
                }
            }
        }

        /// <summary>
        /// Creator name (alias of Artist for backward-compat)
        /// </summary>
        public string Creator
        {
            get => _artist;
            set
            {
                if (SetProperty(ref _artist, value))
                {
                    UpdateModifiedTime();
                    OnPropertyChanged(nameof(Artist));
                }
            }
        }

        /// <summary>
        /// Artist/composer name (kept for backward compatibility)
        /// </summary>
        public string Artist
        {
            get => _artist;
            set
            {
                if (SetProperty(ref _artist, value))
                {
                    UpdateModifiedTime();
                    OnPropertyChanged(nameof(Creator));
                }
            }
        }

        /// <summary>
        /// Tempo in beats per minute (BPM)
        /// </summary>
        public int Tempo
        {
            get => _tempo;
            set
            {
                if (SetProperty(ref _tempo, Math.Max(1, value)))
                {
                    UpdateModifiedTime();
                }
            }
        }

        /// <summary>Provenance value identifying a composition produced by the Gregorian generator.</summary>
        public const string GeneratorGregorian = "Gregorian";

        /// <summary>
        /// Generator-type provenance for this composition (e.g. <see cref="GeneratorGregorian"/>),
        /// or null for hand-authored / non-generated content. Stamped at generation time and
        /// round-tripped through serialization so a saved-and-reloaded Gregorian keeps its
        /// identity. Drives generator-specific UI behavior (e.g. the transport's chant-aware
        /// "advance to next rest"). See <see cref="IsGregorianStyle"/>.
        /// </summary>
        public string? GeneratorProvenance
        {
            get => _generatorProvenance;
            set => SetProperty(ref _generatorProvenance, value);
        }

        /// <summary>True when this composition was produced by the Gregorian generator.</summary>
        public bool IsGregorianStyle => string.Equals(_generatorProvenance, GeneratorGregorian, StringComparison.Ordinal);

        /// <summary>
        /// Ticks per quarter note (PPQ) - LEGACY MIDI COMPATIBILITY ONLY.
        /// Used only for MIDI export/playback conversion. Composition mode uses chronons.
        /// Default: 480 (standard MIDI resolution)
        /// </summary>
        public int TicksPerQuarterNote
        {
            get => _ticksPerQuarterNote;
            set => SetProperty(ref _ticksPerQuarterNote, Math.Max(1, value));
        }

        /// <summary>
        /// The loudest a note's aftertouch curve may reach, as a MIDI velocity
        /// (ruling D136 first amendment). A note carrying an aftertouch curve is
        /// struck at this velocity and its curve pulls the level down from there,
        /// so this is both the top of the curve's range and the headroom the curve
        /// has to rise into: 100 gives 4.1 dB above the note's own level, 80 gives
        /// 8.0 dB, 64 gives 11.9 dB.
        ///
        /// <para>It affects only notes that carry a curve. Every other note is
        /// struck at its own velocity and is untouched by this. The value travels
        /// with the composition — a new composition takes the one in the Audio /
        /// SoundFont settings as its starting value, and thereafter carries its
        /// own.</para>
        /// </summary>
        public int VelocityCeiling
        {
            get => _velocityCeiling;
            set => SetProperty(ref _velocityCeiling, Services.Playback.AftertouchLevels.ClampCeiling(value));
        }

        // ── Playback output destinations (ruling D281 item 1, 2026-09-04) ──
        // The soundfont engine and MIDI out are each an independent on/off toggle,
        // and the PAIR IS COMPOSITION DATA at his word ("2c. Stored per
        // composition"), not an application preference. Either, both, or neither
        // may be on — neither means playback runs silently. Defaults: soundfont
        // on, MIDI off, which is the pre-D281 behavior; a file written before
        // 2026-09-04 loads with these defaults. Toggling marks the composition
        // unsaved (D275), because it changes what the file will carry.

        /// <summary>Whether playback sounds through the soundfont engine.</summary>
        public bool SoundfontOutputEnabled
        {
            get => _soundfontOutputEnabled;
            set
            {
                if (SetProperty(ref _soundfontOutputEnabled, value))
                    UpdateModifiedTime();
            }
        }

        private bool _soundfontOutputEnabled = true;

        /// <summary>Whether playback sounds through the MIDI output device.</summary>
        public bool MidiOutputEnabled
        {
            get => _midiOutputEnabled;
            set
            {
                if (SetProperty(ref _midiOutputEnabled, value))
                    UpdateModifiedTime();
            }
        }

        private bool _midiOutputEnabled;

        /// <summary>
        /// Whether playback sounds through the plugin instrument (ruling D611): the third
        /// output toggle, kept with the composition as the other two are. Off in a new
        /// composition and in a file that holds no value for it. Which plugin sounds is this
        /// computer's setting, never the composition's.
        /// </summary>
        public bool PluginOutputEnabled
        {
            get => _pluginOutputEnabled;
            set
            {
                if (SetProperty(ref _pluginOutputEnabled, value))
                    UpdateModifiedTime();
            }
        }

        private bool _pluginOutputEnabled;

        /// <summary>
        /// Whether the composition's notes have vibrato where the player adds it of itself, as SynfulOrchestra does
        /// (ruling D612 third amendment, the user's words on Lully's pieces, 2026-12-30: "the performance is romantic and
        /// sounds anti-baroque. If you can turn off the vibrato on the violins, that would be great"). Kept with the
        /// composition. On in a new composition and in a file that holds no value for it; off in a piece composed in Lully's Style.
        /// </summary>
        public bool VibratoEnabled
        {
            get => _vibratoEnabled;
            set
            {
                if (SetProperty(ref _vibratoEnabled, value))
                    UpdateModifiedTime();
            }
        }

        private bool _vibratoEnabled = true;

        /// <summary>
        /// Number of channels in this composition (both deep and surface).
        /// This is the contiguous count within the Composition domain and is used
        /// for measure channel-bar array sizing.
        /// </summary>
        public int ChannelCount
        {
            get => _channelCount;
            private set => SetProperty(ref _channelCount, value);
        }

        /// <summary>
        /// Key manager that owns channel key allocation across partitioned domains.
        /// Composition-domain keys are contiguous from 0; other domains (LocalResource, System)
        /// occupy non-overlapping high-range partitions.
        /// </summary>
        public ChannelKeyManager KeyManager => _keyManager;

        /// <summary>
        /// Maximum hierarchy level (surface level)
        /// Foundation is always0, this value represents the surface
        /// </summary>
        public int MaxHierarchyLevel
        {
            get => _maxHierarchyLevel;
            private set => SetProperty(ref _maxHierarchyLevel, Math.Max(0, value));
        }

        /// <summary>
        /// Collection of measures in this composition
        /// </summary>
        public ObservableCollection<Measure> Measures
        {
            get => _measures;
            private set => SetProperty(ref _measures, value);
        }

        /// <summary>
        /// Metadata for each channel (indexed by channel index)
        /// </summary>
        public Dictionary<int, ChannelMetadata> ChannelMetadata
        {
            get => _channelMetadata;
            private set => SetProperty(ref _channelMetadata, value);
        }

        /// <summary>
        /// The channel indices currently soloed (their <see cref="Models.ChannelMetadata.IsSolo"/>
        /// set). An EMPTY set is the ordinary condition and means no solo is running,
        /// in which case every channel sounds; a non-empty set means only those
        /// channels sound. Read by the playback sequence builder through
        /// <see cref="Services.Playback.ScheduledPlaybackService.ApplyChannelSolo"/>
        /// (D183).
        /// </summary>
        public HashSet<int> SoloedChannelIndices()
            => ChannelMetadata.Values.Where(m => m.IsSolo).Select(m => m.ChannelIndex).ToHashSet();

        /// <summary>
        /// Sets <see cref="Models.ChannelMetadata.IsSolo"/> across every channel so that
        /// exactly the given channel indices are soloed, clearing it everywhere else.
        /// Passing an empty set ends the solo and returns every channel to sounding.
        /// Channel indices with no metadata entry are ignored (D183).
        /// </summary>
        public void SetSoloedChannels(IEnumerable<int> channelIndices)
        {
            var wanted = channelIndices as IReadOnlySet<int> ?? new HashSet<int>(channelIndices ?? Enumerable.Empty<int>());
            foreach (var meta in ChannelMetadata.Values)
                meta.IsSolo = wanted.Contains(meta.ChannelIndex);
        }

        /// <summary>
        /// Timestamp when this composition was created
        /// </summary>
        public DateTime CreatedAt
        {
            get => _createdAt;
            private set => SetProperty(ref _createdAt, value);
        }

        /// <summary>
        /// Timestamp when this composition was last modified
        /// </summary>
        public DateTime ModifiedAt
        {
            get => _modifiedAt;
            private set => SetProperty(ref _modifiedAt, value);
        }

        // ── Event numbers (ruling D448 first amendment, his order 2026-11-05: "Let's use
        //    sequential numbers. The Composition will store the next available number,
        //    starting with 0, at its creation.") ──────────────────────────────────────────
        private ulong _nextEventId;

        /// <summary>
        /// The number the next event placed in this composition will be given: 0 when
        /// the composition is made, one more with each event numbered, saved with the
        /// composition. A number is never given twice, so a deleted event's number does
        /// not come back to another event (an undo that puts the event back finds it free).
        /// </summary>
        public ulong NextEventId => Volatile.Read(ref _nextEventId);

        /// <summary>Gives out the next event number.</summary>
        internal ulong TakeEventId() => Interlocked.Increment(ref _nextEventId) - 1;

        /// <summary>
        /// Keeps the next number past one an event already holds — read from this
        /// composition's file, or put back by an undo — so it is never given again.
        /// </summary>
        internal void KeepEventIdInUse(ulong id)
        {
            if (id >= ChannelEvent.NoEventId - 1) return;
            ulong next;
            do
            {
                next = Volatile.Read(ref _nextEventId);
                if (id < next) return;
            } while (Interlocked.CompareExchange(ref _nextEventId, id + 1, next) != next);
        }

        /// <summary>Sets the next number from the composition's file.</summary>
        internal void RestoreNextEventId(ulong next) => Volatile.Write(ref _nextEventId, next);

        /// <summary>
        /// Numbers every event, and every note of every chord, afresh from 0 — measure by
        /// measure, each bar in its channel order, each bar's events in time order. For a
        /// file saved before the numbers were sequential, whose IDs this composition did
        /// not give out.
        /// </summary>
        internal void RenumberAllEvents()
        {
            Volatile.Write(ref _nextEventId, 0);
            foreach (var measure in _measures)
                foreach (var evt in measure.GetAllEvents())
                {
                    if (!evt.TakesEventId) { evt.EventId = ChannelEvent.NoEventId; continue; }
                    evt.EventId = TakeEventId();
                    if (evt is ZyChord chord)
                        foreach (var note in chord.Notes)
                            note.EventId = TakeEventId();
                }
        }

        /// <summary>
        /// Total duration of the composition in chronons (metric grid positions, composition mode)
        /// </summary>
        public ulong TotalDuration
        {
            get
            {
                if (_measures.Count == 0) return 0;
                var lastMeasure = _measures.Last();
                return lastMeasure.EndTime;
            }
        }

        /// <summary>
        /// User marks placed on the time axis (chronon positions from composition start)
        /// </summary>
        public ObservableCollection<CompositionMark> Marks
        {
            get => _marks;
            private set => SetProperty(ref _marks, value);
        }

        /// <summary>
        /// Multiple selected surface events (multi-select model). Changes keep ChannelEvent.IsSelected in sync.
        /// </summary>
        public ObservableCollection<ChannelEvent> SelectedEvents => _selectedEvents;

        /// <summary>
        /// Channel set definitions stored with this composition.
        /// </summary>
        public ObservableCollection<ChannelSet> ChannelSets
        {
            get => _channelSets;
            set => SetChannelSetsCollection(value);
        }

        /// <summary>
        /// Currently selected surface event (single selection model).
        /// Setting this will also update SelectedEvents to contain only this item.
        /// </summary>
        public ChannelEvent? CurrentSelection
        {
            get => _currentSelection;
            set
            {
                if (ReferenceEquals(_currentSelection, value)) return;
                if (_currentSelection != null) _currentSelection.IsSelected = false;
                _currentSelection = value;
                // Sync multi-select to single
                ReplaceSelection(_currentSelection != null ? new[] { _currentSelection } : Array.Empty<ChannelEvent>());
                if (_currentSelection != null) _currentSelection.IsSelected = true;
                OnPropertyChanged();
                UpdateModifiedTime();
            }
        }

        /// <summary>
        /// The rhythmic interpretation approach for this composition.
        /// PseudoMetric uses tempo and note length (chronons); Solesmes and Semiological
        /// are arithmetical approaches with durations expressed in seconds.
        /// </summary>
        public RhythmApproach RhythmApproach
        {
            get => _rhythmApproach;
            set
            {
                if (SetProperty(ref _rhythmApproach, value))
                {
                    UpdateModifiedTime();
                }
            }
        }

        /// <summary>
        /// The composition's global attributes: REFERENCES to the attribute objects,
        /// indexed by name — not their names alone, so an attribute's atoms, time shape
        /// and category membership travel with it. Edited via CompositionDialog and
        /// persisted with the composition.
        /// </summary>
        public AttributeIndex Attributes
        {
            get => _attributes;
            private set => SetProperty(ref _attributes, value);
        }

        /// <summary>
        /// The composition's LOCAL palettes (ruling D252) — the palettes that live
        /// under the Composition Assets tree and travel in the composition file. A
        /// local palette may hold local assets and local attributes, and may also
        /// hold links to System assets and to objects in the System attribute
        /// library; a System palette (kept instead in
        /// <see cref="Zylafaun.Services.PaletteAssetRegistry"/>) may hold System
        /// references only.
        /// <para>
        /// Every button on a palette is a REFERENCE, never a copy, so nothing here
        /// duplicates an asset or an attribute.
        /// </para>
        /// </summary>
        public List<Models.Palettes.PaletteDefinition> Palettes { get; } = new();

        /// <summary>
        /// A Local palette was written into <see cref="Palettes"/> or deleted from it: the
        /// composition has something unsaved. The Palette Creation Studio calls it (D258
        /// third and fourth amendments; until 2026-11-28 a Local save did not count).
        /// </summary>
        public void NotePalettesChanged() => UpdateModifiedTime();

        /// <summary>
        /// The composition's three idiom IDs — α, β and γ — and everything each ID
        /// stands for: its readable name, its base idiom, its style, its weight and
        /// its attributes. One record per ID, all three present from construction; a
        /// record with no idiom installed is a FREE ID (his order 2026-08-12, which
        /// asked for a single class per composition collecting the three IDs and
        /// their data in one place).
        /// <para>
        /// Filled by the Composition Initialization dialog, which copies its own set
        /// in on accept. Before 2026-08-12 the three IDs existed only inside that
        /// dialog and were discarded when it closed.
        /// </para>
        /// <para>
        /// Saved whole with the composition (D160). WHERE each one applies is set in the
        /// Sketch, level by level and voice by voice (D599, <see cref="Sketch.SketchStyles"/>);
        /// where nothing is set, the only idiom installed stands everywhere, or the one of
        /// the greatest weight.
        /// </para>
        /// </summary>
        public CompositionIdiomSet Idioms { get; } = new();

        /// <summary>
        /// The composition's pool of defined surface/event channels (rulings
        /// D165/D168): staves as RESOURCES, defined from the sketch window's
        /// channel drawer and standing in the score only where a division or
        /// first-level section instantiates them. Persisted with the composition.
        /// </summary>
        public ChannelResourcePool ChannelResources { get; } = new();

        /// <summary>
        /// Materializes the score's surface channels from the pool and the
        /// sketch's instantiations: every pool resource instantiated at the
        /// composition itself (D484) or at any eligible member (a division, a
        /// division's direct section, or a loose top-level section — never a
        /// subsection, D168) gets a real surface
        /// channel carrying the resource's clef, range, transposition, MIDI and
        /// color, tagged with the resource's Id in
        /// <c>Parameters["ChannelResourceId"]</c>. Channels made by other paths
        /// (no such tag) are left alone.
        /// <para>
        /// LIMITATION, recorded on ISS-155: this only CREATES. A resource whose
        /// last instantiation is removed keeps its materialized channel — no
        /// channel-removal machinery exists in the model yet — and the time
        /// SCOPE of an instantiation (the owning member's span) is stored but
        /// not yet enforced by any display or playback surface.
        /// </para>
        /// </summary>
        public void SyncSurfaceChannelsToInstantiations()
        {
            // The composition's own instantiations (D484) first: they stand for
            // the whole piece.
            var instantiated = new HashSet<int>(SketchForm.ChannelInstantiations);
            foreach (var member in SketchForm.Members)
            {
                foreach (int id in member.ChannelInstantiations) instantiated.Add(id);
                if (member is Zylafaun.Models.Sketch.FormDivision division)
                {
                    foreach (var section in division.Sections)
                        foreach (int id in section.ChannelInstantiations) instantiated.Add(id);
                }
            }

            var materialized = new HashSet<int>();
            foreach (var md in _channelMetadata.Values)
            {
                if (md.Parameters.TryGetValue("ChannelResourceId", out var v) && v is int rid)
                    materialized.Add(rid);
            }

            int nextScoreOrder = _channelMetadata.Values
                .Where(c => c.IsSurface)
                .Select(c => (c.ScoreOrder ?? -1) + 1)
                .DefaultIfEmpty(0)
                .Max();

            foreach (var resource in ChannelResources.Resources)
            {
                if (!instantiated.Contains(resource.Id) || materialized.Contains(resource.Id)) continue;

                int idx = CreateSurfaceChannel(resource.Name, nextScoreOrder++);
                if (_channelMetadata.TryGetValue(idx, out var md))
                {
                    md.Parameters["ChannelResourceId"] = resource.Id;
                    md.Parameters["MidiChannel"] = resource.MidiChannel;
                    md.Parameters["MidiProgram"] = resource.MidiProgram;
                    md.Parameters["DisplayColor"] = resource.DisplayColor;
                    md.Parameters["ClefType"] = resource.ClefType;
                    md.Parameters["LowestPitch"] = resource.LowestPitch;
                    md.Parameters["HighestPitch"] = resource.HighestPitch;
                    md.Parameters["OctaveOffset"] = resource.OctaveOffset;
                    md.Parameters["SemitoneOffset"] = resource.SemitoneOffset;
                }
            }

            OnPropertyChanged(nameof(ChannelMetadata));
            OnPropertyChanged(nameof(ChannelCount));
        }

        /// <summary>
        /// Writes one pool resource's values into the surface channel
        /// materialized from it, if one exists — the channel tagged with the
        /// resource's Id in <c>Parameters["ChannelResourceId"]</c>. The channel
        /// initialization bar calls this for the one resource it just edited;
        /// <see cref="RefreshMaterializedChannelsFromResources"/> walks them
        /// all after an undo restore puts a recorded pool state back (D199
        /// first amendment). Returns true when a materialized channel was
        /// found and updated.
        /// </summary>
        public bool MirrorResourceIntoMaterializedChannel(ChannelResource resource)
        {
            foreach (var md in _channelMetadata.Values)
            {
                if (!md.Parameters.TryGetValue("ChannelResourceId", out var v)
                    || v is not int rid || rid != resource.Id) continue;

                md.Name = resource.Name;
                md.Parameters["MidiChannel"] = resource.MidiChannel;
                md.Parameters["MidiProgram"] = resource.MidiProgram;
                md.Parameters["DisplayColor"] = resource.DisplayColor;
                md.Parameters["ClefType"] = resource.ClefType;
                md.Parameters["LowestPitch"] = resource.LowestPitch;
                md.Parameters["HighestPitch"] = resource.HighestPitch;
                md.Parameters["OctaveOffset"] = resource.OctaveOffset;
                md.Parameters["SemitoneOffset"] = resource.SemitoneOffset;
                return true;
            }
            return false;
        }

        /// <summary>
        /// Re-mirrors EVERY pool resource into its materialized surface
        /// channel. An undo restore replaces the pool's contents whole, so a
        /// resource's recorded values — a name, a clef, a range set in the
        /// initialization bar — have to be carried back into the score's
        /// channel the same way editing them carried them in.
        /// </summary>
        public void RefreshMaterializedChannelsFromResources()
        {
            bool any = false;
            foreach (var resource in ChannelResources.Resources)
                any |= MirrorResourceIntoMaterializedChannel(resource);
            if (any) OnPropertyChanged(nameof(ChannelMetadata));
        }

        /// <summary>
        /// The composition's sketch: the form under construction — sections,
        /// divisions, attribute lanes and placed attributes. An integral part of
        /// the composition, stored in its saved file (ruling A19, 2026-07-19);
        /// the sketch surface edits this object directly and cannot open without
        /// a composition. Never null — a new composition starts with an empty
        /// form.
        /// </summary>
        public Sketch.FormDefinition SketchForm { get; set; } = new() { Name = "Custom Form" };

        /// <summary>
        /// The composition's local palette in the sketch (D469, his words 2026-11-08:
        /// "the local checkbox is checked, indicating that the attribute is to go into
        /// the composition's local palette"): the attributes behind the sketch's
        /// palette buttons, in the strip's order, each held whole. Saved in the
        /// composition file, so the buttons are there when the piece is reopened;
        /// another composition has its own. Not one of the Palette Creation Studio's
        /// palettes (<see cref="Palettes"/>): those hold references, these the
        /// attributes themselves. The sketch calls <see cref="NoteSketchPaletteChanged"/>
        /// after changing it.
        /// </summary>
        public List<Sketch.ZyAttribute> SketchPalette { get; } = new();

        /// <summary>The sketch's palette changed: the composition has something unsaved.</summary>
        public void NoteSketchPaletteChanged() => UpdateModifiedTime();

        /// <summary>
        /// The sketch changed — a member added, moved or removed, a length, time, key or tempo
        /// set, an asset applied, a staff added or taken out, or such a change undone: the
        /// composition has something unsaved (found 2026-11-14: sketch edits had not counted,
        /// so a piece holding only a new sketch closed with the plain "End the program?" box).
        /// </summary>
        public void NoteSketchChanged() => UpdateModifiedTime();

        /// <summary>
        /// A value held inside this composition was changed in place — a control point of a
        /// function lane's line moved, added or removed, a line's range scale, a note's
        /// velocity or aftertouch, a voice's velocity range scale — or such a change was
        /// undone or redone: the composition has something unsaved. These changes write into
        /// an object the composition already holds and pass through none of its own methods
        /// (found 2026-11-17, his report: after moving tempo points "the save button remains
        /// grayed out"; the Save button has followed <see cref="HasUnsavedChanges"/> since D506).
        /// The undo records of those changes call this when they are recorded and when they
        /// are undone or redone.
        /// </summary>
        public void NoteValueChangedInPlace() => UpdateModifiedTime();

        /// <summary>
        /// A marker standing in one of this composition's bars (a key signature, a clef, a
        /// tempo change, …) was placed, changed in place or removed, or such a change was
        /// undone or redone: the composition has something unsaved. A marker is put into its
        /// bar directly and passes through none of the composition's own methods, and a marker
        /// is never part of the selection, so nothing else records the change. Found
        /// 2026-12-12: modes he had set in the signatures editor were lost when his copy was
        /// closed, because the Save button was not lit and closing gave no warning.
        /// </summary>
        public void NoteMarkersChanged() => UpdateModifiedTime();

        // A composition carries no length (D74 first amendment, his order 2026-11-22:
        // "I don't want to specify a composition length anywhere at this time").

        /// <summary>
        /// The FROZEN embedded source (ruling D124.2): the cantus-firmus chant
        /// exactly as it stood before the C12 normalization, embedded when a
        /// counterpoint piece is assembled. Per-note provenance indices
        /// (<see cref="ZyNote.Provenance"/>.SourceIndex) point into this list;
        /// tie flags let a reader walk a tied chain from its head. Written
        /// once by the assembler (and by the file loader) — no editing surface
        /// touches it; that freeze is what makes bare indices safe. Null for a
        /// composition with no counterpoint source layer.
        /// </summary>
        public IReadOnlyList<CantusSourceTone>? CantusSource { get; set; }

        /// <summary>
        /// The FROZEN theme table (ruling D141): the piece's thematic material
        /// — soggetti, cells, interior segments, later motifs — one row per
        /// theme, in the order the vocabulary planner admitted them. The row
        /// index is the two-byte theme ID a member note's role record carries
        /// (its 16-bit figure-index field); each row records its own kind so
        /// categories of thematic material can be searched. Written once by
        /// the assembler (and by the file loader) — no editing surface touches
        /// it; the freeze is what makes the bare indices safe. Null for a
        /// composition with no counterpoint thematic layer.
        /// </summary>
        public IReadOnlyList<ThemeTableEntry>? ThemeTable { get; set; }

        private Resources.Tunings.TuningAsset? _tuning;

        /// <summary>
        /// The tuning this composition sounds in: one Scala asset, EMBEDDED rather than
        /// referenced (ruling D135, 2026-08-10). It is a copy taken from the Tunings
        /// lane under System Assets at the moment it was chosen, so renaming or
        /// deleting the library entry afterwards cannot reach this composition, and the
        /// saved file carries everything needed to sound the piece.
        ///
        /// <para>Null means the composition was never given a tuning — every
        /// composition saved before 2026-08-10, and any made without choosing one. A
        /// null tuning sounds as standard equal temperament, which is what the synth
        /// does with no tuning applied, so nothing about an older composition changes.</para>
        ///
        /// <para>Set during composition initialization, and changeable afterwards
        /// (his amendment to D135: "they should be editable"). Changing it alters no
        /// note — only what those notes sound like.</para>
        /// </summary>
        public Resources.Tunings.TuningAsset? Tuning
        {
            get => _tuning;
            set
            {
                if (SetProperty(ref _tuning, value))
                {
                    UpdateModifiedTime();
                }
            }
        }

        /// <summary>
        /// Read-only view of registered meters for this composition.
        /// </summary>
        public IReadOnlyDictionary<string, ZyMeter> Meters => _meters;

        /// <summary>
        /// The root Sheaf of the deep structure tree.
        /// The composition itself is represented as the root sheaf, spanning the entire duration.
        /// All generated sheaves are placed as children (or descendants) of this root.
        /// </summary>
        public Sheaf RootSheaf
        {
            get => _rootSheaf;
            private set => SetProperty(ref _rootSheaf, value);
        }

        /// <summary>
        /// Goal stack storing system state for blackboard-driven composition.
        /// The stack itself IS the state - each Goal represents an active construction task.
        /// Children complete before parents (bottom-up construction).
        /// This is serialized with the composition for replay/debugging.
        /// </summary>
        public IReadOnlyList<Goal> GoalStack => _goalStack;

        public enum SheafSelectionMode
        {
            None,
            Single,
            Multi
        }

        public SheafSelectionMode CurrentSheafSelectionMode
            => _selectedNode != null ? SheafSelectionMode.Single
            : _selectedDeepNodes.Count > 0 ? SheafSelectionMode.Multi
            : SheafSelectionMode.None;

        /// <summary>
        /// Currently selected deep structure node (any subtype: Sheaf, plain node, etc.)
        /// </summary>
        public DeepStructureNode? SelectedNode
        {
            get => _selectedNode;
            private set
            {
                if (ReferenceEquals(_selectedNode, value)) return;
                _selectedNode = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(SelectedSheaf));
                OnPropertyChanged(nameof(CurrentSheafSelectionMode));
            }
        }

        /// <summary>
        /// Convenience accessor: returns the selected node if it is a Sheaf, otherwise null.
        /// </summary>
        public Sheaf? SelectedSheaf => _selectedNode as Sheaf;

        /// <summary>
        /// All selected deep structure nodes (multi-select).
        /// </summary>
        public IReadOnlyCollection<DeepStructureNode> SelectedNodes => _selectedDeepNodes;

        /// <summary>
        /// Convenience accessor: returns only the Sheaf-typed nodes from the multi-selection.
        /// </summary>
        public IReadOnlyCollection<Sheaf> SelectedSheaves
            => _selectedDeepNodes.OfType<Sheaf>().ToHashSet();

        #endregion

        #region Constructors

        /// <summary>
        /// Creates a new composition with default settings.
        /// If surfaceChannelCount is 0, no surface channels are created initially 
        /// (CompositionRoot abstraction will determine and create appropriate channels).
        /// </summary>
        public Composition(int surfaceChannelCount = 4, int initialMeasureCount = 4)
        {
            // Enforce minimum measure count
            if (initialMeasureCount < 1)
                throw new ArgumentException("Composition requires at least 1 measure.", nameof(initialMeasureCount));

            // Allow 0 surface channels - composition sheaf will determine appropriate count
            if (surfaceChannelCount < 0)
                throw new ArgumentException("Surface channel count cannot be negative.", nameof(surfaceChannelCount));

            // A direct write into the resource registry is a change to this
            // composition: the registry is handed out whole by Resources, so the
            // 12 Tone Row Studio and the Asset Explorer register local assets
            // into it without passing through any method here. Subscribing is
            // what makes HasUnsavedChanges catch those.
            _resources.Changed += (_, _) => UpdateModifiedTime();

            _compositionId = Guid.NewGuid().ToString();
            _title = DefaultTitle;
            _artist = string.Empty;
            _tempo = 120;
            _ticksPerQuarterNote = 480;
            _channelCount = 0;
            _keyManager = new ChannelKeyManager();
            _maxHierarchyLevel = 1; // Foundation (0) + Surface (1)
            _measures = new ObservableCollection<Measure>();
            // First of the collection's listeners, so the kept bar starts are out of date
            // before anyone told of the change asks for them.
            _measures.CollectionChanged += (_, _) => InvalidateBarStarts();
            _channelMetadata = new Dictionary<int, ChannelMetadata>();
            _createdAt = DateTime.UtcNow;
            _modifiedAt = DateTime.UtcNow;

            _attributes = new AttributeIndex();

            // Initialize the root sheaf (the composition itself is the first sheaf)
            _rootSheaf = new Sheaf
            {
                Name = "Composition",
                Offset = 0,
                Length = 0, // Will be updated as measures are added
                Role = "Foundation",
                DepthFromRoot = 0,
                DistanceToSurface = 0
            };

            // Create foundation channel (global abstractions)
            int foundationChannelIndex = CreateDeepStructureChannel("Foundation", 0);
            TagFoundationChannelAsTempo(foundationChannelIndex);

            // Create default surface channels (if count > 0)
            if (surfaceChannelCount > 0)
            {
                var names = VoiceStaffNames.For(surfaceChannelCount);
                for (int i = 0; i < names.Count; i++)
                {
                    CreateSurfaceChannel(names[i], i);
                }
            }

            // Create initial measures
            for (int i = 0; i < initialMeasureCount; i++)
            {
                AddMeasure();
            }

            // Update root sheaf length to match composition duration
            UpdateRootSheafLength();

            _measures.CollectionChanged += (s, e) =>
            {
                OnPropertyChanged(nameof(TotalDuration));
                UpdateRootSheafLength();
            };

            // Keep IsSelected flags consistent when SelectedEvents changes
            _selectedEvents.CollectionChanged += OnSelectedEventsChanged;
            _channelSets.CollectionChanged += OnChannelSetsCollectionChanged;
            EnsureDefaultChannelSet();
        }

        #endregion

        #region Channel Set Management

        private void SetChannelSetsCollection(ObservableCollection<ChannelSet>? sets)
        {
            var next = sets ?? new ObservableCollection<ChannelSet>();
            if (ReferenceEquals(_channelSets, next)) return;

            _channelSets.CollectionChanged -= OnChannelSetsCollectionChanged;
            _channelSets = next;
            _channelSets.CollectionChanged += OnChannelSetsCollectionChanged;
            EnsureDefaultChannelSet();
            OnPropertyChanged(nameof(ChannelSets));
            UpdateModifiedTime();
        }

        private void OnChannelSetsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.NewItems != null)
            {
                foreach (ChannelSet? set in e.NewItems.OfType<ChannelSet>())
                {
                    if (set == null) continue;
                    set.UpdatedAt = DateTimeOffset.UtcNow;
                }
            }

            EnsureDefaultChannelSet();
            UpdateModifiedTime();
        }

        public void TouchChannelSets()
        {
            EnsureDefaultChannelSet();
            UpdateModifiedTime();
        }

        public void EnsureDefaultChannelSet()
        {
            if (_channelSets == null) return;

            var orderedChannels = _channelMetadata.Keys.OrderBy(id => id).ToList();
            ChannelSet? defaultSet = _channelSets.FirstOrDefault(cs => cs.IsSystemDefault || string.Equals(cs.Name, ChannelSet.DefaultSetName, StringComparison.OrdinalIgnoreCase));

            if (defaultSet == null)
            {
                defaultSet = ChannelSet.CreateDefaultAllChannels(orderedChannels);
                _channelSets.Insert(0, defaultSet);
            }
            else
            {
                defaultSet.IsSystemDefault = true;
                if (!string.Equals(defaultSet.Name, ChannelSet.DefaultSetName, StringComparison.Ordinal))
                {
                    defaultSet.Name = ChannelSet.DefaultSetName;
                }

                if (!defaultSet.ChannelIndices.SequenceEqual(orderedChannels))
                {
                    defaultSet.ChannelIndices = new List<int>(orderedChannels);
                    defaultSet.UpdatedAt = DateTimeOffset.UtcNow;
                }
            }
        }

        #endregion

        #region Public Static Factory Methods

        /// <summary>
        /// Creates a test composition with sample notes for testing the piano roll editor.
        /// Contains 2 surface channels (Soprano, Alto) with 50 measures.
        /// Uses varied metric lengths: whole, half, quarter, eighth, sixteenth notes and dotted variations.
        /// </summary>
        public static Composition CreateTestComposition()
        {
            var composition = new Composition(surfaceChannelCount: 2, initialMeasureCount: 50)
            {
                Title = "Extended Test Composition - 50 Measures",
                Artist = "Test Artist",
                Tempo = 120
            };

            // Get the surface channels
            var surfaceChannels = composition.GetSurfaceChannelsByScoreOrder().ToList();
            if (surfaceChannels.Count < 2) return composition;

            int sopranoChannel = surfaceChannels[0].ChannelIndex;
            int altoChannel = surfaceChannels[1].ChannelIndex;

            long quarterNote = (long)ChrononTime.CHRONONS_PER_QUARTER_NOTE;
            long eighthNote = (long)ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
            long sixteenthNote = (long)ChrononTime.CHRONONS_PER_SIXTEENTH_NOTE;
            long halfNote = (long)ChrononTime.CHRONONS_PER_HALF_NOTE;
            long wholeNote = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;
            long dottedQuarter = quarterNote + quarterNote / 2;
            long dottedEighth = eighthNote + eighthNote / 2;
            long dottedHalf = halfNote + halfNote / 2;

            // MidiNoteNum pool spanning multiple octaves
            int[] pitches = {
                48, 50, 52, 53, 55, 57, 59, 60, // C3 to C4
                62, 64, 65, 67, 69, 71, 72,     // D4 to C5
                74, 76, 77, 79, 81, 83, 84      // D5 to C6
            };

            // Note durations to cycle through
            long[] durations = {
                wholeNote, halfNote, dottedHalf,
                quarterNote, quarterNote, dottedQuarter,
                eighthNote, eighthNote, dottedEighth,
                sixteenthNote, sixteenthNote
            };

            long absoluteTime = 0;
            Random random = new Random(42); // Seeded for reproducibility

            // Fill all 300 measures with varied notes
            for (int measureIndex = 0; measureIndex < composition.Measures.Count; measureIndex++)
            {
                var measure = composition.Measures[measureIndex];
                long measureDuration = quarterNote * 4; // 4/4 time

                // Soprano channel - create notes to fill the measure
                var sopranoBar = measure.GetChannelBar(sopranoChannel);
                if (sopranoBar != null)
                {
                    ulong currentOffset = 0;
                    int noteCount = 0;

                    while (currentOffset < (ulong)measureDuration && noteCount < 20) // Prevent infinite loop
                    {
                        long remainingSpaceTicks = measureDuration - (long)currentOffset;
                        long noteDurationTicks = quarterNote;

                        // Try different durations based on remaining space
                        if (remainingSpaceTicks >= wholeNote && random.Next(10) < 2)
                            noteDurationTicks = wholeNote;
                        else if (remainingSpaceTicks >= dottedHalf && random.Next(10) < 2)
                            noteDurationTicks = dottedHalf;
                        else if (remainingSpaceTicks >= halfNote && random.Next(5) < 2)
                            noteDurationTicks = halfNote;
                        else if (remainingSpaceTicks >= dottedQuarter && random.Next(5) < 2)
                            noteDurationTicks = dottedQuarter;
                        else if (remainingSpaceTicks >= quarterNote && random.Next(3) < 2)
                            noteDurationTicks = quarterNote;
                        else if (remainingSpaceTicks >= dottedEighth && random.Next(4) < 1)
                            noteDurationTicks = dottedEighth;
                        else if (remainingSpaceTicks >= eighthNote)
                            noteDurationTicks = eighthNote;
                        else if (remainingSpaceTicks >= sixteenthNote)
                            noteDurationTicks = sixteenthNote;
                        else
                            noteDurationTicks = remainingSpaceTicks;

                        if (currentOffset + (ulong)noteDurationTicks > (ulong)measureDuration)
                            noteDurationTicks = measureDuration - (long)currentOffset;

                        int pitch = pitches[(measureIndex * 3 + noteCount) % pitches.Length];

                        if (measureIndex % 10 == 0 && noteCount == 0)
                        {
                            var rest = new ZyRest
                            {
                                StartTime = currentOffset,
                                MetricChronons = (ulong)noteDurationTicks,
                                Channel = sopranoChannel,
                                MeasureNumber = measureIndex + 1,
                                AbsoluteStartTime = (ulong)(absoluteTime + (long)currentOffset),
                                SourceKind = EventSourceKind.User
                            };
                            sopranoBar.AddEvent(rest, composition);
                        }
                        else
                        {
                            var note = new ZyNote
                            {
                                StartTime = currentOffset,
                                MetricChronons = (ulong)noteDurationTicks,
                                MidiNoteNum = pitch,
                                Velocity = 80 + (noteCount * 5) % 40,
                                Channel = sopranoChannel,
                                MeasureNumber = measureIndex + 1,
                                AbsoluteStartTime = (ulong)(absoluteTime + (long)currentOffset),
                                SourceKind = EventSourceKind.User
                            };
                            sopranoBar.AddEvent(note, composition);
                        }

                        currentOffset += (ulong)noteDurationTicks;
                        noteCount++;
                    }
                }

                // Alto channel - different pattern with harmony
                var altoBar = measure.GetChannelBar(altoChannel);
                if (altoBar != null)
                {
                    ulong currentOffset = 0;
                    int noteCount = 0;

                    while (currentOffset < (ulong)measureDuration && noteCount < 20)
                    {
                        long remainingSpaceTicks = measureDuration - (long)currentOffset;
                        long noteDurationTicks = quarterNote;

                        if (remainingSpaceTicks >= halfNote && random.Next(4) < 1)
                            noteDurationTicks = halfNote;
                        else if (remainingSpaceTicks >= dottedQuarter && random.Next(3) < 1)
                            noteDurationTicks = dottedQuarter;
                        else if (remainingSpaceTicks >= quarterNote && random.Next(2) == 0)
                            noteDurationTicks = quarterNote;
                        else if (remainingSpaceTicks >= eighthNote)
                            noteDurationTicks = eighthNote;
                        else if (remainingSpaceTicks >= sixteenthNote)
                            noteDurationTicks = sixteenthNote;
                        else
                            noteDurationTicks = remainingSpaceTicks;

                        if (currentOffset + (ulong)noteDurationTicks > (ulong)measureDuration)
                            noteDurationTicks = measureDuration - (long)currentOffset;

                        int pitch = pitches[(measureIndex * 2 + noteCount) % pitches.Length] - 7;

                        if (measureIndex % 15 == 0 && noteCount == 1)
                        {
                            var rest = new ZyRest
                            {
                                StartTime = currentOffset,
                                MetricChronons = (ulong)noteDurationTicks,
                                Channel = altoChannel,
                                MeasureNumber = measureIndex + 1,
                                AbsoluteStartTime = (ulong)(absoluteTime + (long)currentOffset),
                                SourceKind = EventSourceKind.User
                            };
                            altoBar.AddEvent(rest, composition);
                        }
                        else
                        {
                            var note = new ZyNote
                            {
                                StartTime = currentOffset,
                                MetricChronons = (ulong)noteDurationTicks,
                                MidiNoteNum = pitch,
                                Velocity = 75 + (noteCount * 4) % 35,
                                Channel = altoChannel,
                                MeasureNumber = measureIndex + 1,
                                AbsoluteStartTime = (ulong)(absoluteTime + (long)currentOffset),
                                SourceKind = EventSourceKind.User
                            };
                            altoBar.AddEvent(note, composition);
                        }

                        currentOffset += (ulong)noteDurationTicks;
                        noteCount++;
                    }
                }

                absoluteTime += measureDuration;
            }

            // After generation, ensure some undefined gaps exist: clear last1/8 of every7th measure from both channels
            try
            {
                ulong eighth = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
                var surface = composition.GetSurfaceChannelsByScoreOrder().ToList();
                foreach (var measure in composition.Measures.Where(m => m.MeasureNumber % 7 == 0))
                {
                    foreach (var ch in surface)
                    {
                        var bar = measure.GetChannelBar(ch.ChannelIndex);
                        if (bar == null) continue;
                        ulong gapStart = measure.EndTime > eighth ? (measure.EndTime - eighth) : 0;
                        var toRemove = composition.GetChannelEventsInRange(ch.ChannelIndex, gapStart, measure.EndTime).ToList();
                        foreach (var ev in toRemove) bar.RemoveEvent(ev);
                    }
                }
            }
            catch { }

            return composition;
        }

        /// <summary>
        /// Creates a large test composition with 300 measures for stress-testing the piano roll editor.
        /// WARNING: This creates thousands of notes and may cause performance issues.
        /// Use CreateTestComposition() for normal testing.
        /// </summary>
        public static Composition CreateLargeTestComposition()
        {
            var composition = new Composition(surfaceChannelCount: 2, initialMeasureCount: 300)
            {
                Title = "Large Test Composition - 300 Measures (Stress Test)",
                Artist = "Test Artist",
                Tempo = 120
            };

            // Get the surface channels
            var surfaceChannels = composition.GetSurfaceChannelsByScoreOrder().ToList();
            if (surfaceChannels.Count < 2) return composition;

            int sopranoChannel = surfaceChannels[0].ChannelIndex;
            int altoChannel = surfaceChannels[1].ChannelIndex;

            long quarterNote = (long)ChrononTime.CHRONONS_PER_QUARTER_NOTE;
            long eighthNote = (long)ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
            long sixteenthNote = (long)ChrononTime.CHRONONS_PER_SIXTEENTH_NOTE;
            long halfNote = (long)ChrononTime.CHRONONS_PER_HALF_NOTE;
            long wholeNote = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;
            long dottedQuarter = quarterNote + quarterNote / 2;
            long dottedEighth = eighthNote + eighthNote / 2;
            long dottedHalf = halfNote + halfNote / 2;

            // MidiNoteNum pool spanning multiple octaves
            int[] pitches = {
                48, 50, 52, 53, 55, 57, 59, 60, // C3 to C4
                62, 64, 65, 67, 69, 71, 72,     // D4 to C5
                74, 76, 77, 79, 81, 83, 84      // D5 to C6
            };

            long absoluteTime = 0;
            Random random = new Random(42); // Seeded for reproducibility

            // Fill all 300 measures with varied notes
            for (int measureIndex = 0; measureIndex < composition.Measures.Count; measureIndex++)
            {
                var measure = composition.Measures[measureIndex];
                long measureDuration = quarterNote * 4; // 4/4 time

                // Soprano channel - create notes to fill the measure
                var sopranoBar = measure.GetChannelBar(sopranoChannel);
                if (sopranoBar != null)
                {
                    ulong currentOffset = 0;
                    int noteCount = 0;

                    while (currentOffset < (ulong)measureDuration && noteCount < 20) // Prevent infinite loop
                    {
                        long remainingSpaceTicks = measureDuration - (long)currentOffset;
                        long noteDurationTicks = quarterNote;

                        // Try different durations based on remaining space
                        if (remainingSpaceTicks >= wholeNote && random.Next(10) < 2)
                            noteDurationTicks = wholeNote;
                        else if (remainingSpaceTicks >= dottedHalf && random.Next(10) < 2)
                            noteDurationTicks = dottedHalf;
                        else if (remainingSpaceTicks >= halfNote && random.Next(5) < 2)
                            noteDurationTicks = halfNote;
                        else if (remainingSpaceTicks >= dottedQuarter && random.Next(5) < 2)
                            noteDurationTicks = dottedQuarter;
                        else if (remainingSpaceTicks >= quarterNote && random.Next(3) < 2)
                            noteDurationTicks = quarterNote;
                        else if (remainingSpaceTicks >= dottedEighth && random.Next(4) < 1)
                            noteDurationTicks = dottedEighth;
                        else if (remainingSpaceTicks >= eighthNote)
                            noteDurationTicks = eighthNote;
                        else if (remainingSpaceTicks >= sixteenthNote)
                            noteDurationTicks = sixteenthNote;
                        else
                            noteDurationTicks = remainingSpaceTicks;

                        if (currentOffset + (ulong)noteDurationTicks > (ulong)measureDuration)
                            noteDurationTicks = measureDuration - (long)currentOffset;

                        int pitch = pitches[(measureIndex * 3 + noteCount) % pitches.Length];

                        if (measureIndex % 10 == 0 && noteCount == 0)
                        {
                            var rest = new ZyRest
                            {
                                StartTime = currentOffset,
                                MetricChronons = (ulong)noteDurationTicks,
                                Channel = sopranoChannel,
                                MeasureNumber = measureIndex + 1,
                                AbsoluteStartTime = (ulong)(absoluteTime + (long)currentOffset),
                                SourceKind = EventSourceKind.User
                            };
                            sopranoBar.AddEvent(rest, composition);
                        }
                        else
                        {
                            var note = new ZyNote
                            {
                                StartTime = currentOffset,
                                MetricChronons = (ulong)noteDurationTicks,
                                MidiNoteNum = pitch,
                                Velocity = 80 + (noteCount * 5) % 40,
                                Channel = sopranoChannel,
                                MeasureNumber = measureIndex + 1,
                                AbsoluteStartTime = (ulong)(absoluteTime + (long)currentOffset),
                                SourceKind = EventSourceKind.User
                            };
                            sopranoBar.AddEvent(note, composition);
                        }

                        currentOffset += (ulong)noteDurationTicks;
                        noteCount++;
                    }
                }

                // Alto channel - different pattern with harmony
                var altoBar = measure.GetChannelBar(altoChannel);
                if (altoBar != null)
                {
                    ulong currentOffset = 0;
                    int noteCount = 0;

                    while (currentOffset < (ulong)measureDuration && noteCount < 20)
                    {
                        long remainingSpaceTicks = measureDuration - (long)currentOffset;
                        long noteDurationTicks = quarterNote;

                        if (remainingSpaceTicks >= halfNote && random.Next(4) < 1)
                            noteDurationTicks = halfNote;
                        else if (remainingSpaceTicks >= dottedQuarter && random.Next(3) < 1)
                            noteDurationTicks = dottedQuarter;
                        else if (remainingSpaceTicks >= quarterNote && random.Next(2) == 0)
                            noteDurationTicks = quarterNote;
                        else if (remainingSpaceTicks >= eighthNote)
                            noteDurationTicks = eighthNote;
                        else if (remainingSpaceTicks >= sixteenthNote)
                            noteDurationTicks = sixteenthNote;
                        else
                            noteDurationTicks = remainingSpaceTicks;

                        if (currentOffset + (ulong)noteDurationTicks > (ulong)measureDuration)
                            noteDurationTicks = measureDuration - (long)currentOffset;

                        int pitch = pitches[(measureIndex * 2 + noteCount) % pitches.Length] - 7;

                        if (measureIndex % 15 == 0 && noteCount == 1)
                        {
                            var rest = new ZyRest
                            {
                                StartTime = currentOffset,
                                MetricChronons = (ulong)noteDurationTicks,
                                Channel = altoChannel,
                                MeasureNumber = measureIndex + 1,
                                AbsoluteStartTime = (ulong)(absoluteTime + (long)currentOffset),
                                SourceKind = EventSourceKind.User
                            };
                            altoBar.AddEvent(rest, composition);
                        }
                        else
                        {
                            var note = new ZyNote
                            {
                                StartTime = currentOffset,
                                MetricChronons = (ulong)noteDurationTicks,
                                MidiNoteNum = pitch,
                                Velocity = 75 + (noteCount * 4) % 35,
                                Channel = altoChannel,
                                MeasureNumber = measureIndex + 1,
                                AbsoluteStartTime = (ulong)(absoluteTime + (long)currentOffset),
                                SourceKind = EventSourceKind.User
                            };
                            altoBar.AddEvent(note, composition);
                        }

                        currentOffset += (ulong)noteDurationTicks;
                        noteCount++;
                    }
                }

                absoluteTime += measureDuration;
            }

            // After generation, ensure some undefined gaps exist: clear last1/8 of every7th measure from both channels
            try
            {
                ulong eighth = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
                var surface = composition.GetSurfaceChannelsByScoreOrder().ToList();
                foreach (var measure in composition.Measures.Where(m => m.MeasureNumber % 7 == 0))
                {
                    foreach (var ch in surface)
                    {
                        var bar = measure.GetChannelBar(ch.ChannelIndex);
                        if (bar == null) continue;
                        ulong gapStart = measure.EndTime > eighth ? (measure.EndTime - eighth) : 0;
                        var toRemove = composition.GetChannelEventsInRange(ch.ChannelIndex, gapStart, measure.EndTime).ToList();
                        foreach (var ev in toRemove) bar.RemoveEvent(ev);
                    }
                }
            }
            catch { }

            return composition;
        }

        #endregion

        #region Public Methods - Channel Management

        /// <summary>
        /// Creates a new deep structure channel
        /// </summary>
        /// <param name="name">Channel name</param>
        /// <param name="hierarchyLevel">Level (0=foundation, higher=closer to surface)</param>
        /// <returns>Channel index</returns>
        public int CreateDeepStructureChannel(string name, int hierarchyLevel)
        {
            int channelIndex = _keyManager.Allocate(ChannelDomain.Composition);
            _channelCount = _keyManager.GetAllocatedCount(ChannelDomain.Composition);
            var metadata = new ChannelMetadata(channelIndex, name, hierarchyLevel);
            _channelMetadata[channelIndex] = metadata;

            // Update max hierarchy level if needed (but surface is always max)
            if (hierarchyLevel < _maxHierarchyLevel && hierarchyLevel > 0)
            {
                // Intermediate level, no change to max
            }

            UpdateModifiedTime();
            EnsureDefaultChannelSet();
            return channelIndex;
        }

        /// <summary>
        /// Creates a new surface channel
        /// </summary>
        /// <param name="name">Channel name</param>
        /// <param name="scoreOrder">Display order in score</param>
        /// <returns>Channel index</returns>
        public int CreateSurfaceChannel(string name, int scoreOrder)
        {
            int channelIndex = _keyManager.Allocate(ChannelDomain.Composition);
            _channelCount = _keyManager.GetAllocatedCount(ChannelDomain.Composition);
            var metadata = new ChannelMetadata(channelIndex, name, scoreOrder, _maxHierarchyLevel);
            _channelMetadata[channelIndex] = metadata;

            // Resize all measures to include the new channel
            foreach (var measure in _measures)
            {
                measure.ResizeChannels(_channelCount);
                measure.InitializeChannelBar(channelIndex, metadata);  // ← CHANGED: Pass metadata instead of ChannelEventMidi.Note
            }

            UpdateModifiedTime();
            EnsureDefaultChannelSet();
            return channelIndex;
        }

        /// <summary>
        /// Creates a new a-metric surface channel (free-time chant output).
        /// </summary>
        public int CreateAmetricSurfaceChannel(string name, int scoreOrder)
        {
            int channelIndex = _keyManager.Allocate(ChannelDomain.Composition);
            _channelCount = _keyManager.GetAllocatedCount(ChannelDomain.Composition);
            var metadata = new ChannelMetadata(channelIndex, name, scoreOrder, _maxHierarchyLevel);
            metadata.ChannelKind = ChannelKind.AmetricPitchSurface;
            _channelMetadata[channelIndex] = metadata;

            foreach (var measure in _measures)
            {
                measure.ResizeChannels(_channelCount);
                measure.InitializeChannelBar(channelIndex, metadata);
            }

            UpdateModifiedTime();
            EnsureDefaultChannelSet();
            return channelIndex;
        }

        /// <summary>
        /// Allocates a free-floating channel in the <see cref="ChannelDomain.LocalResource"/>
        /// domain for melody resources produced by generators.
        ///
        /// Unlike composition channels, LocalResource channels:
        ///   - Are NOT bound to the composition's measure array.
        ///   - Hold their own bar list (the <see cref="MelodyAsset.Bars"/> array).
        ///   - Are identified by key range [1_000_000, 1_999_999].
        ///   - Are registered in <see cref="ChannelMetadata"/> for metadata lookup.
        /// </summary>
        /// <param name="name">Display name for the resource channel.</param>
        /// <param name="kind">Channel kind (MetricPitchSurface or AmetricPitchSurface).</param>
        /// <returns>Allocated channel key in the LocalResource domain.</returns>
        public int CreateLocalResourceChannel(string name, ChannelKind kind)
        {
            int channelKey = _keyManager.Allocate(ChannelDomain.LocalResource);
            var metadata = new ChannelMetadata(channelKey, name, scoreOrder: 0, maxHierarchyLevel: _maxHierarchyLevel);
            metadata.ChannelKind = kind;
            _channelMetadata[channelKey] = metadata;
            UpdateModifiedTime();
            return channelKey;
        }

        /// <summary>
        /// Registers a finished melody asset among this composition's own resources, on a
        /// channel key of its own, with everything it carries (its tuning and recipe among them).
        /// </summary>
        public ResourceRef RegisterMelodyAsset(MelodyAsset asset, int version = 1)
        {
            ArgumentNullException.ThrowIfNull(asset);
            int channelKey = CreateLocalResourceChannel(asset.ResourceNameId,
                asset.BarKind == SurfaceBarKind.Metric ? ChannelKind.MetricPitchSurface : ChannelKind.AmetricPitchSurface);
            _resources.Register(ResourceKind.Melody, asset.ResourceNameId, version, asset with { ChannelKey = channelKey });
            UpdateModifiedTime();
            return new ResourceRef(asset.ResourceNameId, ResourceKind.Melody, version, followLatest: false, label: asset.ResourceNameId);
        }

        /// <summary>True when this composition's own resources hold a melody of that name.</summary>
        public bool HoldsMelodyAsset(string nameId) => _resources.GetVersions(ResourceKind.Melody, nameId).Count > 0;

        /// <summary>
        /// Gets channel metadata by index
        /// </summary>
        public ChannelMetadata? GetChannelMetadata(int channelIndex)
        {
            return _channelMetadata.TryGetValue(channelIndex, out var metadata) ? metadata : null;
        }

        /// <summary>
        /// Renames one channel (his order 2026-10-26: the name in the Channel Properties
        /// dialog is editable). A channel materialized from a pool resource takes the
        /// resource's name with it, since <see cref="MirrorResourceIntoMaterializedChannel"/>
        /// writes the resource's name into the channel and would otherwise put the old
        /// name back. Returns false when no channel has that index.
        /// </summary>
        public bool RenameChannel(int channelIndex, string name)
        {
            if (!_channelMetadata.TryGetValue(channelIndex, out var metadata)) return false;
            if (metadata.Name == name) return true;

            metadata.Name = name;
            if (metadata.Parameters.TryGetValue("ChannelResourceId", out var v) && v is int rid
                && ChannelResources.Find(rid) is ChannelResource resource)
                resource.Name = name;

            UpdateModifiedTime();
            return true;
        }

        /// <summary>
        /// Gives the channel the instrument it is written for — its name and the key it is in
        /// (D412) — or, with null, takes it away. False when the channel does not exist.
        /// </summary>
        public bool SetChannelInstrument(int channelIndex, VoiceInstrument? instrument)
        {
            if (!_channelMetadata.TryGetValue(channelIndex, out var metadata)) return false;
            if (metadata.Instrument == instrument) return true;

            metadata.Instrument = instrument;
            UpdateModifiedTime();
            return true;
        }

        /// <summary>
        /// Chooses the MIDI message this channel's aftertouch is sent as over MIDI out and in an
        /// exported MIDI file (D281 tenth amendment), or with null takes the choice away, so
        /// that the channel has the setting of its MIDI number (fifteenth amendment). False
        /// when the channel does not exist.
        /// </summary>
        public bool SetChannelAftertouch(int channelIndex, ChannelAftertouch? aftertouch)
        {
            if (!_channelMetadata.TryGetValue(channelIndex, out var metadata)) return false;
            if (metadata.Aftertouch == aftertouch) return true;

            metadata.Aftertouch = aftertouch;
            UpdateModifiedTime();
            return true;
        }

        /// <summary>
        /// Sets the Expression, controller 11, the channel's instrument is sent over MIDI out
        /// and that an exported MIDI file holds, 1 to 127 (D281 thirteenth amendment). False
        /// when the channel does not exist.
        /// </summary>
        public bool SetChannelExpression(int channelIndex, int expression)
        {
            if (!_channelMetadata.TryGetValue(channelIndex, out var metadata)) return false;
            expression = Math.Clamp(expression, 1, global::Zylafaun.Models.ChannelMetadata.FullExpression);
            if (metadata.Expression == expression) return true;

            metadata.Expression = expression;
            UpdateModifiedTime();
            return true;
        }

        /// <summary>The mod wheel value a new mod wheel lane stands at, flat, until it is drawn.</summary>
        public const int NewModWheelLaneValue = 64;

        /// <summary>
        /// Raised with the channel's index when a voice is given a mod wheel curve or has it
        /// taken away (D281 fourteenth amendment), so the piano roll shows or removes its lane.
        /// </summary>
        public event EventHandler<int>? ModWheelCurveChanged;

        /// <summary>
        /// Gives a voice its mod wheel curve, or takes it away with null (D281 fourteenth
        /// amendment, his "go with 3D" and "5a."): the curve is held by the voice's own channel
        /// and saved with its other settings. Its edits count as edits of the composition.
        /// False when the channel does not exist.
        /// </summary>
        public bool SetChannelModWheelCurve(int channelIndex, PiecewiseCurve? curve)
        {
            if (!_channelMetadata.TryGetValue(channelIndex, out var metadata)) return false;
            if (ReferenceEquals(metadata.ModWheelCurve, curve)) return true;

            if (metadata.ModWheelCurve is { } old) old.Changed -= OnModWheelCurveEdited;
            metadata.ModWheelCurve = curve;
            AdoptModWheelCurve(metadata);
            UpdateModifiedTime();
            ModWheelCurveChanged?.Invoke(this, channelIndex);
            return true;
        }

        /// <summary>
        /// A flat mod wheel curve at <paramref name="value"/> (0 to 127) from the start of the
        /// piece's first bar to the end of its last, joined by a straight line.
        /// </summary>
        public PiecewiseCurve NewModWheelCurve(int value = NewModWheelLaneValue)
        {
            var (start, end) = ModWheelCurveSpan();
            double y = Math.Clamp(value, 0, 127) / 127.0;
            return new PiecewiseCurve(new MeasureSpanEx(start, end),
                new[] { new MeteredAnchor(start, y), new MeteredAnchor(end, y) },
                new[] { new SegmentDef(CurveSegmentKind.Linear, new LinearParams()) });
        }

        /// <summary>The start of the first bar and the end of the last.</summary>
        private (StartPositionEx Start, StartPositionEx End) ModWheelCurveSpan()
        {
            var first = Measures.FirstOrDefault();
            var last = Measures.LastOrDefault() ?? first;
            return (StartPositionEx.Create(first?.MeasureNumber ?? 1, 1, 0, 1),
                StartPositionEx.Create((last?.MeasureNumber ?? 1) + 1, 1, 0, 1));
        }

        /// <summary>
        /// Makes every voice's mod wheel curve reach the end of the piece's last bar when bars
        /// were added after it was drawn: a control point is added at the new end, at the value
        /// the curve ended on, joined by a straight line, so what was drawn is unchanged. This is
        /// the program fitting the lane to the piece, not an edit: it leaves a saved piece saved.
        /// A curve that reaches past the end is left as it is.
        /// </summary>
        public void FitModWheelCurvesToMeasures()
        {
            foreach (var metadata in _channelMetadata.Values)
                if (metadata.ModWheelCurve is { } curve) FitToMeasures(curve);
        }

        private void FitToMeasures(PiecewiseCurve curve)
        {
            if (Measures.Count == 0) return;
            var (_, end) = ModWheelCurveSpan();
            if (PositionComparer.Compare(curve.Domain.End, end) >= 0) return;

            curve.Changed -= OnModWheelCurveEdited;
            try
            {
                double lastY = curve.Anchors[^1].Y;
                curve.SetDomain(new MeasureSpanEx(curve.Domain.Start, end));
                int added = curve.InsertAnchor(end, lastY);
                curve.SetSegmentKindAfterAnchor(added - 1, CurveSegmentKind.Linear, new LinearParams());
            }
            finally { curve.Changed += OnModWheelCurveEdited; }
        }

        /// <summary>
        /// Takes a channel's mod wheel curve into this composition: its time ruler, its fit to
        /// the bars, and its edits counting as edits of the composition.
        /// </summary>
        private void AdoptModWheelCurve(ChannelMetadata metadata)
        {
            if (metadata.ModWheelCurve is not { } curve) return;
            AttachTimeRuler(curve);
            FitToMeasures(curve);
            curve.Changed -= OnModWheelCurveEdited;
            curve.Changed += OnModWheelCurveEdited;
        }

        private void OnModWheelCurveEdited(object? sender, EventArgs e) => UpdateModifiedTime();

        /// <summary>
        /// Gets all channels sorted by hierarchy level (foundation → surface)
        /// </summary>
        public IEnumerable<ChannelMetadata> GetChannelsByHierarchy()
        {
            return _channelMetadata.Values
                .OrderBy(c => c.HierarchyLevel)
                .ThenBy(c => c.ScoreOrder ?? c.ChannelIndex);
        }

        /// <summary>
        /// Returns the foundation (level 0) channel metadata if it exists.
        /// </summary>
        public ChannelMetadata? GetFoundationChannel()
        {
            return _channelMetadata.Values.FirstOrDefault(c => c.IsFoundation);
        }

        /// <summary>
        /// Places an AUTHORED root marker — a <see cref="ChronLine"/> governing the whole composition
        /// (time signature, key, tempo change) — into the root (Foundation) channel's per-measure event
        /// bars, exactly the way every voice channel stores its markers (decision (a),
        /// CONTEXT_META_MARKERS_DESIGN.md §10). The flat chronological marker line is a VIEW obtained by
        /// walking the measures in order; measures are neutral positional buckets, not the marker's
        /// identity. The root's bar is created on demand: every measure's ChannelBars array reserves the
        /// root's slot, but deep-structure channels are not initialized eagerly. Derived root ChronLines
        /// (RootChronLineDerivation) are regenerated, never stored — only authored markers land here.
        /// Returns the placed marker, or null if there is no root channel or the chronon falls outside
        /// the composition.
        /// </summary>
        public ChronLine? PlaceRootMarker(ulong absChronon, ChronLine marker)
        {
            var root = GetFoundationChannel();
            if (root == null) return null;

            foreach (var measure in _measures)
            {
                if (absChronon >= measure.StartTime && absChronon < measure.EndTime)
                {
                    if (measure.GetChannelBar(root.ChannelIndex) == null)
                        measure.InitializeChannelBar(root.ChannelIndex, root);
                    // Not marked as a change here: the section starts the program makes from the
                    // Sketch are placed through this. A caller placing a marker of the user's
                    // calls NoteMarkersChanged.
                    return MarkerPlacement.PlaceMarker(_measures, absChronon, marker, root.ChannelIndex);
                }
            }
            return null;
        }

        /// <summary>
        /// The authored key-signature marker in force at <paramref name="absChronon"/>: the
        /// latest <see cref="ZyKeySignature"/> on the master (Foundation) channel at or before
        /// that instant, or null when none governs it. The reading counterpart of
        /// <see cref="PlaceRootMarker"/> — the flat marker line is a view obtained by walking
        /// the measures in order.
        /// </summary>
        public ZyKeySignature? RootKeySignatureAt(ulong absChronon)
        {
            var root = GetFoundationChannel();
            if (root == null) return null;
            return KeySignatureInForce(root.ChannelIndex, absChronon);
        }

        /// <summary>
        /// The latest authored key-signature marker on <paramref name="channelIndex"/> at or
        /// before <paramref name="absChronon"/>. D458 stage 2 (2026-11-11): read BACKWARD from
        /// the bar holding the instant, by index, stopping at the first bar that holds one — the
        /// same marker the walk from bar 1 found (a bar's markers stand inside it, so none in an
        /// earlier bar can be later), without its cost: every note's spelling reads this, and
        /// the walk from bar 1 measured about 1.3 KB of garbage and a scan of the whole piece
        /// before the note per reading.
        /// </summary>
        private ZyKeySignature? KeySignatureInForce(int channelIndex, ulong absChronon)
        {
            // The last bar starting at or before the instant.
            int lo = 0, hi = _measures.Count - 1, last = -1;
            while (lo <= hi)
            {
                int mid = (lo + hi) >> 1;
                if (_measures[mid].StartTime <= absChronon) { last = mid; lo = mid + 1; }
                else hi = mid - 1;
            }

            for (int i = last; i >= 0; i--)
            {
                var bar = _measures[i].GetChannelBar(channelIndex);
                if (bar == null) continue;
                var events = bar.Events;
                ZyKeySignature? latest = null;
                for (int e = 0; e < events.Count; e++)
                {
                    if (events[e] is not ZyKeySignature k || k.Origin != ChronOrigin.Authored) continue;
                    if (k.AbsoluteStartTime > absChronon) continue;
                    if (latest == null || k.AbsoluteStartTime >= latest.AbsoluteStartTime) latest = k;
                }
                if (latest != null) return latest;
            }
            return null;
        }

        /// <summary>
        /// The authored key-signature marker in force at <paramref name="absChronon"/>
        /// on ONE VOICE CHANNEL — the channel-local key of ruling D142 (polytonality:
        /// different key signatures on different channels are allowed, and the
        /// channel's own marker outranks the master channel's). Null when the channel
        /// carries no authored key marker at or before that instant; the caller then
        /// falls back to <see cref="RootKeySignatureAt"/>.
        /// </summary>
        public ZyKeySignature? ChannelKeySignatureAt(int channelIndex, ulong absChronon)
            => KeySignatureInForce(channelIndex, absChronon);

        /// <summary>
        /// The composition's single global Idiom, read from the Foundation resource
        /// registered at initialization, or null when none resolves. Read-only
        /// counterpart of <see cref="EnsureDefaultIdiomFoundationResource"/>.
        /// </summary>
        public Zylafaun.Models.Pitch.Idiom? GetGlobalIdiom()
        {
            var reference = new ResourceRef(
                DefaultIdiomResourceId, ResourceKind.Foundation,
                version: DefaultIdiomResourceVersion, followLatest: false, label: "Idiom");
            if (_resources.TryResolve(reference, out var payload))
            {
                if (payload is Zylafaun.Models.Resources.Pitch.IdiomResource ir) return ir.Idiom;
                if (payload is Zylafaun.Models.Pitch.Idiom idiom) return idiom;
            }
            return null;
        }

        /// <summary>
        /// The melody resource governing a surface channel, for the pitch-context
        /// chain of ruling D142: the <see cref="MelodyAsset"/> registered under
        /// <see cref="ResourceKind.Melody"/> whose <see cref="MelodyAsset.ResourceNameId"/>
        /// equals the channel's name; when no name matches and the composition holds
        /// exactly ONE melody resource, that one governs (the single-chant case,
        /// including counterpoint voices written against the one cantus firmus).
        /// Null otherwise — the caller then falls to the idiom station.
        /// </summary>
        public Resources.Melodies.MelodyAsset? FindMelodyResourceForChannel(int channelIndex)
        {
            string? channelName = GetChannelMetadata(channelIndex)?.Name;
            Resources.Melodies.MelodyAsset? single = null;
            int count = 0;
            foreach (var (kind, _, _, payload) in _resources.EnumerateAll())
            {
                if (kind != ResourceKind.Melody || payload is not Resources.Melodies.MelodyAsset melody)
                    continue;
                if (channelName != null &&
                    string.Equals(melody.ResourceNameId, channelName, StringComparison.Ordinal))
                    return melody;
                count++;
                single = melody;
            }
            return count == 1 ? single : null;
        }

        /// <summary>
        /// Returns the annotation channel's metadata if one exists (there is at most one).
        /// </summary>
        public ChannelMetadata? GetAnnotationChannel()
        {
            return _channelMetadata.Values.FirstOrDefault(c => c.ChannelKind == ChannelKind.Annotation);
        }

        /// <summary>
        /// Returns the annotation channel's index, creating the channel (with per-measure
        /// <see cref="ChannelBar_Annotation"/> bars) if it does not exist yet. The annotation channel
        /// holds only <see cref="ChronLine"/> tag events — placed by hand or derived from the deep
        /// structure — and there is one per composition.
        /// </summary>
        public int EnsureAnnotationChannel()
        {
            var existing = GetAnnotationChannel();
            if (existing != null) return existing.ChannelIndex;

            int channelIndex = _keyManager.Allocate(ChannelDomain.Composition);
            _channelCount = _keyManager.GetAllocatedCount(ChannelDomain.Composition);
            var metadata = new ChannelMetadata(channelIndex, "Annotations", _maxHierarchyLevel);
            metadata.ChannelKind = ChannelKind.Annotation;
            _channelMetadata[channelIndex] = metadata;

            foreach (var measure in _measures)
            {
                measure.ResizeChannels(_channelCount);
                measure.InitializeChannelBar(channelIndex, metadata);
            }

            UpdateModifiedTime();
            EnsureDefaultChannelSet();
            return channelIndex;
        }

        /// <summary>
        /// Places an annotation (a <see cref="ChronLine"/>) into the annotation channel at an absolute
        /// chronon. Handles the one position <see cref="MarkerPlacement.PlaceMarker"/> cannot: a span's
        /// CLOSE endpoint at the composition's exclusive end, which falls inside no measure — it is
        /// stored in the last measure with its start at that measure's exclusive end (ChronLines are
        /// exempt from the boundary clamp). Returns the placed tag, or null if there is no annotation
        /// channel or the chronon is outside the composition.
        /// </summary>
        public ChronLine? PlaceAnnotation(ulong absChronon, ChronLine tag)
        {
            var channel = GetAnnotationChannel();
            if (channel == null) return null;

            // The placed tag gets the composition backreference (2026-08-16):
            // without it NextEvent()/PreviousEvent() return null at the tag, so
            // the Event Data dialog's Left/Right cursor could not move at all
            // on the annotation channel.
            var placed = MarkerPlacement.PlaceMarker(_measures, absChronon, tag, channel.ChannelIndex);
            if (placed != null)
            {
                placed.Composition = this;
                return placed;
            }

            var last = _measures.LastOrDefault();
            if (last != null && absChronon == last.EndTime)
            {
                var bar = last.GetChannelBar(channel.ChannelIndex);
                if (bar == null) return null;

                tag.StartTime = absChronon - last.StartTime;
                tag.AbsoluteStartTime = absChronon;
                tag.Channel = channel.ChannelIndex;
                tag.MeasureNumber = last.MeasureNumber;
                bar.AddEvent(tag, this);
                return tag;
            }

            return null;
        }

        /// <summary>
        /// Gets all surface channels sorted by score order
        /// </summary>
        public IEnumerable<ChannelMetadata> GetSurfaceChannelsByScoreOrder()
        {
            return _channelMetadata.Values
                .Where(c => c.IsSurface)
                .OrderBy(c => c.ScoreOrder ?? int.MaxValue);
        }

        /// <summary>
        /// Gets all deep structure channels at a specific hierarchy level
        /// </summary>
        public IEnumerable<ChannelMetadata> GetDeepChannelsAtLevel(int level)
        {
            return _channelMetadata.Values
                .Where(c => c.ChannelKind == ChannelKind.DeepStructure && c.HierarchyLevel == level);
        }

        /// <summary>
        /// Reorders surface channels in score display
        /// </summary>
        public void ReorderSurfaceChannels(Dictionary<int, int> channelIndexToNewScoreOrder)
        {
            foreach (var kvp in channelIndexToNewScoreOrder)
            {
                if (_channelMetadata.TryGetValue(kvp.Key, out var metadata) && metadata.IsSurface)
                {
                    metadata.ScoreOrder = kvp.Value;
                }
            }
            UpdateModifiedTime();
        }

        /// <summary>
        /// Gets all channel bars for a specific channel across all measures (the ordered sequence)
        /// </summary>
        public IEnumerable<ChannelBar> GetChannel(int channelIndex)
        {
            return _measures
                .Select(m => m.GetChannelBar(channelIndex))
                .Where(bar => bar != null)!;
        }

        #endregion

        #region Public Methods - Measure Management

        /// <summary>
        /// Adds a new measure to the composition
        /// </summary>
        public Measure AddMeasure(int beatsPerMeasure = 4, int beatUnit = 4)
        {
            int measureNumber = _measures.Count + 1;
            var measure = new Measure(measureNumber, ChannelCount, new ZyMeter(new TimeSignature(beatsPerMeasure, beatUnit)), this);

            // Calculate start time and duration
            if (_measures.Count > 0)
            {
                var previousMeasure = _measures.Last();
                measure.StartTime = previousMeasure.EndTime;
            }
            measure.CalculateDuration(TicksPerQuarterNote);

            // Initialize channel bars for surface channels only
            foreach (var metadata in _channelMetadata.Values.Where(c => c.IsSurface))
            {
                measure.InitializeChannelBar(metadata.ChannelIndex, metadata);
            }

            _measures.Add(measure);
            UpdateModifiedTime();
            return measure;
        }

        /// <summary>
        /// Inserts a measure at a specific position
        /// </summary>
        public void InsertMeasure(int index, int beatsPerMeasure = 4, int beatUnit = 4)
        {
            var measure = new Measure(index + 1, ChannelCount, new ZyMeter(new TimeSignature(beatsPerMeasure, beatUnit)), this);
            measure.CalculateDuration(TicksPerQuarterNote);

            // Initialize channel bars for surface channels
            foreach (var metadata in _channelMetadata.Values.Where(c => c.IsSurface))
            {
                measure.InitializeChannelBar(metadata.ChannelIndex, metadata);
            }

            _measures.Insert(index, measure);
            RenumberMeasures();
            RecalculateMeasureTimes();
            UpdateModifiedTime();
        }

        /// <summary>
        /// Inserts a measure at <paramref name="index"/> in the meter <paramref name="meterOf"/>
        /// stands in — the same registered meter, so a 3/4 piece gains 3/4 bars (D471, the
        /// piano roll's Add bars window). <see cref="InsertMeasure"/> builds a new meter that
        /// is never registered, and a bar whose meter is not registered reads as 4/4
        /// (<see cref="Measure.CalculateDuration"/>). Returns the new measure.
        /// </summary>
        public Measure InsertMeasureLike(int index, Measure meterOf)
        {
            var meter = meterOf?.Meter ?? new ZyMeter(new TimeSignature(4, 4));
            var measure = new Measure(index + 1, ChannelCount, meter, this);
            measure.CalculateDuration(TicksPerQuarterNote);

            // The annotation channel too (2026-11-24): every measure carries its bar
            // (EnsureAnnotationChannel gives one to each), and a bar added without it left
            // nowhere for a marker pushed past the old end to land.
            foreach (var metadata in _channelMetadata.Values.Where(c => c.IsSurface || c.ChannelKind == ChannelKind.Annotation))
            {
                measure.InitializeChannelBar(metadata.ChannelIndex, metadata);
            }

            _measures.Insert(index, measure);
            RenumberMeasures();
            RecalculateMeasureTimes();
            UpdateModifiedTime();
            return measure;
        }

        /// <summary>
        /// Removes a measure at a specific index
        /// </summary>
        public void RemoveMeasure(int index)
        {
            if (index >= 0 && index < _measures.Count)
            {
                _measures.RemoveAt(index);
                RenumberMeasures();
                RecalculateMeasureTimes();
                UpdateModifiedTime();
            }
        }

        /// <summary>
        /// Gives the composition back a list of measures it held before — the same objects,
        /// renumbered and re-timed — so the undo of an edit that added bars at the end (a push
        /// past the last bar) takes them away again, and its redo puts them back. Nothing
        /// happens when the list is the one it holds now.
        /// </summary>
        public void RestoreMeasureList(IReadOnlyList<Measure> measures)
        {
            if (measures == null || measures.Count == 0) return;
            if (_measures.Count == measures.Count && _measures.SequenceEqual(measures)) return;
            _measures.Clear();
            foreach (var measure in measures) _measures.Add(measure);
            RenumberMeasures();
            RecalculateMeasureTimes();
            UpdateModifiedTime();
        }

        /// <summary>
        /// Gets a measure by its number (1-based)
        /// </summary>
        public Measure? GetMeasure(int measureNumber)
        {
            // Fast path: RenumberMeasures keeps MeasureNumber == index + 1, so a direct
            // index lookup is O(1). The scan below remains only as a safety net for any
            // transient non-contiguous numbering.
            int index = measureNumber - 1;
            if (index >= 0 && index < _measures.Count)
            {
                var candidate = _measures[index];
                if (candidate.MeasureNumber == measureNumber)
                    return candidate;
            }

            return _measures.FirstOrDefault(m => m.MeasureNumber == measureNumber);
        }

        #endregion

        #region Public Methods - Meter Palette

        /// <summary>
        /// Add a new immutable meter definition to the composition and return its Id.
        /// Creates a deep copy to ensure composition owns independent meter data.
        /// </summary>
        public string RegisterMeter(ZyMeter meter)
        {
            if (meter == null) throw new ArgumentNullException(nameof(meter));
            if (_meters.ContainsKey(meter.Id)) return meter.Id;
            // Create deep copy so composition owns independent meter data
            _meters[meter.Id] = meter.DeepCopy();
            // A bar may already name this id and have read as common time until now.
            InvalidateBarStarts();
            OnPropertyChanged(nameof(Meters));
            UpdateModifiedTime();
            return meter.Id;
        }

        /// <summary>
        /// Try get a registered meter by Id.
        /// </summary>
        public bool TryGetMeter(string? id, out ZyMeter? meter)
        {
            if (string.IsNullOrWhiteSpace(id)) { meter = null; return false; }
            return _meters.TryGetValue(id, out meter);
        }

        /// <summary>
        /// Deleting meters is not supported. The palette is append-only.
        /// </summary>
        public bool RemoveMeter(string meterId)
        {
            throw new NotSupportedException("Meters cannot be removed once registered. Create a new meter and reassign measures.");
        }

        /// <summary>
        /// Assign a registered meter to a measure by its Id.
        /// The meter is looked up from composition's meter dictionary automatically via Measure.Meter property.
        /// </summary>
        public bool AssignMeterToMeasure(int measureNumber, string meterId)
        {
            var measure = GetMeasure(measureNumber);
            if (measure == null) return false;
            if (!_meters.ContainsKey(meterId)) return false;
            measure.MeterId = meterId;
            measure.CalculateDuration(TicksPerQuarterNote);
            UpdateModifiedTime();
            return true;
        }

        #endregion

        #region Public Methods - Event Access

        /// <summary>
        /// Gets events in a specific time range across all channels
        /// </summary>
        public IEnumerable<ChannelEvent> GetEventsInTimeRange(ulong startTime, ulong endTime)
        {
            return _measures
                .Where(m => m.StartTime < endTime && m.EndTime > startTime)
                .SelectMany(m => m.GetEventsInRange(startTime, endTime));
        }

        public IEnumerable<ChannelEvent> GetChannelEventsInRange(int channelIndex, ulong startTime, ulong endTime)
        {
            return GetChannel(channelIndex)
                .SelectMany(bar => bar.GetEventsInRange(startTime, endTime));
        }

        #endregion

        #region Serialization Restore Helpers

        /// <summary>
        /// Restores a persisted Definition snapshot (from file load).
        /// </summary>
        internal void RestoreDefinition(CompositionInitData init)
        {
            _definition = init;
        }

        /// <summary>
        /// Replaces the channel metadata dictionary from deserialized data.
        /// Called during file load before measures are restored.
        /// </summary>
        internal void RestoreChannels(IReadOnlyList<Services.Serialization.ChannelMetadataRestore> channels)
        {
            _channelMetadata = new Dictionary<int, ChannelMetadata>();
            _channelCount = 0;
            // Key manager state is restored separately via RestoreKeyManager after channels are loaded.

            foreach (var ch in channels)
            {
                // "Metadata" is the name ChannelKind.Annotation carried until ruling D139
                // (2026-08-11). Every composition file written before then names it that way,
                // so the alias is permanent — without it those channels load as the enum's
                // zero value, DeepStructure, and their annotations are lost.
                ChannelKind kind;
                if (string.Equals(ch.ChannelKind, "Metadata", StringComparison.Ordinal))
                    kind = ChannelKind.Annotation;
                else
                    Enum.TryParse(ch.ChannelKind, out kind);

                ChannelMetadata meta;
                if (kind == ChannelKind.DeepStructure)
                {
                    meta = new ChannelMetadata(ch.ChannelIndex, ch.Name, ch.HierarchyLevel);
                }
                else
                {
                    meta = new ChannelMetadata(ch.ChannelIndex, ch.Name, ch.ScoreOrder ?? 0, ch.HierarchyLevel);
                    meta.ChannelKind = kind;
                }

                meta.IsMuted = ch.IsMuted;
                meta.IsSolo = ch.IsSolo;
                meta.Volume = ch.Volume;
                meta.Pan = ch.Pan;
                meta.Instrument = ch.Instrument;
                meta.Aftertouch = ch.Aftertouch;
                meta.Expression = ch.Expression ?? global::Zylafaun.Models.ChannelMetadata.FullExpression;
                meta.ModWheelCurve = ch.ModWheelCurve;
                AdoptModWheelCurve(meta);
                meta.StaffType = ch.StaffType ?? Theory.FiveLineStaff.Instance;
                meta.Parameters = new Dictionary<string, object>(ch.Parameters);

                foreach (var idx in ch.AffectedSurfaceChannels)
                    meta.AddAffectedSurfaceChannel(idx);
                foreach (var idx in ch.SourceDeepChannels)
                    meta.AddSourceDeepChannel(idx);

                _channelMetadata[ch.ChannelIndex] = meta;

                // Only track Composition-domain channels in _channelCount.
                // LocalResource / System domain keys live in high ranges (1_000_000+)
                // and must NOT inflate the contiguous channel-bar array size.
                var domain = ChannelKeyManager.GetDomain(ch.ChannelIndex);
                if (domain == ChannelDomain.Composition && ch.ChannelIndex >= _channelCount)
                    _channelCount = ch.ChannelIndex + 1;
            }

            OnPropertyChanged(nameof(ChannelMetadata));
            OnPropertyChanged(nameof(ChannelCount));
        }

        /// <summary>
        /// Restores the key manager from persisted per-domain counters.
        /// Called during file load after RestoreChannels.
        /// </summary>
        internal void RestoreKeyManager(IReadOnlyList<int>? persistedCounters)
        {
            _keyManager = persistedCounters != null && persistedCounters.Count > 0
                ? new ChannelKeyManager(persistedCounters)
                : new ChannelKeyManager();
        }

        /// <summary>
        /// Replaces the measures collection from deserialized data.
        /// </summary>
        internal void RestoreMeasures(IReadOnlyList<Measure> measures)
        {
            _measures.Clear();
            foreach (var m in measures)
            {
                m.Composition = this;
                _measures.Add(m);
            }

            UpdateRootSheafLength();
            OnPropertyChanged(nameof(Measures));
            OnPropertyChanged(nameof(TotalDuration));
        }

        /// <summary>
        /// Replaces the root sheaf from deserialized tree data.
        /// </summary>
        internal void RestoreRootSheaf(DeepStructureNode rootNode)
        {
            if (rootNode is Sheaf sheaf)
            {
                _rootSheaf = sheaf;
            }
            else
            {
                // Wrap in a Sheaf if the DTO was a plain node
                _rootSheaf = new Sheaf
                {
                    Id = rootNode.Id,
                    Name = rootNode.Name,
                    Offset = rootNode.Offset,
                    Length = rootNode.Length,
                    DepthFromRoot = rootNode.DepthFromRoot,
                    DistanceToSurface = rootNode.DistanceToSurface,
                    IsSurface = rootNode.IsSurface,
                    Role = rootNode.Role,
                    BranchIndex = rootNode.BranchIndex,
                    IsUserAuthored = rootNode.IsUserAuthored
                };
                foreach (var child in rootNode.Children)
                    _rootSheaf.AddChild(child);
            }

            OnPropertyChanged(nameof(RootSheaf));
        }

        #endregion

        #region Private Methods

        private void RenumberMeasures()
        {
            for (int i = 0; i < _measures.Count; i++)
            {
                _measures[i].MeasureNumber = i + 1;
            }
        }

        private void RecalculateMeasureTimes()
        {
            ulong currentTime = 0;
            foreach (var measure in _measures)
            {
                measure.StartTime = currentTime;
                currentTime = measure.EndTime;
            }
            UpdateRootSheafLength();
        }

        private void UpdateModifiedTime()
        {
            ModifiedAt = DateTime.UtcNow;
            HasUnsavedChanges = true;
        }

        /// <summary>
        /// True when this composition holds work the user has not written to a
        /// file yet (his order 2026-08-30). It is set by
        /// <see cref="UpdateModifiedTime"/> — the one place the forty-odd
        /// mutating methods already funnel through — and by any direct write
        /// into <see cref="Resources"/>, which the constructor subscribes to.
        /// It is cleared only by <see cref="MarkSaved"/>.
        /// <para>
        /// SCOPE, his ruling of 2026-08-30: this flag covers the COMPOSITION and
        /// nothing else — its measures and events, its sketch form, its channel
        /// resources and instantiations, its idiom set, and the local assets
        /// registered on it. The studios keep their own separate warnings, as the
        /// Diatonic Modal Monophony Studio already does. Local assets belong here
        /// rather than to a store of their own because a studio cannot write to
        /// disk and is not to be given that ability: the composition's save is
        /// what stores them.
        /// </para>
        /// <para>
        /// A newly constructed composition is UNSAVED from the start, which is
        /// correct — it exists only in memory until someone writes it. A
        /// composition just loaded from a file is NOT: the load path builds it
        /// through these same mutators and then calls <see cref="MarkSaved"/>,
        /// so opening a file does not make it look edited.
        /// </para>
        /// </summary>
        public bool HasUnsavedChanges
        {
            get => _hasUnsavedChanges;
            private set => SetProperty(ref _hasUnsavedChanges, value);
        }

        private bool _hasUnsavedChanges;

        /// <summary>
        /// Declares this composition's current state written to disk, clearing
        /// <see cref="HasUnsavedChanges"/>. Called at the end of a load and after
        /// a successful save — the two moments when what is in memory and what is
        /// in the file agree. It takes no arguments and touches nothing else, so
        /// a caller with no window can drive it (D78).
        /// </summary>
        public void MarkSaved()
        {
            HasUnsavedChanges = false;
            SavedTitle = Title;
        }

        /// <summary>
        /// The title as it stood the last time this composition and its file agreed — set by
        /// <see cref="MarkSaved"/> at the end of a load and after each save; null for a
        /// composition never loaded or saved. Ruling D496 (2026-11-13): the piano roll's Name
        /// box edits <see cref="Title"/> as he types, and a Save that finds the title no longer
        /// equal to this one asks whether to save a new file under the new name or rename the
        /// file, instead of writing over the old file.
        /// </summary>
        public string? SavedTitle { get; private set; }

        /// <summary>The title a composition carries until it is named: the model's own
        /// default and the Composition Initialization dialog's.</summary>
        public const string DefaultTitle = "Untitled";

        /// <summary>True for a title never given: blank, or the default "Untitled".</summary>
        public static bool IsDefaultTitle(string? title)
            => string.IsNullOrWhiteSpace(title)
               || string.Equals(title.Trim(), DefaultTitle, System.StringComparison.Ordinal);

        /// <summary>
        /// Ruling D446 (2026-11-05): a composition never given a title takes the name its
        /// file was given. His report: "the title given to the composition says
        /// 'Untitled', but I had to give it a title in the initialization process, and
        /// that's what it should have there" — the name typed into the save box that Save
        /// and Continue opens had named the file only. A composition already titled keeps
        /// its title whatever its file is called. The stored initialization snapshot
        /// (<see cref="Definition"/>) takes the same title, so the reopened dialog and the
        /// saved file agree. With <paramref name="markChanged"/> false (a load) a
        /// composition that was saved stays saved: naming it from its own file is not an
        /// edit of his.
        /// </summary>
        /// <returns>True when the title was taken from the file name.</returns>
        public bool NameFromFileIfUntitled(string? filePath, bool markChanged)
        {
            if (!IsDefaultTitle(Title) || string.IsNullOrWhiteSpace(filePath)) return false;
            string name = System.IO.Path.GetFileNameWithoutExtension(filePath);
            if (string.IsNullOrWhiteSpace(name)) return false;

            bool wasSaved = !HasUnsavedChanges;
            Title = name;
            if (Definition != null) Definition = Definition with { Title = name };
            if (!markChanged && wasSaved) MarkSaved();
            return true;
        }

        /// <summary>
        /// Updates the root sheaf's length to match the composition's total duration.
        /// Called when measures are added/removed.
        /// </summary>
        private void UpdateRootSheafLength()
        {
            if (_rootSheaf != null)
            {
                _rootSheaf.Length = TotalDuration;
            }
        }

        private void TagFoundationChannelAsTempo(int channelIndex)
        {
            if (!_channelMetadata.TryGetValue(channelIndex, out var metadata))
                return;

            if (string.IsNullOrWhiteSpace(metadata.Name) || string.Equals(metadata.Name, "Foundation", StringComparison.Ordinal))
            {
                metadata.Name = "Tempo Function";
            }

            metadata.SetParameter("ChannelFunction", TempoChannelFunctionName);
            metadata.SetParameter("PreferredCurveName", TempoCurveName);
        }

        #endregion

        #region INotifyPropertyChanged Implementation

        public event PropertyChangedEventHandler? PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value))
                return false;

            field = value;
            OnPropertyChanged(propertyName);
            return true;
        }

        #endregion

        #region Overrides

        public override string ToString()
        {
            int surfaceCount = _channelMetadata.Values.Count(c => c.IsSurface);
            int deepCount = _channelMetadata.Values.Count(c => !c.IsSurface);
            return $"Composition: '{Title}' by {Creator} - {_measures.Count} measures, {surfaceCount} surface / {deepCount} deep channels";
        }

        #endregion

        #region Marks

        public CompositionMark AddMark(long absoluteChronons, string? label = null)
        {
            var mark = new CompositionMark(absoluteChronons, label);
            _marks.Add(mark);
            UpdateModifiedTime();
            return mark;
        }

        public bool RemoveMark(CompositionMark mark)
        {
            var removed = _marks.Remove(mark);
            if (removed) UpdateModifiedTime();
            return removed;
        }

        #endregion

        #region Function Curve Registry (owned by Composition)
        /// <summary>
        /// Assigns or replaces a function curve for a given channel and name.
        /// Curves are owned by the active sheaf (SelectedSheaf or RootSheaf).
        /// </summary>
        public void SetFunctionCurve(int channelId, string name, Models.Curves.IPiecewiseMeteredCurve curve)
        {
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("name is required", nameof(name));
            if (curve == null) throw new ArgumentNullException(nameof(curve));
            AttachTimeRuler(curve);

            var owner = GetActiveSheafOrRoot();

            owner.TryGetFunctionCurve(channelId, name, out var old);
            owner.SetFunctionCurve(channelId, name, curve);

            FunctionCurveChanged?.Invoke(this, new FunctionCurveChangedEventArgs(channelId, name, FunctionCurveChangeType.AddedOrUpdated, old, curve));
            UpdateModifiedTime();
        }

        /// <summary>
        /// The time of a metric position in quarter notes, by this composition's measures
        /// and their meters (ISS-001, closed 2026-10-18). A position past the last measure
        /// continues at the last measure's meter, so a curve whose domain ends at "the
        /// measure after the last" is measured to the end of the last measure.
        /// </summary>
        public double QuarterNoteTimeOf(StartPositionEx position)
        {
            if (position == null) return 0.0;
            var measures = Measures;
            if (measures.Count == 0) return 0.0;

            // Summed from the meters themselves, not read off the measures' start times:
            // a meter assigned to a measure after the fact does not move the later
            // measures' start times, but it is the meter the lane draws by. The sums are
            // kept (BarStartQuarters), not made again at every call.
            int target = Math.Max(1, position.MeasureNumber);
            int last = measures.Count;
            var starts = BarStartQuarters();
            double quarters = starts[Math.Min(target - 1, starts.Count - 1)];

            // Past the end, the loop has already summed every measure: "the measure after
            // the last" at beat 1 is the end of the last measure, and each further
            // measure adds the last one's length again.
            var measure = measures[Math.Clamp(target - 1, 0, last - 1)];
            if (target > last) quarters += (target - last - 1) * QuarterNotesPerMeasure(measure);

            var signature = MeterLookup.SharedTime(measure);
            double quartersPerBeat = 4.0 / Math.Max(1, signature.BeatUnit);
            double beat = Math.Max(0, position.BeatNumber - 1)
                + (position.FractionDenominator > 0 ? position.FractionNumerator / (double)position.FractionDenominator : 0.0);
            return quarters + beat * quartersPerBeat;
        }

        private static double QuarterNotesPerMeasure(Measure measure)
        {
            var signature = MeterLookup.SharedTime(measure);
            return Math.Max(1, signature.BeatsPerMeasure) * (4.0 / Math.Max(1, signature.BeatUnit));
        }

        // The bar starts in quarter notes, kept between calls (found 2026-12-08: the tempo lane
        // drew its line from 2,500 points, each asking the time of four positions, each summing
        // every bar from the first, so one draw of the lane at bar 300 of a 397-bar piece took
        // about 145 ms and the playback scroll stood still that long every few seconds). Made
        // again at the next asking after any change of the bars or of a bar's meter: a bar added,
        // removed or replaced (the collection's change), a bar given another meter or another
        // owner (Measure.MeterId, Measure.Composition), a meter registered again under its id.
        private sealed class BarStartsSnapshot
        {
            public required int Version { get; init; }
            public required double[] Starts { get; init; }
        }

        private volatile BarStartsSnapshot? _barStarts;
        private int _barStartsVersion;

        /// <summary>The kept bar starts are out of date: made again at the next asking.</summary>
        internal void InvalidateBarStarts() => System.Threading.Interlocked.Increment(ref _barStartsVersion);

        /// <summary>
        /// Where each bar starts, in quarter notes from the first bar's start, summed from the
        /// bars' meters (<see cref="MeterLookup.SharedTime"/>), and, after the last, where the
        /// last bar ends: one more entry than there are bars. The same sums, in the same order,
        /// as adding the bars' lengths one by one from the first.
        /// </summary>
        public IReadOnlyList<double> BarStartQuarters()
        {
            int version = System.Threading.Volatile.Read(ref _barStartsVersion);
            var kept = _barStarts;
            if (kept != null && kept.Version == version) return kept.Starts;

            var measures = _measures;
            var starts = new double[measures.Count + 1];
            double quarters = 0.0;
            for (int i = 0; i < measures.Count; i++)
            {
                starts[i] = quarters;
                quarters += QuarterNotesPerMeasure(measures[i]);
            }
            starts[measures.Count] = quarters;
            // Marked with the version read BEFORE the bars were read: a change made meanwhile
            // leaves these marked out of date.
            _barStarts = new BarStartsSnapshot { Version = version, Starts = starts };
            return starts;
        }

        /// <summary>
        /// Gives a function curve this composition's meters to measure by (ISS-001): the
        /// distance between two of its control points is then the real time between them,
        /// whatever the meters of the measures crossed. Done when a curve is registered and
        /// again when one is read, so a curve loaded from a file is covered too. A curve
        /// that is not a <see cref="Models.Curves.PiecewiseCurve"/> is left as it is.
        /// </summary>
        public void AttachTimeRuler(Models.Curves.IPiecewiseMeteredCurve? curve)
        {
            if (curve is Models.Curves.PiecewiseCurve piecewise)
                piecewise.TimeRuler = QuarterNoteTimeOf;
        }

        private static readonly IReadOnlyDictionary<string, Models.Curves.IPiecewiseMeteredCurve> s_emptyCurves
            = new Dictionary<string, Models.Curves.IPiecewiseMeteredCurve>(StringComparer.Ordinal);

        /// <summary>
        /// Gets all function curves for a channel, keyed by name. Returns empty if none.
        /// </summary>
        public IReadOnlyDictionary<string, Models.Curves.IPiecewiseMeteredCurve> GetFunctionCurves(int channelId)
        {
            var owner = GetActiveSheafOrRoot();
            var map = owner.GetFunctionCurves(channelId);
            foreach (var curve in map.Values) AttachTimeRuler(curve);
            return map.Count == 0 ? s_emptyCurves : map;
        }

        /// <summary>
        /// Try get a specific named function curve for a channel.
        /// </summary>
        public bool TryGetFunctionCurve(int channelId, string name, out Models.Curves.IPiecewiseMeteredCurve? curve)
        {
            var owner = GetActiveSheafOrRoot();
            if (owner.TryGetFunctionCurve(channelId, name, out var c))
            {
                AttachTimeRuler(c);
                curve = c;
                return true;
            }
            curve = null;
            return false;
        }

        /// <summary>
        /// Remove a function curve by name for a channel.
        /// </summary>
        public bool RemoveFunctionCurve(int channelId, string name)
        {
            var owner = GetActiveSheafOrRoot();
            if (owner.TryGetFunctionCurve(channelId, name, out var old) && owner.RemoveFunctionCurve(channelId, name))
            {
                UpdateModifiedTime();
                FunctionCurveChanged?.Invoke(this, new FunctionCurveChangedEventArgs(channelId, name, FunctionCurveChangeType.Removed, old, null));
                return true;
            }
            return false;
        }

        /// <summary>
        /// Enumerate all function curves across all channels for the active sheaf.
        /// </summary>
        public IEnumerable<(int ChannelId, string Name, Models.Curves.IPiecewiseMeteredCurve Curve)> GetAllFunctionCurves()
        {
            var owner = GetActiveSheafOrRoot();

            // Sheaf doesn't currently expose a cross-channel enumerator; iterate known channels.
            foreach (var ch in _channelMetadata.Keys)
            {
                var map = owner.GetFunctionCurves(ch);
                foreach (var kv in map)
                {
                    yield return (ch, kv.Key, kv.Value);
                }
            }
        }
        #endregion

        #region Tempo Access

        /// <summary>
        /// Get the tempo (BPM) at a given metered position.
        /// Rules: tempo points (anchors) take precedence — return the most recent anchor at or before the position.
        /// If no tempo curve/anchors exist, fall back to the composition-level Tempo property.
        /// </summary>
        public double GetTempoAtPosition(StartPositionEx pos)
        {
            // Prefer foundation-level channel(s)
            var foundation = GetFoundationChannel();
            if (foundation != null)
            {
                if (TryGetFunctionCurve(foundation.ChannelIndex, TempoCurveName, out var curve))
                {
                    var anchors = curve.Anchors;
                    if (anchors != null && anchors.Count > 0)
                    {
                        MeteredAnchor? last = null;
                        foreach (var a in anchors)
                        {
                            if (PositionComparer.Compare(a.Position, pos) <= 0)
                            {
                                if (last == null || PositionComparer.Compare(a.Position, last.Value.Position) >= 0)
                                {
                                    last = a;
                                }
                            }
                        }
                        if (last.HasValue) return TempoBpmFromCurveY(last.Value.Y);
                    }
                }
            }
            // Fallback
            return Tempo;
        }

        #endregion

        #region Deep Structure Tree Management

        /// <summary>
        /// Places a deep structure node into the tree as a child of the specified parent.
        /// If parent is null, places as direct child of RootSheaf.
        /// Validates temporal constraints (child must fit within parent bounds).
        /// </summary>
        /// <param name="node">The node to place in the tree</param>
        /// <param name="parent">Parent node (null = RootSheaf)</param>
        /// <exception cref="InvalidOperationException">If node doesn't fit within parent bounds</exception>
        public void PlaceNode(DeepStructureNode node, DeepStructureNode? parent = null)
        {
            if (node == null) throw new ArgumentNullException(nameof(node));

            var targetParent = parent ?? (DeepStructureNode)_rootSheaf;

            // Validate temporal fit
            // Offset/Length are chronon positions (unsigned), so negative values are not representable.

            if (node.Offset + node.Length > targetParent.Length)
                throw new InvalidOperationException(
                    $"Node '{node.Name}' [{node.Offset}, {node.Offset + node.Length}) exceeds parent '{targetParent.Name}' bounds [0, {targetParent.Length})");

            targetParent.AddChild(node);
            UpdateModifiedTime();
            OnPropertyChanged(nameof(RootSheaf));
        }

        /// <summary>
        /// Convenience overload: places a Sheaf into the tree.
        /// NOTE: When placing a sheaf for a primary goal, the calling abstraction should also
        /// create a Goal record with SheafId set to the sheaf's Id and enqueue it to the blackboard.
        /// This establishes the bidirectional goal-sheaf linkage for state tracking.
        /// See BLACKBOARD_SYSTEM.md for details on primary goals vs subgoals.
        /// </summary>
        /// <param name="sheaf">The sheaf to place in the tree</param>
        /// <param name="parent">Parent sheaf (null = RootSheaf)</param>
        /// <exception cref="InvalidOperationException">If sheaf doesn't fit within parent bounds</exception>
        public void PlaceSheaf(Sheaf sheaf, Sheaf? parent = null)
            => PlaceNode(sheaf, parent);

        /// <summary>
        /// Creates and places a new Sheaf spanning the specified time range.
        /// </summary>
        /// <param name="name">Name for the new sheaf</param>
        /// <param name="offset">Start offset relative to parent (in ticks)</param>
        /// <param name="length">Duration in ticks</param>
        /// <param name="role">Optional semantic role (e.g., "Structural", "Phrase")</param>
        /// <param name="parent">Parent sheaf (null = RootSheaf)</param>
        /// <returns>The created sheaf</returns>
        public Sheaf CreateAndPlaceSheaf(string name, ulong offset, ulong length, string? role = null, Sheaf? parent = null)
        {
            var sheaf = new Sheaf
            {
                Name = name,
                Offset = offset,
                Length = length,
                Role = role
            };

            PlaceSheaf(sheaf, parent);
            return sheaf;
        }

        public Sheaf? GetSheafAtTime(ulong absoluteTicks)
        {
            if (absoluteTicks >= TotalDuration)
                return null;

            return FindDeepestSheafAtTime(_rootSheaf, absoluteTicks, 0);
        }

        private Sheaf? FindDeepestSheafAtTime(Sheaf sheaf, ulong absoluteTicks, ulong parentAbsoluteOffset)
        {
            ulong sheafStart = parentAbsoluteOffset + sheaf.Offset;
            ulong sheafEnd = sheafStart + sheaf.Length;

            if (absoluteTicks < sheafStart || absoluteTicks >= sheafEnd)
                return null;

            foreach (var child in sheaf.ChildSheaves)
            {
                var deeperMatch = FindDeepestSheafAtTime(child, absoluteTicks, sheafStart);
                if (deeperMatch != null)
                    return deeperMatch;
            }

            return sheaf;
        }

        /// <summary>
        /// Gets all sheaves with the specified role.
        /// </summary>
        public IEnumerable<Sheaf> GetSheavesByRole(string role)
        {
            if (string.IsNullOrEmpty(role))
                yield break;

            foreach (var sheaf in EnumerateAllSheaves())
            {
                if (string.Equals(sheaf.Role, role, StringComparison.Ordinal))
                    yield return sheaf;
            }
        }

        /// <summary>
        /// Enumerates all nodes in the tree (depth-first), regardless of type.
        /// </summary>
        public IEnumerable<DeepStructureNode> EnumerateAllNodes()
        {
            var stack = new Stack<DeepStructureNode>();
            stack.Push(_rootSheaf);

            while (stack.Count > 0)
            {
                var current = stack.Pop();
                yield return current;

                for (int i = current.Children.Count - 1; i >= 0; i--)
                {
                    stack.Push(current.Children[i]);
                }
            }
        }

        /// <summary>
        /// Enumerates all sheaves in the tree (depth-first).
        /// Only returns Sheaf-typed nodes; plain DeepStructureNode instances are skipped.
        /// </summary>
        public IEnumerable<Sheaf> EnumerateAllSheaves()
        {
            return EnumerateAllNodes().OfType<Sheaf>();
        }

        /// <summary>
        /// Recalculates DistanceToSurface for all sheaves in the tree.
        /// Call after tree modifications are complete.
        /// </summary>
        public void RecalculateDeepStructureDistances()
        {
            _rootSheaf.CalculateDistanceToSurface();
        }

        /// <summary>
        /// Notifies observers that the deep structure (RootSheaf tree) has changed.
        /// Call after batch modifications to the sheaf tree that bypass PlaceNode
        /// (e.g., external projectors that build subtrees via AddChild directly).
        /// </summary>
        public void NotifyDeepStructureChanged()
        {
            OnPropertyChanged(nameof(RootSheaf));
        }

        #endregion

        #region Selection helpers
        public event EventHandler? SheafSelectionChanged;

        public void ClearSheafSelection()
        {
            bool changed = _selectedNode != null || _selectedDeepNodes.Count > 0;
            _selectedNode = null;
            _selectedDeepNodes.Clear();

            if (changed)
            {
                NotifySelectionChanged();
            }
        }

        /// <summary>
        /// Selects a single deep structure node (any subtype).
        /// </summary>
        public void SelectSingleNode(DeepStructureNode? node)
        {
            bool changed = !ReferenceEquals(_selectedNode, node) || _selectedDeepNodes.Count > 0;

            _selectedDeepNodes.Clear();
            _selectedNode = node;

            if (changed)
            {
                NotifySelectionChanged();
            }
        }

        /// <summary>
        /// Convenience overload: selects a single Sheaf.
        /// </summary>
        public void SelectSingleSheaf(Sheaf? sheaf) => SelectSingleNode(sheaf);

        /// <summary>
        /// Toggles multi-selection of a deep structure node.
        /// </summary>
        public void ToggleMultiSelectNode(DeepStructureNode node)
        {
            if (node == null) throw new ArgumentNullException(nameof(node));

            // Enter multi-select mode
            bool changed = _selectedNode != null;
            _selectedNode = null;

            if (!_selectedDeepNodes.Add(node))
            {
                _selectedDeepNodes.Remove(node);
            }
            else
            {
                changed = true;
            }

            if (changed)
            {
                NotifySelectionChanged();
            }
        }

        /// <summary>
        /// Convenience overload: toggles multi-selection of a Sheaf.
        /// </summary>
        public void ToggleMultiSelectSheaf(Sheaf sheaf) => ToggleMultiSelectNode(sheaf);

        /// <summary>
        /// Selects a node and all its ancestors (structural selection).
        /// </summary>
        public void SelectNodeWithAncestors(DeepStructureNode node)
        {
            if (node == null) throw new ArgumentNullException(nameof(node));

            // Enter multi-select mode
            bool changed = _selectedNode != null;
            _selectedNode = null;

            var cur = node;
            while (cur != null)
            {
                if (_selectedDeepNodes.Add(cur)) changed = true;
                cur = cur.Parent;
            }

            if (changed)
            {
                NotifySelectionChanged();
            }
        }

        /// <summary>
        /// Convenience overload: selects a Sheaf and all its ancestors.
        /// </summary>
        public void SelectSheafWithAncestors(Sheaf sheaf) => SelectNodeWithAncestors(sheaf);

        /// <summary>
        /// Returns the active Sheaf (if selected node is a Sheaf) or the root Sheaf.
        /// Used by function-curve APIs that require Sheaf-specific curve storage.
        /// </summary>
        public Sheaf GetActiveSheafOrRoot() => SelectedSheaf ?? RootSheaf;

        /// <summary>
        /// Returns the active deep structure node (selected or root).
        /// </summary>
        public DeepStructureNode GetActiveNodeOrRoot() => _selectedNode ?? _rootSheaf;

        private void NotifySelectionChanged()
        {
            OnPropertyChanged(nameof(SelectedNode));
            OnPropertyChanged(nameof(SelectedNodes));
            OnPropertyChanged(nameof(SelectedSheaf));
            OnPropertyChanged(nameof(SelectedSheaves));
            OnPropertyChanged(nameof(CurrentSheafSelectionMode));
            SheafSelectionChanged?.Invoke(this, EventArgs.Empty);
        }

        #endregion

        #region Selection Helpers

        private void ReplaceSelection(IEnumerable<ChannelEvent> nextSelection)
        {
            if (nextSelection == null) throw new ArgumentNullException(nameof(nextSelection));

            var next = nextSelection.Where(e => e != null).Distinct().ToArray();

            foreach (var e in _selectedEvents)
            {
                e.IsSelected = false;
            }

            _selectedEvents.CollectionChanged -= OnSelectedEventsChanged;
            try
            {
                _selectedEvents.Clear();
                foreach (var e in next)
                {
                    _selectedEvents.Add(e);
                }
            }
            finally
            {
                _selectedEvents.CollectionChanged += OnSelectedEventsChanged;
            }

            foreach (var e in _selectedEvents)
            {
                e.IsSelected = true;
            }

            if (next.Length <= 1)
            {
                var single = next.Length == 1 ? next[0] : null;
                if (!ReferenceEquals(_currentSelection, single))
                {
                    if (_currentSelection != null) _currentSelection.IsSelected = false;
                    _currentSelection = single;
                    if (_currentSelection != null) _currentSelection.IsSelected = true;
                    OnPropertyChanged(nameof(CurrentSelection));
                }
            }
            else
            {
                if (_currentSelection != null)
                {
                    _currentSelection.IsSelected = false;
                    _currentSelection = null;
                    OnPropertyChanged(nameof(CurrentSelection));
                }
            }
        }

        private void OnSelectedEventsChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.OldItems != null)
            {
                foreach (ChannelEvent? ev in e.OldItems.OfType<ChannelEvent>())
                {
                    if (ev == null) continue;
                    ev.IsSelected = false;
                }
            }

            if (e.NewItems != null)
            {
                foreach (ChannelEvent? ev in e.NewItems.OfType<ChannelEvent>())
                {
                    if (ev == null) continue;
                    ev.IsSelected = true;
                }
            }

            _currentSelection = _selectedEvents.Count == 1 ? _selectedEvents[0] : null;
            OnPropertyChanged(nameof(CurrentSelection));
            UpdateModifiedTime();
        }

        #endregion

        #region Private Methods - Copy/Paste

        /// <summary>
        /// Create deep copies of all channels (metadata only, no events or measure linkage)
        /// </summary>
        private List<(int channelId, ChannelMetadata metadata)> CopyAllChannels()
        {
            var list = new List<(int channelId, ChannelMetadata metadata)>();

            foreach (var kvp in _channelMetadata)
            {
                int newId = _keyManager.Allocate(ChannelDomain.Composition);
                _channelCount = _keyManager.GetAllocatedCount(ChannelDomain.Composition);
                var src = kvp.Value;

                ChannelMetadata copy = src.IsSurface
                    ? new ChannelMetadata(newId, src.Name, src.ScoreOrder ?? 0, _maxHierarchyLevel)
                    : new ChannelMetadata(newId, src.Name, src.HierarchyLevel);

                copy.ChannelKind = src.ChannelKind;
                copy.HierarchyLevel = src.HierarchyLevel;
                copy.ScoreOrder = src.ScoreOrder;
                copy.IsMuted = src.IsMuted;
                copy.IsSolo = src.IsSolo;
                copy.Volume = src.Volume;
                copy.Pan = src.Pan;
                copy.Instrument = src.Instrument;
                copy.Aftertouch = src.Aftertouch;
                copy.Expression = src.Expression;
                copy.ModWheelCurve = src.ModWheelCurve?.Copy();
                copy.StaffType = src.StaffType;

                // Parameters are a flexible bag; copy values into a new dictionary.
                copy.Parameters = new Dictionary<string, object>(src.Parameters);

                list.Add((newId, copy));
            }

            return list;
        }

        private void PasteAllChannels(IEnumerable<(int channelId, ChannelMetadata metadata)> channels)
        {
            _channelMetadata = new Dictionary<int, ChannelMetadata>();
            _channelCount = 0;
            _keyManager = new ChannelKeyManager();

            foreach (var kvp in channels)
            {
                int newId = _keyManager.Allocate(ChannelDomain.Composition);
                _channelCount = _keyManager.GetAllocatedCount(ChannelDomain.Composition);
                var src = kvp.metadata;

                ChannelMetadata copy = src.IsSurface
                    ? new ChannelMetadata(newId, src.Name, src.ScoreOrder ?? 0, _maxHierarchyLevel)
                    : new ChannelMetadata(newId, src.Name, src.HierarchyLevel);

                copy.ChannelKind = src.ChannelKind;
                copy.HierarchyLevel = src.HierarchyLevel;
                copy.ScoreOrder = src.ScoreOrder;
                copy.IsMuted = src.IsMuted;
                copy.IsSolo = src.IsSolo;
                copy.Volume = src.Volume;
                copy.Pan = src.Pan;
                copy.Instrument = src.Instrument;
                copy.Aftertouch = src.Aftertouch;
                copy.Expression = src.Expression;
                copy.ModWheelCurve = src.ModWheelCurve?.Copy();
                AdoptModWheelCurve(copy);
                copy.StaffType = src.StaffType;
                copy.Parameters = new Dictionary<string, object>(src.Parameters);

                _channelMetadata[newId] = copy;
            }

            UpdateModifiedTime();
        }

        #endregion

        private readonly SurfaceSpanStore _surfaceSpanStore = new();
        public SurfaceSpanStore SurfaceSpanStore => _surfaceSpanStore;

        private readonly ResourceRegistry _resources = new();
        public ResourceRegistry Resources => _resources;

        public ResourceRef RegisterToneRow(string id, int version, IEnumerable<int> pitchClasses, string? label = null)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("id is required", nameof(id));
            var payload = ToneRowResource.Create(pitchClasses);
            _resources.Register(ResourceKind.Melody, id, version, payload);
            UpdateModifiedTime();
            return new ResourceRef(id, ResourceKind.Melody, version, followLatest: false, label: label);
        }

        public bool TryGetToneRow(ResourceRef reference, out ToneRowResource? toneRow)
        {
            toneRow = null;
            if (reference.Kind != ResourceKind.Melody) return false;
            return _resources.TryResolve(reference, out var payload) && (toneRow = payload as ToneRowResource) != null;
        }

        public bool ImportResourceFrom(ResourceRegistry globalRegistry, ResourceRef reference)
        {
            if (globalRegistry == null) throw new ArgumentNullException(nameof(globalRegistry));

            if (!globalRegistry.TryResolve(reference, out var payload) || payload == null)
                return false;

            int version;
            if (reference.Version.HasValue)
            {
                version = reference.Version.Value;
            }
            else
            {
                var versions = globalRegistry.GetVersions(reference.Kind, reference.Id);
                if (versions.Count == 0) return false;
                version = versions[^1];
            }

            object clone = payload;
            if (payload is ToneRowResource tr)
            {
                clone = new ToneRowResource(tr.Row);
            }

            _resources.Register(reference.Kind, reference.Id, version, clone);
            UpdateModifiedTime();
            return true;
        }

        private const string DefaultIdiomResourceId = "alpha3:default";
        private const int DefaultIdiomResourceVersion = 1;

        private ResourceRef EnsureDefaultIdiomFoundationResource(Idiom? idiom = null, double weight = 1.0)
        {
            var payload = new IdiomResource(idiom ?? IdiomDefaults.DefaultCMajorLike(), weight);
            _resources.Register(ResourceKind.Foundation, DefaultIdiomResourceId, DefaultIdiomResourceVersion, payload);
            return new ResourceRef(DefaultIdiomResourceId, ResourceKind.Foundation, version: DefaultIdiomResourceVersion, followLatest: false, label: "Idiom");
        }

        private const string DefaultIdiomSpanIdPrefix = "foundation:alpha3";

        private void EnsureGlobalIdiomFoundationSpans(ResourceRef idiomRef)
        {
            if (idiomRef == null) throw new ArgumentNullException(nameof(idiomRef));

            var span = new Span(0, TotalDuration == 0 ? 1UL : TotalDuration);

            foreach (var ch in GetSurfaceChannelsByScoreOrder())
            {
                var id = $"{DefaultIdiomSpanIdPrefix}:ch{ch.ChannelIndex}";
                var desc = new SurfaceSpanDescriptor(
                    id: id,
                    channelIndex: ch.ChannelIndex,
                    time: span,
                    resourceRefs: new[] { idiomRef },
                    localParams: null,
                    precedence: PrecedencePolicy.FoundationPrecedence);

                _surfaceSpanStore.Upsert(desc);
            }
        }

        #region INavigableTreeRoot Implementation

        /// <inheritdoc />
        string INavigableTreeRoot.DisplayName => Title;

        /// <inheritdoc />
        DeepStructureNode INavigableTreeRoot.RootNode => RootSheaf;

        /// <inheritdoc />
        NavigableRootKind INavigableTreeRoot.RootKind => NavigableRootKind.Composition;

        /// <inheritdoc />
        void INavigableTreeRoot.RecalculateDeepStructureDistances() => RecalculateDeepStructureDistances();

        #endregion
    }
}
