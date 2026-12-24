using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Xunit.Abstractions;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.Imitation;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Styles;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C201 (2026-12-23), Lassus's opening in paired imitation: the upper pair's duo in close
/// imitation to a cadence, and the lower pair entering on its arrival with the whole duo an octave
/// lower, while the upper voices go on.
/// </summary>
public class PairedOpeningTests
{
    private readonly ITestOutputHelper _output;
    public PairedOpeningTests(ITestOutputHelper output) => _output = output;

    private const long W = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;
    private const string Share = "ImitationProfile/PairedOpeningShare";

    // ── The share ─────────────────────────────────────────────────────────────

    [Fact]
    public void NoPieceOfPalestrinasOpensSo_AndFourInTenOfLassuss()
    {
        double Of(string style) => Convert.ToDouble(StyleLibrary.Current.ValuesOf(style).Single(v => v.Path == Share).Shipped);
        Assert.Equal(0.0, Of(StyleLibrary.Palestrina));
        Assert.Equal(0.4, Of(StyleLibrary.Lassus));
        var seeds = Enumerable.Range(1, 4000).Select(s => (long)s).ToList();
        Assert.DoesNotContain(seeds, s => PairedOpening.DrawnFor(s, 0));
        Assert.All(seeds, s => Assert.True(PairedOpening.DrawnFor(s, 1)));
        Assert.InRange(seeds.Count(s => PairedOpening.DrawnFor(s, 0.4)) / 4000.0, 0.37, 0.43);
    }

    // ── The plan after the opening ────────────────────────────────────────────

    [Theory]
    [InlineData(6)]    // a first section shorter than the opening
    [InlineData(20)]   // and one longer
    public void TheOpeningTakesTheFirstSectionsPlace_AndThePlanAfterItMovesAsItIs(int firstSectionBars)
    {
        var line = Enumerable.Range(0, firstSectionBars + 5).Select(b => new VoiceEvent(b * W, W, 60 + b % 5)).ToList();
        var phrases = new List<(ulong Start, ulong End)>
        {
            (0, (ulong)(firstSectionBars * W)), ((ulong)(firstSectionBars * W), (ulong)((firstSectionBars + 5) * W)),
        };
        var opening = new PairedOpening.Written(7, 13, new[] { 0, 1 }, new[] { 2, 3 }, 62,
            Enumerable.Range(0, 13).Select(b => new VoiceEvent(b * W, W, 62)).ToList(),
            new KeptMusic(new KeptVoice?[4], 13, 13 * W),
            new CadencePlanEntry(0, CadenceGrade.Full, 50, Array.Empty<CadenceVoicePlan>()),
            new ImitationPlanEntry(0, 0, Array.Empty<ImitationEntry>()), 1, -7);

        var (newLine, newPhrases) = PairedOpening.InPlaceOfTheFirstSection(line, phrases, opening);

        Assert.Equal(new[] { (0UL, (ulong)(13 * W)), ((ulong)(13 * W), (ulong)(18 * W)) }, newPhrases);
        Assert.Equal(18, newLine.Count);
        Assert.Equal(Enumerable.Range(0, 18).Select(b => b * W), newLine.Select(e => e.StartChronons));
        Assert.Equal(line.Skip(firstSectionBars).Select(e => e.Pitch), newLine.Skip(13).Select(e => e.Pitch));
    }

    [Fact]
    public void WhatIsPlannedOverTheOpeningIsNotHandedToTheSearch_AndTheRestIs()
    {
        CadenceVoicePlan Pinned(int bar) => new(0, CadenceRole.Cantizans, CadenceDevice.None,
            new[] { new PlannedShape(bar, GivenNoteRhythm.SingleNote) }, new[] { new PlannedPitch(bar, 0, 60) });
        CadenceVoicePlan Rests(int bar) => new(1, CadenceRole.StepClose, CadenceDevice.None,
            Array.Empty<PlannedShape>(), Array.Empty<PlannedPitch>(), RestGiven: new[] { bar });
        var own = new CadencePlanEntry(0, CadenceGrade.Full, 50, new[] { Pinned(12) });
        var opening = new PairedOpening.Written(7, 13, new[] { 0, 1 }, new[] { 2, 3 }, 62, Array.Empty<VoiceEvent>(),
            new KeptMusic(new KeptVoice?[4], 13, 13 * W), own, new ImitationPlanEntry(0, 0, Array.Empty<ImitationEntry>()), 1, -7);
        var next = new CadencePlanEntry(1, CadenceGrade.Full, 57, new[] { Pinned(12), Pinned(13), Rests(12), Rests(13) });

        var all = opening.Cadences(new[] { new CadencePlanEntry(0, CadenceGrade.Full, 55, new[] { Pinned(5) }), next });
        Assert.Equal(new[] { own, next }, all);
        var given = Assert.Single(opening.CadencesToWrite(all)!);
        Assert.Equal(1, given.Phrase);
        Assert.Equal(new[] { 13 }, given.Voices.SelectMany(v => v.Pins).Select(p => p.GivenIndex));
        Assert.Equal(new[] { 13 }, given.Voices.SelectMany(v => v.RestGiven ?? Array.Empty<int>()));

        var points = new[] { new ImitationPlanEntry(0, 0, Array.Empty<ImitationEntry>()), new ImitationPlanEntry(1, 1, Array.Empty<ImitationEntry>()) };
        Assert.Equal(new[] { opening.Entries, points[1] }, opening.Points(points));
        Assert.Equal(new[] { points[1] }, opening.PointsToWrite(points));
    }

    // ── The piece ─────────────────────────────────────────────────────────────

    private static (List<IReadOnlyList<VoiceEvent>> Voices, PairedOpening.Written? Opening, bool Asked) Compose(
        string style, PolyphonyModeSignature mode, long seed)
    {
        var agent = CounterpointStyleAgentDefinition.CreateNew("Paired opening test agent",
            new List<TextureUnitEntry> { new("cf-free-above-below", 1.0, FreeVoicesAbove: 2, FreeVoicesBelow: 1) })
        with
        {
            RealizationManner = "StyleApproximation",
            DissonanceMethodId = StyleSettingsPresets.For(style)!.DissonanceMethodId,
            StyleLabel = style,
            StyleYear = 1575,
            UsesStylePresets = true,
            PlanSettings = CounterpointPlanSettings.Values.PracticeDefault with { WritingTechnique = WritingTechnique.ByLengthPitchTogether },
        };
        PairedOpening.Written? opening = null;
        bool asked = false;
        MultiVoiceComposer.ProbePairedOpening = o => { opening = o; asked = true; };
        try
        {
            var result = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), new CounterpointRequest(
                agent, seed, Mode: mode, Commissioner: new GregorianCantusFirmusCommissioner(),
                TimeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(120), _ => false), CaptureAnnotations: false));
            Assert.True(result.Success, result.Message);
            var voices = result.Piece!.Voices.Select(v => (IReadOnlyList<VoiceEvent>)v.Events).ToList();
            if (result.Piece.CantusFirmus.Count > 0) voices.Add(result.Piece.CantusFirmus);
            return (voices.OrderBy(v => v[0].StartChronons).ToList(), opening, asked);
        }
        finally
        {
            MultiVoiceComposer.ProbePairedOpening = null;
        }
    }

    // Ionian seed 3, and seed 6 in WithAShareOfNone (seed 2 in both until 2026-12-24): with the
    // imitation of ruling C203 seed 2 is not finished in 120 seconds in the ordinary build, with the
    // paired opening or without it; it is in an optimized one.
    public static TheoryData<int, PolyphonyMode, ModeAmbitus, long> Pieces => new()
    {
        { 0, PolyphonyMode.Ionian, ModeAmbitus.Authentic, 3 },
        { 5, PolyphonyMode.Aeolian, ModeAmbitus.Plagal, 1 },
        { 2, PolyphonyMode.Phrygian, ModeAmbitus.Authentic, 1 },
    };

    /// <summary>A piece whose share is 1: the four voices in their order of entry, the lower pair's
    /// notes the upper pair's an octave lower, and no harsh note between the pairs.</summary>
    [Theory]
    [MemberData(nameof(Pieces))]
    public void TheLowerPairSingsTheUpperPairsDuoAnOctaveLower_FromTheArrivalOfItsCadence(
        int letter, PolyphonyMode mode, ModeAmbitus ambitus, long seed)
    {
        var planBefore = CounterpointPlanSettings.Current;
        try
        {
            Assert.Null(StyleLibrary.Current.Change(StyleLibrary.Lassus, Share, 1.0));
            var (voices, opening, _) = Compose(StyleLibrary.Lassus, new(letter, 0, mode, ambitus), seed);
            Assert.NotNull(opening);
            int later = opening!.DuoBars - 1;
            _output.WriteLine($"duo of {opening.DuoBars} bars, entries {opening.EntryBars} apart at {opening.Interval}, opening of {opening.Bars}");

            Assert.Equal(new[] { 0, opening.EntryBars, later, later + opening.EntryBars }.Select(b => b * W), voices.Select(v => v[0].StartChronons));
            Assert.Equal(opening.Interval, voices[1][0].Pitch - voices[0][0].Pitch);
            Assert.Contains(Math.Abs(opening.Interval), new[] { 5, 7 });

            // The kept music is what the piece begins with, voice by voice; the cadences may have been
            // given their eighth notes in the finished piece.
            var kept = opening.Kept.Voices.Select(v => v!.Events).OrderBy(v => v[0].StartChronons).ToList();
            for (int pair = 0; pair < 2; pair++)
            {
                var duo = kept[pair].Where(e => e.StartChronons < opening.DuoBars * W).ToList();
                Assert.Equal(opening.DuoBars * W, duo[^1].StartChronons + duo[^1].LengthChronons);
                Assert.Equal(duo.Select(e => (e.StartChronons + later * W, e.LengthChronons, e.Pitch - 12)),
                    kept[pair + 2].Select(e => (e.StartChronons, e.LengthChronons, e.Pitch)));
            }
            for (int v = 0; v < 4; v++)
            {
                long cadence = ((v < 2 ? opening.DuoBars : opening.Bars) - 3) * W;
                List<(long, long, int)> Before(IEnumerable<VoiceEvent> sung) => sung.Where(e => e.StartChronons < cadence)
                    .Select(e => (e.StartChronons, e.LengthChronons, e.Pitch)).ToList();
                Assert.NotEmpty(Before(kept[v]));
                Assert.Equal(Before(kept[v]), Before(voices[v]));
            }

            // On every bar's beginning of the opening the voices stand in consonance over the lowest,
            // but for the held note of a suspension, which steps down.
            for (int bar = 0; bar < opening.Bars; bar++)
            {
                var sounding = kept.Select(v => (Line: v, At: Index(v, bar * W))).Where(x => x.At >= 0)
                    .Select(x => (x.Line, x.At, Note: x.Line[x.At])).ToList();
                if (sounding.Count < 2) continue;
                int lowest = sounding.Min(s => s.Note.Pitch);
                foreach (var (sung, at, note) in sounding)
                {
                    if (((note.Pitch - lowest) % 12) is 0 or 3 or 4 or 7 or 8 or 9) continue;
                    bool heldOver = note.StartChronons < bar * W && at + 1 < sung.Count && note.Pitch - sung[at + 1].Pitch is 1 or 2;
                    bool overAHeldLowest = sounding.Any(s => s.Note.Pitch == lowest && s.Note.StartChronons < bar * W
                        && s.At + 1 < s.Line.Count && s.Note.Pitch - s.Line[s.At + 1].Pitch is 1 or 2);
                    Assert.True(heldOver || overAHeldLowest, $"bar {bar}: {note.Pitch} over {lowest}");
                }
            }
        }
        finally
        {
            StyleLibrary.Current.RestoreDefaults(StyleLibrary.Lassus);
            CounterpointPlanSettings.Current = planBefore;
        }
    }

    [Fact]
    public void WithAShareOfNone_NoOpeningIsAskedFor()
    {
        var planBefore = CounterpointPlanSettings.Current;
        try
        {
            Assert.Null(StyleLibrary.Current.Change(StyleLibrary.Lassus, Share, 0.0));
            Assert.False(Compose(StyleLibrary.Lassus, new(0, 0, PolyphonyMode.Ionian, ModeAmbitus.Authentic), 6).Asked);
        }
        finally
        {
            StyleLibrary.Current.RestoreDefaults(StyleLibrary.Lassus);
            CounterpointPlanSettings.Current = planBefore;
        }
    }

    /// <summary>The note sounding at a moment, -1 for silence.</summary>
    private static int Index(IReadOnlyList<VoiceEvent> voice, long at)
    {
        for (int i = 0; i < voice.Count; i++)
            if (voice[i].StartChronons <= at && voice[i].StartChronons + voice[i].LengthChronons > at) return i;
        return -1;
    }
}
