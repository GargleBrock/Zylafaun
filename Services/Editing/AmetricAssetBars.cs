using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Zylafaun.Models;

namespace Zylafaun.Services.Editing
{
    /// <summary>
    /// The bars of an a-metric asset (ISS-282, 2026-12-31). The piano roll shows such an asset
    /// as <see cref="ZyNote"/>, <see cref="ZyRest"/> and <see cref="ZyArtifact"/>; an a-metric
    /// bar holds <see cref="ZyAMNote"/>, <see cref="ZyAMRest"/> and <see cref="ZyAMArtifact"/>
    /// only and refuses anything else. Save makes the bars here, and the library's reader does
    /// the same for an asset that was saved with the wrong kinds before this existed.
    /// </summary>
    public static class AmetricAssetBars
    {
        /// <summary>True for the three kinds an a-metric bar holds.</summary>
        public static bool IsAmetricKind(ChannelEvent evt) => evt is ZyAMNote or ZyAMRest or ZyAMArtifact;

        /// <summary>
        /// A-metric bars, each <paramref name="barWidth"/> long, holding the notes, rests and
        /// artifacts of <paramref name="bars"/>. Each bar is given with the chronon it starts at.
        /// An event stands in the bar it starts in, uncut, whatever bar lines it runs over; notes
        /// tied together become the one note they sound as, since an a-metric note has no tie.
        /// Markers (tuplet braces, key signatures) have no place in an a-metric bar and are left
        /// out. A chord has none either, and is not left out: it throws.
        /// </summary>
        /// <exception cref="InvalidOperationException">A chord stands in one of the bars.</exception>
        public static ImmutableArray<ChannelBar> Of(IEnumerable<(ulong Start, ChannelBar Bar)> bars, ulong barWidth)
        {
            if (barWidth == 0) throw new ArgumentOutOfRangeException(nameof(barWidth));

            var notes = new List<(ulong Start, ChannelEvent Event)>();
            var made = new List<(ulong Start, ChannelEvent Event)>();
            foreach (var (barStart, bar) in bars)
            {
                foreach (var evt in bar.Events)
                {
                    if ((evt.MetricChronons ?? 0UL) == 0UL) continue;
                    ulong start = barStart + evt.StartTime;
                    switch (evt)
                    {
                        case ZyChord:
                            throw new InvalidOperationException(
                                $"A chord stands in bar {start / barWidth + 1}, and an a-metric bar holds no chords.");
                        case ZyNote or ZyAMNote:
                            notes.Add((start, evt));
                            break;
                        case ZyRest rest:
                            made.Add((start, new ZyAMRest(0UL, rest.MetricChronons!.Value)
                            {
                                IsMuted = rest.IsMuted,
                                SourceKind = rest.SourceKind,
                                AlteredByUser = rest.AlteredByUser,
                                PerformedChronons = rest.PerformedChronons,
                                ProgenitorLink = rest.ProgenitorLink,
                            }));
                            break;
                        case ZyArtifact artifact:
                            made.Add((start, new ZyAMArtifact(string.Empty, 0UL, artifact.MetricChronons!.Value)
                            {
                                IsMuted = artifact.IsMuted,
                                AlteredByUser = artifact.AlteredByUser,
                                PerformedChronons = artifact.PerformedChronons,
                            }));
                            break;
                        case ZyAMRest rest:
                            made.Add((start, (ChannelEvent)rest.Clone()));
                            break;
                        case ZyAMArtifact artifact:
                            made.Add((start, (ChannelEvent)artifact.Clone()));
                            break;
                    }
                }
            }

            made.AddRange(OneNoteForEachTiedChain(notes));

            ulong end = made.Count == 0 ? 0UL : made.Max(e => e.Start + e.Event.MetricChronons!.Value);
            int count = (int)Math.Max(1UL, (end + barWidth - 1) / barWidth);
            var result = new ChannelBar[count];
            for (int i = 0; i < count; i++) result[i] = new ChannelBar_AMetricVoice(channelIndex: 0, measureNumber: i + 1);

            foreach (var (start, evt) in made.OrderBy(e => e.Start))
            {
                int bar = (int)(start / barWidth);
                evt.Channel = 0;
                evt.StartTime = start - (ulong)bar * barWidth;
                evt.AbsoluteStartTime = start;
                evt.MeasureNumber = bar + 1;
                result[bar].AddEventDirect(evt);
            }
            return result.ToImmutableArray();
        }

        private static IEnumerable<(ulong Start, ChannelEvent Event)> OneNoteForEachTiedChain(
            List<(ulong Start, ChannelEvent Event)> notes)
        {
            ZyAMNote? last = null;
            ulong lastStart = 0;
            bool tiedOn = false;
            foreach (var (start, evt) in notes.OrderBy(n => n.Start))
            {
                if (evt is ZyAMNote ametric)
                {
                    if (last != null) yield return (lastStart, last);
                    (last, lastStart, tiedOn) = ((ZyAMNote)ametric.Clone(), start, false);
                    last.PerformedChronons = ametric.PerformedChronons;
                    continue;
                }

                var note = (ZyNote)evt;
                if (last != null && tiedOn && note.TiedLeft
                    && note.MidiNoteNum == last.MidiNoteNum
                    && start == lastStart + last.MetricChronons!.Value)
                {
                    ulong before = last.MetricChronons!.Value;
                    last.MetricChronons = before + note.MetricChronons!.Value;
                    last.PerformedChronons = null;   // it was the first part's alone
                    JoinAftertouch(last, before, note);
                    last.AlteredByUser |= note.AlteredByUser;
                    tiedOn = note.TiedRight;
                    continue;
                }

                if (last != null) yield return (lastStart, last);
                (last, lastStart, tiedOn) = (AmetricOf(note), start, note.TiedRight);
            }
            if (last != null) yield return (lastStart, last);
        }

        private static ZyAMNote AmetricOf(ZyNote note) => new(
            startTime: 0UL,
            duration: note.MetricChronons!.Value,
            pitch: note.MidiNoteNum,
            velocity: note.EffectiveVelocity,   // an a-metric note's velocity is the sounding one
            offVelocity: note.OffVelocity)
        {
            IsMuted = note.IsMuted,
            SourceKind = note.SourceKind,
            AlteredByUser = note.AlteredByUser,
            PerformedChronons = note.PerformedChronons,
            ProgenitorLink = note.ProgenitorLink,
            Role = note.Role,
            SetVelocity = note.SetVelocity,
            AftertouchAnchors = note.AftertouchAnchors.ToArray(),
            AftertouchSegmentKinds = note.AftertouchAnchors.Count > 0 ? note.GetAftertouchSegmentKinds().ToArray() : [],
            HandSpelling = note.IsSpellingManual && note.Notated.HasPitch ? note.Notated.WithoutLength() : NotatedValue.None,
        };

        /// <summary>The aftertouch of a tied-on part, put after that of the parts before it.</summary>
        private static void JoinAftertouch(ZyAMNote whole, ulong partStart, ZyNote part)
        {
            if (whole.AftertouchAnchors.Count == 0 && part.AftertouchAnchors.Count == 0) return;
            var kinds = whole.AftertouchSegmentKinds.Count > 0
                ? whole.AftertouchSegmentKinds.ToList()
                : new List<AftertouchSegmentKind> { AftertouchSegmentKind.Linear };
            kinds.AddRange(part.GetAftertouchSegmentKinds().Skip(1));   // the span over the join is the earlier part's
            whole.AftertouchAnchors = whole.AftertouchAnchors
                .Concat(part.AftertouchAnchors.Select(a => new NoteAftertouchAnchor(partStart + a.OffsetChronons, a.Value)))
                .ToArray();
            whole.AftertouchSegmentKinds = kinds.ToArray();
        }
    }
}
