using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using Xunit;
using Xunit.Abstractions;
using Zylafaun.Models;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// His report 2026-10-30: changing note lengths and turning parts of notes into rests
    /// in the piano roll "begins to fail. It leaves blank places … multiple rests on the
    /// same note line." Every bar of a voice channel must be covered exactly once by its
    /// events — no hole, no two events over the same time. These drive the lane's own
    /// keypad operations at random and check that after every step.
    /// </summary>
    public class PianoRollLaneTilingTests
    {
        /// <summary>The first voice: channel 0 is the composition's foundation channel.</summary>
        private const int Ch = 1;

        private readonly ITestOutputHelper _output;
        public PianoRollLaneTilingTests(ITestOutputHelper output) => _output = output;

        private static readonly MetricLength[] Lengths =
        {
            new(1), new(2), new(4), new(8), new(16),
            new(2, 1), new(4, 1), new(8, 1), new(4, 2),
        };

        [Theory]
        [InlineData(Services.Settings.LengthenMode.Overwrite)]
        [InlineData(Services.Settings.LengthenMode.Push)]
        [InlineData(Services.Settings.LengthenMode.PushAll)]
        public void KeypadLengthAndRestEdits_LeaveEveryBarCoveredExactlyOnce(Services.Settings.LengthenMode mode)
        {
            var faults = new List<string>();
            RunOnStaThread(() =>
            {
                Services.Settings.LengthenModeSetting.TestOverride = mode;
                for (int seed = 1; seed <= 200; seed++)
                {
                    var rng = new Random(seed);
                    var composition = new Composition(surfaceChannelCount: 1, initialMeasureCount: 8);
                    var lane = new NoteChannelLane { Composition = composition, ChannelIndices = new List<int> { Ch } };
                    var log = new StringBuilder();

                    ulong bar = composition.Measures[0].Duration;
                    PlaceNote(composition, 0, 72, new MetricLength(4));
                    PlaceNote(composition, bar, 71, new MetricLength(4));
                    string? fault = TilingFault(composition);
                    Assert.True(fault == null, $"seed {seed} after placing: {fault}");

                    for (int step = 0; step < 60; step++)
                    {
                        var notes = composition.Measures.SelectMany(m => m.GetChannelBar(Ch)!.Events)
                            .OfType<ZyNote>().ToList();
                        if (notes.Count == 0)
                        {
                            ulong at = (ulong)rng.Next(0, 8 * 16) * (bar / 16);
                            PlaceNote(composition, at, 60 + rng.Next(0, 24), Lengths[rng.Next(Lengths.Length)]);
                            log.AppendLine($"  place at {at / (bar / 16)}/16");
                            continue;
                        }
                        var note = notes[rng.Next(notes.Count)];
                        var length = Lengths[rng.Next(Lengths.Length)];
                        string before = Describe(composition);
                        int logMark = log.Length;
                        int op = rng.Next(9);
                        var chords = composition.Measures.SelectMany(m => m.GetChannelBar(Ch)!.Events)
                            .OfType<ZyChord>().ToList();
                        if (op == 7)
                        {
                            // D439: Insert puts a note, rest or artifact before the note.
                            var kind = (ViewModels.PianoRollViewModel.RestKeyTarget)rng.Next(3);
                            lane.TryInsertBeforeNote(note, length, kind);
                            log.AppendLine($"  insert {kind} before {note.GetNoteName()}@{note.AbsoluteStartTime / (bar / 16)}/16 {length.GetDescription()}");
                        }
                        else if (op == 8)
                        {
                            // D439: Decompose splits the note into notes of the length.
                            lane.TryDecomposeNote(note, length);
                            log.AppendLine($"  decompose {note.GetNoteName()}@{note.AbsoluteStartTime / (bar / 16)}/16 by {length.GetDescription()}");
                        }
                        else if (op == 6)
                        {
                            // D433: a key pressed with a rest or an artifact selected.
                            var rests = composition.Measures.SelectMany(m => m.GetChannelBar(Ch)!.Events)
                                .Where(e => e is ZyRest or ZyArtifact).ToList();
                            if (rests.Count == 0) continue;
                            var rest = rests[rng.Next(rests.Count)];
                            var target = (ViewModels.PianoRollViewModel.RestKeyTarget)rng.Next(3);
                            lane.TryRetypeRest(rest, length, target);
                            log.AppendLine($"  {(rest is ZyArtifact ? "artifact" : "rest")} to {target} @{rest.AbsoluteStartTime / (bar / 16)}/16 -> {length.GetDescription()}");
                        }
                        else if (op == 4 && chords.Count > 0 && rng.Next(2) == 0)
                        {
                            var chord = chords[rng.Next(chords.Count)];
                            lane.TrySetChordLength(chord, length);
                            log.AppendLine($"  chord length @{chord.AbsoluteStartTime / (bar / 16)}/16 -> {length.GetDescription()}");
                        }
                        else if (op == 4)
                        {
                            // A chord in a note's place, as Enter commits one on a selected root.
                            if (note.Tie != TieFlags.None) continue;
                            var holder = composition.Measures.First(m => m.GetChannelBar(Ch)!.Events.Contains(note));
                            var chord = new ZyChord
                            {
                                StartTime = note.StartTime, AbsoluteStartTime = note.AbsoluteStartTime,
                                MeasureNumber = note.MeasureNumber, Channel = Ch, MetricChronons = note.MetricChronons
                            };
                            foreach (int p in new[] { note.MidiNoteNum, note.MidiNoteNum + 4, note.MidiNoteNum + 7 })
                                chord.AddNote(new ZyNote { MidiNoteNum = p, Velocity = 80, Channel = Ch, MetricChronons = note.MetricChronons });
                            holder.GetChannelBar(Ch)!.AddEvent(chord);
                            log.AppendLine($"  chord made @{note.AbsoluteStartTime / (bar / 16)}/16");
                        }
                        else if (op == 5 && chords.Count > 0)
                        {
                            var chord = chords[rng.Next(chords.Count)];
                            bool artifact = rng.Next(2) == 0;
                            lane.TryReplaceChordWithRest(chord, length, artifact);
                            log.AppendLine($"  chord to {(artifact ? "artifact" : "rest")} @{chord.AbsoluteStartTime / (bar / 16)}/16 -> {length.GetDescription()}");
                        }
                        else if (op <= 1 || op == 5)
                        {
                            lane.TrySetLogicalNoteLength(note, length);
                            log.AppendLine($"  length {note.GetNoteName()}@{note.AbsoluteStartTime / (bar / 16)}/16 -> {length.GetDescription()}");
                        }
                        else if (op == 2)
                        {
                            bool artifact = rng.Next(2) == 0;
                            lane.TryReplaceNoteFrontWithRest(note, length, artifact);
                            log.AppendLine($"  front {(artifact ? "artifact" : "rest")} {note.GetNoteName()}@{note.AbsoluteStartTime / (bar / 16)}/16 -> {length.GetDescription()}");
                        }
                        else
                        {
                            ulong at = (ulong)rng.Next(0, 8 * 16) * (bar / 16);
                            PlaceNote(composition, at, 60 + rng.Next(0, 24), length);
                            log.AppendLine($"  place at {at / (bar / 16)}/16 {length.GetDescription()}");
                        }

                        fault = TilingFault(composition);
                        if (fault != null)
                        {
                            faults.Add($"seed {seed} step {step}: {fault}\n  LAST:{log.ToString(logMark, log.Length - logMark)}"
                                + "BEFORE:\n" + before + "AFTER:\n" + Describe(composition));
                            break;
                        }
                    }
                }
            });
            foreach (var f in faults.Take(12)) _output.WriteLine(f);
            Assert.True(faults.Count == 0, $"{faults.Count} of 200 runs went wrong; first: {faults.FirstOrDefault()}");
        }

        /// <summary>A note placed as a click places one; a note that would cross a bar line is
        /// left out, the lane's own bar-line split not being reached from here.</summary>
        private static void PlaceNote(Composition composition, ulong at, int midi, MetricLength length)
        {
            ulong bar = composition.Measures[0].Duration;
            if (at % bar + length.GetDurationInChronons() > bar) return;
            NotePlacement.PlaceNote(composition.Measures.ToList(), composition.ChannelCount, at, midi, length, 100, Ch);
        }

        /// <summary>The first bar on the voice not covered exactly once, described; null when all are.</summary>
        internal static string? TilingFault(Composition composition)
        {
            foreach (var m in composition.Measures)
            {
                var bar = m.GetChannelBar(Ch);
                if (bar == null) return $"bar {m.MeasureNumber} has no channel bar";
                ulong cursor = 0;
                foreach (var e in bar.Events.OrderBy(e => e.StartTime))
                {
                    ulong len = e.MetricChronons ?? 0;
                    if (e.AbsoluteStartTime != m.StartTime + e.StartTime)
                        return $"bar {m.MeasureNumber}: {Name(e)} absolute start {e.AbsoluteStartTime} != bar start + {e.StartTime}";
                    if (e.StartTime > cursor) return $"bar {m.MeasureNumber}: HOLE {cursor}..{e.StartTime}";
                    if (e.StartTime < cursor) return $"bar {m.MeasureNumber}: OVERLAP at {e.StartTime} ({Name(e)}) before {cursor}";
                    cursor = e.StartTime + len;
                }
                if (cursor < m.Duration) return $"bar {m.MeasureNumber}: HOLE at the end {cursor}..{m.Duration}";
                if (cursor > m.Duration) return $"bar {m.MeasureNumber}: runs past the bar ({cursor} > {m.Duration})";
            }
            return null;
        }

        private static string Name(ChannelEvent e) => e switch
        {
            ZyNote n => "note " + n.GetNoteName(),
            ZyRest => "rest",
            ZyArtifact => "artifact",
            _ => e.GetType().Name
        };

        private static string Describe(Composition composition)
        {
            var sb = new StringBuilder();
            ulong sixteenth = composition.Measures[0].Duration / 16;
            foreach (var m in composition.Measures)
            {
                var bar = m.GetChannelBar(Ch);
                if (bar == null) continue;
                sb.Append($"  bar {m.MeasureNumber}:");
                foreach (var e in bar.Events.OrderBy(e => e.StartTime))
                    sb.Append($" [{Name(e)} {e.StartTime / (double)sixteenth}+{(e.MetricChronons ?? 0) / (double)sixteenth}]");
                sb.AppendLine();
            }
            return sb.ToString();
        }

        private static void EnsureApplicationResources()
        {
            if (System.Windows.Application.Current != null) return;
            var app = new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown };
            foreach (var name in new[] { "Colors", "ButtonStyles", "ComboBoxStyles", "ScrollBarStyles", "DialogLite", "ChantSectionGroupBox" })
            {
                app.Resources.MergedDictionaries.Add(new System.Windows.ResourceDictionary
                {
                    Source = new Uri($"pack://application:,,,/Zylafaun;component/Styles/{name}.xaml", UriKind.Absolute)
                });
            }
        }

        private static void RunOnStaThread(ThreadStart testBody)
        {
            Exception? exception = null;
            var thread = new Thread(() =>
            {
                try { EnsureApplicationResources(); testBody(); }
                catch (Exception ex) { exception = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (exception is not null)
                throw new Xunit.Sdk.XunitException(exception.ToString());
        }
    }
}
