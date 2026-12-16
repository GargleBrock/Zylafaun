using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Notation;

namespace Zylafaun.Services.Editing
{
    /// <summary>
    /// Where one staff takes a key change written at an instant: that instant, or a later one when
    /// the staff is in the middle of a note or a rest there; null when the staff does not take it.
    /// </summary>
    public readonly record struct StaffKeyPoint(int Channel, ulong? TakesAt);

    /// <summary>
    /// D399 eighth amendment (his ruling 2026-12-13): a key or mode written before a note on every
    /// staff is taken there by each staff on which a note or rest begins at that point. A staff in
    /// the middle of a note or a rest takes it "at its next note or rest", after a message box has
    /// said so and the user has chosen it over not inserting the change. Until then the whole change
    /// was refused (D399 first and fifth amendments).
    /// </summary>
    public static class KeyChangePoints
    {
        /// <summary>True for an event a key change can stand before: a note, chord or rest with a
        /// length that does not continue a tie.</summary>
        public static bool CanStandBefore(ChannelEvent e)
            => (e.MetricChronons ?? 0) > 0
               && e is ZyNote or ZyChord or ZyRest
               && !BarSignatureEditor.IsTieContinuation(e);

        /// <summary>
        /// Where each of the staves takes a key change written at <paramref name="at"/>. With
        /// <paramref name="until"/> the key is written up to that instant, over the key changes
        /// standing before it, and a staff that begins no note or rest before it does not take
        /// the key (D399 eleventh amendment).
        /// </summary>
        public static IReadOnlyList<StaffKeyPoint> Of(Composition composition, ulong at, IEnumerable<int> staves, ulong? until = null)
            => staves.Select(ch => new StaffKeyPoint(ch, PointOn(composition, ch, at, until))).ToList();

        /// <summary>
        /// The staves that would not take <paramref name="signature"/> at <paramref name="at"/>
        /// itself: those in the middle of a note or a rest there, with the later point each takes
        /// it at. A staff already standing in that signature is not among them.
        /// </summary>
        public static IReadOnlyList<StaffKeyPoint> Held(
            Composition composition, ulong at, IEnumerable<int> staves, IdiomSignature signature, ulong? until = null)
            => Of(composition, at, staves, until)
                .Where(p => p.TakesAt != at && !Equals(InForce(composition, p.Channel, at)?.Signature, signature))
                .ToList();

        private static ulong? PointOn(Composition composition, int channel, ulong at, ulong? until)
        {
            if (KeyMarkerAt(composition, channel, at) != null) return at;
            if (PointWithoutMarkers(composition, channel, at) is not ulong point || point == at)
                return PointWithoutMarkers(composition, channel, at);
            if (until is ulong end) return point < end ? point : null;

            // Another key change of the staff standing after the instant and not after that point
            // governs from there, and is left as it is; unless it is this same change, written
            // before on a staff that was holding a note: that one is to be changed.
            var inForce = InForce(composition, channel, point);
            if (inForce == null || inForce.AbsoluteStartTime <= at) return point;
            return inForce.AbsoluteStartTime == point && ModalStaves.PitchedStaves(composition)
                       .Any(ch => KeyMarkerAt(composition, ch, at) is { } there && Equals(there.Signature, inForce.Signature))
                ? point
                : null;
        }

        /// <summary>
        /// The point itself when a note or rest begins there on the staff, or a measure does; else
        /// the staff's next note or rest, or the next measure's start when no note is tied over it.
        /// Null when a tied note lasts to the end of the piece, or the piece ends first. The key
        /// markers standing on the staff are not read.
        /// </summary>
        internal static ulong? PointWithoutMarkers(Composition composition, int channel, ulong at)
        {
            bool first = true;
            foreach (var measure in composition.Measures)
            {
                if (measure.StartTime + measure.Duration <= at) continue;
                var events = measure.GetChannelBar(channel)?.Events;
                if (first)
                {
                    first = false;
                    if (measure.StartTime >= at) return at;
                    ulong offset = at - measure.StartTime;
                    if (NextIn(events, offset) is ulong here) return measure.StartTime + here;
                    continue;
                }
                bool tiedOver = events != null
                    && events.Any(e => e.StartTime == 0 && (e.MetricChronons ?? 0) > 0 && BarSignatureEditor.IsTieContinuation(e));
                if (!tiedOver) return measure.StartTime;
                if (NextIn(events, 1) is ulong later) return measure.StartTime + later;
            }
            return null;
        }

        private static ulong? NextIn(IReadOnlyList<ChannelEvent>? events, ulong from)
        {
            ulong? next = null;
            if (events == null) return null;
            foreach (var e in events)
                if (e.StartTime >= from && CanStandBefore(e) && (next == null || e.StartTime < next)) next = e.StartTime;
            return next;
        }

        /// <summary>The authored key marker standing on the staff at exactly the instant, or null.</summary>
        internal static ZyKeySignature? KeyMarkerAt(Composition composition, int channel, ulong at)
            => composition.ChannelKeySignatureAt(channel, at) is { } key && key.AbsoluteStartTime == at ? key : null;

        /// <summary>The key marker in force on the staff at the instant: its own, else the master channel's.</summary>
        internal static ZyKeySignature? InForce(Composition composition, int channel, ulong at)
            => composition.ChannelKeySignatureAt(channel, at) ?? composition.RootKeySignatureAt(at);

        /// <summary>
        /// What the message box says before such a change is written: which staves are in the middle
        /// of a note or a rest, and where each takes the key. <paramref name="where"/> opens the
        /// first sentence ("At the note you clicked"); <paramref name="until"/> is where the key
        /// written ends, when its last measure was named.
        /// </summary>
        public static string Question(Composition composition, ulong at, IReadOnlyList<StaffKeyPoint> held,
            IdiomSignature signature, string where, ulong? until = null)
        {
            string before = until is ulong end
                ? $"before the end of measure {MeasureNumberAt(composition, end - 1)}."
                : "before its key changes again or the piece ends.";
            string what = signature is LetteredModeSignature ? "mode" : "key";
            string NameOf(int channel)
                => composition.GetChannelMetadata(channel)?.Name is { } name && !string.IsNullOrWhiteSpace(name)
                    ? name.Trim()
                    : $"Channel {channel}";
            var names = held.Select(h => NameOf(h.Channel)).ToList();
            string all = names.Count == 1 ? names[0] : string.Join(", ", names.Take(names.Count - 1)) + " and " + names[^1];

            var lines = held.Select(h => h.TakesAt is ulong takes
                ? $"{NameOf(h.Channel)} would take the new {what} at its next note or rest, in measure {MeasureNumberAt(composition, takes)}."
                : $"{NameOf(h.Channel)} would keep its {what}: none of its notes or rests begins after that point " + before);
            bool others = ModalStaves.PitchedStaves(composition).Count > held.Count;
            return $"{where}, {all} {(names.Count == 1 ? "is" : "are")} in the middle of a note or a rest.\n\n"
                   + string.Join("\n", lines)
                   + (others ? $"\n\nThe other staves would take the new {what} at that point." : string.Empty);
        }

        internal static int MeasureNumberAt(Composition composition, ulong at)
            => composition.Measures.LastOrDefault(m => m.StartTime <= at)?.MeasureNumber ?? 1;
    }
}
