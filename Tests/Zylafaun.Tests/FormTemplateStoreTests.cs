using System;
using System.IO;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;
using Zylafaun.Services.Serialization;

namespace Zylafaun.Tests;

/// <summary>
/// The user's own form templates, saved from a sketch timeline and offered in
/// the Form Templates list beside the stock forms. These tests use a store on a
/// temporary folder, never the machine's real library.
/// </summary>
public class FormTemplateStoreTests : IDisposable
{
    private readonly string _folder;

    public FormTemplateStoreTests()
    {
        _folder = Path.Combine(Path.GetTempPath(), "ZylafaunFormTemplateTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        try { Directory.Delete(_folder, recursive: true); } catch { }
    }

    /// <summary>A form of one division and one loose section carrying an attribute.</summary>
    private static FormDefinition SampleForm(string name)
    {
        var attribute = new ZyAttribute
        {
            Name = "Rising motion",
            TimeShape = BasicCurveShape.Curve,
            Atoms =
            {
                new Atom { Symbol = ZySymbol.Register },
                new Atom { Symbol = ZySymbol.Tempo, ValueType = "Integer", Value = "96" },
            },
        };

        var section = new FormSection
        {
            Kind = FormSectionKind.Statement,
            Label = "A",
            RelativeWeight = 1.4,
            TimelineAttributes = { attribute },
        };

        var division = new FormDivision { Label = "Exposition" };
        division.Sections.Add(new FormSection { Kind = FormSectionKind.Statement, Label = "P" });
        division.Sections.Add(new FormSection { Kind = FormSectionKind.Transition, Label = "TR" });

        var form = new FormDefinition { Name = name, Description = "A form saved from the sketch." };
        form.Members.Add(section);
        form.Members.Add(division);
        return form;
    }

    [Fact]
    public void Save_ThenReadFromAFreshStore_KeepsTheWholeForm()
    {
        Assert.True(new FormTemplateStore(_folder).Save(SampleForm("My form")));

        // A second store on the same folder reads what the first wrote.
        var reloaded = new FormTemplateStore(_folder).Create("My form");

        Assert.NotNull(reloaded);
        Assert.Equal("My form", reloaded!.Name);
        Assert.Equal("A form saved from the sketch.", reloaded.Description);
        Assert.Equal(2, reloaded.Members.Count);

        var section = Assert.IsType<FormSection>(reloaded.Members[0]);
        Assert.Equal("A", section.Label);
        Assert.Equal(1.4, section.RelativeWeight);

        // The section's asset rides along whole (ruling A18; D461: on the whole section).
        var asset = Assert.Single(section.TimelineAttributes);
        Assert.Equal("Rising motion", asset.Name);
        Assert.Equal(BasicCurveShape.Curve, asset.TimeShape);
        Assert.Equal(AttributeType.Undefined, asset.AttributeType);
        Assert.Equal(2, asset.Atoms.Count);
        Assert.Equal(ZySymbol.Register, asset.Atoms[0].Symbol);
        Assert.Equal(ZySymbol.Tempo, asset.Atoms[1].Symbol);
        Assert.Equal("96", asset.Atoms[1].Value);

        var division = Assert.IsType<FormDivision>(reloaded.Members[1]);
        Assert.Equal("Exposition", division.Label);
        Assert.Equal(2, division.Sections.Count);
    }

    [Fact]
    public void Save_SameNameTwice_ReplacesRatherThanAddingASecond()
    {
        var store = new FormTemplateStore(_folder);
        store.Save(SampleForm("My form"));

        var second = SampleForm("My form");
        second.Description = "The replacement.";
        store.Save(second);

        Assert.Equal(new[] { "My form" }, new FormTemplateStore(_folder).Names);
        Assert.Equal("The replacement.", new FormTemplateStore(_folder).Create("My form")!.Description);
    }

    [Fact]
    public void Create_ReturnsACopy_SoEditingWhatWasLoadedLeavesTheStoredFormAlone()
    {
        var store = new FormTemplateStore(_folder);
        store.Save(SampleForm("My form"));

        var loaded = store.Create("My form")!;
        loaded.Members.Clear();
        ((FormSection)SampleForm("x").Members[0]).Label = "changed";

        Assert.Equal(2, store.Create("My form")!.Members.Count);
    }

    [Fact]
    public void Holds_AndDelete()
    {
        var store = new FormTemplateStore(_folder);
        store.Save(SampleForm("My form"));

        Assert.True(store.Holds("My form"));
        Assert.True(store.Holds("MY FORM"));   // names are matched without regard to case
        Assert.False(store.Holds("Another"));

        Assert.True(store.Delete("My form"));
        Assert.False(store.Holds("My form"));
        Assert.False(store.Delete("My form"));
        Assert.Empty(new FormTemplateStore(_folder).Names);
    }

    [Fact]
    public void NoFileYet_OffersNothingAndDoesNotThrow()
    {
        var store = new FormTemplateStore(Path.Combine(_folder, "never-written"));
        Assert.Empty(store.Names);
        Assert.Null(store.Create("My form"));
    }

    /// <summary>
    /// A saved form must never take a stock form's name, which is what the
    /// sketch's save path refuses — the two lists are offered together, so a
    /// shared name would make the pick ambiguous.
    /// </summary>
    [Fact]
    public void StockFormNames_AreDistinctFromEachOther()
    {
        Assert.Equal(
            FormTemplateLibrary.Names.Count,
            FormTemplateLibrary.Names.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(FormTemplateLibrary.Names, n => Assert.NotNull(FormTemplateLibrary.Create(n)));
    }
}
