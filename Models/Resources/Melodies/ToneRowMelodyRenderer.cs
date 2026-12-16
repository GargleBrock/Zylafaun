using System;
using System.Collections.Immutable;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Structure;

namespace Zylafaun.Models.Resources.Melodies
{
    /// <summary>
    /// Renders a <see cref="ToneRowResource"/> into a <see cref="MelodyAsset"/>
    /// — ONE 12/4 bar holding the row as equal quarter notes at velocity 100
    /// (ruling D34: the durations are placeholders; the machinery that develops
    /// a row into a composition lives elsewhere).
    ///
    /// Since 2026-08-05 this is a DERIVED form, computed where note events are
    /// actually needed (preview, audition, dropping onto a channel), and thrown
    /// away after use. The stored object is the row itself; his words — the
    /// note-event channels "can be useful, but more importantly" the row is its
    /// own object. Nothing writes this rendering into an asset store.
    /// </summary>
    public static class ToneRowMelodyRenderer
    {
        public static MelodyAsset Render(ToneRowResource row, string? nameOverride = null)
        {
            if (row == null) throw new ArgumentNullException(nameof(row));

            const ulong noteLength = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
            int[] pitches = row.MidiPitches();

            var bar = new ChannelBar_Voice(channelIndex: 0, measureNumber: 1);
            for (int i = 0; i < pitches.Length; i++)
            {
                var note = new ZyNote(
                    startTime: (ulong)i * noteLength,
                    duration: noteLength,
                    pitch: pitches[i],
                    velocity: 100,
                    channel: 0,
                    sourceKind: EventSourceKind.Generated)
                {
                    MetricLength = ChrononTime.ToMetricLength(noteLength),
                };
                bar.AddEvent(note);
            }

            return new MelodyAsset
            {
                Bars = ImmutableArray.Create<ChannelBar>(bar),
                BarKind = SurfaceBarKind.Metric,
                RhythmApproach = RhythmApproach.PseudoMetric,
                ChannelKey = 0,
                ResourceNameId = nameOverride ?? row.ResourceNameId,
                TotalChronons = (ulong)pitches.Length * noteLength,
                TimeSignature = new TimeSignature(12, 4),
                GeneratedUtc = row.GeneratedUtc ?? DateTime.UtcNow,
                GeneratorProvenance = MelodyAsset.GeneratorTwelveToneRow,
                RowMarkers = row.Markers,
            };
        }
    }
}
