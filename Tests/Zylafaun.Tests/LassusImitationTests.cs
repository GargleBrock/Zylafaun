using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Xunit.Abstractions;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.Imitation;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C203 (2026-12-24), Lassus's imitation: the values by which a point of imitation is laid
/// to the half bar, its answers stand at any interval, a soggetto is carried on into the next
/// section and through its cadence, and the voices generated first leave its notes clear. The
/// planner of the points alone on four sections of eight bars, and the search on one statement;
/// how much imitation the pieces then have is measured, not tested.
/// </summary>
public class LassusImitationTests
{
    private readonly ITestOutputHelper _output;
    public LassusImitationTests(ITestOutputHelper output) => _output = output;

    private static readonly long W = checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE);
    private static readonly int[] WhiteKeys = { 0, 2, 4, 5, 7, 9, 11 };
    private static readonly long[] Seeds = Enumerable.Range(1, 60).Select(s => (long)s).ToArray();

    private static ModeContext DDorian() => new(Finalis: 62, PitchClasses: ImmutableArray.Create(WhiteKeys), AllowFicta: true);

    private static FreeVoiceSlotSpec Slot(string name, bool above, int stack, int lowest, int highest) =>
        new(name, Above: above, StackIndex: stack, new Ambitus(lowest, highest),
            SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null));

    private static FreeVoiceSlotSpec[] Voices() => new[]
    {
        Slot("Voice 1", true, 2, 62, 79), Slot("Voice 2", true, 1, 55, 72),
        Slot("Voice 3", false, 1, 50, 67), Slot("Voice 4", false, 2, 43, 60),
    };

    private static readonly int[] Line =
    {
        62, 65, 64, 62, 60, 62, 64, 62,
        69, 67, 65, 64, 62, 64, 65, 64,
        67, 69, 71, 72, 71, 69, 67, 65,
        62, 64, 65, 67, 65, 64, 64, 62,
    };
    private const int SectionBars = 8;

    private static List<VoiceEvent> Bars() => Line.Select((pitch, i) => new VoiceEvent(i * W, W, pitch)).ToList();

    /// <summary>Lassus's figures with every section a point of imitation, so that each test below has a
    /// point to look at in every section; the share he ships (C203 second amendment) has its own test.</summary>
    private static readonly ImitationProfile His = LassusProfiles.Imitation with { SectionsWithAPointShare = 1 };

    /// <summary>At each section's end a cadence of the highest and the lowest voice; the two between are free.</summary>
    private static List<CadencePlanEntry> Cadences() => Enumerable.Range(0, Line.Length / SectionBars).Select(p =>
    {
        int last = SectionBars * (p + 1) - 1;
        CadenceVoicePlan Of(int slot, CadenceRole role, int before, int arrival) => new(slot, role, CadenceDevice.None,
            new[] { new PlannedShape(last - 1, GivenNoteRhythm.SingleNote), new PlannedShape(last, GivenNoteRhythm.SingleNote) },
            new[] { new PlannedPitch(last - 1, 0, before), new PlannedPitch(last, 0, arrival, ClosingTone: true) });
        return new CadencePlanEntry(p, CadenceGrade.Full, 62,
            new[] { Of(0, CadenceRole.Cantizans, 73, 74), Of(3, CadenceRole.Basizans, 57, 50) });
    }).ToList();

    private const int SoggettoTones = 5;

    private static IReadOnlyList<ImitationPlanEntry> Plan(ImitationProfile style, long seed, bool runPast = false, bool cadences = false) =>
        ImitationPlanner.Plan(Bars(),
            Enumerable.Range(0, Line.Length / SectionBars)
                .Select(s => ((ulong)(s * SectionBars * W), (ulong)((s + 1) * SectionBars * W))).ToList(),
            Voices(), DDorian(), ImitationPlannerOptions.PracticeDefault with { EntryRestsOfWholeBars = true, SoggettoToneCount = SoggettoTones },
            seed, cantusSounds: false, cadencePlans: cadences ? Cadences() : null, style: style, statementsRunPastTheCadence: runPast);

    /// <summary>The notes a statement plans: start and length in crotchets from the piece's start.</summary>
    private static List<(int Start, int Length, int Pitch)> Notes(ImitationEntry entry)
    {
        var shapes = entry.Shapes.ToDictionary(s => s.GivenIndex, s => s.Shape);
        return entry.Pins.OrderBy(p => p.GivenIndex).ThenBy(p => p.AttackOrdinal).Select(pin =>
        {
            int bar = 4 * pin.GivenIndex;
            if (!shapes.TryGetValue(pin.GivenIndex, out var shape)) return (bar, 4, pin.Pitch);
            if (shape == GivenNoteRhythm.RestThenNote) return (bar + 2, 2, pin.Pitch);
            var (at, length) = ImitationPlanner.QuartersOf(shape)![Math.Max(0, pin.AttackOrdinal)];
            return (bar + at, length, pin.Pitch);
        }).ToList();
    }

    private static int Degree(int pitch) => 7 * (pitch / 12) + Array.IndexOf(WhiteKeys, pitch % 12);
    private static string Steps(IEnumerable<int> pitches)
    {
        var degrees = pitches.Select(Degree).ToList();
        return string.Join(" ", degrees.Skip(1).Select((d, i) => d - degrees[i]));
    }

    private static string AsText(IEnumerable<ImitationPlanEntry> plans) => string.Join("\n", plans.SelectMany(p => p.Entries.Select(e =>
        $"{p.Phrase} voice {e.Slot} at {e.EntryGivenIndex} rest {e.RestMinims} {e.EntryAtBarMiddle}: "
        + string.Join(" ", e.Shapes.Select(s => $"{s.GivenIndex}{s.Shape}")) + " | "
        + string.Join(" ", e.Pins.Select(n => $"{n.GivenIndex}.{n.AttackOrdinal}={n.Pitch}")))));

    /// <summary>Each answer of a point with the statement before it, over all the seeds.</summary>
    private static List<(ImitationEntry Before, ImitationEntry Answer)> Answers(ImitationProfile style, bool runPast = false) =>
        Seeds.SelectMany(seed => Plan(style, seed, runPast)).SelectMany(p => p.Entries.Zip(p.Entries.Skip(1))).ToList();

    private static SoggettoHeadRhythmWeights Only(int fourMinims = 0, int dotted = 0, int heldOver = 0) =>
        SoggettoHeadRhythmWeights.None with { FourMinims = fourMinims, DottedMinimCrotchetTwoMinims = dotted, MinimSemibreveTwoMinims = heldOver };

    // ── The plan ─────────────────────────────────────────────────────────────

    [Fact]
    public void PalestrinasOwnFigures_AsShipped()
    {
        // C203 first amendment: counted in his 7,330 points, and fitted to them.
        var palestrina = PalestrinaCorpusProfiles.Imitation;
        Assert.Equal((true, true, true, 0.4, 0.75, 143, 0.16),
            (palestrina.SoggettoNotesKeptClear, palestrina.StatementsRunPastTheCadence, palestrina.RoomForASecondStatement,
             palestrina.SoggettoCarriedOnShare, palestrina.PointEntersAtBarMiddleShare, palestrina.EntryOtherIntervalWeight, palestrina.AnswerFirstNoteChangedShare));
        Assert.Equal(new[] { 492, 675, 610, 607, 523, 375 }, palestrina.EntryHalfLagWeights);
        Assert.Equal(new[] { 0, 500, 1500 }, palestrina.VoicesStatingWeights.FourVoices);
        // Ruling C205: counted by the place in the bar, 1,677 phrases from its start and 5,358 from its middle.
        Assert.Equal(new SoggettoHeadRhythmWeights(302, 16, 276, 176, 187, 2, 88, 1, 76, 13, 11, 40, 1, 0, 0, 43, 85, 152, 23, 2, 184), palestrina.HeadRhythmWeights);
        Assert.Equal(new SoggettoHeadRhythmWeights(1054, 975, 145, 37, 8, 161, 12, 14, 234, 108, 362, 690, 215, 2, 60, 604, 207, 87, 188, 195, 0), palestrina.HeadRhythmWeightsFromBarMiddle);
    }

    [Fact]
    public void WithTheValuesOff_NoEntryBeginsAtTheMiddleOfABar()
    {
        var palestrina = ImitationWithTheValuesOff.Palestrinas;
        // The three that are read only with the entries at the middle of a bar.
        var unread = palestrina with { EntryHalfLagWeights = new[] { 9, 9, 9, 9, 9, 9 }, EntryOtherIntervalWeight = 500, AnswerFirstNoteChangedShare = 1 };
        foreach (long seed in Seeds)
        {
            var plan = Plan(palestrina, seed);
            Assert.Equal(AsText(plan), AsText(Plan(unread, seed)));
            Assert.DoesNotContain(plan.SelectMany(p => p.Entries), e => e.EntryAtBarMiddle);
        }
    }

    [Fact]
    public void OnlyAShareOfTheSectionsIsAPoint_AndTheOthersKeepTheirRestsAndEntries()
    {
        // C203 second amendment: as shipped, 0.56 of the sections after the first; Palestrina and Gesualdo, every one.
        Assert.Equal((true, 0.56, false), (LassusProfiles.Imitation.StatementsMovedToAnotherPitch,
            LassusProfiles.Imitation.SectionsWithAPointShare, LassusProfiles.Imitation.StuckVoiceRestsEarly));
        Assert.Equal((1.0, true), (PalestrinaCorpusProfiles.Imitation.SectionsWithAPointShare, PalestrinaCorpusProfiles.Imitation.StuckVoiceRestsEarly));
        Assert.Equal((1.0, true), (GesualdoProfiles.Imitation.SectionsWithAPointShare, GesualdoProfiles.Imitation.StuckVoiceRestsEarly));

        int later = 0, withAPoint = 0;
        foreach (long seed in Seeds)
        {
            var every = Plan(His, seed);
            var shipped = Plan(LassusProfiles.Imitation, seed);
            // The same sections, the same voices entering at the same places after the same rests.
            Assert.Equal(every.Select(p => (p.Phrase, p.FirstGivenIndex)), shipped.Select(p => (p.Phrase, p.FirstGivenIndex)));
            foreach (var (all, his) in every.Zip(shipped))
            {
                Assert.Equal(all.Entries.Select(e => (e.Slot, e.EntryGivenIndex, e.RestMinims, e.EntryAtBarMiddle)),
                    his.Entries.Select(e => (e.Slot, e.EntryGivenIndex, e.RestMinims, e.EntryAtBarMiddle)));
                bool stated = his.Entries.Any(e => e.Pins.Count > 0);
                if (his.FirstGivenIndex == 0) { Assert.Equal(AsText(new[] { all }), AsText(new[] { his })); continue; }
                later++;
                if (stated) { withAPoint++; Assert.Equal(AsText(new[] { all }), AsText(new[] { his })); }
                else
                    // No statement, no other pitch for one; a voice that enters at the middle of its bar still rests its first half.
                    Assert.All(his.Entries, e => Assert.True(e.Pins.Count == 0 && e.BreathTones.Count == 0 && e.OtherPitches is null
                        && (e.EntryAtBarMiddle
                            ? e.Shapes.Count == 1 && e.Shapes[0].GivenIndex == e.EntryGivenIndex && e.Shapes[0].Shape == GivenNoteRhythm.RestThenNote
                            : e.Shapes.Count == 0)));
            }
        }
        _output.WriteLine($"{withAPoint} of {later} later sections are points of imitation");
        Assert.InRange(withAPoint / (double)later, 0.46, 0.66);
    }

    [Fact]
    public void AnAnswerIsTheWholeSoggetto_AndEveryNoteOfTheStatementsAgrees()
    {
        int answers = 0, together = 0;
        foreach (long seed in Seeds)
        {
            var plan = Plan(His, seed, runPast: true);
            foreach (var point in plan)
            {
                foreach (var answer in point.Entries.Skip(1))
                {
                    Assert.Equal(SoggettoTones, answer.Pins.Count);
                    Assert.Equal(Steps(Notes(point.Entries[0]).Select(n => n.Pitch)), Steps(Notes(answer).Select(n => n.Pitch)));
                    answers++;
                }
            }
            var stated = plan.SelectMany(p => p.Entries).Select(e => (e.Slot, Notes: Notes(e))).ToList();
            for (int a = 0; a < stated.Count; a++)
                for (int b = a + 1; b < stated.Count; b++)
                    foreach (var one in stated[a].Notes)
                        foreach (var other in stated[b].Notes)
                        {
                            if (one.Start >= other.Start + other.Length || other.Start >= one.Start + one.Length) continue;
                            Assert.NotEqual(stated[a].Slot, stated[b].Slot);
                            Assert.True(Math.Abs(one.Pitch - other.Pitch) % 12 is 0 or 3 or 4 or 7 or 8 or 9,
                                $"seed {seed}: {one.Pitch} against {other.Pitch} at crotchet {Math.Max(one.Start, other.Start)}");
                            together++;
                        }
        }
        _output.WriteLine($"{answers} answers; {together} pairs of notes sounding together");
        Assert.True(answers > 100 && together > 100);
    }

    [Fact]
    public void APointEntersAtTheMiddleOfTheBar_AtTheStylesShare_AndNeverTheFirst()
    {
        double Share(double value)
        {
            var style = His with { HeadRhythmWeights = Only(fourMinims: 1), PointEntersAtBarMiddleShare = value };
            var points = Seeds.SelectMany(seed => Plan(style, seed)).ToList();
            Assert.All(points.Where(p => p.Phrase == 0), p => Assert.False(p.Entries[0].EntryAtBarMiddle));
            var inside = points.Where(p => p.Phrase > 0).Select(p => p.Entries[0]).ToList();
            foreach (var entry in inside.Where(e => e.EntryAtBarMiddle && e.Pins.Count > 0))
                Assert.Equal((2, 2), (Notes(entry)[0].Start % 4, Notes(entry)[0].Length));
            return inside.Count(e => e.EntryAtBarMiddle) / (double)inside.Count;
        }
        Assert.Equal(1.0, Share(1));
        Assert.Equal(0.0, Share(1e-9));
        Assert.InRange(Share(0.5), 0.35, 0.65);
    }

    [Fact]
    public void TheDistancesBetweenTheEntries_AreTheStyles_HalfABarAmongThem()
    {
        double Halves(int[] whole, int[] halves)
        {
            var style = His with { EntryLagWeights = whole, EntryHalfLagWeights = halves, AnswerFirstNoteChangedShare = 0 };
            var apart = Answers(style).Select(a => Notes(a.Answer)[0].Start - Notes(a.Before)[0].Start).ToList();
            Assert.All(apart, d => Assert.True(d > 0 && d % 2 == 0));
            return apart.Count(d => d % 4 == 2) / (double)apart.Count;
        }
        int[] none = new int[6], even = { 1, 1, 1, 0, 0, 0 };
        double wholeOnly = Halves(even, none), halfOnly = Halves(none, even);
        _output.WriteLine($"at half a bar: {wholeOnly:0.00} of the answers with whole distances, {halfOnly:0.00} with the others");
        // Where a statement cannot stand at its own distance it stands a minim or two later or earlier.
        Assert.True(wholeOnly < 0.4 && halfOnly > 0.6);
    }

    [Theory]
    [InlineData(1, 0, 0, 0, new[] { 0 })]
    [InlineData(0, 1, 0, 0, new[] { 5, 7 })]
    [InlineData(0, 0, 1, 0, new[] { 5, 7 })]
    [InlineData(0, 0, 0, 1, new[] { 1, 2, 3, 4, 8, 9, 10, 11 })]
    public void TheAnswersStandAtTheIntervalsTheStyleWeighs(int octave, int fourth, int fifth, int other, int[] expected)
    {
        var style = His with { EntryOctaveWeight = octave, EntryFourthWeight = fourth, EntryFifthWeight = fifth, EntryOtherIntervalWeight = other };
        var found = Answers(style).Select(a => Math.Abs(Notes(a.Answer)[0].Pitch - Notes(a.Before)[0].Pitch) % 12).ToList();
        _output.WriteLine(string.Join(" ", found.GroupBy(i => i).OrderBy(g => g.Key).Select(g => $"{g.Key}:{g.Count()}")));
        Assert.True(found.Count >= 20);
        Assert.All(found, i => Assert.Contains(i, expected));
    }

    [Fact]
    public void AnAnswersFirstNoteAlone_HasAnotherLength_AtTheStylesShare()
    {
        double Changed(double share)
        {
            var style = His with { HeadRhythmWeights = Only(fourMinims: 1), AnswerFirstNoteChangedShare = share };
            int changed = 0, all = 0;
            foreach (var (_, answer) in Answers(style))
            {
                var lengths = Notes(answer).Select(n => n.Length).ToList();
                Assert.All(lengths.Skip(1), l => Assert.Equal(2, l));
                Assert.True(lengths[0] is 2 or 4);
                all++;
                if (lengths[0] == 4) changed++;
            }
            return changed / (double)all;
        }
        Assert.Equal(0.0, Changed(0));
        double always = Changed(1);
        _output.WriteLine($"changed at a share of 1: {always:0.00}");
        Assert.True(always > 0.4);   // the others: where only the soggetto's own rhythm can stand
    }

    [Fact]
    public void ASoggettoWithADottedMinim_BeginsWithItsBar_AndOneHeldOverTheMiddle_BeginsThere()
    {
        var dotted = Seeds.SelectMany(seed => Plan(His with { HeadRhythmWeights = Only(dotted: 1) }, seed)).SelectMany(p => p.Entries)
            .Where(e => e.Pins.Count == 5).Select(Notes).ToList();
        var firstPoint = new List<List<(int Start, int Length, int Pitch)>>();
        var held = new List<List<(int Start, int Length, int Pitch)>>();
        foreach (var point in Seeds.SelectMany(seed => Plan(His with { HeadRhythmWeights = Only(heldOver: 1), AnswerFirstNoteChangedShare = 0 }, seed)))
            (point.Phrase == 0 ? firstPoint : held).AddRange(point.Entries.Where(e => e.Pins.Count == 5).Select(Notes));
        _output.WriteLine($"{dotted.Count} dotted, {held.Count} from the middle, {firstPoint.Count} in the first point");
        Assert.True(dotted.Count >= 20 && held.Count >= 20 && firstPoint.Count >= 20);
        Assert.All(dotted, n => Assert.Equal("0: 3 1 2 2 2", $"{n[0].Start % 4}: {string.Join(" ", n.Select(x => x.Length))}"));
        Assert.All(held, n => Assert.Equal("2: 2 4 2 2 2", $"{n[0].Start % 4}: {string.Join(" ", n.Select(x => x.Length))}"));
        // No piece begins in the middle of a bar: its first soggetto has even minims.
        Assert.All(firstPoint, n => Assert.Equal("2 2 2 2 2", string.Join(" ", n.Select(x => x.Length))));
    }

    [Fact]
    public void ASectionWithoutASoggettoOfItsOwn_StatesTheOneBefore()
    {
        foreach (long seed in Seeds)
        {
            foreach (var point in Plan(His with { SoggettoCarriedOnShare = 1 }, seed))
                foreach (var entry in point.Entries.Where(e => e.Pins.Count == 5))
                    Assert.Equal(Steps(Line.Take(5)), Steps(Notes(entry).Select(n => n.Pitch)));
            foreach (var point in Plan(His with { SoggettoCarriedOnShare = 0 }, seed))
                foreach (var entry in point.Entries.Where(e => e.Pins.Count == 5))
                    Assert.Equal(Steps(Line.Skip(SectionBars * point.Phrase).Take(5)), Steps(Notes(entry).Select(n => n.Pitch)));
        }
    }

    [Fact]
    public void ALateStatement_RunsThroughTheCadence_OnlyWhereTheStyleHasIt()
    {
        List<ImitationEntry> Past(bool runPast) => Seeds.SelectMany(seed => Plan(His, seed, runPast, cadences: true))
            .SelectMany(p => p.Entries.Where(e => e.Pins.Any(n => n.GivenIndex >= SectionBars * (p.Phrase + 1)))).ToList();
        Assert.Empty(Past(false));
        var past = Past(true);
        _output.WriteLine($"{past.Count} statements run past their cadence");
        Assert.True(past.Count >= 5);
        // Not by the two voices that make the cadence; and nobody sings on past the piece's last.
        Assert.All(past, e => Assert.Contains(e.Slot, new[] { 1, 2 }));
        Assert.All(past.SelectMany(e => e.Pins), n => Assert.True(n.GivenIndex < Line.Length));
    }

    // ── The soggetto's design ─────────────────────────────────────────────────

    [Fact]
    public void ARhythmAndADistanceAreDrawn_ThatLeaveRoomForASecondStatement()
    {
        int[] soggetto = { 62, 65, 64, 62, 60 };
        const int room = 5;
        int Beyond(bool roomForTwo) => Seeds.Select(seed => SoggettoImitationDesign.Draw(seed, soggetto, WhiteKeys, room, His with { RoomForASecondStatement = roomForTwo }))
            .Count(d => SoggettoImitationDesign.NotesNeeded(d.HeadRhythm, soggetto.Length) + (d.LagMinims + 1) / 2 > room);
        Assert.Equal(0, Beyond(true));
        Assert.True(Beyond(false) > 0);
    }

    [Theory]
    [InlineData(new[] { 2, 2, 2, 2 }, false, false, false)]
    [InlineData(new[] { 3, 1, 2, 2 }, true, false, true)]    // a dotted minim: with the bar
    [InlineData(new[] { 4, 2, 2, 2 }, false, false, true)]
    [InlineData(new[] { 2, 4, 2, 2 }, false, true, false)]   // a semibreve second: from the bar's middle
    [InlineData(new[] { 2, 3, 1, 2 }, true, true, false)]
    public void WhereInTheBarARhythmCanBegin(int[] rhythm, bool crotchets, bool onlyMiddle, bool onlyStart) =>
        Assert.Equal((crotchets, onlyMiddle, onlyStart), (SoggettoImitationDesign.HasCrotchets(rhythm),
            SoggettoImitationDesign.OnlyFromBarMiddle(rhythm), SoggettoImitationDesign.OnlyFromBarStart(rhythm)));

    // ── The search ───────────────────────────────────────────────────────────

    [Fact]
    public void TheVoiceGeneratedFirst_LeavesTheSoggettosNotesClear()
    {
        // The lower voice is to state five minims from bar 4 on; the upper voice is generated first.
        int[] given = { 62, 64, 62, 62, 62, 60, 62, 64, 65, 64, 62 };
        var line = given.Select((pitch, i) => new VoiceEvent(i * W, W, pitch)).ToList();
        int[] soggetto = { 50, 53, 52, 53, 50 };
        var plans = new List<ImitationPlanEntry>
        {
            new(Phrase: 0, FirstGivenIndex: 0, Entries: new[]
            {
                new ImitationEntry(Slot: 1, PreStatement: false, BreathTones: Array.Empty<BreathTone>(), EntryGivenIndex: 4,
                    Shapes: new[] { new PlannedShape(4, GivenNoteRhythm.TwoNotes), new PlannedShape(5, GivenNoteRhythm.TwoNotes), new PlannedShape(6, GivenNoteRhythm.TwoNotes) },
                    Pins: soggetto.Select((pitch, i) => new PlannedPitch(4 + i / 2, i % 2, pitch)).ToArray(), RestMinims: 2),
            }),
        };
        (int Clashes, int Whole, int Solved) Over(bool keptClear)
        {
            int clashes = 0, whole = 0, solved = 0;
            for (long seed = 1; seed <= 24; seed++)
            {
                var outcome = new JointVoiceSearchEngine(new SonorityPolicy(Tension: _ => 0.0, TensionWithout: (_, _) => 0.0, Limit: 8.2)).Solve(
                    new JointVoiceSearchRequest(new List<FixedVoiceSpec> { new("Cantus", line, JudgePairwise: true) },
                        new List<FreeVoiceSlotSpec> { Slot("Above", true, 1, 66, 80), Slot("Below", false, 1, 43, 60) },
                        new List<(ulong, ulong)> { (0UL, (ulong)(given.Length * W)) }, DDorian(), RuleWeights.None, Seed: seed,
                        ImitationPlans: plans, SoggettoNotesKeptClear: keptClear));
                if (outcome is not JointVoiceSearchSuccess success) continue;
                solved++;
                var below = success.Voices.Single(v => !v.Slot.Above).Events;
                var above = success.Voices.Single(v => v.Slot.Above).Events.OrderBy(e => e.StartChronons).ToList();
                var stated = soggetto.Select((pitch, i) => (Start: 4 * W + i * W / 2, End: 4 * W + (i + 1) * W / 2, Pitch: pitch)).ToList();
                if (!stated.All(s => below.Any(e => e.StartChronons == s.Start && e.Pitch == s.Pitch))) continue;
                whole++;
                foreach (var s in stated)
                    for (int i = 0; i < above.Count; i++)
                    {
                        var e = above[i];
                        long end = e.StartChronons + e.LengthChronons;
                        if (e.StartChronons >= s.End || end <= s.Start) continue;
                        if (Math.Abs(e.Pitch - s.Pitch) % 12 is 0 or 3 or 4 or 7 or 8 or 9) continue;
                        // A crotchet that passes by step inside the soggetto's note.
                        if (e.LengthChronons <= W / 4 && e.StartChronons > s.Start && end <= s.End && i > 0 && i + 1 < above.Count
                            && Math.Abs(e.Pitch - above[i - 1].Pitch) is 1 or 2 && Math.Abs(above[i + 1].Pitch - e.Pitch) is 1 or 2) continue;
                        // A suspension: held from before the soggetto's note, and down by step.
                        if (e.StartChronons < s.Start && i + 1 < above.Count && above[i + 1].StartChronons == end && e.Pitch - above[i + 1].Pitch is 1 or 2) continue;
                        clashes++;
                    }
            }
            return (clashes, whole, solved);
        }
        var clear = Over(true);
        var before = Over(false);
        _output.WriteLine($"kept clear: {clear}; not: {before}");
        Assert.Equal((0, 24), (clear.Clashes, clear.Solved));
        Assert.True(clear.Whole >= 18 && clear.Whole > before.Whole && before.Clashes > 0);
    }
}
