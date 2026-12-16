using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C150 (2026-11-21): a style's data names, mode by mode, the procedure that writes
/// the piece's last close. These pin the table the Late Renaissance polyphony style carries, the
/// names, and what the planner does under MajorThirdFirst: the last sonority always holds
/// the major third, the voice taking it is drawn at his shares, its plan is binding, the
/// lowest voice never falls back to the fifth, and nothing changes inside the piece, with
/// the chant sounding, or under LowestVoiceFirst. E Phrygian unless a test says otherwise.
/// </summary>
public class LastCloseProcedureTests
{
    private static readonly ImmutableArray<int> WhiteKeys = ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11);
    private static readonly ModeContext EPhrygian = new(Finalis: 64, PitchClasses: WhiteKeys, AllowFicta: true);

    private static readonly long W =
        checked((long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE);

    private static FreeVoiceSlotSpec Florid(string name, bool above, int stack, int low, int high) =>
        new(name, Above: above, StackIndex: stack, new Ambitus(low, high),
            SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null));

    /// <summary>Four voices: the top (slot 0), the second from the top (slot 1), the voice
    /// just above the lowest (slot 2), the lowest (slot 3).</summary>
    private static readonly FreeVoiceSlotSpec[] Slots =
    {
        Florid("Free voice 3 (above)", true, 3, 66, 81),
        Florid("Free voice 2 (above)", true, 2, 60, 74),
        Florid("Free voice 1 (above)", true, 1, 52, 67),
        Florid("Free voice 1 (below)", false, 1, 43, 60),
    };

    private static readonly ThirdVoiceShares HisPhrygianVoices = new(15, 1, 19);

    /// <summary>A chant of semibreves E E D E, in one phrase or two.</summary>
    private static IReadOnlyList<CadencePlanEntry> Plan(
        LastCloseProcedure procedure, long seed = 1, LastBassWays? ways = null, double? thirdShare = 1.0,
        bool cantusSounds = false, bool twoPhrases = false, ThirdVoiceShares? voices = null,
        FreeVoiceSlotSpec[]? slots = null)
    {
        var notes = new[] { 64, 64, 62, 64 };
        var cf = new List<VoiceEvent>();
        var phrases = new List<(ulong, ulong)>();
        int phraseCount = twoPhrases ? 2 : 1;
        for (int p = 0; p < phraseCount; p++)
        {
            long start = p * 4 * W;
            for (int i = 0; i < 4; i++) cf.Add(new VoiceEvent(start + i * W, W, notes[i]));
            phrases.Add(((ulong)start, (ulong)(start + 4 * W)));
        }
        return CadencePlanner.Plan(cf, phrases, slots ?? Slots, EPhrygian, CadencePlannerOptions.PracticeDefault,
            seed, cantusSounds: cantusSounds, lastSonorityMajorThirdShare: thirdShare,
            lastBassWays: ways ?? PalestrinaLastBassWays.Phrygian,
            lastCloseProcedure: procedure, lastThirdVoice: voices ?? HisPhrygianVoices);
    }

    private static bool ClosesOnTheMajorThird(CadenceVoicePlan voice) =>
        voice.Pins.Any(p => p.ClosingTone && ((p.Pitch - 64) % 12 + 12) % 12 == 4);

    private static string Told(CadencePlanEntry entry) => string.Join("; ", entry.Voices.OrderBy(v => v.Slot)
        .Select(v => $"{v.Slot} {v.Role} {v.Device} {v.Binding} " + string.Join(",", v.Pins.Select(p => $"{p.GivenIndex}:{p.AttackOrdinal}:{p.Pitch}:{p.ClosingTone}"))));

    // ── The table the style carries ──────────────────────────────────────────

    [Fact]
    public void LateRenaissancePolyphony_NamesTheProcedureModeByMode()
    {
        var cadence = StyleSettingsPresets.For(StyleSettingsPresets.LateRenaissancePolyphony)!.CadenceProfile!;
        Assert.Equal(LastCloseProcedure.MajorThirdFirst, cadence.LastCloseProcedureFor("Phrygian"));
        foreach (string mode in new[] { "Dorian", "Lydian", "Mixolydian", "Aeolian", "Ionian" })
            Assert.Equal(LastCloseProcedure.LowestVoiceFirst, cadence.LastCloseProcedureFor(mode));
        // A mode no line names, and a piece that carries no mode name.
        Assert.Equal(LastCloseProcedure.LowestVoiceFirst, cadence.LastCloseProcedureFor("Locrian"));
        Assert.Equal(LastCloseProcedure.LowestVoiceFirst, cadence.LastCloseProcedureFor(null));
        Assert.Null(cadence.LastCloseLineFor(null));
        // His figure for the voice that holds the Phrygian third: the top voice in 15 of 35.
        Assert.Equal(new ThirdVoiceShares(15, 1, 19), cadence.LastCloseLineFor("Phrygian")!.ThirdVoice);
        Assert.Equal(6, PalestrinaLastCloseProcedures.ByMode.Count);
    }

    [Fact]
    public void AStyleMayCarryItsOwnTable()
    {
        var own = PalestrinaCorpusProfiles.Cadence with
        {
            LastCloseProcedures = new[] { new LastCloseProcedureLine("Dorian", LastCloseProcedure.MajorThirdFirst) },
        };
        Assert.Equal(LastCloseProcedure.MajorThirdFirst, own.LastCloseProcedureFor("Dorian"));
        Assert.Equal(LastCloseProcedure.LowestVoiceFirst, own.LastCloseProcedureFor("Phrygian"));   // its table has no such line
    }

    [Fact]
    public void AProceduresName_IsTheSameWordsInLowerCaseWithHyphens()
    {
        Assert.Equal("lowest-voice-first", LastCloseProcedureNames.IdOf(LastCloseProcedure.LowestVoiceFirst));
        Assert.Equal("major-third-first", LastCloseProcedureNames.IdOf(LastCloseProcedure.MajorThirdFirst));
        foreach (var procedure in Enum.GetValues<LastCloseProcedure>())
            Assert.Equal(procedure, LastCloseProcedureNames.Named(LastCloseProcedureNames.IdOf(procedure)));
        Assert.Null(LastCloseProcedureNames.Named("third-first"));
        Assert.Null(LastCloseProcedureNames.Named(null));
    }

    [Fact]
    public void TheThirdVoicesShare_IsReadByItsPlaceFromTheTop()
    {
        Assert.Equal(15, HisPhrygianVoices.At(0));
        Assert.Equal(1, HisPhrygianVoices.At(1));
        Assert.Equal(19, HisPhrygianVoices.At(2));
        Assert.Equal(19, HisPhrygianVoices.At(4));   // every place from the third down
    }

    // ── The planner under MajorThirdFirst ────────────────────────────────────

    [Fact]
    public void TheLastSonorityAlwaysHoldsTheMajorThird_InOneVoice_WhosePlanIsBinding()
    {
        // The mode's share says never, and so does every way's: the procedure does not draw.
        var never = PalestrinaLastBassWays.Phrygian with { ThirdFromTheFifth = 0, ThirdFromTheFourth = 0, ThirdByStep = 0 };
        for (long seed = 1; seed <= 60; seed++)
        {
            var entry = Plan(LastCloseProcedure.MajorThirdFirst, seed, never, thirdShare: 0.0).Single();
            var third = Assert.Single(entry.Voices, ClosesOnTheMajorThird);
            Assert.True(third.Binding);
            Assert.NotEqual(3, third.Slot);                                              // never the lowest voice
            Assert.DoesNotContain(entry.Voices, v => v.Binding && v != third);
            Assert.Equal((true), CadencePlanner.LastCloseAsked(new[] { entry }, 0)!.Value.ThirdPlanned);
        }
    }

    [Fact]
    public void TheThirdComesDownTheSemitoneFromTheFourth_AsHisPhrygianVoicesDo()
    {
        int fromTheFourth = 0, n = 200;
        for (long seed = 1; seed <= n; seed++)
        {
            var third = Plan(LastCloseProcedure.MajorThirdFirst, seed).Single().Voices.Single(ClosesOnTheMajorThird);
            int close = third.Pins.Single(p => p.ClosingTone).Pitch;
            var approach = third.Pins.Single(p => !p.ClosingTone);
            Assert.Contains(approach.Pitch - close, new[] { 1, 0 });                     // A, or the G sharp itself
            if (approach.Pitch - close == 1) fromTheFourth++;
        }
        // His 29 of 30; ours a little under, since the voice just above the lowest holds the
        // G sharp where the lowest voice's own approach is the A it would have come from.
        Assert.InRange(fromTheFourth / (double)n, 0.80, 1.0);
    }

    [Fact]
    public void TheVoiceTakingTheThird_IsDrawnAtHisShares()
    {
        int top = 0, second = 0, third = 0, n = 700;
        for (long seed = 1; seed <= n; seed++)
        {
            int slot = Plan(LastCloseProcedure.MajorThirdFirst, seed).Single().Voices.Single(ClosesOnTheMajorThird).Slot;
            if (slot == 0) top++; else if (slot == 1) second++; else if (slot == 2) third++;
        }
        Assert.Equal(n, top + second + third);
        // A voice that cannot take the third (its tone is the lowest voice's own approach)
        // gives place to the next by share, so the shares stand a few points off his.
        Assert.InRange(top / (double)n, 15 / 35.0 - 0.10, 15 / 35.0 + 0.10);
        Assert.InRange(second / (double)n, 0.0, 1 / 35.0 + 0.05);
        Assert.InRange(third / (double)n, 19 / 35.0 - 0.10, 19 / 35.0 + 0.10);
    }

    [Fact]
    public void AVoiceWhoseRangeDoesNotHoldTheThird_GivesPlaceToTheNext()
    {
        // The top voice sings from A4 up: no G sharp in its range.
        var slots = new[] { Florid("Free voice 3 (above)", true, 3, 69, 79), Slots[1], Slots[2], Slots[3] };
        for (long seed = 1; seed <= 40; seed++)
        {
            var third = Plan(LastCloseProcedure.MajorThirdFirst, seed, slots: slots).Single().Voices.Single(ClosesOnTheMajorThird);
            Assert.NotEqual(0, third.Slot);
        }
    }

    [Fact]
    public void WhereTheTopVoiceTakesTheThird_NoVoiceIsPlannedToRiseOntoTheFinal()
    {
        var onTop = new ThirdVoiceShares(1, 0, 0);
        for (long seed = 1; seed <= 30; seed++)
        {
            var entry = Plan(LastCloseProcedure.MajorThirdFirst, seed, voices: onTop).Single();
            var top = entry.Voices.Single(v => v.Slot == 0);
            Assert.True(ClosesOnTheMajorThird(top));
            Assert.Equal(68, top.Pins.Single(p => p.ClosingTone).Pitch);                 // G sharp 4
            Assert.Equal(CadenceRole.Altizans, top.Role);
            // No lower voice's range holds E5, so none takes the close on the final's octave.
            Assert.DoesNotContain(entry.Voices, v => v.Role == CadenceRole.Cantizans);
        }
    }

    [Fact]
    public void TheTopVoiceRisesOntoTheFinalByTheWholeTone_NeverTheRaisedSeventhAgainstTheThirdsA()
    {
        // The composer's second writing: no way stated, so the lowest voice's approach is the
        // search's. The third in the voice just above the lowest, coming from A3.
        var noWay = PalestrinaLastBassWays.Phrygian with
        {
            FromTheFifth = 0, FromTheFourth = 0, ByStepFromAbove = 0, ThirdAfterTheFourth = new(0, 1, 0, 0),
        };
        var justAboveTheLowest = new ThirdVoiceShares(0, 0, 1);
        for (long seed = 1; seed <= 30; seed++)
        {
            // Under LowestVoiceFirst the lowest voice then comes from the fifth. Until ruling
            // C170 (2026-12-04) the top voice rose there from the raised D sharp 5; since it, no
            // raised leading tone is planned to a tone the mode closes on by the semitone from
            // above (his D sharp to E: none in 361 movements), so it rises from D5 there too.
            var before = Plan(LastCloseProcedure.LowestVoiceFirst, seed, noWay).Single();
            Assert.DoesNotContain(before.Voices.Single(v => v.Slot == 0).Pins, p => p.Pitch == 75);
            Assert.Contains(before.Voices.Single(v => v.Slot == 0).Pins, p => p.Pitch == 74 && !p.ClosingTone);
            var entry = Plan(LastCloseProcedure.MajorThirdFirst, seed, noWay, voices: justAboveTheLowest).Single();
            Assert.Equal(57, entry.Voices.Single(v => v.Slot == 2).Pins.Single(p => !p.ClosingTone).Pitch);   // A3 to G sharp 3
            var top = entry.Voices.Single(v => v.Slot == 0);
            Assert.Equal(CadenceRole.Cantizans, top.Role);
            Assert.DoesNotContain(top.Pins, p => p.Pitch == 75);                          // no D sharp 5 against the A
            Assert.Contains(top.Pins, p => p.Pitch == 74 && !p.ClosingTone);              // D5 to E5
            Assert.True(Assert.Single(entry.Voices.Single(v => v.Slot == 3).Pins).ClosingTone);   // the lowest voice: its close only
        }
    }

    [Fact]
    public void WhereNoneOfHisWaysFits_TheLowestVoicesApproachIsLeftToTheSearch_NeverTheFifth()
    {
        // Only the plagal close stated, and a lowest voice (F3 to A flat 3) that cannot take it.
        var plagalOnly = new LastBassWays(0, 1, 0, 0.5, 0.5, 1, 1, 1, ThirdAfterTheFourth: new(0, 1, 0, 0));
        var slots = new[] { Slots[0], Slots[1], Slots[2], Florid("Free voice 1 (below)", false, 1, 53, 56) };
        var before = Plan(LastCloseProcedure.LowestVoiceFirst, ways: plagalOnly, slots: slots).Single().Voices.Single(v => v.Slot == 3);
        Assert.Contains(before.Pins, p => !p.ClosingTone && p.Pitch == 47);              // B2 up to E3: from the fifth
        var now = Plan(LastCloseProcedure.MajorThirdFirst, ways: plagalOnly, slots: slots).Single().Voices.Single(v => v.Slot == 3);
        Assert.Equal(52, Assert.Single(now.Pins).Pitch);                                 // the closing E3 only
        Assert.True(now.Pins.Single().ClosingTone);
    }

    // ── Where the procedure does not stand ───────────────────────────────────

    [Fact]
    public void InsideThePiece_NothingChanges()
    {
        for (long seed = 1; seed <= 20; seed++)
        {
            var before = Plan(LastCloseProcedure.LowestVoiceFirst, seed, twoPhrases: true).Single(e => e.Phrase == 0);
            var now = Plan(LastCloseProcedure.MajorThirdFirst, seed, twoPhrases: true).Single(e => e.Phrase == 0);
            Assert.Equal(Told(before), Told(now));
            Assert.DoesNotContain(now.Voices, v => v.Binding);
        }
    }

    [Fact]
    public void WithTheChantSounding_OrAStyleThatDoesNotRuleTheLastSonority_TheCloseIsPlannedAsBefore()
    {
        for (long seed = 1; seed <= 20; seed++)
        {
            Assert.Equal(
                Told(Plan(LastCloseProcedure.LowestVoiceFirst, seed, cantusSounds: true).Single()),
                Told(Plan(LastCloseProcedure.MajorThirdFirst, seed, cantusSounds: true).Single()));
            Assert.Equal(
                Told(Plan(LastCloseProcedure.LowestVoiceFirst, seed, thirdShare: null).Single()),
                Told(Plan(LastCloseProcedure.MajorThirdFirst, seed, thirdShare: null).Single()));
        }
    }

    [Fact]
    public void UnderLowestVoiceFirst_NoPlanIsBinding()
    {
        for (long seed = 1; seed <= 20; seed++)
            Assert.DoesNotContain(Plan(LastCloseProcedure.LowestVoiceFirst, seed).Single().Voices, v => v.Binding);
    }

    // ── The composer: a last chord without the third is told ─────────────────

    private static JointVoiceSearchSuccess Closing(params int[] closes)
    {
        var voices = closes.Select(p => new SolvedVoice(null!,
            new List<VoiceEvent> { new(0, W, p + 1), new(W, W, p) },
            Array.Empty<RuleViolation>())).ToList();
        return new JointVoiceSearchSuccess(voices,
            new SearchDiagnostics(0, 0, 0, Array.Empty<double>(), new Dictionary<string, long>()));
    }

    [Fact]
    public void ALastChordWithNoMajorThird_IsTold_WhereTheStylesTableNamesMajorThirdFirst()
    {
        var bare = Closing(76, 71, 64, 52);                                               // E5 B4 E4 E3
        Assert.Null(MultiVoiceComposer.LastChordLapse(bare, null, null, 0));
        string told = MultiVoiceComposer.LastChordLapse(bare, null, null, 0, majorThirdAlways: true)!;
        Assert.Contains("no major third over E", told);
        // With the third in the voice the plan gave it, nothing is told.
        var plan = new[]
        {
            new CadencePlanEntry(0, CadenceGrade.Full, 64, new[]
            {
                new CadenceVoicePlan(1, CadenceRole.Altizans, CadenceDevice.None, Array.Empty<PlannedShape>(),
                    new[] { new PlannedPitch(1, -1, 68, ClosingTone: true) }, Binding: true),
            }),
        };
        Assert.Null(MultiVoiceComposer.LastChordLapse(Closing(76, 68, 59, 52), null, plan, 0, majorThirdAlways: true));
    }
}
