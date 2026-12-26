using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Styles;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C206 (2026-12-26), the top voice returns to its highest note no more often than
/// Palestrina's and Lassus's: where a cadence's goal stands on that note, another voice mostly
/// takes the rising step. The planner's part of it, on two phrases that close on D; the soprano's
/// range ends on D5.
/// </summary>
public class TopVoicesHighestNoteTests
{
    private const long W = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    private static FreeVoiceSlotSpec Voice(string name, bool above, int stack, int low, int high) =>
        new(name, above, stack, new Ambitus(low, high), SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null));

    private static FreeVoiceSlotSpec[] Voices(int sopranoLow = 62, int sopranoHigh = 74, int altoLow = 57, int altoHigh = 69) => new[]
    {
        Voice("Soprano", true, 2, sopranoLow, sopranoHigh), Voice("Alto", true, 1, altoLow, altoHigh),
        Voice("Tenor", true, 0, 50, 64), Voice("Bass", false, 1, 43, 57),
    };

    private static IReadOnlyList<CadencePlanEntry> Plan(CadenceProfile? style, long seed, FreeVoiceSlotSpec[]? voices = null, bool sung = false)
    {
        var line = new List<VoiceEvent>();
        var phrases = new List<(ulong, ulong)>();
        for (int p = 0; p < 2; p++)
        {
            long at = p * 4 * W;
            foreach (var (bar, pitch) in new[] { (0, 62), (1, 65), (2, 64), (3, 62) }) line.Add(new(at + bar * W, W, pitch));
            phrases.Add(((ulong)at, (ulong)(at + 4 * W)));
        }
        return CadencePlanner.Plan(line, phrases, voices ?? Voices(),
            new ModeContext(62, ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11), AllowFicta: true),
            CadencePlannerOptions.PracticeDefault, seed: seed, cantusSounds: sung, style: style);
    }

    private static int? ClosingNote(CadencePlanEntry cadence, int slot) =>
        cadence.Voices.FirstOrDefault(v => v.Slot == slot)?.Pins.Where(p => p.ClosingTone).Select(p => (int?)p.Pitch).FirstOrDefault();

    private static CadenceVoicePlan? Rising(CadencePlanEntry cadence) => cadence.Voices.FirstOrDefault(v => v.Role == CadenceRole.Cantizans);

    [Fact]
    public void AtTheStylesShare_TheTopVoiceClosesOnItsHighestNote()
    {
        var closes = Enumerable.Range(1, 600).SelectMany(seed => Plan(PalestrinaCorpusProfiles.Cadence, seed)).ToList();
        Assert.InRange(closes.Count(c => ClosingNote(c, 0) == 74) / (double)closes.Count, 0.05, 0.11);
        for (long seed = 1; seed <= 40; seed++)
        {
            Assert.All(Plan(new CadenceProfile(TopVoiceClosesOnItsHighestNoteShare: 1), seed), c => Assert.Equal((0, 74), (Rising(c)!.Slot, ClosingNote(c, 0))));
            Assert.All(Plan(new CadenceProfile(TopVoiceClosesOnItsHighestNoteShare: 0), seed), c => Assert.NotEqual(74, ClosingNote(c, 0)));
        }
    }

    [Fact]
    public void WhereItDoesNot_TheAltoRisesByStep_AndTheTopVoiceClosesOnTheThirdOrTheFifth()
    {
        var tops = new List<int?>();
        for (long seed = 1; seed <= 200; seed++)
            foreach (var cadence in Plan(new CadenceProfile(TopVoiceClosesOnItsHighestNoteShare: 0), seed))
            {
                var rising = Rising(cadence)!;
                Assert.Equal((1, 62), (rising.Slot, rising.Pins.Single(p => p.ClosingTone).Pitch));
                Assert.Contains(rising.Pins, p => p.Pitch == 61);
                // No two voices are planned to close on one pitch.
                var closing = cadence.Voices.SelectMany(v => v.Pins).Where(p => p.ClosingTone).Select(p => p.Pitch).ToList();
                Assert.Equal(closing.Count, closing.Distinct().Count());
                tops.Add(ClosingNote(cadence, 0));
            }
        Assert.All(tops, top => Assert.Contains(top, new int?[] { 65, 66, 69 }));   // F, F sharp at the end of the piece, A
        Assert.True(tops.Count(t => t is 65 or 66) > tops.Count(t => t == 69) && tops.Contains(69));
    }

    [Fact]
    public void WhereItsRangeHoldsTheLowerOctave_ItRisesThereAtTheStylesShare()
    {
        var wide = Voices(sopranoLow: 59);
        CadenceProfile Style(double share) => new(TopVoiceClosesOnItsHighestNoteShare: 0, TopVoiceRisesToTheLowerOctaveShare: share);
        for (long seed = 1; seed <= 40; seed++)
        {
            Assert.All(Plan(Style(1), seed, wide), c => Assert.Equal((0, 62), (Rising(c)!.Slot, ClosingNote(c, 0))));
            Assert.All(Plan(Style(0), seed, wide), c => Assert.Equal(1, Rising(c)!.Slot));
        }
    }

    [Fact]
    public void NothingChanges_WhereTheRangeEndsAboveTheGoal_OrTheMelodyIsSung_OrTheStyleGivesNoCadenceValues()
    {
        static string Text(IEnumerable<CadencePlanEntry> plans) => string.Join(" | ", plans.Select(c => string.Join("; ",
            c.Voices.Select(v => $"{v.Slot} {v.Role} {string.Join(",", v.Pins.Select(p => p.Pitch))}"))));
        var never = new CadenceProfile(TopVoiceClosesOnItsHighestNoteShare: 0);
        var always = new CadenceProfile(TopVoiceClosesOnItsHighestNoteShare: 1);
        for (long seed = 1; seed <= 40; seed++)
        {
            Assert.Equal(Text(Plan(always, seed, Voices(sopranoHigh: 76))), Text(Plan(never, seed, Voices(sopranoHigh: 76))));
            Assert.Equal(Text(Plan(always, seed, sung: true)), Text(Plan(never, seed, sung: true)));
            Assert.All(Plan(null, seed), c => Assert.Equal(74, ClosingNote(c, 0)));
        }
    }
}
