using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Zylafaun.Models
{
    /// <summary>
    /// Represents a single measure in a composition.
    /// Contains an array of ChannelBars, one for each channel.
    /// Part of the hierarchical composition structure: Composition > Measure > ChannelBar
    /// </summary>
    public class Measure : INotifyPropertyChanged
    {
        #region Private Fields

        private string _measureId;
        private int _measureNumber;
        private ulong _startTime;
        private ulong _duration;
        private ChannelBar[] _channelBars;
        private string? _meterId; // optional persisted id to palette entry
        private Composition? _composition;

        #endregion

        #region Public Properties

        /// <summary>
        /// Unique identifier for this measure
        /// </summary>
        public string MeasureId
        {
            get => _measureId;
            set => SetProperty(ref _measureId, value);
        }

        /// <summary>
        /// Measure number (1-based)
        /// </summary>
        public int MeasureNumber
        {
            get => _measureNumber;
            set => SetProperty(ref _measureNumber, Math.Max(1, value));
        }

        /// <summary>
        /// Start time of this measure in chronons (absolute metric position in composition)
        /// </summary>
        public ulong StartTime
        {
            get => _startTime;
            set
            {
                if (SetProperty(ref _startTime, value))
                {
                    OnPropertyChanged(nameof(EndTime));
                }
            }
        }

        /// <summary>
        /// Duration of this measure in chronons (metric length)
        /// </summary>
        public ulong Duration
        {
            get => _duration;
            set
            {
                var v = value == 0 ? 1UL : value;
                if (SetProperty(ref _duration, v))
                {
                    OnPropertyChanged(nameof(EndTime));
                }
            }
        }

        /// <summary>
        /// End time of this measure in chronons (absolute metric position, exclusive boundary)
        /// </summary>
        public ulong EndTime => StartTime + Duration;

        /// <summary>
        /// Array of channel bars, indexed by channel index
        /// </summary>
        public ChannelBar[] ChannelBars
        {
            get => _channelBars;
            private set => SetProperty(ref _channelBars, value);
        }

        /// <summary>
        /// Number of channels in this measure
        /// </summary>
        public int ChannelCount => _channelBars.Length;

        /// <summary>
        /// The meter (time signature + beat map) that defines this measure.
        /// Looked up from parent composition's meter dictionary using MeterId.
        /// Returns null if no composition reference or meter not found.
        /// <para>This is the STORED meter. To ask which time signature governs a bar, go
        /// through <see cref="MeterLookup"/> (D549): for one channel, or for all channels
        /// together — the seam a channel's own meter (ISS-257, polymetric composition)
        /// will stand behind.</para>
        /// </summary>
        public ZyMeter? Meter
        {
            get
            {
                if (string.IsNullOrWhiteSpace(_meterId))
                    return null;
                // D475: a measure with no composition — the piano roll's asset workspace —
                // answers with the meter it was made in, while its id still names that
                // meter. Before, it answered null, and the Notation drew a 3/4 asset in 4/4.
                if (_composition == null)
                    return _ownMeter != null && _ownMeter.Id == _meterId ? _ownMeter : null;
                _composition.TryGetMeter(_meterId, out var meter);
                return meter;
            }
        }

        /// <summary>The meter this measure was made in, answered by <see cref="Meter"/> while
        /// the measure has no composition to look its meter up in (D475).</summary>
        private ZyMeter? _ownMeter;

        /// <summary>
        /// Puts a measure with no composition in <paramref name="meter"/>: its id and the meter
        /// it answers with (D475; the asset workspace when its meter changes).
        /// </summary>
        internal void SetOwnMeter(ZyMeter meter)
        {
            _ownMeter = meter;
            MeterId = meter?.Id;
        }

        /// <summary>
        /// Id of the composition-level meter this measure uses.
        /// </summary>
        public string? MeterId
        {
            get => _meterId;
            set
            {
                // A bar's meter decides where every later bar starts (Composition.BarStartQuarters).
                if (SetProperty(ref _meterId, value)) _composition?.InvalidateBarStarts();
            }
        }

        /// <summary>
        /// The id of the sketch leaf this bar belongs to (D544: every leaf of the composition's
        /// sketch holds at least one bar of all channels), the leaf's
        /// <see cref="Sketch.FormTimelineMember.Id"/>; null while the composition is undivided,
        /// when every bar belongs to the composition itself. Kept in step with the sketch by
        /// <see cref="Services.Editing.SketchLeafBars"/>.
        /// </summary>
        public string? SketchLeafId { get; set; }

        /// <summary>
        /// Reference to parent composition for meter lookup.
        /// </summary>
        internal Composition? Composition
        {
            get => _composition;
            set
            {
                var old = _composition;
                // The composition looks the bar's meter up: a change of owner can change its length.
                if (SetProperty(ref _composition, value)) { old?.InvalidateBarStarts(); value?.InvalidateBarStarts(); }
            }
        }

        #endregion

        #region Constructors

        /// <summary>
        /// Creates a new measure with the specified number of channels and meter.
        /// </summary>
        public Measure(int measureNumber, int channelCount, ZyMeter meter, Composition? composition = null)
        {
            _measureId = Guid.NewGuid().ToString();
            _measureNumber = measureNumber;
            _startTime = 0;
            _duration = ChrononTime.CHRONONS_PER_WHOLE_NOTE; // default 4/4; caller should recalc via CalculateDuration
            _channelBars = new ChannelBar[channelCount];
            _meterId = meter?.Id;
            _ownMeter = meter;
            _composition = composition;
        }

        /// <summary>
        /// Legacy ctor: creates a measure with a new default meter built from numeric signature.
        /// </summary>
        public Measure(int measureNumber, int channelCount, int beatsPerMeasure = 4, int beatUnit = 4, Composition? composition = null)
            : this(measureNumber, channelCount, new ZyMeter(new TimeSignature(beatsPerMeasure, beatUnit)), composition)
        {
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Gets a channel bar by channel index
        /// </summary>
        public ChannelBar? GetChannelBar(int channelIndex)
        {
            if (channelIndex < 0 || channelIndex >= _channelBars.Length)
                return null;

            return _channelBars[channelIndex];
        }

        /// <summary>
        /// Sets a channel bar at the specified index
        /// </summary>
        public void SetChannelBar(int channelIndex, ChannelBar channelBar)
        {
            if (channelIndex < 0 || channelIndex >= _channelBars.Length)
                throw new ArgumentOutOfRangeException(nameof(channelIndex));

            if (channelBar.ChannelIndex != channelIndex)
                throw new ArgumentException($"ChannelBar index {channelBar.ChannelIndex} does not match target index {channelIndex}");

            channelBar.MeasureNumber = MeasureNumber;
            channelBar.OwningMeasure = this;
            _channelBars[channelIndex] = channelBar;
            OnPropertyChanged(nameof(ChannelBars));
        }

        /// <summary>
        /// Initializes a channel bar at the specified index.
        /// <para>A newly created SURFACE bar is filled with one artifact spanning the whole
        /// measure (ruling D265, 2026-08-29): a channel has no empty spaces, so the bar is
        /// occupied from the moment it exists and the piano roll and score draw something
        /// for every chronon of it. Notes, rests and chords placed later carve that artifact
        /// by the ordinary temporal-exclusivity rule. Deep-structure, tempo and annotation
        /// bars hold durationless markers and are left empty.</para>
        /// </summary>
        public ChannelBar InitializeChannelBar(int channelIndex, ChannelMetadata metadata)
        {
            if (channelIndex < 0 || channelIndex >= _channelBars.Length)
                throw new ArgumentOutOfRangeException(nameof(channelIndex));

            var channelBar = ChannelBarFactory.CreateChannelBar(metadata, MeasureNumber);
            channelBar.OwningMeasure = this;
            _channelBars[channelIndex] = channelBar;

            if (metadata.IsSurface)
                ChannelBarFactory.FillEmptyBarWithArtifact(channelBar, StartTime, Duration, _composition);

            OnPropertyChanged(nameof(ChannelBars));
            return channelBar;
        }

        /// <summary>
        /// Gets all events in this measure across all channels
        /// </summary>
        public IEnumerable<ChannelEvent> GetAllEvents()
        {
            return _channelBars
                .Where(bar => bar != null)
                .SelectMany(bar => bar.Events);
        }

        /// <summary>
        /// Gets all events in a specific time range across all channels
        /// </summary>
        public IEnumerable<ChannelEvent> GetEventsInRange(ulong startTime, ulong endTime)
        {
            return _channelBars
                .Where(bar => bar != null)
                .SelectMany(bar => bar.GetEventsInRange(startTime, endTime));
        }

        /// <summary>
        /// Calculates the duration based on meter's time signature using chronon math.
        /// The ticksPerQuarterNote parameter is retained for API compatibility but is no longer used;
        /// all measure durations are now computed directly in chronons.
        /// </summary>
        public void CalculateDuration(int ticksPerQuarterNote)
        {
            var sig = Meter?.Signature ?? new TimeSignature(4, 4);
            int numerator = Math.Max(1, sig.BeatsPerMeasure);
            int denominator = Math.Max(1, sig.BeatUnit);
            Duration = (ChrononTime.CHRONONS_PER_WHOLE_NOTE * (ulong)numerator) / (ulong)denominator;
        }

        /// <summary>
        /// Resizes the channel bars array (adds or removes channels)
        /// </summary>
        public void ResizeChannels(int newChannelCount)
        {
            if (newChannelCount == _channelBars.Length)
                return;

            var newArray = new ChannelBar[newChannelCount];
            int copyCount = Math.Min(_channelBars.Length, newChannelCount);
            Array.Copy(_channelBars, newArray, copyCount);

            _channelBars = newArray;
            OnPropertyChanged(nameof(ChannelBars));
            OnPropertyChanged(nameof(ChannelCount));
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
            var sig = Meter?.Signature ?? new TimeSignature(4, 4);
            return $"Measure {MeasureNumber} ({sig.BeatsPerMeasure}/{sig.BeatUnit}): {ChannelCount} channels";
        }

        #endregion
    }
}