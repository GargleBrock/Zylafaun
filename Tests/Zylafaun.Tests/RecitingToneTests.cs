using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Grammar;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.NoteRoles;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// D489 (2026-11-10, his answer to "should a recitation word always recite on the mode's
/// reciting tone?"): "unless it has a participating tone, in which case recitations on the
/// participating tone are allowed." The profile and the word store make recitation words that
/// recite on the reciting tone, or on a participating tone the mode declares; every mode
/// starts with none. These tests never declare a tone (other tests generate in parallel; the
/// ones that do run alone, ParticipatingTonePrecedenceTests); they hand tones to the fill directly.
/// </summary>
public class RecitingToneTests
{
    [Theory]
    [InlineData(new[] { 2, 2, 3, 2, 2 }, 3, new int[0], true)]     // his measure 17: recites on G, mode 4's tone is A
    [InlineData(new[] { 2, 2, 3, 2, 2 }, 3, new[] { 2 }, false)]   // G declared a participating tone
    [InlineData(new[] { 3, 3, 4, 3 }, 3, new[] { 2 }, false)]      // on the reciting tone
    [InlineData(new[] { 2, 3, 2, 3 }, 3, new int[0], false)]       // a tie goes to the reciting tone
    [InlineData(new[] { 9, 9, 9 }, 2, new int[0], true)]           // the reciting tone an octave up is not it
    [InlineData(new int[0], 4, new int[0], false)]
    public void A_recitation_recites_on_the_reciting_tone_or_a_participating_tone(
        int[] degrees, int tenor, int[] participating, bool off)
        => Assert.Equal(off, RecitationOrnament.RecitesOffTheTones(degrees, tenor, new HashSet<int>(participating)));

    [Fact]
    public void Every_mode_starts_with_no_participating_tone()
    {
        for (int mode = 1; mode <= 9; mode++)
            Assert.Empty(ModeParticipatingTones.For(mode));
        Assert.Empty(ModeParticipatingTones.For(0));
    }

    [Fact]
    public void Every_profile_recitation_word_recites_on_the_reciting_tone()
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
                    new[] { MelodicSegmentKind.Body, MelodicSegmentKind.Tenor, MelodicSegmentKind.Tenor, MelodicSegmentKind.Termination },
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
                    if (w.IsRest || w.Schematic.SegmentKind != MelodicSegmentKind.Tenor) continue;
                    words++;
                    if (w.Schematic.SupplyRoute != ChantNoteOrigin.WordProfile) continue;
                    fromProfile++;
                    Assert.Equal(tenor, RecitationOrnament.RecitedDegree(w.Schematic.Degrees, tenor));
                }
            }
        // The rule sends next to none to the walker.
        Assert.True(words > 100 && fromProfile >= words * 98 / 100, $"{fromProfile} of {words} recitation words from the profile");
    }

    [Fact]
    public void A_declared_participating_tone_may_be_recited_on()
    {
        // Mode 3 (Phrygian): the reciting tone is C (5); B (4) is where its profile words most
        // often recited before the rule. Declared, B may be recited on; undeclared, never.
        var read = WordMorphologyLibraryStore.Read(WordMorphologyLibraryStore.NewestVersion()!.Value);
        Assert.Null(read.Problem);
        var contract = ModalContract.Get(3);
        var tables = WordMorphologyTables.Resolve(read.Library!, "Tenor", 3, contract.TenorDegree)!;
        int Count(IReadOnlySet<int> participating, int recitedOn)
        {
            var request = new ProfileWordRequest
            {
                Tables = tables,
                Context = HeldFillContext.For(3, recitationWord: true) with
                {
                    OrnamentsWithinAThird = true,
                    RecitesOnTheModesTones = true,
                    ParticipatingTones = participating,
                },
                PreviousNote = 4,
            };
            var rng = new Random(489);
            int n = 0;
            for (int i = 0; i < 400; i++)
                if (ProfileWordGenerator.Generate(request, rng) is { } word
                    && RecitationOrnament.RecitedDegree(word.Degrees, contract.TenorDegree) == recitedOn)
                    n++;
            return n;
        }
        Assert.Equal(0, Count(new HashSet<int>(), recitedOn: 4));
        Assert.True(Count(new HashSet<int> { 4 }, recitedOn: 4) > 0);
        Assert.Equal(0, Count(new HashSet<int> { 4 }, recitedOn: 3));
    }

    [Fact]
    public void An_undeclared_off_tone_recitation_keeps_the_plain_wording()
    {
        // Undeclared (as every mode starts), an off-tone recitation keeps the plain wording.
        var recite = ChantNoteRole.Read(ChantNoteRole.Make(origin: ChantNoteOrigin.WordProfile,
            function: ChantMelodicFunction.RecitationTone))!.Value;
        var link = new ProgenitorLink(Guid.NewGuid(), "w", 1, MelodicSegmentKind.Tenor,
            PhraseComponentKind.Intonation, Degree: 4, Mode: 3, RecitedDegree: 4);
        Assert.Equal(new[] { "It recites on the word's recitation tone, a step below the reciting tone of mode 3 (Phrygian)." },
            ChantNoteExplanation.Why(recite, link));
    }

    [Fact]
    public void A_struck_repeat_counts_toward_the_recited_pitch()
    {
        // The walker stores a repeat as a count: B struck four times beside one A, mode 1.
        var schematic = new ChantSchematic
        {
            Degrees = [4, 5],
            RepercussionCounts = [1, 4],
            NoteFlags = [DataAnalytics.Tonal.ChantNoteFlags.StartOfWord, DataAnalytics.Tonal.ChantNoteFlags.None],
            Mode = 1,
            FinalisMidi = 62,
            SegmentKind = MelodicSegmentKind.Tenor,
            SupplyRoute = ChantNoteOrigin.StochasticWalker,
        };
        var processor = new SchematicProcessor { Length = 3840, TargetChannel = 0 };
        processor.Process(schematic);
        Assert.All(processor.Output!.Entries, e => Assert.Equal(5, e.ProgenitorLink?.RecitedDegree));
    }
}
