using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.ViewModels.ChantStudio;

namespace Zylafaun.Tests;

/// <summary>
/// D481 (his "1." 2026-11-09): a word of one note takes the length its rhythm gives any note of
/// its kind, not the whole time set aside for the word; and a word's time estimate counts the
/// bridge notes back to the final only when the word is given them (ForceFinalis), so a word
/// whose ending is kept as made is not stretched under Solesmes and Semiological.
/// </summary>
public class OneNoteWordTests : IDisposable
{
    private readonly RhythmRealizationParameters _saved = PseudoMetricRhythmAllocator.Parameters;

    public OneNoteWordTests()
    {
        PseudoMetricRhythmAllocator.Parameters = RhythmRealizationParameters.PlaygroundDefault with
        {
            PseudoMetric = true, EnableMeteredGradient = true, GradientRealization = 0.0,
        };
    }

    public void Dispose() => PseudoMetricRhythmAllocator.Parameters = _saved;

    /// <summary>Pieces at the Centonization end, where the word store gives one-note words.</summary>
    private static IEnumerable<ChantMelodyGenerator.ChantUnitResult> CentonizedPieces(int seeds)
    {
        for (int seed = 0; seed < seeds; seed++)
        {
            var root = new ChantSuiteNode { RealizationAlpha = 0.0, RealizationBeta = 1.0 };
            root.Children.Add(ChantTestTrees.MultiPhraseUnit(ChantLevelKind.Antiphon, mode: 1));
            foreach (var unit in ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(seed)))
                yield return unit;
        }
    }

    [Fact]
    public void Every_word_kept_as_made_is_estimated_at_the_notes_it_sings()
    {
        int checkedWords = 0, oneNote = 0;
        foreach (var unit in CentonizedPieces(20))
        {
            foreach (var word in unit.Words)
            {
                var s = word.Schematic;
                if (word.IsRest || s.Degrees.IsDefaultOrEmpty || s.NoteFlags.Length != s.Degrees.Length) continue;
                if (s.ClosurePolicy == MelodicClosurePolicy.ForceFinalis) continue;
                if (s.RepercussionCounts.Any(c => c > 1)) continue;
                ulong sung = PseudoMetricRhythmAllocator.RealizeStrictMetered(s.NoteFlags, s.Degrees.Length, PseudoMetricRhythmAllocator.Parameters)
                    .Aggregate(0UL, (t, d) => t + d);
                Assert.True(s.EstimatedChronons == sung,
                    $"{word.Segment} [{string.Join(",", s.Degrees)}] estimated {s.EstimatedChronons / (double)ChrononTime.CHRONONS_PER_EIGHTH_NOTE} eighths, sings {sung / (double)ChrononTime.CHRONONS_PER_EIGHTH_NOTE}");
                checkedWords++;
                if (s.Degrees.Length == 1) oneNote++;
            }
        }
        Assert.True(checkedWords > 50, $"only {checkedWords} words checked");
        Assert.True(oneNote > 0, "no one-note word in twenty centonized pieces");
    }

    [Theory]
    [InlineData(RhythmApproach.PseudoMetric)]
    [InlineData(RhythmApproach.Solesmes)]
    [InlineData(RhythmApproach.Semiological)]
    public void A_plain_one_note_word_is_no_longer_than_the_ordinary_notes_of_its_phrase(RhythmApproach approach)
    {
        int seen = 0;
        int seed = 0;
        foreach (var unit in CentonizedPieces(20))
        {
            var emission = ChantMelodyGenerator.ProcessAndEmitAll([unit], approach, $"one-note-{seed}", new Random(seed++)).Single();
            var notes = emission.Events.OrderBy(e => e.AbsoluteStartTime)
                .Where(e => e is ZyNote or ZyAMNote)
                .Select(e => (Word: e.ProgenitorLink?.SourceWordId, Len: e.MetricChronons ?? 0))
                .ToList();
            // Tied pieces joined: a one-note word is the run of events of its word.
            foreach (var word in unit.Words)
            {
                var s = word.Schematic;
                if (word.IsRest || s.Degrees.Length != 1 || s.NoteFlags.IsDefaultOrEmpty) continue;
                if ((s.NoteFlags[0] & (ChantNoteFlags.CadenceFinal | ChantNoteFlags.CadenceConfinal
                        | ChantNoteFlags.CadenceInternal | ChantNoteFlags.CadenceTenor)) != 0) continue;
                ulong len = notes.Where(n => n.Word == s.SourceWordId).Aggregate(0UL, (t, n) => t + n.Len);
                if (len == 0) continue;
                // The ordinary note of the unit: the most common length among its notes.
                ulong ordinary = notes.GroupBy(n => n.Len).OrderByDescending(g => g.Count()).First().Key;
                Assert.True(len <= ordinary * 3 / 2,
                    $"{approach}: a one-note {word.Segment} word lasts {len / (double)ChrononTime.CHRONONS_PER_EIGHTH_NOTE} eighths, the unit's ordinary note {ordinary / (double)ChrononTime.CHRONONS_PER_EIGHTH_NOTE}");
                seen++;
            }
        }
        Assert.True(seen > 0, "no plain one-note word in twenty centonized pieces");
    }
}
