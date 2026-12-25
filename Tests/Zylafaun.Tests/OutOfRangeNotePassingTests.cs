using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Midi;
using Zylafaun.Services.Playback;
using Zylafaun.Services.Settings;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D281 twelfth amendment (his order 2026-12-20: "When a voice moves outside its range it
    /// goes silent. What should happen is those notes are passed the choir that can handle
    /// those notes"). Over MIDI out, a note the voice's own instrument does not have goes to
    /// one that does; the soundfont engine sounds it on the voice's own channel.
    /// </summary>
    public class OutOfRangeNotePassingTests
    {
        // Four sections on MIDI numbers 1 to 4, sounding channels 0 to 3.
        private static MidiNoteRanges FourSections()
        {
            var ranges = new MidiNoteRanges();
            ranges.Set(1, new MidiNoteRange(60, 82));
            ranges.Set(2, new MidiNoteRange(52, 76));
            ranges.Set(3, new MidiNoteRange(48, 68));
            ranges.Set(4, new MidiNoteRange(38, 60));
            return ranges;
        }

        // ── Where a note goes ──

        [Theory]
        [InlineData(0, 60, 0)]   // the lowest and highest notes of a range are in it
        [InlineData(0, 82, 0)]
        [InlineData(0, 59, 1)]   // below the first: the second is nearest
        [InlineData(0, 50, 2)]   // only the third and fourth have it
        [InlineData(0, 40, 3)]
        [InlineData(1, 77, 0)]
        [InlineData(1, 50, 2)]
        [InlineData(2, 69, 1)]   // the first and second have it; the second is nearer
        [InlineData(2, 72, 1)]
        [InlineData(2, 47, 3)]
        [InlineData(3, 61, 2)]
        [InlineData(3, 67, 2)]
        [InlineData(3, 80, 0)]
        [InlineData(0, 90, 0)]   // nobody has it: it stays
        [InlineData(3, 30, 3)]
        [InlineData(7, 20, 7)]   // no range set for this channel
        public void ANoteGoesToItsOwnInstrument_OrToTheNearestThatHasIt(int channel, int pitch, int to)
            => Assert.Equal(to, new OutOfRangeNotePassing(FourSections()).ChannelFor(channel, pitch));

        [Fact]
        public void ANoteIsNotPassedToAnInstrumentThatIsNotConnected()
            => Assert.Equal(0, new OutOfRangeNotePassing(FourSections(), channel => channel != 1).ChannelFor(2, 72));

        [Fact]
        public void WithNoRangesSet_EveryNoteKeepsItsChannel()
        {
            var passing = new OutOfRangeNotePassing(new MidiNoteRanges());
            Assert.All(Enumerable.Range(0, 128), pitch => Assert.Equal(5, passing.ChannelFor(5, pitch)));
            Assert.Null(passing.Account(Enumerable.Range(0, 128).Select(pitch => (5, pitch))));
        }

        [Fact]
        public void TheAccount_CountsTheNotesPassed_AndNamesThoseNobodyHas()
        {
            var passing = new OutOfRangeNotePassing(FourSections());
            Assert.Null(passing.Account(new[] { (0, 70), (3, 50) }));
            Assert.Equal("Notes outside their instrument's range: 2 from MIDI number 3 to 2; 1 from MIDI number 4 to 3; "
                    + "3 of MIDI number 1 that no instrument has (notes 90, 91)",
                passing.Account(new[] { (2, 70), (2, 72), (3, 62), (0, 91), (0, 90), (0, 91), (0, 70) }));
        }

        // ── The setting ──

        [Fact]
        public void TheRanges_AreSavedAndReadBack()
        {
            string path = Path.Combine(Path.GetTempPath(), $"note-ranges-{Guid.NewGuid():N}.json");
            try
            {
                Assert.Empty(MidiNoteRanges.Load(path).ByNumber);
                var ranges = FourSections();
                ranges.Set(48, new MidiNoteRange(70, 40));   // the two notes in either order
                ranges.Set(0, new MidiNoteRange(1, 2));      // no such number
                ranges.Set(49, new MidiNoteRange(1, 2));
                ranges.Set(4, null);
                ranges.Save(path);

                var read = MidiNoteRanges.Load(path);
                Assert.Equal(new[] { 1, 2, 3, 48 }, read.ByNumber.Keys);
                Assert.Equal(new MidiNoteRange(52, 76), read.Of(2));
                Assert.Equal(new MidiNoteRange(40, 70), read.Of(48));
                Assert.Null(read.Of(4));
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void TheDialog_ShowsAndSavesTheRangeOfTheNumberPicked() => RunOnStaThread(() =>
        {
            string folder = Path.Combine(Path.GetTempPath(), $"note-ranges-{Guid.NewGuid():N}");
            Directory.CreateDirectory(folder);
            string settingsPath = Path.Combine(folder, "settings.json");
            string rangesPath = MidiNoteRanges.PathBeside(settingsPath);
            FourSections().Save(rangesPath);
            var dialog = new AudioSettingsDialog(new SharedSettingsStore(settingsPath));
            try
            {
                var number = (DropList)dialog.FindName("InstrumentNumberList");
                var lowest = (DropList)dialog.FindName("LowestNoteList");
                var highest = (DropList)dialog.FindName("HighestNoteList");
                (string?, string?, string?) Shown() => (number.PickedEntry?.ToString(), lowest.PickedEntry?.ToString(), highest.PickedEntry?.ToString());

                Assert.Equal(("1", "C4 (60)", "A#5 (82)"), Shown());
                Pick(number, 0, 2);
                Assert.Equal(("3", "C3 (48)", "G#4 (68)"), Shown());
                Pick(highest, 5, 9);
                Assert.Equal(("3", "C3 (48)", "A4 (69)"), Shown());
                Pick(number, 0, 8);
                Assert.Equal(("9", "C-1 (0)", "G9 (127)"), Shown());
                Pick(number, 0, 3);
                Pick(lowest, 0, 0);
                Pick(highest, 10, 7);
                Assert.Equal(("4", "C-1 (0)", "G9 (127)"), Shown());

                Assert.Equal(new MidiNoteRange(48, 68), MidiNoteRanges.Load(rangesPath).Of(3));
                typeof(AudioSettingsDialog).GetMethod("SaveInstrumentRows", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(dialog, null);
                var saved = MidiNoteRanges.Load(rangesPath);
                Assert.Equal(new MidiNoteRange(48, 69), saved.Of(3));
                Assert.Equal(new[] { 1, 2, 3 }, saved.ByNumber.Keys);   // every note: no range
            }
            finally
            {
                dialog.Close();
                Directory.Delete(folder, recursive: true);
            }
        });

        // Picks an entry of a list's group as a click does, and lets the list report it.
        private static void Pick(DropList list, int group, int entry)
        {
            var submenu = (DropListSubmenu)list.Items[group];
            typeof(DropList).GetMethod("PickSubmenuEntry", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(list, new[] { submenu, submenu.Entries[entry] });
            list.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }

        // ── Playback ──

        private class EngineSink : IPlaybackNoteSink
        {
            private readonly List<string> _sent = new();
            public void NoteOn(int channel, int pitch, int velocity) => Add($"on {channel} {pitch}");
            public void NoteOff(int channel, int pitch) => Add($"off {channel} {pitch}");
            public void KeyPressure(int channel, int pitch, int pressure) => Add($"pressure {channel} {pitch} {pressure}");
            protected void Add(string what) { lock (_sent) _sent.Add(what); }
            public List<string> Events { get { lock (_sent) return _sent.ToList(); } }
        }

        private sealed class OutsideSink : EngineSink, IExternalNoteSink
        {
            public void ModWheel(int channel, int value) => Add($"wheel {channel} {value}");

            // Sent at every start; ChannelExpressionTests covers it.
            public void Expression(int channel, int value) { }
        }

        // Half a millisecond a tick. Stopped at `stopAfterTick` when it is given, with notes
        // still sounding.
        private static (List<string> Engine, List<string> Outside) Play(long? stopAfterTick, params PlaybackNoteScheduler.NoteEvent[] notes)
        {
            var engine = new EngineSink();
            var outside = new OutsideSink();
            var sorted = notes.OrderBy(n => n.Start).ThenBy(n => n.Pitch).ToArray();
            PlaybackNoteScheduler.PassOutOfRangeNotes(sorted, new OutOfRangeNotePassing(FourSections()));
            var scheduler = new PlaybackNoteScheduler(
                new IPlaybackNoteSink[] { engine, outside }, sorted, startNoteIndex: 0, startTicks: 0,
                endTick: stopAfterTick ?? sorted.Max(n => n.End) + 20, baseMsPerTick: 0.5, baseTempoBpm: 120,
                ticksPerQuarter: 480, tempoMap: null, tempoMapStepTicks: 1, velocityCeiling: 100);
            scheduler.Start();
            var watch = Stopwatch.StartNew();
            while (!scheduler.Finished && watch.ElapsedMilliseconds < 10_000) Thread.Sleep(5);
            scheduler.Stop();
            Assert.True(scheduler.Finished);
            return (engine.Events, outside.Events);
        }

        private static PlaybackNoteScheduler.NoteEvent Note(int channel, int pitch, long start, long end, ChannelAftertouch? aftertouch = null)
            => new(pitch, channel, 80, start, end, null, aftertouch);

        [Fact]
        public void APassedNote_IsStruckAndEndedWhereItWent_AndTheEngineKeepsTheVoicesChannel()
        {
            var (engine, outside) = Play(null, Note(2, 67, 0, 60), Note(2, 70, 80, 140));

            Assert.Equal(new[] { "on 2 67", "off 2 67", "on 1 70", "off 1 70" }, outside);
            Assert.Equal(new[] { "on 2 67", "off 2 67", "on 2 70", "off 2 70" }, engine);
        }

        [Fact]
        public void APassedNoteInUnisonWithTheOtherVoice_DoesNotEndThatVoicesNote()
        {
            var (engine, outside) = Play(null, Note(1, 70, 0, 160), Note(2, 70, 40, 100));

            Assert.Equal(new[] { "on 1 70", "on 1 70", "off 1 70" }, outside);
            Assert.Equal(new[] { "on 1 70", "on 2 70", "off 2 70", "off 1 70" }, engine);
        }

        [Fact]
        public void APassedNote_HasTheModWheelSettingOfTheChannelItGoesTo()
        {
            var second = new ChannelAftertouch(AftertouchMessage.ModWheel, 24);
            var third = new ChannelAftertouch(AftertouchMessage.ModWheel, 64);
            var (_, outside) = Play(null, Note(1, 60, 0, 60, second), Note(2, 60, 80, 140, third), Note(2, 70, 160, 220, third));

            Assert.Equal(new[] { "wheel 1 15", "on 1 60", "off 1 60", "wheel 2 40", "on 2 60", "off 2 60",
                "on 1 70", "off 1 70" }, outside);
        }

        [Fact]
        public void WhenPlaybackStops_APassedNoteIsEndedWhereItWent()
        {
            var (engine, outside) = Play(60, Note(3, 64, 0, 5000));

            Assert.Equal(new[] { "on 2 64", "off 2 64" }, outside);
            Assert.Equal(new[] { "on 3 64", "off 3 64" }, engine);
        }

        private static void RunOnStaThread(ThreadStart body)
        {
            Exception? error = null;
            var t = new Thread(() =>
            {
                try { EnsureApplicationResources(); body(); }
                catch (Exception ex) { error = ex; }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }

        private static void EnsureApplicationResources()
        {
            if (Application.Current != null) return;
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            foreach (var name in new[] { "Colors", "ButtonStyles", "ComboBoxStyles", "ScrollBarStyles", "DialogLite", "ChantSectionGroupBox" })
                app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri($"pack://application:,,,/Zylafaun;component/Styles/{name}.xaml", UriKind.Absolute) });
        }
    }
}
