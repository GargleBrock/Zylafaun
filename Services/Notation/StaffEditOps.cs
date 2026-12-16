using System.Linq;
using Zylafaun.Models;

namespace Zylafaun.Services.Notation
{
    /// <summary>
    /// The note edits the engraved staff offers, applied to the model notes themselves —
    /// the staff is a projection and redraws afterwards. Every operation keeps the bar's
    /// total length unchanged, so no note ever has to cross a bar line: a SPLIT halves one
    /// note into two of the same pitch, a MERGE joins a note with the note that follows it
    /// without a gap. Durations are chronons (<see cref="ChannelEvent.MetricChronons"/> is
    /// the source of truth); the written <see cref="MetricLength"/> is re-derived alongside
    /// so the engraver reads the new value. An edit is refused when its result is not a
    /// single written note value (plain, dotted or the common triplet).
    /// </summary>
    public static class StaffEditOps
    {
        /// <summary>True when <see cref="Split"/> would act on the note.</summary>
        public static bool CanSplit(ZyNote note) => SplitLength(note) != null;

        /// <summary>True when <see cref="Merge"/> would act on the note.</summary>
        public static bool CanMerge(ZyNote note) => MergeLength(note, out _) != null;

        /// <summary>
        /// Halves the note and adds a second note of the same pitch and the same half length
        /// directly after it, in the same bar. Returns the second note, or null when refused.
        /// </summary>
        public static ZyNote? Split(ZyNote note)
        {
            var ml = SplitLength(note);
            if (ml == null || note.OwningBar == null) return null;

            ulong half = note.MetricChronons!.Value / 2;
            SetLength(note, half, ml);

            var second = new ZyNote(note.StartTime + half, half, note.MidiNoteNum, note.Velocity, note.Channel, EventSourceKind.User);
            second.MetricLength = ml;
            note.OwningBar.AddEventDirect(second);
            return second;
        }

        /// <summary>
        /// Joins the note with the note that starts exactly where it ends, in the same bar:
        /// that note is removed and this one takes the summed length. False when refused.
        /// </summary>
        public static bool Merge(ZyNote note)
        {
            var ml = MergeLength(note, out var next);
            if (ml == null || next == null || note.OwningBar == null) return false;

            ulong sum = note.MetricChronons!.Value + next.MetricChronons!.Value;
            note.OwningBar.RemoveEvent(next);
            SetLength(note, sum, ml);
            return true;
        }

        /// <summary>The note in the same bar that starts exactly where this one ends, or null.</summary>
        public static ZyNote? NextNote(ZyNote note)
        {
            if (note.OwningBar == null || note.EndTime is not ulong end) return null;
            return note.OwningBar.Events.OfType<ZyNote>().FirstOrDefault(n => !ReferenceEquals(n, note) && n.StartTime == end);
        }

        // The written value of half the note, or null when the half is not one written value
        // (odd chronon counts, tuplet members — a halved triplet member would need a tuplet of
        // twice the count, which is not offered).
        private static MetricLength? SplitLength(ZyNote note)
        {
            if (note.OwningBar == null || note.MetricChronons is not ulong d || d < 2 || (d & 1) != 0) return null;
            var metric = note.GetMetricLengthSynced();
            if (metric != null && metric.TupletDivisor > 1) return null;
            return ExactLength(d / 2);
        }

        private static MetricLength? MergeLength(ZyNote note, out ZyNote? next)
        {
            next = NextNote(note);
            if (next == null || note.MetricChronons is not ulong a || next.MetricChronons is not ulong b) return null;
            return ExactLength(a + b);
        }

        // A MetricLength that reproduces the chronon count exactly, or null when the
        // conversion had to approximate.
        private static MetricLength? ExactLength(ulong chronons)
        {
            var ml = ChrononTime.ToMetricLength(chronons);
            return ml.GetDurationInChronons() == chronons ? ml : null;
        }

        private static void SetLength(ZyNote note, ulong chronons, MetricLength ml)
        {
            note.MetricChronons = chronons;
            note.MetricLength = ml;
        }
    }
}
