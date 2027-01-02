using System;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Generators.Counterpoint.Figures;
using Zylafaun.Services.Notation;
using Zylafaun.Services.Styles;
using Zylafaun.ViewModels;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Help;

namespace Zylafaun.Views.Dialogs
{
    /// <summary>
    /// The figure window (ruling C204, twenty-second, thirty-fourth and thirty-fifth amendments): a name, the place against
    /// the beat, one staff, the keypad, Play, Save, Cancel.
    /// A figure of the user's own is written here for the one list every style reads (<see cref="EnteredFigureLibrary"/>). The staff
    /// is the program's Notation on a small piece of one staff (<see cref="FigureOnStaff.PieceOf"/>), so that writing a figure is
    /// writing in a score. As in the main window the Notation writes through a piano roll; this one's stands behind it and is never
    /// shown. Its player is the main window's; its playback positions, its marked span and its undo history are its own, and the open
    /// composition's are as they were when the window closes.
    /// </summary>
    public partial class FigureWindow : DialogLiteWindow, IKeypadHost
    {
        private const string CardPage = "figure-window-cards.md";

        private readonly EnteredFigureLibrary _figures;
        private readonly string? _inPlaceOf;
        private readonly string _nameAtFirst, _writtenAtFirst;
        private readonly FigurePlacement _placementAtFirst;
        private readonly PianoRollView _roll;
        private readonly CompositionChangeRelay _changes;
        private IDisposable? _openScoresHistory;
        private bool _mayClose;

        public FigureWindow() : this(EnteredFigureLibrary.Current, null) { }

        /// <summary>A window for a new figure of that list, or for <paramref name="figure"/> of it.</summary>
        public FigureWindow(EnteredFigureLibrary figures, EnteredFigure? figure)
        {
            InitializeComponent();
            _figures = figures;
            _inPlaceOf = figure?.Name;
            NameBox.Text = _nameAtFirst = figure?.Name ?? "";
            PlacementList.ItemsSource = EnteredFigure.Placements.Select(p => p.Words).ToList();
            Placement = _placementAtFirst = figure?.Placement ?? FigurePlacement.LastNoteFallsOnABeat;
            Piece = FigureOnStaff.PieceOf(figure);
            _writtenAtFirst = FigureOnStaff.WrittenOn(Piece);

            _roll = new PianoRollView(new PianoRollViewModel(MainWindowOfTheProgram?.SharedSoundfontPlayer) { Composition = Piece, SnapEnabled = false })
            {
                Visibility = Visibility.Hidden,
            };
            Notation = new NotationView
            {
                RollSource = () => _roll, RollKeypadSource = () => this, ShownAs = "Figure",
                Tag = "Interactive",   // a press on the staff is the staff's, not a drag of the window
            };
            StaffPlace.Children.Add(_roll);
            StaffPlace.Children.Add(Notation);
            Pad = _roll.KeypadForItsWindow();
            KeypadPlace.Child = Pad;

            _changes = new CompositionChangeRelay(Piece.Measures, Piece);
            _changes.ContentChanged += (_, _) => ShowWhetherThereIsSomethingToPlay();
            ShowWhetherThereIsSomethingToPlay();
            HelpPageCardWords.GiveCard(NameBox, "Name", CardPage, "Name");
            HelpPageCardWords.GiveCard(PlacementList, "Place against the beat", CardPage, "Placement");

            Loaded += (_, _) =>
            {
                Notation.LoadFromPianoRoll(RollOfTheFigure);
                if (NameBox.Text.Length == 0) NameBox.Focus(); else Keyboard.Focus(Notation);
            };
            Activated += (_, _) => { if (!IsKeyboardFocusWithin) Keyboard.Focus(Notation); };
        }

        /// <summary>The piece of one staff the figure is written in.</summary>
        internal Composition Piece { get; }

        /// <summary>Where the figure stands against the beat when it is sung: the list beside the name.</summary>
        internal FigurePlacement Placement
        {
            get => EnteredFigure.Placements[PlacementList.SelectedIndex].Placement;
            set => PlacementList.SelectedIndex = EnteredFigure.Placements.ToList().FindIndex(p => p.Placement == value);
        }

        /// <summary>The staff.</summary>
        internal NotationView Notation { get; }

        /// <summary>The piano roll's keypad, which stands in this window.</summary>
        internal KeypadControl Pad { get; }

        internal PianoRollViewModel RollOfTheFigure => (PianoRollViewModel)_roll.DataContext;

        protected override void OnHelpRequested() => HelpService.Show("figure-window", this);

        private static MainWindow? MainWindowOfTheProgram
            => Application.Current is { } app && app.Dispatcher.CheckAccess() ? app.MainWindow as MainWindow : null;

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            _openScoresHistory ??= EditHistory.SetAside();
        }

        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);
            _changes.Dispose();
            _roll.ReleaseBehindItsWindow();
            Notation.Shutdown();
            _openScoresHistory?.Dispose();
            _openScoresHistory = null;
            if (MainWindowOfTheProgram?.PianoRollForNotation?.DataContext is not PianoRollViewModel main) return;
            main.SoundInTuningOfWhatIsShown();   // the player sounds in the tuning of what the main window's roll shows again
            main.ShowStreamListEntryInForce();   // the list at the keypad's foot is one choice for both keypads
        }

        // ── The keypad ───────────────────────────────────────────────────────────

        // The pad always stands in the window: K has nothing to open or to close. Its keys are pressed from anywhere in the window
        // but the name box (D175).
        public bool IsKeypadAvailable => true;
        public bool IsKeypadOpen => true;
        public void OpenKeypad() { }
        public void CloseKeypad() { }
        public void SetKeypadAsideForHandoff() { }
        public Popup? HostedKeypadPopup => null;
        public bool TryExecuteKeypadKey(KeypadKey key) => _roll.TryExecuteKeypadKey(key);
        public bool TryOpenKeypadMenu(Key key) => _roll.TryOpenKeypadMenu(key);

        // ── Play ─────────────────────────────────────────────────────────────────

        private ZyNote? FirstNote => NoteTies.OrderedNotesOnChannel(Piece.Measures, FigureOnStaff.StaffOf(Piece)).FirstOrDefault();

        private void ShowWhetherThereIsSomethingToPlay() => PlayButton.IsEnabled = FirstNote is not null;

        private void Play_Click(object sender, RoutedEventArgs e)
        {
            if (!_roll.IsPlayingNow && FirstNote is { } first) _roll.SeekToTicks(first.AbsoluteStartTime);
            _roll.ToggleRunStopFromAnotherSurface();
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
            var (figure, wrong) = FigureOnStaff.Read(Piece, NameBox.Text, Placement);
            if ((figure is null ? wrong : _figures.Save(figure, _inPlaceOf)) is { } refusal) return refusal;
            _mayClose = true;
            return null;
        }

        /// <summary>Whether there is something here that is not saved.</summary>
        internal bool HasUnsaved => !_mayClose && (NameBox.Text.Trim() != _nameAtFirst || Placement != _placementAtFirst || FigureOnStaff.WrittenOn(Piece) != _writtenAtFirst);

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
