using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using Zylafaun.Services.Playback;
using Zylafaun.Services.Settings;

namespace Zylafaun.Views.Dialogs
{
    public partial class AudioSettingsDialog : DialogLiteWindow
    {
        private sealed record ProgramItem(string Name, int Program);
        private sealed record BackendItem(string Name, PlaybackBackend Backend);
        private sealed record InstalledSoundfontItem(string Name, string Path);
        private sealed record RoomItem(string Name, string Selector);

        // An entry of the Plugin instrument list (D611): a plugin installed on this
        // computer, or "(none)" with no path. The path, not the name, is what is saved.
        private sealed record PluginItem(string Name, string? Path);

        private readonly SharedSettingsStore _store;
        private readonly SharedSettings _settings;

        // Guards the Installed-dropdown SelectionChanged handler while we
        // pre-select programmatically, so loading the dialog doesn't overwrite
        // a custom (non-folder) path the user previously typed/browsed.
        private bool _suppressInstalledSelection;

        // Reverb live-preview: a callback that applies a ReverbSettings to the
        // playing synth as the user edits, plus the original (persisted) reverb
        // captured at open so a Cancel/close restores it. Suppressed during
        // construction/load so wiring up the controls doesn't fire a preview.
        private readonly Action<ReverbSettings>? _applyReverbLive;
        private readonly ReverbSettings _originalReverb;
        private bool _suppressReverbPreview = true;

        // The reverb room the controls currently describe: a .wav path, the
        // "synthetic" literal, or null/empty for auto-pick. Starts as the
        // persisted value; a pick in the Room drop list replaces it; written
        // back to settings on OK.
        private string? _selectedRoomSelector;

        // Stop live-preview, mirroring the reverb pair above: a callback that applies
        // the set of sounding stops as the user edits, plus the persisted set captured
        // at open so a Cancel/close restores it.
        private readonly Action<SoundfontStopSet>? _applyStopSetLive;
        private readonly SoundfontStopSet _originalStopSet;
        private bool _suppressStopPreview = true;

        // The composition open in the piano roll, or null (asset mode, empty
        // roll, designer). The two Playback outputs toggles edit ITS stored
        // pair (D281 first amendment: all MIDI controls live in this dialog);
        // null disables them.
        private readonly Models.Composition? _composition;

        public AudioSettingsDialog()
            : this(new SharedSettingsStore())
        {
        }

        public AudioSettingsDialog(
            SharedSettingsStore store,
            Action<ReverbSettings>? applyReverbLive = null,
            Action<SoundfontStopSet>? applyStopSetLive = null,
            Models.Composition? composition = null)
        {
            _store = store;
            _settings = _store.Load();
            _composition = composition;
            _applyReverbLive = applyReverbLive;
            _originalReverb = ReverbSettings.FromSharedSettings(_settings);
            _applyStopSetLive = applyStopSetLive;
            _originalStopSet = SoundfontStopSet.FromSharedSettings(_settings);

            InitializeComponent();

            // On Cancel/X (anything but OK), put the live reverb and the sounding
            // stops back as they were.
            Closed += (_, __) =>
            {
                if (DialogResult != true)
                {
                    _applyReverbLive?.Invoke(_originalReverb);
                    if (!_originalStopSet.IsEmpty)
                        _applyStopSetLive?.Invoke(_originalStopSet);
                }
            };

            DialogTitle = "Audio/MIDI";

            PlaybackBackendComboBox.ItemsSource = new[]
            {
                new BackendItem("Auto (SoundFont when available)", PlaybackBackend.Auto),
                new BackendItem("SoundFont (.sf2)", PlaybackBackend.Soundfont),
            };
            PlaybackBackendComboBox.DisplayMemberPath = nameof(BackendItem.Name);

            DefaultProgramComboBox.ItemsSource = BuildGeneralMidiProgramList();
            DefaultProgramComboBox.DisplayMemberPath = nameof(ProgramItem.Name);

            InstalledSoundfontComboBox.ItemsSource = BuildInstalledSoundfontList();
            InstalledSoundfontComboBox.DisplayMemberPath = nameof(InstalledSoundfontItem.Name);

            ReverbRoomDropList.ItemsSource = BuildRoomList();
            ReverbRoomDropList.DisplayMemberPath = nameof(RoomItem.Name);

            // The MIDI device lists (D281): every device Windows offers, headed by
            // "(none)". Selections are stored by NAME; a saved name whose device is
            // gone still shows, marked, so OK without touching it keeps the saving.
            // There is one list for each of the three MIDI out ports (D281 fourth
            // amendment), in port order, and one for the MIDI in device.
            _midiOutPortDeviceLists = new[] { MidiOutPort1DeviceList, MidiOutPort2DeviceList, MidiOutPort3DeviceList };
            var outputDevices = Services.Midi.MidiOutputService.OutputDeviceNames();
            for (int port = 0; port < _midiOutPortDeviceLists.Length; port++)
            {
                _midiOutPortDeviceLists[port].ItemsSource =
                    BuildDeviceList(outputDevices, _settings.MidiOutputDeviceNameOf(port));
            }
            MidiInDeviceCombo.ItemsSource = BuildDeviceList(
                Services.Midi.MidiInputService.InputDeviceNames(), _settings.MidiInputDeviceName);

            PluginInstrumentList.ItemsSource = BuildPluginList(_settings.PluginInstrumentPath);
            PluginInstrumentList.DisplayMemberPath = nameof(PluginItem.Name);

            // The drawer contents are authored as siblings of their bars so their
            // x:Named children register in this window's name scope (MC3093), and
            // are relocated into the bars here — the CompositionDialog pattern.
            RelocateDrawerContent(AudioBar, AudioDrawerContent);
            RelocateDrawerContent(MidiBar, MidiDrawerContent);

            LoadToUi();
            WireDropBars();
            WireMidiTestKeyboard();
            WireInstrumentRows();
        }

        // ── The instrument on each MIDI number: its note range (D281 twelfth amendment) and
        // how it is played: its aftertouch message, highest mod wheel value and mod wheel
        // position (fifteenth and sixteenth amendments) ──
        // Each is kept in a file of its own beside the settings file. The controls work on
        // copies, which OK saves.

        private Services.Midi.MidiNoteRanges _noteRanges = new();
        private bool _noteRangesChanged;
        private Services.Midi.MidiInstrumentSettings _instrumentSettings = new();
        private bool _instrumentSettingsChanged;
        private bool _showingInstrument;

        /// <summary>A MIDI note as the From and To lists show it, "C4 (60)".</summary>
        private sealed record NoteEntry(int Pitch)
        {
            private static readonly string[] Names = { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };
            public string Name => $"{Names[Pitch % 12]}{Pitch / 12 - 1}";
            public override string ToString() => $"{Name} ({Pitch})";
        }

        private void WireInstrumentRows()
        {
            _noteRanges = Services.Midi.MidiNoteRanges.Load(Services.Midi.MidiNoteRanges.PathBeside(_store.SettingsPath));
            _instrumentSettings = Services.Midi.MidiInstrumentSettings.Load(
                Services.Midi.MidiInstrumentSettings.PathBeside(_store.SettingsPath));

            // Lists too long for the screen open on groups (D80 amendment 9): the numbers on
            // the three ports, the notes on the octaves.
            InstrumentNumberList.ItemsSource = Enumerable.Range(1, Services.Midi.StaffMidiNumbers.Highest)
                .Chunk(Services.Midi.MidiChannelRouting.ChannelsPerPort)
                .Select(numbers => new Controls.DropListSubmenu($"{numbers[0]}–{numbers[^1]}", numbers.Cast<object>().ToList()))
                .ToList();
            var octaves = Enumerable.Range(0, 128).Select(pitch => new NoteEntry(pitch)).Chunk(12)
                .Select(notes => new Controls.DropListSubmenu($"{notes[0].Name} – {notes[^1].Name}", notes.Cast<object>().ToList()))
                .ToList();
            LowestNoteList.ItemsSource = octaves;
            HighestNoteList.ItemsSource = octaves;
            NumberAftertouchMessageList.ItemsSource = AftertouchMessageEntry.All;

            InstrumentNumberList.PickedEntry = Services.Midi.StaffMidiNumbers.Lowest;
            ShowInstrument();

            InstrumentNumberList.SubmenuEntryPicked += (_, __) => ShowInstrument();
            LowestNoteList.SubmenuEntryPicked += (_, __) => NoteRangePicked();
            HighestNoteList.SubmenuEntryPicked += (_, __) => NoteRangePicked();
            NumberAftertouchMessageList.SelectionChanged += (_, __) => InstrumentSettingChanged();
            NumberHighestModWheelValueSlider.ValueChanged += (_, __) => InstrumentSettingChanged();
            NumberModWheelPositionCheck.Click += (_, __) => InstrumentSettingChanged();
            NumberModWheelPositionSlider.ValueChanged += (_, __) => InstrumentSettingChanged();
        }

        private int InstrumentNumber => (int)InstrumentNumberList.PickedEntry!;

        // The rows under MIDI number, for the number picked there.
        private void ShowInstrument()
        {
            ShowNoteRange();
            ShowInstrumentSetting();
        }

        private void ShowInstrumentSetting()
        {
            var setting = _instrumentSettings.Of(InstrumentNumber);
            var aftertouch = setting.Aftertouch ?? Models.ChannelAftertouch.Default;
            int position = setting.ModWheelPosition ?? Models.Composition.NewModWheelLaneValue;
            _showingInstrument = true;
            NumberAftertouchMessageList.SelectedItem = AftertouchMessageEntry.Of(aftertouch.Message);
            NumberHighestModWheelValueSlider.Value = aftertouch.HighestModWheelValue;
            NumberModWheelPositionCheck.IsChecked = setting.ModWheelPosition != null;
            NumberModWheelPositionSlider.Value = position;
            _showingInstrument = false;

            // The notes move the wheel, up to the highest value, or it stands at the position.
            bool notesMoveTheWheel = aftertouch.Message == Models.AftertouchMessage.ModWheel;
            NumberHighestModWheelValueText.Text = aftertouch.HighestModWheelValue.ToString();
            NumberHighestModWheelValueSlider.IsEnabled = notesMoveTheWheel;
            NumberHighestModWheelValueText.Opacity = notesMoveTheWheel ? 1.0 : 0.4;
            bool positionUsable = !notesMoveTheWheel && setting.ModWheelPosition != null;
            NumberModWheelPositionText.Text = position.ToString();
            NumberModWheelPositionCheck.IsEnabled = !notesMoveTheWheel;
            NumberModWheelPositionSlider.IsEnabled = positionUsable;
            NumberModWheelPositionText.Opacity = positionUsable ? 1.0 : 0.4;
        }

        private void InstrumentSettingChanged()
        {
            if (_showingInstrument || NumberAftertouchMessageList.SelectedItem is not AftertouchMessageEntry entry) return;
            var aftertouch = new Models.ChannelAftertouch(entry.Message, (int)Math.Round(NumberHighestModWheelValueSlider.Value));
            _instrumentSettings.Set(InstrumentNumber, new Services.Midi.MidiInstrumentSetting(
                aftertouch == Models.ChannelAftertouch.Default ? null : aftertouch,
                NumberModWheelPositionCheck.IsChecked == true ? (int)Math.Round(NumberModWheelPositionSlider.Value) : null));
            _instrumentSettingsChanged = true;
            ShowInstrumentSetting();
        }

        // Every note is what a number with no range has.
        private static readonly Services.Midi.MidiNoteRange EveryNote = new(0, 127);

        private void ShowNoteRange()
        {
            var range = _noteRanges.Of(InstrumentNumber) ?? EveryNote;
            LowestNoteList.PickedEntry = new NoteEntry(range.Lowest);
            HighestNoteList.PickedEntry = new NoteEntry(range.Highest);
        }

        private void NoteRangePicked()
        {
            var range = Services.Midi.MidiNoteRange.Between(
                ((NoteEntry)LowestNoteList.PickedEntry!).Pitch, ((NoteEntry)HighestNoteList.PickedEntry!).Pitch);
            _noteRanges.Set(InstrumentNumber, range == EveryNote ? null : range);
            _noteRangesChanged = true;
            ShowNoteRange();
        }

        private void SaveInstrumentRows()
        {
            if (_noteRangesChanged)
                _noteRanges.Save(Services.Midi.MidiNoteRanges.PathBeside(_store.SettingsPath));
            if (_instrumentSettingsChanged)
                _instrumentSettings.Save(Services.Midi.MidiInstrumentSettings.PathBeside(_store.SettingsPath));
        }

        // ── The MIDI device lists and the test keyboard (rulings D281 and D330) ──
        // The keyboard sends to "the device selected", so a pick in any device list
        // opens that device at once rather than on OK; anything but OK puts back the
        // devices the dialog opened with.

        // The three MIDI out device lists, by port: index 0 is the list labelled
        // "MIDI out port 1". Set in the constructor, once the lists exist.
        private readonly Controls.DropList[] _midiOutPortDeviceLists;

        // The device name each MIDI out list shows, by port (null for "(none)"), as it
        // stood before the pick now being handled, so that a refused pick can be put
        // back. Set in LoadToUi and after every pick that is made.
        private readonly string?[] _midiOutPortShownDevices = new string?[Services.Midi.MidiOutputService.PortCount];

        // The device each MIDI out port wanted when the dialog opened, by port.
        private readonly string?[] _originalMidiOutDevices = new string?[Services.Midi.MidiOutputService.PortCount];
        private string? _originalMidiInDevice;

        // The port the test keyboard sends to: MIDI out port 1. A key clicked with the
        // mouse is sent on sounding channel 0 and a note from the MIDI in device on its
        // own channel 0 to 15, and sounding channels 0 to 15 all go to that port
        // (Services.Midi.MidiChannelRouting).
        private const int KeyboardMidiOutPort = 0;

        // The notes the keyboard has sent on to the output and not yet ended, so that
        // closing the dialog or changing device cannot leave one sounding.
        private readonly HashSet<(int Channel, int Pitch)> _keyboardSounding = new();

        private void WireMidiTestKeyboard()
        {
            // The WANTED names, not the open ones: a device that is switched off is
            // wanted and not open, and a Cancel must leave it wanted.
            for (int port = 0; port < _originalMidiOutDevices.Length; port++)
                _originalMidiOutDevices[port] = Services.Midi.MidiOutputService.Instance.WantedDeviceNameOf(port);
            _originalMidiInDevice = Services.Midi.MidiInputService.Instance.WantedDeviceName;

            // After LoadToUi, so that showing the saved choices opens nothing.
            // SelectedItemChanged is raised by a pick made in the open list and by
            // nothing else, so restoring or rebuilding a list from code opens nothing.
            for (int port = 0; port < _midiOutPortDeviceLists.Length; port++)
            {
                int pickedPort = port;
                _midiOutPortDeviceLists[port].SelectedItemChanged += (_, __) => MidiOutPortDevicePicked(pickedPort);
            }
            MidiInDeviceCombo.SelectionChanged += (_, __) =>
            {
                if (_rebuildingDeviceLists) return;
                EndKeyboardNotes();
                Services.Midi.MidiInputService.Instance.Open(DeviceNameFromSelection(MidiInDeviceCombo.SelectedItem));
            };

            MidiTestKeyboard.KeyPressed += (_, pitch) => SendKeyboardNote(0, pitch, 100, on: true);
            MidiTestKeyboard.KeyReleased += (_, pitch) => SendKeyboardNote(0, pitch, 0, on: false);

            Services.Midi.MidiInputService.Instance.NoteReceived += OnMidiNoteReceivedForKeyboard;
            Services.Midi.MidiDevicePresence.DevicesRefreshed += OnMidiDevicesRefreshed;
            Services.Midi.KontaktPresence.ReadyChanged += OnKontaktReadyChanged;
            Closed += (_, __) =>
            {
                Services.Midi.KontaktPresence.ReadyChanged -= OnKontaktReadyChanged;
                Services.Midi.MidiDevicePresence.DevicesRefreshed -= OnMidiDevicesRefreshed;
                Services.Midi.MidiInputService.Instance.NoteReceived -= OnMidiNoteReceivedForKeyboard;
                EndKeyboardNotes();
                if (DialogResult != true)
                {
                    PointMidiOutPortsAt(_originalMidiOutDevices, retryPortsNotOpen: false);
                    if (Services.Midi.MidiInputService.Instance.WantedDeviceName != _originalMidiInDevice)
                        Services.Midi.MidiInputService.Instance.Open(_originalMidiInDevice);
                }
            };
        }

        /// <summary>
        /// A device was picked in the list of MIDI out <paramref name="port"/> (0 to 2).
        /// The pick takes effect at once: the keyboard's sounding notes are ended, the
        /// port is pointed at the device, and the status line is brought up to date. A
        /// device that another port already has is refused instead (one device serves
        /// one port): the list is put back on the entry it showed before, nothing is
        /// opened or closed, and the status line names the port that has the device.
        /// </summary>
        private void MidiOutPortDevicePicked(int port)
        {
            var list = _midiOutPortDeviceLists[port];
            string? deviceName = DeviceNameFromSelection(list.SelectedItem);

            int otherPort = OtherMidiOutPortWith(deviceName, port);
            if (otherPort >= 0)
            {
                // Set from code, so SelectedItemChanged is not raised again.
                SelectDeviceEntry(list, _midiOutPortShownDevices[port]);
                StatusText.Text =
                    $"{deviceName} is already the device of MIDI out port {otherPort + 1}. One device serves one port.";
                return;
            }

            EndKeyboardNotes();
            Services.Midi.MidiOutputService.Instance.Open(port, deviceName);
            _midiOutPortShownDevices[port] = deviceName;
            ShowKeyboardOutputState();
        }

        /// <summary>
        /// The MIDI out port (0 to 2), other than <paramref name="port"/>, that already
        /// has the named device: the port the output service holds it wanted on, or
        /// else the port whose list in this dialog shows it. -1 when no other port has
        /// it, and for a null name ("(none)" may stand in every list).
        /// </summary>
        private int OtherMidiOutPortWith(string? deviceName, int port)
        {
            if (string.IsNullOrWhiteSpace(deviceName))
                return -1;

            int wanting = Services.Midi.MidiOutputService.Instance.PortWanting(deviceName, port);
            if (wanting >= 0)
                return wanting;

            for (int other = 0; other < _midiOutPortDeviceLists.Length; other++)
            {
                if (other != port
                    && DeviceNameFromSelection(_midiOutPortDeviceLists[other].SelectedItem) == deviceName)
                    return other;
            }
            return -1;
        }

        /// <summary>
        /// Points the MIDI out ports at <paramref name="deviceNames"/>, one name for
        /// each port in port order, null for no device. Every port whose device changes
        /// is closed first and opened second: the output service refuses a device that
        /// another port still has open, so two ports exchanging devices would otherwise
        /// both be refused. A port that already wants its name is left as it is, so a
        /// device in use is not closed and opened again; with
        /// <paramref name="retryPortsNotOpen"/>, such a port is opened again when it
        /// is not open (OK does this; putting the devices back after a Cancel does not).
        /// </summary>
        private static void PointMidiOutPortsAt(IReadOnlyList<string?> deviceNames, bool retryPortsNotOpen)
        {
            var output = Services.Midi.MidiOutputService.Instance;
            var changes = new bool[deviceNames.Count];

            for (int port = 0; port < deviceNames.Count; port++)
            {
                changes[port] = output.WantedDeviceNameOf(port) != deviceNames[port];
                if (changes[port])
                    output.Open(port, null);
            }

            for (int port = 0; port < deviceNames.Count; port++)
            {
                if (deviceNames[port] == null)
                    continue;
                if (changes[port] || (retryPortsNotOpen && !output.IsPortOpen(port)))
                    output.Open(port, deviceNames[port]);
            }
        }

        // True while the device lists are being rebuilt after a device was switched on
        // or off, so that restoring the MIDI in list's selection opens and closes
        // nothing. (The MIDI out lists need no such guard: their handler is on
        // SelectedItemChanged, which a selection set from code does not raise.)
        private bool _rebuildingDeviceLists;

        // A device was switched on or off while the dialog is open: read all four
        // device lists again, each keeping the device it had selected.
        private void OnMidiDevicesRefreshed(object? sender, EventArgs e)
        {
            var outputDevices = Services.Midi.MidiOutputService.OutputDeviceNames();
            foreach (var list in _midiOutPortDeviceLists)
                RebuildDeviceList(list, outputDevices);
            RebuildDeviceList(MidiInDeviceCombo, Services.Midi.MidiInputService.InputDeviceNames());
            ShowKeyboardOutputState();
        }

        private void RebuildDeviceList(Controls.DropList list, IReadOnlyList<string> present)
        {
            string? selectedName = DeviceNameFromSelection(list.SelectedItem);
            var items = BuildDeviceList(present, selectedName);
            if (list.ItemsSource is IReadOnlyList<string> shown && shown.SequenceEqual(items))
                return;

            _rebuildingDeviceLists = true;
            try
            {
                list.ItemsSource = items;
                SelectDeviceEntry(list, selectedName);
            }
            finally { _rebuildingDeviceLists = false; }
        }

        // Raised on the MIDI driver's thread: hand the note to the window's own thread.
        private void OnMidiNoteReceivedForKeyboard(object? sender, Services.Midi.MidiNoteReceived note)
        {
            try
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    MidiTestKeyboard.SetNoteLit(note.Pitch, note.IsOn);
                    SendKeyboardNote(note.Channel, note.Pitch, note.Velocity, note.IsOn);
                }));
            }
            catch { }
        }

        /// <summary>
        /// Sends one note on or off to the device of MIDI out port 1, and remembers what
        /// is sounding. <paramref name="channel"/> is 0 to 15 (0 for a key clicked with
        /// the mouse, the note's own channel for a note from the MIDI in device), and
        /// the output service sends sounding channels 0 to 15 to that port.
        /// </summary>
        private void SendKeyboardNote(int channel, int pitch, int velocity, bool on)
        {
            var output = Services.Midi.MidiOutputService.Instance;
            if (on)
            {
                if (!output.IsPortOpen(KeyboardMidiOutPort)) { ShowKeyboardOutputState(); return; }
                output.NoteOn(channel, pitch, velocity);
                _keyboardSounding.Add((channel, pitch));
            }
            else if (_keyboardSounding.Remove((channel, pitch)))
            {
                output.NoteOff(channel, pitch);
            }
        }

        private void EndKeyboardNotes()
        {
            var output = Services.Midi.MidiOutputService.Instance;
            foreach (var (channel, pitch) in _keyboardSounding)
            {
                try { output.NoteOff(channel, pitch); } catch { }
            }
            _keyboardSounding.Clear();
            MidiTestKeyboard.ReleaseAll();
        }

        private void ShowKeyboardOutputState()
        {
            StatusText.Text = Services.Midi.MidiOutputService.Instance.IsPortOpen(KeyboardMidiOutPort)
                ? string.Empty
                : "Keyboard: MIDI out port 1 has no open device, so nothing sounds.";
        }

        private void RelocateDrawerContent(Controls.DropdownBar bar, FrameworkElement content)
        {
            System.Windows.NameScope.SetNameScope(content, System.Windows.NameScope.GetNameScope(this));
            ((System.Windows.Controls.Panel)content.Parent).Children.Remove(content);
            bar.DrawerContent = content;
        }

        private const string NoDeviceEntry = "(none)";

        /// <summary>
        /// The entries a MIDI device list shows: "(none)", every present device,
        /// and — when the saved name is absent from the machine — the saved name
        /// itself with a "(not present)" suffix, so the saving is visible and
        /// survives an OK that doesn't touch it.
        /// </summary>
        private static IReadOnlyList<string> BuildDeviceList(IReadOnlyList<string> present, string? savedName)
        {
            var items = new List<string> { NoDeviceEntry };
            items.AddRange(present);
            if (!string.IsNullOrWhiteSpace(savedName) && !present.Contains(savedName))
                items.Add($"{savedName} (not present)");
            return items;
        }

        /// <summary>The device name a device list's selection stands for: null for "(none)", the saved name for a "(not present)" row.</summary>
        private static string? DeviceNameFromSelection(object? selected)
        {
            if (selected is not string s || s == NoDeviceEntry)
                return null;
            const string suffix = " (not present)";
            return s.EndsWith(suffix, StringComparison.Ordinal) ? s[..^suffix.Length] : s;
        }

        public SharedSettings Settings => _settings;

        private void LoadToUi()
        {
            SoundfontPathTextBox.Text = _settings.DefaultSoundfontPath ?? string.Empty;
            DefaultVelocityTextBox.Text = _settings.DefaultVelocity.ToString();

            var backends = (IEnumerable<BackendItem>)PlaybackBackendComboBox.ItemsSource;
            PlaybackBackendComboBox.SelectedItem = backends.FirstOrDefault(x => x.Backend == _settings.PlaybackBackend) ?? backends.First();

            var items = (IEnumerable<ProgramItem>)DefaultProgramComboBox.ItemsSource;
            DefaultProgramComboBox.SelectedItem = items.FirstOrDefault(x => x.Program == _settings.DefaultProgram) ?? items.FirstOrDefault();

            // Highlight the installed entry matching the current path (if any),
            // without letting the handler rewrite the textbox we just set.
            _suppressInstalledSelection = true;
            var installed = (IEnumerable<InstalledSoundfontItem>)InstalledSoundfontComboBox.ItemsSource;
            InstalledSoundfontComboBox.SelectedItem = installed.FirstOrDefault(
                x => PathsEqual(x.Path, _settings.DefaultSoundfontPath));
            _suppressInstalledSelection = false;

            // Reverb — suppressed so seeding the slider values doesn't fire a preview.
            // (The Room drop list needs no suppression: its SelectedItemChanged
            // fires only on a user pick, never on the assignment below.)
            _suppressReverbPreview = true;
            _selectedRoomSelector = _settings.ReverbImpulseResponse;
            ReverbRoomDropList.SelectedItem = FindRoomItem(_selectedRoomSelector);
            ReverbEnabledCheck.IsChecked = _settings.ReverbEnabled;
            ReverbSizeSlider.Value = Math.Clamp(_settings.ReverbSize, 0.0, 1.0);
            ReverbDampingSlider.Value = Math.Clamp(_settings.ReverbDamping, 0.0, 1.0);
            ReverbWidthSlider.Value = Math.Clamp(_settings.ReverbWidth, 0.0, 10.0);
            ReverbLevelSlider.Value = Math.Clamp(_settings.ReverbLevel, 0.0, 1.0);
            UpdateReverbValueTexts();
            _suppressReverbPreview = false;

            // Stops — suppressed for the same reason: seeding the toggles and
            // sliders must not rebuild the running player.
            _suppressStopPreview = true;
            Diapason8Toggle.IsChecked = _settings.Diapason8Enabled;
            Diapason4Toggle.IsChecked = _settings.Diapason4Enabled;
            PianoToggle.IsChecked = _settings.PianoEnabled;
            MasterLevelSlider.Value = SoundfontStopSet.ClampLevel(_settings.MasterLevel);
            Diapason4LevelSlider.Value = SoundfontStopSet.ClampLevel(_settings.Diapason4Level);
            PianoLevelSlider.Value = SoundfontStopSet.ClampLevel(_settings.PianoLevel);
            PianoPathTextBox.Text = _settings.PianoSoundfontPath ?? string.Empty;
            VelocityCeilingSlider.Value = Services.Playback.AftertouchLevels.ClampCeiling(_settings.NewCompositionVelocityCeiling);
            UpdateStopValueTexts();
            UpdateVelocityCeilingText();
            _suppressStopPreview = false;

            for (int port = 0; port < _midiOutPortDeviceLists.Length; port++)
            {
                SelectDeviceEntry(_midiOutPortDeviceLists[port], _settings.MidiOutputDeviceNameOf(port));
                _midiOutPortShownDevices[port] = DeviceNameFromSelection(_midiOutPortDeviceLists[port].SelectedItem);
            }
            SelectDeviceEntry(MidiInDeviceCombo, _settings.MidiInputDeviceName);

            var plugins = (IEnumerable<PluginItem>)PluginInstrumentList.ItemsSource;
            PluginInstrumentList.SelectedItem =
                plugins.FirstOrDefault(x => x.Path != null && PathsEqual(x.Path, _settings.PluginInstrumentPath))
                ?? plugins.First();

            // The output toggles show the pair the open composition plays through now;
            // with no composition they show the fixed asset-mode behavior, disabled.
            ShowPlaybackOutputs();
            SoundfontOutputToggle.IsEnabled = _composition != null;
            MidiOutputToggle.IsEnabled = _composition != null;
            PluginOutputToggle.IsEnabled = _composition != null;
            VibratoToggle.IsEnabled = _composition != null;
            VibratoToggle.IsChecked = _composition?.VibratoEnabled ?? true;
        }

        // The pair the two toggles were last set to from code.
        private Services.Playback.PlaybackOutputs _outputsShown;

        private Services.Playback.PlaybackOutputs OutputsOnToggles => new(
            Soundfont: SoundfontOutputToggle.IsChecked == true,
            MidiOut: MidiOutputToggle.IsChecked == true,
            Plugin: PluginOutputToggle.IsChecked == true);

        private void ShowPlaybackOutputs()
        {
            _outputsShown = Services.Playback.PlaybackOutputs.InEffect(_composition);
            SoundfontOutputToggle.IsChecked = _outputsShown.Soundfont;
            MidiOutputToggle.IsChecked = _outputsShown.MidiOut;
            PluginOutputToggle.IsChecked = _outputsShown.Plugin;
        }

        // Kontakt opened or closed while this window was up (D281 eleventh amendment).
        // A pair the user has already changed here is left alone.
        private void OnKontaktReadyChanged(object? sender, EventArgs e)
        {
            if (OutputsOnToggles == _outputsShown) ShowPlaybackOutputs();
        }

        // ── The two drop bars (D281 second amendment) ──
        // Audio and MIDI are mutually exclusive: opening one rolls the other
        // closed. Which one is open is remembered in settings across runs; a
        // first-ever open shows the Audio bar open. Both closed is a state the
        // user can reach (closing the open bar) and is restored faithfully.

        private bool _syncingBars;

        private void WireDropBars()
        {
            // Restore before wiring the watchers, so the restore itself cannot
            // trigger the exclusivity handler. Bars are not Loaded yet, so the
            // state settles without animation.
            switch (_settings.AudioMidiDialogOpenBar)
            {
                case "MIDI": MidiBar.IsOpen = true; break;
                case "None": break;
                default: AudioBar.IsOpen = true; break; // null/"Audio": first time or Audio
            }

            var isOpen = System.ComponentModel.DependencyPropertyDescriptor.FromProperty(
                Controls.DropdownBar.IsOpenProperty, typeof(Controls.DropdownBar));
            isOpen?.AddValueChanged(AudioBar, Bar_IsOpenChanged);
            isOpen?.AddValueChanged(MidiBar, Bar_IsOpenChanged);

            Closed += (_, __) => SaveOpenBarState();
        }

        private void Bar_IsOpenChanged(object? sender, EventArgs e)
        {
            if (_syncingBars) return;
            _syncingBars = true;
            try
            {
                if (ReferenceEquals(sender, AudioBar) && AudioBar.IsOpen)
                    MidiBar.IsOpen = false;
                else if (ReferenceEquals(sender, MidiBar) && MidiBar.IsOpen)
                    AudioBar.IsOpen = false;
            }
            finally
            {
                _syncingBars = false;
            }
        }

        /// <summary>
        /// Writes which bar is open on every close, OK or Cancel alike — the bar
        /// state is window configuration, not a setting the OK button gates. A
        /// fresh load-modify-save keeps it from resurrecting values an OK just
        /// wrote or a Cancel declined.
        /// </summary>
        private void SaveOpenBarState()
        {
            try
            {
                var settings = _store.Load();
                settings.AudioMidiDialogOpenBar =
                    AudioBar.IsOpen ? "Audio" : MidiBar.IsOpen ? "MIDI" : "None";
                _store.Save(settings);
            }
            catch { }
        }

        private static void SelectDeviceEntry(Controls.DropList list, string? savedName)
        {
            var items = (IReadOnlyList<string>)list.ItemsSource;
            list.SelectedItem =
                items.FirstOrDefault(x => DeviceNameFromSelection(x) == savedName && !string.IsNullOrWhiteSpace(savedName))
                ?? items[0];
        }

        private void VelocityCeilingSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
            => UpdateVelocityCeilingText();

        /// <summary>
        /// Shows the ceiling and, beside it, the headroom that ceiling buys — the
        /// number that makes the setting mean something (D136 first amendment).
        /// </summary>
        private void UpdateVelocityCeilingText()
        {
            if (VelocityCeilingValue == null) return;
            int ceiling = Services.Playback.AftertouchLevels.ClampCeiling((int)Math.Round(VelocityCeilingSlider.Value));
            VelocityCeilingValue.Text = $"{ceiling}  ({Services.Playback.AftertouchLevels.HeadroomDb(ceiling):0.0} dB)";
        }

        private void StopToggle_Changed(object sender, RoutedEventArgs e) => PushStopPreview();

        private void StopLevelSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            UpdateStopValueTexts();
            PushStopPreview();
        }

        private void UpdateStopValueTexts()
        {
            if (MasterLevelValue != null) MasterLevelValue.Text = MasterLevelSlider.Value.ToString("0.00");
            if (Diapason4LevelValue != null) Diapason4LevelValue.Text = Diapason4LevelSlider.Value.ToString("0.00");
            if (PianoLevelValue != null) PianoLevelValue.Text = PianoLevelSlider.Value.ToString("0.00");
        }

        /// <summary>
        /// The stop set the controls currently describe. Built from a copy of the
        /// settings rather than from the live object, so a Cancel leaves nothing
        /// changed on disk even though the preview was heard.
        /// </summary>
        private SoundfontStopSet CurrentStopSetFromUi()
        {
            var preview = new SharedSettings
            {
                DefaultSoundfontPath = string.IsNullOrWhiteSpace(SoundfontPathTextBox.Text)
                    ? null
                    : SoundfontPathTextBox.Text.Trim(),
                MasterLevel = MasterLevelSlider.Value,
                Diapason8Enabled = Diapason8Toggle.IsChecked == true,
                Diapason4Enabled = Diapason4Toggle.IsChecked == true,
                Diapason4Level = Diapason4LevelSlider.Value,
                PianoEnabled = PianoToggle.IsChecked == true,
                PianoLevel = PianoLevelSlider.Value,
                PianoSoundfontPath = string.IsNullOrWhiteSpace(PianoPathTextBox.Text)
                    ? null
                    : PianoPathTextBox.Text.Trim(),
            };
            return SoundfontStopSet.FromSharedSettings(preview);
        }

        private void PushStopPreview()
        {
            if (_suppressStopPreview)
                return;
            _applyStopSetLive?.Invoke(CurrentStopSetFromUi());
        }

        private void ReverbSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            UpdateReverbValueTexts();
            PushReverbPreview();
        }

        private void ReverbEnabledCheck_Changed(object sender, RoutedEventArgs e)
            => PushReverbPreview();

        private void UpdateReverbValueTexts()
        {
            if (ReverbSizeValue != null) ReverbSizeValue.Text = ReverbSizeSlider.Value.ToString("0.00");
            if (ReverbDampingValue != null) ReverbDampingValue.Text = ReverbDampingSlider.Value.ToString("0.00");
            if (ReverbWidthValue != null) ReverbWidthValue.Text = ReverbWidthSlider.Value.ToString("0.0");
            if (ReverbLevelValue != null) ReverbLevelValue.Text = ReverbLevelSlider.Value.ToString("0.00");
        }

        private ReverbSettings CurrentReverbFromUi() => new()
        {
            Enabled = ReverbEnabledCheck.IsChecked == true,
            Size = ReverbSizeSlider.Value,
            Damping = ReverbDampingSlider.Value,
            Width = ReverbWidthSlider.Value,
            Level = ReverbLevelSlider.Value,
            // Carry the room the controls describe through the preview: the
            // persisted selection until the user picks in the Room drop list,
            // that pick afterwards. Without this, the first slider drag
            // silently switched the node to the auto-picked room until next
            // launch.
            ImpulseResponse = _selectedRoomSelector,
        };

        private void ReverbRoomDropList_SelectedItemChanged(object? sender, EventArgs e)
        {
            if (ReverbRoomDropList.SelectedItem is not RoomItem room)
                return;
            _selectedRoomSelector = room.Selector;
            PushReverbPreview();
        }

        /// <summary>
        /// The Room drop list's entries: every impulse-response .wav the engine
        /// can find (same folders the auto-pick searches), then the built-in
        /// synthetic room.
        /// </summary>
        private static IReadOnlyList<RoomItem> BuildRoomList()
        {
            var items = new List<RoomItem>();
            foreach (var (name, path) in Services.Playback.Convolution.ImpulseResponse.ListAvailable())
                items.Add(new RoomItem(name, path));
            items.Add(new RoomItem("Synthetic stone room",
                Services.Playback.Convolution.ImpulseResponse.SyntheticSelector));
            return items;
        }

        /// <summary>
        /// The list entry a stored room selector stands for: matched by full
        /// path, then by file name (the stored path may point at another
        /// worktree's copy of the same file), then the synthetic row. Null —
        /// no selection stored, or its file is gone — leaves the box blank.
        /// </summary>
        private RoomItem? FindRoomItem(string? selector)
        {
            if (string.IsNullOrWhiteSpace(selector))
                return null;

            var rooms = (IReadOnlyList<RoomItem>)ReverbRoomDropList.ItemsSource;
            if (selector.Equals(Services.Playback.Convolution.ImpulseResponse.SyntheticSelector,
                    StringComparison.OrdinalIgnoreCase))
                return rooms.FirstOrDefault(r => r.Selector ==
                    Services.Playback.Convolution.ImpulseResponse.SyntheticSelector);

            var byPath = rooms.FirstOrDefault(r => PathsEqual(r.Selector, selector));
            if (byPath != null)
                return byPath;

            try
            {
                var fileName = Path.GetFileNameWithoutExtension(selector);
                return rooms.FirstOrDefault(r =>
                    string.Equals(r.Name, fileName, StringComparison.OrdinalIgnoreCase));
            }
            catch
            {
                return null;
            }
        }

        private void PushReverbPreview()
        {
            if (_suppressReverbPreview)
                return;
            _applyReverbLive?.Invoke(CurrentReverbFromUi());
        }

        private void InstalledSoundfontComboBox_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            if (_suppressInstalledSelection)
                return;

            if (InstalledSoundfontComboBox.SelectedItem is InstalledSoundfontItem item)
            {
                SoundfontPathTextBox.Text = item.Path;
            }
        }

        private bool SaveFromUi(out string error)
        {
            error = string.Empty;

            _settings.DefaultSoundfontPath = string.IsNullOrWhiteSpace(SoundfontPathTextBox.Text)
                ? null
                : SoundfontPathTextBox.Text.Trim();

            if (PlaybackBackendComboBox.SelectedItem is BackendItem backend)
            {
                _settings.PlaybackBackend = backend.Backend;
            }

            if (DefaultProgramComboBox.SelectedItem is ProgramItem prog)
            {
                _settings.DefaultProgram = prog.Program;
            }

            if (!int.TryParse(DefaultVelocityTextBox.Text, out var vel) || vel < 0 || vel > 127)
            {
                error = "Default velocity must be an integer 0-127.";
                return false;
            }
            _settings.DefaultVelocity = vel;

            _settings.NewCompositionVelocityCeiling =
                Services.Playback.AftertouchLevels.ClampCeiling((int)Math.Round(VelocityCeilingSlider.Value));

            _settings.ReverbEnabled = ReverbEnabledCheck.IsChecked == true;
            _settings.ReverbImpulseResponse = _selectedRoomSelector;
            _settings.ReverbSize = ReverbSizeSlider.Value;
            _settings.ReverbDamping = ReverbDampingSlider.Value;
            _settings.ReverbWidth = ReverbWidthSlider.Value;
            _settings.ReverbLevel = ReverbLevelSlider.Value;

            _settings.MasterLevel = SoundfontStopSet.ClampLevel(MasterLevelSlider.Value);
            _settings.Diapason8Enabled = Diapason8Toggle.IsChecked == true;
            _settings.Diapason4Enabled = Diapason4Toggle.IsChecked == true;
            _settings.Diapason4Level = SoundfontStopSet.ClampLevel(Diapason4LevelSlider.Value);
            _settings.PianoEnabled = PianoToggle.IsChecked == true;
            _settings.PianoLevel = SoundfontStopSet.ClampLevel(PianoLevelSlider.Value);
            _settings.PianoSoundfontPath = string.IsNullOrWhiteSpace(PianoPathTextBox.Text)
                ? null
                : PianoPathTextBox.Text.Trim();

            var midiOutDevices = new string?[_midiOutPortDeviceLists.Length];
            for (int port = 0; port < midiOutDevices.Length; port++)
            {
                midiOutDevices[port] = DeviceNameFromSelection(_midiOutPortDeviceLists[port].SelectedItem);
                _settings.SetMidiOutputDeviceName(port, midiOutDevices[port]);
            }
            _settings.MidiInputDeviceName = DeviceNameFromSelection(MidiInDeviceCombo.SelectedItem);
            // Apply immediately: point the services at the chosen devices (or close
            // them on "(none)"), so no restart is needed. Each MIDI out pick has
            // already taken effect, so this changes a port only where the output
            // service and the lists differ, and tries again a port whose device is
            // chosen and not open.
            PointMidiOutPortsAt(midiOutDevices, retryPortsNotOpen: true);
            // The plugin instrument (D611) is this computer's setting. Naming another
            // closes the one loaded; the one named is loaded by OK when the open
            // composition plays through it, and otherwise when one first does.
            _settings.PluginInstrumentPath = (PluginInstrumentList.SelectedItem as PluginItem)?.Path;
            Services.Playback.PluginInstrumentOutput.Instance.Want(_settings.PluginInstrumentPath);

            Services.Midi.MidiInputService.Instance.Open(_settings.MidiInputDeviceName);

            // The output pair is COMPOSITION data (D281 item 1), written on OK like
            // everything else here; a Cancel leaves the composition untouched. The
            // setters mark the composition unsaved only on an actual change. A pair that
            // is in effect already is not written: it may be Kontakt's, which is never
            // saved with the composition (D281 eleventh amendment).
            if (_composition != null && OutputsOnToggles != Services.Playback.PlaybackOutputs.InEffect(_composition))
                Services.Playback.PlaybackOutputs.ChooseByHand(_composition, OutputsOnToggles);
            if (_composition != null) _composition.VibratoEnabled = VibratoToggle.IsChecked == true;

            return true;
        }

        private void BrowsePianoButton_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Filter = "SoundFont Files (*.sf2)|*.sf2|All Files (*.*)|*.*",
                Title = "Select Piano SoundFont File"
            };

            if (dialog.ShowDialog(this) == true)
            {
                PianoPathTextBox.Text = dialog.FileName;
                PushStopPreview();
            }
        }

        private void BrowseSoundfontButton_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Filter = "SoundFont Files (*.sf2)|*.sf2|All Files (*.*)|*.*",
                Title = "Select SoundFont File"
            };

            if (dialog.ShowDialog(this) == true)
            {
                SoundfontPathTextBox.Text = dialog.FileName;
            }
        }

        private void OkButton_Click(object sender, RoutedEventArgs e)
        {
            if (!SaveFromUi(out var error))
            {
                StatusText.Text = error;
                return;
            }

            try
            {
                _store.Save(_settings);
                SaveInstrumentRows();
                LoadPluginInstrumentIfPlayed();
                Accept();
            }
            catch (Exception ex)
            {
                StatusText.Text = ex.Message;
            }
        }

        /// <summary>
        /// The entries of the Plugin instrument list (D611): "(none)", every plugin
        /// installed on this computer, and, when the saved plugin's file is gone, its name
        /// with "(not present)", so an OK that does not touch the list keeps the saving.
        /// </summary>
        private static IReadOnlyList<PluginItem> BuildPluginList(string? savedPath)
        {
            var items = new List<PluginItem> { new(NoDeviceEntry, null) };
            items.AddRange(Services.Playback.PluginInstrumentOutput.InstalledPlugins()
                .Select(found => new PluginItem(found.Name, found.Path)));
            if (!string.IsNullOrWhiteSpace(savedPath) && !items.Any(x => x.Path != null && PathsEqual(x.Path, savedPath)))
                items.Add(new PluginItem($"{Path.GetFileNameWithoutExtension(savedPath)} (not present)", savedPath));
            return items;
        }

        /// <summary>
        /// Loads the plugin instrument now when the open composition plays through it, so
        /// the wait for a large plugin comes at OK and not at the first note. A plugin that
        /// cannot be loaded is told in a message; the settings are kept either way.
        /// </summary>
        private void LoadPluginInstrumentIfPlayed()
        {
            var plugin = Services.Playback.PluginInstrumentOutput.Instance;
            if (plugin.WantedPath == null || !Services.Playback.PlaybackOutputs.InEffect(_composition).Plugin)
                return;
            if (plugin.EnsureLoaded())
                return;
            MessageBoxLite.Show(
                $"The plugin {Path.GetFileNameWithoutExtension(plugin.WantedPath)} could not be loaded: {plugin.LoadError}.",
                "Plugin instrument", this);
        }

        private static IReadOnlyList<ProgramItem> BuildGeneralMidiProgramList()
        {
            return new[]
            {
                new ProgramItem("0 - Acoustic Grand Piano", 0),
                new ProgramItem("8 - Celesta", 8),
                new ProgramItem("11 - Vibraphone", 11),
                new ProgramItem("13 - Marimba", 13),
                new ProgramItem("19 - Church Organ", 19),
                new ProgramItem("40 - Violin", 40),
                new ProgramItem("52 - Choir Aahs", 52),
                new ProgramItem("73 - Flute", 73),
                new ProgramItem("74 - Recorder", 74),
            };
        }

        private static bool PathsEqual(string a, string? b)
        {
            if (string.IsNullOrWhiteSpace(b))
                return false;
            try
            {
                return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Discovers .sf2 files living in the SoundFonts folder(s) so the user can
        /// pick one by name instead of browsing. Scans the folder of the current
        /// default/chant fonts, a SoundFonts\ beside the executable, and — for the
        /// dev layout where the exe sits under bin\... — SoundFonts\ folders found
        /// by walking up toward the project root. De-duplicated by full path.
        /// </summary>
        private IReadOnlyList<InstalledSoundfontItem> BuildInstalledSoundfontList()
        {
            var dirs = new List<string>();

            void AddDirOf(string? filePath)
            {
                if (string.IsNullOrWhiteSpace(filePath))
                    return;
                try
                {
                    var d = Path.GetDirectoryName(filePath);
                    if (!string.IsNullOrEmpty(d))
                        dirs.Add(d);
                }
                catch { }
            }

            AddDirOf(_settings.DefaultSoundfontPath);
            AddDirOf(_settings.ChantSoundfontPath);
            dirs.Add(Path.Combine(AppContext.BaseDirectory, "SoundFonts"));

            var probe = new DirectoryInfo(AppContext.BaseDirectory);
            for (int i = 0; i < 6 && probe != null; i++)
            {
                dirs.Add(Path.Combine(probe.FullName, "SoundFonts"));
                probe = probe.Parent;
            }

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var items = new List<InstalledSoundfontItem>();
            foreach (var dir in dirs)
            {
                try
                {
                    if (!Directory.Exists(dir))
                        continue;
                    foreach (var file in Directory.EnumerateFiles(dir, "*.sf2"))
                    {
                        var full = Path.GetFullPath(file);
                        if (seen.Add(full))
                            items.Add(new InstalledSoundfontItem(Path.GetFileNameWithoutExtension(file), full));
                    }
                }
                catch { }
            }

            return items.OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase).ToList();
        }
    }
}
