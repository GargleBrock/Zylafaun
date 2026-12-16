using System;
using System.Collections.Generic;
using NAudio.Midi;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Midi
{
    /// <summary>
    /// A received note message: on or off, with its channel, pitch, and velocity,
    /// and the moment it arrived. <paramref name="ArrivalTicks"/> is
    /// <see cref="System.Diagnostics.Stopwatch.GetTimestamp"/> read on the driver's
    /// callback thread — the program-wide clock, so a recording can be laid against
    /// whatever supplies the beat (ruling D326 consequence 4).
    /// </summary>
    public readonly record struct MidiNoteReceived(bool IsOn, int Channel, int Pitch, int Velocity, long ArrivalTicks);

    /// <summary>
    /// The MIDI input (ruling D281 items 5 and 6): opens the input device named
    /// in settings and surfaces what arrives. His scope, exactly: note on/off
    /// and velocity ONLY — every other message kind (controllers, pitch bend,
    /// pressure, program, sysex) is discarded unparsed and unlogged. A note-on
    /// with velocity 0 is a note-off, per the MIDI standard.
    ///
    /// <para>Each note message is logged individually to the Inspector as
    /// note, on/off, and velocity, and raised on <see cref="NoteReceived"/>.
    /// NOTHING subscribes yet — the first consumer is ruled (D326: recording
    /// onto the piano roll, quantized afterwards) but not built. The event is raised on the driver's callback thread; the
    /// Inspector line is posted to the UI thread without blocking that
    /// callback.</para>
    ///
    /// <para>One instance for the whole application (<see cref="Instance"/>),
    /// opened from the device name saved in settings and re-pointed from the
    /// Audio Settings dialog. Never throws — a device that fails to open is
    /// logged and left closed.</para>
    /// </summary>
    public sealed class MidiInputService : IDisposable
    {
        public static MidiInputService Instance { get; } = new();

        private readonly object _gate = new();
        private MidiIn? _device;
        private string? _openDeviceName;
        private string? _wantedDeviceName;

        private MidiInputService() { }

        /// <summary>Raised for each note on/off received, on the driver's callback thread.</summary>
        public event EventHandler<MidiNoteReceived>? NoteReceived;

        /// <summary>The names of every MIDI input device Windows offers, in device order.</summary>
        public static IReadOnlyList<string> InputDeviceNames()
        {
            var names = new List<string>();
            try
            {
                for (int i = 0; i < MidiIn.NumberOfDevices; i++)
                    names.Add(MidiIn.DeviceInfo(i).ProductName);
            }
            catch { }
            return names;
        }

        /// <summary>The device name currently open, or null when closed.</summary>
        public string? OpenDeviceName
        {
            get { lock (_gate) return _openDeviceName; }
        }

        /// <summary>
        /// The device name last asked for through <see cref="Open"/>, whether or
        /// not it could be opened — the device <see cref="RefreshAfterDeviceChange"/>
        /// opens when it arrives. Null when none is wanted.
        /// </summary>
        public string? WantedDeviceName
        {
            get { lock (_gate) return _wantedDeviceName; }
        }

        /// <summary>True while an input device is open and listening.</summary>
        public bool IsOpen
        {
            get { lock (_gate) return _device != null; }
        }

        /// <summary>
        /// Opens the named input device, closing whatever was open first.
        /// Null or empty closes the input and leaves it closed. A name not
        /// present leaves it closed too, but the name stays wanted, and
        /// <see cref="RefreshAfterDeviceChange"/> opens it when the device
        /// arrives. Returns true when listening on return; failure is logged,
        /// never thrown.
        /// </summary>
        public bool Open(string? deviceName)
        {
            lock (_gate)
            {
                _wantedDeviceName = string.IsNullOrWhiteSpace(deviceName) ? null : deviceName;
                return OpenLocked(deviceName);
            }
        }

        /// <summary>
        /// Called after Windows reports a device connected or removed: opens the
        /// wanted device if it is present and not open, closes it if it is open
        /// and gone (it stays wanted). Never throws.
        /// </summary>
        public void RefreshAfterDeviceChange()
        {
            lock (_gate)
            {
                switch (MidiDevicePresence.Decide(_wantedDeviceName, _device != null, InputDeviceNames()))
                {
                    case MidiDevicePresenceAction.Open:
                        OpenLocked(_wantedDeviceName);
                        break;
                    case MidiDevicePresenceAction.Close:
                        TraceLogger.LogInspectorEvent("MidiIn", $"device removed: {_openDeviceName}");
                        CloseLocked();
                        break;
                }
            }
        }

        private bool OpenLocked(string? deviceName)
        {
            CloseLocked();
            if (string.IsNullOrWhiteSpace(deviceName))
                return false;
            MidiIn? device = null;
            try
            {
                for (int i = 0; i < MidiIn.NumberOfDevices; i++)
                {
                    if (!string.Equals(MidiIn.DeviceInfo(i).ProductName, deviceName, StringComparison.Ordinal))
                        continue;
                    device = new MidiIn(i);
                    device.MessageReceived += OnMessageReceived;
                    device.Start();
                    _device = device;
                    _openDeviceName = deviceName;
                    TraceLogger.LogInspectorEvent("MidiIn", $"open: {deviceName}");
                    return true;
                }
                TraceLogger.LogInspectorEvent("MidiIn", $"device not found: {deviceName}");
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("MidiIn", $"open failed: {deviceName} — {ex.Message}");
                if (device != null)
                {
                    // Opened but could not be started: see CloseLocked on the finalizer.
                    try { device.Dispose(); } catch { }
                    GC.SuppressFinalize(device);
                }
            }
            return false;
        }

        /// <summary>Stops listening, closes the device, and wants none.</summary>
        public void Close()
        {
            lock (_gate)
            {
                _wantedDeviceName = null;
                CloseLocked();
            }
        }

        private void CloseLocked()
        {
            if (_device == null) return;
            try { _device.Stop(); } catch { }
            try { _device.Dispose(); } catch { }
            // A device that has gone makes Dispose throw before it marks the object
            // disposed, and the object's finalizer then throws the same error on the
            // finalizer thread, which ends the program (the crash of 2026-10-07).
            GC.SuppressFinalize(_device);
            _device = null;
            _openDeviceName = null;
        }

        private void OnMessageReceived(object? sender, MidiInMessageEventArgs e)
        {
            // Read the clock first: everything below delays it.
            long arrivalTicks = System.Diagnostics.Stopwatch.GetTimestamp();

            // Raw message: status low nibble = channel, next byte = pitch, next = velocity.
            int status = e.RawMessage & 0xF0;
            if (status != 0x90 && status != 0x80)
                return; // his scope: note on/off only — everything else discarded

            int channel = e.RawMessage & 0x0F;
            int pitch = (e.RawMessage >> 8) & 0x7F;
            int velocity = (e.RawMessage >> 16) & 0x7F;
            bool isOn = status == 0x90 && velocity > 0; // velocity-0 note-on is a note-off

            var received = new MidiNoteReceived(isOn, channel, pitch, velocity, arrivalTicks);
            try { NoteReceived?.Invoke(this, received); } catch { }

            // Post, never block: this runs on the MIDI driver's callback thread.
            var line = isOn
                ? $"note {pitch} on vel {velocity} ch {channel + 1}"
                : $"note {pitch} off ch {channel + 1}";
            try
            {
                System.Windows.Application.Current?.Dispatcher.BeginInvoke(
                    new Action(() => TraceLogger.LogInspectorEvent("MidiIn", line)));
            }
            catch { }
        }

        public void Dispose() => Close();
    }
}
