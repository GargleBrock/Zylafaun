using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;
using Zylafaun.Services.Serialization;

namespace Zylafaun.Tests;

/// <summary>
/// The reading of a sketch's members as shares of the whole — the arithmetic the
/// timeline lays out — and the absence of any composition length.
/// <para>
/// From 2026-08-01 (D74) these tests also held a composition's approximate length
/// in minutes and the forms' running-time ranges. Both were taken out 2026-11-22
/// (D74 first amendment, his order: "I don't want to specify a composition length
/// anywhere at this time"); the tests below hold that a file still carrying them
/// reads, and that nothing writes them again.
/// </para>
/// </summary>
public class SketchTimingTests : IDisposable
{
    private readonly string _tempFolder;

    public SketchTimingTests()
    {
        _tempFolder = Path.Combine(Path.GetTempPath(), "ZylafaunSketchTiming_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempFolder);
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempFolder, recursive: true); } catch { }
    }

    private static FormDefinition Form(params FormTimelineMember[] members)
    {
        var form = new FormDefinition();
        form.Members.AddRange(members);
        return form;
    }

    private static FormSection Section(string label, double weight = 1.0, params FormSection[] subsections)
    {
        var section = new FormSection { Label = label, RelativeWeight = weight };
        section.Subsections.AddRange(subsections);
        return section;
    }

    private static FormDivision Division(string label, double weight, params FormSection[] sections)
    {
        var division = new FormDivision { Label = label, RelativeWeight = weight };
        division.Sections.AddRange(sections);
        return division;
    }

    // ── No length anywhere (D74 first amendment) ──────────────────────────────

    [Fact]
    public void ASavedFileHoldsNoLengthAndNoFormRange()
    {
        var comp = new Composition();
        comp.SketchForm = FormTemplateLibrary.Create("Rondo")!;

        string path = Path.Combine(_tempFolder, "nolength.zycomp");
        CompositionFileService.Save(comp, path);

        string text = File.ReadAllText(path);
        Assert.DoesNotContain("approximateMinutes", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("timeRange", text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void AFileStillHoldingALengthAndAFormRangeReads()
    {
        // A file written between 2026-08-01 and 2026-11-22 could carry both
        // fields; it must open, with the rest of it intact.
        var comp = new Composition();
        comp.SketchForm = FormTemplateLibrary.Create("Rondo")!;
        string path = Path.Combine(_tempFolder, "older.zycomp");
        CompositionFileService.Save(comp, path);

        var root = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        var composition = root["composition"]!.AsObject();
        composition["approximateMinutes"] = 24;
        composition["sketchForm"]!.AsObject()["timeRange"] =
            new JsonObject { ["minimumMinutes"] = 3, ["maximumMinutes"] = 12 };
        File.WriteAllText(path, root.ToJsonString());

        var loaded = CompositionFileService.Load(path).Composition;
        Assert.Equal(5, loaded.SketchForm.Members.Count);
    }

    // ── A member's share from its width ───────────────────────────────────────

    [Fact]
    public void EqualMembersTakeEqualShares()
    {
        var form = Form(Section("A"), Section("B"), Section("C"), Section("D"));

        foreach (var member in form.Members)
            Assert.Equal(0.25, SketchTiming.ShareOfWhole(form, member), 6);
    }

    [Fact]
    public void AMembersShareFollowsItsWidth()
    {
        var form = Form(Section("Long", 3.0), Section("Short", 1.0));

        Assert.Equal(0.75, SketchTiming.ShareOfWhole(form, form.Members[0]), 6);
        Assert.Equal(0.25, SketchTiming.ShareOfWhole(form, form.Members[1]), 6);
    }

    [Fact]
    public void ANestedMembersShareIsItsShareOfItsParentsShare()
    {
        var inner = Section("inner", 1.0);
        var other = Section("other", 3.0);
        var parent = Section("parent", 1.0, inner, other);
        var form = Form(parent, Section("beside", 1.0));

        // The parent takes half; the inner quarter of the parent takes an eighth.
        Assert.Equal(0.5, SketchTiming.ShareOfWhole(form, parent), 6);
        Assert.Equal(0.125, SketchTiming.ShareOfWhole(form, inner), 6);
    }

    [Fact]
    public void AMemberTheFormDoesNotHoldHasNoShare()
    {
        var form = Form(Section("A"));
        Assert.Equal(0, SketchTiming.ShareOfWhole(form, Section("stranger")));
    }

    // ── What a form takes once it has been added ──────────────────────────────

    [Fact]
    public void AFormAppendedAtTheTopLevelTakesItsShareOfTheWhole()
    {
        // Two members were there; three more are appended. The appended run is
        // three fifths of the level.
        var appended = new FormTimelineMember[] { Section("x"), Section("y"), Section("z") };
        var form = Form(Section("a"), Section("b"));
        form.Members.AddRange(appended);

        Assert.Equal(0.6, SketchTiming.ShareOfWhole(form, container: null, appended), 6);
    }

    [Fact]
    public void AFormFillingADivisionTakesExactlyThatDivisionsShare()
    {
        // Its sections are all the division holds, so their combined share IS
        // the division's share — the two readings must agree exactly.
        var movement = Division("II", 1.0);
        var form = Form(Division("I", 1.0), movement, Division("III", 1.0), Division("IV", 1.0));

        var filling = new FormTimelineMember[] { Section("A", 1.0), Section("B", 2.0), Section("A'", 1.0) };
        foreach (var section in filling.Cast<FormSection>()) movement.Sections.Add(section);

        double formShare = SketchTiming.ShareOfWhole(form, movement, filling);
        double divisionShare = SketchTiming.ShareOfWhole(form, movement);

        Assert.Equal(divisionShare, formShare, 9);
        Assert.Equal(0.25, formShare, 6);
    }
}
