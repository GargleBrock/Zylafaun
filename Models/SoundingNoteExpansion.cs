using System.Collections.Generic;

namespace Zylafaun.Models
{
    /// <summary>
    /// The notes that SOUND in a sequence of channel events — every <see cref="ZyNote"/> in
    /// the sequence, plus the notes held inside every <see cref="ZyChord"/> in it.
    ///
    /// <para><b>Why this exists</b> (ISS-159, 2026-08-15). A chord is a sibling of
    /// <see cref="ZyNote"/>, not a kind of one: it is its own <see cref="ChannelEvent"/>
    /// holding notes inside it. Every path that gathered sounding material asked for
    /// <c>OfType&lt;ZyNote&gt;()</c>, so a committed chord counted as nothing — it did not
    /// play, it did not export, and it did not make a channel count as carrying data. Routing
    /// those gathers through here is the one repair for all of them.</para>
    ///
    /// <para><b>The notes handed back for a chord are CLONES, stamped with the chord's own
    /// timing</b> — its <see cref="ChannelEvent.Channel"/>, <see cref="ChannelEvent.MeasureNumber"/>,
    /// <see cref="ChannelEvent.StartTime"/>, <see cref="ChannelEvent.AbsoluteStartTime"/>,
    /// <see cref="ChannelEvent.MetricChronons"/> and <see cref="ChannelEvent.PerformedChronons"/>.
    /// Clones because a chord's contained notes carry pitch and velocity and their own timing
    /// fields are not read (see <see cref="ZyChord"/>); writing the chord's timing onto them
    /// in place would alter the chord's stored data during what is only a read. Stamped
    /// because a consumer reads a note's start and length to know when it sounds, and for a
    /// chord tone those live on the chord.</para>
    ///
    /// <para><b>These clones are not events in the bar and must never be put into one.</b>
    /// They exist for the duration of the gather that asked for them. The chord holds one
    /// event in the channel bar, which is what lets three notes sound at one chronon on one
    /// channel at all.</para>
    ///
    /// <para><b>Where this must NOT be used:</b> the tied-chain walk, the display-duration
    /// walk and the stretch path all reason about the EVENTS in a bar and about ties between
    /// them. A chord ties to nothing and stretches as one event, so expanding it there would
    /// hand those walks note objects that are in no bar.</para>
    /// </summary>
    public static class SoundingNoteExpansion
    {
        /// <inheritdoc cref="SoundingNoteExpansion"/>
        public static IEnumerable<ZyNote> SoundingNotes(this IEnumerable<ChannelEvent>? events)
        {
            if (events == null) yield break;

            foreach (var channelEvent in events)
            {
                switch (channelEvent)
                {
                    case ZyNote note:
                        yield return note;
                        break;

                    case ZyChord chord:
                        foreach (var tone in chord.SoundingNotes())
                            yield return tone;
                        break;
                }
            }
        }

        /// <summary>
        /// One chord's sounding notes: a clone of each note it holds, stamped with the
        /// chord's channel and timing. See <see cref="SoundingNoteExpansion"/> for why they
        /// are clones and why they must not be put into a bar.
        /// </summary>
        public static IEnumerable<ZyNote> SoundingNotes(this ZyChord? chord)
        {
            if (chord == null) yield break;

            foreach (var held in chord.Notes)
            {
                if (held.Clone() is not ZyNote tone) continue;

                tone.Channel = chord.Channel;
                tone.MeasureNumber = chord.MeasureNumber;
                tone.StartTime = chord.StartTime;
                tone.MetricChronons = chord.MetricChronons;
                tone.PerformedChronons = chord.PerformedChronons;
                // D386: a tied chord's tones merge into one sounding note each, exactly as
                // a tied note's segments do. Each tone keeps its own marks, copied by the
                // clone: the chord's pair is their default (his ruling 2026-11-05), and a
                // note of the chord may be tied over while others are not.
                // Last, and after StartTime: on a detached clone this writes the stored
                // absolute directly, which is what every consumer reads.
                tone.AbsoluteStartTime = chord.AbsoluteStartTime;

                yield return tone;
            }
        }
    }
}
