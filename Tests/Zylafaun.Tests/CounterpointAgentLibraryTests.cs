using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.Counterpoint;

namespace Zylafaun.Tests;

/// <summary>
/// Phase 1 of the counterpoint agent generator: the style-agent definition, the
/// idiom registry, and the agent library. Pins: a definition round-trips through
/// JSON persistence unchanged; its module ids resolve to the same engine objects
/// every load (unknown ids fall back to the defaults, never throw); the persisted
/// file is deterministic; and a definition-driven engine run is reproducible
/// across a save/load cycle.
/// </summary>
public class CounterpointAgentLibraryTests : IDisposable
{
    private const long Seed = 20260703;

    private readonly string _storageDir = Path.Combine(
        Path.GetTempPath(), "ZylafaunTests", "CounterpointAgents", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_storageDir, recursive: true); } catch { }
    }

    // ───────────────────── Fixtures ─────────────────────

    private static readonly ImmutableArray<int> WhiteKeys =
        ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11);

    private static ModeContext DDorian() =>
        new(Finalis: 62, PitchClasses: WhiteKeys, AllowFicta: true);

    private static GivenVoice CantusFirmus()
    {
        long q = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        int[] pitches = { 62, 64, 65, 64, 62 }; // D E F E D
        var notes = new List<VoiceEvent>();
        for (int i = 0; i < pitches.Length; i++)
            notes.Add(new VoiceEvent(StartChronons: i * q, LengthChronons: q, Pitch: pitches[i]));
        return new GivenVoice(notes);
    }

    private static TextureTopology TwoVoiceCase1Upper()
    {
        var voices = new List<LateralTreeNode>
        {
            new(ChannelIndex: 0, Kind: VoiceKind.Given, MelodicSalience: 1.0,
                Range: new Ambitus(60, 72), Species: SpeciesLevel.OneToOne),
            new(ChannelIndex: 1, Kind: VoiceKind.Free, MelodicSalience: 1.0,
                Range: new Ambitus(67, 81), Species: SpeciesLevel.OneToOne),
        };
        var edges = new List<InterTreeObligation> { new(FromVoice: 1, ToVoice: 0, Directional: true) };
        return new TextureTopology(voices, edges);
    }

    private static CounterpointStyleAgentDefinition SampleAgent(string name) =>
        new(
            AgentId: Guid.NewGuid(),
            Name: name,
            IdiomId: ModalRuleset.Id,
            DissonanceMethodId: SimpleLookup.Id, IntervalTableId: "renaissance",
            RuleWeightValues: ModalRuleKeys.All.ToDictionary(k => k, _ => 100.0),
            TextureSection: new List<TextureUnitEntry>
            {
                new("organum-a", 2.0),
                new("cf-drone", 1.0),
            });

    // ───────────────────── Definition & registry resolution ─────────────────────

    [Fact]
    public void CreateNew_NamesTheDefaultModules()
    {
        var def = CounterpointStyleAgentDefinition.CreateNew(
            "Fresh", new List<TextureUnitEntry> { new("organum-a", 1.0) });

        Assert.Equal(IdiomRulesets.Default.IdiomId, def.IdiomId);
        Assert.Equal(DissonanceMethods.Default.MethodId, def.DissonanceMethodId);
        Assert.Empty(def.RuleWeightValues);
        Assert.NotEqual(Guid.Empty, def.AgentId);
    }

    [Fact]
    public void ResolveIdiom_ConstructsTheIdiomWithTheNamedMethod()
    {
        var def = SampleAgent("Resolver");
        var idiom = def.ResolveIdiom();

        var modal = Assert.IsType<ModalRuleset>(idiom);
        Assert.Equal(SimpleLookup.Id, modal.DissonanceMethod.MethodId);
    }

    [Fact]
    public void Resolution_FallsBackToDefaults_WhenIdsAreUnknown()
    {
        var def = SampleAgent("Future") with
        {
            IdiomId = "idiom-from-a-newer-build",
            DissonanceMethodId = "a-method-from-a-newer-build",
        };

        Assert.Equal(DissonanceMethods.Default.MethodId, def.ResolveDissonanceMethod().MethodId);
        Assert.Equal(IdiomRulesets.Default.IdiomId, def.ResolveIdiom().IdiomId);
    }

    [Fact]
    public void IdiomRegistry_ListsAndLooksUpTheModalIdiom()
    {
        Assert.Contains(IdiomRulesets.All, i => i.IdiomId == ModalRuleset.Id);
        Assert.NotNull(IdiomRulesets.ById(ModalRuleset.Id));
        Assert.Null(IdiomRulesets.ById("no-such-idiom"));
        Assert.Null(IdiomRulesets.Create("no-such-idiom", DissonanceMethods.Default));
    }

    // ───────────────────── Library persistence ─────────────────────

    [Fact]
    public void Library_RoundTripsDefinitions_AcrossInstances()
    {
        var a = SampleAgent("Alpha");
        var b = SampleAgent("Beta");

        var first = new CounterpointAgentLibrary(_storageDir);
        first.Save(a);
        first.Save(b);

        var second = new CounterpointAgentLibrary(_storageDir);
        Assert.Equal(2, second.All.Count);

        var loaded = second.ById(a.AgentId);
        Assert.NotNull(loaded);
        Assert.Equal(a.Name, loaded!.Name);
        Assert.Equal(a.IdiomId, loaded.IdiomId);
        Assert.Equal(a.DissonanceMethodId, loaded.DissonanceMethodId);
        Assert.Equal(
            a.RuleWeightValues.OrderBy(kv => kv.Key),
            loaded.RuleWeightValues.OrderBy(kv => kv.Key));
        Assert.Equal(a.TextureSection, loaded.TextureSection);
    }

    [Fact]
    public void Library_RoundTripsStyleSelection_AndLoadsItsAbsenceAsNull()
    {
        // The Idiom/Style drawer's selections (base idiom, style label, wheel
        // year) persist with the agent; agents saved without them load as null.
        var with = SampleAgent("Styled") with
        {
            BaseIdiomName = "Diatonic Modality",
            StyleLabel = "Palestrina",
            StyleYear = 1550,
        };
        var without = SampleAgent("Unstyled");

        var first = new CounterpointAgentLibrary(_storageDir);
        first.Save(with);
        first.Save(without);

        var second = new CounterpointAgentLibrary(_storageDir);
        var styled = second.ById(with.AgentId)!;
        Assert.Equal("Diatonic Modality", styled.BaseIdiomName);
        Assert.Equal("Palestrina", styled.StyleLabel);
        Assert.Equal(1550, styled.StyleYear);

        var unstyled = second.ById(without.AgentId)!;
        Assert.Null(unstyled.BaseIdiomName);
        Assert.Null(unstyled.StyleLabel);
        Assert.Null(unstyled.StyleYear);
    }

    [Fact]
    public void Library_RoundTripsPlanSettings_AndLoadsTheirAbsenceAsNull()
    {
        // Ruling C67 (2026-08-26): the Cadence & Imitation Plans drawer's
        // values are part of the agent and persist with it. An agent saved
        // with a plan record reloads it value-for-value; an agent saved
        // without one (every pre-C67 file) loads null.
        var plan = CounterpointPlanSettings.Values.PracticeDefault with
        {
            Cadence = new Zylafaun.Services.Generators.Counterpoint.Cadences.CadencePlannerOptions(
                PlanCadences: false, PieceFinalIsFull: false,
                SuspensionsAtFullGrades: false, FillLeapLimitInterval: 4),
            Imitation = new Zylafaun.Services.Generators.Counterpoint.Imitation.ImitationPlannerOptions(
                PlanImitation: false, PreImitation: false, SoggettoToneCount: 7,
                EntryDelayGivenNotes: 3, MinPhraseGivenNotes: 10, EveryPhrase: false)
                { SoggettoTonesSetByTheProgram = true },   // C208 first amendment
            SoggettoSource = SoggettoSourceApproach.CantusFirmus,
            VoiceWindowReachSemitones = 9,
            FormPointCount = 11,
        };
        var with = SampleAgent("Planned") with { PlanSettings = plan };
        var without = SampleAgent("Unplanned");

        var first = new CounterpointAgentLibrary(_storageDir);
        first.Save(with);
        first.Save(without);

        var second = new CounterpointAgentLibrary(_storageDir);
        var planned = second.ById(with.AgentId)!;
        Assert.Equal(plan, planned.PlanSettings);

        var unplanned = second.ById(without.AgentId)!;
        Assert.Null(unplanned.PlanSettings);
    }

    [Fact]
    public void Library_RoundTripsTheSeed_AndLoadsItsAbsenceAsNull()
    {
        // D583 third amendment: a saved agent holds the seed of the last audit.
        var with = SampleAgent("Audited") with { Seed = 4711 };
        var without = SampleAgent("Never audited");
        var first = new CounterpointAgentLibrary(_storageDir);
        first.Save(with);
        first.Save(without);

        var second = new CounterpointAgentLibrary(_storageDir);
        Assert.Equal(4711L, second.ById(with.AgentId)!.Seed);
        Assert.Null(second.ById(without.AgentId)!.Seed);
    }

    [Fact]
    public void PlanSettings_ACSixtySevenWindowFile_ConvertsSemitonesToTheIntervalOrdinal()
    {
        // Ruling C68: the fill-leap limit is a diatonic interval ordinal. A
        // file saved in the brief C67 window carries "FillLeapLimitSemitones"
        // instead; loading converts (7 semitones → the fifth, ordinal 5).
        var agent = SampleAgent("Semitone era") with
        { PlanSettings = CounterpointPlanSettings.Values.PracticeDefault };
        var library = new CounterpointAgentLibrary(_storageDir);
        library.Save(agent);

        string file = System.IO.Directory.GetFiles(_storageDir, "*.json").Single();
        string json = System.IO.File.ReadAllText(file);
        json = json.Replace("\"FillLeapLimitInterval\": 5",
            "\"FillLeapLimitSemitones\": 7");
        Assert.Contains("\"FillLeapLimitSemitones\": 7", json); // the swap landed
        System.IO.File.WriteAllText(file, json);

        var reloaded = new CounterpointAgentLibrary(_storageDir).ById(agent.AgentId)!;
        Assert.Equal(5, reloaded.PlanSettings!.Cadence.FillLeapLimitInterval);
    }

    [Theory]
    [InlineData(0, SoggettoSourceApproach.ChantParaphrase)]
    [InlineData(50, SoggettoSourceApproach.CantusFirmus)]
    [InlineData(100, SoggettoSourceApproach.CantusFirmus)]
    public void PlanSettings_ADialEraFile_DerivesTheSoggettoSourceFromItsAdherence(
        int adherence, SoggettoSourceApproach expected)
    {
        // Ruling C73 (2026-08-28): a file saved in the freedom-dial era
        // carries no "SoggettoSource" but a stored "CantusAdherence". Loading
        // derives the approach from it — 0 was the free-fabric mode (Chant
        // paraphrase); any other value was a degree of chant-holding (Cantus
        // firmus). Since C125 (2026-11-09) the degree itself is no longer a
        // setting: the file's value is read for this derivation only, and a
        // saved agent writes none.
        var agent = SampleAgent("Dial era") with
        {
            PlanSettings = CounterpointPlanSettings.Values.PracticeDefault,
        };
        var library = new CounterpointAgentLibrary(_storageDir);
        library.Save(agent);

        string file = System.IO.Directory.GetFiles(_storageDir, "*.json").Single();
        string json = System.IO.File.ReadAllText(file);
        Assert.DoesNotContain("\"CantusAdherence\"", json); // C125: never written
        json = json.Replace("\"SoggettoSource\": \"ChantParaphrase\"",
            $"\"SoggettoSource\": null, \"CantusAdherence\": {adherence}");
        Assert.Contains("\"SoggettoSource\": null", json); // the erasure landed
        System.IO.File.WriteAllText(file, json);

        var reloaded = new CounterpointAgentLibrary(_storageDir).ById(agent.AgentId)!;
        Assert.Equal(expected, reloaded.PlanSettings!.SoggettoSource);
    }

    [Fact]
    public void PlanSettings_RoundTripsAnUnbuiltSoggettoSourcePick()
    {
        // Ruling C73: the two not-yet-connected approaches are still real
        // stored picks — an agent saved holding one reloads it exactly.
        var agent = SampleAgent("Free inventor") with
        {
            PlanSettings = CounterpointPlanSettings.Values.PracticeDefault with
            { SoggettoSource = SoggettoSourceApproach.FreeInvention },
        };
        var library = new CounterpointAgentLibrary(_storageDir);
        library.Save(agent);

        var reloaded = new CounterpointAgentLibrary(_storageDir).ById(agent.AgentId)!;
        Assert.Equal(SoggettoSourceApproach.FreeInvention,
            reloaded.PlanSettings!.SoggettoSource);
    }

    [Fact]
    public void Library_LoadsAFileCarryingALegacySeamCrossingsNumber()
    {
        // Ruling C43 first amendment (2026-08-12): the SeamBacktrackingLimit
        // was removed from the agent definition. Every file saved before that
        // date carries a "SeamCrossings" number; with no matching property it
        // must be skipped on load, and the rest of the agent must survive.
        var agent = SampleAgent("Legacy seamed");
        var library = new CounterpointAgentLibrary(_storageDir);
        library.Save(agent);

        string file = System.IO.Directory.GetFiles(_storageDir, "*.json").Single();
        string json = System.IO.File.ReadAllText(file);
        json = json.Replace("\"Name\": \"Legacy seamed\"",
            "\"Name\": \"Legacy seamed\", \"SeamCrossings\": 3");
        Assert.Contains("\"SeamCrossings\": 3", json); // the injection really landed
        System.IO.File.WriteAllText(file, json);

        var second = new CounterpointAgentLibrary(_storageDir);
        var loaded = second.ById(agent.AgentId);
        Assert.NotNull(loaded);
        Assert.Equal("Legacy seamed", loaded!.Name);
        Assert.Equal(agent.IdiomId, loaded.IdiomId);
    }

    [Fact]
    public void Save_WithSameAgentId_ReplacesInsteadOfDuplicating()
    {
        var library = new CounterpointAgentLibrary(_storageDir);
        var original = SampleAgent("Original");
        library.Save(original);
        library.Save(original with { Name = "Renamed" });

        Assert.Single(library.All);
        Assert.Equal("Renamed", library.ById(original.AgentId)!.Name);
    }

    [Fact]
    public void Delete_RemovesTheAgent_AndPersists()
    {
        var library = new CounterpointAgentLibrary(_storageDir);
        var agent = SampleAgent("Doomed");
        library.Save(agent);

        Assert.True(library.Delete(agent.AgentId));
        Assert.False(library.Delete(agent.AgentId)); // already gone

        var reloaded = new CounterpointAgentLibrary(_storageDir);
        Assert.Empty(reloaded.All);
    }

    [Fact]
    public void PersistedFile_IsByteIdentical_AcrossASaveLoadSaveCycle()
    {
        string filePath = Zylafaun.Services.Serialization.ChrononScaleMigration.CurrentScalePath(
            Path.Combine(_storageDir, "CounterpointStyleAgents.json")); // D458 third amendment: the file named for today's whole note
        var a = SampleAgent("Alpha");
        var b = SampleAgent("Beta");

        var first = new CounterpointAgentLibrary(_storageDir);
        first.Save(a);
        first.Save(b);
        string text1 = File.ReadAllText(filePath);

        // A fresh instance loads the file and re-persists the same content.
        var second = new CounterpointAgentLibrary(_storageDir);
        second.Save(second.ById(a.AgentId)!);
        string text2 = File.ReadAllText(filePath);

        Assert.Equal(text1, text2);
    }

    // ───────────────────── Definition-driven runs are deterministic ─────────────────────

    [Fact]
    public void DefinitionDrivenRun_IsIdentical_AcrossSaveAndLoad()
    {
        var definition = SampleAgent("Deterministic");

        var library = new CounterpointAgentLibrary(_storageDir);
        library.Save(definition);
        var reloaded = new CounterpointAgentLibrary(_storageDir).ById(definition.AgentId)!;

        var before = Run(definition);
        var after = Run(reloaded);

        Assert.Equal(
            before.FreeVoice.Select(n => n.Pitch),
            after.FreeVoice.Select(n => n.Pitch));
        Assert.Equal(before.FreeVoice, after.FreeVoice);
    }

    private static GenerationOutcome Run(CounterpointStyleAgentDefinition definition)
    {
        var caller = new IdiotCaller(new CounterpointTechnician(definition.ResolveIdiom()));
        return caller.Generate(
            CantusFirmus(), TwoVoiceCase1Upper(),
            definition.ResolveRuleWeights(), DDorian(), Seed);
    }
}
