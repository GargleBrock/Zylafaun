using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Theory;

namespace Zylafaun.Services.Notation
{
    /// <summary>
    /// The clefs one channel's staff is drawn in on the Notation tab (D408 second amendment):
    /// at a chronon, the channel's latest clef marker at or before it, else the clef the
    /// program chooses for that bar (D552): the clefs the part's instrument is written in by
    /// common practice, changed where the register moves for a passage
    /// (<see cref="AutomaticClefs"/>). A clef the channel's metadata names is the part's own
    /// clef in that choice where common practice lets the part change clef (D552 first
    /// amendment: a cello named in the bass clef still goes to the tenor clef for a high
    /// passage), and stands for the whole piece where it does not (a sung voice, a part the
    /// program does not know, a clef the instrument is not written in). A marker placed
    /// inside a bar takes effect at the next bar, unlike a key-signature marker (D399 seventh amendment), since
    /// alphaTab's clef is per bar. The markers and the chosen clefs are worked out once,
    /// from the whole measure list, so a page of the score still knows the clef in force
    /// before it.
    /// </summary>
    public sealed class StaffClefs
    {
        private readonly List<(ulong Time, ClefType Clef)> _markers = new();
        private readonly ClefType? _metadataClef;
        private readonly ulong[] _barStarts = System.Array.Empty<ulong>();
        private readonly ClefType[] _chosen = System.Array.Empty<ClefType>();

        public StaffClefs(IEnumerable<Measure> measures, int channel, ChannelMetadata? metadata)
        {
            var list = measures as IReadOnlyList<Measure> ?? measures.ToList();
            foreach (var m in list)
            {
                var bar = m.GetChannelBar(channel);
                if (bar == null) continue;
                foreach (var ev in bar.Events)
                    if (ev is ZyClef clef) _markers.Add((clef.AbsoluteStartTime, clef.Clef));
            }
            // A stable order: of two markers at one chronon, the later in the bar's list wins.
            _markers = _markers.OrderBy(m => m.Time).ToList();
            _metadataClef = metadata != null ? BarSignatures.MetadataClefOf(metadata) : null;

            // D552: the program chooses the clef bar by bar from the instrument's common
            // practice; a clef the metadata names is the part's own clef in that choice, or
            // stands alone where the practice does not change clef (first amendment).
            // D552 sixth amendment: an alto voice opens in the alto clef where the Settings
            // window's box says so.
            var practice = ClefPractice.WithAltoClefChoice(
                ClefPractice.For(metadata?.Instrument?.Name, metadata?.Name),
                Zylafaun.Services.Settings.AltoClefChoice.InForce);
            Practice = _metadataClef is ClefType named ? ClefPractice.WithNamedClef(practice, named) : practice;
            if (Practice != null)
            {
                _barStarts = list.Select(m => m.StartTime).ToArray();
                _chosen = AutomaticClefs.Choose(AutomaticClefs.BarsOf(list, channel), Practice);
            }
        }

        /// <summary>The practice the chosen clefs follow; null when the clef the metadata names stands for the whole piece.</summary>
        public ClefPracticeEntry? Practice { get; }

        /// <summary>The clef in force at <paramref name="chronon"/>: a marker's, else the chosen one, else the metadata's; null only for a piece with no bars.</summary>
        public ClefType? At(ulong chronon)
        {
            ClefType? found = null;
            foreach (var (time, clef) in _markers)
            {
                if (time > chronon) break;
                found = clef;
            }
            return found ?? Chosen(chronon) ?? _metadataClef;
        }

        /// <summary>The clef the program chose for the bar that holds <paramref name="chronon"/> (the last bar's for a time past the end); null when none was chosen.</summary>
        public ClefType? Chosen(ulong chronon)
        {
            if (_chosen.Length == 0) return null;
            int i = System.Array.BinarySearch(_barStarts, chronon);
            if (i < 0) i = ~i - 1;
            return _chosen[System.Math.Clamp(i, 0, _chosen.Length - 1)];
        }
    }
}
