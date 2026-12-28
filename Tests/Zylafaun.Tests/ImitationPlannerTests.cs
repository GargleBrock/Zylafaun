using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.Imitation;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// The Soggetto / Imitation Presentation Engine, Stage 1 (ruling C20; corpus
/// §IV Phase-1 engine 8), and the ISS-132(a) signed melodic ban. These pin the
/// planner's modal transposition and Form B pre-statement, the engine's
/// realization of entry rests, breath columns and pinned soggetto tones, the
/// per-voice abandonment fallback, and the no-plans byte-identity.
/// </summary>
public class ImitationPlannerTests
{
    private static readonly long W =
        checked((long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE);

    private static readonly ImmutableArray<int> WhiteKeys =
        ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11);

    private static ModeContext DDorian() =>
        new(Finalis: 62, PitchClasses: WhiteKeys, AllowFicta: true);

    private static SonorityPolicy CalmPolicy() =>
        new(Tension: _ => 0.0, TensionWithout: (_, _) => 0.0, Limit: 8.2);

    private static FreeVoiceSlotSpec FloridAbove() =>
        new("Free voice 1 (above)", Above: true, StackIndex: 1, new Ambitus(66, 80),
            SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null));

    private static FreeVoiceSlotSpec FloridBelow() =>
        new("Free voice 1 (below)", Above: false, StackIndex: 1, new Ambitus(43, 60),
            SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null));

    /// <summary>Two 9-note phrases of 480-chronon notes with the ruled
    /// phrase breath — exactly one silent semibreve — between them. Both
    /// phrases open with the head D E D C.</summary>
    private static (List<VoiceEvent> Cf, List<(ulong, ulong)> Phrases) TwoPhrases()
    {
        int[] shape = { 62, 64, 62, 60, 62, 64, 65, 64, 62 };
        var cf = new List<VoiceEvent>();
        for (int i = 0; i < shape.Length; i++)
            cf.Add(new VoiceEvent(i * 480L, 480L, shape[i]));
        long second = 9 * 480L + W;
        for (int i = 0; i < shape.Length; i++)
            cf.Add(new VoiceEvent(second + i * 480L, 480L, shape[i]));
        var phrases = new List<(ulong, ulong)>
        {
            (0UL, (ulong)(9 * 480L)),
            ((ulong)second, (ulong)(second + 9 * 480L)),
        };
        return (cf, phrases);
    }

    // ── The signed melodic ban (ISS-132(a)) ───────────────────────────────────

    [Fact]
    public void MelodicBan_IsSigned_MinorSixthAscendsOnly()
    {
        // Practice: the minor sixth ascending is the one permitted sixth; the
        // descending minor sixth and the major sixth either way are banned,
        // with the tritone, the sevenths, and everything beyond the octave.
        Assert.False(FloridMelodicBan.Bans(8));    // ascending minor sixth
        Assert.True(FloridMelodicBan.Bans(-8));    // descending minor sixth (m48–49)
        Assert.True(FloridMelodicBan.Bans(9));     // major sixth up
        Assert.True(FloridMelodicBan.Bans(-9));    // major sixth down
        Assert.True(FloridMelodicBan.Bans(6));
        Assert.True(FloridMelodicBan.Bans(-6));
        Assert.True(FloridMelodicBan.Bans(10));
        Assert.True(FloridMelodicBan.Bans(-11));
        Assert.True(FloridMelodicBan.Bans(13));
        Assert.True(FloridMelodicBan.Bans(-14));
        Assert.False(FloridMelodicBan.Bans(12));   // the octave, either way
        Assert.False(FloridMelodicBan.Bans(-12));
        Assert.False(FloridMelodicBan.Bans(7));
        Assert.False(FloridMelodicBan.Bans(-7));
        Assert.False(FloridMelodicBan.Bans(2));
        Assert.False(FloridMelodicBan.Bans(-1));
        Assert.False(FloridMelodicBan.Bans(0));
    }

    // ── The planner ───────────────────────────────────────────────────────────

    [Fact]
    public void SecondPhrase_TheBelowVoiceLeads_PreStatingAtTheFifthBelow()
    {
        // Phrase 1 (index 1) alternates the lead to the below voice, and the
        // breath before it admits Form B. The octave-down answer strands its
        // arrival tone dissonant against the chant, so the planner settles on
        // the fifth below: breath tones A2-B2-A2 (55 57 55), arrival F3 (53)
        // pinned at the phrase's first note — the D E D C head re-sung on the
        // mode's degrees, the tonal answer with no ficta.
        var (cf, phrases) = TwoPhrases();
        var slots = new[] { FloridAbove(), FloridBelow() };
        var plans = ImitationPlanner.Plan(cf, phrases, slots, DDorian(),
            ImitationPlannerOptions.PracticeDefault, seed: 1);

        var point = plans.Single(p => p.Phrase == 1);
        Assert.Equal(9, point.FirstGivenIndex);
        var leader = point.Entries.Single(e => e.PreStatement);
        Assert.Equal(1, leader.Slot); // the below voice
        long phraseStart = cf[9].StartChronons;
        Assert.Equal(new[] { 55, 57, 55 }, leader.BreathTones.Select(b => b.Pitch));
        Assert.Equal(
            new[] { phraseStart - W, phraseStart - W / 2, phraseStart - W / 4 },
            leader.BreathTones.Select(b => b.StartChronons));
        Assert.True(leader.BreathTones[0].IsStrong);
        // D124 Stage C: the same pin now also carries its derivation — the
        // arrival is soggetto tone 3 (tones 0–2 sang in the breath), derived
        // from given note 9 + 3 = 12, a statement member. The musical content
        // (given 9, attack 0, pitch 53) is the original pin unchanged.
        Assert.Contains(new Zylafaun.Services.Generators.Counterpoint.Cadences
            .PlannedPitch(9, 0, 53, SourceGiven: 12, StatementTone: true), leader.Pins);
    }

    [Fact]
    public void FirstPhrase_HasNoBreath_TheChantLeadsAndAFollowerEnters()
    {
        // Phrase 0 has no preceding breath, so no voice pre-states: the chant
        // leads and the followers enter inside the phrase after their delays.
        var (cf, phrases) = TwoPhrases();
        var slots = new[] { FloridAbove(), FloridBelow() };
        var plans = ImitationPlanner.Plan(cf, phrases, slots, DDorian(),
            ImitationPlannerOptions.PracticeDefault, seed: 1);

        var point = plans.Single(p => p.Phrase == 0);
        Assert.All(point.Entries, e => Assert.False(e.PreStatement));
        Assert.All(point.Entries, e => Assert.True(e.EntryGivenIndex > point.FirstGivenIndex));
        // Every planned tone is diatonic — degree transposition pins no ficta.
        Assert.All(point.Entries.SelectMany(e => e.Pins),
            p => Assert.Contains(((p.Pitch % 12) + 12) % 12, WhiteKeys));
    }

    [Fact]
    public void SoggettoRhythm_IsDrawnPerSoggetto_AndTheEntryShapesRealizeIt()
    {
        // Ruling C71: the soggetto's rhythm is part of its identity — drawn
        // once per soggetto from the corpus table, keyed by (seed, the
        // soggetto's intervals), and stated by every entry. This test finds a
        // seed whose draw for the D E D C head is the all-minim pattern, so
        // the entry shapes must open TwoNotes — not the pre-C71 fixed
        // SingleNote opening — and both phrases (same head, same soggetto)
        // must state the same shapes.
        // C72: the planner's rhythm now comes from the JOINT design draw
        // (rhythm × lag × interval), so the seed search asks that draw.
        int[] head = { 62, 64, 62, 60 };
        int[] scale = { 0, 2, 4, 5, 7, 9, 11 };
        long seed = -1;
        for (long s = 0; s < 2000; s++)
        {
            var d = SoggettoImitationDesign.Draw(s, head, scale, style: ImitationWithTheValuesOff.Palestrinas);
            // Lag exactly 2 as well — the geometry this fixture was built
            // on: entries land on chant tones that admit a consonant
            // transposition (at lag 1 the D E D C head has none, and every
            // follower falls to an unpinned entrance).
            if (d.HeadRhythm.SequenceEqual(new[] { 2, 2, 2, 2 })
                && d.LagGivenNotes == 2)
            { seed = s; break; }
        }
        Assert.True(seed >= 0, "no seed under 2000 draws all-minim at lag 2");

        var (cf, phrases) = TwoPhrases();
        var slots = new[] { FloridAbove(), FloridBelow() };
        var plans = ImitationPlanner.Plan(cf, phrases, slots, DDorian(),
            ImitationPlannerOptions.PracticeDefault with { SoggettoToneCount = 4 }, seed, style: ImitationWithTheValuesOff.Palestrinas);

        var followers = plans.SelectMany(p => p.Entries)
            .Where(e => !e.PreStatement && e.Pins.Count >= 4).ToList();
        Assert.NotEmpty(followers);
        foreach (var f in followers)
        {
            // Four minim tones = two TwoNotes given notes, two pins each.
            Assert.Equal(GivenNoteRhythm.TwoNotes, f.Shapes[0].Shape);
            Assert.Equal(GivenNoteRhythm.TwoNotes, f.Shapes[1].Shape);
            Assert.Equal(
                new[] { 0, 1, 0, 1 },
                f.Pins.Take(4).Select(p => p.AttackOrdinal));
        }

        // The identity: the same soggetto drawn at the same seed carries the
        // same rhythm in both phrases.
        var byPhrase = plans.ToDictionary(
            p => p.Phrase,
            p => p.Entries.Where(e => !e.PreStatement && e.Pins.Count >= 4)
                  .Select(e => string.Join(" ", e.Shapes.Take(2).Select(sh => sh.Shape)))
                  .Distinct().ToList());
        if (byPhrase.Count == 2 && byPhrase[0].Count > 0 && byPhrase[1].Count > 0)
            Assert.Equal(byPhrase[0], byPhrase[1]);

        // And the draw itself is deterministic and soggetto-keyed: a different
        // head may draw differently, the same head never does.
        Assert.Equal(
            SoggettoHeadRhythms.Draw(seed, head),
            SoggettoHeadRhythms.Draw(seed, new[] { 74, 76, 74, 72 })); // same intervals, other octave

        // C72: the joint design is keyed the same way — same intervals, same
        // (rhythm, lag, interval) design, at every octave.
        var d1 = SoggettoImitationDesign.Draw(seed, head, scale, style: ImitationWithTheValuesOff.Palestrinas);
        var d2 = SoggettoImitationDesign.Draw(seed, new[] { 74, 76, 74, 72 }, scale, style: ImitationWithTheValuesOff.Palestrinas);
        Assert.Equal(d1.HeadRhythm, d2.HeadRhythm);
        Assert.Equal(d1.LagGivenNotes, d2.LagGivenNotes);
        Assert.Equal(d1.EntryIntervalSemitones, d2.EntryIntervalSemitones);
        Assert.InRange(d1.LagGivenNotes, 1, 6);
        Assert.Contains(d1.EntryIntervalSemitones, new[] { 0, 5, 7 });
    }

    [Fact]
    public void Planner_IsDeterministic_AndSkipsShortPhrases()
    {
        var (cf, phrases) = TwoPhrases();
        var slots = new[] { FloridAbove(), FloridBelow() };
        var a = ImitationPlanner.Plan(cf, phrases, slots, DDorian(),
            ImitationPlannerOptions.PracticeDefault, seed: 5);
        var b = ImitationPlanner.Plan(cf, phrases, slots, DDorian(),
            ImitationPlannerOptions.PracticeDefault, seed: 5);
        Assert.Equal(
            a.SelectMany(p => p.Entries).SelectMany(e => e.Pins),
            b.SelectMany(p => p.Entries).SelectMany(e => e.Pins));
        Assert.Equal(
            a.SelectMany(p => p.Entries).SelectMany(e => e.BreathTones),
            b.SelectMany(p => p.Entries).SelectMany(e => e.BreathTones));

        // A phrase under the floor takes no point of imitation.
        var shortCf = Enumerable.Range(0, 5)
            .Select(i => new VoiceEvent(i * 480L, 480L, 62)).ToList();
        Assert.Empty(ImitationPlanner.Plan(shortCf,
            new List<(ulong, ulong)> { (0UL, 5UL * 480) }, slots, DDorian(),
            ImitationPlannerOptions.PracticeDefault, seed: 5));
    }

    [Fact]
    public void AFailedStatement_KeepsItsEntrance_WithNoPins()
    {
        // ISS-133 repair 2: a slot whose window can host no transposition of
        // the soggetto loses its PINS, never its ENTRANCE — the entry stands
        // with its entry column and empty pins, so the voice still rests
        // through the delay and enters freely instead of rejoining the
        // opening block.
        var (cf, phrases) = TwoPhrases();
        var unreachable = new FreeVoiceSlotSpec(
            "Free voice 1 (above)", Above: true, StackIndex: 1,
            new Ambitus(100, 105), SpeciesLevel.Florid,
            new StyleFloridShapeChooser((string?)null));
        var plans = ImitationPlanner.Plan(cf, phrases, new[] { unreachable },
            DDorian(), ImitationPlannerOptions.PracticeDefault, seed: 1);

        Assert.NotEmpty(plans);
        foreach (var point in plans)
        {
            var entry = Assert.Single(point.Entries);
            Assert.Empty(entry.Pins);
            Assert.Empty(entry.BreathTones);
            // A follower keeps its DELAYED entrance; a phrase-1 Form B
            // leader's entrance is legitimately the phrase start itself.
            Assert.True(entry.EntryGivenIndex >= point.FirstGivenIndex);
        }
        // The breathless first phrase has no leader: its lone voice is a
        // follower, and its delayed entrance must survive the failure.
        var first = plans.Single(p => p.Phrase == 0);
        Assert.True(first.Entries[0].EntryGivenIndex > first.FirstGivenIndex);
    }

    [Fact]
    public void OutOfRoom_TheLastVoiceEntersPaired_NotInTheCadenceZone()
    {
        // ISS-133 repair 4 under C72's drawn lag: nine-note phrases, three
        // followers — a staggered slot that would land in the cadence zone
        // (gLast − 2 = 6) makes that voice enter PAIRED with the previous
        // follower instead. The lag is drawn per soggetto now, so the test
        // finds a seed whose drawn lag is 2, restoring the original
        // geometry: entries at +2, +4, then +6 → paired at +4. Since C108 the
        // pairing is the switch-off path (CorpusEntryCount false), every voice
        // entering every point.
        int[] head = { 62, 64, 62, 60 };
        int[] scale = { 0, 2, 4, 5, 7, 9, 11 };
        long seed = -1;
        for (long s = 0; s < 500; s++)
            if (SoggettoImitationDesign.Draw(s, head, scale, style: ImitationWithTheValuesOff.Palestrinas).LagGivenNotes == 2)
            { seed = s; break; }
        Assert.True(seed >= 0, "no seed under 500 draws lag 2");

        var (cf, phrases) = TwoPhrases();
        var slots = new[]
        {
            FloridAbove(),
            new FreeVoiceSlotSpec("Free voice 2 (above)", Above: true, StackIndex: 2,
                new Ambitus(66, 80), SpeciesLevel.Florid,
                new StyleFloridShapeChooser((string?)null)),
            FloridBelow(),
        };
        var plans = ImitationPlanner.Plan(cf, phrases, slots, DDorian(),
            ImitationPlannerOptions.PracticeDefault with { CorpusEntryCount = false, SoggettoToneCount = 4 }, seed, style: ImitationWithTheValuesOff.Palestrinas);

        var point = plans.Single(p => p.Phrase == 0); // no breath: all follow
        Assert.Equal(3, point.Entries.Count);
        var entryGivens = point.Entries.Select(e => e.EntryGivenIndex)
            .OrderBy(g => g).ToList();
        Assert.Equal(new[] { 2, 4, 4 }, entryGivens);
        Assert.All(point.Entries, e => Assert.True(e.EntryGivenIndex < 6));
    }

    [Fact]
    public void C108_OutOfRoom_TheVoiceDoesNotEnter_NoTwoEntriesShareAGivenNote()
    {
        // The same geometry under the C108 default: the follower whose
        // staggered entry would land in the cadence zone does not enter (it
        // sings on freely) instead of pairing, and however many voices the
        // corpus draw asks for, no two entries share a given note.
        int[] head = { 62, 64, 62, 60 };
        int[] scale = { 0, 2, 4, 5, 7, 9, 11 };
        var (cf, phrases) = TwoPhrases();
        var slots = new[]
        {
            FloridAbove(),
            new FreeVoiceSlotSpec("Free voice 2 (above)", Above: true, StackIndex: 2,
                new Ambitus(66, 80), SpeciesLevel.Florid,
                new StyleFloridShapeChooser((string?)null)),
            FloridBelow(),
        };
        int checkedPoints = 0;
        for (long s = 0; s < 200; s++)
        {
            if (SoggettoImitationDesign.Draw(s, head, scale, style: ImitationWithTheValuesOff.Palestrinas).LagGivenNotes != 2) continue;
            var plans = ImitationPlanner.Plan(cf, phrases, slots, DDorian(),
                ImitationPlannerOptions.PracticeDefault, s, style: ImitationWithTheValuesOff.Palestrinas);
            foreach (var point in plans)
            {
                checkedPoints++;
                var givens = point.Entries.Select(e => e.EntryGivenIndex).ToList();
                Assert.Equal(givens.Count, givens.Distinct().Count());
                Assert.InRange(point.Entries.Count, 1, slots.Length);
            }
        }
        Assert.True(checkedPoints > 0);
    }

    [Fact]
    public void C108_EntryCounts_DrawFromTheCorpusTable_Deterministically()
    {
        // Four voices: two, three or four stating the soggetto, at about the
        // corpus's four-part 47.5 / 25.2 / 27.3 per cent (recounted by parts
        // under C109); the same seed and phrase always draw the same; never
        // more than are available.
        var counts = new int[5];
        for (long seed = 0; seed < 4000; seed++)
        {
            int n = EntryCounts.Draw(seed, 3, voiceCount: 4, available: 4, style: ImitationWithTheValuesOff.Palestrinas);
            Assert.Equal(n, EntryCounts.Draw(seed, 3, voiceCount: 4, available: 4, style: ImitationWithTheValuesOff.Palestrinas));
            Assert.InRange(n, 2, 4);
            counts[n]++;
        }
        Assert.InRange(counts[2] / 4000.0, 0.42, 0.53);
        Assert.InRange(counts[3] / 4000.0, 0.20, 0.30);
        Assert.InRange(counts[4] / 4000.0, 0.22, 0.32);
        // As shipped more voices are planned to state it than his 27.3 per cent, for the search
        // gives up some of the statements (C203 first amendment); never two.
        for (long seed = 0; seed < 200; seed++)
        {
            Assert.InRange(EntryCounts.Draw(seed, 1, voiceCount: 4, available: 3), 2, 3);
            Assert.InRange(EntryCounts.Draw(seed, 1, voiceCount: 4, available: 4), 3, 4);
        }
        Assert.Equal(2, EntryCounts.Draw(7, 1, voiceCount: 4, available: 2));
    }

    [Fact]
    public void C110_EntryGaps_OpenShortAndWiden_AsTheCorpusDoes_Deterministically()
    {
        // Four voices all stating: the first gap's median is two semibreves,
        // the later gaps' four; every gap 1-7; the same draw twice; and a
        // condition that admits only even gaps is honored.
        var first = new List<int>();
        var later = new List<int>();
        for (long seed = 0; seed < 2000; seed++)
        {
            int g1 = EntryGaps.Draw(seed, 2, voiceCount: 4, voicesStating: 4, k: 1);
            int g3 = EntryGaps.Draw(seed, 2, voiceCount: 4, voicesStating: 4, k: 3);
            Assert.Equal(g1, EntryGaps.Draw(seed, 2, voiceCount: 4, voicesStating: 4, k: 1));
            Assert.InRange(g1, 1, 7);
            Assert.InRange(g3, 1, 7);
            first.Add(g1); later.Add(g3);
            Assert.Equal(0, EntryGaps.Draw(seed, 2, 4, 4, 2, gap => gap % 2 == 0) % 2);
        }
        first.Sort(); later.Sort();
        Assert.InRange(first[first.Count / 2], 1, 2);
        Assert.InRange(later[later.Count / 2], 3, 4);
    }

    // ── Ruling C109: a point's entries run on past the cadences inside it ──

    /// <summary>One point of two abutting stretches on a semibreve grid: six
    /// given notes closing in a cadence, then ten more closing the point.</summary>
    private static (List<VoiceEvent> Cf, List<(ulong, ulong)> Phrases) OnePointTwoStretches()
    {
        int[] tones = { 62, 64, 62, 60, 62, 62, 62, 64, 65, 64, 62, 60, 62, 64, 64, 62 };
        var cf = tones.Select((p, i) => new VoiceEvent(i * W, W, p)).ToList();
        return (cf, new List<(ulong, ulong)> { (0UL, (ulong)(6 * W)), ((ulong)(6 * W), (ulong)(16 * W)) });
    }

    private static FreeVoiceSlotSpec[] FourFloridSlots() => new[]
    {
        new FreeVoiceSlotSpec("Free voice 2 (above)", Above: true, StackIndex: 2, new Ambitus(72, 86),
            SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null)),
        FloridAbove(),
        FloridBelow(),
        new FreeVoiceSlotSpec("Free voice 2 (below)", Above: false, StackIndex: 2, new Ambitus(36, 52),
            SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null)),
    };

    [Fact]
    public void C109_UnderALayout_TheFollowersEnterPastTheInnerCadence_AndTheSecondStretchHasNoPointOfItsOwn()
    {
        int[] head = { 62, 64, 62, 60 };
        int[] scale = { 0, 2, 4, 5, 7, 9, 11 };
        var (cf, phrases) = OnePointTwoStretches();
        var design = SoggettoImitationDesign.Draw(9, head, scale) with { LagGivenNotes = 3 };
        var layout = new ImitationPointLayout(new[] { 0, 0 }, new[] { 4 }, new SoggettoImitationDesign?[] { design });
        var plans = ImitationPlanner.Plan(cf, phrases, FourFloridSlots(), DDorian(),
            ImitationPlannerOptions.PracticeDefault, 9, cantusSounds: false, pointLayout: layout);
        var point = Assert.Single(plans);
        Assert.Equal(0, point.Phrase);
        var givens = point.Entries.Select(e => e.EntryGivenIndex).OrderBy(g => g).ToList();
        Assert.Equal(new[] { 0, 3, 6, 9 }, givens);
        // Without the layout the first stretch is a point of its own and
        // holds no third entry.
        var alone = ImitationPlanner.Plan(cf, phrases, FourFloridSlots(), DDorian(),
            ImitationPlannerOptions.PracticeDefault, 9, cantusSounds: false);
        Assert.All(alone.Where(p => p.Phrase == 0).SelectMany(p => p.Entries),
            e => Assert.True(e.EntryGivenIndex < 6));
    }

    [Fact]
    public void C109_ACadenceInsideAPoint_LosesTheVoicesBusyInItsZone_ThePointsLastCadenceKeepsThemAll()
    {
        var (cf, phrases) = OnePointTwoStretches();
        CadenceVoicePlan Role(int slot, int given) => new(slot, CadenceRole.StepClose, CadenceDevice.None,
            Array.Empty<PlannedShape>(), new[] { new PlannedPitch(given, -1, 62, ClosingTone: true) });
        var cadences = new List<CadencePlanEntry>
        {
            new(0, CadenceGrade.Weakened, 62, Enumerable.Range(0, 4).Select(s => Role(s, 5)).ToList()),
            new(1, CadenceGrade.Full, 62, Enumerable.Range(0, 4).Select(s => Role(s, 15)).ToList()),
        };
        var imitation = new List<ImitationPlanEntry>
        {
            new(0, 0, new[]
            {
                // slot 2 states the soggetto through given notes 3-6 (the zone is 3-5)
                new ImitationEntry(2, false, Array.Empty<BreathTone>(), 3, Array.Empty<PlannedShape>(),
                    new[] { new PlannedPitch(3, 0, 62), new PlannedPitch(4, 0, 64), new PlannedPitch(6, 0, 62) }),
                // slot 3 enters on given 6 after a minim's rest: it rests the close's second half
                new ImitationEntry(3, false, Array.Empty<BreathTone>(), 6, Array.Empty<PlannedShape>(),
                    new[] { new PlannedPitch(6, 0, 50) }, RestMinims: 1),
            }),
        };
        var layout = new ImitationPointLayout(new[] { 0, 0 }, new[] { 3 }, new SoggettoImitationDesign?[] { null });
        var released = InteriorCadenceRelease.Release(cadences, imitation, cf, phrases, layout, out var summary);
        Assert.Equal(new[] { 0, 1 }, released.Single(c => c.Phrase == 0).Voices.Select(v => v.Slot));
        Assert.Equal(4, released.Single(c => c.Phrase == 1).Voices.Count);
        Assert.Equal(new InteriorCadenceRelease.Summary(1, 0, 1, 0), summary);

        // Three voices busy: the inner cadence is left to free counterpoint.
        var busier = imitation.Select(p => p with
        {
            Entries = p.Entries.Append(new ImitationEntry(1, false, Array.Empty<BreathTone>(), 4,
                Array.Empty<PlannedShape>(), new[] { new PlannedPitch(4, 0, 69) })).ToList(),
        }).ToList();
        var dropped = InteriorCadenceRelease.Release(cadences, busier, cf, phrases, layout, out var s2);
        Assert.DoesNotContain(dropped, c => c.Phrase == 0);
        Assert.Equal(1, s2.Dropped);
    }

    // ── The engine's realization ──────────────────────────────────────────────

    private static JointVoiceSearchRequest Request(
        IReadOnlyList<VoiceEvent> cf, IReadOnlyList<(ulong, ulong)> phrases,
        IReadOnlyList<ImitationPlanEntry>? plans, params FreeVoiceSlotSpec[] slots)
        => new(
            new List<FixedVoiceSpec> { new("Cantus", cf, JudgePairwise: true) },
            slots.ToList(), phrases,
            DDorian(), RuleWeights.None, Seed: 12345,
            ImitationPlans: plans);

    [Fact]
    public void PreStatement_SoundsAloneInTheBreath_AndTheArrivalIsPinned()
    {
        var (cf, phrases) = TwoPhrases();
        var slots = new[] { FloridAbove(), FloridBelow() };
        long phraseStart = cf[9].StartChronons;
        var plans = new List<ImitationPlanEntry>
        {
            new(Phrase: 1, FirstGivenIndex: 9, Entries: new[]
            {
                new ImitationEntry(Slot: 0, PreStatement: true,
                    BreathTones: new[]
                    {
                        new BreathTone(phraseStart - W, W / 2, 74, IsStrong: true),
                        new BreathTone(phraseStart - W / 2, W / 4, 76, IsStrong: false),
                        new BreathTone(phraseStart - W / 4, W / 4, 77, IsStrong: false),
                    },
                    EntryGivenIndex: 9,
                    Shapes: new[]
                    {
                        new Zylafaun.Services.Generators.Counterpoint.Cadences
                            .PlannedShape(9, GivenNoteRhythm.TwoNotes),
                    },
                    Pins: new[]
                    {
                        new Zylafaun.Services.Generators.Counterpoint.Cadences
                            .PlannedPitch(9, 0, 74),
                    }),
            }),
        };

        var success = Assert.IsType<JointVoiceSearchSuccess>(
            new JointVoiceSearchEngine(CalmPolicy())
                .Solve(Request(cf, phrases, plans, slots)));

        var above = success.Voices.Single(v => v.Slot.Above).Events;
        var pre = above.Where(e =>
            e.StartChronons >= phraseStart - W && e.StartChronons < phraseStart).ToList();
        Assert.Equal(new[] { 74, 76, 77 }, pre.Select(e => e.Pitch));
        Assert.Equal(W / 4, pre[^1].LengthChronons); // stops at the phrase start
        // The pinned arrival on the phrase's first note.
        Assert.Equal(74, above.Single(e => e.StartChronons == phraseStart).Pitch);
        // The OTHER voice keeps the breath: silence is the texture there.
        var below = success.Voices.Single(v => !v.Slot.Above).Events;
        Assert.DoesNotContain(below, e =>
            e.StartChronons >= phraseStart - W && e.StartChronons < phraseStart);
    }

    [Fact]
    public void EntryDelay_RestsTheVoice_ThenRealizesThePinnedSoggettoTones()
    {
        // A single below voice, so the pins realize without another voice's
        // cadential struggle triggering the phrase-relief valve.
        var (cf, phrases) = TwoPhrases();
        var slots = new[] { FloridBelow() };
        long phraseStart = cf[9].StartChronons;
        var plans = new List<ImitationPlanEntry>
        {
            new(Phrase: 1, FirstGivenIndex: 9, Entries: new[]
            {
                new ImitationEntry(Slot: 0, PreStatement: false,
                    BreathTones: Array.Empty<BreathTone>(),
                    EntryGivenIndex: 11,
                    Shapes: new[]
                    {
                        new Zylafaun.Services.Generators.Counterpoint.Cadences
                            .PlannedShape(11, GivenNoteRhythm.SingleNote),
                        new Zylafaun.Services.Generators.Counterpoint.Cadences
                            .PlannedShape(12, GivenNoteRhythm.TwoNotes),
                    },
                    Pins: new[]
                    {
                        new Zylafaun.Services.Generators.Counterpoint.Cadences
                            .PlannedPitch(11, 0, 50),
                        new Zylafaun.Services.Generators.Counterpoint.Cadences
                            .PlannedPitch(12, 0, 52),
                        new Zylafaun.Services.Generators.Counterpoint.Cadences
                            .PlannedPitch(12, 1, 53),
                    }),
            }),
        };

        var success = Assert.IsType<JointVoiceSearchSuccess>(
            new JointVoiceSearchEngine(CalmPolicy())
                .Solve(Request(cf, phrases, plans, slots)));

        var below = success.Voices.Single(v => !v.Slot.Above).Events;
        // The entry delay is real silence: nothing from the phrase start to
        // the entry note.
        Assert.DoesNotContain(below, e =>
            e.StartChronons >= phraseStart && e.StartChronons < cf[11].StartChronons);
        Assert.False(success.Diagnostics.RefusalCounts.ContainsKey("imitation-entry-abandoned"));
        Assert.Equal(50, below.Single(e => e.StartChronons == cf[11].StartChronons).Pitch);
        Assert.Equal(52, below.Single(e => e.StartChronons == cf[12].StartChronons).Pitch);
        Assert.Equal(53, below.Single(e => e.StartChronons == cf[12].StartChronons + 240).Pitch);
    }

    [Fact]
    public void C107_TheRestBeforeAnEntry_InMinims()
    {
        // RestMinims −1 = the C20 rest over the whole delay; an even count
        // removes whole given notes; an odd one also rests the second half of
        // the given note before them; never before the point's first.
        ImitationEntry Entry(int minims) => new(Slot: 0, PreStatement: false,
            BreathTones: Array.Empty<BreathTone>(), EntryGivenIndex: 12,
            Shapes: Array.Empty<Zylafaun.Services.Generators.Counterpoint.Cadences.PlannedShape>(),
            Pins: Array.Empty<Zylafaun.Services.Generators.Counterpoint.Cadences.PlannedPitch>(),
            RestMinims: minims);
        Assert.Equal(9, Entry(-1).RestFromGivenIndex(9));
        Assert.Equal(-1, Entry(-1).HalfRestGivenIndex(9));
        Assert.Equal(12, Entry(1).RestFromGivenIndex(9));
        Assert.Equal(11, Entry(1).HalfRestGivenIndex(9));
        Assert.Equal(11, Entry(2).RestFromGivenIndex(9));
        Assert.Equal(-1, Entry(2).HalfRestGivenIndex(9));
        Assert.Equal(11, Entry(3).RestFromGivenIndex(9));
        Assert.Equal(10, Entry(3).HalfRestGivenIndex(9));
        Assert.Equal(9, Entry(6).RestFromGivenIndex(9));
        Assert.Equal(9, Entry(9).RestFromGivenIndex(9));   // clamped to the point's first
        Assert.Equal(-1, Entry(9).HalfRestGivenIndex(9));
    }

    [Fact]
    public void C107_EntryRests_DrawWithinTheWait_Deterministically()
    {
        // At least a minim, never longer than the wait (two minims a given
        // note); the same seed, phrase and slot always draw the same; a minim
        // is the commonest rest, as in the corpus.
        var counts = new Dictionary<int, int>();
        for (long seed = 0; seed < 2000; seed++)
            for (int delay = 1; delay <= 6; delay++)
            {
                int r = EntryRests.Draw(seed, 2, 1, delay, voiceCount: 4);
                Assert.Equal(r, EntryRests.Draw(seed, 2, 1, delay, voiceCount: 4));
                Assert.InRange(r, 1, 2 * delay);
                if (delay == 6) counts[r] = counts.GetValueOrDefault(r) + 1;
            }
        Assert.Equal(1, counts.MaxBy(kv => kv.Value).Key);
        Assert.Equal(0, EntryRests.Draw(5, 2, 1, 0, voiceCount: 4));
    }

    [Fact]
    public void C107_AVoiceSingsThroughItsDelay_AndRestsTheSecondHalfBeforeItsEntry()
    {
        // The plan of EntryDelay_RestsTheVoice above with a rest of one minim:
        // the voice sings through given note 9, sings ONE note over the first
        // half of given note 10 and rests its second half, then enters on 11.
        var (cf, phrases) = TwoPhrases();
        var slots = new[] { FloridBelow() };
        var plans = new List<ImitationPlanEntry>
        {
            new(Phrase: 1, FirstGivenIndex: 9, Entries: new[]
            {
                new ImitationEntry(Slot: 0, PreStatement: false,
                    BreathTones: Array.Empty<BreathTone>(),
                    EntryGivenIndex: 11,
                    Shapes: new[]
                    {
                        new Zylafaun.Services.Generators.Counterpoint.Cadences
                            .PlannedShape(11, GivenNoteRhythm.SingleNote),
                        new Zylafaun.Services.Generators.Counterpoint.Cadences
                            .PlannedShape(12, GivenNoteRhythm.TwoNotes),
                    },
                    Pins: new[]
                    {
                        new Zylafaun.Services.Generators.Counterpoint.Cadences
                            .PlannedPitch(11, 0, 50),
                        new Zylafaun.Services.Generators.Counterpoint.Cadences
                            .PlannedPitch(12, 0, 52),
                        new Zylafaun.Services.Generators.Counterpoint.Cadences
                            .PlannedPitch(12, 1, 53),
                    },
                    RestMinims: 1),
            }),
        };

        var success = Assert.IsType<JointVoiceSearchSuccess>(
            new JointVoiceSearchEngine(CalmPolicy())
                .Solve(Request(cf, phrases, plans, slots)));

        var below = success.Voices.Single(v => !v.Slot.Above).Events;
        long g9 = cf[9].StartChronons, g10 = cf[10].StartChronons, g11 = cf[11].StartChronons;
        long half = g10 + cf[10].LengthChronons / 2;
        // It sings through the delay's first given note.
        Assert.Contains(below, e => e.StartChronons >= g9 && e.StartChronons < g10);
        // One note over the first half of given note 10, stopping at the half.
        var inTen = below.Where(e => e.StartChronons >= g10 && e.StartChronons < g11).ToList();
        var single = Assert.Single(inTen);
        Assert.Equal(g10, single.StartChronons);
        Assert.Equal(half - g10, single.LengthChronons);
        // Nothing sounds over the second half: the rest before the entry.
        Assert.DoesNotContain(below, e => e.StartChronons < g11 && e.StartChronons + e.LengthChronons > half);
        // The entry is realized as planned.
        Assert.Equal(50, below.Single(e => e.StartChronons == g11).Pitch);
        Assert.Equal(52, below.Single(e => e.StartChronons == cf[12].StartChronons).Pitch);
    }

    [Fact]
    public void FuturePin_GovernsTheEarlierBuiltVoice_AndThePinRealizes()
    {
        // Ruling C74: the future-pin gate. The above voice is built FIRST
        // (C9-3); the below voice's planned soggetto tone at its given's
        // first attack must already govern the above voice's free choices —
        // every above-voice note sounding over the pinned given stands
        // pc-consonant with the pin — and the pin then realizes instead of
        // dying against a blind committed context.
        var (cf, phrases) = TwoPhrases();
        var slots = new[] { FloridAbove(), FloridBelow() };
        var plans = new List<ImitationPlanEntry>
        {
            new(Phrase: 1, FirstGivenIndex: 9, Entries: new[]
            {
                new ImitationEntry(Slot: 1, PreStatement: false,
                    BreathTones: Array.Empty<BreathTone>(),
                    EntryGivenIndex: 11,
                    Shapes: new[]
                    {
                        new Zylafaun.Services.Generators.Counterpoint.Cadences
                            .PlannedShape(11, GivenNoteRhythm.SingleNote),
                    },
                    Pins: new[]
                    {
                        new Zylafaun.Services.Generators.Counterpoint.Cadences
                            .PlannedPitch(11, 0, 50),
                    }),
            }),
        };

        var success = Assert.IsType<JointVoiceSearchSuccess>(
            new JointVoiceSearchEngine(CalmPolicy())
                .Solve(Request(cf, phrases, plans, slots)));

        Assert.False(success.Diagnostics.RefusalCounts
            .ContainsKey("imitation-entry-abandoned"));
        var below = success.Voices.Single(v => !v.Slot.Above).Events;
        Assert.Equal(50, below.Single(e => e.StartChronons == cf[11].StartChronons).Pitch);
        // The earlier-built voice's tones over the pinned given are
        // consonant with the pin — the C74 gate's binding fact.
        long g11Start = cf[11].StartChronons;
        long g11End = g11Start + cf[11].LengthChronons;
        var above = success.Voices.Single(v => v.Slot.Above).Events;
        foreach (var e in above.Where(e =>
            e.StartChronons < g11End && e.StartChronons + e.LengthChronons > g11Start))
        {
            int iv = ((e.Pitch - 50) % 12 + 12) % 12;
            Assert.True(iv is 0 or 3 or 4 or 7 or 8 or 9,
                $"above tone {e.Pitch} over the pinned given is not consonant with the pin 50 (ic {iv})");
        }
    }

    [Fact]
    public void FutureCadencePin_GovernsTheEarlierBuiltVoice_AndThePinRealizes()
    {
        // C74 first amendment: the future-pin gate reads CADENCE pins too.
        // The above voice is built first (C9-3); the below voice's planned
        // basizans close at its given's first attack must already govern the
        // above voice's free choices — every above-voice note sounding over
        // the pinned closing given stands pc-consonant with the close — and
        // the plan then realizes instead of dying against a blind committed
        // context (the seed-12345 m4 case: free whole notes held into a
        // pinned cadence column).
        var (cf, phrases) = TwoPhrases();
        var slots = new[] { FloridAbove(), FloridBelow() };
        var cadences = new List<Zylafaun.Services.Generators.Counterpoint.Cadences.CadencePlanEntry>
        {
            new(Phrase: 1,
                Grade: Zylafaun.Services.Generators.Counterpoint.Cadences.CadenceGrade.Weakened,
                ClosingTone: 62,
                Voices: new[]
                {
                    new Zylafaun.Services.Generators.Counterpoint.Cadences.CadenceVoicePlan(
                        Slot: 1,
                        Zylafaun.Services.Generators.Counterpoint.Cadences.CadenceRole.Basizans,
                        Zylafaun.Services.Generators.Counterpoint.Cadences.CadenceDevice.None,
                        Shapes: new[]
                        {
                            new Zylafaun.Services.Generators.Counterpoint.Cadences
                                .PlannedShape(17, GivenNoteRhythm.SingleNote),
                        },
                        Pins: new[]
                        {
                            new Zylafaun.Services.Generators.Counterpoint.Cadences
                                .PlannedPitch(16, -1, 57),
                            new Zylafaun.Services.Generators.Counterpoint.Cadences
                                .PlannedPitch(17, 0, 50, ClosingTone: true),
                        }),
                }),
        };

        var success = Assert.IsType<JointVoiceSearchSuccess>(
            new JointVoiceSearchEngine(CalmPolicy())
                .Solve(RequestWithCadences(cf, phrases, cadences, slots)));

        Assert.False(success.Diagnostics.RefusalCounts
            .ContainsKey("cadence-plan-abandoned"));
        var below = success.Voices.Single(v => !v.Slot.Above).Events;
        Assert.Equal(50, below.Single(e => e.StartChronons == cf[17].StartChronons).Pitch);
        // The earlier-built voice's tones over the pinned closing given are
        // consonant with the close pin — the amendment's binding fact.
        long g17Start = cf[17].StartChronons;
        long g17End = g17Start + cf[17].LengthChronons;
        var above = success.Voices.Single(v => v.Slot.Above).Events;
        foreach (var e in above.Where(e =>
            e.StartChronons < g17End && e.StartChronons + e.LengthChronons > g17Start))
        {
            int iv = ((e.Pitch - 50) % 12 + 12) % 12;
            Assert.True(iv is 0 or 3 or 4 or 7 or 8 or 9,
                $"above tone {e.Pitch} over the pinned close is not consonant with the pin 50 (ic {iv})");
        }
    }

    private static JointVoiceSearchRequest RequestWithCadences(
        IReadOnlyList<VoiceEvent> cf, IReadOnlyList<(ulong, ulong)> phrases,
        IReadOnlyList<Zylafaun.Services.Generators.Counterpoint.Cadences.CadencePlanEntry> cadences,
        params FreeVoiceSlotSpec[] slots)
        => new(
            new List<FixedVoiceSpec> { new("Cantus", cf, JudgePairwise: true) },
            slots.ToList(), phrases,
            DDorian(), RuleWeights.None, Seed: 12345,
            CadencePlans: cadences);

    [Fact]
    public void RefusedSoggettoTone_AbandonsOnlyThatVoicesEntry()
    {
        // An above-voice pin BELOW the cantus is statically refused
        // (cantus-side, which imitation pins do NOT bypass); after the
        // failure limit that voice's entry is abandoned — and the other
        // voice's entry still realizes.
        var (cf, phrases) = TwoPhrases();
        var slots = new[] { FloridAbove(), FloridBelow() };
        var plans = new List<ImitationPlanEntry>
        {
            new(Phrase: 1, FirstGivenIndex: 9, Entries: new[]
            {
                new ImitationEntry(Slot: 0, PreStatement: false,
                    BreathTones: Array.Empty<BreathTone>(),
                    EntryGivenIndex: 10,
                    Shapes: new[]
                    {
                        new Zylafaun.Services.Generators.Counterpoint.Cadences
                            .PlannedShape(10, GivenNoteRhythm.SingleNote),
                    },
                    Pins: new[]
                    {
                        new Zylafaun.Services.Generators.Counterpoint.Cadences
                            .PlannedPitch(10, 0, 50), // below the chant: refused
                    }),
                new ImitationEntry(Slot: 1, PreStatement: false,
                    BreathTones: Array.Empty<BreathTone>(),
                    EntryGivenIndex: 11,
                    Shapes: new[]
                    {
                        new Zylafaun.Services.Generators.Counterpoint.Cadences
                            .PlannedShape(11, GivenNoteRhythm.SingleNote),
                    },
                    Pins: new[]
                    {
                        new Zylafaun.Services.Generators.Counterpoint.Cadences
                            .PlannedPitch(11, 0, 50),
                    }),
            }),
        };

        var success = Assert.IsType<JointVoiceSearchSuccess>(
            new JointVoiceSearchEngine(CalmPolicy())
                .Solve(Request(cf, phrases, plans, slots)));

        Assert.True(success.Diagnostics.RefusalCounts
            .ContainsKey("imitation-entry-abandoned"));
        var below = success.Voices.Single(v => !v.Slot.Above).Events;
        Assert.Equal(50, below.Single(e => e.StartChronons == cf[11].StartChronons).Pitch);
        // The abandoned voice still entered late (its opening rest is
        // structural) and now freely — above the cantus.
        var above = success.Voices.Single(v => v.Slot.Above).Events;
        var entryNote = above.First(e => e.StartChronons >= cf[10].StartChronons);
        Assert.True(entryNote.Pitch > cf[10].Pitch);
    }

    [Fact]
    public void NoImitationPlans_IsByteIdenticalToThePrePlanEngine()
    {
        var (cf, phrases) = TwoPhrases();
        var slots = new[] { FloridAbove(), FloridBelow() };

        var withNull = Assert.IsType<JointVoiceSearchSuccess>(
            new JointVoiceSearchEngine(CalmPolicy())
                .Solve(Request(cf, phrases, null, slots)));
        var withEmpty = Assert.IsType<JointVoiceSearchSuccess>(
            new JointVoiceSearchEngine(CalmPolicy())
                .Solve(Request(cf, phrases, Array.Empty<ImitationPlanEntry>(), slots)));

        for (int v = 0; v < withNull.Voices.Count; v++)
            Assert.Equal(
                withNull.Voices[v].Events.Select(e => (e.StartChronons, e.LengthChronons, e.Pitch)),
                withEmpty.Voices[v].Events.Select(e => (e.StartChronons, e.LengthChronons, e.Pitch)));
    }
}
