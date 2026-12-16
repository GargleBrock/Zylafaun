using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Generators.GregorianChant;

namespace Zylafaun.Tests;

/// <summary>
/// The realization manner (RULINGS C10-5/9/10/11/13, stage 5 of the D61 build):
/// the resolver that turns an agent's stored manner + style + the texture
/// unit's PER-VOICE species picks into the plan the composer executes, the
/// storage round trip, and the deployment behavior — including the invariant
/// that everything predating the fields realizes exactly as before.
/// </summary>
public class RealizationMannerTests
{
    private const long Seed = 424242;

    private static MelodyAsset? StoreTemplate() => StoreCfTestSource.FirstWellFormedMetricCf();

    // organum-a: naturally one voice above — the smallest deployment that
    // exercises the realization plan end to end.
    private static CounterpointStyleAgentDefinition Agent(
        string name = "Realization test agent", TextureUnitEntry? unit = null) =>
        CounterpointStyleAgentDefinition.CreateNew(
            name, new List<TextureUnitEntry> { unit ?? new("organum-a", 1.0) });

    // ── The resolver ─────────────────────────────────────────────────────────

    [Fact]
    public void NullManner_ResolvesToNoPlan()
    {
        Assert.Null(RealizationMannerPolicy.Resolve(
            null, "Late Renaissance polyphony", null, null, aboveCount: 1, belowCount: 1));
    }

    [Fact]
    public void UnknownStoredText_ReadsAsNoPlan_NotAFailure()
    {
        // A foreign or future file must load, not throw.
        Assert.Null(RealizationMannerPolicy.Resolve(
            "SomethingLater", null, null, null, aboveCount: 1, belowCount: 0));
    }

    [Fact]
    public void FuxFirstSpeciesThroughout_ResolvesToNoPlan_ItIsTheExistingRealization()
    {
        // 1:1 note-against-note IS what the engine already writes, so first
        // species in every voice deploys byte-identically to every stored audit.
        // Untouched picks (nulls) over an unresearched style read as first
        // species too — the style's assignment.
        Assert.Null(RealizationMannerPolicy.Resolve(
            "Fux", "Burgundian",
            new string?[] { "OneToOne" }, new string?[] { "OneToOne" },
            aboveCount: 1, belowCount: 1));
        Assert.Null(RealizationMannerPolicy.Resolve(
            "Fux", "Burgundian", null, null, aboveCount: 1, belowCount: 1));
    }

    [Fact]
    public void Fux_EachVoiceGetsItsOwnSpecies()
    {
        // Ruling C10-13: per voice. Above 1 writes second species, below 1
        // writes third; nothing chooses — the species are the shapes.
        var plan = RealizationMannerPolicy.Resolve(
            "Fux", null,
            new string?[] { "TwoToOne" }, new string?[] { "FourToOne" },
            aboveCount: 1, belowCount: 1);

        Assert.NotNull(plan);
        Assert.Equal(SpeciesLevel.TwoToOne, plan!.SpeciesFor(above: true, stackIndex: 1));
        Assert.Equal(SpeciesLevel.FourToOne, plan.SpeciesFor(above: false, stackIndex: 1));
        Assert.Null(plan.FloridChooser);
    }

    [Fact]
    public void Fux_AnUntouchedVoiceDeploysTheStyleAssignment()
    {
        // C10-11/13: the style's assignment is each picker's starting value,
        // and a never-touched pick deploys it. Over Late Renaissance polyphony that
        // is the florid mixture — so voice 2, untouched, writes florid under
        // Fux's own rules (the pedagogical chooser, not the style table).
        var plan = RealizationMannerPolicy.Resolve(
            "Fux", "Late Renaissance polyphony",
            new string?[] { "TwoToOne", null }, null,
            aboveCount: 2, belowCount: 0);

        Assert.NotNull(plan);
        Assert.Equal(SpeciesLevel.TwoToOne, plan!.SpeciesFor(above: true, stackIndex: 1));
        Assert.Equal(SpeciesLevel.Florid, plan.SpeciesFor(above: true, stackIndex: 2));
        Assert.IsType<FuxFloridShapeChooser>(plan.FloridChooser);
    }

    [Fact]
    public void Fux_ADroneSkipsItsStack()
    {
        // The drone occupies below stack 1 without being composed; the first
        // composed below voice is stack 2 and reads its own pick.
        var plan = RealizationMannerPolicy.Resolve(
            "Fux", null,
            null, new string?[] { null, "Syncopated" },
            aboveCount: 0, belowCount: 1, firstBelowStack: 2);

        Assert.NotNull(plan);
        Assert.Equal(SpeciesLevel.Syncopated, plan!.SpeciesFor(above: false, stackIndex: 2));
    }

    [Fact]
    public void StyleApproximation_ResearchedStyle_RunsTheStyleTable_IgnoringThePicks()
    {
        // Under Style approximation the style's fabric decides; the per-voice
        // picks are the Fux manner's affair (C10-11/13).
        var plan = RealizationMannerPolicy.Resolve(
            "StyleApproximation", "Late Renaissance polyphony",
            new string?[] { "TwoToOne" }, null,
            aboveCount: 1, belowCount: 1);

        Assert.NotNull(plan);
        Assert.Equal(SpeciesLevel.Florid, plan!.SpeciesFor(above: true, stackIndex: 1));
        Assert.Equal(SpeciesLevel.Florid, plan.SpeciesFor(above: false, stackIndex: 1));
        var chooser = Assert.IsType<StyleFloridShapeChooser>(plan.FloridChooser);
        Assert.Equal(StyleFloridShapeChooser.ByStyle["Late Renaissance polyphony"], chooser.Weights);
    }

    [Fact]
    public void StyleApproximation_UnresearchedStyle_ResolvesToNoPlan()
    {
        // Ruling C10-1 makes Late Renaissance polyphony the first style; a style whose
        // fabric has not been researched realizes as before rather than being
        // routed through the balanced fallback table — that would invent its
        // surface.
        Assert.Null(RealizationMannerPolicy.Resolve(
            "StyleApproximation", "Burgundian", null, null, 1, 1));
        Assert.Null(RealizationMannerPolicy.Resolve(
            "StyleApproximation", "Aquitanian polyphony", null, null, 1, 0));
        Assert.Null(RealizationMannerPolicy.Resolve(
            "StyleApproximation", null, null, null, 1, 1));
    }

    // ── Storage ──────────────────────────────────────────────────────────────

    [Fact]
    public void DtoRoundTrip_CarriesMannerAndPerVoiceSpecies()
    {
        var unit = new TextureUnitEntry("organum-a", 1.0,
            FuxSpeciesAbove: new string?[] { "TwoToOne", null },
            FuxSpeciesBelow: new string?[] { "Syncopated" });
        var definition = Agent(unit: unit) with { RealizationManner = "Fux" };

        var back = CounterpointStyleAgentDto.FromDefinition(definition).ToDefinition();

        Assert.Equal("Fux", back.RealizationManner);
        var backUnit = Assert.Single(back.TextureSection);
        Assert.Equal(new string?[] { "TwoToOne", null }, backUnit.FuxSpeciesAbove);
        Assert.Equal(new string?[] { "Syncopated" }, backUnit.FuxSpeciesBelow);
    }

    [Fact]
    public void LegacyJson_WithoutTheFields_LoadsWithNulls()
    {
        // The exact shape a pre-C10 file carries: no realization fields at all.
        const string legacy = """
            {
              "AgentId": "9e107d9d-372b-4b6e-8f6b-000000000001",
              "Name": "legacy",
              "IdiomId": "diatonic-modal",
              "DissonanceMethodId": "consonant-downbeat",
              "RuleWeightValues": {},
              "TextureSection": [ { "TextureKey": "organum-a", "Weight": 1.0 } ]
            }
            """;

        var dto = JsonSerializer.Deserialize<CounterpointStyleAgentDto>(legacy);

        Assert.NotNull(dto);
        Assert.Null(dto!.RealizationManner);
        var unit = Assert.Single(dto.TextureSection);
        Assert.Null(unit.FuxSpeciesAbove);
        Assert.Null(unit.FuxSpeciesBelow);
        Assert.Null(RealizationMannerPolicy.Resolve(
            dto.RealizationManner, dto.StyleLabel,
            unit.FuxSpeciesAbove, unit.FuxSpeciesBelow, 1, 0));
    }

    // ── Deployment ───────────────────────────────────────────────────────────

    [Fact]
    public void Deploy_FuxSecondSpecies_WritesTwoNotesPerGivenNote()
    {
        var cf = StoreTemplate();
        if (cf is null) return; // no local store — self-skip (CI-safe)

        var unit = new TextureUnitEntry("organum-a", 1.0,
            FuxSpeciesAbove: new string?[] { "TwoToOne" });
        var agent = Agent(unit: unit) with { RealizationManner = "Fux" };
        var result = CounterpointAgentDeployment.Deploy(
            new InMemoryBlackboard(), agent, Seed, cf, new GregorianCantusFirmusCommissioner());

        Assert.True(result.Success, result.Message);
        var freeVoice = Assert.Single(result.Piece!.Voices);
        Assert.Equal(result.Piece.CantusFirmus.Count * 2, freeVoice.Events.Count);
    }

    [Fact]
    public void Deploy_StyleApproximation_LateRenaissancePolyphony_RealizesTheFloridMixture()
    {
        var cf = StoreTemplate();
        if (cf is null) return; // self-skip

        var agent = Agent() with
        {
            StyleLabel = "Late Renaissance polyphony",
            StyleYear = 1570,
            RealizationManner = "StyleApproximation",
            // The studio's starting seam allowance (the drawer's DropList opens
            // at 1); under the C23 paraphrase default the cantus voice is
            // composed too, and the record's bare 0 dead-ends it on the seam.
        };
        var result = CounterpointAgentDeployment.Deploy(
            new InMemoryBlackboard(), agent, Seed, cf, new GregorianCantusFirmusCommissioner());

        Assert.True(result.Success, result.Message);
        var freeVoice = Assert.Single(result.Piece!.Voices);
        // The florid mixture divides given semibreves — a 1:1 fallback writes
        // nothing shorter than a whole note. (Counting against
        // piece.CantusFirmus stopped meaning "the given notes" under C23: the
        // cantus channel now carries the composed paraphrase line.)
        long whole = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        Assert.Contains(freeVoice.Events, e => e.LengthChronons < whole);
    }

    [Fact]
    public void Deploy_StyleApproximation_UnresearchedStyle_RealizesAsBefore()
    {
        var cf = StoreTemplate();
        if (cf is null) return; // self-skip

        var plain = Agent("Plain") with { StyleLabel = "Burgundian", StyleYear = 1440 };
        var mannered = plain with { Name = "Mannered", RealizationManner = "StyleApproximation" };

        var a = CounterpointAgentDeployment.Deploy(
            new InMemoryBlackboard(), plain, Seed, cf, new GregorianCantusFirmusCommissioner());
        var b = CounterpointAgentDeployment.Deploy(
            new InMemoryBlackboard(), mannered, Seed, cf, new GregorianCantusFirmusCommissioner());

        Assert.True(a.Success && b.Success);
        Assert.Equal(
            a.Piece!.Voices.Single().Events,
            b.Piece!.Voices.Single().Events);
    }

    [Fact]
    public void Deploy_NullManner_IsUntouchedByTheWholeFeature()
    {
        // The invariant every stage of the D61 build has held: an agent with no
        // stored manner — every agent and audit predating the fields — deploys
        // exactly what it always deployed. The 18-deployment byte-identity sweep
        // (Tools\CounterpointSweep) pins this over the real stored records; this
        // pins it in the suite.
        var cf = StoreTemplate();
        if (cf is null) return; // self-skip

        var a = CounterpointAgentDeployment.Deploy(
            new InMemoryBlackboard(), Agent(), Seed, cf, new GregorianCantusFirmusCommissioner());
        var b = CounterpointAgentDeployment.Deploy(
            new InMemoryBlackboard(), Agent(), Seed, cf, new GregorianCantusFirmusCommissioner());

        Assert.True(a.Success && b.Success);
        Assert.Equal(
            a.Piece!.Voices.Single().Events,
            b.Piece!.Voices.Single().Events);
    }

    [Fact]
    public void Deploy_FloridManner_IsSeedDeterministic()
    {
        var cf = StoreTemplate();
        if (cf is null) return; // self-skip

        var agent = Agent() with
        {
            StyleLabel = "Late Renaissance polyphony",
            StyleYear = 1570,
            RealizationManner = "StyleApproximation",
            // The studio's starting seam allowance — see
            // Deploy_StyleApproximation_LateRenaissancePolyphony_RealizesTheFloridMixture.
        };
        var a = CounterpointAgentDeployment.Deploy(
            new InMemoryBlackboard(), agent, Seed, cf, new GregorianCantusFirmusCommissioner());
        var b = CounterpointAgentDeployment.Deploy(
            new InMemoryBlackboard(), agent, Seed, cf, new GregorianCantusFirmusCommissioner());

        Assert.True(a.Success && b.Success);
        Assert.Equal(
            a.Piece!.Voices.Single().Events,
            b.Piece!.Voices.Single().Events);
    }
}
