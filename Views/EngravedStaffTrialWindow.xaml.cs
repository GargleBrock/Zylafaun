using System;
using System.Collections.Generic;
using System.Windows.Input;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Notation;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Views
{
    /// <summary>
    /// Audition host for <see cref="Controls.EngravedStaffControl"/> (the 2026-10-20 trial):
    /// a DialogLite window holding one engraved staff over three bars of sample notes the
    /// window builds itself — a twelve-note row as quarters in 4/4 — so the trial touches
    /// neither the composition nor any asset. Opened from Inspector Test Routines button 6.
    /// The lane readout is the trial's instrument: redraw time, the selection, the pitch
    /// under the pointer.
    ///
    /// <para>Since D390 (2026-10-21) the window hosts the row keypad as the piano roll
    /// hosts its own: a Keypad toggle in the lane, the pad a floating popup, the K key
    /// opening it and the numpad keys and palette letters reaching it from anywhere in the
    /// window (D175). Lengths and rests are given there and nowhere else; the lane's own
    /// buttons are the trial's instruments only. Ctrl+Z and Ctrl+Shift+Z work the one
    /// edit history, as in the piano roll.</para>
    /// </summary>
    public partial class EngravedStaffTrialWindow : DialogLiteWindow, IKeypadHost
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        // A row within the treble staff; the order is the trial's, not a composition's.
        private static readonly int[] SampleRow = { 60, 61, 63, 62, 66, 64, 65, 69, 67, 68, 71, 70 };

        private List<Measure> _measures = new();
        private readonly RowKeypad _keypad;

        public EngravedStaffTrialWindow()
        {
            InitializeComponent();
            _keypad = new RowKeypad(Staff, RowPad);
            KeypadCoordinator.Register(this);
            Staff.RedrawCompleted += (_, _) => UpdateReadout();
            Staff.SelectedNoteChanged += (_, _) => UpdateReadout();
            Staff.PointerPitchChanged += (_, _) => UpdateReadout();
            LoadSample();
        }

        /// <summary>Chrome "?" button: the trial window's help page.</summary>
        protected override void OnHelpRequested()
        {
            Help.HelpService.Show("engraved-staff-trial", this);
        }

        // Three 4/4 bars on channel 0, four quarters each, built fresh each time. The bars
        // carry their absolute times: the stream reads a note's position through its bar.
        private void LoadSample()
        {
            _measures = new List<Measure>();
            for (int mi = 0; mi < 3; mi++)
            {
                var m = new Measure(mi + 1, 1) { StartTime = (ulong)mi * ChrononTime.CHRONONS_PER_WHOLE_NOTE };
                var bar = new ChannelBar_Voice(0, mi + 1);
                m.SetChannelBar(0, bar);
                for (int k = 0; k < 4; k++)
                {
                    var note = new ZyNote((ulong)k * Q, Q, SampleRow[mi * 4 + k], 80, 0, EventSourceKind.User)
                    {
                        MetricLength = MetricLength.Quarter
                    };
                    bar.AddEventDirect(note);
                }
                _measures.Add(m);
            }
            // Fresh bars are a fresh document: edits recorded against the old ones would
            // restore into bars nothing is showing.
            EditHistory.EnterDocument(_measures);
            Staff.SetSource(_measures, 0);
            UpdateReadout();
        }

        private void UpdateReadout()
        {
            string redraw = double.IsNaN(Staff.LastRedrawMilliseconds)
                ? "redraw —"
                : $"redraw {Staff.LastRedrawMilliseconds:0.0} ms (build {Staff.LastBuildMilliseconds:0.0})";
            string selected = Staff.SelectionCount > 1
                ? $"selected {Staff.SelectionCount} notes, {StaffPitchGeometry.MidiName(Staff.SelectedNotes[0].MidiNoteNum)} to {StaffPitchGeometry.MidiName(Staff.SelectedNotes[^1].MidiNoteNum)}"
                : Staff.SelectedNote is ZyNote n
                ? $"selected {StaffPitchGeometry.MidiName(n.MidiNoteNum)} bar {n.MeasureNumber}, {Staff.SelectedWrittenLength?.Description ?? "?"}"
                : "nothing selected";
            string pointer = Staff.PointerMidi is int pm ? $"pointer {StaffPitchGeometry.MidiName(pm)}" : "pointer off staff";
            Readout.Text = $"{redraw} · {Staff.RenderedNoteCount} notes in {Staff.MeasureCount} bars · {selected} · {pointer}";
        }

        // ------------------------------------------------------------------ the keypad (D390)

        /// <inheritdoc/>
        public bool IsKeypadAvailable => KeypadToggle != null && KeypadPopup != null;

        /// <summary>D175: the K key opens the pad above its toggle and leaves an open pad where it is.</summary>
        public void OpenKeypad()
        {
            try
            {
                if (KeypadToggle == null || KeypadPopup == null || KeypadPopup.IsOpen) return;
                KeypadToggle.IsChecked = true;
            }
            catch { }
        }

        /// <summary>D541 fourth amendment: K with the pad open shuts it, as its lit toggle does.</summary>
        public void CloseKeypad()
        {
            try
            {
                if (KeypadToggle == null || KeypadPopup?.IsOpen != true) return;
                KeypadToggle.IsChecked = false;
            }
            catch { }
        }

        /// <inheritdoc/>
        public bool IsKeypadOpen => KeypadPopup?.IsOpen == true;

        /// <inheritdoc/>
        public System.Windows.Controls.Primitives.Popup? HostedKeypadPopup => KeypadPopup;

        /// <summary>D392: another window's keypad takes over; the pad carries no mode here.</summary>
        public void SetKeypadAsideForHandoff()
        {
            try { if (KeypadToggle != null) KeypadToggle.IsChecked = false; }
            catch { }
        }

        /// <summary>
        /// D175 second part: the numpad keys and the palette letters reach the pad from
        /// anywhere in the window, open or shut, as the piano roll's do. A key this pad's
        /// palette does not carry is declined.
        /// </summary>
        public bool TryExecuteKeypadKey(KeypadKey key)
        {
            try { return _keypad.TryExecute(key); }
            catch { return false; }
        }

        // ------------------------------------------------------------------ lane and keys

        private void Up_Click(object sender, System.Windows.RoutedEventArgs e) => Staff.NudgeSelectedPitch(+1);
        private void Down_Click(object sender, System.Windows.RoutedEventArgs e) => Staff.NudgeSelectedPitch(-1);
        private void Split_Click(object sender, System.Windows.RoutedEventArgs e) => Staff.SplitSelected();
        private void Merge_Click(object sender, System.Windows.RoutedEventArgs e) => Staff.MergeSelected();
        private void Reset_Click(object sender, System.Windows.RoutedEventArgs e) => LoadSample();

        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Handled) return;

            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
            {
                // Ctrl+Z undoes and Ctrl+Shift+Z redoes, as in the piano roll and the
                // sketch (D199); an empty history says so in the Inspector log (ISS-147).
                if (e.Key == Key.Z && !Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
                {
                    if (UndoRedoManager.Instance.CanUndo) UndoRedoManager.Instance.Undo();
                    else Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("EditHistory", "Nothing to undo.");
                    e.Handled = true;
                }
                else if (e.Key == Key.Z)
                {
                    if (UndoRedoManager.Instance.CanRedo) UndoRedoManager.Instance.Redo();
                    else Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("EditHistory", "Nothing to redo.");
                    e.Handled = true;
                }
                return;
            }

            switch (e.Key)
            {
                case Key.Up: Staff.NudgeSelectedPitch(+1); e.Handled = true; break;
                case Key.Down: Staff.NudgeSelectedPitch(-1); e.Handled = true; break;
                case Key.S: Staff.SplitSelected(); e.Handled = true; break;
                case Key.M: Staff.MergeSelected(); e.Handled = true; break;
                // D390 fifth amendment: Delete follows the keypad's lane list.
                case Key.Delete: _keypad.DeleteSelected(); e.Handled = true; break;
            }
        }

        // Lane Close button — same effect as the chrome corner close.
        private void CloseButton_Click(object sender, System.Windows.RoutedEventArgs e) => Close();

        // Corner grip drag → resize the window (borderless DialogLite has no OS resize edges).
        private void ResizeGrip_DragDelta(object sender, System.Windows.Controls.Primitives.DragDeltaEventArgs e)
        {
            Width = Math.Max(MinWidth, Width + e.HorizontalChange);
            Height = Math.Max(MinHeight, Height + e.VerticalChange);
        }
    }
}
