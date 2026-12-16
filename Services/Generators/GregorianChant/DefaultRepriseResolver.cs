using System.Collections.Immutable;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.ViewModels.ChantStudio;

namespace Zylafaun.Services.Generators.GregorianChant;

/// <summary>
/// Standard implementation of <see cref="IRepriseResolver"/>.
/// </summary>
public sealed class DefaultRepriseResolver : IRepriseResolver
{
    /// <inheritdoc/>
    public void DetectAndStamp(ChantSuiteNode root)
    {
        var units = root.Children.OfType<ChantUnitNode>().ToList();
        if (units.Count < 2)
            return;

        // Group non-reprise units by ChantLevelKind, tracking their indices.
        var indicesByKind = new Dictionary<ChantLevelKind, List<int>>();
        for (int i = 0; i < units.Count; i++)
        {
            if (units[i].IsReprise)
                continue;

            if (!indicesByKind.TryGetValue(units[i].ChantLevelKind, out var list))
            {
                list = [];
                indicesByKind[units[i].ChantLevelKind] = list;
            }
            list.Add(i);
        }

        // Only stamp a bookend reprise when exactly two non-reprise units
        // of the same kind exist — the last one reprises the first.
        // Three or more of the same kind means the user arranged them
        // intentionally as distinct units, not bookend pairs.
        foreach (var (_, indices) in indicesByKind)
        {
            if (indices.Count == 2)
            {
                var unit = units[indices[1]];
                unit.IsReprise = true;
                unit.RepriseSourceIndex = indices[0];
            }
        }
    }

    /// <inheritdoc/>
    public void InheritDifferentiaFromSource(ChantUnitNode repriseNode, ChantSuiteNode root)
    {
        var sourceNode = root.Children
            .OfType<ChantUnitNode>()
            .ElementAtOrDefault(repriseNode.RepriseSourceIndex);

        if (sourceNode?.DifferentiaId is { } sourceDiffId)
            repriseNode.DifferentiaId = sourceDiffId;
    }

    /// <inheritdoc/>
    public SurfaceEmission CloneEmission(SurfaceEmission source)
    {
        var clonedBars   = ImmutableArray.CreateBuilder<ChannelBar>(source.Bars.Length);
        var clonedEvents = ImmutableArray.CreateBuilder<ChannelEvent>(source.Events.Length);

        foreach (var sourceBar in source.Bars)
        {
            ChannelBar newBar = sourceBar switch
            {
                ChannelBar_AMetricVoice => new ChannelBar_AMetricVoice(
                    channelIndex: sourceBar.ChannelIndex,
                    measureNumber: sourceBar.MeasureNumber),
                ChannelBar_Voice => new ChannelBar_Voice(
                    channelIndex: sourceBar.ChannelIndex,
                    measureNumber: sourceBar.MeasureNumber),
                _ => new ChannelBar_Voice(
                    channelIndex: sourceBar.ChannelIndex,
                    measureNumber: sourceBar.MeasureNumber)
            };

            // Snapshot: Events is an ObservableCollection that can throw
            // "Collection was modified" if UI callbacks modify it during iteration.
            foreach (var evt in sourceBar.Events.ToList())
            {
                var clonedEvt = evt switch
                {
                    ZyAMNote n   => (ChannelEvent)n.Clone(),
                    ZyAMRest r   => (ChannelEvent)r.Clone(),
                    ZyAMArtifact a => (ChannelEvent)a.Clone(),
                    ZyNote n     => (ChannelEvent)n.Clone(),
                    ZyRest r     => (ChannelEvent)r.Clone(),
                    ZyArtifact a => (ChannelEvent)a.Clone(),
                    _            => evt
                };
                newBar.AddEventDirect(clonedEvt);
                clonedEvents.Add(clonedEvt);
            }

            clonedBars.Add(newBar);
        }

        return new SurfaceEmission
        {
            Bars             = clonedBars.ToImmutable(),
            Events           = clonedEvents.ToImmutable(),
            BarKind          = source.BarKind,
            RhythmApproach   = source.RhythmApproach,
            ResourceNameId   = source.ResourceNameId,
            TotalChronons    = source.TotalChronons,
            ChannelIndex     = source.ChannelIndex,
            RelativeLocalMaxima = source.RelativeLocalMaxima,
            // Hole spans are emission-local; a reprise clone keeps the same local layout,
            // so they carry over unchanged (the merge rebases them per slot).
            HoleSpans        = source.HoleSpans,
            // A reprise inherits the source unit's verse-end (Chant Unit) rest (ISS-073).
            InterUnitRestChronons = source.InterUnitRestChronons,
            // D443 tenth amendment: the cloned notes keep their provenance, so the source's
            // Pseudo-metric tempo plan applies to them as it is.
            NoteTempoFactors = source.NoteTempoFactors
        };
    }
}
