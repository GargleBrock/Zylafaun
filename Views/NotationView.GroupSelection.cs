using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Zylafaun.Models;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Notation;
using Zylafaun.Services.Playback;
using AtColor = AlphaTab.Model.Color;
using AtNote = AlphaTab.Model.Note;
using AtNoteBounds = AlphaTab.Rendering.Utils.NoteBounds;

namespace Zylafaun.Views
{
    /// <summary>
    /// D561 (his order 2026-12-01: "Group selection has not been implemented in the notation
    /// window yet. Do that"): the Notation shows the piano roll's whole selection, and makes
    /// groups the way the roll does.
    ///
    /// <list type="bullet">
    /// <item>The selection is ONE with the roll's (<see cref="ViewModels.PianoRollViewModel.SelectedEvents"/>):
    /// every note, chord and rest of it is drawn red here, wherever it was made.</item>
    /// <item>A click on a notehead selects that note alone; a click on a tone of a chord selects
    /// the chord, as a click on any of its noteheads does in the roll.</item>
    /// <item>Shift+click adds a note, a chord or a rest to the selection (a tuplet's member brings
    /// its whole tuplet, as in the roll, D460).</item>
    /// <item>A drag begun off the noteheads draws a box: what it touches is selected — a note by
    /// its head, a rest by its sign — in place of the selection, or added to it with Shift.</item>
    /// <item>A click off the noteheads and rests, a right-click off the noteheads, or Esc clears
    /// the selection.</item>
    /// <item>A press on a note of the group, dragged up or down, moves every note of the group the
    /// same number of staff positions, each in its own key or mode; released without moving, it
    /// selects that note alone, as in the roll.</item>
    /// </list>
    /// </summary>
    public partial class NotationView
    {
        // The rests and artifacts engraved as selected in the current render (their colour is
        // engraved at build: C124 second amendment).
        private HashSet<ChannelEvent> _markedRests = NewEventSet();

        private bool _selectionUpdateQueued;

        // True while a selection this view made is on its way, so it does not scroll the score.
        private bool _selectionMadeHere;

        // A press off the noteheads: a box when the pointer moves, else a click.
        private SelectionPress? _selectionPress;

        // A press on a note of the group, to be selected alone if released without a drag.
        private ChannelEvent? _soleSelectOnRelease;

        // The notes a pitch drag moves: the pressed note first, then the rest of its group.
        private List<DragMember> _pitchDragMembers = new();

        // How far the pointer moves before a press off the noteheads becomes a box.
        private const double BoxStartDistance = 4.0;

        private static HashSet<ChannelEvent> NewEventSet() => new(ReferenceEqualityComparer.Instance);

        private sealed class SelectionPress
        {
            public SelectionPress(Point start, bool shift, ChannelEvent? rest)
            {
                Start = start;
                Shift = shift;
                Rest = rest;
            }

            public Point Start { get; }
            public bool Shift { get; }
            public ChannelEvent? Rest { get; }
            /// <summary>D569: Ctrl was held at the press (a box, or else a Ctrl+click).</summary>
            public bool Ctrl { get; init; }
            public System.Windows.Shapes.Rectangle? Box { get; set; }
            public Rect BoxRect { get; set; }
        }

        private sealed class DragMember
        {
            public DragMember(ZyNote note)
            {
                Note = note;
                OriginalMidi = note.MidiNoteNum;
                OriginalSpelling = note.Accidental;
            }

            public ZyNote Note { get; }
            public int OriginalMidi { get; }
            public Accidental OriginalSpelling { get; }
            public StaffLetterMap? Letters { get; set; }
        }

        // ------------------------------------------------------------------ what is selected

        /// <summary>The roll's selection, as the view-model gives it.</summary>
        private IReadOnlyList<ChannelEvent> CurrentSelection()
            => _vm?.SelectedEvents ?? (IReadOnlyList<ChannelEvent>)Array.Empty<ChannelEvent>();

        /// <summary>Selects the events app-wide, added to the selection or in its place.</summary>
        private void SelectFromHere(IReadOnlyList<ChannelEvent> events, bool additive)
        {
            if (_vm == null) return;
            _selectionMadeHere = true;
            _vm.SelectEvents(events, additive);
            QueueSelectionUpdate();
        }

        /// <summary>The selection changed: it is drawn once the gesture that changed it is over.</summary>
        private void QueueSelectionUpdate()
        {
            if (_selectionUpdateQueued) return;
            _selectionUpdateQueued = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(UpdateSelection));
        }

        private void UpdateSelection()
        {
            _selectionUpdateQueued = false;
            bool madeHere = _selectionMadeHere;
            _selectionMadeHere = false;
            if (_map == null) return;
            var selected = CurrentSelection();

            // A selection made elsewhere wants to be SEEN; the next placement scrolls it into
            // view. One made here is in view already.
            if (!madeHere && selected.Count > 0) _scrollSelectionIntoView = true;

            bool playing = PlaybackPositionFeed.Instance.IsPlaying;

            // A stop leaves the last playback page standing; a selection made in the roll may
            // lie outside it, and a page can only be turned by playback. Return to the
            // whole-score view so the selection has somewhere to land (only while nothing plays
            // — a playing page follows the cursor, not the selection).
            if (selected.Count > 0 && _renderIsPage && !playing && !selected.Any(e => IsDrawnIn(_map, e)))
            {
                _pageMode = false;
                InvalidatePagination();
                RenderWholeScore();   // the selection is engraved at build and scrolled into view on RenderFinished
                return;
            }

            // C124 second amendment: a rest's colour is engraved when the score is built, so a
            // change in the rests selected builds the score again.
            if (!playing && !DrawnSelectedRests(_map, selected).SetEquals(_markedRests))
            {
                _rebuildDebounce.Stop();
                RebuildContent();
                return;
            }

            // The selection's notes are ENGRAVED — head, accidental, stem and flag — and only
            // the systems holding notes whose colour changed repaint (D395 first amendment).
            MarkSelection(selected);
        }

        private static bool IsDrawnIn(NotationBuildMap map, ChannelEvent e)
            => map.NotesForEvent(e).Count > 0 || map.RestBeatsFor(e).Count > 0;

        private static HashSet<ChannelEvent> DrawnSelectedRests(NotationBuildMap map, IReadOnlyList<ChannelEvent> selected)
        {
            var rests = NewEventSet();
            foreach (var e in selected)
                if (e is ZyRest or ZyArtifact && map.RestBeatsFor(e).Count > 0) rests.Add(e);
            return rests;
        }

        /// <summary>The notes drawn for the selection, the earliest event's first.</summary>
        private List<AtNote> SelectedDrawnNotes(NotationBuildMap map, IReadOnlyList<ChannelEvent> selected)
        {
            var notes = new List<AtNote>();
            foreach (var e in selected.OrderBy(e => e.AbsoluteStartTime).ThenBy(e => e.Channel))
                notes.AddRange(map.NotesForEvent(e));
            // D562 first amendment: one note of a chord selected by itself — that head alone.
            if (_vm?.SelectedChordTone is { } tone && !selected.Any(e => ReferenceEquals(e, tone.Chord)))
                foreach (var drawn in map.NotesForEvent(tone.Chord))
                    if (map.SourceOf.TryGetValue(drawn, out var source) && source.MidiNoteNum == tone.Tone.MidiNoteNum)
                        notes.Add(drawn);
            return notes;
        }

        /// <summary>
        /// Engraves the selection in the selection colour at BUILD time — every note, every tone
        /// of a chord, every rest — so a rebuild carries it at no extra cost. Returns the drawn
        /// notes so coloured, for <see cref="MarkSelection"/> to change later.
        /// </summary>
        private List<AtNote> ApplySelectionAtBuild(NotationBuildMap map)
        {
            var selected = CurrentSelection();
            var color = SelectionColor();

            // C124 second amendment (his "I still can't select a rest"): a selected rest is
            // engraved in the selection colour too, every beat drawn for it.
            _markedRests = DrawnSelectedRests(map, selected);
            foreach (var rest in _markedRests)
                foreach (var beat in map.RestBeatsFor(rest))
                {
                    var style = beat.Style ?? new AlphaTab.Model.BeatStyle();
                    style.Colors.Set(AlphaTab.Model.BeatSubElement.StandardNotationRests, color);
                    beat.Style = style;
                }

            var notes = SelectedDrawnNotes(map, selected);
            var colors = new Dictionary<ZyNote, AtColor>(ReferenceEqualityComparer.Instance);
            foreach (var drawn in notes)
                if (map.SourceOf.TryGetValue(drawn, out var source)) colors[source] = color;
            NotationNoteColoring.Apply(map, colors);
            return notes;
        }

        /// <summary>
        /// Moves the engraved colour from the notes no longer selected to the notes newly
        /// selected in the shown score, through the host (one repaint per system touched), and
        /// scrolls the selection into view when it was made elsewhere. Nothing to do for notes
        /// not in this render (other content, or a page they are not on).
        /// </summary>
        private void MarkSelection(IReadOnlyList<ChannelEvent> selected)
        {
            if (_map == null) return;
            var now = SelectedDrawnNotes(_map, selected);
            var nowSet = new HashSet<AtNote>(now, ReferenceEqualityComparer.Instance);
            var before = new HashSet<AtNote>(_markedNotes, ReferenceEqualityComparer.Instance);
            var changes = new List<KeyValuePair<AtNote, AtColor?>>();
            foreach (var old in _markedNotes)
                if (!nowSet.Contains(old)) changes.Add(new KeyValuePair<AtNote, AtColor?>(old, null));
            var color = SelectionColor();
            foreach (var n in now)
                if (!before.Contains(n)) changes.Add(new KeyValuePair<AtNote, AtColor?>(n, color));
            _markedNotes = now;
            if (changes.Count > 0) NotationHost.RecolorNotes(changes);
            if (now.Count == 0) { _scrollSelectionIntoView = false; return; }
            if (_scrollSelectionIntoView) ScrollSelectionIntoView();
        }

        // ------------------------------------------------------------------ the press

        /// <summary>The notehead nearest the point within reach, with the event it stands for in the selection.</summary>
        private (ChannelEvent Event, AtNoteBounds Bounds)? NoteheadAt(Point position)
        {
            if (_map == null) return null;
            try
            {
                var bl = NotationHost.Bounds;
                if (bl == null) return null;
                var hit = NotationClickTarget.ResolveBounds(bl, position.X, position.Y);
                if (hit == null) return null;
                var selectable = _map.SelectableEventOf(hit.Note);
                if (selectable == null)
                {
                    TraceLogger.LogInspectorEvent("Notation", "Click: note not in the identity map (stale render?) — nothing selected.");
                    return null;
                }
                return (selectable, hit);
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("Notation", "Click lookup failed: " + ex.Message);
                return null;
            }
        }

        /// <summary>
        /// A press of the left button on the engraving. On a notehead: with Shift its note (or
        /// chord) is added to the selection; without, it is selected alone — unless it is a note
        /// of the group, which stays selected — and a pitch drag is armed for the note, or for
        /// every note of the group. Off the noteheads: the press is held, to become a box if the
        /// pointer moves, else a click on a rest or on empty space. True when the press was taken.
        /// </summary>
        internal bool BeginPressAt(Point position, bool shift)
        {
            EndPitchDrag();
            CancelSelectionPress();
            CancelStaffDrag();
            if (_vm == null || _map == null) return false;

            if (NoteheadAt(position) is { } hit)
            {
                var pressed = hit.Event;
                if (shift)
                {
                    SelectFromHere(new[] { pressed }, additive: true);
                    SeekRollToNote(pressed);
                    TraceLogger.LogInspectorEvent("Notation",
                        $"Shift+click: added {Describe(pressed)} to the selection; {CurrentSelection().Count} selected.");
                    return true;
                }

                var group = CurrentSelection();
                bool inGroup = group.Count > 1 && group.Contains(pressed) && pressed is ZyNote;
                if (!inGroup)
                {
                    SelectFromHere(new[] { pressed }, additive: false);
                    // D419 second amendment (2026-11-08, his "When I click a note in the notation
                    // line, it should select the note in the piano roll and bring the cursor to
                    // that point"): the roll's cursor moves to the note's start, as a click on the
                    // note in the roll does; the Notation's line follows the roll's cursor (D419).
                    SeekRollToNote(pressed);
                    TraceLogger.LogInspectorEvent("Notation",
                        $"Click: selected {Describe(pressed)}; the piano roll's cursor moved to it.");
                }

                if (pressed is not ZyNote note || !NotationPitchEdit.CanEdit(note))
                {
                    // D562: a chord is not moved in pitch here, but goes to another staff.
                    ArmStaffDrag(pressed, copy: false);
                    return true;
                }

                double staffHeight = 0;
                try { staffHeight = hit.Bounds.BeatBounds?.BarBounds?.VisualBounds?.H ?? 0; }
                catch { /* bounds without a staff: the notehead's height stands in */ }
                _pitchDrag = new NotationPitchDrag(note, position.Y,
                    NotationPitchDrag.StepPixelsFrom(staffHeight, hit.Bounds.NoteHeadBounds.H));
                _pitchDragMembers = inGroup ? GroupDragMembers(group, note) : new List<DragMember> { new(note) };
                _soleSelectOnRelease = inGroup ? note : null;
                _pitchEdit = null;
                _pitchLetters = null;
                NotationHost.CaptureMouse();
                ArmStaffDrag(pressed, copy: false);   // D562: dragged onto another staff, it goes there
                return true;
            }

            _selectionPress = new SelectionPress(position, shift, RestAt(position));
            NotationHost.CaptureMouse();
            return true;
        }

        /// <summary>
        /// The notes of the group a drag moves: the pressed note first, then every other note of
        /// the group that can be moved here (not a chord, not a rest), each tied chain once.
        /// </summary>
        private List<DragMember> GroupDragMembers(IReadOnlyList<ChannelEvent> group, ZyNote pressed)
        {
            var members = new List<DragMember> { new(pressed) };
            var measures = EditableMeasures();
            var covered = new HashSet<ZyNote>(ReferenceEqualityComparer.Instance);
            void Cover(ZyNote n)
            {
                if (measures == null) { covered.Add(n); return; }
                foreach (var segment in NotationPitchEdit.Chain(measures, n)) covered.Add(segment);
            }
            Cover(pressed);
            foreach (var e in group.OrderBy(e => e.AbsoluteStartTime).ThenBy(e => e.Channel))
            {
                if (e is not ZyNote n || covered.Contains(n) || !NotationPitchEdit.CanEdit(n)) continue;
                Cover(n);
                members.Add(new DragMember(n));
            }
            return members;
        }

        /// <summary>The pointer moved with a press held off the noteheads: past a few pixels, a box.</summary>
        internal void MoveSelectionPressTo(Point position)
        {
            var press = _selectionPress;
            if (press == null) return;
            if (press.Box == null)
            {
                if ((position - press.Start).Length < BoxStartDistance) return;
                press.Box = new System.Windows.Shapes.Rectangle
                {
                    // The piano roll's selection box, drawn the same.
                    Stroke = new SolidColorBrush(Color.FromRgb(0, 200, 255)),
                    StrokeThickness = 2,
                    Fill = new SolidColorBrush(Color.FromArgb(30, 0, 200, 255)),
                    StrokeDashArray = new DoubleCollection { 4, 2 },
                    IsHitTestVisible = false,
                };
                SelectionBoxOverlay.Children.Add(press.Box);
            }
            var rect = new Rect(press.Start, position);
            press.BoxRect = rect;
            System.Windows.Controls.Canvas.SetLeft(press.Box, rect.X);
            System.Windows.Controls.Canvas.SetTop(press.Box, rect.Y);
            press.Box.Width = rect.Width;
            press.Box.Height = rect.Height;
        }

        /// <summary>
        /// The button released after a press off the noteheads. A box selects what it touches, in
        /// place of the selection or (Shift, or a later box of a Ctrl selection) added to it; then
        /// (D569) with Ctrl held the selection goes on, for another box, until Ctrl is let go, and
        /// without Ctrl it is complete and its menu opens at the pointer. A click selects the rest
        /// it was on, or (no rest there) clears the selection; a Shift+click on nothing changes
        /// nothing; a Ctrl+click makes a note (D562), or, between the boxes of a Ctrl selection,
        /// adds the note under it.
        /// </summary>
        internal void EndSelectionPress()
        {
            var press = _selectionPress;
            if (press == null) return;
            _selectionPress = null;
            if (press.Box != null) SelectionBoxOverlay.Children.Remove(press.Box);
            if (NotationHost.IsMouseCaptured) NotationHost.ReleaseMouseCapture();

            if (press.Box != null)
            {
                var inBox = EventsInBox(press.BoxRect);
                bool additive = press.Shift || _boxSelecting;
                SelectFromHere(inBox, additive);
                TraceLogger.LogInspectorEvent("Notation",
                    $"Box: {inBox.Count} event(s) touched, {(additive ? "added to" : "in place of")} the selection; {CurrentSelection().Count} selected.");
                BoxReleased();   // D569
                return;
            }
            if (press.Ctrl)
            {
                // D569: between the boxes a Ctrl+click on a note adds it; otherwise D562's note.
                if (_boxSelecting)
                {
                    if (NoteheadAt(press.Start) is { } hit) SelectFromHere(new[] { hit.Event }, additive: true);
                    return;
                }
                CreateNoteAtClick(press.Start);
                return;
            }
            if (press.Rest is { } rest)
            {
                SelectFromHere(new[] { rest }, additive: press.Shift);
                SeekRollToNote(rest);
                TraceLogger.LogInspectorEvent("Notation", press.Shift
                    ? $"Shift+click: added {Describe(rest)} to the selection; {CurrentSelection().Count} selected."
                    : $"Click: selected {Describe(rest)}; double-click it to make it a note.");
                return;
            }
            if (!press.Shift && HasAnySelection())
            {
                SelectFromHere(Array.Empty<ChannelEvent>(), additive: false);
                TraceLogger.LogInspectorEvent("Notation", "Click on empty space: the selection is cleared.");
            }
        }

        /// <summary>A press off the noteheads given up: its box removed, nothing selected.</summary>
        private void CancelSelectionPress()
        {
            var press = _selectionPress;
            if (press == null) return;
            _selectionPress = null;
            if (press.Box != null) SelectionBoxOverlay.Children.Remove(press.Box);
            if (NotationHost.IsMouseCaptured) NotationHost.ReleaseMouseCapture();
        }

        /// <summary>
        /// Every note, chord, rest and artifact the box touches, the earliest first: a note when
        /// the box touches its head (a chord when it touches any of its heads), a rest when it
        /// touches the rest's sign.
        /// </summary>
        internal List<ChannelEvent> EventsInBox(Rect box)
        {
            var found = new List<ChannelEvent>();
            if (_map == null || NotationHost.Bounds is not { } bl) return found;
            var seen = NewEventSet();
            try
            {
                foreach (var nb in NotationClickTarget.EnumerateNoteBounds(bl))
                {
                    var h = nb.NoteHeadBounds;
                    if (!box.IntersectsWith(new Rect(h.X, h.Y, Math.Max(0, h.W), Math.Max(0, h.H)))) continue;
                    if (_map.SelectableEventOf(nb.Note) is { } e && seen.Add(e)) found.Add(e);
                }
                foreach (var system in bl.StaffSystems)
                {
                    if (system?.Bars == null) continue;
                    foreach (var masterBar in system.Bars)
                    {
                        if (masterBar?.Bars == null) continue;
                        foreach (var staffBar in masterBar.Bars)
                        {
                            if (staffBar?.Beats == null) continue;
                            foreach (var beat in staffBar.Beats)
                            {
                                if (beat?.Beat == null || (beat.Notes != null && beat.Notes.Count > 0)) continue;
                                var v = beat.VisualBounds;
                                if (v == null || v.W <= 0 || v.H <= 0) continue;
                                if (!box.IntersectsWith(new Rect(v.X, v.Y, v.W, v.H))) continue;
                                if (_map.RestSourceOf.TryGetValue(beat.Beat, out var rest) && seen.Add(rest)) found.Add(rest);
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("Notation", "Box lookup failed: " + ex.Message);
            }
            return found.OrderBy(e => e.AbsoluteStartTime).ThenBy(e => e.Channel).ToList();
        }

        /// <summary>A right-click off the noteheads clears the selection, as on the roll's empty grid. True when it did.</summary>
        private bool ClearSelectionOnRightClick(Point position)
        {
            if (_selectionPress != null || _pitchDrag != null) return false;
            if (NoteheadAt(position) != null || !HasAnySelection()) return false;
            SelectFromHere(Array.Empty<ChannelEvent>(), additive: false);
            TraceLogger.LogInspectorEvent("Notation", "Right-click off the notes: the selection is cleared.");
            return true;
        }

        /// <summary>Esc gives up a box being drawn, else clears the selection, as in the roll.</summary>
        private void OnSelectionKey(object sender, KeyEventArgs e)
        {
            if (e.Handled || e.Key != Key.Escape || Keyboard.Modifiers != ModifierKeys.None) return;
            if (_selectionPress != null)
            {
                CancelSelectionPress();
                e.Handled = true;
                return;
            }
            if (_pitchDrag != null || _toneDrag != null || !HasAnySelection()) return;
            SelectFromHere(Array.Empty<ChannelEvent>(), additive: false);
            TraceLogger.LogInspectorEvent("Notation", "Esc: the selection is cleared.");
            e.Handled = true;
        }

        private static string Describe(ChannelEvent e) => e switch
        {
            ZyChord c => $"the chord in bar {c.MeasureNumber}, channel {c.Channel}",
            ZyNote n => $"MIDI {n.MidiNoteNum}, channel {n.Channel}, bar {n.MeasureNumber}",
            ZyArtifact a => $"the empty time in bar {a.MeasureNumber}, channel {a.Channel}",
            _ => $"the rest in bar {e.MeasureNumber}, channel {e.Channel}",
        };
    }
}
