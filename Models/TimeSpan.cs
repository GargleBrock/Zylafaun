using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Zylafaun.Models
{
    /// <summary>
    /// Represents a span of time in a composition, defined by beginning and ending placemarkers.
    /// Used to pass chunks of music for processing, playback, or analysis.
    /// </summary>
    public class TimeSpan : INotifyPropertyChanged
    {
        #region Private Fields

        private string _spanId;
        private ulong _startTick;
        private ulong _endTick;
        private int _startMeasure;
        private int _endMeasure;
        private string? _name;
        private Composition? _composition;

        #endregion

        #region Public Properties

        /// <summary>
        /// Unique identifier for this span
        /// </summary>
        public string SpanId
        {
            get => _spanId;
            set => SetProperty(ref _spanId, value);
        }

        /// <summary>
        /// Name or label for this span (optional)
        /// </summary>
        public string? Name
        {
            get => _name;
            set => SetProperty(ref _name, value);
        }

        /// <summary>
        /// Start position in ticks (absolute time)
        /// </summary>
        public ulong StartTick
        {
            get => _startTick;
            set
            {
                if (SetProperty(ref _startTick, value))
                {
                    OnPropertyChanged(nameof(DurationTicks));
                }
            }
        }

        /// <summary>
        /// End position in ticks (absolute time)
        /// </summary>
        public ulong EndTick
        {
            get => _endTick;
            set
            {
                var v = value < _startTick ? _startTick : value;
                if (SetProperty(ref _endTick, v))
                {
                    OnPropertyChanged(nameof(DurationTicks));
                }
            }
        }

        /// <summary>
        /// Starting measure number (1-based)
        /// </summary>
        public int StartMeasure
        {
            get => _startMeasure;
            set => SetProperty(ref _startMeasure, Math.Max(1, value));
        }

        /// <summary>
        /// Ending measure number (1-based, inclusive)
        /// </summary>
        public int EndMeasure
        {
            get => _endMeasure;
            set => SetProperty(ref _endMeasure, Math.Max(_startMeasure, value));
        }

        /// <summary>
        /// Duration of this span in ticks
        /// </summary>
        public ulong DurationTicks => EndTick - StartTick;

        /// <summary>
        /// Reference to the composition this span belongs to
        /// </summary>
        public Composition? Composition
        {
            get => _composition;
            set => SetProperty(ref _composition, value);
        }

        #endregion

        #region Constructors

        /// <summary>
        /// Creates a new span with tick-based placemarkers
        /// </summary>
        public TimeSpan(long startTick, long endTick, string? name = null)
        {
            _spanId = Guid.NewGuid().ToString();
            _startTick = startTick <= 0 ? 0UL : (ulong)startTick;
            var e = endTick <= 0 ? 0UL : (ulong)endTick;
            _endTick = e < _startTick ? _startTick : e;
            _startMeasure = 1;
            _endMeasure = 1;
            _name = name;
            _composition = null;
        }

        /// <summary>
        /// Creates a new span with measure-based placemarkers
        /// </summary>
        public TimeSpan(int startMeasure, int endMeasure, Composition composition, string? name = null)
        {
            _spanId = Guid.NewGuid().ToString();
            _startMeasure = Math.Max(1, startMeasure);
            _endMeasure = Math.Max(_startMeasure, endMeasure);
            _composition = composition;
            _name = name;

            // Calculate tick positions from measures
            var startMeas = composition.GetMeasure(_startMeasure);
            var endMeas = composition.GetMeasure(_endMeasure);
            
            _startTick = startMeas?.StartTime ?? 0;
            _endTick = endMeas?.EndTime ?? 0;
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Checks if a tick position is within this span
        /// </summary>
        public bool Contains(ulong tick)
        {
            return tick >= StartTick && tick < EndTick;
        }

        public bool Contains(long tick)
        {
            return Contains(tick <= 0 ? 0UL : (ulong)tick);
        }

        /// <summary>
        /// Checks if a measure number is within this span
        /// </summary>
        public bool ContainsMeasure(int measureNumber)
        {
            return measureNumber >= StartMeasure && measureNumber <= EndMeasure;
        }

        /// <summary>
        /// Gets all events within this span for a specific channel
        /// </summary>
        public IEnumerable<ChannelEvent> GetEventsInSpan(int channelIndex)
        {
            if (Composition == null)
                return Enumerable.Empty<ChannelEvent>();

            return Composition.GetChannelEventsInRange(channelIndex, StartTick, EndTick);
        }

        /// <summary>
        /// Gets all measures that fall within this span
        /// </summary>
        public IEnumerable<Measure> GetMeasuresInSpan()
        {
            if (Composition == null)
                return Enumerable.Empty<Measure>();

            return Composition.Measures
                .Where(m => m.MeasureNumber >= StartMeasure && m.MeasureNumber <= EndMeasure);
        }

        /// <summary>
        /// Updates tick positions based on current measure positions
        /// </summary>
        public void UpdateTicksFromMeasures()
        {
            if (Composition == null)
                return;

            var startMeas = Composition.GetMeasure(StartMeasure);
            var endMeas = Composition.GetMeasure(EndMeasure);

            if (startMeas != null)
                StartTick = startMeas.StartTime;

            if (endMeas != null)
                EndTick = endMeas.EndTime;
        }

        public TimeSpan Clone()
        {
            return new TimeSpan((long)Math.Min(StartTick, (ulong)long.MaxValue), (long)Math.Min(EndTick, (ulong)long.MaxValue), Name)
            {
                StartMeasure = this.StartMeasure,
                EndMeasure = this.EndMeasure,
                Composition = this.Composition
            };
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
            string nameStr = string.IsNullOrEmpty(Name) ? "" : $"{Name}: ";
            return $"{nameStr}Span from tick {StartTick} to {EndTick} (measures {StartMeasure}-{EndMeasure})";
        }

        #endregion
    }
}