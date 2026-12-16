using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Zylafaun.Models;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Notation;
using AtBarBounds = AlphaTab.Rendering.Utils.BarBounds;
using AtMasterBarBounds = AlphaTab.Rendering.Utils.MasterBarBounds;
using AtStaffSystemBounds = AlphaTab.Rendering.Utils.StaffSystemBounds;

namespace Zylafaun.Views
{
    /// <summary>
    /// D562 (his order 2026-12-01, the piano roll's manipulations the Notation lacked, by the
    /// survey's numbers: "1b, 2b, 5b, 6b, … 8b, … 10, 12b, 13b"). Each gesture runs the roll's own
    /// operation (<see cref="PianoRollView"/>'s FromAnotherSurface part) on the one selection the
    /// two windows share (D561):
    /// <list type="bullet">
    /// <item>Delete: the roll's Delete key — its menu (Fill with Rests, Fill with Artifacts,
    /// Close the Gap) over the whole selection.</item>
    /// <item>A right-click on a notehead or on a rest's sign: the roll's menu for it.</item>
    /// <item>A note or chord dragged onto another staff goes to that staff's voice, the whole
    /// selection with it, each staff the same number of staves; Ctrl at the press copies.</item>
    /// <item>Ctrl+click off the noteheads: a note at that line or space, at that time.</item>
    /// <item>With one whole tuplet selected, a click above or below the staff over its notes, where
    /// its bracket and number stand, removes it after asking.</item>
    /// <item>Space, with the pointer over the score, plays and stops.</item>
    /// <item>Above a bar's top staff, where its number stands: a double-click opens the bar
    /// signatures window, a right-click the Add bars window.</item>
    /// </list>
    /// </summary>
    public partial class NotationView
    {
        /// <summary>The piano roll the operations run in. Tests put one here; null means the main window's.</summary>
        internal Func<PianoRollView?>? RollSource { get; set; }

        private PianoRollView? Roll()
        {
            try { return RollSource != null ? RollSource() : MainWindowOf()?.PianoRollForNotation; }
            catch { return null; }
        }

        // A press on a notehead that may carry the selection onto another staff.
        private StaffDrag? _staffDrag;

        private sealed class StaffDrag
        {
            public StaffDrag(ChannelEvent pressed, int ownStaff, bool copy)
            {
                Pressed = pressed;
                OwnStaff = ownStaff;
                Copy = copy;
            }

            public ChannelEvent Pressed { get; }
            public int OwnStaff { get; }
            public bool Copy { get; }
            /// <summary>The staff under the pointer when it is not the pressed note's own; null on its own.</summary>
            public int? Destination { get; set; }
            public System.Windows.Shapes.Rectangle? Band { get; set; }
        }

        // ------------------------------------------------------------------ keys (1b, 12b)

        /// <summary>Delete: the roll's Delete key on the selection. (Space is heard by <see cref="Controls.PointerPlaceKeys"/>, D579.)</summary>
        private void OnRollEditKey(object sender, KeyEventArgs e)
        {
            if (e.Handled || _pitchDrag != null || _staffDrag != null || _toneDrag != null || _selectionPress != null) return;
            if (e.Key == Key.Delete && Keyboard.Modifiers == ModifierKeys.None)
            {
                if (!HasAnySelection()) return;
                bool taken = false;
                try { taken = Roll()?.DeleteKeyFromAnotherSurface() == true; }
                catch (Exception ex) { TraceLogger.LogInspectorEvent("Notation", "Delete through the piano roll failed: " + ex.Message); }
                if (taken)
                {
                    TraceLogger.LogInspectorEvent("Notation", "Delete: the piano roll's delete menu opened for the selection.");
                    e.Handled = true;
                }
                return;
            }
        }

        // ------------------------------------------------------------------ geometry

        /// <summary>The staff system nearest a Y (holding it, else the closest).</summary>
        private static AtStaffSystemBounds? SystemAt(AlphaTab.Rendering.Utils.BoundsLookup bl, double y)
        {
            AtStaffSystemBounds? best = null;
            double bestDistance = double.MaxValue;
            foreach (var s in bl.StaffSystems)
            {
                if (s?.Bars == null || s.Bars.Count == 0) continue;
                var r = s.VisualBounds;
                double d = y < r.Y ? r.Y - y : y > r.Y + r.H ? y - (r.Y + r.H) : 0.0;
                if (d < bestDistance) { bestDistance = d; best = s; }
            }
            return best;
        }

        /// <summary>The bar of a system whose width holds an X: the last one starting at or left of it.</summary>
        private static AtMasterBarBounds? MasterBarAt(AtStaffSystemBounds system, double x)
        {
            AtMasterBarBounds? bar = null;
            foreach (var mb in system.Bars)
            {
                if (mb == null) continue;
                bar ??= mb;
                if (x >= mb.VisualBounds.X) bar = mb;
            }
            return bar;
        }

        /// <summary>
        /// The staff a point stands on or nearest to, in the bar under it, and that staff's index
        /// in the score (one staff per voice, in the Notation's order). With
        /// <paramref name="reach"/> the point must lie within that many pixels of the staff's lines.
        /// </summary>
        internal bool TryStaffAt(Point at, double? reach, out AtBarBounds staffBar, out int staffIndex, out AtMasterBarBounds masterBar)
        {
            staffBar = null!;
            masterBar = null!;
            staffIndex = -1;
            if (NotationHost.Bounds is not { } bl) return false;
            try
            {
                var system = SystemAt(bl, at.Y);
                var mb = system == null ? null : MasterBarAt(system, at.X);
                if (mb?.Bars == null) return false;
                AtBarBounds? best = null;
                double bestDistance = double.MaxValue;
                foreach (var b in mb.Bars)
                {
                    if (b?.Bar == null) continue;
                    var v = b.VisualBounds;
                    double d = at.Y < v.Y ? v.Y - at.Y : at.Y > v.Y + v.H ? at.Y - (v.Y + v.H) : 0.0;
                    if (d < bestDistance) { bestDistance = d; best = b; }
                }
                if (best == null || (reach is double r && bestDistance > r)) return false;
                staffBar = best;
                masterBar = mb;
                staffIndex = (int)best.Bar.Staff.Track.Index;
                return true;
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("Notation", "Staff lookup failed: " + ex.Message);
                return false;
            }
        }

        /// <summary>The measure a drawn bar stands for (the page's first bar counted in); null for a courtesy bar.</summary>
        private Measure? MeasureOfDrawnBar(int barIndex)
        {
            var measures = _measuresSnapshot;
            if (measures == null) return null;
            int first = 0, count = measures.Count;
            if (_renderIsPage && _currentPage >= 0 && _currentPage < _pages.Count)
            {
                first = _pages[_currentPage].StartMeasure;
                count = _pages[_currentPage].EndMeasureExclusive - first;
            }
            if (barIndex < 0 || barIndex >= count || first + barIndex >= measures.Count) return null;
            return measures[first + barIndex];
        }

        /// <summary>
        /// True when the point lies on a notehead itself (two pixels round it). A click finds a
        /// note within <see cref="NotationClickTarget.MaxReach"/> of it; the bracket of a tuplet
        /// and the space above a staff stand nearer than that to their notes, so they are told
        /// from the notes by this test instead.
        /// </summary>
        private bool OnANotehead(Point at)
        {
            if (NotationHost.Bounds is not { } bl) return false;
            const double pad = 2.0;
            try
            {
                foreach (var nb in NotationClickTarget.EnumerateNoteBounds(bl))
                {
                    var h = nb.NoteHeadBounds;
                    if (at.X >= h.X - pad && at.X <= h.X + h.W + pad && at.Y >= h.Y - pad && at.Y <= h.Y + h.H + pad)
                        return true;
                }
            }
            catch { }
            return false;
        }

        private int StaffOfChannel(int channel)
        {
            var channels = _channelsSnapshot;
            if (channels == null) return -1;
            for (int i = 0; i < channels.Count; i++) if (channels[i] == channel) return i;
            return -1;
        }

        // ------------------------------------------------------------------ right-click (2b, 13b)

        /// <summary>
        /// The right button released on the score: on a notehead, the roll's menu for its note or
        /// chord; above a bar's top staff, the Add bars window; on a rest's sign, the rest's menu;
        /// elsewhere the selection is cleared (D561). True when taken.
        /// </summary>
        private bool RightClickAt(Point at)
        {
            if (_selectionPress != null || _pitchDrag != null || _staffDrag != null || _toneDrag != null) return false;
            var hit = NoteheadAt(at);
            if (hit != null && (OnANotehead(at) || BarAboveStaffAt(at) == null))
            {
                int? pitch = _map != null && _map.SourceOf.TryGetValue(hit.Value.Bounds.Note, out var drawn) ? drawn.MidiNoteNum : null;
                return ShowRollMenu(hit.Value.Event, pitch);
            }
            if (BarAboveStaffAt(at) is { } measure)
            {
                if (Roll() is not { } roll) return false;
                TraceLogger.LogInspectorEvent("Notation", $"Right-click above bar {measure.MeasureNumber}: the Add bars window.");
                try { roll.OpenAddBars(measure, NotationHost.PointToScreen(at)); }
                catch (Exception ex) { TraceLogger.LogInspectorEvent("Notation", "Opening the Add bars window failed: " + ex.Message); }
                return true;
            }
            if (RestAt(at, onSignOnly: true) is { } rest) return ShowRollMenu(rest, null);
            return ClearSelectionOnRightClick(at);
        }

        /// <summary>D460 third amendment: the roll's Event Data window on the note whose head is
        /// under the point. False off the noteheads, and on a chord (a double-click there selects
        /// one of its notes).</summary>
        private bool OpenEventDataAt(Point at)
        {
            if (!OnANotehead(at) || NoteheadAt(at)?.Event is not ZyNote note || Roll() is not { } roll) return false;
            EndPitchDrag();
            CancelSelectionPress();
            CancelStaffDrag();
            try
            {
                roll.OpenEventDataFromAnotherSurface(note);
                TraceLogger.LogInspectorEvent("Notation", $"Double-click: the Event Data window on {Describe(note)}.");
            }
            catch (Exception ex) { TraceLogger.LogInspectorEvent("Notation", "Opening the Event Data window failed: " + ex.Message); }
            return true;
        }

        private bool ShowRollMenu(ChannelEvent evt, int? pressedPitch)
        {
            if (Roll() is not { } roll) return false;
            try
            {
                roll.ShowEventMenuFromAnotherSurface(NotationHost, evt, pressedPitch);
                TraceLogger.LogInspectorEvent("Notation", $"Right-click: the piano roll's menu for {Describe(evt)}.");
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("Notation", "Opening the piano roll's menu failed: " + ex.Message);
            }
            return true;
        }

        // ------------------------------------------------------------------ the bar's number (13b)

        /// <summary>
        /// The measure whose number stands over a point: the point more than a space and a half
        /// above the top staff's lines of a system (up to the line where the page's numbers are
        /// written), within the bar's width, not on a notehead. Null elsewhere. The space and a
        /// half leaves the notes on and just above the top line to the ordinary click.
        /// </summary>
        internal Measure? BarAboveStaffAt(Point at)
        {
            if (NotationHost.Bounds is not { } bl) return null;
            // D566 second amendment: a bar's number over the lane is that bar's (not the bar
            // under the point, nor the line above when it lies nearer).
            if (LaneNumberAt(at) is { } numbered) return numbered;
            try
            {
                var system = SystemAt(bl, at.Y);
                var mb = system == null ? null : MasterBarAt(system, at.X);
                var top = mb?.Bars?.FirstOrDefault(b => b?.Bar != null);
                if (system == null || mb == null || top == null) return null;
                if (at.X < mb.VisualBounds.X || at.X > mb.VisualBounds.X + mb.VisualBounds.W) return null;
                double topLine = top.VisualBounds.Y;
                double space = top.VisualBounds.H / 4.0;
                // D566: the zone reaches over the line's span lane; a press in the lane itself is
                // the lane's (taken before this is asked), where a double-click on the bar's number
                // opens the same window (D566 second amendment: the numbers stand just above the
                // lane, inside this zone; a double-click on one is asked first, for its own bar).
                double ceiling = Math.Min(system.RealBounds.Y - NotationSpanLanes.Height, topLine - 3 * space) - 18;
                if (at.Y < ceiling || at.Y > topLine - 1.5 * space) return null;
                if (OnANotehead(at)) return null;
                return MeasureOfDrawnBar((int)mb.Index);
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("Notation", "Bar lookup failed: " + ex.Message);
                return null;
            }
        }

        /// <summary>A double-click above a bar: the bar signatures window for it, as on the roll's bar numbers.</summary>
        private bool OpenBarSignaturesAt(Point at)
        {
            if (BarAboveStaffAt(at) is not { } measure || Roll() is not { } roll) return false;
            TraceLogger.LogInspectorEvent("Notation", $"Double-click above bar {measure.MeasureNumber}: the bar signatures window.");
            try { roll.ShowBarSignatures(measure, NotationHost.PointToScreen(at)); }
            catch (Exception ex) { TraceLogger.LogInspectorEvent("Notation", "Opening the bar signatures window failed: " + ex.Message); }
            return true;
        }

        // ------------------------------------------------------------------ Ctrl+click (8b)

        /// <summary>
        /// The note a Ctrl+click off the noteheads stands for: the voice of the staff nearest the
        /// pointer (within eight spaces of its lines), the line or space under it with the letter's
        /// sharp or flat in the staff's key or mode, and the time under it, to the nearest step of
        /// the roll's snap grid (a sixteenth when the grid is off). False where there is no staff.
        /// </summary>
        internal bool TryNoteAt(Point at, out int channel, out ulong chronon, out int midi)
        {
            channel = -1; chronon = 0; midi = 0;
            if (_map == null || _channelsSnapshot == null) return false;
            if (!TryStaffAt(at, null, out var staffBar, out int staff, out var masterBar)) return false;
            var lines = staffBar.VisualBounds;
            if (lines.H <= 0 || staff < 0 || staff >= _channelsSnapshot.Count) return false;
            // Eight spaces beyond the lines either way: notes on several ledger lines are read too.
            if (at.Y < lines.Y - 2 * lines.H || at.Y > lines.Y + 3 * lines.H) return false;
            var measure = MeasureOfDrawnBar((int)masterBar.Index);
            if (measure == null) return false;
            channel = _channelsSnapshot[staff];

            int diatonic = StaffPitchGeometry.BottomLineDiatonic(staffBar.Bar.Clef)
                + StaffPitchGeometry.HalfSpaceAt(at.Y, lines.Y, lines.H)
                + OttavaSteps(staffBar.Bar.ClefOttava);
            int letter = ((diatonic % 7) + 7) % 7;

            if (!NotationCursorGeometry.TryLocatePoint(NotationHost.Bounds, _map, at.X, at.Y, out double rel)) return false;
            double abs = Math.Max(0.0, rel + (_renderIsPage ? _pageStartChronon : 0.0));
            int division = _vm?.SnapToGridDivision is int g && g > 0 ? g : 16;
            ulong grid = ChrononTime.CHRONONS_PER_WHOLE_NOTE / (ulong)division;
            ulong raw = (ulong)Math.Round(abs);
            chronon = grid > 0 ? (raw + grid / 2) / grid * grid : raw;

            // The key or mode at that point of the bar (D399 seventh amendment).
            ulong offset = chronon > measure.StartTime ? chronon - measure.StartTime : 0;
            var letters = LettersAt(channel, measure.MeasureNumber, measure.StartTime, offset);
            midi = StaffPitchGeometry.DiatonicToMidi(diatonic) + letters.AlterationOf(letter);
            return midi is >= 0 and <= 127;
        }

        // A clef's octave sign, in diatonic steps.
        private static int OttavaSteps(AlphaTab.Model.Ottavia ottava) => ottava switch
        {
            AlphaTab.Model.Ottavia._15ma => 14,
            AlphaTab.Model.Ottavia._8va => 7,
            AlphaTab.Model.Ottavia._8vb => -7,
            AlphaTab.Model.Ottavia._15mb => -14,
            _ => 0
        };

        /// <summary>Ctrl+click off the noteheads: a note there, written by the roll's Ctrl+click and selected. True when taken.</summary>
        private bool CreateNoteAtClick(Point at)
        {
            if (Roll() is not { } roll) return false;
            // D566 fourth amendment: where the pointer is the arrow (the measure lane, beside or
            // between the lines), a Ctrl+click writes nothing.
            if (!WithinScoreReach(at))
            {
                TraceLogger.LogInspectorEvent("Notation", "Ctrl+click outside the score's reach; no note made.");
                return true;
            }
            if (!TryNoteAt(at, out int channel, out ulong chronon, out int midi))
            {
                TraceLogger.LogInspectorEvent("Notation", "Ctrl+click: no staff under the pointer; no note made.");
                return true;
            }
            ZyNote? made = null;
            try { made = roll.CreateNoteFromAnotherSurface(channel, chronon, midi); }
            catch (Exception ex) { TraceLogger.LogInspectorEvent("Notation", "Making the note failed: " + ex.Message); }
            if (made == null)
            {
                TraceLogger.LogInspectorEvent("Notation", $"Ctrl+click: no note could be written on channel {channel} there.");
                return true;
            }
            SelectFromHere(new ChannelEvent[] { made }, additive: false);
            _rebuildDebounce.Stop();
            RebuildContent();
            TraceLogger.LogInspectorEvent("Notation",
                $"Ctrl+click: {StaffPitchGeometry.MidiName(midi)} (MIDI {midi}) written on channel {channel}, bar {made.MeasureNumber}.");
            return true;
        }

        // ------------------------------------------------------------------ the tuplet's bracket (10b)

        /// <summary>
        /// With one whole tuplet selected (every member, nothing else), a press above or below its
        /// staff's lines and over its notes — where its bracket and number stand — asks, and on
        /// Remove the tuplet goes (one rest of its length in its place), as a click on its brace
        /// does in the roll. True when taken.
        /// </summary>
        private bool RemoveTupletAt(Point at)
        {
            if (Roll() is not { } roll || roll.SelectedWholeTupletFromAnotherSurface() is not { } whole) return false;
            if (!TupletBracketRegionContains(whole.Group.Members, at)) return false;
            bool removed = false;
            try { removed = PianoRollView.ConfirmAndRemoveTuplet(whole.Lane, whole.Group, Window.GetWindow(this)); }
            catch (Exception ex) { TraceLogger.LogInspectorEvent("Notation", "Removing the tuplet failed: " + ex.Message); }
            TraceLogger.LogInspectorEvent("Notation", removed
                ? $"Tuplet {whole.Group.Ratio} in bar {whole.Group.Open.MeasureNumber} removed; one rest stands in its place."
                : "The tuplet was kept.");
            return true;
        }

        /// <summary>
        /// The region of a tuplet's bracket: over its members' drawn beats (two spaces beyond them
        /// either way), and outside its staff's five lines.
        /// </summary>
        internal bool TupletBracketRegionContains(IReadOnlyList<ChannelEvent> members, Point at)
        {
            if (_map == null || NotationHost.Bounds is not { } bl) return false;
            double left = double.MaxValue, right = double.MinValue, top = double.MaxValue, bottom = double.MinValue;
            double lineTop = 0, lineHeight = 0;
            try
            {
                foreach (var member in members)
                {
                    IEnumerable<AlphaTab.Model.Beat> beats = member is ZyNote or ZyChord
                        ? _map.NotesForEvent(member).Select(n => n.Beat)
                        : _map.RestBeatsFor(member);
                    foreach (var beat in beats)
                    {
                        var bb = beat == null ? null : bl.FindBeat(beat);
                        if (bb == null) continue;
                        var v = bb.VisualBounds;
                        left = Math.Min(left, v.X); right = Math.Max(right, v.X + v.W);
                        top = Math.Min(top, v.Y); bottom = Math.Max(bottom, v.Y + v.H);
                        if (bb.BarBounds?.VisualBounds is { } lines) { lineTop = lines.Y; lineHeight = lines.H; }
                    }
                }
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("Notation", "Tuplet lookup failed: " + ex.Message);
                return false;
            }
            if (left > right || lineHeight <= 0) return false;
            double reach = lineHeight / 2.0;   // two staff spaces
            if (at.X < left - reach / 2 || at.X > right + reach / 2) return false;
            if (at.Y < Math.Min(top, lineTop) - reach || at.Y > Math.Max(bottom, lineTop + lineHeight) + reach) return false;
            double space = lineHeight / 4.0;
            return at.Y < lineTop - space / 2 || at.Y > lineTop + lineHeight + space / 2;
        }

        // ------------------------------------------------------------------ onto another staff (5b, 6b)

        /// <summary>Arms the carry of the selection to another staff from a press on a notehead.</summary>
        private void ArmStaffDrag(ChannelEvent pressed, bool copy)
        {
            int own = StaffOfChannel(pressed.Channel);
            if (own < 0) return;
            _staffDrag = new StaffDrag(pressed, own, copy);
            if (!NotationHost.IsMouseCaptured) NotationHost.CaptureMouse();
        }

        /// <summary>
        /// Ctrl pressed on a notehead itself: the copy is armed — of the group when the note is
        /// in it, else of the note, selected alone. True when taken. Off the head itself, however
        /// near, the Ctrl+click makes a note instead.
        /// </summary>
        internal bool BeginCopyPressAt(Point position)
        {
            EndPitchDrag();
            CancelSelectionPress();
            CancelStaffDrag();
            if (!OnANotehead(position) || NoteheadAt(position) is not { } hit) return false;
            var pressed = hit.Event;
            if (!CurrentSelection().Contains(pressed))
            {
                SelectFromHere(new[] { pressed }, additive: false);
                SeekRollToNote(pressed);
            }
            ArmStaffDrag(pressed, copy: true);
            return true;
        }

        /// <summary>
        /// The pointer moved with a note pressed: on another staff's lines (or within a space of
        /// them) the notes go back to their pitches and that staff is marked as where the
        /// selection will land; anywhere else the pitch drag goes on (not for a copy).
        /// </summary>
        internal void MoveStaffDragTo(Point at)
        {
            var drag = _staffDrag;
            if (drag == null) return;
            // Another staff counts only with the pointer on its lines or within a space of them,
            // so a note dragged high on its ledger lines stays in its own staff's pitch drag.
            int? destination = null;
            AtBarBounds? staffBar = null;
            if (TryStaffAt(at, null, out var sb, out int staff, out _) && staff != drag.OwnStaff)
            {
                var lines = sb.VisualBounds;
                double space = lines.H / 4.0;
                if (at.Y >= lines.Y - space && at.Y <= lines.Y + lines.H + space)
                {
                    destination = staff;
                    staffBar = sb;
                }
            }

            if (destination == null)
            {
                RemoveStaffBand(drag);
                drag.Destination = null;
                if (!drag.Copy && _pitchDrag != null) MovePitchDragTo(at.Y);
                return;
            }

            // Over another staff: whatever the pitch drag changed goes back first.
            if (_pitchDrag != null && _pitchDrag.ResetSteps() && _pitchEdit != null) ApplyPitchDragSteps();
            drag.Destination = destination;
            ShowStaffBand(drag, staffBar!);
        }

        private void ShowStaffBand(StaffDrag drag, AtBarBounds staffBar)
        {
            var system = staffBar.MasterBarBounds?.StaffSystemBounds;
            if (system == null) return;
            if (drag.Band == null)
            {
                drag.Band = new System.Windows.Shapes.Rectangle
                {
                    Stroke = new SolidColorBrush(Color.FromRgb(0, 200, 255)),
                    StrokeThickness = 2,
                    Fill = new SolidColorBrush(Color.FromArgb(40, 0, 200, 255)),
                    StrokeDashArray = new DoubleCollection { 4, 2 },
                    IsHitTestVisible = false,
                };
                SelectionBoxOverlay.Children.Add(drag.Band);
            }
            var lines = staffBar.VisualBounds;
            var across = system.VisualBounds;
            System.Windows.Controls.Canvas.SetLeft(drag.Band, across.X);
            System.Windows.Controls.Canvas.SetTop(drag.Band, lines.Y - lines.H / 4);
            drag.Band.Width = Math.Max(0, across.W);
            drag.Band.Height = lines.H * 1.5;
        }

        private void RemoveStaffBand(StaffDrag drag)
        {
            if (drag.Band == null) return;
            SelectionBoxOverlay.Children.Remove(drag.Band);
            drag.Band = null;
        }

        /// <summary>
        /// The button released after a press on a note: over another staff the selection goes
        /// there (a copy with Ctrl), every staff of it moved by the same number of staves; over
        /// its own staff the pitch drag ends as before. True when this handled the release.
        /// </summary>
        internal bool EndStaffDrag(bool released)
        {
            var drag = _staffDrag;
            if (drag == null) return false;
            _staffDrag = null;
            RemoveStaffBand(drag);

            if (!released || drag.Destination is not int destination)
            {
                if (_pitchDrag != null) EndPitchDrag(released);
                else if (NotationHost.IsMouseCaptured) NotationHost.ReleaseMouseCapture();
                if (released && drag.Copy)
                    TraceLogger.LogInspectorEvent("Notation", "Ctrl+drag: a copy is written on another staff — release over it; nothing copied.");
                return true;
            }

            EndPitchDrag();   // its steps were taken back when the pointer left the staff
            if (NotationHost.IsMouseCaptured) NotationHost.ReleaseMouseCapture();
            CarrySelectionToStaff(destination - drag.OwnStaff, drag.Copy);
            return true;
        }

        /// <summary>
        /// The whole selection carried <paramref name="offset"/> staves down (up when negative),
        /// each voice onto the voice of the staff that many below it, at the same time and pitch,
        /// by the roll's transfer (D219): what stood there under it is written over. Refused, with
        /// nothing written, when a voice would land outside the score.
        /// </summary>
        internal bool CarrySelectionToStaff(int offset, bool copy)
        {
            var channels = _channelsSnapshot;
            var selection = CurrentSelection();
            if (channels == null || selection.Count == 0 || offset == 0) return false;
            var mapping = new Dictionary<int, int>();
            foreach (int source in selection.Select(e => e.Channel).Distinct())
            {
                int staff = StaffOfChannel(source);
                int target = staff + offset;
                if (staff < 0 || target < 0 || target >= channels.Count)
                {
                    TraceLogger.LogInspectorEvent("Notation",
                        $"{(copy ? "Copy" : "Move")} refused: channel {source} would land {Math.Abs(offset)} staves {(offset > 0 ? "below" : "above")} it, outside the score. Nothing changed.");
                    return false;
                }
                mapping[source] = channels[target];
            }
            if (Roll() is not { } roll) return false;
            bool written = false;
            try { written = roll.TransferSelectionFromAnotherSurface(mapping, copy); }
            catch (Exception ex) { TraceLogger.LogInspectorEvent("Notation", "Carrying the selection failed: " + ex.Message); }
            _rebuildDebounce.Stop();
            RebuildContent();
            TraceLogger.LogInspectorEvent("Notation", written
                ? $"{(copy ? "Copied" : "Moved")} {selection.Count} event(s) to {string.Join(", ", mapping.Select(kv => $"channel {kv.Key} → {kv.Value}"))}, same time and pitch."
                : "Nothing was written.");
            return written;
        }

        /// <summary>The capture lost mid-gesture: the carry given up, its marking removed.</summary>
        private void CancelStaffDrag()
        {
            var drag = _staffDrag;
            if (drag == null) return;
            _staffDrag = null;
            RemoveStaffBand(drag);
        }
    }
}
