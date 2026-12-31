using System;

namespace Zylafaun.Models
{
    /// <summary>
    /// A-metric note for free-meter chant.
    ///
    /// IMPORTANT:
    /// - StartTime and Duration are in chronons (composition mode).
    /// - "A-metric" here means the event is not constrained by metrical beat grids / quantized note values,
    ///   not that it lacks duration.
    /// - This type remains distinct from <see cref="ZyNote"/> to preserve pipelines that differentiate
    ///   chant/free-meter material from metered notation.
    /// </summary>
    public class ZyAMNote : ChannelEvent, ICloneable
    {
        public int MidiNoteNum { get; set; }
        public int Velocity { get; set; }
        public int OffVelocity { get; set; }

        /// <summary>
        /// D520 third amendment: the note's set velocity, kept beside <see cref="Velocity"/>
        /// (the velocity played) while its voice's velocity range scale is away from 0; null
        /// otherwise. Mirrors <see cref="ZyNote.SetVelocity"/>.
        /// </summary>
        public int? SetVelocity { get; set; }

        /// <summary>
        /// The D124 note-role record (the chant vocabulary writes these on
        /// a-metric chant events). Mirrors <see cref="ZyNote.Role"/>; defaults
        /// to <see cref="NoteRoleRecord.Untagged"/>.
        /// </summary>
        public NoteRoleRecord Role { get; set; } = NoteRoleRecord.Untagged;

        /// <summary>
        /// Aftertouch points drawn on the note while the piano roll showed it as a
        /// <see cref="ZyNote"/> (ISS-282): kept here so that saving the asset does not lose them.
        /// Mirrors <see cref="ZyNote.AftertouchAnchors"/>; empty when there are none.
        /// </summary>
        public IReadOnlyList<NoteAftertouchAnchor> AftertouchAnchors { get; set; } = Array.Empty<NoteAftertouchAnchor>();

        /// <summary>The kinds of the spans between those points, one more than the points. Mirrors <see cref="ZyNote.AftertouchSegmentKinds"/>.</summary>
        public IReadOnlyList<AftertouchSegmentKind> AftertouchSegmentKinds { get; set; } = Array.Empty<AftertouchSegmentKind>();

        /// <summary>
        /// The written pitch (letter, accidental, octave) the user gave the note by hand;
        /// nothing notated when the note is spelled by the key (ISS-282). Mirrors a
        /// <see cref="ZyNote"/> with <see cref="ZyNote.IsSpellingManual"/> set.
        /// </summary>
        public NotatedValue HandSpelling { get; set; } = NotatedValue.None;

        public override ChannelEventMidi EventType => ChannelEventMidi.AmetricNote;

        public ZyAMNote(ulong startTime = 0, ulong duration = 1, int pitch = 60, int velocity = 100, int offVelocity = 64, int channel = 0)
            : base(startTime, channel)
        {
            MetricChronons = Math.Max(1UL, duration);
            MidiNoteNum = Math.Clamp(pitch, 0, 127);
            Velocity = Math.Clamp(velocity, 0, 127);
            OffVelocity = Math.Clamp(offVelocity, 0, 127);
        }

        public ZyAMNote(long startTime, long duration, int pitch = 60, int velocity = 100, int offVelocity = 64, int channel = 0)
            : base(startTime, channel)
        {
            MetricChronons = (ulong?)Math.Max(1L, duration);
            MidiNoteNum = Math.Clamp(pitch, 0, 127);
            Velocity = Math.Clamp(velocity, 0, 127);
            OffVelocity = Math.Clamp(offVelocity, 0, 127);
        }

        /// <summary>
        /// Creates a deep copy of this a-metric note.
        /// </summary>
        public object Clone()
        {
            return new ZyAMNote(
                startTime: StartTime,
                duration: MetricChronons ?? 1UL,
                pitch: MidiNoteNum,
                velocity: Velocity,
                offVelocity: OffVelocity,
                channel: Channel)
            {
                AbsoluteStartTime = this.AbsoluteStartTime,
                MeasureNumber = this.MeasureNumber,
                IsMuted = this.IsMuted,
                SourceKind = this.SourceKind,
                AlteredByUser = this.AlteredByUser, // D141: travels with the copy
                ProgenitorLink = this.ProgenitorLink,
                SetVelocity = this.SetVelocity,
                Role = this.Role,
                AftertouchAnchors = this.AftertouchAnchors,
                AftertouchSegmentKinds = this.AftertouchSegmentKinds,
                HandSpelling = this.HandSpelling
            };
        }
    }
}
