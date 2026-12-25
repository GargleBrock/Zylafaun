using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Models
{
    /// <summary>
    /// Document-agnostic placement of a note into a voice channel at an absolute chronon. Operates on a
    /// measure list plus a channel count, so it serves BOTH surfaces that hold voice channels — the live
    /// <see cref="Composition"/> and the asset <see cref="InputWorkspace"/> — identically. A note behaves
    /// the same whether it is placed in an asset or in the piano roll for a given channel kind; the caller
    /// resolves which document is active (by mode) and hands its measures here.
    ///
    /// <para>This is the single source of note-creation truth: overlap resolution (remove / truncate /
    /// shift-start on the same channel), measure mapping, and stamping the note's relative + absolute
    /// start all live here. <see cref="InputWorkspace.AddNote(ulong,int,MetricLength,int,int?)"/> delegates
    /// to it, so the asset path and the composition path can never diverge. Parallel to
    /// <see cref="MarkerPlacement"/>.</para>
    /// </summary>
    public static class NotePlacement
    {
        /// <summary>
        /// Places a note at <paramref name="startChronons"/> on <paramref name="channel"/>, resolving any
        /// overlaps on that channel first. Returns the placed <see cref="ZyNote"/>, or null if the chronon
        /// falls in no measure, the channel is out of range, or the target bar is missing.
        /// </summary>
        public static ZyNote? PlaceNote(
            IReadOnlyList<Measure> measures,
            int channelCount,
            ulong startChronons,
            int midiPitch,
            MetricLength duration,
            int velocity,
            int channel)
            => PlaceNote(measures, channelCount, startChronons, midiPitch, duration.GetDurationInChronons(), velocity, channel);

        /// <summary>The same with the length in chronons, for a length that may be no single written value.</summary>
        public static ZyNote? PlaceNote(
            IReadOnlyList<Measure> measures,
            int channelCount,
            ulong startChronons,
            int midiPitch,
            ulong durationChronons,
            int velocity,
            int channel)
        {
            if (measures == null) return null;
            if (channel < 0 || channel >= channelCount) return null;

            var measure = FindMeasureAtChronon(measures, startChronons);
            if (measure == null) return null;

            ulong noteStartInMeasure = startChronons >= measure.StartTime ? startChronons - measure.StartTime : 0;

            ulong newEnd = startChronons + durationChronons;
            ResolveOverlaps(measures, channel, startChronons, newEnd);

            var note = new ZyNote
            {
                MidiNoteNum = System.Math.Clamp(midiPitch, 0, 127),
                Velocity = System.Math.Clamp(velocity, 1, 127),
                Channel = channel,
                StartTime = noteStartInMeasure,      // relative to the measure
                AbsoluteStartTime = startChronons,   // absolute position in the document
                MetricChronons = durationChronons
            };

            var channelBar = measure.GetChannelBar(channel);
            if (channelBar == null) return null;

            channelBar.AddEvent(note);
            return note;
        }

        /// <summary>Finds the measure whose span contains <paramref name="chronons"/>, or null.</summary>
        private static Measure? FindMeasureAtChronon(IReadOnlyList<Measure> measures, ulong chronons)
        {
            foreach (var measure in measures)
            {
                if (chronons >= measure.StartTime && chronons < measure.StartTime + measure.Duration)
                    return measure;
            }
            return null;
        }

        /// <summary>
        /// Clears the way for a new note occupying [newStart, newEnd) on <paramref name="channel"/>:
        /// existing events fully covered are removed, those overlapping the leading edge are truncated,
        /// and those overlapping the trailing edge have their start shifted to newEnd.
        /// </summary>
        private static void ResolveOverlaps(IReadOnlyList<Measure> measures, int channel, ulong newStart, ulong newEnd)
        {
            var toRemove = new List<(Measure measure, ChannelEvent evt)>();
            var toTruncateEnd = new List<(Measure measure, ChannelEvent evt, ulong absStart)>();
            var tailsToArtifact = new List<(ChannelEvent evt, ulong tailEnd)>();
            var toShiftStart = new List<(Measure measure, ChannelEvent evt, ulong absStart, ulong absEnd)>();

            foreach (var measure in measures)
            {
                var channelBar = measure.GetChannelBar(channel);
                if (channelBar == null) continue;

                foreach (var evt in channelBar.Events.ToList())
                {
                    ulong dur = evt.MetricChronons ?? 0;
                    if (dur == 0) continue;

                    ulong existStart = measure.StartTime + evt.StartTime;
                    ulong existEnd = existStart + dur;

                    // No overlap at all
                    if (existEnd <= newStart || existStart >= newEnd) continue;

                    // Fully contained within new note -> remove
                    if (existStart >= newStart && existEnd <= newEnd)
                    {
                        toRemove.Add((measure, evt));
                    }
                    // A rest or artifact lying in the note's own bar and running past the
                    // note on BOTH sides is left to the bar: its AddEvent carves the note's
                    // span out and keeps the part after the note as well as the part before.
                    // Truncating it here lost the part after, leaving a hole behind the note
                    // (seen 2026-10-13 with a whole-bar rest).
                    else if (existStart < newStart && existEnd > newEnd
                             && evt is ZyRest or ZyArtifact
                             && newStart >= measure.StartTime && newEnd <= measure.StartTime + measure.Duration)
                    {
                    }
                    // Starts before new note, ends inside/past it -> truncate. A note or
                    // chord running past the new note on BOTH sides keeps its front only, as
                    // a note written over does; the part after the new note becomes an
                    // artifact (D107: no time in a voice is left unfilled). Truncating it
                    // with nothing after left a hole behind the new note — his 2026-10-30
                    // report of blank places in the piano roll.
                    else if (existStart < newStart && existEnd > newStart)
                    {
                        toTruncateEnd.Add((measure, evt, existStart));
                        if (existEnd > newEnd) tailsToArtifact.Add((evt, existEnd));
                    }
                    // Starts inside new note, ends past it -> shift start forward
                    else if (existStart < newEnd && existEnd > newEnd)
                    {
                        toShiftStart.Add((measure, evt, existStart, existEnd));
                    }
                }
            }

            foreach (var (measure, evt) in toRemove)
            {
                measure.GetChannelBar(channel)?.RemoveEvent(evt);
            }

            foreach (var (measure, evt, absStart) in toTruncateEnd)
            {
                ulong newDuration = newStart - absStart;
                if (newDuration == 0)
                    measure.GetChannelBar(channel)?.RemoveEvent(evt);
                else
                    evt.MetricChronons = newDuration;
            }

            foreach (var (evt, tailEnd) in tailsToArtifact)
            {
                // The front no longer sounds on into what followed it: a tie onward goes,
                // and so does the following segment's tie back to it.
                if (evt is ZyNote front && front.TiedRight)
                {
                    front.TiedRight = false;
                    foreach (var m in measures)
                        foreach (var next in (m.GetChannelBar(channel)?.Events ?? new List<ChannelEvent>()).OfType<ZyNote>())
                            if (next.AbsoluteStartTime == tailEnd && next.TiedLeft)
                                next.TiedLeft = false;
                }

                var tailMeasure = FindMeasureAtChronon(measures, newEnd);
                var tailBar = tailMeasure?.GetChannelBar(channel);
                if (tailMeasure == null || tailBar == null) continue;
                tailBar.AddEvent(new ZyArtifact(newEnd - tailMeasure.StartTime, tailEnd - newEnd, channel)
                {
                    AbsoluteStartTime = newEnd,
                    MeasureNumber = tailMeasure.MeasureNumber
                });
            }

            foreach (var (measure, evt, absStart, absEnd) in toShiftStart)
            {
                // Remove from current measure; re-add at the shifted position
                measure.GetChannelBar(channel)?.RemoveEvent(evt);

                ulong shiftedStart = newEnd;
                ulong shiftedDuration = absEnd - shiftedStart;
                if (shiftedDuration == 0) continue;

                var targetMeasure = FindMeasureAtChronon(measures, shiftedStart);
                if (targetMeasure == null) continue;

                evt.AbsoluteStartTime = shiftedStart;
                evt.StartTime = shiftedStart - targetMeasure.StartTime;
                evt.MetricChronons = shiftedDuration;

                targetMeasure.GetChannelBar(channel)?.AddEvent(evt);
            }
        }
    }
}
