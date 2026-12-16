using System;
using System.Collections.Generic;

namespace Zylafaun.Services.Midi.Recording
{
    /// <summary>
    /// Collects what is played on the MIDI input while a take runs (ruling D326). Each
    /// note-on and note-off is stamped with where the playback clock stood when it
    /// arrived, read from the position function handed to <see cref="Begin"/>.
    ///
    /// <para>It only collects. Quantizing is <see cref="TakeAssembler"/>'s and writing
    /// is <see cref="TakeWriter"/>'s, both after the take has ended (D326: the input is
    /// quantized after the playing, not during it).</para>
    ///
    /// <para><see cref="OnNoteReceived"/> runs on the MIDI driver's callback thread, so
    /// the position function must be safe to call from any thread and must not touch
    /// the model.</para>
    /// </summary>
    public sealed class MidiTakeCapture
    {
        private readonly object _gate = new();
        private readonly List<CapturedNoteEvent> _events = new();
        private Func<double>? _position;
        private Action<long>? _firstNoteOn;
        private bool _firstNoteSeen;

        /// <summary>True between <see cref="Begin"/> and <see cref="End"/>.</summary>
        public bool IsCapturing
        {
            get { lock (_gate) return _position != null; }
        }

        /// <summary>
        /// Starts a take. <paramref name="positionChronons"/> returns the playback
        /// clock's present position in chronons, or a negative number when there is none.
        ///
        /// <para>A take begins with its first NOTE-ON (ruling D329): a note-off arriving
        /// before it — a key that was already down — is dropped. When that first
        /// note-on arrives, <paramref name="firstNoteOn"/> is called once, on the MIDI
        /// driver's thread, with the note's arrival time
        /// (<see cref="MidiNoteReceived.ArrivalTicks"/>).</para>
        /// </summary>
        public void Begin(Func<double> positionChronons, Action<long>? firstNoteOn = null)
        {
            if (positionChronons == null) throw new ArgumentNullException(nameof(positionChronons));
            lock (_gate)
            {
                _events.Clear();
                _position = positionChronons;
                _firstNoteOn = firstNoteOn;
                _firstNoteSeen = false;
            }
        }

        /// <summary>
        /// What has been played so far in the take still running, in arrival order —
        /// a copy, for showing the notes while they are being played (ruling D333).
        /// Empty outside a take.
        /// </summary>
        public IReadOnlyList<CapturedNoteEvent> Snapshot()
        {
            lock (_gate)
            {
                return _position == null ? Array.Empty<CapturedNoteEvent>() : _events.ToArray();
            }
        }

        /// <summary>Ends the take and hands back what was played, in arrival order.</summary>
        public IReadOnlyList<CapturedNoteEvent> End()
        {
            lock (_gate)
            {
                _position = null;
                _firstNoteOn = null;
                var played = _events.ToArray();
                _events.Clear();
                return played;
            }
        }

        /// <summary>
        /// Takes one received note message. Subscribe this to
        /// <see cref="MidiInputService.NoteReceived"/>; outside a take it does nothing.
        /// </summary>
        public void OnNoteReceived(object? sender, MidiNoteReceived note)
        {
            Action<long>? announce = null;
            lock (_gate)
            {
                if (_position == null) return;
                if (!_firstNoteSeen && !note.IsOn) return;
                double position;
                try { position = _position(); } catch { return; }
                if (position < 0) return;
                _events.Add(new CapturedNoteEvent(note.IsOn, note.Pitch, note.Velocity, position));
                if (!_firstNoteSeen)
                {
                    _firstNoteSeen = true;
                    announce = _firstNoteOn;
                }
            }
            // Outside the lock: the callback starts the clock, which must be free to
            // stamp the notes that follow.
            try { announce?.Invoke(note.ArrivalTicks); } catch { }
        }
    }
}
