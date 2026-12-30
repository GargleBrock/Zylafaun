using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using NFluidsynth;
using System.Runtime.InteropServices;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Native;
using Zylafaun.Services.Playback;
using Zylafaun.Services.Playback.Convolution;
using Zylafaun.Services.Settings;
using Zylafaun.Services.Tuning;

namespace Zylafaun.Services
{
    /// <summary>
    /// FluidSynth-based soundfont player with NAudio output.
    /// Provides high-quality MIDI synthesis using SF2 soundfonts.
    /// </summary>
    public class SoundfontPlayer : IDisposable, Playback.IPlaybackNoteSink
    {
        /// <summary>
        /// The channels each stop's synthesizer has: 48, one for each MIDI number
        /// a staff can hold (D281 fourth amendment), so every staff of a
        /// composition sounds on a channel of its own. Callers that are not
        /// playing a composition (the studios' auditions, the click) use channels
        /// 0 to 15 as before.
        /// </summary>
        public const int ChannelCount = Midi.MidiChannelRouting.SoundingChannelCount;

        /// <summary>
        /// One stop's synthesizer and the level its audio is multiplied by before
        /// the stops are added together. <see cref="Level"/> is written while the
        /// user drags a volume slider and read by the mixing wave provider on the
        /// audio thread; a float assignment is atomic, so it needs no lock of its
        /// own and a level change never interrupts sound.
        /// </summary>
        private sealed class StopVoice
        {
            public NFluidsynth.Settings? Settings;
            public Synth? Synth;
            public ITuningController? Tuning;
            public string Name = string.Empty;
            public string Path = string.Empty;
            public float Level = 1.0f;
        }

        private readonly List<StopVoice> _voices = new();

        /// <summary>
        /// How loud the summed stops are at the output. Written while the user drags
        /// the master slider and read by the mixing wave provider on the audio
        /// thread; like a stop's own level, a float assignment is atomic, so it needs
        /// no lock and changes without interrupting sound.
        /// </summary>
        private float _masterLevel = 1.0f;

        // Written on the UI thread and read by the mixing wave provider on the audio
        // thread at every block.
        private volatile Playback.IAddedMixSource? _addedSource;

        /// <summary>
        /// A source whose sound is added to the stops' own before the reverb, or null for
        /// none (ruling D611: the plugin playback output). It is added after the master
        /// level, which is the stops' own, so the source sounds at the level it gives
        /// itself. It outlives a change of stops. The output must be running for it to be
        /// heard (<see cref="Start"/>).
        /// </summary>
        public Playback.IAddedMixSource? AddedSource
        {
            get => _addedSource;
            set => _addedSource = value;
        }

        /// <summary>
        /// The last step of one block of the mix: the summed stops are brought to the master
        /// level, the added source's sound is added, and the result is limited to full scale
        /// and written as interleaved stereo into <paramref name="interleaved"/>. A source
        /// that throws adds nothing to the block, and the stops sound on.
        /// </summary>
        internal static void FinishBlock(
            float[] mixLeft, float[] mixRight, int frames, float master,
            Playback.IAddedMixSource? added, Span<float> interleaved)
        {
            for (int i = 0; i < frames; i++)
            {
                mixLeft[i] *= master;
                mixRight[i] *= master;
            }

            if (added != null)
            {
                try { added.AddInto(mixLeft, mixRight, frames); }
                catch { /* the stops sound on without it */ }
            }

            for (int i = 0; i < frames; i++)
            {
                interleaved[i * 2] = Math.Clamp(mixLeft[i], -1f, 1f);
                interleaved[i * 2 + 1] = Math.Clamp(mixRight[i], -1f, 1f);
            }
        }

        private WaveOut? _waveOut;
        private MixingWaveProvider? _waveProvider;
        private ConvolutionReverbSampleProvider? _convolution;
        private IReverbController? _reverb;
        private Playback.MetronomeClickSampleProvider? _click;

        // Whether the output now open has been started, and when it last was. Start
        // uses them to tell an output that has stopped by itself from one not yet
        // started or started a moment ago.
        private bool _outputStarted;
        private long _outputStartedTimestamp;

        private bool _isInitialized;
        private readonly object _lock = new();

        public bool IsInitialized => _isInitialized;

        /// <summary>The first sounding stop's file. Kept for callers that name one
        /// soundfont and ask which one is loaded.</summary>
        public string? LoadedSoundfont { get; private set; }

        /// <summary>The stop set currently sounding, or null when nothing is loaded.</summary>
        public SoundfontStopSet? CurrentStopSet { get; private set; }

        /// <summary>
        /// The tuning currently sounding, or null when every key is at standard
        /// equal temperament. One tuning covers EVERY stop's synthesizer (D134 ×
        /// D135: the stops must stay in tune with each other). Set by
        /// <see cref="ApplyTuning"/> and cleared by <see cref="ClearTuning"/>. The
        /// tuning lives in the synths, so a soundfont reload loses it; the one set
        /// through <see cref="SoundInTuning"/> is put back on the new synths.
        /// </summary>
        public TuningTable? ActiveTuning { get; private set; }

        // The tuning asset the sounded material asks for (D580); null = equal temperament.
        private Models.Resources.Tunings.TuningAsset? _wantedTuning;

        /// <summary>
        /// Sounds everything from here on in <paramref name="tuning"/> (D580): the tuning of
        /// the composition or the asset being played. Null is standard equal temperament.
        /// Asked again with the same tuning it does nothing, so a caller may ask before every
        /// playback. It may be asked before the player is initialized and survives a change of
        /// soundfont. A tuning whose files cannot be read sounds as equal temperament, and the
        /// Inspector log says why.
        /// </summary>
        public void SoundInTuning(Models.Resources.Tunings.TuningAsset? tuning)
        {
            if (Equals(_wantedTuning, tuning)) return;
            _wantedTuning = tuning;
            PutWantedTuningOnSynths();
        }

        private void PutWantedTuningOnSynths()
        {
            if (!_isInitialized) return;
            if (_wantedTuning == null)
            {
                if (ActiveTuning != null) ClearTuning();
                return;
            }
            if (_wantedTuning.TryBuildTuningTable(out var table, out string? error) && table != null)
            {
                ApplyTuning(table);
                return;
            }
            if (ActiveTuning != null) ClearTuning();
            TraceLogger.LogInspectorEvent("Playback",
                $"The tuning '{_wantedTuning.ResourceNameId}' cannot be read and equal temperament sounds instead: {error}");
        }

        /// <summary>
        /// Initialize with a single soundfont file — one stop at its natural level.
        /// </summary>
        public bool Initialize(string soundfontPath)
        {
            if (!File.Exists(soundfontPath))
            {
                System.Diagnostics.Debug.WriteLine($"[SoundfontPlayer] Soundfont file not found: {soundfontPath}");
                return false;
            }
            return Initialize(SoundfontStopSet.Single(soundfontPath));
        }

        /// <summary>
        /// Initialize with a set of stops that sound together. Each stop gets its own
        /// FluidSynth synthesizer; every note is sent to all of them, and their audio
        /// is added with each stop's level applied. A stop whose file is missing is
        /// skipped rather than failing the whole set.
        /// </summary>
        public bool Initialize(SoundfontStopSet stopSet)
        {
            lock (_lock)
            {
                try
                {
                    if (stopSet == null || stopSet.IsEmpty)
                    {
                        System.Diagnostics.Debug.WriteLine("[SoundfontPlayer] No stops to sound.");
                        Cleanup();
                        return false;
                    }

                    Cleanup();

                    // Never construct an NFluidsynth object when the native library
                    // can't be loaded: its constructor throws after the managed
                    // object (with its native finalizer) is partially built, and
                    // that orphaned finalizer later crashes the process on the GC
                    // thread. Probe loadability first — this creates no finalizable
                    // managed object. (See FluidsynthNativeBootstrapper.IsAvailable.)
                    if (!FluidsynthNativeBootstrapper.IsAvailable)
                    {
                        System.Diagnostics.Debug.WriteLine("[SoundfontPlayer] FluidSynth native library unavailable; skipping initialization.");
                        System.Diagnostics.Debug.WriteLine($"[SoundfontPlayer] BaseDirectory: {AppContext.BaseDirectory}");
                        return false;
                    }

                    // The persisted reverb is read once and applied to every stop's
                    // synthesizer, so a caller never has to re-apply it per stop.
                    ReverbSettings? reverb = null;
                    try { reverb = ReverbSettings.FromSharedSettings(new SharedSettingsStore().Load()); }
                    catch (Exception reverbEx)
                    {
                        System.Diagnostics.Debug.WriteLine($"[SoundfontPlayer] Reverb load skipped: {reverbEx.Message}");
                    }

                    foreach (var stop in stopSet.Stops)
                    {
                        if (!File.Exists(stop.Path))
                        {
                            System.Diagnostics.Debug.WriteLine($"[SoundfontPlayer] Stop '{stop.Name}' file missing, skipped: {stop.Path}");
                            continue;
                        }

                        var voice = new StopVoice
                        {
                            Name = stop.Name,
                            Path = stop.Path,
                            Level = (float)SoundfontStopSet.ClampLevel(stop.Level),
                        };

                        try
                        {
                            // Force early resolution of the native library so failures surface here (not on finalizer thread).
                            voice.Settings = new NFluidsynth.Settings();
                            // ISS-256 (2026-11-11): a player never disposed leaves its synth and
                            // settings to their finalizers, which run in no fixed order; when the
                            // settings went first, the synth's delete_fluid_synth reached freed
                            // memory and the process died (0xC0000005). The settings are now
                            // released only by Cleanup, after the synth; an undisposed player
                            // leaks them instead of crashing.
                            GC.SuppressFinalize(voice.Settings);
                        }
                        catch (DllNotFoundException dllEx)
                        {
                            System.Diagnostics.Debug.WriteLine($"[SoundfontPlayer] FluidSynth native DLL load failed: {dllEx.Message}");
                            System.Diagnostics.Debug.WriteLine($"[SoundfontPlayer] BaseDirectory: {AppContext.BaseDirectory}");
                            Cleanup();
                            return false;
                        }

                        voice.Settings["synth.sample-rate"].DoubleValue = 44100;
                        voice.Settings["synth.gain"].DoubleValue = 0.5;
                        voice.Settings["synth.polyphony"].IntValue = 256;
                        // 48 channels in each stop's synthesizer, one for each MIDI
                        // number a staff can hold (D281 fourth amendment). FluidSynth's
                        // own default is 16.
                        voice.Settings["synth.midi-channels"].IntValue = ChannelCount;
                        // Enable velocity-sensitive amplitude response
                        voice.Settings["synth.dynamic-sample-loading"].IntValue = 0;

                        voice.Synth = new Synth(voice.Settings);

                        // Make polyphonic key pressure audible (D136). A default
                        // modulator reaches only voices started after it is installed,
                        // so this must happen before the first note — and it costs
                        // nothing when no note carries an aftertouch curve, because
                        // the modulator is unipolar and pressure rests at 0.
                        FluidSynthAftertouchModulator.Install(voice.Synth, stop.Name);

                        voice.Synth.LoadSoundFont(stop.Path, true);

                        // Set channel volume to maximum to allow velocity to control dynamics
                        // (CC7 = 127 means full channel volume, letting NoteOn velocity do the work)
                        for (int ch = 0; ch < ChannelCount; ch++)
                        {
                            voice.Synth.CC(ch, 7, 127);  // Channel Volume at maximum
                            voice.Synth.CC(ch, 11, 127); // Expression at maximum
                        }

                        // FluidSynth's own (Freeverb) reverb is silenced: reverb is a
                        // post-synth convolution node over the summed mix (built after
                        // the voices, below), and running both would double the wet
                        // signal. Turn each stop's unit off explicitly so nothing
                        // colours the dry feed.
                        try { voice.Synth.SetReverbOn(false); } catch { /* older synths: ignore */ }
                        // The tuning seam, one controller per stop's synthesizer
                        // (D134 × D135 at the twenty-second merge): ApplyTuning
                        // puts the same tuning on every stop, so the stops stay
                        // in tune with each other. No tuning is put on a fresh
                        // synth — which tuning a composition should sound in is
                        // not this class's decision.
                        voice.Tuning = new FluidSynthTuningController(voice.Synth, _lock);

                        _voices.Add(voice);
                    }

                    if (_voices.Count == 0)
                    {
                        System.Diagnostics.Debug.WriteLine("[SoundfontPlayer] No stop could be loaded.");
                        Cleanup();
                        return false;
                    }

                    // A fresh set of synths is at equal temperament; a caller
                    // applies a tuning with ApplyTuning.
                    ActiveTuning = null;

                    _waveProvider = new MixingWaveProvider(this, _voices, _lock);

                    // Post-synth convolution reverb behind the IReverbController
                    // seam (the ISS-080 revisit, on NAudio's ConvolutionReverbEffect
                    // since 3.0): the summed stop mix becomes an ISampleProvider,
                    // runs through the convolution node, and converts back to a
                    // wave provider for WaveOut. ONE node reverberates the whole
                    // mix — the per-stop FluidSynth reverbs are off (above). Apply
                    // the persisted (or default) reverb here so every player
                    // honours the user's setting without each call site
                    // re-applying it.
                    ISampleProvider mixSamples = new WaveToSampleProvider(_waveProvider);
                    _convolution = new ConvolutionReverbSampleProvider(mixSamples);
                    _reverb = new ConvolutionReverbController(_convolution);
                    if (reverb != null)
                    {
                        try
                        {
                            _reverb.Apply(reverb);
                            // One line saying what reverb the player actually holds —
                            // his "I can't tell that the reverb is working" report
                            // (2026-09-05) was undiagnosable because this path logged
                            // nothing anywhere he can see.
                            TraceLogger.LogInspectorEvent("Playback",
                                reverb.Enabled
                                    ? $"Reverb on: {_convolution.ImpulseResponseName}, wet {reverb.Level:0.00}, size {reverb.Size:0.00}, damping {reverb.Damping:0.00}, width {reverb.Width:0.0}"
                                    : "Reverb off (bypassed)");
                            _lastLoggedReverbEnabled = reverb.Enabled;
                        }
                        catch (Exception reverbEx)
                        {
                            System.Diagnostics.Debug.WriteLine($"[SoundfontPlayer] Reverb init skipped: {reverbEx.Message}");
                            TraceLogger.LogInspectorEvent("Playback", $"Reverb NOT applied: {reverbEx.Message}");
                        }
                    }
                    else
                    {
                        TraceLogger.LogInspectorEvent("Playback",
                            "Reverb NOT applied: settings could not be read — node bypassed");
                    }

                    // The metronome click (D315) joins after the reverb, in the same
                    // output stream, so it is dry and shares the notes' output delay.
                    _click = new Playback.MetronomeClickSampleProvider(_convolution) { Level = _clickLevel };
                    _waveOut = OpenOutput(_click);
                    _outputStarted = false;

                    _masterLevel = (float)SoundfontStopSet.ClampLevel(stopSet.MasterLevel);
                    CurrentStopSet = stopSet;
                    LoadedSoundfont = _voices[0].Path;
                    _isInitialized = true;
                    PutWantedTuningOnSynths();   // D580: a reload keeps the tuning

                    var sounding = string.Join(" + ", _voices.Select(v => $"{v.Name} at {v.Level:0.00}"))
                                   + $", master {_masterLevel:0.00}";
                    System.Diagnostics.Debug.WriteLine($"[SoundfontPlayer] Initialized with {_voices.Count} stop(s): {sounding}");
                    TraceLogger.LogInspectorEvent("Playback", $"Stops sounding: {sounding}");
                    return true;
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[SoundfontPlayer] Initialization failed: {ex.Message}");
                    Cleanup();
                    return false;
                }
            }
        }

        /// <summary>
        /// Apply a stop set to a player that is already running.
        ///
        /// <para>When the set names the same files as the one sounding, only the
        /// levels change — a multiply on the audio thread, so the user can drag a
        /// volume slider while a note is sounding and hear it move without a gap.
        /// When the files differ (a stop turned on or off, or a different file
        /// chosen) the player is rebuilt, which silences whatever was sounding.</para>
        /// </summary>
        public bool ApplyStopSet(SoundfontStopSet stopSet)
        {
            if (stopSet == null || stopSet.IsEmpty)
                return false;

            lock (_lock)
            {
                if (_isInitialized && stopSet.HasSameFilesAs(CurrentStopSet))
                {
                    for (int i = 0; i < _voices.Count && i < stopSet.Stops.Count; i++)
                        _voices[i].Level = (float)SoundfontStopSet.ClampLevel(stopSet.Stops[i].Level);
                    _masterLevel = (float)SoundfontStopSet.ClampLevel(stopSet.MasterLevel);
                    CurrentStopSet = stopSet;
                    return true;
                }
            }

            return Initialize(stopSet);
        }

        /// <summary>
        /// Set the instrument program (0-127) for a channel, on every sounding stop.
        /// </summary>
        public void SetProgram(int channel, int program)
        {
            if (!_isInitialized) return;

            lock (_lock)
            {
                channel = Math.Clamp(channel, 0, ChannelCount - 1);
                program = Math.Clamp(program, 0, 127);
                foreach (var voice in _voices)
                {
                    try
                    {
                        voice.Synth?.ProgramChange(channel, program);
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"[SoundfontPlayer] SetProgram error on '{voice.Name}': {ex.Message}");
                    }
                }
            }
        }

        /// <summary>
        /// Apply reverb settings to the post-synth convolution node, which
        /// reverberates the summed mix of every sounding stop. Safe to call
        /// repeatedly (e.g. as the user drags a slider). No-op until initialized.
        /// </summary>
        public void ApplyReverb(ReverbSettings settings)
        {
            if (!_isInitialized) return;
            _reverb?.Apply(settings);
            // Log only when the on/off state changes — this method runs on every
            // slider tick of a drag, and a per-tick line would flood the Inspector.
            if (_lastLoggedReverbEnabled != settings.Enabled)
            {
                _lastLoggedReverbEnabled = settings.Enabled;
                TraceLogger.LogInspectorEvent("Playback",
                    settings.Enabled
                        ? $"Reverb on: {_convolution?.ImpulseResponseName}, wet {settings.Level:0.00}, size {settings.Size:0.00}, damping {settings.Damping:0.00}, width {settings.Width:0.0}"
                        : "Reverb off (bypassed)");
            }
        }

        /// <summary>The reverb enabled state last written to the Inspector, so state
        /// changes log once rather than on every slider tick. Null until the first log.</summary>
        private bool? _lastLoggedReverbEnabled;

        /// <summary>
        /// Put a tuning on every channel, so each MIDI key sounds the pitch the tuning
        /// gives it instead of its equal-tempered one. Notes already sounding are
        /// retuned rather than left at the old pitch. Safe to call repeatedly. No-op
        /// until initialized.
        /// </summary>
        /// <param name="table">
        /// The 128 pitches to sound, normally built from a Scala scale file by
        /// <see cref="ScalaTuningBuilder"/>. Keys the table reports unmapped stop
        /// sounding: <see cref="NoteOn"/> declines to start a note on them for as long
        /// as this tuning is in force.
        /// </param>
        public void ApplyTuning(TuningTable table)
        {
            ArgumentNullException.ThrowIfNull(table);
            if (!_isInitialized) return;

            // Every stop's synthesizer takes the same tuning, so the stops
            // stay in tune with each other (D134 × D135).
            foreach (var voice in _voices.ToList())
                voice.Tuning?.Apply(table);
            ActiveTuning = table;
        }

        /// <summary>
        /// Return every channel to standard equal temperament, and let every key sound
        /// again. Notes already sounding come back with it. No-op until initialized.
        /// </summary>
        public void ClearTuning()
        {
            if (!_isInitialized) return;

            foreach (var voice in _voices.ToList())
                voice.Tuning?.Clear();
            ActiveTuning = null;
        }

        /// <summary>
        /// Sounds one metronome click (ruling D315), accented for a measure's first
        /// beat. The audio device must be running (<see cref="Start"/>); it is whenever
        /// playback is. Safe from any thread, and silent when nothing is initialized.
        /// </summary>
        public void Click(bool accented) => _click?.Click(accented);

        private float _clickLevel = 1f;

        /// <summary>
        /// How loud the metronome click is, as a multiplier (ruling D337): 1 is the
        /// level it was built at, 0 silent, 2 the most. It is kept here so that it
        /// outlives the audio device being opened again.
        /// </summary>
        public float ClickLevel
        {
            get => _clickLevel;
            set
            {
                _clickLevel = Math.Clamp(value, 0f, 2f);
                var click = _click;
                if (click != null) click.Level = _clickLevel;
            }
        }

        /// <summary>The length, in milliseconds, of one block of sound the output device asks for.</summary>
        internal const int OutputBlockMs = 20;

        /// <summary>
        /// How many blocks of sound the output device is opened with: four since
        /// 2026-12-12, three before (D253 first amendment). The fourth covers the pauses
        /// a garbage collection puts on the whole program, which no priority prevents.
        /// </summary>
        internal const int OutputBlockCount = 4;

        /// <summary>
        /// The delay, in milliseconds, between a note or click being asked for and its
        /// reaching the output device's last buffer: all the blocks the device is opened
        /// with. What the player hears is late by about this much, so a take recorded
        /// against it is early-corrected by the same amount.
        /// </summary>
        public const double OutputLatencyMs = OutputBlockMs * OutputBlockCount;

        /// <summary>
        /// Play a single MIDI note.
        /// </summary>
        public void NoteOn(int channel, int pitch, int velocity)
        {
            if (!_isInitialized) return;

            lock (_lock)
            {
                channel = Math.Clamp(channel, 0, ChannelCount - 1);
                pitch = Math.Clamp(pitch, 0, 127);
                velocity = Math.Clamp(velocity, 0, 127);

                // A Scala keyboard mapping may mark a key as sounding nothing at
                // all. FluidSynth's tuning array cannot express that — every key
                // in it must carry a pitch — so the silence is enforced here, by
                // not starting the note on any stop. The matching NoteOff stays
                // harmless: a note that never started is a no-op to stop.
                var tuning = ActiveTuning;
                if (tuning is { HasUnmappedKeys: true } && !tuning.IsMapped(pitch))
                    return;

                // Every stop sounds the note, on the SAME channel number — each stop
                // has its own synthesizer with its own 48 channels, so sounding
                // several stops costs the composition no channels at all.
                foreach (var voice in _voices)
                {
                    try
                    {
                        // Pass velocity directly to NoteOn - let the soundfont handle velocity response.
                        // DO NOT use CC7 (channel volume) here as it's a channel-level control that persists
                        // and defeats per-note velocity dynamics.
                        voice.Synth?.NoteOn(channel, pitch, velocity);
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"[SoundfontPlayer] NoteOn error on '{voice.Name}': {ex.Message}");
                    }
                }
            }
        }

        /// <summary>
        /// Send MIDI polyphonic key pressure for one sounding key, on every stop.
        ///
        /// <para>This is how a note's aftertouch curve is heard (D136): the value is
        /// the extra attenuation wanted, as
        /// <see cref="AftertouchLevels.PressureByte"/> computes it, NOT the level the
        /// curve is drawn at. 0 means "sound at the velocity it was struck with", so
        /// a key that never receives this is unaffected.</para>
        ///
        /// <para>Safe to send before the note-on: a voice reads the channel's key
        /// pressure when it starts, which was measured rather than assumed, so the
        /// first value is in force from the note's first sample.</para>
        /// </summary>
        public void KeyPressure(int channel, int pitch, int pressure)
        {
            if (!_isInitialized) return;

            lock (_lock)
            {
                channel = Math.Clamp(channel, 0, ChannelCount - 1);
                pitch = Math.Clamp(pitch, 0, 127);
                pressure = Math.Clamp(pressure, 0, 127);

                foreach (var voice in _voices)
                {
                    try
                    {
                        voice.Synth?.KeyPressure(channel, pitch, pressure);
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"[SoundfontPlayer] KeyPressure error on '{voice.Name}': {ex.Message}");
                    }
                }
            }
        }

        /// <summary>
        /// Stop a MIDI note on every sounding stop.
        /// </summary>
        public void NoteOff(int channel, int pitch)
        {
            if (!_isInitialized) return;

            lock (_lock)
            {
                channel = Math.Clamp(channel, 0, ChannelCount - 1);
                pitch = Math.Clamp(pitch, 0, 127);
                foreach (var voice in _voices)
                {
                    try
                    {
                        voice.Synth?.NoteOff(channel, pitch);
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"[SoundfontPlayer] NoteOff error on '{voice.Name}': {ex.Message}");
                    }
                }
            }
        }

        /// <summary>
        /// How long a started output may go without asking for sound before
        /// <see cref="Start"/> takes it as stopped and opens a new one. A running
        /// output asks for a block every 20 ms, so this is 25 of its requests missed.
        /// </summary>
        internal const double StoppedOutputLimitMs = 500.0;

        /// <summary>
        /// Opens a sound output on the computer's current default output device,
        /// reading from <paramref name="click"/>, the last stage of the chain.
        /// </summary>
        private static WaveOut OpenOutput(Playback.MetronomeClickSampleProvider click)
        {
            var waveOut = new WaveOut
            {
                // 20 ms buffers instead of the 2×50 ms of old: synthesis runs
                // as small frequent slices rather than CPU bursts that
                // compete with the WPF render thread (the ~10/s late
                // frames in ISS-009 PlaybackPerf traces), and NoteOn
                // lock-waits shrink.
                // (NAudio 3.0: BufferMilliseconds is PER BUFFER.)
                BufferMilliseconds = OutputBlockMs,
                NumberOfBuffers = OutputBlockCount
            };
            waveOut.Init(new Playback.ProAudioThreadWaveProvider(click.ToWaveProvider()));
            return waveOut;
        }

        /// <summary>
        /// True when an output that was started has stopped by itself: it no longer
        /// says it is playing, or it has asked for no sound for longer than
        /// <paramref name="limitMs"/>. An output not yet started has not stopped.
        /// </summary>
        internal static bool OutputHasStopped(bool started, bool saysPlaying, double msSinceLastAsked, double limitMs)
            => started && (!saysPlaying || msSinceLastAsked > limitMs);

        /// <summary>
        /// Start audio output playback. The output, once started, runs until
        /// <see cref="Cleanup"/> (D253). When Windows takes the output away (the
        /// screens sleeping or waking change the sound devices, and the monitors carry
        /// sound outputs of their own), the output stops asking for sound and says
        /// nothing; this method finds that, closes it, and opens a new one on the
        /// current default device (his order 2026-12-08, after an evening of silence).
        /// </summary>
        public void Start()
        {
            if (!_isInitialized || _click == null) return;

            lock (_lock)
            {
                try
                {
                    if (_waveOut != null && _outputStarted)
                    {
                        long lastAsked = Math.Max(_click.LastReadTimestamp, _outputStartedTimestamp);
                        double silentMs = (System.Diagnostics.Stopwatch.GetTimestamp() - lastAsked)
                                          * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                        bool saysPlaying = _waveOut.PlaybackState == PlaybackState.Playing;
                        if (!OutputHasStopped(true, saysPlaying, silentMs, StoppedOutputLimitMs))
                            return;

                        TraceLogger.LogInspectorEvent("Playback",
                            saysPlaying
                                ? $"Sound output had asked for no sound for {DescribeSpan(silentMs)}; closed it and opened a new one."
                                : "Sound output had stopped by itself; closed it and opened a new one.");
                        CloseOutputAway(_waveOut);
                        _waveOut = null;
                        _outputStarted = false;
                    }

                    // No output: a new one is opened here, after a stopped one was
                    // closed above or after an earlier attempt to open one failed.
                    _waveOut ??= OpenOutput(_click);
                    _waveOut.Play();
                    _outputStarted = true;
                    _outputStartedTimestamp = System.Diagnostics.Stopwatch.GetTimestamp();
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[SoundfontPlayer] Start error: {ex.Message}");
                    TraceLogger.LogInspectorEvent("Playback", $"Sound output could not be started: {ex.Message}");
                }
            }
        }

        /// <summary>
        /// Stops and closes an output that has stopped working, on a worker thread: a
        /// device Windows has taken away may not answer promptly, and the window must
        /// not wait on it. A failure is written to the Inspector log; the output is
        /// abandoned either way.
        /// </summary>
        private static void CloseOutputAway(WaveOut output)
        {
            Task.Run(() =>
            {
                try { output.Stop(); }
                catch { /* a device taken away may refuse the stop; closing it follows */ }
                try { output.Dispose(); }
                catch (Exception ex)
                {
                    TraceLogger.LogInspectorEvent("Playback", $"The stopped sound output could not be closed: {ex.Message}");
                }
            });
        }

        private static string DescribeSpan(double ms) =>
            ms < 60_000 ? $"{ms / 1000.0:0.0} s"
            : ms < 3_600_000 ? $"{ms / 60_000.0:0} min"
            : $"{ms / 3_600_000.0:0.0} h";

        /// <summary>
        /// End every sounding note, leaving the audio device RUNNING (his ruling D253,
        /// 2026-08-28, fix option 1b): each note gets its release, and the reverb rings
        /// out by itself.
        ///
        /// <para>Before D253 this method also halted the output device
        /// (<c>_waveOut.Stop()</c>). Halting the device stops all rendering mid-buffer,
        /// which cut the releases and the reverb ring at the end of a piece — and did
        /// not destroy the releasing voices: they froze inside the synthesizers, and
        /// the next <see cref="Start"/> rendered their remainder as a brief fragment of
        /// old notes under the new playback's opening (his report of 2026-08-27, both
        /// items). The device, once started, now runs until <see cref="Cleanup"/> —
        /// the only place that halts a working device (<see cref="Start"/> closes one
        /// only after it has stopped by itself). Rendering silence between playbacks
        /// is the accepted cost.</para>
        /// </summary>
        public void Stop()
        {
            AllNotesOff();
        }

        /// <summary>
        /// Silence all notes but keep the audio engine running.
        /// Use this for seek/reset during timer-based playback.
        /// </summary>
        public void AllNotesOff()
        {
            if (!_isInitialized) return;

            lock (_lock)
            {
                foreach (var voice in _voices)
                {
                    try
                    {
                        if (voice.Synth == null) continue;
                        for (int ch = 0; ch < ChannelCount; ch++)
                            voice.Synth.AllNotesOff(ch);
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"[SoundfontPlayer] AllNotesOff error on '{voice.Name}': {ex.Message}");
                    }
                }
            }
        }

        /// <summary>
        /// Play a short preview of a single note (fire-and-forget NoteOff after delay).
        /// Starts the audio engine if not already running.
        /// </summary>
        public void PlayNotePreview(int pitch, int velocity = 80, int channel = 0, int durationMs = 200)
        {
            if (!_isInitialized) return;

            Start();
            NoteOn(channel, pitch, velocity);

            Task.Delay(durationMs).ContinueWith(_ =>
            {
                try { NoteOff(channel, pitch); }
                catch { }
            });
        }

        /// <summary>
        /// Play a melody sequence asynchronously.
        /// </summary>
        /// <param name="pitches">MIDI pitch values (0-127)</param>
        /// <param name="noteDurationMs">Duration of each note in milliseconds</param>
        /// <param name="channel">MIDI channel (0-15)</param>
        /// <param name="velocity">Note velocity (0-127)</param>
        /// <param name="cancellationToken">Token to cancel playback</param>
        /// <param name="onNoteStart">Called with a note's index (in playing
        /// order) just as that note begins to sound; null for no reporting —
        /// the same contract <see cref="PlayScheduledAsync"/> already uses.</param>
        public async Task PlayMelodyAsync(
            IEnumerable<int> pitches,
            int noteDurationMs = 500,
            int channel = 0,
            int velocity = 80,
            CancellationToken cancellationToken = default,
            Action<int>? onNoteStart = null)
        {
            if (!_isInitialized) return;

            Start();

            int index = -1;
            foreach (var pitch in pitches)
            {
                index++;
                if (cancellationToken.IsCancellationRequested)
                    break;

                onNoteStart?.Invoke(index);
                NoteOn(channel, pitch, velocity);
                await Task.Delay(noteDurationMs, cancellationToken);
                NoteOff(channel, pitch);
            }
        }

        /// <summary>
        /// Play a sequence of scheduled notes.
        /// </summary>
        /// <param name="notes">The sequence of notes to play.</param>
        /// <param name="cancellationToken">Token to observe while waiting for the task to complete.</param>
        /// <param name="onNoteStart">Called with a note's index (in start-time order)
        /// just as that note begins to sound; null for no reporting.</param>
        /// <param name="stopWhenDone">True (the default) ends any still-sounding notes
        /// when the sequence ends. Since D253 the device keeps running either way and
        /// the reverb tail always rings out; the flag now only decides whether a
        /// leftover note is released at the end (each scheduled note has its own
        /// note-off, so ordinarily there is none).</param>
        /// <remarks>
        /// This method allows you to play overlapping notes according to their scheduled times.
        /// </remarks>
        public async Task PlayScheduledAsync(
            IEnumerable<ScheduledNote> notes,
            CancellationToken cancellationToken = default,
            Action<int>? onNoteStart = null,
            bool stopWhenDone = true)
        {
            if (!_isInitialized) return;

            var noteList = notes
                .Where(n => n.Duration > TimeSpan.Zero)
                .OrderBy(n => n.StartOffset)
                .ToList();

            if (noteList.Count == 0) return;

            Start();

            var start = DateTime.UtcNow;
            var offTasks = new List<Task>(capacity: noteList.Count);
            var retriggerGap = TimeSpan.FromMilliseconds(10);
            var lastByChannelPitch = new Dictionary<(int Channel, int Pitch), (TimeSpan Start, TimeSpan End)>();

            try
            {
                int noteIndex = -1;
                foreach (var note in noteList)
                {
                    noteIndex++;
                    if (cancellationToken.IsCancellationRequested)
                        break;

                    var now = DateTime.UtcNow;
                    var elapsed = now - start;
                    var wait = note.StartOffset - elapsed;
                    if (wait > TimeSpan.Zero)
                    {
                        await Task.Delay(wait, cancellationToken);
                    }

                    var key = (note.Channel, note.Pitch);
                    if (lastByChannelPitch.TryGetValue(key, out var last)
                        && note.StartOffset >= last.End
                        && note.StartOffset - last.End <= retriggerGap)
                    {
                        NoteOff(note.Channel, note.Pitch);
                        await Task.Delay(retriggerGap, cancellationToken);
                    }

                    onNoteStart?.Invoke(noteIndex);
                    NoteOn(note.Channel, note.Pitch, note.Velocity);
                    lastByChannelPitch[key] = (note.StartOffset, note.StartOffset + note.Duration);

                    // Capture for the closure
                    var capturedNote = note;
                    offTasks.Add(Task.Run(async () =>
                    {
                        try
                        {
                            await Task.Delay(capturedNote.Duration, CancellationToken.None);
                            NoteOff(capturedNote.Channel, capturedNote.Pitch);
                        }
                        catch
                        {
                            // Swallow — synth may already be stopped/disposed
                        }
                    }));
                }

                await Task.WhenAll(offTasks);
            }
            catch (OperationCanceledException)
            {
                // Cancelled during note scheduling — fall through to Stop
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[SoundfontPlayer] PlayScheduledAsync error: {ex.Message}");
            }
            finally
            {
                if (stopWhenDone)
                    Stop();
            }
        }

        private void Cleanup()
        {
            // Silence all sounding notes before tearing down the synth.
            Stop();

            _isInitialized = false;

            // Signal the wave provider to stop calling into FluidSynth before we tear down.
            _waveProvider?.Shutdown();

            _waveOut?.Stop();
            _waveOut?.Dispose();
            _waveOut = null;
            _outputStarted = false;

            _waveProvider = null;

            // Drop the reverb controller and its convolution node before the mix
            // provider and synths they sit downstream of are torn down.
            _reverb = null;
            _convolution = null;

            foreach (var voice in _voices)
            {
                // Drop the tuning controller before the synth it references is
                // torn down. The tuning itself lived in that synth, so it goes
                // with it.
                voice.Tuning = null;

                voice.Synth?.Dispose();
                voice.Synth = null;

                voice.Settings?.Dispose();
                voice.Settings = null;
            }
            _voices.Clear();
            ActiveTuning = null;

            LoadedSoundfont = null;
            CurrentStopSet = null;
        }

        public void Dispose()
        {
            Cleanup();
        }

        /// <summary>
        /// Custom wave provider that reads audio samples from FluidSynth.
        /// Shares the outer player's lock to serialise with NoteOn/NoteOff/AllNotesOff.
        /// </summary>
        private class MixingWaveProvider : IWaveProvider
        {
            private readonly List<StopVoice> _voices;
            private readonly object _synthLock;
            private readonly float[] _leftBuffer;
            private readonly float[] _rightBuffer;
            private readonly float[] _mixLeft;
            private readonly float[] _mixRight;
            private volatile bool _shutdown;

            public WaveFormat WaveFormat { get; }

            // Held so the master level is read fresh on every block: the user drags
            // the master slider on the UI thread while this runs on the audio thread.
            private readonly SoundfontPlayer _owner;

            public MixingWaveProvider(SoundfontPlayer owner, List<StopVoice> voices, object synthLock)
            {
                _owner = owner;
                _voices = voices;
                _synthLock = synthLock;
                WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(44100, 2);
                _leftBuffer = new float[512];
                _rightBuffer = new float[512];
                _mixLeft = new float[512];
                _mixRight = new float[512];
            }

            public void Shutdown() => _shutdown = true;

            public int Read(Span<byte> buffer)
            {
                if (_shutdown)
                {
                    buffer.Clear();
                    return buffer.Length;
                }

                // The byte span viewed as the interleaved stereo floats it carries
                // (IEEE-float format, 8 bytes per frame). Writing through this view
                // replaces the former staging buffer + Buffer.BlockCopy step.
                var outSamples = MemoryMarshal.Cast<byte, float>(buffer);

                int samplesNeeded = buffer.Length / 8;
                int samplesRead = 0;

                while (samplesRead < samplesNeeded)
                {
                    if (_shutdown)
                    {
                        outSamples.Slice(samplesRead * 2).Clear();
                        samplesRead = samplesNeeded;
                        break;
                    }

                    int samplesToRead = Math.Min(512, samplesNeeded - samplesRead);

                    lock (_synthLock)
                    {
                        if (_shutdown) break;
                        try
                        {
                            // Render each stop in turn and add it into the mix at
                            // its own level. Reading Level here rather than caching
                            // it is what lets a volume slider move while a note is
                            // sounding: the next block already carries the new value.
                            Array.Clear(_mixLeft, 0, samplesToRead);
                            Array.Clear(_mixRight, 0, samplesToRead);

                            foreach (var voice in _voices)
                            {
                                var synth = voice.Synth;
                                if (synth == null) continue;

                                float level = voice.Level;
                                if (level <= 0f) continue;

                                synth.WriteSampleFloat(samplesToRead, _leftBuffer, 0, 1, _rightBuffer, 0, 1);
                                for (int i = 0; i < samplesToRead; i++)
                                {
                                    _mixLeft[i] += _leftBuffer[i] * level;
                                    _mixRight[i] += _rightBuffer[i] * level;
                                }
                            }
                        }
                        catch
                        {
                            buffer.Clear();
                            return buffer.Length;
                        }
                    }

                    // Several stops adding together can exceed the full-scale range
                    // that one alone never reaches, so the sum is limited here. The
                    // limit only engages on peaks; it is a guard against a harsh
                    // wrap-around, not a level control.
                    //
                    // The master level is applied HERE, to the summed float mix and
                    // before that conversion. Summing in floating point is lossless
                    // however far past 1.0 it goes, so scaling at this point removes
                    // the overload outright — it is not quietening something already
                    // spoiled. The clamp below is only the last-resort guard for a
                    // master set high enough to overload anyway.
                    //
                    // The added source (D611, the plugin output) is read here, outside
                    // the synth lock, so a note sent to the stops never waits on it.
                    FinishBlock(_mixLeft, _mixRight, samplesToRead, _owner._masterLevel,
                        _owner._addedSource, outSamples.Slice(samplesRead * 2, samplesToRead * 2));

                    samplesRead += samplesToRead;
                }

                return samplesRead * 8;
            }
        }
    }
}
