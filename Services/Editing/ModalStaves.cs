using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;

namespace Zylafaun.Services.Editing
{
    /// <summary>
    /// His rule of 2026-11-22 (D408 seventh amendment): "In tonal composition, every staff may
    /// have its own key signature. Multimodal is not part of any known period composition ...
    /// in a modal piece, all staves share the same mode." Read as: at any instant, either no
    /// pitched staff stands in a mode drawn as a letter (a chant mode, or Aeolian or Ionian,
    /// D408 eighth amendment), or every pitched staff stands in the same one —
    /// the same mode, on the same final, authentic or plagal alike.
    /// <para>
    /// The places that set a key keep it so: the Piano Roll's signatures window and its key
    /// marker's Edit dialog write a key on every pitched staff when it is a mode or when
    /// the staves stand in one there; a key marker newly placed in a modal stretch starts in
    /// the shared mode; deleting a mode's marker takes the same change off every staff
    /// (<see cref="MarkerEdits"/>); a voice added in the Sketch takes the mode its fellow staves stand in. The
    /// Sketch's Create Score writes every level's key on every pitched staff already.
    /// </para>
    /// </summary>
    public static class ModalStaves
    {
        /// <summary>The pitched staves of the piece, in index order (those a key can stand on).</summary>
        public static IReadOnlyList<int> PitchedStaves(Composition composition)
            => Notation.BarSignatureEditor.PitchedStaves(composition);

        /// <summary>The key-signature marker in force on a staff at an instant: its own, else
        /// the master channel's.</summary>
        private static ZyKeySignature? InForce(Composition composition, int channel, ulong at)
            => composition.ChannelKeySignatureAt(channel, at) ?? composition.RootKeySignatureAt(at);

        /// <summary>
        /// The mode a pitched staff other than <paramref name="except"/> stands in at the
        /// instant, or null when none does.
        /// </summary>
        public static LetteredModeSignature? ModeOfOtherStaves(Composition composition, ulong at, int? except = null)
        {
            if (composition == null) return null;
            foreach (int ch in PitchedStaves(composition))
            {
                if (ch == except) continue;
                if (InForce(composition, ch, at)?.Signature is LetteredModeSignature mode) return mode;
            }
            return null;
        }

        /// <summary>
        /// True when a key written at the instant must go on every pitched staff: it is a
        /// mode, or a pitched staff other than <paramref name="except"/> stands in one
        /// there (a tonal key written in a modal stretch takes the whole piece out of the mode),
        /// or, when the key is written up to <paramref name="until"/>, anywhere before that.
        /// </summary>
        public static bool KeyGoesOnEveryStaff(Composition composition, ulong at, IdiomSignature written,
            int? except = null, ulong? until = null)
            => written is LetteredModeSignature
               || (until is ulong end
                   ? KeySpans.ModeOfOtherStavesBetween(composition, at, end, except)
                   : ModeOfOtherStaves(composition, at, except)) != null;

        /// <summary>
        /// Puts <paramref name="signature"/> on every pitched staff but <paramref name="except"/>
        /// at the instant: the authored key marker standing exactly there takes it, or one is
        /// placed; nothing is written where that signature already governs and no marker stands
        /// there. Returns the staves written. The steps go into <paramref name="undo"/> and
        /// <paramref name="redo"/> when they are given.
        /// </summary>
        public static int ShareAt(Composition composition, ulong at, IdiomSignature signature, int? except = null,
            List<Action>? undo = null, List<Action>? redo = null)
        {
            int written = 0;
            foreach (int ch in PitchedStaves(composition))
            {
                if (ch == except) continue;
                var here = MarkerExactlyAt(composition, ch, at);
                if (here != null)
                {
                    if (Equals(here.Signature, signature)) continue;
                    var old = here.Signature;
                    here.Signature = signature;
                    undo?.Add(() => here.Signature = old);
                    redo?.Add(() => here.Signature = signature);
                    written++;
                    continue;
                }
                if (Equals(InForce(composition, ch, at)?.Signature, signature)) continue;

                var bar = MeasureAt(composition, at)?.GetChannelBar(ch);
                if (bar == null) continue;
                var marker = new ZyKeySignature(signature, 0, ch);
                if (MarkerPlacement.PlaceMarker(composition.Measures, at, marker, ch) == null) continue;
                undo?.Add(() => bar.RemoveEvent(marker));
                redo?.Add(() => MarkerPlacement.PlaceMarker(composition.Measures, at, marker, ch));
                written++;
            }
            return written;
        }

        /// <summary>
        /// The key markers on the other pitched staves that were written as one change with
        /// <paramref name="marker"/>: those of the same signature standing at the same instant, and
        /// that of a staff which was in the middle of a note or a rest there and took the change at
        /// its next one (D399 eighth amendment, 2026-12-13). The marker given may itself be such a
        /// later one. A mode's marker deleted or changed on one staff goes, or changes, on them all.
        /// </summary>
        public static IReadOnlyList<ZyKeySignature> SameChangeOnOtherStaves(Composition composition, ZyKeySignature marker)
        {
            ulong at = marker.AbsoluteStartTime;
            var others = PitchedStaves(composition).Where(ch => ch != marker.Channel).ToList();
            var alike = composition.Measures
                .SelectMany(m => others.SelectMany(ch => m.GetChannelBar(ch)?.Events.OfType<ZyKeySignature>()
                                                         ?? Enumerable.Empty<ZyKeySignature>()))
                .Where(k => k.Origin == ChronOrigin.Authored && Equals(k.Signature, marker.Signature))
                .ToList();

            // Where the change was written: here, or earlier if this staff was holding a note then.
            ulong written = alike.Select(k => k.AbsoluteStartTime)
                .Where(t => t < at && KeyChangePoints.PointWithoutMarkers(composition, marker.Channel, t) == at)
                .DefaultIfEmpty(at).Min();

            var same = new List<ZyKeySignature>();
            foreach (int ch in others)
            {
                var key = alike.FirstOrDefault(k => k.Channel == ch && k.AbsoluteStartTime == written);
                if (key == null && KeyChangePoints.PointWithoutMarkers(composition, ch, written) is ulong later)
                    key = alike.FirstOrDefault(k => k.Channel == ch && k.AbsoluteStartTime == later);
                if (key != null) same.Add(key);
            }
            return same;
        }

        /// <summary>The authored key marker on the staff at exactly the instant, or null.</summary>
        private static ZyKeySignature? MarkerExactlyAt(Composition composition, int channel, ulong at)
            => MeasureAt(composition, at)?.GetChannelBar(channel)?.Events.OfType<ZyKeySignature>()
                .FirstOrDefault(k => k.Origin == ChronOrigin.Authored && k.AbsoluteStartTime == at);

        /// <summary>The bar holding the instant: the last starting at or before it.</summary>
        private static Measure? MeasureAt(Composition composition, ulong at)
        {
            Measure? found = null;
            foreach (var m in composition.Measures)
            {
                if (m.StartTime > at) break;
                found = m;
            }
            return found;
        }
    }
}
