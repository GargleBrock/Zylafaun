using System;
using System.Collections.Generic;
using System.Collections.Immutable;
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
/// Phase 4 of the counterpoint agent generator: multi-voice realization under the
/// ISS-089 decision (counts set by the user or the composition system, absolute
/// limit four per side; the generator stays sealed and two-voice; the blackboard
/// assembles one run per voice). Pins: count clamping and defaults; single-voice
/// parity (voice 1 above reproduces the Phase-3 pipeline exactly); register
/// placement (below voices sit below the CF); per-voice determinism; the
/// inter-voice judging pass; the N-branch structure tree; and the N-channel
/// assembly. Asset-backed tests self-skip when the local store is empty.
/// </summary>
public class MultiVoiceCompositionTests
{
    private const long Seed = 777001;

    private static MelodyAsset? StoreCf() => StoreCfTestSource.FirstWellFormedMetricCf();

    // ── Counts: authority + limits ───────────────────────────────────────────

    [Fact]
    public void Entry_EffectiveCounts_DefaultAndClamp()
    {
        var plain = new TextureUnitEntry("organum-a", 1.0);
        Assert.Equal(1, plain.EffectiveFreeVoicesAbove); // default: the two-voice cut
        Assert.Equal(0, plain.EffectiveFreeVoicesBelow);

        var excessive = plain with { FreeVoicesAbove = 99, FreeVoicesBelow = -3 };
        Assert.Equal(FreeVoiceLimits.AbsoluteMax, excessive.EffectiveFreeVoicesAbove); // 4
        Assert.Equal(0, excessive.EffectiveFreeVoicesBelow);
    }

    [Fact]
    public void Entry_EffectiveCounts_CapTotalAtFour()
    {
        var plain = new TextureUnitEntry("organum-a", 1.0);

        // Both sides maxed (4+4) exceeds the five-voice-total ceiling; the below-count is trimmed.
        var maxed = plain with { FreeVoicesAbove = 4, FreeVoicesBelow = 4 };
        Assert.Equal(4, maxed.EffectiveFreeVoicesAbove);
        Assert.Equal(0, maxed.EffectiveFreeVoicesBelow);

        // An over-budget split (3+3) trims the below-count to fit; above keeps priority.
        var over = plain with { FreeVoicesAbove = 3, FreeVoicesBelow = 3 };
        Assert.Equal(3, over.EffectiveFreeVoicesAbove);
        Assert.Equal(1, over.EffectiveFreeVoicesBelow);

        // A valid split summing to ≤ 4 is left untouched.
        var ok = plain with { FreeVoicesAbove = 1, FreeVoicesBelow = 3 };
        Assert.Equal(1, ok.EffectiveFreeVoicesAbove);
        Assert.Equal(3, ok.EffectiveFreeVoicesBelow);

        // The cap always holds: no total ever exceeds four.
        Assert.True(maxed.EffectiveFreeVoicesAbove + maxed.EffectiveFreeVoicesBelow <= FreeVoiceLimits.TotalFreeMax);
        Assert.True(over.EffectiveFreeVoicesAbove + over.EffectiveFreeVoicesBelow <= FreeVoiceLimits.TotalFreeMax);
    }

    [Fact]
    public void Apply_StoresCounts_OmittingTheDefaults()
    {
        var entry = new TextureUnitEntry("organum-a", 1.0);
        var edited = TextureUnitParameterEdit.Apply(
            entry, ModalRuleset.Id, SimpleLookup.Id,
            new Dictionary<string, double>(),
            freeVoicesAbove: 2, freeVoicesBelow: 1);

        Assert.Equal(2, edited.FreeVoicesAbove);
        Assert.Equal(1, edited.FreeVoicesBelow);

        var backToDefaults = TextureUnitParameterEdit.Apply(
            edited, ModalRuleset.Id, SimpleLookup.Id,
            new Dictionary<string, double>(),
            freeVoicesAbove: 1, freeVoicesBelow: 0);
        Assert.Null(backToDefaults.FreeVoicesAbove); // defaults store as null
        Assert.Null(backToDefaults.FreeVoicesBelow);
    }

    // ── Composition ──────────────────────────────────────────────────────────

    [Fact]
    public void MultiVoice_OneAbove_ReproducesTheSingleVoicePipeline()
    {
        var cf = StoreCf();
        if (cf is null) return; // no local store — self-skip

        var single = CantusFirmusPieceComposer.Compose(cf, Seed);
        var multi = MultiVoiceComposer.Compose(cf, Seed, aboveCount: 1, belowCount: 0);

        Assert.Single(multi.Voices);
        Assert.Equal(
            single.FreeVoice.Select(n => (n.StartChronons, n.LengthChronons, n.Pitch)),
            multi.Voices[0].Events.Select(n => (n.StartChronons, n.LengthChronons, n.Pitch)));
        Assert.Empty(multi.InterVoiceStrains); // one voice — nothing to judge
    }

    [Fact]
    public void MultiVoice_TwoAboveOneBelow_PlacesRegistersCorrectly()
    {
        var cf = StoreCf();
        if (cf is null) return; // self-skip

        var piece = MultiVoiceComposer.Compose(cf, Seed, aboveCount: 2, belowCount: 1);
        Assert.Equal(3, piece.Voices.Count);

        double cfMean = piece.CantusFirmus.Average(e => e.Pitch);
        var above1 = piece.Voices.Single(v => v.Above && v.StackIndex == 1);
        var above2 = piece.Voices.Single(v => v.Above && v.StackIndex == 2);
        var below1 = piece.Voices.Single(v => !v.Above && v.StackIndex == 1);

        Assert.True(above1.Events.Average(e => e.Pitch) > cfMean,
            "above-1 must sit above the CF");
        Assert.True(above2.Events.Average(e => e.Pitch) > above1.Events.Average(e => e.Pitch),
            "above-2 must sit above above-1 (stacked registers)");
        Assert.True(below1.Events.Average(e => e.Pitch) < cfMean,
            "below-1 must sit below the CF");

        // Every voice is 1:1 against the CF.
        foreach (var voice in piece.Voices)
            Assert.Equal(piece.CantusFirmus.Count, voice.Events.Count);
    }

    [Fact]
    public void MultiVoice_IsDeterministic_AndVoicesDiffer()
    {
        var cf = StoreCf();
        if (cf is null) return; // self-skip

        var first = MultiVoiceComposer.Compose(cf, Seed, 2, 0);
        var second = MultiVoiceComposer.Compose(cf, Seed, 2, 0);

        for (int v = 0; v < first.Voices.Count; v++)
        {
            Assert.Equal(
                first.Voices[v].Events.Select(e => e.Pitch),
                second.Voices[v].Events.Select(e => e.Pitch));
        }

        // The two above-voices are independent runs in different registers —
        // they must not be the same line.
        Assert.NotEqual(
            first.Voices[0].Events.Select(e => e.Pitch),
            first.Voices[1].Events.Select(e => e.Pitch));
    }

    [Fact]
    public void MultiVoice_ZeroCounts_FallBackToOneAbove()
    {
        var cf = StoreCf();
        if (cf is null) return; // self-skip

        var piece = MultiVoiceComposer.Compose(cf, Seed, 0, 0);
        Assert.Single(piece.Voices);
        Assert.True(piece.Voices[0].Above);
    }

    // ── Structure tree: every sounding voice, its phrases on the Cantus's own ─

    [Fact]
    public void StructureTree_HoldsEverySoundingVoice_ItsPhrasesOnTheCantussOwn()
    {
        var cf = StoreCf();
        if (cf is null) return; // self-skip

        var piece = MultiVoiceComposer.Compose(cf, Seed, 2, 1);
        var composedBranches = CantusTrunk.VoicesOf(piece.StructureTree)
            .OrderBy(c => c.BranchIndex)
            .ToList();

        // The three composed voices and the sounding Cantus, between those above and below it.
        Assert.Equal(new[] { 1, 2, 3, 4 }, composedBranches.Select(b => b.BranchIndex));
        Assert.Equal(new[] { piece.Voices[0].Name, piece.Voices[1].Name, VoiceBranchNames.CantusVoice, piece.Voices[2].Name },
            composedBranches.Select(b => b.Role));
        // The phrases of all of them stand on the Cantus's phrases (D597 first amendment).
        var sections = CantusTrunk.SectionsOf(piece.StructureTree).Select(s => s.Node).ToList();
        Assert.All(composedBranches, b => Assert.All(b.PhraseNodes, p => Assert.Contains(p.Parent, sections)));
        Assert.All(composedBranches, b => Assert.NotEmpty(b.Phrases));
    }

    // ── Assembly: CF + one channel per voice ─────────────────────────────────

    [Fact]
    public void Assembly_PlacesEachVoiceOnItsOwnChannel()
    {
        var cf = StoreCf();
        if (cf is null) return; // self-skip

        var piece = MultiVoiceComposer.Compose(cf, Seed, 2, 1);
        var assembled = PieceAssembler.Assemble(piece, "Phase 4 test");

        Assert.Equal(3, assembled.VoiceChannelIndices.Count);
        Assert.Equal(4, assembled.VoiceChannelIndices.Append(assembled.CfChannelIndex)
            .Distinct().Count()); // CF + 3 voices, all distinct channels
        Assert.True(assembled.PlaybackNotes.Count >= piece.CantusFirmus.Count * 4);
    }

    // ── Deployment carries counts (user's unit values + system override) ─────

    [Fact]
    public void Deployment_UsesTheUnitsCounts_AndSystemOverrideWins()
    {
        var cf = StoreCf();
        if (cf is null) return; // self-skip

        var unit = new TextureUnitEntry("cf-free-above-below", 1.0,
            FreeVoicesAbove: 2, FreeVoicesBelow: 1);
        var agent = CounterpointStyleAgentDefinition.CreateNew(
            "Counts agent", new List<TextureUnitEntry> { unit });

        var fromUnit = CounterpointAgentDeployment.Deploy(
            new InMemoryBlackboard(), agent, Seed, cf,
            new GregorianCantusFirmusCommissioner());
        Assert.True(fromUnit.Success, fromUnit.Message);
        Assert.Equal(3, fromUnit.Piece!.Voices.Count); // user's counts govern

        var overridden = CounterpointAgentDeployment.Deploy(
            new InMemoryBlackboard(), agent, Seed, cf,
            new GregorianCantusFirmusCommissioner(),
            countsOverride: (1, 0));
        Assert.True(overridden.Success, overridden.Message);
        Assert.Single(overridden.Piece!.Voices); // the composition system overrode
    }

    // ── The judging pass ─────────────────────────────────────────────────────

    [Fact]
    public void InterVoiceJudge_ReportsEngineeredParallelOctaves()
    {
        // Two hand-built voices a perfect octave apart moving in parallel: the
        // judging pass must report parallel octaves between them (idiom-supplied
        // rule, board-side venue).
        long q = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        List<VoiceEvent> Line(int basePitch) => new()
        {
            new VoiceEvent(0, q, basePitch),
            new VoiceEvent(q, q, basePitch + 2),
            new VoiceEvent(2 * q, q, basePitch + 4),
        };

        var lower = new ComposedVoice("lower", Above: true, StackIndex: 1,
            Line(64), new[] { (IReadOnlyList<VoiceEvent>)Line(64) }, Array.Empty<RuleViolation>());
        var upper = new ComposedVoice("upper", Above: true, StackIndex: 2,
            Line(76), new[] { (IReadOnlyList<VoiceEvent>)Line(76) }, Array.Empty<RuleViolation>());

        var mode = new ModeContext(62, ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11), true);
        var strains = InterVoiceJudge.Judge(
            new[] { lower, upper }, new ModalRuleset(), RuleWeights.AllMax(), mode);

        Assert.Contains(strains, s => s.Violation.RuleId == ModalRuleKeys.NoParallelOctaves);
        Assert.All(strains, s => Assert.Equal("upper", s.UpperVoice));
    }

    [Fact]
    public void InterVoiceJudge_ReportsSpacing_OnlyForAdjacentPairs()
    {
        long q = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        List<VoiceEvent> Flat(int pitch) => new()
        {
            new VoiceEvent(0, q, pitch),
            new VoiceEvent(q, q, pitch + 1), // oblique-ish, no parallels
        };

        // Three voices: adjacent gaps of 20 semitones (past the tenth) each.
        var v1 = new ComposedVoice("v1", true, 1, Flat(50), new[] { (IReadOnlyList<VoiceEvent>)Flat(50) }, Array.Empty<RuleViolation>());
        var v2 = new ComposedVoice("v2", true, 2, Flat(70), new[] { (IReadOnlyList<VoiceEvent>)Flat(70) }, Array.Empty<RuleViolation>());
        var v3 = new ComposedVoice("v3", true, 3, Flat(90), new[] { (IReadOnlyList<VoiceEvent>)Flat(90) }, Array.Empty<RuleViolation>());

        var mode = new ModeContext(62, ImmutableArray<int>.Empty, true);
        var strains = InterVoiceJudge.Judge(
            new[] { v1, v2, v3 }, new ModalRuleset(), RuleWeights.AllMax(), mode);

        var spacing = strains.Where(s => s.Violation.RuleId == ModalRuleKeys.SpacingLimit).ToList();
        Assert.NotEmpty(spacing);
        // Spacing judged only between register-adjacent pairs — never v1↔v3.
        Assert.DoesNotContain(spacing, s => s.UpperVoice == "v3" && s.LowerVoice == "v1");
    }
}
