using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Models
{
    /// <summary>The bar list, each bar's meter and each bar's sketch leaf, as they stood: what an undo of a meter rewrite puts back (D494).</summary>
    public sealed class BarListState
    {
        internal BarListState(List<Measure> measures, List<string?> meterIds, List<string?> leafIds)
        {
            Measures = measures;
            MeterIds = meterIds;
            LeafIds = leafIds;
        }

        internal List<Measure> Measures { get; }
        internal List<string?> MeterIds { get; }
        internal List<string?> LeafIds { get; }
    }

    public partial class Composition
    {
        /// <summary>
        /// Rebuilds the bar list from <paramref name="fromIndex"/> to the end as
        /// <paramref name="meterIds"/> lists it, one registered meter Id per bar (D494: a time
        /// signature changed over bars holding music). The old bar objects are reused in order
        /// as far as they go, each given its new meter; more bars are made like the bar before
        /// them, with a bar on every channel that bar has; bars beyond the list are dropped. The
        /// bars are renumbered and re-timed. Events are not touched: the caller has lifted the
        /// ones it will write back, and an old bar dropped here takes whatever it still held.
        /// </summary>
        public void RebuildBarsFrom(int fromIndex, IReadOnlyList<string> meterIds)
        {
            if (meterIds == null) throw new ArgumentNullException(nameof(meterIds));
            fromIndex = Math.Clamp(fromIndex, 0, _measures.Count);
            var old = _measures.Skip(fromIndex).ToList();
            var template = _measures.Count > 0 ? _measures[Math.Max(0, Math.Min(fromIndex, _measures.Count - 1))] : null;
            for (int i = _measures.Count - 1; i >= fromIndex; i--) _measures.RemoveAt(i);

            for (int i = 0; i < meterIds.Count; i++)
            {
                Measure measure;
                if (i < old.Count)
                {
                    measure = old[i];
                }
                else
                {
                    TryGetMeter(meterIds[i], out var meter);
                    measure = new Measure(_measures.Count + 1, ChannelCount, meter ?? new ZyMeter(new TimeSignature(4, 4)), this);
                    var like = _measures.Count > 0 ? _measures[^1] : template;
                    foreach (var metadata in _channelMetadata.Values)
                    {
                        bool wanted = like == null
                            ? metadata.IsSurface
                            : metadata.ChannelIndex < like.ChannelCount && like.GetChannelBar(metadata.ChannelIndex) != null;
                        if (wanted && measure.GetChannelBar(metadata.ChannelIndex) == null)
                            measure.InitializeChannelBar(metadata.ChannelIndex, metadata);
                    }
                }
                measure.MeterId = meterIds[i];
                measure.CalculateDuration(TicksPerQuarterNote);
                _measures.Add(measure);
            }

            RenumberMeasures();
            RecalculateMeasureTimes();
            UpdateModifiedTime();
            OnPropertyChanged(nameof(Measures));
            OnPropertyChanged(nameof(TotalDuration));
        }

        /// <summary>The bar list and every bar's meter as they stand now (D494's undo).</summary>
        public BarListState CaptureBarListState()
            => new(_measures.ToList(), _measures.Select(m => m.MeterId).ToList(), _measures.Select(m => m.SketchLeafId).ToList());

        /// <summary>
        /// Puts back a bar list and each bar's meter as <see cref="CaptureBarListState"/> took
        /// them: the same bar objects, renumbered and re-timed. The events are the caller's to
        /// restore, into these bars.
        /// <para>
        /// Each bar's sketch leaf is put back too. For an undo step, <paramref name="leftAs"/> is the
        /// state the step's change left: only a leaf that change gave a bar, and that the bar still
        /// has, is put back, so that sections made in the Sketch since keep their bars.
        /// </para>
        /// </summary>
        public void RestoreBarListState(BarListState state, BarListState? leftAs = null)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            for (int i = 0; i < state.Measures.Count; i++)
            {
                var bar = state.Measures[i];
                if (leftAs != null)
                {
                    int left = leftAs.Measures.IndexOf(bar);
                    if (left < 0 || leftAs.LeafIds[left] == state.LeafIds[i] || bar.SketchLeafId != leftAs.LeafIds[left]) continue;
                }
                bar.SketchLeafId = state.LeafIds[i];
            }
            _measures.Clear();
            for (int i = 0; i < state.Measures.Count; i++)
            {
                var measure = state.Measures[i];
                measure.MeterId = state.MeterIds[i];
                measure.CalculateDuration(TicksPerQuarterNote);
                _measures.Add(measure);
            }
            RenumberMeasures();
            RecalculateMeasureTimes();
            UpdateModifiedTime();
            OnPropertyChanged(nameof(Measures));
            OnPropertyChanged(nameof(TotalDuration));
        }

        /// <summary>
        /// Takes away every bar after bar <paramref name="lastKept"/>, with whatever they hold
        /// (D494 fourth amendment: Create Score makes the score the sketch's length). At least one
        /// bar always stays. Returns the bars taken away. Asking first, when they hold notes, is
        /// the caller's; the undo is the caller's too (<see cref="CaptureBarListState"/>).
        /// </summary>
        public int RemoveMeasuresAfter(int lastKept)
        {
            lastKept = Math.Max(1, lastKept);
            int count = _measures.Count - lastKept;
            if (count <= 0) return 0;
            for (int i = _measures.Count - 1; i >= lastKept; i--) _measures.RemoveAt(i);
            RenumberMeasures();
            RecalculateMeasureTimes();
            UpdateModifiedTime();
            OnPropertyChanged(nameof(Measures));
            OnPropertyChanged(nameof(TotalDuration));
            return count;
        }
    }
}
