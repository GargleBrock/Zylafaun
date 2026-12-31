using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.ChantStudio;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Editing;
using Zylafaun.ViewModels;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Ruling D613 (2026-12-30): an asset keeps its chords. Each test takes an asset through what
    /// Save and opening do: the bars Save stores, the library's file (in a folder of its own), the
    /// file read by another copy of the program, and the piano roll's workspace.
    /// </summary>
    public class AssetChordsTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

        private static ZyNote Note(InputWorkspace ws, int bar, ulong at, ulong length, int pitch)
        {
            var note = new ZyNote(at, length, pitch, 80, 0, EventSourceKind.User) { AbsoluteStartTime = ws.Measures[bar].StartTime + at };
            ws.Measures[bar].GetChannelBar(0)!.AddEvent(note);
            return note;
        }

        private static ZyChord Chord(InputWorkspace ws, int bar, ulong at, ulong length, params (int Pitch, int Velocity)[] tones)
        {
            var chord = new ZyChord { StartTime = at, AbsoluteStartTime = ws.Measures[bar].StartTime + at, Channel = 0, MetricChronons = length };
            foreach (var (pitch, velocity) in tones)
                Assert.True(chord.AddNote(new ZyNote(0, length, pitch, velocity, 0, EventSourceKind.User)));
            ws.Measures[bar].GetChannelBar(0)!.AddEvent(chord);
            return chord;
        }

        /// <summary>The asset as Save stores it, written to a library file, read from it again, and opened in the piano roll.</summary>
        private static InputWorkspace SavedAndOpened(InputWorkspace ws, out MelodyAsset stored)
        {
            var bars = ws.Measures.Select(m => (ChannelBar)PianoRollViewModel.SnapshotAssetBar(m)).ToImmutableArray();
            var asset = new MelodyAsset
            {
                Bars = bars, BarKind = SurfaceBarKind.Metric, RhythmApproach = default, ChannelKey = 0,
                ResourceNameId = "chords", TotalChronons = MergedBarTotals.TotalChronons(bars, W),
            };
            string folder = Path.Combine(Path.GetTempPath(), "Zylafaun.AssetChords." + Guid.NewGuid().ToString("N"));
            try
            {
                new MelodyAssetManager(folder).Register(asset);
                stored = new MelodyAssetManager(folder).Get("chords")!;
            }
            finally { Directory.Delete(folder, recursive: true); }
            Assert.NotNull(stored);
            var vm = new PianoRollViewModel();
            vm.LoadMelodyAsset(stored);
            return vm.AssetWorkspace!;
        }

        private static List<ChannelEvent> Events(InputWorkspace ws) =>
            ws.GetAllEvents().Where(e => (e.MetricChronons ?? 0) > 0).OrderBy(e => e.AbsoluteStartTime).ToList();

        private static string Sounding(InputWorkspace ws) => string.Join(" ", ws.GetSoundingNotes()
            .OrderBy(n => n.AbsoluteStartTime).ThenBy(n => n.MidiNoteNum)
            .Select(n => $"{n.AbsoluteStartTime}+{n.MetricChronons}:{n.MidiNoteNum}/{n.Velocity}/{n.Tie}"));

        [Fact]
        public void AChordIsThereAgain_WithItsNotesLoudnessRootAndInversion() => OnSta(() =>
        {
            var ws = new InputWorkspace(measureCount: 2);
            Note(ws, 0, 0, Q, 60);
            var chord = Chord(ws, 0, Q, 2 * Q, (64, 90), (67, 70), (72, 101));
            chord.RootMidiNoteNum = 60;
            chord.Inversion = 1;
            Note(ws, 1, 0, 4 * Q, 65);
            string before = Sounding(ws);

            var opened = SavedAndOpened(ws, out _);

            var back = Assert.Single(opened.GetAllEvents().OfType<ZyChord>());
            Assert.Equal(Q, back.AbsoluteStartTime);
            Assert.Equal(2 * Q, back.MetricChronons);
            Assert.Equal(new[] { 64, 67, 72 }, back.Notes.Select(n => n.MidiNoteNum));
            Assert.Equal(new[] { 90, 70, 101 }, back.Notes.Select(n => n.Velocity));
            Assert.Equal(60, back.RootMidiNoteNum);
            Assert.Equal(1, back.Inversion);
            Assert.All(back.Notes, n => Assert.Same(back, n.OwningChord));
            Assert.Equal(before, Sounding(opened));
        });

        [Fact]
        public void NoRestIsWrittenOverAChord_AndTheBarIsFilledAroundIt() => OnSta(() =>
        {
            var ws = new InputWorkspace(measureCount: 1);
            Chord(ws, 0, Q, Q, (60, 80), (64, 80), (67, 80));

            var events = Events(SavedAndOpened(ws, out _));

            Assert.Equal(new[] { "ZyRest", "ZyChord", "ZyRest" }, events.Select(e => e.GetType().Name));
            Assert.Equal(new[] { 0UL, Q, 2 * Q }, events.Select(e => e.AbsoluteStartTime));
            Assert.Equal(W, events.Aggregate(0UL, (sum, e) => sum + e.MetricChronons!.Value));
        });

        /// <summary>The length of an asset runs to its last sounding event: a chord there was cut off with its bar.</summary>
        [Fact]
        public void AnAssetThatEndsWithAChord_KeepsItsLastBar() => OnSta(() =>
        {
            var ws = new InputWorkspace(measureCount: 3);
            Note(ws, 0, 0, 4 * Q, 60);
            Chord(ws, 1, 0, 3 * Q, (60, 80), (64, 80));

            var opened = SavedAndOpened(ws, out var stored);

            Assert.Equal(W + 3 * Q, stored.TotalChronons);
            Assert.Equal(2, opened.Measures.Count);
            Assert.Equal(W, Assert.Single(opened.GetAllEvents().OfType<ZyChord>()).AbsoluteStartTime);
        });

        [Fact]
        public void AnAssetOfChordsAlone_IsKept() => OnSta(() =>
        {
            var ws = new InputWorkspace(measureCount: 1);
            for (int i = 0; i < 4; i++) Chord(ws, 0, (ulong)i * Q, Q, (60 + i, 80), (64 + i, 80), (67 + i, 80));
            string before = Sounding(ws);

            var opened = SavedAndOpened(ws, out _);

            Assert.Equal(4, opened.GetAllEvents().OfType<ZyChord>().Count());
            Assert.Equal(before, Sounding(opened));
        });

        /// <summary>A chord tied over the bar line is two segments; one of its notes may be tied on by itself.</summary>
        [Fact]
        public void TiesOfAChord_AndOfOneNoteOfAChord_StandAsTheyWere() => OnSta(() =>
        {
            var ws = new InputWorkspace(measureCount: 3);
            Chord(ws, 0, 3 * Q, Q, (60, 80), (64, 80)).Tie = TieFlags.Right;
            Chord(ws, 1, 0, Q, (60, 80), (64, 80)).Tie = TieFlags.Left;
            var last = Chord(ws, 1, 3 * Q, Q, (62, 80), (65, 80));
            last.Notes[1].TiedRight = true;
            Note(ws, 2, 0, Q, 65).TiedLeft = true;
            string before = Sounding(ws);

            var opened = SavedAndOpened(ws, out _);

            var chords = opened.GetAllEvents().OfType<ZyChord>().OrderBy(c => c.AbsoluteStartTime).ToList();
            Assert.Equal(new[] { TieFlags.Right, TieFlags.Left, TieFlags.None }, chords.Select(c => c.Tie));
            Assert.Equal(new[] { TieFlags.None, TieFlags.Right }, chords[2].Notes.Select(n => n.Tie));
            Assert.Equal(before, Sounding(opened));
        });

        [Fact]
        public void AChordInATriplet_KeepsItsPlaceInTheGroup() => OnSta(() =>
        {
            var ws = new InputWorkspace(measureCount: 1);
            Note(ws, 0, 0, Q / 3, 60);
            Chord(ws, 0, Q / 3, Q / 3, (62, 80), (65, 80));
            Note(ws, 0, 2 * Q / 3, Q / 3, 64);
            var bar = ws.Measures[0].GetChannelBar(0)!;
            TupletGroups.Place(bar, 0, 1, 0, Q, 3, 2, null);
            TupletGroups.NotateMembers(bar);

            var opened = SavedAndOpened(ws, out _);

            var group = Assert.Single(TupletGroups.GroupsIn(opened.Measures[0].GetChannelBar(0)!));
            Assert.Equal(new[] { "ZyNote", "ZyChord", "ZyNote" }, group.Members.OrderBy(m => m.AbsoluteStartTime).Select(m => m.GetType().Name));
            var chord = Assert.Single(opened.GetAllEvents().OfType<ZyChord>());
            Assert.Equal(Q / 3, chord.MetricChronons);
            Assert.Equal((8, 3), (chord.Notated.BaseNote, chord.Notated.Tuplet));
        });

        [Fact]
        public void SavingAndOpeningAgain_LeavesNothingUnsaved() => OnSta(() =>
        {
            var ws = new InputWorkspace(measureCount: 1);
            Note(ws, 0, 0, 2 * Q, 60);
            Chord(ws, 0, 2 * Q, 2 * Q, (59, 80), (62, 80), (67, 80));

            var once = SavedAndOpened(ws, out _);
            Assert.Equal(once.ContentFingerprint(), SavedAndOpened(once, out _).ContentFingerprint());
        });

        /// <summary>A chord that runs over a bar line in the stored asset is written as tied segments, one a bar.</summary>
        [Fact]
        public void AChordLongerThanItsBar_IsTiedOverTheBarLine() => OnSta(() =>
        {
            var bar = new ChannelBar_Voice(0, 1);
            var chord = new ZyChord { StartTime = 3 * Q, AbsoluteStartTime = 3 * Q, MetricChronons = 3 * Q };
            chord.AddNote(new ZyNote(0, Q, 60, 80, 0, EventSourceKind.User));
            chord.AddNote(new ZyNote(0, Q, 67, 80, 0, EventSourceKind.User));
            bar.AddEventDirect(chord);
            var asset = new MelodyAsset
            {
                Bars = ImmutableArray.Create<ChannelBar>(bar, new ChannelBar_Voice(0, 2)), BarKind = SurfaceBarKind.Metric,
                RhythmApproach = default, ChannelKey = 0, ResourceNameId = "over the line", TotalChronons = 6 * Q,
            };
            var vm = new PianoRollViewModel();
            vm.LoadMelodyAsset(asset);

            var chords = vm.AssetWorkspace!.GetAllEvents().OfType<ZyChord>().OrderBy(c => c.AbsoluteStartTime).ToList();
            Assert.Equal(new ulong?[] { Q, 2 * Q }, chords.Select(c => c.MetricChronons));
            Assert.Equal(new[] { TieFlags.Right, TieFlags.Left }, chords.Select(c => c.Tie));
            Assert.All(chords, c => Assert.Equal(new[] { 60, 67 }, c.Notes.Select(n => n.MidiNoteNum)));
            Assert.Equal(3 * Q, chord.StartTime);   // the stored asset is not changed by opening it
        });

        /// <summary>An agent given such a melody reads its single notes, as it did before.</summary>
        [Fact]
        public void AnAgentReadsTheSingleNotesOfAMelodyWithChords() => OnSta(() =>
        {
            var ws = new InputWorkspace(measureCount: 1);
            Note(ws, 0, 0, Q, 60);
            Chord(ws, 0, Q, Q, (64, 80), (67, 80));
            Note(ws, 0, 2 * Q, 2 * Q, 62);
            SavedAndOpened(ws, out var stored);
            Assert.Equal(new[] { 60, 62 }, MultiVoiceComposer.ReadCfEvents(stored).Select(e => e.Pitch));
        });

        private static void OnSta(Action body)
        {
            Exception? thrown = null;
            var thread = new Thread(() => { try { body(); } catch (Exception ex) { thrown = ex; } });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (thrown is not null) ExceptionDispatchInfo.Capture(thrown).Throw();
        }
    }
}
