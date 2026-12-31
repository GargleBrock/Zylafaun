using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.NoteRoles;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Dialogs;
using Interval = Zylafaun.Services.Generators.Counterpoint.ParallelInterval;

namespace Zylafaun.Tests;

/// <summary>
/// Rulings C218 and D605: early organum and the drone with their own alternation, voices and
/// intervals, Audax, and the window Drone and Early Organum. The tests that compose skip themselves
/// where the melody store holds no chant to take as a template.
/// </summary>
public class DroneAndOrganumTests
{
    private const long Crotchet = (long)(ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4);

    // ── the intervals ───────────────────────────────────────────────────────

    [Fact]
    public void TheIntervals_HaveTheirNamesAndSizes()
    {
        Assert.Equal(new[] { "Unison", "Fourth below", "Fifth below", "Octave below", "Fourth above", "Fifth above", "Octave above" },
            ParallelIntervals.Choices(audax: false).Select(ParallelIntervals.NameOf));
        Assert.Equal(new[] { 0, -5, -7, -12, 5, 7, 12 }, ParallelIntervals.Choices(audax: false).Select(ParallelIntervals.Semitones));
        var audax = ParallelIntervals.Choices(audax: true).Where(ParallelIntervals.IsAudax).ToList();
        Assert.Equal(new[] { -1, -2, -3, -4, -6, -8, -9, -10, -11, 1, 2, 3, 4, 6, 8, 9, 10, 11 }, audax.Select(ParallelIntervals.Semitones));
        Assert.Equal("Minor third below", ParallelIntervals.NameOf(Interval.MinorThirdBelow));
        Assert.Equal("Tritone above", ParallelIntervals.NameOf(Interval.TritoneAbove));
    }

    [Theory]
    [InlineData(null, Interval.FifthBelow)]
    [InlineData(null, Interval.FifthBelow, Interval.OctaveBelow, Interval.FourthAbove)] // the treatise's four voices
    [InlineData(null, Interval.FifthBelow, Interval.FourthAbove, Interval.OctaveAbove)] // men and boys
    [InlineData(null, Interval.Unison, Interval.FourthBelow)]
    [InlineData("a fourth below and the voice a fifth below", Interval.FourthBelow, Interval.FifthBelow)]
    [InlineData("a fourth below and the voice a fourth above", Interval.OctaveBelow, Interval.FourthBelow, Interval.FourthAbove)]
    [InlineData("minor third below is outside the style", Interval.MinorThirdBelow)]
    [InlineData("from one to 3 added voices")]
    [InlineData("from one to 3 added voices", Interval.Unison, Interval.Unison, Interval.Unison, Interval.Unison)]
    public void OnlyPerfectIntervals_UnlessAudaxIsOn(string? refusal, params Interval[] voices)
    {
        if (refusal is null) Assert.Null(ParallelIntervals.Refusal(voices, audax: false));
        else Assert.Contains(refusal, ParallelIntervals.Refusal(voices, audax: false));
        Assert.Equal(voices.Length is 1 or 2 or 3, ParallelIntervals.Refusal(voices, audax: true) is null);
    }

    [Fact]
    public void AVoice_KeepsItsIntervalUnderEveryNote_ButForTheFourthBelow()
    {
        var chant = new[] { 62, 64, 65, 67, 71, 69, 67, 64, 62 }.Select((p, i) => new VoiceEvent(i * Crotchet, Crotchet, p)).ToList();
        foreach (var interval in ParallelIntervals.Choices(audax: true).Where(i => i != Interval.FourthBelow))
            Assert.Equal(chant.Select(n => n with { Pitch = n.Pitch + ParallelIntervals.Semitones(interval) }),
                EarlyOrganumWriter.Voice(chant, interval, new OrganumProfile(), aboveTheTreatise: 12));
        // Under E and B the fourth is a tritone: the chant's own note.
        var fourth = EarlyOrganumWriter.Voice(chant, Interval.FourthBelow, new OrganumProfile(), aboveTheTreatise: 12);
        Assert.All(fourth.Zip(chant), pair => Assert.Contains(pair.Second.Pitch - pair.First.Pitch, new[] { 0, 5 }));
        Assert.Contains(fourth.Zip(chant), pair => pair.Second.Pitch - pair.First.Pitch == 5);
        Assert.Equal(64, fourth[1].Pitch);
    }

    // ── where the added voices are heard ────────────────────────────────────

    /// <summary>The first and the last phrase are always the chant alone.</summary>
    [Theory]
    [InlineData(1, null)]
    [InlineData(2, null)]
    [InlineData(3, "-O-")]
    [InlineData(4, "-OO-")]
    [InlineData(5, "-O-O-")]
    [InlineData(6, "-O-OO-")]
    [InlineData(7, "-O-O-O-")]
    public void EveryOtherPhrase_BeginsAndEndsWithTheChantAlone(int phrases, string? sung)
    {
        var notes = Enumerable.Range(0, phrases).SelectMany(p => new[] { p, p }).ToList();
        var others = ChoirPassages.EveryOther(notes);
        if (sung is null) { Assert.Null(others); return; }
        Assert.Equal(string.Concat(sung.Select(c => new string(c, 2))), string.Concat(others!.Select(o => o ? 'O' : '-')));
    }

    /// <summary>The verses are sung with the added voices, but for a part of theirs that opens or closes the piece.</summary>
    [Theory]
    [InlineData("---|OOO|OO-|---", "---|OOO|OO-|---")] // antiphon, a verse whose last word is the choir's, antiphon
    [InlineData("OOO|OO-|---", "---|OO-|---")]         // begins with a verse
    [InlineData("---|OOO|OOO", "---|OOO|---")]         // ends with one
    [InlineData("OOO|OOO", null)]                      // nothing is left
    public void VersesOnly_BeginsAndEndsWithTheChantAlone(string soloists, string? sung)
    {
        long at = 0;
        var chant = new List<VoiceEvent>();
        foreach (char c in soloists)
        {
            if (c != '|') chant.Add(new VoiceEvent(at, Crotchet, 62));
            at += Crotchet; // a part ends with a crotchet's rest
        }
        var verses = ChoirPassages.InVerses(chant, soloists.Where(c => c != '|').Select(c => c == 'O').ToList());
        if (sung is null) { Assert.Null(verses); return; }
        Assert.Equal(sung.Replace("|", ""), string.Concat(verses!.Select(o => o ? 'O' : '-')));
        // The voice is written for each run of notes in organum by itself.
        var starts = chant.Where((_, i) => verses![i]).Select(n => n.StartChronons).ToHashSet();
        Assert.Equal(sung.Split('|', '-').Where(r => r.Length > 0),
            EarlyOrganumWriter.Parts(chant).SelectMany(p => EarlyOrganumWriter.Sung(p, starts)).Select(r => new string('O', r.Count)));
    }

    /// <summary>On the generator's own chants: the phrases are the recipe's, though rests as long as theirs
    /// also stand inside them, and each passage is made of whole phrases.</summary>
    [Fact]
    public void AGeneratedChant_IsDividedByItsOwnPhrasesAndVerses()
    {
        ICantusFirmusCommissioner commissioner = new GregorianCantusFirmusCommissioner();
        foreach (int number in new[] { 1, 4, 5, 8 })
        {
            var (mode, ambitus) = PolyphonyModeSignature.OfNumber(number)!.Value;
            var chant = commissioner.CommissionPseudoMetric(
                CounterpointRequest.ModeContextOf(new PolyphonyModeSignature((int)mode + 1, 0, mode, ambitus)),
                ambitus, ContrapuntalCapabilities.ModalTwoVoice, 3);
            if (chant is null) return;
            var notes = MultiVoiceComposer.ReadCfEvents(chant).OrderBy(n => n.StartChronons).ToList();
            var phrases = PhraseSpanExtractor.Extract(chant);
            var others = ChoirPassages.Of(chant, ChoirAlternation.EveryOtherPhrase);
            var verses = ChoirPassages.Of(chant, ChoirAlternation.VersesOnly);
            Assert.Null(others.Refusal);
            Assert.Null(verses.Refusal);
            Assert.Null(ChoirPassages.Of(chant, ChoirAlternation.Throughout).Notes);
            foreach (var division in new[] { others.Notes!, verses.Notes! })
            {
                Assert.Equal(notes.Count, division.Count);
                Assert.False(division[0] || division[^1]);
            }
            foreach (var phrase in phrases)
            {
                var inPhrase = others.Notes!.Where((_, i) => (ulong)notes[i].StartChronons >= phrase.Span.Start
                    && (ulong)notes[i].StartChronons < phrase.Span.Start + phrase.Span.Duration).ToList();
                Assert.Single(inPhrase.Distinct());
                Assert.Equal(phrase.RunIndex > 0 && phrase.RunIndex < phrases.Count - 1
                    && (phrase.RunIndex % 2 == 1 || phrase.RunIndex == phrases.Count - 2), inPhrase[0]);
            }
        }
    }

    [Fact]
    public void TheDrone_IsKeptToItsPassages()
    {
        var chant = Enumerable.Range(0, 8).Select(i => new VoiceEvent(i * 10, 8, 62)).ToList();
        var held = new[] { new VoiceEvent(0, 78, 50) };
        Assert.Equal(new[] { new VoiceEvent(20, 28, 50), new VoiceEvent(60, 8, 50) },
            DroneWriter.InPassages(held, chant, new HashSet<long> { 20, 30, 40, 60 }));
        // A drone that stops inside a passage stops there.
        Assert.Equal(new[] { new VoiceEvent(20, 5, 50) },
            DroneWriter.InPassages(new[] { new VoiceEvent(0, 25, 50) }, chant, new HashSet<long> { 20, 30 }));
    }

    // ── the pieces ──────────────────────────────────────────────────────────

    private static bool NoChants => StoreCfTestSource.FirstWellFormedMetricCf() is null;

    private static DroneAndOrganumRequest Organum(ChoirAlternation alternation, bool audax, params Interval[] voices) =>
        new(StyleSettingsPresets.EarlyOrganum, 1, new DroneAndOrganumSettings(alternation, voices), Audax: audax);

    private static List<VoiceEvent> ChantOf(CounterpointAgentDeployment.DeploymentResult result) =>
        result.Piece!.CantusFirmus.OrderBy(n => n.StartChronons).ToList();

    [Theory]
    [InlineData(ChoirAlternation.Throughout, false, new[] { Interval.FifthBelow })]
    [InlineData(ChoirAlternation.EveryOtherPhrase, false, new[] { Interval.OctaveAbove, Interval.FifthBelow })]
    [InlineData(ChoirAlternation.VersesOnly, false, new[] { Interval.FifthBelow, Interval.OctaveBelow, Interval.FourthAbove })]
    [InlineData(ChoirAlternation.VersesOnly, false, new[] { Interval.Unison })]
    [InlineData(ChoirAlternation.VersesOnly, true, new[] { Interval.MinorThirdBelow, Interval.MajorSecondAbove })]
    public void EachVoice_FollowsTheChantAtItsInterval_AndIsSilentElsewhere(ChoirAlternation alternation, bool audax, Interval[] voices)
    {
        if (NoChants) return;
        var plan = CounterpointPlanSettings.Current;
        var result = DroneAndOrganumComposer.Compose(Organum(alternation, audax, voices));
        Assert.True(result.Success, result.Message);
        Assert.Same(plan, CounterpointPlanSettings.Current);
        Assert.Contains(ParallelIntervals.NameOf(voices[0]).ToLowerInvariant(), result.Message);
        Assert.Equal(audax, result.Message.Contains("Audax"));

        var chant = ChantOf(result);
        var division = ChoirPassages.Of(result.CantusFirmusUsed!, ChoirAlternation.Throughout).Notes;
        Assert.Null(division);
        Assert.Equal(voices.Length, result.Piece!.Voices.Count);
        var starts = result.Piece.Voices[0].Events.Select(n => n.StartChronons).ToHashSet();
        if (alternation == ChoirAlternation.Throughout) Assert.Equal(chant.Count, starts.Count);
        else
        {
            Assert.InRange(starts.Count, 20, chant.Count - 20);
            Assert.DoesNotContain(chant[0].StartChronons, starts);
            Assert.DoesNotContain(chant[^1].StartChronons, starts);
        }
        var pitches = chant.ToDictionary(n => n.StartChronons, n => (n.Pitch, n.LengthChronons));
        var distances = new List<int>();
        foreach (var voice in result.Piece.Voices)
        {
            Assert.Equal(starts, voice.Events.Select(n => n.StartChronons).ToHashSet());
            Assert.All(voice.Events, n => Assert.Equal(pitches[n.StartChronons].LengthChronons, n.LengthChronons));
            distances.Add(Assert.Single(voice.Events.Select(n => n.Pitch - pitches[n.StartChronons].Pitch).Distinct()));
        }
        Assert.Equal(voices.Select(ParallelIntervals.Semitones).OrderBy(d => d), distances.OrderBy(d => d));

        // No voice comes to the chant's own note from another: no occursus, a unison throughout included.
        Assert.All(CompositionCadences.Read(result.Assembled!.Composition), s => Assert.Equal(NoteCadenceKind.Clausula, s.Cadence.Kind));

        // The piece keeps the agent, with its own settings and Audax.
        var stored = StoredStyleValues.AgentOf(result.Piece.StructureTree.Generator)!;
        Assert.Equal(voices, stored.DroneAndOrganum!.Intervals);
        Assert.Equal(alternation, stored.DroneAndOrganum.Alternation);
        Assert.Equal(audax, stored.Audax);
        Assert.Contains("Early organum, Dorian, 1", result.Assembled.Composition.Title);
    }

    /// <summary>His "it should join the chant in unison at each breath and wherever a perfect fourth is not
    /// available" (2026-12-30), in the pieces the window makes. Sung by men, so the chant stands in the
    /// treatise's own register, where B and the lower E have no perfect fourth below them.</summary>
    [Fact]
    public void TheFourthBelow_JoinsTheChantAtEveryBreath_AndWhereThereIsNoPerfectFourth()
    {
        if (NoChants) return;
        for (int mode = 1; mode <= 8; mode++)
        {
            var result = DroneAndOrganumComposer.Compose(Organum(ChoirAlternation.Throughout, false, Interval.FourthBelow) with { ModeNumber = mode });
            Assert.True(result.Success, result.Message);
            var added = result.Piece!.Voices.Single().Events.ToDictionary(n => n.StartChronons, n => n.Pitch);
            int fourths = 0, breaths = 0;
            foreach (var part in EarlyOrganumWriter.Parts(ChantOf(result)))
            {
                // A part mostly on B or E takes no organum: the whole of it is the chant alone.
                if (!added.ContainsKey(part[0].StartChronons))
                {
                    Assert.DoesNotContain(part, n => added.ContainsKey(n.StartChronons));
                    continue;
                }
                breaths++;
                Assert.Equal(part[^1].Pitch, added[part[^1].StartChronons]);
                foreach (var note in part)
                {
                    int below = note.Pitch - added[note.StartChronons];
                    Assert.Contains(below, new[] { 0, 5 });
                    if (note.Pitch is 52 or 59) Assert.Equal(0, below);
                    if (below == 5) fourths++;
                }
            }
            Assert.True(breaths > 1 && fourths > 0, $"Mode {mode}: {breaths} breaths, {fourths} fourths.");
        }
    }

    [Fact]
    public void TheSameSeed_IsTheSameChant_WhateverTheVoices()
    {
        if (NoChants) return;
        var pieces = new[]
        {
            Organum(ChoirAlternation.Throughout, false, Interval.FifthBelow),
            Organum(ChoirAlternation.VersesOnly, true, Interval.TritoneAbove, Interval.MajorSeventhBelow),
            new DroneAndOrganumRequest(StyleSettingsPresets.Drone, 1, new DroneAndOrganumSettings()),
        }.Select(r => DroneAndOrganumComposer.Compose(r)).ToList();
        Assert.All(pieces, p => Assert.True(p.Success, p.Message));
        Assert.All(pieces, p => Assert.Equal(ChantOf(pieces[0]).Select(n => (n.StartChronons, n.LengthChronons, n.Pitch)),
            ChantOf(p).Select(n => (n.StartChronons, n.LengthChronons, n.Pitch))));
    }

    [Theory]
    [InlineData(ChoirAlternation.EveryOtherPhrase, DroneSounding.Held)]
    [InlineData(ChoirAlternation.VersesOnly, DroneSounding.Held)]
    [InlineData(ChoirAlternation.VersesOnly, DroneSounding.Breathing)]
    [InlineData(ChoirAlternation.VersesOnly, DroneSounding.Reiterated)]
    public void TheDrone_IsHeardInItsPassagesOnly(ChoirAlternation alternation, DroneSounding sounding)
    {
        if (NoChants) return;
        var result = DroneAndOrganumComposer.Compose(new DroneAndOrganumRequest(StyleSettingsPresets.Drone, 1,
            new DroneAndOrganumSettings(alternation, Sounding: sounding), Audax: true));
        Assert.True(result.Success, result.Message);
        Assert.Contains($"a {sounding.ToString().ToLowerInvariant()} drone, in", result.Message);
        Assert.False(StoredStyleValues.AgentOf(result.Piece!.StructureTree.Generator)!.Audax); // the drone has nothing Audax yet
        // The passages are those of early organum on the same chant.
        var organum = DroneAndOrganumComposer.Compose(Organum(alternation, false, Interval.FifthBelow));
        var sung = organum.Piece!.Voices.Single().Events.Select(n => n.StartChronons).ToHashSet();
        var drone = result.Piece!.Voices.Single().Events;
        Assert.All(drone, n => Assert.Equal(50, n.Pitch));
        foreach (var note in ChantOf(result))
            Assert.Equal(sung.Contains(note.StartChronons),
                drone.Any(d => d.StartChronons <= note.StartChronons && d.StartChronons + d.LengthChronons > note.StartChronons));
        if (sounding == DroneSounding.Reiterated) Assert.Equal(sung.Count, drone.Count);
    }

    // ── who sings (ruling C219) ─────────────────────────────────────────────

    [Theory]
    [InlineData(62, SungBy.Men, -12)] // D4, where the generator makes Dorian
    [InlineData(53, SungBy.Men, 0)]   // F3, where it makes Lydian
    [InlineData(67, SungBy.Men, -12)]
    [InlineData(69, SungBy.Men, -12)] // A4 to A3
    [InlineData(60, SungBy.Men, 0)]   // C4 stays
    [InlineData(61, SungBy.Men, 0)]
    [InlineData(38, SungBy.Men, 12)]
    [InlineData(62, SungBy.WomenAndBoys, 0)]
    [InlineData(53, SungBy.WomenAndBoys, 12)]
    [InlineData(86, SungBy.WomenAndBoys, -24)]
    public void TheChant_IsMovedByWholeOctavesToItsSingers(int final, SungBy sungBy, int shift) =>
        Assert.Equal(shift, ChantRegister.Shift(final, sungBy));

    [Theory]
    [InlineData(Interval.FifthBelow)]
    [InlineData(Interval.FourthBelow)] // its rule reads the treatise's own register
    public void WomenAndBoys_SingTheMensPieceAnOctaveHigher(Interval interval)
    {
        if (NoChants) return;
        for (int mode = 1; mode <= 8; mode++)
        {
            var men = Organum(ChoirAlternation.Throughout, false, interval) with { ModeNumber = mode };
            var low = DroneAndOrganumComposer.Compose(men);
            var high = DroneAndOrganumComposer.Compose(men with { Settings = men.Settings with { SungBy = SungBy.WomenAndBoys } });
            Assert.True(low.Success && high.Success, low.Message + high.Message);
            Assert.InRange(low.CantusFirmusUsed!.FinalisMidi!.Value, 50, 55);
            Assert.Equal(low.CantusFirmusUsed.FinalisMidi, ChantOf(low)[^1].Pitch);
            Assert.Equal(ChantOf(low).Select(n => (n.StartChronons, n.LengthChronons, n.Pitch + 12)),
                ChantOf(high).Select(n => (n.StartChronons, n.LengthChronons, n.Pitch)));
            Assert.Equal(low.Piece!.Voices[0].Events.Select(n => (n.StartChronons, n.Pitch + 12)),
                high.Piece!.Voices[0].Events.Select(n => (n.StartChronons, n.Pitch)));
            Assert.Equal(CompositionCadences.Read(low.Assembled!.Composition).Count, CompositionCadences.Read(high.Assembled!.Composition).Count);
        }
    }

    [Fact]
    public void TheDrone_StandsOnTheChantsFinal()
    {
        if (NoChants) return;
        foreach (int mode in new[] { 2, 5 })
            foreach (var sungBy in Enum.GetValues<SungBy>())
            {
                var result = DroneAndOrganumComposer.Compose(new DroneAndOrganumRequest(StyleSettingsPresets.Drone, 1,
                    new DroneAndOrganumSettings(SungBy: sungBy), ModeNumber: mode));
                Assert.True(result.Success, result.Message);
                Assert.All(result.Piece!.Voices.Single().Events, n => Assert.Equal(ChantOf(result)[^1].Pitch, n.Pitch));
                // It is no voice that comes to meet the chant.
                var cadences = CompositionCadences.Read(result.Assembled!.Composition);
                Assert.NotEmpty(cadences);
                Assert.All(cadences, s => Assert.Equal(NoteCadenceKind.Clausula, s.Cadence.Kind));
            }
    }

    /// <summary>His "Allow that with a warning box" (2026-12-30): below E2 the piece is composed, and warned of.</summary>
    [Fact]
    public void AVeryLowVoice_IsComposedAndWarnedOf()
    {
        if (NoChants) return;
        string? Warned(int mode, SungBy sungBy, params Interval[] voices)
        {
            var request = Organum(ChoirAlternation.Throughout, false, voices) with { ModeNumber = mode };
            var result = DroneAndOrganumComposer.Compose(request with { Settings = request.Settings with { SungBy = sungBy } });
            Assert.True(result.Success, result.Message);
            string? warning = DroneAndOrganumComposer.Warning(result);
            Assert.Equal(result.Piece!.Voices.SelectMany(v => v.Events).Min(n => n.Pitch) < 40, warning is not null);
            return warning;
        }
        Assert.Null(Warned(1, SungBy.Men, Interval.FifthBelow));
        Assert.Contains("goes down to C2. Most basses sing no lower than E2.", Warned(1, SungBy.Men, Interval.OctaveBelow));
        Assert.Contains("goes down to D2.", Warned(2, SungBy.Men, Interval.FifthBelow));
        Assert.Null(Warned(2, SungBy.WomenAndBoys, Interval.OctaveBelow));
        Assert.Null(DroneAndOrganumComposer.Warning(DroneAndOrganumComposer.Compose(Organum(ChoirAlternation.Throughout, false, Interval.MinorThirdAbove))));
    }

    /// <summary>A saved melody goes to the same octave; the melody itself is not changed.</summary>
    [Fact]
    public void ASavedMelody_IsMovedToo_AndStaysAsItIsInTheStore()
    {
        var line = new[] { 69, 71, 72, 71, 69 }.Select((p, i) => new VoiceEvent(i * 2 * Crotchet, 2 * Crotchet, p)).ToList();
        var melody = CounterpointAgentApplication.MelodyAssetOf(line, (ulong)(10 * Crotchet),
            new PolyphonyModeSignature(6, 0, PolyphonyMode.Aeolian, ModeAmbitus.Authentic), "A drawn melody");
        var result = DroneAndOrganumComposer.Compose(Organum(ChoirAlternation.Throughout, false, Interval.FifthBelow) with { Chant = melody });
        Assert.True(result.Success, result.Message);
        Assert.Equal(new[] { 57, 59, 60, 59, 57 }, ChantOf(result).Select(n => n.Pitch));
        Assert.Equal(line.Select(n => n.Pitch), MultiVoiceComposer.ReadCfEvents(melody).Select(n => n.Pitch));

        // An agent that does not say who sings leaves the chant where it is.
        var agent = DroneAndOrganumComposer.AgentFor(Organum(ChoirAlternation.Throughout, false, Interval.FifthBelow)) with { DroneAndOrganum = null };
        var deployed = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), new CounterpointRequest(agent, 1, GivenMelody: melody));
        Assert.True(deployed.Success, deployed.Message);
        Assert.Equal(line.Select(n => n.Pitch), ChantOf(deployed).Select(n => n.Pitch));
    }

    [Theory]
    [InlineData(ChoirAlternation.VersesOnly, "does not say which of its parts are verses")]
    [InlineData(ChoirAlternation.EveryOtherPhrase, "fewer than three phrases")]
    public void AMelodyThatCannotBeDivided_IsRefusedInWords(ChoirAlternation alternation, string says)
    {
        var line = new[] { 62, 64, 65, 67, 65, 64, 62 }.Select((p, i) => new VoiceEvent(i * 2 * Crotchet, 2 * Crotchet, p)).ToList();
        var melody = CounterpointAgentApplication.MelodyAssetOf(line, (ulong)(14 * Crotchet),
            new PolyphonyModeSignature(1, 0, PolyphonyMode.Dorian, ModeAmbitus.Authentic), "A drawn melody");
        foreach (var request in new[]
                 {
                     Organum(alternation, false, Interval.FifthBelow) with { Chant = melody },
                     new DroneAndOrganumRequest(StyleSettingsPresets.Drone, 1, new DroneAndOrganumSettings(alternation), melody),
                 })
        {
            var result = DroneAndOrganumComposer.Compose(request);
            Assert.False(result.Success);
            Assert.Contains(says, result.Message);
            Assert.True(DroneAndOrganumComposer.Compose(request with { Settings = request.Settings with { Alternation = default } }).Success);
        }
    }

    [Fact]
    public void WhatIsOutsideTheStyle_IsRefusedWithoutAudax()
    {
        var request = Organum(ChoirAlternation.Throughout, false, Interval.MajorThirdAbove);
        Assert.Contains("Audax", DroneAndOrganumComposer.Refusal(request));
        Assert.False(DroneAndOrganumComposer.Compose(request).Success);
        Assert.Null(DroneAndOrganumComposer.Refusal(request with { Audax = true }));
        // The agent's own deployment refuses it too, whoever asks.
        var agent = DroneAndOrganumComposer.AgentFor(request with { Audax = true }) with { Audax = false };
        var deployed = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), new CounterpointRequest(agent, 1,
            Commissioner: new GregorianCantusFirmusCommissioner()));
        Assert.False(deployed.Success);
        if (!NoChants) Assert.Contains("outside the style", deployed.Message);
    }

    [Fact]
    public void AnAgent_IsSavedWithItsIntervalsByName_AndOtherAgentsAsBefore()
    {
        var agent = DroneAndOrganumComposer.AgentFor(Organum(ChoirAlternation.EveryOtherPhrase, true, Interval.MinorSixthBelow, Interval.Unison));
        string json = JsonSerializer.Serialize(CounterpointStyleAgentDto.FromDefinition(agent));
        Assert.Contains("\"MinorSixthBelow\"", json);
        Assert.Contains("\"EveryOtherPhrase\"", json);
        var back = JsonSerializer.Deserialize<CounterpointStyleAgentDto>(json)!.ToDefinition();
        Assert.True(back.Audax);
        Assert.Equal(new[] { Interval.MinorSixthBelow, Interval.Unison }, back.DroneAndOrganum!.Intervals);
        Assert.Equal((0, 2), CounterpointPieceAbstraction.FreeVoiceCountsOf(back));

        var other = agent with { DroneAndOrganum = null, Audax = false };
        var options = new JsonSerializerOptions { DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull };
        string plain = JsonSerializer.Serialize(CounterpointStyleAgentDto.FromDefinition(other), options);
        Assert.DoesNotContain("Audax", plain);
        Assert.DoesNotContain("DroneAndOrganum", plain);
    }

    // ── the window ──────────────────────────────────────────────────────────

    [Fact]
    public void TheWindow_AsksForWhatItShows() => OnStaThread(() =>
    {
        var window = new DroneAndOrganumWindow();
        try
        {
            T Part<T>(string name) where T : class => (T)window.FindName(name);
            var style = Part<DropList>("StyleList");
            var voices = Part<DropList>("VoicesList");
            var second = Part<DropList>("SecondVoiceList");
            var third = Part<DropList>("ThirdVoiceList");
            var fourth = Part<DropList>("FourthVoiceList");
            var sounding = Part<DropList>("SoundingList");
            var audax = Part<System.Windows.Controls.Primitives.ToggleButton>("AudaxButton");
            void Pick(DropList list, string entry)
            {
                Assert.Contains(entry, list.Items.Cast<string>());
                list.SelectedItem = entry;
                Raise(window, list);
            }
            void Click(System.Windows.Controls.Primitives.ToggleButton button)
            {
                button.IsChecked = button.IsChecked != true;
                button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            }

            // As it opens: two voices, a fifth below, throughout.
            var asked = window.Gather();
            Assert.Equal((StyleSettingsPresets.EarlyOrganum, 1, false), (asked.Style, asked.ModeNumber, asked.Audax));
            Assert.Null(asked.Chant);
            Assert.Equal(ChoirAlternation.Throughout, asked.Settings.Alternation);
            Assert.Equal(new[] { Interval.FifthBelow }, asked.Settings.Intervals);
            Assert.True(second.IsEnabled);
            Assert.False(third.IsEnabled || fourth.IsEnabled || sounding.IsEnabled);
            Assert.Equal(SungBy.Men, asked.Settings.SungBy);
            var sungBy = Part<DropList>("SungByList");
            Assert.Equal(new[] { "Men", "Women and boys" }, sungBy.Items.Cast<string>());
            Pick(sungBy, "Women and boys");
            Assert.Equal(SungBy.WomenAndBoys, window.Gather().Settings.SungBy);
            Pick(sungBy, "Men");
            Assert.Equal(new[] { "Throughout", "Every other phrase", "Verses only" }, Part<DropList>("AlternationList").Items.Cast<string>());
            Assert.Equal(new[] { "Dorian", "Hypodorian", "Phrygian", "Hypophrygian", "Lydian", "Hypolydian", "Mixolydian", "Hypomixolydian" },
                Part<DropList>("ModeList").Items.Cast<string>());
            Picture(window, "organum");

            Pick(voices, "Four voices");
            Assert.True(third.IsEnabled && fourth.IsEnabled);
            asked = window.Gather();
            Assert.Equal(new[] { Interval.FifthBelow, Interval.OctaveBelow, Interval.FourthAbove }, asked.Settings.Intervals);
            Assert.Null(DroneAndOrganumComposer.Refusal(asked));

            // Audax adds to the lists; turned off, a voice takes its last interval of the style again.
            Assert.Equal(7, second.Items.Count);
            Pick(second, "Octave above");
            Click(audax);
            Assert.Equal(25, second.Items.Count);
            Assert.Equal("Octave above", second.SelectedItem);
            Pick(second, "Minor third below");
            Pick(third, "Fourth below");
            asked = window.Gather();
            Assert.True(asked.Audax);
            Assert.Equal(new[] { Interval.MinorThirdBelow, Interval.FourthBelow, Interval.FourthAbove }, asked.Settings.Intervals);
            Picture(window, "audax");
            Click(audax);
            Assert.Equal(new[] { Interval.OctaveAbove, Interval.FourthBelow, Interval.FourthAbove }, window.Gather().Settings.Intervals);

            // The seed: a phrase is a seed too, and an empty box is given one.
            var seed = Part<TextBox>("SeedBox");
            seed.Text = "42";
            Assert.Equal(42, window.Gather().Seed);
            seed.Text = "";
            Assert.True(window.Gather().Seed > 0);
            Assert.NotEqual("", seed.Text);

            // The drone has no voices of its own and nothing Audax.
            Pick(style, StyleSettingsPresets.Drone);
            Assert.True(sounding.IsEnabled);
            Assert.False(voices.IsEnabled || second.IsEnabled || third.IsEnabled || fourth.IsEnabled || audax.IsEnabled);
            Pick(sounding, "Breathing");
            asked = window.Gather();
            Assert.Null(asked.Settings.Intervals);
            Assert.Equal((StyleSettingsPresets.Drone, DroneSounding.Breathing, false), (asked.Style, asked.Settings.Sounding, asked.Audax));
            Picture(window, "drone");
        }
        finally { window.Close(); }
    });

    /// <summary>What a pick by the user raises, which a test's assignment does not.</summary>
    private static void Raise(DroneAndOrganumWindow window, DropList list) =>
        typeof(DroneAndOrganumWindow).GetMethod(list.Name + "_SelectedItemChanged",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.Invoke(window, new object?[] { list, EventArgs.Empty });

    /// <summary>With DRONE_AND_ORGANUM_PICTURES a folder, the window as it stands is drawn there.</summary>
    private static void Picture(Window window, string name)
    {
        new WindowInteropHelper(window).EnsureHandle();
        window.ApplyTemplate();
        var frame = (FrameworkElement)VisualTreeHelper.GetChild(window, 0);
        frame.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        frame.Arrange(new Rect(frame.DesiredSize));
        frame.UpdateLayout();
        // Every list shows its longest entry whole.
        foreach (var list in Lists(frame))
            foreach (string entry in list.Items.Cast<string>())
            {
                var text = new TextBlock { Text = entry, FontFamily = list.FontFamily, FontSize = list.FontSize };
                text.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                if (list.Name != "ChantList") // his melodies' names may be longer
                    Assert.True(text.DesiredSize.Width + 8 <= list.ActualWidth, $"'{entry}' in {list.Name}, {list.ActualWidth} wide");
            }
        if (Environment.GetEnvironmentVariable("DRONE_AND_ORGANUM_PICTURES") is not { Length: > 0 } folder) return;
        Directory.CreateDirectory(folder);
        var picture = new RenderTargetBitmap((int)(frame.ActualWidth * 2), (int)(frame.ActualHeight * 2), 192, 192, PixelFormats.Pbgra32);
        picture.Render(frame);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(picture));
        using var file = File.Create(Path.Combine(folder, name + ".png"));
        png.Save(file);
    }

    private static IEnumerable<DropList> Lists(DependencyObject under)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(under); i++)
        {
            var child = VisualTreeHelper.GetChild(under, i);
            if (child is DropList list) yield return list;
            else foreach (var inner in Lists(child)) yield return inner;
        }
    }

    private static void OnStaThread(Action body)
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                if (Application.Current is null)
                {
                    var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                    foreach (string name in new[] { "Colors", "ButtonStyles", "ComboBoxStyles", "ScrollBarStyles", "DialogLite", "ChantSectionGroupBox" })
                        app.Resources.MergedDictionaries.Add(new ResourceDictionary
                        {
                            Source = new Uri($"pack://application:,,,/Zylafaun;component/Styles/{name}.xaml", UriKind.Absolute),
                        });
                }
                body();
            }
            catch (Exception ex) { error = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error is not null) throw new Xunit.Sdk.XunitException(error.ToString());
    }
}
