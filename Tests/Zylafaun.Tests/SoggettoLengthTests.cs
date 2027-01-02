using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.Imitation;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Styles;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C208 (2026-12-27, his "make that one number, but make it a parameter the user can set"):
/// one number says how many notes a soggetto has. The notes cut from the given melody, the notes the
/// voices state and the notes the Navigator shows in blue are the same notes, all of them the melody's.
/// </summary>
public class SoggettoLengthTests
{
    private static readonly long W = checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE);
    private static readonly int[] WhiteKeys = { 0, 2, 4, 5, 7, 9, 11 };
    private static readonly ModeContext Dorian = new(Finalis: 62, PitchClasses: ImmutableArray.Create(WhiteKeys), AllowFicta: true);

    private static FreeVoiceSlotSpec Slot(string name, bool above, int stack, int lowest, int highest) =>
        new(name, Above: above, StackIndex: stack, new Ambitus(lowest, highest),
            SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null));

    private static readonly FreeVoiceSlotSpec[] Voices =
    {
        Slot("Voice 1", true, 2, 62, 81), Slot("Voice 2", true, 1, 55, 74),
        Slot("Voice 3", false, 1, 50, 69), Slot("Voice 4", false, 2, 43, 62),
    };

    /// <summary>A melody in minims, by step, with no two notes alike in succession.</summary>
    private static List<VoiceEvent> Melody(int notes = 120)
    {
        int[] turn = { 62, 64, 65, 67, 69, 71, 69, 67, 65, 67, 65, 64 };
        return Enumerable.Range(0, notes).Select(i => new VoiceEvent(i * W / 2, W / 2, turn[i % turn.Length])).ToList();
    }

    // B flat is counted as the letter B.
    private static int Degree(int pitch) => 7 * (pitch / 12) + Array.IndexOf(WhiteKeys, pitch % 12 == 10 ? 11 : pitch % 12);
    private static string Steps(IEnumerable<int> pitches)
    {
        var degrees = pitches.Select(Degree).ToList();
        return string.Join(" ", degrees.Skip(1).Select((d, i) => d - degrees[i]));
    }

    private static IEnumerable<int> Stated(ImitationEntry entry) =>
        entry.Pins.OrderBy(p => p.GivenIndex).ThenBy(p => p.AttackOrdinal).Select(p => p.Pitch);

    [Theory]
    [InlineData(2)] [InlineData(4)] [InlineData(5)] [InlineData(7)] [InlineData(9)] [InlineData(12)]
    public void EachSectionsSoggetto_IsThatManyNotesOfTheMelody(int tones)
    {
        var melody = Melody();
        var plan = ChantLedPlanBuilder.BuildBars(melody, Dorian, strict: false, soggettoTones: tones).Plan;
        Assert.True(plan.Points.Count >= 3);
        // The last section ends with the melody and may be too short for it.
        foreach (var point in plan.Points.Take(plan.Points.Count - 1)) Assert.Equal(tones, point.Soggetto.ToneCount);
        var source = new SoggettoSourceLine(melody, W / 4) { Plan = plan };
        for (int k = 0; k < plan.Points.Count - 1; k++)
        {
            // What the Navigator shows in blue.
            var blue = source.PhraseOfTheSoggetto(k, firstGivenIndex: 0, tonesStated: tones)!;
            Assert.Equal(tones, blue.SoggettoNoteCount);
        }
    }

    // ── C208 first amendment (2026-12-31): the program sets the number; a longer soggetto, a longer section ──

    /// <summary>Palestrina's soggetti of 4 to 9 notes in his movements for four voices (2,442 soggetti).</summary>
    private static readonly double[] PalestrinasWeights = { 41, 393, 440, 416, 393, 243 };

    [Fact]
    public void SetByTheProgram_EachSectionTakesItsOwnNumber_FromFourToNine_AsOftenAsTheWeightsSay()
    {
        var melody = Melody(4800);
        var drawn = new ChantLedPlanBuilder.SoggettoLengths(5, PalestrinasWeights);
        var plan = ChantLedPlanBuilder.BuildBars(melody, Dorian, strict: false, soggettoTones: drawn).Plan;
        // The last section ends with the melody and may be too short for its soggetto.
        var counts = plan.Points.Take(plan.Points.Count - 1).Select(p => p.Soggetto.ToneCount).ToList();
        Assert.True(counts.Count > 200, $"{counts.Count} sections");
        Assert.All(counts, c => Assert.InRange(c, 4, 9));
        double total = PalestrinasWeights.Sum();
        for (int notes = 4; notes <= 9; notes++)
        {
            double asked = PalestrinasWeights[notes - 4] / total, found = counts.Count(c => c == notes) / (double)counts.Count;
            Assert.True(Math.Abs(asked - found) < 0.08, $"{notes} notes: asked {asked:0.00}, found {found:0.00}");
        }
        // A section's number does not follow from the section before: after a soggetto of six notes
        // the numbers are as mixed as after any other.
        var afterSix = Enumerable.Range(1, counts.Count - 1).Where(i => counts[i - 1] == 6).Select(i => counts[i]).ToList();
        Assert.True(afterSix.Distinct().Count() >= 5, string.Join(" ", afterSix));
        // The same melody, the same plan.
        var again = ChantLedPlanBuilder.BuildBars(melody, Dorian, strict: false, soggettoTones: drawn).Plan;
        Assert.Equal(counts, again.Points.Take(again.Points.Count - 1).Select(p => p.Soggetto.ToneCount));
        // With the user's number every section has it, whatever the weights of the style.
        Assert.False(new ChantLedPlanBuilder.SoggettoLengths(7).Drawn);
        Assert.Equal(7, new ChantLedPlanBuilder.SoggettoLengths(7).Of(123, 4));
        Assert.Equal(5, new ChantLedPlanBuilder.SoggettoLengths(3, new double[] { 0, 1, 0, 0, 0, 0 }).Of(123, 4));
    }

    // Ruling C222: for an opening before a given melody the first section's soggetto can be held to
    // a number of notes; the other sections keep the numbers they drew, and the user's number stands.
    [Fact]
    public void TheFirstSectionsNumberCanBeHeldDown_TheOthersStayAsDrawn_AndTheUsersNumberStands()
    {
        var nine = new ChantLedPlanBuilder.SoggettoLengths(5, new double[] { 0, 0, 0, 0, 0, 1 });
        var held = nine with { FirstSectionAtMost = 6 };
        Assert.Equal(9, nine.Of(123, 0));
        Assert.Equal(6, held.Of(123, 0));
        Assert.Equal(9, held.Of(123, 1));
        Assert.Equal(9, (nine with { FirstSectionAtMost = 0 }).Of(123, 0));
        Assert.Equal(8, new ChantLedPlanBuilder.SoggettoLengths(8, FirstSectionAtMost: 6).Of(123, 0));
        var four = new ChantLedPlanBuilder.SoggettoLengths(5, new double[] { 1, 0, 0, 0, 0, 0 }) with { FirstSectionAtMost = 6 };
        Assert.Equal(4, four.Of(123, 0));
    }

    [Fact]
    public void ASectionWithALongerSoggetto_IsLonger_AndOneOfFiveNotesIsAsBefore()
    {
        var melody = Melody(2400);
        List<double> Cut(int tones, double more) => ChantLedPlanBuilder.BuildFree(melody, Dorian, strict: false, tones,
            lengths: new ChantLedPlanBuilder.SectionLengths(7, 4, 12, more)).Phrases.Select(p => (p.End - p.Start) / (double)W).ToList();
        Assert.Equal(Cut(5, 0), Cut(5, 1.5));
        Assert.Equal(Cut(4, 0), Cut(4, 1.5));
        var seven = Cut(7, 1.5);   // three measures more: 7 to 15, aimed at 10
        Assert.All(seven.SkipLast(1), b => Assert.InRange(b, 7, 15));
        Assert.InRange(seven.SkipLast(1).Average() - Cut(7, 0).SkipLast(1).Average(), 2, 4);
        Assert.Equal(new ChantLedPlanBuilder.SectionLengths(12, 9, 17, 1), new ChantLedPlanBuilder.SectionLengths(7, 4, 12, 1).For(10));
        Assert.Equal(new ChantLedPlanBuilder.SectionLengths(8, 5, 13, 0.5), new ChantLedPlanBuilder.SectionLengths(7, 4, 12, 0.5).For(7));
    }

    /// <summary>Ruling C204, thirty-seventh amendment (2027-01-01, his "The phrases seem too short"): the sections that are to be sung
    /// at half the note values are cut as many times as long as the factor says, as many of them as their part of the piece's time
    /// asks; at 1, and where no such section is asked for, the cuts are the ones made before.</summary>
    [Fact]
    public void TheSectionsSungAtHalfTheNoteValues_AreCutLonger_ByTheFactor()
    {
        var melody = Melody(2400);
        var plain = new ChantLedPlanBuilder.SectionLengths(6, 5, 9, 0);
        List<double> Cut(ChantLedPlanBuilder.SectionLengths lengths) =>
            ChantLedPlanBuilder.BuildFree(melody, Dorian, strict: false, 5, lengths: lengths).Phrases.Select(p => (p.End - p.Start) / (double)W).SkipLast(1).ToList();
        Assert.Equal(Cut(plain), Cut(plain with { QuickFactor = 1, QuickShare = 0.65 }));
        Assert.Equal(Cut(plain), Cut(plain with { QuickFactor = 2, QuickShare = 0 }));
        foreach (double factor in new[] { 2.0, 3.0 })
        {
            var cut = Cut(plain with { QuickFactor = factor, QuickShare = 0.65 });
            Assert.InRange(cut[0], 5, 9);
            var longer = cut.Where(b => b >= 6 * Math.Sqrt(factor)).ToList(); var others = cut.Where(b => b < 6 * Math.Sqrt(factor)).ToList();
            Assert.InRange(longer.Average() / others.Average(), factor * 0.75, factor * 1.25);
            Assert.InRange(longer.Sum() / 2 / (longer.Sum() / 2 + others.Sum()), 0.55, 0.75);   // their part of the time, as it sounds
        }
    }

    [Fact]
    public void TheAgentsSettingAndTheStylesWeightsTogetherSayHowManyNotes()
    {
        var settings = new ByLengthPitchTogetherWritingSettings { SoggettoToneWeightsWhereTheProgramSets = PalestrinasWeights };
        var set = ImitationPlannerOptions.PracticeDefault with { SoggettoToneCount = 8, SoggettoTonesSetByTheProgram = false };
        Assert.False(settings.SoggettoLengthsUnder(set).Drawn);
        Assert.Equal(8, settings.SoggettoLengthsUnder(set).Tones);
        Assert.True(settings.SoggettoLengthsUnder(set with { SoggettoTonesSetByTheProgram = true }).Drawn);
    }

    [Fact]
    public void TheListSoggettoTones_OffersSetByTheProgramFirst_AndKeepsTheNumberBesideIt() =>
        TestApplication.RunOnApplicationThread(() =>
        {
            var before = CounterpointPlanSettings.Current;
            CounterpointPlanSettings.Current = before with { Imitation = before.Imitation with { SoggettoToneCount = 7, SoggettoTonesSetByTheProgram = false } };
            var studio = new Zylafaun.Views.ContrapuntalStylesWindow();
            try
            {
                var offered = studio.SoggettoToneCountList.ItemsSource.Cast<object>().ToList();
                Assert.Equal("Set by the program", offered[0]);
                Assert.Equal(Enumerable.Range(2, 11).Cast<object>(), offered.Skip(1));
                Assert.Equal(7, studio.SoggettoToneCountList.SelectedItem);

                studio.SoggettoToneCountList.SelectedItem = offered[0];
                var set = studio.CapturePlanValues().Imitation;
                Assert.True(set.SoggettoTonesSetByTheProgram);
                Assert.Equal(7, set.SoggettoToneCount);

                studio.SoggettoToneCountList.SelectedItem = 10;
                var ten = studio.CapturePlanValues().Imitation;
                Assert.False(ten.SoggettoTonesSetByTheProgram);
                Assert.Equal(10, ten.SoggettoToneCount);
            }
            finally
            {
                studio.Close();
                CounterpointPlanSettings.Current = before;
            }
        });

    [Theory]
    [InlineData(5)] [InlineData(6)] [InlineData(7)]
    public void EveryVoiceStatesTheSoggettoThePlanNames_NotThePlansLine(int tones)
    {
        // The plan's line of three sections of twelve bars: four notes, then only the final.
        int[] named = { 62, 65, 64, 65, 67, 69, 67 };
        const int bars = 12;
        var line = Enumerable.Range(0, 3 * bars).Select(b => new VoiceEvent(b * W, W, b % bars < 4 ? named[b % bars] : 62)).ToList();
        var sections = Enumerable.Range(0, 3).Select(s => ((ulong)(s * bars * W), (ulong)((s + 1) * bars * W))).ToList();
        var soggetto = named.Take(tones).ToList();
        int statements = 0;
        for (long seed = 1; seed <= 40; seed++)
            foreach (var entry in ImitationPlanner.Plan(line, sections, Voices, Dorian,
                         ImitationPlannerOptions.PracticeDefault with { EntryRestsOfWholeBars = true }, seed, cantusSounds: false,
                         style: PalestrinaCorpusProfiles.Imitation with { AnswerFirstNoteChangedShare = 0 },
                         soggetti: new[] { soggetto, soggetto, soggetto }).SelectMany(p => p.Entries).Where(e => e.Pins.Count > 0))
            {
                Assert.Equal(Steps(soggetto), Steps(Stated(entry)));
                statements++;
            }
        Assert.True(statements > 40, $"{statements}");
    }

    [Theory]
    [InlineData(5, 1)] [InlineData(7, 1)]
    public void InAWholePiece_EveryStatementIsASectionsOwnNotesOfTheMelody(int tones, long seed)
    {
        var planBefore = CounterpointPlanSettings.Current;
        IReadOnlyList<ImitationPlanEntry>? points = null;
        MultiVoiceComposer.ProbeImitationRecorded = (recorded, _, _) => points = recorded;
        try
        {
            const string style = StyleSettingsPresets.Palestrina;
            var plan = CounterpointPlanSettings.Values.PracticeDefault;
            var agent = CounterpointStyleAgentDefinition.CreateNew("Soggetto length test agent",
                new List<TextureUnitEntry> { new("cf-free-above-below", 1.0, FreeVoicesAbove: 1, FreeVoicesBelow: 1) })
            with
            {
                RealizationManner = "StyleApproximation",
                DissonanceMethodId = StyleSettingsPresets.For(style)!.DissonanceMethodId,
                StyleLabel = style,
                StyleYear = 1575,
                UsesStylePresets = true,
                PlanSettings = plan with
                {
                    WritingTechnique = WritingTechnique.ByLengthPitchTogether,
                    // The user's number (a new agent stands on "Set by the program" since C222).
                    Imitation = plan.Imitation with { SoggettoToneCount = tones, SoggettoTonesSetByTheProgram = false },
                },
            };
            var result = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), new CounterpointRequest(
                agent, seed, Mode: new PolyphonyModeSignature(1, 0, PolyphonyMode.Dorian, ModeAmbitus.Authentic),
                Commissioner: new GregorianCantusFirmusCommissioner(),
                TimeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(240), _ => false), CaptureAnnotations: false));
            Assert.True(result.Success, result.Message);
            var sections = CantusTrunk.Of(result.Piece!.StructureTree!)!.PlanSections!;
            // Each section's own soggetto: the notes the Navigator shows in blue.
            var own = sections.Where(s => s.SoggettoPhrase is not null).ToDictionary(s => s.Number - 1,
                s => s.SoggettoPhrase!.Notes.Skip(s.SoggettoPhrase.SoggettoFirstNote - 1).Take(s.SoggettoPhrase.SoggettoNoteCount).Select(n => n.Pitch).ToList());
            Assert.All(own.Values, notes => Assert.InRange(notes.Count, 1, tones));
            Assert.Contains(own.Values, notes => notes.Count == tones);
            int statements = 0;
            foreach (var point in points!)
                foreach (var entry in point.Entries.Where(e => e.Pins.Count > 0))
                {
                    // Of its own section, or of the one whose soggetto it goes on with; a statement that
                    // had no room for the last notes is the soggetto's beginning.
                    var sung = Stated(entry).ToList();
                    Assert.InRange(sung.Count, Math.Min(4, tones), tones);
                    Assert.True(own.Values.Any(notes => Steps(notes.Take(sung.Count)) == Steps(sung)),
                        $"section {point.Phrase + 1}, voice {entry.Slot}: {string.Join(" ", sung)}; the sections' own: {string.Join(" | ", own.Select(s => $"{s.Key + 1}: {string.Join(" ", s.Value)}"))}");
                    statements++;
                }
            Assert.True(statements >= 4, $"{statements}");
        }
        finally
        {
            MultiVoiceComposer.ProbeImitationRecorded = null;
            CounterpointPlanSettings.Current = planBefore;
        }
    }
}
