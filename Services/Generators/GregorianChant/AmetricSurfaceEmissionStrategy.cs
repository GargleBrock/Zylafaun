using System.Collections.Immutable;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant.Structure;

namespace Zylafaun.Services.Generators.GregorianChant;

/// <summary>
/// Renders a chant unit using the legacy one-bar-per-word path.
/// Each word produces one <see cref="ChannelBar"/>; no metric bar-slicing occurs.
/// </summary>
internal sealed class AmetricSurfaceEmissionStrategy : ISurfaceEmissionStrategy
{
    public SurfaceEmission? Emit(
        ChantMelodyGenerator.ChantUnitResult unit,
        RhythmApproach approach,
        string resourceNameId,
        Random rng,
        Obligation.RestLengthControls restLengths,
        ulong originChronon = 0)
    {
        _ = originChronon; // no rests of its own to align (D441 is Free Metric's)
        // This one-bar-per-word path inserts no phrase-boundary breath rests of its own
        // (silences come only from hole words + the inter-unit merge gap), so the graded
        // rest lengths (ISS-073) do not apply here. Parameter accepted for interface parity.
        _ = restLengths;
        var allBars = ImmutableArray.CreateBuilder<ChannelBar>();
        var allEvents = ImmutableArray.CreateBuilder<ChannelEvent>();
        ulong totalChronons = 0;

        ulong[]? wordBudgets = null;
        if (unit.UnitChrononBudget > 0)
        {
            int phraseCount = unit.PhraseStartIndices?.Count ?? 1;
            wordBudgets = ProportionalBudgetAllocator.AllocateWordBudgets(
                unit.Words, unit.UnitChrononBudget,
                phraseCount, unit.Genre, approach);
        }

        HashSet<int>? phraseLastWordIndices = null;
        if (unit.PhraseStartIndices is { Count: > 0 } psi)
        {
            phraseLastWordIndices = new HashSet<int>();
            for (int p = 0; p < psi.Count; p++)
            {
                int lastWord = (p + 1 < psi.Count)
                    ? psi[p + 1] - 1
                    : unit.Words.Count - 1;
                phraseLastWordIndices.Add(lastWord);
            }
        }

        // The unit-final cadence stamp (mora vocis on the unit's LAST NOTE, D277)
        // must land on the last word that HAS notes — a trailing hole/rest word
        // would otherwise absorb the "last word" position and the stamp with it.
        int lastSoundingWordIndex = -1;
        for (int k = unit.Words.Count - 1; k >= 0; k--)
        {
            if (!unit.Words[k].IsRest) { lastSoundingWordIndex = k; break; }
        }

        // One word's processor and schematic, exactly as the loop below emits it — shared
        // with the cadence-approach plan so the plan reads the lengths the word will have.
        SchematicProcessor MakeProcessor(int w)
        {
            ulong budget = wordBudgets != null ? wordBudgets[w] : 0;
            return new SchematicProcessor
            {
                Name = unit.Words[w].Name,
                Offset = 0,
                Length = budget,
                TargetChannel = 0,
                RhythmApproach = approach,
                ResourceNameId = resourceNameId,
                BudgetIncludesBridgeNotes = budget > 0,
                EndsTheChant = w == lastSoundingWordIndex,
                // D443: under Solesmes the Arsis / Thesis drawer's amounts set the
                // shaping by melodic direction.
                SolesmesBreath = approach == RhythmApproach.Solesmes
                    ? PhraseCadenceApproach.BreathOfWord(unit, w) : null
            };
        }
        ChantSchematic SchematicFor(int w) => ChantMelodyGenerator.ApplyPhraseBoundaryCadence(
            unit.Words[w].Schematic,
            phraseLastWordIndices?.Contains(w) == true,
            w == lastSoundingWordIndex);

        // D434 first amendment: the cadence approach across the phrase's words, and the
        // thesis broadening, worked out from each word's own lengths before emission.
        var plannedDurations = PhraseCadenceApproach.Plan(unit, w =>
        {
            if (unit.Words[w].IsRest) return null;
            var probe = MakeProcessor(w);
            probe.Process(SchematicFor(w));
            return probe.Output;
        }, CadenceApproachSlowing.GridFor(approach, PseudoMetricRhythmAllocator.Parameters));

        int barNumber = 1;
        for (int wi = 0; wi < unit.Words.Count; wi++)
        {
            var word = unit.Words[wi];

            // Hole (rest) word: emit empty bar(s) spanning its duration. They carry no
            // notes, so the merge's a-metric gap-fill materializes the silence as a
            // ZyAMRest of that span — the deleted slot "sounds" as a rest in place.
            if (word.IsRest)
            {
                ulong barWidth = SchematicSurfaceEmitter.ActiveBarWidthChronons;
                ulong span = word.RestChronons > 0 ? word.RestChronons : barWidth;
                int restBars = (int)((span + barWidth - 1) / barWidth); // ceiling
                if (restBars < 1) restBars = 1;
                for (int rb = 0; rb < restBars; rb++)
                {
                    allBars.Add(new ChannelBar_AMetricVoice(0, barNumber));
                    barNumber++;
                }
                totalChronons += (ulong)restBars * barWidth;
                continue;
            }

            var processor = MakeProcessor(wi);
            processor.DurationOverride = plannedDurations[wi];
            processor.Process(SchematicFor(wi));
            var wordEmission = processor.Emit(measureNumber: barNumber);

            if (wordEmission != null)
            {
                foreach (var bar in wordEmission.Bars)
                    allBars.Add(bar);
                foreach (var evt in wordEmission.Events)
                    allEvents.Add(evt);
                totalChronons += wordEmission.TotalChronons;
                barNumber++;
            }
        }

        if (allBars.Count > 0)
        {
            return new SurfaceEmission
            {
                Bars = allBars.ToImmutable(),
                Events = allEvents.ToImmutable(),
                BarKind = SurfaceBarKind.Ametric,
                RhythmApproach = approach,
                ResourceNameId = resourceNameId,
                TotalChronons = totalChronons,
                ChannelIndex = 0
            };
        }

        return null;
    }
}
