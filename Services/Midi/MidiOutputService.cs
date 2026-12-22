using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using NAudio.Midi;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Playback;

namespace Zylafaun.Services.Midi
{
    /// <summary>
    /// The MIDI output (ruling D281): sends playback note events to external
    /// MIDI output devices. It is an <see cref="IExternalNoteSink"/>, so the
    /// playback scheduler drives it from the clock the soundfont engine is driven by;
    /// whether it sounds is the composition's MIDI Out toggle.
    ///
    /// <para>What it sends now, his scope: note on/off with velocity, and
    /// aftertouch as polyphonic key pressure or, on a channel set so, as the mod
    /// wheel, controller 1 (D281 tenth amendment). No program changes (performance
    /// mode's, D281 item 4), no other controllers yet ("more control channels
    /// to be added later"), no tuning sysex yet (ISS-224).</para>
    ///
    /// <para>Ports (D281 fourth and seventh amendments): the 48 sounding
    /// channels are spread across three output ports, 16 on each, and the port
    /// follows from the channel (<see cref="MidiChannelRouting.DestinationOf"/>).
    /// The service holds one open device per PORT. Each port is pointed at its
    /// own device by name; a port with no device sends nothing, and the other
    /// ports are not affected. One device serves one port only.</para>
    ///
    /// <para>One instance for the whole application (<see cref="Instance"/>),
    /// opened from the device names saved in settings and re-pointed from the
    /// Audio/MIDI dialog. All sends are serialized by a lock and never
    /// throw — a failed send is dropped, playback continues.</para>
    /// </summary>
    public sealed class MidiOutputService : IExternalNoteSink, IDisposable
    {
        public static MidiOutputService Instance { get; } = new();

        /// <summary>The output ports there are: three (D281 fourth amendment).</summary>
        public const int PortCount = MidiChannelRouting.PortCount;

        private readonly object _gate = new();
        private readonly MidiOut?[] _ports = new MidiOut?[PortCount];
        private readonly string?[] _openDeviceNames = new string?[PortCount];
        private readonly string?[] _wantedDeviceNames = new string?[PortCount];

        private MidiOutputService() { }

        /// <summary>The names of every MIDI output device Windows offers, in device order.</summary>
        public static IReadOnlyList<string> OutputDeviceNames()
        {
            var names = new List<string>();
            try
            {
                for (int i = 0; i < MidiOut.NumberOfDevices; i++)
                    names.Add(MidiOut.DeviceInfo(i).ProductName);
            }
            catch { }
            return names;
        }

        /// <summary>
        /// The Windows device path of each device a port is open on, which names the
        /// device to the MIDI service's report of connections
        /// (<see cref="KontaktPresence"/>). A device whose driver gives no path is left out.
        /// </summary>
        public IReadOnlyList<string> OpenDevicePaths()
        {
            string?[] openNames;
            lock (_gate) openNames = (string?[])_openDeviceNames.Clone();

            var paths = new List<string>();
            try
            {
                for (int i = 0; i < MidiOut.NumberOfDevices; i++)
                {
                    if (Array.IndexOf(openNames, MidiOut.DeviceInfo(i).ProductName) < 0) continue;
                    if (midiOutMessage((IntPtr)i, DrvQueryDeviceInterfaceSize, out int bytes, IntPtr.Zero) != 0 || bytes <= 2)
                        continue;
                    var path = new char[bytes / 2];
                    if (midiOutMessage((IntPtr)i, DrvQueryDeviceInterface, path, (IntPtr)bytes) == 0)
                        paths.Add(new string(path).TrimEnd('\0'));
                }
            }
            catch { }
            return paths;
        }

        private const uint DrvQueryDeviceInterface = 0x80C;
        private const uint DrvQueryDeviceInterfaceSize = 0x80D;

        // For these two messages Windows takes a device's number in place of a handle.
        [DllImport("winmm.dll")]
        private static extern int midiOutMessage(IntPtr device, uint message, out int size, IntPtr unused);

        [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
        private static extern int midiOutMessage(IntPtr device, uint message, [Out] char[] path, IntPtr size);

        /// <summary>The device name <paramref name="port"/> (0 to 2) is open on, or null when it is closed.</summary>
        public string? OpenDeviceNameOf(int port)
        {
            if (!IsPort(port)) return null;
            lock (_gate) return _openDeviceNames[port];
        }

        /// <summary>True when at least one port holds an open device, so sends can go somewhere.</summary>
        public bool IsOpen
        {
            get
            {
                lock (_gate)
                {
                    foreach (var port in _ports)
                        if (port != null) return true;
                    return false;
                }
            }
        }

        /// <summary>True when <paramref name="port"/> (0 to 2) holds an open device.</summary>
        public bool IsPortOpen(int port)
        {
            if (!IsPort(port)) return false;
            lock (_gate) return _ports[port] != null;
        }

        /// <summary>
        /// The device name last asked for on <paramref name="port"/> through
        /// <see cref="Open"/>, whether or not it could be opened — the device
        /// <see cref="RefreshAfterDeviceChange"/> opens when it arrives. Null
        /// when none is wanted there.
        /// </summary>
        public string? WantedDeviceNameOf(int port)
        {
            if (!IsPort(port)) return null;
            lock (_gate) return _wantedDeviceNames[port];
        }

        /// <summary>
        /// Points <paramref name="port"/> (0 to 2) at the named device, closing
        /// whatever that port had open first; the other ports are left as they
        /// are. Null or empty closes the port and leaves it closed. A name not
        /// present leaves it closed too (the device list shifts as hardware
        /// plugs and unplugs, which is why devices are stored by NAME), but the
        /// name stays wanted, and <see cref="RefreshAfterDeviceChange"/> opens
        /// it when the device arrives. A device another port already has open
        /// is refused: one device serves one port. Returns true when the device
        /// is open on this port on return; failure is logged, never thrown.
        /// </summary>
        public bool Open(int port, string? deviceName)
        {
            if (!IsPort(port)) return false;
            lock (_gate)
            {
                _wantedDeviceNames[port] = string.IsNullOrWhiteSpace(deviceName) ? null : deviceName;
                return OpenLocked(port, deviceName);
            }
        }

        /// <summary>
        /// The port (0 to 2) other than <paramref name="exceptPort"/> that wants
        /// the named device, or -1 when none does — for a surface that must say
        /// why a pick was refused.
        /// </summary>
        public int PortWanting(string? deviceName, int exceptPort)
        {
            if (string.IsNullOrWhiteSpace(deviceName)) return -1;
            lock (_gate)
            {
                for (int i = 0; i < PortCount; i++)
                {
                    if (i == exceptPort) continue;
                    if (string.Equals(_wantedDeviceNames[i], deviceName, StringComparison.Ordinal)) return i;
                }
            }
            return -1;
        }

        /// <summary>
        /// Called after Windows reports a device connected or removed: on each
        /// port, opens the wanted device if it is present and not open, and
        /// closes the port if its device is gone (it stays wanted). Never throws.
        /// </summary>
        public void RefreshAfterDeviceChange()
        {
            lock (_gate)
            {
                var present = OutputDeviceNames();
                for (int port = 0; port < PortCount; port++)
                {
                    switch (MidiDevicePresence.Decide(_wantedDeviceNames[port], _ports[port] != null, present))
                    {
                        case MidiDevicePresenceAction.Open:
                            OpenLocked(port, _wantedDeviceNames[port]);
                            break;
                        case MidiDevicePresenceAction.Close:
                            TraceLogger.LogInspectorEvent("MidiOut", $"port {port + 1}: device removed: {_openDeviceNames[port]}");
                            ClosePortLocked(port);
                            break;
                    }
                }
            }
        }

        private bool OpenLocked(int port, string? deviceName)
        {
            ClosePortLocked(port);
            if (string.IsNullOrWhiteSpace(deviceName))
                return false;

            for (int other = 0; other < PortCount; other++)
            {
                if (other == port) continue;
                if (string.Equals(_openDeviceNames[other], deviceName, StringComparison.Ordinal))
                {
                    TraceLogger.LogInspectorEvent("MidiOut",
                        $"port {port + 1}: {deviceName} is already open on port {other + 1}; one device serves one port");
                    return false;
                }
            }

            try
            {
                for (int i = 0; i < MidiOut.NumberOfDevices; i++)
                {
                    if (!string.Equals(MidiOut.DeviceInfo(i).ProductName, deviceName, StringComparison.Ordinal))
                        continue;
                    _ports[port] = new MidiOut(i);
                    _openDeviceNames[port] = deviceName;
                    TraceLogger.LogInspectorEvent("MidiOut", $"port {port + 1}: open: {deviceName}");
                    return true;
                }
                TraceLogger.LogInspectorEvent("MidiOut", $"port {port + 1}: device not found: {deviceName}");
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("MidiOut", $"port {port + 1}: open failed: {deviceName} — {ex.Message}");
            }
            return false;
        }

        /// <summary>Closes every open port, and wants no device on any.</summary>
        public void Close()
        {
            lock (_gate)
            {
                for (int port = 0; port < PortCount; port++)
                {
                    _wantedDeviceNames[port] = null;
                    ClosePortLocked(port);
                }
            }
        }

        private void ClosePortLocked(int port)
        {
            var device = _ports[port];
            _openDeviceNames[port] = null;
            if (device == null) return;

            // Silence before closing: a device disposed mid-playback would
            // leave the external synth's notes hanging with no way to end them.
            for (int ch = 0; ch < MidiChannelRouting.ChannelsPerPort; ch++)
            {
                try { device.Send(0xB0 | ch | (123 << 8)); } catch { }
            }
            try { device.Dispose(); } catch { }
            // As in MidiInputService.CloseLocked: a failed Dispose must not leave
            // the finalizer to throw on a device that has gone.
            GC.SuppressFinalize(device);
            _ports[port] = null;
        }

        public void NoteOn(int channel, int pitch, int velocity)
            => Send(channel, 0x90, pitch, Math.Clamp(velocity, 1, 127));

        public void NoteOff(int channel, int pitch)
            => Send(channel, 0x80, pitch, 0);

        public void KeyPressure(int channel, int pitch, int pressure)
            => Send(channel, 0xA0, pitch, Math.Clamp(pressure, 0, 127));

        public void ModWheel(int channel, int value)
            => Send(channel, 0xB0, 1, Math.Clamp(value, 0, 127));

        public void Expression(int channel, int value)
            => Send(channel, 0xB0, 11, Math.Clamp(value, 0, 127));

        /// <summary>
        /// Silences every note on every MIDI channel of every open port
        /// (controller 123, All Notes Off) — the safety net for a stop that
        /// bypassed the scheduler's own per-note releases.
        /// </summary>
        public void AllNotesOff()
        {
            lock (_gate)
            {
                foreach (var port in _ports)
                {
                    if (port == null) continue;
                    for (int ch = 0; ch < MidiChannelRouting.ChannelsPerPort; ch++)
                    {
                        try { port.Send(0xB0 | ch | (123 << 8)); } catch { }
                    }
                }
            }
        }

        private void Send(int soundingChannel, int status, int data1, int data2)
        {
            var dest = MidiChannelRouting.DestinationOf(soundingChannel);
            if (dest == null) return;

            int message = (status | dest.Value.MidiChannel)
                          | (Math.Clamp(data1, 0, 127) << 8)
                          | (data2 << 16);
            lock (_gate)
            {
                var port = _ports[dest.Value.PortIndex];
                if (port == null) return;
                try { port.Send(message); } catch { }
            }
        }

        private static bool IsPort(int port) => port is >= 0 and < PortCount;

        public void Dispose() => Close();
    }
}
