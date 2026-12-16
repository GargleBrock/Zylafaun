using System.Collections.ObjectModel;

namespace Zylafaun.Models
{
    /// <summary>
    /// Channel bar for surface voice channels.
    /// Can contain notes (ZyNote), rests (ZyRest), chords (ZyChord), and intervals (ZyInterval).
    /// Notes, rests, and artifacts are temporally mutually exclusive.
    /// </summary>
    public class ChannelBar_Voice : ChannelBar
    {
        #region Public Properties

        public override string ChannelBarType => "Voice";

        /// <summary>
        /// Gets all notes in this voice channel bar
        /// </summary>
        public IEnumerable<ZyNote> Notes => GetEventsOfType<ZyNote>();

        /// <summary>
        /// Gets all rests in this voice channel bar
        /// </summary>
        public IEnumerable<ZyRest> Rests => GetEventsOfType<ZyRest>();

        #endregion

        #region Constructors

        public ChannelBar_Voice(int channelIndex, int measureNumber)
            : base(channelIndex, measureNumber)
        {
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Validates that the event is appropriate for a voice channel (note, rest, artifact)
        /// Also enforces temporal exclusivity by subtracting this event's time from any overlapping existing events.
        /// </summary>
        public override void AddEvent(ChannelEvent channelEvent, Composition? composition = null)
        {
            // Context/meta markers (time sig, key, tempo, clef, tuplet, slur, ...) live inline in the
            // channel's event stream but are NOT notes. Every marker is durationless in storage — a
            // point marker is open-ended, a span endpoint's extent is implicit (see
            // CONTEXT_META_MARKERS_DESIGN.md, decisions 1-2) — so the note path below would (a) drop it
            // at the zero-duration guard and (b), if it did carry a duration, carve holes in overlapping
            // notes. A marker must do neither: it coexists with the notes it annotates and is stored
            // as-is. Route it straight to base storage, bypassing the note/rest guard, the zero-duration
            // sweep, and SubtractIncomingRangeFromExisting.
            if (channelEvent is ChronLine)
            {
                base.AddEvent(channelEvent, composition);
                return;
            }

            // Voice channels accept notes, rests, artifacts (ZyArtifact) and chords (ZyChord).
            //
            // ZyChord was admitted 2026-08-15 on his ruling that a committed chord "must be
            // exclusively on the channel where the selected root resides". Exclusivity needs
            // nothing new here: SubtractIncomingRangeFromExisting below already takes the
            // incoming event's span out of everything it overlaps, so a chord clears its own
            // channel for its own duration exactly as a note does — including clearing the
            // very note that was selected as its root, which the chord now contains.
            //
            // ZyInterval is still unwritten and still refused.
            if (channelEvent is not ZyNote && channelEvent is not ZyRest
                && channelEvent is not ZyArtifact && channelEvent is not ZyChord)
            {
                throw new ArgumentException($"Voice channels can only contain notes, rests, artifacts, and chords. Cannot add {channelEvent.GetType().Name}");
            }

            // Ensure duration is valid before processing
            ulong? dur = channelEvent.MetricChronons;
            if (!dur.HasValue || dur.Value == 0)
            {
                return;
            }

            // Clamp duration so the event does not extend past the measure boundary
            if (composition != null)
            {
                var measure = composition.GetMeasure(MeasureNumber);
                if (measure != null && measure.Duration > 0)
                {
                    ulong measureLen = measure.Duration;
                    if (channelEvent.StartTime < measureLen)
                    {
                        ulong maxDur = measureLen - channelEvent.StartTime;
                        if (dur.Value > maxDur)
                        {
                            channelEvent.MetricChronons = maxDur;
                            dur = maxDur;
                        }
                    }
                }
            }

            using (DeferEventsChanged())
            {
                SubtractIncomingRangeFromExisting(channelEvent.StartTime, channelEvent.StartTime + dur.Value, composition);

                base.AddEvent(channelEvent, composition);
            }
        }

        #endregion

        #region Helper Methods

        /// <summary>
        /// Subtracts [newStart, newEnd) from all existing events in this bar that overlap that range.
        /// For partial overlaps, trims or splits the existing events accordingly.
        /// Removes fully covered events. No-ops for zero-length outcomes.
        /// </summary>
        private void SubtractIncomingRangeFromExisting(ulong newStart, ulong newEnd, Composition? composition)
        {
            if (newEnd <= newStart) return;

            // Snapshot overlapping events first to avoid modifying while iterating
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
                if (ovEnd <= ovStart) continue; // no overlap

                // Remove the original existing event; we'll add back adjusted pieces as needed
                base.RemoveEvent(existing);

                // Left remainder [eStart, ovStart)
                if (ovStart > eStart)
                {
                    var left = CloneEventWithRange(existing, eStart, ovStart, composition);
                    if (left != null && (left.MetricChronons ?? 0) > 0)
                        base.AddEvent(left, composition);
                }

                // Right remainder [ovEnd, eEnd)
                if (ovEnd < eEnd)
                {
                    var right = CloneEventWithRange(existing, ovEnd, eEnd, composition);
                    if (right != null && (right.MetricChronons ?? 0) > 0)
                        base.AddEvent(right, composition);
                }
            }
        }

        /// <summary>
        /// Creates a new event of the same concrete type as 'template', with range [start, end) in this bar.
        /// Copies relevant attributes (e.g., pitch/velocity for notes, source kind for rests).
        /// Sets channel, measure number, and absolute start time.
        /// </summary>
        private ChannelEvent? CloneEventWithRange(ChannelEvent template, ulong start, ulong end, Composition? composition)
        {
            if (end <= start) return null;

            ulong duration = end - start;
            if (duration == 0) return null;

            ChannelEvent newEvt;
            if (template is ZyNote n)
            {
                var nn = new ZyNote(start, duration, n.MidiNoteNum, n.Velocity, ChannelIndex, n.SourceKind)
                {
                    OffVelocity = n.OffVelocity,
                    IsMuted = n.IsMuted
                    // No tie copied: the trimmed piece stands on its own.
                    // MetricLength intentionally omitted: duration changed, so the cached
                    // metric classification is stale. GetMetricLengthSynced() will recompute.
                };
                newEvt = nn;
            }
            else if (template is ZyRest r)
            {
                var rr = new ZyRest(start, duration, ChannelIndex, r.SourceKind)
                {
                    IsMuted = r.IsMuted
                    // MetricLength intentionally omitted: duration changed.
                };
                newEvt = rr;
            }
            else if (template is ZyArtifact a)
            {
                var aa = new ZyArtifact(start, duration, ChannelIndex)
                {
                    IsMuted = a.IsMuted
                };
                newEvt = aa;
            }
            else if (template is ZyChord c)
            {
                // A chord shortens like a note rather than vanishing. Without this branch it
                // would fall to the null below, and the subtraction that trims an overlapped
                // event would remove the chord whole — a note dropped on the tail of a chord
                // would silently delete the entire chord instead of shortening it.
                //
                // Clone() deep-copies the contained notes, so the trimmed chord does not
                // share them with the one it came from; the notes carry pitch and velocity,
                // and the chord's own range is what changed.
                var cc = (ZyChord)c.Clone();
                cc.StartTime = start;
                cc.MetricChronons = duration;
                cc.Channel = ChannelIndex;
                newEvt = cc;
            }
            else
            {
                // Unsupported types are ignored for subtraction logic
                return null;
            }

            ulong absoluteBase = template.AbsoluteStartTime >= template.StartTime
                ? (template.AbsoluteStartTime - template.StartTime)
                : 0;
            newEvt.AbsoluteStartTime = absoluteBase + start;

            // Set absolute timing info if composition is available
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

        /// <summary>
        /// Gets the total duration of sounding events (notes) in this bar
        /// </summary>
        public ulong GetSoundingDuration()
        {
            ulong total = 0;
            foreach (var e in _sortedEvents)
            {
                if (e is ZyNote)
                    total += e.MetricChronons ?? 0;
            }
            return total;
        }

        /// <summary>
        /// Gets the total duration of rests in this bar
        /// </summary>
        public ulong GetRestDuration()
        {
            ulong total = 0;
            foreach (var r in _sortedEvents.OfType<ZyRest>())
                total += r.MetricChronons ?? 0;
            return total;
        }

        /// <summary>
        /// Checks if this bar is completely filled (no gaps)
        /// </summary>
        public bool IsComplete(ulong measureDuration)
        {
            ulong totalDuration = GetSoundingDuration() + GetRestDuration();
            return totalDuration >= measureDuration;
        }

        /// <summary>
        /// Post-hoc normalization: resolves overlaps, removes zero-duration events,
        /// and optionally clamps events to the measure boundary.
        /// Call after bulk operations (deserialization, imports, generator output)
        /// where AddEvent's per-insert normalization may not have run.
        /// </summary>
        /// <param name="measureDuration">
        /// Measure length in chronons. Events extending past this are clamped.
        /// Pass 0 to skip boundary clamping.
        /// </param>
        public void NormalizeEvents(ulong measureDuration = 0)
        {
            // One coarse notification for the whole normalization pass.
            using var _ = DeferEventsChanged();

            // 1) Remove zero-duration events — but exempt context/meta markers, which are
            //    durationless BY NATURE (point markers, and the endpoints of paired spans) and must
            //    not be swept as if they were zero-duration notes. See Models/Markers/ChronLine.cs.
            var zeroDur = _sortedEvents.Where(e => e is not ChronLine && (!e.HasDuration || (e.MetricChronons ?? 0) == 0)).ToList();
            foreach (var z in zeroDur)
                base.RemoveEvent(z);

            if (_sortedEvents.Count == 0) return;

            // 2) Clamp events to measure boundary (markers exempt: a durationless marker must
            //    never be assigned a duration by the clamp).
            if (measureDuration > 0)
            {
                var overflows = _sortedEvents
                    .Where(e => e is not ChronLine &&
                                (e.StartTime >= measureDuration ||
                                 e.StartTime + (e.MetricChronons ?? 0) > measureDuration))
                    .ToList();
                foreach (var evt in overflows)
                {
                    if (evt.StartTime >= measureDuration)
                    {
                        base.RemoveEvent(evt);
                    }
                    else
                    {
                        evt.MetricChronons = measureDuration - evt.StartTime;
                    }
                }
            }

            // 3) Resolve overlaps via sequential sweep (time-sorted order).
            // The authoritative list is already in StartTime order.
            // Walk through pairs and trim later events if they overlap the previous one.
            var sorted = _sortedEvents.ToList();
            for (int i = 0; i < sorted.Count - 1; i++)
            {
                var curr = sorted[i];
                ulong currEnd = curr.StartTime + (curr.MetricChronons ?? 0);
                var next = sorted[i + 1];

                if (currEnd > next.StartTime)
                {
                    // Overlap: trim current event to end where next begins
                    ulong trimmedDur = next.StartTime - curr.StartTime;
                    if (trimmedDur == 0)
                    {
                        // Fully coincident start: remove the earlier (lower-priority) event
                        base.RemoveEvent(curr);
                        sorted.RemoveAt(i);
                        i--; // re-check from same position
                    }
                    else
                    {
                        curr.MetricChronons = trimmedDur;
                    }
                }
            }

            NotifyEventsChanged();
        }

        #endregion
    }
}
