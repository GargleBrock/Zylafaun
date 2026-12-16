using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Zylafaun.Models;
using Zylafaun.Models.Theory;
using Zylafaun.Services.Midi;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// Initializes one Voice/Surface channel: name, clef, pitch range, transposition,
    /// MIDI settings and display color. This control is what was once the body of
    /// SurfaceChannelInitializationDialog; it stands inside the sketch's Voice / Surface
    /// Channel Creation drawer, under the channel buttons, with no bar of its own
    /// (D484), and the dialog window remains as a thin host for callers that need it
    /// modal. In the drawer it rests disabled (<see cref="Rest"/>) until a clef is
    /// chosen. OK validates and raises
    /// <see cref="Committed"/>; Cancel raises <see cref="Cancelled"/>. Only those two
    /// buttons submit or dismiss. In the Sketch the entry's own OK / Cancel lane is not
    /// shown (<see cref="ShowsButtonLane"/>, D558): the Sketch's Set Values / Keep Edits
    /// and Cancel buttons under the channel list call <see cref="Accept"/> and
    /// <see cref="Abort"/>.
    /// </summary>
    public partial class SurfaceChannelInitializationControl : UserControl
    {
        private readonly List<ClefTypeItem> _clefTypes;
        private readonly List<MidiProgramItem> _midiPrograms;
        /// <summary>The 128 MIDI pitches, index = note number; the From and To lists'
        /// values (D80 amendment 9: picked in an octave's submenu).</summary>
        private readonly List<PitchEntry> _pitches = new();
        private Color _selectedColor = Color.FromRgb(29, 221, 224); // Default cyan

        /// <summary>Shows pitch <paramref name="number"/> in a From or To list; outside
        /// 0..127 the list shows nothing.</summary>
        private void SetPitch(DropList list, int number)
            => list.PickedEntry = number >= 0 && number < _pitches.Count ? _pitches[number] : null;

        /// <summary>The pitch a From or To list shows, or -1 when it shows none.</summary>
        private static int PitchOf(DropList list)
            => list.PickedEntry is PitchEntry pitch ? pitch.Number : -1;

        // The MIDI numbers the Channel list offers, 1 to 48, as the text each entry shows.
        private readonly List<string> _midiNumbers =
            Enumerable.Range(StaffMidiNumbers.Lowest, StaffMidiNumbers.Highest).Select(i => i.ToString()).ToList();

        /// <summary>Shows MIDI number <paramref name="number"/> in the Channel list; outside
        /// 1..48 the list shows nothing.</summary>
        private void SetMidiNumber(int number)
            => MidiChannelComboBox.PickedEntry =
                number >= StaffMidiNumbers.Lowest && number <= _midiNumbers.Count ? _midiNumbers[number - 1] : null;

        /// <summary>The MIDI number the Channel list shows, or 0 when it shows none.</summary>
        private int MidiNumberShown()
            => MidiChannelComboBox.PickedEntry is string text && int.TryParse(text, out int number) ? number : 0;

        public string ChannelName { get; private set; } = "";
        public ClefType SelectedClefType { get; private set; } = ClefType.TrebleG;
        public int LowestPitch { get; private set; }
        public int HighestPitch { get; private set; }
        public int OctaveOffset { get; private set; }
        public int SemitoneOffset { get; private set; }
        public bool IsPercussion { get; private set; }
        public bool UseDrumMap { get; private set; }
        public int MidiChannel { get; private set; } = 1;
        public int MidiProgram { get; private set; }
        public Color DisplayColor { get; private set; } = Color.FromRgb(29, 221, 224);

        /// <summary>Raised when OK has validated and captured the entry.</summary>
        public event EventHandler? Committed;

        /// <summary>Raised when Cancel dismisses the entry.</summary>
        public event EventHandler? Cancelled;

        /// <summary>
        /// Raised each time he changes a field of an open entry: a list choice made,
        /// a color chosen, the name box left (D484 second amendment). The host writes
        /// the entry to the channel at once, so a change shows without OK.
        /// </summary>
        public event EventHandler? Changed;

        /// <summary>
        /// Raised at every change he makes in an open entry, each keystroke in the name box
        /// included (D484 fifteenth amendment): after <see cref="Changed"/> where that is
        /// raised too. <see cref="HasChangedSinceOpened"/> then says whether the entry now
        /// differs from what it was opened with.
        /// </summary>
        public event EventHandler? Edited;

        /// <summary>Above zero while the entry is being filled by code, so its
        /// controls' change events report nothing.</summary>
        private int _filling;

        private void RaiseChanged()
        {
            if (_filling > 0 || !IsEnabled) return;
            Changed?.Invoke(this, EventArgs.Empty);
            Edited?.Invoke(this, EventArgs.Empty);
        }

        private void RaiseEdited()
        {
            if (_filling > 0 || !IsEnabled) return;
            Edited?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Every field of the entry as it stands: the name as typed, each list's
        /// pick, the color and whether it was chosen.</summary>
        private (string Name, int Clef, int Lowest, int Highest, int Octave, int Semitone,
            int Channel, int Program, Color Color, bool ColorChosen) ReadFields() =>
            (ChannelNameTextBox.Text, ClefTypeComboBox.SelectedIndex,
             PitchOf(LowestPitchComboBox), PitchOf(HighestPitchComboBox),
             OctaveOffsetComboBox.SelectedIndex, SemitoneOffsetComboBox.SelectedIndex,
             MidiNumberShown(), MidiProgramComboBox.SelectedIndex,
             _selectedColor, _colorChosen);

        /// <summary>The fields as the last <c>Open</c> left them.</summary>
        private (string Name, int Clef, int Lowest, int Highest, int Octave, int Semitone,
            int Channel, int Program, Color Color, bool ColorChosen)? _asOpened;

        /// <summary>
        /// True while the open entry differs in any field from what it was opened with (D484
        /// fifteenth amendment); false at rest. A value changed and then set back to what it
        /// was counts as no change.
        /// </summary>
        public bool HasChangedSinceOpened => IsEnabled && _asOpened is { } opened && ReadFields() != opened;

        public SurfaceChannelInitializationControl()
        {
            InitializeComponent();

            // D484 (his order 2026-11-10): "Treble", not "Treble (G)"; no Treble 15ma.
            // D484 first amendment: "Bass", not "Bass (F)"; Alto keeps its (C).
            _clefTypes = new List<ClefTypeItem>
            {
                new ClefTypeItem(ClefType.TrebleG, "Treble"),
                new ClefTypeItem(ClefType.TrebleG_OctaveUp, "Treble 8va"),
                new ClefTypeItem(ClefType.TrebleG_OctaveDown, "Treble 8vb"),
                new ClefTypeItem(ClefType.TrebleG_DoubleOctaveDown, "Treble 15mb"),
                new ClefTypeItem(ClefType.AltoC, "Alto (C)"),
                new ClefTypeItem(ClefType.TenorC, "Tenor (C)"),
                new ClefTypeItem(ClefType.SopranoC, "Soprano (C)"),
                new ClefTypeItem(ClefType.BaritoneF, "Baritone (F)"),
                new ClefTypeItem(ClefType.BassF, "Bass"),
                new ClefTypeItem(ClefType.Percussion, "Percussion"),
                new ClefTypeItem(ClefType.PercussionWithDrumMap, "Drum Map")
            };
            ClefTypeComboBox.ItemsSource = _clefTypes;
            ClefTypeComboBox.DisplayMemberPath = nameof(ClefTypeItem.DisplayName);

            // MIDI note numbers 0-127, shown with their note names. D80 amendment 9 (his
            // choice 2026-11-25, "1, submenus"): 128 entries are too long for the screen,
            // so From and To open on the eleven octaves, C-1 – B-1 to C9 – G9, and an
            // octave opens its notes beside it; the note picked is the list's value.
            for (int i = 0; i < 128; i++)
            {
                _pitches.Add(new PitchEntry(i, $"{GetNoteName(i)} ({i})"));
            }
            var octaves = new List<DropListSubmenu>();
            for (int first = 0; first < 128; first += 12)
            {
                int last = Math.Min(first + 11, 127);
                octaves.Add(new DropListSubmenu(
                    $"{GetNoteName(first)} – {GetNoteName(last)}",
                    _pitches.GetRange(first, last - first + 1).Cast<object>().ToList()));
            }
            LowestPitchComboBox.ItemsSource = octaves;
            HighestPitchComboBox.ItemsSource = octaves;
            LowestPitchComboBox.SubmenuEntryPicked += (_, _) => RaiseChanged();
            HighestPitchComboBox.SubmenuEntryPicked += (_, _) => RaiseChanged();

            OctaveOffsetComboBox.ItemsSource = Enumerable.Range(-4, 9).Select(i => i.ToString()).ToList();
            SemitoneOffsetComboBox.ItemsSource = Enumerable.Range(-11, 23).Select(i => i.ToString()).ToList();
            // The staff's MIDI number, 1 to 48 (D281 fourth and seventh amendments). Forty-eight
            // entries are too long for the screen (D80 amendment 9), so the list opens on three
            // groups of sixteen, one for each MIDI out port, and the number picked is the
            // list's value.
            var ports = new List<DropListSubmenu>();
            for (int first = 0; first < _midiNumbers.Count; first += MidiChannelRouting.ChannelsPerPort)
            {
                ports.Add(new DropListSubmenu(
                    $"{first + 1}–{first + MidiChannelRouting.ChannelsPerPort}",
                    _midiNumbers.GetRange(first, MidiChannelRouting.ChannelsPerPort).Cast<object>().ToList()));
            }
            MidiChannelComboBox.ItemsSource = ports;
            MidiChannelComboBox.SubmenuEntryPicked += (_, _) => RaiseChanged();

            _midiPrograms = GetGeneralMidiPrograms();
            MidiProgramComboBox.ItemsSource = _midiPrograms;
            MidiProgramComboBox.DisplayMemberPath = nameof(MidiProgramItem.Name);

            // A disabled entry reads as disabled as a whole (D484): the house text
            // boxes and labels keep their colors when disabled, so the fields and the
            // buttons dim. The OK / Cancel lane's own background does not (D484
            // fourteenth amendment: the Sketch's lane stays black at rest).
            IsEnabledChanged += (_, _) =>
            {
                double opacity = IsEnabled ? 1.0 : DisabledOpacity;
                EntryFields.Opacity = opacity;
                ButtonRow.Opacity = opacity;
            };

            // D484 second amendment: every change he makes is reported at once.
            foreach (var combo in new[] { OctaveOffsetComboBox,
                         SemitoneOffsetComboBox, MidiProgramComboBox })
            {
                combo.SelectionChanged += (_, _) => RaiseChanged();
            }
            ChannelNameTextBox.LostKeyboardFocus += (_, _) => RaiseChanged();
            // D484 fifteenth amendment: a keystroke in the name box is a change too (the
            // name reaches the channel when the box loses the keyboard, as before).
            ChannelNameTextBox.TextChanged += (_, _) => RaiseEdited();

            Open(ClefType.TrebleG);
        }

        /// <summary>How far the fields and buttons dim while the entry rests disabled.</summary>
        public const double DisabledOpacity = 0.45;

        /// <summary>
        /// The background of the lane holding OK and Cancel (D484 fourteenth amendment):
        /// clear unless the host sets one; the Sketch's voice drawer sets it black.
        /// </summary>
        public Brush? ButtonLaneBackground
        {
            get => ButtonLane.Background;
            set => ButtonLane.Background = value;
        }

        /// <summary>
        /// Whether the entry shows its own OK / Cancel lane (true by default, as the modal
        /// Surface Channel Initialization window has it). The Sketch's voice drawer sets it
        /// false (D558): its OK and Cancel act on the whole sketch, at the very bottom of the
        /// Sketch window, and the entry closes with Set Values or Keep Edits and its own
        /// Cancel under the channel list, which call <see cref="Accept"/> and
        /// <see cref="Abort"/>.
        /// </summary>
        public bool ShowsButtonLane
        {
            get => ButtonLane.Visibility == Visibility.Visible;
            set => ButtonLane.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>
        /// The space between the OK / Cancel lane's edges and its buttons; by default
        /// 6px above and 10px left, right and below, as the buttons stood before the lane
        /// had a background of its own.
        /// </summary>
        public Thickness ButtonLanePadding
        {
            get => ButtonLane.Padding;
            set => ButtonLane.Padding = value;
        }

        /// <summary>
        /// Puts the entry at rest (D484, the sketch's channel drawer): emptied, and
        /// every control disabled until a clef is chosen — a channel-creation button
        /// pressed, or a channel in the list double-clicked — which calls one of the
        /// <c>Open</c> overloads and enables it again.
        /// </summary>
        public void Rest()
        {
            _filling++;
            ChannelNameTextBox.Text = "";
            ClefTypeComboBox.SelectedIndex = -1;
            SetPitch(LowestPitchComboBox, -1);
            SetPitch(HighestPitchComboBox, -1);
            OctaveOffsetComboBox.SelectedIndex = -1;
            SemitoneOffsetComboBox.SelectedIndex = -1;
            SetMidiNumber(0);
            MidiProgramComboBox.SelectedIndex = -1;
            ColorPreview.Background = Brushes.Transparent;
            IsEnabled = false;
            _asOpened = null;
            _filling--;
        }

        /// <summary>Seeds the entry for a new channel of the given clef.</summary>
        public void Open(ClefType clefType)
        {
            _filling++;
            IsEnabled = true;
            int clefIndex = _clefTypes.FindIndex(c => c.ClefType == clefType);
            ClefTypeComboBox.SelectedIndex = clefIndex >= 0 ? clefIndex : 0;

            SetDefaultRangeForClef(clefType);
            OctaveOffsetComboBox.SelectedIndex = 4;    // 0 offset
            SemitoneOffsetComboBox.SelectedIndex = 11; // 0 offset
            SetMidiNumber(StaffMidiNumbers.Lowest);
            MidiProgramComboBox.SelectedIndex = 0;     // Acoustic Grand Piano

            var clefItem = _clefTypes.FirstOrDefault(c => c.ClefType == clefType);
            ChannelNameTextBox.Text = $"{clefItem?.DisplayName ?? "Channel"} 1";

            _selectedColor = Color.FromRgb(29, 221, 224);
            _colorChosen = false;
            ColorPreview.Background = new SolidColorBrush(_selectedColor);
            _asOpened = ReadFields();
            _filling--;
        }

        /// <summary>Seeds the entry from an existing channel's data.</summary>
        public void Open(SurfaceChannelData existing)
        {
            _filling++;
            Open(existing.ClefType);

            ChannelNameTextBox.Text = existing.ChannelName;
            SetPitch(LowestPitchComboBox, existing.LowestPitch);
            SetPitch(HighestPitchComboBox, existing.HighestPitch);
            OctaveOffsetComboBox.SelectedIndex = existing.OctaveOffset + 4;   // range is -4..+4
            SemitoneOffsetComboBox.SelectedIndex = existing.SemitoneOffset + 11; // range is -11..+11
            SetMidiNumber(existing.MidiChannel);     // the staff's MIDI number, 1 to 48

            var programItem = _midiPrograms.FirstOrDefault(p => p.ProgramNumber == existing.MidiProgram);
            if (programItem != null)
            {
                MidiProgramComboBox.SelectedItem = programItem;
            }

            _selectedColor = existing.DisplayColor;
            _colorChosen = existing.ColorChosen;
            ColorPreview.Background = new SolidColorBrush(_selectedColor);
            _asOpened = ReadFields();
            _filling--;
        }

        private void SetDefaultRangeForClef(ClefType clefType)
        {
            switch (clefType)
            {
                case ClefType.TrebleG:
                    SetPitch(LowestPitchComboBox, 60);  // C4
                    SetPitch(HighestPitchComboBox, 84); // C6
                    break;
                case ClefType.TrebleG_OctaveUp:
                    SetPitch(LowestPitchComboBox, 72);  // C5
                    SetPitch(HighestPitchComboBox, 96); // C7
                    break;
                case ClefType.BassF:
                case ClefType.BaritoneF:
                    SetPitch(LowestPitchComboBox, 36);  // C2
                    SetPitch(HighestPitchComboBox, 60); // C4
                    break;
                case ClefType.AltoC:
                case ClefType.TenorC:
                case ClefType.SopranoC:
                    SetPitch(LowestPitchComboBox, 48);  // C3
                    SetPitch(HighestPitchComboBox, 72); // C5
                    break;
                case ClefType.Percussion:
                case ClefType.PercussionWithDrumMap:
                    SetPitch(LowestPitchComboBox, 35);  // Acoustic Bass Drum
                    SetPitch(HighestPitchComboBox, 81); // Open Triangle
                    break;
                default:
                    SetPitch(LowestPitchComboBox, 48);  // C3
                    SetPitch(HighestPitchComboBox, 72); // C5
                    break;
            }
        }

        private static string GetNoteName(int midiNote)
        {
            string[] noteNames = { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };
            int octave = (midiNote / 12) - 1;
            string note = noteNames[midiNote % 12];
            return $"{note}{octave}";
        }

        private void ClefTypeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ClefTypeComboBox.SelectedItem is ClefTypeItem item)
            {
                _filling++;
                SetDefaultRangeForClef(item.ClefType);
                _filling--;
                RaiseChanged();
            }
        }

        /// <summary>
        /// D522: the composition's channels as the color window's palette shows them, the one
        /// this entry is open on marked as being colored. Set by the host; null shows the
        /// window with one patch for the color being set.
        /// </summary>
        public Func<IReadOnlyList<Dialogs.ChannelColorPatch>>? PaletteSource { get; set; }

        /// <summary>D522: whether the open channel's color has been chosen in the color window.</summary>
        public bool DisplayColorChosen { get; private set; }

        private bool _colorChosen;

        private void ChooseColorButton_Click(object sender, RoutedEventArgs e)
        {
            var colorDialog = new Dialogs.ChannelColorDialog(_selectedColor, PaletteSource?.Invoke())
            {
                Owner = Window.GetWindow(this)
            };

            if (colorDialog.ShowDialog() == true)
            {
                ChooseColor(colorDialog.SelectedColor);
            }
        }

        /// <summary>Takes a color as chosen by him: shown in the preview, the color counted
        /// as chosen (D522), and reported.</summary>
        public void ChooseColor(Color color)
        {
            _selectedColor = color;
            _colorChosen = true;
            ColorPreview.Background = new SolidColorBrush(_selectedColor);
            RaiseChanged();
        }

        private void OK_Click(object sender, RoutedEventArgs e) => Accept();

        /// <summary>
        /// OK's work, also done by the Sketch's Set Values / Keep Edits button (D484
        /// fifteenth and sixteenth amendments) and by its whole-sketch OK (D558): checks the entry (a name is required; the lowest pitch must not be
        /// above the highest), telling him when it fails, then reads it and raises
        /// <see cref="Committed"/>.
        /// </summary>
        public void Accept()
        {
            if (string.IsNullOrWhiteSpace(ChannelNameTextBox.Text))
            {
                MessageBoxLite.Show("Please enter a channel name.", "Validation Error", Window.GetWindow(this));
                return;
            }

            if (PitchOf(LowestPitchComboBox) > PitchOf(HighestPitchComboBox))
            {
                MessageBoxLite.Show("Lowest pitch must be less than or equal to highest pitch.",
                    "Validation Error", Window.GetWindow(this));
                return;
            }

            Capture();
            Committed?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Reads the entry into the properties without a word to him. False, and
        /// nothing read, while the entry would not pass OK's checks (no name, or the
        /// lowest pitch above the highest) or a list stands empty.
        /// </summary>
        public bool TryCapture()
        {
            if (string.IsNullOrWhiteSpace(ChannelNameTextBox.Text)) return false;
            if (PitchOf(LowestPitchComboBox) > PitchOf(HighestPitchComboBox)) return false;
            if (PitchOf(LowestPitchComboBox) < 0 || OctaveOffsetComboBox.SelectedItem is null ||
                SemitoneOffsetComboBox.SelectedItem is null || MidiNumberShown() == 0)
            {
                return false;
            }
            Capture();
            return true;
        }

        private void Capture()
        {
            ChannelName = ChannelNameTextBox.Text;
            SelectedClefType = (ClefTypeComboBox.SelectedItem as ClefTypeItem)?.ClefType ?? ClefType.TrebleG;
            LowestPitch = PitchOf(LowestPitchComboBox);
            HighestPitch = PitchOf(HighestPitchComboBox);
            OctaveOffset = int.Parse((string)OctaveOffsetComboBox.SelectedItem);
            SemitoneOffset = int.Parse((string)SemitoneOffsetComboBox.SelectedItem);
            IsPercussion = false;
            UseDrumMap = false;
            MidiChannel = MidiNumberShown();
            MidiProgram = (MidiProgramComboBox.SelectedItem as MidiProgramItem)?.ProgramNumber ?? 0;
            DisplayColor = _selectedColor;
            DisplayColorChosen = _colorChosen;
        }

        private void Cancel_Click(object sender, RoutedEventArgs e) => Abort();

        /// <summary>Cancel's work, also done by the Cancel beside the Sketch's Set Values /
        /// Keep Edits button (D484 fifteenth and sixteenth amendments): raises
        /// <see cref="Cancelled"/>.</summary>
        public void Abort() => Cancelled?.Invoke(this, EventArgs.Empty);

        private static List<MidiProgramItem> GetGeneralMidiPrograms()
        {
            return new List<MidiProgramItem>
            {
                new MidiProgramItem(0, "Acoustic Grand Piano"),
                new MidiProgramItem(1, "Bright Acoustic Piano"),
                new MidiProgramItem(4, "Electric Piano 1"),
                new MidiProgramItem(5, "Electric Piano 2"),
                new MidiProgramItem(6, "Harpsichord"),
                new MidiProgramItem(24, "Acoustic Guitar (nylon)"),
                new MidiProgramItem(25, "Acoustic Guitar (steel)"),
                new MidiProgramItem(26, "Electric Guitar (jazz)"),
                new MidiProgramItem(27, "Electric Guitar (clean)"),
                new MidiProgramItem(32, "Acoustic Bass"),
                new MidiProgramItem(33, "Electric Bass (finger)"),
                new MidiProgramItem(34, "Electric Bass (pick)"),
                new MidiProgramItem(40, "Violin"),
                new MidiProgramItem(41, "Viola"),
                new MidiProgramItem(42, "Cello"),
                new MidiProgramItem(48, "String Ensemble 1"),
                new MidiProgramItem(56, "Trumpet"),
                new MidiProgramItem(57, "Trombone"),
                new MidiProgramItem(64, "Soprano Sax"),
                new MidiProgramItem(65, "Alto Sax"),
                new MidiProgramItem(66, "Tenor Sax"),
                new MidiProgramItem(67, "Baritone Sax"),
                new MidiProgramItem(73, "Flute"),
                new MidiProgramItem(74, "Recorder"),
                new MidiProgramItem(80, "Lead 1 (square)"),
                new MidiProgramItem(81, "Lead 2 (sawtooth)"),
            };
        }

        private sealed class ClefTypeItem
        {
            public ClefType ClefType { get; }
            public string DisplayName { get; }

            public ClefTypeItem(ClefType clefType, string displayName)
            {
                ClefType = clefType;
                DisplayName = displayName;
            }
        }

        /// <summary>One MIDI pitch as the From and To lists show it: "C4 (60)".</summary>
        private sealed class PitchEntry
        {
            public int Number { get; }
            public string Name { get; }

            public PitchEntry(int number, string name)
            {
                Number = number;
                Name = name;
            }

            public override string ToString() => Name;
        }

        private sealed class MidiProgramItem
        {
            public int ProgramNumber { get; }
            public string Name { get; }

            public MidiProgramItem(int programNumber, string name)
            {
                Name = $"{programNumber}: {name}";
                ProgramNumber = programNumber;
            }
        }
    }
}
