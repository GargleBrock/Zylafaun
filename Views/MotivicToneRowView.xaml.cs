using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Zylafaun.Models;
using Zylafaun.Models.Resources;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Settings;

namespace Zylafaun.Views;

/// <summary>
/// Motivic Row Studio — a TAB of the main window, beside Sketch and Piano Roll
/// (his ruling 2026-08-07, D113 and its first amendment the same day). It was
/// the 12 Tone Studio's "Tone row atonality" tab from 2026-08-02, then briefly
/// a separate resizable window, which he corrected: "I want to be able to
/// appear as a tab in the main window, the same as where the Sketch, and the
/// Piano Roll are."
///
/// NAMED by his order 2026-08-08 (D114), when the Chromatic Atonality menu gave
/// the three kinds their names: Free Chromaticism, Serial Tone Row and Motivic
/// Tone Row. This surface is the MOTIVIC one — the row read through its named
/// spans, which the lower staff writes out one after another. It was called
/// "Tone Row Atonality" until then.
///
/// The SURFACE was renamed the MOTIVIC ROW STUDIO on 2026-08-16 (the D114 first
/// amendment); the MENU ENTRY keeps the kind's name, the way Musica Semina
/// &gt; Rows opens the 12 Tone Row Studio. D261 (2026-08-28) renamed the menu:
/// Asset Creation &gt; Atonalities &gt; Motivic Row Composition brings this tab
/// forward; its sibling 12-Tone Serial Composition is greyed with no surface,
/// and the third D114 kind, Free Chromaticism, lost its menu item. D424
/// (2026-11-01) deleted Atonalities: the tab is opened from Amanuenses &gt;
/// 12-Tone Motivic Row Studio.
///
/// What it shows: a saved tone row on two staves standing SIDE BY SIDE across
/// the top (his order 2026-08-08, D120) — the left staff the row as
/// quarter notes with its point markers, the lower the row's named spans in
/// score. The Row drop list names every saved tone row — the loaded
/// composition's own and the system assets' (Musica Semina &gt; Rows) —
/// and REFRESHES when the tab is shown, when the system store changes, and
/// when the 12 Tone Row Studio's Save writes a row. Nothing pushes rows in:
/// Save writes to the assets and this surface reads them back (D113).
///
/// The Load/Edit button in the control lane (D129, 2026-08-10) carries the
/// shown row into the 12 Tone Row Studio, opening it when it is not open;
/// editing and every marker operation live there. It reads "Load" and is
/// inert until a row is on the staves, then reads "Edit" and is clickable.
/// </summary>
public partial class MotivicToneRowView : UserControl, Help.HelpCard.IHelpCardHost, Controls.IKeypadHost
{
    public MotivicToneRowView()
    {
        InitializeComponent();

        // The tab's one undo history (D423 and its second amendment): the lane's steps
        // and the rhythm staff's edits, in the order they are made, apart from the
        // application's shared history.
        _laneHistory = new MotivicRowLaneHistory(_tabHistory, ApplyLaneState);
        RhythmStaff.UndoHistory = _tabHistory;

        // The ⊝ button's remembered state (his order 2026-08-17, following
        // D123's per-dialog rule): this tab is its own help-card context, keyed
        // by its type name exactly as a DialogLite is, so it opens the way it
        // was last left.
        HelpCardsHidden = HelpCardVisibility.IsHiddenFor(HelpCardSettingKey);
        ApplyHelpCardsButtonState();

        // The rhythm staff and its keypad (slice 3 of the ROW STUDIO build order,
        // 2026-10-22): the row keypad's palettes on this tab's pad, the tab a keypad
        // host under D175 and D392, the staff's readout and keys.
        _rowKeypad = new Controls.RowKeypad(RhythmStaff, RowPad);
        Controls.KeypadCoordinator.Register(this);
        RhythmStaff.RedrawCompleted += (_, __) => UpdateRhythmReadout();
        RhythmStaff.SelectedNoteChanged += (_, __) => UpdateRhythmReadout();
        RhythmStaff.PreviewKeyDown += RhythmStaff_PreviewKeyDown;

        // The tab's undo and redo (D423) and the Delete key on a selected motif (D406
        // eighth and ninth amendments). The lane takes the keyboard when it is pressed,
        // so those keys reach the tab after any press in the lane; the rhythm staff takes
        // it when it is clicked, as before.
        PreviewKeyDown += RowStudio_PreviewKeyDown;
        SpanSequence.Focusable = true;
        SpanSequence.FocusVisualStyle = null;
        KeyboardNavigation.SetIsTabStop(SpanSequence, false);
        SpanSequence.PreviewMouseDown += (_, __) =>
        {
            if (!SpanSequence.IsKeyboardFocusWithin) SpanSequence.Focus();
        };

        // SelectedItemChanged rather than SelectionChanged: only the USER's
        // pick loads a row, so the refresh's programmatic restore of the
        // selection cannot re-enter the load (the refresh reloads explicitly).
        AtonalityRowNameList.SelectedItemChanged += (_, __) =>
            LoadRowOntoStaves(AtonalityRowNameList.SelectedItem as string);

        ToneRowAssetManager.Instance.AssetsChanged += OnSystemStoreChanged;
        Unloaded += (_, __) =>
            ToneRowAssetManager.Instance.AssetsChanged -= OnSystemStoreChanged;

        // The row staff's lane buttons (D128 second amendment, 2026-08-10):
        // when a transformation is showing, the spans staff below shows that
        // SAME transformed row's contents under its spans — his order, "the
        // contents but not the actual note counts of each span change to fit
        // the changed row." When no transformation is active, it reverts to
        // the plain loaded row.
        AtonalityRowStaff.TransformationChanged += (_, __) =>
            AtonalitySpanStaff.SeriesPitches = AtonalityRowStaff.TransformedSeriesPitches ?? _currentPitches;

        // Click to hear (his order 2026-08-10, D132). Either staff in the row
        // control plays the row written on it; a span in the spans control
        // plays that span's own notes. The sounding note highlights as it
        // plays (his order 2026-08-11) — which staff/span is set once, here,
        // for the whole audition; PlayPitches drives the per-note index.
        AtonalityRowStaff.StaffClicked += (_, args) =>
        {
            AtonalityRowStaff.IsPlayingTransformedStaff = args.IsTransformedStaff;
            PlayPitches(args.Pitches,
                index => AtonalityRowStaff.PlayingOrderIndex = index,
                () => AtonalityRowStaff.PlayingOrderIndex = -1);
        };
        AtonalitySpanStaff.SpanClicked += (_, args) =>
        {
            AtonalitySpanStaff.PlayingSpan = args.Span;
            PlayPitches(args.Pitches,
                index => AtonalitySpanStaff.PlayingIndexInSpan = index,
                () =>
                {
                    AtonalitySpanStaff.PlayingSpan = null;
                    AtonalitySpanStaff.PlayingIndexInSpan = -1;
                });
        };

        // A motif or a row released over the SELECTED span goes into it, where
        // it was let go among the motifs it holds (D406, 2026-10-25; before it a
        // drop anywhere on the strip joined the sequence being built, D154). Both
        // displays report their release and change nothing themselves; this
        // decides whether the pointer landed on the selected span.
        AtonalitySpanStaff.SpanDropped += (_, args) =>
        {
            if (IsOverSelectedSpan(args.ScreenPoint)) AddMotifToSelectedSpan(args);
            else if (IsOverLane(args.ScreenPoint)) LogDropMissedSelectedSpan();
        };
        AtonalityRowStaff.RowDropped += (_, args) =>
        {
            if (IsOverSelectedSpan(args.ScreenPoint)) AddRowToSelectedSpan(args);
            else if (IsOverLane(args.ScreenPoint)) LogDropMissedSelectedSpan();
        };

        // The dragging crosshair turns GREEN over a place that takes the drop
        // and is red everywhere else (D155) — since D406 that place is the
        // selected span, which opens as the drag reaches it and shows where the
        // drop will land. The same test decides the colour and the drop, so the
        // two cannot disagree. The drag's end closes a span it opened.
        AtonalitySpanStaff.DropTargetTest = OnDragOverLane;
        AtonalityRowStaff.DropTargetTest = OnDragOverLane;
        AtonalitySpanStaff.DragEnded += (_, __) => OnDragEnded();
        AtonalityRowStaff.DragEnded += (_, __) => OnDragEnded();

        // A span's reading order clicked on the staff reaches the span
        // sequence through the SELECTED span button alone, and only when that
        // button holds a copy of the very span whose arrows were clicked (D156).
        AtonalitySpanStaff.SpanReadingOrderChanged += OnSpanReadingOrderChanged;

        BuildCompositionSetButtons();

        // A last write when the tab leaves the screen catches state whose only
        // change since the previous write was the row display's switches — the
        // one input with no mutation site of its own (persisting per render
        // would write the file continuously).
        Unloaded += (_, __) => PersistWorkingDivision();

        Unloaded += (_, __) => StopAudition();
    }

    // The span sequence's button sizes (D154). MEDIUM is the row display's own
    // button column (D128), 21px; the strip is that plus the 4 he asked for,
    // and a dropped row's button is four times a medium button's length.
    private const double MediumButtonSize = 21.0;
    private const double DroppedRowButtonWidth = MediumButtonSize * 4;
    private const double DroppedButtonGap = 4.0;

    /// <summary>
    /// True when a screen point lies inside the spans lane. The drag is a manual
    /// one — mouse capture and a floating ghost, not WPF's own drag and drop — so
    /// the release arrives as a screen point and the hit test is done here rather
    /// than by a drop handler on the lane.
    /// </summary>
    private bool IsOverLane(Point screenPoint)
        => LocalPoint(SpanSequence, screenPoint) is Point local
           && local.X >= 0 && local.X <= SpanSequence.ActualWidth
           && local.Y >= 0 && local.Y <= SpanSequence.ActualHeight;

    /// <summary>A screen point in <paramref name="element"/>'s own coordinates, or
    /// null while the element is not on screen.</summary>
    private static Point? LocalPoint(FrameworkElement element, Point screenPoint)
    {
        if (!element.IsVisible || element.ActualWidth <= 0
            || PresentationSource.FromVisual(element) is not PresentationSource source) return null;
        return element.PointFromScreen(source.CompositionTarget.TransformToDevice.Transform(screenPoint));
    }

    /// <summary>
    /// True when a screen point lies over the SELECTED span — its button, or, while
    /// it stands open, the motifs shown after it — and that span takes drops: it is
    /// not complete, and the motifs it holds belong to the spans staff as it now
    /// stands (D406; one composition per span, D406 sixth amendment).
    /// </summary>
    private bool IsOverSelectedSpan(Point screenPoint)
    {
        if (_selectedSpan is not SpanSequenceRecord span || !TakesDrops(span)) return false;
        if (!IsOverLane(screenPoint) || span.Head is not Button head) return false;
        if (LocalPoint(SpanSequenceItems, screenPoint) is not Point local) return false;

        var (left, right) = SpanExtent(span, head);
        return local.X >= left && local.X <= right;
    }

    /// <summary>The left and right edges, in the lane's item coordinates, of a span's
    /// button and — while it stands open — everything up to its closing brace.</summary>
    private (double Left, double Right) SpanExtent(SpanSequenceRecord span, Button head)
    {
        double left = head.TranslatePoint(new Point(0, 0), SpanSequenceItems).X;
        FrameworkElement last = span.IsOpen && span.CloseBrace != null ? span.CloseBrace : head;
        double right = last.TranslatePoint(new Point(last.ActualWidth, 0), SpanSequenceItems).X
            + DroppedButtonGap;
        return (left, right);
    }

    /// <summary>True when the span takes a dropped motif or row at all: it is not
    /// complete, and the spans staff shows the composition it was defined under — a span
    /// holds the motifs of one composition only (his orders 2026-10-31, D406 sixth and
    /// seventh amendments; the sixth took back the first amendment's dropping onto a gray
    /// motif to replace it).</summary>
    private bool TakesDrops(SpanSequenceRecord span)
        => MotivicSpanRules.TakesDrops(span.IsClosed, span.Composition, AtonalitySpanStaff.DrawnSpans);

    /// <summary>
    /// True for a GRAY motif: a copy whose motif is not among the spans now drawn on the
    /// spans staff — placed against another 12 Tone Composition Set, or another row — so
    /// its colour cannot be found and it counts toward nothing (D406 first amendment).
    /// A span holding one takes no drops (D406 sixth amendment). Since the span carries
    /// its composition (D406 seventh amendment) every motif in it stands gray while the
    /// staff shows anything but that composition — a motif shared with the set now shown
    /// included — MY construction, flagged: the colours then say which spans take drops.
    /// </summary>
    private bool IsGrayMotif(Button button)
        => button.Tag is SpanSequenceEntry entry
           && (SequenceOf(button)?.Composition is _12ToneCompositionSet set
               ? !MotivicSpanRules.ShowsComposition(AtonalitySpanStaff.DrawnSpans, set)
               : !AtonalitySpanStaff.DrawnSpans.Contains(entry.Copy.Span));

    /// <summary>The span the current drag opened, to be closed again if the drag
    /// ends without dropping into it; null when the drag opened none.</summary>
    private SpanSequenceRecord? _dragOpenedSpan;

    /// <summary>The thin bar standing among an open span's motifs while a drag is
    /// over it, marking where the dragged motif will go.</summary>
    private Border? _insertionBar;

    /// <summary>Where among the selected span's motifs a drop now would go.</summary>
    private int _insertionIndex;

    /// <summary>
    /// The drag's per-move test (D155's crosshair, D406's opening): over the selected
    /// span, the span OPENS — "if the user drags a motif into it, it opens up and
    /// displays the other motifs that have been previously added, if any" — and the
    /// insertion bar follows the pointer among them, "free to place the one he's
    /// dragging anywhere within the motifs within the span". Off it, a span this drag
    /// opened closes again. Returns whether a release here would be taken.
    /// </summary>
    private bool OnDragOverLane(Point screenPoint)
    {
        // Over a closed span the extent is its button alone, so the span opens only
        // when the pointer reaches the button — not anywhere else in the lane.
        if (_selectedSpan is SpanSequenceRecord span && IsOverSelectedSpan(screenPoint))
        {
            if (!span.IsOpen)
            {
                OpenSpan(span);
                _dragOpenedSpan = span;
            }
            PlaceInsertionBar(span, screenPoint);
            return true;
        }

        RemoveInsertionBar();
        if (_dragOpenedSpan is SpanSequenceRecord opened)
        {
            CloseSpan(opened);
            _dragOpenedSpan = null;
        }
        return false;
    }

    /// <summary>Puts the insertion bar before the first motif whose centre lies right
    /// of the pointer, or after the last.</summary>
    private void PlaceInsertionBar(SpanSequenceRecord span, Point screenPoint)
    {
        if (LocalPoint(SpanSequenceItems, screenPoint) is not Point local) return;

        var centers = span.Buttons
            .Select(b => b.TranslatePoint(new Point(b.ActualWidth / 2.0, 0), SpanSequenceItems).X)
            .ToList();
        int index = MotivicSpanRules.InsertionIndex(centers, local.X);

        _insertionBar ??= new Border
        {
            Width = 2,
            Height = MediumButtonSize,
            Margin = new Thickness(0, 0, DroppedButtonGap, 0),
            Background = (System.Windows.Media.Brush)FindResource("ZySplitBorderHighlight"),
        };

        // The motifs right of the bar stand one bar-width further right while it is
        // shown, which holds it where it is until the pointer has clearly passed a
        // centre — it does not flicker at the boundary.
        var items = SpanSequenceItems.Items;
        int current = items.IndexOf(_insertionBar);
        if (current >= 0 && _insertionIndex == index) return;

        if (current >= 0) items.RemoveAt(current);
        items.Insert(FirstMotifSlot(span) + index, _insertionBar);
        _insertionIndex = index;
        SpanSequenceItems.UpdateLayout();
    }

    private void RemoveInsertionBar()
    {
        if (_insertionBar != null) SpanSequenceItems.Items.Remove(_insertionBar);
    }

    /// <summary>The drag ended, dropped or not: the insertion bar goes, and a span the
    /// drag opened and did not drop into closes again.</summary>
    private void OnDragEnded()
    {
        RemoveInsertionBar();
        if (_dragOpenedSpan is SpanSequenceRecord opened) CloseSpan(opened);
        _dragOpenedSpan = null;
    }

    private void LogDropMissedSelectedSpan()
    {
        string message;
        if (_selectedSpan is not SpanSequenceRecord span)
            message = "Spans lane: nothing placed — no span is selected. New Span defines one, a click selects one.";
        else if (span.IsClosed)
            message = $"Spans lane: nothing placed — {DisplayName(span)} is complete.";
        else if (!TakesDrops(span))
        {
            // A span holds the motifs of one composition only (D406 sixth and seventh
            // amendments): the one it carries, which the staff does not show now.
            message = span.Composition is _12ToneCompositionSet own
                ? $"Spans lane: nothing placed — {DisplayName(span)} takes the motifs of {own.Label} only, "
                    + $"and the spans staff does not show them now. Press {own.Label} to go on filling it."
                : $"Spans lane: nothing placed — {DisplayName(span)} carries no 12 Tone Composition Set. "
                    + "Press one: a set holding all its motifs is taken as it stands, any other clears it and starts it over.";
        }
        else
            message = $"Spans lane: nothing placed — let go over the selected span, {DisplayName(span)}.";
        TraceLogger.LogInspectorEvent("TwelveToneRow", message);
    }

    /// <summary>Shows a span's motifs in the lane, right after its button, between
    /// an opening and a closing brace (D406 third amendment).</summary>
    private void OpenSpan(SpanSequenceRecord span)
    {
        if (span.IsOpen || span.Head is not Button head) return;
        var items = SpanSequenceItems.Items;
        int at = items.IndexOf(head) + 1;
        span.OpenBrace ??= CreateSpanBrace(opening: true);
        span.CloseBrace ??= CreateSpanBrace(opening: false);
        items.Insert(at++, span.OpenBrace);
        foreach (var button in span.Buttons) items.Insert(at++, button);
        items.Insert(at, span.CloseBrace);
        span.IsOpen = true;
        SpanSequenceItems.UpdateLayout();
    }

    /// <summary>Takes a span's motifs and its braces out of the lane again, leaving
    /// its button.</summary>
    private void CloseSpan(SpanSequenceRecord span)
    {
        if (!span.IsOpen) return;
        foreach (var button in span.Buttons)
        {
            if (ReferenceEquals(_selectedSpanButton, button))
            {
                _selectedSpanButton = null;
                RefreshSpanButton(button);
            }
            SpanSequenceItems.Items.Remove(button);
        }
        if (span.OpenBrace != null) SpanSequenceItems.Items.Remove(span.OpenBrace);
        if (span.CloseBrace != null) SpanSequenceItems.Items.Remove(span.CloseBrace);
        if (ReferenceEquals(_dragOpenedSpan, span)) RemoveInsertionBar();
        span.IsOpen = false;
        SpanSequenceItems.UpdateLayout();
    }

    /// <summary>The lane index where an open span's first motif stands: after its
    /// button and its opening brace.</summary>
    private int FirstMotifSlot(SpanSequenceRecord span)
        => SpanSequenceItems.Items.IndexOf(span.Head) + (span.IsOpen ? 2 : 1);

    /// <summary>
    /// One of the two braces enclosing an open span's motifs (his order 2026-10-30,
    /// D406 third amendment: "inserting a brace right after the span name and at the
    /// very end, so it's clear where things can and cannot be dropped and where the
    /// beginning and end of spans are"). Drawn, not typed, so it stands exactly as
    /// tall as the motif buttons; in the house highlight teal (his order the same day,
    /// D406 fourth amendment). The closing brace keeps a double gap before the next
    /// span's button.
    /// </summary>
    private FrameworkElement CreateSpanBrace(bool opening)
    {
        const string open = "M 7,0.75 C 4.25,0.75 3.5,1.75 3.5,4.25 L 3.5,8 C 3.5,9.75 2.5,10.5 0.75,10.5 "
                          + "C 2.5,10.5 3.5,11.25 3.5,13 L 3.5,16.75 C 3.5,19.25 4.25,20.25 7,20.25";
        const string close = "M 1,0.75 C 3.75,0.75 4.5,1.75 4.5,4.25 L 4.5,8 C 4.5,9.75 5.5,10.5 7.25,10.5 "
                           + "C 5.5,10.5 4.5,11.25 4.5,13 L 4.5,16.75 C 4.5,19.25 3.75,20.25 1,20.25";
        return new System.Windows.Shapes.Path
        {
            Data = System.Windows.Media.Geometry.Parse(opening ? open : close),
            Stroke = (System.Windows.Media.Brush)FindResource("ZySplitBorderHighlight"),
            StrokeThickness = 1.5,
            Width = 8,
            Height = MediumButtonSize,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, opening ? DroppedButtonGap : DroppedButtonGap * 2, 0),
            IsHitTestVisible = false,
        };
    }

    /// <summary>
    /// A motif dropped on the selected span becomes an UNLABELED MEDIUM-SIZED
    /// BUTTON IN ITS OWN COLOR (D154) — the colour it is drawn in on the spans
    /// staff — standing where it was let go among the span's motifs (D406).
    ///
    /// The motif itself is untouched: it stays on the spans staff, and dropping
    /// the same one twice puts two copies in the span. Nothing here is saved
    /// with the row.
    /// </summary>
    private void AddMotifToSelectedSpan(Zylafaun.Views.Controls.SpanDroppedEventArgs args)
    {
        if (_selectedSpan is not SpanSequenceRecord span) return;

        // THE FLOOR (D181 second amendment), counted in this span against its own
        // repetitions (D406). A motif may stand as many times as the span has
        // repetitions and no more: another would put its pitch classes in the span
        // more often than the rest. Refused with a log line — the drop does not take.
        var placements = PlacementsOf(span);
        placements.TryGetValue(args.Span, out int placedBefore);
        if (!MotivicSpanRules.CanPlace(placements, args.Span, span.Repetitions))
        {
            TraceLogger.LogInspectorEvent("TwelveToneRow",
                $"Spans lane: motif \"{args.Span.TextId}\" NOT placed in {DisplayName(span)} — it already "
                + $"stands {placedBefore} time(s) and the span holds {span.Repetitions} repetition(s), so "
                + "another would put its pitch classes in the span more often than the rest.");
            return;
        }

        // The copy is frozen here, from the state the staff was in at the drag
        // (D156). The ROW transformation is read off the row display, which
        // owns those two switches; the motif's own flow comes with the drop.
        var copy = DroppedSpanCopy.FromDraggedSpan(
            args.Span, args.Pitches, args.IsReversed,
            AtonalityRowStaff.IsRowReversed, AtonalityRowStaff.IsRowInverted);

        int at = InsertIntoSpan(span, CreateSpanButton(copy, args.Color));
        RefreshSpanFieldNumbers();

        TraceLogger.LogInspectorEvent("TwelveToneRow",
            $"Spans lane: motif \"{args.Span.TextId}\" placed in {DisplayName(span)} at position {at + 1} "
            + $"of {span.Buttons.Count} — {copy.Pitches.Length} note(s), row {copy.RowTransformArrows}, "
            + $"flow {copy.FlowArrow}; it now stands {placedBefore + 1} time(s), so its number reads "
            + $"{-(placedBefore + 1)}.");

        CloseSpanIfComplete(span);
        PersistWorkingDivision($"motif \"{args.Span.TextId}\" placed in {DisplayName(span)}");
    }

    /// <summary>
    /// Puts a dropped motif or row into the span where the insertion bar stands —
    /// at the end when the bar was never shown — and keeps the span open, so the
    /// placed motif is seen among the others. Returns its position in the span.
    /// </summary>
    private int InsertIntoSpan(SpanSequenceRecord span, Button button)
    {
        bool barShown = _insertionBar != null && SpanSequenceItems.Items.Contains(_insertionBar);
        int at = barShown ? Math.Clamp(_insertionIndex, 0, span.Buttons.Count) : span.Buttons.Count;
        RemoveInsertionBar();

        // Open first, then insert: the lane shows the span's motifs right after its
        // button, so the new one's lane index follows from its place in the span.
        OpenSpan(span);
        span.Buttons.Insert(at, button);
        SpanSequenceItems.Items.Insert(FirstMotifSlot(span) + at, button);
        RefreshSequenceParts(span);
        RefreshSpanHead(span);

        // Dropped into, the span stays open after the drag.
        if (ReferenceEquals(_dragOpenedSpan, span)) _dragOpenedSpan = null;
        return at;
    }

    /// <summary>The span markers of the motif copies a span holds, in its order —
    /// a dropped row is not a motif and is not among them.</summary>
    private static IEnumerable<RowMarker> MotifMarkersOf(SpanSequenceRecord span)
        => span.Buttons.Select(b => (b.Tag as SpanSequenceEntry)?.Copy.Span).OfType<RowMarker>();

    /// <summary>How many whole rows a span holds.</summary>
    private static int RowCountOf(SpanSequenceRecord span)
        => span.Buttons.Count(b => b.Tag is DroppedRowEntry);

    /// <summary>The motifs a dropped row counts toward in a span: those of the composition
    /// it carries, or, for a span saved before spans carried one, the spans staff's.</summary>
    private IReadOnlyList<RowMarker> CompositionMotifsOf(SpanSequenceRecord span)
        => span.Composition is _12ToneCompositionSet set ? set.Spans() : AtonalitySpanStaff.DrawnSpans;

    /// <summary>How many times each motif stands in a span, a dropped row counting once
    /// for every motif of its composition (D406 twelfth amendment).</summary>
    private Dictionary<RowMarker, int> PlacementsOf(SpanSequenceRecord span)
        => MotivicSpanRules.Placements(MotifMarkersOf(span), RowCountOf(span), CompositionMotifsOf(span));

    /// <summary>
    /// One span button, ready for the strip: face, help card and gestures. The
    /// press is handled by hand rather than through the Button's own Click,
    /// because a press has three meanings the stock Click cannot separate: a
    /// plain click selects (D156), a sideways click-drag moves the span within
    /// its sequence (D192), and a right-click opens the sequence menu (D193).
    /// Shared by the drop path and the D197 restore.
    /// </summary>
    private Button CreateSpanButton(DroppedSpanCopy copy, System.Windows.Media.Brush spanBrush)
    {
        var button = new Button
        {
            Style = (Style)FindResource("OneShotIconButton"),
            Width = SpanButtonWidth,
            Height = MediumButtonSize,
            Margin = new Thickness(0, 0, DroppedButtonGap, 0),
            Background = spanBrush,
            Tag = new SpanSequenceEntry(copy, spanBrush),
            // A selected motif takes the keyboard so the Delete key reaches it (D406
            // eighth amendment); it draws no focus rectangle and is no tab stop.
            Focusable = true,
            FocusVisualStyle = null,
        };
        KeyboardNavigation.SetIsTabStop(button, false);

        button.Content = BuildSpanButtonGlyphs(copy);
        button.PreviewMouseLeftButtonDown += SpanButton_PreviewMouseLeftButtonDown;
        button.PreviewMouseMove += SpanButton_PreviewMouseMove;
        button.PreviewMouseLeftButtonUp += SpanButton_PreviewMouseLeftButtonUp;
        button.MouseRightButtonUp += SpanButton_MouseRightButtonUp;
        RefreshSpanButton(button);
        return button;
    }

    /// <summary>
    /// Closes a span when every motif on the spans staff stands in it its full
    /// number of repetitions (his order 2026-08-16, D181: "that is the flag that
    /// the RowRepetition Sequence is complete... A complete sequence becomes a
    /// fixed indivisible sequence of spans"; counted per span since D406). The
    /// span stays where it stands in the lane — there is no second lane to move
    /// to any more, and no naming box: the span was named, or not, when defined.
    ///
    /// NOT BUILT: the transformations a complete span may undergo as a whole —
    /// retrograde, inversion and transposition of all its motifs at once.
    /// </summary>
    private void CloseSpanIfComplete(SpanSequenceRecord span)
    {
        // A span holding a gray motif cannot complete: its notes belong to motifs no longer
        // on the staff, so the counts would not be the whole of it (D406 first amendment).
        // A dropped row counts once for every motif (D406 twelfth amendment).
        var drawn = AtonalitySpanStaff.DrawnSpans;
        if (!MotivicSpanRules.IsSpanComplete(drawn, MotifMarkersOf(span), RowCountOf(span), span.Repetitions)) return;

        span.IsClosed = true;
        RefreshSequenceParts(span);
        RefreshSpanHead(span);

        // The composition stood selected until its span was complete, and is now
        // "extinguished" (D406 seventh and eighth amendments): no 12 Tone Composition
        // Set button stands selected, though the span itself stays selected in the lane.
        HoldCompositionFor(null);

        TraceLogger.LogInspectorEvent("TwelveToneRow",
            $"Spans lane: {DisplayName(span)} COMPLETE — {drawn.Count} motif(s) each standing "
            + $"{span.Repetitions} time(s), {span.Buttons.Count} part(s). It takes no more drops, "
            + "and no 12 Tone Composition Set stands selected.");
    }

    private bool IsNameTagTaken(string tag, SpanSequenceRecord? except)
        => _spanSequences.Any(s => !ReferenceEquals(s, except)
            && string.Equals(s.Name, tag, StringComparison.OrdinalIgnoreCase));

    /// <summary>A span as the log and the rhythm staff's readout name it: "S" and its
    /// lane position, then its name tag when it has one.</summary>
    private string DisplayName(SpanSequenceRecord span)
        => string.IsNullOrWhiteSpace(span.Name) ? HeadLabel(span) : $"{HeadLabel(span)} \"{span.Name}\"";

    /// <summary>The span button's label (D406): "S " and its position in the lane, which
    /// changes as the span moves, then its identification letter, which does not (D406
    /// fifth amendment) — "S 3 · B".</summary>
    private string HeadLabel(SpanSequenceRecord span)
        => string.IsNullOrEmpty(span.Letter)
            ? $"S {_spanSequences.IndexOf(span) + 1}"
            : $"S {_spanSequences.IndexOf(span) + 1} · {span.Letter}";

    /// <summary>The ordinal of the identification letter the next new span takes
    /// (D406 fifth amendment): never one a span has had since the last Clear.</summary>
    private int _nextSpanLetter;

    private string TakeNextSpanLetter() => MotivicSpanRules.LetterFor(_nextSpanLetter++);

    /// <summary>
    /// New Span (D406): the box asks the repetitions and an optional name tag; the
    /// span is added at the right end of the lane and stands SELECTED — "that button
    /// is in a selected state when created". Refused while no 12 Tone Composition Set
    /// stands selected (D406 seventh amendment): "The composition must be selected before
    /// the span is created", with a box saying so (tenth amendment). The span carries the
    /// selected set and takes its motifs only. Spans still unfinished do not stop it since
    /// the eleventh amendment (2026-11-04); from 2026-10-31 (sixth) until then they did.
    /// </summary>
    private void NewSpanButton_Click(object sender, RoutedEventArgs e)
    {
        // D406 eleventh amendment (his order 2026-11-04, retiring the sixth amendment's
        // refusal): "a span may remain unfinished while another span is created, but its
        // border color should turn red to indicate it is unfinished" (RefreshSpanHead).
        if (_selectedComposition is not _12ToneCompositionSet composition)
        {
            TraceLogger.LogInspectorEvent("TwelveToneRow",
                "Spans lane: New Span refused — no 12 Tone Composition Set is selected. Press one first; "
                + "the new span takes the motifs of that set only.");
            // D406 tenth amendment (his order 2026-11-04): "when I click New Span and no
            // arithmetic composition (of 12) is selected, we should get a message box telling
            // us that we need to do that first."
            Dialogs.MessageBoxLite.Show(
                "No composition of 12 is selected. Press one of the composition buttons (3, 3, 3, 3 and the others) "
                + "first, then New Span; the new span takes the motifs of that composition only.",
                "New Span", Window.GetWindow(this));
            return;
        }

        var dialog = new Dialogs.NewSpanDialog
        {
            Owner = Window.GetWindow(this),
            Validator = tag => IsNameTagTaken(tag, null)
                ? $"A span tagged \"{tag}\" already exists — type a different tag, or leave it empty."
                : null
        };
        if (dialog.ShowDialog() != true) return;

        var span = new SpanSequenceRecord(dialog.NameTag)
        {
            Repetitions = dialog.Repetitions,
            Letter = TakeNextSpanLetter(),
            Composition = composition,
        };
        _spanSequences.Add(span);
        SpanSequenceItems.Items.Add(CreateSpanHead(span));
        SelectSpan(span);

        TraceLogger.LogInspectorEvent("TwelveToneRow",
            $"Spans lane: {DisplayName(span)} defined under {composition.Label} — {span.Repetitions} "
            + $"repetition(s), {_spanSequences.Count} span(s) in the lane. It stands selected, and "
            + $"{composition.Label} stays selected until the span is complete.");
        PersistWorkingDivision($"{DisplayName(span)} defined");
    }

    /// <summary>
    /// The Play button left of New Span (D406 tenth amendment, his order 2026-11-04: "Place
    /// a play button to its left, which plays the span when pressed"): plays the SELECTED
    /// span. When that span is the one written out on the rhythm staff it plays the rhythm
    /// written there — each note for its length, a tied note as one, rests and artifacts
    /// silent — a quarter lasting as long as one note of the even audition; otherwise its
    /// notes play as even quarters, as a click on the spans staff plays a motif. Pressed
    /// while playing it stops. No span selected, or one holding no notes: a box says so.
    /// </summary>
    private void PlaySpanButton_Click(object sender, RoutedEventArgs e)
    {
        if (PlaySpanButton.IsChecked != true)
        {
            StopAudition();
            return;
        }
        if (_selectedSpan is not SpanSequenceRecord span || PitchesOf(span).Count == 0)
        {
            PlaySpanButton.IsChecked = false;
            Dialogs.MessageBoxLite.Show(
                _selectedSpan == null
                    ? "No span is selected. Click a span in the spans lane first, then Play."
                    : $"{DisplayName(_selectedSpan)} holds no motifs yet, so there is nothing to play.",
                "Play", Window.GetWindow(this));
            return;
        }
        PlaySpans(new[] { span });
    }

    /// <summary>
    /// A DOUBLE-CLICK on Play (D406 eleventh amendment, his order 2026-11-04: "Double-clicking
    /// the play button should play all the spans currently in visible in the spans lane")
    /// plays every span in the lane, left to right, one straight after another; a span
    /// holding no motifs is passed over. The first click has already begun the selected
    /// span; the second takes over from it.
    /// </summary>
    private void PlaySpanButton_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount != 2) return;
        e.Handled = true;   // the toggle keeps the state set below
        var spans = _spanSequences.Where(s => PitchesOf(s).Count > 0).ToList();
        if (spans.Count == 0)
        {
            StopAudition();
            PlaySpanButton.IsChecked = false;
            Dialogs.MessageBoxLite.Show("No span in the spans lane holds any motifs, so there is nothing to play.",
                "Play", Window.GetWindow(this));
            return;
        }
        PlaySpans(spans);
    }

    /// <summary>
    /// Plays the spans in order, each SHOWN on the rhythm staff while it plays and taken
    /// off when the next begins (D406 eleventh amendment: "Each span should appear in the
    /// notation area when it is being played and be removed when the next one is played").
    /// The span written out on the rhythm staff plays the rhythm written there, and is shown
    /// as it stands; any other is shown, and played, as even quarters — a display only: the
    /// written rhythm is not touched and comes back on the staff when playing ends or is
    /// stopped. A quarter lasts as long as one note of the tab's even audition.
    /// </summary>
    private void PlaySpans(IReadOnlyList<SpanSequenceRecord> spans)
    {
        TraceLogger.LogInspectorEvent("TwelveToneRow",
            $"Play: {string.Join(", ", spans.Select(DisplayName))}"
            + (spans.Count > 1 ? $" — {spans.Count} spans in lane order." : "."));
        Audition(async (player, token) =>
        {
            foreach (var span in spans)
            {
                token.ThrowIfCancellationRequested();
                await PlayOneSpanAsync(player, span, token);
            }
        }, () =>
        {
            EndSpanPreview();
            PlaySpanButton.IsChecked = false;
        });
        // Set after Audition, whose StopAudition ran the previous run's ending (which clears
        // it); not when nothing could start (no synthesizer to play through).
        if (_auditionCancellation != null) PlaySpanButton.IsChecked = true;
    }

    private System.Threading.Tasks.Task PlayOneSpanAsync(SoundfontPlayer player, SpanSequenceRecord span, CancellationToken token)
    {
        if (ReferenceEquals(span, _rhythmSequence) && _rhythmMeasures.Count > 0)
        {
            EndSpanPreview();
            var scheduled = RhythmNotesToPlay();
            if (scheduled.Count > 0) return player.PlayScheduledAsync(scheduled, token);
        }
        var pitches = PitchesOf(span);
        ShowSpanPreview(span, pitches);
        return player.PlayMelodyAsync(pitches, AuditionNoteMs, AuditionChannel, AuditionVelocity, token);
    }

    /// <summary>The span the rhythm staff shows for the moment while it plays, or null.</summary>
    private SpanSequenceRecord? _previewSpan;

    private void ShowSpanPreview(SpanSequenceRecord span, List<int> pitches)
    {
        _previewSpan = span;
        RhythmStaff.ShowPreview(Services.Notation.RowRhythmBars.FromPitches(pitches));
        UpdateRhythmReadout();
    }

    private void EndSpanPreview()
    {
        if (_previewSpan == null && !RhythmStaff.IsPreviewing) return;
        _previewSpan = null;
        RhythmStaff.EndPreview();
        UpdateRhythmReadout();
    }

    /// <summary>A span's notes as Play sounds them and Apply Rhythm writes them out: its
    /// parts' notes in order, turned round when its direction of play is reversed, and
    /// raised by its transposition (D453).</summary>
    private static List<int> PitchesOf(SpanSequenceRecord sequence)
    {
        var pitches = sequence.Buttons.SelectMany(b => b.Tag switch
        {
            SpanSequenceEntry entry => entry.Copy.Pitches.AsEnumerable(),
            DroppedRowEntry row => row.Pitches,
            _ => Enumerable.Empty<int>(),
        }).ToList();
        if (sequence.IsPlayReversed) pitches.Reverse();
        return MotivicSpanRules.Transpose(pitches, sequence.Transposition).ToList();
    }

    // The rhythm staff's notes, timed: a quarter is AuditionNoteMs; a tied chain is one note
    // from its head; rests and artifacts sound nothing.
    private List<Services.Playback.ScheduledNote> RhythmNotesToPlay()
    {
        var notes = new List<Services.Playback.ScheduledNote>();
        double msPerChronon = AuditionNoteMs / (double)ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        foreach (var note in _rhythmMeasures.SelectMany(m => m.GetChannelBar(0)?.Events ?? (IReadOnlyList<ChannelEvent>)Array.Empty<ChannelEvent>())
                     .OfType<ZyNote>().OrderBy(n => n.AbsoluteStartTime))
        {
            if (!Services.Editing.StreamPush.TryChainSpan(_rhythmMeasures, note, out ulong start, out ulong length)
                || start != note.AbsoluteStartTime || length == 0)
                continue;   // a tied continuation: sounded with its head
            notes.Add(new Services.Playback.ScheduledNote(AuditionChannel, note.MidiNoteNum, AuditionVelocity,
                System.TimeSpan.FromMilliseconds(start * msPerChronon), System.TimeSpan.FromMilliseconds(length * msPerChronon)));
        }
        return notes;
    }

    /// <summary>One span button, ready for the lane (D406). Shared by New Span and
    /// the D197 restore.</summary>
    private Button CreateSpanHead(SpanSequenceRecord span)
    {
        // Width = NaN: the style fixes icon buttons at 28px, but this button sizes
        // to its label; the label's margin supplies the side padding.
        var head = new Button
        {
            Style = (Style)FindResource("OneShotIconButton"),
            Width = double.NaN,
            Height = MediumButtonSize,
            Margin = new Thickness(0, 0, DroppedButtonGap, 0),
            Tag = span,
        };
        head.PreviewMouseLeftButtonDown += SpanHead_PreviewMouseLeftButtonDown;
        head.PreviewMouseMove += SpanHead_PreviewMouseMove;
        head.PreviewMouseLeftButtonUp += SpanHead_PreviewMouseLeftButtonUp;
        head.MouseRightButtonUp += SpanHead_MouseRightButtonUp;

        span.Head = head;
        RefreshSpanHead(span);
        return head;
    }

    /// <summary>
    /// Redraws a span button from its span (D406): the label "S" and its lane
    /// position. SELECTED, a black plate with the label in light teal; otherwise
    /// a white plate for a complete span and a gray one for a span still taking
    /// motifs, the label black — MY construction, flagged: he named the selected
    /// state, not its look, and the complete span had shown itself until now by
    /// leaving the strip for the lane below.
    /// </summary>
    private void RefreshSpanHead(SpanSequenceRecord span)
    {
        if (span.Head is not Button head) return;

        bool selected = ReferenceEquals(span, _selectedSpan);
        head.Background = selected ? System.Windows.Media.Brushes.Black
            : span.IsClosed ? System.Windows.Media.Brushes.White
            : new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0x9A, 0x9A, 0x9A));
        // D406 eleventh amendment: an unfinished span's border is red, selected or not; a
        // complete one has none. 1px, the width the hover border takes, so nothing shifts.
        if (span.IsClosed)
        {
            head.ClearValue(Control.BorderBrushProperty);
            head.ClearValue(Control.BorderThicknessProperty);
        }
        else
        {
            head.BorderBrush = UnfinishedSpanBorderBrush;
            head.BorderThickness = new Thickness(1);
        }
        head.Content = new TextBlock
        {
            Text = HeadLabel(span),
            Foreground = selected
                ? new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0x5E, 0xFC, 0xFF))
                : System.Windows.Media.Brushes.Black,
            FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
            FontSize = 12,
            Margin = new Thickness(SpanButtonSidePadding, 0, SpanButtonSidePadding, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };

        int motifs = MotifMarkersOf(span).Count();
        int rows = span.Buttons.Count - motifs;
        Help.HelpCard.SetTitle(head, DisplayName(span));
        Help.HelpCard.SetText(head,
            (string.IsNullOrWhiteSpace(span.Name) ? "A span with no name tag" : $"The span tagged \"{span.Name}\"")
            + $", standing at position {_spanSequences.IndexOf(span) + 1} in the lane"
            + (string.IsNullOrEmpty(span.Letter) ? ". " : $", its identification letter {span.Letter} — the "
                + "position number changes as the span moves, the letter stays with it. ")
            + (span.Composition is _12ToneCompositionSet set
                ? $"It was defined under the 12 Tone Composition Set {set.Label} and takes that set's motifs only. "
                : "It carries no 12 Tone Composition Set (it was saved before a span carried one). ")
            + "It holds "
            + $"{span.Repetitions} row repetition(s) and now {motifs} motif(s)"
            + (rows > 0 ? $" and {rows} row(s)" : "") + ". "
            + (span.IsClosed
                ? "It is COMPLETE: every motif on the spans staff stands in it as many times as its repetitions, and it takes no more. Deleting one of its motifs or rows reopens it."
                : "It is UNFINISHED, its border red: it is complete when every motif on the spans staff stands in it as many times as its repetitions. A whole row counts once for every motif.")
            + $" Its direction of play reads {(span.IsPlayReversed ? "← reversed" : "→ forward")}"
            + (span.Transposition == 0 ? "" : $", and it is transposed by {Dialogs.SpanEditBox.TransGlyph(span.Transposition)} semitone(s) when it plays and is written out")
            + ".\n\n"
            + "Clicking selects it and opens it, showing the motifs it holds in order; clicking again "
            + "releases and closes it, hiding them — the click is how its motifs are shown and hidden. "
            + "Selecting it lights its 12 Tone Composition Set's button and puts its constraints in "
            + "force: pressing another set asks to clear it and start it over. A span that has just "
            + "completed puts the set out; selecting it again later lights it again. "
            + "A motif dragged onto the selected span goes where it is let "
            + "go among its motifs. While the spans staff shows anything but its composition, its "
            + "motifs stand gray and it takes no drops; pressing its composition's button puts that "
            + "composition back. "
            + "Holding the left button down on it and moving sideways moves it among the spans. "
            + "Right-clicking opens its box at the pointer: its Tag, its Repetitions, its Transposition "
            + "in semitones (one signed digit), a Direction of Play toggle, and an Actions list of "
            + "Copy, Delete and Apply Rhythm. The toggle and the list act at once; the fields are "
            + "applied when the box closes — click anywhere outside it (Esc discards them).");
    }

    /// <summary>The red of an unfinished span's border (D406 eleventh amendment, his word
    /// "red"; the shade, #FF3030, is mine — the house colours hold no red).</summary>
    private static readonly System.Windows.Media.Brush UnfinishedSpanBorderBrush = MakeFrozen(System.Windows.Media.Color.FromRgb(0xFF, 0x30, 0x30));

    private static System.Windows.Media.Brush MakeFrozen(System.Windows.Media.Color color)
    {
        var brush = new System.Windows.Media.SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    /// <summary>The lane's selected span (D406), or null: the span a dragged motif goes
    /// into, and whose counts the spans staff's numbers show. One at a time.</summary>
    private SpanSequenceRecord? _selectedSpan;

    /// <summary>Selects a span and OPENS it, its motifs shown in order after its button
    /// (D406 second amendment), releasing — and closing — the one selected before;
    /// null releases the selection.</summary>
    private void SelectSpan(SpanSequenceRecord? span)
    {
        var previous = _selectedSpan;
        if (ReferenceEquals(previous, span)) return;
        _selectedSpan = span;

        if (previous != null)
        {
            CloseSpan(previous);
            RefreshSpanHead(previous);
            // The span being edited on the rhythm staff closed: the rule box checkbox's
            // permission ends with it (D390 seventeenth amendment).
            if (ReferenceEquals(previous, _rhythmSequence))
                RhythmStaff.EndRulePermissions($"{DisplayName(previous)} was closed");
        }
        if (span != null)
        {
            RefreshSpanHead(span);
            OpenSpan(span);
        }
        // The selected set follows the span (D406 eighth amendment):
        // selecting a span — a complete one REOPENED included — gives it the selection,
        // its set lit and its constraints in force. Releasing puts out a set the released
        // span held, and a set pressed with no span holding it stays for the next New Span.
        // Since the eleventh amendment several spans may be unfinished at once, so only the
        // SELECTED span holds a set: releasing no longer hands it to another unfinished
        // span, which would leave no way to choose another set for the next New Span.
        if (span != null) HoldCompositionFor(span);
        else if (_holdingSpan != null) HoldCompositionFor(null);
        RefreshSpanFieldNumbers();
    }

    /// <summary>Renumbers every span button after the lane's order changed.</summary>
    private void RefreshAllSpanHeads()
    {
        foreach (var span in _spanSequences) RefreshSpanHead(span);
    }

    /// <summary>
    /// One SPAN of the spans lane (D406, 2026-10-25; a "span sequence" from
    /// D190 until then, the run of a "RowRepetition sequence" under D181). Holds
    /// its motif and row buttons in their span order, shown in the lane only
    /// while the span stands open. The durable shape of this record is a
    /// data-model question still owed to him, which is why it stays private to
    /// the view rather than a type under Models.
    /// </summary>
    private sealed class SpanSequenceRecord
    {
        public SpanSequenceRecord(string name) { Name = name; }

        /// <summary>The span's optional NAME TAG (D406), empty when none was given.
        /// The span's button reads "S" and its lane position either way.</summary>
        public string Name { get; set; }

        /// <summary>The span's IDENTIFICATION LETTER (D406 fifth amendment): given when
        /// it is defined, A, B … Z, AA …, and kept wherever it moves.</summary>
        public string Letter { get; set; } = "";

        /// <summary>This span's buttons, in span order — motif buttons and any row
        /// buttons dropped in.</summary>
        public List<Button> Buttons { get; } = new();

        /// <summary>How many row repetitions the span holds (D406, set in the New
        /// Span box): it is complete when every motif on the spans staff stands in
        /// it this many times, and no motif may stand in it more often.</summary>
        public int Repetitions { get; set; } = 1;

        /// <summary>True once the span CLOSED complete: every motif standing in it
        /// as many times as its repetitions (D181, restated by him 2026-08-18).</summary>
        public bool IsClosed { get; set; }

        /// <summary>The 12 Tone Composition Set the span was defined under (D406 seventh
        /// amendment): it takes that set's motifs only. Null only for a span saved before
        /// the span carried its set whose motifs could not name one.</summary>
        public _12ToneCompositionSet? Composition { get; set; }

        /// <summary>True while the span's motifs are shown in the lane after its
        /// button (D406: a dragged motif opens it).</summary>
        public bool IsOpen { get; set; }

        /// <summary>The frozen motif copies, in span order; kept current from the
        /// buttons whenever the span changes. Rows dropped in are not among them —
        /// <see cref="Buttons"/> holds those too.</summary>
        public IReadOnlyList<DroppedSpanCopy> Parts { get; set; } = Array.Empty<DroppedSpanCopy>();

        /// <summary>True while the sequence's direction of play is reversed
        /// (D195: "their direction of play can be reversed"): Play and Apply Rhythm
        /// take its notes from the last to the first.</summary>
        public bool IsPlayReversed { get; set; }

        /// <summary>The span's transposition in semitones, -9 to 9 (D453, the span box's
        /// Trans field): Play and Apply Rhythm raise every note by it. The motifs' own
        /// notes stand as dropped.</summary>
        public int Transposition { get; set; }

        /// <summary>The span's button in the lane, reading "S" and its position.</summary>
        public Button? Head { get; set; }

        /// <summary>The braces standing after the button and after the last motif
        /// while the span is open (D406 third amendment); made at the first opening.</summary>
        public FrameworkElement? OpenBrace { get; set; }
        public FrameworkElement? CloseBrace { get; set; }
    }

    /// <summary>What a span button in the strip carries in its Tag: the frozen
    /// copy (D156) plus the span's own colour, which the selection look (D191)
    /// needs after the button's Background stops holding it.</summary>
    private sealed class SpanSequenceEntry
    {
        public SpanSequenceEntry(DroppedSpanCopy copy, System.Windows.Media.Brush spanBrush)
        {
            Copy = copy;
            SpanBrush = spanBrush;
        }

        /// <summary>The frozen copy. Replaced (the record is immutable) when
        /// the copy's reading order turns round.</summary>
        public DroppedSpanCopy Copy { get; set; }

        /// <summary>The colour this span is drawn in on the spans staff.</summary>
        public System.Windows.Media.Brush SpanBrush { get; set; }
    }

    /// <summary>
    /// Every span of the spans lane, in lane order (D406) — the complete ones and
    /// those still taking motifs alike.
    /// </summary>
    private readonly List<SpanSequenceRecord> _spanSequences = new();

    /// <summary>The span a motif or row button stands in, or null for a button
    /// orphaned by a deleted sequence (which cannot happen — deleting a
    /// sequence removes its buttons — but is guarded anyway).</summary>
    private SpanSequenceRecord? SequenceOf(Button button)
        => _spanSequences.FirstOrDefault(s => s.Buttons.Contains(button));

    /// <summary>Rebuilds a sequence's frozen-copy list from its buttons, in
    /// strip order. Called whenever the sequence's contents change — a close,
    /// a reorder, a deletion, a reading-order flip.</summary>
    private static void RefreshSequenceParts(SpanSequenceRecord sequence)
        => sequence.Parts = sequence.Buttons
            .Select(b => (b.Tag as SpanSequenceEntry)?.Copy)
            .OfType<DroppedSpanCopy>()
            .ToArray();

    /// <summary>
    /// Publishes each motif's number to the spans staff: MINUS the number of
    /// times it stands in the SELECTED span, in the order the staff draws them
    /// (D181 point 1 — a motif not yet placed reads 0; counted per span since
    /// D406). With no span selected every number reads 0.
    ///
    /// The counts are read off the span's own motifs every time, so a change of
    /// the spans staff — a different row, a 12 Tone Composition Set, the staff
    /// cleared — leaves every span as it stands. Every motif's colour follows the
    /// staff here too: a motif not drawn on it now turns gray, and one drawn again
    /// takes its colour back (D406 first amendment).
    /// </summary>
    private void RefreshSpanFieldNumbers()
    {
        var spans = AtonalitySpanStaff.DrawnSpans;
        var placements = _selectedSpan is SpanSequenceRecord selected
            ? PlacementsOf(selected)
            : new Dictionary<RowMarker, int>();
        var numbers = new int[spans.Count];
        for (int i = 0; i < spans.Count; i++)
        {
            placements.TryGetValue(spans[i], out int placed);
            numbers[i] = -placed;
        }

        AtonalitySpanStaff.SpanFieldNumbers = numbers;

        foreach (var button in _spanSequences.SelectMany(s => s.Buttons))
        {
            if (button.Tag is not SpanSequenceEntry entry) continue;
            var brush = IsGrayMotif(button)
                ? Zylafaun.Views.Controls.RowStaffGlyphs.PassiveMarkerBrush
                : SpanBrushFor(entry.Copy.Span);
            if (ReferenceEquals(brush, entry.SpanBrush)) continue;
            entry.SpanBrush = brush;
            RefreshSpanButton(button);
        }
    }

    /// <summary>
    /// A dropped span's button face (his order 2026-08-12, D156): the TWO
    /// arrows naming the row transformation in force when it was dragged, then
    /// a ONE-PIXEL vertical line, then the ONE arrow naming that span's own
    /// direction of flow. All three arrows are black, on the span's own colour.
    /// </summary>
    private static StackPanel BuildSpanButtonGlyphs(DroppedSpanCopy copy)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal };

        panel.Children.Add(new TextBlock
        {
            Name = "RowArrows",
            Text = copy.RowTransformArrows,
            Foreground = System.Windows.Media.Brushes.Black,
            FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
            FontSize = SpanButtonGlyphSize,
            VerticalAlignment = VerticalAlignment.Center,
        });

        panel.Children.Add(new Border
        {
            Width = 1,
            Height = SpanButtonDividerHeight,
            Margin = new Thickness(SpanButtonGlyphGap, 0, SpanButtonGlyphGap, 0),
            Background = System.Windows.Media.Brushes.Black,
            VerticalAlignment = VerticalAlignment.Center,
        });

        panel.Children.Add(new TextBlock
        {
            Name = "FlowArrow",
            Text = copy.FlowArrow,
            Foreground = System.Windows.Media.Brushes.Black,
            FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
            FontSize = SpanButtonGlyphSize,
            VerticalAlignment = VerticalAlignment.Center,
        });

        return panel;
    }

    private const double SpanButtonGlyphSize = 12.0;
    private const double SpanButtonGlyphGap = 4.0;
    private const double SpanButtonDividerHeight = MediumButtonSize - 8.0;

    /// <summary>
    /// How wide a dropped span's button is: wide enough for the widest face it
    /// can carry — two arrows, the gap, the one-pixel line, the gap, one arrow —
    /// plus a little clear space each side. Measured once from the real glyphs
    /// rather than guessed, and used for EVERY span button, so a lane of them
    /// stands in an even row whichever arrows each one shows.
    /// </summary>
    private static readonly double SpanButtonWidth = MeasureSpanButtonWidth();

    private static double MeasureSpanButtonWidth()
    {
        var typeface = new System.Windows.Media.Typeface("Segoe UI");
        double Width(string text) => new System.Windows.Media.FormattedText(text,
            System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            typeface, SpanButtonGlyphSize, System.Windows.Media.Brushes.Black, 1.0).Width;

        // The widest each part can be, over every arrow that can stand there.
        double rowArrows = Math.Max(Math.Max(Width("→↑"), Width("→↓")),
                                    Math.Max(Width("←↑"), Width("←↓")));
        double flowArrow = Math.Max(Width("→"), Width("←"));

        return Math.Ceiling(rowArrows + SpanButtonGlyphGap + 1 + SpanButtonGlyphGap
                            + flowArrow + SpanButtonSidePadding * 2);
    }

    private const double SpanButtonSidePadding = 5.0;

    /// <summary>
    /// The strip's selected span button, or null when none is (D156). One at a
    /// time: selecting another releases this one, and clicking the selected one
    /// again releases it — MY construction, since he named the state but not
    /// how it is left.
    /// </summary>
    private Button? _selectedSpanButton;

    private void SelectSpanButton(Button button)
    {
        Button? previous = _selectedSpanButton;
        _selectedSpanButton = ReferenceEquals(previous, button) ? null : button;

        if (previous != null) RefreshSpanButton(previous);
        if (_selectedSpanButton != null)
        {
            RefreshSpanButton(_selectedSpanButton);
            // The Delete key goes to the selected motif, not to the rhythm staff or any
            // other place that held the keyboard before.
            _selectedSpanButton.Focus();
        }

        var copy = (button.Tag as SpanSequenceEntry)?.Copy;
        string what = copy == null ? "row" : $"span \"{copy.Span.TextId}\"";
        TraceLogger.LogInspectorEvent("TwelveToneRow", _selectedSpanButton == null
            ? $"Span sequence: {what} button released - none selected."
            : copy == null
                ? "Span sequence: row button selected - the Delete key deletes it."
                : $"Span sequence: {what} button selected - its reading order now "
                  + "follows that span's direction arrow on the spans staff.");
    }

    /// <summary>A dropped row's plate: black with its arrows in the span head's light teal
    /// while it is selected (his report 2026-11-06; rows had no selection until then),
    /// white with black arrows otherwise.</summary>
    private void RefreshRowButton(Button button)
    {
        bool selected = ReferenceEquals(button, _selectedSpanButton);
        button.Background = selected ? System.Windows.Media.Brushes.Black : System.Windows.Media.Brushes.White;
        button.Foreground = selected
            ? new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0x5E, 0xFC, 0xFF))
            : System.Windows.Media.Brushes.Black;
        button.BorderThickness = new Thickness(0);
    }

    /// <summary>
    /// Redraws one span button's face and its selection state from the copy it
    /// holds. The selection state (his order 2026-08-18, D191, replacing the
    /// magenta border, which he said was not working): a SELECTED button's
    /// background turns BLACK and its arrows take the SPAN'S OWN COLOUR; an
    /// unselected one is the span's colour with black arrows, as always. The
    /// divider line between the arrow groups follows the arrows — black on
    /// black would erase it.
    /// </summary>
    private void RefreshSpanButton(Button button)
    {
        if (button.Tag is DroppedRowEntry)
        {
            RefreshRowButton(button);
            return;
        }
        if (button.Tag is not SpanSequenceEntry entry) return;
        var copy = entry.Copy;

        bool selected = ReferenceEquals(button, _selectedSpanButton);
        button.Background = selected ? System.Windows.Media.Brushes.Black : entry.SpanBrush;
        button.BorderThickness = new Thickness(0);
        var glyphBrush = selected ? entry.SpanBrush : System.Windows.Media.Brushes.Black;

        if (button.Content is StackPanel panel && panel.Children.Count == 3
            && panel.Children[0] is TextBlock rowArrows
            && panel.Children[1] is Border divider
            && panel.Children[2] is TextBlock flowArrow)
        {
            rowArrows.Text = copy.RowTransformArrows;
            flowArrow.Text = copy.FlowArrow;
            rowArrows.Foreground = glyphBrush;
            flowArrow.Foreground = glyphBrush;
            divider.Background = glyphBrush;
        }

        Help.HelpCard.SetTitle(button, "Motif");
        Help.HelpCard.SetText(button,
            $"A copy of the motif {copy.Span.TextId}, frozen as it stood when you dropped it into this "
            + $"span, and drawn in that motif's own colour. It carries {copy.Pitches.Length} note(s).\n\n"
            + $"The two arrows at the left, {copy.RowTransformArrows}, name the row transformation "
            + "that was in force when you dragged it: the horizontal arrow the reading order, the "
            + $"vertical arrow the intervals. After the line, {copy.FlowArrow} names this motif's own "
            + "direction of flow.\n\n"
            + "Clicking selects it — its background turns black and its arrows take the motif's "
            + "colour — and clicking it again releases it. While it is selected, clicking that "
            + "same motif's direction arrow over the spans staff turns this copy's own notes "
            + "round with it. Nothing else you do on the staff reaches it.\n\n"
            + "Holding the left button down on it and moving sideways slides it left or right "
            + "within its span; it cannot leave the span. Right-clicking it opens a menu that can "
            + "reverse this motif's direction or delete it. With it selected, the Delete key "
            + "deletes it at once; Ctrl+Z brings it back. In a COMPLETE span the motifs can be "
            + "moved, reversed and deleted too, and deleting one makes the span unfinished again."
            + (IsGrayMotif(button)
                ? "\n\nIt is GRAY because the spans staff does not show the 12 Tone Composition Set "
                  + "its span was defined under, so it counts toward nothing. A span holds the motifs "
                  + "of one composition only: it takes no drops and cannot complete until the spans "
                  + "staff shows that set again — press its button."
                : ""));
    }

    /// <summary>
    /// A span's reading order changed on the spans staff (D156). It reaches the
    /// lane only through the SELECTED span button, and only when that button
    /// holds a copy of the very span whose arrows were clicked: "when a span
    /// button is selected, and that span's left-arrow right-arrow read order
    /// above the span staff is clicked, the internal order of the notes in the
    /// selected span button reflect the change."
    ///
    /// The button's own flow arrow follows the notes — MY construction, flagged:
    /// he named the note order, and a flow arrow left pointing the other way
    /// would be saying something untrue about the copy it stands on.
    /// </summary>
    private void OnSpanReadingOrderChanged(object? sender,
        Zylafaun.Views.Controls.SpanReadingOrderChangedEventArgs args)
    {
        if (_selectedSpanButton is not Button button) return;
        if (button.Tag is not SpanSequenceEntry entry) return;
        var copy = entry.Copy;
        if (!copy.Span.Equals(args.Span)) return;

        // A motif of a complete span turns round too, as its menu's Reverse does (D406
        // eighth amendment); the direction does not touch the counts.
        var updated = copy.WithReadingOrder(args.IsReversed);
        if (ReferenceEquals(updated, copy)) return;

        entry.Copy = updated;
        RefreshSpanButton(button);
        if (SequenceOf(button) is SpanSequenceRecord sequence) RefreshSequenceParts(sequence);

        TraceLogger.LogInspectorEvent("TwelveToneRow",
            $"Span sequence: the selected copy of span \"{copy.Span.TextId}\" turned round with the "
            + $"staff - it now reads {updated.FlowArrow}, "
            + string.Join(" ", updated.Pitches.Select(NoteNameOf)) + ".");

        PersistWorkingDivision($"motif \"{copy.Span.TextId}\" turned round with the staff");
    }

    private static string NoteNameOf(int midiPitch)
    {
        string[] names = { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };
        return names[((midiPitch % 12) + 12) % 12] + (midiPitch / 12 - 1);
    }

    /// <summary>How far the pointer must move sideways from its press point
    /// before a press on a strip button is read as the start of a move rather
    /// than a click — the same 4px the staff drags use.</summary>
    private const double LaneDragThresholdPixels = 4.0;

    private Button? _lanePressButton;
    private Point _lanePressPoint;
    private bool _laneDragActive;

    /// <summary>
    /// A press on a span button is held pending: a release without sideways
    /// movement is the selecting click (D156), and sideways movement past the
    /// threshold starts the within-sequence move (his order 2026-08-18, D192).
    /// The press is taken over from the Button's own click machinery, which
    /// cannot tell the two apart.
    /// </summary>
    private void SpanButton_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not Button button) return;
        _lanePressButton = button;
        _laneDragActive = false;
        _lanePressPoint = e.GetPosition(SpanSequenceItems);
        button.CaptureMouse();
        e.Handled = true;
    }

    /// <summary>
    /// The within-sequence move (his order 2026-08-18, D192): "A click-drag on
    /// a span in the span sequence allows it to move within its sequence, but
    /// horizontally only." Only the pointer's X is read — its Y does nothing —
    /// and the span swaps places with its neighbors live as the pointer
    /// crosses their centers, never leaving its own sequence's stretch.
    /// </summary>
    private void SpanButton_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (_lanePressButton is not Button button || !ReferenceEquals(sender, button)) return;
        if (e.LeftButton != MouseButtonState.Pressed) return;

        Point now = e.GetPosition(SpanSequenceItems);
        if (!_laneDragActive)
        {
            if (Math.Abs(now.X - _lanePressPoint.X) < LaneDragThresholdPixels) return;
            _laneDragActive = true;
        }

        MoveSpanWithinSequence(button, now.X);
        e.Handled = true;
    }

    private void SpanButton_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_lanePressButton is not Button button) return;
        button.ReleaseMouseCapture();
        bool wasMove = _laneDragActive;
        _lanePressButton = null;
        _laneDragActive = false;
        e.Handled = true;

        if (!wasMove)
        {
            SelectSpanButton(button);
            return;
        }

        if (SequenceOf(button) is SpanSequenceRecord sequence)
        {
            var copy = (button.Tag as SpanSequenceEntry)?.Copy;
            string what = copy == null ? "row" : $"motif \"{copy.Span.TextId}\"";
            TraceLogger.LogInspectorEvent("TwelveToneRow",
                $"Spans lane: {DisplayName(sequence)}: {what} moved to "
                + $"position {sequence.Buttons.IndexOf(button) + 1} of {sequence.Buttons.Count}.");
            PersistWorkingDivision($"{what} moved within {DisplayName(sequence)}");
        }
    }

    /// <summary>
    /// Swaps the moving span one place left or right when the pointer's X
    /// crosses the center of the neighboring button, staying inside the
    /// stretch of the strip its own sequence occupies. One place per event —
    /// the pointer reports often enough that a fast drag still crosses the
    /// whole sequence smoothly. Moving a span this way keeps its sequence
    /// exactly as valid as it was (his correction 2026-08-18: a moved span
    /// "is held within that span sequence, and therefore that sequence
    /// remains valid" — only a DELETION invalidates). A complete span's motifs move
    /// too (his word 2026-11-01, D406 ninth amendment; until then D181's indivisible
    /// span kept them in place): a move changes no count, so the span stays complete.
    /// </summary>
    private void MoveSpanWithinSequence(Button button, double pointerX)
    {
        if (SequenceOf(button) is not SpanSequenceRecord sequence) return;

        var items = SpanSequenceItems.Items;

        // The sequence's stretch: the smallest and largest strip index its
        // buttons stand at. Sequences are contiguous by construction, so the
        // stretch is exactly the sequence.
        int first = int.MaxValue, last = -1;
        foreach (var b in sequence.Buttons)
        {
            int i = items.IndexOf(b);
            if (i < 0) continue;
            if (i < first) first = i;
            if (i > last) last = i;
        }
        if (last < 0) return;

        if (!TryMoveButtonHorizontally(SpanSequenceItems, button, pointerX, first, last)) return;

        // The record follows the strip: its button list is re-read in strip
        // order, and its frozen-copy list with it.
        var inStripOrder = items.OfType<Button>().Where(sequence.Buttons.Contains).ToList();
        sequence.Buttons.Clear();
        sequence.Buttons.AddRange(inStripOrder);
        RefreshSequenceParts(sequence);
    }

    /// <summary>
    /// The one horizontal-move step both lanes share (D192 for spans, D195
    /// for whole sequences): moves <paramref name="button"/> one place left
    /// or right within <paramref name="host"/> when the pointer's X crosses
    /// the center of the neighboring item, never past the index range
    /// [<paramref name="first"/>, <paramref name="last"/>]. Returns true when
    /// a move happened.
    /// </summary>
    private static bool TryMoveButtonHorizontally(ItemsControl host, Button button,
        double pointerX, int first, int last)
    {
        var items = host.Items;
        int index = items.IndexOf(button);
        if (index < 0) return false;

        int target = index;
        if (index > first && items[index - 1] is FrameworkElement leftNeighbor)
        {
            double mid = leftNeighbor.TranslatePoint(
                new Point(leftNeighbor.ActualWidth / 2.0, 0), host).X;
            if (pointerX < mid) target = index - 1;
        }
        if (target == index && index < last && items[index + 1] is FrameworkElement rightNeighbor)
        {
            double mid = rightNeighbor.TranslatePoint(
                new Point(rightNeighbor.ActualWidth / 2.0, 0), host).X;
            if (pointerX > mid) target = index + 1;
        }
        if (target == index) return false;

        items.RemoveAt(index);
        items.Insert(target, button);
        return true;
    }

    /// <summary>
    /// The right-click menu on a motif standing in an open span (D193, the
    /// whole-sequence entries moved to the span button's own menu by D406):
    /// reverse the motif's direction; delete the motif. Both are available in a
    /// complete span too (his order 2026-11-01, D406 eighth amendment; until then they
    /// stood grey there, D181's fixed span): a delete there reopens the span. A dropped
    /// ROW's menu holds Delete row alone (his report 2026-11-06): its form is the two
    /// arrows it was dragged with, and no reversal of it was asked for.
    /// </summary>
    private void SpanButton_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is not Button button) return;
        bool isRow = button.Tag is DroppedRowEntry;
        if (!isRow && button.Tag is not SpanSequenceEntry) return;
        e.Handled = true;

        var menu = Zylafaun.Views.Controls.DarkContextMenu.Create();

        if (!isRow)
        {
            var reverse = new MenuItem { Header = "Reverse motif direction" };
            reverse.Click += (_, __) => ReverseSpanFromMenu(button);
            menu.Items.Add(reverse);
        }

        var delete = new MenuItem { Header = isRow ? "Delete row" : "Delete motif" };
        delete.Click += (_, __) => DeleteSpanFromSequence(button);
        menu.Items.Add(delete);

        menu.PlacementTarget = button;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
        menu.IsOpen = true;
    }

    /// <summary>Menu item 1 (D193): turns the right-clicked span's copy round.
    /// The same flip the staff's own arrow performs on the SELECTED copy
    /// (D156), but reaching this copy directly, selected or not.</summary>
    private void ReverseSpanFromMenu(Button button)
    {
        if (button.Tag is not SpanSequenceEntry entry) return;

        entry.Copy = entry.Copy.WithReadingOrder(!entry.Copy.IsReversed);
        RefreshSpanButton(button);
        if (SequenceOf(button) is SpanSequenceRecord sequence) RefreshSequenceParts(sequence);

        TraceLogger.LogInspectorEvent("TwelveToneRow",
            $"Spans lane: motif \"{entry.Copy.Span.TextId}\" reversed by its menu - it now "
            + $"reads {entry.Copy.FlowArrow}, "
            + string.Join(" ", entry.Copy.Pitches.Select(NoteNameOf)) + ".");

        PersistWorkingDivision($"motif \"{entry.Copy.Span.TextId}\" reversed");
    }

    /// <summary>
    /// Motif menu item 2 (D193, corrected by him 2026-08-18): removes the
    /// right-clicked motif from its span. Its number on the spans staff walks
    /// back up — the counts are read off the span's motifs — and the next drop
    /// of that motif is its replacement. The span stays in the lane even when
    /// its last motif goes (D406: a span is defined before anything is placed in
    /// it). A COMPLETE span may lose a motif too (his order 2026-11-01, D406 eighth
    /// amendment): it is no longer complete — REOPENED — and its set stands selected
    /// again with its constraints. A dropped row counts once for every motif (D406
    /// twelfth amendment), so deleting one reopens a complete span too.
    /// </summary>
    private void DeleteSpanFromSequence(Button button)
    {
        var sequence = SequenceOf(button);
        if (sequence == null) return;

        bool reopens = MotivicSpanRules.ReopensOnDelete(sequence.IsClosed);

        if (ReferenceEquals(_selectedSpanButton, button)) _selectedSpanButton = null;
        SpanSequenceItems.Items.Remove(button);
        sequence.Buttons.Remove(button);
        if (reopens) sequence.IsClosed = false;
        RefreshSequenceParts(sequence);
        RefreshSpanHead(sequence);
        if (reopens) HoldCompositionFor(sequence);
        RefreshSpanFieldNumbers();

        string what = button.Tag is SpanSequenceEntry entry ? $"motif \"{entry.Copy.Span.TextId}\"" : "row";
        TraceLogger.LogInspectorEvent("TwelveToneRow",
            $"Spans lane: {what} deleted from {DisplayName(sequence)} — {sequence.Buttons.Count} part(s) "
            + (reopens
                ? $"remain; it is no longer complete and takes motifs again"
                    + (sequence.Composition is _12ToneCompositionSet set ? $", {set.Label} selected." : ".")
                : "remain; its count walks back up and the span goes on taking motifs."));

        PersistWorkingDivision($"{what} deleted from {DisplayName(sequence)}");
    }

    /// <summary>
    /// The span menu's Delete span (D193's Delete span sequence, D195's lane
    /// delete): the span leaves the lane with its motifs, and the spans after it
    /// renumber. It ASKS FIRST when the span holds anything, with the red deletion
    /// box — a span's motifs cannot be had back except by placing them again (his
    /// own earlier correction: "Where is the confirmation box?").
    /// </summary>
    private void DeleteSpan(SpanSequenceRecord span)
    {
        if (span.Buttons.Count > 0)
        {
            bool confirmed = Dialogs.MessageBoxLite.ShowConfirmOverride(
                $"Delete the span {DisplayName(span)}? Its {span.Buttons.Count} part(s) are "
                + "discarded, and rebuilding it means placing every motif again.",
                "Delete Span", Window.GetWindow(this),
                "Delete", "Cancel", Dialogs.MessageBoxLiteMode.DeletionWarning);
            if (!confirmed) return;
        }

        string name = DisplayName(span);
        if (ReferenceEquals(_selectedSpan, span)) SelectSpan(null);
        if (ReferenceEquals(span, _rhythmSequence)) RhythmStaff.EndRulePermissions($"{name} was deleted");
        CloseSpan(span);
        if (span.Head is Button head) SpanSequenceItems.Items.Remove(head);
        span.Head = null;
        _spanSequences.Remove(span);
        RefreshAllSpanHeads();

        // A span holding the selected set gives it up when it goes (D406 seventh
        // amendment): no set stands selected (only the selected span holds one since the
        // eleventh amendment).
        if (ReferenceEquals(_holdingSpan, span)) HoldCompositionFor(null);

        TraceLogger.LogInspectorEvent("TwelveToneRow",
            $"Spans lane: {name} DELETED — {_spanSequences.Count} span(s) remain; the spans after it "
            + "renumbered.");

        PersistWorkingDivision($"{name} deleted");
    }

    // The span menu's Name tag… and its name box (D193's rename, D406's tag) went with
    // the menu on 2026-11-06 (D453): the tag is the span box's Tag field, read when the
    // box closes. Tags stay unique among the spans (IsNameTagTaken) — MY construction,
    // flagged: two spans under one tag could not be told apart where the tag is shown.

    private Button? _lanePressNode;
    private Point _lanePressNodePoint;
    private bool _laneNodeDragActive;

    /// <summary>A press on a span button is held pending, as a motif's is: a release
    /// without sideways movement selects and opens the span, or releases and closes it
    /// (D406 and its second amendment), and sideways
    /// movement past the threshold moves the span among the spans (D195's lane
    /// move).</summary>
    private void SpanHead_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not Button head) return;
        _lanePressNode = head;
        _laneNodeDragActive = false;
        _lanePressNodePoint = e.GetPosition(SpanSequenceItems);
        head.CaptureMouse();
        e.Handled = true;
    }

    /// <summary>The span move: every span closes first, so the lane holds span buttons
    /// only and the move steps over whole spans, never into one's motifs.</summary>
    private void SpanHead_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (_lanePressNode is not Button head || !ReferenceEquals(sender, head)) return;
        if (e.LeftButton != MouseButtonState.Pressed) return;

        Point now = e.GetPosition(SpanSequenceItems);
        if (!_laneNodeDragActive)
        {
            if (Math.Abs(now.X - _lanePressNodePoint.X) < LaneDragThresholdPixels) return;
            _laneNodeDragActive = true;
            foreach (var span in _spanSequences) CloseSpan(span);
        }

        // The position numbers follow the span as it goes, not only when it is let go
        // (D406 fifth amendment); the letters stay with their spans.
        if (TryMoveButtonHorizontally(SpanSequenceItems, head, now.X, 0, SpanSequenceItems.Items.Count - 1))
        {
            ReadSpanOrderFromLane();
            RefreshAllSpanHeads();
        }
        e.Handled = true;
    }

    /// <summary>The span list takes the lane's order, so each span's position number
    /// is its place in the lane.</summary>
    private void ReadSpanOrderFromLane()
    {
        var inLaneOrder = SpanSequenceItems.Items.OfType<Button>()
            .Select(b => b.Tag as SpanSequenceRecord).OfType<SpanSequenceRecord>().ToList();
        _spanSequences.Clear();
        _spanSequences.AddRange(inLaneOrder);
    }

    private void SpanHead_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_lanePressNode is not Button head) return;
        head.ReleaseMouseCapture();
        bool wasMove = _laneNodeDragActive;
        _lanePressNode = null;
        _laneNodeDragActive = false;
        e.Handled = true;

        if (head.Tag is not SpanSequenceRecord span) return;

        if (!wasMove)
        {
            SelectSpan(ReferenceEquals(_selectedSpan, span) ? null : span);
            TraceLogger.LogInspectorEvent("TwelveToneRow", _selectedSpan == null
                ? $"Spans lane: {DisplayName(span)} released and closed — no span selected."
                : $"Spans lane: {DisplayName(span)} selected and open — a motif dragged onto it goes into it.");
            PersistWorkingDivision();
            return;
        }

        // The lane's order is the span list's order; the labels renumber.
        ReadSpanOrderFromLane();
        if (_selectedSpan is SpanSequenceRecord selected) OpenSpan(selected);
        RefreshAllSpanHeads();
        UpdateRhythmReadout();

        TraceLogger.LogInspectorEvent("TwelveToneRow",
            $"Spans lane: span moved to position {_spanSequences.IndexOf(span) + 1} of "
            + $"{_spanSequences.Count}; the spans renumbered.");
        PersistWorkingDivision($"{DisplayName(span)} moved in the lane");
    }

    /// <summary>
    /// A right-click on a span button opens the SPAN BOX (his order 2026-11-06, D453) in
    /// place of the menu D195 and D406 gave it: a titleless box at the pointer holding
    /// Tag, Repetitions, Transposition, Direction of Play and an Actions list of Copy,
    /// Delete and Apply Rhythm.
    /// The old menu's Name tag…, Reverse direction of play, Apply Rhythm and Delete
    /// span live on as the box's lanes and list; Store span (ISS-173, never built) is not
    /// in the box. Show motifs / Hide motifs went earlier (D406 eighth amendment): a click
    /// on the button shows and hides them.
    /// </summary>
    private void SpanHead_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is not Button head || head.Tag is not SpanSequenceRecord span) return;
        e.Handled = true;
        OpenSpanBox(span, head, e.GetPosition(head));
    }

    /// <summary>The span box standing open, if any — one at a time.</summary>
    private Dialogs.SpanEditBox? _spanBox;

    /// <summary>
    /// Opens the span box (D453) with its top-left corner at <paramref name="at"/>, a point
    /// in <paramref name="head"/>'s own space — where the menu used to open. The box is
    /// modeless: its toggle and its list act at once, and its three fields are applied
    /// when it closes, which a click anywhere outside it does (Esc discards them).
    /// </summary>
    private void OpenSpanBox(SpanSequenceRecord span, Button head, Point at)
    {
        _spanBox?.Close();

        var box = new Dialogs.SpanEditBox(span.Name, span.Repetitions, span.Transposition, span.IsPlayReversed)
        {
            Owner = Window.GetWindow(this),
        };
        // A window's position is in device-independent units; PointToScreen answers in
        // device pixels (2.25 to the unit on his screens).
        Point device = head.PointToScreen(at);
        Point corner = PresentationSource.FromVisual(head)?.CompositionTarget?.TransformFromDevice.Transform(device) ?? device;
        box.Left = corner.X;
        box.Top = corner.Y;

        box.DirectionToggled += (_, __) => ReverseDirectionOfPlay(span);
        box.Closed += (_, __) =>
        {
            if (ReferenceEquals(_spanBox, box)) _spanBox = null;
            if (!box.Discarded) ApplySpanBoxFields(span, box);
            KeepKeyboardInTab();
        };
        box.ActionPicked += (_, action) =>
        {
            if (!_spanSequences.Contains(span)) return;
            switch (action)
            {
                case Dialogs.SpanBoxAction.Copy: CopySpan(span); break;
                case Dialogs.SpanBoxAction.Delete: DeleteSpan(span); break;
                case Dialogs.SpanBoxAction.ApplyRhythm: WriteOutSequenceAsRhythm(span); break;
            }
        };

        _spanBox = box;
        box.Show();
    }

    /// <summary>
    /// The span box's three fields, read when it closes (D453): the tag, the repetitions
    /// and the transposition, each applied only when it changed and is allowed — a tag
    /// another span carries, a repetitions count outside 1 to 12 or below what a motif
    /// already stands, or anything but one signed digit in Trans is refused with an
    /// Inspector line and the old value kept. Each applied field is one undo step.
    /// </summary>
    private void ApplySpanBoxFields(SpanSequenceRecord span, Dialogs.SpanEditBox box)
    {
        if (!_spanSequences.Contains(span)) return;
        string name = DisplayName(span);

        string tag = box.TagText.Trim();
        if (!string.Equals(tag, span.Name, StringComparison.Ordinal))
        {
            if (tag.Length > 0 && IsNameTagTaken(tag, span))
            {
                TraceLogger.LogInspectorEvent("TwelveToneRow",
                    $"Span box: {name} keeps its tag — a span tagged \"{tag}\" already exists.");
            }
            else
            {
                span.Name = tag;
                RefreshSpanHead(span);
                UpdateRhythmReadout();
                TraceLogger.LogInspectorEvent("TwelveToneRow",
                    tag.Length == 0 ? $"Span box: {name} has no name tag now." : $"Span box: {name} is now tagged \"{tag}\".");
                PersistWorkingDivision($"{DisplayName(span)} tagged");
                name = DisplayName(span);
            }
        }

        string reps = box.RepsText.Trim();
        if (!int.TryParse(reps, out int repetitions) || repetitions < 1 || repetitions > MotivicSpanRules.MaxRepetitions)
        {
            if (reps != span.Repetitions.ToString())
                TraceLogger.LogInspectorEvent("TwelveToneRow",
                    $"Span box: {name} keeps {span.Repetitions} repetition(s) — Repetitions must be a number from 1 to "
                    + $"{MotivicSpanRules.MaxRepetitions}, not \"{reps}\".");
        }
        else if (repetitions != span.Repetitions)
        {
            var placements = PlacementsOf(span);
            if (!MotivicSpanRules.CanSetRepetitions(placements, repetitions))
            {
                var over = placements.Where(p => p.Value > repetitions).Select(p => $"\"{p.Key.TextId}\" ({p.Value})");
                TraceLogger.LogInspectorEvent("TwelveToneRow",
                    $"Span box: {name} keeps {span.Repetitions} repetition(s) — {string.Join(", ", over)} already "
                    + $"stand(s) more than {repetitions} time(s); delete motifs first.");
            }
            else
            {
                span.Repetitions = repetitions;
                RefreshSpanCompletion(span);
                RefreshSpanFieldNumbers();
                TraceLogger.LogInspectorEvent("TwelveToneRow",
                    $"Span box: {name} now holds {repetitions} repetition(s); it is "
                    + (span.IsClosed ? "COMPLETE." : "unfinished."));
                PersistWorkingDivision($"{name} given {repetitions} repetition(s)");
            }
        }

        if (!MotivicSpanRules.TryParseTransposition(box.TransText, out int transposition))
        {
            TraceLogger.LogInspectorEvent("TwelveToneRow",
                $"Span box: {name} keeps its transposition of {Dialogs.SpanEditBox.TransGlyph(span.Transposition)} — "
                + $"Transposition takes one digit with an optional sign, not \"{box.TransText.Trim()}\".");
        }
        else if (transposition != span.Transposition)
        {
            span.Transposition = transposition;
            RefreshSpanHead(span);
            TraceLogger.LogInspectorEvent("TwelveToneRow",
                $"Span box: {name} is now transposed by {Dialogs.SpanEditBox.TransGlyph(transposition)} semitone(s) "
                + "when it plays and is written out.");
            PersistWorkingDivision($"{name} transposed by {Dialogs.SpanEditBox.TransGlyph(transposition)}");
        }
    }

    /// <summary>
    /// Re-derives whether a span is complete after its repetitions changed (D453): under
    /// its own set, with rows counted (D406 twelfth amendment). A span that just completed
    /// puts its set out (seventh amendment) if it held it; one that just reopened lights
    /// its set again if it is the selected span (eighth and eleventh amendments).
    /// </summary>
    private void RefreshSpanCompletion(SpanSequenceRecord span)
    {
        bool complete = MotivicSpanRules.IsSpanComplete(
            CompositionMotifsOf(span), MotifMarkersOf(span), RowCountOf(span), span.Repetitions);
        if (complete == span.IsClosed)
        {
            RefreshSpanHead(span);
            return;
        }
        span.IsClosed = complete;
        RefreshSequenceParts(span);
        RefreshSpanHead(span);
        if (complete && ReferenceEquals(_holdingSpan, span)) HoldCompositionFor(null);
        else if (!complete && ReferenceEquals(_selectedSpan, span)) HoldCompositionFor(span);
    }

    /// <summary>The span box's Direction of Play toggle (D453; the menu's Reverse direction
    /// of play until then): the span's notes play, and are written out, from the last to
    /// the first, or back again. One undo step.</summary>
    private void ReverseDirectionOfPlay(SpanSequenceRecord span)
    {
        if (!_spanSequences.Contains(span)) return;
        span.IsPlayReversed = !span.IsPlayReversed;
        RefreshSpanHead(span);
        TraceLogger.LogInspectorEvent("TwelveToneRow",
            $"Spans lane: {DisplayName(span)} direction of play is now "
            + (span.IsPlayReversed ? "REVERSED (←)." : "forward (→)."));
        PersistWorkingDivision($"{DisplayName(span)} direction of play reversed");
    }

    /// <summary>
    /// The span box's Copy (D453): a copy of the span stands right after it in the lane
    /// — its parts copied, its repetitions, set, direction of play, transposition and
    /// completion the same — under the next identification letter. Its tag is the
    /// original's with a number from 2 (tags are unique), or none when the original has
    /// none. The selection is left as it was. One undo step.
    /// </summary>
    private void CopySpan(SpanSequenceRecord span)
    {
        var copy = new SpanSequenceRecord(MotivicSpanRules.CopyTag(span.Name, t => IsNameTagTaken(t, null)))
        {
            Letter = TakeNextSpanLetter(),
            Repetitions = span.Repetitions,
            IsClosed = span.IsClosed,
            Composition = span.Composition,
            IsPlayReversed = span.IsPlayReversed,
            Transposition = span.Transposition,
        };
        foreach (var button in span.Buttons)
        {
            Button? part = button.Tag switch
            {
                SpanSequenceEntry entry => CreateSpanButton(entry.Copy, entry.SpanBrush),
                DroppedRowEntry row => CreateRowButton(row.Pitches.ToList(), row.IsReversed, row.IsInverted),
                _ => null,
            };
            if (part != null) copy.Buttons.Add(part);
        }
        RefreshSequenceParts(copy);

        int at = _spanSequences.IndexOf(span) + 1;
        _spanSequences.Insert(at, copy);
        // The lane holds the heads and, after an open span's head, its braces and parts:
        // the copy's head goes before the next span's head, or at the end.
        Button? nextHead = at + 1 < _spanSequences.Count ? _spanSequences[at + 1].Head : null;
        int itemIndex = nextHead != null ? SpanSequenceItems.Items.IndexOf(nextHead) : -1;
        if (itemIndex < 0) itemIndex = SpanSequenceItems.Items.Count;
        SpanSequenceItems.Items.Insert(itemIndex, CreateSpanHead(copy));
        RefreshAllSpanHeads();
        RefreshSpanFieldNumbers();

        TraceLogger.LogInspectorEvent("TwelveToneRow",
            $"Spans lane: {DisplayName(span)} copied as {DisplayName(copy)} — {copy.Buttons.Count} part(s), "
            + $"{copy.Repetitions} repetition(s), {(copy.IsClosed ? "complete" : "unfinished")}.");
        PersistWorkingDivision($"{DisplayName(span)} copied as {DisplayName(copy)}");
    }

    /// <summary>
    /// Clear (his order 2026-10-25, D406: "a clear button like the one in the piano
    /// roll"): empties EVERYTHING in the tab (his order 2026-11-06, D406 thirteenth
    /// amendment: "The Clear button does not clear all the fields") — the Row list goes
    /// blank, both staves empty, the arrow switches go back to → ↑, no 12 Tone
    /// Composition Set is selected, every span goes with its parts, and the rhythm staff
    /// is emptied. Until then the row, its switches and the spans staff stood. One undo
    /// step brings it all back, the row included. It ASKS FIRST when any span holds parts
    /// — MY construction, flagged: the piano roll's Clear asks nothing, but this tab
    /// writes its lane to its file on every change.
    /// </summary>
    private void ClearTabButton_Click(object sender, RoutedEventArgs e)
    {
        int parts = _spanSequences.Sum(s => s.Buttons.Count);
        if (parts > 0)
        {
            bool confirmed = Dialogs.MessageBoxLite.ShowConfirmOverride(
                $"Clear this tab? All {_spanSequences.Count} span(s) and the {parts} part(s) they hold are "
                + "discarded, the rhythm staff is emptied, and the Row list, both staves and the switches are "
                + "cleared. Ctrl+Z brings it all back.",
                "Clear", Window.GetWindow(this),
                "Clear", "Cancel", Dialogs.MessageBoxLiteMode.DeletionWarning);
            if (!confirmed) return;
        }

        _spanBox?.Close();
        var rowBefore = CurrentRowShowing();

        SelectSpan(null);
        _selectedSpanButton = null;
        _dragOpenedSpan = null;
        SpanSequenceItems.Items.Clear();
        _spanSequences.Clear();
        _nextSpanLetter = 0;
        HoldCompositionFor(null);

        // One step takes back the lane, the rhythm staff and the row together (D423
        // second amendment; D406 thirteenth); a rhythm staff already empty adds nothing.
        RhythmBars? rhythmBefore = _rhythmMeasures.Count > 0 || _rhythmSequence != null ? CurrentRhythmBars() : null;
        ClearRhythmStaff();
        ShowRow(RowShowing.None);

        TraceLogger.LogInspectorEvent("TwelveToneRow",
            $"Motivic Row Studio cleared — {parts} part(s) discarded; the Row list, both staves, the spans lane and "
            + "the rhythm staff are empty.");
        PersistWorkingDivision("the tab cleared", rhythmBefore: rhythmBefore,
            alsoUndo: () => ShowRow(rowBefore), alsoRedo: () => ShowRow(RowShowing.None));
    }

    /// <summary>The row the tab shows (D406 thirteenth amendment): the Row list's pick, the
    /// two arrow switches, and the spans staff's spans (a set's, or the row's own).</summary>
    private sealed record RowShowing(string? Name, bool IsReversed, bool IsInverted, RowMarker[]? SpanStaffMarkers)
    {
        public static readonly RowShowing None = new(null, false, false, null);
    }

    private RowShowing CurrentRowShowing() => new(
        AtonalityRowNameList.SelectedItem as string,
        AtonalityRowStaff.IsRowReversed,
        AtonalityRowStaff.IsRowInverted,
        AtonalitySpanStaff.Markers?.ToArray());

    /// <summary>
    /// Puts a row on the tab, or none (D406 thirteenth amendment): Clear, and its undo and
    /// redo. The Row list shows the name, the staves the row, the switches their states,
    /// and the spans staff the spans it had — so an undo of Clear brings a set's spans
    /// back and the lane's motifs read against them. Saved once, as a row pick is, with
    /// no step of its own: the step is Clear's.
    /// </summary>
    private void ShowRow(RowShowing row)
    {
        _restoringDivision = true;
        try
        {
            AtonalityRowNameList.SelectedItem = row.Name;
            LoadRowOntoStaves(row.Name, persist: false);
            AtonalityRowStaff.IsRowReversed = row.IsReversed;
            AtonalityRowStaff.IsRowInverted = row.IsInverted;
            if (row.SpanStaffMarkers != null) AtonalitySpanStaff.Markers = row.SpanStaffMarkers;
            RefreshSpanFieldNumbers();
        }
        finally
        {
            _restoringDivision = false;
        }
        PersistWorkingDivision(recordStep: false);
    }

    /// <summary>True while <see cref="RestoreWorkingDivision"/> is rebuilding
    /// the tab — the rebuild drives the same paths a user action does, and
    /// must not re-save the division it is reading.</summary>
    private bool _restoringDivision;

    private bool _divisionRestored;

    /// <summary>
    /// The Motivic Row Division (his order 2026-08-18, D197): "create a
    /// Motivic Row Division object. For now, it just captures and persists all
    /// the data in the Motivic tone row." Reads the tab's whole state into a
    /// <see cref="MotivicRowDivision"/> — the row (the division's root), the
    /// switches, the spans staff, and since D406 the spans lane: every span in
    /// lane order with its repetitions, name tag, completion and parts, and
    /// which span is selected.
    /// </summary>
    private MotivicRowDivision BuildMotivicRowDivision()
    {
        var division = new MotivicRowDivision
        {
            RowResourceName = AtonalityRowNameList.SelectedItem as string,
            RowPitches = _currentPitches.ToList(),
            SpanStaffMarkers = (AtonalitySpanStaff.Markers ?? Array.Empty<RowMarker>())
                .Select(MotivicRowDivisionMarker.From).ToList(),
            RowIsReversed = AtonalityRowStaff.IsRowReversed,
            RowIsInverted = AtonalityRowStaff.IsRowInverted,
            SelectedSpanIndex = _selectedSpan is SpanSequenceRecord selected ? _spanSequences.IndexOf(selected) : -1,
            NextSpanLetter = _nextSpanLetter,
        };

        foreach (var span in _spanSequences)
        {
            var captured = new MotivicRowSpanSequence
            {
                Name = span.Name,
                Letter = span.Letter,
                Repetitions = span.Repetitions,
                IsComplete = span.IsClosed,
                CompositionSet = span.Composition?.Label ?? "",
                IsPlayReversed = span.IsPlayReversed,
                Transposition = span.Transposition,
            };
            foreach (var button in span.Buttons)
            {
                if (button.Tag is SpanSequenceEntry entry)
                    captured.Parts.Add(MotivicRowSequencePart.FromSpanCopy(entry.Copy));
                else if (button.Tag is DroppedRowEntry row)
                    captured.Parts.Add(new MotivicRowSequencePart
                    {
                        IsRow = true,
                        BasePitches = row.Pitches.ToList(),
                        RowIsReversed = row.IsReversed,
                        RowIsInverted = row.IsInverted,
                    });
            }
            division.Spans.Add(captured);
        }

        return division;
    }

    /// <summary>Writes the working division after any change to what it
    /// captures (D197), and hands the state to the tab's undo history (D423), where
    /// a change to the lane or the spans staff is one step under
    /// <paramref name="step"/>'s name. <paramref name="recordStep"/> false makes the
    /// state the standing one with no step — a row picked. <paramref name="rhythmBefore"/>
    /// names the rhythm staff's bars as they stood when the same gesture exchanged them
    /// (Apply Rhythm, Clear): the step then takes the exchange back with it (D423
    /// second amendment); <paramref name="alsoUndo"/> and <paramref name="alsoRedo"/>, both
    /// given, carry a further change the same gesture made outside the lane (Clear's row,
    /// D406 thirteenth amendment), run after the lane's state is put back. Silent while a
    /// restore or an undo is rebuilding the tab.</summary>
    private void PersistWorkingDivision(string? step = null, bool recordStep = true, RhythmBars? rhythmBefore = null,
        Action? alsoUndo = null, Action? alsoRedo = null)
    {
        if (_restoringDivision) return;
        var state = CaptureLaneState();
        MotivicRowDivisionStore.Save(state.Division);

        if (!recordStep)
        {
            _laneHistory.Rebase(state);
            return;
        }

        Action? undoMore = alsoUndo, redoMore = alsoRedo;
        if (rhythmBefore is RhythmBars before)
        {
            var after = CurrentRhythmBars();
            undoMore = () => { ShowRhythmBars(before); alsoUndo?.Invoke(); };
            redoMore = () => { ShowRhythmBars(after); alsoRedo?.Invoke(); };
        }

        if (undoMore != null && redoMore != null)
            _laneHistory.Record(state, step ?? "a change in the spans lane", alsoUndo: undoMore, alsoRedo: redoMore);
        else
            _laneHistory.Record(state, step ?? "a change in the spans lane");
        KeepKeyboardInTab();
    }

    /// <summary>The tab's one undo history (his order 2026-11-01, D423; the rhythm staff's
    /// edits joined it by the second amendment), apart from the application's shared one.</summary>
    private readonly Services.UndoRedoManager _tabHistory = new();

    /// <summary>The lane's steps on <see cref="_tabHistory"/>.</summary>
    private readonly MotivicRowLaneHistory _laneHistory;

    private bool _laneHistoryStarted;

    /// <summary>The rhythm staff's bars and the span they were written out from, as one
    /// exchange of them leaves them (D423 second amendment). The span is found again by
    /// its letter, because an undo rebuilds every span.</summary>
    private sealed record RhythmBars(List<Measure> Measures, SpanSequenceRecord? Sequence, string? Letter);

    private RhythmBars CurrentRhythmBars() => new(_rhythmMeasures, _rhythmSequence, _rhythmSequence?.Letter);

    /// <summary>Puts bars taken back or put again on the rhythm staff (D423 second
    /// amendment). The staff's own edits made on those bars stand below this step in the
    /// history, so they find the same list when they are undone in turn.</summary>
    private void ShowRhythmBars(RhythmBars bars)
    {
        _rhythmMeasures = bars.Measures;
        _rhythmSequence = bars.Letter != null && _spanSequences.FirstOrDefault(s => s.Letter == bars.Letter) is SpanSequenceRecord again
            ? again
            : bars.Sequence;
        RhythmStaff.EditDocument = _rhythmMeasures;
        RhythmStaff.SetSource(_rhythmMeasures, 0);
        UpdateRhythmReadout();
    }

    /// <summary>The state the undo history keeps: the division the tab saves, with the
    /// selected 12 Tone Composition Set and the span holding it.</summary>
    private MotivicRowLaneState CaptureLaneState() => new()
    {
        Division = BuildMotivicRowDivision(),
        SelectedComposition = _selectedComposition?.Label ?? "",
        HoldingSpanIndex = _holdingSpan is SpanSequenceRecord holding ? _spanSequences.IndexOf(holding) : -1,
    };

    /// <summary>
    /// After a change in the lane, an undo or a redo, the keyboard is put in the lane when
    /// it is outside the tab, so the next Ctrl+Z reaches the tab (D423). Anywhere inside
    /// the tab it stays — on an element still standing there. A motif deleted, a span
    /// closed, or the lane rebuilt by an undo takes away the button that held the
    /// keyboard, and the keyboard is then left on the window itself, where Ctrl+Z reaches
    /// nothing of the tab's (his report 2026-11-01, "Undo isn't working in the spans
    /// lane"). The keyboard settles a moment after such a removal, so it is checked
    /// again then. Never while the tab's window is not the active one.
    /// </summary>
    private void KeepKeyboardInTab()
    {
        PutKeyboardInLaneIfLost();
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, new Action(PutKeyboardInLaneIfLost));
    }

    private void PutKeyboardInLaneIfLost()
    {
        if (!IsVisible || Window.GetWindow(this) is not Window { IsActive: true }) return;
        bool standsInTab = IsKeyboardFocusWithin
            && Keyboard.FocusedElement is DependencyObject held
            && PresentationSource.FromDependencyObject(held) != null;
        if (!standsInTab) SpanSequence.Focus();
    }

    /// <summary>
    /// Ctrl+Z (D423 and its second amendment): the tab's last step taken back, whether it
    /// was made in the lane or on the rhythm staff. A lane step puts back the lane, each
    /// span's parts and set, the spans staff's spans and the selection as they stood
    /// before it; a rhythm-staff step puts back the staff's notes. Each writes its line.
    /// </summary>
    private void UndoTabStep()
    {
        if (!_tabHistory.CanUndo)
        {
            TraceLogger.LogInspectorEvent("EditHistory", "Motivic Row Studio: nothing to undo.");
            return;
        }
        _tabHistory.Undo();
        KeepKeyboardInTab();
    }

    /// <summary>Ctrl+Shift+Z (D423, D199's redo key): the last step undone put again.</summary>
    private void RedoTabStep()
    {
        if (!_tabHistory.CanRedo)
        {
            TraceLogger.LogInspectorEvent("EditHistory", "Motivic Row Studio: nothing to redo.");
            return;
        }
        _tabHistory.Redo();
        KeepKeyboardInTab();
    }

    /// <summary>
    /// Rebuilds the lane from a state the history handed back (D423): every span with its
    /// parts, the letter count, the selected span, the selected set and the span holding
    /// it. The spans staff takes the state's spans only while the same row is loaded — a
    /// row picked since is not taken back. The rhythm staff is not part of it.
    /// </summary>
    private void ApplyLaneState(MotivicRowLaneState state)
    {
        var division = state.Division;
        string? rhythmLetter = _rhythmSequence != null && _spanSequences.Contains(_rhythmSequence)
            ? _rhythmSequence.Letter : null;

        _restoringDivision = true;
        try
        {
            RemoveInsertionBar();
            _dragOpenedSpan = null;
            _selectedSpanButton = null;
            _selectedSpan = null;
            SpanSequenceItems.Items.Clear();
            _spanSequences.Clear();

            if (string.Equals(division.RowResourceName, AtonalityRowNameList.SelectedItem as string, StringComparison.Ordinal))
                AtonalitySpanStaff.Markers = division.SpanStaffMarkers.Select(m => m.ToRowMarker()).ToArray();

            BuildSpansFrom(division.Spans);
            _nextSpanLetter = division.NextSpanLetter;

            int selected = division.SelectedSpanIndex;
            if (selected >= 0 && selected < _spanSequences.Count) SelectSpan(_spanSequences[selected]);

            int holding = state.HoldingSpanIndex;
            _holdingSpan = holding >= 0 && holding < _spanSequences.Count ? _spanSequences[holding] : null;
            _selectedComposition = _12ToneCompositionSet.ByLabel(state.SelectedComposition);
            RefreshCompositionButtons();

            // The span written out on the rhythm staff is the same span by its letter.
            if (rhythmLetter != null && _spanSequences.FirstOrDefault(s => s.Letter == rhythmLetter) is SpanSequenceRecord again)
                _rhythmSequence = again;

            RefreshAllSpanHeads();
            RefreshSpanFieldNumbers();
            UpdateRhythmReadout();
        }
        finally
        {
            _restoringDivision = false;
        }

        var standing = CaptureLaneState();
        MotivicRowDivisionStore.Save(standing.Division);
        _laneHistory.Rebase(standing);
    }

    /// <summary>Puts spans read from a saved division or an undo state into the lane, in
    /// order, each with its parts and its 12 Tone Composition Set.</summary>
    private void BuildSpansFrom(IEnumerable<MotivicRowSpanSequence> stored)
    {
        foreach (var s in stored)
        {
            var span = new SpanSequenceRecord(s.Name)
            {
                Letter = MotivicSpanRules.OrdinalOf(s.Letter) >= 0 ? s.Letter : "",
                Repetitions = Math.Max(1, s.Repetitions),
                IsClosed = s.IsComplete,
                IsPlayReversed = s.IsPlayReversed,
                Transposition = Math.Clamp(s.Transposition, -MotivicSpanRules.TranspositionLimit, MotivicSpanRules.TranspositionLimit),
            };
            foreach (var part in s.Parts)
            {
                span.Buttons.Add(part.ToSpanCopy() is DroppedSpanCopy copy
                    ? CreateSpanButton(copy, SpanBrushFor(copy.Span))
                    : CreateRowButton(part.BasePitches.ToList(), part.RowIsReversed, part.RowIsInverted));
            }
            // A span saved before it carried its set (D406 seventh amendment) is given
            // the one its motifs or the spans staff name, when they name one.
            span.Composition = _12ToneCompositionSet.ByLabel(s.CompositionSet)
                ?? MotivicSpanRules.InferComposition(MotifMarkersOf(span), AtonalitySpanStaff.DrawnSpans);
            // A span saved unfinished whose parts complete it under its own set — one holding
            // a whole row, saved before a row counted (D406 twelfth amendment) — reads back
            // complete.
            if (!span.IsClosed && span.Composition is _12ToneCompositionSet own
                && MotivicSpanRules.IsSpanComplete(own.Spans(), MotifMarkersOf(span), RowCountOf(span), span.Repetitions))
                span.IsClosed = true;
            RefreshSequenceParts(span);
            _spanSequences.Add(span);
            SpanSequenceItems.Items.Add(CreateSpanHead(span));
        }
    }

    /// <summary>
    /// Rebuilds the tab from the persisted working division, once, when the
    /// tab first loads (D197): every span of the lane with its parts, and the
    /// selection — NOT the row, since D406's thirteenth amendment (2026-11-06): the
    /// Row list begins blank. A file written BEFORE D406 holds completed sequences and a
    /// sequence under assembly instead: each becomes a span — the completed ones
    /// complete, the one under assembly still taking motifs — with the one
    /// Repetitions count of that file as its repetitions and its name as its tag.
    /// </summary>
    private void RestoreWorkingDivision()
    {
        if (_divisionRestored) return;
        _divisionRestored = true;

        if (MotivicRowDivisionStore.Load() is not MotivicRowDivision division) return;

        _restoringDivision = true;
        try
        {
            // The Row list begins BLANK (his order 2026-11-06, D406 thirteenth amendment:
            // "The row drop list should start blank"): the saved row, its switches and the
            // spans staff are not put back — the lane is, each span carrying its own set
            // (seventh amendment), so it reads without a row. Until then the row came back
            // with the lane, and the staff with whatever it had been showing.

            var stored = division.Spans.ToList();
            bool migrated = false;
            if (stored.Count == 0)
            {
                foreach (var old in division.CompletedSequences)
                {
                    old.IsComplete = true;
                    old.Repetitions = division.RowRepetitions;
                    stored.Add(old);
                }
                if (division.BuildingSequence is { } building && building.Parts.Count > 0)
                {
                    building.IsComplete = false;
                    building.Repetitions = division.RowRepetitions;
                    stored.Add(building);
                }
                migrated = stored.Count > 0;
            }

            BuildSpansFrom(stored);

            // The lettering goes on past every letter already given; a span from a
            // file written before the letters is lettered now, in lane order.
            _nextSpanLetter = Math.Max(division.NextSpanLetter,
                _spanSequences.Select(s => MotivicSpanRules.OrdinalOf(s.Letter) + 1).DefaultIfEmpty(0).Max());
            foreach (var span in _spanSequences.Where(s => s.Letter.Length == 0))
                span.Letter = TakeNextSpanLetter();

            int selected = migrated ? -1 : division.SelectedSpanIndex;
            if (selected >= 0 && selected < _spanSequences.Count) SelectSpan(_spanSequences[selected]);

            // The tab begins with no 12 Tone Composition Set selected (D406 seventh
            // amendment) — unless the span restored as the selected one is still
            // unfinished, whose set stays selected (eleventh amendment: only the selected
            // span holds a set). A complete span restored as the selected one does not light
            // its set; selecting it again does.
            HoldCompositionFor(_selectedSpan is { IsClosed: false } unfinished ? unfinished : null);
            RefreshAllSpanHeads();
            RefreshSpanFieldNumbers();

            TraceLogger.LogInspectorEvent("TwelveToneRow",
                $"Motivic Row Division restored: row '{division.RowResourceName ?? "(none)"}', "
                + $"{_spanSequences.Count} span(s) in the lane"
                + (migrated ? ", read from a file written before the spans lane (D406)." : "."));
        }
        finally
        {
            _restoringDivision = false;
        }
    }

    /// <summary>The colour a restored span copy's button takes: its span's own
    /// colour when that span still stands on the spans staff, else the passive
    /// gray — the copy is frozen and its staff may have changed.</summary>
    private System.Windows.Media.Brush SpanBrushFor(RowMarker span)
    {
        var spans = AtonalitySpanStaff.DrawnSpans;
        for (int i = 0; i < spans.Count; i++)
        {
            if (spans[i].Equals(span))
                return Zylafaun.Views.Controls.RowStaffGlyphs.SpanColor(i);
        }
        return Zylafaun.Views.Controls.RowStaffGlyphs.PassiveMarkerBrush;
    }

    /// <summary>
    /// A row dropped on the span sequence becomes a button FOUR TIMES THE
    /// LENGTH of a medium-sized one, WHITE, carrying TWO TEXT ARROW CHARACTERS
    /// THAT SHOW ITS TRANSFORMATION (his order 2026-08-12, D154).
    ///
    /// The two arrows are the row display's own two lane switches, which are
    /// exactly two independent choices: the horizontal arrow is the reading
    /// order (→ the row's own, ← reversed) and the vertical arrow the
    /// intervals (↑ the row's own, ↓ inverted). So → ↑ is the plain row,
    /// ← ↑ its retrograde, → ↓ its inversion and ← ↓ its retrograde-inversion.
    /// The upper staff always carries the plain row, so a drag from it reads
    /// → ↑ whatever the switches stand at; a drag from the lower staff carries
    /// what they name.
    /// </summary>
    private void AddRowToSelectedSpan(Zylafaun.Views.Controls.RowDroppedEventArgs args)
    {
        if (_selectedSpan is not SpanSequenceRecord span) return;

        // A row counts once for every motif of the span's composition (his report
        // 2026-11-04, D406 twelfth amendment), so the floor binds it as it binds a motif:
        // refused, with a log line, when any motif already stands its full number of times.
        var motifs = CompositionMotifsOf(span);
        var placements = PlacementsOf(span);
        string form = $"{(args.IsReversed ? "←" : "→")}{(args.IsInverted ? "↓" : "↑")}";
        if (!MotivicSpanRules.CanPlaceRow(placements, motifs, span.Repetitions))
        {
            var full = motifs.Where(m => !MotivicSpanRules.CanPlace(placements, m, span.Repetitions))
                .Select(m => $"\"{m.TextId}\"");
            TraceLogger.LogInspectorEvent("TwelveToneRow",
                $"Spans lane: row {form} NOT placed in {DisplayName(span)} — a row places every motif once, "
                + $"and {string.Join(", ", full)} already stand(s) {span.Repetitions} time(s), the span's repetitions.");
            return;
        }

        // The row button stands inside the span where it was let go.
        int at = InsertIntoSpan(span, CreateRowButton(args.Pitches.ToList(), args.IsReversed, args.IsInverted));
        RefreshSpanFieldNumbers();

        TraceLogger.LogInspectorEvent("TwelveToneRow",
            $"Spans lane: row dropped into {DisplayName(span)} at position {at + 1} as "
            + $"{form} — {args.Pitches.Count} note(s); it counts once for each of the {motifs.Count} motif(s).");

        CloseSpanIfComplete(span);
        PersistWorkingDivision($"row dropped into {DisplayName(span)}");
    }

    /// <summary>What a dropped row's button carries in its Tag since D197: the
    /// pitches it was dragged with and the two switch states its arrows name,
    /// so the working division can persist the part.</summary>
    private sealed class DroppedRowEntry
    {
        public DroppedRowEntry(List<int> pitches, bool isReversed, bool isInverted)
        {
            Pitches = pitches;
            IsReversed = isReversed;
            IsInverted = isInverted;
        }

        public List<int> Pitches { get; }
        public bool IsReversed { get; }
        public bool IsInverted { get; }
    }

    /// <summary>One dropped-row button, ready for the strip (D154). Shared by
    /// the drop path, the D197 restore and a span's Copy. It takes the same press, move
    /// and right-click as a motif button (his report 2026-11-06, "I can't delete a row
    /// from a span": until then a row button answered nothing, so it could be neither
    /// selected nor deleted), and the Delete key with it selected.</summary>
    private Button CreateRowButton(List<int> pitches, bool isReversed, bool isInverted)
    {
        string arrows = (isReversed ? "←" : "→") + (isInverted ? "↓" : "↑");

        var button = new Button
        {
            Style = (Style)FindResource("OneShotIconButton"),
            Content = arrows,
            Width = DroppedRowButtonWidth,
            Height = MediumButtonSize,
            Margin = new Thickness(0, 0, DroppedButtonGap, 0),
            Background = System.Windows.Media.Brushes.White,
            Foreground = System.Windows.Media.Brushes.Black,
            FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
            FontSize = 12,
            Tag = new DroppedRowEntry(pitches, isReversed, isInverted),
            // A selected row takes the keyboard so the Delete key reaches it, as a motif
            // does (D406 eighth amendment); no focus rectangle, no tab stop.
            Focusable = true,
            FocusVisualStyle = null,
        };
        KeyboardNavigation.SetIsTabStop(button, false);

        button.PreviewMouseLeftButtonDown += SpanButton_PreviewMouseLeftButtonDown;
        button.PreviewMouseMove += SpanButton_PreviewMouseMove;
        button.PreviewMouseLeftButtonUp += SpanButton_PreviewMouseLeftButtonUp;
        button.MouseRightButtonUp += SpanButton_MouseRightButtonUp;

        Help.HelpCard.SetTitle(button, "Dropped row");
        Help.HelpCard.SetText(button,
            $"The row, dropped here from the row display above, in the form {arrows}: the "
            + (isReversed ? "left arrow means it reads backward" : "right arrow means it reads in its own order")
            + ", and the "
            + (isInverted ? "down arrow means its intervals are inverted" : "up arrow means its intervals are its own")
            + $". It carries {pitches.Count} note(s), and counts once for every motif of the span's composition.\n\n"
            + "Clicking selects it — its plate turns black — and clicking it again releases it. Holding the "
            + "left button down on it and moving sideways slides it within its span. Right-clicking it opens "
            + "a menu that deletes it; with it selected, the Delete key deletes it at once, and Ctrl+Z brings "
            + "it back. Deleting it from a complete span makes the span unfinished again.");

        return button;
    }

    /// <summary>
    /// Fills the button grid standing between the row display and the spans
    /// display with one button per 12 Tone Composition Set (his order
    /// 2026-08-12, D150) — the twelve allowed sets for a 12-tone row, each
    /// button labelled with its composition as he writes it ("3, 3, 3, 3").
    ///
    /// The buttons are built HERE rather than written out twelve times in the
    /// XAML so that <see cref="_12ToneCompositionSet.All"/> stays the one place
    /// the twelve live: a change to that table changes this grid and nothing
    /// else has to be kept in step. The order is
    /// <see cref="_12ToneCompositionSet.InGridOrder"/> — banded by how many
    /// different part sizes a set uses, which fills the 3-wide grid's four rows
    /// exactly, with no ragged cell and no band split across a row.
    ///
    /// A PRESS puts that set's spans on the
    /// spans staff (his order 2026-08-12, D152) — see
    /// <see cref="ApplyCompositionSet"/>.
    /// </summary>
    private void BuildCompositionSetButtons()
    {
        foreach (var set in _12ToneCompositionSet.InGridOrder)
        {
            var button = new Button
            {
                Style = (Style)FindResource("OneShotButton"),
                Content = set.Label,
                Tag = set,
                Width = 64,
                Height = 28,
                Margin = new Thickness(2),
                FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
                FontSize = 12,
            };

            Help.HelpCard.SetTitle(button, set.Label);
            Help.HelpCard.SetText(button,
                $"The 12 Tone Composition Set {set.Label}. Pressing it clears the spans staff at "
                + $"the right and writes this set's {set.PartCount} spans out on it — spans of "
                + $"{set.Label} notes, in that order, laid end to end over the row shown on the "
                + "staff at the left — and SELECTS it: its border lights. A row must be loaded from "
                + "the Row list above or this button does nothing.\n\n"
                + "A set must be selected before New Span defines a span, and the span takes this "
                + "set's motifs only. The set stays selected until that span is complete; until "
                + "then pressing another set asks first, because the span is cleared and started "
                + "over under the new set — unless the span is empty, when it simply takes the new "
                + "set. Pressing the selected set again puts its spans back on the staff and "
                + "changes nothing else. Ctrl+Z takes a press back.\n\n"
                + "The order is part of the set: 3, 3, 6 and 6, 3, 3 are two different sets, and "
                + "both are on this grid.\n\n"
                + "These spans are NOT SAVED with the row. They are a reading of the row on screen "
                + "and nothing more: they are not written to the row, the Edit button carries the "
                + "row's own saved spans and not these, and picking the row again in the Row "
                + "list brings its saved spans back.");

            button.Click += (_, __) => CompositionSetButton_Click(set);

            _compositionButtons[set] = button;
            CompositionSetButtonGrid.Children.Add(button);
        }
    }

    /// <summary>The twelve 12 Tone Composition Set buttons, by the set each carries.</summary>
    private readonly Dictionary<_12ToneCompositionSet, Button> _compositionButtons = new();

    /// <summary>
    /// The SELECTED 12 Tone Composition Set (his order 2026-10-31, D406 seventh
    /// amendment), or null: "we should begin with no arithmetic composition selected."
    /// New Span gives a span this set and is refused without one; while that span is
    /// unfinished the set stays selected, and "no other composition can be selected".
    /// Its button's border is lit.
    /// </summary>
    private _12ToneCompositionSet? _selectedComposition;

    /// <summary>
    /// The span the selected set is HELD for, or null (D406 seventh and eighth
    /// amendments): its set stands selected, and its constraints apply — another
    /// set pressed asks to clear it and start it over. A span holds it from New Span
    /// until it is complete, when the set is "extinguished"; and again whenever it is
    /// REOPENED after completion — "if a span is reopened its composition mode button
    /// and constraints become applicable to it again": selected again in the lane, or
    /// made unfinished by deleting one of its motifs. Null while no span holds it; a set
    /// pressed then stands selected for the next New Span.
    /// </summary>
    private SpanSequenceRecord? _holdingSpan;

    /// <summary>Gives the selected set to <paramref name="span"/> — its own set lit and
    /// its constraints in force — or, with null, takes it away: no set stands selected.</summary>
    private void HoldCompositionFor(SpanSequenceRecord? span)
    {
        _holdingSpan = span;
        _selectedComposition = span?.Composition;
        RefreshCompositionButtons();
    }

    /// <summary>
    /// Lights the selected set's border, 2px in the house highlight colour, and gives the
    /// others the style's own — MY construction, flagged: he named the lit border, not
    /// its colour or width.
    /// </summary>
    private void RefreshCompositionButtons()
    {
        foreach (var (set, button) in _compositionButtons)
        {
            if (set.Equals(_selectedComposition))
            {
                button.BorderBrush = (System.Windows.Media.Brush)FindResource("ZySplitBorderHighlight");
                button.BorderThickness = new Thickness(2);
            }
            else
            {
                button.ClearValue(Control.BorderBrushProperty);
                button.ClearValue(Control.BorderThicknessProperty);
            }
        }
    }

    /// <summary>
    /// A 12 Tone Composition Set button pressed (D152, and since his order 2026-10-31
    /// the D406 seventh amendment): with no span holding the selection the set's spans
    /// go on the staff and the set stands selected. While a span holds it, its own set
    /// pressed again puts its spans back; another set brings the box "that you're about
    /// to clear the span and start over with the new numeric composition assigned to
    /// it", and only its affirmative button does so — unless the span is empty, when it
    /// simply takes the pressed set (D406 ninth amendment). A press that changes what the
    /// spans staff shows is an undo step (D423).
    /// </summary>
    private void CompositionSetButton_Click(_12ToneCompositionSet set)
    {
        var span = _holdingSpan;
        var press = MotivicSpanRules.OnCompositionPress(
            span != null, span?.Composition, span == null ? Array.Empty<RowMarker>() : MotifMarkersOf(span),
            span?.Buttons.Count ?? 0, set);

        if (!RowTakesCompositionSet(set)) return;

        switch (press)
        {
            case CompositionPress.Select:
                ApplyCompositionSet(set);
                _selectedComposition = set;
                RefreshCompositionButtons();
                PersistWorkingDivision($"12 Tone Composition Set {set.Label} pressed");
                break;

            case CompositionPress.ShowAgain:
                ApplyCompositionSet(set);
                PersistWorkingDivision($"12 Tone Composition Set {set.Label} put back on the spans staff");
                break;

            case CompositionPress.Assign:
                bool wasEmpty = span!.Buttons.Count == 0;
                span.Composition = set;
                ApplyCompositionSet(set);
                HoldCompositionFor(span);
                RefreshSpanHead(span);
                RefreshSpanFieldNumbers();
                TraceLogger.LogInspectorEvent("TwelveToneRow",
                    $"Spans lane: {DisplayName(span)} takes {set.Label}; "
                    + (wasEmpty ? "it held nothing, so nothing was cleared." : "that set holds every motif in it, so nothing was cleared."));
                PersistWorkingDivision($"{DisplayName(span)} given {set.Label}");
                break;

            case CompositionPress.ClearAndStartOver:
                ClearSpanAndStartOver(span!, set);
                break;
        }
    }

    /// <summary>
    /// Another set pressed while a span is unfinished (D406 seventh amendment): the box
    /// says the span is about to be cleared and started over under the pressed set. Its
    /// affirmative button empties the span of every part, keeps its name tag, letter,
    /// repetitions and place in the lane, gives it the pressed set and puts that set on
    /// the staff; Cancel, Esc or the corner X change nothing.
    /// </summary>
    private void ClearSpanAndStartOver(SpanSequenceRecord span, _12ToneCompositionSet set)
    {
        string from = span.Composition?.Label ?? "no set";
        bool confirmed = Dialogs.MessageBoxLite.ShowConfirmOverride(
            $"You are about to clear the span {DisplayName(span)} and start it over with the composition "
            + $"{set.Label} assigned to it. "
            + $"Its {span.Buttons.Count} part(s), placed under {from}, are discarded. "
            + "Its name tag, letter and repetitions stay. Ctrl+Z takes the change back.",
            "Change Composition", Window.GetWindow(this),
            "Clear and start over", "Cancel", Dialogs.MessageBoxLiteMode.DeletionWarning);
        if (!confirmed)
        {
            TraceLogger.LogInspectorEvent("TwelveToneRow",
                $"Spans lane: {set.Label} not taken — {DisplayName(span)} keeps {from} and its parts.");
            return;
        }

        int discarded = span.Buttons.Count;
        bool wasOpen = span.IsOpen;
        CloseSpan(span);
        span.Buttons.Clear();
        RefreshSequenceParts(span);
        span.Composition = set;
        // A complete span reopened and cleared is no longer complete.
        span.IsClosed = false;
        if (wasOpen) OpenSpan(span);

        ApplyCompositionSet(set);
        HoldCompositionFor(span);
        RefreshSpanHead(span);
        RefreshSpanFieldNumbers();

        TraceLogger.LogInspectorEvent("TwelveToneRow",
            $"Spans lane: {DisplayName(span)} cleared and started over under {set.Label} — {discarded} "
            + $"part(s) placed under {from} discarded.");
        PersistWorkingDivision($"{DisplayName(span)} cleared and started over under {set.Label}");
    }

    /// <summary>
    /// Whether the row on the staves takes a 12 Tone Composition Set: one must be loaded,
    /// and it must hold twelve notes — a set's parts cover twelve order positions, and a
    /// shorter row would leave its last spans hanging off the end, so it is refused
    /// outright rather than drawn wrong. Says why when it does not.
    /// </summary>
    private bool RowTakesCompositionSet(_12ToneCompositionSet set)
    {
        if (_currentPitches.Length == 0)
        {
            TraceLogger.LogInspectorEvent("TwelveToneRow",
                $"12 Tone Composition Set {set.Label}: no row is loaded, so no spans were put up.");
            return false;
        }

        if (_currentPitches.Length < _12ToneCompositionSet.Total)
        {
            Dialogs.NotificationWindow.Show(
                $"The row on the staves holds {_currentPitches.Length} notes. A 12 Tone Composition "
                + $"Set covers {_12ToneCompositionSet.Total}, so {set.Label} cannot be applied to it.",
                owner: Window.GetWindow(this));
            TraceLogger.LogInspectorEvent("TwelveToneRow",
                $"12 Tone Composition Set {set.Label} refused: the row holds {_currentPitches.Length} "
                + $"notes, not {_12ToneCompositionSet.Total}.");
            return false;
        }
        return true;
    }

    /// <summary>
    /// A 12 Tone Composition Set button pressed: the set's spans are written
    /// out on the spans staff (his order 2026-08-12, D152). "When one of the
    /// composition buttons is pressed, those become spans. The first one
    /// becomes four spans of three notes, three notes, three notes, etc., and
    /// the spans are displayed and color-coded on the spans staff."
    ///
    /// The staff is CLEARED FIRST and the set's spans put up after (his order
    /// 2026-08-12, D153: "whenever a composition set is selected, it should
    /// clear the old one from the Spans staff"), so what stands there is always
    /// exactly one set's spans and never two sets' mixed.
    ///
    /// THEY ARE NOT PERSISTED, and nothing here can make them so. They are
    /// handed to the spans control's <see cref="SpanSequenceStaffControl.Markers"/>
    /// and live only there: no path writes them into the tone row asset, and
    /// the Load/Edit button re-reads the row from the assets rather than from
    /// this staff, so the 12 Tone Row Studio is handed the row's OWN saved
    /// spans and never these. Picking the row again in the Row list reloads it
    /// and its saved spans come back.
    ///
    /// The spans control is UNTOUCHED by this, exactly as he ordered — "the
    /// drag and drop of those spans should not be altered." These are ordinary
    /// span markers, so the click-to-hear, the per-span color, the reading-
    /// direction arrows and the drag all work on them as they do on a saved
    /// row's own spans. Assigning Markers clears the per-span reversed-order
    /// state, which is the control's existing behavior for a new set of spans.
    ///
    /// The row staff is untouched too: it keeps the row's point markers. The caller
    /// has checked the row takes the set (<see cref="RowTakesCompositionSet"/>).
    /// </summary>
    private void ApplyCompositionSet(_12ToneCompositionSet set)
    {
        // Cleared first, then the set's spans put up (D153) — one set's spans
        // stand there, never two sets' mixed together.
        ClearSpansStaff();

        var spans = set.Spans();
        AtonalitySpanStaff.Markers = spans;

        TraceLogger.LogInspectorEvent("TwelveToneRow",
            $"12 Tone Composition Set {set.Label} applied: {spans.Length} span(s) over positions "
            + string.Join(" ", spans.Select(s => $"{s.FirstColumn + 1}-{s.LastColumn + 1}"))
            + " — displayed only, not saved with the row.");
    }

    /// <summary>
    /// Whether THIS tab's help cards are turned off. The tab is its
    /// own help-card context, exactly as a DialogLite is one (D123): silencing
    /// reaches the cards on this tab's controls and nothing else — not the
    /// other tabs, not the dialogs, not the help window.
    /// </summary>
    public bool HelpCardsHidden { get; private set; }

    /// <summary>The name this tab's help-card choice is remembered under —
    /// its own type, the same rule <c>DialogLiteWindow.HelpCardSettingKey</c>
    /// applies.</summary>
    private string HelpCardSettingKey => GetType().FullName ?? GetType().Name;

    /// <summary>
    /// The ⊝ button (his order 2026-08-17: "Any control with that symbol on it
    /// should silence all the pop-up cards for that window or the dialog or
    /// the drawer, depending on which context is closest" — this button's
    /// context is this tab). It TOGGLES: a click turns the tab's cards off,
    /// closing any card now showing; the next click turns them back on. The
    /// choice persists, so the tab opens the way it was last left. Until
    /// 2026-08-17 this glyph stood on the spans staff's Clear button (D153) —
    /// the wrong function for the symbol; clearing the spans staff now has NO
    /// control (see LOOSE_ENDS).
    /// </summary>
    private void HelpCardsButton_Click(object sender, RoutedEventArgs e)
    {
        HelpCardsHidden = !HelpCardsHidden;
        HelpCardVisibility.SetHiddenFor(HelpCardSettingKey, HelpCardsHidden);
        ApplyHelpCardsButtonState();
        if (HelpCardsHidden) Help.HelpCard.CloseCardsFor(this);

        TraceLogger.LogInspectorEvent("HelpCard",
            $"{HelpCardSettingKey}: help cards {(HelpCardsHidden ? "hidden" : "shown")}");
    }

    /// <summary>
    /// Puts the state on the ⊝ button: the tooltip names what a CLICK would
    /// do — the same pair of words the DialogLite chrome uses, so the symbol
    /// reads one way everywhere — and the glyph carries the state the D123
    /// way, LightTeal while the cards show, white once they are hidden. (The
    /// glyph had stood white in both states from its 2026-08-17 build until
    /// 2026-08-29 (D262), against D123's colouring; found and corrected when
    /// D262 gave the Sketch and Piano Roll tabs the same button.)
    /// </summary>
    private void ApplyHelpCardsButtonState()
    {
        HelpCardsButton.ToolTip = HelpCardsHidden
            ? Dialogs.DialogLiteWindow.EnableHelpCardsTooltip
            : Dialogs.DialogLiteWindow.DisableHelpCardsTooltip;
        HelpCardsButton.Foreground = HelpCardsHidden
            ? System.Windows.Media.Brushes.White
            : (TryFindResource("LightTeal") as System.Windows.Media.Brush
               ?? System.Windows.Media.Brushes.White);
    }

    /// <summary>
    /// Empties the spans staff. The one place that happens, so the Clear button
    /// and the clear a 12 Tone Composition Set press makes before putting its
    /// own spans up cannot fall out of step.
    /// </summary>
    private void ClearSpansStaff()
    {
        AtonalitySpanStaff.Markers = Array.Empty<RowMarker>();
        RefreshSpanFieldNumbers();
    }

    /// <summary>The plain (untransformed) row now on the staves, kept so the
    /// spans staff can be reverted to it when a lane transformation clears.</summary>
    private int[] _currentPitches = Array.Empty<int>();

    /// <summary>Cancels the audition still sounding when a new click starts one.</summary>
    private CancellationTokenSource? _auditionCancellation;

    private const int AuditionNoteMs = 260;
    private const int AuditionVelocity = 90;

    /// <summary>
    /// The channel the click audition sounds on. 15 — the last General MIDI
    /// channel — so an audition cannot disturb whatever the composition's own
    /// channels are set to; the 12 Tone Row Studio's own click audition takes
    /// the same approach.
    /// </summary>
    private const int AuditionChannel = 15;

    /// <summary>Clears whichever control's highlight the CURRENTLY running
    /// audition owns — set fresh by every <see cref="PlayPitches"/> call, so
    /// <see cref="StopAudition"/> always clears the right one.</summary>
    private Action? _clearHighlight;

    /// <summary>
    /// Plays a run of pitches as even notes (D132), one audition at a time: a
    /// second click cuts the first one short rather than layering on top of
    /// it. Nothing sounds when the window's synthesizer cannot be reached —
    /// the tab is a reader of assets and has no synthesizer of its own.
    ///
    /// The sounding note highlights as it plays (his order 2026-08-11):
    /// <paramref name="setHighlight"/> is called with each note's index just
    /// as it starts sounding, <paramref name="clearHighlight"/> once when the
    /// run ends or is cut short — the caller supplies these because only it
    /// knows which control (and, for the row, which of its two staves; for
    /// spans, which span) the click came from.
    /// </summary>
    private void PlayPitches(IReadOnlyList<int> pitches, Action<int> setHighlight, Action clearHighlight)
    {
        if (pitches.Count == 0) return;
        Audition((player, token) => player.PlayMelodyAsync(pitches, AuditionNoteMs,
            AuditionChannel, AuditionVelocity, token, setHighlight), clearHighlight);
    }

    // One audition at a time, whatever it plays: even notes (PlayPitches) or timed notes (the
    // Play button's rhythm, D406 tenth amendment).
    private async void Audition(Func<SoundfontPlayer, CancellationToken, System.Threading.Tasks.Task> play, Action clearHighlight)
    {
        if (ResolveMainWindow() is not MainWindow mainWindow)
        {
            TraceLogger.LogInspectorEvent("TwelveToneRow",
                "Motivic Row Studio audition: no main window, so no synthesizer to play through.");
            clearHighlight();
            return;
        }

        StopAudition();
        _clearHighlight = clearHighlight;

        var cancellation = new CancellationTokenSource();
        _auditionCancellation = cancellation;

        var player = mainWindow.SharedSoundfontPlayer;
        try
        {
            await play(player, cancellation.Token);
        }
        catch (OperationCanceledException)
        {
            // A newer click took over; its own NoteOff sequence follows.
        }
        finally
        {
            if (ReferenceEquals(_auditionCancellation, cancellation))
            {
                _auditionCancellation = null;
                clearHighlight();
                _clearHighlight = null;
            }
            cancellation.Dispose();
        }
    }

    private void StopAudition()
    {
        var running = _auditionCancellation;
        _auditionCancellation = null;
        if (running == null) return;

        try { running.Cancel(); } catch (ObjectDisposedException) { }

        // The cancelled loop leaves its last NoteOn hanging — it is awaiting
        // the delay it never finishes — so the note is silenced here.
        if (ResolveMainWindow() is MainWindow mainWindow)
        {
            try { mainWindow.SharedSoundfontPlayer.AllNotesOff(); } catch { }
        }

        // The cancelled run's own highlight clears immediately rather than
        // waiting for its finally block to unwind, so a new click's audition
        // never has to share the staff with a stale highlight.
        _clearHighlight?.Invoke();
        _clearHighlight = null;
    }

    private void UserControl_Loaded(object sender, RoutedEventArgs e)
    {
        RefreshRowNameList();
        RestoreWorkingDivision();

        // The undo history starts from the tab as it first stands (D423).
        if (!_laneHistoryStarted)
        {
            _laneHistoryStarted = true;
            _laneHistory.Rebase(CaptureLaneState());
        }
    }

    /// <summary>
    /// The tab being brought forward refreshes the list. AvalonDock hides the
    /// content of an unselected document, so becoming visible is the tab being
    /// shown — this is the tab's equivalent of a window's Activated.
    /// </summary>
    private void UserControl_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is true) RefreshRowNameList();
    }

    private void OnSystemStoreChanged(object? sender, EventArgs e)
        => Dispatcher.BeginInvoke(new Action(RefreshRowNameList));

    /// <summary>
    /// Rebuilds the Row drop list from the two places Save writes rows: the
    /// loaded composition's resources and the system tone row store. The
    /// selection survives the rebuild when its row still exists — and its
    /// staves are RELOADED, since a row re-saved under the same name may
    /// carry different markers — while a selected row that was deleted
    /// clears the staves rather than leaving them showing a row that no
    /// longer stands under that name.
    ///
    /// Public because the 12 Tone Row Studio's Save calls it after writing a
    /// COMPOSITION-LOCAL row: the system store announces its own changes, a
    /// composition's resource collection does not. This is a re-read trigger,
    /// not a hand-off — the rows still come from the assets (D113).
    /// </summary>
    public void RefreshRowNameList()
    {
        string? selected = AtonalityRowNameList.SelectedItem as string;

        var names = new List<string>();
        var composition = ResolveActiveComposition();
        if (composition != null)
        {
            foreach (var entry in composition.Resources.EnumerateAll())
            {
                if (entry.Kind == ResourceKind.Melody && entry.Payload is ToneRowResource)
                    names.Add(entry.Id);
            }
        }
        names.AddRange(ToneRowAssetManager.Instance.GetAll()
            .Select(row => row.ResourceNameId));

        // Ordered by stem, then by the numeric suffix READ OFF the name (so
        // name_2 stands before name_10), names carrying no number first.
        string[] ordered = names
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(n => Dialogs.TwelveToneRowDialog.SplitNumericSuffix(n).Stem,
                     StringComparer.OrdinalIgnoreCase)
            .ThenBy(n => Dialogs.TwelveToneRowDialog.SplitNumericSuffix(n).Suffix ?? int.MinValue)
            .ThenBy(n => n, StringComparer.Ordinal)
            .ToArray();

        AtonalityRowNameList.ItemsSource = ordered;

        if (selected != null)
        {
            if (ordered.Contains(selected, StringComparer.Ordinal))
            {
                AtonalityRowNameList.SelectedItem = selected;
                LoadRowOntoStaves(selected);
            }
            else
            {
                LoadRowOntoStaves(null);
            }
        }
    }

    /// <summary>
    /// Brings a named saved row onto this tab: the Row list is re-read, the
    /// name selected in it, and the row loaded onto both staves. The Row
    /// Creation studio's edit-session Save calls this as it closes (his ruling
    /// 2026-08-08, D117) — "return me to the Motivic Atonality window with the
    /// edited tone row loaded into it."
    ///
    /// The list is re-read first because the row may have been saved under a
    /// name the list has never held. A name the assets do not hold clears the
    /// staves rather than leaving the previous row standing.
    /// </summary>
    public void ShowRow(string resourceNameId)
    {
        RefreshRowNameList();
        AtonalityRowNameList.SelectedItem = resourceNameId;
        LoadRowOntoStaves(resourceNameId);
    }

    /// <summary>
    /// Loads a saved row onto the two staves: the left staff takes the row
    /// and its point markers, the lower staff the same row and its span
    /// markers. The row comes back out of the tone row asset the name points
    /// to — its pitch classes at their stored octave placement, and the
    /// markers it carries (2026-08-05: the stored object IS the row; no note
    /// events are read). A name that resolves to nothing clears both staves
    /// rather than leaving the previous row standing under a name that no
    /// longer names it.
    /// </summary>
    private void LoadRowOntoStaves(string? resourceNameId, bool persist = true)
    {
        int[] pitches = Array.Empty<int>();
        RowMarker[] markers = Array.Empty<RowMarker>();

        var row = ResolveSavedToneRow(resourceNameId);
        if (row != null)
        {
            pitches = row.MidiPitches();
            markers = row.Markers.IsDefaultOrEmpty
                ? Array.Empty<RowMarker>()
                : row.Markers.ToArray();
        }

        _currentPitches = pitches;

        AtonalityRowStaff.SeriesPitches = pitches;
        AtonalityRowStaff.Markers = markers;
        AtonalityRowStaff.SelectedPointMarker = null;

        AtonalitySpanStaff.SeriesPitches = pitches;
        AtonalitySpanStaff.Markers = markers;
        AtonalitySpanStaff.ReferenceSeriesPitches = pitches;

        // A different row means different spans, so every count starts over.
        RefreshSpanFieldNumbers();

        SetLoadEditButtonState(row != null);

        TraceLogger.LogInspectorEvent("TwelveToneRow", row == null
            ? (string.IsNullOrEmpty(resourceNameId)
                ? "Motivic Row Studio: no row picked - both staves cleared."
                : $"Motivic Row Studio: no saved tone row named '{resourceNameId}' - both staves cleared.")
            : $"Motivic Row Studio loaded '{resourceNameId}': {pitches.Length} notes, "
              + $"{markers.Count(m => m.Kind == RowMarkerKind.Point)} point marker(s), "
              + $"{markers.Count(m => m.Kind == RowMarkerKind.Span)} span(s).");

        // A row picked is no undo step (D423): an undo does not take a row back. Clear
        // and its undo load the row themselves and save once afterwards (D406
        // thirteenth amendment).
        if (persist) PersistWorkingDivision(recordStep: false);
    }

    /// <summary>
    /// The Load/Edit button (his order 2026-08-10, D129, replacing the deleted
    /// EditRowInRowCreationButton): the row now on the staves is put into the
    /// 12 Tone Row Studio's piano roll and marker lane, ready to edit — the studio
    /// opens when it is not open, and it asks first when it already holds a
    /// series. Nothing is written to the assets: the edited row reaches them only
    /// through the studio's Save button.
    ///
    /// Reachable only when a row is loaded — <see cref="SetLoadEditButtonState"/>
    /// turns off hit-testing in the "Load" state, so the button cannot be clicked
    /// then. The no-row guard below is kept anyway, cheap insurance against the
    /// two states ever falling out of step.
    /// </summary>
    private void LoadEditRowButton_Click(object sender, RoutedEventArgs e)
    {
        var row = ResolveSavedToneRow(AtonalityRowNameList.SelectedItem as string);
        if (row == null)
        {
            TraceLogger.LogInspectorEvent("TwelveToneRow",
                "Edit Row: the Motivic Row Studio tab holds no row.");
            return;
        }

        if (ResolveMainWindow() is not MainWindow mainWindow)
        {
            TraceLogger.LogInspectorEvent("TwelveToneRow",
                "Edit Row: no main window to open the 12 Tone Row Studio from.");
            return;
        }

        mainWindow.OpenTwelveToneRowStudio().LoadSavedRowForEditing(row);
    }

    /// <summary>
    /// The New button (his order 2026-08-16): opens the 12 Tone Row Studio with
    /// an empty roll so a row can be built from nothing. Before this the only
    /// route from this tab to that studio was Edit, which needs a saved row in
    /// hand, so there was no way to reach it for a NEW one.
    ///
    /// Acts on no row: the Row list and both staves are left as they stand. The
    /// studio does the asking when it is already holding a series.
    /// </summary>
    private void NewRowButton_Click(object sender, RoutedEventArgs e)
    {
        if (ResolveMainWindow() is not MainWindow mainWindow)
        {
            TraceLogger.LogInspectorEvent("TwelveToneRow",
                "New Row: no main window to open the 12 Tone Row Studio from.");
            return;
        }

        mainWindow.OpenTwelveToneRowStudio().BeginNewRow();
    }

    /// <summary>
    /// The Load/Edit button's two states (D129). No row loaded: reads "Load," no
    /// border, transparent background, not hit-testable and not focusable — it
    /// acts as plain text, exactly as ordered ("it should just look like and act
    /// like a label"). A row loaded: reads "Edit," gains its passive-gray border,
    /// and becomes a real button whose word lights when the pointer enters it.
    ///
    /// Hit testing is what carries that highlight rule (D133): the PhraseWordButton
    /// style lights the label on IsMouseOver, and turning hit testing OFF in the
    /// inert state means IsMouseOver never becomes true there — so the "nothing
    /// should happen when the mouse pointer enters it" half of D129 needs no
    /// separate guard, and the two rules cannot fall out of step.
    /// </summary>
    private void SetLoadEditButtonState(bool rowLoaded)
    {
        LoadEditRowButton.Content = rowLoaded ? "Edit" : "Load";
        LoadEditRowButton.BorderThickness = new Thickness(rowLoaded ? 1 : 0);
        LoadEditRowButton.IsHitTestVisible = rowLoaded;
        LoadEditRowButton.Focusable = rowLoaded;
        LoadEditRowButton.Cursor = rowLoaded ? Cursors.Hand : Cursors.Arrow;
    }

    private void HelpButton_Click(object sender, RoutedEventArgs e)
        => Help.HelpService.Show("motivic-tone-row", Window.GetWindow(this));

    /// <summary>
    /// The saved tone row a name points at, looked for where the Save button
    /// puts it: the loaded composition's resources when there is one, else the
    /// system-wide tone row store.
    /// </summary>
    private ToneRowResource? ResolveSavedToneRow(string? resourceNameId)
    {
        if (string.IsNullOrWhiteSpace(resourceNameId)) return null;

        var composition = ResolveActiveComposition();
        if (composition != null)
        {
            foreach (var entry in composition.Resources.EnumerateAll())
            {
                if (entry.Kind == ResourceKind.Melody && entry.Id == resourceNameId
                    && entry.Payload is ToneRowResource local)
                    return local;
            }
        }

        return ToneRowAssetManager.Instance.Get(resourceNameId);
    }

    private MainWindow? ResolveMainWindow() => Window.GetWindow(this) as MainWindow;

    /// <summary>
    /// The composition now loaded, or null when none is. Resolved through the
    /// main window's piano roll, the same way the Assets panel does.
    /// </summary>
    private Composition? ResolveActiveComposition()
    {
        var mainWindow = ResolveMainWindow();
        if (mainWindow == null) return null;
        return (mainWindow.pianoRollView?.DataContext as ViewModels.PianoRollViewModel)?.Composition;
    }

    // ------------------------------------------------------------------ the rhythm staff (slice 3)

    /// <summary>What the row keypad's keys do to the rhythm staff; see <see cref="Controls.RowKeypad"/>.</summary>
    private readonly Controls.RowKeypad _rowKeypad;

    /// <summary>The bars the rhythm staff shows — the caller's list, grown and trimmed by the stream.</summary>
    private List<Measure> _rhythmMeasures = new();

    /// <summary>The sequence written out on the rhythm staff, or null before any is.</summary>
    private SpanSequenceRecord? _rhythmSequence;

    /// <summary>
    /// "Apply Rhythm" (slice 3, 2026-10-22): the span's notes — its motifs and any
    /// rows dropped in, in span order, read in its direction of play — written out on
    /// the rhythm staff as even quarters in 4/4 (<see cref="Services.Notation.RowRhythmBars"/>)
    /// for the row keypad to work on. The written bars replace the staff's bars as one
    /// step on the tab's history, which an undo takes back (D423 second amendment); the
    /// staff's edits go onto that history too. Nothing is saved yet: the
    /// written rhythm lives in the tab until another span is written out, Clear, or the
    /// tab closes.
    /// </summary>
    private void WriteOutSequenceAsRhythm(SpanSequenceRecord sequence)
    {
        var pitches = PitchesOf(sequence);
        if (pitches.Count == 0)
        {
            TraceLogger.LogInspectorEvent("TwelveToneRow",
                $"Apply Rhythm: {DisplayName(sequence)} holds no notes, so nothing was written out.");
            return;
        }

        // The bars before are kept, so an undo puts them back (D423 second amendment).
        // The shared history is no longer told of a new document: that emptied the piano
        // roll's history (the fault D423's first amendment found).
        var rhythmBefore = CurrentRhythmBars();
        _rhythmSequence = sequence;
        _rhythmMeasures = Services.Notation.RowRhythmBars.FromPitches(pitches);
        RhythmStaff.EditDocument = _rhythmMeasures;
        RhythmStaff.SetSource(_rhythmMeasures, 0);
        UpdateRhythmReadout();

        TraceLogger.LogInspectorEvent("TwelveToneRow",
            $"Apply Rhythm: {DisplayName(sequence)} written out on the rhythm staff — {pitches.Count} note(s) "
            + $"as quarters in {_rhythmMeasures.Count} bar(s), read {(sequence.IsPlayReversed ? "reversed" : "forward")}.");
        PersistWorkingDivision($"{DisplayName(sequence)} written out on the rhythm staff", rhythmBefore: rhythmBefore);
    }

    /// <summary>Clear (D406): the rhythm staff empty, its readout back to its first
    /// line, and a fresh empty list of bars for its edits.</summary>
    private void ClearRhythmStaff()
    {
        _rhythmSequence = null;
        _rhythmMeasures = new List<Measure>();
        RhythmStaff.EditDocument = _rhythmMeasures;
        RhythmStaff.SetSource(_rhythmMeasures, 0);
        UpdateRhythmReadout();
    }

    private void UpdateRhythmReadout()
    {
        if (RhythmReadout == null) return;
        if (_previewSpan != null && RhythmStaff.IsPreviewing)
        {
            RhythmReadout.Text = $"{DisplayName(_previewSpan)} playing, shown as even quarters · {RhythmStaff.RenderedNoteCount} notes in {RhythmStaff.MeasureCount} bars";
            return;
        }
        if (_rhythmSequence == null || _rhythmMeasures.Count == 0)
        {
            RhythmReadout.Text = "No span written out — right-click a span in the lane above and choose Apply Rhythm.";
            return;
        }
        string selected = RhythmStaff.SelectionCount > 1
            ? $"selected {RhythmStaff.SelectionCount} notes"
            : RhythmStaff.SelectedNote is ZyNote n
            ? $"selected {Services.Notation.StaffPitchGeometry.MidiName(n.MidiNoteNum)} bar {n.MeasureNumber}, {RhythmStaff.SelectedWrittenLength?.Description ?? "?"}"
            : RhythmStaff.SelectedRest is ZyRest r
            ? $"selected {(Services.Editing.StreamPush.IsArtifact(r) ? "artifact" : "rest")} bar {r.MeasureNumber}, {ChrononTime.ToMetricLength(r.MetricChronons ?? 0UL).Description}"
            : "nothing selected";
        string source = _spanSequences.Contains(_rhythmSequence)
            ? DisplayName(_rhythmSequence)
            : string.IsNullOrWhiteSpace(_rhythmSequence.Name) ? "a deleted span" : $"“{_rhythmSequence.Name}”, deleted";
        RhythmReadout.Text = $"{source} · {RhythmStaff.RenderedNoteCount} notes in {RhythmStaff.MeasureCount} bars · {selected}";
    }

    /// <summary>
    /// The tab's own keys, while the keyboard is in the tab and not in a text box (which
    /// keeps its own Ctrl+Z):
    /// <list type="bullet">
    /// <item>Ctrl+Z and Ctrl+Shift+Z (his order 2026-11-01, D423): the tab's undo and redo
    /// — "Undo has not been implemented for this window. Do that now." — over the lane and
    /// the rhythm staff alike, wherever in the tab the keyboard stands (second
    /// amendment).</item>
    /// <item>Delete with a motif selected in an open span (D406 eighth amendment): the
    /// motif goes as its menu's Delete motif takes it — with no box since the ninth
    /// amendment: "When we delete a motif from a span, we do not need the warning box. It
    /// can just be deleted." Ctrl+Z brings it back. Not while the keyboard is in the
    /// rhythm staff, whose Delete takes its notes.</item>
    /// </list>
    /// </summary>
    private void RowStudio_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Handled) return;
        if (Keyboard.FocusedElement is System.Windows.Controls.Primitives.TextBoxBase) return;

        if (e.Key == Key.Z && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) RedoTabStep();
            else UndoTabStep();
            e.Handled = true;
            return;
        }

        if (RhythmStaff.IsKeyboardFocusWithin) return;
        if (e.Key != Key.Delete || Keyboard.Modifiers != ModifierKeys.None) return;
        // A selected motif or a selected row (his report 2026-11-06, "I can't delete a row
        // from a span": rows had no selection and no menu).
        if (_selectedSpanButton is not Button button || button.Tag is not (SpanSequenceEntry or DroppedRowEntry)) return;
        if (SequenceOf(button) is null) return;
        e.Handled = true;
        DeleteSpanFromSequence(button);
    }

    // The staff's own keys while the keyboard is in it: Delete through the keypad's list
    // (D390 fifth amendment); Up and Down move the selected note a semitone (D388 seventh
    // amendment), and with nothing selected they are left to scroll the staff. Ctrl+Z and
    // Ctrl+Shift+Z are the tab's since D423's second amendment, answered before this. The
    // K key, the numpad and the palette letters reach the keypad through KeypadShortcut
    // from anywhere in the tab, as in every host.
    private void RhythmStaff_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Handled) return;
        if (e.Key == Key.Delete)
        {
            _rowKeypad.DeleteSelected();
            e.Handled = true;
        }
        else if ((e.Key == Key.Up || e.Key == Key.Down) && Keyboard.Modifiers == ModifierKeys.None
                 && RhythmStaff.SelectionCount > 0)
        {
            RhythmStaff.NudgeSelectedPitch(e.Key == Key.Up ? 1 : -1);
            e.Handled = true;
        }
    }

    // ------------------------------------------------------------------ IKeypadHost (D175, D392)

    /// <inheritdoc/>
    public bool IsKeypadAvailable => RhythmKeypadToggle != null && RhythmKeypadPopup != null;

    /// <summary>D175: the K key opens the pad above its toggle and leaves an open pad where it is.</summary>
    public void OpenKeypad()
    {
        try
        {
            if (RhythmKeypadToggle == null || RhythmKeypadPopup == null || RhythmKeypadPopup.IsOpen) return;
            RhythmKeypadToggle.IsChecked = true;
        }
        catch { }
    }

    /// <summary>D541 fourth amendment (a piano-roll order, program-wide): K with the pad open shuts it, as its lit toggle does.</summary>
    public void CloseKeypad()
    {
        try
        {
            if (RhythmKeypadToggle == null || RhythmKeypadPopup?.IsOpen != true) return;
            RhythmKeypadToggle.IsChecked = false;
        }
        catch { }
    }

    /// <inheritdoc/>
    public bool IsKeypadOpen => RhythmKeypadPopup?.IsOpen == true;

    /// <inheritdoc/>
    public System.Windows.Controls.Primitives.Popup? HostedKeypadPopup => RhythmKeypadPopup;

    /// <summary>D392: another window's keypad takes over; this pad carries no mode to keep.</summary>
    public void SetKeypadAsideForHandoff()
    {
        try { if (RhythmKeypadToggle != null) RhythmKeypadToggle.IsChecked = false; }
        catch { }
    }

    /// <summary>D175 second part: the numpad and the palette letters reach the row keypad from anywhere in the tab.</summary>
    public bool TryExecuteKeypadKey(KeypadKey key)
    {
        try { return _rowKeypad.TryExecute(key); }
        catch { return false; }
    }
}
