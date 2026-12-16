using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Zylafaun.Models;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Notation;
using AtClef = AlphaTab.Model.Clef;
using AtColor = AlphaTab.Model.Color;
using AtNote = AlphaTab.Model.Note;
using AtScore = AlphaTab.Model.Score;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// One staff of ONE voice channel, engraved by alphaTab and edited by us. The staff is a
    /// projection of the model notes handed to <see cref="SetSource"/>: every edit changes
    /// those notes (pitch via <see cref="ZyNote.MidiNoteNum"/>, the trial's split and merge
    /// via <see cref="StaffEditOps"/>, the row version's stream — a length that moves what
    /// follows, a placed rest — via <see cref="StreamPush"/>), rebuilds the alphaTab score
    /// through the Notation tab's builder and lets alphaTab redraw. alphaTab has no editing
    /// of its own; it is used here purely as the engraver, which is what it is good at
    /// (beams, ties, signatures).
    ///
    /// <para>Trial build (2026-10-20): the half-session test of this arrangement for the
    /// Motivic Row Studio's rhythm work. It measures the three risks named in the analysis —
    /// redraw latency per edit (<see cref="LastRedrawMilliseconds"/>), click-to-pitch over
    /// the bounds tables (<see cref="TryPitchAt"/>), and the stock control's chrome. Click
    /// selection reuses <see cref="NotationClickTarget"/> (nearest notehead, Y counted);
    /// the identity map <see cref="NotationBuildMap"/> ties rendered notes back to the
    /// model and is rebuilt with every redraw — nothing caches alphaTab objects across
    /// edits (plan limitation L4).</para>
    ///
    /// <para>Since the D388 fifth amendment (2026-10-25, his order: "The AlphaTab notation control you're using
    /// doesn't use the more integrated notation system we're developing. Fix that.") the
    /// engraving is alphaTab's ENGINE on <see cref="AlphaTabEngineHost"/>, the Notation tab's
    /// own element since D395, inside our ScrollViewer — the stock WPF control, with its
    /// readiness wait, its own scroll viewer and its centring, is gone from this staff. The
    /// host's coordinate space is the engine's page space, so a notehead's place in this
    /// control is one WPF transform away.</para>
    /// </summary>
    public partial class EngravedStaffControl : UserControl
    {
        // The caller's list, grown and trimmed in place by the stream (a bar is added when a
        // length runs past the end, an emptied bar at the end goes).
        private IList<Measure>? _measures;
        private int _channel;

        private AtScore? _score;
        private NotationBuildMap? _map;

        private readonly Stopwatch _redraw = new();
        // The selection (D388 fourth amendment, group selection as D379): every selected
        // note, and the ANCHOR — the one clicked last, which the single-note readings and
        // the trial's pitch keys act on. In stream order when read through SelectedNotes.
        private readonly List<ZyNote> _selection = new();
        private ZyNote? _selected;
        // A selected REST or ARTIFACT (D390 twenty-second amendment): one at a time, alone —
        // selecting it drops the notes, selecting a note drops it. On this staff both are
        // ZyRest, an artifact being one marked so (StreamPush.IsArtifact).
        private ZyRest? _selectedRest;
        private int? _pointerMidi;

        // A box being dragged on empty staff: where the press was, whether Shift was held
        // (the box ADDS to the selection then), whether the pointer has moved far enough to
        // count as a drag rather than a click, and the rectangle drawn on the overlay.
        private Point? _boxStart;
        private bool _boxShift;
        private bool _boxDragging;
        private Rectangle? _boxRect;
        private const double BoxDragThreshold = 3.0;

        // The selection's ground: a bright yellow behind the selected note's box (his order
        // 2026-10-20, replacing a teal frame he found too faint). The shade is mine.
        private static readonly Brush HighlightBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0xE0, 0x4D));

        /// <summary>Engraving scale handed to alphaTab (1.0 = its stock size).</summary>
        public double Scale { get; set; } = 1.0;

        /// <summary>Model-to-screen time of the last redraw: from the start of the score
        /// build to alphaTab's RenderFinished, in milliseconds. NaN before the first redraw.</summary>
        public double LastRedrawMilliseconds { get; private set; } = double.NaN;

        /// <summary>The score-build part of <see cref="LastRedrawMilliseconds"/>.</summary>
        public double LastBuildMilliseconds { get; private set; } = double.NaN;

        /// <summary>How many model notes the last build rendered.</summary>
        public int RenderedNoteCount => _map?.Count ?? 0;

        /// <summary>
        /// The selection's anchor — the note clicked last — or null with nothing selected.
        /// Setting it selects that note alone.
        /// </summary>
        public ZyNote? SelectedNote
        {
            get => _selected;
            set => SelectOnly(value);
        }

        /// <summary>Every selected note still on the staff, in stream order.</summary>
        public IReadOnlyList<ZyNote> SelectedNotes => SelectedNotesInOrder();

        /// <summary>How many notes are selected.</summary>
        public int SelectionCount => _selection.Count(n => n.OwningBar != null);

        /// <summary>
        /// The selected rest or artifact, or null (D390 twenty-second amendment, his report
        /// 2026-11-03: "I can select neither rests nor artifacts").
        /// </summary>
        public ZyRest? SelectedRest => _selectedRest?.OwningBar != null ? _selectedRest : null;

        /// <summary>
        /// Selects one rest or artifact alone — the notes are dropped — or nothing for null.
        /// What a click on a rest shape does.
        /// </summary>
        public void SelectRest(ZyRest? rest)
        {
            bool same = ReferenceEquals(_selectedRest, rest) && _selection.Count == 0;
            _selection.Clear();
            _selected = null;
            _selectedRest = rest;
            if (!same) SelectionChanged();
            else PlaceSelectionMarker();
        }

        /// <summary>Selects one note alone, or nothing for null.</summary>
        public void SelectOnly(ZyNote? note)
        {
            bool same = _selection.Count == (note == null ? 0 : 1) && ReferenceEquals(_selected, note) && _selectedRest == null;
            _selectedRest = null;
            _selection.Clear();
            _selected = note;
            if (note != null) _selection.Add(note);
            if (!same) SelectionChanged();
            else PlaceSelectionMarker();
        }

        /// <summary>
        /// Shift+click (D379): adds the note to the selection, or removes it when it is
        /// already selected. The anchor is the note added, or the first remaining note in
        /// stream order when one is removed.
        /// </summary>
        public void ToggleSelected(ZyNote note)
        {
            if (note == null) return;
            _selectedRest = null;
            if (_selection.Remove(note))
            {
                if (ReferenceEquals(_selected, note)) _selected = SelectedNotesInOrder().FirstOrDefault();
            }
            else
            {
                _selection.Add(note);
                _selected = note;
            }
            SelectionChanged();
        }

        /// <summary>
        /// A box selection (D379): the notes become the selection, or are added to it with
        /// <paramref name="add"/>. The anchor is the first selected note in stream order
        /// unless it is still among them.
        /// </summary>
        public void SelectGroup(IEnumerable<ZyNote> notes, bool add)
        {
            _selectedRest = null;
            if (!add) { _selection.Clear(); _selected = null; }
            foreach (var n in notes)
                if (n != null && !_selection.Contains(n)) _selection.Add(n);
            if (_selected == null || !_selection.Contains(_selected)) _selected = SelectedNotesInOrder().FirstOrDefault();
            SelectionChanged();
        }

        /// <summary>Selects nothing.</summary>
        public void ClearSelection() => SelectOnly(null);

        private List<ZyNote> SelectedNotesInOrder()
            => _selection.Where(n => n.OwningBar != null).OrderBy(n => n.AbsoluteStartTime).ToList();

        // Drops notes an edit took off the staff, and moves the anchor to the first that
        // remains when it went.
        private void PruneSelection()
        {
            _selection.RemoveAll(n => n.OwningBar == null);
            if (_selected != null && !_selection.Contains(_selected)) _selected = SelectedNotesInOrder().FirstOrDefault();
        }

        private void SelectionChanged()
        {
            EndMoveRun();
            PlaceSelectionMarker();
            SelectedNoteChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>The natural pitch written under the pointer, or null when the pointer is off the staff.</summary>
        public int? PointerMidi => _pointerMidi;

        public event EventHandler? SelectedNoteChanged;
        public event EventHandler? PointerPitchChanged;
        /// <summary>Raised on the UI thread after each completed redraw.</summary>
        public event EventHandler? RedrawCompleted;

        public EngravedStaffControl()
        {
            InitializeComponent();

            // The engine host lays out as soon as it has a width and reports each landed
            // layout on the UI thread, bounds tables included (D388 fifth amendment).
            Tab.RenderFinished += (_, _) => OnRenderFinishedUi();
            Tab.Error += (_, ex) => TraceLogger.LogInspectorEvent("EngravedStaff", "alphaTab error: " + ex.Message);
            TabScroll.ScrollChanged += (_, _) => PlaceSelectionMarker();

            // Click selection is resolved here, from the raw point over the bounds tables; a
            // press on empty staff may begin a selection box (D388 fourth amendment). The
            // presses are read on the scroll viewer, which covers the whole staff area — the
            // host itself is only as tall as the engraving.
            TabScroll.PreviewMouseLeftButtonDown += (_, e) => { Focus(); OnStaffPress(e); };
            TabScroll.PreviewMouseMove += (_, e) => UpdatePointerPitch(e.GetPosition(this));
            PreviewMouseMove += (_, e) => OnStaffMove(e);
            PreviewMouseLeftButtonUp += (_, e) => OnStaffRelease(e);
            LostMouseCapture += (_, _) => EndBox();
            TabScroll.MouseLeave += (_, _) => { if (_pointerMidi != null) { _pointerMidi = null; PointerPitchChanged?.Invoke(this, EventArgs.Empty); } };
        }

        // ------------------------------------------------------------------ source and render

        /// <summary>
        /// What a change of time — a length changed, a note inserted or deleted, a rest
        /// placed — does to what stands in its way: the stream rule behind the row keypad's
        /// list (D269; D390 first and fifth amendments for this staff, the list's five
        /// terms resolving to these three by <c>RowStreamModeSetting.ScopeOf</c>).
        /// PUSH ALL moves the later notes of every channel in the measures (the default of
        /// D388 second amendment); PUSH those of this staff's channel alone; OVERWRITE
        /// moves nothing — a shortened note is followed by an artifact holding the remainder
        /// (D390 twenty-first amendment), a lengthened note or a placed rest is written over
        /// what follows.
        /// The keypad sets this from its list before each press.
        /// </summary>
        public Services.Settings.LengthenMode Mode { get; set; } = Services.Settings.LengthenMode.PushAll;

        /// <summary>How many bars the source holds now.</summary>
        public int MeasureCount => _measures?.Count ?? 0;

        /// <summary>
        /// What the undo history files this staff's edits under (the asset, the
        /// composition); the measure list itself when nothing is set. Beginning an edit
        /// against a different document clears the history (one history, as the piano roll).
        /// </summary>
        public object? EditDocument { get; set; }

        /// <summary>
        /// The history this staff's edits go onto: a surface's own (the Motivic Row Studio's,
        /// D423 second amendment), or null for the application's shared one, the piano roll's.
        /// Its own history leaves the shared one untouched.
        /// </summary>
        public Services.UndoRedoManager? UndoHistory { get; set; }

        /// <summary>
        /// The written length of the selected note's whole tied chain — what the keypad's
        /// dot keys read (D166) and the readout shows — or, for a tied note selected on its
        /// own, its own (D390 sixteenth amendment); null with nothing selected.
        /// </summary>
        public MetricLength? SelectedWrittenLength
            => _selected == null ? null : WrittenLengthOf(_selected);

        /// <summary>Shows one channel of the measures; the notes stay the caller's and are
        /// edited in place. Other bars end the rule box checkbox's permission (D390
        /// seventeenth amendment).</summary>
        public void SetSource(IList<Measure>? measures, int channelIndex)
        {
            _previewing = false;
            _previewOf = null;
            _measures = measures;
            _channel = channelIndex;
            _selection.Clear();
            _selected = null;
            _selectedRest = null;
            EndMoveRun();
            EndRulePermissions("the staff was given other bars");
            Redraw();
        }

        // A PREVIEW (D406 eleventh amendment, 2026-11-04: "Each span should appear in the
        // notation area when it is being played and be removed when the next one is played"):
        // other bars shown for a moment, display only. The source stays the caller's and comes
        // back untouched; nothing here may be edited meanwhile, and the rule box checkbox's
        // permissions are kept.
        private bool _previewing;
        private IList<Measure>? _previewOf;

        /// <summary>True while <see cref="ShowPreview"/> shows bars that are not the source.</summary>
        public bool IsPreviewing => _previewing;

        /// <summary>
        /// Shows <paramref name="measures"/> in place of the source, for display only: every
        /// edit is refused until <see cref="EndPreview"/>, the selection is dropped, and the
        /// source and the rule box's permissions are left as they are.
        /// </summary>
        public void ShowPreview(IList<Measure> measures)
        {
            if (!_previewing) _previewOf = _measures;
            _previewing = true;
            _measures = measures;
            _selection.Clear();
            _selected = null;
            _selectedRest = null;
            EndMoveRun();
            Redraw();
            SelectedNoteChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Puts the source back after <see cref="ShowPreview"/>; nothing when none shows.</summary>
        public void EndPreview()
        {
            if (!_previewing) return;
            _previewing = false;
            _measures = _previewOf;
            _previewOf = null;
            _selection.Clear();
            _selected = null;
            _selectedRest = null;
            Redraw();
            SelectedNoteChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// The color an artifact's rest shapes are drawn in on this staff (D390 twentieth
        /// amendment, 2026-11-03): the keypad's artifact purple, #CC4DFF, so the staff tells
        /// an artifact from a rest as the keypad does.
        /// </summary>
        public static readonly AlphaTab.Model.Color ArtifactColor = new(0xCC, 0x4D, 0xFF, 0xFF);

        /// <summary>Rebuilds the score from the model and asks alphaTab to redraw.</summary>
        public void Redraw()
        {
            _redraw.Restart();
            if (_measures == null || _measures.Count == 0)
            {
                _score = null;
                _map = null;
                SelectionUnderlay.Children.Clear();
                Tab.Clear();
                Tab.Visibility = Visibility.Hidden;
                return;
            }
            var map = new NotationBuildMap();
            var view = _measures as IReadOnlyList<Measure> ?? _measures.ToList();
            _score = CompositionToAlphaTab.Build(view, new[] { _channel }, string.Empty, _ => string.Empty, map,
                artifactColor: ArtifactColor);
            _map = map;
            LastBuildMilliseconds = _redraw.Elapsed.TotalMilliseconds;
            ApplyRender();
        }

        // The engine host takes the score, its tracks and the settings in one call and lays
        // out as soon as it has a width; a newer call supersedes one still queued (D388 fifth amendment).
        private void ApplyRender()
        {
            if (_score == null) return;
            Tab.Visibility = Visibility.Visible;
            Tab.Render(_score, Enumerable.Range(0, _score.Tracks.Count).ToList(), BuildSettings());
        }

        // One endless system, no title block, player off, black staff and ledger lines.
        private AlphaTab.Settings BuildSettings()
        {
            var settings = new AlphaTab.Settings();
            settings.Display.Scale = Scale;
            settings.Display.LayoutMode = AlphaTab.LayoutMode.Horizontal;
            settings.Core.IncludeNoteBounds = true;
            settings.Player.PlayerMode = AlphaTab.PlayerMode.Disabled;

            var el = settings.Notation.Elements;
            el.Set(AlphaTab.NotationElement.ScoreTitle, false);
            el.Set(AlphaTab.NotationElement.ScoreSubTitle, false);
            el.Set(AlphaTab.NotationElement.ScoreArtist, false);
            el.Set(AlphaTab.NotationElement.ScoreAlbum, false);
            el.Set(AlphaTab.NotationElement.ScoreWords, false);
            el.Set(AlphaTab.NotationElement.ScoreMusic, false);
            el.Set(AlphaTab.NotationElement.ScoreWordsAndMusic, false);
            el.Set(AlphaTab.NotationElement.ScoreCopyright, false);
            el.Set(AlphaTab.NotationElement.TrackNames, false);
            // A hand-built score carries alphaTab's default dynamic on every beat; the row
            // studio's notes have none to show.
            el.Set(AlphaTab.NotationElement.EffectDynamics, false);

            settings.Display.Resources.StaffLineColor = new AtColor(0, 0, 0, 255);
            settings.Display.Resources.BarNumberColor = new AtColor(0x60, 0x60, 0x60, 255);
            return settings;
        }

        private void OnRenderFinishedUi()
        {
            // A landed layout whose bounds carry no notes while the build registered some is
            // not ours yet (a superseded request) — the one that is follows.
            if (_map != null && _map.Count > 0 && !BoundsHaveNotes()) return;

            if (_redraw.IsRunning)
            {
                _redraw.Stop();
                LastRedrawMilliseconds = _redraw.Elapsed.TotalMilliseconds;
            }
            PlaceSelectionMarker();
            RedrawCompleted?.Invoke(this, EventArgs.Empty);
        }

        private bool BoundsHaveNotes()
        {
            var bl = Tab.Bounds;
            if (bl == null) return false;
            foreach (var _ in NotationClickTarget.EnumerateNoteBounds(bl)) return true;
            return false;
        }

        // ------------------------------------------------------------------ coordinates

        // Control space (this control's own coordinates; the underlay shares them) ↔ render
        // space (the bounds tables' coordinates — the engine host's own, D388 fifth amendment). The transform
        // between the two visuals carries the margin and the sideways scroll alike.
        private Point ToRender(Point controlPoint) => TranslatePoint(controlPoint, Tab);

        private Point ToControl(double renderX, double renderY)
            => Tab.TranslatePoint(new Point(renderX, renderY), this);

        /// <summary>Render-space point → this control's coordinates, for checks of the marker and the pointer readout.</summary>
        public Point RenderToControlPoint(double renderX, double renderY) => ToControl(renderX, renderY);

        // ------------------------------------------------------------------ click → note

        // The model note under a point of the control, or null over empty staff.
        private ZyNote? NoteAt(Point controlPoint)
        {
            if (_map == null) return null;
            try
            {
                var bl = Tab.Bounds;
                if (bl == null) return null;
                var p = ToRender(controlPoint);
                var atNote = NotationClickTarget.Resolve(bl, p.X, p.Y);
                if (atNote != null && _map.SourceOf.TryGetValue(atNote, out var zyNote)) return zyNote;
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("EngravedStaff", "Click selection failed: " + ex.Message);
            }
            return null;
        }

        // The rest or artifact whose drawn shape lies under a point of the control, or null.
        private ZyRest? RestAt(Point controlPoint)
        {
            if (_map == null || Tab.Bounds is not { } bl) return null;
            var p = ToRender(controlPoint);
            foreach (var (beat, box) in RestBeatBoxes(bl))
                if (box.Contains(p) && _map.RestSourceOf.TryGetValue(beat, out var source) && source is ZyRest r)
                    return r;
            return null;
        }

        // Every drawn rest beat's box in render space: the rest shape's width, the staff's
        // height (a beat's visual bounds), padded a little so a thin rest is easy to hit.
        private static IEnumerable<(AlphaTab.Model.Beat Beat, Rect Box)> RestBeatBoxes(AlphaTab.Rendering.Utils.BoundsLookup bl)
        {
            const double pad = 3.0;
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
                            if (v.W <= 0 || v.H <= 0) continue;
                            yield return (beat.Beat, new Rect(v.X - pad, v.Y - pad, v.W + 2 * pad, v.H + 2 * pad));
                        }
                    }
                }
            }
        }

        // The selected rest's box in render space, unpadded; false when it is not drawn.
        private bool TryRestBounds(ZyRest rest, out Rect bounds)
        {
            bounds = Rect.Empty;
            if (_map == null || Tab.Bounds is not { } bl) return false;
            var beats = _map.RestBeatsFor(rest);
            if (beats.Count == 0) return false;
            foreach (var (beat, box) in RestBeatBoxes(bl))
            {
                if (!ReferenceEquals(beat, beats[0])) continue;
                bounds = new Rect(box.X + 3.0, box.Y + 3.0, Math.Max(0, box.Width - 6.0), Math.Max(0, box.Height - 6.0));
                return true;
            }
            return false;
        }

        /// <summary>The drawn center of a rest or artifact in render space, for checks.</summary>
        public bool TryRestCenter(ZyRest rest, out double x, out double y)
        {
            x = y = 0;
            if (!TryRestBounds(rest, out var b)) return false;
            x = b.X + b.Width / 2.0;
            y = b.Y + b.Height / 2.0;
            return true;
        }

        // A press on the staff (D379's three gestures): on a notehead, a plain click selects
        // that note alone and a Shift+click adds or removes it; on empty staff, a press
        // begins a box — which selects the notes inside it on release, replacing the
        // selection or, with Shift, adding to it — and a release without a drag clears the
        // selection as before. A press on the control's scrollbar is left to it.
        private void OnStaffPress(MouseButtonEventArgs e)
        {
            if (_map == null) return;
            if (IsInsideScrollBar(e.OriginalSource as DependencyObject)) return;
            var pos = e.GetPosition(this);
            bool shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
            // A rest or artifact shape under the point is selected alone, Shift or not (D390
            // twenty-second amendment); it wins over a notehead within reach beside it.
            if (RestAt(pos) is ZyRest rest)
            {
                SelectRest(rest);
                return;
            }
            var note = NoteAt(pos);
            if (note != null)
            {
                if (shift) ToggleSelected(note);
                else SelectOnly(note);
                return;
            }
            _boxStart = pos;
            _boxShift = shift;
            _boxDragging = false;
            CaptureMouse();
        }

        private void OnStaffMove(MouseEventArgs e)
        {
            if (_boxStart is not Point start) return;
            var pos = e.GetPosition(this);
            if (!_boxDragging)
            {
                if (Math.Abs(pos.X - start.X) < BoxDragThreshold && Math.Abs(pos.Y - start.Y) < BoxDragThreshold) return;
                _boxDragging = true;
                _boxRect = new Rectangle
                {
                    Stroke = HighlightBrush,
                    StrokeThickness = 1,
                    Fill = new SolidColorBrush(Color.FromArgb(0x30, 0xFF, 0xE0, 0x4D)),
                    StrokeDashArray = new DoubleCollection { 3, 2 }
                };
                SelectionOverlay.Children.Add(_boxRect);
            }
            var box = BoxBetween(start, pos);
            Canvas.SetLeft(_boxRect!, box.X);
            Canvas.SetTop(_boxRect!, box.Y);
            _boxRect!.Width = box.Width;
            _boxRect.Height = box.Height;
        }

        private void OnStaffRelease(MouseButtonEventArgs e)
        {
            if (_boxStart is not Point start) return;
            var pos = e.GetPosition(this);
            bool dragged = _boxDragging, shift = _boxShift;
            EndBox();
            if (!dragged)
            {
                if (!shift) ClearSelection();
                return;
            }
            SelectGroup(NotesInside(BoxBetween(start, pos)), add: shift);
        }

        private void EndBox()
        {
            if (_boxStart == null) return;
            _boxStart = null;
            _boxDragging = false;
            if (_boxRect != null) { SelectionOverlay.Children.Remove(_boxRect); _boxRect = null; }
            if (IsMouseCaptured) ReleaseMouseCapture();
        }

        private static Rect BoxBetween(Point a, Point b)
            => new Rect(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));

        // The notes whose notehead center lies in a box of the control's coordinates.
        private List<ZyNote> NotesInside(Rect box)
        {
            var found = new List<ZyNote>();
            if (_map == null) return found;
            foreach (var note in _map.SourceOf.Values.Distinct())
            {
                if (!TryNoteheadCenter(note, out double x, out double y)) continue;
                var c = ToControl(x, y);
                if (box.Contains(c)) found.Add(note);
            }
            return found;
        }

        private static bool IsInsideScrollBar(DependencyObject? d)
        {
            while (d != null)
            {
                if (d is System.Windows.Controls.Primitives.ScrollBar) return true;
                d = d is Visual || d is System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
            }
            return false;
        }

        // The rendered notehead of a model note, in render space; false when not rendered.
        private bool TryNoteheadBounds(ZyNote note, out Rect bounds)
        {
            bounds = Rect.Empty;
            var bl = Tab.Bounds;
            if (bl == null || _map == null) return false;
            var rendered = _map.NotesFor(note);
            if (rendered.Count == 0) return false;
            AtNote target = rendered[0];
            foreach (var nb in NotationClickTarget.EnumerateNoteBounds(bl))
            {
                if (!ReferenceEquals(nb.Note, target)) continue;
                var h = nb.NoteHeadBounds;
                bounds = new Rect(h.X, h.Y, h.W, h.H);
                return true;
            }
            return false;
        }

        // The note's box in render space: the beat's visual bounds (its horizontal extent —
        // accidental, head, stem and flag — but vertically the STAFF's lines only, as the
        // harness showed on 2026-10-20) joined with the notehead's own bounds, so a note on
        // a ledger line is covered too. False when not rendered.
        private bool TryBeatVisualBounds(ZyNote note, out Rect bounds)
        {
            bounds = Rect.Empty;
            var bl = Tab.Bounds;
            if (bl == null || _map == null) return false;
            var rendered = _map.NotesFor(note);
            if (rendered.Count == 0) return false;
            AtNote target = rendered[0];
            foreach (var nb in NotationClickTarget.EnumerateNoteBounds(bl))
            {
                if (!ReferenceEquals(nb.Note, target)) continue;
                var h = nb.NoteHeadBounds;
                bounds = new Rect(h.X, h.Y, h.W, h.H);
                if (nb.BeatBounds != null)
                {
                    var v = nb.BeatBounds.VisualBounds;
                    bounds.Union(new Rect(v.X, v.Y, v.W, v.H));
                }
                return true;
            }
            return false;
        }

        /// <summary>The rendered notehead center of a model note in render space, for checks.</summary>
        public bool TryNoteheadCenter(ZyNote note, out double x, out double y)
        {
            x = y = 0;
            if (!TryNoteheadBounds(note, out var b)) return false;
            x = b.X + b.Width / 2.0;
            y = b.Y + b.Height / 2.0;
            return true;
        }

        // The bright ground behind each selected note: the beat's visual box, padded, on
        // the underlay — the engraving is drawn over it.
        private void PlaceSelectionMarker()
        {
            SelectionUnderlay.Children.Clear();
            var boxes = new List<Rect>();
            foreach (var note in _selection)
                if (note.OwningBar != null && TryBeatVisualBounds(note, out var b)) boxes.Add(b);
            if (SelectedRest is ZyRest rest && TryRestBounds(rest, out var r)) boxes.Add(r);
            foreach (var b in boxes)
            {
                const double pad = 2.0;
                var tl = ToControl(b.X - pad, b.Y - pad);
                var br = ToControl(b.X + b.Width + pad, b.Y + b.Height + pad);
                var rect = new Rectangle
                {
                    Width = Math.Max(0, br.X - tl.X),
                    Height = Math.Max(0, br.Y - tl.Y),
                    Fill = HighlightBrush,
                    RadiusX = 2,
                    RadiusY = 2
                };
                Canvas.SetLeft(rect, tl.X);
                Canvas.SetTop(rect, tl.Y);
                SelectionUnderlay.Children.Add(rect);
            }
        }

        // ------------------------------------------------------------------ point → pitch

        /// <summary>
        /// The natural pitch written at a point of the control (what a click there would
        /// mean as a new note). False when the point lies more than three spaces off the staff
        /// or nothing is rendered. Geometry: the master bar under (or nearest) the point gives
        /// its line-aligned bounds and clef; <see cref="StaffPitchGeometry"/> does the rest.
        /// </summary>
        public bool TryPitchAt(Point controlPoint, out int midi, out string name)
        {
            var p = ToRender(controlPoint);
            return TryPitchAtRenderPoint(p.X, p.Y, out midi, out name);
        }

        /// <summary>Render-space form of <see cref="TryPitchAt"/>, for checks against notehead centers.</summary>
        public bool TryPitchAtRenderPoint(double x, double y, out int midi, out string name)
        {
            midi = 0;
            name = string.Empty;
            var bl = Tab.Bounds;
            if (bl == null) return false;

            AlphaTab.Rendering.Utils.MasterBarBounds? best = null;
            double bestDist = double.MaxValue;
            foreach (var system in bl.StaffSystems)
            {
                if (system?.Bars == null) continue;
                foreach (var mb in system.Bars)
                {
                    if (mb == null) continue;
                    var r = mb.RealBounds;
                    double dist = x < r.X ? r.X - x : x > r.X + r.W ? x - (r.X + r.W) : 0;
                    if (dist < bestDist) { bestDist = dist; best = mb; }
                }
            }
            if (best == null) return false;

            var lab = best.LineAlignedBounds;
            if (lab.H <= 0) return false;
            double space = lab.H / 4.0;
            if (y < lab.Y - 3 * space || y > lab.Y + lab.H + 3 * space) return false;

            var clef = best.Bars != null && best.Bars.Count > 0 && best.Bars[0]?.Bar != null ? best.Bars[0].Bar.Clef : AtClef.G2;
            int diatonic = StaffPitchGeometry.BottomLineDiatonic(clef) + StaffPitchGeometry.HalfSpaceAt(y, lab.Y, lab.H);
            midi = StaffPitchGeometry.DiatonicToMidi(diatonic);
            name = StaffPitchGeometry.DiatonicName(diatonic);
            return true;
        }

        private void UpdatePointerPitch(Point controlPoint)
        {
            int? midi = TryPitchAt(controlPoint, out int m, out _) ? m : null;
            if (midi == _pointerMidi) return;
            _pointerMidi = midi;
            PointerPitchChanged?.Invoke(this, EventArgs.Empty);
        }

        // ------------------------------------------------------------------ edits

        /// <summary>
        /// Moves every selected note — each with its whole tied chain, a tie joining notes of
        /// one pitch — by <paramref name="semitones"/>, the Up and Down arrows' edit (his
        /// order 2026-11-02, D388 seventh amendment: "When a note is selected in the notation
        /// lane it should move up and down by semitones in response to the up arrow and down
        /// arrow"), in one undo step. A note that is not beside a repeat of its pitch class
        /// would take that pitch class out of the row, and is put to the rule box as a
        /// deletion is (D390 eighth, eleventh and seventeenth amendments); a note the box
        /// keeps, or one at the end of the MIDI range, stays. The rule is settled once for a
        /// RUN of presses on the same selection (D388 eighth amendment: "Once approval is
        /// given for that particular event, no further approval is needed until some
        /// operation other than moving that note is selected"). The box's third answer,
        /// COMPENSATE CHANGED NOTES (D388 ninth amendment), keeps the row whole: see
        /// <see cref="Compensate"/>; each press of the run compensates in the same way. The
        /// notes stay selected. False with nothing selected or when nothing moved.
        /// </summary>
        public bool NudgeSelectedPitch(int semitones)
        {
            if (_previewing) return false;
            var targets = SelectedNotesInOrder();
            if (targets.Count == 0 || semitones == 0 || _measures == null) return false;
            _ruleAnswer = null;
            bool settled = _moveRun != null && _moveRun.Count == targets.Count
                && _moveRun.Zip(targets).All(p => ReferenceEquals(p.First, p.Second));
            if (!settled) _compensations = new Dictionary<ZyNote, Compensation>(ReferenceEqualityComparer.Instance);

            var chains = new List<List<ZyNote>>();
            foreach (var note in targets)
                if (!chains.Any(c => c.Contains(note))) chains.Add(StreamPush.TiedChain(_measures, note));

            var edit = BeginEdit(semitones > 0 ? "Raise note" : "Lower note");
            bool any = false, kept = false;
            foreach (var chain in chains)
            {
                var first = chain[0];
                int to = first.MidiNoteNum + semitones;
                if (to < 0 || to > 127)
                {
                    TraceLogger.LogInspectorEvent("EngravedStaff",
                        $"{StaffPitchGeometry.MidiName(first.MidiNoteNum)} not moved: it is at the end of the MIDI range.");
                    continue;
                }
                if (!settled && !StreamPush.IsRepercussion(_measures, first))
                {
                    var answer = AskRuleFor(MoveReason(first, to), RowRuleChange.Move, offerCompensation: true);
                    if (!answer.Override)
                    {
                        kept = true;
                        continue;
                    }
                    if (answer.Compensate) _compensations![first] = new Compensation(first.MidiNoteNum);
                }
                if (_compensations!.TryGetValue(first, out var compensation))
                    Compensate(chain, compensation, to, chains);
                foreach (var n in chain) n.MidiNoteNum = to;
                any = true;
            }
            if (!any) { edit?.Abandon(); return false; }
            // A run begins once every selected note was let through; a note the box kept
            // leaves the next press to ask again.
            if (kept) EndMoveRun();
            else _moveRun = targets;
            Redraw();
            SelectedNoteChanged?.Invoke(this, EventArgs.Empty);
            edit?.Commit();
            return true;
        }

        // The run of arrow presses whose rule question is settled (D388 eighth amendment): the
        // notes selected when it began, in stream order. Any other operation on the staff ends
        // it — a selection changed, a length, rest, insert, delete or decompose, an undo or
        // redo, other bars.
        private List<ZyNote>? _moveRun;

        // The run's compensated notes (D388 ninth amendment), by the first note of each moving
        // chain: the pitch it had when the run began, and the chain standing in for it now
        // with that chain's own pitch before.
        private Dictionary<ZyNote, Compensation>? _compensations;

        private sealed class Compensation
        {
            public Compensation(int runStartPitch) { RunStartPitch = runStartPitch; }
            public int RunStartPitch { get; }
            public List<ZyNote>? Partner { get; set; }
            public int PartnerPitch { get; set; }
        }

        private void EndMoveRun()
        {
            _moveRun = null;
            _compensations = null;
        }

        /// <summary>
        /// COMPENSATE CHANGED NOTES (his order 2026-11-02, D388 ninth amendment: "when you
        /// raise or lower a note's pitch, the note that was changed is substituted for the
        /// original note, which moved from its row pitch, thus keeping the row in balance").
        /// The moved chain goes to <paramref name="to"/>; the nearest note in time holding
        /// that pitch class — not one of the chains moving now — takes the pitch class the
        /// moved note had when the run began, in the octave nearest where it stood (a tritone
        /// away, the direction opposite the move). The note standing in for the previous
        /// press goes back to its pitch first, so a run exchanges the moved note's pitch
        /// class with one note only, and a note back at its run's pitch class changes no
        /// other. No note holding the new pitch class: nothing compensates, and the Inspector
        /// log says so.
        /// </summary>
        private void Compensate(List<ZyNote> chain, Compensation compensation, int to, List<List<ZyNote>> moving)
        {
            if (compensation.Partner is List<ZyNote> previous)
            {
                foreach (var n in previous) n.MidiNoteNum = compensation.PartnerPitch;
                compensation.Partner = null;
            }
            int home = Mod12(compensation.RunStartPitch);
            int arriving = Mod12(to);
            if (arriving == home) return;

            ulong at = chain[0].AbsoluteStartTime;
            var partnerFirst = _measures!
                .SelectMany(m => m.GetChannelBar(chain[0].Channel)?.Events ?? (IReadOnlyList<ChannelEvent>)Array.Empty<ChannelEvent>())
                .OfType<ZyNote>()
                .Where(n => Mod12(n.MidiNoteNum) == arriving && !moving.Any(c => c.Contains(n)))
                .Select(n => StreamPush.TiedChain(_measures!, n)[0])
                .Distinct()
                .OrderBy(n => n.AbsoluteStartTime > at ? n.AbsoluteStartTime - at : at - n.AbsoluteStartTime)
                .ThenBy(n => n.AbsoluteStartTime)
                .FirstOrDefault();
            if (partnerFirst == null)
            {
                TraceLogger.LogInspectorEvent("EngravedStaff",
                    $"Compensate: no other note holds {StaffPitchGeometry.MidiName(to)}'s pitch class, so none takes {StaffPitchGeometry.MidiName(compensation.RunStartPitch)}'s.");
                return;
            }
            var partner = StreamPush.TiedChain(_measures!, partnerFirst);
            int was = partnerFirst.MidiNoteNum;
            int down = was - Mod12(was - home);
            int up = down + 12;
            int now = (was - down) < (up - was) ? down
                    : (up - was) < (was - down) ? up
                    : (to > compensation.RunStartPitch ? down : up);
            if (now < 0) now = up;
            if (now > 127) now = down;
            foreach (var n in partner) n.MidiNoteNum = now;
            compensation.Partner = partner;
            compensation.PartnerPitch = was;
            TraceLogger.LogInspectorEvent("EngravedStaff",
                $"Compensate: {StaffPitchGeometry.MidiName(was)} became {StaffPitchGeometry.MidiName(now)}, taking the pitch class {StaffPitchGeometry.MidiName(compensation.RunStartPitch)} left, so the row keeps all its pitch classes.");
        }

        private static int Mod12(int value) => ((value % 12) + 12) % 12;

        private static string MoveReason(ZyNote note, int to)
            => $"Moving {StaffPitchGeometry.MidiName(note.MidiNoteNum)} to {StaffPitchGeometry.MidiName(to)} would take {StaffPitchGeometry.MidiName(note.MidiNoteNum)} out of the row; only a note beside a repeat of its pitch class may change.";

        /// <summary>Splits the selected note in two of the same pitch (see <see cref="StaffEditOps.Split"/>) and redraws.</summary>
        public bool SplitSelected()
        {
            if (_previewing) return false;
            EndMoveRun();
            if (_selected == null || StaffEditOps.Split(_selected) == null) return false;
            Redraw();
            return true;
        }

        /// <summary>Joins the selected note with the one after it (see <see cref="StaffEditOps.Merge"/>) and redraws.</summary>
        public bool MergeSelected()
        {
            if (_previewing) return false;
            EndMoveRun();
            if (_selected == null || !StaffEditOps.Merge(_selected)) return false;
            Redraw();
            return true;
        }

        // ------------------------------------------------------------------ the stream (D388)

        /// <summary>
        /// Gives the selected note — its whole tied chain, or a tied note selected on its own
        /// alone, the chain growing or shrinking by the difference (D390 sixteenth amendment)
        /// — the written length, in the stream of ruling D388: everything after it moves, later when it grows and earlier when it
        /// shrinks, by <see cref="Mode"/> — or nothing moves under Overwrite — and the bar lines are
        /// re-derived, a note crossing one being written tied. A selected GROUP takes the
        /// length as one, each note in stream order, in one undo step (D388: "they can be
        /// given the same note length"); a note an Overwrite edit would refuse is skipped
        /// and logged, the others done. False with nothing selected, or when no note changed.
        /// </summary>
        public bool SetSelectedLength(MetricLength length)
        {
            if (_measures == null || length == null) return false;
            return GroupEdit("Change note length", note => SetOneLength(note, length.GetDurationInChronons()));
        }

        /// <summary>
        /// Sets the dots of every selected note — each keeps its own written value and takes
        /// the dot count (D166's rule for the keypad's dot keys with a note selected) — by
        /// <see cref="Mode"/>, as <see cref="SetSelectedLength"/> does.
        /// </summary>
        public bool SetSelectedDots(int dots)
        {
            if (_measures == null) return false;
            return GroupEdit("Change note dots", note =>
            {
                var current = WrittenLengthOf(note) ?? MetricLength.Quarter;
                var length = new MetricLength(current.BaseNote, dots, current.TupletDivisor, current.TupletNotes);
                return SetOneLength(note, length.GetDurationInChronons());
            });
        }

        /// <summary>
        /// The keypad's dot keys with a note selected (his order 2026-10-30, D390 fourteenth
        /// amendment: "When I select a dotted note and then hit that same dot value again, it
        /// should remove the dot"): when every selected note already carries that many dots
        /// they lose them; otherwise every selected note takes that many, as
        /// <see cref="SetSelectedDots"/>.
        /// </summary>
        public bool ToggleSelectedDots(int dots)
        {
            var targets = SelectedNotesInOrder();
            if (targets.Count == 0) return false;
            bool allCarryThem = targets.All(n => (WrittenLengthOf(n)?.Dots ?? 0) == dots);
            return SetSelectedDots(allCarryThem ? 0 : dots);
        }

        // The selected note takes the length. A TIED note selected on its own — a note its
        // chain reaches across a bar line, not the chain's first — takes the length itself,
        // and the chain grows or shrinks by the difference (his order 2026-11-02, D390
        // sixteenth amendment: "when I click the tied note to extend it from there, nothing
        // happens, and that is not correct"); the first note of a chain still gives the whole
        // chain the length (D388). The tied note stays selected, so it can be extended again.
        private bool SetOneLength(ZyNote note, ulong chronons)
        {
            ulong total = chronons;
            ulong noteStart = note.AbsoluteStartTime;
            bool tiedOn = StreamPush.TryChainSpan(_measures!, note, out ulong chainStart, out _) && noteStart > chainStart;
            if (tiedOn) total = noteStart - chainStart + chronons;

            bool overrideRule = false;
            if (Mode == Services.Settings.LengthenMode.Overwrite
                && StreamPush.OverwriteLengthWouldLose(_measures!, note, total) is ZyNote lost)
            {
                if (!AskRule(OverwriteReason(lost), RowRuleChange.WriteOver)) return false;
                overrideRule = true;
            }
            var head = StreamPush.SetNoteLength(_measures!, note, total, Mode, null, overrideRule);
            if (head == null) return false;
            var standing = tiedOn ? TiedNoteAt(head, chainStart, noteStart) ?? head : head;
            if (!ReferenceEquals(standing, note))
            {
                int i = _selection.IndexOf(note);
                if (i >= 0) _selection[i] = standing;
                if (ReferenceEquals(_selected, note)) _selected = standing;
            }
            return true;
        }

        // The note of head's chain (starting at chainStart) that begins at noteStart, after an
        // edit wrote the chain out again.
        private ZyNote? TiedNoteAt(ZyNote head, ulong chainStart, ulong noteStart)
            => _measures!
                .SelectMany(m => m.GetChannelBar(head.Channel)?.Events ?? (IReadOnlyList<ChannelEvent>)Array.Empty<ChannelEvent>())
                .OfType<ZyNote>()
                .FirstOrDefault(n => n.AbsoluteStartTime == noteStart && n.MidiNoteNum == head.MidiNoteNum
                    && StreamPush.TryChainSpan(_measures!, n, out ulong start, out _) && start == chainStart);

        // The written length a length or dot key reads: a chain's first note, its whole
        // chain's; a tied note selected on its own, its own (D390 sixteenth amendment).
        private MetricLength? WrittenLengthOf(ZyNote note)
        {
            if (_measures == null) return null;
            if (!StreamPush.TryChainSpan(_measures, note, out ulong start, out ulong length) || length == 0
                || note.AbsoluteStartTime > start)
                return note.GetMetricLengthSynced();
            return ChrononTime.ToMetricLength(length);
        }

        // One edit over every selected note in stream order, as one undo step: the action
        // returns true for a note it changed. Nothing selected, or nothing changed, is false
        // and leaves no step. The selection is pruned of notes the edit took away, and the
        // staff redrawn.
        private bool GroupEdit(string what, Func<ZyNote, bool> action)
        {
            if (_previewing) return false;
            EndMoveRun();
            var targets = SelectedNotesInOrder();
            if (targets.Count == 0 || _measures == null) return false;
            _ruleAnswer = null;
            var edit = BeginEdit(what);
            bool any = false;
            foreach (var note in targets)
                if (note.OwningBar != null && action(note)) any = true;
            if (!any) { edit?.Abandon(); return false; }
            PruneSelection();
            Redraw();
            SelectedNoteChanged?.Invoke(this, EventArgs.Empty);
            edit?.Commit();
            return true;
        }

        /// <summary>
        /// Places a rest of the written length BEFORE the selected note, by <see cref="Mode"/>
        /// (D390 fifth amendment: "Fix that. It's counterintuitive" — the rest goes where
        /// an inserted note goes, overriding D388 second amendment's "after"). Under Push
        /// and Push All the selected note and everything after it move later; before the
        /// first note when nothing is selected. Under Overwrite nothing moves: the rest
        /// takes the START of the selected note and the note's remainder follows it at the
        /// same pitch — a quarter given an eighth rest becomes an eighth rest and an eighth
        /// (D390 third amendment, his words); a rest as long as the note or longer replaces
        /// it and is written on over what follows; with nothing selected it is written over
        /// the front of the material. The selection stands. False when there is nothing to
        /// place into. With <paramref name="artifact"/> an ARTIFACT is placed instead, the
        /// keypad's artifact keys (D390 twenty-third amendment).
        /// </summary>
        public bool PlaceRest(MetricLength length, bool artifact = false)
        {
            if (_previewing) return false;
            EndMoveRun();
            if (_measures == null || _measures.Count == 0 || length == null) return false;
            ulong chronons = length.GetDurationInChronons();
            // Before the FIRST selected note when a group is selected (session's reading).
            ulong at = 0;
            var firstSelected = SelectedNotesInOrder().FirstOrDefault();
            if (firstSelected != null && StreamPush.TryChainSpan(_measures, firstSelected, out ulong start, out _))
                at = start;
            else
            {
                var first = _measures.SelectMany(m => m.GetChannelBar(_channel)?.Events ?? (IReadOnlyList<ChannelEvent>)Array.Empty<ChannelEvent>())
                    .OfType<ZyNote>().OrderBy(n => n.AbsoluteStartTime).FirstOrDefault();
                if (first != null) at = first.AbsoluteStartTime;
            }
            bool overrideRule = false;
            if (Mode == Services.Settings.LengthenMode.Overwrite
                && StreamPush.OverwriteRestWouldLose(_measures, _channel, at, chronons) is ZyNote lost)
            {
                _ruleAnswer = null;
                if (!AskRule(OverwriteReason(lost), RowRuleChange.WriteOver)) return false;
                overrideRule = true;
            }
            var edit = BeginEdit(artifact ? "Place artifact" : "Place rest");
            if (StreamPush.PlaceRest(_measures, _channel, at, chronons, Mode, null, overrideRule, artifact) == null) { edit?.Abandon(); return false; }
            Redraw();
            edit?.Commit();
            return true;
        }

        /// <summary>
        /// Gives the selected rest or artifact the written length AS A REST (D390
        /// twenty-second amendment): a key of the Rests palette with a rest shape selected.
        /// An artifact so given becomes a rest, filled on purpose. By <see cref="Mode"/>: under
        /// Push and Push All what follows moves; under Overwrite nothing moves — shorter, an
        /// artifact takes the remainder; longer, what follows is written over, put to the rule
        /// box when that takes a pitch class's only note out of the row. The rest stays
        /// selected. False with no rest selected, or when nothing changed. With
        /// <paramref name="artifact"/> it is made an ARTIFACT of that length instead, an
        /// artifact key (D390 twenty-third amendment).
        /// </summary>
        public bool SetSelectedRestLength(MetricLength length, bool artifact = false)
        {
            if (_previewing) return false;
            EndMoveRun();
            if (_measures == null || length == null || SelectedRest is not ZyRest rest) return false;
            ulong chronons = length.GetDurationInChronons();
            _ruleAnswer = null;
            bool overrideRule = false;
            if (Mode == Services.Settings.LengthenMode.Overwrite
                && StreamPush.OverwriteLengthWouldLose(_measures, rest, chronons) is ZyNote lost)
            {
                if (!AskRule(OverwriteReason(lost), RowRuleChange.WriteOver)) return false;
                overrideRule = true;
            }
            bool wasArtifact = StreamPush.IsArtifact(rest);
            var edit = BeginEdit(artifact ? (wasArtifact ? "Change artifact length" : "Make rest an artifact")
                : wasArtifact ? "Fill artifact with rest" : "Change rest length");
            if (StreamPush.SetRestLength(_measures, rest, chronons, Mode, null, overrideRule, artifact) == null) { edit?.Abandon(); return false; }
            Redraw();
            SelectedNoteChanged?.Invoke(this, EventArgs.Empty);
            edit?.Commit();
            return true;
        }

        /// <summary>
        /// The keypad's dot keys with a rest or artifact selected (D390 twenty-fifth
        /// amendment, his report 2026-11-04: "neither notes nor rests nor artifacts respond to
        /// the dot buttons"): it keeps its written value and takes that many dots — or loses
        /// them when it already carries that many, as a note does (fourteenth amendment) —
        /// staying a rest or an artifact, by <see cref="Mode"/> as its length is set. False
        /// with no rest selected, or when nothing changed.
        /// </summary>
        public bool ToggleSelectedRestDots(int dots)
        {
            if (SelectedRest is not ZyRest rest) return false;
            var current = rest.WrittenValue ?? ChrononTime.ToMetricLength(rest.MetricChronons ?? 0UL);
            int next = current.Dots == dots ? 0 : dots;
            var length = new MetricLength(current.BaseNote, next, current.TupletDivisor, current.TupletNotes);
            return SetSelectedRestLength(length, artifact: StreamPush.IsArtifact(rest));
        }

        /// <summary>
        /// Turns the selected rest or artifact into a NOTE of the written length (D390
        /// twenty-fourth amendment: "The user should always have the right to do what they
        /// want with the music"), a key of the Notes palette with a rest shape selected. The
        /// note repeats the pitch of the note before it (after it, when none comes before);
        /// the length is set by <see cref="Mode"/> as a rest's is, under Overwrite the rule box
        /// asking before a pitch class's only note is written over. The new note is selected,
        /// so the arrow keys can move it at once. False with no rest selected, or when nothing
        /// changed.
        /// </summary>
        public bool SetSelectedRestToNote(MetricLength length)
        {
            if (_previewing) return false;
            EndMoveRun();
            if (_measures == null || length == null || SelectedRest is not ZyRest rest) return false;
            ulong chronons = length.GetDurationInChronons();
            _ruleAnswer = null;
            bool overrideRule = false;
            if (Mode == Services.Settings.LengthenMode.Overwrite
                && StreamPush.OverwriteLengthWouldLose(_measures, rest, chronons) is ZyNote lost)
            {
                if (!AskRule(OverwriteReason(lost), RowRuleChange.WriteOver)) return false;
                overrideRule = true;
            }
            var edit = BeginEdit(StreamPush.IsArtifact(rest) ? "Fill artifact with note" : "Turn rest into note");
            var note = StreamPush.RestToNote(_measures, rest, chronons, Mode, null, overrideRule);
            if (note == null) { edit?.Abandon(); return false; }
            _selectedRest = null;
            _selection.Clear();
            _selection.Add(note);
            _selected = note;
            Redraw();
            SelectionChanged();
            edit?.Commit();
            return true;
        }

        /// <summary>
        /// Deletes the selected rest or artifact (D390 twenty-second amendment) by
        /// <see cref="Mode"/>: under Push and Push All its time is removed and what follows
        /// closes up; under Overwrite a rest becomes an artifact — time nobody wrote — and an
        /// artifact stays as it is, which the Inspector log says. Nothing is selected
        /// afterwards. False with no rest selected, or when nothing changed.
        /// </summary>
        public bool DeleteSelectedRest()
        {
            if (_previewing) return false;
            EndMoveRun();
            if (_measures == null || SelectedRest is not ZyRest rest) return false;
            bool wasArtifact = StreamPush.IsArtifact(rest);
            var edit = BeginEdit(wasArtifact ? "Delete artifact" : "Delete rest");
            if (!StreamPush.DeleteRest(_measures, rest, Mode))
            {
                edit?.Abandon();
                TraceLogger.LogInspectorEvent("EngravedStaff", Mode == Services.Settings.LengthenMode.Overwrite
                    ? "Delete: under Overwrite an artifact is already time nobody wrote, so nothing was done."
                    : "Delete: the artifact fills out the last bar and has nothing after it to close up, so nothing was done.");
                return false;
            }
            _selectedRest = null;
            Redraw();
            SelectedNoteChanged?.Invoke(this, EventArgs.Empty);
            edit?.Commit();
            return true;
        }

        /// <summary>
        /// Decomposes the selected note — its whole tied chain — into as many notes of the
        /// written length as fit, of its pitch, with a note of the remainder when one is left
        /// (D390 tenth amendment). Its total length stands and nothing moves. The first piece
        /// is the selection afterwards. False with nothing selected or when the length is
        /// not shorter than the note, which the Inspector log says.
        /// </summary>
        public bool DecomposeSelected(MetricLength length)
        {
            if (_measures == null || length == null) return false;
            ulong unit = length.GetDurationInChronons();
            bool done = GroupEdit("Decompose note", note => StreamPush.Decompose(_measures, note, unit) != null);
            if (!done && SelectionCount > 0)
                TraceLogger.LogInspectorEvent("EngravedStaff",
                    $"Decompose: a {length.Description} is not shorter than the selected note, so nothing was done.");
            return done;
        }

        /// <summary>
        /// How a rule violation is put to the user (D390 eleventh amendment): given the
        /// reason, answers OVERRIDE (true: do the edit anyway) or FOLLOW (false), and with
        /// Override whether the box's checkbox allowed such changes for the rest of the span
        /// (seventeenth amendment). Null, the default, shows the house rule box over this
        /// control's window; a test host sets its own answer.
        /// </summary>
        public Func<string, Views.Dialogs.RuleBoxAnswer>? RuleViolationPrompt { get; set; }

        // Within one group edit the first violation asks and the answer holds for the rest
        // of that edit, so a box of twelve repeats asks once, not twelve times. Cleared at
        // each edit's start.
        private Views.Dialogs.RuleBoxAnswer? _ruleAnswer;

        private static string OverwriteReason(ZyNote lost)
            => $"Writing over {StaffPitchGeometry.MidiName(lost.MidiNoteNum)} whole would take it out of the row; only a note beside a repeat of its pitch class may go.";

        private static string DeleteReason(ZyNote note)
            => $"Deleting {StaffPitchGeometry.MidiName(note.MidiNoteNum)} would take it out of the row; only a note beside a repeat of its pitch class may go.";

        /// <summary>
        /// The kinds of change that go through without the rule box in the span being edited,
        /// each with its answer (D390 seventeenth and eighteenth amendments): set by the box's
        /// checkbox with Override Rule, or with Compensate Changed Notes for a move. Cleared by
        /// <see cref="EndRulePermissions"/> — the host calls it when the span is closed — and
        /// by <see cref="SetSource"/>, the staff given other bars. Never saved: "The span does
        /// not remember that setting after it has been closed."
        /// </summary>
        public RowRulePermissions RulePermissions { get; } = new();

        /// <summary>Clears every kind of change the checkbox allowed, with a line in the
        /// Inspector log naming them and saying <paramref name="why"/>; nothing when none was.</summary>
        public void EndRulePermissions(string why)
        {
            var kinds = RulePermissions.Kinds;
            if (!RulePermissions.Clear()) return;
            TraceLogger.LogInspectorEvent("EngravedStaff",
                $"Rule: {string.Join(", ", kinds.Select(KindName))} asked about again — {why}.");
        }

        private static string KindName(RowRuleChange kind) => kind switch
        {
            RowRuleChange.WriteOver => "writing over a row note",
            RowRuleChange.Delete => "deleting a row note",
            _ => "moving a row note",
        };

        // The rule box (D390 eleventh amendment): the reason, Follow Rule, Override Rule.
        // The Inspector log keeps the record either way. Every change that takes a note out
        // of the row is asked about (seventeenth amendment, retiring the fifteenth's lasting
        // approval of a note: "we should not allow cascading approvals of eliminating row
        // notes"), unless the box's checkbox allowed that KIND of change in the span being
        // edited (eighteenth amendment).
        private bool AskRule(string reason, RowRuleChange kind) => AskRuleFor(reason, kind, offerCompensation: false).Override;

        // The same, for an arrow key's move: the box offers Compensate Changed Notes too (D388
        // ninth amendment), and the checkbox remembers that answer for moves (D390 eighteenth).
        private Views.Dialogs.RuleBoxAnswer AskRuleFor(string reason, RowRuleChange kind, bool offerCompensation)
        {
            if (RulePermissions.Allows(kind))
            {
                bool compensate = offerCompensation && RulePermissions.Compensates(kind);
                TraceLogger.LogInspectorEvent("EngravedStaff",
                    $"Rule: {reason} {(compensate ? "Compensated" : "Overridden")} without asking — {KindName(kind)} allowed in this span until it is closed.");
                return compensate ? Views.Dialogs.RuleBoxAnswer.CompensateChangedNotes : true;
            }
            if (_ruleAnswer is Views.Dialogs.RuleBoxAnswer held)
            {
                TraceLogger.LogInspectorEvent("EngravedStaff", $"Rule: {reason} "
                    + (held.Compensate ? "Compensated" : held.Override ? "Overridden" : "Followed") + ", as for the group.");
                return held;
            }
            var answer = RuleViolationPrompt != null
                ? RuleViolationPrompt(reason)
                : Views.Dialogs.RuleViolationDialog.Show(Window.GetWindow(this), reason, offerCompensation);
            if (!offerCompensation && answer.Compensate) answer = new Views.Dialogs.RuleBoxAnswer(true, answer.AllowInSpan);
            _ruleAnswer = answer;
            if (answer.Override && answer.AllowInSpan) RulePermissions.Allow(kind, answer.Compensate);
            TraceLogger.LogInspectorEvent("EngravedStaff", $"Rule: {reason} "
                + (!answer.Override ? "Followed."
                    : answer.Compensate ? "Compensated: the note holding the new pitch class takes the one left"
                    : "Overridden")
                + (answer.Override && answer.AllowInSpan ? $", and {KindName(kind)} allowed so in this span until it is closed." : answer.Override ? "." : ""));
            return answer;
        }

        /// <summary>
        /// Inserts a note of the written length at the selected note's pitch directly before
        /// it (D390 fourth and fifth amendments), by <see cref="Mode"/>: under Push and Push
        /// All the selected note and everything after it move later by the length; under
        /// Overwrite the new note is written over the front of what stands there. The
        /// selection stays on the note it was on, which now follows the new one, so another
        /// press inserts another before it. With a GROUP selected, one note goes in before
        /// each selected note, in one undo step (session's reading). False with nothing
        /// selected.
        /// </summary>
        public bool InsertNote(MetricLength length)
        {
            if (_measures == null || length == null) return false;
            ulong chronons = length.GetDurationInChronons();
            return GroupEdit("Insert note", note =>
            {
                bool overrideRule = false;
                if (Mode == Services.Settings.LengthenMode.Overwrite
                    && StreamPush.OverwriteInsertWouldLose(_measures, note, chronons) is ZyNote lost)
                {
                    if (!AskRule(OverwriteReason(lost), RowRuleChange.WriteOver)) return false;
                    overrideRule = true;
                }
                return StreamPush.InsertNote(_measures, note, chronons, Mode, null, overrideRule) != null;
            });
        }

        /// <summary>
        /// Deletes the selected note — its whole tied chain — by <see cref="Mode"/> (D390
        /// fifth amendment: Delete follows the lane's list): under Push and Push All what
        /// follows closes up on this staff or on every staff; under Overwrite a rest of its
        /// length stands in its place. Nothing is selected afterwards. REFUSED, with a line
        /// in the Inspector log, for a pitch class's only note — only a sequential
        /// repercussion may go, so the row never loses a pitch (D390 eighth amendment).
        /// With a GROUP selected each note goes in turn, the refused ones staying selected,
        /// in one undo step. False with nothing selected or when every note was refused.
        /// </summary>
        public bool DeleteSelected()
        {
            if (_measures == null) return false;
            return GroupEdit("Delete note", note =>
            {
                bool overrideRule = false;
                if (!StreamPush.IsRepercussion(_measures, note))
                {
                    if (!AskRule(DeleteReason(note), RowRuleChange.Delete)) return false;
                    overrideRule = true;
                }
                return StreamPush.DeleteNote(_measures, note, Mode, null, overrideRule);
            });
        }

        // One undo step per stream edit (D390), over every channel the stream may move and
        // over the bars themselves, which the stream adds and drops.
        private StreamUndoableEdit? BeginEdit(string what)
        {
            if (_measures == null || _measures.Count == 0) return null;
            var channels = StreamPush.ChannelsOf(_measures);
            if (!channels.Contains(_channel)) channels.Add(_channel);
            return StreamUndoableEdit.Begin(what, EditDocument ?? _measures, _measures, channels, AfterUndoRestore, UndoHistory);
        }

        // A restore puts fresh objects in the bars, so the selected note no longer stands
        // for anything drawn: the selection is dropped, as the piano roll drops its own.
        private void AfterUndoRestore()
        {
            bool had = _selection.Count > 0 || _selectedRest != null;
            _selection.Clear();
            _selected = null;
            _selectedRest = null;
            EndMoveRun();
            Redraw();
            if (had) SelectedNoteChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
