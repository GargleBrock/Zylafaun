using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// His answer 2026-11-08 on the Extrema Map: "a measure number every fifth bar plus a black
/// vertical line at every chant unit and a lighter line at the end of every phrase." The map
/// reads the piece placed as the studio's merge places it.
/// </summary>
public class ExtremaMapPieceTests
{
    private static ChantSuiteNode TwoUnitSuite()
    {
        var root = new ChantSuiteNode { WordMaker = ChantWordMaker.Profile, NodeSeed = 2026 };
        for (int u = 0; u < 2; u++)
        {
            var unit = new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = 1 };
            var first = new PhraseNode(PhraseComponentKind.Intonation);
            foreach (var k in new[] { MelodicSegmentKind.Initium, MelodicSegmentKind.Body, MelodicSegmentKind.Tenor, MelodicSegmentKind.Mediatio })
                first.Children.Add(new WordNode(k));
            var second = new PhraseNode(PhraseComponentKind.Intonation);
            foreach (var k in new[] { MelodicSegmentKind.Initium, MelodicSegmentKind.Tenor, MelodicSegmentKind.Cauda, MelodicSegmentKind.Termination })
                second.Children.Add(new WordNode(k));
            unit.Children.Add(first);
            unit.Children.Add(second);
            root.Children.Add(unit);
        }
        return root;
    }

    [Theory]
    [InlineData(RhythmApproach.PseudoMetric)]
    [InlineData(RhythmApproach.Solesmes)]
    public void The_map_reads_units_phrases_and_maxima_on_the_pieces_own_timeline(RhythmApproach approach)
    {
        ulong bar = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        for (int seed = 1; seed <= 4; seed++)
        {
            var root = TwoUnitSuite();
            var units = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(seed));
            var emissions = ChantMelodyGenerator.ProcessAndEmitAll(units, approach, "test", new Random(seed), root);
            var piece = ExtremaMapPiece.From(units, emissions, bar, root.InterChantRestChronons);
            Assert.NotNull(piece);

            // The units: the first at 0, the second after the first's last note and its rest.
            Assert.Equal(2, piece!.UnitStarts.Count);
            Assert.Equal(0UL, piece.UnitStarts[0]);
            ulong firstEnd = ChantMelodyGenerator.ContentEndChronons(emissions[0], bar);
            ulong gap = emissions[0].InterUnitRestChronons > 0 ? emissions[0].InterUnitRestChronons : root.InterChantRestChronons;
            Assert.Equal(firstEnd + gap, piece.UnitStarts[1]);
            Assert.Equal(piece.UnitStarts[1] + ChantMelodyGenerator.ContentEndChronons(emissions[1], bar), piece.TotalChronons);

            // Two phrases a unit: each unit's first phrase ends inside it, its second at its end.
            Assert.Equal(4, piece.PhraseEnds.Count);
            Assert.True(piece.PhraseEnds[0] < firstEnd, $"seed {seed}: the first phrase ends at {piece.PhraseEnds[0]}");
            Assert.Equal(firstEnd, piece.PhraseEnds[1]);
            Assert.InRange(piece.PhraseEnds[2], piece.UnitStarts[1] + 1, piece.TotalChronons - 1);
            Assert.Equal(piece.TotalChronons, piece.PhraseEnds[3]);

            Assert.NotEmpty(piece.Maxima);
            Assert.All(piece.Maxima, m => Assert.InRange(m.Start, 0UL, piece.TotalChronons));
        }
    }

    [Fact]
    public void Nothing_to_show_without_emissions()
    {
        Assert.Null(ExtremaMapPiece.From(Array.Empty<ChantMelodyGenerator.ChantUnitResult>(),
            new List<SurfaceEmission>(), ChrononTime.CHRONONS_PER_WHOLE_NOTE, 0));
    }
}
