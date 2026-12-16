using System;
using System.IO;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Serialization;

namespace Zylafaun.Tests;

/// <summary>
/// D446: a composition never given a title takes the name its file was given, and
/// D438 fourth amendment: the forms picked onto the sketch's top level are kept by
/// name on the sketch form, through a save, a load and the sketch history.
/// </summary>
public class CompositionNamingTests : IDisposable
{
    private readonly string _tempFolder;

    public CompositionNamingTests()
    {
        _tempFolder = Path.Combine(Path.GetTempPath(), "ZylafaunNamingTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempFolder);
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempFolder, recursive: true); } catch { }
    }

    [Fact]
    public void UntitledComposition_TakesTheFileName()
    {
        var comp = new Composition();
        Assert.Equal(Composition.DefaultTitle, comp.Title);

        bool named = comp.NameFromFileIfUntitled(Path.Combine(_tempFolder, "X0001.zycomp"), markChanged: true);

        Assert.True(named);
        Assert.Equal("X0001", comp.Title);
    }

    [Fact]
    public void TitledComposition_KeepsItsTitle()
    {
        var comp = new Composition { Title = "Missa brevis" };

        bool named = comp.NameFromFileIfUntitled(Path.Combine(_tempFolder, "draft 3.zycomp"), markChanged: true);

        Assert.False(named);
        Assert.Equal("Missa brevis", comp.Title);
    }

    [Fact]
    public void LoadedUntitledFile_ReadsItsFileName_AndStaysSaved()
    {
        string path = Path.Combine(_tempFolder, "PolyStrina.zycomp");
        CompositionFileService.Save(new Composition(), path);
        var loaded = CompositionFileService.Load(path).Composition;
        loaded.MarkSaved();

        loaded.NameFromFileIfUntitled(path, markChanged: false);

        Assert.Equal("PolyStrina", loaded.Title);
        Assert.False(loaded.HasUnsavedChanges);
    }

    [Fact]
    public void TopLevelForms_SurviveSaveAndLoad()
    {
        var comp = new Composition { Title = "Opus 3" };
        comp.SketchForm.Members.Add(new FormSection { Label = "A" });
        comp.SketchForm.TopLevelForms.Add("Sonata");

        string path = Path.Combine(_tempFolder, "forms.zycomp");
        CompositionFileService.Save(comp, path);
        var loaded = CompositionFileService.Load(path).Composition;

        Assert.Equal(new[] { "Sonata" }, loaded.SketchForm.TopLevelForms);
    }

    [Fact]
    public void TopLevelForms_RideTheSketchHistory()
    {
        var comp = new Composition();
        comp.SketchForm.Members.Add(new FormSection { Label = "A" });
        comp.SketchForm.TopLevelForms.Add("Rondo");
        string before = SketchFormSnapshot.Capture(comp.SketchForm, comp.ChannelResources);

        comp.SketchForm.TopLevelForms.Clear();
        comp.SketchForm.Members.Clear();
        Assert.True(SketchFormSnapshot.RestoreInto(comp.SketchForm, comp.ChannelResources, before));

        Assert.Equal(new[] { "Rondo" }, comp.SketchForm.TopLevelForms);
    }
}
