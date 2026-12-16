using System;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// D523: under Pseudo-metric the last note of an ordinary (Body) word of two notes or more is
/// half as long again — drawn a dotted eighth, written (D519) a dotted crotchet. A cadence note,
/// a one-note word, another word kind and the other rhythms are left as they were.
/// </summary>
public class OrdinaryWordEndTests : IDisposable
{
    private const ulong Eighth = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
    private const ulong DottedEighth = Eighth + Eighth / 2;
    private readonly RhythmRealizationParameters _saved = PseudoMetricRhythmAllocator.Parameters;

    public void Dispose() => PseudoMetricRhythmAllocator.Parameters = _saved;

    private static ImmutableArray<ChantNoteFlags> Plain(int n)
        => [.. Enumerable.Range(0, n).Select(i => i == 0 ? ChantNoteFlags.StartOfWord | ChantNoteFlags.StartOfNeume : ChantNoteFlags.StartOfNeume)];

    [Fact]
    public void A_Body_word_ends_on_a_note_half_as_long_again()
    {
        var d = new[] { Eighth, Eighth, Eighth };
        SchematicProcessor.LengthenOrdinaryWordEnd(d, Plain(3), MelodicSegmentKind.Body);
        Assert.Equal(new[] { Eighth, Eighth, DottedEighth }, d);
    }

    [Fact]
    public void A_cadence_a_one_note_word_another_kind_and_a_longer_last_note_are_left_alone()
    {
        var cadence = Plain(3).SetItem(2, ChantNoteFlags.StartOfNeume | ChantNoteFlags.CadenceConfinal);
        var d1 = new[] { Eighth, Eighth, Eighth };
        SchematicProcessor.LengthenOrdinaryWordEnd(d1, cadence, MelodicSegmentKind.Body);
        Assert.Equal(new[] { Eighth, Eighth, Eighth }, d1);

        var d2 = new[] { Eighth };
        SchematicProcessor.LengthenOrdinaryWordEnd(d2, Plain(1), MelodicSegmentKind.Body);
        Assert.Equal(new[] { Eighth }, d2);

        foreach (var kind in new[] { MelodicSegmentKind.Tenor, MelodicSegmentKind.Mediatio, MelodicSegmentKind.Termination, MelodicSegmentKind.Initium })
        {
            var d3 = new[] { Eighth, Eighth };
            SchematicProcessor.LengthenOrdinaryWordEnd(d3, Plain(2), kind);
            Assert.Equal(new[] { Eighth, Eighth }, d3);
        }

        var d4 = new[] { Eighth, 2 * Eighth };
        SchematicProcessor.LengthenOrdinaryWordEnd(d4, Plain(2), MelodicSegmentKind.Body);
        Assert.Equal(new[] { Eighth, 2 * Eighth }, d4);
    }

    private static ChantSchematic BodyWord() => new()
    {
        Degrees = [2, 3, 2, 1],
        NoteFlags = Plain(4),
        Mode = 1,
        FinalisMidi = 62,
        SegmentKind = MelodicSegmentKind.Body,
    };

    private static ulong[] Realized(RhythmApproach approach)
    {
        var proc = new SchematicProcessor { RhythmApproach = approach, Length = 3840, TargetChannel = 0 };
        proc.Process(BodyWord());
        Assert.NotNull(proc.Output);
        return [.. proc.Output!.Entries.Where(e => !e.IsRest).Select(e => e.ChrononDuration)];
    }

    [Fact]
    public void Through_the_word_processor_a_Pseudo_metric_Body_word_ends_dotted()
    {
        PseudoMetricRhythmAllocator.Parameters = RhythmRealizationParameters.PlaygroundDefault with
        {
            PseudoMetric = true, EnableMeteredGradient = true, GradientRealization = 0.0,
        };
        var pseudo = Realized(RhythmApproach.PseudoMetric);
        Assert.Equal(4, pseudo.Length);
        Assert.Equal(new[] { Eighth, Eighth, Eighth, DottedEighth }, pseudo);
    }
}
