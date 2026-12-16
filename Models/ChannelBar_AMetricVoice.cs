using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Models
{
    /// <summary>
    /// A-metric voice channel bar intended for free-meter chant.
    ///
    /// Semantics:
    /// - Accepts ZyAMNote/ZyAMRest/ZyAMArtifact only.
    /// - StartTime and Duration are chronons (composition mode).
    /// - "A-metric" means not constrained to a metrical beat grid, not ordinal-only.
    /// - Events are temporally exclusive within the bar (no overlaps).
    /// </summary>
    public class ChannelBar_AMetricVoice : ChannelBar
    {
        public override string ChannelBarType => "AmetricVoice";

        public ChannelBar_AMetricVoice(int channelIndex, int measureNumber)
            : base(channelIndex, measureNumber)
        {
            // A-metric order ignores Channel: StartTime, then SequenceId (deterministic
            // creation order, 8-byte compare). Replacing the comparer is safe here —
            // the base constructor leaves the authoritative list empty.
            _eventComparer = Comparer<ChannelEvent>.Create((a, b) =>
            {
                if (ReferenceEquals(a, b)) return 0;
                int t = a.StartTime.CompareTo(b.StartTime);
                if (t != 0) return t;
                return a.SequenceId.CompareTo(b.SequenceId);
            });
        }

        public override void AddEvent(ChannelEvent channelEvent, Composition? composition = null)
        {
            if (channelEvent is not ZyAMNote && channelEvent is not ZyAMRest && channelEvent is not ZyAMArtifact)
            {
                throw new ArgumentException(
                    $"A-metric voice channels accept only a-metric note/rest/artifact events. Cannot add {channelEvent.GetType().Name}");
            }

            // Do not rewrite StartTime: it is a chronon offset within the measure.
            // The caller is responsible for setting StartTime/Duration.

            ulong? dur = channelEvent.MetricChronons;
            if (!dur.HasValue || dur.Value == 0)
            {
                return;
            }

            EnsureStableEventId(channelEvent, composition);

            using (DeferEventsChanged())
            {
                // Enforce temporal exclusivity: subtract incoming range from existing events
                SubtractIncomingRangeFromExisting(channelEvent.StartTime, channelEvent.StartTime + dur.Value, composition);

                channelEvent.OwningBar = this;
                channelEvent.Channel = ChannelIndex;
                channelEvent.Composition = composition;

                InsertEventSorted(channelEvent);
            }
        }

        /// <summary>
        /// Subtracts [newStart, newEnd) from all existing events in this bar that overlap that range.
        /// For partial overlaps, trims or splits the existing events accordingly.
        /// </summary>
        private void SubtractIncomingRangeFromExisting(ulong newStart, ulong newEnd, Composition? composition)
        {
            if (newEnd <= newStart) return;

            var overlapping = _sortedEvents
                .Where(e => (e.MetricChronons ?? 0) > 0 && e.StartTime < newEnd && (e.StartTime + (e.MetricChronons ?? 0)) > newStart)
                .ToList();

            if (overlapping.Count == 0) return;

            foreach (var existing in overlapping)
            {
                ulong eStart = existing.StartTime;
                ulong eEnd = existing.StartTime + (existing.MetricChronons ?? 0);
                ulong ovStart = Math.Max(eStart, newStart);
                ulong ovEnd = Math.Min(eEnd, newEnd);
                if (ovEnd <= ovStart) continue;

                base.RemoveEvent(existing);

                // Left remainder [eStart, ovStart)
                if (ovStart > eStart)
                {
                    var left = CloneAMetricEventWithRange(existing, eStart, ovStart, composition);
                    if (left != null && (left.MetricChronons ?? 0) > 0)
                        base.AddEvent(left, composition);
                }

                // Right remainder [ovEnd, eEnd)
                if (ovEnd < eEnd)
                {
                    var right = CloneAMetricEventWithRange(existing, ovEnd, eEnd, composition);
                    if (right != null && (right.MetricChronons ?? 0) > 0)
                        base.AddEvent(right, composition);
                }
            }
        }

        /// <summary>
        /// Creates a new a-metric event of the same concrete type as 'template', with range [start, end).
        /// </summary>
        private ChannelEvent? CloneAMetricEventWithRange(ChannelEvent template, ulong start, ulong end, Composition? composition)
        {
            if (end <= start) return null;
            ulong duration = end - start;
            if (duration == 0) return null;

            ChannelEvent newEvt;
            if (template is ZyAMNote n)
            {
                newEvt = new ZyAMNote(start, duration, n.MidiNoteNum, n.Velocity, n.OffVelocity, ChannelIndex)
                {
                    IsMuted = n.IsMuted
                };
            }
            else if (template is ZyAMRest r)
            {
                newEvt = new ZyAMRest(start, duration, ChannelIndex)
                {
                    IsMuted = r.IsMuted
                };
            }
            else if (template is ZyAMArtifact a)
            {
                newEvt = new ZyAMArtifact(a.Label, start, duration, ChannelIndex)
                {
                    IsMuted = a.IsMuted
                };
            }
            else
            {
                return null;
            }

            ulong absoluteBase = template.AbsoluteStartTime >= template.StartTime
                ? (template.AbsoluteStartTime - template.StartTime)
                : 0;
            newEvt.AbsoluteStartTime = absoluteBase + start;

            if (composition != null)
            {
                var measure = composition.GetMeasure(MeasureNumber);
                if (measure != null)
                {
                    newEvt.AbsoluteStartTime = measure.StartTime + newEvt.StartTime;
                }
            }

            return newEvt;
        }
    }
}
