using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C188 seventh amendment (2026-12-14): a tone a cadence plan requires of a voice for
/// a stretch of time (<see cref="RequiredTone"/>). The search writes every note of the
/// voice that sounds in the stretch on that tone, in whatever rhythm it chooses, and gives
/// the voice's part up where no such note can be written. The search alone; the planner
/// that asks for such tones is tested in <see cref="CadenceFormulaTests"/>.
/// </summary>
public class RequiredToneTests
{
    private static readonly ImmutableArray<int> WhiteKeys = ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11);

    private static ModeContext DDorian() => new(Finalis: 62, PitchClasses: WhiteKeys, AllowFicta: true);

    private static SonorityPolicy CalmPolicy() =>
        new(Tension: _ => 0.0, TensionWithout: (_, _) => 0.0, Limit: 8.2);

    private const long U = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    /// <summary>The chant: D E F G F F E D, a semibreve each.</summary>
    private static List<VoiceEvent> Chant() =>
        new[] { 62, 64, 65, 67, 65, 65, 64, 62 }.Select((p, i) => new VoiceEvent(i * U, U, p)).ToList();

    private static FreeVoiceSlotSpec FloridAbove() =>
        new FreeVoiceSlotSpec("Free voice 1 (above)", Above: true, StackIndex: 1, new Ambitus(66, 80))
        {
            Species = SpeciesLevel.Florid,
            FloridShapeChooser = new StyleFloridShapeChooser((string?)null),
        };

    private static JointVoiceSearchRequest Request(IReadOnlyList<VoiceEvent> chant, params RequiredTone[] tones) => new(
        new List<FixedVoiceSpec> { new("Cantus", chant, JudgePairwise: true) },
        new List<FreeVoiceSlotSpec> { FloridAbove() },
        new List<(ulong, ulong)> { (0UL, (ulong)(chant.Count * U)) },
        DDorian(), RuleWeights.None, Seed: 12345,
        CadencePlans: new List<CadencePlanEntry>
        {
            new(Phrase: 0, Grade: CadenceGrade.Weakened, ClosingTone: 62,
                Voices: new[]
                {
                    new CadenceVoicePlan(Slot: 0, CadenceRole.Altizans, CadenceDevice.None,
                        Shapes: Array.Empty<PlannedShape>(), Pins: Array.Empty<PlannedPitch>(),
                        Yielding: true, RequiredTones: tones),
                }),
        });

    /// <summary>The notes of a line that sound at any moment from <paramref name="from"/> up
    /// to <paramref name="to"/>.</summary>
    private static List<VoiceEvent> Sounding(IReadOnlyList<VoiceEvent> line, long from, long to) =>
        line.Where(e => e.StartChronons < to && e.StartChronons + e.LengthChronons > from).ToList();

    [Fact]
    public void EveryNoteSoundingInTheStretch_IsOnTheRequiredTone_WhateverItsRhythm()
    {
        // G over the chant's E through the whole seventh bar, then A over its D for the
        // arrival's first minim.
        var chant = Chant();
        for (int seed = 1; seed <= 12; seed++)
        {
            var success = Assert.IsType<JointVoiceSearchSuccess>(
                new JointVoiceSearchEngine(CalmPolicy()).Solve(
                    Request(chant, new RequiredTone(6 * U, 7 * U, 67), new RequiredTone(7 * U, 7 * U + U / 2, 69)) with { Seed = seed }));
            var above = success.Voices.Single().Events;

            var under = Sounding(above, 6 * U, 7 * U);
            Assert.NotEmpty(under);
            Assert.All(under, e => Assert.Equal(67, e.Pitch));
            var arrival = Sounding(above, 7 * U, 7 * U + U / 2);
            Assert.NotEmpty(arrival);
            Assert.All(arrival, e => Assert.Equal(69, e.Pitch));
            Assert.False(success.Diagnostics.RefusalCounts.ContainsKey("required-tone-part-given-up"));
        }
    }

    [Fact]
    public void AToneRequiredByItsNoteName_IsSungInSomeOctaveAboveItsBound()
    {
        // G through the seventh bar, by its name: G above middle C or the G an octave higher,
        // never a G at or under the bound (G above middle C itself where the bound is that G).
        var chant = Chant();
        for (int seed = 1; seed <= 12; seed++)
        {
            var success = Assert.IsType<JointVoiceSearchSuccess>(
                new JointVoiceSearchEngine(CalmPolicy()).Solve(
                    Request(chant, new RequiredTone(6 * U, 7 * U, 67, AnyOctave: true, Above: 64)) with { Seed = seed }));
            var under = Sounding(success.Voices.Single().Events, 6 * U, 7 * U);
            Assert.NotEmpty(under);
            Assert.All(under, e => Assert.Contains(e.Pitch, new[] { 67, 79 }));

            var higher = Assert.IsType<JointVoiceSearchSuccess>(
                new JointVoiceSearchEngine(CalmPolicy()).Solve(
                    Request(chant, new RequiredTone(6 * U, 7 * U, 67, AnyOctave: true, Above: 67)) with { Seed = seed }));
            Assert.All(Sounding(higher.Voices.Single().Events, 6 * U, 7 * U), e => Assert.Equal(79, e.Pitch));
        }
    }

    [Fact]
    public void ANoteIsNeverWrittenThroughTwoStretchesOfDifferentTones()
    {
        // The second half of the seventh bar on G, the arrival on A: no note runs from the
        // one into the other.
        var chant = Chant();
        var success = Assert.IsType<JointVoiceSearchSuccess>(
            new JointVoiceSearchEngine(CalmPolicy()).Solve(
                Request(chant, new RequiredTone(6 * U + U / 2, 7 * U, 67), new RequiredTone(7 * U, 7 * U + U / 2, 69))));
        var above = success.Voices.Single().Events;
        Assert.All(Sounding(above, 6 * U + U / 2, 7 * U), e =>
        {
            Assert.Equal(67, e.Pitch);
            Assert.True(e.StartChronons + e.LengthChronons <= 7 * U);
        });
        Assert.All(Sounding(above, 7 * U, 7 * U + U / 2), e => Assert.Equal(69, e.Pitch));
    }

    [Fact]
    public void AToneTheVoiceCannotSing_IsGivenUp_AndThePieceIsStillWritten()
    {
        // F over the chant's E for the whole seventh bar: a ninth that no rule lets stand a
        // semibreve. The voice's part is given up and the bar written freely.
        var chant = Chant();
        var success = Assert.IsType<JointVoiceSearchSuccess>(
            new JointVoiceSearchEngine(CalmPolicy()).Solve(Request(chant, new RequiredTone(6 * U, 7 * U, 77))));
        var above = success.Voices.Single().Events;
        Assert.True(success.Diagnostics.RefusalCounts.ContainsKey("required-tone-part-given-up"));
        Assert.Contains(Sounding(above, 6 * U, 7 * U), e => e.Pitch != 77);
        // Every bar of the chant has a note of the voice.
        for (int bar = 0; bar < chant.Count; bar++)
            Assert.NotEmpty(Sounding(above, bar * U, (bar + 1) * U));
    }

    [Fact]
    public void WithNoRequiredTone_ThePieceIsWrittenAsBefore()
    {
        // The same plan with an empty list of required tones and with none: note for note the same.
        var chant = Chant();
        var request = Request(chant);
        var with = Assert.IsType<JointVoiceSearchSuccess>(new JointVoiceSearchEngine(CalmPolicy()).Solve(request));
        var without = Assert.IsType<JointVoiceSearchSuccess>(
            new JointVoiceSearchEngine(CalmPolicy()).Solve(request with
            {
                CadencePlans = request.CadencePlans!
                    .Select(e => e with { Voices = e.Voices.Select(v => v with { RequiredTones = null }).ToList() }).ToList(),
            }));
        Assert.Equal(without.Voices.Single().Events.Select(e => (e.StartChronons, e.LengthChronons, e.Pitch)),
            with.Voices.Single().Events.Select(e => (e.StartChronons, e.LengthChronons, e.Pitch)));
    }
}
