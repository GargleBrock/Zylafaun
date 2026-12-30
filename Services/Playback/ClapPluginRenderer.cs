using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Native;

namespace Zylafaun.Services.Playback
{
    /// <summary>
    /// One note for <see cref="ClapPluginRenderer.RenderToWav"/>. Times are in
    /// seconds from the start of the render; the caller does any chronon/tempo
    /// conversion. Velocity and pressure are 0..1.
    /// </summary>
    /// <param name="StartSeconds">When the note begins.</param>
    /// <param name="DurationSeconds">How long it sounds (note-off at start + duration).</param>
    /// <param name="MidiPitch">MIDI key number 0..127.</param>
    /// <param name="Channel">0-based channel; independent aftertouch works even for
    /// equal pitch and channel, because each note gets its own serial id.</param>
    /// <param name="Velocity01">Note-on velocity, 0..1.</param>
    /// <param name="PressurePoints">Optional per-note aftertouch curve: points of
    /// (seconds after note start, pressure 0..1), in time order. The renderer
    /// interpolates linearly between points and emits one pressure event per 10 ms
    /// across the note's sounding span. Null or empty = no aftertouch sent.</param>
    public sealed record ClapRenderNote(
        double StartSeconds,
        double DurationSeconds,
        int MidiPitch,
        int Channel,
        double Velocity01,
        IReadOnlyList<(double OffsetSeconds, double Value01)>? PressurePoints = null);

    /// <summary>
    /// Offline renderer: drives a plugin instrument (Surge XT was the first target)
    /// through the native ZyClapHost.dll, which loads CLAP plugins and, since ruling
    /// D610, VST3 ones, and writes the audio to a 32-bit-float
    /// stereo WAV file. No window involved anywhere — any caller with a note list
    /// can render (ruling D78). Native diagnostics arrive in the Inspector log
    /// under the "ClapHost" category.
    /// </summary>
    public static class ClapPluginRenderer
    {
        private const int BlockFrames = 512;

        /// <summary>
        /// Renders <paramref name="notes"/> with the plugin at
        /// <paramref name="pluginPath"/> into <paramref name="outputWavPath"/>.
        /// Returns the peak absolute sample value of the rendered audio (0 =
        /// silence). Throws <see cref="InvalidOperationException"/> when the
        /// native host DLL is unavailable or the plugin fails, with the native
        /// error text in the message.
        /// </summary>
        /// <param name="tailSeconds">Extra time rendered after the last note-off
        /// so release tails are not cut.</param>
        /// <param name="presetPath">Optional path to a preset file in the plugin's
        /// native format (for Surge XT: an .fxp patch, factory library under
        /// C:\ProgramData\Surge XT\patches_factory). Null renders the plugin's
        /// startup patch. Whether aftertouch is audible depends on the chosen
        /// patch routing pressure to something.</param>
        /// <param name="pcm16">False (the default) writes 32-bit-float samples,
        /// the full-fidelity form. True writes 16-bit integer samples instead —
        /// the form System.Media.SoundPlayer accepts, used by the Plugin Patch
        /// Picker's Audition buttons.</param>
        public static float RenderToWav(
            string pluginPath,
            IReadOnlyList<ClapRenderNote> notes,
            int sampleRate,
            string outputWavPath,
            double tailSeconds = 1.0,
            string? presetPath = null,
            bool pcm16 = false)
        {
            if (!ClapHostNativeBootstrapper.IsAvailable)
                throw new InvalidOperationException(
                    "ZyClapHost.dll is not loadable from the application base directory.");
            if (sampleRate <= 0) throw new ArgumentOutOfRangeException(nameof(sampleRate));

            var events = BuildEventList(notes, sampleRate, out long totalFrames);
            totalFrames += (long)(tailSeconds * sampleRate);

            IntPtr handle = IntPtr.Zero;
            // The delegate is kept in a local that lives for the whole render, so
            // the GC cannot collect it while native code holds the pointer.
            ZyPluginHostNative.LogCallback logCallback = line =>
                TraceLogger.LogInspectorEvent("ClapHost", Marshal.PtrToStringUTF8(line) ?? "");
            ZyPluginHostNative.SetLogCallback(logCallback);
            try
            {
                Check(ZyPluginHostNative.LoadPlugin(pluginPath, out handle), handle, "LoadPlugin");
                if (presetPath is not null)
                    Check(ZyPluginHostNative.LoadPresetFile(handle, presetPath), handle, "LoadPresetFile");
                Check(ZyPluginHostNative.Initialize(handle, sampleRate, BlockFrames), handle, "Initialize");

                var wav = new float[totalFrames * 2]; // interleaved stereo
                var left = new float[BlockFrames];
                var right = new float[BlockFrames];
                float peak = 0f;
                int nextEvent = 0;

                for (long frame = 0; frame < totalFrames; frame += BlockFrames)
                {
                    uint frames = (uint)Math.Min(BlockFrames, totalFrames - frame);

                    int first = nextEvent;
                    while (nextEvent < events.Count &&
                           events[nextEvent].AbsoluteFrame < frame + frames)
                        nextEvent++;
                    int count = nextEvent - first;

                    var blockEvents = new ZyPluginHostNative.ZyHostEvent[Math.Max(count, 1)];
                    for (int i = 0; i < count; ++i)
                    {
                        blockEvents[i] = events[first + i].Native;
                        blockEvents[i].SampleOffset = (int)(events[first + i].AbsoluteFrame - frame);
                    }

                    Check(ZyPluginHostNative.ProcessBlock(
                              handle, blockEvents, count, left, right, frames),
                          handle, "ProcessBlock");

                    for (uint i = 0; i < frames; ++i)
                    {
                        wav[(frame + i) * 2] = left[i];
                        wav[(frame + i) * 2 + 1] = right[i];
                        float m = Math.Max(Math.Abs(left[i]), Math.Abs(right[i]));
                        if (m > peak) peak = m;
                    }
                }

                if (pcm16) WriteWavPcm16Stereo(outputWavPath, wav, sampleRate);
                else WriteWavFloat32Stereo(outputWavPath, wav, sampleRate);
                TraceLogger.LogInspectorEvent("ClapHost",
                    $"rendered {totalFrames} frames at {sampleRate} Hz, peak {peak:F4} -> {outputWavPath}");
                return peak;
            }
            finally
            {
                if (handle != IntPtr.Zero) ZyPluginHostNative.Destroy(handle);
                ZyPluginHostNative.SetLogCallback(null);
                GC.KeepAlive(logCallback);
            }
        }

        // ------------------------------------------------------------- events

        private readonly struct TimedEvent
        {
            public readonly long AbsoluteFrame;
            public readonly ZyPluginHostNative.ZyHostEvent Native;
            public TimedEvent(long absoluteFrame, ZyPluginHostNative.ZyHostEvent native)
            { AbsoluteFrame = absoluteFrame; Native = native; }
        }

        private static List<TimedEvent> BuildEventList(
            IReadOnlyList<ClapRenderNote> notes, int sampleRate, out long lastFrame)
        {
            var events = new List<TimedEvent>();
            lastFrame = 0;
            int noteSerial = 0;

            foreach (var note in notes)
            {
                int id = ++noteSerial;
                long onFrame = (long)(note.StartSeconds * sampleRate);
                long offFrame = (long)((note.StartSeconds + note.DurationSeconds) * sampleRate);
                if (offFrame > lastFrame) lastFrame = offFrame;

                events.Add(new TimedEvent(onFrame, new ZyPluginHostNative.ZyHostEvent
                {
                    Type = ZyPluginHostNative.EventTypeNoteOn,
                    NoteId = id,
                    Channel = (short)note.Channel,
                    Pitch = (short)note.MidiPitch,
                    Value = (float)note.Velocity01,
                }));
                events.Add(new TimedEvent(offFrame, new ZyPluginHostNative.ZyHostEvent
                {
                    Type = ZyPluginHostNative.EventTypeNoteOff,
                    NoteId = id,
                    Channel = (short)note.Channel,
                    Pitch = (short)note.MidiPitch,
                    Value = 0f,
                }));

                var points = note.PressurePoints;
                if (points is { Count: > 0 })
                {
                    for (double t = 0; t < note.DurationSeconds; t += 0.010)
                    {
                        double value = InterpolatePressure(points, t);
                        events.Add(new TimedEvent(
                            onFrame + (long)(t * sampleRate),
                            new ZyPluginHostNative.ZyHostEvent
                            {
                                Type = ZyPluginHostNative.EventTypePressure,
                                NoteId = id,
                                Channel = (short)note.Channel,
                                Pitch = (short)note.MidiPitch,
                                Value = (float)value,
                            }));
                    }
                }
            }

            events.Sort((a, b) => a.AbsoluteFrame.CompareTo(b.AbsoluteFrame));
            return events;
        }

        private static double InterpolatePressure(
            IReadOnlyList<(double OffsetSeconds, double Value01)> points, double t)
        {
            if (t <= points[0].OffsetSeconds) return points[0].Value01;
            for (int i = 1; i < points.Count; ++i)
            {
                if (t <= points[i].OffsetSeconds)
                {
                    double span = points[i].OffsetSeconds - points[i - 1].OffsetSeconds;
                    double frac = span <= 0 ? 1.0 : (t - points[i - 1].OffsetSeconds) / span;
                    return points[i - 1].Value01 +
                           frac * (points[i].Value01 - points[i - 1].Value01);
                }
            }
            return points[^1].Value01;
        }

        private static void Check(int status, IntPtr handle, string operation)
        {
            if (status == 0) return;
            string detail = "";
            if (handle != IntPtr.Zero)
            {
                var buffer = new byte[1024];
                int len = ZyPluginHostNative.GetLastError(handle, buffer, buffer.Length);
                detail = System.Text.Encoding.UTF8.GetString(
                    buffer, 0, Math.Min(len, buffer.Length - 1));
            }
            throw new InvalidOperationException(
                $"Plugin host {operation} failed (status {status}): {detail}");
        }

        // ------------------------------------------------------------- WAV out

        private static void WriteWavPcm16Stereo(string path, float[] interleaved, int sampleRate)
        {
            using var stream = new FileStream(path, FileMode.Create, FileAccess.Write);
            using var writer = new BinaryWriter(stream);
            int dataBytes = interleaved.Length * sizeof(short);
            writer.Write("RIFF"u8);
            writer.Write(4 + 8 + 16 + 8 + dataBytes);
            writer.Write("WAVE"u8);
            writer.Write("fmt "u8);
            writer.Write(16);
            writer.Write((short)1);                       // integer PCM
            writer.Write((short)2);                       // stereo
            writer.Write(sampleRate);
            writer.Write(sampleRate * 2 * sizeof(short)); // byte rate
            writer.Write((short)(2 * sizeof(short)));     // block align
            writer.Write((short)16);                      // bits per sample
            writer.Write("data"u8);
            writer.Write(dataBytes);
            foreach (float sample in interleaved)
            {
                float clamped = Math.Clamp(sample, -1f, 1f);
                writer.Write((short)Math.Round(clamped * short.MaxValue));
            }
        }

        private static void WriteWavFloat32Stereo(string path, float[] interleaved, int sampleRate)
        {
            using var stream = new FileStream(path, FileMode.Create, FileAccess.Write);
            using var writer = new BinaryWriter(stream);
            int dataBytes = interleaved.Length * sizeof(float);
            writer.Write("RIFF"u8);
            writer.Write(4 + 8 + 16 + 8 + dataBytes);
            writer.Write("WAVE"u8);
            writer.Write("fmt "u8);
            writer.Write(16);
            writer.Write((short)3);                      // IEEE float
            writer.Write((short)2);                      // stereo
            writer.Write(sampleRate);
            writer.Write(sampleRate * 2 * sizeof(float)); // byte rate
            writer.Write((short)(2 * sizeof(float)));    // block align
            writer.Write((short)32);                     // bits per sample
            writer.Write("data"u8);
            writer.Write(dataBytes);
            foreach (float sample in interleaved)
                writer.Write(sample);
        }
    }

    /// <summary>
    /// The raw C ABI of ZyClapHost.dll. Mirrors
    /// native/ClapHost/src/zy_plugin_host_abi.h exactly — a change there is a
    /// change here in the same commit (ruling D238: the signatures are
    /// format-neutral; nothing here names CLAP).
    /// </summary>
    internal static class ZyPluginHostNative
    {
        public const int EventTypeNoteOn = 1;
        public const int EventTypeNoteOff = 2;
        public const int EventTypePressure = 3;        // per-note aftertouch
        public const int EventTypeChannelPressure = 4; // whole-channel aftertouch;
                                                       // NoteId and Pitch ignored.
                                                       // Nothing in the renderer
                                                       // emits it yet — sending it
                                                       // in real renders is his
                                                       // open decision.
        public const int EventTypeController = 5;      // a MIDI controller: Pitch is its
                                                       // number, Value 0..1; NoteId ignored.
        public const int EventTypeProgramChange = 6;   // Pitch is the program; NoteId and
                                                       // Value ignored. The renderer sends
                                                       // neither of these two yet.

        /// <summary>One event; 20 bytes, field offsets 0, 4, 8, 12, 14, 16.</summary>
        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        public struct ZyHostEvent
        {
            public int SampleOffset; // relative to the block being processed
            public int Type;         // EventTypeNoteOn / NoteOff / Pressure
            public int NoteId;       // per-note serial, unique within a render
            public short Channel;    // 0-based
            public short Pitch;      // MIDI key 0..127
            public float Value;      // velocity or pressure, 0..1, per Type
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void LogCallback(IntPtr utf8Line);

        [DllImport("ZyClapHost", CallingConvention = CallingConvention.Cdecl,
                   EntryPoint = "ZyPluginHost_SetLogCallback")]
        public static extern void SetLogCallback(LogCallback? callback);

        [DllImport("ZyClapHost", CallingConvention = CallingConvention.Cdecl,
                   EntryPoint = "ZyPluginHost_LoadPlugin")]
        public static extern int LoadPlugin(
            [MarshalAs(UnmanagedType.LPUTF8Str)] string utf8Path, out IntPtr handle);

        [DllImport("ZyClapHost", CallingConvention = CallingConvention.Cdecl,
                   EntryPoint = "ZyPluginHost_Initialize")]
        public static extern int Initialize(IntPtr handle, double sampleRate, uint maxBlockFrames);

        [DllImport("ZyClapHost", CallingConvention = CallingConvention.Cdecl,
                   EntryPoint = "ZyPluginHost_LoadPresetFile")]
        public static extern int LoadPresetFile(
            IntPtr handle, [MarshalAs(UnmanagedType.LPUTF8Str)] string utf8PresetPath);

        [DllImport("ZyClapHost", CallingConvention = CallingConvention.Cdecl,
                   EntryPoint = "ZyPluginHost_ProcessBlock")]
        public static extern int ProcessBlock(
            IntPtr handle, [In] ZyHostEvent[] events, int eventCount,
            [Out] float[] outLeft, [Out] float[] outRight, uint frameCount);

        [DllImport("ZyClapHost", CallingConvention = CallingConvention.Cdecl,
                   EntryPoint = "ZyPluginHost_Destroy")]
        public static extern void Destroy(IntPtr handle);

        [DllImport("ZyClapHost", CallingConvention = CallingConvention.Cdecl,
                   EntryPoint = "ZyPluginHost_GetLastError")]
        public static extern int GetLastError(IntPtr handle, [Out] byte[] buffer, int bufferLen);
    }
}
