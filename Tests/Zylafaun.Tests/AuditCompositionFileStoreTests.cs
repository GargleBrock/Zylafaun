using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Composing;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C50 fourth amendment (2026-08-17): every Audit run writes its whole
/// composition as a companion .zycomp file beside its Asset Testing record, so
/// the per-note annotation records, the theme table and the derived tension
/// tags outlive the program. Pinned here: the companion round-trips those
/// contents; Recall prefers the file and falls back to the bare-voice rebuild
/// when it is gone; a pre-amendment snapshot (no path field in its JSON) still
/// loads; deleting an Asset Testing record deletes its companion file.
/// </summary>
public class AuditCompositionFileStoreTests : IDisposable
{
    private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

    private readonly string _dir;

    public AuditCompositionFileStoreTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "ZylafaunTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    /// <summary>A composition holding one annotated note and one derived
    /// tension tag — the two contents the bare-voice snapshot loses.</summary>
    private static Composition AnnotatedComposition()
    {
        var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 4);
        int voice = comp.ChannelMetadata.Values.First(c => c.IsSurface).ChannelIndex;

        var note = new ZyNote(
            startTime: 0, duration: Q, pitch: 69, velocity: 80, channel: voice,
            sourceKind: EventSourceKind.Generated)
        {
            AbsoluteStartTime = 0,
            MetricChronons = Q,
            Annotation = new NoteAnnotationRecord(
                GeneratedPitch: 69,
                GeneratedStartChronons: 0,
                GeneratedLengthChronons: (long)Q,
                Binding: NoteBindingKind.ImitationPin,
                ShapeDrawn: 1,
                WrittenAgainstGiven: 4,
                TensionAtAdmission: 3.25,
                TensionCeiling: 11.5,
                Charges: new List<NoteChargeEntry> { new("passing-tone", 0.05) }),
        };
        comp.Measures[0].GetChannelBar(voice)!.AddEvent(note, comp);

        comp.EnsureAnnotationChannel();
        comp.PlaceAnnotation(Q, new ZyHarmonicTension { Tension = 4.25 });
        return comp;
    }

    private static LastCompositionSnapshot Snapshot(string? companionPath) => new(
        ComposedAt: "2026-08-17T12:00:00.0000000-04:00",
        AgentName: "(unsaved agent)",
        Seed: 1984,
        CantusFirmusName: "Commissioned CF (seed 1984)",
        CantusFirmusCommissioned: true,
        DissonanceMethodId: "grammar-parser", IntervalTableId: "renaissance",
        TextureKeys: new List<string> { "cf-free-above-below" },
        DeployMessage: "Composed 1 free voice(s).",
        Voices: new List<RetainedVoice>
        {
            new("Cantus", new List<RetainedVoiceEvent> { new(0, (long)Q, 69) }),
        },
        CompositionFilePath: companionPath);

    [Fact]
    public void SaveThenRecall_KeepsTheAnnotationRecordAndTheTensionTag()
    {
        var store = new AuditCompositionFileStore(_dir);
        string? path = store.Save(AnnotatedComposition(), "agent · seed 1984");
        Assert.NotNull(path);
        Assert.True(File.Exists(path));

        var recalled = store.Recall(Snapshot(path), "the record's name");
        Assert.NotNull(recalled);
        Assert.Equal("the record's name", recalled!.Title);

        var note = recalled.Measures.SelectMany(m => m.GetAllEvents())
            .OfType<ZyNote>().Single(n => n.Annotation is not null);
        var r = note.Annotation!;
        Assert.Equal(NoteBindingKind.ImitationPin, r.Binding);
        Assert.Equal(4, r.WrittenAgainstGiven);
        Assert.Equal(3.25, r.TensionAtAdmission);
        Assert.Equal(11.5, r.TensionCeiling);
        var charge = Assert.Single(r.Charges);
        Assert.Equal("passing-tone", charge.RuleId);

        // The derived tension tag was written unconditionally (the companion
        // ignores the D137 preference) and comes back on the annotation channel.
        var tension = recalled.Measures.SelectMany(m => m.GetAllEvents())
            .OfType<ZyHarmonicTension>().Single();
        Assert.Equal(4.25, tension.Tension);
    }

    [Fact]
    public void Save_TakenName_AppendsASuffix_OverwritingNothing()
    {
        var store = new AuditCompositionFileStore(_dir);
        string? first = store.Save(AnnotatedComposition(), "agent · seed 1984");
        string? second = store.Save(AnnotatedComposition(), "agent · seed 1984");
        Assert.NotNull(second);
        Assert.NotEqual(first, second);
        Assert.True(File.Exists(first));
        Assert.True(File.Exists(second));
    }

    [Fact]
    public void Recall_FileGone_FallsBackToTheBareVoices()
    {
        var store = new AuditCompositionFileStore(_dir);
        var recalled = store.Recall(
            Snapshot(Path.Combine(_dir, "no-such-file.zycomp")), "fallback");

        Assert.NotNull(recalled);
        var note = recalled!.Measures.SelectMany(m => m.GetAllEvents())
            .OfType<ZyNote>().Single();
        Assert.Equal(69, note.MidiNoteNum);
        Assert.Null(note.Annotation); // the bare rebuild carries no record
    }

    [Fact]
    public void PreAmendmentSnapshotJson_WithoutThePathField_StillLoads()
    {
        // Byte-shape of every LastComposition.json and Asset Testing record
        // written before the amendment: no compositionFilePath property.
        string legacy = """
            {
              "ComposedAt": "2026-08-16T12:00:00.0000000-04:00",
              "AgentName": "(unsaved agent)",
              "Seed": 666,
              "CantusFirmusName": "Commissioned CF (seed 666)",
              "CantusFirmusCommissioned": true,
              "DissonanceMethodId": "grammar-parser",
              "IntervalTableId": "renaissance",
              "TextureKeys": ["cf-free-above-below"],
              "DeployMessage": "Composed 3 free voice(s).",
              "Voices": [
                { "Name": "Cantus", "Events": [ { "Start": 0, "Length": 490497638400, "Pitch": 62 } ] }
              ]
            }
            """;
        File.WriteAllText(Path.Combine(_dir, "LastComposition.json"), legacy);

        var loaded = new LastCompositionStore(_dir).Load();
        Assert.NotNull(loaded);
        Assert.Equal(666, loaded!.Seed);
        Assert.Null(loaded.CompositionFilePath);
    }

    [Fact]
    public void RegistryDelete_DeletesTheCompanionFile()
    {
        var fileStore = new AuditCompositionFileStore(_dir);
        string? path = fileStore.Save(AnnotatedComposition(), "agent · seed 1984");
        Assert.True(File.Exists(path));

        var registry = new AssetTestingRegistry(_dir);
        string name = registry.Add("agent · seed 1984", Snapshot(path));

        Assert.True(registry.Delete(name));
        Assert.False(File.Exists(path));
    }
}
