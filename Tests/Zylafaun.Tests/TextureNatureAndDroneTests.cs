using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.GregorianChant;

namespace Zylafaun.Tests;

/// <summary>
/// "The texture produced must match the texture given" (user, 2026-07-08, after
/// C.F.-with-drone realized as first-species counterpoint). Pins: the engine-side
/// texture-nature table stays in lockstep with the Views catalog; a bare texture
/// unit's effective counts are the texture's own (not the generic 1-above); drone
/// textures realize an actual DRONE — a pedal on the modal final, placed not
/// composed, exempt from dissonance judgment — continuous or intermittent.
/// </summary>
public class TextureNatureAndDroneTests
{
    private const long Seed = 424242;

    // ── The nature table vs. the Views catalog (no drift) ────────────────────

    [Fact]
    public void NatureTable_MatchesTheViewsCatalog()
    {
        var catalog = Zylafaun.Views.Controls.ContrapuntalStyleSelector
            .OrganumTextureCatalog.Entries;

        foreach (var entry in catalog)
        {
            var nature = TextureNatures.ByTextureKey(entry.Key);
            Assert.NotNull(nature);
            Assert.Equal(entry.DefaultAbove, nature!.NaturalAbove);
            Assert.Equal(entry.DefaultBelow, nature.NaturalBelow);
            Assert.Equal(entry.HasDrone, nature.HasDrone);
            Assert.Equal(entry.VariableVoices, nature.VariableVoices);
        }
    }

    [Fact]
    public void NatureTable_UnknownKey_IsNull()
    {
        Assert.Null(TextureNatures.ByTextureKey("no-such-texture"));
        Assert.Null(TextureNatures.ByTextureKey(null));
    }

    // ── Effective counts follow the texture's nature ─────────────────────────

    [Fact]
    public void BareDroneUnit_CountsAreTheTextures_NotTheGenericDefault()
    {
        // The defect: a bare cf-drone fell back to 1 above / 0 below and realized
        // as a free voice ABOVE the chant. The texture's nature is 0/1.
        var bare = new TextureUnitEntry("cf-drone", 1.0);
        Assert.Equal(0, bare.EffectiveFreeVoicesAbove);
        Assert.Equal(1, bare.EffectiveFreeVoicesBelow);

        // Explicit user-set counts still win over the nature.
        var set = bare with { FreeVoicesAbove = 1 };
        Assert.Equal(1, set.EffectiveFreeVoicesAbove);

        // Unknown keys keep the generic defaults (newer-build libraries load).
        var unknown = new TextureUnitEntry("no-such-texture", 1.0);
        Assert.Equal(FreeVoiceLimits.DefaultAbove, unknown.EffectiveFreeVoicesAbove);
        Assert.Equal(FreeVoiceLimits.DefaultBelow, unknown.EffectiveFreeVoicesBelow);
    }

    // ── The drone plan ───────────────────────────────────────────────────────

    [Fact]
    public void DronePlan_OnlyForDroneTextures_CarriesExtentAndCharacter()
    {
        var continuous = TextureNatures.DronePlanFor(new TextureUnitEntry("cf-drone", 1.0));
        Assert.NotNull(continuous);
        Assert.False(continuous!.Intermittent);
        Assert.Null(continuous.Octave); // null = the default octave below the final

        var pedal = TextureNatures.DronePlanFor(
            new TextureUnitEntry("cf-drone", 1.0, DroneOctave: 3));
        Assert.Equal(3, pedal!.Octave);

        var intermittent = TextureNatures.DronePlanFor(
            new TextureUnitEntry("cf-intermittent-drone", 1.0,
                DroneExtent: TextureUnitEntry.DroneExtentPercent, DronePercent: 60));
        Assert.NotNull(intermittent);
        Assert.True(intermittent!.Intermittent);
        Assert.Equal(TextureUnitEntry.DroneExtentPercent, intermittent.Extent);
        Assert.Equal(60, intermittent.Percent);

        Assert.Null(TextureNatures.DronePlanFor(new TextureUnitEntry("organum-a", 1.0)));
        Assert.Null(TextureNatures.DronePlanFor(new TextureUnitEntry("cf-upper-free", 1.0)));
    }

    // ── End-to-end: the drone is a drone ─────────────────────────────────────

    /// <summary>A well-formed metric, recipe-bearing store asset, or null (test self-skips).</summary>
    private static MelodyAsset? StoreTemplate()
    {
        var cf = StoreCfTestSource.FirstWellFormedMetricCf();
        // Ruling C12: deployment normalizes an imported chant CF to semibreves.
        // These tests derive their expectations (total span, phrase runs, breath
        // positions) from the template, so it is normalized here the same way —
        // the deployment's second pass is idempotent.
        return cf is null ? null : CantusFirmusSemibreveNormalizer.Normalize(cf);
    }

    private static CounterpointStyleAgentDefinition AgentWithTexture(string textureKey) =>
        CounterpointStyleAgentDefinition.CreateNew(
            $"{textureKey} test agent",
            new List<TextureUnitEntry> { new(textureKey, 1.0) });

    [Fact]
    public void Deployment_CfDrone_RealizesAContinuousPedal()
    {
        var cf = StoreTemplate();
        if (cf is null) return; // no local store — self-skip

        var result = CounterpointAgentDeployment.Deploy(
            new InMemoryBlackboard(), AgentWithTexture("cf-drone"), Seed, cf,
            new GregorianCantusFirmusCommissioner());

        Assert.True(result.Success, result.Message);
        var drone = Assert.Single(result.Piece!.Voices);
        Assert.Equal("Drone", drone.Name);
        Assert.False(drone.Above);

        // One held tone spanning the whole piece, on the modal final an octave
        // below, with NO violations (the pedal exemption: never judged).
        var note = Assert.Single(drone.Events);
        Assert.Equal(0, note.StartChronons);
        Assert.Equal((long)cf.TotalChronons, note.LengthChronons);
        int final = result.Piece.Mode.Finalis == 0 ? 60 : result.Piece.Mode.Finalis;
        Assert.Equal(final - 12, note.Pitch);
        Assert.Empty(drone.Violations);
    }

    [Fact]
    public void Deployment_DroneOctave_PlacesThePedalRegister()
    {
        // The drone octave (user, 2026-07-08): the drone sounds the modal final,
        // the unit's chosen number of octaves below its register — 0 = at the
        // final, 3 = organ-pedal territory. Persisted per unit, applied at
        // realization.
        var cf = StoreTemplate();
        if (cf is null) return; // no local store — self-skip

        var agent = CounterpointStyleAgentDefinition.CreateNew(
            "Pedal drone agent",
            new List<TextureUnitEntry> { new("cf-drone", 1.0, DroneOctave: 3) });
        var result = CounterpointAgentDeployment.Deploy(
            new InMemoryBlackboard(), agent, Seed, cf,
            new GregorianCantusFirmusCommissioner());

        Assert.True(result.Success, result.Message);
        var drone = Assert.Single(result.Piece!.Voices);
        int final = result.Piece.Mode.Finalis == 0 ? 60 : result.Piece.Mode.Finalis;
        Assert.Equal(final - 36, Assert.Single(drone.Events).Pitch);

        // Octave 0: the drone sits AT the final, inside the chant's register.
        var atFinal = CounterpointStyleAgentDefinition.CreateNew(
            "In-range drone agent",
            new List<TextureUnitEntry> { new("cf-drone", 1.0, DroneOctave: 0) });
        var result0 = CounterpointAgentDeployment.Deploy(
            new InMemoryBlackboard(), atFinal, Seed, cf,
            new GregorianCantusFirmusCommissioner());
        Assert.True(result0.Success, result0.Message);
        Assert.Equal(final, Assert.Single(result0.Piece!.Voices[0].Events).Pitch);
    }

    [Fact]
    public void Deployment_StructuralRests_DroneBreathesAtTheDeepestBoundaries()
    {
        // A kind of CONTINUOUS drone (user ruling, 2026-07-08): holds through
        // ordinary breaths, RESTS during the C.F.'s longest structural rests
        // (the maximal-length gaps between phrase runs), retakes after each.
        var cf = StoreTemplate();
        if (cf is null) return; // no local store — self-skip

        var agent = CounterpointStyleAgentDefinition.CreateNew(
            "Structural-rest drone agent",
            new List<TextureUnitEntry>
            {
                new("cf-drone", 1.0, DroneRestsAtStructuralBreaks: true),
            });
        var result = CounterpointAgentDeployment.Deploy(
            new InMemoryBlackboard(), agent, Seed, cf,
            new GregorianCantusFirmusCommissioner());
        Assert.True(result.Success, result.Message);
        var drone = Assert.Single(result.Piece!.Voices);

        // Compute the maximal gaps the same way from the CF's phrase runs.
        var runs = PhraseSpanExtractor.Extract(cf);
        var gaps = new List<(ulong Start, ulong End)>();
        for (int i = 1; i < runs.Count; i++)
            if (runs[i].Span.Start > runs[i - 1].Span.End)
                gaps.Add((runs[i - 1].Span.End, runs[i].Span.Start));
        if (gaps.Count == 0) return; // single-run CF: nothing to assert against

        // Structural = at least twice the median gap ("substantially longer
        // than the others") — mirrors the realizer's rule.
        var lengths = gaps.Select(g => g.End - g.Start).OrderBy(x => x).ToList();
        ulong median = lengths[(lengths.Count - 1) / 2];
        var breaks = gaps.Where(g => g.End - g.Start >= 2 * median).ToList();

        // One drone note per segment between the longest rests…
        Assert.Equal(breaks.Count + 1, drone.Events.Count);
        // …and no drone note sounds INSIDE a longest rest.
        foreach (var ev in drone.Events)
            foreach (var (gapStart, gapEnd) in breaks)
                Assert.False(
                    (ulong)ev.StartChronons < gapEnd
                    && (ulong)(ev.StartChronons + ev.LengthChronons) > gapStart,
                    $"drone note [{ev.StartChronons},{ev.StartChronons + ev.LengthChronons}) "
                    + $"sounds inside the structural rest [{gapStart},{gapEnd})");
    }

    [Fact]
    public void Deployment_HeadStart_DroneEntersAloneBeforeTheChant()
    {
        // The head start (user, 2026-07-09): the drone enters alone and sounds
        // the set length before the chant begins — the whole chant timeline is
        // displaced by that amount; the drone still starts at zero.
        var cf = StoreTemplate();
        if (cf is null) return; // no local store — self-skip

        ulong w = Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        var agent = CounterpointStyleAgentDefinition.CreateNew(
            "Head-start drone agent",
            new List<TextureUnitEntry>
            {
                new("cf-drone", 1.0, DroneHeadStartChronons: w),
            });
        var result = CounterpointAgentDeployment.Deploy(
            new InMemoryBlackboard(), agent, Seed, cf,
            new GregorianCantusFirmusCommissioner());
        Assert.True(result.Success, result.Message);

        // The chant is displaced by the head start; the drone starts at zero
        // and spans the head start plus the whole displaced chant.
        Assert.Equal((long)w, result.Piece!.CantusFirmus.Min(ev => ev.StartChronons));
        var drone = Assert.Single(result.Piece.Voices);
        var note = Assert.Single(drone.Events);
        Assert.Equal(0, note.StartChronons);
        Assert.Equal((long)(cf.TotalChronons + w), note.LengthChronons);
    }

    [Fact]
    public void Deployment_HeadStart_IntermittentDroneCoversTheIntro()
    {
        // The intermittent drone's occurrences follow the phrase runs, which the
        // head start displaces along with the chant — so the FIRST occurrence
        // must pull back to zero and enter alone, or the intro is dead silence
        // in every voice (user report, 2026-07-10).
        var cf = StoreTemplate();
        if (cf is null) return; // no local store — self-skip

        ulong w = Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        var agent = CounterpointStyleAgentDefinition.CreateNew(
            "Intermittent head-start agent",
            new List<TextureUnitEntry>
            {
                new("cf-intermittent-drone", 1.0, DroneHeadStartChronons: w),
            });
        var result = CounterpointAgentDeployment.Deploy(
            new InMemoryBlackboard(), agent, Seed, cf,
            new GregorianCantusFirmusCommissioner());
        Assert.True(result.Success, result.Message);

        // The chant is displaced by the head start; the drone's first
        // occurrence starts at ZERO and holds through the intro into the
        // first phrase run — no leading silence.
        Assert.Equal((long)w, result.Piece!.CantusFirmus.Min(ev => ev.StartChronons));
        var drone = Assert.Single(result.Piece.Voices);
        var first = drone.Events.OrderBy(ev => ev.StartChronons).First();
        Assert.Equal(0, first.StartChronons);
        Assert.True((ulong)first.LengthChronons > w,
            "the first drone occurrence must cover the intro and reach into the first phrase run");
    }

    [Fact]
    public void Deployment_InternalRestValue_DroneRetakesBeforeTheChant()
    {
        // The break-rest value (user, 2026-07-09): the drone releases with the
        // chant at the seam, rests exactly the set length, then retakes —
        // BEFORE the chant when the set rest is shorter than the chant's own.
        var cf = StoreTemplate();
        if (cf is null) return; // no local store — self-skip

        ulong quarter = Zylafaun.Models.ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        var agent = CounterpointStyleAgentDefinition.CreateNew(
            "Retake-early drone agent",
            new List<TextureUnitEntry>
            {
                new("cf-drone", 1.0,
                    DroneRestsAtStructuralBreaks: true,
                    DroneInternalRestChronons: quarter),
            });
        var result = CounterpointAgentDeployment.Deploy(
            new InMemoryBlackboard(), agent, Seed, cf,
            new GregorianCantusFirmusCommissioner());
        Assert.True(result.Success, result.Message);
        var drone = Assert.Single(result.Piece!.Voices);

        // Locate the longest-class gaps the same way the realizer does.
        var runs = PhraseSpanExtractor.Extract(cf);
        var gaps = new List<(ulong Start, ulong End)>();
        for (int i = 1; i < runs.Count; i++)
            if (runs[i].Span.Start > runs[i - 1].Span.End)
                gaps.Add((runs[i - 1].Span.End, runs[i].Span.Start));
        if (gaps.Count == 0) return; // single-run CF — nothing to assert
        var lengths = gaps.Select(g => g.End - g.Start).OrderBy(x => x).ToList();
        ulong median = lengths[(lengths.Count - 1) / 2];
        var breaks = gaps.Where(g => g.End - g.Start >= 2 * median)
            .Where(g => g.End - g.Start > quarter) // retake-early only visible here
            .ToList();
        if (breaks.Count == 0) return;

        // After each such break, a drone note starts exactly a quarter after
        // the seam — earlier than the chant's own re-entry.
        foreach (var (gapStart, gapEnd) in breaks)
        {
            Assert.Contains(drone.Events, ev =>
                (ulong)ev.StartChronons == gapStart + quarter);
            Assert.True(gapStart + quarter < gapEnd);
        }
    }

    [Fact]
    public void Library_RoundTripsTheDroneOctave()
    {
        var storageDir = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), "ZylafaunTests", "CounterpointAgents",
            Guid.NewGuid().ToString("N"));
        try
        {
            var agent = CounterpointStyleAgentDefinition.CreateNew(
                "Octave round-trip",
                new List<TextureUnitEntry>
                {
                    new("cf-drone", 1.0, DroneOctave: 4, DroneRestsAtStructuralBreaks: true,
                        DroneHeadStartChronons: 111UL, DroneInternalRestChronons: 222UL),
                    // Only the intermittent segment/solo bounds set (user,
                    // 2026-07-10): count mode for the segment, percent mode
                    // for the solo; everything else stays null.
                    new("cf-intermittent-drone", 1.0,
                        DroneSegmentBreakLevel: TextureUnitEntry.BreakLevelPhraseMedial,
                        DroneSegmentBreakCount: 3,
                        DroneSoloBreakLevel: TextureUnitEntry.BreakLevelChantUnit,
                        DroneSoloBreakPercent: 25,
                        DroneReintroPercent: 66.7),
                });

            new CounterpointAgentLibrary(storageDir).Save(agent);
            var loaded = new CounterpointAgentLibrary(storageDir).ById(agent.AgentId)!;

            Assert.Equal(4, loaded.TextureSection[0].DroneOctave);
            Assert.Equal(true, loaded.TextureSection[0].DroneRestsAtStructuralBreaks);
            Assert.Equal(111UL, loaded.TextureSection[0].DroneHeadStartChronons);
            Assert.Equal(222UL, loaded.TextureSection[0].DroneInternalRestChronons);
            Assert.Null(loaded.TextureSection[0].DroneSegmentBreakLevel);
            Assert.Null(loaded.TextureSection[0].DroneSegmentBreakCount);
            Assert.Null(loaded.TextureSection[0].DroneSoloBreakPercent);
            Assert.Null(loaded.TextureSection[1].DroneOctave);
            Assert.Null(loaded.TextureSection[1].DroneRestsAtStructuralBreaks);
            Assert.Null(loaded.TextureSection[1].DroneHeadStartChronons);
            Assert.Null(loaded.TextureSection[1].DroneInternalRestChronons);
            Assert.Equal(TextureUnitEntry.BreakLevelPhraseMedial,
                loaded.TextureSection[1].DroneSegmentBreakLevel);
            Assert.Equal(3, loaded.TextureSection[1].DroneSegmentBreakCount);
            Assert.Null(loaded.TextureSection[1].DroneSegmentBreakPercent);
            Assert.Equal(TextureUnitEntry.BreakLevelChantUnit,
                loaded.TextureSection[1].DroneSoloBreakLevel);
            Assert.Null(loaded.TextureSection[1].DroneSoloBreakCount);
            Assert.Equal(25, loaded.TextureSection[1].DroneSoloBreakPercent);
            Assert.Null(loaded.TextureSection[0].DroneReintroChronons);
            Assert.Null(loaded.TextureSection[0].DroneReintroPercent);
            Assert.Null(loaded.TextureSection[1].DroneReintroChronons);
            Assert.Equal(66.7, loaded.TextureSection[1].DroneReintroPercent);
        }
        finally
        {
            try { System.IO.Directory.Delete(storageDir, recursive: true); } catch { }
        }
    }

    [Fact]
    public void Deployment_CfDrone_PlaysAsOneSustainedTone()
    {
        // The assembler splits the drone at every barline (the score grid needs
        // that), but the tie flags must survive so playback re-fuses the chain —
        // without them the drone repercussed once per measure (user report,
        // 2026-07-08; the parameterized ZyNote constructor left its duration record
        // null and the old null-guard dropped the tie).
        var cf = StoreTemplate();
        if (cf is null) return; // no local store — self-skip

        var result = CounterpointAgentDeployment.Deploy(
            new InMemoryBlackboard(), AgentWithTexture("cf-drone"), Seed, cf,
            new GregorianCantusFirmusCommissioner());
        Assert.True(result.Success, result.Message);

        // Feed the FULL multi-channel list — exactly what PlayNotesAsync gets.
        // (A drone-only list masks the interleaving defect: the old merge
        // required a chain's continuation to be the immediately next element of
        // the flat time sort, so other voices' notes broke the chain.)
        int droneChannel = result.Assembled!.VoiceChannelIndices[0];
        var merged = Zylafaun.Services.Playback.ScheduledPlaybackService
            .MergeTiedSegments(result.Assembled.PlaybackNotes);

        var one = Assert.Single(merged.Where(n => n.Channel == droneChannel));
        Assert.Equal(cf.TotalChronons, one.MetricChronons);
    }

    [Fact]
    public void Deployment_CfDrone_BarEvents_CarryTheFullTieChain()
    {
        // The Note Properties editor reads the BAR events, not the playback
        // list — the user observed right ties without left ties there
        // (2026-07-08). This walks the assembled composition's drone channel
        // exactly as the editor does and asserts the chain [Right][Both…][Left].
        var cf = StoreTemplate();
        if (cf is null) return; // no local store — self-skip

        var result = CounterpointAgentDeployment.Deploy(
            new InMemoryBlackboard(), AgentWithTexture("cf-drone"), Seed, cf,
            new GregorianCantusFirmusCommissioner());
        Assert.True(result.Success, result.Message);

        int droneChannel = result.Assembled!.VoiceChannelIndices[0];
        var segments = result.Assembled.Composition.Measures
            .Select(m => m.GetChannelBar(droneChannel))
            .Where(b => b is not null)
            .SelectMany(b => b!.Events)
            .OfType<ZyNote>()
            .OrderBy(n => n.AbsoluteStartTime)
            .ToList();

        Assert.True(segments.Count > 1, "the drone must span several measures");
        for (int i = 0; i < segments.Count; i++)
        {
            var tie = segments[i].Tie;
            bool first = i == 0, last = i == segments.Count - 1;
            Assert.True(first || tie.HasFlag(TieFlags.Left),
                $"segment {i} (measure {segments[i].MeasureNumber}) lacks its LEFT tie (tie={tie})");
            Assert.True(last || tie.HasFlag(TieFlags.Right),
                $"segment {i} (measure {segments[i].MeasureNumber}) lacks its RIGHT tie (tie={tie})");
        }
    }

    [Fact]
    public void Deployment_IntermittentDrone_AlternatesSegmentsAndSolos()
    {
        // The realized timing (user spec, 2026-07-10) replaces the provisional
        // one-note-per-phrase placeholder: with the default bounds (segment =
        // first phrase-final break, solo = the next) the drone alternates —
        // sounding through one stretch, silent through the next. The planner is
        // the source of truth; the deployed drone must mirror it exactly.
        var cf = StoreTemplate();
        if (cf is null) return; // no local store — self-skip

        var result = CounterpointAgentDeployment.Deploy(
            new InMemoryBlackboard(), AgentWithTexture("cf-intermittent-drone"), Seed, cf,
            new GregorianCantusFirmusCommissioner());

        Assert.True(result.Success, result.Message);
        var drone = Assert.Single(result.Piece!.Voices);
        Assert.Equal("Drone", drone.Name);

        var runs = PhraseSpanExtractor.Extract(cf);
        var plan = TextureNatures.DronePlanFor(new TextureUnitEntry("cf-intermittent-drone", 1.0))!;
        var expected = IntermittentDronePlanner.Plan(cf, runs, plan);

        Assert.Equal(expected.DroneSpans.Count, drone.Events.Count);
        for (int i = 0; i < expected.DroneSpans.Count; i++)
        {
            Assert.Equal((long)expected.DroneSpans[i].Start, drone.Events[i].StartChronons);
            Assert.Equal((long)expected.DroneSpans[i].End,
                drone.Events[i].StartChronons + drone.Events[i].LengthChronons);
        }

        // The drone starts WITH the music (no head start here) and, when the CF
        // has more than one phrase, actually alternates: silent stretches
        // separate consecutive spans.
        Assert.Equal((long)runs[0].Span.Start, drone.Events[0].StartChronons);
        if (runs.Count > 2)
        {
            Assert.True(drone.Events.Count > 1, "a multi-phrase CF must yield more than one drone segment");
            for (int i = 1; i < drone.Events.Count; i++)
                Assert.True(drone.Events[i - 1].StartChronons + drone.Events[i - 1].LengthChronons
                            < drone.Events[i].StartChronons,
                    "consecutive drone segments must be separated by a solo (silent) stretch");
        }
    }

    [Fact]
    public void Deployment_IntermittentDrone_ReintroInsertsTimeBeforeTheMelodyResumes()
    {
        // The re-intro (user, 2026-07-10): at each re-entry the drone sounds
        // alone the set length before the melody resumes; the time is INSERTED,
        // so the chant after the seam displaces later and the piece lengthens.
        var cf = StoreTemplate();
        if (cf is null) return; // no local store — self-skip

        ulong quarter = Zylafaun.Models.ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        var agent = CounterpointStyleAgentDefinition.CreateNew(
            "Re-intro drone agent",
            new List<TextureUnitEntry>
            {
                new("cf-intermittent-drone", 1.0, DroneReintroChronons: quarter),
            });
        var result = CounterpointAgentDeployment.Deploy(
            new InMemoryBlackboard(), agent, Seed, cf,
            new GregorianCantusFirmusCommissioner());
        Assert.True(result.Success, result.Message);

        var runs = PhraseSpanExtractor.Extract(cf);
        var plan = TextureNatures.DronePlanFor(
            new TextureUnitEntry("cf-intermittent-drone", 1.0, DroneReintroChronons: quarter))!;
        var expected = IntermittentDronePlanner.Plan(cf, runs, plan);
        if (expected.Insertions.Count == 0) return; // too short for a re-entry — self-skip

        // Every insertion is the fixed quarter, and the piece grew by their sum.
        Assert.All(expected.Insertions, i => Assert.Equal(quarter, i.Amount));
        Assert.Equal(quarter * (ulong)expected.Insertions.Count, expected.TotalInserted);

        // At the first re-entry: the drone enters ALONE at the displaced seam
        // minus its lead, and the melody's resuming note sits exactly a quarter
        // later than the drone's re-entry.
        var firstInsertion = expected.Insertions[0];
        ulong resumeDisplaced = expected.Map(firstInsertion.At);
        var drone = Assert.Single(result.Piece!.Voices);
        Assert.Contains(drone.Events, ev =>
            (ulong)ev.StartChronons == resumeDisplaced - quarter);
        Assert.Contains(result.Piece.CantusFirmus, ev =>
            (ulong)ev.StartChronons == resumeDisplaced);
    }

    [Fact]
    public void Deployment_IntermittentDrone_PercentReintroScalesToTheSeamsRest()
    {
        // The percent option (user ruling, 2026-07-10: it also INSERTS): the
        // lead is a floating-point percent of the seam's own rest — 100% means
        // a lead exactly as long as the rest the melody was already taking.
        var cf = StoreTemplate();
        if (cf is null) return; // no local store — self-skip

        var unit = new TextureUnitEntry("cf-intermittent-drone", 1.0, DroneReintroPercent: 100.0);
        var runs = PhraseSpanExtractor.Extract(cf);
        var plan = TextureNatures.DronePlanFor(unit)!;
        var expected = IntermittentDronePlanner.Plan(cf, runs, plan);
        if (expected.Insertions.Count == 0) return; // too short for a re-entry — self-skip

        // Each insertion equals its seam's rest: the melody resumed at
        // insertion.At, and the rest ended there — so the drone's lead starts
        // exactly one rest-length before the displaced resume point.
        Assert.All(expected.Insertions, i => Assert.True(i.Amount > 0));

        var agent = CounterpointStyleAgentDefinition.CreateNew(
            "Percent re-intro agent", new List<TextureUnitEntry> { unit });
        var result = CounterpointAgentDeployment.Deploy(
            new InMemoryBlackboard(), agent, Seed, cf,
            new GregorianCantusFirmusCommissioner());
        Assert.True(result.Success, result.Message);

        var drone = Assert.Single(result.Piece!.Voices);
        var firstInsertion = expected.Insertions[0];
        ulong resumeDisplaced = expected.Map(firstInsertion.At);
        Assert.Contains(drone.Events, ev =>
            (ulong)ev.StartChronons == resumeDisplaced - firstInsertion.Amount);
        Assert.Contains(result.Piece.CantusFirmus, ev =>
            (ulong)ev.StartChronons == resumeDisplaced);
    }

    [Fact]
    public void Deployment_OrganumWithDrone_FloridVoiceAboveAndPedalBelow()
    {
        var cf = StoreTemplate();
        if (cf is null) return; // no local store — self-skip

        // Organum A with drone under the Aquitanian style: the organal voice
        // above melismates (florid), the drone below is a single pedal.
        var agent = AgentWithTexture("organum-a-drone") with { StyleLabel = "Aquitanian polyphony" };
        var result = CounterpointAgentDeployment.Deploy(
            new InMemoryBlackboard(), agent, Seed, cf,
            new GregorianCantusFirmusCommissioner());

        Assert.True(result.Success, result.Message);
        Assert.Equal(2, result.Piece!.Voices.Count);

        var organal = result.Piece.Voices.Single(v => v.Above);
        var drone = result.Piece.Voices.Single(v => !v.Above);
        Assert.True(organal.Events.Count > result.Piece.CantusFirmus.Count,
            "the organal voice must be florid under Aquitanian");
        Assert.Equal("Drone", drone.Name);
        Assert.Single(drone.Events);
    }

    [Fact]
    public void IntermittentDrone_EndWithDrone_ExtendsTheFinalSegmentToThePieceEnd()
    {
        // The end-with-drone checkbox (user, 2026-07-10): unchecked, the piece
        // may end with or without a drone, however the alternation lands;
        // checked, a pattern that would end drone-less instead holds its LAST
        // drone segment to the end of the cantus firmus, uninterrupted.
        var cf = StoreTemplate();
        if (cf is null) return; // no local store — self-skip

        var runs = PhraseSpanExtractor.Extract(cf);
        var off = IntermittentDronePlanner.Plan(cf, runs,
            TextureNatures.DronePlanFor(new TextureUnitEntry("cf-intermittent-drone", 1.0))!);
        var on = IntermittentDronePlanner.Plan(cf, runs,
            TextureNatures.DronePlanFor(new TextureUnitEntry("cf-intermittent-drone", 1.0,
                DroneEndWithDrone: true))!);
        if (off.DroneSpans.Count == 0) return; // no drone at all — self-skip

        // Checked: the final drone span always reaches the (displaced) piece end.
        Assert.Equal(on.Map(cf.TotalChronons), on.DroneSpans[^1].End);

        // When the unchecked pattern ended drone-less, checked extends that SAME
        // final segment — same start, new end — adding no extra alternation.
        if (off.DroneSpans[^1].End < off.Map(cf.TotalChronons))
        {
            Assert.Equal(off.DroneSpans.Count, on.DroneSpans.Count);
            Assert.Equal(off.DroneSpans[^1].Start, on.DroneSpans[^1].Start);
        }
    }

    [Fact]
    public void Library_RoundTripsEndWithDrone()
    {
        var storageDir = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), "ZylafaunTests", "CounterpointAgents",
            Guid.NewGuid().ToString("N"));
        try
        {
            var agent = CounterpointStyleAgentDefinition.CreateNew(
                "End-with-drone round-trip",
                new List<TextureUnitEntry>
                {
                    new("cf-intermittent-drone", 1.0, DroneEndWithDrone: true),
                    new("cf-drone", 1.0), // unset stays null (inherit/off)
                });

            new CounterpointAgentLibrary(storageDir).Save(agent);
            var loaded = new CounterpointAgentLibrary(storageDir).ById(agent.AgentId)!;

            Assert.Equal(true, loaded.TextureSection[0].DroneEndWithDrone);
            Assert.Null(loaded.TextureSection[1].DroneEndWithDrone);
        }
        finally
        {
            try { System.IO.Directory.Delete(storageDir, recursive: true); } catch { }
        }
    }
}
