using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;
using Zylafaun.Services.Serialization;

namespace Zylafaun.Tests;

/// <summary>
/// The sketch is part of the composition and stored with it (ruling A19,
/// 2026-07-19; it replaced the per-machine SketchFormStore file). These tests
/// run the REAL file path — CompositionFileService.Save/Load — and prove a
/// sketched form survives inside the .zycomp exactly: timeline members (loose
/// sections and a division holding sections), weights, Return restatement
/// data, letter labels including the prime character, whole-section
/// attributes, and positioned attribute lanes. A file saved with no sketch
/// (and any file from before the sketch rode along) must load as an empty
/// form, never null.
/// </summary>
public class CompositionSketchFormTests : IDisposable
{
    private readonly string _tempFolder;

    public CompositionSketchFormTests()
    {
        _tempFolder = Path.Combine(Path.GetTempPath(), "ZylafaunSketchCompTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempFolder);
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempFolder, recursive: true); } catch { }
    }

    private Composition RoundTrip(Composition comp)
    {
        string path = Path.Combine(_tempFolder, "roundtrip.zycomp");
        CompositionFileService.Save(comp, path);
        return CompositionFileService.Load(path).Composition;
    }

    [Fact]
    public void NewComposition_HasEmptySketchForm()
    {
        var comp = new Composition();
        Assert.NotNull(comp.SketchForm);
        Assert.Empty(comp.SketchForm.Members);
    }

    [Fact]
    public void SaveThenLoad_NoSketch_LoadsEmptyFormNeverNull()
    {
        var loaded = RoundTrip(new Composition { Title = "Bare" });
        Assert.NotNull(loaded.SketchForm);
        Assert.Empty(loaded.SketchForm.Members);
    }

    [Fact]
    public void SaveThenLoad_RoundTripsLooseSections()
    {
        var comp = new Composition { Title = "Sketched" };
        comp.SketchForm.Members.Add(new FormSection { Kind = FormSectionKind.Statement, Label = "A", RelativeWeight = 1.0 });
        comp.SketchForm.Members.Add(new FormSection { Kind = FormSectionKind.Transition, Label = "Trans", RelativeWeight = 0.25 });
        comp.SketchForm.Members.Add(new FormSection
        {
            Kind = FormSectionKind.Return,
            Label = "A′",
            RelativeWeight = 1.0,
            RestatesLabel = "A",
            IsVaried = true,
        });

        var loaded = RoundTrip(comp);

        Assert.Equal(3, loaded.SketchForm.Members.Count);
        var statement = Assert.IsType<FormSection>(loaded.SketchForm.Members[0]);
        Assert.Equal(FormSectionKind.Statement, statement.Kind);
        Assert.Equal("A", statement.Label);
        Assert.Equal(0.25, Assert.IsType<FormSection>(loaded.SketchForm.Members[1]).RelativeWeight);
        var ret = Assert.IsType<FormSection>(loaded.SketchForm.Members[2]);
        Assert.Equal(FormSectionKind.Return, ret.Kind);
        Assert.Equal("A′", ret.Label);
        Assert.Equal("A", ret.RestatesLabel);
        Assert.True(ret.IsVaried);
    }

    [Fact]
    public void SaveThenLoad_RoundTripsDivisions()
    {
        var exposition = new FormDivision { Label = "Exposition" };
        exposition.Sections.Add(new FormSection { Kind = FormSectionKind.Statement, Label = "P", RelativeWeight = 1.0 });
        exposition.Sections.Add(new FormSection { Kind = FormSectionKind.Transition, Label = "TR", RelativeWeight = 0.6 });

        var comp = new Composition { Title = "Grouped" };
        comp.SketchForm.Members.Add(new FormSection { Kind = FormSectionKind.Introduction, Label = "Intro", RelativeWeight = 0.5 });
        comp.SketchForm.Members.Add(exposition);

        var loaded = RoundTrip(comp);

        Assert.Equal(2, loaded.SketchForm.Members.Count);
        Assert.Equal("Intro", Assert.IsType<FormSection>(loaded.SketchForm.Members[0]).Label);
        var division = Assert.IsType<FormDivision>(loaded.SketchForm.Members[1]);
        Assert.Equal("Exposition", division.Label);
        Assert.Equal(2, division.Sections.Count);
        Assert.Equal("P", division.Sections[0].Label);
        Assert.Equal("TR", division.Sections[1].Label);
        // Saved with no weight of its own, so it is settled at the read to what
        // the pre-D55 rule gave it — its sections' sum — and the sketch opens
        // exactly as it was saved.
        Assert.Equal(1.6, division.EffectiveWeight, precision: 10);
    }

    /// <summary>
    /// Ruling D55: a division has its OWN length claim, and what is put inside
    /// it never changes that claim. A claim set in the app must come back from
    /// the file untouched, whatever the sections inside it weigh.
    /// </summary>
    [Fact]
    public void SaveThenLoad_RoundTripsADivisionsOwnWeight()
    {
        var division = new FormDivision { Label = "Exposition", RelativeWeight = 1.0 };
        division.Sections.Add(new FormSection { Label = "P", RelativeWeight = 3.0 });
        division.Sections.Add(new FormSection { Label = "TR", RelativeWeight = 4.0 });

        var comp = new Composition { Title = "Own claim" };
        comp.SketchForm.Members.Add(division);

        var loaded = RoundTrip(comp);

        var loadedDivision = Assert.IsType<FormDivision>(Assert.Single(loaded.SketchForm.Members));
        // Its own 1.0, NOT its sections' sum of 7.0.
        Assert.Equal(1.0, loadedDivision.RelativeWeight);
        Assert.Equal(1.0, loadedDivision.EffectiveWeight);
        Assert.Equal(7.0, loadedDivision.WeightFromSections, precision: 10);
    }

    /// <summary>
    /// A sketch saved before divisions had a claim of their own carries no
    /// weight at all on them. Such a file must open with each division holding
    /// exactly the proportion the old rule gave it, pinned once — so that from
    /// then on putting a section into it moves nothing.
    /// </summary>
    [Fact]
    public void Load_PreOwnWeightFile_PinsEachDivisionAtWhatTheOldRuleGaveIt()
    {
        var division = new FormDivision { Label = "Exposition", RelativeWeight = 1.0 };
        division.Sections.Add(new FormSection { Label = "P", RelativeWeight = 1.0 });
        division.Sections.Add(new FormSection { Label = "TR", RelativeWeight = 0.6 });

        var comp = new Composition { Title = "Older sketch" };
        comp.SketchForm.Members.Add(division);

        string path = Path.Combine(_tempFolder, "preownweight.zycomp");
        CompositionFileService.Save(comp, path);

        var root = JsonNode.Parse(File.ReadAllText(path))!;
        var member = root["composition"]!["sketchForm"]!["members"]![0]!.AsObject();
        member.Remove("relativeWeight");
        File.WriteAllText(path, root.ToJsonString());

        var loaded = CompositionFileService.Load(path).Composition;

        var loadedDivision = Assert.IsType<FormDivision>(Assert.Single(loaded.SketchForm.Members));
        Assert.NotNull(loadedDivision.RelativeWeight);
        Assert.Equal(1.6, loadedDivision.RelativeWeight!.Value, precision: 10);

        // Pinned, so a section added afterwards does not move it.
        loadedDivision.Sections.Add(new FormSection { Label = "S", RelativeWeight = 5.0 });
        Assert.Equal(1.6, loadedDivision.EffectiveWeight, precision: 10);
    }

    /// <summary>
    /// Pinning is settled once and never re-settled: a division that already
    /// carries its own claim keeps it, however many times the form is pinned.
    /// </summary>
    [Fact]
    public void PinUnsetDivisionWeights_LeavesAClaimThatIsAlreadySetAlone()
    {
        var form = new FormDefinition();
        var set = new FormDivision { Label = "Set", RelativeWeight = 2.0 };
        set.Sections.Add(new FormSection { RelativeWeight = 9.0 });
        var unset = new FormDivision { Label = "Unset" };
        unset.Sections.Add(new FormSection { RelativeWeight = 0.75 });
        form.Members.Add(set);
        form.Members.Add(unset);

        form.PinUnsetDivisionWeights();
        form.PinUnsetDivisionWeights();

        Assert.Equal(2.0, set.RelativeWeight);
        Assert.Equal(0.75, unset.RelativeWeight);
    }

    /// <summary>
    /// An EMPTY division could claim nothing at all under the old rule. Pinned,
    /// it claims one unit, the same as a new section — so a fresh division on an
    /// empty timeline fills it, and a second takes half.
    /// </summary>
    [Fact]
    public void PinUnsetDivisionWeights_GivesAnEmptyDivisionOneUnit()
    {
        var form = new FormDefinition();
        var empty = new FormDivision { Label = "Empty" };
        form.Members.Add(empty);

        form.PinUnsetDivisionWeights();

        Assert.Equal(1.0, empty.RelativeWeight);
    }

    /// <summary>
    /// B5 amendment (2026-07-29): a section holds sections of its own. A nest
    /// must survive the real file path intact — every level, in order, with
    /// each section's OWN weight, which is what the parent keeps while its
    /// subsections' weights read as shares inside it.
    /// </summary>
    [Fact]
    public void SaveThenLoad_RoundTripsNestedSubsections()
    {
        var grandchild = new FormSection { Label = "a i", RelativeWeight = 0.4 };
        var child = new FormSection { Label = "a", RelativeWeight = 0.75, Subsections = { grandchild } };
        var parent = new FormSection
        {
            Kind = FormSectionKind.Statement,
            Label = "A",
            RelativeWeight = 2.5,
            Subsections = { child, new FormSection { Label = "b", RelativeWeight = 0.25 } },
        };

        var comp = new Composition { Title = "Nested" };
        comp.SketchForm.Members.Add(parent);
        comp.SketchForm.Members.Add(new FormSection { Label = "B", RelativeWeight = 1.0 });

        var loaded = RoundTrip(comp);

        Assert.Equal(2, loaded.SketchForm.Members.Count);
        var top = Assert.IsType<FormSection>(loaded.SketchForm.Members[0]);
        Assert.Equal("A", top.Label);
        // The parent keeps its OWN weight — it is not the sum of its
        // subsections (0.75 + 0.25 = 1.0), which is the division rule.
        Assert.Equal(2.5, top.RelativeWeight);
        Assert.True(top.HasSubsections);
        Assert.Equal(2, top.Subsections.Count);
        Assert.Equal(new[] { "a", "b" }, top.Subsections.Select(s => s.Label).ToArray());
        Assert.Equal(0.75, top.Subsections[0].RelativeWeight);

        var loadedChild = top.Subsections[0];
        var loadedGrandchild = Assert.Single(loadedChild.Subsections);
        Assert.Equal("a i", loadedGrandchild.Label);
        Assert.Equal(0.4, loadedGrandchild.RelativeWeight);
        Assert.False(loadedGrandchild.HasSubsections);

        // Four sections in that member: itself, its two subsections, and the
        // one below them.
        Assert.Equal(4, top.SectionCountWithDescendants);
        Assert.False(Assert.IsType<FormSection>(loaded.SketchForm.Members[1]).HasSubsections);
    }

    /// <summary>
    /// A section inside a DIVISION may nest too — the division still holds
    /// sections only, and nesting happens below it.
    /// </summary>
    [Fact]
    public void SaveThenLoad_RoundTripsSubsectionsInsideADivision()
    {
        var division = new FormDivision { Label = "Exposition" };
        division.Sections.Add(new FormSection
        {
            Label = "P",
            RelativeWeight = 1.0,
            Subsections = { new FormSection { Label = "P1", RelativeWeight = 0.6 } },
        });

        var comp = new Composition { Title = "Nested in a division" };
        comp.SketchForm.Members.Add(division);

        var loaded = RoundTrip(comp);

        var loadedDivision = Assert.IsType<FormDivision>(Assert.Single(loaded.SketchForm.Members));
        var p = Assert.Single(loadedDivision.Sections);
        Assert.Equal("P1", Assert.Single(p.Subsections).Label);
        // Saved with no claim of its own, so settled at the read to what the
        // old rule gave it: its sections' weights, and no deeper.
        Assert.Equal(1.0, loadedDivision.EffectiveWeight, precision: 10);
    }

    /// <summary>
    /// The nesting limit exists to keep a sketch inside the depth the file
    /// format can carry. A nest built to the full twelve levels must still
    /// save and load, whole.
    /// </summary>
    [Fact]
    public void SaveThenLoad_NestBuiltToTheFullDepthLimit_SurvivesIntact()
    {
        var deepest = new FormSection { Label = "L" + FormSection.MaxNestingDepth };
        var current = deepest;
        for (int level = FormSection.MaxNestingDepth - 1; level >= 1; level--)
            current = new FormSection { Label = "L" + level, Subsections = { current } };

        var comp = new Composition { Title = "Twelve deep" };
        comp.SketchForm.Members.Add(current);

        var loaded = RoundTrip(comp);

        var walk = Assert.IsType<FormSection>(Assert.Single(loaded.SketchForm.Members));
        for (int level = 1; level < FormSection.MaxNestingDepth; level++)
        {
            Assert.Equal("L" + level, walk.Label);
            walk = Assert.Single(walk.Subsections);
        }
        Assert.Equal("L" + FormSection.MaxNestingDepth, walk.Label);
        Assert.Empty(walk.Subsections);
    }

    /// <summary>
    /// A sketch saved before sections nested carries no subsection list at
    /// all. Such a file must open with every section simply holding none —
    /// never null, never refused.
    /// </summary>
    [Fact]
    public void Load_PreNestingFile_ReadsEverySectionAsHoldingNoSubsections()
    {
        var comp = new Composition { Title = "Older sketch" };
        comp.SketchForm.Members.Add(new FormSection { Label = "A", RelativeWeight = 1.0 });

        string path = Path.Combine(_tempFolder, "prenesting.zycomp");
        CompositionFileService.Save(comp, path);

        var root = JsonNode.Parse(File.ReadAllText(path))!;
        var member = root["composition"]!["sketchForm"]!["members"]![0]!.AsObject();
        member.Remove("subsections");
        File.WriteAllText(path, root.ToJsonString());

        var loaded = CompositionFileService.Load(path).Composition;

        var section = Assert.IsType<FormSection>(Assert.Single(loaded.SketchForm.Members));
        Assert.Equal("A", section.Label);
        Assert.NotNull(section.Subsections);
        Assert.Empty(section.Subsections);
        Assert.False(section.HasSubsections);
        Assert.Equal(1, section.SectionCountWithDescendants);
    }

    /// <summary>
    /// An attribute of one bare symbol — the commonest shape, and the one the
    /// pre-A18 save format could express.
    /// </summary>
    private static ZyAttribute Attr(string name, ZySymbol symbol, BasicCurveShape shape = BasicCurveShape.Constant) =>
        new()
        {
            Name = name,
            TimeShape = shape,
            Atoms = { new Atom { Symbol = symbol } },
        };

    [Fact]
    public void SaveThenLoad_RoundTripsAMembersAssets()
    {
        var tempo = new ZyAttribute
        {
            Name = "Walking tempo",
            TimeShape = BasicCurveShape.None,
            Atoms =
            {
                new Atom { Symbol = ZySymbol.Tempo, ValueType = "Integer", Value = "96" },
                new Atom { Symbol = ZySymbol.Dorian },
            },
        };

        var section = new FormSection
        {
            Kind = FormSectionKind.Statement,
            Label = "A",
            // D461: a member's assets, each applying to the whole of it.
            TimelineAttributes =
            {
                Attr("Mode of the section", ZySymbol.Dorian),
                tempo,
                Attr("Growing", ZySymbol.Register, BasicCurveShape.Curve),
            },
        };
        var comp = new Composition { Title = "Attributed" };
        comp.SketchForm.Members.Add(section);

        var loaded = RoundTrip(comp);

        var s = Assert.IsType<FormSection>(loaded.SketchForm.Members[0]);
        Assert.Equal(3, s.TimelineAttributes.Count);
        Assert.Equal("Mode of the section", s.TimelineAttributes[0].Name);
        Assert.Equal(ZySymbol.Dorian, Assert.Single(s.TimelineAttributes[0].Atoms).Symbol);

        // The whole attribute survives: name, time shape, category membership,
        // and every atom in stored order (ruling A18 — the attribute is the unit,
        // so nothing of it may be dropped on the way through the file).
        var walking = s.TimelineAttributes[1];
        Assert.Equal("Walking tempo", walking.Name);
        Assert.Equal(BasicCurveShape.None, walking.TimeShape);
        Assert.Equal(AttributeType.Undefined, walking.AttributeType);
        Assert.Equal(2, walking.Atoms.Count);
        Assert.Equal(ZySymbol.Tempo, walking.Atoms[0].Symbol);
        // Ruling D442: the old name "Integer" reads in the new spelling, int64.
        Assert.Equal("int64", walking.Atoms[0].ValueType);
        Assert.Equal("96", walking.Atoms[0].Value);
        Assert.Equal(ZySymbol.Dorian, walking.Atoms[1].Symbol);

        Assert.Equal("Growing", s.TimelineAttributes[2].Name);
        Assert.Equal(BasicCurveShape.Curve, s.TimelineAttributes[2].TimeShape);
        Assert.True(s.TimelineAttributes[2].HasCurve);
        Assert.False(walking.HasCurve);
    }

    /// <summary>
    /// Ruling A17: an atom holds the ZySymbol ENUM VALUE, but the save file keeps
    /// writing the symbol by its enum NAME — a name survives a renumbering of the
    /// vocabulary, which is under revision by hand, and a number does not.
    /// </summary>
    [Fact]
    public void Save_WritesTheSymbolByItsEnumName()
    {
        var comp = new Composition { Title = "Named symbols" };
        comp.SketchForm.Members.Add(new FormSection
        {
            Label = "A",
            TimelineAttributes = { Attr("Mode of the section", ZySymbol.Dorian) },
        });

        string path = Path.Combine(_tempFolder, "names.zycomp");
        CompositionFileService.Save(comp, path);

        var atom = JsonNode.Parse(File.ReadAllText(path))!
            ["composition"]!["sketchForm"]!["members"]![0]!["timelineAttributes"]![0]!["atoms"]![0]!;
        Assert.Equal(JsonValueKind.String, atom["symbol"]!.GetValueKind());
        Assert.Equal("Dorian", atom["symbol"]!.GetValue<string>());
    }

    /// <summary>
    /// A file naming a symbol the vocabulary no longer holds must still open: the
    /// atom reads as Undefined and the loss is reported, rather than one atom
    /// refusing the whole composition. The shared string-enum converter would
    /// throw here, which is why the symbol has a converter of its own.
    /// </summary>
    [Fact]
    public void Load_SymbolNameNoLongerInTheVocabulary_ReadsAsUndefined()
    {
        var comp = new Composition { Title = "Renamed away" };
        comp.SketchForm.Members.Add(new FormSection
        {
            Label = "A",
            TimelineAttributes = { Attr("Mode of the section", ZySymbol.Dorian) },
        });

        string path = Path.Combine(_tempFolder, "renamed.zycomp");
        CompositionFileService.Save(comp, path);

        var root = JsonNode.Parse(File.ReadAllText(path))!;
        root["composition"]!["sketchForm"]!["members"]![0]!["timelineAttributes"]![0]!["atoms"]![0]!["symbol"] =
            "ASymbolThatWasRenamedAway";
        File.WriteAllText(path, root.ToJsonString());

        var loaded = CompositionFileService.Load(path).Composition;

        var s = Assert.IsType<FormSection>(loaded.SketchForm.Members[0]);
        var atom = Assert.Single(Assert.Single(s.TimelineAttributes).Atoms);
        Assert.Equal(ZySymbol.Undefined, atom.Symbol);
        // Everything else about the file came through.
        Assert.Equal("Mode of the section", Assert.Single(s.TimelineAttributes).Name);
        Assert.Equal("A", s.Label);
    }
}
