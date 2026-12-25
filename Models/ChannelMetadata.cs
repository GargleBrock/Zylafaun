using System.ComponentModel;
using System.Runtime.CompilerServices;
using Zylafaun.Models.Collections;

namespace Zylafaun.Models
{
    /// <summary>
    /// Type of channel (deep structure abstraction vs. surface events)
    /// </summary>
    public enum ChannelKind
    {
        /// <summary>
        /// Deep structure channel - generates surface events through abstraction
        /// </summary>
        DeepStructure,

        /// <summary>
        /// Surface channel with metered definite pitch events (notes, intervals, chords)
        /// </summary>
        MetricPitchSurface,

        /// <summary>
        /// Surface channel with non metered definite pitch events (notes, intervals, chords)
        /// </summary>
        AmetricPitchSurface,

        /// <summary>
        /// Surface channel with indefinite pitch events (e.g., percussion)
        /// </summary>
        MetricIndefPitchSurface,

        /// <summary>
        /// Surface channel with non metric indefinite pitch events (e.g., percussion)
        /// </summary>
        AmetricIndefPitchSurface,

        /// <summary>
        /// Surface channel containing lyric syllables aligned to metric positions
        /// </summary>
        LyricsSurface,

        /// <summary>
        /// Surface channel containing arbitrary textual events
        /// </summary>
        TextSurface,

        /// <summary>
        /// Channel carrying ANNOTATIONS — statements ABOUT the music, each attached to a point or a
        /// stretch of the timeline: which choir sings a section, where the voices synchronize, how
        /// much tension stands at an onset. Its events are <see cref="ChronLine"/>s, placed by hand
        /// or derived from the deep structure; none of them sounds and none is engraved in a score.
        /// Not a pitch surface and not a deep-structure generator channel.
        ///
        /// <para>Named "Metadata" until 2026-08-11, which the user ruled wrong (D139): the word
        /// reads as data about the NOTES — pitch spelling, a note's place in its context — and that
        /// is the D124 role-and-provenance record on <see cref="ZyNote"/>, a different feature
        /// entirely. An annotation is attached to a TIME, never to a note. Files written under the
        /// old name carry the string "Metadata" and are read back onto this member.</para>
        /// </summary>
        Annotation
    }

    /// <summary>
    /// Metadata for a channel, including hierarchical position and deep structure relationships.
    /// Channel indices are NOT in hierarchical order - each channel stores its own level.
    /// </summary>
    public class ChannelMetadata : INotifyPropertyChanged
    {
        #region Private Fields

        private int _channelIndex;
        private string _name;
        private ChannelKind _channelKind;
        private int _hierarchyLevel;
        private int? _scoreOrder;
        private bool _isMuted;
        private bool _isSolo;
        private int _volume;
        private int _pan;
        private bool _isMonophonic = true;
        private VoiceInstrument? _instrument;
        // Use dual immutable collection for fast contains checks and fast enumeration/indexing.
        private readonly DualImmutableCollection<int> _affectedSurfaceChannels;
        private readonly DualImmutableCollection<int> _sourceDeepChannels;
        private Dictionary<string, object> _parameters;

        #endregion

        #region Public Properties

        /// <summary>
        /// Fixed channel index (not necessarily in hierarchical order)
        /// Permanent identifier assigned at channel creation
        /// </summary>
        public int ChannelIndex
        {
            get => _channelIndex;
            set => SetProperty(ref _channelIndex, value);
        }

        /// <summary>
        /// Human-readable channel name
        /// </summary>
        public string Name
        {
            get => _name;
            set => SetProperty(ref _name, value);
        }

        /// <summary>
        /// Kind of channel (deep structure or surface)
        /// </summary>
        public ChannelKind ChannelKind
        {
            get => _channelKind;
            set => SetProperty(ref _channelKind, value);
        }

        /// <summary>
        /// Hierarchical level in the deep structure
        /// 0 = Foundation/Global (tempo, mode, key - affects all channels)
        /// Higher numbers = closer to surface
        /// Maximum value = Surface level (visible events)
        /// CRITICAL: Stored per-channel because channel indices are not in hierarchical order
        /// </summary>
        public int HierarchyLevel
        {
            get => _hierarchyLevel;
            set => SetProperty(ref _hierarchyLevel, Math.Max(0, value));
        }

        /// <summary>
        /// For Surface channels only: Display order in score view
        /// 0 = top voice (e.g., Soprano), higher = lower voice (e.g., Bass)
        /// Null for deep structure channels
        /// Can be reordered by user to change visual display
        /// </summary>
        public int? ScoreOrder
        {
            get => _scoreOrder;
            set => SetProperty(ref _scoreOrder, value.HasValue ? Math.Max(0, value.Value) : null);
        }

        /// <summary>
        /// Whether this channel is muted
        /// </summary>
        public bool IsMuted
        {
            get => _isMuted;
            set => SetProperty(ref _isMuted, value);
        }

        /// <summary>
        /// Whether this channel is soloed
        /// </summary>
        public bool IsSolo
        {
            get => _isSolo;
            set => SetProperty(ref _isSolo, value);
        }

        /// <summary>
        /// Volume (0-127, MIDI-compatible)
        /// </summary>
        public int Volume
        {
            get => _volume;
            set => SetProperty(ref _volume, Math.Clamp(value, 0, 127));
        }

        /// <summary>
        /// Pan (0-127, 64=center, MIDI-compatible)
        /// </summary>
        public int Pan
        {
            get => _pan;
            set => SetProperty(ref _pan, Math.Clamp(value, 0, 127));
        }

        /// <summary>
        /// Whether this channel is constrained to a single monophonic line. When true,
        /// growing a note via the editor consumes adjacent events; when false, the
        /// channel allows overlapping events (chords, polyphony) and grow operations
        /// do not displace neighboring events. Defaults to true.
        /// </summary>
        public bool IsMonophonic
        {
            get => _isMonophonic;
            set => SetProperty(ref _isMonophonic, value);
        }

        /// <summary>
        /// The instrument this voice is written for — its name and the key it is in (D412) —
        /// or null when none has been given. Kept apart from <see cref="Name"/>, the voice's
        /// own name. Set through <see cref="Composition.SetChannelInstrument"/>.
        /// </summary>
        public VoiceInstrument? Instrument
        {
            get => _instrument;
            set => SetProperty(ref _instrument, value);
        }

        /// <summary>
        /// The MIDI message chosen for this channel's aftertouch in this piece, and the highest
        /// mod wheel value (D281 tenth amendment); null until one is chosen. The channel then
        /// has the setting of its MIDI number on this computer (fifteenth amendment): read the
        /// setting in force from <see cref="Services.Midi.MidiInstrumentSettings.AftertouchInForce"/>.
        /// Set through <see cref="Composition.SetChannelAftertouch"/>.
        /// </summary>
        public ChannelAftertouch? Aftertouch
        {
            get => _aftertouch;
            set => SetProperty(ref _aftertouch, value);
        }
        private ChannelAftertouch? _aftertouch;

        /// <summary>The highest value of MIDI's Expression, controller 11: full loudness.</summary>
        public const int FullExpression = 127;

        /// <summary>
        /// The Expression, controller 11, this channel's instrument is sent over MIDI out when
        /// playback starts, and that an exported MIDI file holds at the start of the channel's
        /// track (D281 thirteenth amendment): 1 to 127, <see cref="FullExpression"/> until the
        /// user sets otherwise. With an instrument whose tone follows the mod wheel, it sets
        /// the loudness alone. Set through <see cref="Composition.SetChannelExpression"/>.
        /// </summary>
        public int Expression
        {
            get => _expression;
            set => SetProperty(ref _expression, System.Math.Clamp(value, 1, FullExpression));
        }
        private int _expression = FullExpression;

        /// <summary>
        /// The voice's mod wheel curve, or null when it has none (D281 fourteenth amendment, his
        /// "go with 3D" and "5a."): a curve drawn in a lane of its own under the piano roll,
        /// sent over MIDI out as the mod wheel, controller 1, and written in an exported MIDI
        /// file. Heights 0 to 1 are wheel values 0 to 127. Held by the voice's own channel and
        /// saved with its other settings, so it cannot come loose from its voice. While the
        /// voice has one, its notes do not move the mod wheel. Set through
        /// <see cref="Composition.SetChannelModWheelCurve"/>.
        /// </summary>
        public Curves.PiecewiseCurve? ModWheelCurve
        {
            get => _modWheelCurve;
            set => SetProperty(ref _modWheelCurve, value);
        }
        private Curves.PiecewiseCurve? _modWheelCurve;

        /// <summary>
        /// The staff this channel's notes are drawn on, one for its whole length (D414 sixth
        /// amendment: a channel holds one staff type and accepts every idiom that uses it). Only
        /// the five-line staff exists so far; a file saved before D414 opens on it.
        /// </summary>
        public Theory.StaffType StaffType
        {
            get => _staffType;
            set => SetProperty(ref _staffType, value);
        }
        private Theory.StaffType _staffType = Theory.FiveLineStaff.Instance;

        /// <summary>
        /// For Deep Structure channels: List of surface channel indices this channel affects
        /// Represents splits/branches in the hierarchy
        /// Example: A phrase-level channel might affect [0, 1] (Soprano, Alto) but not [2, 3] (Tenor, Bass)
        /// </summary>
        public IReadOnlyList<int> AffectedSurfaceChannels => _affectedSurfaceChannels.AsArray();

        /// <summary>
        /// For Surface channels: List of deep structure channel indices that generate this channel
        /// Traces the generative path from foundation to surface
        /// </summary>
        public IReadOnlyList<int> SourceDeepChannels => _sourceDeepChannels.AsArray();

        /// <summary>
        /// Channel-specific parameters (flexible storage for level-specific data)
        /// Examples:
        /// - Foundation (level 0): {"Tempo": 120, "Mode": "Dorian", "KeySignature": "Dm"}
        /// - Structural: {"SectionType": "Verse", "MeasureLength": 16}
        /// - Phrase: {"CadenceType": "Authentic", "TonalCenter": "G"}
        /// - Surface: {"Instrument": "Piano", "Clef": "Treble"}
        /// </summary>
        public Dictionary<string, object> Parameters
        {
            get => _parameters;
            set => SetProperty(ref _parameters, value);
        }

        /// <summary>
        /// Convenience: Is this the foundation (level 0) channel?
        /// </summary>
        public bool IsFoundation => HierarchyLevel == 0;

        /// <summary>
        /// Convenience: Is this a surface channel? (The annotation channel is neither surface nor
        /// deep structure — it annotates the timeline rather than sounding or generating.)
        /// </summary>
        public bool IsSurface => _channelKind != ChannelKind.DeepStructure && _channelKind != ChannelKind.Annotation;

        #endregion

        #region Constructors

        /// <summary>
        /// Creates metadata for a surface channel
        /// </summary>
        /// <param name="channelIndex">Fixed channel identifier</param>
        /// <param name="name">Channel name</param>
        /// <param name="scoreOrder">Display order in score (0=top voice)</param>
        /// <param name="maxHierarchyLevel">The maximum hierarchy level (surface level)</param>
        public ChannelMetadata(int channelIndex, string name, int scoreOrder, int maxHierarchyLevel)
        {
            _channelIndex = channelIndex;
            _name = name;
            _channelKind = ChannelKind.MetricPitchSurface; // default surface kind
            _hierarchyLevel = maxHierarchyLevel;
            _scoreOrder = scoreOrder;
            _isMuted = false;
            _isSolo = false;
            _volume = 100;
            _pan = 64;
            _affectedSurfaceChannels = new DualImmutableCollection<int>();
            _sourceDeepChannels = new DualImmutableCollection<int>();
            _parameters = new Dictionary<string, object>();
        }

        /// <summary>
        /// Creates metadata for a deep structure channel
        /// </summary>
        /// <param name="channelIndex">Fixed channel identifier</param>
        /// <param name="name">Channel name</param>
        /// <param name="hierarchyLevel">Level in hierarchy (0=foundation, higher=closer to surface)</param>
        public ChannelMetadata(int channelIndex, string name, int hierarchyLevel)
        {
            _channelIndex = channelIndex;
            _name = name;
            _channelKind = ChannelKind.DeepStructure;
            _hierarchyLevel = Math.Max(0, hierarchyLevel);
            _scoreOrder = null;
            _isMuted = false;
            _isSolo = false;
            _volume = 100;
            _pan = 64;
            _affectedSurfaceChannels = new DualImmutableCollection<int>();
            _sourceDeepChannels = new DualImmutableCollection<int>();
            _parameters = new Dictionary<string, object>();
        }

        /// <summary>
        /// Legacy constructor for backward compatibility (creates surface channel)
        /// </summary>
        ///
        [Obsolete("Use new constructors with hierarchy level")]
        public ChannelMetadata(int channelIndex, string name, ChannelEventMidi channelType)
        {
            _channelIndex = channelIndex;
            _name = name;
            _channelKind = ChannelKind.MetricPitchSurface; // legacy default
            _hierarchyLevel = 99; // Assume surface level
            _scoreOrder = channelIndex; // Default to channel index order
            _isMuted = false;
            _isSolo = false;
            _volume = 100;
            _pan = 64;
            _affectedSurfaceChannels = new DualImmutableCollection<int>();
            _sourceDeepChannels = new DualImmutableCollection<int>();
            _parameters = new Dictionary<string, object>();
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Adds a surface channel to the affected list (for deep structure channels)
        /// </summary>
        public void AddAffectedSurfaceChannel(int surfaceChannelIndex)
        {
            if (_affectedSurfaceChannels.Add(surfaceChannelIndex))
            {
                OnPropertyChanged(nameof(AffectedSurfaceChannels));
            }
        }

        /// <summary>
        /// Removes a surface channel from the affected list
        /// </summary>
        public void RemoveAffectedSurfaceChannel(int surfaceChannelIndex)
        {
            if (_affectedSurfaceChannels.Remove(surfaceChannelIndex))
            {
                OnPropertyChanged(nameof(AffectedSurfaceChannels));
            }
        }

        /// <summary>
        /// Adds a deep channel to the source list (for surface channels)
        /// </summary>
        public void AddSourceDeepChannel(int deepChannelIndex)
        {
            if (_sourceDeepChannels.Add(deepChannelIndex))
            {
                OnPropertyChanged(nameof(SourceDeepChannels));
            }
        }

        /// <summary>
        /// Removes a deep channel from the source list
        /// </summary>
        public void RemoveSourceDeepChannel(int deepChannelIndex)
        {
            if (_sourceDeepChannels.Remove(deepChannelIndex))
            {
                OnPropertyChanged(nameof(SourceDeepChannels));
            }
        }

        /// <summary>
        /// Sets a channel-specific parameter
        /// </summary>
        public void SetParameter(string key, object value)
        {
            _parameters[key] = value;
            OnPropertyChanged(nameof(Parameters));
        }

        /// <summary>
        /// Gets a channel-specific parameter with type safety
        /// </summary>
        public T? GetParameter<T>(string key)
        {
            if (_parameters.TryGetValue(key, out var value) && value is T typedValue)
            {
                return typedValue;
            }
            return default;
        }

        /// <summary>
        /// Checks if a parameter exists
        /// </summary>
        public bool HasParameter(string key)
        {
            return _parameters.ContainsKey(key);
        }

        /// <summary>
        /// Removes a parameter
        /// </summary>
        public bool RemoveParameter(string key)
        {
            bool removed = _parameters.Remove(key);
            if (removed)
            {
                OnPropertyChanged(nameof(Parameters));
            }
            return removed;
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
            string kindStr = ChannelKind == ChannelKind.DeepStructure
                ? "DeepStructure"
                : ChannelKind.ToString() + (ScoreOrder.HasValue ? $" (Score: {ScoreOrder})" : string.Empty);
            return $"Channel {ChannelIndex}: {Name} ({kindStr}, Level: {HierarchyLevel})";
        }

        #endregion
    }
}