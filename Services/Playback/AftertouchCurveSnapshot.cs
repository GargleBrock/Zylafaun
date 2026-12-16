using System;
using System.Linq;
using Zylafaun.Models;

namespace Zylafaun.Services.Playback
{
    /// <summary>
    /// One note's aftertouch curve, copied out of the note so playback can read it
    /// without touching a shared model object.
    ///
    /// <para><see cref="PlaybackNoteScheduler"/> runs on its own high-priority thread
    /// and deliberately reads nothing the UI can mutate underneath it; the curve is
    /// therefore snapshotted at playback start along with the notes themselves.</para>
    /// </summary>
    internal sealed class AftertouchCurveSnapshot
    {
        private readonly NoteAftertouchAnchor[] _anchors;
        private readonly AftertouchSegmentKind[] _kinds;
        private readonly int _onsetLevel;
        private readonly ulong _durationChronons;

        private AftertouchCurveSnapshot(
            NoteAftertouchAnchor[] anchors,
            AftertouchSegmentKind[] kinds,
            int onsetLevel,
            ulong durationChronons)
        {
            _anchors = anchors;
            _kinds = kinds;
            _onsetLevel = onsetLevel;
            _durationChronons = durationChronons;
        }

        /// <summary>
        /// The note's curve, or null when it carries no anchors — the common case,
        /// and the one where playback sends no pressure at all and the note sounds
        /// exactly as it always has.
        /// </summary>
        public static AftertouchCurveSnapshot? FromNote(ZyNote? note, int onsetLevel)
        {
            if (note == null || note.AftertouchAnchors.Count == 0)
                return null;

            ulong duration = note.MetricChronons ?? 0;
            if (duration == 0)
                return null;

            return new AftertouchCurveSnapshot(
                note.AftertouchAnchors.ToArray(),
                note.GetAftertouchSegmentKinds().ToArray(),
                onsetLevel,
                duration);
        }

        /// <summary>The level (0..127) the curve stands at, that far after the note's onset.</summary>
        public int LevelAt(ulong offsetChronons)
            => AftertouchLevels.LevelAt(_anchors, _kinds, _onsetLevel, _durationChronons, offsetChronons);
    }
}
