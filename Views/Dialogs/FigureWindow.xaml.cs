using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint.Figures;
using Zylafaun.Services.Notation;
using Zylafaun.Services.Playback;
using Zylafaun.Services.Styles;
using Zylafaun.ViewModels;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Help;

namespace Zylafaun.Views.Dialogs
{
    /// <summary>
    /// The figure window (ruling C204, twenty-second amendment, 2026-12-30): a name, one staff, the keypad, Play, Save, Cancel. A
    /// figure of the user's own is written here for the one list every style reads (<see cref="EnteredFigureLibrary"/>). The
    /// notes and what is done to them are a <see cref="FigureEntry"/>; this class passes the mouse, the keys and the keypad on.
    /// </summary>
    public partial class FigureWindow : DialogLiteWindow, IKeypadHost
    {
        private const string CardPage = "figure-window-cards.md";

        /// <summary>The keypad's lengths, in semiquavers: the house layout's sixteenth, eighth, quarter and half.</summary>
        private static readonly (KeypadKey Key, int BaseNote, int Semiquavers, string Name)[] Lengths =
        {
            (KeypadKey.Num9, 16, 1, "semiquaver"), (KeypadKey.Num8, 8, 2, "quaver"), (KeypadKey.Num4, 4, 4, "crotchet"), (KeypadKey.Num2, 2, 8, "minim"),
        };

        private const int CrotchetMilliseconds = 60000 / 72, Channel = 15, Velocity = 90;

        private readonly EnteredFigureLibrary _figures;
        private readonly string? _inPlaceOf;
        private readonly IReadOnlyList<FigureEntry.Note> _notesAtFirst;
        private readonly string _nameAtFirst;
        private CancellationTokenSource? _playing;
        private bool _mayClose;

        public FigureWindow() : this(EnteredFigureLibrary.Current, null) { }

        /// <summary>A window for a new figure of that list, or for <paramref name="figure"/> of it.</summary>
        public FigureWindow(EnteredFigureLibrary figures, EnteredFigure? figure)
        {
            InitializeComponent();
            _figures = figures;
            _inPlaceOf = figure?.Name;
            Entry = FigureEntry.Of(figure);
            _notesAtFirst = Entry.Notes;
            NameBox.Text = _nameAtFirst = figure?.Name ?? "";
            Staff.Entry = Entry;
            Entry.Changed += (_, _) => ShowTheState();
            Pad.CurrentMode = Keys();
            ShowTheState();
            HelpPageCardWords.GiveCard(NameBox, "Name", CardPage, "Name");
            HelpPageCardWords.GiveCard(Staff, "The staff", CardPage, "Staff");
            Staff.MouseRightButtonUp += Staff_MouseRightButtonUp;
            Loaded += (_, _) => { if (NameBox.Text.Length == 0) NameBox.Focus(); };
            Closed += (_, _) => StopPlaying();
        }

        /// <summary>The notes being written.</summary>
        public FigureEntry Entry { get; }

        protected override void OnHelpRequested() => HelpService.Show("figure-window", this);

        private void ShowTheState()
        {
            PlayButton.IsEnabled = Entry.Notes.Count > 0;
            Pad.RefreshKeyStates();
        }

        // ── The keypad ───────────────────────────────────────────────────────────

        private KeypadModeDefinition Keys()
        {
            var mode = new KeypadModeDefinition { Name = "FIGURE · NOTES", HasLane = false };
            foreach (var (key, baseNote, semiquavers, name) in Lengths)
                mode.KeyDefinitions[key] = new KeypadButtonDefinition
                {
                    Content = Glyph(KeypadDurationLayout.Notes.First(n => n.BaseNote == baseNote).Glyph),
                    ToolTip = $"The highlighted note, or the notes written next: a {name}.",
                    Command = new RelayCommand(_ => Entry.SetLength(semiquavers)),
                };
            mode.KeyDefinitions[KeypadKey.Decimal] = new KeypadButtonDefinition
            {
                Content = Glyph("·"),
                ToolTip = "A dot on that length; again takes it off.",
                Command = new RelayCommand(_ => Entry.ToggleDot(), _ => Entry.LengthWithoutDot > 1),
            };
            mode.LitKeys = () => Lengths.Where(l => l.Semiquavers == Entry.LengthWithoutDot).Select(l => l.Key)
                .Concat(Entry.Dotted ? new[] { KeypadKey.Decimal } : Array.Empty<KeypadKey>());
            return mode;
        }

        private static TextBlock Glyph(string text) => new()
        {
            Text = text, FontSize = 28, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };

        // The numeric keypad's keys press the pad's from anywhere in the window but the name box (D175). The pad always
        // stands in the window: K has nothing to open or to close.
        public bool IsKeypadAvailable => true;
        public bool IsKeypadOpen => true;
        public void OpenKeypad() { }
        public void CloseKeypad() { }
        public void SetKeypadAsideForHandoff() { }
        public Popup? HostedKeypadPopup => null;

        public bool TryExecuteKeypadKey(KeypadKey key)
        {
            if (Pad.CurrentMode?.KeyDefinitions.ContainsKey(key) != true) return false;
            Pad.ExecuteKey(key);
            return true;
        }

        // ── The keys and the menu ────────────────────────────────────────────────

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            base.OnPreviewKeyDown(e);
            if (e.Handled || Keyboard.FocusedElement is TextBoxBase) return;
            e.Handled = DoKey(e.Key, Keyboard.Modifiers);
        }

        /// <summary>What a key does to the notes; false for a key that does nothing here.</summary>
        internal bool DoKey(Key key, ModifierKeys modifiers)
        {
            if (key == Key.Z && modifiers.HasFlag(ModifierKeys.Control))
            {
                if (modifiers.HasFlag(ModifierKeys.Shift)) Entry.Redo(); else Entry.Undo();
                return true;
            }
            if (modifiers != ModifierKeys.None) return false;
            switch (key)
            {
                case Key.Up: return Entry.Step(1);
                case Key.Down: return Entry.Step(-1);
                case Key.Left or Key.Right when Entry.Highlighted is { } at:
                    Entry.Highlight(Math.Clamp(at + (key == Key.Left ? -1 : 1), 0, Entry.Notes.Count - 1));
                    return true;
                case Key.Delete or Key.Back: return Entry.Delete();
                default: return false;
            }
        }

        private void Staff_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            if (Staff.NoteAt(e.GetPosition(Staff)) is { } note) Entry.Highlight(note);
            var menu = DarkContextMenu.Create();
            void Add(string header, bool enabled, Action act)
            {
                var item = new MenuItem { Header = header, IsEnabled = enabled };
                item.Click += (_, _) => act();
                menu.Items.Add(item);
            }
            Add("Delete Note", Entry.Highlighted is not null, () => Entry.Delete());
            Add("Undo", Entry.CanUndo, Entry.Undo);
            Add("Redo", Entry.CanRedo, Entry.Redo);
            menu.PlacementTarget = Staff;
            menu.IsOpen = true;
        }

        // ── Play ─────────────────────────────────────────────────────────────────

        /// <summary>The notes as they sound: the staff's natural notes, 72 crotchets to the minute, the last one a crotchet.</summary>
        internal static List<ScheduledNote> Sounding(IReadOnlyList<FigureEntry.Note> notes)
        {
            var sounding = new List<ScheduledNote>();
            int at = 0;
            for (int i = 0; i < notes.Count; i++)
            {
                int length = i < notes.Count - 1 ? notes[i].Semiquavers : 4;
                sounding.Add(new ScheduledNote(Channel, StaffPitchGeometry.DiatonicToMidi(StaffPitchGeometry.Diatonic(4, 2) + notes[i].Place), Velocity,
                    System.TimeSpan.FromMilliseconds(at * CrotchetMilliseconds / 4.0), System.TimeSpan.FromMilliseconds(length * CrotchetMilliseconds / 4.0)));
                at += length;
            }
            return sounding;
        }

        private async void Play_Click(object sender, RoutedEventArgs e)
        {
            StopPlaying();
            if (Entry.Notes.Count == 0 || Application.Current?.MainWindow is not MainWindow main) return;
            var cancellation = _playing = new CancellationTokenSource();
            try
            {
                await main.SharedSoundfontPlayer.PlayScheduledAsync(Sounding(Entry.Notes), cancellation.Token, i => Staff.Playing = i);
            }
            catch (OperationCanceledException) { }
            finally
            {
                if (ReferenceEquals(_playing, cancellation)) { _playing = null; Staff.Playing = null; }
                cancellation.Dispose();
            }
        }

        private void StopPlaying()
        {
            var running = _playing;
            _playing = null;
            Staff.Playing = null;
            if (running is null) return;
            try { running.Cancel(); } catch (ObjectDisposedException) { }
            (Application.Current?.MainWindow as MainWindow)?.SharedSoundfontPlayer.AllNotesOff();
        }

        // ── Save and Cancel ──────────────────────────────────────────────────────

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            if (Save() is { } refusal) MessageBoxLite.Show(refusal, "Figure", this);
            else Close();
        }

        private void Cancel_Click(object sender, RoutedEventArgs e) => Close();

        /// <summary>Saves the figure in the list. Null when done; otherwise why not, in plain words.</summary>
        internal string? Save()
        {
            if (_figures.Save(Entry.ToFigure(NameBox.Text), _inPlaceOf) is { } refusal) return refusal;
            _mayClose = true;
            return null;
        }

        /// <summary>Whether there is something here that is not saved.</summary>
        internal bool HasUnsaved => !_mayClose && (NameBox.Text.Trim() != _nameAtFirst || !Entry.Notes.SequenceEqual(_notesAtFirst));

        /// <summary>For the tests: closes without the question.</summary>
        internal void CloseWithoutAsking() { _mayClose = true; Close(); }

        protected override void OnClosing(CancelEventArgs e)
        {
            base.OnClosing(e);
            if (e.Cancel || !HasUnsaved) return;
            int choice = MessageBoxLite.ShowChoices("This figure is not saved.", "Figure", this, new[] { "Save", "Close Without Saving" });
            if (choice == 1) return;
            if (choice == 0 && Save() is { } refusal) MessageBoxLite.Show(refusal, "Figure", this);
            else if (choice == 0) return;
            e.Cancel = true;
        }
    }
}
