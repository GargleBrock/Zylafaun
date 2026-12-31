using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Midi;
using Zylafaun.Services.Playback;
using Zylafaun.Services.Serialization;
using NoteEvent = Zylafaun.Services.Playback.PlaybackNoteScheduler.NoteEvent;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling D612: a composition played through SynfulOrchestra. The last tests play the plug-in
/// itself; on a computer without it they pass without checking anything.
/// </summary>
public sealed class SynfulOrchestraPlaybackTests(Xunit.Abstractions.ITestOutputHelper report) : IDisposable
{
    public void Dispose() => TestApplication.RunOnApplicationThread(() => PluginInstrumentOutput.Instance.Want(null));

    // ── which instrument plays a staff ──────────────────────────────────────────

    [Theory]
    [InlineData(40, "Violin")]
    [InlineData(42, "Cello")]
    [InlineData(60, "French horn")]
    [InlineData(68, "Oboe")]
    [InlineData(73, "Flute")]
    public void A_staff_whose_instrument_SynfulOrchestra_has_is_played_by_it(int program, string name)
    {
        Assert.Equal(name, SynfulOrchestraInstruments.For(program, 60, out bool isItsOwn).Name);
        Assert.True(isItsOwn);
    }

    [Theory]
    [InlineData(60, "Violin")]
    [InlineData(55, "Violin")]
    [InlineData(54, "Viola")]
    [InlineData(47, "Cello")]
    [InlineData(35, "Double bass")]
    public void Any_other_staff_is_played_by_the_string_that_has_its_lowest_note(int lowest, string name)
    {
        foreach (int? program in new int?[] { null, 0, 1, 19, 52 })
        {
            Assert.Equal(name, SynfulOrchestraInstruments.For(program, lowest, out bool isItsOwn).Name);
            Assert.False(isItsOwn);
        }
    }

    [Fact]
    public void String_ensembles_are_sections_and_pizzicato_strings_are_plucked()
    {
        Assert.Equal("Violas", SynfulOrchestraInstruments.For(48, 50, out _).Name);
        Assert.Equal("Cello, pizzicato", SynfulOrchestraInstruments.For(45, 40, out _).Name);
        Assert.Equal("Violin, tremolo", SynfulOrchestraInstruments.For(44, 60, out _).Name);
    }

    // ── how SynfulOrchestra is told ─────────────────────────────────────────────

    [Fact]
    public void The_state_keeps_its_length_and_every_other_byte()
    {
        byte[] before = StateText();
        var given = new Dictionary<int, SynfulInstrument>
        {
            [0] = new("Violin", 40), [1] = new("Violas", 2, 128), [15] = new("Cello, tremolo", 42, 640),
        };
        byte[] after = SynfulOrchestraInstruments.State(before, given, lookAhead: true)!;

        Assert.Equal(before.Length, after.Length);
        string[] records = Encoding.Latin1.GetString(after).Split("-1300 ")[1..];
        Assert.StartsWith("3 40 0 1 1 -1 90 0.75", records[0]);
        Assert.StartsWith("3 2 128 1 1 -1 90 ", records[1]);
        Assert.StartsWith("3 42 640 1 1 -1 90 ", records[15]);
        Assert.All(records[2..15], record => Assert.StartsWith("3 -1 -1 0 1 -1 90 0.75 -1 0", record));
        Assert.Equal(before[..4], after[..4]);
        Assert.Equal(before[^3..], after[^3..]);
    }

    [Fact]
    public void A_state_of_another_layout_is_left_alone()
        => Assert.Null(SynfulOrchestraInstruments.State(
            Encoding.Latin1.GetBytes("another version"), new Dictionary<int, SynfulInstrument>(), lookAhead: true));

    // The bytes outside the records stand for the binary parts, above 127 among them.
    private static byte[] StateText() => Encoding.Latin1.GetBytes("\u0000ÿ\u0080V "
        + "-1300 3 73 0 0 1 -1 90 0.75 0 0 " + string.Concat(Enumerable.Repeat("-1300 3 -1 -1 0 1 -1 90 0.75 -1 0 ", 15)) + "ÿ\u0000\u0001");

    [Fact]
    public void A_note_goes_to_its_own_staffs_channel_with_its_level_as_Expression()
    {
        var note = new NoteEvent(60, channel: 2, velocity: 80, start: 0, end: 10, midiOutChannel: 5, expression: 100);
        var sent = SynfulOrchestraPlayback.ForSynful(note);
        Assert.Equal(2, sent.MidiOutChannel);
        Assert.Equal(AftertouchMessage.Expression, sent.Aftertouch.Message);
        Assert.Equal((60, 80, 100), (sent.Pitch, sent.Velocity, sent.Expression));
    }

    // ── the second it is ahead ──────────────────────────────────────────────────

    [Fact]
    public void What_looks_ahead_has_its_first_notes_at_once_each_in_its_place()
    {
        var watch = Stopwatch.StartNew();
        var others = new Recorder(watch);
        var early = new LookingAhead(watch, lookAheadMs: 300);
        bool? endedEarly = null;
        var notes = new[] { Note(0), Note(200), Note(600) };
        var scheduler = Scheduler(others, notes);
        scheduler.SetAhead(scheduler.Alongside(new IPlaybackNoteSink[] { early }, notes), early, ended => endedEarly = ended);
        double play = watch.Elapsed.TotalMilliseconds;
        scheduler.Start();
        SpinWait.SpinUntil(() => scheduler.Finished, 3000);
        scheduler.Stop();

        Assert.False(endedEarly);
        Assert.Equal(300, early.WorkedThrough);
        Assert.Equal(1, early.Ended);
        // The two notes of the look ahead, at their own frames; the third 300 ms before the others have it.
        Assert.InRange(early.AtFrame[0], 0, 1);
        Assert.InRange(early.AtFrame[1], 200, 264);
        Assert.Equal(300, early.AtFrame[2]);
        Assert.InRange(others.Struck[2] - early.Struck[2], 270, 360);
        // And the others do not wait for it.
        Assert.InRange(others.Struck[0] - play, 0, 150);
    }

    [Fact]
    public void Stopped_before_its_end_it_says_so_once_and_both_stop()
    {
        var watch = Stopwatch.StartNew();
        var others = new Recorder(watch);
        var early = new LookingAhead(watch, lookAheadMs: 300);
        var ended = new List<bool>();
        var notes = new[] { new NoteEvent(60, 0, 80, 0, 5000), Note(5000) };
        var scheduler = Scheduler(others, notes);
        scheduler.SetAhead(scheduler.Alongside(new IPlaybackNoteSink[] { early }, notes), early, ended.Add);
        scheduler.Start();
        Thread.Sleep(150);
        scheduler.Stop();
        scheduler.Stop();
        Assert.Equal(new[] { true }, ended);
        Assert.Equal((1, 1), (early.Struck.Count, early.Released));
        Assert.Equal((1, 1), (others.Struck.Count, others.Released));
    }

    [Fact]
    public void Started_in_the_middle_both_begin_at_the_same_note()
    {
        var watch = Stopwatch.StartNew();
        var others = new Recorder(watch);
        var early = new LookingAhead(watch, lookAheadMs: 50);
        var notes = new[] { Note(0), Note(100), Note(200) };
        var scheduler = new PlaybackNoteScheduler(new IPlaybackNoteSink[] { others }, notes, 2, 150, 260, 1, 60, 1000, null, 1);
        scheduler.SetAhead(scheduler.Alongside(new IPlaybackNoteSink[] { early }, notes), early, _ => { });
        scheduler.Start();
        SpinWait.SpinUntil(() => scheduler.Finished, 3000);
        scheduler.Stop();
        Assert.Single(others.Struck);
        Assert.Single(early.Struck);
    }

    /// <summary>A piece shorter than the look ahead is sent whole, and the look ahead is still worked through.</summary>
    [Fact]
    public void A_short_piece_is_played_too()
    {
        var watch = Stopwatch.StartNew();
        var others = new Recorder(watch);
        var early = new LookingAhead(watch, lookAheadMs: 1000);
        var scheduler = Scheduler(others, Note(0));
        scheduler.SetAhead(scheduler.Alongside(new IPlaybackNoteSink[] { early }, new[] { Note(0) }), early, _ => { });
        scheduler.Start();
        SpinWait.SpinUntil(() => scheduler.Finished, 3000);
        scheduler.Stop();
        Assert.Equal((1, 1), (early.Struck.Count, early.Released));
        Assert.Equal((1000, 1), (early.WorkedThrough, early.Ended));
        Assert.Single(others.Struck);
    }

    /// <summary>One frame of its sound is one millisecond.</summary>
    private sealed class LookingAhead(Stopwatch watch, int lookAheadMs) : IPlaybackNoteSink, ILookAhead
    {
        public readonly List<double> Struck = new();
        public readonly List<int> AtFrame = new();
        public int Released, WorkedThrough, Ended;
        public int FramesPerSecond => 1000;
        public int LookAheadFrames => lookAheadMs;
        public void WorkThrough(int frames) => WorkedThrough += frames;
        public void EndLookAhead() => Ended++;
        public void NoteOn(int channel, int pitch, int velocity)
        {
            Struck.Add(watch.Elapsed.TotalMilliseconds);
            AtFrame.Add(WorkedThrough);
        }
        public void NoteOff(int channel, int pitch) => Released++;
        public void KeyPressure(int channel, int pitch, int pressure) { }
    }

    // One tick is one millisecond here; each note lasts 50.
    private static NoteEvent Note(long start) => new(60, 0, 80, start, start + 50);

    private static PlaybackNoteScheduler Scheduler(IPlaybackNoteSink sink, params NoteEvent[] notes)
        => new(new[] { sink }, notes, 0, 0, notes.Max(n => n.End) + 10, 1, 60, 1000, null, 1);

    private sealed class Recorder(Stopwatch watch) : IPlaybackNoteSink
    {
        public readonly List<double> Struck = new();
        public int Released;
        public void NoteOn(int channel, int pitch, int velocity) => Struck.Add(watch.Elapsed.TotalMilliseconds);
        public void NoteOff(int channel, int pitch) => Released++;
        public void KeyPressure(int channel, int pitch, int pressure) { }
    }

    [Fact]
    public void The_lift_never_passes_full_scale_and_keeps_the_order_of_loudness()
    {
        float[] samples = { 0f, 0.05f, -0.05f, 0.2f, 0.3f, -0.6f, 2f };
        PluginInstrumentOutput.Lift(samples);
        Assert.Equal(0.2f, samples[1], 3);
        Assert.Equal(-0.2f, samples[2], 3);
        Assert.All(samples, sample => Assert.InRange(sample, -1f, 1f));
        Assert.True(samples[3] < samples[4] && samples[4] < samples[6]);
    }

    // ── the plug-in itself ──────────────────────────────────────────────────────

    /// <summary>
    /// The whole way, in real time: a violin and a cello through SynfulOrchestra beside another
    /// destination, the plug-in's sound read as the sound output reads it. Each of its notes
    /// sounds when the other destination is sent the same note.
    /// </summary>
    [Fact]
    public void SynfulOrchestra_sounds_together_with_everything_else_and_stops_at_once()
    {
        if (new SynfulOrchestraInstaller().FindPlugin() is not { } path) return;
        TestApplication.RunOnApplicationThread(() =>
        {
            var plugin = PluginInstrumentOutput.Instance;
            plugin.Want(path);
            Assert.True(plugin.EnsureLoaded(), plugin.LoadError);
            Assert.True(plugin.IsSynfulOrchestra);

            var watch = Stopwatch.StartNew();
            using var output = new SoundOutput(plugin, watch);
            var others = new Recorder(watch);
            var notes = new[] { new NoteEvent(67, 0, 90, 200, 900), new NoteEvent(43, 1, 90, 1500, 9000) };
            var sinks = new List<IPlaybackNoteSink> { others, plugin };
            var synful = SynfulOrchestraPlayback.Take(sinks, notes, piece: null);
            Assert.NotNull(synful);
            Assert.Equal(new IPlaybackNoteSink[] { others }, sinks);

            var scheduler = new PlaybackNoteScheduler(sinks.ToArray(), notes, 0, 0, 9500, 1, 60, 1000, null, 1);
            synful!.Join(scheduler, Array.Empty<PlaybackNoteScheduler.ModWheelLane>());
            double play = watch.Elapsed.TotalMilliseconds;
            scheduler.Start();
            Thread.Sleep(2300);

            Assert.Equal(2, others.Struck.Count);
            // The first note is written 200 ms from the start, and nothing is waited for.
            Assert.InRange(others.Struck[0] - play, 195, 400);
            foreach (double struck in others.Struck)
                Assert.InRange(output.FirstSoundAfter(struck - 250) - struck, -40, 90);

            double stopped = watch.Elapsed.TotalMilliseconds;
            Assert.True(output.LoudestBetween(stopped - 200, stopped) > 0.01);
            scheduler.Stop();
            Thread.Sleep(1300);
            Assert.True(output.LoudestBetween(stopped + 80, stopped + 1300) < 0.001, "it sounded on after Stop");
            Assert.False(plugin.PlaysAhead);
        });
    }

    [Fact]
    public void A_single_note_outside_playback_sounds_at_once()
    {
        if (new SynfulOrchestraInstaller().FindPlugin() is not { } path) return;
        TestApplication.RunOnApplicationThread(() =>
        {
            var plugin = PluginInstrumentOutput.Instance;
            plugin.Want(path);
            Assert.True(plugin.EnsureLoaded(), plugin.LoadError);
            Assert.True(plugin.GiveSynfulOrchestra(new Dictionary<int, SynfulInstrument> { [3] = new("Oboe", 68) }, lookAhead: false, anew: false));
            var watch = Stopwatch.StartNew();
            using var output = new SoundOutput(plugin, watch);
            Thread.Sleep(50);
            double struck = watch.Elapsed.TotalMilliseconds;
            plugin.NoteOn(3, 72, 80);
            Thread.Sleep(400);
            plugin.NoteOff(3, 72);
            Assert.InRange(output.FirstSoundAfter(struck - 20) - struck, -20, 90);
        });
    }

    /// <summary>
    /// Makes the two listening pieces and plays the first 20 seconds of each through the
    /// plug-in, its loudness written to the test's output. Does nothing unless SYNFUL_PIECE
    /// names a piece in four voices and SYNFUL_LISTENING the folder for the two.
    /// </summary>
    [Fact]
    public void Makes_the_listening_pieces()
    {
        if (Environment.GetEnvironmentVariable("SYNFUL_PIECE") is not { Length: > 0 } piece) return;
        string folder = Environment.GetEnvironmentVariable("SYNFUL_LISTENING")!;
        string plugIn = new SynfulOrchestraInstaller().FindPlugin()!;
        int[] winds = { 68, 71, 70, 70 }; // oboe, clarinet, two bassoons
        foreach (var (name, programs) in new[] { ("01 With strings", null), ("02 With woodwinds", winds) })
        {
            var composition = CompositionFileService.Load(piece).Composition;
            (composition.SoundfontOutputEnabled, composition.MidiOutputEnabled, composition.PluginOutputEnabled) = (false, false, true);
            var staves = StaffMidiNumbers.SoundingChannels(composition);
            foreach (var (staff, channel) in staves)
            {
                var metadata = composition.GetChannelMetadata(staff)!;
                if (programs == null) continue;
                metadata.Parameters["MidiProgram"] = programs[channel];
                if (metadata.Parameters.TryGetValue("ChannelResourceId", out var id) && id is int resource
                    && composition.ChannelResources.Find(resource) is { } entry) entry.MidiProgram = programs[channel];
            }
            string file = System.IO.Path.Combine(folder, name + ".zycomp");
            CompositionFileService.Save(composition, file);

            var opened = CompositionFileService.Load(file).Composition;
            Assert.Equal(new PlaybackOutputs(false, false, true),
                new PlaybackOutputs(opened.SoundfontOutputEnabled, opened.MidiOutputEnabled, opened.PluginOutputEnabled));
            var notes = opened.Measures.SelectMany(m => m.GetAllEvents()).SoundingNotes().Where(n => n.MetricChronons > 0 && staves.ContainsKey(n.Channel))
                .Select(n => new NoteEvent(n.MidiNoteNum, staves[n.Channel], n.EffectiveVelocity, (long)n.AbsoluteStartTime,
                    (long)(n.AbsoluteStartTime + n.MetricChronons!.Value), AftertouchCurveSnapshot.FromNote(n, n.EffectiveVelocity)))
                .OrderBy(n => n.Start).ToArray();
            foreach (var voice in notes.GroupBy(n => n.Channel).OrderBy(g => g.Key))
                report.WriteLine($"{name}: MIDI number {voice.Key + 1}, notes {voice.Min(n => n.Pitch)} to {voice.Max(n => n.Pitch)}, {voice.Count()} notes, velocity {voice.Min(n => n.Velocity)} to {voice.Max(n => n.Velocity)}, with curve {voice.Count(n => n.Curve != null)}");
            TestApplication.RunOnApplicationThread(() =>
            {
                var plugin = PluginInstrumentOutput.Instance;
                plugin.Want(plugIn);
                Assert.True(plugin.EnsureLoaded(), plugin.LoadError);
                var sinks = new List<IPlaybackNoteSink> { plugin };
                var synful = SynfulOrchestraPlayback.Take(sinks, notes, opened)!;
                report.WriteLine(name + ": " + string.Join(", ", SynfulOrchestraPlayback.InstrumentsOf(opened, Array.Empty<(int, int)>()).Select(i => $"{i.Key + 1} {i.Value.Name}")));
                double crotchet = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
                var scheduler = new PlaybackNoteScheduler(sinks.ToArray(), notes, 0, 0, (long)opened.TotalDuration, 60000.0 / (opened.Tempo * crotchet), opened.Tempo, crotchet, null, 1);
                synful.Join(scheduler, Array.Empty<PlaybackNoteScheduler.ModWheelLane>());
                var watch = Stopwatch.StartNew();
                using var sound = new SoundOutput(plugin, watch);
                scheduler.Start();
                Thread.Sleep(20000);
                scheduler.Stop();
                report.WriteLine($"{name}: tempo {opened.Tempo}; first sound {sound.FirstSoundAfter(0):0} ms after Play; loudest {sound.LoudestBetween(0, 20000):0.00}; loudest of each second: "
                    + string.Join(" ", Enumerable.Range(1, 18).Select(s => sound.LoudestBetween(s * 1000, s * 1000 + 1000).ToString("0.00"))));
            });
        }
    }

    /// <summary>Reads the plug-in's sound at the rate a sound output does, and keeps how loud each block was, and when.</summary>
    private sealed class SoundOutput : IDisposable
    {
        private readonly List<(double At, double Loudest)> _blocks = new();
        private readonly Thread _thread;
        private volatile bool _done;

        public SoundOutput(IAddedMixSource source, Stopwatch watch)
        {
            _thread = new Thread(() =>
            {
                const int Frames = PluginInstrumentOutput.BlockFrames;
                double begun = watch.Elapsed.TotalMilliseconds, blockMs = 1000.0 * Frames / PluginInstrumentOutput.SampleRate;
                var left = new float[Frames];
                var right = new float[Frames];
                for (int block = 0; !_done; block++)
                {
                    while (watch.Elapsed.TotalMilliseconds < begun + block * blockMs) Thread.Sleep(1);
                    Array.Clear(left);
                    Array.Clear(right);
                    source.AddInto(left, right, Frames);
                    lock (_blocks) _blocks.Add((begun + block * blockMs, left.Max(sample => (double)Math.Abs(sample))));
                }
            }) { IsBackground = true, Priority = ThreadPriority.AboveNormal };
            _thread.Start();
        }

        /// <summary>When a sound begins after a moment: the first block well above the one before that moment.</summary>
        public double FirstSoundAfter(double moment)
        {
            lock (_blocks)
            {
                double quiet = _blocks.Where(b => b.At < moment).Select(b => b.Loudest).DefaultIfEmpty(0).Last();
                return _blocks.First(b => b.At >= moment && b.Loudest > Math.Max(0.002, quiet * 1.5)).At;
            }
        }

        public double LoudestBetween(double from, double to)
        {
            lock (_blocks) return _blocks.Where(b => b.At >= from && b.At <= to).Max(b => b.Loudest);
        }

        public void Dispose()
        {
            _done = true;
            _thread.Join();
        }
    }
}
