using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Attributes;
using Zylafaun.Models.Pitch;
using Zylafaun.Models.Sketch;
using Zylafaun.Models.Symbols;
using Zylafaun.Models.Theory;
using Zylafaun.Services;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Notation;
using Zylafaun.Services.Serialization;

namespace Zylafaun.Tests;

/// <summary>
/// Writes the check pieces of D599 and its first amendment (the styles in the Sketch and in the
/// score): one with one style, one with Palestrina and Free Chromaticism, one with Palestrina and
/// Josquin whose modes differ. No style is assigned in any of them; and the last again with Josquin
/// given to the second section and an agent of each style applied to its own. And one with the two
/// styles that Late Renaissance polyphony holds, Palestrina and Lassus (D599 second amendment),
/// Lassus given to the second section, its staves empty but for the melody. They go into the
/// folder SKETCH_STYLES_OUT names; with none named, into a temporary one, for the assertions alone.
/// </summary>
public class SketchStylesAudition
{
    private static readonly ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    private static Composition Piece(int barsInEach, string[] sections, params (string Name, ClefType Clef)[] voices)
    {
        var score = new Composition(surfaceChannelCount: 0, initialMeasureCount: barsInEach * sections.Length);
        int number = 1;
        string[] colors = { "#FF5EC8FF", "#FFFFB347", "#FF9BE564", "#FFE58AE0" };
        foreach (var (name, clef) in voices)
            score.SketchForm.ChannelInstantiations.Add(score.ChannelResources.Add(new ChannelResource
                { Name = name, ClefType = clef, MidiChannel = number, DisplayColor = colors[number++ - 1] }).Id);
        score.SyncSurfaceChannelsToInstantiations();
        for (int i = 0; i < sections.Length; i++)
        {
            var section = new FormSection { Label = sections[i] };
            score.SketchForm.Members.Add(section);
            for (int bar = 0; bar < barsInEach; bar++) score.Measures[i * barsInEach + bar].SketchLeafId = section.Id;
        }
        return score;
    }

    /// <summary>One of the composition's styles, as Composition Initialization defines it.</summary>
    private static void Define(Composition score, int id, string style, Syntax kind, double weight, string? mode = null)
    {
        var record = score.Idioms[id];
        record.Name = style;
        record.StyleName = style;
        record.Idiom = IdiomDefaults.Create((kind == Syntax.DiatonicModalTempered ? new[] { 0, 2, 4, 5, 7, 9, 11 } : Enumerable.Range(0, 12)).ToImmutableArray(),
            IdiomOrigin.Unknown(), kind);
        record.Weight = weight;
        record.CreatedAt = new DateTime(2026, 12, 23, 10, id, 0);
        if (mode != null)
            record.Attributes.TryAdd(new ZyAttribute { Name = "Mode", PrimarySymbol = ZySymbol.Mode, ValueType = "Symbol", Value = mode });
        score.Idioms.RecalculateOrders();
    }

    private static int Staff(Composition score, int voice) => score.GetSurfaceChannelsByScoreOrder().ElementAt(voice).ChannelIndex;

    /// <summary>Notes from the first bar on: (length in crotchets, MIDI pitch).</summary>
    private static void Put(Composition score, int voice, params (int Length, int Pitch)[] notes)
    {
        long crotchet = (long)(W / 4), at = 0;
        var events = notes.Select(n => { var e = new VoiceEvent(at, n.Length * crotchet, n.Pitch); at += n.Length * crotchet; return e; }).ToList();
        PieceAssembler.ReplaceRange(score, Staff(score, voice), events, 0UL, (ulong)score.Measures.Count * W);
    }

    private static Composition Save(Composition score, string folder, string name)
    {
        score.Title = name;
        if (score.Definition is { } definition) score.RestoreDefinition(definition with { Title = name });
        string path = Path.Combine(folder, name + ".zycomp");
        CompositionFileService.Save(score, path, storeDerivedAnnotations: true, storeGenerativeTree: true);
        return CompositionFileService.Load(path).Composition;
    }

    private static (int, int)[] Wholes(params int[] pitches) => pitches.Select(p => (4, p)).ToArray();

    [Fact]
    public void Write()
    {
        string? asked = Environment.GetEnvironmentVariable("SKETCH_STYLES_OUT");
        string folder = string.IsNullOrEmpty(asked)
            ? Path.Combine(Path.GetTempPath(), "ZylafaunStyles_" + Guid.NewGuid().ToString("N")) : asked;
        Directory.CreateDirectory(folder);
        try { WriteInto(folder); }
        finally { if (string.IsNullOrEmpty(asked)) Directory.Delete(folder, recursive: true); }
    }

    private static CounterpointStyleAgentDefinition Agent(string style, int year) => CounterpointStyleAgentDefinition.CreateNew("Agent in the style " + style,
        new List<TextureUnitEntry> { new("cf-free-above-below", 1.0, FreeVoicesAbove: 2, FreeVoicesBelow: 1) })
        with
        {
            RealizationManner = "StyleApproximation",
            DissonanceMethodId = StyleSettingsPresets.For(style, year)!.DissonanceMethodId,
            StyleLabel = style,
            StyleYear = year,
            UsesStylePresets = true,
            PlanSettings = CounterpointPlanSettings.Values.PracticeDefault with { WritingTechnique = WritingTechnique.ByLengthPitchTogether },
        };

    /// <summary>The steps of the check list on the second piece, one after the other: what each
    /// block of the Sketch says after them.</summary>
    private static void WalkThrough(Composition score)
    {
        var form = score.SketchForm;
        void InTheSketch(Action edit)
        {
            var stood = SketchStyleMirror.Take(score);
            edit();
            SketchStyleMirror.ToScore(score, stood);
        }
        void Blocks(params string[] names)
        {
            SketchStyleMirror.FromScore(score);
            var shown = ScoreStyles.Shown(score, form);
            Assert.Equal(names, form.Members.Select(m => shown.Members[m].Name).ToArray());
        }
        BarSignatureEdit Free(bool all, ulong offset) => new(null, false, null, null) { StyleId = 1, StyleAllStaves = all, StyleOffset = offset };

        Blocks("Palestrina", "Palestrina", "Palestrina");
        InTheSketch(() => SketchStyles.Set(form, form.Members[1], 1, score.Idioms));
        Blocks("Palestrina", "Free Chromaticism", "Palestrina");
        BarSignatureEditor.Apply(score, Staff(score, 0), 10, Free(all: false, W / 2));
        Blocks("Palestrina", "Free Chromaticism", "Palestrina");
        BarSignatureEditor.Apply(score, Staff(score, 1), 9, Free(all: true, 0));
        Blocks("Palestrina", "Free Chromaticism", "Free Chromaticism");
        // The one change left stands at measure 5: with it goes the style to the end of the piece.
        var change = ScoreStyles.ChangesOn(score, Staff(score, 0)).Single();
        Assert.Equal(4 * W, change.AbsoluteStartTime);
        Assert.Equal(3, StyleChanges.Together(score, change).Count);
        StyleChanges.Delete(score, change, null);
        Blocks("Palestrina", "Palestrina", "Palestrina");
        int bass = score.ChannelResources.Resources.Single(r => r.Name == "Bass").Id;
        InTheSketch(() => SketchStyles.SetVoice(form, form.Members[0], bass, 1, score.Idioms));
        Blocks("Palestrina + Free Chromaticism", "Palestrina", "Palestrina");
        UndoRedoManager.Instance.Clear();
    }

    private static void WriteInto(string folder)
    {
        var three = new[] { ("Soprano", ClefType.TrebleG), ("Alto", ClefType.TrebleG), ("Bass", ClefType.BassF) };
        string StyleOf(Composition score, int voice, ulong bar) =>
            ScoreStyles.NameOf(ScoreStyles.InForce(score, Staff(score, voice), (bar - 1) * W)!, score.Idioms);

        var one = Piece(4, new[] { "Opening", "Close" }, three);
        Define(one, 0, "Palestrina", Syntax.DiatonicModalTempered, 0.8);
        Put(one, 0, Wholes(74, 76, 77, 76, 74, 72, 71, 72));
        Put(one, 1, Wholes(65, 67, 69, 67, 65, 64, 62, 64));
        Put(one, 2, Wholes(50, 48, 53, 48, 50, 45, 43, 48));
        one = Save(one, folder, "01 One style");
        Assert.Equal("Palestrina", StyleOf(one, 2, 8));

        var two = Piece(4, new[] { "Opening", "Middle", "Close" }, three);
        Define(two, 0, "Palestrina", Syntax.DiatonicModalTempered, 0.8);
        Define(two, 1, "Free Chromaticism", Syntax.Chromaticism, 0.5);
        // Measure 10 has two notes in the soprano, for a style that begins before the second.
        Put(two, 0, Wholes(74, 76, 77, 76, 74, 72, 71, 72, 74).Concat(new[] { (2, 76), (2, 72), (4, 74), (4, 74) }).ToArray());
        Put(two, 1, Wholes(65, 67, 69, 67, 65, 64, 62, 64, 65, 67, 65, 65));
        Put(two, 2, Wholes(50, 48, 53, 48, 50, 45, 43, 48, 50, 48, 45, 50));
        two = Save(two, folder, "02 Palestrina and Free Chromaticism");
        for (int voice = 0; voice < 3; voice++)
        {
            Assert.Equal("Palestrina", StyleOf(two, voice, 5));
            Assert.Equal(PitchRegime.Modal, PitchContextResolver.Resolve(two, Staff(two, voice), 4 * W, out _)!.Regime);
        }

        WalkThrough(two);

        var modes = Save(TwoSections("Josquin", "Phrygian"), folder, "03 Palestrina and Josquin");
        string? Mode(int section) => CounterpointModeReader.ModeOver(modes, new ChrononSpan((ulong)section * 6 * W, 6 * W), out _,
            new[] { Staff(modes, 0), Staff(modes, 1), Staff(modes, 3) })?.LaneName;
        Assert.Equal("D Dorian (authentic)", Mode(0));
        Assert.Equal("D Dorian (authentic)", Mode(1));
        var stood = SketchStyleMirror.Take(modes);
        SketchStyles.Set(modes.SketchForm, modes.SketchForm.Members[1], 1, modes.Idioms);
        Assert.Equal(4, SketchStyleMirror.ToScore(modes, stood));
        Assert.Equal("D Dorian (authentic)", Mode(0));
        Assert.Equal("E Phrygian (authentic)", Mode(1));

        // An agent over each section: refused where the section is in the other's style; in its
        // own, in the mode of that style, its key signature opening where the style begins. The
        // second section first: the key signature
        // written at measure 1 carries on into measure 7 when none stands there, and there
        // disagrees with the style's mode (D592).
        ApplyEachToItsOwn(modes, Agent(StyleSettingsPresets.LateRenaissancePolyphony, 1570), Agent(StyleSettingsPresets.Josquin, 1500), "Josquin");
        string? KeyAt(ulong bar) => (modes.ChannelKeySignatureAt(Staff(modes, 0), (bar - 1) * W) as ZyKeySignature)?.Signature is LetteredModeSignature mode
            ? mode.LaneName : null;
        Assert.Equal("D Dorian", KeyAt(1)![..8]);
        Assert.Equal("D Dorian", KeyAt(6)![..8]);
        Assert.Equal("E Phrygian", KeyAt(7)![..10]);
        modes = Save(modes, folder, "04 An agent of each style applied");
        Assert.Equal("Palestrina", StyleOf(modes, 0, 6));
        Assert.Equal("Josquin", StyleOf(modes, 0, 7));

        // Palestrina and Lassus are two styles, though both stand under Late Renaissance polyphony,
        // under whose name his Palestrina agents are saved. The piece is saved before the agents write.
        var masters = TwoSections(StyleSettingsPresets.Lassus, "Phrygian");
        stood = SketchStyleMirror.Take(masters);
        SketchStyles.Set(masters.SketchForm, masters.SketchForm.Members[1], 1, masters.Idioms);
        SketchStyleMirror.ToScore(masters, stood);
        masters = Save(masters, folder, "05 Palestrina and Lassus");
        Assert.Equal("Palestrina", StyleOf(masters, 0, 6));
        Assert.Equal("Lassus", StyleOf(masters, 0, 7));
        ApplyEachToItsOwn(masters, Agent(StyleSettingsPresets.LateRenaissancePolyphony, 1570), Agent(StyleSettingsPresets.Lassus, 1570), "Lassus");
    }

    /// <summary>Two sections over one melody, in two modal styles, D Dorian and E Phrygian by their
    /// modes; the second style is defined and stands nowhere yet.</summary>
    private static Composition TwoSections(string second, string mode)
    {
        var score = Piece(6, new[] { "First section", "Second section" },
            ("Empty staff 1", ClefType.TrebleG), ("Empty staff 2", ClefType.TrebleG), ("Melody", ClefType.TrebleG), ("Empty staff 3", ClefType.BassF));
        Define(score, 0, "Palestrina", Syntax.DiatonicModalTempered, 0.8, "Dorian");
        Define(score, 1, second, Syntax.DiatonicModalTempered, 0.5, mode);
        Put(score, 2, (4, 62), (2, 65), (2, 67), (4, 69), (2, 67), (2, 65), (4, 64), (4, 62),
            (4, 64), (2, 67), (2, 69), (4, 72), (2, 71), (2, 69), (4, 65), (4, 64));
        return score;
    }

    /// <summary>Each agent over each section, its voices on the three empty staves: refused where the
    /// section is in the other's style, writing in its own, the second section first.</summary>
    private static void ApplyEachToItsOwn(Composition score, CounterpointStyleAgentDefinition first, CounterpointStyleAgentDefinition second, string secondStyle)
    {
        var agents = new[] { first, second };
        CounterpointAgentApplication.Outcome Apply(int section, CounterpointStyleAgentDefinition agent, long seed)
        {
            var span = new ChrononSpan((ulong)section * 6 * W, 6 * W);
            var voices = CounterpointAgentApplication.GeneratedVoicesOf(agent);
            var staves = CounterpointAgentApplication.DefaultStaves(voices, CounterpointAgentApplication.StavesOf(score, span));
            return CounterpointAgentApplication.Apply(score, span, agent, seed, melodyChannel: Staff(score, 2),
                timeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(60), _ => false), captureAnnotations: false,
                voiceStaves: voices.Select((v, i) => new CounterpointAgentApplication.VoiceStaff(v, staves[i]!.Value)).ToList());
        }
        for (int section = 1; section >= 0; section--)
        {
            var refused = Apply(section, agents[1 - section], 1);
            Assert.False(refused.Success);
            Assert.Contains($"This agent's style is {(section == 0 ? secondStyle : "Palestrina")}.", refused.Message);
            Assert.Contains($"The span's style is {(section == 0 ? "Palestrina" : secondStyle)}.", refused.Message);

            CounterpointAgentApplication.Outcome? outcome = null;
            for (long seed = 1; seed <= 40 && outcome?.Success != true; seed++) outcome = Apply(section, agents[section], seed);
            Assert.True(outcome!.Success, outcome.Message);
            Assert.Equal(section == 0 ? "D Dorian (authentic)" : "E Phrygian (authentic)", outcome.Mode!.LaneName);
        }
    }
}
