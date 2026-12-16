using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Zylafaun.Models;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Notation;
using Zylafaun.Views.Controls;
using AtBarBounds = AlphaTab.Rendering.Utils.BarBounds;

namespace Zylafaun.Views
{
    /// <summary>
    /// D569 (his order 2026-12-05): "We need a box-type group select. Multiple group box
    /// selections are allowed by holding the Control key between box selections. In that case,
    /// the selection process ends when the user lets go of the Control key. If the Control key is
    /// not held, selection ends as soon as the left mouse button is released. When the selection
    /// is complete, a pop-up menu appears immediately with one coordinate of the pop-up menu being
    /// the current mouse position when selection ended. Menu entries: Copy, Move, Transform.
    /// Transform opens a submenu. For now, one entry: Retrograde."
    /// <list type="bullet">
    /// <item>A box is drawn by a drag begun off the noteheads (D561). Released with Ctrl held, the
    /// selection goes on: each further box (drawn with Ctrl held) adds what it touches, and a
    /// Ctrl+click on a note adds that note. Letting go of Ctrl ends it.</item>
    /// <item>Released without Ctrl, the selection ends at the release.</item>
    /// <item>When it ends with something selected, the menu opens with its top left corner at
    /// the pointer: Copy, Move, Transform ▸ Retrograde.</item>
    /// <item>Copy and Move: the next click in the score names where the selection goes — the
    /// staff the selection's top voice lands on, and the time its first event starts at, to the
    /// roll's Snap grid; every voice keeps its distance in staves from the top one, every note
    /// its pitch. The roll's transfer writes it (D219), over what stands there; a Move leaves
    /// artifacts where the selection stood (D107). Esc or a right-click gives up.</item>
    /// <item>Retrograde: the selection turned round in time as one passage, by the roll
    /// (<see cref="PianoRollView.RetrogradeSelectionFromAnotherSurface"/>).</item>
    /// </list>
    /// </summary>
    public partial class NotationView
    {
        // True between the boxes of a Ctrl selection: from the release of a box with Ctrl held
        // until Ctrl is let go.
        private bool _boxSelecting;

        // The menu as last opened (tests read it).
        private ContextMenu? _boxMenu;

        // Copy or Move waiting for the click that names the destination.
        private Placing? _placing;

        private sealed class Placing
        {
            public Placing(bool copy) => Copy = copy;

            public bool Copy { get; }
            public System.Windows.Shapes.Rectangle? Band { get; set; }
            public System.Windows.Shapes.Line? Mark { get; set; }
            public Border? Hint { get; set; }
        }

        /// <summary>True between the boxes of a Ctrl selection (tests read it).</summary>
        internal bool IsBoxSelecting => _boxSelecting;

        /// <summary>The box-selection menu as last opened, or null (tests read it).</summary>
        internal ContextMenu? BoxSelectionMenu => _boxMenu;

        /// <summary>The map of the score as last built (tests read it).</summary>
        internal NotationBuildMap? BuildMap => _map;

        /// <summary>True while Copy or Move waits for the click that names where the selection goes.</summary>
        internal bool IsPlacing => _placing != null;

        // Ctrl is held (a test may say otherwise).
        internal Func<bool> CtrlHeld { get; set; } = () => Keyboard.Modifiers.HasFlag(ModifierKeys.Control);

        // ------------------------------------------------------------------ the end of a selection

        /// <summary>A box was released: with Ctrl held the selection goes on; without, it ends here.</summary>
        private void BoxReleased()
        {
            if (CtrlHeld())
            {
                _boxSelecting = true;
                StatusReadout.Text = $"{CurrentSelection().Count} selected. Hold Ctrl and draw another box, or let go of Ctrl to finish.";
                return;
            }
            _boxSelecting = false;
            CompleteBoxSelection();
        }

        /// <summary>Ctrl let go between the boxes: the selection is complete.</summary>
        private void OnBoxSelectKeyUp(object sender, KeyEventArgs e)
        {
            if (!_boxSelecting || e.Key is not (Key.LeftCtrl or Key.RightCtrl)) return;
            if (CtrlHeld()) return;   // the other Ctrl key is still down
            EndCtrlSelectionByKey();
        }

        /// <summary>
        /// Ctrl is up while a Ctrl selection stands: with a box still being drawn, the release of the
        /// button ends it (Ctrl no longer held then); otherwise it ends now.
        /// </summary>
        internal void EndCtrlSelectionByKey()
        {
            if (!_boxSelecting) return;
            if (_selectionPress != null) return;
            _boxSelecting = false;
            CompleteBoxSelection();
        }

        /// <summary>
        /// A press with Ctrl held off the noteheads (or anywhere, between the boxes of a Ctrl
        /// selection): held, to become a box if the pointer moves, else a Ctrl+click on release.
        /// </summary>
        internal bool BeginCtrlBoxPress(Point position)
        {
            EndPitchDrag();
            CancelSelectionPress();
            CancelStaffDrag();
            if (_vm == null || _map == null) return false;
            _selectionPress = new SelectionPress(position, shift: false, rest: null) { Ctrl = true };
            NotationHost.CaptureMouse();
            return true;
        }

        /// <summary>A Ctrl selection given up without its menu (Esc, the keyboard gone elsewhere).</summary>
        private void AbandonCtrlSelection() => _boxSelecting = false;

        /// <summary>The selection is complete: its menu opens at the pointer, when anything is selected.</summary>
        private void CompleteBoxSelection()
        {
            int count = CurrentSelection().Count;
            if (count == 0)
            {
                TraceLogger.LogInspectorEvent("Notation", "Box selection ended with nothing selected; no menu.");
                return;
            }
            TraceLogger.LogInspectorEvent("Notation", $"Box selection complete: {count} event(s); its menu opened at the pointer.");
            ShowBoxSelectionMenu();
        }

        /// <summary>The menu: Copy, Move, Transform ▸ Retrograde, its top left corner at the pointer.</summary>
        private void ShowBoxSelectionMenu()
        {
            var menu = DarkContextMenu.Create();
            var copy = new MenuItem
            {
                Header = "Copy",
                ToolTip = "Click next where the copy goes: the staff for the selection's top voice and the time for its first note. Esc gives up."
            };
            copy.Click += (_, _) => BeginPlacing(copy: true);
            var move = new MenuItem
            {
                Header = "Move",
                ToolTip = "Click next where the selection goes: the staff for its top voice and the time for its first note. Esc gives up."
            };
            move.Click += (_, _) => BeginPlacing(copy: false);
            var transform = new MenuItem { Header = "Transform" };
            var retrograde = new MenuItem
            {
                Header = "Retrograde",
                ToolTip = "Turns the selection round in time: the last note comes first. Ctrl+Z undoes it."
            };
            retrograde.Click += (_, _) => RetrogradeSelection();
            transform.Items.Add(retrograde);
            menu.Items.Add(copy);
            menu.Items.Add(move);
            menu.Items.Add(transform);
            menu.PlacementTarget = NotationHost;
            menu.Placement = PlacementMode.MousePoint;
            _boxMenu = menu;
            menu.IsOpen = true;
        }

        // ------------------------------------------------------------------ Copy and Move

        /// <summary>Copy or Move picked: the next click in the score names where the selection goes.</summary>
        internal void BeginPlacing(bool copy)
        {
            EndPlacing();
            if (CurrentSelection().Count == 0) return;
            _placing = new Placing(copy);
            NotationHost.Cursor = null;   // the score's own crosshair (D579)
            if (NotationHost.IsMouseOver) ShowPlacingAt(Mouse.GetPosition(NotationHost));
            StatusReadout.Text = $"{(copy ? "Copy" : "Move")}: click where the selection goes (the staff for its top voice, the time for its first note). Esc gives up.";
            TraceLogger.LogInspectorEvent("Notation", $"{(copy ? "Copy" : "Move")}: waiting for the click that names the place.");
        }

        /// <summary>Copy or Move given up, or done: the marks and the cross pointer go.</summary>
        private void EndPlacing()
        {
            var placing = _placing;
            if (placing == null) return;
            _placing = null;
            if (placing.Band != null) SelectionBoxOverlay.Children.Remove(placing.Band);
            if (placing.Mark != null) SelectionBoxOverlay.Children.Remove(placing.Mark);
            if (placing.Hint != null) SelectionBoxOverlay.Children.Remove(placing.Hint);
        }

        /// <summary>
        /// The place a click names: the staff nearest the point and the time under it, to the
        /// roll's Snap grid (a sixteenth when the grid is off), in absolute chronons.
        /// </summary>
        internal bool TryPlacingTarget(Point at, out int staff, out ulong chronon, out AtBarBounds staffBar)
        {
            chronon = 0;
            if (!TryStaffAt(at, null, out staffBar, out staff, out _)) return false;
            if (!NotationCursorGeometry.TryLocatePoint(NotationHost.Bounds, _map, at.X, at.Y, out double rel)) return false;
            double abs = Math.Max(0.0, rel + RenderStartChronon);
            int division = _vm?.SnapToGridDivision is int g && g > 0 ? g : 16;
            ulong grid = ChrononTime.CHRONONS_PER_WHOLE_NOTE / (ulong)division;
            ulong raw = (ulong)Math.Round(abs);
            chronon = grid > 0 ? (raw + grid / 2) / grid * grid : raw;
            return true;
        }

        /// <summary>While Copy or Move waits: the staff and the time under the pointer are marked.</summary>
        private void ShowPlacingAt(Point at)
        {
            var placing = _placing;
            if (placing == null) return;
            // The words beside the pointer: the status line is too narrow to be sure of them.
            placing.Hint ??= AddToBoxOverlay(new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0x1E, 0x1E, 0x1E)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0, 200, 255)),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(5, 2, 5, 2),
                IsHitTestVisible = false,
                Child = new TextBlock
                {
                    Text = $"{(placing.Copy ? "Copy" : "Move")}: click where it goes · Esc gives up",
                    Foreground = Brushes.White,
                    FontSize = 11,
                },
            });
            Canvas.SetLeft(placing.Hint, at.X + 14);
            Canvas.SetTop(placing.Hint, at.Y + 14);
            if (!TryPlacingTarget(at, out _, out ulong chronon, out var staffBar)
                || staffBar.MasterBarBounds?.StaffSystemBounds is not { } system
                || !NotationCursorGeometry.TryPlace(NotationHost.Bounds, _map, chronon - RenderStartChronon, out var place))
            {
                if (placing.Band != null) placing.Band.Visibility = Visibility.Collapsed;
                if (placing.Mark != null) placing.Mark.Visibility = Visibility.Collapsed;
                return;
            }
            var cyan = new SolidColorBrush(Color.FromRgb(0, 200, 255));
            placing.Band ??= AddToBoxOverlay(new System.Windows.Shapes.Rectangle
            {
                Stroke = cyan,
                StrokeThickness = 1,
                Fill = new SolidColorBrush(Color.FromArgb(30, 0, 200, 255)),
                StrokeDashArray = new DoubleCollection { 4, 2 },
                IsHitTestVisible = false,
            });
            placing.Mark ??= AddToBoxOverlay(new System.Windows.Shapes.Line
            {
                Stroke = cyan,
                StrokeThickness = 2,
                IsHitTestVisible = false,
            });
            var lines = staffBar.VisualBounds;
            var across = system.VisualBounds;
            placing.Band.Visibility = Visibility.Visible;
            Canvas.SetLeft(placing.Band, across.X);
            Canvas.SetTop(placing.Band, lines.Y - lines.H / 4);
            placing.Band.Width = Math.Max(0, across.W);
            placing.Band.Height = lines.H * 1.5;
            placing.Mark.Visibility = Visibility.Visible;
            placing.Mark.X1 = placing.Mark.X2 = place.LineX;
            placing.Mark.Y1 = lines.Y - lines.H / 2;
            placing.Mark.Y2 = lines.Y + lines.H * 1.5;
        }

        private T AddToBoxOverlay<T>(T element) where T : UIElement
        {
            SelectionBoxOverlay.Children.Add(element);
            return element;
        }

        /// <summary>
        /// The click that names where Copy or Move puts the selection. The selection's top voice goes
        /// to the staff clicked and every other voice keeps its distance in staves from it; its first
        /// event goes to the time clicked and every other keeps its distance in time; pitches stay.
        /// Refused, with nothing changed, where a voice would land outside the score or the
        /// selection would run past the last bar. True when a placing was waiting (the click is
        /// then taken, whatever came of it).
        /// </summary>
        internal bool PlaceAt(Point at)
        {
            var placing = _placing;
            if (placing == null) return false;
            EndPlacing();
            string verb = placing.Copy ? "Copy" : "Move";
            var selection = CurrentSelection();
            var channels = _channelsSnapshot;
            var measures = _measuresSnapshot;
            if (selection.Count == 0 || channels == null || measures == null || measures.Count == 0) return true;
            if (!TryPlacingTarget(at, out int staff, out ulong chronon, out _))
            {
                Say($"{verb}: no staff there; nothing changed.");
                return true;
            }

            var staves = selection.Select(e => StaffOfChannel(e.Channel)).Where(s => s >= 0).ToList();
            if (staves.Count == 0) return true;
            int offset = staff - staves.Min();
            var mapping = new Dictionary<int, int>();
            foreach (int source in selection.Select(e => e.Channel).Distinct())
            {
                int target = StaffOfChannel(source) + offset;
                if (target < 0 || target >= channels.Count)
                {
                    Say($"{verb} refused: channel {source} would land outside the score. Nothing changed.");
                    return true;
                }
                mapping[source] = channels[target];
            }

            ulong first = selection.Min(e => e.AbsoluteStartTime);
            ulong last = selection.Max(e => e.AbsoluteStartTime + (e.MetricChronons ?? 0UL));
            long delta = (long)chronon - (long)first;
            var lastMeasure = measures[measures.Count - 1];
            ulong end = lastMeasure.StartTime + lastMeasure.Duration;
            if ((long)last + delta > (long)end)
            {
                Say($"{verb} refused: the selection would run past the last bar. Nothing changed.");
                return true;
            }
            if (delta == 0 && offset == 0 && !placing.Copy)
            {
                Say("Move: that is where the selection stands; nothing changed.");
                return true;
            }
            if (Roll() is not { } roll) return true;
            bool written = false;
            try { written = roll.TransferSelectionFromAnotherSurface(mapping, placing.Copy, delta); }
            catch (Exception ex) { TraceLogger.LogInspectorEvent("Notation", $"{verb} through the piano roll failed: " + ex.Message); }
            _rebuildDebounce.Stop();
            RebuildContent();
            Say(written
                ? $"{(placing.Copy ? "Copied" : "Moved")} {selection.Count} event(s): {Math.Abs(offset)} staff/staves {(offset >= 0 ? "down" : "up")}, " +
                  $"{(delta >= 0 ? "later" : "earlier")} by {Math.Abs(delta) / (double)ChrononTime.CHRONONS_PER_QUARTER_NOTE:0.###} crotchet(s). Ctrl+Z undoes it."
                : $"{verb}: nothing was written.");
            return true;
        }

        // ------------------------------------------------------------------ Retrograde

        /// <summary>Transform ▸ Retrograde: the selection turned round in time by the roll.</summary>
        internal bool RetrogradeSelection()
        {
            if (Roll() is not { } roll) return false;
            List<ChannelEvent>? placed = null;
            string? refusal = null;
            try { placed = roll.RetrogradeSelectionFromAnotherSurface(out refusal); }
            catch (Exception ex) { refusal = "Retrograde through the piano roll failed: " + ex.Message; }
            if (placed == null)
            {
                Say(refusal ?? "Retrograde: nothing changed.");
                return false;
            }
            _rebuildDebounce.Stop();
            RebuildContent();
            Say($"Retrograde: {placed.Count} event(s) turned round in time. Ctrl+Z undoes it.");
            return true;
        }

        // ------------------------------------------------------------------ keys

        /// <summary>Esc gives up a Copy or Move waiting for its click, or ends a Ctrl selection without its menu.</summary>
        private void OnBoxMenuKey(object sender, KeyEventArgs e)
        {
            if (e.Handled || e.Key != Key.Escape) return;
            if (_placing != null)
            {
                EndPlacing();
                Say("Copy / Move given up; nothing changed.");
                e.Handled = true;
                return;
            }
            if (_boxSelecting) AbandonCtrlSelection();   // Esc then clears the selection, as before (D561)
        }

        // What happened, in the status line and the Inspector log.
        private void Say(string text)
        {
            StatusReadout.Text = text;
            TraceLogger.LogInspectorEvent("Notation", text);
        }
    }
}
