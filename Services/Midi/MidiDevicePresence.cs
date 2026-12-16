using System;
using System.Collections.Generic;
using System.Windows.Threading;

namespace Zylafaun.Services.Midi
{
    /// <summary>What a MIDI service must do after the set of connected devices changed.</summary>
    public enum MidiDevicePresenceAction
    {
        /// <summary>Leave the service as it is.</summary>
        None,
        /// <summary>The wanted device is present and not open: open it.</summary>
        Open,
        /// <summary>The open device is no longer present: close it, and keep wanting it.</summary>
        Close,
    }

    /// <summary>
    /// Keeps the MIDI input and output joined to the devices they are wanted on
    /// while hardware is switched on and off (his report 2026-10-07: the recorder
    /// worked only when the piano was on before the program started). Windows
    /// tells every top-level window when a device is connected or removed; the
    /// main window passes that notice to <see cref="NotifyDevicesChanged"/>, and
    /// each service then opens its wanted device if it has arrived, or closes it
    /// if it has gone.
    /// </summary>
    public static class MidiDevicePresence
    {
        // Windows sends several notices for one device, and the device can be
        // absent from the MIDI device list for a moment after the first of them,
        // so the services are refreshed a few times, a second apart.
        private const int RefreshAttempts = 3;
        private static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(1);

        private static DispatcherTimer? _timer;
        private static int _attemptsLeft;

        /// <summary>
        /// Raised on the UI thread after each refresh that follows a device-change
        /// notice, for a surface that lists the devices to read the list again.
        /// </summary>
        public static event EventHandler? DevicesRefreshed;

        /// <summary>
        /// The decision itself, apart from any device: <paramref name="wantedDeviceName"/>
        /// is the name the service was last asked to open (null when none),
        /// <paramref name="isOpen"/> whether it holds an open device, and
        /// <paramref name="presentDeviceNames"/> the names Windows offers now.
        /// </summary>
        public static MidiDevicePresenceAction Decide(
            string? wantedDeviceName, bool isOpen, IReadOnlyCollection<string> presentDeviceNames)
        {
            if (string.IsNullOrWhiteSpace(wantedDeviceName))
                return MidiDevicePresenceAction.None;

            bool present = false;
            foreach (var name in presentDeviceNames)
            {
                if (string.Equals(name, wantedDeviceName, StringComparison.Ordinal)) { present = true; break; }
            }

            if (isOpen)
                return present ? MidiDevicePresenceAction.None : MidiDevicePresenceAction.Close;
            return present ? MidiDevicePresenceAction.Open : MidiDevicePresenceAction.None;
        }

        /// <summary>
        /// Brings both services into line with the devices present now. Safe to
        /// call at any time and any number of times; never throws.
        /// </summary>
        public static void Refresh()
        {
            try { MidiOutputService.Instance.RefreshAfterDeviceChange(); } catch { }
            try { MidiInputService.Instance.RefreshAfterDeviceChange(); } catch { }
        }

        /// <summary>
        /// Called on the UI thread when Windows reports that a device was
        /// connected or removed. Returns at once; the refreshes follow on a timer.
        /// </summary>
        public static void NotifyDevicesChanged()
        {
            _attemptsLeft = RefreshAttempts;
            if (_timer == null)
            {
                _timer = new DispatcherTimer { Interval = RefreshInterval };
                _timer.Tick += (_, __) =>
                {
                    Refresh();
                    try { DevicesRefreshed?.Invoke(null, EventArgs.Empty); } catch { }
                    if (--_attemptsLeft <= 0) _timer.Stop();
                };
            }
            if (!_timer.IsEnabled) _timer.Start();
        }
    }
}
