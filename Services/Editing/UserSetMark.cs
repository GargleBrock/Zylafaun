using System.Collections.Generic;
using Zylafaun.Models;

namespace Zylafaun.Services.Editing
{
    /// <summary>
    /// The explicit "Mark as Set by User" (D141 sixth amendment, his words 2026-12-15: "we
    /// can select as much as we want and Mark that as set by user, but that needs to be done
    /// explicitly"). An event is set by the user when the user made it, when the user's hand
    /// changed it and the change was kept (a move left moved), or when the user marked it
    /// with this. A selection, a look at its data, or changes undone back to where it began
    /// never set it. Works on events with no window (D78); the piano roll's right-click menu
    /// calls it inside one undo step, so an undo takes the mark away again.
    /// </summary>
    public static class UserSetMark
    {
        /// <summary>The one user-set state (D141 fourth amendment): made by the user, or marked.</summary>
        public static bool IsSetByUser(ChannelEvent evt)
            => evt.SourceKind == EventSourceKind.User || evt.AlteredByUser;

        /// <summary>
        /// True for an event the mark can be given: a note, a chord or a rest. An artifact is
        /// time nobody wrote, and a mark has nothing of the user's to record.
        /// </summary>
        public static bool CanBeMarked(ChannelEvent evt)
            => evt is ZyNote or ZyChord or ZyRest or ZyAMNote or ZyAMRest
               && evt.SourceKind != EventSourceKind.Artifact;

        /// <summary>
        /// Marks every event of <paramref name="events"/> that can be marked and is not yet
        /// set by the user; a chord's tones are marked with it. Returns how many events took
        /// the mark (a chord counts once).
        /// </summary>
        public static int Mark(IEnumerable<ChannelEvent> events)
        {
            int marked = 0;
            var seen = new HashSet<ChannelEvent>(ReferenceEqualityComparer.Instance);
            foreach (var evt in events)
            {
                if (evt == null || !seen.Add(evt) || !CanBeMarked(evt)) continue;
                if (IsSetByUser(evt)) continue;
                evt.AlteredByUser = true;
                if (evt is ZyChord chord)
                    foreach (var tone in chord.Notes) tone.AlteredByUser = true;
                marked++;
            }
            return marked;
        }
    }
}
