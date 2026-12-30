using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using NAudio.Vst3;

namespace Zylafaun.Services.Playback
{
    /// <summary>
    /// Sends a MIDI controller to one chosen MIDI channel of a hosted VST3 plugin (ruling
    /// D611). In VST3 a controller is not a MIDI message: the plugin names, for each MIDI
    /// channel and controller number, the parameter of its own that stands for it, and the
    /// host changes that parameter.
    ///
    /// <para>NAudio.Vst3 3.3.0 asks the plugin for MIDI channel 1 only, so its own
    /// <c>SendControlChange</c> reaches that channel and no other. An instrument holding a
    /// different sound on each channel needs each channel's mod wheel and Expression moved by
    /// itself. This class asks the plugin for all 16 channels, once, when the plugin is
    /// loaded, and afterwards puts each change into the package's own queue of parameter
    /// changes, which the audio thread empties at the next block.</para>
    ///
    /// <para>For that it relies on three members of <see cref="Vst3Plugin"/> the package
    /// does not make public, named in <see cref="ControllerField"/>,
    /// <see cref="ChangesField"/> and <see cref="TargetSampleMethod"/>. When one of them is
    /// not found, controllers go out by the package's public call, to MIDI channel 1 only,
    /// and <see cref="IsPerChannel"/> is false. <c>Vst3ControllerRoutingTests</c> fails when
    /// an update of the package renames one.</para>
    /// </summary>
    internal sealed class Vst3ControllerRouting
    {
        internal const string ControllerField = "_controller";
        internal const string ChangesField = "_liveParamChanges";
        internal const string TargetSampleMethod = "ComputeTargetSample";

        /// <summary>The controllers resolved: the mod wheel and Expression.</summary>
        internal static readonly int[] Controllers = { 1, 11 };

        private const int ChannelCount = Midi.MidiChannelRouting.ChannelsPerPort;

        // The plugin's interface that names the parameter of a MIDI channel's controller.
        private static readonly Guid MidiMappingInterface = new("DF0FF9F7-49B7-4669-B63A-B7327ADBF5E5");

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int GetMidiControllerAssignment(
            IntPtr self, int busIndex, short channel, short controller, out uint parameterId);

        private readonly Vst3Plugin _plugin;
        private readonly ConcurrentQueue<(long TargetSample, uint Id, double Value)>? _changes;
        private readonly Func<long, long>? _targetSampleOf;
        private readonly uint?[,] _parameterOf = new uint?[ChannelCount, Controllers.Length];

        /// <summary>True when each of the 16 MIDI channels has its controllers moved by itself.</summary>
        public bool IsPerChannel { get; }

        /// <summary>What was found, in one line for the Inspector log.</summary>
        public string Account { get; }

        private Vst3ControllerRouting(Vst3Plugin plugin)
        {
            _plugin = plugin;
            try
            {
                const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
                _changes = typeof(Vst3Plugin).GetField(ChangesField, hidden)?.GetValue(plugin)
                    as ConcurrentQueue<(long TargetSample, uint Id, double Value)>;
                _targetSampleOf = typeof(Vst3Plugin).GetMethod(TargetSampleMethod, hidden, new[] { typeof(long) })
                    ?.CreateDelegate<Func<long, long>>(plugin);
                object? controller = typeof(Vst3Plugin).GetField(ControllerField, hidden)?.GetValue(plugin);

                if (_changes == null || _targetSampleOf == null || controller == null)
                {
                    Account = "controllers go to MIDI channel 1 only (the hosting package has changed inside)";
                    return;
                }

                int found = AskThePlugin(controller);
                IsPerChannel = found > 0;
                Account = IsPerChannel
                    ? $"mod wheel and Expression by MIDI channel ({found} of {ChannelCount * Controllers.Length} named by the plugin)"
                    : "the plugin names no parameter for the mod wheel or Expression of any MIDI channel";
            }
            catch (Exception ex)
            {
                IsPerChannel = false;
                Account = $"controllers go to MIDI channel 1 only ({ex.Message})";
            }
        }

        /// <summary>Asks <paramref name="plugin"/> which parameters stand for its channels' controllers. UI thread.</summary>
        public static Vst3ControllerRouting For(Vst3Plugin plugin) => new(plugin);

        // Returns how many of the channel and controller pairs the plugin named a parameter for.
        private int AskThePlugin(object controller)
        {
            if (!ComWrappers.TryGetComInstance(controller, out IntPtr unknown)) return 0;
            try
            {
                Guid iid = MidiMappingInterface;
                if (Marshal.QueryInterface(unknown, in iid, out IntPtr mapping) != 0 || mapping == IntPtr.Zero)
                    return 0;
                try
                {
                    // The interface has one function, after the three every COM interface begins with.
                    IntPtr functions = Marshal.ReadIntPtr(mapping);
                    var assignmentOf = Marshal.GetDelegateForFunctionPointer<GetMidiControllerAssignment>(
                        Marshal.ReadIntPtr(functions, 3 * IntPtr.Size));

                    int found = 0;
                    for (int channel = 0; channel < ChannelCount; channel++)
                    {
                        for (int c = 0; c < Controllers.Length; c++)
                        {
                            if (assignmentOf(mapping, 0, (short)channel, (short)Controllers[c], out uint id) != 0)
                                continue;
                            _parameterOf[channel, c] = id;
                            found++;
                        }
                    }
                    return found;
                }
                finally { Marshal.Release(mapping); }
            }
            finally { Marshal.Release(unknown); }
        }

        /// <summary>
        /// Moves <paramref name="controller"/> (1 or 11) of MIDI <paramref name="channel"/>
        /// (0 to 15) to <paramref name="value"/> (0 to 1). Safe from any thread; never
        /// throws. False when the plugin has no parameter for it.
        /// </summary>
        public bool Send(int channel, int controller, double value)
        {
            if (channel < 0 || channel >= ChannelCount) return false;
            value = Math.Clamp(value, 0.0, 1.0);
            try
            {
                int c = Array.IndexOf(Controllers, controller);
                if (IsPerChannel && c >= 0)
                {
                    if (_parameterOf[channel, c] is not { } id) return false;
                    _changes!.Enqueue((_targetSampleOf!(Stopwatch.GetTimestamp()), id, value));
                    return true;
                }
                return channel == 0 && _plugin.SendControlChange(controller, value);
            }
            catch { return false; }
        }
    }
}
