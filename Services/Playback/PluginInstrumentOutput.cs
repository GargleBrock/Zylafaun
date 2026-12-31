using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NAudio.Vst3;
using Zylafaun.Services.Infrastructure;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Playback
{
    /// <summary>
    /// The plugin playback output (ruling D611): one VST3 instrument plugin, loaded inside
    /// the program, that playback sends its notes to. It is the third destination beside the
    /// soundfont engine and MIDI out, with an on/off toggle of its own in the composition.
    /// The plugin's sound is added to the soundfont engine's before the reverb
    /// (<see cref="IAddedMixSource"/>), so both leave by the one sound output.
    ///
    /// <para>It is an <see cref="IExternalNoteSink"/>: the plugin is an instrument this
    /// program knows nothing about, so it is sent what MIDI out is sent, the note's own
    /// velocity, and a channel's mod wheel and Expression.</para>
    ///
    /// <para>What it does now, the first stage: notes with velocity, the mod wheel and
    /// Expression, on the 16 MIDI channels of one plugin. The staves with MIDI numbers 1 to
    /// 16 sound; those numbered 17 to 48 are not sent. Key pressure is not sent. The plugin
    /// sounds as it starts: its own window cannot be opened from here yet, and nothing of
    /// its state is saved with a composition (ISS-280).</para>
    ///
    /// <para>Which plugin is this computer's setting
    /// (<see cref="Settings.SharedSettings.PluginInstrumentPath"/>), never a composition's:
    /// another user may not have it. It is loaded when it is first needed, on the UI
    /// thread, which a plugin expects of its host.</para>
    ///
    /// <para>One instance for the whole application. The note calls come from the playback
    /// scheduler's thread, never wait, and never throw.</para>
    /// </summary>
    public sealed class PluginInstrumentOutput : IExternalNoteSink, IAddedMixSource, ILookAhead, IDisposable
    {
        public static PluginInstrumentOutput Instance { get; } = new();

        /// <summary>The MIDI channels one plugin has: 16.</summary>
        public const int ChannelCount = Midi.MidiChannelRouting.ChannelsPerPort;

        /// <summary>The sample rate the plugin is run at: the soundfont engine's.</summary>
        internal const int SampleRate = 44100;

        /// <summary>The most frames asked of the plugin at once: the mixer's own block.</summary>
        internal const int BlockFrames = 512;

        /// <summary>A plugin found in the folders Windows keeps VST3 plugins in.</summary>
        public sealed record InstalledPlugin(string Name, string Path);

        // Held by the audio thread while it reads the plugin, and by an unloading while it
        // takes the plugin away, so the plugin is never closed under a reading.
        private readonly object _renderGate = new();

        private Vst3Module? _module;
        private volatile Vst3Plugin? _plugin;
        private volatile Vst3ControllerRouting? _controllers;
        private Vst3InstrumentSampleProvider? _source;   // read and written under _renderGate
        private float[] _block = Array.Empty<float>();   // the same
        private int _outputChannels;                     // the same

        private string? _wantedPath;
        private string? _loadedPath;
        private string? _failedPath;
        private string? _lastSaid;
        private WeakReference<SoundfontPlayer>? _soundsThrough;

        // SynfulOrchestra alone (ruling D612): its state as it was loaded, what it was given last,
        // and whether it looks ahead now.
        private const string SynfulOrchestra = "SynfulOrchestra";
        private byte[]? _stateAsLoaded;
        private IReadOnlyDictionary<int, SynfulInstrument>? _given;
        private volatile bool _looksAhead;
        private bool _hasVibrato = true;                 // what was given last
        private volatile IReadOnlyDictionary<int, int>? _synfulChannelOf;
        private volatile bool _isSynful;

        private PluginInstrumentOutput() { }

        /// <summary>
        /// The plugins installed on this computer, by name: every .vst3 in the folders
        /// Windows keeps them in. Found by looking at the folders; none is loaded.
        /// </summary>
        public static IReadOnlyList<InstalledPlugin> InstalledPlugins()
        {
            try
            {
                return Vst3PluginScanner.EnumerateInstalled()
                    .Select(found => new InstalledPlugin(found.Name, found.Path))
                    .OrderBy(found => found.Name, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
            catch { return Array.Empty<InstalledPlugin>(); }
        }

        /// <summary>The plugin file wanted, or null for none. Set by <see cref="Want"/>.</summary>
        public string? WantedPath => _wantedPath;

        /// <summary>The plugin file loaded now, or null.</summary>
        public string? LoadedPath => _loadedPath;

        /// <summary>The loaded plugin's own name, or null.</summary>
        public string? LoadedName { get; private set; }

        /// <summary>Why the wanted plugin could not be loaded, or null.</summary>
        public string? LoadError { get; private set; }

        public bool IsLoaded => _plugin != null;

        private long _framesRead;

        /// <summary>
        /// How many frames of the plugin's sound have been added to a mix since the program
        /// started. It rises by 44,100 a second while the plugin sounds through a running
        /// sound output, and stands still otherwise.
        /// </summary>
        public long FramesRead => Interlocked.Read(ref _framesRead);

        /// <summary>
        /// Names the plugin file to use, null or blank for none. Nothing is loaded here. A
        /// different plugin that is loaded is closed. UI thread.
        /// </summary>
        public void Want(string? path)
        {
            path = string.IsNullOrWhiteSpace(path) ? null : path.Trim();
            if (SamePath(path, _wantedPath)) return;
            _wantedPath = path;
            _failedPath = null;
            LoadError = null;
            if (!SamePath(path, _loadedPath)) Unload();
        }

        /// <summary>
        /// Loads the wanted plugin when it is not loaded. It takes as long as the plugin
        /// takes to start, some seconds for a large one, so the busy box is shown. True when
        /// the plugin is loaded on return. A plugin that could not be loaded is not tried
        /// again until <see cref="Want"/> names a plugin anew; why is in
        /// <see cref="LoadError"/> and the Inspector log. UI thread.
        /// </summary>
        public bool EnsureLoaded()
        {
            string? path = _wantedPath;
            if (path == null) return false;
            if (_plugin != null && SamePath(path, _loadedPath)) return true;
            if (SamePath(path, _failedPath)) return false;

            Unload();
            var watch = Stopwatch.StartNew();
            Vst3Module? module = null;
            Vst3Plugin? plugin = null;
            try
            {
                using var work = LongRunningWork.Begin("Loading the plugin");
                if (!File.Exists(path) && !Directory.Exists(path))
                    throw new FileNotFoundException("the file is not there");

                module = Vst3Module.Load(path);
                var instrument = module.GetClasses().FirstOrDefault(c => c.IsInstrument)
                    ?? throw new InvalidOperationException("it holds no instrument");
                plugin = module.CreatePlugin(instrument, SampleRate, BlockFrames);
                var source = new Vst3InstrumentSampleProvider(plugin);
                var controllers = Vst3ControllerRouting.For(plugin);

                lock (_renderGate)
                {
                    _module = module;
                    _source = source;
                    _outputChannels = plugin.OutputChannelCount;
                    _block = new float[BlockFrames * Math.Max(1, _outputChannels)];
                }
                _controllers = controllers;
                _plugin = plugin;
                _loadedPath = path;
                LoadedName = instrument.Name;
                LoadError = null;
                _isSynful = instrument.Name.Contains(SynfulOrchestra, StringComparison.OrdinalIgnoreCase);
                _stateAsLoaded = _isSynful ? plugin.SaveState() : null;
                Say($"loaded {instrument.Name} in {watch.Elapsed.TotalSeconds:0.0} s; {controllers.Account}");
                return true;
            }
            catch (Exception ex)
            {
                try { plugin?.Dispose(); } catch { }
                try { module?.Dispose(); } catch { }
                _failedPath = path;
                LoadError = ex.Message;
                Say($"{Path.GetFileNameWithoutExtension(path)} could not be loaded: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Makes the plugin ready to sound through <paramref name="player"/>'s sound output:
        /// loads it when it is not loaded, has the player add its sound, and starts the
        /// output. False, with a line in the Inspector log, when no plugin is chosen, when it
        /// cannot be loaded, or when the player has no sound output. UI thread.
        /// </summary>
        public bool SoundThrough(SoundfontPlayer? player)
        {
            if (_wantedPath == null)
            {
                Say("Plugin is on but no plugin instrument is chosen: pick one in Settings > Audio/MIDI");
                return false;
            }
            if (player == null || !player.IsInitialized)
            {
                Say("Plugin is on but the soundfont engine has no sound output for it to sound through");
                return false;
            }
            if (!EnsureLoaded()) return false;

            if (_soundsThrough == null || !_soundsThrough.TryGetTarget(out var previous) || !ReferenceEquals(previous, player))
            {
                if (_soundsThrough != null && _soundsThrough.TryGetTarget(out var old) && ReferenceEquals(old.AddedSource, this))
                    old.AddedSource = null;
                _soundsThrough = new WeakReference<SoundfontPlayer>(player);
            }
            if (!ReferenceEquals(player.AddedSource, this)) player.AddedSource = this;
            player.Start();
            return true;
        }

        /// <summary>Ends the plugin's notes and closes it. Nothing wanted is forgotten. UI thread.</summary>
        public void Unload()
        {
            Vst3Module? module;
            Vst3Plugin? plugin = _plugin;
            _plugin = null;
            _controllers = null;
            _isSynful = _looksAhead = PlaysAhead = false;
            (_stateAsLoaded, _given, _synfulChannelOf) = (null, null, null);
            // Once this lock is left the audio thread reads the plugin no more.
            lock (_renderGate)
            {
                module = _module;
                _module = null;
                _source = null;
                _isWorkedThrough = false;
            }
            _loadedPath = null;
            LoadedName = null;
            if (plugin == null && module == null) return;

            try { plugin?.Dispose(); } catch { }
            try { module?.Dispose(); } catch { }
            Say("closed");
        }

        /// <summary>
        /// The plugin's MIDI channel (0 to 15) for a sounding channel, or null for one the
        /// plugin has no channel for: the staves with MIDI numbers 17 to 48.
        /// </summary>
        internal static int? PluginChannelOf(int soundingChannel)
            => soundingChannel is >= 0 and < ChannelCount ? soundingChannel : null;

        // SynfulOrchestra plays a staff on the channel that has its instrument. The notes of
        // playback are sent it on those channels already.
        private int? ChannelFor(int soundingChannel)
            => PlaysAhead || _synfulChannelOf is not { } channelOf ? PluginChannelOf(soundingChannel)
                : channelOf.TryGetValue(soundingChannel, out int channel) ? channel : null;

        public void NoteOn(int channel, int pitch, int velocity)
        {
            if (ChannelFor(channel) is not { } to) return;
            // SynfulOrchestra's loudness is its Expression. Playback sends it with each note; a
            // single note outside playback has only its velocity.
            if (_isSynful && !PlaysAhead) SendController(channel, 11, velocity);
            try { _plugin?.SendNoteOn(Math.Clamp(pitch, 0, 127), Math.Clamp(velocity, 1, 127) / 127f, to); }
            catch { }
        }

        public void NoteOff(int channel, int pitch)
        {
            if (ChannelFor(channel) is not { } to) return;
            try { _plugin?.SendNoteOff(Math.Clamp(pitch, 0, 127), 0f, to); }
            catch { }
        }

        /// <summary>Not sent yet (ISS-280): the hosting package has no call for it.</summary>
        public void KeyPressure(int channel, int pitch, int pressure) { }

        public void ModWheel(int channel, int value) => SendController(channel, 1, value);

        public void Expression(int channel, int value) => SendController(channel, 11, value);

        private void SendController(int channel, int controller, int value)
        {
            if (ChannelFor(channel) is not { } to) return;
            _controllers?.Send(to, controller, Math.Clamp(value, 0, 127) / 127.0);
        }

        // SynfulOrchestra is quiet: four of its strings at the velocities most notes here have, 80
        // and 90, stay under a tenth of full scale. Its sound is raised by this much, and what
        // would then pass the ceiling is bent under it, so a loud tutti does not break up.
        private const float SynfulLift = 4f, Ceiling = 0.8f;

        internal static void Lift(Span<float> samples)
        {
            for (int i = 0; i < samples.Length; i++)
            {
                float lifted = samples[i] * SynfulLift, size = Math.Abs(lifted);
                samples[i] = size <= Ceiling
                    ? lifted
                    : MathF.CopySign(Ceiling + (1 - Ceiling) * MathF.Tanh((size - Ceiling) / (1 - Ceiling)), lifted);
            }
        }

        /// <summary>True when the loaded plugin is SynfulOrchestra, which is played with its look ahead (ruling D612).</summary>
        public bool IsSynfulOrchestra => _isSynful;

        /// <summary>True while playback sends SynfulOrchestra its notes ahead of everything else.</summary>
        internal bool PlaysAhead { get; set; }

        // SynfulOrchestra's look ahead, worked through at the start of playback. The sound output
        // does not read the plugin meanwhile, or the stretch it read would be missing.
        private bool _isWorkedThrough;                   // read and written under _renderGate

        int ILookAhead.FramesPerSecond => SampleRate;
        int ILookAhead.LookAheadFrames => SampleRate * SynfulOrchestraInstruments.LookAheadMs / 1000;

        internal void BeginLookAhead()
        {
            lock (_renderGate) _isWorkedThrough = true;
        }

        void ILookAhead.WorkThrough(int frames)
        {
            lock (_renderGate) _source?.Read(_block.AsSpan(0, Math.Min(frames, BlockFrames) * Math.Max(1, _outputChannels)));
        }

        void ILookAhead.EndLookAhead()
        {
            lock (_renderGate) _isWorkedThrough = false;
        }

        /// <summary>
        /// Gives SynfulOrchestra an instrument on each channel of <paramref name="byChannel"/>,
        /// and its look ahead on or off. It falls silent at once: what sounds, and what waits in
        /// the look ahead, is gone. Takes some milliseconds. False, with a line in the Inspector
        /// log, when this version of it keeps its instruments in a way not known here. UI thread.
        /// </summary>
        /// <param name="anew">False leaves it alone when it has just these already.</param>
        /// <param name="vibrato">Whether its notes have vibrato (D612 third amendment).</param>
        /// <param name="channelOf">Which of its channels plays each sounding channel; null for its own number.</param>
        internal bool GiveSynfulOrchestra(IReadOnlyDictionary<int, SynfulInstrument> byChannel, bool lookAhead, bool anew, bool vibrato = true,
            IReadOnlyDictionary<int, int>? channelOf = null)
        {
            if (_plugin is not { } plugin || _stateAsLoaded is not { } asLoaded || !_isSynful) return false;
            _synfulChannelOf = channelOf;
            if (!anew && _looksAhead == lookAhead && _hasVibrato == vibrato && _given is { } given && given.Count == byChannel.Count
                && byChannel.All(b => given.TryGetValue(b.Key, out var has) && has == b.Value)) return true;

            if (SynfulOrchestraInstruments.State(asLoaded, byChannel, lookAhead) is not { } state)
            {
                Say("this version of SynfulOrchestra cannot be given its instruments and its look ahead: it plays as it starts");
                return false;
            }
            try
            {
                lock (_renderGate)
                {
                    // The notes sent last and not yet taken go first, so none begins afterwards.
                    _source?.Read(_block.AsSpan());
                    plugin.LoadState(state);
                }
                (_given, _looksAhead, _hasVibrato) = (byChannel, lookAhead, vibrato);
                // Its mod wheel is the depth of its vibrato, which a state it is given sets back to its own.
                if (!vibrato) foreach (int channel in byChannel.Keys) _controllers?.Send(channel, 1, 0);
                return true;
            }
            catch (Exception ex)
            {
                Say($"SynfulOrchestra did not take its instruments: {ex.Message}");
                return false;
            }
        }

        /// <summary>Silences SynfulOrchestra at once, with the music it already knows. UI thread.</summary>
        internal void SilenceSynfulOrchestra()
        {
            if (_given is { } given) GiveSynfulOrchestra(given, lookAhead: false, anew: true, _hasVibrato, _synfulChannelOf);
        }

        /// <summary>Ends every note the plugin has sounding.</summary>
        public void AllNotesOff()
        {
            try { _plugin?.AllNotesOff(); } catch { }
        }

        void IAddedMixSource.AddInto(float[] left, float[] right, int frames)
        {
            // A plugin being closed is not waited for: this block has none of its sound.
            if (!Monitor.TryEnter(_renderGate)) return;
            try
            {
                var source = _source;
                if (source == null || frames <= 0 || _isWorkedThrough) return;
                frames = Math.Min(frames, Math.Min(BlockFrames, Math.Min(left.Length, right.Length)));

                int channels = Math.Max(1, _outputChannels);
                int read = source.Read(_block.AsSpan(0, frames * channels)) / channels;
                if (_isSynful) Lift(_block.AsSpan(0, read * channels));
                if (channels == 1)
                {
                    for (int i = 0; i < read; i++)
                    {
                        left[i] += _block[i];
                        right[i] += _block[i];
                    }
                }
                else
                {
                    for (int i = 0; i < read; i++)
                    {
                        left[i] += _block[i * channels];
                        right[i] += _block[i * channels + 1];
                    }
                }
                Interlocked.Add(ref _framesRead, read);
            }
            catch (Exception ex)
            {
                // A plugin that fails while sounding is read no more; the rest plays on.
                _source = null;
                string message = ex.Message;
                Task.Run(() => Say($"the plugin failed while sounding and is silent until the program is started again: {message}"));
            }
            finally { Monitor.Exit(_renderGate); }
        }

        public void Dispose() => Unload();

        // One line for the Inspector log; the same line is not written twice running.
        private void Say(string line)
        {
            if (line == _lastSaid) return;
            _lastSaid = line;
            TraceLogger.LogInspectorEvent("Plugin", line);
        }

        private static bool SamePath(string? a, string? b)
            => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }
}
