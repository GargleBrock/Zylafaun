using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Serialization;
using Zylafaun.Services.Styles;
using Zylafaun.Views.Controls.StyleTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// The style Drone (contended) (ruling C211): the chant over the mode's final and nothing else,
/// placed before Early organum and marked as contended in its name.
/// </summary>
public class DroneStyleTests
{
    private const string Continuous = "cf-drone", Intermittent = "cf-intermittent-drone", FreeVoices = "cf-free-above-below";

    private static VoiceEvent Note(long start, long length, int pitch) => new(start, length, pitch);

    // ── the writer ──────────────────────────────────────────────────────────

    private static readonly VoiceEvent[] Chant = { Note(10, 5, 62), Note(15, 5, 64), Note(30, 10, 62) };

    [Fact]
    public void Held_LeavesTheDroneAsItIs()
    {
        var held = new[] { Note(0, 40, 50) };
        Assert.Same(held, DroneWriter.Sung(held, Chant, DroneSounding.Held));
    }

    [Fact]
    public void Reiterated_SingsTheDroneWithEveryNoteOfTheChant_AndIsSilentWhereTheChantIs() =>
        Assert.Equal(new[] { Note(10, 5, 50), Note(15, 5, 50), Note(30, 10, 50) },
            DroneWriter.Sung(new[] { Note(10, 30, 50) }, Chant, DroneSounding.Reiterated));

    [Fact]
    public void Breathing_IsOneLongNoteForEachStretchOfTheChant_AndIsSilentWhileTheChantBreathes()
    {
        // Three crotchets with a quaver's rest after the second (no breath), then a crotchet's rest (a breath), then one.
        long crotchet = (long)(ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4), start = 2 * crotchet;
        var chant = new[]
        {
            Note(start, crotchet, 62), Note(start + crotchet, crotchet / 2, 64), Note(start + 2 * crotchet, crotchet, 65),
            Note(start + 4 * crotchet, crotchet, 62),
        };
        Assert.Equal(new[] { Note(0, start, 50), Note(start, 3 * crotchet, 50), Note(start + 4 * crotchet, crotchet, 50) },
            DroneWriter.Sung(new[] { Note(0, start + 6 * crotchet, 50) }, chant, DroneSounding.Breathing));
    }

    [Fact]
    public void Reiterated_KeepsTheTimeBeforeTheChantAsOneNote() =>
        Assert.Equal(new[] { Note(0, 10, 50), Note(10, 5, 50), Note(15, 5, 50) },
            DroneWriter.Sung(new[] { Note(0, 25, 50) }, Chant, DroneSounding.Reiterated));

    [Fact]
    public void Reiterated_StaysInsideEachHeldNote() =>
        Assert.Equal(new[] { Note(12, 3, 50), Note(15, 3, 50), Note(35, 1, 50) },
            DroneWriter.Sung(new[] { Note(12, 6, 50), Note(35, 1, 50) }, Chant, DroneSounding.Reiterated));

    // ── its place and its mark ──────────────────────────────────────────────

    [Fact]
    public void TheStyle_StandsBeforeEarlyOrganum_AndItsNameSaysItIsContended()
    {
        Assert.Contains("contended", StyleSettingsPresets.Drone);
        var names = DiatonicModalityStyleCatalog.All.Select(s => s.Label).ToList();
        Assert.Equal(names.IndexOf(StyleSettingsPresets.EarlyOrganum) - 1, names.IndexOf(StyleSettingsPresets.Drone));
        var span = DiatonicModalityStyleCatalog.All.Single(s => s.Label == StyleSettingsPresets.Drone);
        var organum = DiatonicModalityStyleCatalog.All.Single(s => s.Label == StyleSettingsPresets.EarlyOrganum);
        Assert.True(span.StartYear < organum.StartYear && span.EndYear < organum.EndYear);
        Assert.Equal(StyleSettingsPresets.Drone, StyleTextureApplicability.OwnStyleLabel(Continuous));
        Assert.Equal(StyleSettingsPresets.Drone, StyleTextureApplicability.OwnStyleLabel(Intermittent));
        Assert.Null(StyleTextureApplicability.OwnStyleLabel("organum-a-drone"));
    }

    // ── on the app's own path ───────────────────────────────────────────────

    private static readonly PolyphonyModeSignature Dorian = new(1, 0, PolyphonyMode.Dorian, ModeAmbitus.Authentic);

    private static CounterpointStyleAgentDefinition Agent(string texture, string? style = null)
    {
        style ??= StyleSettingsPresets.Drone;
        return CounterpointStyleAgentDefinition.CreateNew("Drone test agent",
            new List<TextureUnitEntry> { texture == FreeVoices ? new(texture, 1.0, FreeVoicesAbove: 1, FreeVoicesBelow: 2) : new(texture, 1.0) })
        with
        {
            StyleLabel = style,
            StyleYear = 850,
            UsesStylePresets = true,
            RealizationManner = "StyleApproximation",
            DissonanceMethodId = StyleSettingsPresets.For(style)!.DissonanceMethodId,
            IntervalTableId = StyleSettingsPresets.For(style)!.IntervalTableId,
            PlanSettings = CounterpointPlanSettings.Values.NewAgentStart, // as the Studio starts a new agent
        };
    }

    private static CounterpointAgentDeployment.DeploymentResult Compose(CounterpointStyleAgentDefinition agent, long seed, MelodyAsset? given = null)
    {
        var before = CounterpointPlanSettings.Current;
        try
        {
            return CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), new CounterpointRequest(
                agent, seed, Mode: Dorian, GivenMelody: given, Commissioner: new GregorianCantusFirmusCommissioner()));
        }
        finally { CounterpointPlanSettings.Current = before; }
    }

    private static T With<T>(DroneSounding sounding, Func<T> make)
    {
        try
        {
            Assert.Null(StyleLibrary.Current.Change(StyleSettingsPresets.Drone, "DroneProfile/Sounding", sounding.ToString()));
            return make();
        }
        finally { StyleLibrary.Current.RestoreDefaults(StyleSettingsPresets.Drone); }
    }

    [Theory]
    [InlineData(Continuous)]
    [InlineData(FreeVoices)] // the counts and the texture's voices are not read: the style is a chant and its drone
    public void AHeldDrone_IsOneLongFinal_UnderTheWholeChant(string texture)
    {
        if (StoreCfTestSource.FirstWellFormedMetricCf() is null) return;
        var result = Compose(Agent(texture), 1);
        Assert.True(result.Success, result.Message);
        Assert.Contains("the chant over a held drone", result.Message);
        var drone = result.Piece!.Voices.Single();
        Assert.Equal("Drone", drone.Name);
        var note = drone.Events.Single();
        var chant = result.Piece.CantusFirmus.OrderBy(n => n.StartChronons).ToList();
        Assert.Equal(50, note.Pitch); // D, the final, an octave below the chant's own
        Assert.Equal(0, note.StartChronons);
        Assert.True(note.LengthChronons >= chant[^1].StartChronons + chant[^1].LengthChronons);
        Assert.Equal(2, chant[^1].Pitch % 12);
        Assert.Empty(drone.Violations);
    }

    [Fact]
    public void TheChant_IsTheOneTheSeedGivesWithoutTheDrone()
    {
        if (StoreCfTestSource.FirstWellFormedMetricCf() is null) return;
        // Note for note; only the names of its cadences differ (C50 eleventh amendment).
        static IEnumerable<VoiceEvent> NotesOf(CounterpointAgentDeployment.DeploymentResult result) =>
            result.Piece!.CantusFirmus.Select(n => n with { Annotation = null });
        Assert.Equal(NotesOf(Compose(Agent(FreeVoices, StyleSettingsPresets.EarlyOrganum), 1)), NotesOf(Compose(Agent(Continuous), 1)));
    }

    [Fact]
    public void EveryBreathOfTheChant_HasItsSquare_NamedClausula()
    {
        if (StoreCfTestSource.FirstWellFormedMetricCf() is null) return;
        var result = Compose(Agent(Continuous), 1);
        var parts = EarlyOrganumWriter.Parts(result.Piece!.CantusFirmus.OrderBy(n => n.StartChronons).ToList());
        var squares = Zylafaun.Services.Generators.Counterpoint.NoteRoles.CompositionCadences.Read(result.Assembled!.Composition);
        Assert.Equal(parts.Select(p => (ulong)p[^1].StartChronons), squares.Select(s => s.Arrival));
        Assert.All(squares, s => Assert.Equal(NoteCadenceKind.Clausula, s.Cadence.Kind));
        Assert.True(squares[^1].Cadence is { EndsThePiece: true, GoalAboveFinal: 0 });
    }

    [Fact]
    public void AReiteratedDrone_IsSungWithEveryNoteOfTheChant()
    {
        if (StoreCfTestSource.FirstWellFormedMetricCf() is null) return;
        var result = With(DroneSounding.Reiterated, () => Compose(Agent(Continuous), 1));
        Assert.True(result.Success, result.Message);
        Assert.Contains("the chant over a reiterated drone", result.Message);
        Assert.Equal(result.Piece!.CantusFirmus.OrderBy(n => n.StartChronons).Select(n => Note(n.StartChronons, n.LengthChronons, 50)),
            result.Piece.Voices.Single().Events);
    }

    [Fact]
    public void ABreathingDrone_IsOneLongNoteForEachBreathOfTheChant()
    {
        if (StoreCfTestSource.FirstWellFormedMetricCf() is null) return;
        var result = With(DroneSounding.Breathing, () => Compose(Agent(Continuous), 1));
        Assert.True(result.Success, result.Message);
        Assert.Contains("the chant over a breathing drone", result.Message);
        var parts = EarlyOrganumWriter.Parts(result.Piece!.CantusFirmus.OrderBy(n => n.StartChronons).ToList());
        Assert.True(parts.Count > 1);
        Assert.Equal(parts.Select(p => Note(p[0].StartChronons, p[^1].StartChronons + p[^1].LengthChronons - p[0].StartChronons, 50)),
            result.Piece.Voices.Single().Events);
    }

    [Theory]
    [InlineData(DroneSounding.Held)]
    [InlineData(DroneSounding.Breathing)]
    [InlineData(DroneSounding.Reiterated)]
    public void AnIntermittentDrone_StopsAndBeginsAgainOnTheFinal(DroneSounding sounding)
    {
        if (StoreCfTestSource.FirstWellFormedMetricCf() is null) return;
        var result = With(sounding, () => Compose(Agent(Intermittent), 1));
        Assert.True(result.Success, result.Message);
        var drone = result.Piece!.Voices.Single().Events.OrderBy(n => n.StartChronons).ToList();
        Assert.All(drone, n => Assert.Equal(50, n.Pitch));
        var chant = result.Piece.CantusFirmus;
        Assert.Contains(chant, n => drone.All(d => d.StartChronons + d.LengthChronons <= n.StartChronons || d.StartChronons >= n.StartChronons + n.LengthChronons));
        Assert.Contains(chant, n => drone.Any(d => d.StartChronons <= n.StartChronons && d.StartChronons + d.LengthChronons > n.StartChronons));
    }

    [Theory]
    [InlineData(Continuous)]
    [InlineData(Intermittent)]
    public void OverAScoresSpan_TheMelodyIsTheChant_WhateverTechniqueAndSoggettoSourceTheAgentHas(string texture)
    {
        ulong bar = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        var score = CounterpointAgentApplicationTests.Score(24);
        CounterpointAgentApplicationTests.NameTheMode(score, "Dorian", 62);
        score.Idioms[0].StyleName = StyleSettingsPresets.Drone;
        int melody = CounterpointAgentApplicationTests.Ch(score, 0);
        CounterpointAgentApplicationTests.PutWholeNotes(score, melody, 1, 62, 65, 67, 67, 67, 67, 67, 69, 65, 64, 62);
        CounterpointAgentApplicationTests.PutWholeNotes(score, melody, 13, 67, 71, 72, 72, 72, 72, 72, 74, 71, 69, 67);
        foreach (var technique in Enum.GetValues<WritingTechnique>())
            foreach (var source in Enum.GetValues<SoggettoSourceApproach>())
            {
                var agent = Agent(texture) with
                {
                    PlanSettings = CounterpointPlanSettings.Values.PracticeDefault with { WritingTechnique = technique, SoggettoSource = source },
                };
                var before = CounterpointPlanSettings.Current;
                try
                {
                    var prepared = CounterpointAgentApplication.Prepare(score, new ChrononSpan(0, 23 * bar), agent, seed: 1);
                    Assert.True(prepared.Request is not null, prepared.Message);
                    var result = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), prepared.Request!);
                    Assert.True(result.Success, result.Message);
                    Assert.All(result.Piece!.Voices.Single().Events, n => Assert.Equal(50, n.Pitch));
                }
                finally { CounterpointPlanSettings.Current = before; }
            }
    }

    // ── in the Counterpoint Agent Studio ────────────────────────────────────

    [Theory]
    [InlineData(Continuous)]
    [InlineData(Intermittent)]
    public void PlacingAChantOverADrone_ShowsTheDroneStyle(string texture) => TestApplication.RunOnApplicationThread(() =>
    {
        var studio = new Zylafaun.Views.ContrapuntalStylesWindow { Left = -4000, Top = -4000, ShowActivated = false, ShowInTaskbar = false };
        studio.Show();
        try
        {
            Pump();
            ((Zylafaun.Views.Controls.ContrapuntalStyleSelector.ContrapuntalTexturePanel)studio.TextureBar.DrawerContent).LoadTextureSection(new List<TextureUnitEntry> { new(texture, 1.0) });
            Pump();
            studio.IdiomBar.IsOpen = true;
            studio.BaseIdiomCombo.SelectedItem = "Diatonic Modality";
            Pump();
            Assert.Equal(825, studio.StyleTimeline.CurrentYear);
            Assert.Equal(StyleSettingsPresets.Drone, studio.StyleLabel);
            Assert.Equal(StyleSettingsPresets.Drone, studio.StyleShown);
            // The drawer holds the style as shipped: no change of the user's, though the style has no rule weights.
            var drawer = Assert.IsType<Zylafaun.Views.Controls.ContrapuntalStyleSelector.StyleRefinementPanel>(studio.ConfigureStyleBar.DrawerContent);
            Assert.Empty(drawer.DeviationsFrom(StyleSettingsPresets.For(StyleSettingsPresets.Drone)!.RuleWeightSettings));
        }
        finally { studio.Close(); }
    });

    private static void Pump()
    {
        for (int i = 0; i < 6; i++)
        {
            var frame = new System.Windows.Threading.DispatcherFrame();
            System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(
                System.Windows.Threading.DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
            System.Windows.Threading.Dispatcher.PushFrame(frame);
        }
    }

    /// <summary>By hand (DRONE_SCORES a folder): the pieces for his listening.</summary>
    [Fact]
    public void ListeningPieces()
    {
        string folder = Environment.GetEnvironmentVariable("DRONE_SCORES") ?? "";
        if (folder.Length == 0) return;
        Directory.CreateDirectory(folder);
        void Save(string title, CounterpointAgentDeployment.DeploymentResult result)
        {
            Assert.True(result.Success, result.Message);
            var score = result.Assembled!.Composition;
            score.GenerativeTree = result.Piece!.StructureTree;
            score.Title = title;
            if (score.Definition is { } definition) score.RestoreDefinition(definition with { Title = title });
            CompositionFileService.Save(score, Path.Combine(folder, title + ".zycomp"), storeDerivedAnnotations: true, storeGenerativeTree: true);
        }
        Save("299 the chant of 297 over a held drone", Compose(Agent(Continuous), 1));
        Save("300 the chant of 297, the drone breathes with the chant", With(DroneSounding.Breathing, () => Compose(Agent(Continuous), 1)));
        Save("301 the chant of 297, the drone sung again with every note", With(DroneSounding.Reiterated, () => Compose(Agent(Continuous), 1)));
        // The texture's own settings: silent for one stretch after every two, sounding at the end.
        var stops = Agent(Intermittent);
        stops = stops with
        {
            TextureSection = new List<TextureUnitEntry>
            {
                stops.TextureSection[0] with
                {
                    DroneSegmentBreakLevel = TextureUnitEntry.BreakLevelPhraseMedial, DroneSegmentBreakCount = 2,
                    DroneSoloBreakLevel = TextureUnitEntry.BreakLevelPhraseMedial, DroneSoloBreakCount = 1,
                    DroneEndWithDrone = true,
                },
            },
        };
        Save("302 the chant of 297, the drone stops and begins again", Compose(stops, 1));
    }
}
