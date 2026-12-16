using System;
using System.Linq;
using Xunit;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Grammar;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.NoteRoles;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// D488 (2026-11-10, his words at a B4 in a mode-4 recitation on G4): "For ornamentation of a
/// reciting tone however, it should move no more than a whole step away from the recitation
/// tone." D488 first amendment (2026-11-15): "ornaments stay within the third, with a
/// preference for steps that matches the corpus." Between two soundings of the pitch a
/// recitation word recites on, no note lies more than a third from it — in the words the profile
/// makes and the words drawn from the store — and the annotation reads the recitation from that
/// pitch, not from the mode's reciting tone.
/// </summary>
public class RecitationOrnamentTests
{
    [Fact]
    public void The_recited_pitch_is_the_note_sounded_most()
    {
        Assert.Equal(2, RecitationOrnament.RecitedDegree([2, 2, 4, 2, 2], tenorDegree: 3));
        // A tie goes to the note nearer the mode's reciting tone.
        Assert.Equal(4, RecitationOrnament.RecitedDegree([3, 4, 3, 4], tenorDegree: 4));
        Assert.Null(RecitationOrnament.RecitedDegree([], tenorDegree: 4));
    }

    [Theory]
    [InlineData(new[] { 2, 2, 4, 2, 2 }, 3, false)]  // his measure 17: G G B G G in mode 4, a third: allowed since the first amendment
    [InlineData(new[] { 4, 6, 4, 4 }, 4, false)]     // A C A A in mode 1, a third
    [InlineData(new[] { 4, 5, 4, 3, 4 }, 4, false)]  // a step either side
    [InlineData(new[] { 4, 7, 4, 4 }, 4, true)]      // A D A A, a fourth: refused
    [InlineData(new[] { 4, 4, 1, 4 }, 4, true)]      // a fourth below: refused
    [InlineData(new[] { 1, 4, 4, 4 }, 4, false)]     // a fourth into the recitation: not an ornament
    [InlineData(new[] { 4, 4, 4, 7 }, 4, false)]     // a fourth out of it: not an ornament
    [InlineData(new[] { 4, 4, 3 }, 4, false)]        // the flex's dip
    [InlineData(new[] { 3, 4, 7, 4, 7 }, 4, true)]
    public void An_ornament_may_lie_at_most_a_third_from_the_recited_pitch(int[] degrees, int tenor, bool breaks)
        => Assert.Equal(breaks, RecitationOrnament.Breaks(degrees, tenor));

    [Fact]
    public void The_profile_makes_no_recitation_word_whose_ornament_leaves_the_recited_pitch_by_more_than_a_third()
    {
        int words = 0, fromProfile = 0;
        for (int mode = 1; mode <= 8; mode++)
            for (int seed = 1; seed <= 12; seed++)
            {
                var root = new ChantSuiteNode { WordMaker = ChantWordMaker.Profile, NodeSeed = seed * 31 + mode };
                var unit = new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = mode, RealizationAlpha = 1.0 };
                foreach (var kinds in new[]
                {
                    new[] { MelodicSegmentKind.Initium, MelodicSegmentKind.Tenor, MelodicSegmentKind.Tenor, MelodicSegmentKind.Mediatio },
                    new[] { MelodicSegmentKind.Body, MelodicSegmentKind.Tenor, MelodicSegmentKind.Flexa, MelodicSegmentKind.Tenor, MelodicSegmentKind.Termination },
                })
                {
                    var phrase = new PhraseNode(PhraseComponentKind.Intonation);
                    foreach (var k in kinds) phrase.Children.Add(new WordNode(k));
                    unit.Children.Add(phrase);
                }
                root.Children.Add(unit);
                int tenor = ModalContract.Get(mode).TenorDegree;
                foreach (var w in ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(seed * 31 + mode)).SelectMany(r => r.Words))
                {
                    if (w.IsRest || w.Schematic.SegmentKind is not (MelodicSegmentKind.Tenor or MelodicSegmentKind.Flexa)) continue;
                    if (w.Schematic.Degrees.Length < 3) continue;   // one or two notes: nothing to ornament
                    words++;
                    if (w.Schematic.SupplyRoute == ChantNoteOrigin.WordProfile)
                    {
                        fromProfile++;
                        Assert.False(RecitationOrnament.Breaks(w.Schematic.Degrees, tenor),
                            $"mode {mode} seed {seed}: [{string.Join(",", w.Schematic.Degrees)}]");
                    }
                }
            }
        // Every recitation word of three notes or more is still the profile's own (measured
        // 2026-11-10: 956 of 956 over thirty seeds a mode; the rule sends none to the walker).
        Assert.True(words > 100 && fromProfile >= words * 98 / 100, $"{fromProfile} of {words} recitation words from the profile");
    }

    [Fact]
    public void Measure_17_the_recitation_on_G_in_mode_4_is_read_from_G()
    {
        var recite = ChantNoteRole.Read(ChantNoteRole.Make(origin: ChantNoteOrigin.WordProfile,
            function: ChantMelodicFunction.RecitationTone))!.Value;
        ProgenitorLink At(int degree) => new(Guid.NewGuid(), "w", 1, MelodicSegmentKind.Tenor,
            PhraseComponentKind.Intonation, Degree: degree, Mode: 4, RecitedDegree: 2);

        Assert.Equal(new[] { "It recites on the word's recitation tone, a step below the reciting tone of mode 4 (Hypophrygian)." },
            ChantNoteExplanation.Why(recite, At(2)));
        // A (the mode's reciting tone) beside a recitation on G is a step from the recitation.
        Assert.Equal(new[] { "It decorates the recitation, a step from the recitation tone." },
            ChantNoteExplanation.Why(recite, At(3)));
        // B, a third from G, decorates it too since the first amendment.
        Assert.Equal(new[] { "It decorates the recitation, a third from the recitation tone." },
            ChantNoteExplanation.Why(recite, At(4)));
        // D, a fourth below G, does not.
        Assert.Empty(ChantNoteExplanation.Why(recite, At(-1)));
    }

    [Fact]
    public void Each_recitation_note_carries_the_recited_pitch()
    {
        var schematic = new ChantSchematic
        {
            Degrees = [2, 2, 3, 2, 2],
            NoteFlags = [ChantNoteFlags.StartOfWord, ChantNoteFlags.None, ChantNoteFlags.None, ChantNoteFlags.None, ChantNoteFlags.None],
            Mode = 4,
            FinalisMidi = 64,
            SegmentKind = MelodicSegmentKind.Tenor,
            SupplyRoute = ChantNoteOrigin.WordProfile,
        };
        var processor = new SchematicProcessor { Length = 3840, TargetChannel = 0 };
        processor.Process(schematic);
        Assert.All(processor.Output!.Entries, e => Assert.Equal(2, e.ProgenitorLink?.RecitedDegree));
    }
}
