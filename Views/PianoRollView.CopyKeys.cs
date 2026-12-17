using System.Linq;
using Zylafaun.Views.Controls;

namespace Zylafaun.Views
{
    /// <summary>
    /// D384 seventh and ninth amendments: what Ctrl+C and Ctrl+V do in the roll. The keys are
    /// heard by <see cref="RollCopyKeys"/>.
    /// </summary>
    public partial class PianoRollView
    {
        /// <summary>
        /// Ctrl+C: every lane holding a selection copies it, as the right-click menu's Copy
        /// does (a group goes into the copy box and is kept for Ctrl+V). False when nothing is
        /// selected that Copy acts on.
        /// </summary>
        public bool CopySelectionByKey()
        {
            bool copied = false;
            foreach (var lane in FindVisualChildren<NoteChannelLane>(this).Where(l => l.HasSelection).ToList())
                copied |= lane.CopySelectionByKey();
            return copied;
        }

        /// <summary>
        /// Ctrl+V (ninth amendment): the latest copy is pasted at the pointer. The lane under the
        /// pointer pastes when it holds a copy; otherwise the lane that made the latest copy.
        /// The box moves to the pointer's place in time and the question "Write the copy here"
        /// is asked, as at the end of a drag. False when nothing has been copied.
        /// </summary>
        public bool PasteCopyByKey()
        {
            var lanes = FindVisualChildren<NoteChannelLane>(this).Where(l => l.HasCopyToPaste).ToList();
            if (lanes.Count == 0) return false;
            var underPointer = lanes.FirstOrDefault(l => l.IsMouseOver);
            var lane = underPointer ?? lanes.OrderByDescending(l => l.CopyStamp).First();
            bool pointerOverLanes = TimelineScrollViewer != null && TimelineScrollViewer.IsMouseOver;
            return lane.PasteCopyByKey(pointerOverLanes);
        }

        /// <summary>TEMPORARY with the [COPYBOX] lines: what the lanes hold, for the record of a Ctrl+C or Ctrl+V.</summary>
        internal string DescribeCopyState()
        {
            var lanes = FindVisualChildren<NoteChannelLane>(this).ToList();
            var held = lanes.Select(l => $"{l.SelectionCount}{(l.HasCopyBox ? "+box" : "")}{(l.HasCopyToPaste ? "+copy" : "")}");
            return $"{lanes.Count} lane(s), selected: [{string.Join(", ", held)}]";
        }
    }
}
