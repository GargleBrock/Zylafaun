namespace Zylafaun.Models
{
    /// <summary>
    /// How one sub-segment of a note's aftertouch shape is interpolated when drawn
    /// (and, once performance mode is built, when emitted as MIDI polyphonic key
    /// pressure). Lived in <c>Models.Curves.VelocityAftertouchEnvelope</c> until
    /// ruling D104 (2026-08-05) moved aftertouch onto the note.
    /// </summary>
    public enum AftertouchSegmentKind { Linear, Curve }

    /// <summary>
    /// One aftertouch shape marker riding on a <see cref="ZyNote"/> (ruling D104:
    /// velocity and aftertouch are note data — they belong to the note and only
    /// the note). <see cref="OffsetChronons"/> is measured from the note's own
    /// onset, strictly inside the note's sounding span, so the shape travels with
    /// the note. <see cref="Value"/> is MIDI 0..127 — the same dimension as
    /// polyphonic key pressure and <see cref="ZyNote.Velocity"/>.
    /// </summary>
    public readonly record struct NoteAftertouchAnchor(ulong OffsetChronons, int Value);
}
