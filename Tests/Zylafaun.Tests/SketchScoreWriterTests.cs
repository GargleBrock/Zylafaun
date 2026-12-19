using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Curves;
using Zylafaun.Models.Sketch;
using Zylafaun.Services;
using Zylafaun.Services.Editing;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D494 step 3: the Sketch's Write to the Score — the sketch's time signatures, keys and
    /// initial tempos reach the score by the command alone; bars holding music ask Erase, Push or
    /// Re-bar. Since D74 second amendment (2026-11-22) the sketch holds no lengths in bars. Since
    /// D544 (2026-11-23) every leaf holds its own bars, and a section's own settings are written at
    /// its first bar; since D544 second amendment (2026-11-24) Create Score adds no bar and takes
    /// none away.
    /// </summary>
    public class SketchScoreWriterTests
    {
        private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        private static SketchTimeSignature Time(int beats, int unit) => new() { BeatsPerMeasure = beats, BeatUnit = unit };

        private static SketchKeySignature GMajor() => new() { TonicLetter = 4, Mode = "Major" };

        /// <summary>Exposition (A in 3/4, B) and a Coda in G major at 96; the composition in 4/4.</summary>
        private static FormDefinition Sonata()
        {
            var a = new FormSection { Label = "A", TimeSignature = Time(3, 4) };
            var b = new FormSection { Label = "B" };
            var exposition = new FormDivision { Label = "Exposition", Sections = { a, b } };
            var coda = new FormSection { Label = "Coda", KeySignature = GMajor(), InitialTempo = SketchTempo.Of(96) };
            return new FormDefinition { Members = { exposition, coda }, TimeSignature = Time(4, 4) };
        }

        private static string Name(FormTimelineMember m) => m switch
        {
            FormSection s => s.Label,
            FormDivision d => d.Label,
            _ => "?",
        };

        private static MeterRewriteRequest? NeverAsked(SketchScoreStretch s, int f, int l, ZyMeter m)
        {
            Assert.Fail($"Asked about {s.Name}, bars {f} to {l}, though they hold no music.");
            return null;
        }

        private static (int Beats, int Unit) Sig(Measure m)
        {
            var t = m.Meter?.Signature ?? new TimeSignature(4, 4);
            return (t.BeatsPerMeasure, t.BeatUnit);
        }

        [Fact]
        public void Rests_fill_only_the_voices_empty_bars_and_one_undo_takes_them_back()
        {
            // D494 third amendment: a composition of 3 bars, two voices; the first voice holds a
            // note in bar 2.
            var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 3);
            var bar2 = comp.Measures[1].GetChannelBar(1)!;
            bar2.AddEvent(new ZyNote(0UL, Q, 60, channel: 1), comp);

            var plan = SketchScoreWriter.Plan(comp, comp.SketchForm, 120, Name);
            Assert.True(SketchScoreWriter.HasEmptyVoiceBars(comp));

            UndoRedoManager.Instance.Clear();
            var result = SketchScoreWriter.Write(comp, comp.SketchForm, plan, NeverAsked, fillEmptyBarsWithRests: true);
            Assert.True(result.Changed);
            Assert.Equal(3, comp.Measures.Count);
            Assert.Contains("5 empty bars filled with rests", result.Summary);

            foreach (var m in comp.Measures)
            {
                foreach (int ch in new[] { 1, 2 })
                {
                    var events = m.GetChannelBar(ch)!.Events;
                    if (ch == 1 && m.MeasureNumber == 2)
                    {
                        // The bar holding a note is left as it was: the note, then artifact.
                        Assert.Contains(events, e => e is ZyNote);
                        Assert.DoesNotContain(events, e => e is ZyRest);
                        continue;
                    }
                    var rest = Assert.IsType<ZyRest>(Assert.Single(events));
                    Assert.Equal(0UL, rest.StartTime);
                    Assert.Equal(m.Duration, rest.MetricChronons);
                }
                // Never a deep channel.
                if (m.GetChannelBar(0) is { } deep) Assert.DoesNotContain(deep.Events, e => e is ZyRest);
            }
            Assert.False(SketchScoreWriter.HasEmptyVoiceBars(comp));

            // The fill is part of the one write: one undo takes it all back.
            UndoRedoManager.Instance.Undo();
            Assert.Equal(3, comp.Measures.Count);
            Assert.DoesNotContain(comp.Measures[0].GetChannelBar(2)!.Events, e => e is ZyRest);
        }

        [Fact]
        public void Artifacts_chosen_leave_the_empty_bars_as_they_are()
        {
            var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 2);
            var plan = SketchScoreWriter.Plan(comp, comp.SketchForm, 120, Name);
            Assert.True(SketchScoreWriter.HasEmptyVoiceBars(comp));
            var result = SketchScoreWriter.Write(comp, comp.SketchForm, plan, NeverAsked, fillEmptyBarsWithRests: false);
            Assert.False(result.Changed);
            Assert.All(comp.Measures, m => Assert.All(m.GetChannelBar(1)!.Events, e => Assert.IsType<ZyArtifact>(e)));

            // With no voice at all, the question is never put.
            var bare = new Composition(surfaceChannelCount: 0, initialMeasureCount: 2);
            Assert.False(SketchScoreWriter.HasEmptyVoiceBars(bare));
        }

        [Fact]
        public void The_plan_writes_each_sections_own_settings_at_its_first_bar()
        {
            // D544: each leaf holds its bars; A (3/4), B and the Coda (G major, 96) one each.
            // D544 second amendment: the plan adds no bar, the Coda ends at the score's last bar.
            var form = Sonata();
            var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
            SketchLeafBars.Apply(c, form);
            Assert.Equal(3, c.Measures.Count);

            var plan = SketchScoreWriter.Plan(c, form, 120, Name);

            Assert.Empty(plan.NotReached);
            Assert.Equal(3, plan.Stretches.Count);
            var (a, b, coda) = (plan.Stretches[0], plan.Stretches[1], plan.Stretches[2]);
            Assert.Equal(("A", 1, 1, "3/4"), (a.Name, a.First, a.Last, a.Time!.Numbers));
            Assert.Null(a.Key);         // nothing sets one: the score keeps its own
            Assert.Equal(("The composition", 2, 2, "4/4"), (b.Name, b.First, b.Last, b.Time!.Numbers));
            Assert.Equal(("Coda", 3, 3, "4/4"), (coda.Name, coda.First, coda.Last, coda.Time!.Numbers));
            Assert.Equal("G major", coda.Key!.Name);
            Assert.Equal(96, coda.Tempo!.CrotchetsPerMinute);
        }

        [Fact]
        public void After_a_section_with_a_key_of_its_own_the_next_goes_back_to_the_key_in_force()
        {
            // B in G major at 96; A and C set nothing: C goes back to C major and the composition's tempo.
            var (a, b, d) = (new FormSection { Label = "A" },
                             new FormSection { Label = "B", KeySignature = GMajor(), InitialTempo = SketchTempo.Of(96) },
                             new FormSection { Label = "C" });
            var form = new FormDefinition { Members = { a, b, d } };
            var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
            SketchLeafBars.Apply(c, form);
            int tempoBefore = c.Tempo;

            var plan = SketchScoreWriter.Plan(c, form, tempoBefore, Name);
            Assert.Null(plan.Stretches[0].Key);                     // before B: the score keeps its own
            Assert.Equal("C major", plan.Stretches[2].Key!.Name);
            Assert.Equal(tempoBefore, plan.Stretches[2].Tempo!.CrotchetsPerMinute);

            SketchScoreWriter.Write(c, form, plan, NeverAsked);
            Assert.Empty(c.Measures[0].GetChannelBar(1)!.Events.OfType<ZyKeySignature>());
            Assert.Equal(new KeySignature(4, 0, "Major"),
                Assert.Single(c.Measures[1].GetChannelBar(1)!.Events.OfType<ZyKeySignature>()).Key);
            Assert.Equal(new KeySignature(0, 0, "Major"),
                Assert.Single(c.Measures[2].GetChannelBar(1)!.Events.OfType<ZyKeySignature>()).Key);
            Assert.Equal(96, c.GetTempoAtPosition(StartPositionEx.Create(2, 2, 0, 1)), 0);
            Assert.Equal(tempoBefore, c.GetTempoAtPosition(StartPositionEx.Create(3, 2, 0, 1)), 0);
        }

        [Fact]
        public void Leaves_under_the_same_settings_are_one_stretch()
        {
            // Four sections setting nothing: one stretch for the composition, bar 1 to the end.
            var form = new FormDefinition { TimeSignature = Time(3, 4) };
            for (int i = 0; i < 4; i++) form.Members.Add(new FormSection { Label = $"S{i + 1}" });
            var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
            SketchLeafBars.Apply(c, form);

            var only = Assert.Single(SketchScoreWriter.Plan(c, form, 120, Name).Stretches);
            Assert.Equal(("The composition", 1, 4), (only.Name, only.First, only.Last));
        }

        [Fact]
        public void A_sections_own_time_key_and_tempo_are_written_at_its_first_bar()
        {
            var form = Sonata();
            var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
            SketchLeafBars.Apply(c, form);
            UndoRedoManager.Instance.Clear();
            int tempoBefore = c.Tempo;

            var r = SketchScoreWriter.Write(c, form, SketchScoreWriter.Plan(c, form, c.Tempo, Name), NeverAsked);

            Assert.True(r.Changed);
            Assert.Equal(3, c.Measures.Count);                 // D544 second amendment: no bar added
            Assert.DoesNotContain("added", r.Summary);
            Assert.Equal((3, 4), Sig(c.Measures[0]));          // A
            Assert.Equal((4, 4), Sig(c.Measures[1]));          // B
            Assert.Equal((4, 4), Sig(c.Measures[2]));          // the Coda
            // The Coda's key at its first bar, bar 3, not at bar 1.
            Assert.Empty(c.Measures[0].GetChannelBar(1)!.Events.OfType<ZyKeySignature>());
            var key = Assert.Single(c.Measures[2].GetChannelBar(1)!.Events.OfType<ZyKeySignature>());
            Assert.Equal(new KeySignature(4, 0, "Major"), key.Key);
            // Its tempo from bar 3; the composition's own before it.
            Assert.Equal(96, c.GetTempoAtPosition(StartPositionEx.Create(3, 1, 0, 1)), 0);
            Assert.Equal(96, c.GetTempoAtPosition(StartPositionEx.Create(3, 3, 0, 1)), 0);
            Assert.Equal(tempoBefore, c.GetTempoAtPosition(StartPositionEx.Create(1, 1, 0, 1)), 0);
        }

        [Fact]
        public void Create_Score_needs_only_a_voice()
        {
            // D494 first amendment, D74 second amendment: no length is needed any more.
            var voiced = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
            Assert.Empty(SketchScoreWriter.Missing(voiced, Sonata()));
            Assert.Empty(SketchScoreWriter.Missing(voiced, new FormDefinition()));

            var silent = new Composition(surfaceChannelCount: 0, initialMeasureCount: 1);
            Assert.Contains("no voice", Assert.Single(SketchScoreWriter.Missing(silent, Sonata())));
        }

        [Fact]
        public void Empty_bars_take_the_compositions_time_key_and_tempo_without_asking()
        {
            var form = new FormDefinition { TimeSignature = Time(3, 4), KeySignature = GMajor(), InitialTempo = SketchTempo.Of(96) };
            var c = new Composition(surfaceChannelCount: 2, initialMeasureCount: 16);
            UndoRedoManager.Instance.Clear();

            var r = SketchScoreWriter.Write(c, form, SketchScoreWriter.Plan(c, form, c.Tempo, Name), NeverAsked);

            Assert.True(r.Changed);
            Assert.Contains("bars 1 to 16 set in 3/4", r.Summary);
            Assert.Equal(16, c.Measures.Count);
            Assert.All(c.Measures, m => Assert.Equal((3, 4), Sig(m)));

            // G major on every pitched staff at bar 1.
            foreach (int ch in new[] { 1, 2 })
            {
                var key = c.Measures[0].GetChannelBar(ch)!.Events.OfType<ZyKeySignature>().Single();
                Assert.Equal(0UL, key.StartTime);
                Assert.Equal(new KeySignature(4, 0, "Major"), key.Key);
            }

            // 96 over the whole tempo curve.
            Assert.Equal(96, c.GetTempoAtPosition(StartPositionEx.Create(1, 1, 0, 1)), 0);
            Assert.Equal(96, c.GetTempoAtPosition(StartPositionEx.Create(16, 1, 0, 1)), 0);

            // One undo takes the whole write back; redo makes it again.
            UndoRedoManager.Instance.Undo();
            Assert.Equal(16, c.Measures.Count);
            Assert.All(c.Measures, m => Assert.Equal((4, 4), Sig(m)));
            Assert.Empty(c.Measures.SelectMany(m => m.GetChannelBar(1)!.Events.OfType<ZyKeySignature>()));
            UndoRedoManager.Instance.Redo();
            Assert.Equal(16, c.Measures.Count);
            Assert.Single(c.Measures[0].GetChannelBar(1)!.Events.OfType<ZyKeySignature>());
        }

        [Fact]
        public void Writing_again_changes_nothing()
        {
            var form = new FormDefinition { TimeSignature = Time(3, 4) };
            var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 4);
            SketchScoreWriter.Write(c, form, SketchScoreWriter.Plan(c, form, c.Tempo, Name), NeverAsked);
            var again = SketchScoreWriter.Write(c, form, SketchScoreWriter.Plan(c, form, c.Tempo, Name), NeverAsked);
            Assert.False(again.Changed);
            Assert.Equal(4, c.Measures.Count);
        }

        [Fact]
        public void No_bar_is_added_or_taken_away()
        {
            // D544 second amendment: the score keeps every bar and every note it has, and gains none.
            var form = new FormDefinition();
            var c = WithMusic();
            var r = SketchScoreWriter.Write(c, form, SketchScoreWriter.Plan(c, form, c.Tempo, Name), NeverAsked);
            Assert.False(r.Changed);
            Assert.Equal(4, c.Measures.Count);
            Assert.Equal(4 * W, NoteTime(c));

            var one = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
            var only = Assert.Single(SketchScoreWriter.Plan(one, form, one.Tempo, Name).Stretches);
            Assert.Equal((1, 1), (only.First, only.Last));
            SketchScoreWriter.Write(one, form, SketchScoreWriter.Plan(one, form, one.Tempo, Name), NeverAsked);
            Assert.Single(one.Measures);
        }

        /// <summary>Four 4/4 bars on channel 1, a whole note in each.</summary>
        private static Composition WithMusic()
        {
            var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 4);
            var measures = c.Measures.ToList();
            int[] pitches = { 60, 62, 64, 65 };
            for (int i = 0; i < 4; i++)
                NotePlacement.PlaceNote(measures, c.ChannelCount, (ulong)i * W, pitches[i], new MetricLength(1), 100, 1);
            return c;
        }

        private static ulong NoteTime(Composition c) =>
            c.Measures.SelectMany(m => m.GetChannelBar(1)!.Events).OfType<ZyNote>().Aggregate(0UL, (a, n) => a + (n.MetricChronons ?? 0UL));

        [Fact]
        public void A_rebar_over_music_keeps_every_note()
        {
            var form = new FormDefinition { TimeSignature = Time(3, 4) };
            var c = WithMusic();
            int asked = 0;

            var r = SketchScoreWriter.Write(c, form, SketchScoreWriter.Plan(c, form, c.Tempo, Name),
                (s, f, l, meter) =>
                {
                    asked++;
                    Assert.Equal("The composition", s.Name);
                    Assert.Equal((1, 4), (f, l));
                    return new MeterRewriteRequest(f, l, meter, MeterRewriteMode.Rebar);
                });

            Assert.True(r.Changed);
            Assert.Equal(1, asked);
            // Sixteen crotchets in 3/4: six bars, the last completed with unwritten time.
            Assert.Equal(6, c.Measures.Count);
            Assert.All(c.Measures, m => Assert.Equal((3, 4), Sig(m)));
            Assert.Equal(4 * W, NoteTime(c));
        }

        [Fact]
        public void Cancelling_the_question_writes_nothing_at_all()
        {
            var form = new FormDefinition { TimeSignature = Time(3, 4) };
            var c = WithMusic();

            var r = SketchScoreWriter.Write(c, form, SketchScoreWriter.Plan(c, form, c.Tempo, Name), (_, _, _, _) => null);

            Assert.True(r.Cancelled);
            Assert.False(r.Changed);
            Assert.Equal(4, c.Measures.Count);
            Assert.All(c.Measures, m => Assert.Equal((4, 4), Sig(m)));
            Assert.Equal(4 * W, NoteTime(c));
        }

        [Fact]
        public void Points_drawn_on_the_tempo_curve_are_kept()
        {
            var form = new FormDefinition { InitialTempo = SketchTempo.Of(80) };
            var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 4);
            var foundation = c.GetFoundationChannel()!;
            var domain = new MeasureSpanEx(StartPositionEx.Create(1, 1, 0, 1), StartPositionEx.Create(5, 1, 0, 1));
            double y = Composition.CurveYFromTempoBpm(120);
            c.SetFunctionCurve(foundation.ChannelIndex, Composition.TempoCurveName, new PiecewiseCurve(domain, new[]
            {
                new MeteredAnchor(domain.Start, y),
                new MeteredAnchor(StartPositionEx.Create(3, 1, 0, 1), Composition.CurveYFromTempoBpm(100)),
                new MeteredAnchor(domain.End, y),
            }));

            var r = SketchScoreWriter.Write(c, form, SketchScoreWriter.Plan(c, form, c.Tempo, Name), NeverAsked);

            // D487 fifth amendment: the start takes the tempo, what is drawn after it stays.
            Assert.True(r.Changed);
            Assert.True(c.TryGetFunctionCurve(foundation.ChannelIndex, Composition.TempoCurveName, out var curve));
            Assert.Equal(3, curve!.Anchors.Count);
            Assert.Equal(new[] { 80, 100, 120 }, curve.Anchors.Select(a => (int)System.Math.Round(Composition.TempoBpmFromCurveY(a.Y))));
        }

        [Fact]
        public void What_is_written_inside_a_section_is_kept()
        {
            // D487 fifth amendment: the settings stand at the first bar, so nothing is written over
            // a time signature at bar 3 or a tempo that rises from bar 1 to the end.
            var form = new FormDefinition { TimeSignature = Time(3, 4), InitialTempo = SketchTempo.Of(80) };
            var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 4);
            c.ChangeMeter(1, 2, new ZyMeter(new TimeSignature(3, 4)));
            var domain = new MeasureSpanEx(StartPositionEx.Create(1, 1, 0, 1), StartPositionEx.Create(5, 1, 0, 1));
            c.SetFunctionCurve(c.GetFoundationChannel()!.ChannelIndex, Composition.TempoCurveName, new PiecewiseCurve(domain, new[]
            {
                new MeteredAnchor(domain.Start, Composition.CurveYFromTempoBpm(80)),
                new MeteredAnchor(domain.End, Composition.CurveYFromTempoBpm(140)),
            }));

            var r = SketchScoreWriter.Write(c, form, SketchScoreWriter.Plan(c, form, c.Tempo, Name), NeverAsked);

            Assert.False(r.Changed);
            Assert.Equal(new[] { (3, 4), (3, 4), (4, 4), (4, 4) }, c.Measures.Select(Sig));
            Assert.Equal(80 + 60 * 6.0 / 14, TempoLine.AtStartOf(c, 3), 6);   // six beats of the fourteen
        }
    }
}
