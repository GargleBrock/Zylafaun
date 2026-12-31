using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using Zylafaun.Services;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Serialization;

namespace Zylafaun.Tests;

/// <summary>
/// His rule of 2026-11-20: one name everywhere, no mapping of a name to a
/// hidden or different name, and no keeping up with files he saved under older
/// names; a message box warns him what he is about to do, with a count of the
/// files and saved things touched. These tests pin the counting, the rewriting
/// at his word, and that a store neither reads a file saved under older names
/// as today's nor writes over it.
/// </summary>
public sealed class OlderSavedNamesTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "zy-older-names-" + Guid.NewGuid().ToString("N"));

    public OlderSavedNamesTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { }
    }

    // A library as the program saved it before the ruling: three agents, the
    // second with a texture unit that names a method of its own.
    private const string OlderLibrary = """
        {
          "Version": 1,
          "Agents": [
            {
              "AgentId": "09e69889-1031-470b-8a04-b10d1ef4f81b",
              "Name": "paly",
              "IdiomId": "modal-counterpoint",
              "DissonanceJudgeId": "treatment-grammar",
              "RuleWeightValues": { "suspension-4-3": 12.5 },
              "TextureSection": [ { "TextureKey": "cf-free-above-below", "Weight": 1 } ],
              "StyleLabel": "Late Renaissance polyphony",
              "StyleYear": 1550,
              "UsesStylePresets": true,
              "RealizationManner": "StyleApproximation"
            },
            {
              "AgentId": "1b2c3d4e-0000-4000-8000-000000000002",
              "Name": "organum · one",
              "IdiomId": "modal-counterpoint",
              "DissonanceJudgeId": "treatment-grammar-medieval",
              "RuleWeightValues": {},
              "TextureSection": [
                { "TextureKey": "cf-free-above-below", "Weight": 1, "DissonanceJudgeId": "species-table" }
              ]
            },
            {
              "AgentId": "1b2c3d4e-0000-4000-8000-000000000003",
              "Name": "plain",
              "IdiomId": "modal-counterpoint",
              "DissonanceJudgeId": "species-table",
              "RuleWeightValues": {},
              "TextureSection": []
            }
          ]
        }
        """;

    // Two audit records as the program saved them before the ruling; each
    // holds the older name three times (the composition, the agent, the studio).
    private const string OlderAuditRecords = """
        [
          {
            "Name": "4771635686586901585 · (unsaved agent) · 2026-11-13 10.42.46",
            "RecordedUtc": "2026-11-13T10:42:46.5911869-05:00",
            "Composition": {
              "ComposedAt": "2026-11-13T10:42:46.5847382-05:00",
              "AgentName": "(unsaved agent)",
              "Seed": 4771635686586901585,
              "CantusFirmusName": "Commissioned CF (seed 4771635686586901585)",
              "CantusFirmusCommissioned": true,
              "DissonanceJudgeId": "treatment-grammar",
              "TextureKeys": [ "cf-free-above-below" ],
              "DeployMessage": "Composed 3 free voice(s).",
              "Voices": [ { "Name": "Cantus", "Events": [ { "Start": 0, "Length": 30240, "Pitch": 62 } ] } ]
            },
            "Agent": {
              "AgentId": "09e69889-1031-470b-8a04-b10d1ef4f81b",
              "Name": "(unsaved agent)",
              "IdiomId": "modal-counterpoint",
              "DissonanceJudgeId": "treatment-grammar",
              "RuleWeightValues": {},
              "TextureSection": [ { "TextureKey": "cf-free-above-below", "Weight": 1 } ]
            },
            "StudioState": {
              "AgentNameText": "",
              "BaseIdiomName": "Diatonic Modality",
              "StyleComboSelection": "Late Renaissance polyphony",
              "LastStyleLabel": "Late Renaissance polyphony",
              "WheelYear": 1564.5,
              "DissonanceJudgeId": "treatment-grammar",
              "RefinementValues": { "suspension-4-3": 12.5 },
              "RefinementTouched": false,
              "TextureSection": [ { "TextureKey": "cf-free-above-below", "Weight": 1 } ],
              "TextureTouched": false,
              "StyleTouched": true,
              "SeedText": "4771635686586901585"
            }
          },
          {
            "Name": "7 · paly · 2026-11-14 09.00.00",
            "RecordedUtc": "2026-11-14T09:00:00.0000000-05:00",
            "Composition": {
              "ComposedAt": "2026-11-14T09:00:00.0000000-05:00",
              "AgentName": "paly",
              "Seed": 7,
              "CantusFirmusCommissioned": true,
              "DissonanceJudgeId": "species-table",
              "TextureKeys": [ "cf-free-above-below" ],
              "DeployMessage": "Composed 1 free voice(s).",
              "Voices": []
            }
          }
        ]
        """;

    private string LibraryPath(string directory) =>
        ChrononScaleMigration.CurrentScalePath(Path.Combine(directory, "CounterpointStyleAgents.json"));

    private string AuditPath(string directory) =>
        ChrononScaleMigration.CurrentScalePath(Path.Combine(directory, "AssetTestingResults.json"));

    // ── Finding and counting ─────────────────────────────────────────────────

    [Fact]
    public void Holds_IsTrueOnlyForATextThatHoldsTheOlderName()
    {
        Assert.True(OlderSavedNames.Holds(OlderLibrary));
        Assert.True(OlderSavedNames.Holds(OlderAuditRecords));
        Assert.False(OlderSavedNames.Holds("""{ "DissonanceMethodId": "grammar-parser", "IntervalTableId": "renaissance" }"""));
        Assert.False(OlderSavedNames.Holds("{}"));
        Assert.False(OlderSavedNames.Holds(null));
    }

    [Fact]
    public void CountIn_CountsTheSavedThings_NotTheTimesTheNameAppears()
    {
        // Three agents (one of them holds the name twice, in a texture unit too).
        Assert.Equal(3, OlderSavedNames.CountIn(OlderLibrary));
        // Two audit records, though the first holds the name three times.
        Assert.Equal(2, OlderSavedNames.CountIn(OlderAuditRecords));
        // A file that is one saved thing counts as one.
        Assert.Equal(1, OlderSavedNames.CountIn("""{ "AgentName": "x", "DissonanceJudgeId": "treatment-grammar" }"""));
        Assert.Equal(0, OlderSavedNames.CountIn("""{ "AgentName": "x", "DissonanceMethodId": "grammar-parser" }"""));
    }

    [Fact]
    public void Scan_NamesEachFileThatHoldsOlderNames_WithItsCount_AndPassesOverTheRest()
    {
        string library = Path.Combine(_dir, "library.json");
        string audits = Path.Combine(_dir, "audits.json");
        string today = Path.Combine(_dir, "today.json");
        File.WriteAllText(library, OlderLibrary);
        File.WriteAllText(audits, OlderAuditRecords);
        File.WriteAllText(today, """{ "DissonanceMethodId": "grammar-parser" }""");

        var affected = OlderSavedNames.Scan(new[]
        {
            (library, "counterpoint agents (the agent library)"),
            (audits, "audit records (Asset Testing)"),
            (today, "last composition kept"),
            (Path.Combine(_dir, "not-there.json"), "nothing"),
        });

        Assert.Equal(2, affected.Count);
        Assert.Equal((library, 3), (affected[0].Path, affected[0].Count));
        Assert.Equal((audits, 2), (affected[1].Path, affected[1].Count));

        string message = OlderSavedNames.Describe(affected);
        Assert.Contains("3  counterpoint agents (the agent library)", message);
        Assert.Contains("2  audit records (Asset Testing)", message);
        Assert.Contains("2 files, 5 saved things", message);
    }

    // ── Rewriting at his word ────────────────────────────────────────────────

    [Fact]
    public void Rewrite_PutsTodaysNamesWhereTheOlderNameStood_AndChangesNothingElse()
    {
        string rewritten = OlderSavedNames.Rewrite(OlderLibrary);

        Assert.False(OlderSavedNames.Holds(rewritten));
        Assert.DoesNotContain("treatment-grammar", rewritten);
        Assert.DoesNotContain("species-table", rewritten);

        // The method's name of today, then the table the older name carried, where the older name stood.
        Assert.Contains(
            "\"IdiomId\": \"modal-counterpoint\",\n      \"DissonanceMethodId\": \"grammar-parser\",\n      \"IntervalTableId\": \"renaissance\",\n      \"RuleWeightValues\"",
            rewritten.Replace("\r\n", "\n"));
        Assert.Contains("\"DissonanceMethodId\": \"grammar-parser\",\n      \"IntervalTableId\": \"medieval\"",
            rewritten.Replace("\r\n", "\n"));
        Assert.Contains("\"DissonanceMethodId\": \"simple-lookup\",\n      \"IntervalTableId\": \"renaissance\"",
            rewritten.Replace("\r\n", "\n"));

        // A texture unit names a method only: the table is the agent's.
        Assert.Contains("\"Weight\": 1,\n          \"DissonanceMethodId\": \"simple-lookup\"\n        }",
            rewritten.Replace("\r\n", "\n"));

        // Everything else stands as it stood.
        Assert.Contains("\"Name\": \"organum \\u00B7 one\"", rewritten);
        Assert.Contains("\"suspension-4-3\": 12.5", rewritten);
        Assert.Contains("\"StyleYear\": 1550", rewritten);
        Assert.Contains("\"Version\": 1", rewritten);

        // Rewriting what is already rewritten changes nothing.
        Assert.Equal(rewritten, OlderSavedNames.Rewrite(rewritten));
    }

    [Fact]
    public void Rewrite_KeepsALongSeedAndATimeDigitForDigit()
    {
        string rewritten = OlderSavedNames.Rewrite(OlderAuditRecords);
        Assert.Contains("\"Seed\": 4771635686586901585", rewritten);
        Assert.Contains("\"RecordedUtc\": \"2026-11-13T10:42:46.5911869-05:00\"", rewritten);
        Assert.Contains("\"WheelYear\": 1564.5", rewritten);
        Assert.Contains("\"Name\": \"4771635686586901585 \\u00B7 (unsaved agent) \\u00B7 2026-11-13 10.42.46\"", rewritten);
    }

    [Fact]
    public void RewriteFiles_LeavesAFileItCannotRewriteAsItWas_AndSaysSo()
    {
        string broken = Path.Combine(_dir, "broken.json");
        const string text = "{ \"DissonanceJudgeId\": \"treatment-grammar\", ";   // not a whole file
        File.WriteAllText(broken, text);

        int done = OlderSavedNames.RewriteFiles(
            new[] { new OlderSavedNames.AffectedFile(broken, "something", 1) }, out var failures);

        Assert.Equal(0, done);
        Assert.Single(failures);
        Assert.Equal(text, File.ReadAllText(broken));
        Assert.False(File.Exists(broken + ".rewriting"));
    }

    // ── The stores: not read as today's, never written over, whole after the rewriting ──

    [Fact]
    public void TheAgentLibrary_DoesNotReadOlderNames_NorWriteOverThem_AndReadsThemOnceRewritten()
    {
        string path = LibraryPath(_dir);
        File.WriteAllText(path, OlderLibrary);

        var before = new CounterpointAgentLibrary(_dir);
        Assert.True(before.HoldsOlderNames);
        Assert.Empty(before.All);

        // A save while the file holds older names does not reach the disk: the three agents are still there.
        before.Save(CounterpointStyleAgentDefinition.CreateNew("a newcomer", new List<TextureUnitEntry>()));
        Assert.Equal(OlderLibrary, File.ReadAllText(path));

        var affected = OlderSavedNames.Scan(new[] { (path, "counterpoint agents (the agent library)") });
        Assert.Equal(3, Assert.Single(affected).Count);
        Assert.Equal(1, OlderSavedNames.RewriteFiles(affected, out var failures));
        Assert.Empty(failures);

        var after = new CounterpointAgentLibrary(_dir);
        Assert.False(after.HoldsOlderNames);
        Assert.Equal(new[] { "organum · one", "paly", "plain" }, after.All.Select(a => a.Name).ToArray());

        var paly = after.All.Single(a => a.Name == "paly");
        Assert.Equal(GrammarParser.Id, paly.DissonanceMethodId);
        Assert.Equal(IntervalTables.Renaissance.Id, paly.IntervalTableId);
        Assert.Equal("Palestrina", paly.StyleLabel);
        Assert.Equal(12.5, paly.RuleWeightValues["suspension-4-3"]);

        var organum = after.All.Single(a => a.Name == "organum · one");
        Assert.Same(IntervalTables.Medieval, Assert.IsType<GrammarParser>(organum.ResolveDissonanceMethod()).Table);
        Assert.Equal(SimpleLookup.Id, organum.TextureSection[0].DissonanceMethodId);

        var plain = after.All.Single(a => a.Name == "plain");
        Assert.IsType<SimpleLookup>(plain.ResolveDissonanceMethod());

        // And it saves again.
        after.Save(CounterpointStyleAgentDefinition.CreateNew("a newcomer", new List<TextureUnitEntry>()));
        Assert.Equal(4, new CounterpointAgentLibrary(_dir).All.Count);
    }

    [Fact]
    public void TheAuditRecords_AreNotReadUnderOlderNames_NorWrittenOver_AndAreReadOnceRewritten()
    {
        string path = AuditPath(_dir);
        File.WriteAllText(path, OlderAuditRecords);

        var before = new AssetTestingRegistry(_dir);
        Assert.True(before.HoldsOlderNames);
        Assert.Empty(before.GetAll());

        before.Add("a new record", new LastCompositionSnapshot(
            ComposedAt: "now", AgentName: "x", Seed: 1, CantusFirmusName: null, CantusFirmusCommissioned: true,
            DissonanceMethodId: GrammarParser.Id, IntervalTableId: IntervalTables.Renaissance.Id,
            TextureKeys: new List<string>(), DeployMessage: "", Voices: new List<RetainedVoice>()));
        Assert.Equal(OlderAuditRecords, File.ReadAllText(path));

        var affected = OlderSavedNames.Scan(new[] { (path, "audit records (Asset Testing)") });
        Assert.Equal(2, Assert.Single(affected).Count);
        Assert.Equal(1, OlderSavedNames.RewriteFiles(affected, out var failures));
        Assert.Empty(failures);

        var after = new AssetTestingRegistry(_dir);
        Assert.False(after.HoldsOlderNames);
        var records = after.GetAll();
        Assert.Equal(2, records.Count);

        var first = records.Single(r => r.Composition.Seed == 4771635686586901585);
        Assert.Equal(GrammarParser.Id, first.Composition.DissonanceMethodId);
        Assert.Equal(IntervalTables.Renaissance.Id, first.Composition.IntervalTableId);
        Assert.Equal(GrammarParser.Id, first.Agent!.DissonanceMethodId);
        Assert.Equal(IntervalTables.Renaissance.Id, first.Agent.IntervalTableId);
        Assert.Equal(GrammarParser.Id, first.StudioState!.DissonanceMethodId);
        Assert.Equal(IntervalTables.Renaissance.Id, first.StudioState.IntervalTableId);
        Assert.Equal(1564.5, first.StudioState.WheelYear);
        Assert.Equal(62, first.Composition.Voices[0].Events[0].Pitch);

        var second = records.Single(r => r.Composition.Seed == 7);
        Assert.Equal(SimpleLookup.Id, second.Composition.DissonanceMethodId);
    }

    [Fact]
    public void TheLastCompositionKept_IsNotReadUnderOlderNames()
    {
        string path = ChrononScaleMigration.CurrentScalePath(Path.Combine(_dir, "LastComposition.json"));
        File.WriteAllText(path, """
            {
              "ComposedAt": "2026-11-13T10:42:46.5847382-05:00",
              "AgentName": "paly",
              "Seed": 7,
              "CantusFirmusCommissioned": true,
              "DissonanceJudgeId": "treatment-grammar",
              "TextureKeys": [],
              "DeployMessage": "",
              "Voices": []
            }
            """);
        Assert.Null(new LastCompositionStore(_dir).Load());

        Assert.Equal(1, OlderSavedNames.RewriteFiles(
            OlderSavedNames.Scan(new[] { (path, "last composition kept") }), out _));
        var loaded = new LastCompositionStore(_dir).Load();
        Assert.NotNull(loaded);
        Assert.Equal(GrammarParser.Id, loaded!.DissonanceMethodId);
        Assert.Equal(IntervalTables.Renaissance.Id, loaded.IntervalTableId);
    }

    // ── The style's older name (ruling C155 fourth amendment, 2026-11-24) ────
    // The older name is spelled in OlderSavedNames only; these tests take it from there.

    // A library as the program saves it today, but for the style's name: two
    // agents of the style under its older name, one of another style, and one
    // that only bears the older words as its own name.
    private static readonly string LibraryUnderTheOlderStyleName = """
        {
          "Version": 1,
          "Agents": [
            {
              "AgentId": "1b2c3d4e-0000-4000-8000-00000000000a",
              "Name": "first",
              "IdiomId": "modal-counterpoint",
              "DissonanceMethodId": "grammar-parser",
              "IntervalTableId": "renaissance",
              "RuleWeightValues": { "suspension-4-3": 12.5 },
              "TextureSection": [ { "TextureKey": "cf-free-above-below", "Weight": 1 } ],
              "StyleLabel": "OLDER-STYLE",
              "StyleYear": 1580,
              "UsesStylePresets": true
            },
            {
              "AgentId": "1b2c3d4e-0000-4000-8000-00000000000b",
              "Name": "second",
              "IdiomId": "modal-counterpoint",
              "DissonanceMethodId": "grammar-parser",
              "IntervalTableId": "renaissance",
              "RuleWeightValues": {},
              "TextureSection": [],
              "StyleLabel": "OLDER-STYLE",
              "StyleYear": 1570
            },
            {
              "AgentId": "1b2c3d4e-0000-4000-8000-00000000000c",
              "Name": "third",
              "IdiomId": "modal-counterpoint",
              "DissonanceMethodId": "grammar-parser",
              "IntervalTableId": "renaissance",
              "RuleWeightValues": {},
              "TextureSection": [],
              "StyleLabel": "Josquin",
              "StyleYear": 1500
            },
            {
              "AgentId": "1b2c3d4e-0000-4000-8000-00000000000d",
              "Name": "OLDER-STYLE",
              "IdiomId": "modal-counterpoint",
              "DissonanceMethodId": "grammar-parser",
              "IntervalTableId": "renaissance",
              "RuleWeightValues": {},
              "TextureSection": [],
              "StyleLabel": "Roman school",
              "StyleYear": 1580
            }
          ]
        }
        """.Replace("OLDER-STYLE", OlderSavedNames.OlderStyleName);

    [Fact]
    public void TheOlderStyleName_IsFoundWhereAStyleIsNamed_AndNotInAnAgentsOwnName()
    {
        Assert.True(OlderSavedNames.Holds(LibraryUnderTheOlderStyleName));
        // Two agents are of the style; the agent that only bears the words as its name is not counted.
        Assert.Equal(2, OlderSavedNames.CountIn(LibraryUnderTheOlderStyleName));
        Assert.Equal(new[] { OlderSavedNames.StyleChange }, OlderSavedNames.ChangesIn(LibraryUnderTheOlderStyleName));

        string nameOnly = "{ \"Name\": \"" + OlderSavedNames.OlderStyleName + "\", \"StyleLabel\": \"Roman school\" }";
        Assert.False(OlderSavedNames.Holds(nameOnly));
        Assert.Empty(OlderSavedNames.ChangesIn(nameOnly));

        // The Studio's kept window state names the style twice.
        string state = "{ \"StyleComboSelection\":\"" + OlderSavedNames.OlderStyleName
            + "\", \"LastStyleLabel\":\"" + OlderSavedNames.OlderStyleName + "\" }";
        Assert.True(OlderSavedNames.Holds(state));
        Assert.False(OlderSavedNames.Holds(OlderSavedNames.Rewrite(state)));

        // A file saved before both changes is told both, the earlier first.
        string both = "{ \"DissonanceJudgeId\": \"treatment-grammar\", \"StyleLabel\": \"" + OlderSavedNames.OlderStyleName + "\" }";
        Assert.Equal(new[] { OlderSavedNames.MethodChange, OlderSavedNames.StyleChange }, OlderSavedNames.ChangesIn(both));
    }

    [Fact]
    public void Rewrite_GivesTheStyleTodaysName_AndLeavesEveryOtherNameAsItStood()
    {
        string rewritten = OlderSavedNames.Rewrite(LibraryUnderTheOlderStyleName);

        Assert.False(OlderSavedNames.Holds(rewritten));
        Assert.Equal(2, CountOf(rewritten, "\"StyleLabel\": \"" + StyleSettingsPresets.Palestrina + "\""));
        // The agent he named with the older words keeps its name; the other styles keep theirs.
        Assert.Contains("\"Name\": \"" + OlderSavedNames.OlderStyleName + "\"", rewritten);
        Assert.Contains("\"StyleLabel\": \"Josquin\"", rewritten);
        Assert.Contains("\"StyleLabel\": \"Roman school\"", rewritten);
        Assert.Contains("\"suspension-4-3\": 12.5", rewritten);
        Assert.Contains("\"StyleYear\": 1580", rewritten);

        Assert.Equal(rewritten, OlderSavedNames.Rewrite(rewritten));
    }

    [Fact]
    public void Describe_TellsTheChangesFoundInTheFiles_AndNoOther()
    {
        string library = Path.Combine(_dir, "style-library.json");
        File.WriteAllText(library, LibraryUnderTheOlderStyleName);
        var affected = OlderSavedNames.Scan(new[] { (library, "counterpoint agents (the agent library)") });

        string message = OlderSavedNames.Describe(affected);
        Assert.Contains(OlderSavedNames.StyleChange, message);
        Assert.DoesNotContain(OlderSavedNames.MethodChange, message);
        Assert.Contains("2  counterpoint agents (the agent library)", message);
        Assert.Contains("1 file, 2 saved things", message);

        // The files of the first change are told that change only.
        string older = Path.Combine(_dir, "older-library.json");
        File.WriteAllText(older, OlderLibrary.Replace("Late Renaissance polyphony", "Palestrina"));
        string olderMessage = OlderSavedNames.Describe(OlderSavedNames.Scan(new[] { (older, "counterpoint agents (the agent library)") }));
        Assert.Contains(OlderSavedNames.MethodChange, olderMessage);
        Assert.DoesNotContain(OlderSavedNames.StyleChange, olderMessage);
        Assert.DoesNotContain(OlderSavedNames.CollectionChange, olderMessage);
    }

    /// <summary>D599 third amendment (his words 2026-12-26: "yes, save them under the name
    /// Palestrina, Delasso or Gesualdo, as the case may be" and "The collection name is just a
    /// convenience for the user for locating a particular style"): the agents saved under the
    /// collection's name become Palestrina's, and those of Lassus and Gesualdo stay theirs.</summary>
    [Fact]
    public void AgentsSavedUnderTheCollectionsName_BecomePalestrinas_AndLassusAndGesualdoKeepTheirs()
    {
        const string collection = OlderSavedNames.CollectionName;
        string Agent(int n, string name, string style) =>
            "{ \"AgentId\": \"1b2c3d4e-0000-4000-8000-00000000000" + n + "\", \"Name\": \"" + name + "\", \"IdiomId\": \"modal-counterpoint\", "
            + "\"DissonanceMethodId\": \"grammar-parser\", \"IntervalTableId\": \"renaissance\", \"RuleWeightValues\": {}, \"TextureSection\": [], "
            + "\"StyleLabel\": \"" + style + "\", \"StyleYear\": 1570, \"UsesStylePresets\": true }";
        string path = LibraryPath(_dir);
        File.WriteAllText(path, "{ \"Version\": 1, \"Agents\": [" + string.Join(", ",
            Agent(1, "Friday the 13th, #1", collection), Agent(2, "WishyWashy", collection),
            Agent(3, collection, "Lassus"), Agent(4, "Prince", "Gesualdo")) + "] }");

        Assert.True(new CounterpointAgentLibrary(_dir).HoldsOlderNames);
        var affected = OlderSavedNames.Scan(new[] { (path, "counterpoint agents (the agent library)") });
        Assert.Equal(2, Assert.Single(affected).Count);
        string message = OlderSavedNames.Describe(affected);
        Assert.Contains(OlderSavedNames.CollectionChange, message);
        Assert.DoesNotContain(OlderSavedNames.StyleChange, message);
        Assert.Equal(1, OlderSavedNames.RewriteFiles(affected, out var failures));
        Assert.Empty(failures);

        var after = new CounterpointAgentLibrary(_dir);
        Assert.False(after.HoldsOlderNames);
        Assert.Equal(new[] { "Friday the 13th, #1: Palestrina", "Late Renaissance polyphony: Lassus", "Prince: Gesualdo", "WishyWashy: Palestrina" },
            after.All.OrderBy(a => a.Name, StringComparer.Ordinal).Select(a => $"{a.Name}: {a.StyleLabel}"));
        Assert.All(after.All, a => Assert.Equal(a.StyleLabel, a.ResolvedStylePreset!.StyleLabel));
        Assert.Null(StyleSettingsPresets.For(collection));
    }

    [Fact]
    public void TheAgentLibrary_DoesNotReadTheOlderStyleName_AndReadsItsAgentsOnceRewritten()
    {
        string path = LibraryPath(_dir);
        File.WriteAllText(path, LibraryUnderTheOlderStyleName);

        var before = new CounterpointAgentLibrary(_dir);
        Assert.True(before.HoldsOlderNames);
        Assert.Empty(before.All);

        var affected = OlderSavedNames.Scan(new[] { (path, "counterpoint agents (the agent library)") });
        Assert.Equal(2, Assert.Single(affected).Count);
        Assert.Equal(1, OlderSavedNames.RewriteFiles(affected, out var failures));
        Assert.Empty(failures);

        var after = new CounterpointAgentLibrary(_dir);
        Assert.False(after.HoldsOlderNames);
        Assert.Equal(4, after.All.Count);

        // The agent of the style reads the style's settings again, under today's name.
        var first = after.All.Single(a => a.Name == "first");
        Assert.Equal(StyleSettingsPresets.Palestrina, first.StyleLabel);
        Assert.NotNull(first.ResolvedStylePreset);
        Assert.Same(StyleSettingsPresets.For(StyleSettingsPresets.Palestrina), first.ResolvedStylePreset);

        // The older name itself names no style any more.
        Assert.Null(StyleSettingsPresets.For(OlderSavedNames.OlderStyleName));
    }

    // ── The soggetto's older names (ruling D601, 2026-12-26) ─────────────────

    // Two agents as the program saved them before the change, a third with no settings of its
    // own, and a fourth that only bears one of the older names as its own.
    private const string LibraryWithTheSoggettosOlderNames = """
        {
          "Version": 1,
          "Agents": [
            {
              "AgentId": "1b2c3d4e-0000-4000-8000-0000000000a1",
              "Name": "cantus",
              "IdiomId": "modal-counterpoint",
              "DissonanceMethodId": "grammar-parser",
              "IntervalTableId": "renaissance",
              "RuleWeightValues": {},
              "TextureSection": [],
              "PlanSettings": {
                "PlanCadences": true, "PieceFinalIsFull": true, "SuspensionsAtFullGrades": true,
                "PlanImitation": true, "PreImitation": true, "SubjectToneCount": 5,
                "EntryDelayGivenNotes": 2, "MinPhraseGivenNotes": 5, "EveryPhrase": true,
                "CantusAdherence": null, "VoiceWindowReachSemitones": 3, "FormPointCount": 6,
                "FillLeapLimitInterval": 5, "SubjectSource": "CantusFirmus"
              }
            },
            {
              "AgentId": "1b2c3d4e-0000-4000-8000-0000000000a2",
              "Name": "paraphrase",
              "IdiomId": "modal-counterpoint",
              "DissonanceMethodId": "grammar-parser",
              "IntervalTableId": "renaissance",
              "RuleWeightValues": {},
              "TextureSection": [],
              "PlanSettings": {
                "PlanCadences": true, "PieceFinalIsFull": true, "SuspensionsAtFullGrades": true,
                "PlanImitation": true, "PreImitation": true, "SubjectToneCount": 3,
                "EntryDelayGivenNotes": 2, "MinPhraseGivenNotes": 5, "EveryPhrase": true,
                "CantusAdherence": null, "VoiceWindowReachSemitones": 3, "FormPointCount": 6,
                "FillLeapLimitInterval": 5, "SubjectSource": "ChantParaphrase"
              }
            },
            {
              "AgentId": "1b2c3d4e-0000-4000-8000-0000000000a3",
              "Name": "plain",
              "IdiomId": "modal-counterpoint",
              "DissonanceMethodId": "grammar-parser",
              "IntervalTableId": "renaissance",
              "RuleWeightValues": {},
              "TextureSection": []
            },
            {
              "AgentId": "1b2c3d4e-0000-4000-8000-0000000000a4",
              "Name": "SubjectSource",
              "IdiomId": "modal-counterpoint",
              "DissonanceMethodId": "grammar-parser",
              "IntervalTableId": "renaissance",
              "RuleWeightValues": {},
              "TextureSection": []
            }
          ]
        }
        """;

    [Fact]
    public void TheSoggettosOlderNames_AreFoundAsSettings_AndNotInAnAgentsOwnName()
    {
        Assert.True(OlderSavedNames.Holds(LibraryWithTheSoggettosOlderNames));
        Assert.Equal(2, OlderSavedNames.CountIn(LibraryWithTheSoggettosOlderNames));
        Assert.Equal(new[] { OlderSavedNames.SoggettoChange }, OlderSavedNames.ChangesIn(LibraryWithTheSoggettosOlderNames));
        Assert.False(OlderSavedNames.Holds("""{ "Name": "SubjectSource", "SoggettoSource": "CantusFirmus" }"""));
    }

    [Fact]
    public void Rewrite_GivesTheSoggettosSettingsTodaysNames_AndChangesNothingElse()
    {
        string rewritten = OlderSavedNames.Rewrite(LibraryWithTheSoggettosOlderNames);

        Assert.False(OlderSavedNames.Holds(rewritten));
        Assert.Contains("\"Name\": \"SubjectSource\"", rewritten);   // the agent's own name stands
        string back = rewritten.Replace("\"SoggettoSource\":", "\"SubjectSource\":").Replace("\"SoggettoToneCount\":", "\"SubjectToneCount\":");
        Assert.True(System.Text.Json.Nodes.JsonNode.DeepEquals(
            System.Text.Json.Nodes.JsonNode.Parse(LibraryWithTheSoggettosOlderNames), System.Text.Json.Nodes.JsonNode.Parse(back)));
    }

    [Fact]
    public void TheAgentLibrary_KeepsTheSoggettosSettings_OverTheRewriting_AndTouchesNothingBeforeIt()
    {
        string path = LibraryPath(_dir);
        File.WriteAllText(path, LibraryWithTheSoggettosOlderNames);

        // Read as today's, "cantus" would lose its source and fall back to Chant paraphrase.
        var before = new CounterpointAgentLibrary(_dir);
        Assert.True(before.HoldsOlderNames);
        Assert.Empty(before.All);
        before.Save(CounterpointStyleAgentDefinition.CreateNew("a newcomer", new List<TextureUnitEntry>()));
        Assert.Equal(LibraryWithTheSoggettosOlderNames, File.ReadAllText(path));

        var affected = OlderSavedNames.Scan(new[] { (path, "counterpoint agents (the agent library)") });
        Assert.Equal(1, OlderSavedNames.RewriteFiles(affected, out var failures));
        Assert.Empty(failures);

        var after = new CounterpointAgentLibrary(_dir);
        Assert.Equal(4, after.All.Count);
        var cantus = after.All.Single(a => a.Name == "cantus").PlanSettings!;
        Assert.Equal(SoggettoSourceApproach.CantusFirmus, cantus.SoggettoSource);
        Assert.Equal(5, cantus.Imitation.SoggettoToneCount);
        // C208 first amendment: an agent saved before "Set by the program" keeps the number it holds.
        Assert.False(cantus.Imitation.SoggettoTonesSetByTheProgram);
        var paraphrase = after.All.Single(a => a.Name == "paraphrase").PlanSettings!;
        Assert.Equal(SoggettoSourceApproach.ChantParaphrase, paraphrase.SoggettoSource);
        Assert.Equal(3, paraphrase.Imitation.SoggettoToneCount);
    }

    private static int CountOf(string text, string part)
    {
        int count = 0;
        for (int at = text.IndexOf(part, StringComparison.Ordinal); at >= 0;
             at = text.IndexOf(part, at + part.Length, StringComparison.Ordinal))
            count++;
        return count;
    }
}
