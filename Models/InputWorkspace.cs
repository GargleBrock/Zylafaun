using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Zylafaun.Models
{
    /// <summary>
    /// The measures an asset stands in while it is made or edited in the piano roll: eight for a
    /// new one, as many as it has for one that is opened, and more as they are added.
    /// This workspace is standalone and does NOT require a composition to be loaded.
    /// </summary>
    public class InputWorkspace : INotifyPropertyChanged
    {
        private readonly ObservableCollection<Measure> _measures;
        private readonly int _channelCount = 16; // Standard MIDI channel count
        private readonly int _defaultChannel = 0; // Foundation channel
        private ZyMeter _meter;
        private int _ticksPerQuarterNote = 480; // Standard MIDI PPQ
        private string _name = string.Empty;
        private bool _isMonophonic = true; // Asset workspaces (melodies, root progressions) default to monophonic.

        // (The per-workspace velocity envelope that lived here was retired by
        // ruling D104, 2026-08-05: velocity is note data — the lane reads and
        // writes the workspace's notes directly.)

        public InputWorkspace(int measureCount = 8, int? ticksPerQuarterNote = null, ZyMeter? meter = null)
        {
            // No upper limit (ISS-283): it stood at 128, and an asset longer than that lost its
            // further measures when it was opened and saved.
            _measures = new ObservableCollection<Measure>();
            
            // Use provided values or defaults
            _ticksPerQuarterNote = ticksPerQuarterNote ?? 480;
            _meter = meter ?? new ZyMeter(new TimeSignature(4, 4));
            
            InitializeMeasures(Math.Max(1, measureCount));
        }

        #region Properties

        /// <summary>
        /// Number of measures in the workspace as it stands, those added since it was made included.
        /// </summary>
        public int MeasureCount => _measures.Count;

        /// <summary>
        /// The measures in this workspace.
        /// </summary>
        public ObservableCollection<Measure> Measures => _measures;

        /// <summary>
        /// Number of channels in the workspace (16 for MIDI).
        /// </summary>
        public int ChannelCount => _channelCount;

        /// <summary>
        /// Ticks per quarter note (PPQ) for MIDI timing.
        /// </summary>
        public int TicksPerQuarterNote
        {
            get => _ticksPerQuarterNote;
            set
            {
                if (_ticksPerQuarterNote != value && value > 0)
                {
                    _ticksPerQuarterNote = value;
                    OnPropertyChanged();
                }
            }
        }

        /// <summary>
        /// Meter for all measures in the workspace.
        /// </summary>
        public ZyMeter Meter
        {
            get => _meter;
            set
            {
                if (_meter != value)
                {
                    _meter = value;
                    OnPropertyChanged();
                    RecalculateMeasureDurations();
                }
            }
        }

        /// <summary>
        /// Default channel for note input (Foundation = 0).
        /// </summary>
        public int DefaultChannel => _defaultChannel;

        /// <summary>
        /// Whether this workspace is monophonic (one sounding event per channel at any time).
        /// Asset workspaces default to monophonic; this drives drag-to-move overlap policy
        /// in the editor (Write / Shift Right prompt). Set to false for polyphonic assets
        /// such as chord beds.
        /// </summary>
        public bool IsMonophonic
        {
            get => _isMonophonic;
            set
            {
                if (_isMonophonic != value)
                {
                    _isMonophonic = value;
                    OnPropertyChanged();
                }
            }
        }

        /// <summary>
        /// D520 fifth amendment (his words 2026-11-18, "I'm doing this in assets and not a
        /// composition, but it should work either way"): the record of the asset's voice, on
        /// the default channel. It keeps what a composition keeps on a voice's channel record
        /// and an asset saves with itself: the voice's velocity range scale
        /// (<see cref="Services.Editing.VelocityRangeScale"/>). A new workspace starts with an
        /// empty record.
        /// </summary>
        public ChannelMetadata VoiceRecord { get; } = new ChannelMetadata(0, "Voice 1", scoreOrder: 0, maxHierarchyLevel: 1);

        /// <summary>
        /// Gives the workspace back a list of measures it held before — the same objects — so
        /// the undo of an edit that added bars at the end (a push past the last bar) takes them
        /// away again, and its redo puts them back.
        /// </summary>
        public void RestoreMeasureList(IReadOnlyList<Measure> measures)
        {
            if (measures == null || measures.Count == 0) return;
            if (_measures.Count == measures.Count && _measures.SequenceEqual(measures)) return;
            _measures.Clear();
            foreach (var measure in measures) _measures.Add(measure);
            for (int i = 0; i < _measures.Count; i++) _measures[i].MeasureNumber = i + 1;
            OnPropertyChanged(nameof(TotalDurationChronons));
        }

        /// <summary>
        /// Appends a single new measure (with the workspace's standard channel-bar set)
        /// to the end of the workspace. Used by the editor when shifting events past the
        /// current end-of-workspace so they have somewhere to land.
        /// Returns the newly added measure.
        /// </summary>
        public Measure AppendMeasure()
        {
            ulong measureDuration = CalculateMeasureDuration(_meter);
            ulong startTime = TotalDurationChronons;
            int newNumber = _measures.Count + 1;

            var measure = new Measure(
                measureNumber: newNumber,
                channelCount: _channelCount,
                meter: _meter)
            {
                MeasureId = $"InputWorkspace_M{newNumber}",
                StartTime = startTime,
                Duration = measureDuration
            };

            for (int ch = 0; ch < _channelCount; ch++)
            {
                var channelBar = new ChannelBar_Voice(ch, measure.MeasureNumber);
                measure.SetChannelBar(ch, channelBar);
            }

            _measures.Add(measure);
            if (_restFilledChannel is int filled)
                FillBarWithRest(measure, filled);
            OnPropertyChanged(nameof(TotalDurationChronons));
            return measure;
        }

        /// <summary>
        /// Inserts a new empty measure at <paramref name="index"/> (0-based) — the Add bars
        /// window in Asset mode (D471 first amendment, his report 2026-11-09). The workspace
        /// has one meter, so <paramref name="meterOf"/> is accepted for symmetry with
        /// <see cref="Composition.InsertMeasureLike"/> and the new bar stands in the
        /// workspace's meter. The bars after it are renumbered and move later, their events
        /// with them (an event's absolute time is its bar's start plus its place in the bar);
        /// the new bar is rest-filled when the workspace's channel is. Returns the new measure.
        /// </summary>
        public Measure InsertMeasureLike(int index, Measure? meterOf = null)
        {
            index = Math.Clamp(index, 0, _measures.Count);
            var measure = new Measure(
                measureNumber: index + 1,
                channelCount: _channelCount,
                meter: _meter)
            {
                MeasureId = $"InputWorkspace_M{Guid.NewGuid():N}",
                StartTime = 0,
                Duration = CalculateMeasureDuration(_meter)
            };
            for (int ch = 0; ch < _channelCount; ch++)
                measure.SetChannelBar(ch, new ChannelBar_Voice(ch, measure.MeasureNumber));

            _measures.Insert(index, measure);
            for (int i = 0; i < _measures.Count; i++) _measures[i].MeasureNumber = i + 1;
            RecalculateMeasureDurations();
            // A workspace event keeps its own absolute time (no composition to derive it
            // from), so every event after the new bar is moved later with its bar.
            foreach (var m in _measures)
            {
                foreach (var bar in m.ChannelBars)
                {
                    if (bar == null) continue;
                    bar.MeasureNumber = m.MeasureNumber;
                    foreach (var evt in bar.Events)
                    {
                        evt.MeasureNumber = m.MeasureNumber;
                        evt.AbsoluteStartTime = m.StartTime + evt.StartTime;
                    }
                }
            }
            if (_restFilledChannel is int filled)
                FillBarWithRest(measure, filled);
            return measure;
        }

        /// <summary>
        /// Fills every EMPTY bar of <paramref name="channel"/> with one rest the length
        /// of the bar, and remembers the channel so a measure appended later is filled
        /// the same way (his order 2026-10-13: the channel created for a new asset "should
        /// be initialized with rests filling all the measures created for it" — there
        /// must be an event filling every duration). Called for a BLANK workspace only:
        /// a workspace about to receive a loaded asset is left empty, because that load
        /// resizes the measures and places its events without carving what lies under
        /// them. The rest goes in through <see cref="ChannelBar.AddEvent"/>, so a note
        /// placed later carves it and leaves rest on either side of itself.
        /// </summary>
        public void FillChannelWithRests(int channel)
        {
            if (channel < 0 || channel >= _channelCount) return;
            _restFilledChannel = channel;
            foreach (var measure in _measures)
                FillBarWithRest(measure, channel);
        }

        private int? _restFilledChannel;

        private static void FillBarWithRest(Measure measure, int channel)
        {
            var bar = measure.GetChannelBar(channel);
            if (bar is not ChannelBar_Voice || bar.EventCount > 0 || measure.Duration == 0) return;

            var rest = new ZyRest(0UL, measure.Duration, channel, EventSourceKind.Generated) // D141 seventh amendment: filler, not set by the user
            {
                AbsoluteStartTime = measure.StartTime,
                MeasureNumber = measure.MeasureNumber
            };
            bar.AddEvent(rest);
        }

        /// <summary>
        /// User-assigned name of the asset being created in this workspace.
        /// </summary>
        public string Name
        {
            get => _name;
            set
            {
                if (_name != value)
                {
                    _name = value ?? string.Empty;
                    OnPropertyChanged();
                }
            }
        }

        /// <summary>
        /// Total duration of the workspace in chronons.
        /// </summary>
        public ulong TotalDurationChronons
        {
            get
            {
                if (_measures.Count == 0) return 0;
                var lastMeasure = _measures[^1];
                return lastMeasure.StartTime + lastMeasure.Duration;
            }
        }

        #endregion

        #region Initialization

        private void InitializeMeasures(int measureCount)
        {
            _measures.Clear();

            ulong currentStartTime = 0;
            ulong measureDuration = CalculateMeasureDuration(_meter);

            for (int i = 0; i < measureCount; i++)
            {
                var measure = new Measure(
                    measureNumber: i + 1,
                    channelCount: _channelCount,
                    meter: _meter
                )
                {
                    MeasureId = $"InputWorkspace_M{i + 1}",
                    StartTime = currentStartTime,
                    Duration = measureDuration
                };

                // Initialize channel bars for all channels.
                //
                // These bars are deliberately NOT pre-filled here the way a composition's
                // surface bars are (D265); a BLANK workspace has its channel filled
                // with rests afterwards by FillChannelWithRests. The asset workspace composes
                // into channel 0 only, its measures are resized after construction by
                // LoadMelodyAsset, and that load places its events with AddEventDirect —
                // which does not carve an existing artifact. Filling here would leave a
                // whole-bar artifact lying under every loaded note and would draw the
                // fifteen unused lanes as artifact hatching.
                for (int ch = 0; ch < _channelCount; ch++)
                {
                    var channelBar = new ChannelBar_Voice(ch, measure.MeasureNumber);
                    measure.SetChannelBar(ch, channelBar);
                }

                _measures.Add(measure);
                currentStartTime += measureDuration;
            }
        }

        private ulong CalculateMeasureDuration(ZyMeter meter)
        {
            ulong wholeNoteChronons = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
            return (wholeNoteChronons * (ulong)meter.Signature.Numerator) / (ulong)meter.Signature.Denominator;
        }

        private void RecalculateMeasureDurations()
        {
            ulong currentStartTime = 0;
            ulong measureDuration = CalculateMeasureDuration(_meter);

            foreach (var measure in _measures)
            {
                measure.StartTime = currentStartTime;
                measure.Duration = measureDuration;
                measure.SetOwnMeter(_meter);   // D475: the Notation reads it
                currentStartTime += measureDuration;

                // A bar still holding only its initial rest follows the new bar length.
                if (_restFilledChannel is int filled
                    && measure.GetChannelBar(filled) is { EventCount: 1 } bar
                    && bar.Events.FirstOrDefault() is ZyRest { StartTime: 0 } rest)
                {
                    rest.MetricChronons = measureDuration;
                    rest.AbsoluteStartTime = measure.StartTime;
                }
            }

            OnPropertyChanged(nameof(TotalDurationChronons));
        }

        #endregion

        #region Note Management

        /// <summary>
        /// Adds a note to the workspace at the specified chronon position and pitch.
        /// </summary>
        /// <param name="startChronons">Start position in chronons (relative to workspace start)</param>
        /// <param name="midiPitch">MIDI pitch (21-108 for standard piano)</param>
        /// <param name="duration">Note duration</param>
        /// <param name="velocity">MIDI velocity (1-127)</param>
        /// <param name="channel">Channel index (default: Foundation = 0)</param>
        /// <returns>The created note, or null if position is invalid</returns>
        public ZyNote? AddNote(ulong startChronons, int midiPitch, MetricLength duration, int velocity = 80, int? channel = null)
        {
            // Delegate to the document-agnostic placer so the asset path and the composition path share
            // one implementation (overlap resolution, measure mapping, stamping). See NotePlacement.
            return NotePlacement.PlaceNote(
                _measures, _channelCount, startChronons, midiPitch, duration, velocity, channel ?? _defaultChannel);
        }

        // Back-compat overload
        public ZyNote? AddNote(long startChronons, int midiPitch, MetricLength duration, int velocity = 80, int? channel = null)
            => AddNote(startChronons <= 0 ? 0UL : (ulong)startChronons, midiPitch, duration, velocity, channel);

        /// <summary>
        /// Places a context/meta marker into a voice channel at an absolute workspace chronon.
        /// Mirrors <see cref="AddNote(ulong,int,MetricLength,int,int?)"/>'s positional mapping: finds the
        /// containing measure, stamps the marker's measure-relative <see cref="ChannelEvent.StartTime"/>,
        /// its <see cref="ChannelEvent.AbsoluteStartTime"/>, and <see cref="ChannelEvent.MeasureNumber"/>,
        /// then stores it inline in that measure's channel bar. Unlike a note it does not resolve overlaps
        /// — a marker coexists with the notes it annotates (<see cref="ChannelBar_Voice.AddEvent"/> routes
        /// markers past the note/rest guards). Point markers and span endpoints are both durationless, so
        /// the same path serves both. Returns the placed marker, or null if the chronon falls in no
        /// measure or the channel is out of range.
        /// </summary>
        public ChronLine? AddMarker(ulong startChronons, ChronLine marker, int channel)
        {
            if (channel < 0 || channel >= _channelCount) return null;
            // Delegate to the document-agnostic placer; the workspace is just one of the two surfaces
            // (Composition is the other) that hold voice channels over a measure list.
            return MarkerPlacement.PlaceMarker(_measures, startChronons, marker, channel);
        }

        /// <summary>
        /// Removes a note from the workspace and fills its time span with a ZyArtifact
        /// so that no empty space remains in the measure.
        /// </summary>
        public bool RemoveNote(ZyNote note)
        {
            foreach (var measure in _measures)
            {
                var channelBar = measure.GetChannelBar(note.Channel);
                if (channelBar.RemoveEvent(note))
                {
                    if (note.MetricChronons.HasValue && note.MetricChronons.Value > 0)
                    {
                        var artifact = new ZyArtifact(note.StartTime, note.MetricChronons.Value, note.Channel)
                        {
                            AbsoluteStartTime = note.AbsoluteStartTime,
                            MeasureNumber = note.MeasureNumber
                        };
                        channelBar.AddEvent(artifact);
                    }
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Resolves overlaps when a new note is about to be placed.
        /// Voice channels enforce temporal mutual exclusivity regardless of pitch,
        /// so ALL existing events (notes, rests, artifacts) that overlap the new
        /// note's time range are removed, truncated, or shifted.
        /// Computes absolute positions from measure.StartTime + evt.StartTime
        /// rather than relying on the separately-maintained AbsoluteStartTime field.
        /// </summary>
        /// <summary>
        /// Clears all notes from the workspace.
        /// </summary>
        public void ClearAllNotes()
        {
            foreach (var measure in _measures)
            {
                for (int ch = 0; ch < _channelCount; ch++)
                {
                    measure.GetChannelBar(ch).ClearEvents();
                }
            }
        }

        /// <summary>
        /// Gets all notes in the workspace across all channels.
        ///
        /// <para>Notes that are EVENTS IN A BAR only — a chord's contained notes are not
        /// among them. Callers that select, edit or walk neighbors want exactly this;
        /// callers that play, export or measure what SOUNDS want
        /// <see cref="GetSoundingNotes"/> instead (ISS-159: this method fed the workspace
        /// playback path, so a chord committed in the workspace timeline rendered and
        /// moved but played silence).</para>
        /// </summary>
        public IEnumerable<ZyNote> GetAllNotes()
        {
            return _measures
                .SelectMany(m => m.GetAllEvents())
                .OfType<ZyNote>();
        }

        /// <summary>
        /// Every note that SOUNDS in the workspace: the notes in its bars, plus each
        /// chord's contained notes as clones stamped with the chord's own timing
        /// (<see cref="SoundingNoteExpansion"/>). The clones are not events in a bar —
        /// read them, never edit them and never put them into one.
        /// </summary>
        public IEnumerable<ZyNote> GetSoundingNotes()
        {
            return _measures
                .SelectMany(m => m.GetAllEvents())
                .SoundingNotes();
        }

        /// <summary>
        /// Gets all channel events (notes, rests, artifacts) in the workspace across all channels.
        /// </summary>
        public IEnumerable<ChannelEvent> GetAllEvents()
        {
            return _measures.SelectMany(m => m.GetAllEvents());
        }

        /// <summary>
        /// True when the workspace holds anything that sounds: a note or a chord, metric
        /// or a-metric. A blank asset (rests only, D363) holds nothing (ruling D383).
        /// </summary>
        public bool HoldsSoundingEvents()
            => GetAllEvents().Any(e => e is ZyNote or ZyAMNote or ZyChord);

        /// <summary>
        /// A text that changes whenever an event is added, removed, moved, lengthened,
        /// re-pitched or has its velocity changed. Compared with the text taken at the
        /// last save or load to tell whether leaving the asset would lose work (D383).
        /// </summary>
        public string ContentFingerprint()
        {
            var sb = new System.Text.StringBuilder();
            foreach (var e in GetAllEvents())
            {
                sb.Append(e.GetType().Name).Append(':').Append(e.Channel).Append(':')
                  .Append(e.AbsoluteStartTime).Append(':').Append(e.MetricChronons);
                switch (e)
                {
                    case ZyNote n:
                        sb.Append(':').Append(n.MidiNoteNum).Append(':').Append(n.Velocity);
                        // ISS-282: aftertouch and a spelling by hand are the asset's content too; an
                        // edit of these alone left the Save button unlit, so it could not be saved.
                        foreach (var a in n.AftertouchAnchors) sb.Append("~").Append(a.OffsetChronons).Append('=').Append(a.Value);
                        if (n.AftertouchAnchors.Count > 0)
                            foreach (var k in n.GetAftertouchSegmentKinds()) sb.Append("~").Append(k);
                        if (n.IsSpellingManual) sb.Append("~hand:").Append(n.Notated.WithoutLength().Raw);
                        break;
                    case ZyAMNote a: sb.Append(':').Append(a.MidiNoteNum).Append(':').Append(a.Velocity); break;
                    case ZyChord c:
                        foreach (var t in c.Notes) sb.Append(':').Append(t.MidiNoteNum).Append('/').Append(t.Velocity);
                        break;
                }
                sb.Append(';');
            }
            // D520 fifth amendment: the voice's range scale is the asset's content too.
            double rangeScale = Services.Editing.VelocityRangeScale.Of(VoiceRecord);
            if (rangeScale != 0.0)
                sb.Append("range-scale:").Append(rangeScale.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
            return sb.ToString();
        }

        /// <summary>
        /// Gets all notes within a specific chronon range.
        /// </summary>
        public IEnumerable<ZyNote> GetNotesInRange(ulong startChronons, ulong endChronons)
        {
            return GetAllNotes()
                .Where(n => n.AbsoluteStartTime >= startChronons
                         && n.AbsoluteStartTime < endChronons);
        }

        public IEnumerable<ZyNote> GetNotesInRange(long startChronons, long endChronons)
            => GetNotesInRange(startChronons <= 0 ? 0UL : (ulong)startChronons, endChronons <= 0 ? 0UL : (ulong)endChronons);

        #endregion

        #region Helper Methods


        /// <summary>
        /// Quantizes a chronon position to the nearest grid division.
        /// </summary>
        /// <param name="chronons">Input chronon position</param>
        /// <param name="gridDivision">Grid division (e.g., 16 for 1/16th note)</param>
        /// <returns>Quantized chronon position</returns>
        public ulong QuantizeToGrid(ulong chronons, int gridDivision = 16)
        {
            ulong gridSize = ChrononTime.CHRONONS_PER_WHOLE_NOTE / (ulong)Math.Max(1, gridDivision);
            return (chronons / gridSize) * gridSize;
        }

        public long QuantizeToGrid(long chronons, int gridDivision = 16)
        {
            var q = QuantizeToGrid(chronons <= 0 ? 0UL : (ulong)chronons, gridDivision);
            return q > long.MaxValue ? long.MaxValue : (long)q;
        }

        /// <summary>
        /// Converts a pixel X position to chronons based on viewport scale.
        /// </summary>
        public ulong PixelToChronon(double pixelX, double pixelsPerUnit, int ticksPerQuarterNote)
        {
            double chrononsPerPixel = (double)ChrononTime.CHRONONS_PER_QUARTER_NOTE / pixelsPerUnit;
            double v = pixelX * chrononsPerPixel;
            if (v <= 0) return 0;
            if (v >= ulong.MaxValue) return ulong.MaxValue;
            return (ulong)v;
        }

        public long PixelToChrononLegacy(long pixelX, double pixelsPerUnit, int ticksPerQuarterNote)
        {
            var c = PixelToChronon(pixelX, pixelsPerUnit, ticksPerQuarterNote);
            return c > long.MaxValue ? long.MaxValue : (long)c;
        }

        /// <summary>
        /// Converts chronons to pixel X position based on viewport scale.
        /// </summary>
        public double ChrononToPixel(ulong chronons, double pixelsPerUnit, int ticksPerQuarterNote)
        {
            double pixelsPerChronon = pixelsPerUnit / (double)ChrononTime.CHRONONS_PER_QUARTER_NOTE;
            return chronons * pixelsPerChronon;
        }

        public double ChrononToPixel(long chronons, double pixelsPerUnit, int ticksPerQuarterNote)
            => ChrononToPixel(chronons <= 0 ? 0UL : (ulong)chronons, pixelsPerUnit, ticksPerQuarterNote);

        #endregion

        #region INotifyPropertyChanged

        public event PropertyChangedEventHandler? PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        #endregion
    }
}
