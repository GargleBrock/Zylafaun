using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;
using Zylafaun.Models.Theory;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Serialization;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Views
{
    /// <summary>
    /// The composition Sketch surface (sketch-first workflow: form first, then
    /// expression curves + dropped fragment assets — see
    /// "Design, etc/AESTHETIC_REGIONS_MODEL.md" §8–§9).
    /// The strip holds TIMELINE MEMBERS: loose sections plus DIVISIONS, the
    /// major grouping units (2026-07-13 ruling B5). A division renders closed
    /// as a single plate (name + section count, thin inner frame; no weight of
    /// its own — its length is its sections' sum).
    ///
    /// SECTIONS NEST (B5 amendment, 2026-07-29): a section may hold sections
    /// of its own, to <see cref="FormSection.MaxNestingDepth"/> levels.
    /// Divisions do NOT nest — the amendment gave nesting to sections alone.
    /// A parent section KEEPS ITS OWN WEIGHT and its subsections' weights are
    /// shares within it, so editing a subsection never moves the parent; that
    /// is the opposite of a division, which takes its sections' sum. A section
    /// holding subsections is marked like a division — a thin inner frame line
    /// — and carries its subsection count across the top of its upper portion,
    /// keeping its name row, its lanes and its bottom lane.
    ///
    /// Double-click opens a container — a division, or a section (an empty one
    /// too: that is how subsections are begun). The strip then shows ONLY that
    /// container's own sections, all editing works inside, and palette drops
    /// land in it; the control lane's Close button or a double-click on empty
    /// background goes back up ONE level, so closing out of a nest returns to
    /// the parent's level rather than to the whole timeline.
    /// In Inventio mode a SHIFT-CLICK selects the contiguous run of
    /// sections from the anchor (the last plain-clicked section) through the
    /// clicked one — divisions interrupt the run — and opens the grouping
    /// menu: Place in division / Place in section / Remove &amp; place right /
    /// Remove &amp; place left / Delete (inapplicable items disabled by
    /// context).
    /// Blocks keep right-angle corners and absolute widths (RelativeWeight ×
    /// the zoom scale, floored by the minimum-width setting). Block edges map to
    /// time from the beginning of the piece; the fifth-of-strip cap binds ONLY
    /// the whole-timeline W-zoom. Resizing a section — right-edge drag,
    /// Ctrl+W + wheel, or the weight slider — moves its RIGHT edge only.
    /// Mouse wheel: W = zoom around the selected section, Ctrl+W =
    /// stretch/compress it at its right edge (authoring), Shift+W = uniform
    /// visual scale of the whole strip content (text included; floor = the
    /// scale where everything fits the viewport, ceiling = 1.0, the fixed
    /// authored appearance), Q = scroll
    /// horizontally. A lane above the blocks carries each section's TITLE and
    /// its percentage take of the whole sketch; cumulative percent marks run
    /// under the blocks. Delete removes the selected section; clicking
    /// outside the timeline deselects.
    ///
    /// The palette (2026-07-12 rework): TWO palettes hosted in one parent
    /// control, switched by the Form Templates / Custom Build mode toggle on
    /// the control lane. Form Templates = a combo box of stock forms; picking
    /// one APPENDS its section template to the timeline — any number of forms
    /// may be added, the same form repeatedly (multiple-forms rule,
    /// 2026-07-27). Custom Build = named BUTTONS in the
    /// monophony-studio style (117×21 black name plates) that replace both
    /// the old form-element squares and the single-attribute elements. Each
    /// button carries an
    /// attribute — its fixed time shape plus an atom list, built manually in
    /// the AttributeDefinitionControl one atom at a time into a pending list —
    /// and its face shows the first atom's name, the atom count, and
    /// the time shape's curve glyph. Dropped on the strip, a button CREATES a
    /// section carrying its WHOLE attribute in one prepared time-span lane
    /// (ruling A18); dropped on an existing section, it puts that attribute
    /// there (upper portion = a prepared lane; bottom lane = the global
    /// parameters).
    /// Every section carries a name field plus a dropdown of the form
    /// section names (first entry Custom = free naming; one single enum).
    ///
    /// Section internals: each section has a 30 px BOTTOM LANE, delineated
    /// by a line at its top: attributes there are unordered and apply to the
    /// WHOLE section (its global parameters). An attribute in the UPPER
    /// portion applies to less than the whole section: it lives in a lane
    /// running the section's width, an element carrying its NAME showing its
    /// position with bars marking its time domain (vertical end lines; green
    /// when flush at a section edge). Drag the element left or right to set its
    /// position; with an attribute selected, the plain mouse wheel extends or
    /// contracts the bars (independent ends, neighbor stops, full-span offer to
    /// move to the global parameters). Double-clicking a placed attribute — in
    /// a lane or in the bottom lane — opens it on the attribute definition
    /// control, which is where the atoms inside it are read and changed
    /// (ruling A18). Clicking a lane selects it (Shift-click
    /// multi-selects); the lanes' right-click menu offers "Merge selected
    /// lanes" when the selected lanes' attribute time domains do not overlap.
    /// </summary>
    public partial class SketchView : UserControl, Help.HelpCard.IHelpCardHost
    {
        // Same border colors as StructuralTimelinePaletteItem (UI parallelism).
        private static readonly SolidColorBrush NormalBorderBrush = new(Color.FromRgb(0x5A, 0x5A, 0x5A));
        private static readonly SolidColorBrush HoverBorderBrush = new(Color.FromRgb(0x02, 0xD1, 0xD4));
        private static readonly SolidColorBrush SelectedBorderBrush = new(Color.FromRgb(0x5E, 0xFC, 0xFF));
        private static readonly SolidColorBrush DropIndicatorBrush = new(Color.FromRgb(0x02, 0xD1, 0xD4));
        private static readonly SolidColorBrush BlockFillBrush = new(Color.FromRgb(0x0A, 0x0A, 0x0A));
        private static readonly SolidColorBrush DimTextBrush = new(Color.FromRgb(0x9A, 0x9A, 0x9A));

        // Category letter colors, matching the chant palette's four-way scheme.
        private static readonly SolidColorBrush NeutralBrush = Brushes.White;
        private static readonly SolidColorBrush InitialBrush = new(Color.FromRgb(0x8B, 0xC3, 0x4A));
        private static readonly SolidColorBrush MedialBrush = new(Color.FromRgb(0x42, 0xA5, 0xF5));
        private static readonly SolidColorBrush TerminalBrush = new(Color.FromRgb(0xFF, 0xA7, 0x26));
        private static readonly SolidColorBrush ConnectiveBrush = new(Color.FromRgb(0xAB, 0x47, 0xBC));

        // Both percentages in the lane above the blocks — each member's share
        // and the cumulative percent at each juncture. Plain white since
        // 2026-07-28 (his ruling); they were the teal highlight color before.
        private static readonly SolidColorBrush PercentMarkBrush = Brushes.White;

        // The teal highlight — the same as the chant timeline's percentage
        // indicator (TimelineNodeControl). Still used by the opened division's
        // control lane for its section count.
        private static readonly SolidColorBrush HighlightTextBrush = new(Color.FromRgb(0x02, 0xD1, 0xD4));

        // A block's separator line, and the fill a drop target takes under a
        // palette button being dragged.
        private static readonly SolidColorBrush LaneLineBrush = new(Color.FromRgb(0x3A, 0x3A, 0x3A));
        private static readonly SolidColorBrush LaneHoverFill = new(Color.FromArgb(0x18, 0x02, 0xD1, 0xD4));

        private const string MoveDataFormat = "Zylafaun.Sketch.MoveSection";
        // Pulling a section OUT of the container holding it — a different drag
        // from an ordinary reorder, because the level it lands in is not the
        // level it started in.
        private const string PullOutDataFormat = "Zylafaun.Sketch.PullOutSection";
        private const string PaletteButtonDragFormat = "Zylafaun.Sketch.PaletteButton";
        private const double DragThreshold = 3.0;
        private const double BlockPadding = 4.0;
        private const double ResizeEdgeZone = 6.0;

        // Absolute layout: a block is RelativeWeight × the zoom scale wide, so the
        // first drop lands at a decent size (a full-weight section = 250 px) and
        // the strip fills out drop by drop.
        private const double DefaultPixelsPerWeight = 250.0;
        private const double MinPixelsPerWeight = 30.0;
        private const double ZoomWheelFactor = 1.1;
        private const double WeightWheelFactor = 1.05;
        // The lane BELOW the blocks. It held the cumulative percent marks until
        // 2026-07-28, when he moved those up into the lane above and ruled that
        // this one stays in the layout, empty.
        private const double PercentStripHeight = 14.0;
        // The lane ABOVE the blocks. It carries BOTH percentages now: each
        // member's share of the level, centered over its block, and the
        // cumulative percent at each juncture, centered on the boundary.
        private const double TitleLaneHeight = 18.0;

        // How far the two sides slide apart around the insertion point while a
        // section is dragged over the strip.
        private const double InsertGap = 22.0;

        // The floating copy of a block being carried out of its container, and
        // how far down the block left behind is faded while it is being carried.
        private const double CarryGhostOpacity = 0.55;
        private const double CarriedBlockOpacity = 0.3;

        // A block's asset lane at its bottom (30 px, per the 2026-07-11 spec),
        // where the asset buttons for the assets applied to the member stand
        // (D461), and the least room left above it for the name row.
        private const double AttrBottomLaneHeight = 30.0;
        private const double AttrLaneHeight = 22.0;
        // Widest an asset button is drawn before its name is truncated with
        // an ellipsis (ruling A18 — "truncated as necessary").
        private const double MaxAttributeNameWidth = 120.0;

        // The section name row's fixed parts. The KIND COMBO keeps one width
        // whatever the section's width is, so it — with the smallest name box
        // worth showing — sets how narrow a section may be drawn (user ruling
        // 2026-07-28). Narrower content than that is reached by scrolling, not
        // by squeezing the row.
        private const double KindComboWidth = 78.0;
        private const double KindComboGap = 4.0;
        private const double NameBoxMinWidth = 46.0;
        private const double NameRowSideMargin = 4.0;

        /// <summary>
        /// The narrowest a SECTION block may be drawn: its name row's fixed
        /// combo, the gap before it, the smallest useful name box, the row's
        /// margins, and the block's own 1px border each side.
        /// </summary>
        private const double MinSectionWidthForNameRow =
            NameRowSideMargin * 2 + NameBoxMinWidth + KindComboGap + KindComboWidth + 2;

        // The opened container's CONTROL LANE (his name for it, 2026-07-28): it
        // rides between the bottoms of the sections and the bottom of the
        // container's bounding rectangle, and carries the container's name, its
        // section count, and the Close button.
        private const double ContainerControlLaneHeight = 22.0;
        private const double ContainerFrameInset = 1.0;
        // How long a double-clicked container takes to widen out to the strip
        // before its sections appear inside it (user ruling 2026-07-28). The
        // duration is not fixed: it comes from the LONGEST distance either edge
        // has to travel to reach its side of the strip, divided by this speed,
        // so both edges arrive together and a short move is not made to crawl.
        // The floor and ceiling keep a very short move from looking like a jump
        // and a very long one from feeling slow.
        private const double ContainerOpenPixelsPerSecond = 620.0;
        private const double ContainerOpenMinSeconds = 0.34;
        private const double ContainerOpenMaxSeconds = 1.15;
        // His orders of 2026-08-21: the widening takes HALF the time the
        // distance rule above gives, and the dissolve into the rebuilt strip —
        // the member's contents, or its empty outline — runs DURING the
        // widening, not after it, so that half is the whole of an opening.
        // Closing still contracts over the full distance time.
        private const double ContainerOpenWidenShare = 0.5;

        // The band across the top of a section block that holds sections of its
        // own, carrying how many it holds. The lanes below it are pushed down by
        // exactly this much, so the count never sits over a lane.
        private const double SubsectionCountBandHeight = 12.0;

        static SketchView()
        {
            NormalBorderBrush.Freeze();
            HoverBorderBrush.Freeze();
            SelectedBorderBrush.Freeze();
            DropIndicatorBrush.Freeze();
            HighlightTextBrush.Freeze();
            BlockFillBrush.Freeze();
            DimTextBrush.Freeze();
            InitialBrush.Freeze();
            MedialBrush.Freeze();
            TerminalBrush.Freeze();
            ConnectiveBrush.Freeze();
            LaneLineBrush.Freeze();
            LaneHoverFill.Freeze();
        }

        // Palette mode: Form Templates (true) or Custom Build (false) — two
        // palettes hosted in the same parent control, switched by the toggle.
        private bool _formTemplateMode;

        // Guards the programmatic combo-selection reset after each template
        // load (the reset is what lets the same form be picked again).
        private bool _templateComboUpdating;

        // The custom form under construction: an ordered list of timeline
        // members — loose sections and divisions (one grouping level,
        // 2026-07-13 ruling).
        private FormDefinition? _customForm;

        // Single selection: a section or a division — the properties panel's
        // target and the zoom anchor.
        private FormTimelineMember? _selected;

        // Non-empty while a CONTAINER is opened (double-click on its block): the
        // strip shows ONLY that container's own sections and hides every other
        // timeline member. Closed by the control lane's Close button or a
        // double-click on empty strip background.
        //
        // A container is a DIVISION (showing its sections) or a SECTION
        // (showing its subsections — B5 amendment, 2026-07-29). Because
        // sections nest, this is a PATH rather than a single member: it runs
        // outermost first, innermost last, and closing pops ONE level so the
        // parent's level comes back rather than the whole timeline.
        private readonly List<FormTimelineMember> _openPath = new();

        /// <summary>
        /// True while the strip shows the composition itself — one block at the top
        /// level (D438 and its first amendment). False once the composition has been
        /// opened and its top-level members are shown; the open path then runs below
        /// that, exactly as before.
        /// </summary>
        private bool _atComposition = true;

        /// <summary>The innermost opened container, or null at the top level.</summary>
        private FormTimelineMember? OpenedContainer =>
            _openPath.Count > 0 ? _openPath[^1] : null;

        /// <summary>
        /// Which level the strip is showing: 1 at the top of the timeline, one
        /// more for every container opened. A container may only be opened
        /// while its own contents would stand no deeper than
        /// <see cref="FormSection.MaxNestingDepth"/>.
        /// </summary>
        private int CurrentLevelDepth => _openPath.Count + 1;

        /// <summary>
        /// How the timeline was being viewed at the moment a container was
        /// double-clicked: the W-zoom magnification, the Shift+W scale, and how
        /// far the strip was scrolled. Opening a container replaces all three
        /// (its sections are widened to fill the strip), so closing it puts
        /// them back and the level it was opened from returns exactly as it was
        /// — his ruling of 2026-07-28.
        /// </summary>
        private readonly record struct TimelineViewState(
            double ZoomMagnification, double VisualScale, double ScrollOffset);

        // One kept view per entry in _openPath, pushed and popped with it, so
        // closing out of a nest restores each level on the way back down.
        private readonly List<TimelineViewState> _viewBeforeOpen = new();

        // The opened container's frame and its control lane. Both are held over
        // the part of the canvas the strip is showing, so the lane's Close
        // button never scrolls out of sight — see PinContainerFrameToTheStrip.
        private Border? _openedContainerFrame;
        private DockPanel? _openedContainerControlLane;

        // Contiguous multi-selection for the grouping menu (Custom Build mode):
        // a plain click sets the anchor; a shift-click selects every section
        // from the anchor through the clicked section (a division inside the
        // span interrupts it — a selected set holds sections only) and opens
        // the four-item grouping menu.
        private readonly List<FormSection> _selectedSet = new();
        private FormSection? _selectionAnchor;

        private Point _dragStartPoint;
        private bool _dragArmed;
        private Rectangle? _dropIndicator;

        // Shift-press on a section arms the pull-out drag AND stands as the
        // grouping gesture: move the pointer and the section is picked up;
        // release it where it was pressed and the grouping menu opens instead.
        private FormSection? _shiftPressedSection;
        private Point _shiftPressPoint;

        // The pull-out drag in progress: the section being carried, the
        // container it is being taken out of (null = it started at the top
        // level, where the drag is a reorder), the view state kept so a
        // cancelled carry puts the container back the way it stood, and the
        // floating semi-transparent copy of the block.
        private FormSection? _carriedSection;
        private FormTimelineMember? _carriedFrom;
        private TimelineViewState? _carryViewBefore;
        private bool _carryDropped;
        private Image? _carryGhost;

        // The composition whose sketch this surface is editing. The sketch is
        // part of the composition (ruling A19): _customForm IS
        // _composition.SketchForm, edits mutate it in place, and the
        // composition's own save carries it. Null = no composition loaded —
        // the NoCompositionGate covers the surface.
        private Composition? _composition;

        // The button palette: each button is an attribute (a fixed time shape
        // plus an atom list), built manually in the AttributeDefinitionControl.
        // Session-local for now — saved and starter palettes may come later.
        private readonly ObservableCollection<PaletteButtonDefinition> _paletteButtons = new();

        // The assets whose function lanes are open under the timeline (D461): an
        // asset's lane appears only when the asset is opened, and only if it has a
        // curve. View state for this session; never saved.
        private readonly HashSet<ZyAttribute> _openAssets = new(ReferenceEqualityComparer.Instance);

        // Pixels per unit of weight, RECOMPUTED at every rebuild: the level
        // shown is always laid out so that it FILLS the strip (ruling D55), so
        // this is the fill scale times the W-zoom magnification below, never a
        // value that outlives a rebuild. The minimum block widths can push the
        // line past the strip; nothing can leave it short of one.
        private double _pixelsPerWeight = DefaultPixelsPerWeight;

        // W + wheel. 1.0 = the line exactly fills the strip, which is the
        // resting state and the FLOOR — compressing below it would open a gap
        // between an end block and the strip's side, which ruling D44 forbids
        // and D55 now makes impossible. Above 1.0 the line is magnified and
        // the strip scrolls; that is unlimited, as D44 has it.
        private double _zoomMagnification = 1.0;

        private double _minSectionWidth = 48.0;

        // Shift+W visual scale: a uniform LayoutTransform over the whole strip
        // content — blocks, labels, lanes, marks shrink together in BOTH
        // directions, the shrunken whole sitting vertically centered in the
        // strip (the scrollbar belongs to the ScrollViewer and never scales).
        // 1.0 = the fixed authored appearance and the CEILING; the floor is
        // the scale at which the whole content fits the viewport. Widths lay
        // out against the viewport DIVIDED by this scale (so the content spans
        // the strip exactly at the floor); heights lay out at the raw viewport
        // and shrink with the transform. Mouse positions read relative to
        // TimelineCanvas or a block are already in canvas units — WPF inverts
        // the transform — so only viewport sizes and scroll offsets need
        // explicit conversion.
        private double _visualScale = 1.0;
        private readonly ScaleTransform _visualScaleTransform = new(1.0, 1.0);
        // One Inspector line when Shift+W is refused because the content
        // already fits at full size — without it the gesture reads as dead.
        private bool _scaleFitRefusalLogged;

        // Base (un-slid) canvas positions of the current layout, so the drag-over
        // slide-apart and its restore never accumulate drift, and the insertion
        // index stays stable while the sides are apart.
        private readonly List<(Border block, double baseLeft)> _layoutBlocks = new();
        private readonly List<(TextBlock mark, double baseLeft, double boundaryX)> _layoutMarks = new();

        // Title-lane groups ("A 25%") by block, for the live tracking during a
        // right-edge drag: each group re-centers on its block and its percentage
        // recomputes as the width changes.
        private readonly List<(TextBlock group, Run percentRun, Border block, FormTimelineMember member)> _shareMarks = new();

        // Right-edge weight stretching — of any member, section or division
        // alike, since every member has its own length claim (D54, D55).
        private bool _resizing;
        private bool _resizeLeftEdge;
        private double _resizeStartX;
        private double _resizeStartWidth;
        private double _resizeStartLeft;
        private FormTimelineMember? _resizeMember;

        // The blocks on the SQUEEZED side of an edge drag (D203: dragging the
        // right edge squeezes the members to the right, the left edge those to
        // the left), in left-to-right order, each with where it stood at the
        // grab and the seam between it and the block before it — the seams are
        // BlockPadding gaps and are preserved; only widths scale.
        private readonly List<(Border block, FormTimelineMember member,
            double left, double width, double gapBefore)> _resizeSqueezed = new();
        private double _resizeSqueezedWidthAtGrab;
        private double _resizeSqueezedMinWidth;
        private double _resizeDraggedGapBefore;

        // Reordering an existing block by drag (sections and divisions alike).
        private Point _blockDragStart;
        private FormTimelineMember? _blockDragMember;

        // Guards programmatic panel updates against feeding back into the model.
        private bool _propsUpdating;

        // True while a double-clicked container is widening out to the strip, so
        // a second double-click cannot start the animation again over itself.
        private bool _containerOpening;

        // The right edge the canvas will have, so a percent mark centered on the
        // last block's edge is not cut off by it.
        private double _percentMarkRightLimit = double.PositiveInfinity;

        // The sketch shown in the 3D Navigator as a sheaf tree. One instance per
        // bound composition, rebuilt in place as the sketch is built, so the
        // Navigator refreshes without re-framing its camera. Null until the
        // sketch first holds a member — an empty sketch has no tree.
        private SketchFormTreeRoot? _navigatorTreeRoot;

        public SketchView()
        {
            InitializeComponent();
            ButtonPaletteStrip.ItemsSource = _paletteButtons;
            // The Form Templates list is a house DropList (D491 first amendment); it no
            // longer takes the ChevronComboBox style, which drew it as a combo box still
            // (found 2026-11-26, D484 fourteenth amendment's picture).
            PopulateTemplateCombo();
            HelpCardsHidden = Services.Settings.HelpCardVisibility.IsHiddenFor(HelpCardSettingKey);
            ApplyHelpCardsButtonState();
            // "Add attribute to Palette": the control builds the attribute and knows
            // nothing of palettes; making a palette button out of it is this view's
            // business. The palette takes every attribute, so nothing is refused here.
            // Local (D469) is what raises AttributeDefined: the attribute joins the
            // composition's local palette, saved with it.
            AttributeDefiner.AttributeDefined += (_, handover) => AddToLocalPalette(handover.Attribute);
            // The control's OK (after an accepted submit) and Cancel both ask to be
            // put away; here that is hiding it, the same as the toggle that shows it.
            AttributeDefiner.CloseRequested += (_, __) =>
                AttributeDefiner.Visibility = Visibility.Collapsed;
            // Add Asset (D447 first amendment): the asset definition control of
            // Composition Initialization, in its own drop bar centered in the free
            // area. Its asset goes onto the palette as New Button's does; its OK and
            // Cancel roll the bar shut, and a shut bar leaves the free area empty.
            AssetDefiner = new AttributeDefinitionControl
            {
                DestinationName = "Palette",
                HorizontalAlignment = HorizontalAlignment.Stretch,
            };
            AssetDefiner.AttributeDefined += (_, handover) => AddToLocalPalette(handover.Attribute);
            AssetDefiner.CloseRequested += (_, __) => AssetCreateBar.IsOpen = false;
            AssetCreateBar.DrawerContent = AssetDefiner;
            AssetCreateBar.Closed += (_, __) => AssetCreateBar.Visibility = Visibility.Collapsed;
            PreviewKeyDown += SketchView_PreviewKeyDown;
            // D199 fourth amendment: Ctrl+Z and Ctrl+Shift+Z are read only while the
            // keyboard is inside this view, and nothing gave it the keyboard — a press on
            // a block, a drop list or the empty strip left the keyboard wherever it was
            // (another tab, the Navigator, the menu), and the keys did nothing. A press
            // anywhere in the view now gives the view the keyboard when it is not already
            // inside it, as the Notation view does.
            FocusVisualStyle = null;
            PreviewMouseDown += SketchView_PreviewMouseDown_TakeKeyboard;
            PreviewMouseLeftButtonDown += SketchView_PreviewMouseLeftButtonDown;
            // A RIGHT press can begin an edit too (a context-menu pick), and
            // the menu is its own popup whose clicks never pass through this
            // view — so the burst boundary is drawn here, at the press that
            // opens it (D199 second amendment; the left press draws its
            // boundary at the top of SketchView_PreviewMouseLeftButtonDown).
            PreviewMouseRightButtonDown += (_, _) => CommitPendingSketchEdit();

            // The channel drawer (moved here from the Composition Initialization
            // dialog, D168). Its content is authored in XAML as a sibling of
            // ChannelBar so its x:Named children register in this view's name
            // scope (a DropdownBar drawer is its own name scope — MC3093);
            // relocate it into the bar's drawer. The channel initialization is
            // part of that content since D484 (it had a bar of its own), resting
            // disabled until a clef is chosen.
            System.Windows.NameScope.SetNameScope(ChannelContent, System.Windows.NameScope.GetNameScope(this));
            ((Panel)ChannelContent.Parent).Children.Remove(ChannelContent);
            ChannelBar.DrawerContent = ChannelContent;
            // D484 thirteenth amendment: the channel list's right edge stands under the
            // ↓ button's right edge, kept so whenever the button row changes size.
            ChannelEditLane.SizeChanged += (_, __) => AlignChannelListToDownArrow();
            // The bar stays on screen and keeps its aim when rolled shut (D484 third
            // amendment); only the entry rests. A tempo still being typed when the bar is
            // rolled shut is kept (the time, key and tempo stand in this drawer since D484
            // fourteenth amendment).
            ChannelBar.Closed += (_, __) =>
            {
                if (SigTempoBox.IsKeyboardFocusWithin) CommitSignatureTempo();
                RestChannelInitPanel();
            };

            ChannelInitPanel.Committed += ChannelInitPanel_Committed;
            // D522: the color window's palette is the composition's channels.
            ChannelInitPanel.PaletteSource = ChannelColorPalette;
            // D484 second amendment: a change in the entry reaches the channel at
            // once; Cancel puts back what the channel held when the entry opened.
            ChannelInitPanel.Changed += (_, __) =>
            {
                if (ChannelInitPanel.TryCapture()) WriteChannelInitToResource();
            };
            ChannelInitPanel.Cancelled += (_, __) =>
            {
                if (_channelInitResource is { } resource && _channelInitAsOpened is { } was && _composition is not null)
                {
                    (resource.Name, resource.ClefType, resource.MidiChannel, resource.MidiProgram,
                     resource.DisplayColor, resource.LowestPitch, resource.HighestPitch,
                     resource.OctaveOffset, resource.SemitoneOffset, resource.ColorChosen) = was;
                    _composition.MirrorResourceIntoMaterializedChannel(resource);
                    RefreshChannelList();
                    RecordSketchEditIfChanged();
                }
                RestChannelInitPanel();
            };
            // D484 fifteenth amendment: Keep Edits and Cancel appear under the list at the
            // first change to a channel opened by a double-click.
            ChannelInitPanel.Edited += (_, __) => ShowEditDecisionIfChanged();
            RestChannelInitPanel();

            // The time, key and tempo (D487 first amendment) stand in this drawer, right of
            // the channel controls (D484 fourteenth amendment; they had a bar of their own).
            // They are filled when the drawer rolls open, so a bar standing shut reads nothing.
            System.ComponentModel.DependencyPropertyDescriptor
                .FromProperty(DropdownBar.IsOpenProperty, typeof(DropdownBar))
                .AddValueChanged(ChannelBar, (_, __) => { if (ChannelBar.IsOpen) FillSignatureDrawer(); });
            InitializeSignatureLists();

            // The transform scales the whole strip content — blocks, lanes,
            // text, glyphs, and the opened division's frame alike, since all of
            // them are drawn on this canvas. It is a LAYOUT transform, so text
            // and vector glyphs are laid out and drawn at the scaled size rather
            // than being stretched. The ScrollViewer (and its scrollbar) stays
            // outside it.
            TimelineCanvas.LayoutTransform = _visualScaleTransform;

            _minSectionWidth = LoadMinSectionWidth();
            // Re-read the setting whenever the tab comes back into view, so a
            // change made in the Settings dialog applies without a restart.
            IsVisibleChanged += (_, args) =>
            {
                if (args.NewValue is true)
                {
                    _minSectionWidth = LoadMinSectionWidth();
                    RebuildTimeline();
                }
            };

            // The sketch is part of the composition (ruling A19): nothing loads
            // here until a composition arrives via SetComposition. Until then
            // the NoCompositionGate (XAML, Visible at rest) covers the surface.
            _customForm = null;
            SetPaletteMode(formTemplates: true);
            RefreshSketchBody();
        }

        /// <summary>
        /// Points the sketch surface at a composition's sketch — or at nothing.
        /// The sketch is part of the composition (ruling A19): the surface edits
        /// <c>composition.SketchForm</c> in place, so the composition's save
        /// carries the sketch, and with no composition the surface is covered by
        /// the gate and inert. An incomplete sketch survives through the
        /// composition's own save, not through any machine-local file.
        /// </summary>
        public void SetComposition(Composition? composition)
        {
            if (ReferenceEquals(_composition, composition)) return;
            if (_composition != null) _composition.PropertyChanged -= Composition_PropertyChanged;
            _composition = composition;
            if (_composition != null) _composition.PropertyChanged += Composition_PropertyChanged;

            ClearOpenPath();
            // The root level is the composition undivided (D464 first amendment, his words
            // 2026-11-07: "I want the undivided representation of the composition to be the
            // root level"): every composition is bound resting on its own single block, its
            // members seen by opening it (D438).
            _atComposition = true;
            _selectedSet.Clear();
            _selectionAnchor = null;
            _selected = null;
            // A composition's lanes start closed (D461).
            _openAssets.Clear();

            // The tree belongs to the sketch that was bound; a different
            // composition gets a tree of its own, pushed into the Navigator
            // afresh the first time its sketch holds anything.
            _navigatorTreeRoot = null;

            _customForm = composition?.SketchForm;

            // The drawers aim at the composition that was bound; a different one closes
            // them (D487 first amendment — the channel drawer was left aimed at the old
            // composition's list until then).
            // Since D484 third amendment the bar stays on screen: it rolls shut and is
            // aimed afresh at the composition that was bound (one bar since the fourteenth
            // amendment, the time, key and tempo in its drawer).
            ChannelBar.IsOpen = false;
            _channelAim = null;
            _channelTargetIds = null;
            RestChannelInitPanel();
            CloseSignatureDrawer();
            AimDrawersAtSelection();

            // The palette strip is the composition's local palette (D469): each
            // composition brings its own buttons, and no composition shows none.
            LoadLocalPalette();

            // A recorded edit restores into the form it was recorded from, so
            // the history cannot survive a change of composition — the same
            // one-material reading as the piano roll's stack (ISS-147).
            _sketchEditSettleTimer?.Stop();
            _sketchStatePendingBefore = null;
            _sketchHistory.Clear();
            // The kept bars of deleted sections go with the history that could bring them back.
            _barsTakenAway.Clear();
            _barsPassedFrom.Clear();
            _declinedSketchState = null;
            _stepsInScoreHistory.Clear();
            _stylesStood = null;
            _sketchStateLastKnown = _customForm == null || _composition == null
                ? null
                : Services.Editing.SketchFormSnapshot.Capture(
                    _customForm, _composition.ChannelResources, _composition.SketchPalette, _composition);

            NoCompositionGate.Visibility = composition == null ? Visibility.Visible : Visibility.Collapsed;
            SetPaletteMode(formTemplates: _customForm == null || _customForm.Members.Count == 0);
            // D551: the section starts are put in step here without a word to the piano roll,
            // which puts them in step itself when it draws the piece being bound.
            _bindingComposition = true;
            try { RefreshSketchBody(); }
            finally { _bindingComposition = false; }
            // D558: the point the Sketch's Cancel goes back to, until the first OK.
            MarkSketchAccepted(atOpening: true);
            int boundDivisions = _customForm?.Members.Count(m => m is FormDivision) ?? 0;
            int boundSections = _customForm == null ? 0 : SectionsIn(_customForm.Members);
            TraceLogger.LogInspectorEvent("Sketch", composition == null
                ? "Sketch cleared: no composition loaded."
                : $"Sketch bound to composition '{composition.Title}' ({boundSections} section(s)" +
                  (boundDivisions > 0 ? $", {boundDivisions} division(s))." : ")."));
        }

        private static readonly List<FormTimelineMember> EmptyLevel = new();

        /// <summary>
        /// The sections a container holds: a division's Sections, or a
        /// section's Subsections (B5 amendment, 2026-07-29). Null for anything
        /// that is not a container — which includes a null member, meaning the
        /// top level of the timeline.
        /// </summary>
        private static List<FormSection>? ChildrenOf(FormTimelineMember? member) => member switch
        {
            FormDivision division => division.Sections,
            FormSection section => section.Subsections,
            _ => null,
        };

        /// <summary>
        /// The members the strip is currently showing: the opened container's
        /// own sections, or the whole timeline (loose sections and divisions).
        /// </summary>
        private IReadOnlyList<FormTimelineMember> CurrentLevel
        {
            get
            {
                var children = ChildrenOf(OpenedContainer);
                if (children != null) return (IReadOnlyList<FormTimelineMember>)children;
                return _customForm?.Members ?? EmptyLevel;
            }
        }

        /// <summary>
        /// A member's length claim on the level it sits in — floored at 0.05.
        /// <para>
        /// EVERY member claims its OWN weight, whatever it holds: a section
        /// with subsections, a division with sections, a plain section alike
        /// (rulings D54 and D55). What is put inside a member divides that
        /// member's span among its contents and never changes the member's own
        /// claim, so adding a section to one division takes no time from any
        /// other member of the timeline.
        /// </para>
        /// </summary>
        private static double MemberWeight(FormTimelineMember member) => member switch
        {
            FormSection section => System.Math.Max(0.05, section.RelativeWeight),
            FormDivision division => System.Math.Max(0.05, division.EffectiveWeight),
            _ => 0.05,
        };

        /// <summary>
        /// Sets a member's own length claim — the one thing that moves an
        /// allotment, and only ever because the user asked for it.
        /// </summary>
        private static void SetMemberWeight(FormTimelineMember member, double weight)
        {
            weight = System.Math.Clamp(weight, 0.1, 50.0);
            switch (member)
            {
                case FormSection section: section.RelativeWeight = weight; break;
                case FormDivision division: division.RelativeWeight = weight; break;
            }
        }

        /// <summary>
        /// Every section held in a member, itself included: one for a plain
        /// section, one plus its whole subtree for a section holding
        /// subsections, and its sections' totals for a division.
        /// </summary>
        private static int SectionsIn(FormTimelineMember member) => member switch
        {
            FormSection section => section.SectionCountWithDescendants,
            FormDivision division => division.Sections.Sum(s => s.SectionCountWithDescendants),
            _ => 0,
        };

        private static int SectionsIn(IEnumerable<FormTimelineMember> members) =>
            members.Sum(SectionsIn);

        /// <summary>Index of a member within the currently shown level, or -1.</summary>
        private int LevelIndexOf(FormTimelineMember member)
        {
            var children = ChildrenOf(OpenedContainer);
            if (children != null)
                return member is FormSection section ? children.IndexOf(section) : -1;
            return _customForm?.Members.IndexOf(member) ?? -1;
        }

        /// <summary>Removes a member from the currently shown level.</summary>
        private bool LevelRemove(FormTimelineMember member)
        {
            var children = ChildrenOf(OpenedContainer);
            if (children != null)
                return member is FormSection section && children.Remove(section);
            return _customForm?.Members.Remove(member) ?? false;
        }

        /// <summary>
        /// Inserts a member into the currently shown level at the index
        /// (clamped). Inside an opened container only sections can land — so a
        /// drop or reorder there puts the section INTO that division or into
        /// that section.
        /// </summary>
        private void LevelInsert(int index, FormTimelineMember member)
        {
            var children = ChildrenOf(OpenedContainer);
            if (children != null)
            {
                if (member is not FormSection section) return;
                children.Insert(System.Math.Clamp(index, 0, children.Count), section);
                return;
            }
            if (_customForm == null) return;
            _customForm.Members.Insert(
                System.Math.Clamp(index, 0, _customForm.Members.Count), member);
        }

        /// <summary>Returns the whole timeline to its top level.</summary>
        private void ClearOpenPath()
        {
            _openPath.Clear();
            _viewBeforeOpen.Clear();
        }

        /// <summary>
        /// The word for what a container is, for the control lane and the
        /// Inspector: a division holds sections, a section holds subsections.
        /// </summary>
        private static string ContainerKindWord(FormTimelineMember container) =>
            container is FormDivision ? "Division" : "Section";

        /// <summary>The container's name, or its kind word when it has none.</summary>
        private static string ContainerLabel(FormTimelineMember container) => container switch
        {
            FormDivision division => division.Label.Length > 0 ? division.Label : "Division",
            FormSection section => SectionDisplayName(section),
            _ => "",
        };

        /// <summary>
        /// What the container's own contents are called: a division's are
        /// sections, a section's are subsections.
        /// </summary>
        private static string ContainerChildWord(FormTimelineMember container, int count) =>
            container is FormDivision
                ? (count == 1 ? "section" : "sections")
                : (count == 1 ? "subsection" : "subsections");

        /// <summary>
        /// True when this member holds sections of its own that the strip can
        /// be opened onto. A section with no subsections opens too — that is
        /// how subsections are begun — but only while the nesting limit leaves
        /// room for what would go inside it.
        /// </summary>
        private bool CanOpen(FormTimelineMember member) =>
            member is FormDivision or FormSection &&
            CurrentLevelDepth < FormSection.MaxNestingDepth;

        // ── Palette modes (Form Templates / Inventio) ──────────────────────────

        /// <summary>
        /// Shows one of the two palettes hosted in this parent control. The
        /// toggle button's text names the CURRENT state. Form Templates: the
        /// combo box of stock forms appears immediately after the toggle.
        /// Inventio: New Button… and its definition control, and the two
        /// hand-building buttons appear — +Division at the top level only.
        /// The named-button strip shows in both (D447 second amendment).
        /// +Section appears in both palettes at every level (ruling D207).
        /// The toggle's lit outline edge carries the same state — the top edge
        /// for Form Templates, which is the palette the sketch opens in, and
        /// the bottom edge for Inventio.
        /// </summary>
        private void SetPaletteMode(bool formTemplates)
        {
            _formTemplateMode = formTemplates;
            PaletteModeToggle.Content = formTemplates ? "Form Templates" : "Inventio";
            SplitBorderToggle.SetState(PaletteModeToggle,
                formTemplates ? SplitBorderToggleState.Initial : SplitBorderToggleState.Alternate);
            // D447 second amendment: the button strip shows in BOTH palettes (an asset
            // made by Add Asset lands on it, and the sketch opens in Form Templates);
            // only New Button…'s definition control is Inventio's.
            NewButtonDefinerHost.Visibility = formTemplates ? Visibility.Collapsed : Visibility.Visible;
            NewPaletteButtonToggle.Visibility = formTemplates ? Visibility.Collapsed : Visibility.Visible;

            // The palette toggle, the template combo and the two hand-building
            // buttons all depend on the palette mode AND on whether a container
            // is open, so UpdateHandBuildingButtons owns every one of them.
            UpdateHandBuildingButtons();
        }

        private void PaletteModeToggle_Click(object sender, RoutedEventArgs e)
        {
            SetPaletteMode(!_formTemplateMode);
        }

        // ── Inventio's hand-building buttons ───────────────────────────────────

        /// <summary>
        /// What +Division and +Section may do against the level now showing
        /// (his ruling of 2026-07-29).
        /// <para>
        /// **+Section** is unavailable while the timeline is SHOWING DIVISIONS:
        /// a level that groups its sections into divisions has no place for a
        /// loose section beside them. It is available wherever the level shown
        /// holds sections — the top level when no division has been made yet,
        /// inside an opened division, and inside an opened section, where it
        /// adds a subsection (B5 amendment, 2026-07-29).
        /// </para>
        /// <para>
        /// **+Division** (his D68 amendment, 2026-07-31): "Divisions must be
        /// entered at the top level … The division button is present only when
        /// the user is at the top level." So it is shown only while no container
        /// is open — below the top level there are only sections, and it is
        /// gone, not grayed.
        /// <para>
        /// It shows in BOTH palettes at the top level (ruling D90, 2026-08-02:
        /// "Yes, let's try that"). Confining it to Inventio was mine, not his —
        /// his amendment restricts the button by LEVEL and says nothing about
        /// which palette — and it made the ordinary work of building a
        /// multi-movement composition take two presses of the palette toggle:
        /// switch to Inventio, add the divisions, switch back to Form
        /// Templates, then select one and pick a form. With the button in both,
        /// that is +Division, click the division, pick the form. +Section
        /// already appeared in both, so this is the same treatment.
        /// </para>
        /// </para>
        /// <para>
        /// The same amendment makes the two kinds MUTUALLY EXCLUSIVE at the
        /// top level: +Section is unavailable while the top level holds a
        /// division (as it always was), and +Division is unavailable while
        /// the top level holds a loose section.
        /// </para>
        /// <para>
        /// VISIBILITY of +Section (his ruling D68, 2026-07-31): it shows in
        /// Inventio always, and in Form Templates once a container is open —
        /// giving a form's division its sections, or a section its
        /// subsections, must not require leaving the templates palette.
        /// SUPERSEDED by ruling D207 (2026-08-20): +Section now shows in both
        /// palettes at every level, since a selection gives it a target at
        /// every level. What stays from D68 is the ENABLING rule above.
        /// </para>
        /// <para>
        /// THE TEMPLATES CONTROL SHOWS AT EVERY LEVEL (ruling D204, 2026-08-19:
        /// "the templates control should always be available because we can
        /// always drop any template into a Composition or division. the more
        /// restrictive template set is always available to any section,
        /// subsection, sub-subsection…"). This SUPERSEDES his order of
        /// 2026-08-01 that hid the palette toggle and the template combo below
        /// the top level — a pick now has a target at every level (see
        /// <see cref="FormPickTarget"/>), so the two stay, and the toggle stays
        /// with the combo so Form Templates can be reached from inside a
        /// container at all.
        /// </para>
        /// </summary>
        private void UpdateHandBuildingButtons()
        {
            bool insideContainer = OpenedContainer != null;

            PaletteModeToggle.Visibility = Visibility.Visible;
            FormTemplateCombo.Visibility = _formTemplateMode
                ? Visibility.Visible : Visibility.Collapsed;

            // +Section stands in BOTH palettes at EVERY level (ruling D207),
            // which amends D68's rule that hid it in Form Templates until a
            // container was open: it now has a target at every level.
            AddSectionButton.Visibility = Visibility.Visible;
            // Both palettes, top level only (ruling D90).
            AddDivisionButton.Visibility = insideContainer
                ? Visibility.Collapsed : Visibility.Visible;

            // Whether either may be used is the OPERATION's question, not this
            // view's (ruling D78) — asking it here rather than restating the
            // rules keeps the button and the operation from ever disagreeing.
            // Both buttons aim at the same target a form pick goes into
            // (ruling D207): the selected member, else the opened container,
            // else the top level. The one rule that IS the view's: a selection
            // aims the add buttons inside it, and a division goes inside
            // nothing, so any selection disables +Division.
            var addTarget = FormPickTarget();
            bool memberSelected = _selected is FormDivision or FormSection;

            AddDivisionButton.IsEnabled =
                !insideContainer && !memberSelected
                && SketchFormOperations.CanAddDivision(_customForm);
            AddSectionButton.IsEnabled = SketchFormOperations.CanAddSection(
                _customForm, addTarget, FormPickTargetLevel(addTarget));
        }

        /// <summary>
        /// Adds an empty division at the end of the top level. It arrives named
        /// "Division", like one made by grouping; rename it in the properties
        /// panel.
        /// </summary>
        private void AddDivisionButton_Click(object sender, RoutedEventArgs e)
        {
            if (OpenedContainer != null) return;

            var division = SketchFormOperations.AddDivision(_customForm);
            if (division == null) return;

            // The new division arrives UNSELECTED (his correction 2026-08-20):
            // a selected division is the +Section target and disables
            // +Division, so selecting it here would stop the next division.
            _selectedSet.Clear();
            _selectionAnchor = null;
            _selected = null;
            RefreshSketchBody();
            TraceLogger.LogInspectorEvent("Sketch",
                $"Division added by hand — the timeline now holds {_customForm.Members.Count} member(s).");
        }

        /// <summary>
        /// Adds an empty section INTO the button's target (ruling D207): the
        /// SELECTED division or section, else the opened container, else the
        /// top level, which is the target a form pick goes into. The target is
        /// NOT opened by this and a selected target stays selected, so the
        /// section arrives inside it while the strip keeps showing the level
        /// the target stands on. With nothing selected the new section lands on
        /// the level being shown, unselected.
        /// </summary>
        private void AddSectionButton_Click(object sender, RoutedEventArgs e)
        {
            var container = FormPickTarget();
            bool targetWasSelected = _selected is FormDivision or FormSection;

            var section = SketchFormOperations.AddSection(
                _customForm, container, FormPickTargetLevel(container));
            if (section == null) return;

            var children = ChildrenOf(container);
            if (!targetWasSelected)
            {
                // Same as +Division: the new section arrives UNSELECTED, so
                // the next +Section adds a sibling, not a child inside it.
                _selectedSet.Clear();
                _selectionAnchor = null;
                _selected = null;
            }
            RefreshSketchBody();
            TraceLogger.LogInspectorEvent("Sketch",
                container != null
                    ? $"Section added by hand inside {ContainerKindWord(container).ToLowerInvariant()} " +
                      $"'{ContainerLabel(container)}' — {children!.Count} " +
                      $"{ContainerChildWord(container, children.Count)}."
                    : $"Section added by hand — the timeline now holds {_customForm.Members.Count} member(s).");
        }

        // ── The timeline's height, dragged by its bottom edge ──────────────────

        // Enough to keep a section's lanes and its name row readable; the
        // ceiling is whatever room the window has.
        private const double MinTimelineHeight = 120.0;

        private bool _resizingTimeline;
        private double _resizeStartY;
        private double _resizeStartHeight;

        /// <summary>
        /// The strip's bottom edge is a handle: dragging it down makes the
        /// timeline taller, dragging up makes it shorter (user order
        /// 2026-07-28). The height is the strip's own, so everything below it —
        /// the info line and the properties panel — moves with it.
        /// </summary>
        private void TimelineResizeGrip_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is not Border grip) return;
            _resizingTimeline = true;
            _resizeStartY = e.GetPosition(this).Y;
            _resizeStartHeight = TimelineBorder.ActualHeight;
            grip.CaptureMouse();
            e.Handled = true;
        }

        private void TimelineResizeGrip_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_resizingTimeline) return;
            if (e.LeftButton != MouseButtonState.Pressed) return;

            double moved = e.GetPosition(this).Y - _resizeStartY;
            // The ceiling leaves the info line and whatever the properties panel
            // needs still on screen.
            double ceiling = System.Math.Max(
                MinTimelineHeight,
                ActualHeight - SketchBody.Margin.Top - SketchBody.Margin.Bottom - 90);
            TimelineBorder.Height = System.Math.Clamp(
                _resizeStartHeight + moved, MinTimelineHeight, ceiling);
            e.Handled = true;
        }

        private void TimelineResizeGrip_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (!_resizingTimeline) return;
            _resizingTimeline = false;
            if (sender is Border grip) grip.ReleaseMouseCapture();
            e.Handled = true;

            // The strip lays out against its viewport, so the taller strip needs
            // a rebuild to fill its new height.
            RebuildTimeline();
            TraceLogger.LogInspectorEvent("Sketch",
                $"Timeline height set to {TimelineBorder.Height:0} pixels.");
        }

        private void SketchHelpButton_Click(object sender, RoutedEventArgs e)
        {
            Zylafaun.Views.Help.HelpService.Show("sketch-palette", Window.GetWindow(this));
        }

        // ── The ⊝ help-card half-button (his order 2026-08-29, D262) ─────────

        /// <summary>
        /// Whether THIS tab's help cards are turned off. The tab is
        /// its own help-card context, exactly as a DialogLite is one (D123) and
        /// the Motivic Row Studio tab is one (D187): silencing reaches the
        /// cards on this tab's controls and nothing else — not the other tabs,
        /// not the dialogs, not the help window.
        /// </summary>
        public bool HelpCardsHidden { get; private set; }

        /// <summary>The name this tab's help-card choice is remembered under —
        /// its own type, the same rule the DialogLite chrome applies.</summary>
        private string HelpCardSettingKey => GetType().FullName ?? GetType().Name;

        /// <summary>
        /// The ⊝ half-button in front of the "?" (D262). It TOGGLES: a click
        /// turns the tab's cards off, closing any card now showing; the next
        /// click turns them back on. The choice persists, so the tab opens the
        /// way it was last left.
        /// </summary>
        private void HelpCardsButton_Click(object sender, RoutedEventArgs e)
            => ToggleHelpCards();

        /// <summary>Turns this tab's help cards off or on: the ⊝ button's click, and Z over it (D603).</summary>
        public void ToggleHelpCards()
        {
            HelpCardsHidden = !HelpCardsHidden;
            Services.Settings.HelpCardVisibility.SetHiddenFor(HelpCardSettingKey, HelpCardsHidden);
            ApplyHelpCardsButtonState();
            if (HelpCardsHidden) Help.HelpCard.CloseCardsFor(this);

            TraceLogger.LogInspectorEvent("HelpCard",
                $"{HelpCardSettingKey}: help cards {(HelpCardsHidden ? "hidden" : "shown")}");
        }

        /// <summary>
        /// Puts the state on the ⊝ button: the tooltip names what a CLICK
        /// would do (the DialogLite chrome's pair of words), and the glyph
        /// carries the state the D123 way — LightTeal while the cards show,
        /// white once they are hidden.
        /// </summary>
        private void ApplyHelpCardsButtonState()
        {
            HelpCardsButton.ToolTip = HelpCardsHidden
                ? DialogLiteWindow.EnableHelpCardsTooltip
                : DialogLiteWindow.DisableHelpCardsTooltip;
            HelpCardsButton.Foreground = HelpCardsHidden
                ? Brushes.White
                : (TryFindResource("LightTeal") as Brush ?? Brushes.White);
        }

        /// <summary>
        /// Saves the open piece as File &gt; Save would, set by the main window (D558, for
        /// Clear's Save &amp; Clear). False when the save was cancelled or failed, or when
        /// nothing set it; the caller then leaves everything as it was.
        /// </summary>
        public Func<bool>? SaveComposition { get; set; }

        /// <summary>Test seam: answers Clear's question in place of the box.</summary>
        internal Func<SaveClearChoice>? ClearAskOverride { get; set; }

        /// <summary>
        /// Clear (D558: "Reset" renamed at his order 2026-11-30; it asks first, his rule
        /// in D212 fifth amendment, "clear should be the same as reset it should always
        /// ask"): removes every division and section from the timeline. Save &amp; Clear
        /// saves the piece first, a cancelled or failed save stopping it; Clear clears
        /// without saving; Cancel leaves everything. An empty timeline: nothing, asking
        /// nothing. Ctrl+Z brings the timeline back (it is one sketch edit).
        /// </summary>
        private void ClearSketchButton_Click(object sender, RoutedEventArgs e)
        {
            if (_customForm == null) return;
            if (_customForm.Members.Count == 0)
            {
                TraceLogger.LogInspectorEvent("Sketch", "Clear: the timeline is empty already.");
                return;
            }
            var choice = ClearAskOverride?.Invoke() ?? SaveClearConfirmDialog.Show(
                Window.GetWindow(this),
                message: "Clear the sketch? Every division and section is removed from the timeline, " +
                         "and the composition stands as one rectangle again.\n\n" +
                         "Ctrl+Z in the Sketch brings them back.",
                title: "Clear the Sketch",
                saveLabel: "Save & Clear",
                discardLabel: "Clear",
                saveToolTip: "Save the piece as it stands, then clear the sketch",
                discardToolTip: "Clear the sketch without saving",
                cancelToolTip: "Leave the sketch as it is");
            if (choice == SaveClearChoice.Cancel) return;
            if (choice == SaveClearChoice.SaveAndClear && !(SaveComposition?.Invoke() ?? false))
            {
                TraceLogger.LogInspectorEvent("Sketch", "Clear: the save did not go through, so nothing was cleared.");
                return;
            }
            // Clear is one Ctrl+Z of its own, never folded into the edits just before it.
            CommitPendingSketchEdit();
            ClearOpenPath();
            _atComposition = true;
            _customForm.Members.Clear();
            _selected = null;
            _selectedSet.Clear();
            _selectionAnchor = null;
            RefreshSketchBody();
            TraceLogger.LogInspectorEvent("Sketch", "Clear: every section and division taken off the timeline.");
        }

        // ── Form templates: the stock list plus the user's saved forms ─────────

        /// <summary>
        /// Fills the Form Templates list: the stock forms first, then the forms
        /// the user has saved, under a heading that appears only when there are
        /// any. The headings are inert rows — picking one loads nothing.
        /// </summary>
        private void PopulateTemplateCombo()
        {
            _templateComboUpdating = true;
            try
            {
                FormTemplateCombo.Items.Clear();
                foreach (string name in FormTemplateLibrary.Names)
                    FormTemplateCombo.Items.Add(TemplateRow(name));

                var saved = FormTemplateStore.Instance.Names;
                if (saved.Count > 0)
                {
                    FormTemplateCombo.Items.Add(new ComboBoxItem
                    {
                        Content = "— Saved forms —",
                        FontSize = 11,
                        IsEnabled = false,
                        Foreground = DimTextBrush,
                    });
                    foreach (string name in saved)
                        FormTemplateCombo.Items.Add(TemplateRow(name));
                }

                FormTemplateCombo.SelectedIndex = -1;
            }
            finally
            {
                _templateComboUpdating = false;
            }
            ApplyTemplateExclusivity();

            static ComboBoxItem TemplateRow(string name) =>
                new() { Content = name, Tag = name, FontSize = 11 };
        }

        /// <summary>
        /// Grays the forms the top-level exclusivity refuses (his D68
        /// amendment ruling of 2026-07-31: the exclusivity governs this path
        /// too). A pick appends at the TOP level, where sections and divisions
        /// are mutually exclusive — so while the timeline holds divisions, a
        /// form carrying loose sections is unavailable, and while it holds
        /// loose sections, a form carrying divisions is unavailable. An empty
        /// timeline takes any form. Re-applied each time the list drops open,
        /// against the timeline as it stands then.
        /// <para>
        /// That is the APPEND path. With an empty division selected the pick
        /// fills it instead, and there every form is available (ruling D88).
        /// </para>
        /// </summary>
        private void ApplyTemplateExclusivity()
        {
            var fillTarget = FormPickTarget();
            int targetLevel = FormPickTargetLevel(fillTarget);

            foreach (var item in FormTemplateCombo.Items.OfType<ComboBoxItem>())
            {
                // The saved-forms heading carries no Tag and stays as it is.
                if (item.Tag is not string name) continue;
                var form = FormTemplateLibrary.Create(name) ?? FormTemplateStore.Instance.Create(name);
                if (form == null) continue;

                // What a pick may do is the OPERATION's question (ruling D78):
                // the same two calls that carry it out say whether it is
                // allowed, so an entry can never be offered for something that
                // would then be refused.
                bool allowed;
                string refusal;
                if (fillTarget != null)
                {
                    // The pick goes INTO the selected container (rulings D75,
                    // D89). The top-level exclusivity does not bear on it — the
                    // form's members are not going to the top level — nor does
                    // what the form is BUILT of (D88), nor what the container
                    // already holds (D89). What remains: a SECTION takes only
                    // the four stock forms of D200 (saved forms all go in),
                    // and either kind of container refuses a form nesting past
                    // the depth limit measured from the level the target
                    // stands on — any level, since D204.
                    allowed = SketchFormOperations.CanAddFormInto(fillTarget, form, targetLevel);
                    refusal = fillTarget is FormSection && !FormTemplateLibrary.MayFillSection(name)
                        ? "Of the stock forms, only Binary, Rounded Binary, Bar Form and Strophic go " +
                          $"inside a SECTION (saved forms all do). This form is not offered into section " +
                          $"'{ContainerLabel(fillTarget)}' — it is still available at the top level, and " +
                          "inside a division."
                        : $"This form nests too deeply to go inside '{ContainerLabel(fillTarget)}' — " +
                          $"a sketch holds {FormSection.MaxNestingDepth} levels of sections.";
                }
                else
                {
                    allowed = SketchFormOperations.CanAppendForm(_customForm, form);
                    // Since D90 no stock form is built of divisions, so a
                    // timeline holding divisions refuses EVERY entry here — and
                    // an all-gray list that only says why would leave him
                    // stuck. The refusal names the way forward instead, which a
                    // tooltip may do where the surface may not.
                    refusal = _customForm?.Members.Any(m => m is FormDivision) == true
                        ? "The timeline holds divisions, and a form's sections cannot stand beside them at " +
                          "the top level. Click the division you want this form to go INSIDE, then pick it again."
                        : "Sections and divisions are mutually exclusive at the top level, and " +
                          "this form's members are the other kind from what the timeline now holds.";
                }

                item.IsEnabled = allowed;
                item.ToolTip = allowed ? null : refusal;
                ToolTipService.SetShowOnDisabled(item, true);
            }
        }

        /// <summary>
        /// The container a form pick would go INTO, or null when a pick appends
        /// at the top level. Resolved the same way at EVERY level (ruling D204,
        /// 2026-08-19, which put the templates control at every level): the
        /// SELECTED member if one is selected — a division or a section, empty
        /// or not (rulings D75, D89) — and otherwise the OPENED container,
        /// since standing inside one is standing somewhere; at the whole
        /// timeline with nothing selected, a pick appends at the top level as
        /// it always has. A subsection at any depth is therefore a fill target
        /// now, which D73(2)'s hiding used to make unreachable.
        /// </summary>
        private FormTimelineMember? FormPickTarget() =>
            _selected is FormDivision or FormSection ? _selected : OpenedContainer;

        /// <summary>
        /// Which level the pick's target stands on — what
        /// <see cref="SketchFormOperations.CanAddFormInto"/> needs for its
        /// depth refusal. A selected member stands on the level the strip is
        /// showing; the opened container stands one below it; the top level is
        /// level 1.
        /// </summary>
        private int FormPickTargetLevel(FormTimelineMember? target) =>
            target == null ? 1
            : ReferenceEquals(target, OpenedContainer) ? System.Math.Max(1, _openPath.Count)
            : CurrentLevelDepth;

        private void FormTemplateCombo_DropDownOpened(object sender, EventArgs e)
        {
            ApplyTemplateExclusivity();

            // What the list is about to offer, and why — the one line that says
            // whether a pick will go INTO something or be appended beside it.
            var target = FormPickTarget();
            int offered = FormTemplateCombo.Items.OfType<ComboBoxItem>()
                .Count(i => i.Tag is string && i.IsEnabled);
            TraceLogger.LogInspectorEvent("Sketch",
                target != null
                    ? $"Form list opened over {ContainerKindWord(target).ToLowerInvariant()} " +
                      $"'{ContainerLabel(target)}' ({(ReferenceEquals(target, OpenedContainer) ? "the opened container" : "selected")}, " +
                      $"level {FormPickTargetLevel(target)}) — a pick goes INSIDE it; {offered} form(s) available."
                    : $"Form list opened with nothing selected — a pick appends at the top level; " +
                      $"{offered} form(s) available.");
        }

        /// <summary>
        /// "Save as Form…": stores the timeline as it now stands as a reusable
        /// form. Whether a hand-built timeline becomes a form is the user's
        /// decision, so nothing here happens on its own — the button asks for a
        /// name and a description, and a name already in use asks again before
        /// anything is replaced.
        /// <para>
        /// What is saved is always the WHOLE timeline, not the division that
        /// happens to be open: a form is the shape of a piece.
        /// </para>
        /// </summary>
        private void SaveAsTemplateButton_Click(object sender, RoutedEventArgs e)
        {
            if (_customForm == null || _customForm.Members.Count == 0)
            {
                MessageBoxLite.Show(
                    "There is nothing on the timeline to save as a form.",
                    "Save as Form", Window.GetWindow(this));
                return;
            }

            if (!TryAskForFormName(out string name, out string description)) return;

            // A stock form is written in code and cannot be replaced.
            if (FormTemplateLibrary.Names.Any(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase)))
            {
                MessageBoxLite.Show(
                    $"“{name}” is the name of a stock form, which cannot be replaced. " +
                    "Save this one under a different name.",
                    "Save as Form", Window.GetWindow(this));
                return;
            }

            if (FormTemplateStore.Instance.Holds(name))
            {
                string keptName = NextFreeFormName(name);
                int choice = MessageBoxLite.ShowChoices(
                    $"A saved form is already named “{name}”.",
                    "Save as Form",
                    Window.GetWindow(this),
                    new[] { $"Replace “{name}”", $"Save as “{keptName}” and keep both" });
                if (choice < 0) return;
                if (choice == 1) name = keptName;
            }

            var form = new FormDefinition { Name = name, Description = description };
            form.Members.AddRange(_customForm.Members);

            if (!FormTemplateStore.Instance.Save(form))
            {
                MessageBoxLite.Show(
                    "The form could not be written to the form library. The Inspector log says why.",
                    "Save as Form", Window.GetWindow(this));
                return;
            }

            PopulateTemplateCombo();
            int divisionCount = form.Members.Count(m => m is FormDivision);
            int sectionCount = SectionsIn(form.Members);
            TraceLogger.LogInspectorEvent("Sketch",
                $"Form '{name}' saved — {sectionCount} section(s)" +
                (divisionCount > 0 ? $" in {divisionCount} division(s)" : "") +
                "; it is now in the Form Templates list.");
        }

        /// <summary>
        /// The first name of the form "Name 2", "Name 3" … that no stock or
        /// saved form is using.
        /// </summary>
        private static string NextFreeFormName(string name)
        {
            for (int suffix = 2; ; suffix++)
            {
                string candidate = $"{name} {suffix}";
                bool taken =
                    FormTemplateStore.Instance.Holds(candidate) ||
                    FormTemplateLibrary.Names.Any(n => string.Equals(n, candidate, StringComparison.OrdinalIgnoreCase));
                if (!taken) return candidate;
            }
        }

        /// <summary>
        /// Asks for the form's name and its description. The Save button is the
        /// only submit — a bare Enter in any box does nothing (standing
        /// ergonomics rule). Save stays disabled until a name has been typed.
        /// <para>
        /// No running time is asked for: the "Usually runs … to … minutes" row
        /// (D74, his 5b1) was taken out 2026-11-22 with the composition's length
        /// (D74 first amendment).
        /// </para>
        /// </summary>
        private bool TryAskForFormName(out string name, out string description)
        {
            name = "";
            description = "";

            var nameBox = new TextBox
            {
                Width = 260,
                FontSize = 12,
                Background = Brushes.Black,
                Foreground = Brushes.White,
                BorderBrush = NormalBorderBrush,
                Padding = new Thickness(4, 2, 4, 2),
                HorizontalAlignment = HorizontalAlignment.Left,
            };
            var descriptionBox = new TextBox
            {
                Width = 260,
                Height = 54,
                FontSize = 12,
                Background = Brushes.Black,
                Foreground = Brushes.White,
                BorderBrush = NormalBorderBrush,
                Padding = new Thickness(4, 2, 4, 2),
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalAlignment = HorizontalAlignment.Left,
            };

            var save = new Button
            {
                Content = "Save the form",
                FontSize = 11,
                Padding = new Thickness(14, 4, 14, 4),
                Margin = new Thickness(0, 0, 10, 0),
                IsEnabled = false,
            };
            var cancel = new Button
            {
                Content = "Cancel",
                FontSize = 11,
                Padding = new Thickness(14, 4, 14, 4),
            };

            // Save waits on a name.
            nameBox.TextChanged += (_, _) => save.IsEnabled = nameBox.Text.Trim().Length > 0;

            var panel = new StackPanel { Margin = new Thickness(4) };
            panel.Children.Add(Label("Name"));
            panel.Children.Add(nameBox);
            panel.Children.Add(Label("Description (optional)"));
            panel.Children.Add(descriptionBox);

            int sectionCount = SectionsIn(_customForm!.Members);
            int divisionCount = _customForm.Members.Count(m => m is FormDivision);
            panel.Children.Add(new TextBlock
            {
                Text = "The whole timeline is saved — " +
                       $"{sectionCount} section{(sectionCount == 1 ? "" : "s")}" +
                       (divisionCount > 0
                           ? $" in {divisionCount} division{(divisionCount == 1 ? "" : "s")}"
                           : "") +
                       ", with their attributes.",
                FontSize = 10,
                Foreground = DimTextBrush,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 10, 0, 0),
            });

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 14, 0, 0),
            };
            buttons.Children.Add(save);
            buttons.Children.Add(cancel);
            panel.Children.Add(buttons);

            var dialog = new Dialogs.DialogLiteWindow
            {
                DialogTitle = "Save as Form",
                Title = "Save as Form",
                CornerButtonMode = Dialogs.DialogLiteCornerButtons.Close,
                HelpButtonToolTipText =
                    "Saves the sketch timeline as it now stands as a reusable form, which " +
                    "then appears in the Form Templates list under “Saved forms” in every " +
                    "composition on this machine. The timeline itself is not changed, and " +
                    "loading the form later drops a fresh copy — the two never share " +
                    "anything. A stock form's name cannot be taken; a saved form's name " +
                    "can, and you are asked first.",
                Width = 340,
                AutoFitContentHeight = true,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = Window.GetWindow(this),
                Content = panel,
            };
            if (Application.Current?.TryFindResource(typeof(Dialogs.DialogLiteWindow)) is Style style)
                dialog.Style = style;

            bool saved = false;
            save.Click += (_, _) => { saved = true; dialog.Close(); };
            cancel.Click += (_, _) => dialog.Close();
            dialog.ShowDialog();

            if (!saved) return false;
            name = nameBox.Text.Trim();
            description = descriptionBox.Text.Trim();
            return name.Length > 0;

            static TextBlock Label(string text) => new()
            {
                Text = text,
                FontSize = 11,
                Foreground = DimTextBrush,
                Margin = new Thickness(0, 0, 0, 3),
            };
        }

        private void PalettesButton_Click(object sender, RoutedEventArgs e)
        {
            // Saved palette datasets — management UI not built yet.
            TraceLogger.LogInspectorEvent("Sketch", "Palettes button clicked — saved-palette management is not built yet.");
        }

        /// <summary>
        /// The asset definition control Add Asset shows (D447 first amendment): an
        /// <see cref="AttributeDefinitionControl"/>, the control Composition
        /// Initialization opens in its Composition Attributes Create bar, here aimed at
        /// the Palette. Made in the constructor and set as the Attribute Create bar's drawer (titled Asset Create until D447 third amendment).
        /// </summary>
        private readonly AttributeDefinitionControl AssetDefiner;

        /// <summary>
        /// Add Asset (ruling D447, first amendment): opens the Attribute Create bar centered
        /// in the free area under the timeline, rolled open on the asset definition
        /// control; a second click rolls it shut.
        /// </summary>
        private void AddAssetButton_Click(object sender, RoutedEventArgs e)
        {
            if (AssetCreateBar.Visibility == Visibility.Visible && AssetCreateBar.IsOpen)
            {
                AssetCreateBar.IsOpen = false;
                return;
            }
            AssetCreateBar.Visibility = Visibility.Visible;
            UpdateLayout();
            AssetCreateBar.IsOpen = true;
            TraceLogger.LogInspectorEvent("Sketch", "Add Asset: the asset definition control opened.");
        }

        // ── Attribute lanes (D450, first amendment) ────────────────────────────

        // His words (2026-11-05): "the attribute timeline always, when it's applied,
        // applies to the entire time domain currently displayed in the timeline ... Time
        // function Lane runs the entire width of the timeline. Any sections in that
        // timeline, would simply be indicated on the function plot by vertical lines that
        // are inert they are just markers."

        /// <summary>One attribute lane on screen: the level shown's own attribute over its
        /// whole, or an enclosing level's attribute over the STRETCH of its time the member
        /// shown covers (ruling D451).</summary>
        private sealed class AttributeLaneRow
        {
            public required ZyAttribute Attribute { get; init; }
            /// <summary>The atom whose own curve the lane holds (D456 fourth amendment),
            /// or null for the attribute's own curve.</summary>
            public Atom? Atom { get; init; }
            /// <summary>The list the attribute is applied in: the level shown's, or an
            /// enclosing level's.</summary>
            public required List<ZyAttribute> Holder { get; init; }
            /// <summary>The stretch of the holder's whole time (0..1) the lane shows:
            /// 0..1 for the level shown itself.</summary>
            public required double StretchStart { get; init; }
            public required double StretchEnd { get; init; }
            public bool IsStretch => StretchStart > 0 || StretchEnd < 1;
            public required Grid Row { get; init; }
            public required Grid PlotHost { get; init; }
            public required FunctionChannelLane Lane { get; init; }
            public required Canvas Markers { get; init; }
        }

        /// <summary>One lane to show: an attribute, the list it is applied in, that level's
        /// name, and the stretch of that level's time the member shown covers; with an
        /// atom, the lane of that atom's own curve (D456 fourth amendment).</summary>
        private sealed record LaneSource(ZyAttribute Attribute, List<ZyAttribute> Holder,
            string HolderName, double Start, double End, Atom? Atom = null);

        /// <summary>
        /// The lanes one opened asset shows (D456 fourth amendment): one for each atom
        /// whose own time shape is a Curve, in the atoms' order, when the asset's time
        /// shapes are on its atoms; otherwise one for the asset's own curve, when it has
        /// one. Under Both (D456 sixth amendment) the asset's own curve comes first, its
        /// lane from 0.0 at the bottom to 1.0 at the top, modulating the atoms, and then
        /// the atoms' lanes.
        /// </summary>
        private static IEnumerable<LaneSource> LanesOf(LaneSource source)
        {
            var attribute = source.Attribute;
            if (attribute.TimeShapeTarget == TimeShapeTarget.Both)
                return new[] { source }.Concat(attribute.CurveAtoms.Select(atom => source with { Atom = atom }));
            if (attribute.TimeShapeTarget == TimeShapeTarget.Atoms)
                return attribute.CurveAtoms.Select(atom => source with { Atom = atom });
            return attribute.HasCurve ? new[] { source } : Array.Empty<LaneSource>();
        }

        private readonly List<AttributeLaneRow> _attributeLaneRows = new();

        /// <summary>The stand-in piece every lane measures its bars against: bars of 4/4
        /// laid across the timeline's width (<see cref="TimeCurveLaneMapping"/>). Made once.</summary>
        private Composition? _laneStandIn;

        private bool _attributeLanesPositionQueued;

        /// <summary>The composition's own block and an empty container's placeholder, when
        /// drawn: what the lanes span when no member block stands on the strip.</summary>
        private FrameworkElement? _compositionBlockElement;
        private FrameworkElement? _emptyPlaceholderElement;

        private static readonly Brush LaneMarkerBrush = FrozenBrush(0x6A, 0x6A, 0x6A);

        private static Brush FrozenBrush(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }

        /// <summary>The attributes applied to the whole of the level the timeline shows:
        /// the opened container's, or the composition's at the top.</summary>
        private List<ZyAttribute>? ShownLevelAttributes =>
            _customForm == null ? null
            : OpenedContainer?.TimelineAttributes ?? _customForm.TimelineAttributes;

        /// <summary>The level the timeline shows, in words.</summary>
        private string ShownLevelName => LevelName(OpenedContainer);

        /// <summary>A level in words: a container by its kind and name, or the composition.</summary>
        private string LevelName(FormTimelineMember? container) => container is { } c
            ? $"{ContainerKindWord(c).ToLowerInvariant()} {ContainerLabel(c)}"
            : $"the composition {CompositionLabel()}";

        /// <summary>
        /// The lanes to show, in order (ruling D451): the level shown's own attributes, each
        /// over its whole; then, inside an opened member, the attributes of every level
        /// enclosing it — the level holding it first, out to the composition — each over the
        /// stretch of that level's time the member covers.
        /// </summary>
        private List<LaneSource> LaneSources()
        {
            var sources = new List<LaneSource>();
            if (_customForm == null) return sources;
            var own = ShownLevelAttributes;
            if (own != null)
                foreach (var attribute in own) sources.Add(new LaneSource(attribute, own, ShownLevelName, 0, 1));
            for (int k = _openPath.Count - 2; k >= -1; k--)
            {
                var holder = k >= 0 ? _openPath[k].TimelineAttributes : _customForm.TimelineAttributes;
                if (holder.Count == 0) continue;
                var (start, end) = StretchOfShownLevel(k);
                string name = LevelName(k >= 0 ? _openPath[k] : null);
                foreach (var attribute in holder) sources.Add(new LaneSource(attribute, holder, name, start, end));
            }
            return sources;
        }

        /// <summary>
        /// The stretch (0..1) of an enclosing level's time that the member shown covers: the
        /// holder at <paramref name="holderIndex"/> in the open path, or the composition at
        /// -1; the members' shares of their levels compounded down to the member shown.
        /// </summary>
        private (double Start, double End) StretchOfShownLevel(int holderIndex)
        {
            double start = 0, end = 1;
            for (int i = holderIndex + 1; i < _openPath.Count; i++)
            {
                IReadOnlyList<FormTimelineMember> siblings = i == 0
                    ? (IReadOnlyList<FormTimelineMember>?)_customForm?.Members ?? Array.Empty<FormTimelineMember>()
                    : (IReadOnlyList<FormTimelineMember>?)ChildrenOf(_openPath[i - 1]) ?? Array.Empty<FormTimelineMember>();
                var (s, e) = ShareOf(_openPath[i], siblings);
                double span = end - start;
                end = start + span * e;
                start += span * s;
            }
            return (start, end);
        }

        /// <summary>A member's share (0..1) of the level it sits in, by the members' weights.</summary>
        private static (double Start, double End) ShareOf(FormTimelineMember member, IReadOnlyList<FormTimelineMember> siblings)
        {
            double total = siblings.Sum(MemberWeight);
            if (total <= 0) return (0, 1);
            double before = 0;
            foreach (var sibling in siblings)
            {
                double weight = MemberWeight(sibling);
                if (ReferenceEquals(sibling, member)) return (before / total, (before + weight) / total);
                before += weight;
            }
            return (0, 1);
        }

        /// <summary>
        /// The row under the timeline and the lanes below it, for the level now shown
        /// (D461): an asset button for every asset applied to its whole, then for those of
        /// the levels enclosing it; a function lane for each OPENED asset that has a
        /// curve. Lanes already standing for the same assets are kept (so nothing being
        /// drawn is interrupted); otherwise they are made afresh.
        /// </summary>
        private void RebuildAttributeLanes()
        {
            var all = LaneSources();
            RebuildShownAssetButtons(all);
            var sources = all.Where(s => _openAssets.Contains(s.Attribute)).SelectMany(LanesOf).ToList();
            bool same = sources.Count == _attributeLaneRows.Count
                && sources.Zip(_attributeLaneRows).All(p =>
                    ReferenceEquals(p.First.Attribute, p.Second.Attribute)
                    && ReferenceEquals(p.First.Atom, p.Second.Atom)
                    && ReferenceEquals(p.First.Holder, p.Second.Holder)
                    && p.First.Start == p.Second.StretchStart
                    && p.First.End == p.Second.StretchEnd);
            if (!same)
            {
                AttributeLanesPanel.Children.Clear();
                _attributeLaneRows.Clear();
                foreach (var source in sources)
                {
                    var row = BuildAttributeLaneRow(source);
                    _attributeLaneRows.Add(row);
                    AttributeLanesPanel.Children.Add(row.Row);
                }
            }
            AttributeLaneDropText.Text = _customForm == null || all.Count > 0
                ? string.Empty
                : $"Drop a palette button here to apply its asset to the whole of {ShownLevelName}";
            QueueAttributeLanesPosition();
        }

        /// <summary>
        /// The asset buttons in the row under the timeline (D461): the level shown's own
        /// assets first, then each enclosing level's, dimmer. An asset button whose lane is open is
        /// framed in teal.
        /// </summary>
        private void RebuildShownAssetButtons(List<LaneSource> sources)
        {
            ShownAssetButtons.Children.Clear();
            foreach (var source in sources)
            {
                bool own = source.Start <= 0 && source.End >= 1 && ReferenceEquals(source.Holder, ShownLevelAttributes);
                string scope = own
                    ? $"the whole of {source.HolderName}"
                    : $"the whole of {source.HolderName}; opened here it shows the stretch over {ShownLevelName}";
                var button = BuildAssetButton(source.Attribute, scope, dim: !own,
                    open: () => ToggleAssetLane(source.Attribute, scope),
                    remove: () => RemoveAsset(source.Holder, source.Attribute));
                ShownAssetButtons.Children.Add(button);
            }
        }

        /// <summary>
        /// One asset's button, on a block or in the row under the timeline (D461):
        /// its name, truncated as needed; a double-click opens it, a right-click offers
        /// Edit definition and Remove. Framed in teal while its lane is open.
        /// </summary>
        private Border BuildAssetButton(ZyAttribute attribute, string scope, bool dim, Action open, Action remove)
        {
            bool laneOpen = _openAssets.Contains(attribute) && attribute.HasCurveLanes;
            bool onAtoms = attribute.TimeShapeTarget is TimeShapeTarget.Atoms or TimeShapeTarget.Both;
            var button = new Border
            {
                Background = Brushes.Black,
                BorderBrush = laneOpen ? HighlightTextBrush : NormalBorderBrush,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(5, 1, 5, 1),
                Margin = new Thickness(2, 1, 2, 1),
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center,
                Tag = attribute,
                ToolTip = (attribute.Description.Length > 0 ? attribute.Description + "\n\n" : "") +
                          $"Applies to {scope}.\n" +
                          (!attribute.HasCurveLanes
                              ? "No curve (time shape None or Constant): double-click opens its definition."
                              : attribute.ModulatesAtoms
                                  ? "Double-click to open its own curve, 0.0 to 1.0, which modulates its atoms, and a lane for each atom whose time shape is Curve; again to close them."
                              : onAtoms
                                  ? "Double-click to open a lane under the timeline for each atom whose time shape is Curve; again to close them."
                                  : "Double-click to open its curve in a lane under the timeline; again to close it.") +
                          "\nRight-click to edit its definition or remove it.",
                Child = new TextBlock
                {
                    Text = attribute.DisplayName,
                    FontSize = 9,
                    Foreground = dim ? DimTextBrush : Brushes.White,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    TextWrapping = TextWrapping.NoWrap,
                    MaxWidth = MaxAttributeNameWidth,
                },
            };
            button.MouseLeftButtonDown += (_, e) =>
            {
                // An asset button is not the block it stands on: no selection, no drag.
                e.Handled = true;
                if (e.ClickCount == 2) open();
            };
            button.MouseRightButtonUp += (_, e) =>
            {
                e.Handled = true;
                var menu = new ContextMenu();
                menu.Items.Add(new MenuItem { Header = $"“{attribute.DisplayName}” — {scope}", IsEnabled = false });
                var edit = new MenuItem { Header = "Edit definition…" };
                edit.Click += (_, _) => OpenAttributeForExamination(attribute, scope);
                menu.Items.Add(edit);
                var delete = new MenuItem { Header = "Remove", ToolTip = $"Takes this asset off {scope}, with its curve." };
                delete.Click += (_, _) => remove();
                menu.Items.Add(delete);
                menu.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
                menu.IsOpen = true;
            };
            return button;
        }

        /// <summary>
        /// A block's asset lane (D461): the 30 px band at the bottom of a section's or a
        /// division's block, under a line, holding the asset buttons for the assets applied
        /// to the whole member. Double-clicking an asset button opens the member to fill the
        /// timeline with the asset's lane open under it.
        /// </summary>
        private Border BuildMemberAssetLane(FormTimelineMember member)
        {
            var assetButtons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(3, 0, 3, 0),
            };
            string scope = $"the whole of {LevelName(member)}";
            foreach (var attribute in member.TimelineAttributes)
            {
                var asset = attribute;
                assetButtons.Children.Add(BuildAssetButton(asset, scope, dim: false,
                    open: () => OpenAssetOfMember(member, asset),
                    remove: () => RemoveAsset(member.TimelineAttributes, asset)));
            }
            return new Border
            {
                BorderBrush = LaneLineBrush,
                BorderThickness = new Thickness(0, 1, 0, 0),
                Background = Brushes.Transparent,
                ClipToBounds = true,
                Child = assetButtons,
            };
        }

        /// <summary>Opens or closes an asset of the level shown (D461): one with a curve has
        /// its lane opened or put away; one without opens its definition.</summary>
        private void ToggleAssetLane(ZyAttribute attribute, string scope)
        {
            if (!attribute.HasCurveLanes)
            {
                OpenAttributeForExamination(attribute, scope);
                return;
            }
            if (!_openAssets.Remove(attribute)) _openAssets.Add(attribute);
            TraceLogger.LogInspectorEvent("Sketch",
                $"Asset '{attribute.DisplayName}' {(_openAssets.Contains(attribute) ? "opened: its lane is under the timeline" : "closed")}.");
            RebuildAttributeLanes();
        }

        /// <summary>
        /// Opens an asset from its asset button on a member's block (D461): the member is opened
        /// so it fills the timeline, and the asset's lane opens under it, the full width,
        /// its subsections marked. An asset with no curve opens its definition instead.
        /// </summary>
        private void OpenAssetOfMember(FormTimelineMember member, ZyAttribute attribute)
        {
            string scope = $"the whole of {LevelName(member)}";
            if (!attribute.HasCurveLanes)
            {
                OpenAttributeForExamination(attribute, scope);
                return;
            }
            _openAssets.Add(attribute);
            if (CanOpen(member) && LevelIndexOf(member) >= 0)
                OpenContainer(member);
            else
                RebuildAttributeLanes();
            TraceLogger.LogInspectorEvent("Sketch",
                $"Asset '{attribute.DisplayName}' opened from the block of {LevelName(member)}.");
        }

        /// <summary>Takes an asset off the member (or composition) it was applied to.</summary>
        private void RemoveAsset(List<ZyAttribute> holder, ZyAttribute attribute)
        {
            if (!holder.Remove(attribute)) return;
            _openAssets.Remove(attribute);
            TraceLogger.LogInspectorEvent("Sketch",
                $"Asset '{attribute.DisplayName}' taken off the whole of its member.");
            RebuildTimeline();
        }

        /// <summary>One lane: a header line with the attribute's name, its level and (for an
        /// enclosing level's) the member whose stretch it shows, and Remove; the function
        /// lane with its inert member markers laid over its plot. An enclosing level's lane
        /// starts from the stretch of its curve the member shown covers (D451).</summary>
        private AttributeLaneRow BuildAttributeLaneRow(LaneSource source)
        {
            _laneStandIn ??= new Composition(surfaceChannelCount: 0,
                initialMeasureCount: TimeCurveLaneMapping.Measures);
            var attribute = source.Attribute;
            // An atom's lane holds the atom's own curve (D456 fourth amendment); the
            // range the atom carries is the lane's bottom and top, so it is named in the
            // header line beside the atom's symbol.
            var atom = source.Atom;
            // Under Both the asset's own lane is its modulation, 0.0 to 1.0 (D456 sixth
            // amendment), and says so.
            string laneName = atom == null
                ? attribute.ModulatesAtoms
                    ? $"{attribute.DisplayName}: 0.0 to 1.0, modulating its atoms"
                    : attribute.DisplayName
                : $"{attribute.DisplayName}: {atom.SymbolName} {atom.Value}".TrimEnd();
            bool stretch = source.Start > 0 || source.End < 1;
            // A modulation not drawn yet starts as a level line at 1.0, which changes
            // nothing (D456 sixth amendment); every other lane at the middle.
            var whole = (atom != null ? atom.TimeCurve : attribute.TimeCurve)
                        ?? (atom == null && attribute.ModulatesAtoms ? TimeCurve.Level(1.0) : TimeCurve.Level());

            var lane = new FunctionChannelLane
            {
                HorizontalAlignment = HorizontalAlignment.Left,
                RecordsUndo = false,
            };
            lane.Composition = _laneStandIn;
            lane.Curve = TimeCurveLaneMapping.ToLaneCurve(
                stretch ? TimeCurveLaneMapping.StretchOf(whole, source.Start, source.End) : whole);
            lane.HeaderText = atom == null ? attribute.DisplayName : $"{attribute.DisplayName}: {atom.SymbolName}";
            lane.ShowMeasureLines = false;
            lane.VerticalScale = 1.5;
            lane.IsOpen = true;
            AttributeLaneRow built = null!;
            lane.GestureEnded += (_, _) => StoreLaneCurve(built);

            var markers = new Canvas { IsHitTestVisible = false };
            var plotHost = new Grid { ClipToBounds = true };
            plotHost.Children.Add(lane);
            plotHost.Children.Add(markers);

            var remove = new Button
            {
                Content = "Remove",
                FontSize = 10,
                Padding = new Thickness(8, 0, 8, 0),
                Margin = new Thickness(6, 0, 0, 0),
                ToolTip = $"Takes this attribute off the whole of {source.HolderName}, with its curve.",
            };
            remove.Click += (_, _) => RemoveAsset(built.Holder, built.Attribute);
            // Close puts the lane away; the asset stays applied (D461).
            var close = new Button
            {
                Content = "Close",
                FontSize = 10,
                Padding = new Thickness(8, 0, 8, 0),
                Margin = new Thickness(6, 0, 0, 0),
                ToolTip = atom == null
                    ? "Puts this lane away. The asset stays applied; double-click its asset button to open it again."
                    : "Puts this asset's lanes away. The asset stays applied; double-click its asset button to open them again.",
            };
            close.Click += (_, _) =>
            {
                _openAssets.Remove(built.Attribute);
                RebuildAttributeLanes();
            };
            var name = new TextBlock
            {
                Text = stretch
                    ? $"{laneName} — the whole of {source.HolderName}, its stretch over {ShownLevelName}"
                    : $"{laneName} — the whole of {source.HolderName}",
                FontSize = 11,
                Foreground = Brushes.White,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                ToolTip = attribute.Description,
            };
            var header = new DockPanel { Margin = new Thickness(0, 2, 0, 1), LastChildFill = true };
            DockPanel.SetDock(remove, Dock.Right);
            DockPanel.SetDock(close, Dock.Right);
            header.Children.Add(remove);
            header.Children.Add(close);
            header.Children.Add(name);

            var row = new Grid();
            row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(header, 0);
            Grid.SetRow(plotHost, 1);
            row.Children.Add(header);
            row.Children.Add(plotHost);
            built = new AttributeLaneRow
            {
                Attribute = attribute,
                Atom = atom,
                Holder = source.Holder,
                StretchStart = source.Start,
                StretchEnd = source.End,
                Row = row,
                PlotHost = plotHost,
                Lane = lane,
                Markers = markers,
            };
            return built;
        }

        /// <summary>Places the lanes after the next layout pass, when the strip's blocks
        /// stand where this rebuild or scroll put them.</summary>
        private void QueueAttributeLanesPosition()
        {
            if (_attributeLanesPositionQueued) return;
            _attributeLanesPositionQueued = true;
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(() =>
            {
                _attributeLanesPositionQueued = false;
                PositionAttributeLanes();
            }));
        }

        /// <summary>
        /// Each lane's plot runs from the left edge of the first block on the strip to the
        /// right edge of the last (the composition's own block, or an empty container's
        /// placeholder, when no member stands there), following the strip's scroll and
        /// scale; the members shown are marked by inert vertical lines at the places their
        /// boundaries fall in the level's time.
        /// </summary>
        private void PositionAttributeLanes()
        {
            if (_attributeLaneRows.Count == 0) return;
            if (!TryFindShownContent(out var first, out var last)) return;
            var boundaries = ShownLevelBoundaries();

            foreach (var row in _attributeLaneRows)
            {
                double left = first.TranslatePoint(new Point(0, 0), row.PlotHost).X;
                double right = last.TranslatePoint(new Point(last.ActualWidth, 0), row.PlotHost).X;
                double width = System.Math.Max(8, right - left);
                // The lane's plot starts one pixel in from its frame: set it one pixel
                // left of the content and two wider.
                row.Lane.Margin = new Thickness(left - 1, 0, 0, 0);
                row.Lane.Width = width + 2;
                row.Lane.PixelsPerUnit = width / TimeCurveLaneMapping.TotalQuarters;

                // D461 first amendment: a block is held open at its minimum width however
                // little time it has, so the blocks are not in proportion to time. Each
                // boundary's line stands where the blocks meet on the strip, and the lane's
                // scale is bent to match, so every member's stretch of the curve lies
                // under that member's block.
                var drawn = DrawnBoundaries(row.PlotHost, left, width, boundaries.Count);
                var marks = drawn ?? boundaries;
                row.Lane.HorizontalWarp = drawn == null ? null : LaneWarp(boundaries, drawn);
                // D472: the gray marker lines are the lane's unit division lines, the places
                // a Shift+click sends a control point to.
                row.Lane.DivisionLines = boundaries.Select(b => b * TimeCurveLaneMapping.TotalQuarters).ToList();

                row.Lane.UpdateLayout();
                row.Markers.Children.Clear();
                // The plot sits above the lane's 16 px footer.
                double bottom = System.Math.Max(2, row.Lane.ActualHeight - 17);
                foreach (double p in marks)
                {
                    double x = left + p * width;
                    row.Markers.Children.Add(new Line
                    {
                        X1 = x, X2 = x,
                        Y1 = 1, Y2 = bottom,
                        Stroke = LaneMarkerBrush,
                        StrokeThickness = 1,
                        SnapsToDevicePixels = true,
                    });
                }
            }
        }

        /// <summary>
        /// Where the boundaries between the blocks on the strip are DRAWN, as shares (0..1)
        /// of the lane's width: the middle of the gap between one block's right edge and
        /// the next one's left (D461 first amendment). Null when the strip does not show
        /// one block per member (the composition's own rectangle, an empty container).
        /// </summary>
        private List<double>? DrawnBoundaries(FrameworkElement plotHost, double left, double width, int count)
        {
            if (count == 0 || _layoutBlocks.Count != count + 1 || width <= 0) return null;
            var result = new List<double>(count);
            for (int i = 0; i < count; i++)
            {
                var a = _layoutBlocks[i].block;
                var b = _layoutBlocks[i + 1].block;
                double aRight = a.TranslatePoint(new Point(a.ActualWidth, 0), plotHost).X;
                double bLeft = b.TranslatePoint(new Point(0, 0), plotHost).X;
                result.Add(System.Math.Clamp(((aRight + bLeft) / 2 - left) / width, 0, 1));
            }
            return result;
        }

        /// <summary>The knots bending a lane's scale so each boundary's time is drawn at
        /// its block boundary: (time, drawn place), both in the lane's quarters.</summary>
        private static List<(double Quarters, double Drawn)> LaneWarp(List<double> times, List<double> drawn)
        {
            double total = TimeCurveLaneMapping.TotalQuarters;
            var knots = new List<(double, double)> { (0, 0) };
            for (int i = 0; i < times.Count; i++)
                knots.Add((times[i] * total, drawn[i] * total));
            knots.Add((total, total));
            return knots;
        }

        /// <summary>The first and last elements standing on the strip for the level shown.</summary>
        private bool TryFindShownContent(out FrameworkElement first, out FrameworkElement last)
        {
            if (_layoutBlocks.Count > 0)
            {
                first = _layoutBlocks[0].block;
                last = _layoutBlocks[^1].block;
            }
            else if (_compositionBlockElement != null) first = last = _compositionBlockElement;
            else if (_emptyPlaceholderElement != null) first = last = _emptyPlaceholderElement;
            else { first = last = null!; return false; }
            return first.IsVisible && last.IsVisible && last.ActualWidth > 0;
        }

        /// <summary>Where the boundaries between the members shown fall, as shares (0..1)
        /// of the level's time: at the composition's own block, its top-level members.</summary>
        private List<double> ShownLevelBoundaries()
        {
            IReadOnlyList<FormTimelineMember> members =
                OpenedContainer == null && _atComposition
                    ? (IReadOnlyList<FormTimelineMember>?)_customForm?.Members ?? Array.Empty<FormTimelineMember>()
                    : CurrentLevel;
            var result = new List<double>();
            double total = members.Sum(MemberWeight);
            if (members.Count < 2 || total <= 0) return result;
            double running = 0;
            for (int i = 0; i < members.Count - 1; i++)
            {
                running += MemberWeight(members[i]);
                result.Add(running / total);
            }
            return result;
        }

        /// <summary>A finished gesture on a lane: its curve becomes the attribute's time
        /// shape, kept in proportions of the level's time; on an enclosing level's lane it
        /// is spliced into that level's curve over the stretch shown, the rest of the curve
        /// as it was (D451); one sketch edit.</summary>
        private void StoreLaneCurve(AttributeLaneRow row)
        {
            if (row.Lane.Curve is not { } curve) return;
            var drawn = TimeCurveLaneMapping.FromLaneCurve(curve);
            if (!drawn.IsValid) return;
            // An atom's lane stores the atom's own curve (D456 fourth amendment); the
            // attribute's own lane, under Both its modulation (sixth amendment), stores
            // the attribute's curve below.
            if (row.Atom is { } atom)
            {
                atom.TimeCurve = row.IsStretch
                    ? TimeCurveLaneMapping.Spliced(atom.TimeCurve ?? TimeCurve.Level(),
                        row.StretchStart, row.StretchEnd, drawn)
                    : drawn;
                RecordSketchEditIfChanged();
                return;
            }
            var attribute = row.Attribute;
            attribute.TimeCurve = row.IsStretch
                ? TimeCurveLaneMapping.Spliced(
                    attribute.TimeCurve ?? (attribute.ModulatesAtoms ? TimeCurve.Level(1.0) : TimeCurve.Level()),
                    row.StretchStart, row.StretchEnd, drawn)
                : drawn;
            // Drawing in the lane makes the shape a Curve (D456).
            attribute.TimeShape = BasicCurveShape.Curve;
            RecordSketchEditIfChanged();
        }

        private void AttributeLaneDropZone_DragOver(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(PaletteButtonDragFormat)) return;
            e.Effects = DragDropEffects.Copy;
            e.Handled = true;
            AttributeLaneDropZone.Background = LaneHoverFill;
        }

        private void AttributeLaneDropZone_DragLeave(object sender, DragEventArgs e)
            => AttributeLaneDropZone.Background = Brushes.Transparent;

        /// <summary>A palette button dropped under the timeline applies its asset to the
        /// whole of the level shown (D450 first amendment); its asset button joins the row there,
        /// and its lane opens when the asset is opened (D461).</summary>
        private void AttributeLaneDropZone_Drop(object sender, DragEventArgs e)
        {
            AttributeLaneDropZone.Background = Brushes.Transparent;
            if (e.Data.GetData(PaletteButtonDragFormat) is not PaletteButtonDefinition definition) return;
            e.Handled = true;
            ApplyToShownLevel(definition.Attribute);
        }

        /// <summary>Applies a copy of an attribute to the whole of the level shown.</summary>
        internal void ApplyToShownLevel(ZyAttribute prototype)
        {
            var list = ShownLevelAttributes;
            if (list == null) return;
            if (TrySetKeyFromModeAttribute(OpenedContainer, prototype)) return;
            var attribute = prototype.Clone();
            list.Add(attribute);
            TraceLogger.LogInspectorEvent("Sketch",
                $"Asset '{attribute.DisplayName}' applied to the whole of {ShownLevelName}; its asset button is under the timeline.");
            RebuildTimeline();
        }

        /// <summary>
        /// Selecting a form APPENDS its section template to the end of the
        /// timeline's top level. Any number of forms may be added this way —
        /// the same form repeatedly (multiple-forms rule, 2026-07-27, which
        /// replaced the old load-once rule). After each load the selection
        /// resets so the next pick — including the same form — fires again.
        /// The timeline stays freely editable.
        /// </summary>
        private void FormTemplateCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_templateComboUpdating) return;
            if ((FormTemplateCombo.SelectedItem as ComboBoxItem)?.Tag is not string templateName) return;

            // Stock forms first, then the forms the user has saved. A saved form
            // may not take a stock form's name, so the two can never collide.
            var template = FormTemplateLibrary.Create(templateName)
                           ?? FormTemplateStore.Instance.Create(templateName);
            if (template == null) return;

            // The form always belongs to the loaded composition (A19); with no
            // composition the gate keeps this unreachable, but never create a
            // detached form here.
            if (_customForm == null) return;

            // The pick goes INTO its target — the selected member, or failing
            // that the opened container, at any level (rulings D75, D89, D204)
            // — and appends at the top level only when there is neither. Both
            // are operations of the form, not of this view (ruling D78) — each
            // decides for itself whether it is allowed and reports a refusal
            // by returning nothing.
            var fillTarget = FormPickTarget();
            int divisionCount = template.Members.Count(m => m is FormDivision);
            int sectionCount = SectionsIn(template.Members);
            int heldBefore = fillTarget == null ? 0 : ChildrenOf(fillTarget)!.Count;

            // A fill lands where the strip is standing — inside the opened
            // container, or in a member selected on the shown level — so the
            // view is left exactly where he is working (D204; until it, an
            // append from over an open container closed back to the top).

            IReadOnlyList<FormTimelineMember>? added = fillTarget != null
                ? SketchFormOperations.AddFormInto(fillTarget, template, FormPickTargetLevel(fillTarget))
                : SketchFormOperations.AppendForm(_customForm, template);

            if (added == null)
            {
                // A refusal used to do nothing and SAY nothing, which is what a
                // pick that appeared to be ignored looked like from the outside
                // (his report, 2026-08-02: "Nothing happens"). Every refusal now
                // names itself in the Inspector, with what was selected when it
                // happened — the two together are enough to tell a rule that
                // refused from a selection that was not there.
                TraceLogger.LogInspectorEvent("Sketch",
                    $"Form template '{templateName}' NOT added — " +
                    (fillTarget != null
                        ? $"refused into {ContainerKindWord(fillTarget).ToLowerInvariant()} " +
                          $"'{ContainerLabel(fillTarget)}' (it nests {SketchFormOperations.DepthOf(template)} deep)."
                        : $"nothing is selected, so this was an append at the top level, which holds " +
                          $"{_customForm.Members.Count(m => m is FormDivision)} division(s) and " +
                          $"{_customForm.Members.Count(m => m is FormSection)} loose section(s) — " +
                          "a form's sections cannot stand beside a division. Click the division it should go inside."));
                ResetTemplateSelection();
                RefreshSketchBody();
                return;
            }
            // A form appended to the TOP level is named on the composition's
            // rectangle after its title (D438 fourth amendment).
            if (fillTarget == null)
                _customForm.TopLevelForms.Add(
                    string.IsNullOrWhiteSpace(template.Name) ? templateName : template.Name);

            // A fill reports what LANDED, not what the template held: a form of
            // divisions goes in with each division re-expressed as a section
            // holding subsections (ruling D88), so the template's own counts no
            // longer describe the result. It also says whether the form JOINED
            // sections already there (ruling D89) or arrived in an empty one.
            string wentInto = fillTarget == null
                ? string.Empty
                : $"{ContainerKindWord(fillTarget).ToLowerInvariant()} '{ContainerLabel(fillTarget)}'";
            string joined = heldBefore == 0
                ? string.Empty
                : $" beside the {heldBefore} already there";
            TraceLogger.LogInspectorEvent("Sketch",
                fillTarget != null
                    ? divisionCount == 0
                        ? $"Form template '{templateName}' put into {wentInto}{joined} — " +
                          $"{SectionsIn(added)} section(s)."
                        : $"Form template '{templateName}' put into {wentInto}{joined} — its " +
                          $"{divisionCount} division(s) became sections; {SectionsIn(added)} section(s) in all."
                    : divisionCount == 0
                        ? $"Form template '{templateName}' added — {sectionCount} section(s) appended to the timeline."
                        : $"Form template '{templateName}' added — {divisionCount} division(s) holding {sectionCount} section(s) appended to the timeline.");

            ResetTemplateSelection();
            RefreshSketchBody();

            // No form-length warning follows: a composition carries no length (D74
            // first amendment, 2026-11-22), so there is nothing to measure a form against.
        }

        /// <summary>
        /// Clears the combo's selection so the same form can be picked again —
        /// a combo raises SelectionChanged only when the selection CHANGES.
        /// </summary>
        private void ResetTemplateSelection()
        {
            _templateComboUpdating = true;
            FormTemplateCombo.SelectedIndex = -1;
            _templateComboUpdating = false;
        }

        private static Brush CategoryBrush(FormSectionCategory category) => category switch
        {
            FormSectionCategory.Initial => InitialBrush,
            FormSectionCategory.Medial => MedialBrush,
            FormSectionCategory.Terminal => TerminalBrush,
            FormSectionCategory.Connective => ConnectiveBrush,
            _ => NeutralBrush,
        };

        // ── Palette item interaction (hover, click, drag-out) ─────────────────

        private void PaletteItem_MouseEnter(object sender, MouseEventArgs e)
        {
            if (sender is Border border) border.BorderBrush = HoverBorderBrush;
        }

        private void PaletteItem_MouseLeave(object sender, MouseEventArgs e)
        {
            if (sender is Border border) border.BorderBrush = NormalBorderBrush;
            _dragArmed = false;
        }

        // ── Button palette (named buttons + the definition control) ────────────

        /// <summary>
        /// Fills the strip from the bound composition's local palette (D469), in its
        /// order; empties it when no composition is bound. The buttons carry the
        /// composition's own attribute objects, so the strip and the saved palette
        /// are one list seen twice.
        /// </summary>
        private void LoadLocalPalette()
        {
            _paletteButtons.Clear();
            if (_composition == null) return;
            foreach (var attribute in _composition.SketchPalette)
                _paletteButtons.Add(new PaletteButtonDefinition { Attribute = attribute });
        }

        /// <summary>
        /// Local's half of a submit (D469): the attribute joins the composition's
        /// local palette, saved with the composition, and a button for it joins the
        /// strip. The palette takes every attribute, so nothing is refused here.
        /// </summary>
        private void AddToLocalPalette(ZyAttribute attribute)
        {
            _paletteButtons.Add(new PaletteButtonDefinition { Attribute = attribute });
            if (_composition == null) return;
            _composition.SketchPalette.Add(attribute);
            _composition.NoteSketchPaletteChanged();
            RecordSketchEditIfChanged();   // a button added is a sketch edit (D199 fourth amendment)
        }

        /// <summary>
        /// The button's Delete: it leaves the strip and the composition's local
        /// palette. Members it was dropped on keep their copies; the system
        /// attribute library, if the attribute went there too, keeps its own.
        /// </summary>
        private void RemoveFromLocalPalette(PaletteButtonDefinition definition)
        {
            _paletteButtons.Remove(definition);
            if (_composition == null) return;
            if (_composition.SketchPalette.Remove(definition.Attribute))
            {
                _composition.NoteSketchPaletteChanged();
                RecordSketchEditIfChanged();   // a button deleted is a sketch edit (D199 fourth amendment)
            }
        }

        private void NewPaletteButtonToggle_Click(object sender, RoutedEventArgs e)
        {
            AttributeDefiner.Visibility = AttributeDefiner.Visibility == Visibility.Visible
                ? Visibility.Collapsed
                : Visibility.Visible;
        }

        private void PaletteButton_MouseDown(object sender, MouseButtonEventArgs e)
        {
            _dragStartPoint = e.GetPosition(this);
            _dragArmed = true;
        }

        private void PaletteButton_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_dragArmed || e.LeftButton != MouseButtonState.Pressed) return;
            if (sender is not Border { Tag: PaletteButtonDefinition definition } border) return;

            var pos = e.GetPosition(this);
            if (System.Math.Abs(pos.X - _dragStartPoint.X) < DragThreshold &&
                System.Math.Abs(pos.Y - _dragStartPoint.Y) < DragThreshold) return;

            _dragArmed = false;
            DragDrop.DoDragDrop(border, new DataObject(PaletteButtonDragFormat, definition), DragDropEffects.Copy);
        }

        /// <summary>
        /// A palette button's right-click menu. At present its only option is
        /// Delete, which removes the button from the palette (sections
        /// already created from it are untouched — drops copy the attributes).
        /// </summary>
        private void PaletteButton_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (sender is not Border { Tag: PaletteButtonDefinition definition }) return;
            e.Handled = true;

            var menu = new ContextMenu();
            var delete = new MenuItem { Header = "Delete" };
            delete.Click += (_, _) => RemoveFromLocalPalette(definition);
            menu.Items.Add(delete);
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
            menu.IsOpen = true;
        }

        // ── Timeline drag/drop (sections) ────────────────────────────────────

        private void Timeline_DragOver(object sender, DragEventArgs e)
        {
            bool isAsset = e.Data.GetDataPresent(PaletteButtonDragFormat);
            bool isMove = e.Data.GetDataPresent(MoveDataFormat);
            bool isPullOut = e.Data.GetDataPresent(PullOutDataFormat);
            if (!isAsset && !isMove && !isPullOut)
            {
                e.Effects = DragDropEffects.None;
                e.Handled = true;
                return;
            }

            e.Effects = isAsset ? DragDropEffects.Copy : DragDropEffects.Move;
            e.Handled = true;

            double mouseX = e.GetPosition(TimelineCanvas).X;

            // An asset is never a member of the form (D461): it goes ONTO the block
            // under the pointer, which is lit, or onto the level shown; no insertion
            // point is offered for it.
            if (isAsset)
            {
                HideDropIndicator();
                LightAssetDropTarget(BlockAtCanvasX(mouseX));
                return;
            }

            // The carried copy travels with the pointer along the line.
            if (isPullOut) PositionCarryGhost(e.GetPosition(CarryOverlay));

            ShowDropIndicator(InsertIndexFromX(mouseX, out double indicatorX), indicatorX);
        }

        private void Timeline_DragLeave(object sender, DragEventArgs e)
        {
            HideDropIndicator();
            LightAssetDropTarget(null);
        }

        // The block lit under an asset being dragged, and the border it had.
        private Border? _assetDropTargetBlock;
        private Brush? _assetDropTargetBrush;

        /// <summary>Lights the block an asset would be applied to (null: none).</summary>
        private void LightAssetDropTarget(Border? block)
        {
            if (ReferenceEquals(block, _assetDropTargetBlock)) return;
            if (_assetDropTargetBlock != null) _assetDropTargetBlock.BorderBrush = _assetDropTargetBrush;
            _assetDropTargetBlock = block;
            _assetDropTargetBrush = block?.BorderBrush;
            if (block != null) block.BorderBrush = HighlightTextBrush;
        }

        /// <summary>The member block standing at a point on the strip, if any.</summary>
        private Border? BlockAtCanvasX(double x)
        {
            foreach (var (block, _) in _layoutBlocks)
            {
                double left = Canvas.GetLeft(block);
                if (double.IsNaN(left)) continue;
                if (x >= left && x <= left + block.Width && block.Tag is FormTimelineMember) return block;
            }
            return null;
        }

        /// <summary>
        /// Applies a copy of an asset to the WHOLE of a member (D461): it joins the
        /// member's assets and is shown on its block. Nothing is added to the form.
        /// </summary>
        internal void ApplyAssetToMember(FormTimelineMember member, ZyAttribute prototype)
        {
            if (TrySetKeyFromModeAttribute(member, prototype, offerSections: true)) return;
            var attribute = prototype.Clone();
            member.TimelineAttributes.Add(attribute);
            TraceLogger.LogInspectorEvent("Sketch",
                $"Asset '{attribute.DisplayName}' applied to the whole of {LevelName(member)}.");
            RebuildTimeline();
        }

        /// <summary>
        /// D592: a Mode attribute dropped on a level IS that level's key signature, since two
        /// attributes of one sememe cannot stand at one place. Where a key signature already
        /// stands there (set at that level or followed from the one enclosing it), the composer
        /// decides: change it to the attribute's mode, or keep it. True when the drop was taken
        /// as a key (set, or kept at his word); false for an attribute of another sememe, or one
        /// naming no mode the key list knows, which is applied as an attribute.
        /// <para>
        /// D592 first amendment (his words 2026-12-18: "it needs two more options: add a Mixolydian
        /// mode section. Place in existing section."): dropped on a member's block
        /// (<paramref name="offerSections"/>), the box also offers a NEW SECTION in the attribute's
        /// mode, its key signature, either right after the member on the same level or inside the
        /// member at the end of what it holds; the member's own key stands.
        /// </para>
        /// <para>
        /// D592 second amendment: the box comes too where no key signature stands and the mode there
        /// is a style's or that of a Mode attribute placed before; and where both stand, it says so.
        /// </para>
        /// </summary>
        private bool TrySetKeyFromModeAttribute(FormTimelineMember? member, ZyAttribute prototype, bool offerSections = false)
        {
            if (_customForm is null || prototype.PrimarySymbol != ZySymbol.Mode) return false;
            if (Services.Editing.SketchKeyMirror.KeyOf(prototype) is not { } key) return false;

            var standing = SketchSignatures.KeyAt(_customForm, member);
            string level = LevelName(member);
            bool anotherKey = standing.Owner is not null && !Services.Editing.SketchKeyMirror.Same(standing.Value, key);
            var met = Services.Editing.KeyMeetsMode.InSketch(_composition, member, key);
            if (anotherKey || met is not null)
            {
                var choices = new List<string> { anotherKey ? $"Change the key signature to {key.Name}" : met!.SetText };
                var actions = new List<Action?> { null };
                if (offerSections && member is FormSection && LevelIndexOf(member) >= 0)
                {
                    choices.Add($"Add a {key.Name} section after \"{ContainerLabel(member)}\"");
                    actions.Add(() => AddModeSection(member, key, prototype, met, inside: false));
                }
                if (offerSections && member is FormSection or FormDivision
                    && SketchFormOperations.CanAddSection(_customForm, member, FormPickTargetLevel(member)))
                {
                    choices.Add($"Place a {key.Name} section inside \"{ContainerLabel(member!)}\"");
                    actions.Add(() => AddModeSection(member!, key, prototype, met, inside: true));
                }

                string keep = anotherKey ? $"Keep {standing.Value.Name}" : met!.KeepText;
                string message = (anotherKey ? $"{level} stands in {standing.Value.Name}, its key signature. " : "")
                    + (met is not null ? met.Says + " " : "")
                    + $"The attribute '{prototype.DisplayName}' says {key.Name}. Two modes cannot stand at one place."
                    + (met is not null ? $"\n\nIf you set it, {met.Outcome}" : "");
                int choice = ModeDropAskOverride != null
                    ? ModeDropAskOverride(message, choices)
                    : Dialogs.MessageBoxLite.ShowChoices(message, "Mode and Key Signature", Window.GetWindow(this),
                        choices, cancelButtonText: keep);
                if (choice < 0 || choice >= choices.Count)
                {
                    TraceLogger.LogInspectorEvent("Sketch", $"Asset '{prototype.DisplayName}' not applied to {level}: "
                        + (anotherKey ? $"its key signature {standing.Value.Name} kept." : $"{string.Join(" and ", met!.Modes)} kept."));
                    return true;
                }
                if (actions[choice] is { } addSection)
                {
                    addSection();
                    return true;
                }
            }
            met?.Approve();
            SketchSignatures.SetKey(_customForm, member, key);
            var others = prototype.Atoms.Where(a => a.Symbol is not ZySymbol.Mode and not ZySymbol.Tonic).Select(a => a.Symbol.ToString()).ToList();
            TraceLogger.LogInspectorEvent("Sketch",
                $"Asset '{prototype.DisplayName}' sets the key signature of {level} to {key.Name} (D592: a Mode attribute is the key signature)."
                + (others.Count > 0 ? $" Its other atoms ({string.Join(", ", others)}) are not kept." : "")
                + (met is not null ? $" {met.Outcome}" : ""));
            SignatureChanged();
            MirrorKeysToScore();
            return true;
        }

        /// <summary>
        /// D592 second amendment (his "Yes, add that question", 2026-12-28): before a key set in the
        /// drawer stands, the composer is asked where another mode already stands there by an
        /// attribute, a style's or a placed one. True when it may be set: nothing stands in its way,
        /// or the composer sets it all the same, and the attribute is then dealt with. False when the
        /// mode is kept: the drawer shows again what stood.
        /// </summary>
        private bool KeyMayBeSet(FormTimelineMember? member, SketchKeySignature key)
        {
            if (Services.Editing.KeyMeetsMode.InSketch(_composition, member, key) is not { } met) return true;
            string setting = "the key signature of " + (member is null ? "the composition" : Services.Editing.SketchKeyMirror.NameOf(member));
            bool set = ModeDropAskOverride != null
                ? ModeDropAskOverride(met.Question(setting), new[] { met.SetText }) == 0
                : Dialogs.BarSignatureEditDialog.AskAboutStandingMode(met, setting, Window.GetWindow(this));
            if (!set)
            {
                TraceLogger.LogInspectorEvent("Sketch", $"The key signature of {LevelName(member)} not set to {key.Name}: {string.Join(" and ", met.Modes)} kept.");
                RefreshSignaturePanel();
                ReturnKeyboardToSketch();
                return false;
            }
            met.Approve();
            TraceLogger.LogInspectorEvent("Sketch", $"The key signature of {LevelName(member)} set to {key.Name}: {met.Outcome}");
            return true;
        }

        /// <summary>
        /// Test seam for the box "Mode and Key Signature" (D592 and its amendments): given the
        /// message and the choices offered, returns the index of the choice taken, or -1 for Keep.
        /// Null in the app, where the box asks.
        /// </summary>
        internal Func<string, IReadOnlyList<string>, int>? ModeDropAskOverride { get; set; }

        /// <summary>
        /// D592 first amendment: a new section in <paramref name="key"/>, its own key signature,
        /// named after the mode ("Mixolydian section"). Not <paramref name="inside"/>: right after
        /// <paramref name="member"/> on the level shown, with one new empty bar (D544). Inside: at
        /// the end of what the member holds; a member holding nothing yet is first given an
        /// unnamed section of its own that keeps its bars, music and all, under its key, so the new
        /// section takes only a new empty bar after them. The member's own key stands either way.
        /// </summary>
        /// <param name="met">A style's mode met there, set over with the new section's key.</param>
        private void AddModeSection(FormTimelineMember member, SketchKeySignature key, ZyAttribute prototype,
            Services.Editing.KeyMeetsMode? met, bool inside)
        {
            if (_customForm is null) return;
            met?.Approve(stylesOnly: true);
            var section = new FormSection { Label = $"{key.ModeName} section", KeySignature = key.Copy() };
            string where;
            if (inside)
            {
                var children = ChildrenOf(member);
                if (children is null) return;
                // The section's own music stays in a first part named for the mode in force there,
                // the key it goes on following (his check 2026-12-18: an unnamed first part read
                // as "no labeling and no mode association").
                if (children.Count == 0)
                    children.Add(new FormSection { Label = $"{SketchSignatures.KeyAt(_customForm, member).Value.ModeName} section" });
                children.Add(section);
                where = $"inside {LevelName(member)}, at its end";
            }
            else
            {
                int index = LevelIndexOf(member);
                if (index < 0) return;
                LevelInsert(index + 1, section);
                where = $"after {LevelName(member)}";
            }
            var others = prototype.Atoms.Where(a => a.Symbol is not ZySymbol.Mode and not ZySymbol.Tonic).Select(a => a.Symbol.ToString()).ToList();
            TraceLogger.LogInspectorEvent("Sketch",
                $"Asset '{prototype.DisplayName}' makes a new section '{section.Label}' in {key.Name}, its key signature, {where} (D592 first amendment)."
                + (others.Count > 0 ? $" Its other atoms ({string.Join(", ", others)}) are not kept." : ""));
            // The new bar is made as the Sketch is drawn again; its key goes into the score before
            // the score is redrawn and read back.
            WithScoreRedrawAfterKeys(SignatureChanged);
        }

        private void Timeline_Drop(object sender, DragEventArgs e)
        {
            HideDropIndicator();
            LightAssetDropTarget(null);
            if (_customForm == null) return;

            double mouseX = e.GetPosition(TimelineCanvas).X;

            // A section carried out of its container, put down at the pointer.
            if (e.Data.GetData(PullOutDataFormat) is FormSection carried)
            {
                if (ReferenceEquals(carried, _carriedSection)) DropCarriedSection(carried, mouseX);
                return;
            }

            // Move: an existing member (section or division) dragged to a
            // boundary reorders it within the currently shown level.
            if (e.Data.GetData(MoveDataFormat) is FormTimelineMember moved)
            {
                int oldIndex = LevelIndexOf(moved);
                if (oldIndex < 0) return;
                int newIndex = InsertIndexFromX(mouseX, out _);
                LevelRemove(moved);
                if (newIndex > oldIndex) newIndex--;
                LevelInsert(newIndex, moved);
                _selected = moved;
                _selectedSet.Clear();
                _selectionAnchor = moved as FormSection;
                RefreshSketchBody();
                return;
            }

            // An asset dropped on the strip (D461): onto the member block under
            // the pointer, applying to the whole of it; anywhere else on the strip
            // (the composition's own block, an empty container, the space between
            // blocks), onto the whole of the level shown. It never makes a section.
            if (e.Data.GetData(PaletteButtonDragFormat) is not PaletteButtonDefinition definition) return;
            e.Handled = true;
            if (BlockAtCanvasX(mouseX)?.Tag is FormTimelineMember target)
                ApplyAssetToMember(target, definition.Attribute);
            else
                ApplyToShownLevel(definition.Attribute);
        }

        // ── Timeline rendering ─────────────────────────────────────────────────

        private double LoadMinSectionWidth()
        {
            try
            {
                var settings = new Services.Settings.SharedSettingsStore().Load();
                return System.Math.Clamp(settings.SketchMinSectionWidthPx, 10.0, 400.0);
            }
            catch
            {
                return 48.0;
            }
        }

        private void TimelineScroll_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            QueueTimelineRebuild();
        }

        private void TimelineScroll_ScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            // ScrollChanged BUBBLES: the name-row TextBoxes' internal
            // ScrollViewers raise it too (their viewports initialize 0→18 on
            // every rebuild), and reacting to those would re-queue rebuilds
            // forever. Only the strip's own viewport matters here.
            if (!ReferenceEquals(e.OriginalSource, TimelineScroll)) return;

            // The attribute lanes scroll with the strip (D450 first amendment).
            if (e.HorizontalChange != 0 || e.ViewportWidthChange != 0) QueueAttributeLanesPosition();

            // An opened container's frame and control lane stay over the visible
            // strip as it scrolls, so Close is always reachable.
            if (e.HorizontalChange != 0 || e.ViewportWidthChange != 0) PinContainerFrameToTheStrip();

            // The horizontal scrollbar popping in/out changes the viewport height;
            // relay out so the blocks and the percent strip fit the new height.
            if (e.ViewportHeightChange != 0) QueueTimelineRebuild();
        }

        // Coalesces rebuild requests raised INSIDE a layout pass.
        private bool _timelineRebuildQueued;

        /// <summary>
        /// Schedules ONE timeline rebuild after the current layout pass ends.
        /// SizeChanged and ScrollChanged fire inside layout; rebuilding there
        /// synchronously tears down blocks whose name-row controls still have
        /// binding activations pending, which crashes the binding engine and
        /// leaves layout dirty — an endless rebuild-retry spin.
        /// </summary>
        private void QueueTimelineRebuild()
        {
            if (_timelineRebuildQueued) return;
            _timelineRebuildQueued = true;
            Dispatcher.BeginInvoke(new System.Action(() =>
            {
                _timelineRebuildQueued = false;
                RebuildTimeline();
            }), System.Windows.Threading.DispatcherPriority.Loaded);
        }

        private void RefreshSketchBody()
        {
            RebuildTimeline();
            UpdatePropertiesPanel();

            // The opened container's name and section count ride on its frame,
            // drawn with the content it encloses (AddOpenedContainerFrame). No
            // other standing text is written onto this surface — the empty-strip
            // hint and the information line under it were removed 2026-07-28 at
            // his word; what they said lives in the help page.

            // There is nothing to save as a form until the timeline holds something.
            SaveAsTemplateButton.IsEnabled = _customForm != null && _customForm.Members.Count > 0;

            // What +Division and +Section may do depends on the level now showing.
            UpdateHandBuildingButtons();

            // The way back out of whatever is open, and the same structure shown
            // as the tree it maps onto.
            RebuildBreadcrumbTrail();
            UpdateNavigatorTree();

            // After the tree, never before it: a rebuild makes new nodes, and
            // the place he is standing has to be lit on the tree that is there
            // now rather than on the one that has just been replaced.
            SyncNavigatorHighlight();
        }

        private void RebuildTimeline()
        {
            // Every edit path ends here except the attribute drag/wheel
            // repaints and the channel drawer's gestures, which record at
            // their own sites — so this is where an edit is noticed for the
            // history (D199). A rebuild that changed nothing — a scroll, a
            // zoom, a container opened — records nothing.
            //
            // An emptied top level holds no form any longer (D438 fourth
            // amendment); the list is cleared before the capture so the same
            // history entry carries it.
            if (_customForm != null && _customForm.Members.Count == 0 && _customForm.TopLevelForms.Count > 0)
                _customForm.TopLevelForms.Clear();

            // D544: the score's bars follow the sketch's leaves. When the change would delete
            // bars holding notes and he cancels, the sketch has been put back as it stood and
            // drawn again already.
            _timelineAboutToBeDrawn = true;
            try { if (!KeepBarsInStepWithSketch()) return; }
            finally { _timelineAboutToBeDrawn = false; }
            ReadTimesTemposAndStyles();
            RecordSketchEditIfChanged();

            // The time signature, key and tempo each block shows, gold or white (D487 fourth and
            // fifth amendments).
            _keysDrawn = _customForm == null ? null
                : Services.Editing.SketchKeyMirror.KeysShown(_composition, _customForm);
            _timesAndTemposDrawn = _customForm == null ? null
                : Services.Editing.SketchTimeTempoMirror.Shown(_composition, _customForm);
            // Its style, while the composition has more than one (D599).
            _stylesDrawn = _customForm == null ? null
                : Services.Editing.ScoreStyles.Shown(_composition, _customForm);

            // The signatures drawer shuts the moment the level it is aimed at leaves the
            // form (deleted, or the sketch reset) rather than writing into a detached member.
            if (_signatureTarget is FormTimelineMember aimed && _customForm != null
                && SketchSignatures.PathTo(_customForm, aimed) is null)
                CloseSignatureDrawer();

            // The drawers follow what is selected (D484 third amendment).
            AimDrawersAtSelection();

            // The attribute lanes follow the level shown and the strip's new layout
            // (D450 first amendment).
            _compositionBlockElement = null;
            _emptyPlaceholderElement = null;
            RebuildAttributeLanes();

            TimelineCanvas.Children.Clear();
            _dropIndicator = null;
            _openedContainerFrame = null;
            _openedContainerControlLane = null;
            _layoutBlocks.Clear();
            _layoutMarks.Clear();
            _shareMarks.Clear();
            _assetDropTargetBlock = null;

            double viewportWidth = TimelineScroll.ViewportWidth;
            double viewportHeight = TimelineScroll.ViewportHeight;

            // THE TOP LEVEL IS THE COMPOSITION (D438, first amendment): at rest the
            // strip shows one block for it, and its members are seen by opening it.
            // A members level emptied by deletion falls back to the block, so the
            // strip never stands blank (D73(1)).
            if (OpenedContainer == null && !_atComposition
                && (_customForm == null || _customForm.Members.Count == 0))
                _atComposition = true;
            if (OpenedContainer == null && _atComposition && _composition != null)
            {
                _visualScale = 1.0;
                _visualScaleTransform.ScaleX = _visualScaleTransform.ScaleY = 1.0;
                _zoomMagnification = 1.0;
                TimelineCanvas.Width = System.Math.Max(0, viewportWidth);
                TimelineCanvas.Height = System.Math.Max(0, viewportHeight);
                if (viewportWidth >= 10 && viewportHeight >= 10)
                    AddCompositionBlock(viewportWidth, viewportHeight);
                return;
            }

            var level = CurrentLevel;
            if (level.Count == 0)
            {
                _visualScale = 1.0;
                _visualScaleTransform.ScaleX = _visualScaleTransform.ScaleY = 1.0;
                _zoomMagnification = 1.0;
                TimelineCanvas.Width = System.Math.Max(0, viewportWidth);
                TimelineCanvas.Height = System.Math.Max(0, viewportHeight);
                // An opened container holding nothing yet still needs its frame
                // and control lane — every template section opens empty, and
                // without them the strip stands blank, with no Close and
                // nothing saying what is open. THE TIMELINE NEVER DISAPPEARS
                // (ruling D73(1)): a placeholder block stands where the first
                // subsection will go, so the strip is never empty.
                if (OpenedContainer != null && viewportWidth >= 10 && viewportHeight >= 10)
                {
                    AddEmptyContainerPlaceholder(viewportWidth, viewportHeight);
                    AddOpenedContainerFrame(viewportHeight);
                }
                return;
            }
            if (viewportWidth < 10 || viewportHeight < 10) return;

            // THE LEVEL SHOWN ALWAYS FILLS THE STRIP (ruling D55): the scale is
            // recomputed here, at every rebuild, as the scale at which the line
            // just fills — times the W-zoom magnification, which is 1 at rest.
            // So one member takes the whole strip, two of equal weight take
            // half each, three take a third each, and putting something inside
            // a member changes none of that: each member's width is its own
            // share of the level's weight. The scale is never carried over from
            // the last layout, which is what used to leave a gap or an overflow
            // after members were added, removed, or reweighted.
            _pixelsPerWeight = System.Math.Max(
                MinPixelsPerWeight, FillTheStripScale() * _zoomMagnification);

            // Absolute widths at that scale, floored by the minimum-width
            // setting. No ceiling — an authored width renders at full size.
            //
            // A SECTION is floored additionally by what its name row needs, so
            // the fixed-width kind combo is never squeezed (user ruling
            // 2026-07-28); a division block, which has no name row, keeps the
            // plain setting floor. Those floors are the one thing that can push
            // the line past the strip at magnification 1, and then it scrolls.
            var widths = level
                .Select(m => System.Math.Max(MinimumWidthFor(m), MemberWeight(m) * _pixelsPerWeight))
                .ToList();
            double contentWidth = BlockPadding + widths.Sum(w => w + BlockPadding);

            // Shift+W visual scale, re-clamped for the CURRENT content. The
            // floor is the scale at which the whole line comes into view, and
            // since D55 that is exactly 1.0 whenever the line merely fills the
            // strip — a scale below 1 would draw the filled line SHORT of the
            // strip's sides, which is the gap D55 forbids. It drops below 1
            // only when the line genuinely overruns: under a W magnification,
            // or when the minimum block widths push it past the strip.
            _visualScale = System.Math.Clamp(
                _visualScale, VisualScaleFloorFor(contentWidth), 1.0);
            _visualScaleTransform.ScaleX = _visualScaleTransform.ScaleY = _visualScale;

            // The canvas is measured in its own units, which the scale then
            // draws down; dividing here keeps it from rendering NARROWER than
            // the strip once it is scaled. Height stays as-authored: the scale
            // is uniform in BOTH directions, so the whole laid-out content
            // shrinks vertically too and sits vertically centered in the strip
            // (TimelineCanvas has VerticalAlignment=Center and its Height is
            // pinned to the raw viewport below).
            viewportWidth /= _visualScale;

            // Two lanes around the blocks. ABOVE: both percentages — each
            // member's share of the level and the cumulative percent at each
            // juncture. BELOW: a lane of the same height as before, now EMPTY
            // (his order of 2026-07-28 — the marks moved up, the lane stays).
            // With a container open, its control lane takes a further band at
            // the very bottom, inside the frame, so the blocks above it move up
            // by its height and the lane rides between the sections' bottoms
            // and the bottom of the container's bounding rectangle.
            // The opened composition's members level carries the same lane (D438
            // second amendment), so its Close is there as every lower level's is.
            double controlLaneHeight = OpenedContainer != null || CompositionMembersShown
                ? ContainerControlLaneHeight : 0;
            double percentStripBottom = viewportHeight - controlLaneHeight;
            double blockTop = BlockPadding + TitleLaneHeight;
            double blockHeight = System.Math.Max(
                AttrBottomLaneHeight + AttrLaneHeight,
                percentStripBottom - blockTop - BlockPadding - PercentStripHeight);
            double totalWeight = level.Sum(MemberWeight);

            // The line always begins at the strip's left side. The
            // centered-until-full origin this used to compute has no case left
            // to serve: the line fills the strip, so there is never a short
            // line to center (ruling D55).
            double x = BlockPadding;

            // Where the canvas will end, so the last percent mark — centered on
            // the final block's right edge — can be held inside it. Since the
            // compression limit lets the line end flush with the strip, half of
            // that mark would otherwise be cut off.
            _percentMarkRightLimit = System.Math.Max(
                x + widths.Sum(w => w + BlockPadding) + 10, viewportWidth);

            double cumulativeWeight = 0;
            for (int i = 0; i < level.Count; i++)
            {
                var member = level[i];
                double width = widths[i];

                var block = member is FormDivision division
                    ? BuildDivisionBlock(division, width, blockHeight)
                    : BuildBlock((FormSection)member, width, blockHeight);
                Canvas.SetLeft(block, x);
                Canvas.SetTop(block, blockTop);
                TimelineCanvas.Children.Add(block);
                _layoutBlocks.Add((block, x));

                // Title lane: the member's take of the shown level, centered
                // over its block (its NAME was removed 2026-07-28 — it stands
                // in the block itself).
                double weight = MemberWeight(member);
                AddShareMark(member, block, weight / totalWeight, x + width / 2);

                // The same lane also carries the cumulative percent at each
                // juncture (moved up from the lane below, 2026-07-28): 0% at
                // the very start of the first block, and at every block's end
                // the share reached so far (the last reads 100%).
                if (i == 0) AddPercentMark(0.0, x);
                cumulativeWeight += weight;
                AddPercentMark(cumulativeWeight / totalWeight, x + width);

                x += width + BlockPadding;
            }

            // The canvas is exactly as wide as its content (plus room for the
            // final percent mark's overhang); once that exceeds the viewport,
            // the ScrollViewer's Auto scrollbar appears. Height is pinned to
            // the raw viewport so the scaled canvas (Height × scale) centers
            // vertically in the strip and exactly fills it at scale 1.0.
            TimelineCanvas.Width = System.Math.Max(x + 10, viewportWidth);
            TimelineCanvas.Height = viewportHeight;

            if (OpenedContainer != null)
                AddOpenedContainerFrame(viewportHeight);
            else if (CompositionMembersShown)
                AddOpenedCompositionFrame(viewportHeight);
        }

        /// <summary>
        /// The block that stands in an opened container holding nothing yet
        /// (ruling D73(1), 2026-08-01: "The timeline should never disappear",
        /// answered with "a placeholder block fills the frame, standing for the
        /// subsection that is not there yet").
        /// <para>
        /// It takes exactly the place a lone member would — the whole span of
        /// the level, since the level shown always fills the strip (D55) — and
        /// carries the one line he specified. Adding the first subsection
        /// replaces it, and it is not seen again in that member.
        /// </para>
        /// <para>
        /// It is not a member and takes no input: it cannot be selected,
        /// carried, resized or dropped on. Everything the strip background
        /// answers while a container stands empty — a palette-button drop, and
        /// the double-click that closes — passes straight through it.
        /// </para>
        /// </summary>
        private void AddEmptyContainerPlaceholder(double viewportWidth, double viewportHeight)
        {
            // The same geometry the laid-out level uses, so the placeholder
            // stands exactly where the first subsection will stand.
            double percentStripBottom = viewportHeight - ContainerControlLaneHeight;
            double blockTop = BlockPadding + TitleLaneHeight;
            double blockHeight = System.Math.Max(
                AttrBottomLaneHeight + AttrLaneHeight,
                percentStripBottom - blockTop - BlockPadding - PercentStripHeight);
            double width = System.Math.Max(10, viewportWidth - BlockPadding * 2);

            var panel = new Grid
            {
                Width = width,
                Height = blockHeight,
                IsHitTestVisible = false,
            };

            // A broken outline rather than a solid one: it holds a place, and
            // nothing about it should read as a section that is already there.
            panel.Children.Add(new Rectangle
            {
                Fill = BlockFillBrush,
                Stroke = NormalBorderBrush,
                StrokeThickness = 1.5,
                StrokeDashArray = new DoubleCollection { 4, 3 },
            });

            panel.Children.Add(new TextBlock
            {
                Text = "Add section or Close to cancel",
                Foreground = DimTextBrush,
                FontSize = 12,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            });

            Canvas.SetLeft(panel, BlockPadding);
            Canvas.SetTop(panel, blockTop);
            TimelineCanvas.Children.Add(panel);
            _emptyPlaceholderElement = panel;
        }

        /// <summary>
        /// The block that stands for the composition at the top level (ruling D438,
        /// 2026-11-04, and its first amendment the same day: "the top level is the
        /// composition, and it should be empty, just like the initial one, except for
        /// text, which would give the top-level number of components").
        /// <para>
        /// It takes exactly the place a lone top-level member would — the whole span of
        /// the strip (D55). While the sketch holds nothing it reads the composition's
        /// title and "empty sketch"; once members stand at the top level it reads the
        /// title and how many, "Sonata: three divisions" (D438 third amendment). Its outline is solid, unlike
        /// D73(1)'s placeholder in an opened container: the composition is there.
        /// </para>
        /// <para>
        /// A double-click opens the composition, showing its members as the top level
        /// was shown before. A palette-button drop and a single click pass up to the
        /// strip, so the add buttons, a form pick and a drop act on the top level from
        /// here exactly as they do with the members shown.
        /// </para>
        /// </summary>
        private void AddCompositionBlock(double viewportWidth, double viewportHeight)
        {
            // The top level has no container control lane, so this is the laid-out
            // top level's own geometry: title lane above, percent strip below.
            double blockTop = BlockPadding + TitleLaneHeight;
            double blockHeight = System.Math.Max(
                AttrBottomLaneHeight + AttrLaneHeight,
                viewportHeight - blockTop - BlockPadding - PercentStripHeight);
            double width = System.Math.Max(10, viewportWidth - BlockPadding * 2);

            var panel = new Grid
            {
                Width = width,
                Height = blockHeight,
                Background = Brushes.Transparent,
                AllowDrop = true,
            };

            panel.Children.Add(new Rectangle
            {
                Fill = BlockFillBrush,
                Stroke = NormalBorderBrush,
                StrokeThickness = 1.5,
            });

            panel.Children.Add(new TextBlock
            {
                Text = CompositionBlockText(),
                Foreground = Brushes.White,
                FontSize = 12,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = System.Math.Max(10, width - 8),
            });

            // The time signature, key and tempo the composition starts in (D487 fourth and
            // fifth amendments), at the top, where a section's stand (sixth amendment).
            if (_customForm != null
                && BuildSignatureLine(SignatureLine(_timesAndTemposDrawn?.Composition.Time, _keysDrawn?.Composition, _timesAndTemposDrawn?.Composition.Tempo, _stylesDrawn?.Composition))
                    is { } signature)
            {
                signature.FontSize = 10;
                signature.HorizontalAlignment = HorizontalAlignment.Center;
                signature.VerticalAlignment = VerticalAlignment.Top;
                signature.Margin = new Thickness(4, 2, 4, 0);
                signature.MaxWidth = System.Math.Max(10, width - 8);
                panel.Children.Add(signature);
            }

            // D494 second amendment (his "yes", 2026-11-14): Create Score stands on the
            // one rectangle too, at its bottom left — where it stands at the left end of an
            // opened level's lane — so a composition never divided can reach it.
            var create = CreateScoreButton();
            create.HorizontalAlignment = HorizontalAlignment.Left;
            create.VerticalAlignment = VerticalAlignment.Bottom;
            create.Height = ContainerControlLaneHeight - 4;
            create.Margin = new Thickness(4, 0, 0, 4);
            panel.Children.Add(create);

            panel.MouseLeftButtonDown += (_, e) =>
            {
                if (e.ClickCount != 2) return;
                OpenComposition();
                e.Handled = true;
            };

            // Add/Edit Channels on the composition itself (D484), empty or
            // divided: its channels stand in the score for the whole piece; and
            // its own time and key signatures (D487 first amendment).
            panel.MouseRightButtonUp += (_, e) =>
            {
                e.Handled = true;
                ShowCompositionMenu();
            };

            Canvas.SetLeft(panel, BlockPadding);
            Canvas.SetTop(panel, blockTop);
            TimelineCanvas.Children.Add(panel);
            _compositionBlockElement = panel;
        }

        /// <summary>The composition block's line: the title, a colon, and either "empty
        /// sketch" while the sketch holds nothing or the top level's contents,
        /// "Opus 3: three divisions" (D438 third amendment), "Opus 3: Sonata, five
        /// sections" when a form was picked onto the top level (fourth amendment).</summary>
        private string CompositionBlockText() => $"{CompositionLabel()}: {CompositionContentsText()}";

        /// <summary>The top level's contents: the forms picked onto it, joined with " + ",
        /// then a comma and the count in words; the count alone when no form was
        /// picked there; "empty sketch" while the sketch holds nothing.</summary>
        private string CompositionContentsText()
        {
            string count = CompositionCountText();
            var forms = _customForm?.TopLevelForms;
            if (forms == null || forms.Count == 0 || _customForm!.Members.Count == 0) return count;
            return $"{string.Join(" + ", forms)}, {count}";
        }

        /// <summary>The count of top-level members in words ("three divisions"), or
        /// "empty sketch" while the sketch holds nothing. The opened composition's lane
        /// reads the contents without the title, the title standing beside it there.</summary>
        private string CompositionCountText()
        {
            var members = _customForm?.Members;
            if (members == null || members.Count == 0) return "empty sketch";
            int divisions = members.Count(m => m is FormDivision);
            int sections = members.Count - divisions;
            if (divisions > 0 && sections == 0) return CountPhrase(divisions, "division", "divisions");
            if (sections > 0 && divisions == 0) return CountPhrase(sections, "section", "sections");
            return CountPhrase(divisions, "division", "divisions") + ", "
                   + CountPhrase(sections, "section", "sections");
        }

        private static string CountPhrase(int count, string singular, string plural)
            => $"{NumberWord(count)} {(count == 1 ? singular : plural)}";

        /// <summary>One to twenty in words, as his examples read ("three divisions",
        /// "twelve sections"); beyond twenty, digits.</summary>
        private static string NumberWord(int n) => n switch
        {
            1 => "one", 2 => "two", 3 => "three", 4 => "four", 5 => "five", 6 => "six",
            7 => "seven", 8 => "eight", 9 => "nine", 10 => "ten", 11 => "eleven",
            12 => "twelve", 13 => "thirteen", 14 => "fourteen", 15 => "fifteen",
            16 => "sixteen", 17 => "seventeen", 18 => "eighteen", 19 => "nineteen",
            20 => "twenty",
            _ => n.ToString(System.Globalization.CultureInfo.InvariantCulture),
        };

        /// <summary>The composition's title, or "Untitled" when it has none.</summary>
        private string CompositionLabel()
            => string.IsNullOrWhiteSpace(_composition?.Title) ? "Untitled" : _composition!.Title;

        /// <summary>
        /// Opens the composition: its top-level members fill the strip, laid out as the
        /// top level has always been, inside a frame whose control lane reads Composition,
        /// the title and the count, with Close (D438 second amendment); the way back is
        /// that Close, the trail's Timeline entry or a double-click on the strip background.
        /// </summary>
        private void OpenComposition()
        {
            if (_customForm == null || !_atComposition) return;
            if (_customForm.Members.Count == 0)
            {
                TraceLogger.LogInspectorEvent("Sketch",
                    "The composition holds nothing to open yet — add a division, a section or a form first.");
                return;
            }

            _atComposition = false;
            _selected = null;
            _selectedSet.Clear();
            _selectionAnchor = null;
            _zoomMagnification = 1.0;
            RefreshSketchBody();
            TraceLogger.LogInspectorEvent("Sketch",
                $"Composition '{CompositionLabel()}' opened — {CompositionCountText()} shown.");
        }

        /// <summary>
        /// Closes back to the composition's own block from any depth, in one movement:
        /// every open container is dropped with its kept view (there is no earlier view
        /// of the composition block to return to, since it always fills the strip).
        /// </summary>
        private void CloseToComposition()
        {
            if (_customForm == null || _atComposition) return;

            ClearOpenPath();
            _atComposition = true;
            _selected = null;
            _selectedSet.Clear();
            _selectionAnchor = null;
            _zoomMagnification = 1.0;
            RefreshSketchBody();
            TraceLogger.LogInspectorEvent("Sketch",
                $"Closed to the composition '{CompositionLabel()}' — {CompositionCountText()}.");
        }

        /// <summary>A rename of the composition redraws its block and the trail, both of
        /// which carry the title (D438). Any change of the piece has its time signatures and
        /// tempos read again (D487 fifth amendment): a point moved on the tempo line, and its undo,
        /// tell no one else.</summary>
        private void Composition_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(Composition.ModifiedAt)) QueueTimeTempoRead();
            if (e.PropertyName != nameof(Composition.Title)) return;
            if (_customForm == null) return;
            RebuildTimeline();
            RebuildBreadcrumbTrail();
        }

        /// <summary>
        /// The opened container's frame (user ruling 2026-07-28): a border that
        /// ENCOMPASSES everything the timeline is showing, rather than a plate
        /// standing beside the strip. While a container is open the strip shows
        /// exactly that container's own sections, so enclosing all of it is the
        /// same as enclosing the container — a division or, since the B5
        /// amendment, a section showing its subsections.
        /// <para>
        /// It is drawn on the canvas with its contents, so it scales with
        /// Shift+W, but it spans THE VISIBLE STRIP rather than the whole
        /// canvas, and <see cref="PinContainerFrameToTheStrip"/> keeps it there
        /// as the strip is scrolled. A container with more sections than fit is
        /// wider than the strip, and a frame spanning the canvas would carry
        /// its control lane — and the Close button on it — off the right-hand
        /// side, out of sight.
        /// </para>
        /// <para>
        /// Its CONTROL LANE (his name, 2026-07-28) rides between the bottoms of
        /// the sections and the bottom of the bounding rectangle, carrying what
        /// the container is, its name, how many it holds, and Close.
        /// </para>
        /// </summary>
        private void AddOpenedContainerFrame(double canvasHeight)
        {
            var container = OpenedContainer;
            if (container == null) return;

            // Closing goes up ONE level, which is the level this container sits
            // in — not necessarily the whole timeline, once sections nest. At the
            // first level down that is the opened composition (D438 second
            // amendment), whose members level is where Close lands.
            bool nested = _openPath.Count > 1;
            string kind = ContainerKindWord(container).ToLowerInvariant();
            string closeTip = nested
                ? $"Close this {kind} and show the level holding it again ({ContainerLabel(_openPath[^2])}). " +
                  "Double-clicking empty strip background also closes it."
                : $"Close this {kind} and show the composition '{CompositionLabel()}' again, its members " +
                  "across the strip. Double-clicking empty strip background also closes it.";

            AddFrameAndControlLane(
                canvasHeight,
                closeTip,
                closeAutomationId: "ContainerCloseButton",
                CloseOpenedContainer);
        }

        /// <summary>True while the composition is opened and its top-level members fill
        /// the strip with no container open below it (D438 first amendment).</summary>
        private bool CompositionMembersShown
            => OpenedContainer == null && !_atComposition && _composition != null
               && _customForm != null && _customForm.Members.Count > 0;

        /// <summary>
        /// The opened composition's frame and control lane (ruling D438 second amendment,
        /// 2026-11-05: "The level below it, where we show the top-level divisions, should
        /// have a close button to take us back up to where we're just looking at the
        /// single rectangle that is the composition"). The same frame a division or a
        /// section draws when opened, its lane reading Composition, the title and the
        /// count in words as the block reads it; its Close returns to the one block.
        /// </summary>
        private void AddOpenedCompositionFrame(double canvasHeight)
        {
            if (!CompositionMembersShown) return;

            AddFrameAndControlLane(
                canvasHeight,
                "Close the composition and show it again as its one rectangle. " +
                "Double-clicking empty strip background also closes it.",
                closeAutomationId: "CompositionCloseButton",
                CloseToComposition);
        }

        /// <summary>
        /// Draws an opened level's bounding frame and the control lane along its bottom:
        /// Create Score at its left end and Close at its right (D494 first amendment;
        /// the lane once named the level, which the trail above the strip already does).
        /// Shared by an opened container and the opened composition.
        /// </summary>
        private void AddFrameAndControlLane(
            double canvasHeight,
            string closeTip,
            string closeAutomationId,
            Action closeAction)
        {
            double height = System.Math.Max(0, canvasHeight - ContainerFrameInset * 2);

            var frame = new Border
            {
                Height = height,
                BorderBrush = NormalBorderBrush,
                BorderThickness = new Thickness(1),
                Background = Brushes.Transparent,
                // The frame encloses the blocks; it must never take a click
                // meant for one of them, or for the strip background behind it
                // (a double-click there closes the container).
                IsHitTestVisible = false,
            };
            Canvas.SetTop(frame, ContainerFrameInset);
            Panel.SetZIndex(frame, -1);
            TimelineCanvas.Children.Add(frame);
            _openedContainerFrame = frame;

            var band = new DockPanel
            {
                Height = ContainerControlLaneHeight,
                Background = BlockFillBrush,
                LastChildFill = false,
            };
            _openedContainerControlLane = band;

            var close = new Button
            {
                Content = "Close",
                FontSize = 10,
                Padding = new Thickness(10, 0, 10, 0),
                Margin = new Thickness(0, 2, 4, 2),
                ToolTip = closeTip,
            };
            System.Windows.Automation.AutomationProperties.SetAutomationId(close, closeAutomationId);
            close.Click += (_, _) => closeAction();
            DockPanel.SetDock(close, Dock.Right);
            band.Children.Add(close);

            // D494 first amendment (his order 2026-11-14): the lane no longer names the
            // level — the trail above the strip does — and Create Score stands where the
            // name stood, at the lane's left end.
            var create = CreateScoreButton();
            DockPanel.SetDock(create, Dock.Left);
            band.Children.Add(create);

            // The lane rides at the bottom of the bounding rectangle, inside it:
            // everything above — the sections and their percent marks — was laid
            // out with this height already taken off.
            Canvas.SetTop(band, ContainerFrameInset + height - ContainerControlLaneHeight - 1);
            TimelineCanvas.Children.Add(band);

            PinContainerFrameToTheStrip();
        }

        /// <summary>
        /// Puts the opened container's frame and its control lane over the part
        /// of the canvas the strip is actually showing, and keeps them there as
        /// it is scrolled — so the frame always encloses what the timeline is
        /// showing and the Close button on the lane is always in sight, however
        /// far the container's sections run past the strip's right-hand side.
        /// </summary>
        private void PinContainerFrameToTheStrip()
        {
            if (_openedContainerFrame == null) return;

            double scale = System.Math.Max(0.01, _visualScale);
            double left = TimelineScroll.HorizontalOffset / scale;
            double width = System.Math.Max(0, TimelineScroll.ViewportWidth / scale - ContainerFrameInset * 2);

            Canvas.SetLeft(_openedContainerFrame, left + ContainerFrameInset);
            _openedContainerFrame.Width = width;

            if (_openedContainerControlLane == null) return;
            Canvas.SetLeft(_openedContainerControlLane, left + ContainerFrameInset + 1);
            _openedContainerControlLane.Width = System.Math.Max(0, width - 2);
        }

        /// <summary>
        /// The narrowest this member may be drawn. A section may not go below
        /// what its name row needs — the kind combo holds one width whatever
        /// the section's width is, and the name box beside it must still show
        /// something. A division block has no name row and keeps the setting's
        /// floor alone.
        /// </summary>
        private double MinimumWidthFor(FormTimelineMember member) =>
            member is FormSection
                ? System.Math.Max(_minSectionWidth, MinSectionWidthForNameRow)
                : _minSectionWidth;

        /// <summary>
        /// The cumulative percent at one juncture — how far across the whole
        /// level that boundary stands. These sit in the lane ABOVE the blocks
        /// since 2026-07-28 (his order); the lane below them stays in the
        /// layout and is left empty.
        /// </summary>
        private void AddPercentMark(double fraction, double x)
        {
            var mark = new TextBlock
            {
                Text = $"{System.Math.Round(fraction * 100):0}%",
                FontSize = 9,
                Foreground = PercentMarkBrush,
                IsHitTestVisible = false,
            };
            mark.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double left = System.Math.Clamp(
                x - mark.DesiredSize.Width / 2,
                0,
                System.Math.Max(0, _percentMarkRightLimit - mark.DesiredSize.Width));
            Canvas.SetLeft(mark, left);
            Canvas.SetTop(mark, 1);
            TimelineCanvas.Children.Add(mark);
            _layoutMarks.Add((mark, left, x));
        }

        /// <summary>
        /// Small shares keep one decimal so a sliver never reads as a flat 0%.
        /// </summary>
        private static string FormatSharePercent(double fraction)
        {
            double percent = fraction * 100;
            return (percent < 9.95 ? percent.ToString("0.#") : $"{System.Math.Round(percent):0}") + "%";
        }

        /// <summary>
        /// Title-lane group: the member's percentage take of the shown level,
        /// centered above its block.
        /// <para>
        /// The member's NAME stood here too until 2026-07-28, when he ruled it
        /// out: "the names just duplicate the information immediately below" —
        /// a section carries its own name in the name row inside its block, and
        /// a division carries its name on its face.
        /// </para>
        /// </summary>
        private void AddShareMark(FormTimelineMember member, Border block, double fraction, double centerX)
        {
            var group = new TextBlock { IsHitTestVisible = false };
            var percentRun = new Run(FormatSharePercent(fraction))
            {
                Foreground = PercentMarkBrush,
                FontSize = 9,
            };
            group.Inlines.Add(percentRun);

            group.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double left = System.Math.Max(0, centerX - group.DesiredSize.Width / 2);
            Canvas.SetLeft(group, left);
            Canvas.SetTop(group, 1);
            TimelineCanvas.Children.Add(group);
            // boundaryX = the block's center, so the drag-over slide-apart moves
            // this group with its block.
            _layoutMarks.Add((group, left, centerX));
            _shareMarks.Add((group, percentRun, block, member));
        }

        /// <summary>
        /// Live tracking during an edge drag: every title-lane percentage is
        /// recomputed from the blocks' LIVE widths — the drag moves several
        /// blocks at once (D203: the grabbed member and everything on its
        /// squeezed side), and the model's weights are not written until the
        /// release — and every group re-centers on its block, so the user sees
        /// precisely how much they are changing as they change it.
        /// </summary>
        private void UpdateShareMarksLive()
        {
            double totalWidth = _shareMarks.Sum(mark => mark.block.Width);
            if (totalWidth <= 0) return;

            foreach (var (group, percentRun, block, _) in _shareMarks)
            {
                percentRun.Text = FormatSharePercent(block.Width / totalWidth);
                group.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                double center = Canvas.GetLeft(block) + block.Width / 2;
                Canvas.SetLeft(group, System.Math.Max(0, center - group.DesiredSize.Width / 2));
            }
        }

        /// <summary>
        /// Timeline wheel gestures: W = zoom the whole line around the selected
        /// section; Ctrl+W = move the SELECTED section's right edge to
        /// stretch or compress it (an authoring edit, saved); Shift+W =
        /// uniform visual scale of the whole strip content; Q = scroll
        /// horizontally.
        /// </summary>
        private void Timeline_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
            bool shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;

            if (Keyboard.IsKeyDown(Key.W))
            {
                e.Handled = true;
                if (ctrl) ChangeSelectedWeight(e.Delta);
                else if (shift) ScaleTimeline(e.Delta);
                else ZoomTimeline(e.Delta);
                return;
            }

            if (Keyboard.IsKeyDown(Key.Q))
            {
                e.Handled = true;
                TimelineScroll.ScrollToHorizontalOffset(System.Math.Max(0,
                    TimelineScroll.HorizontalOffset - e.Delta / 120.0 * 60.0));
            }
        }

        /// <summary>
        /// W + wheel: horizontal zoom of the whole line around the selected
        /// section — its center keeps its screen position while everything
        /// expands (or contracts) outward toward both ends. With nothing
        /// selected the line still zooms, just without the anchoring. The
        /// sections keep their proportions and nothing inside them stretches;
        /// only their widths change.
        /// <para>
        /// The bounds (user ruling 2026-07-28, replacing the fifth-of-strip cap
        /// and the constant floor, whose bounds shifted as the content changed —
        /// his report was that the gesture "seems to change what it allows"):
        /// EXPANSION IS UNLIMITED. COMPRESSION stops where the line just fills
        /// the strip — one notch further would leave a gap between an end block
        /// and the strip's side, and that is the limit.
        /// </para>
        /// <para>
        /// Since D55 the gesture is a MAGNIFICATION on top of the fill: 1.0 is
        /// the filled line and the floor, and anything above it magnifies and
        /// scrolls. That states the same two bounds directly, and they can no
        /// longer drift with the content, because the fill they are measured
        /// from is recomputed at every rebuild.
        /// </para>
        /// </summary>
        private void ZoomTimeline(int wheelDelta)
        {
            if (CurrentLevel.Count == 0) return;

            double factor = wheelDelta > 0 ? ZoomWheelFactor : 1.0 / ZoomWheelFactor;
            double magnified = System.Math.Max(1.0, _zoomMagnification * factor);
            if (magnified == _zoomMagnification) return;
            _zoomMagnification = magnified;

            RebuildAnchoredOnSelection();
        }

        /// <summary>
        /// The compression limit (user ruling 2026-07-28): the smallest
        /// pixels-per-weight at which the line still FILLS the strip. Below it a
        /// gap opens between an end block and the strip's side, which is what
        /// the ruling forbids.
        /// <para>
        /// Found by bisection rather than by solving, because a section's width
        /// is its weight times the scale only until it meets its minimum-width
        /// floor, after which it stops shrinking — so the laid-out width is a
        /// bent line in the scale, not a straight one. It rises with the scale
        /// either way, which is all bisection needs. When even the floors leave
        /// the line wider than the strip, no scale opens a gap and compression
        /// runs to the constant floor.
        /// </para>
        /// </summary>
        private double FillTheStripScale()
        {
            var level = CurrentLevel;
            if (level.Count == 0) return MinPixelsPerWeight;

            // Measured against the strip ITSELF, not against the strip divided
            // by the Shift+W scale. Keeping the two independent is what stops
            // the magnification and the visual scale compounding each other:
            // the line is laid out to fill the strip once, and the visual scale
            // then draws that same line smaller when there is a magnified line
            // too wide to see all of.
            double target = TimelineScroll.ViewportWidth;
            if (target < 10) return MinPixelsPerWeight;

            double LaidOutWidth(double scale) => BlockPadding + level.Sum(m =>
                System.Math.Max(MinimumWidthFor(m), MemberWeight(m) * scale) + BlockPadding);

            // Already too wide at the constant floor: no scale opens a gap.
            if (LaidOutWidth(MinPixelsPerWeight) >= target) return MinPixelsPerWeight;

            // Upper bound: the scale that would fill the strip if no section met
            // its minimum-width floor. Floors only make the line wider, so the
            // true fill scale is never above this.
            double totalWeight = System.Math.Max(1e-6, level.Sum(MemberWeight));
            double high = System.Math.Max(
                MinPixelsPerWeight,
                (target - BlockPadding * (level.Count + 1)) / totalWeight);
            if (LaidOutWidth(high) < target) return high;

            double low = MinPixelsPerWeight;
            for (int i = 0; i < 40; i++)
            {
                double middle = (low + high) / 2;
                if (LaidOutWidth(middle) >= target) high = middle;
                else low = middle;
            }
            return high;
        }

        /// <summary>
        /// The floor the Shift+W visual scale may be taken down to: the scale
        /// at which the whole laid-out line comes into view at once.
        /// <para>
        /// Since D55 the line always fills the strip, so a line that merely
        /// fills has a floor of exactly 1.0 — drawing it any smaller would pull
        /// its ends in from the strip's sides and open the gap D55 forbids, and
        /// there would be nothing gained, because none of it is out of sight.
        /// The floor drops below 1 only when the line really does overrun the
        /// strip: under a W magnification, or when the minimum block widths
        /// leave it wider than the strip however far it is compressed.
        /// </para>
        /// </summary>
        private double VisualScaleFloorFor(double contentWidth)
        {
            double strip = TimelineScroll.ViewportWidth;
            if (strip < 10 || contentWidth <= strip) return 1.0;
            return System.Math.Clamp(strip / contentWidth, 0.05, 1.0);
        }

        /// <summary>
        /// Shift+W + wheel: uniform visual scale of the whole strip content —
        /// blocks, text labels, lanes, and marks shrink together (the
        /// scrollbar never scales). The ceiling is 1.0, the fixed authored
        /// appearance; the floor is <see cref="VisualScaleFloorFor"/>.
        /// RebuildTimeline holds the clamp itself; this pre-clamps only so a
        /// wheel notch at a bound is recognized as a no-change and skips the
        /// rebuild.
        /// </summary>
        private void ScaleTimeline(int wheelDelta)
        {
            var level = CurrentLevel;
            if (level.Count == 0) return;

            double contentWidth = BlockPadding + level.Sum(m =>
                System.Math.Max(MinimumWidthFor(m), MemberWeight(m) * _pixelsPerWeight) + BlockPadding);
            double floor = VisualScaleFloorFor(contentWidth);

            double factor = wheelDelta > 0 ? ZoomWheelFactor : 1.0 / ZoomWheelFactor;
            double newScale = System.Math.Clamp(_visualScale * factor, floor, 1.0);
            if (newScale == _visualScale)
            {
                // Content already fitting at full size = nothing to scale
                // down; say so once in the Inspector so the gesture never
                // reads as dead.
                if (wheelDelta < 0 && floor >= 1.0 && !_scaleFitRefusalLogged)
                {
                    _scaleFitRefusalLogged = true;
                    TraceLogger.LogInspectorEvent("Sketch",
                        "Shift+W: the line fills the strip exactly and all of it is in view — there is nothing " +
                        "to scale down, and scaling down would leave a gap at the ends. W + wheel up magnifies " +
                        "the line first.");
                }
                return;
            }
            _scaleFitRefusalLogged = false;
            _visualScale = newScale;

            // The scale changes the effective viewport, so the centered-until-
            // full origin no longer applies — relayout fresh, anchored on the
            // selection like the W-zoom.
            RebuildAnchoredOnSelection();
        }

        /// <summary>
        /// Ctrl+W + wheel: changes the SELECTED member's own length claim —
        /// its share of the level it sits in. This is one of the three ways the
        /// user moves an allotment (with the right-edge drag and the weight
        /// slider), and since D55 nothing else moves one.
        /// <para>
        /// It works on a DIVISION as well as a section: a division has its own
        /// claim now, so it must be adjustable directly rather than by editing
        /// what is inside it.
        /// </para>
        /// <para>
        /// The level stays full, so raising one member's share lowers every
        /// other member's — the other members' own weights are untouched; what
        /// changes is what each weight is a share OF.
        /// </para>
        /// </summary>
        private void ChangeSelectedWeight(int wheelDelta)
        {
            if (_selected == null) return;

            double factor = wheelDelta > 0 ? WeightWheelFactor : 1.0 / WeightWheelFactor;
            SetMemberWeight(_selected, MemberWeight(_selected) * factor);

            RebuildTimeline();
            UpdatePropertiesPanel();
        }

        private Border? FindSelectedBlock() =>
            TimelineCanvas.Children.OfType<Border>()
                .FirstOrDefault(b => ReferenceEquals(b.Tag, _selected));

        /// <summary>
        /// Rebuilds the strip keeping the selected block's center at the same
        /// screen position, so the line grows/shrinks outward around it.
        /// </summary>
        private void RebuildAnchoredOnSelection()
        {
            // Scroll offsets are in screen units, Canvas positions in canvas
            // units — the visual scale converts between them. Read it before
            // AND after the rebuild: the rebuild's re-clamp may change it.
            var block = FindSelectedBlock();
            double? anchorViewportX = block == null
                ? null
                : (Canvas.GetLeft(block) + block.Width / 2) * _visualScale - TimelineScroll.HorizontalOffset;

            RebuildTimeline();
            TimelineScroll.UpdateLayout();

            if (anchorViewportX is not double anchor) return;
            var rebuilt = FindSelectedBlock();
            if (rebuilt == null) return;
            double newCenter = (Canvas.GetLeft(rebuilt) + rebuilt.Width / 2) * _visualScale;
            TimelineScroll.ScrollToHorizontalOffset(System.Math.Max(0, newCenter - anchor));
        }

        // ── Section blocks ───────────────────────────────────────────────────

        /// <summary>
        /// One section block: right-angle corners; the UPPER portion holds,
        /// docked at its bottom, the section's NAME ROW — a name field plus a
        /// dropdown of the form section names, whose first entry (Custom) frees
        /// the name box for a custom name; a 30 px BOTTOM LANE, delineated by a
        /// line at its top, holds the asset buttons for the assets applied to the
        /// whole section (D461, which retired ruling A18's in-block time-span
        /// lanes: an asset applies to the whole of the member it is on).
        /// <para>
        /// A section HOLDING SUBSECTIONS (B5 amendment, 2026-07-29) is marked
        /// the same way a division is — a thin inner frame line — and carries
        /// how many it holds in a band across the top of its upper portion. Its
        /// name row and its asset lane are still there: a parent section is a
        /// section, and its assets stay on it.
        /// </para>
        /// </summary>
        private Border BuildBlock(FormSection section, double width, double height)
        {
            var layout = new Grid();
            layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(AttrBottomLaneHeight) });

            // Upper portion: the name row at its bottom; a section holding
            // subsections carries their count in a band across its top.
            var upper = new Grid
            {
                Background = Brushes.Transparent,
                ClipToBounds = true,
            };
            upper.Children.Add(BuildNameRow(section));
            if (section.HasSubsections)
                upper.Children.Add(BuildSubsectionCountBand(section));
            // The section's key, with the time signature and tempo it sets itself (D487 first
            // and fourth amendments), under the subsection count when there is one.
            if (BuildMemberSignatureLine(section,
                    new Thickness(4, section.HasSubsections ? SubsectionCountBandHeight : 2, 4, 0),
                    HorizontalAlignment.Center) is { } sectionSignature)
                upper.Children.Add(sectionSignature);

            // Bottom lane: the asset buttons for the assets applied to the whole
            // section (D461). A palette button dropped anywhere on the block
            // applies its asset here; the strip's own drop handler takes it.
            var bottom = BuildMemberAssetLane(section);

            Grid.SetRow(upper, 0);
            Grid.SetRow(bottom, 1);
            layout.Children.Add(upper);
            layout.Children.Add(bottom);

            // The thin inner frame line that marks a section holding sections
            // of its own — the same mark a division carries. It is drawn OVER
            // the block rather than around its content, so adding subsections
            // never moves the name row, the lanes, or an attribute in them.
            if (section.HasSubsections)
            {
                var innerFrame = new Border
                {
                    BorderBrush = LaneLineBrush,
                    BorderThickness = new Thickness(1),
                    Margin = new Thickness(2),
                    IsHitTestVisible = false,
                };
                Grid.SetRow(innerFrame, 0);
                Grid.SetRowSpan(innerFrame, 2);
                layout.Children.Add(innerFrame);
            }

            bool isSelected = ReferenceEquals(section, _selected) || _selectedSet.Contains(section);
            var block = new Border
            {
                Width = width,
                Height = height,
                Background = BlockFillBrush,
                BorderBrush = isSelected ? SelectedBorderBrush : NormalBorderBrush,
                BorderThickness = new Thickness(isSelected ? 2.0 : 1.5),
                CornerRadius = new CornerRadius(0),
                Cursor = Cursors.Hand,
                Tag = section,
                Child = layout,
                ToolTip = BlockToolTip(section),
                // While this section is being carried, the block it was picked
                // up from stays in place, faded: the line keeps its shape, and
                // the copy travelling with the pointer is what is being moved.
                Opacity = ReferenceEquals(section, _carriedSection) ? CarriedBlockOpacity : 1.0,
            };
            block.MouseLeftButtonDown += Block_MouseLeftButtonDown;
            block.MouseMove += Block_MouseMove;
            block.MouseLeftButtonUp += Block_MouseLeftButtonUp;
            // The right-click menu: Add/Edit Channels (D168) on first-level sections
            // only — with a SECTION opened the blocks on show are subsections, which
            // never own channel instantiations — and Style, Time, Key and Tempo on every
            // section at every level (D487 first amendment).
            block.MouseRightButtonUp += (_, e) =>
            {
                e.Handled = true;
                ShowMemberMenu(section);
            };
            return block;
        }

        /// <summary>
        /// The band across the top of a section that holds subsections, saying
        /// how many it holds — the same fact a division's face carries. It is
        /// the count itself, not an instruction: how a section is opened is on
        /// the help page, not on the strip.
        /// </summary>
        private FrameworkElement BuildSubsectionCountBand(FormSection section)
        {
            int count = section.Subsections.Count;
            return new TextBlock
            {
                Text = $"{count} subsection{(count == 1 ? "" : "s")}",
                FontSize = 9,
                Foreground = DimTextBrush,
                Height = SubsectionCountBandHeight,
                VerticalAlignment = VerticalAlignment.Top,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                TextWrapping = TextWrapping.NoWrap,
                IsHitTestVisible = false,
            };
        }

        /// <summary>
        /// The section's name row (2026-07-12 ruling): a name field where the
        /// name is entered, displayed, and edited, and a dropdown of the form
        /// section names — all one enum, first entry Custom. Picking Custom
        /// frees the name box for a typed name (committed when the box loses
        /// focus — never by a bare Enter); picking a named form section sets
        /// both the type and the name.
        /// </summary>
        private FrameworkElement BuildNameRow(FormSection section)
        {
            var nameBox = new TextBox
            {
                Text = section.Label,
                FontSize = 10,
                Background = Brushes.Black,
                Foreground = Brushes.White,
                BorderBrush = LaneLineBrush,
                Padding = new Thickness(3, 1, 3, 1),
                VerticalContentAlignment = VerticalAlignment.Center,
                IsReadOnly = section.Kind != FormSectionKind.Custom,
                ToolTip = "The section's name. Pick Custom in the dropdown to name it freely.",
            };
            // A house DropList (D491 first amendment: every drop-down is one; converted
            // 2026-11-25 with the voice drawer's lists, D484 thirteenth amendment).
            var kindCombo = new DropList
            {
                FontSize = 10,
                Width = 78,
                Margin = new Thickness(4, 0, 0, 0),
                ToolTip = "The kind of section: Custom, or one of the named form sections.",
            };
            // Enum declaration order = dropdown order, Custom first. The initial
            // selection is established by IsSelected on the item — a programmatic
            // SelectedIndex set here would activate the combo's bindings while
            // the block is still being built (the timeline rebuild can run
            // inside a layout pass) and crash in the binding engine.
            foreach (var kind in System.Enum.GetValues<FormSectionKind>())
            {
                kindCombo.Items.Add(new ComboBoxItem
                {
                    Content = kind.ToString(),
                    Tag = kind,
                    FontSize = 10,
                    IsSelected = kind == section.Kind,
                });
            }

            bool updating = false;
            kindCombo.SelectionChanged += (_, _) =>
            {
                if (updating) return;
                if ((kindCombo.SelectedItem as ComboBoxItem)?.Tag is not FormSectionKind kind) return;
                if (kind == section.Kind) return; // initial attach / no-op
                section.Kind = kind;
                if (kind != FormSectionKind.Custom)
                {
                    section.Label = kind.ToString();
                    updating = true;
                    nameBox.Text = section.Label;
                    updating = false;
                }
                nameBox.IsReadOnly = kind != FormSectionKind.Custom;
                SaveAndRefreshDeferred();
            };
            nameBox.LostFocus += (_, _) =>
            {
                if (updating || section.Kind != FormSectionKind.Custom) return;
                string name = nameBox.Text.Trim();
                if (name == section.Label) return;
                section.Label = name;
                SaveAndRefreshDeferred();
            };

            var row = new DockPanel
            {
                Background = Brushes.Transparent,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(4, 0, 4, 3),
            };
            // Working in the name row must not read as selecting/dragging the block.
            row.MouseLeftButtonDown += (_, args) => args.Handled = true;
            DockPanel.SetDock(kindCombo, Dock.Right);
            row.Children.Add(kindCombo);
            row.Children.Add(nameBox);
            return row;
        }

        /// <summary>
        /// Saves and rebuilds AFTER the current input event finishes — the
        /// rebuild replaces the very name-row control raising the event, so it
        /// must not run inside that event.
        /// </summary>
        private void SaveAndRefreshDeferred()
        {
            Dispatcher.BeginInvoke(new System.Action(() =>
            {
                RebuildTimeline();
                UpdatePropertiesPanel();
            }), System.Windows.Threading.DispatcherPriority.Background);
        }

        private static string BlockToolTip(FormSection section)
        {
            string tip = $"{section.Label} — weight {section.RelativeWeight:0.##}";
            if (section.Kind == FormSectionKind.Return && section.RestatesLabel != null)
                tip += $"; restates {section.RestatesLabel}" + (section.IsVaried ? " (varied)" : " (literal)");
            if (section.TimelineAttributes.Count > 0)
                tip += $"; {section.TimelineAttributes.Count} asset(s) applied to the whole section";
            if (section.HasSubsections)
            {
                tip += $"; {section.Subsections.Count} subsection(s), whose weights are shares " +
                       "inside this section. Double-click to open it.";
            }
            else
            {
                tip += ". Double-click to open it and give it subsections.";
            }
            return tip;
        }

        private void Block_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is not Border { Tag: FormSection section } block) return;

            // Shift-press (Inventio mode) does two things, told apart by whether
            // the pointer then moves. It extends the contiguous selection set
            // from the anchor through this section straight away; MOVING from
            // here picks the section up and carries it out of its container
            // (Block_MouseMove), while RELEASING without moving opens the
            // grouping menu (Block_MouseLeftButtonUp), which is what the
            // gesture has always done.
            if (!_formTemplateMode && (Keyboard.Modifiers & ModifierKeys.Shift) != 0)
            {
                if (TryExtendSelectionSet(section))
                {
                    Focus();
                    RebuildTimeline();
                    UpdatePropertiesPanel();
                    _shiftPressedSection = section;
                    _shiftPressPoint = e.GetPosition(this);
                }
                e.Handled = true;
                return;
            }

            // A press without Shift ends any shift-press left armed by a
            // release that happened off the block.
            _shiftPressedSection = null;

            // A double-click OPENS the section, exactly as it opens a division
            // (B5 amendment, 2026-07-29 — his answer that the division gestures
            // carry over). A section with no subsections opens too: an empty
            // level with +Section available is how subsections are begun.
            if (e.ClickCount == 2)
            {
                if (CanOpen(section))
                {
                    OpenContainerWidening(section, block);
                }
                else
                {
                    TraceLogger.LogInspectorEvent("Sketch",
                        $"Section '{SectionDisplayName(section)}' cannot be opened: the timeline already " +
                        $"stands at level {CurrentLevelDepth}, and sections nest {FormSection.MaxNestingDepth} deep.");
                }
                e.Handled = true;
                return;
            }

            // Grab near the right edge = change this section's own allotment.
            if (TryBeginResize(block, section, e))
            {
                e.Handled = true;
                return;
            }

            _selectedSet.Clear();
            _selectionAnchor = section;
            _selected = section;
            _blockDragMember = section;
            _blockDragStart = e.GetPosition(this);
            Focus();
            RebuildTimeline();
            UpdatePropertiesPanel();
            e.Handled = true;
        }

        private void Block_MouseMove(object sender, MouseEventArgs e)
        {
            if (sender is not Border { Tag: FormSection section } block) return;

            // Moving away from a shift-press picks the section up: the pull-out
            // carry, not a reorder within this level.
            if (_shiftPressedSection != null &&
                ReferenceEquals(section, _shiftPressedSection) &&
                e.LeftButton == MouseButtonState.Pressed)
            {
                var shiftPos = e.GetPosition(this);
                if (System.Math.Abs(shiftPos.X - _shiftPressPoint.X) >= DragThreshold ||
                    System.Math.Abs(shiftPos.Y - _shiftPressPoint.Y) >= DragThreshold)
                {
                    BeginPullOutCarry(section, block);
                    e.Handled = true;
                    return;
                }
            }

            if (ContinueResize(block, section, e))
            {
                e.Handled = true;
                return;
            }

            // Cursor hint: resize arrows in an edge zone whose drag has a
            // neighbor to trade with (D203 — both edges grab), hand elsewhere.
            UpdateBlockCursor(block, e);

            // Drag an existing block to reorder it.
            if (_blockDragMember != null &&
                ReferenceEquals(section, _blockDragMember) &&
                e.LeftButton == MouseButtonState.Pressed)
            {
                var pos = e.GetPosition(this);
                if (System.Math.Abs(pos.X - _blockDragStart.X) >= DragThreshold ||
                    System.Math.Abs(pos.Y - _blockDragStart.Y) >= DragThreshold)
                {
                    _blockDragMember = null;
                    var data = new DataObject(MoveDataFormat, section);
                    DragDrop.DoDragDrop(block, data, DragDropEffects.Move);
                }
            }
        }

        private void Block_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            _blockDragMember = null;

            // A shift-press released without moving is the grouping gesture.
            if (_shiftPressedSection != null)
            {
                _shiftPressedSection = null;
                OpenGroupingMenu();
                e.Handled = true;
                return;
            }

            if (sender is not Border { Tag: FormSection section } block) return;
            if (EndResize(block, section)) e.Handled = true;
        }

        // ── Pulling a section out of the container holding it ─────────────────

        /// <summary>
        /// Picks a section up and carries it out of the container it sits in.
        /// <para>
        /// The timeline steps back one level as the carry begins, so the level
        /// the section can be put down in — the one holding its division or its
        /// parent section — is the level on screen. A semi-transparent copy of
        /// the block floats over the strip and follows the pointer along the
        /// line; every place the section may be put down opens a gap and shows
        /// the highlight-colored bar (the strip's own drop indicator). Letting
        /// go over one of them moves the section there; letting go anywhere
        /// else, or pressing Escape, puts the timeline back as it stood.
        /// </para>
        /// <para>
        /// Started from the top level there is no container to leave, so the
        /// carry moves the section within that level — the same landing places,
        /// the same bar.
        /// </para>
        /// </summary>
        private void BeginPullOutCarry(FormSection section, Border block)
        {
            _shiftPressedSection = null;
            if (!PickUpForCarry(section, block)) return;

            try
            {
                DragDrop.DoDragDrop(TimelineBorder,
                    new DataObject(PullOutDataFormat, section), DragDropEffects.Move);
            }
            finally
            {
                EndPullOutCarry();
            }
        }

        /// <summary>
        /// The pick-up itself, apart from the mouse drag that drives it: the
        /// section is marked as carried, its floating copy appears, and the
        /// timeline steps back to the level it can be put down in.
        /// </summary>
        private bool PickUpForCarry(FormSection section, Border? block)
        {
            if (_customForm == null || _carriedSection != null) return false;

            _carriedSection = section;
            _carriedFrom = OpenedContainer;
            _carryDropped = false;
            _carryViewBefore = null;

            // The floating copy is taken from the block as it stands NOW — the
            // rebuild below destroys the visual it is copied from.
            if (block != null) ShowCarryGhost(block);

            // Step back to the level that HOLDS the container, keeping the view
            // state so a cancelled carry can restore it.
            if (_carriedFrom != null)
            {
                _openPath.RemoveAt(_openPath.Count - 1);
                if (_viewBeforeOpen.Count > 0)
                {
                    _carryViewBefore = _viewBeforeOpen[^1];
                    _viewBeforeOpen.RemoveAt(_viewBeforeOpen.Count - 1);
                }
            }
            _selectedSet.Clear();
            _selectionAnchor = section;
            _selected = section;
            RefreshSketchBody();

            TraceLogger.LogInspectorEvent("Sketch",
                _carriedFrom == null
                    ? $"Section '{SectionDisplayName(section)}' picked up — put it down anywhere on the timeline."
                    : $"Section '{SectionDisplayName(section)}' picked up out of " +
                      $"{ContainerKindWord(_carriedFrom).ToLowerInvariant()} '{ContainerLabel(_carriedFrom)}'.");
            return true;
        }

        /// <summary>
        /// Ends the carry: the floating copy goes, and a carry that was let go
        /// of anywhere but a landing place puts the container back the way it
        /// stood — nothing has moved.
        /// </summary>
        private void EndPullOutCarry()
        {
            HideDropIndicator();
            HideCarryGhost();

            var container = _carriedFrom;
            bool cancelled = !_carryDropped;
            var section = _carriedSection;

            _carriedSection = null;
            _carriedFrom = null;
            _carryDropped = false;

            if (cancelled && container != null)
            {
                _openPath.Add(container);
                if (_carryViewBefore is { } kept) _viewBeforeOpen.Add(kept);
                _carryViewBefore = null;
                RefreshSketchBody();
                TraceLogger.LogInspectorEvent("Sketch",
                    $"Section '{(section == null ? "" : SectionDisplayName(section))}' put back — nothing moved.");
                return;
            }

            _carryViewBefore = null;
            if (cancelled) RebuildTimeline();
        }

        /// <summary>
        /// Puts a carried section down at the insertion point under the pointer,
        /// in the level now on screen. A division emptied by the move is removed
        /// (2026-07-13: a division is nothing but its sections); a section
        /// emptied of its subsections stays.
        /// </summary>
        private void DropCarriedSection(FormSection section, double mouseX)
        {
            if (_customForm == null) return;
            _carryDropped = true;
            int newIndex = InsertIndexFromX(mouseX, out _);

            if (_carriedFrom == null)
            {
                // Started at the top level: a move within that same level.
                int oldIndex = LevelIndexOf(section);
                if (oldIndex < 0) return;
                LevelRemove(section);
                if (newIndex > oldIndex) newIndex--;
                LevelInsert(newIndex, section);
            }
            else
            {
                var children = ChildrenOf(_carriedFrom);
                if (children == null || !children.Remove(section)) return;

                if (_carriedFrom is FormDivision && children.Count == 0)
                {
                    int containerIndex = LevelIndexOf(_carriedFrom);
                    if (containerIndex >= 0)
                    {
                        LevelRemove(_carriedFrom);
                        if (newIndex > containerIndex) newIndex--;
                    }
                }
                LevelInsert(newIndex, section);
            }

            _selected = section;
            _selectedSet.Clear();
            _selectionAnchor = section;
            TraceLogger.LogInspectorEvent("Sketch",
                _carriedFrom == null
                    ? $"Section '{SectionDisplayName(section)}' put down at position {newIndex + 1} of the timeline."
                    : $"Section '{SectionDisplayName(section)}' pulled out of " +
                      $"{ContainerKindWord(_carriedFrom).ToLowerInvariant()} '{ContainerLabel(_carriedFrom)}' " +
                      $"and put down at position {newIndex + 1} of the level holding it.");
            RefreshSketchBody();
        }

        /// <summary>
        /// The semi-transparent copy of the block that floats with the pointer:
        /// a picture of the block itself, so what is being carried is plainly
        /// the thing that was picked up, at the size it is drawn on the strip.
        /// </summary>
        private void ShowCarryGhost(Border block)
        {
            double w = block.ActualWidth, h = block.ActualHeight;
            if (w < 1 || h < 1) return;

            var picture = new RenderTargetBitmap(
                (int)System.Math.Ceiling(w), (int)System.Math.Ceiling(h), 96, 96, PixelFormats.Pbgra32);
            picture.Render(block);
            picture.Freeze();

            _carryGhost = new Image
            {
                Source = picture,
                Width = w * _visualScale,
                Height = h * _visualScale,
                Opacity = CarryGhostOpacity,
                IsHitTestVisible = false,
            };
            CarryOverlay.Children.Add(_carryGhost);
            PositionCarryGhost(new Point(Canvas.GetLeft(block) * _visualScale + _carryGhost.Width / 2, 0));
        }

        /// <summary>
        /// Moves the floating copy to the pointer: it follows along the line,
        /// horizontally, and stays at one height in the strip.
        /// </summary>
        private void PositionCarryGhost(Point pointerInOverlay)
        {
            if (_carryGhost == null) return;
            Canvas.SetLeft(_carryGhost, pointerInOverlay.X - _carryGhost.Width / 2);
            Canvas.SetTop(_carryGhost,
                System.Math.Max(0, (CarryOverlay.ActualHeight - _carryGhost.Height) / 2));
        }

        private void HideCarryGhost()
        {
            if (_carryGhost == null) return;
            CarryOverlay.Children.Remove(_carryGhost);
            _carryGhost = null;
        }

        // ── The edge drag: trading share with the neighbors on one side ───────

        /// <summary>
        /// Starts an edge drag if the press landed in either edge zone. Every
        /// member has its own length claim (D54, D55), so this works on a
        /// division exactly as on a section. BOTH edges grab (D203, 2026-08-20):
        /// the right edge trades span with the members to the RIGHT, the left
        /// edge with the members to the LEFT — so an edge with no member beyond
        /// it has nothing to trade with, takes no grab, and the press falls
        /// through to selection.
        /// </summary>
        private bool TryBeginResize(Border block, FormTimelineMember member, MouseButtonEventArgs e)
        {
            if (e.ClickCount != 1) return false;
            double x = e.GetPosition(block).X;
            bool rightEdge = x >= block.Width - ResizeEdgeZone;
            bool leftEdge = !rightEdge && x <= ResizeEdgeZone;
            if (!rightEdge && !leftEdge) return false;

            var side = SideBlocks(block, toRight: rightEdge);
            if (side.Count == 0) return false;

            _resizing = true;
            _resizeLeftEdge = leftEdge;
            _resizeMember = member;
            _resizeStartX = e.GetPosition(TimelineCanvas).X;
            _resizeStartWidth = block.Width;
            _resizeStartLeft = Canvas.GetLeft(block);

            _resizeSqueezed.Clear();
            _resizeSqueezedWidthAtGrab = 0;
            _resizeSqueezedMinWidth = 0;
            // The first squeezed block's seam: on a right-edge drag it is the
            // gap back to the grabbed block; on a left-edge drag the leftmost
            // block IS the level's origin and has no seam before it.
            double previousRight = rightEdge
                ? _resizeStartLeft + _resizeStartWidth
                : double.NaN;
            foreach (var (sideBlock, sideMember) in side)
            {
                double left = Canvas.GetLeft(sideBlock);
                double gapBefore = double.IsNaN(previousRight) ? 0 : left - previousRight;
                _resizeSqueezed.Add((sideBlock, sideMember, left, sideBlock.Width, gapBefore));
                _resizeSqueezedWidthAtGrab += sideBlock.Width;
                _resizeSqueezedMinWidth += MinimumWidthFor(sideMember);
                previousRight = left + sideBlock.Width;
            }
            _resizeDraggedGapBefore = leftEdge ? _resizeStartLeft - previousRight : 0;

            block.CaptureMouse();
            return true;
        }

        /// <summary>
        /// The cursor over a member block: the resize arrows in an edge zone
        /// whose drag would trade with a neighbor (D203 — the right edge
        /// squeezes the members to the right, the left edge those to the left,
        /// so an end member's outer edge takes no grab), the hand elsewhere.
        /// </summary>
        private void UpdateBlockCursor(Border block, MouseEventArgs e)
        {
            double x = e.GetPosition(block).X;
            bool rightZone = x >= block.Width - ResizeEdgeZone;
            bool leftZone = !rightZone && x <= ResizeEdgeZone;
            block.Cursor =
                (rightZone && SideBlocks(block, toRight: true).Count > 0) ||
                (leftZone && SideBlocks(block, toRight: false).Count > 0)
                    ? Cursors.SizeWE
                    : Cursors.Hand;
        }

        /// <summary>
        /// The member blocks on one side of the given block, in left-to-right
        /// order — the side an edge drag squeezes.
        /// </summary>
        private List<(Border block, FormTimelineMember member)> SideBlocks(Border block, bool toRight)
        {
            double myLeft = Canvas.GetLeft(block);
            var side = new List<(Border block, FormTimelineMember member)>();
            foreach (var child in TimelineCanvas.Children)
            {
                if (child is Border { Tag: FormTimelineMember other } candidate &&
                    !ReferenceEquals(candidate, block) &&
                    (toRight ? Canvas.GetLeft(candidate) > myLeft : Canvas.GetLeft(candidate) < myLeft))
                {
                    side.Add((candidate, other));
                }
            }
            side.Sort((a, b) => Canvas.GetLeft(a.block).CompareTo(Canvas.GetLeft(b.block)));
            return side;
        }

        /// <summary>
        /// The live part of the drag — THE PROPORTIONING ITSELF, in real time
        /// (his order of 2026-08-20, D203: "if I stretch a section to the
        /// right, any sections to its right are proportionally squeezed",
        /// replacing the old movement where the right-hand blocks were pushed
        /// off the edge of the screen and a bounce-back re-proportioned them at
        /// the release). The grabbed edge follows the mouse; the members on the
        /// squeezed side scale to share what remains, each in proportion to
        /// what it had; the members on the OTHER side of the grabbed edge do
        /// not move at all. The drag stops where the grabbed member, or any
        /// squeezed member, would go below its minimum width. Nothing is
        /// written to the model until the button is released.
        /// </summary>
        private bool ContinueResize(Border block, FormTimelineMember member, MouseEventArgs e)
        {
            if (!_resizing || !ReferenceEquals(member, _resizeMember)) return false;
            if (_resizeSqueezedWidthAtGrab <= 0) return true;

            double dx = e.GetPosition(TimelineCanvas).X - _resizeStartX;

            // How much the grabbed member grows — negative when it shrinks and
            // the squeezed side takes the span back.
            double growth = _resizeLeftEdge ? -dx : dx;
            growth = System.Math.Clamp(growth,
                MinimumWidthFor(member) - _resizeStartWidth,
                _resizeSqueezedWidthAtGrab - _resizeSqueezedMinWidth);

            double factor = (_resizeSqueezedWidthAtGrab - growth) / _resizeSqueezedWidthAtGrab;
            double newWidth = _resizeStartWidth + growth;

            if (_resizeLeftEdge)
            {
                // The squeezed side lays out from its own fixed origin; the
                // grabbed block starts where it ends, and its RIGHT edge never
                // moves.
                double pos = _resizeSqueezed[0].left;
                foreach (var squeezed in _resizeSqueezed)
                {
                    pos += squeezed.gapBefore;
                    squeezed.block.Width = squeezed.width * factor;
                    Canvas.SetLeft(squeezed.block, pos);
                    pos += squeezed.block.Width;
                }
                pos += _resizeDraggedGapBefore;
                Canvas.SetLeft(block, pos);
                block.Width = newWidth;
            }
            else
            {
                // The grabbed block's LEFT edge never moves; the squeezed side
                // lays out after it, ending exactly at the level's right end.
                block.Width = newWidth;
                double pos = _resizeStartLeft + newWidth;
                foreach (var squeezed in _resizeSqueezed)
                {
                    pos += squeezed.gapBefore;
                    squeezed.block.Width = squeezed.width * factor;
                    Canvas.SetLeft(squeezed.block, pos);
                    pos += squeezed.block.Width;
                }
            }

            UpdateShareMarksLive();
            return true;
        }

        /// <summary>
        /// Commits the drag by writing what is on the SCREEN into the weights:
        /// the grabbed member and every squeezed member take the weight their
        /// live width says at the scale the level was drawn with, and the
        /// members on the other side of the grabbed edge keep theirs untouched.
        /// The level's total width was conserved through the whole drag, so the
        /// total weight is conserved too and the rebuild reproduces the live
        /// layout exactly — nothing jumps at the release (D203).
        /// </summary>
        private bool EndResize(Border block, FormTimelineMember member)
        {
            if (!_resizing || !ReferenceEquals(member, _resizeMember)) return false;

            _resizing = false;
            block.ReleaseMouseCapture();
            SetMemberWeight(member, block.Width / _pixelsPerWeight);
            foreach (var squeezed in _resizeSqueezed)
                SetMemberWeight(squeezed.member, squeezed.block.Width / _pixelsPerWeight);
            _resizeMember = null;
            _resizeSqueezed.Clear();

            _selected = member;
            RefreshSketchBody();
            return true;
        }

        // ── Division blocks (the major grouping units) ─────────────────────────

        /// <summary>
        /// One division block: a single plate carrying the division's name and
        /// section count, marked by a thin inner frame line so it reads
        /// differently from a plain section. No attribute zones, but it takes
        /// the right-edge drag like any other member — since D55 a division has
        /// its own length claim, and the user must be able to set it directly.
        /// Double-click opens it.
        /// </summary>
        private Border BuildDivisionBlock(FormDivision division, double width, double height)
        {
            var nameText = new TextBlock
            {
                Text = division.Label,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White,
                TextTrimming = TextTrimming.CharacterEllipsis,
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            var countText = new TextBlock
            {
                Text = $"{division.Sections.Count} section{(division.Sections.Count == 1 ? "" : "s")}",
                FontSize = 9,
                Foreground = DimTextBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 3, 0, 0),
            };
            // The "double-click to open" line that stood here was removed
            // 2026-07-29 under the standing rule that help lives in the help
            // pages and in tooltips, never as standing text on a surface. What
            // it said is on the sketch help page and in this block's tooltip,
            // and the line it occupied went with it.
            var content = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(4, 0, 4, 0),
            };
            content.Children.Add(nameText);
            content.Children.Add(countText);

            // The division's asset lane at the bottom, as a section block has
            // (D461): the asset buttons for the assets applied to the whole division.
            var layout = new Grid();
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(AttrBottomLaneHeight) });
            // The division's time signature, key and tempo (D487 fourth and fifth amendments), at
            // the top, where a section's stand (sixth amendment).
            if (BuildMemberSignatureLine(division, new Thickness(4, 0, 4, 0), HorizontalAlignment.Center) is { } divisionSignature)
                layout.Children.Add(divisionSignature);
            var assetLane = BuildMemberAssetLane(division);
            Grid.SetRow(content, 1);
            Grid.SetRow(assetLane, 2);
            layout.Children.Add(content);
            layout.Children.Add(assetLane);

            // The thin second frame line that distinguishes a division block
            // from a section block.
            var innerFrame = new Border
            {
                BorderBrush = LaneLineBrush,
                BorderThickness = new Thickness(1),
                Margin = new Thickness(3),
                Child = layout,
            };

            var block = new Border
            {
                Width = width,
                Height = height,
                Background = BlockFillBrush,
                BorderBrush = ReferenceEquals(division, _selected) ? SelectedBorderBrush : NormalBorderBrush,
                BorderThickness = new Thickness(ReferenceEquals(division, _selected) ? 2.0 : 1.5),
                CornerRadius = new CornerRadius(0),
                Cursor = Cursors.Hand,
                Tag = division,
                Child = innerFrame,
                ToolTip = $"{division.Label} — division, {division.Sections.Count} section(s), " +
                          $"weight {division.EffectiveWeight:0.##} — its own claim, which the sections " +
                          "inside it divide and never change. Drag its right edge, or use the weight " +
                          "slider, to change it. Double-click to open.",
            };
            block.MouseLeftButtonDown += DivisionBlock_MouseLeftButtonDown;
            block.MouseMove += DivisionBlock_MouseMove;
            block.MouseLeftButtonUp += DivisionBlock_MouseLeftButtonUp;
            // Add/Edit Channels (D168): every division may own channel
            // instantiations; Style, Time, Key and Tempo (D487 first amendment).
            block.MouseRightButtonUp += (_, e) =>
            {
                e.Handled = true;
                ShowMemberMenu(division);
            };
            return block;
        }

        private void DivisionBlock_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is not Border { Tag: FormDivision division }) return;

            if (e.ClickCount == 2)
            {
                if (CanOpen(division)) OpenContainerWidening(division, (Border)sender);
                e.Handled = true;
                return;
            }

            // Grab near the right edge = change this division's own allotment.
            if (TryBeginResize((Border)sender, division, e))
            {
                e.Handled = true;
                return;
            }

            _selectedSet.Clear();
            _selectionAnchor = null;
            _selected = division;
            _blockDragMember = division;
            _blockDragStart = e.GetPosition(this);
            Focus();
            RebuildTimeline();
            UpdatePropertiesPanel();
            e.Handled = true;
        }

        private void DivisionBlock_MouseMove(object sender, MouseEventArgs e)
        {
            if (sender is not Border { Tag: FormDivision division } block) return;

            if (ContinueResize(block, division, e))
            {
                e.Handled = true;
                return;
            }

            // Cursor hint: resize arrows in an edge zone whose drag has a
            // neighbor to trade with (D203 — both edges grab), hand elsewhere.
            UpdateBlockCursor(block, e);

            // Drag the block to reorder it among the timeline members.
            if (_blockDragMember != null &&
                ReferenceEquals(division, _blockDragMember) &&
                e.LeftButton == MouseButtonState.Pressed)
            {
                var pos = e.GetPosition(this);
                if (System.Math.Abs(pos.X - _blockDragStart.X) >= DragThreshold ||
                    System.Math.Abs(pos.Y - _blockDragStart.Y) >= DragThreshold)
                {
                    _blockDragMember = null;
                    var data = new DataObject(MoveDataFormat, division);
                    DragDrop.DoDragDrop(block, data, DragDropEffects.Move);
                }
            }
        }

        private void DivisionBlock_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            _blockDragMember = null;
            if (sender is not Border { Tag: FormDivision division } block) return;
            if (EndResize(block, division)) e.Handled = true;
        }

        /// <summary>
        /// Opening a container by double-click (user ruling 2026-07-28): the
        /// container's block first WIDENS, without stretching anything inside
        /// it, until it fills the strip; only then do its sections appear,
        /// their widths proportionately widened so that they fill it. The
        /// container is a division or, since the B5 amendment, a section
        /// showing its subsections — the movement is the same either way.
        /// <para>
        /// The widening runs OUT FROM BOTH ENDS (his amendment of 2026-07-28):
        /// the left edge travels to the strip's left side while the right edge
        /// travels to its right side, and the two arrive together. A division
        /// already sitting at one end has nothing to travel on that side, so
        /// that edge simply stays where it is. The duration comes from the
        /// GREATER of the two distances at a fixed speed, so neither a short
        /// move nor a long one runs at the wrong pace.
        /// </para>
        /// <para>
        /// Both edges are moved by animating Canvas.Left and Width together, so
        /// the block's contents are re-laid-out at each step and never
        /// stretched. The old strip's elements are moved to an overlay for the
        /// move, where everything — the block included — fades out as it
        /// runs, while the real strip is rebuilt to the opened state at once
        /// and fades in beneath: the widening and the dissolve into the
        /// contents are one interval, not two.
        /// </para>
        /// </summary>
        private void OpenContainerWidening(FormTimelineMember container, Border block)
        {
            if (_containerOpening) return;

            double scale = System.Math.Max(0.01, _visualScale);
            double target = System.Math.Max(
                block.Width,
                TimelineScroll.ViewportWidth / scale - BlockPadding * 2);

            // Nothing to widen: it already fills the strip.
            if (target <= block.Width + 0.5)
            {
                OpenContainer(container);
                return;
            }

            // Where the two edges are going, in the canvas's own units: the
            // strip's left and right sides as they stand now, inset by the
            // block padding. Scrolling moves the strip's sides over the canvas,
            // so the current offset is part of the left side's position.
            double left = Canvas.GetLeft(block);
            double leftTarget = TimelineScroll.HorizontalOffset / scale + BlockPadding;
            double rightTarget = leftTarget + target;

            var whole = ContainerMoveDuration(
                left, left + block.Width, leftTarget, rightTarget, scale);
            var duration = whole * ContainerOpenWidenShare;
            _containerOpening = true;

            System.Windows.Media.Animation.DoubleAnimation Move(double from, double to) =>
                EasedMove(from, to, duration);

            // The strip's drawn elements LEAVE the strip for the overlay, placed
            // so that nothing appears to move: the overlay's inner canvas is
            // scaled as the strip was and shifted by the scroll, and sits where
            // the strip's canvas sat (vertically centered under its scale).
            // With the real strip emptied, it can be rebuilt to the opened
            // state at once, and fade in beneath the widening.
            double canvasW = TimelineCanvas.Width, canvasH = TimelineCanvas.Height;
            double viewportW = TimelineScroll.ViewportWidth, viewportH = TimelineScroll.ViewportHeight;
            var origin = TimelineScroll.TranslatePoint(new Point(0, 0), (UIElement)OpenMoveOverlay.Parent);
            double offset = TimelineScroll.HorizontalOffset;

            var moved = TimelineCanvas.Children.OfType<UIElement>().ToList();
            TimelineCanvas.Children.Clear();

            var stage = new Canvas
            {
                Width = canvasW,
                Height = canvasH,
                RenderTransform = new TransformGroup
                {
                    Children =
                    {
                        new ScaleTransform(scale, scale),
                        new TranslateTransform(-offset, (viewportH - canvasH * scale) / 2.0),
                    },
                },
            };
            foreach (var element in moved)
            {
                element.IsHitTestVisible = false;
                stage.Children.Add(element);
            }
            OpenMoveOverlay.Children.Clear();
            OpenMoveOverlay.Children.Add(stage);
            OpenMoveOverlay.Width = viewportW;
            OpenMoveOverlay.Height = viewportH;
            OpenMoveOverlay.Margin = new Thickness(origin.X, origin.Y, 0, 0);
            OpenMoveOverlay.Visibility = Visibility.Visible;

            // Everything on the old strip fades out over the move — the block
            // itself included, so that what it widens INTO is the rebuilt strip
            // coming up beneath it: the dissolve runs with the widening, not
            // after it (his order 2026-08-21).
            foreach (var element in moved)
            {
                element.BeginAnimation(UIElement.OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation
                {
                    From = element.Opacity,
                    To = 0.0,
                    Duration = duration,
                    FillBehavior = System.Windows.Media.Animation.FillBehavior.HoldEnd,
                });
            }

            var widen = Move(block.Width, target);
            widen.Completed += (_, _) =>
            {
                _containerOpening = false;
                foreach (var element in moved)
                    element.BeginAnimation(UIElement.OpacityProperty, null);
                block.BeginAnimation(FrameworkElement.WidthProperty, null);
                block.BeginAnimation(Canvas.LeftProperty, null);
                OpenMoveOverlay.Children.Clear();
                OpenMoveOverlay.Visibility = Visibility.Collapsed;
            };

            // The block is laid out on a Canvas, so moving and widening it moves
            // nothing else; the blocks it grows over are on their way out anyway.
            Panel.SetZIndex(block, 1);
            block.BeginAnimation(Canvas.LeftProperty, Move(left, leftTarget));
            block.BeginAnimation(FrameworkElement.WidthProperty, widen);

            // The real strip, now empty, is rebuilt as the opened container and
            // fades in under the overlay over the same interval.
            OpenContainer(container);
            TimelineCanvas.BeginAnimation(UIElement.OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation
            {
                From = 0.0,
                To = 1.0,
                Duration = duration,
                FillBehavior = System.Windows.Media.Animation.FillBehavior.Stop,
            });
        }

        /// <summary>
        /// How long a container's block takes to travel from one pair of edges
        /// to another: the GREATER of the two edges' distances, measured on the
        /// screen (so after the visual scale), at a fixed speed, floored and
        /// ceilinged. Opening and closing share this, so a container contracts
        /// over exactly as long as it took to widen.
        /// </summary>
        private static System.TimeSpan ContainerMoveDuration(
            double fromLeft, double fromRight, double toLeft, double toRight, double scale)
        {
            double travel = System.Math.Max(
                System.Math.Abs(fromLeft - toLeft),
                System.Math.Abs(fromRight - toRight)) * scale;
            return System.TimeSpan.FromSeconds(System.Math.Clamp(
                travel / ContainerOpenPixelsPerSecond,
                ContainerOpenMinSeconds,
                ContainerOpenMaxSeconds));
        }

        /// <summary>
        /// A movement that starts and finishes at rest, so it has no sudden
        /// beginning and no sudden stop. FillBehavior.Stop hands the property
        /// back to its laid-out value at the end.
        /// </summary>
        private static System.Windows.Media.Animation.DoubleAnimation EasedMove(
            double from, double to, System.TimeSpan duration) =>
            new()
            {
                From = from,
                To = to,
                Duration = duration,
                // EaseOut, not EaseInOut (his order 2026-08-20): the move
                // starts at full speed the moment it begins and slows only
                // into its end — an ease-in start read as a pause.
                EasingFunction = new System.Windows.Media.Animation.CubicEase
                {
                    EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut,
                },
                FillBehavior = System.Windows.Media.Animation.FillBehavior.Stop,
            };

        /// <summary>
        /// Opens a container: the strip shows ONLY its own sections — every
        /// other timeline member is hidden — and all editing works inside
        /// (select, resize, reorder, palette drops land inside it). The
        /// container's frame encloses everything shown, and its control lane at
        /// the bottom of that frame names it; Close there, or a double-click on
        /// empty strip background, goes back up ONE level.
        /// <para>
        /// The zoom is set so the container's sections FILL the strip (user
        /// ruling 2026-07-28) — the same rule the compression limit follows.
        /// How the level being left was viewed is pushed onto the kept-view
        /// stack first, so that closing puts it back exactly as it stood — at
        /// every level of a nest, on the way back down.
        /// </para>
        /// </summary>
        private void OpenContainer(FormTimelineMember container)
        {
            _viewBeforeOpen.Add(new TimelineViewState(
                _zoomMagnification, _visualScale, TimelineScroll.HorizontalOffset));
            _openPath.Add(container);

            _selected = null;
            _selectedSet.Clear();
            _selectionAnchor = null;
            // The sections inside fill the container, which since D55 is simply
            // the resting state: the rebuild lays every level out filled, so
            // dropping any magnification is all this has to do.
            _zoomMagnification = 1.0;
            RefreshSketchBody();

            int count = ChildrenOf(container)?.Count ?? 0;
            TraceLogger.LogInspectorEvent("Sketch",
                $"{ContainerKindWord(container)} '{ContainerLabel(container)}' opened at level " +
                $"{CurrentLevelDepth} — {count} {ContainerChildWord(container, count)} shown, " +
                "widened to fill the strip.");
        }

        /// <summary>
        /// Closes the innermost opened container and puts the level holding it
        /// back the way it was being viewed before it was double-clicked (his
        /// ruling of 2026-07-28): the W-zoom magnification, the Shift+W scale
        /// and the scroll position are all restored, so nothing has moved or
        /// changed size.
        /// <para>
        /// Closing goes up exactly ONE level. Out of a nest of sections that
        /// means the parent section's level comes back, not the whole timeline,
        /// and each level on the way down is restored from its own kept view.
        /// </para>
        /// <para>
        /// The other paths that leave an opened container change the timeline's
        /// content itself — a new composition, Reset, a form template appended,
        /// sections moved out — so there is no earlier view to return to; each
        /// discards the kept state instead.
        /// </para>
        /// </summary>
        private void CloseOpenedContainer()
        {
            var container = OpenedContainer;
            if (container == null) return;

            string kind = ContainerKindWord(container);
            string label = ContainerLabel(container);
            _openPath.RemoveAt(_openPath.Count - 1);

            _selected = null;
            _selectedSet.Clear();
            _selectionAnchor = null;

            TimelineViewState? before = null;
            if (_viewBeforeOpen.Count > 0)
            {
                before = _viewBeforeOpen[^1];
                _viewBeforeOpen.RemoveAt(_viewBeforeOpen.Count - 1);
            }

            if (before is { } view)
            {
                _zoomMagnification = view.ZoomMagnification;
                _visualScale = view.VisualScale;
            }

            RefreshSketchBody();

            // The scroll position is restored after the rebuild, since the
            // canvas has to be its full width again before the strip can be
            // scrolled that far.
            if (before is { } scrolled)
            {
                TimelineScroll.UpdateLayout();
                TimelineScroll.ScrollToHorizontalOffset(scrolled.ScrollOffset);
                TimelineScroll.UpdateLayout();
            }

            CloseContainerContracting(container);

            TraceLogger.LogInspectorEvent("Sketch",
                $"{kind} '{label}' closed — " +
                (_openPath.Count > 0
                    ? $"level {CurrentLevelDepth} shown again"
                    : "whole timeline shown") +
                ", as it was viewed before it was opened.");
        }

        /// <summary>
        /// Closes back to a chosen level in one gesture — what a click on an
        /// entry of the breadcrumb trail does. <paramref name="openCount"/> is
        /// how many containers are to be left open: 0 for the whole timeline, 1
        /// for the outermost container, and so on.
        /// <para>
        /// Every level passed over on the way out is dropped without animation,
        /// with its kept view, and the LAST one closes in the ordinary way — so
        /// what the eye sees is one contraction into the level asked for rather
        /// than a run of contractions over one another.
        /// </para>
        /// </summary>
        private void CloseToOpenCount(int openCount)
        {
            if (openCount < 0) openCount = 0;
            if (openCount >= _openPath.Count) return;

            while (_openPath.Count > openCount + 1)
            {
                _openPath.RemoveAt(_openPath.Count - 1);
                if (_viewBeforeOpen.Count > 0)
                    _viewBeforeOpen.RemoveAt(_viewBeforeOpen.Count - 1);
            }

            CloseOpenedContainer();
        }

        // ── The breadcrumb trail ───────────────────────────────────────────────

        /// <summary>
        /// The lane above the timeline, holding the way back out (his order of
        /// 2026-08-01: "Create a lane above the timeline control and put in it a
        /// breadcrumb trail so that as we drill down deeper, it shows us the way
        /// out").
        /// <para>
        /// The trail reads left to right from the whole timeline to the level now
        /// shown: the first entry is the timeline itself, then one entry per
        /// container opened, each naming what it is and what it is called.
        /// Clicking any entry closes back to it. The last entry IS the level now
        /// shown, so it is plain white and takes no click; the entries behind it
        /// are the dim label gray and light teal under the pointer.
        /// </para>
        /// <para>
        /// The lane keeps its height whether the trail is one entry or twelve, so
        /// opening and closing a container never moves the strip beneath it.
        /// </para>
        /// </summary>
        private void RebuildBreadcrumbTrail()
        {
            BreadcrumbTrail.Children.Clear();
            if (_customForm == null) return;

            // The strip at rest shows the composition itself (D438 first amendment);
            // the composition opened is the next entry, and the containers follow.
            AddBreadcrumbEntry("Timeline", -1, isCurrent: _atComposition);
            if (_atComposition) return;

            AddBreadcrumbSeparator();
            AddBreadcrumbEntry(CompositionLabel(), 0, isCurrent: _openPath.Count == 0);

            for (int i = 0; i < _openPath.Count; i++)
            {
                var container = _openPath[i];
                AddBreadcrumbSeparator();

                AddBreadcrumbEntry(
                    $"{ContainerKindWord(container)} {ContainerLabel(container)}".TrimEnd(),
                    i + 1,
                    isCurrent: i == _openPath.Count - 1);
            }
        }

        /// <summary>
        /// One entry of the trail. <paramref name="openCount"/> is the level it
        /// leads back to, in the same terms <see cref="CloseToOpenCount"/> takes.
        /// </summary>
        private void AddBreadcrumbEntry(string text, int openCount, bool isCurrent)
        {
            var entry = new TextBlock
            {
                Text = text,
                FontSize = 11,
                Foreground = isCurrent ? PercentMarkBrush : DimTextBrush,
                VerticalAlignment = VerticalAlignment.Center,
            };

            if (isCurrent)
            {
                BreadcrumbTrail.Children.Add(entry);
                return;
            }

            entry.Cursor = System.Windows.Input.Cursors.Hand;
            entry.ToolTip = $"Back to {text}.";
            entry.MouseEnter += (_, __) => entry.Foreground = HoverBorderBrush;
            entry.MouseLeave += (_, __) => entry.Foreground = DimTextBrush;
            entry.MouseLeftButtonUp += (_, args) =>
            {
                args.Handled = true;
                // -1 is the Timeline entry: the composition's own block.
                if (openCount < 0) CloseToComposition();
                else CloseToOpenCount(openCount);
            };
            BreadcrumbTrail.Children.Add(entry);
        }

        private void AddBreadcrumbSeparator()
        {
            BreadcrumbTrail.Children.Add(new TextBlock
            {
                Text = "›",
                FontSize = 11,
                Foreground = DimTextBrush,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(6, 0, 6, 0),
            });
        }

        // ── The same structure as a tree ───────────────────────────────────────

        /// <summary>
        /// Shows the sketch in the 3D Navigator as the composition tree it maps
        /// onto (his order of 2026-08-01: "These nested lists map directly onto a
        /// composition tree structure. The navigator window should open up and
        /// show the tree as it is built with Sheaf Nodes").
        /// <para>
        /// The tree is built by <see cref="SketchFormTreeRoot"/> out of real
        /// <see cref="Sheaf"/> nodes. The FIRST time a bound composition's sketch
        /// holds anything, the Navigator is opened and brought forward on it;
        /// after that the tree is rebuilt in place and the Navigator refreshes
        /// itself without re-framing the camera, so the tree grows under the eye
        /// while the sketch is built. It is not forced back into view again — if
        /// he has closed the Navigator or moved it to another tree, that stands,
        /// and the sketch's tree is up to date whenever he returns to it.
        /// </para>
        /// </summary>
        private void UpdateNavigatorTree()
        {
            if (_customForm == null) return;

            string title = string.IsNullOrWhiteSpace(_composition?.Title)
                ? "Sketch"
                : $"{_composition!.Title} — sketch";

            if (_navigatorTreeRoot != null)
            {
                // In place: the Navigator hears the root change and redraws.
                // A rebuild throws away the nodes the highlight was pointing at,
                // so what was lit has to be worked out again from scratch. A sketch
                // emptied of its members (Delete All Children on the Navigator's
                // root, his report 2026-11-25) rebuilds to the composition alone;
                // before, an empty sketch returned above and the Navigator kept
                // showing the deleted sections.
                if (_navigatorTreeRoot.Rebuild(title, _customForm))
                    _navigatorLitDepth = -1;
                return;
            }

            // A sketch that has never held anything opens no Navigator tree.
            if (_customForm.Members.Count == 0) return;

            // Nothing is kept until the Navigator can actually be shown it, so a
            // rebuild that happens before this control is in its window simply
            // tries again at the next one.
            if (Window.GetWindow(this) is not MainWindow main) return;

            var treeRoot = SketchFormTreeRoot.From(title, _customForm);
            if (treeRoot == null) return;

            _navigatorTreeRoot = treeRoot;
            main.ShowDeepStructure(treeRoot, activatePane: true);
            TraceLogger.LogInspectorEvent("Sketch",
                "Sketch shown in the Navigator as a sheaf tree — " +
                $"{treeRoot.RootNode.Children.Count} member(s) at the top level.");
        }

        // Where the Navigator was last told the sketch is standing: the member
        // lit, and how many containers were open under it. Compared before every
        // sync so that redrawing the strip — which happens on every drag step,
        // every resize and every scroll — does not re-light a tree that has not
        // moved.
        /// <summary>
        /// Shows the sketch's tree in the Navigator again, from scratch (D464): the main
        /// window calls it once a composition opened from a file is installed, because
        /// installing hands the Navigator the composition's own one-node structure AFTER
        /// the sketch has shown its tree there, so a reopened sonata read "Nodes: 1".
        /// </summary>
        public void ShowTreeInNavigatorAgain()
        {
            _navigatorTreeRoot = null;
            _navigatorLitMember = null;
            _navigatorLitDepth = -1;
            UpdateNavigatorTree();
            SyncNavigatorHighlight();
        }

        private FormTimelineMember? _navigatorLitMember;
        private int _navigatorLitDepth = -1;

        /// <summary>
        /// Lights, on the Navigator's sheaf tree, the place the sketch is
        /// standing (his order of 2026-08-02: "as I go through the sketch, going
        /// through different divisions and down into sections, the corresponding
        /// sheave nodes on the tree should highlight").
        /// <para>
        /// WHERE HE IS is the selected member if one is selected, and otherwise
        /// the innermost container he has opened — opening a division clears the
        /// selection, and standing inside it is still standing somewhere. That
        /// node takes the primary highlight; the containers opened to reach it
        /// take the secondary one, so the way in is lit as well as the place.
        /// At the whole timeline with nothing selected, nothing is lit.
        /// </para>
        /// <para>
        /// The camera is NOT moved. This reports where he is; it does not ask
        /// him to look at it, and a view that squared itself up on every click
        /// in the timeline would be moving of its own accord all day.
        /// </para>
        /// </summary>
        private void SyncNavigatorHighlight()
        {
            if (_navigatorTreeRoot == null) return;

            var here = _selected ?? OpenedContainer;
            if (ReferenceEquals(here, _navigatorLitMember) && _openPath.Count == _navigatorLitDepth)
                return;
            _navigatorLitMember = here;
            _navigatorLitDepth = _openPath.Count;

            if (Window.GetWindow(this) is not MainWindow main) return;

            // The way in: every container opened to get here, except the one
            // that is already carrying the primary highlight.
            var path = _openPath
                .Select(_navigatorTreeRoot.NodeFor)
                .Where(node => node != null)
                .Select(node => node!)
                .ToList();

            var currentNode = here == null ? null : _navigatorTreeRoot.NodeFor(here);
            main.HighlightNavigatorPosition(_navigatorTreeRoot, currentNode, path);
        }

        // ── Coming the other way: a click on the Navigator's tree ──────────────

        // The second half of a Navigator reveal — the opening — queued to run
        // as soon as the clicked member's level has been drawn (one rendered
        // frame, no hold: his order of 2026-08-20 cut the half-second the
        // level used to stand still before the widening began). Kept so that a
        // second click before it runs cancels the first — the click that
        // arrives last is the one that decides where the timeline ends up.
        private System.Windows.Threading.DispatcherOperation? _navigatorRevealPending;

        /// <summary>
        /// Goes to a member the user clicked on the Navigator's sheaf tree (his
        /// order of 2026-08-14, ruling D172: "a single click on a node, should
        /// load the timeline with that level, all the sections or divisions, and
        /// highlight the one that was clicked. open that node in the timeline in
        /// the sketch window, fill the timeline with the one clicked").
        /// <para>
        /// It is two movements, in this order. FIRST the timeline stands at the
        /// clicked member's OWN level — every member standing beside it is
        /// shown, whatever depth that level is at, and the clicked one is
        /// highlighted as though it had been clicked on the strip itself. Then,
        /// after <see cref="NavigatorRevealHoldSeconds"/>, that member is opened
        /// in the ordinary way: its block widens out from both ends until it
        /// fills the strip, and its own contents appear inside it. A member
        /// holding nothing opens too — an empty level is how its contents are
        /// begun, exactly as a double-click on the strip already does.
        /// </para>
        /// <para>
        /// Passing null stands the timeline at its top level with nothing
        /// highlighted, which is what a click on the tree's root node means.
        /// </para>
        /// <para>
        /// Nothing here is an edit: the sketch is not changed, only the level
        /// the strip is showing and what is highlighted on it.
        /// </para>
        /// </summary>
        public void RevealMemberFromNavigator(FormTimelineMember? member)
        {
            if (_customForm == null) return;

            CancelPendingNavigatorReveal();

            // A container is mid-widening. Rebuilding the strip now would
            // replace the very block being animated, so the click is refused
            // rather than left to fight the movement already running.
            if (_containerOpening)
            {
                TraceLogger.LogInspectorEvent("Sketch",
                    "A Navigator node was clicked while a container was still opening — " +
                    "the timeline was left alone. Click it again once the movement finishes.");
                return;
            }

            if (member == null)
            {
                if (_openPath.Count == 0 && _selected == null && _atComposition) return;
                // The root node is the composition: the strip shows it as its one
                // block (D438 first amendment).
                _atComposition = true;
                StandAtLevel(new List<FormTimelineMember>(), null);
                TraceLogger.LogInspectorEvent("Sketch",
                    "Navigator: the sketch's root node was clicked — the composition is shown.");
                return;
            }

            var containers = new List<FormTimelineMember>();
            if (!TryFindMemberPath(_customForm.Members, member, containers))
            {
                TraceLogger.LogInspectorEvent("Sketch",
                    "Navigator: the clicked node stands for a sketch member that is no longer in " +
                    "this composition's sketch — the timeline was left where it stands.");
                return;
            }

            // A member is shown at its level, inside the opened composition.
            _atComposition = false;
            StandAtLevel(containers, member);

            int beside = ChildrenOf(OpenedContainer)?.Count ?? _customForm.Members.Count;
            TraceLogger.LogInspectorEvent("Sketch",
                $"Navigator: {ContainerKindWord(member).ToLowerInvariant()} " +
                $"'{ContainerLabel(member)}' clicked — level {CurrentLevelDepth} shown with its " +
                $"{beside} member(s), that one highlighted.");

            if (!CanOpen(member))
            {
                TraceLogger.LogInspectorEvent("Sketch",
                    $"It is not opened: the level it stands at is {CurrentLevelDepth}, and sections " +
                    $"nest {FormSection.MaxNestingDepth} deep. It stays highlighted where it is.");
                return;
            }

            // Loaded priority runs after the strip rebuilt above has been laid
            // out and drawn once, so the widening starts from the block's
            // rendered initial position with no still time in between.
            _navigatorRevealPending = Dispatcher.BeginInvoke(
                System.Windows.Threading.DispatcherPriority.Loaded,
                new System.Action(() =>
                {
                    _navigatorRevealPending = null;

                    var block = TimelineCanvas.Children.OfType<Border>()
                        .FirstOrDefault(b => ReferenceEquals(b.Tag, member));
                    if (block == null || double.IsNaN(block.Width)) return;

                    OpenContainerWidening(member, block);
                }));
        }

        /// <summary>
        /// Deletes sketch structure from the Navigator's node menu (ruling
        /// D206, 2026-08-20, from his report: the menu's Delete entries on the
        /// SKETCH's tree answered with the chant studio's message and touched
        /// nothing). <paramref name="childrenOnly"/> true empties the member —
        /// a division loses its sections, a section its subsections — and
        /// false removes the member itself with everything under it. A null
        /// <paramref name="member"/> is the tree's ROOT node: its child nodes
        /// are the top level, so childrenOnly clears the whole timeline (what
        /// the Reset button does), and removing the root itself is refused —
        /// the menu already disables that entry.
        /// <para>
        /// This is an EDIT, unlike the click reveal — it goes through the
        /// history like any other (one Ctrl+Z brings the structure back), and
        /// the strip closes out of any level the deletion removed.
        /// </para>
        /// </summary>
        public void DeleteMemberFromNavigator(FormTimelineMember? member, bool childrenOnly)
        {
            if (_customForm == null) return;

            if (_containerOpening)
            {
                TraceLogger.LogInspectorEvent("Sketch",
                    "A Navigator delete arrived while a container was still opening — " +
                    "the sketch was left alone. Ask again once the movement finishes.");
                return;
            }

            // The menu click is its own gesture: whatever edit burst was still
            // open is one finished edit, pushed before this one lands (the
            // D199 second-amendment boundary rule).
            CommitPendingSketchEdit();

            string described;
            if (member == null)
            {
                if (!childrenOnly) return;
                int cleared = _customForm.Members.Count;
                if (cleared == 0) return;
                _customForm.Members.Clear();
                described = $"the whole timeline cleared — {cleared} top-level member(s) deleted";
            }
            else if (!MemberIsInForm(member))
            {
                TraceLogger.LogInspectorEvent("Sketch",
                    "Navigator delete: the node stands for a sketch member that is no longer in " +
                    "this composition's sketch — nothing was deleted.");
                return;
            }
            else if (childrenOnly)
            {
                var children = ChildrenOf(member);
                if (children == null || children.Count == 0) return;
                int cleared = children.Count;
                children.Clear();
                described = $"{ContainerKindWord(member).ToLowerInvariant()} " +
                            $"'{ContainerLabel(member)}' emptied — {cleared} member(s) under it deleted";
            }
            else
            {
                if (!RemoveMemberAnywhere(member)) return;
                described = $"{ContainerKindWord(member).ToLowerInvariant()} " +
                            $"'{ContainerLabel(member)}' deleted with everything under it";
            }

            // Stand at the deepest still-existing level of the path that was
            // open, with nothing selected — the deletion may have removed the
            // very level the strip was showing.
            var containers = new List<FormTimelineMember>();
            IReadOnlyList<FormTimelineMember> level = _customForm.Members;
            foreach (var container in _openPath)
            {
                if (!level.Contains(container)) break;
                if (ChildrenOf(container) is not { } inside) break;
                containers.Add(container);
                level = inside;
            }
            StandAtLevel(containers, select: null);

            TraceLogger.LogInspectorEvent("Sketch", $"Navigator delete: {described}.");
        }

        /// <summary>True when the member still stands anywhere in the form.</summary>
        private bool MemberIsInForm(FormTimelineMember member)
        {
            var containers = new List<FormTimelineMember>();
            return _customForm != null &&
                   TryFindMemberPath(_customForm.Members, member, containers);
        }

        /// <summary>
        /// Removes a member from whichever level holds it, at any depth.
        /// Matched by REFERENCE, like every Navigator lookup.
        /// </summary>
        private bool RemoveMemberAnywhere(FormTimelineMember target)
        {
            if (_customForm == null) return false;
            if (_customForm.Members.Remove(target)) return true;
            return RemoveFromDescendants(_customForm.Members, target);

            static bool RemoveFromDescendants(
                IEnumerable<FormTimelineMember> level, FormTimelineMember target)
            {
                foreach (var member in level)
                {
                    var children = ChildrenOf(member);
                    if (children == null || children.Count == 0) continue;
                    if (target is FormSection section && children.Remove(section)) return true;
                    if (RemoveFromDescendants(children, target)) return true;
                }
                return false;
            }
        }

        /// <summary>
        /// Drops a Navigator reveal that has not opened its member yet. Called
        /// by the next reveal, and by the reveal itself the moment it fires.
        /// </summary>
        private void CancelPendingNavigatorReveal()
        {
            if (_navigatorRevealPending == null) return;
            _navigatorRevealPending.Abort();
            _navigatorRevealPending = null;
        }

        /// <summary>
        /// The containers that have to be open for a member to be on the strip,
        /// outermost first — empty for a member at the top level. Returns false
        /// when the member is not in this level or anything below it, which is
        /// what a node drawn before a deletion resolves to. Searched by
        /// REFERENCE: two sections with the same name are still two members.
        /// </summary>
        private static bool TryFindMemberPath(
            IReadOnlyList<FormTimelineMember> level,
            FormTimelineMember target,
            List<FormTimelineMember> containers)
        {
            foreach (var candidate in level)
            {
                if (ReferenceEquals(candidate, target)) return true;

                var children = ChildrenOf(candidate);
                if (children is not { Count: > 0 }) continue;

                containers.Add(candidate);
                if (TryFindMemberPath(children, target, containers)) return true;
                containers.RemoveAt(containers.Count - 1);
            }
            return false;
        }

        /// <summary>
        /// Stands the timeline at the level inside <paramref name="containers"/>
        /// — outermost first — with <paramref name="select"/> highlighted, and
        /// leaves the strip laid out filled as every level is at rest (D55).
        /// <para>
        /// Opening a container one at a time keeps the view each level was being
        /// looked at with, so that closing puts it back. A jump straight in from
        /// the Navigator passes levels that were never looked at, so the view
        /// held at the moment of the click is kept for each of them: closing all
        /// the way back out lands on the view he clicked from, and every level
        /// on the way is laid out filled.
        /// </para>
        /// </summary>
        private void StandAtLevel(List<FormTimelineMember> containers, FormTimelineMember? select)
        {
            var viewAtClick = new TimelineViewState(
                _zoomMagnification, _visualScale, TimelineScroll.HorizontalOffset);

            ClearOpenPath();
            foreach (var container in containers)
            {
                _openPath.Add(container);
                _viewBeforeOpen.Add(viewAtClick);
            }

            _selected = select;
            _selectedSet.Clear();
            _selectionAnchor = null;

            _zoomMagnification = 1.0;
            RefreshSketchBody();
            TimelineScroll.UpdateLayout();
        }

        // ── The leaves' bars (D544) ────────────────────────────────────────────

        // True while the bars are being put in step, so the redraw a Cancel's restore makes
        // does not put them in step again inside the first.
        private bool _keepingBarsInStep;

        // The sketch as it stood before the undo or redo now being restored.
        private string? _stateBeforeRestore;

        // The sketch as it stood when he cancelled the delete-bars question with nothing to
        // put back; not asked again until the sketch changes.
        private string? _declinedSketchState;

        // The bars deleted sections took away, by section id, kept so that Ctrl+Z bringing a
        // section back brings its own bars back, everything in them (D544 first amendment).
        // Kept as long as the Sketch's history: until another composition is bound.
        private readonly Dictionary<string, List<Measure>> _barsTakenAway = new();

        // For each leaf given the bars of the leaf it divided, that leaf's id (an empty id: the
        // undivided composition), so that going back over the division gives the bars back
        // (found 2026-12-18 at his check of D592 first amendment: Ctrl+Z of "Place a ... section
        // inside" took the section's six bars of music away and left it one empty bar).
        // Kept as long as the Sketch's history.
        private readonly Dictionary<string, string> _barsPassedFrom = new();

        // True while a restore takes the sketch back to an earlier state: the Sketch's Ctrl+Z,
        // its Cancel (and Ctrl+Shift+Z of a Cancel). Only then do bars passed down go back.
        private bool _restoreGoesBack;

        /// <summary>A test's stand-in for the lost-ties message box, given its text; null shows it.</summary>
        internal Action<string>? LostTiesReportSink { get; set; }

        /// <summary>A test's stand-in for the delete-bars question, given its text: true =
        /// Delete them, false = Cancel. Null here asks him.</summary>
        internal Func<string, bool>? DeleteBarsAskOverride { get; set; }

        /// <summary>
        /// D544 (his words 2026-11-22: "The sections that are the leaves of our sketch tree must
        /// all and each contain a minimum of one measure"; 2026-11-23: "one bar across all
        /// channels"): puts the score's bars in step with the sketch's leaves after every change
        /// to the sketch (<see cref="Services.Editing.SketchLeafBars"/>) — a new leaf gets an
        /// empty bar, a divided leaf's bars go to its first new leaf, a moved leaf's bars move
        /// with it, a deleted leaf's bars go. When bars that would go hold notes, a caution box
        /// asks first (his words 2026-11-23: "a leaf can never be brought below one bar without
        /// deleting its parent section in the process, which action must have a caution guard
        /// message box"); Cancel puts the sketch back as it stood and returns false. Nothing is
        /// done mid-gesture: a carried section is out of the form until it is dropped.
        /// Then the section starts follow (D551, <see cref="RefreshSectionStarts"/>).
        /// </summary>
        private bool KeepBarsInStepWithSketch()
        {
            if (_customForm == null || _composition == null || _keepingBarsInStep) return true;
            if (SketchGestureInProgress()) return true;

            _scoreRedrawnInStep = false;
            bool kept = KeepLeafBarsInStep();
            if (!kept) return false;
            // D599 first amendment: a style this change to the sketch gave a section or a voice
            // stands in the score at once, before the styles are read back from it.
            if (WriteStylesToScore() && !_scoreRedrawnInStep && !_bindingComposition) RedrawScore();
            RefreshSectionStarts(_scoreRedrawnInStep);
            return true;
        }

        // True when putting the bars in step had the piano roll drawn again.
        private bool _scoreRedrawnInStep;

        /// <summary>The piano roll drawn again, or held until the change under way is whole.</summary>
        private void RedrawScore()
        {
            _scoreRedrawnInStep = true;
            if (_holdScoreRedraw) _scoreRedrawHeld = true;
            else ScoreWritten?.Invoke(this, EventArgs.Empty);
        }

        // What the Sketch last said of every section's staves (D599 first amendment): what an edit
        // changed since is written into the score.
        private Services.Editing.SketchStyleMirror.SketchStylesStood? _stylesStood;

        /// <summary>Writes into the score the styles the Sketch now gives otherwise than it last did;
        /// true when the score changed.</summary>
        private bool WriteStylesToScore()
        {
            if (_composition is null || _customForm is null) return false;
            int written = 0;
            try { written = Services.Editing.SketchStyleMirror.ToScore(_composition, _stylesStood); }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("Sketch", "Writing the styles into the score failed: " + ex.Message);
            }
            _stylesStood = Services.Editing.SketchStyleMirror.Take(_composition);
            if (written > 0) TraceLogger.LogInspectorEvent("Sketch", "Styles in the score: " + Services.Editing.ScoreStyles.Standing(_composition));
            return written > 0;
        }

        // D592 first amendment, found at his check 2026-12-18: while a change that both adds bars
        // and sets a key is under way, the piano roll's redraw (which has the Sketch read its keys
        // back from the score) waits until the key is in the score; otherwise a new section read
        // its empty new bar, found the key before it in force there, and lost its own key.
        private bool _holdScoreRedraw;
        private bool _scoreRedrawHeld;

        /// <summary>
        /// Runs <paramref name="change"/> with the score's redraw held, then writes the Sketch's keys
        /// into the score, then redraws once: so the keys are read back from a score that holds them.
        /// </summary>
        private void WithScoreRedrawAfterKeys(Action change)
        {
            bool outer = !_holdScoreRedraw;
            _holdScoreRedraw = true;
            try { change(); }
            finally { if (outer) _holdScoreRedraw = false; }
            if (!outer) return;
            bool held = _scoreRedrawHeld;
            _scoreRedrawHeld = false;
            if (!MirrorKeysToScore() && held) ScoreWritten?.Invoke(this, EventArgs.Empty);
        }

        // True while SetComposition binds a composition (D551: no word to the piano roll then).
        private bool _bindingComposition;

        /// <summary>Raised when the section starts changed (D551) with no bar moved, only a name
        /// or a member's place in the sketch: the piano roll's marker lane reads them again.</summary>
        public event EventHandler? SectionStartsChanged;

        /// <summary>
        /// D551 (his order 2026-11-26): puts the score's section starts — the context markers in
        /// the root channel where each section or subsection of the sketch begins — in step with
        /// the sketch and its bars. When one moved, the piano roll is drawn again (its blue bar
        /// lines move), unless putting the bars in step has just done it; when only a name or a
        /// path changed, its marker lane reads them again. Silent while a composition is being
        /// bound: the piano roll puts them in step itself when it draws the piece.
        /// </summary>
        private void RefreshSectionStarts(bool scoreRedrawn)
        {
            if (_composition == null) return;
            try
            {
                var before = Services.Editing.SectionStartMarkers.Times(_composition);
                if (!Services.Editing.SectionStartMarkers.Refresh(_composition)) return;
                var after = Services.Editing.SectionStartMarkers.Times(_composition);
                TraceLogger.LogInspectorEvent("Sketch", $"Section starts put in step: {after.Count}.");
                if (_bindingComposition || scoreRedrawn) return;
                if (!before.SequenceEqual(after)) ScoreWritten?.Invoke(this, EventArgs.Empty);
                else SectionStartsChanged?.Invoke(this, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("Sketch", $"Section starts not put in step: {ex.Message}");
            }
        }

        /// <summary>The leaves' bars put in step (D544); the body of <see cref="KeepBarsInStepWithSketch"/>.</summary>
        private bool KeepLeafBarsInStep()
        {
            _keepingBarsInStep = true;
            try
            {
                Models.Sketch.SketchLeaves.MakeIdsUnique(_customForm);
                var plan = Services.Editing.SketchLeafBars.Plan(_composition, _customForm, _barsTakenAway,
                    _restoringSketchState && _restoreGoesBack ? _barsPassedFrom : null);
                if (!plan.ChangesAnything) return true;

                if (plan.GoneHoldNotes)
                {
                    // Declined already for this very sketch: not asked again at every redraw.
                    string current = Services.Editing.SketchFormSnapshot.Capture(
                        _customForm, _composition.ChannelResources, _composition.SketchPalette, _composition);
                    if (string.Equals(current, _declinedSketchState, StringComparison.Ordinal)) return true;

                    string? back = _restoringSketchState ? _stateBeforeRestore : _sketchStateLastKnown;
                    string text = DeleteBarsQuestion(plan, back);
                    bool delete = DeleteBarsAskOverride != null
                        ? DeleteBarsAskOverride(text)
                        : AskDeleteBars(text, Window.GetWindow(this));
                    if (!delete)
                    {
                        if (back == null || string.Equals(back, current, StringComparison.Ordinal))
                        {
                            // Nothing to put back: the bars are left as they are, notes and all,
                            // and the question waits for the next change to the sketch.
                            _declinedSketchState = current;
                            TraceLogger.LogInspectorEvent("Sketch",
                                "Bars holding notes were not taken away (cancelled); the sketch had no earlier state to go back to.");
                            return true;
                        }
                        TraceLogger.LogInspectorEvent("Sketch",
                            "Deleting bars holding notes cancelled: the sketch is put back as it stood.");
                        RestoreSketchState(back);
                        return false;
                    }
                }

                var result = Services.Editing.SketchLeafBars.Apply(_composition, _customForm, plan, _barsTakenAway, _barsPassedFrom);
                TraceLogger.LogInspectorEvent("Sketch", "The leaves' bars: " + result.Summary);
                // D487 fifth amendment: a new section's empty bar takes the time signature and tempo
                // in force there in the Sketch, before they are read back from the score.
                if (result.NewLeaves is { Count: > 0 } newLeaves)
                    Services.Editing.SketchTimeTempoMirror.WriteNewLeaves(_composition, newLeaves, MeterLibrary());
                // D589 fourth amendment: a section added or moved keeps the key the Sketch says it
                // stands in, whatever section now comes before it; written before the keys are read back.
                if (!_bindingComposition) Services.Editing.SketchKeyMirror.KeepKeysAfterBarsMoved(_composition);
                WriteStylesToScore();
                // The piano roll is drawn again only when bars came, went or moved; a bar only
                // given its leaf's name looks the same.
                if (result.Added > 0 || result.Removed > 0 || result.Reordered || result.Restored > 0)
                {
                    // D551: the roll drawn again puts the section starts in step as it draws.
                    RedrawScore();
                }
                // D544 first amendment, his words: "send up a message box that warns that any
                // such ties will have been lost in the process when it is restored." After the
                // redraw, so the section is seen back as the box is read.
                if (result.LostTies)
                {
                    string text = LostTiesText(result);
                    TraceLogger.LogInspectorEvent("Sketch", "Ties not brought back: " + text.Replace('\n', ' '));
                    Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, new Action(() =>
                    {
                        if (LostTiesReportSink != null) { LostTiesReportSink(text); return; }
                        try
                        {
                            MessageBoxLite.Show(text, "Ties not brought back", Window.GetWindow(this),
                                mode: MessageBoxLiteMode.InvalidOperation);
                        }
                        catch { }
                    }));
                }
                return true;
            }
            finally
            {
                _keepingBarsInStep = false;
            }
        }

        /// <summary>
        /// The caution box's text: which sections are going, which bars go with them, and which
        /// of those hold notes. The sections are named from the sketch as it stood before the
        /// change (<paramref name="before"/>), since they are no longer in it.
        /// </summary>
        private string DeleteBarsQuestion(Services.Editing.SketchLeafBarsPlan plan, string? before)
        {
            var earlier = Services.Editing.SketchFormSnapshot.ReadForm(before);
            var names = plan.GoneLeafIds
                .Select(id => earlier == null ? null : Models.Sketch.SketchLeaves.FindById(earlier, id))
                .Select(m => m == null ? "a section no longer in the sketch" : Models.Sketch.SketchLeaves.NameOf(m))
                .Distinct()
                .ToList();
            string who = names.Count == 1
                ? names[0]
                : string.Join(", ", names.Take(names.Count - 1)) + " and " + names[^1];
            var all = plan.Gone.Select(b => b.MeasureNumber).ToList();
            string bars = Services.Editing.SketchLeafBars.BarWords(all);
            string notes = Services.Editing.SketchLeafBars.BarWords(plan.GoneBarNumbersWithNotes);
            bool one = plan.GoneBarNumbersWithNotes.Count == 1;
            return $"This change to the sketch deletes {who}, and with {(names.Count == 1 ? "it" : "them")} " +
                   $"{bars} of the score.\n\n" +
                   $"There are notes in {notes}. {(one ? "It goes" : "They go")} with the {(all.Count == 1 ? "bar" : "bars")}.\n\n" +
                   "Ctrl+Z in the Sketch brings the section back with its bars and their notes; a tie into it from the " +
                   "bar before, or out of it into the bar after, is not brought back.\n\n" +
                   "Delete them, or Cancel to put the sketch back as it was?";
        }

        /// <summary>
        /// The lost-ties message (D544 first amendment): which sections came back with their bars,
        /// and each tie over their outer bar lines that was undone when they were deleted and is
        /// not brought back, by the bar numbers as they now stand.
        /// </summary>
        private static string LostTiesText(Services.Editing.SketchLeafBarsResult result)
        {
            var names = (result.RestoredLeaves ?? Array.Empty<FormTimelineMember>())
                .Select(Models.Sketch.SketchLeaves.NameOf).Distinct().ToList();
            bool one = names.Count == 1;
            string who = names.Count == 0 ? "The section"
                : one ? names[0]
                : string.Join(", ", names.Take(names.Count - 1)) + " and " + names[^1];
            var ties = new List<string>();
            foreach (int n in result.TiesLostInto ?? Array.Empty<int>()) ties.Add($"• a tie into bar {n} from the bar before it");
            foreach (int n in result.TiesLostOutOf ?? Array.Empty<int>()) ties.Add($"• a tie from bar {n} into the bar after it");
            return $"{who} {(one ? "is" : "are")} back, with {(one ? "its" : "their")} bars and everything in them.\n\n" +
                   $"When {(one ? "it was" : "they were")} deleted, {(ties.Count == 1 ? "this tie was" : "these ties were")} " +
                   $"undone, and {(ties.Count == 1 ? "it is" : "they are")} not brought back:\n" +
                   string.Join("\n", ties);
        }

        /// <summary>The caution box (D544): true only when he presses Delete them.</summary>
        private static bool AskDeleteBars(string text, Window? owner)
        {
            try
            {
                return MessageBoxLite.ShowConfirmOverride(text, "Delete bars holding notes", owner,
                    overrideButtonText: "Delete them", cancelButtonText: "Cancel",
                    mode: MessageBoxLiteMode.DeletionWarning);
            }
            catch
            {
                return false;
            }
        }

        // ── Undo / redo (D199) ─────────────────────────────────────────────────

        /// <summary>
        /// The sketch surface's own edit history: Ctrl+Z takes an edit back,
        /// Ctrl+Shift+Z re-applies it (his order of 2026-08-19, D199 — he ruled
        /// Ctrl+Shift+Z for redo in place of the piano roll's Ctrl+Y).
        /// <para>
        /// Recording is by WHOLE-STATE SNAPSHOT, the shape ISS-147 settled for
        /// the piano roll: the form and the channel pool are serialized before
        /// and after an edit and an entry puts one of the two texts back, so no
        /// gesture needs a hand-written inverse. The history is this surface's OWN manager —
        /// the piano roll's application-wide stack is untouched, so Ctrl+Z here
        /// can never take back a note edit made there.
        /// </para>
        /// </summary>
        private readonly Services.UndoRedoManager _sketchHistory = new();

        // The form as it stood at the last recorded moment, serialized. An edit
        // is DETECTED by comparing against this, so nothing that merely redraws
        // — a scroll, a zoom, an opened container — ever records anything.
        private string? _sketchStateLastKnown;

        // The state an in-progress burst of edits started from. A continuous
        // gesture — a slider drag, a run of weight-wheel ticks, typing a label —
        // reaches the model as many small changes; they are held open here and
        // pushed as ONE entry when the burst settles or the next press begins,
        // so one gesture costs one Ctrl+Z rather than one per step.
        private string? _sketchStatePendingBefore;
        private System.Windows.Threading.DispatcherTimer? _sketchEditSettleTimer;

        /// <summary>How long after the last change a burst is closed.</summary>
        private const double SketchEditSettleSeconds = 0.6;

        // True while an undo or redo is putting a snapshot back, so the
        // restore's own rebuild is not recorded as a fresh edit.
        private bool _restoringSketchState;

        /// <summary>
        /// Called wherever the recorded state may just have changed — the top
        /// of every timeline rebuild, the attribute gestures that repaint
        /// without rebuilding, and the channel drawer's gestures (D199 first
        /// amendment: the channel pool is captured beside the form, so channel
        /// work records like any other edit). Compares against the last
        /// recorded state and holds any difference in the open burst.
        /// </summary>
        private void RecordSketchEditIfChanged()
        {
            if (_restoringSketchState) return;
            if (_customForm == null || _composition == null) { _sketchStateLastKnown = null; return; }

            string now = Services.Editing.SketchFormSnapshot.Capture(
                _customForm, _composition.ChannelResources, _composition.SketchPalette, _composition);
            if (string.Equals(now, _sketchStateLastKnown, StringComparison.Ordinal)) return;

            _sketchStatePendingBefore ??= _sketchStateLastKnown;
            _sketchStateLastKnown = now;
            // The composition now holds something unsaved: closing warns before losing it.
            _composition.NoteSketchChanged();

            if (_sketchEditSettleTimer == null)
            {
                _sketchEditSettleTimer = new System.Windows.Threading.DispatcherTimer
                {
                    Interval = System.TimeSpan.FromSeconds(SketchEditSettleSeconds),
                };
                _sketchEditSettleTimer.Tick += (_, _) => CommitPendingSketchEdit();
            }
            _sketchEditSettleTimer.Stop();
            _sketchEditSettleTimer.Start();
        }

        /// <summary>
        /// Closes the open burst: one history entry from the state the burst
        /// started at to the state it settled at. Runs when the burst settles,
        /// when the next press begins a new gesture, and before an undo or a
        /// redo acts — so the entry's boundary is the gesture, not the step.
        /// </summary>
        private void CommitPendingSketchEdit()
        {
            _sketchEditSettleTimer?.Stop();
            var before = _sketchStatePendingBefore;
            var after = _sketchStateLastKnown;
            _sketchStatePendingBefore = null;
            if (before == null || after == null ||
                string.Equals(before, after, StringComparison.Ordinal)) return;

            _sketchHistory.Push("Sketch edit",
                undo: () => RestoreSketchState(before, goingBack: true, otherSide: after),
                redo: () => RestoreSketchState(after, otherSide: before));
        }

        /// <summary>True while a pointer gesture holds the surface mid-change.</summary>
        private bool SketchGestureInProgress() =>
            _containerOpening || _carriedSection != null;

        private void UndoSketchEdit()
        {
            CommitPendingSketchEdit();
            if (SketchGestureInProgress())
            {
                TraceLogger.LogInspectorEvent("Sketch",
                    "Undo asked for mid-gesture — finish or release the gesture first.");
                return;
            }
            if (!_sketchHistory.CanUndo)
            {
                TraceLogger.LogInspectorEvent("Sketch", "Nothing to undo on the sketch.");
                return;
            }
            _sketchHistory.Undo();
            TraceLogger.LogInspectorEvent("Sketch", "Sketch edit undone (Ctrl+Z).");
        }

        private void RedoSketchEdit()
        {
            CommitPendingSketchEdit();
            if (SketchGestureInProgress())
            {
                TraceLogger.LogInspectorEvent("Sketch",
                    "Redo asked for mid-gesture — finish or release the gesture first.");
                return;
            }
            if (!_sketchHistory.CanRedo)
            {
                TraceLogger.LogInspectorEvent("Sketch", "Nothing to redo on the sketch.");
                return;
            }
            _sketchHistory.Redo();
            TraceLogger.LogInspectorEvent("Sketch", "Sketch edit redone (Ctrl+Shift+Z).");
        }

        // ── The Sketch's OK and Cancel (D558) ──────────────────────────────────

        /// <summary>
        /// The sketch as it stood at the last OK, or when the piece was put in the Sketch
        /// (D558): what the Cancel at the bottom of the window puts back. Serialized as the
        /// undo history records it (form, channel pool and palette).
        /// </summary>
        private string? _sketchStateAccepted;

        /// <summary>When the last OK was pressed; null while the starting point is the
        /// piece's opening.</summary>
        private DateTime? _sketchAcceptedAt;

        /// <summary>Test seam: answers Cancel's question (its text given) in place of the box.</summary>
        internal Func<string, bool>? SketchCancelAskOverride { get; set; }

        /// <summary>Makes the sketch as it now stands the point Cancel goes back to.</summary>
        private void MarkSketchAccepted(bool atOpening)
        {
            _sketchStateAccepted = _customForm == null || _composition == null
                ? null
                : Services.Editing.SketchFormSnapshot.Capture(
                    _customForm, _composition.ChannelResources, _composition.SketchPalette, _composition);
            _sketchAcceptedAt = atOpening ? null : DateTime.Now;
        }

        /// <summary>
        /// The Sketch's OK (D558, his words 2026-11-30: the OK and Cancel lane "applies to
        /// the sketch window as a whole"): keeps everything done in the Sketch and makes this
        /// the point Cancel goes back to. A voice entry standing open is kept as Set Values /
        /// Keep Edits would keep it; if its check fails (no name, the lowest pitch above the
        /// highest) the entry says so and nothing else is done. OK does not save the piece.
        /// </summary>
        private void SketchOkButton_Click(object sender, RoutedEventArgs e)
        {
            if (_customForm == null || _composition == null) return;
            if (SigTempoBox.IsKeyboardFocusWithin) CommitSignatureTempo();
            if (_channelInitResource != null)
            {
                ChannelInitPanel.Accept();
                if (_channelInitResource != null) return;   // the entry's check failed and said why
            }
            CommitPendingSketchEdit();
            MarkSketchAccepted(atOpening: false);
            TraceLogger.LogInspectorEvent("Sketch",
                "OK: the sketch as it stands is kept; Cancel now goes back to this point.");
        }

        /// <summary>
        /// The Sketch's Cancel (D558): asks, naming the moment, then puts the whole sketch
        /// back as it stood at the last OK, or when the piece was opened — as one sketch
        /// edit, so Ctrl+Z brings back everything it took away. With nothing changed since
        /// then it asks nothing and only closes a voice entry standing open. What it covers
        /// is what the Sketch's undo covers: a staff already made in the score stays there
        /// (ISS-155, as with Ctrl+Z).
        /// </summary>
        private void SketchCancelButton_Click(object sender, RoutedEventArgs e)
        {
            if (_customForm == null || _composition == null) return;
            if (SigTempoBox.IsKeyboardFocusWithin) CommitSignatureTempo();
            CommitPendingSketchEdit();
            if (SketchGestureInProgress()) return;

            string now = Services.Editing.SketchFormSnapshot.Capture(
                _customForm, _composition.ChannelResources, _composition.SketchPalette, _composition);
            string? accepted = _sketchStateAccepted;
            if (accepted == null || string.Equals(now, accepted, StringComparison.Ordinal))
            {
                if (_channelInitResource != null) RestChannelInitPanel();
                TraceLogger.LogInspectorEvent("Sketch", "Cancel: nothing has changed in the Sketch since " +
                    (_sketchAcceptedAt is null ? "the piece was opened." : "the last OK."));
                return;
            }

            string when = _sketchAcceptedAt is { } at
                ? $"at the last OK ({at:HH:mm})"
                : "when the piece was opened";
            string text = $"Put the sketch back as it stood {when}?\n\n" +
                          "Everything done in the Sketch since then is taken back: divisions and sections, " +
                          "attributes, staves, and style, time, key and tempo. A staff already made in the score " +
                          "stays in the score.\n\n" +
                          "Ctrl+Z in the Sketch brings it all back.";
            bool putBack = SketchCancelAskOverride?.Invoke(text) ?? AskPutSketchBack(text, Window.GetWindow(this));
            if (!putBack) return;

            _sketchHistory.Push("Sketch put back by Cancel",
                undo: () => RestoreSketchState(now, otherSide: accepted),
                redo: () => RestoreSketchState(accepted, goingBack: true, otherSide: now));
            RestoreSketchState(accepted, goingBack: true, otherSide: now);
            TraceLogger.LogInspectorEvent("Sketch", $"Cancel: the sketch put back as it stood {when}.");
        }

        /// <summary>Cancel's question (D558): true only when he presses Put it back.</summary>
        private static bool AskPutSketchBack(string text, Window? owner)
        {
            try
            {
                return MessageBoxLite.ShowConfirmOverride(text, "Cancel the Sketch's changes", owner,
                    overrideButtonText: "Put it back", cancelButtonText: "Keep it",
                    mode: MessageBoxLiteMode.DeletionWarning);
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Puts one recorded state back. The form and pool OBJECTS are kept —
        /// they are the composition's own SketchForm and ChannelResources
        /// (rulings A19, D165) — and their contents are replaced whole, so
        /// every reference into the old members and resources is stale: the
        /// selection is dropped (the piano roll's undo reads the same way,
        /// ISS-147), both channel drawers close rather than aim at replaced
        /// objects, and the place the strip was standing is reopened by
        /// POSITION among the restored members, as far as it still exists.
        /// <para>
        /// One thing does NOT come back: a surface channel already
        /// materialized in the score from an undone definition stays there,
        /// because no channel-removal machinery exists in the model (ISS-155's
        /// create-only limitation, stated in D199's first amendment).
        /// </para>
        /// </summary>
        private void RestoreSketchState(string snapshot, bool goingBack = false, string? otherSide = null) =>
            // D589 second amendment: the score holds the restored keys too, an undone or redone key
            // edit of the Sketch written into the score as the edit itself was; and the bars a
            // restore brings back or takes away are redrawn only once those keys stand in them. The
            // same for the time signatures and tempos (D487 fifth amendment), and the styles, by
            // which the score's notes are spelled and dragged (D599).
            WithScoreRedrawAfterKeys(() =>
            {
                RestoreSketchStateCore(snapshot, goingBack, otherSide);
                StandScoreAsSketch(goingBack);
            });

        /// <param name="goingBack">True when the state put back is an earlier one (Ctrl+Z, Cancel):
        /// a section whose members go then gets back the bars it passed to its first one.</param>
        /// <param name="otherSide">The state at the other side of the edit undone or redone: a time
        /// signature, tempo or style the same in both was not touched by it, and stays as it now is.</param>
        private void RestoreSketchStateCore(string snapshot, bool goingBack, string? otherSide)
        {
            if (_customForm == null || _composition == null) return;
            var justBefore = otherSide == null ? null : Services.Editing.SketchFormSnapshot.ReadForm(_sketchStateLastKnown);

            // What a Cancel at the delete-bars question puts back (D544): the sketch as it
            // stood before this undo or redo.
            _stateBeforeRestore = _sketchStateLastKnown;

            // Where the strip is standing, as positions, before the members
            // those positions point into are replaced.
            var indexPath = new List<int>();
            FormTimelineMember? holder = null;
            foreach (var container in _openPath)
            {
                int at = holder == null
                    ? _customForm.Members.IndexOf(container)
                    : (container is FormSection inner
                        ? ChildrenOf(holder)?.IndexOf(inner) ?? -1
                        : -1);
                if (at < 0) break;
                indexPath.Add(at);
                holder = container;
            }

            _restoringSketchState = true;
            _restoreGoesBack = goingBack;
            try
            {
                if (!Services.Editing.SketchFormSnapshot.RestoreInto(
                        _customForm, _composition.ChannelResources, snapshot, _composition.SketchPalette))
                {
                    TraceLogger.LogInspectorEvent("Sketch",
                        "A recorded sketch state could not be read back — the sketch was left as it stands.");
                    return;
                }
                Services.Editing.SketchFormSnapshot.KeepUntouchedTimesTemposAndStyles(
                    _customForm, Services.Editing.SketchFormSnapshot.ReadForm(otherSide), justBefore);
                Services.Editing.SketchFormSnapshot.RestoreModes(_composition, snapshot, otherSide);
                // The row of palette buttons shows the restored palette (D199 fourth
                // amendment): every attribute object in it has just been replaced.
                LoadLocalPalette();
                _sketchStateLastKnown = Services.Editing.SketchFormSnapshot.Capture(
                    _customForm, _composition.ChannelResources, _composition.SketchPalette, _composition);
                _composition.NoteSketchChanged();   // an undone or redone sketch edit is unsaved too

                // The channel drawer and its initialization, if open, aim at
                // a member and a resource that have just been replaced; the
                // drawer closes and the entry rests rather than acting on a
                // stale aim. Both are aimed afresh at the next rebuild (D484 third
                // amendment: the bars stay on screen).
                _channelAim = null;
                _channelTargetIds = null;
                RestChannelInitPanel();
                CloseSignatureDrawer();

                // The same place among the restored members, as far as it still
                // exists — a restored structure may no longer hold the level
                // that was open, and the walk stops where it ends.
                var containers = new List<FormTimelineMember>();
                IReadOnlyList<FormTimelineMember> level = _customForm.Members;
                foreach (int at in indexPath)
                {
                    if (at >= level.Count) break;
                    var container = level[at];
                    if (ChildrenOf(container) is not { } children) break;
                    containers.Add(container);
                    level = children;
                }

                _navigatorTreeRoot?.ForceNextRebuild();
                StandAtLevel(containers, select: null);

                // The score follows the restored state: definitions newly back
                // materialize, and every materialized channel takes its
                // resource's restored values. What stays is a channel whose
                // definition was undone — removal machinery does not exist
                // (ISS-155).
                _composition.SyncSurfaceChannelsToInstantiations();
                _composition.RefreshMaterializedChannelsFromResources();
            }
            finally
            {
                _restoringSketchState = false;
                _restoreGoesBack = false;
            }
        }

        /// <summary>
        /// The closing movement (his order of 2026-07-28: "it doesn't contract
        /// back to where it was but just jumps there. We want to avoid
        /// jumping"). The rebuilt strip already stands as it did before the
        /// container was opened, so the container's block is put back where it
        /// filled the strip and then travels IN to its own place — both edges
        /// together, over the same time the widening took, eased at both ends.
        /// The rest of that level fades up as it comes in, the reverse of the
        /// fade-out the widening runs.
        /// </summary>
        private void CloseContainerContracting(FormTimelineMember container)
        {
            var block = TimelineCanvas.Children.OfType<Border>()
                .FirstOrDefault(b => ReferenceEquals(b.Tag, container));
            if (block == null || double.IsNaN(block.Width)) return;

            double scale = System.Math.Max(0.01, _visualScale);
            double homeLeft = Canvas.GetLeft(block);
            double homeRight = homeLeft + block.Width;

            // Where it stood a moment ago: filling the strip.
            double filledLeft = TimelineScroll.HorizontalOffset / scale + BlockPadding;
            double filledWidth = TimelineScroll.ViewportWidth / scale - BlockPadding * 2;
            if (filledWidth <= block.Width + 0.5) return;   // it filled the strip already

            var duration = ContainerMoveDuration(
                filledLeft, filledLeft + filledWidth, homeLeft, homeRight, scale);

            // Nothing on the strip takes a click until it has come to rest.
            TimelineCanvas.IsHitTestVisible = false;

            foreach (var other in TimelineCanvas.Children.OfType<UIElement>())
            {
                if (ReferenceEquals(other, block)) continue;
                other.BeginAnimation(UIElement.OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation
                {
                    From = 0.0,
                    To = 1.0,
                    Duration = duration,
                    FillBehavior = System.Windows.Media.Animation.FillBehavior.Stop,
                });
            }

            var narrow = EasedMove(filledWidth, block.Width, duration);
            narrow.Completed += (_, _) =>
            {
                block.BeginAnimation(FrameworkElement.WidthProperty, null);
                block.BeginAnimation(Canvas.LeftProperty, null);
                Panel.SetZIndex(block, 0);
                TimelineCanvas.IsHitTestVisible = true;
            };

            Panel.SetZIndex(block, 1);
            block.BeginAnimation(Canvas.LeftProperty, EasedMove(filledLeft, homeLeft, duration));
            block.BeginAnimation(FrameworkElement.WidthProperty, narrow);
        }


        /// <summary>
        /// Double-click on empty strip background closes the opened container,
        /// going up one level (clicks on blocks, lanes, and name rows are
        /// handled before they reach the strip border and never land here).
        /// </summary>
        private void TimelineBackground_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount != 2) return;
            if (OpenedContainer != null) CloseOpenedContainer();
            else if (!_atComposition) CloseToComposition();
            else return;
            e.Handled = true;
        }

        // ── Contiguous selection set + the grouping menu (Custom Build) ────────

        /// <summary>
        /// Extends the selection set to the contiguous run of sections from
        /// the anchor (the last plain-clicked section; the shift-clicked one
        /// itself when there is no anchor) through the shift-clicked section,
        /// in level order. A division inside the span interrupts it — a
        /// selected set holds sections only, so grouping can never nest
        /// divisions. Returns false when the span is interrupted.
        /// </summary>
        private bool TryExtendSelectionSet(FormSection target)
        {
            var level = CurrentLevel;
            FormSection? anchor =
                _selectionAnchor != null && LevelIndexOf(_selectionAnchor) >= 0 ? _selectionAnchor : null;

            if (anchor == null)
            {
                _selectionAnchor = target;
                _selectedSet.Clear();
                _selectedSet.Add(target);
                _selected = target;
                return true;
            }

            int a = LevelIndexOf(anchor);
            int b = LevelIndexOf(target);
            if (b < 0) return false;
            int lo = System.Math.Min(a, b), hi = System.Math.Max(a, b);

            for (int i = lo; i <= hi; i++)
            {
                if (level[i] is not FormSection)
                {
                    TraceLogger.LogInspectorEvent("Sketch",
                        "Selection must be a contiguous set of sections — a division sits inside the shift-clicked span.");
                    return false;
                }
            }

            _selectedSet.Clear();
            for (int i = lo; i <= hi; i++) _selectedSet.Add((FormSection)level[i]);
            _selected = anchor;
            return true;
        }

        /// <summary>
        /// Whether the selected run may leave the opened container by Remove
        /// &amp; place (his D68 amendment ruling of 2026-07-31: the top-level
        /// exclusivity of sections and divisions governs this path too).
        /// Sections leaving a DIVISION land at the top level beside it, so the
        /// move is allowed only when it takes ALL of the division's sections —
        /// the emptied division dissolves as they land — and no other division
        /// stands at the top level. Sections leaving a SECTION land among
        /// sections, which the exclusivity never touches.
        /// </summary>
        private bool RemovalLeavesNoMixedTopLevel()
        {
            if (OpenedContainer is not FormDivision division) return true;
            bool movesAll = _selectedSet.Count == division.Sections.Count;
            bool anotherDivision = _customForm != null &&
                _customForm.Members.Any(m => m is FormDivision && !ReferenceEquals(m, division));
            return movesAll && !anotherDivision;
        }

        /// <summary>
        /// The grouping menu, opened by the shift-click that completes a
        /// contiguous selection (Inventio mode). The inapplicable items are
        /// shown disabled so the menu shape stays stable: Place in division
        /// works on loose sections at the top level; Place in section works
        /// wherever the selection stands, since sections nest (B5 amendment,
        /// 2026-07-29); the two Remove &amp; place items work inside an opened
        /// container, within what the top-level exclusivity allows; Delete
        /// works everywhere.
        /// </summary>
        private void OpenGroupingMenu()
        {
            int count = _selectedSet.Count;
            if (count == 0) return;
            var container = OpenedContainer;
            bool insideContainer = container != null;
            // Wrapping the selection in a new section pushes the whole of what
            // is selected — subsections included — one level deeper.
            bool roomToNest =
                CurrentLevelDepth + DeepestSelectedSubtree() <= FormSection.MaxNestingDepth;

            var menu = new ContextMenu();
            menu.Items.Add(new MenuItem
            {
                Header = $"{count} section{(count == 1 ? "" : "s")} selected",
                IsEnabled = false,
            });

            var place = new MenuItem
            {
                Header = "Place in division",
                IsEnabled = !insideContainer,
                ToolTip = "Puts the selected sections into a new division here.",
            };
            place.Click += (_, _) => PlaceSelectionInDivision();
            menu.Items.Add(place);

            var placeInSection = new MenuItem
            {
                Header = "Place in section",
                IsEnabled = roomToNest,
                ToolTip = roomToNest
                    ? "Creates a new section here holding the selected sections as its subsections. " +
                      "It takes their combined weight, so nothing on the timeline changes width; " +
                      "their own weights become shares inside it. Rename it in the properties panel (Apply)."
                    : $"Sections nest {FormSection.MaxNestingDepth} levels deep, and the timeline " +
                      $"already stands at level {CurrentLevelDepth}.",
            };
            placeInSection.Click += (_, _) => PlaceSelectionInSection();
            menu.Items.Add(placeInSection);

            string outward = container == null
                ? "the timeline"
                : $"the {ContainerKindWord(container).ToLowerInvariant()} holding it";
            bool removalAllowed = insideContainer && RemovalLeavesNoMixedTopLevel();
            const string exclusivityRefusal =
                "Sections and divisions are mutually exclusive at the top level: " +
                "sections may leave a division only all together — the emptied division " +
                "is removed as they land — and only while no other division stands on the timeline.";
            var placeRight = new MenuItem
            {
                Header = "Remove & place right",
                IsEnabled = removalAllowed,
                ToolTip = !removalAllowed && insideContainer ? exclusivityRefusal :
                          $"Removes the selected sections from this {(container == null ? "container" : ContainerKindWord(container).ToLowerInvariant())} " +
                          $"and places them immediately to its right, in {outward}.",
            };
            ToolTipService.SetShowOnDisabled(placeRight, true);
            placeRight.Click += (_, _) => RemoveSelectionFromContainer(placeRight: true);
            menu.Items.Add(placeRight);

            var placeLeft = new MenuItem
            {
                Header = "Remove & place left",
                IsEnabled = removalAllowed,
                ToolTip = !removalAllowed && insideContainer ? exclusivityRefusal :
                          $"Removes the selected sections from this {(container == null ? "container" : ContainerKindWord(container).ToLowerInvariant())} " +
                          $"and places them immediately to its left, in {outward}.",
            };
            ToolTipService.SetShowOnDisabled(placeLeft, true);
            placeLeft.Click += (_, _) => RemoveSelectionFromContainer(placeRight: false);
            menu.Items.Add(placeLeft);

            var delete = new MenuItem
            {
                Header = "Delete",
                ToolTip = "Deletes the selected sections outright, each with whatever it holds.",
            };
            delete.Click += (_, _) => DeleteSelectionSet();
            menu.Items.Add(delete);

            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
            menu.IsOpen = true;
        }

        /// <summary>
        /// "Place in division": wraps the selected contiguous run of loose
        /// sections in a NEW division at their position. The division arrives
        /// named "Division"; the properties panel opens on it with the name
        /// box focused and pre-selected, renamed via the Apply button (a bare
        /// Enter never submits).
        /// </summary>
        private void PlaceSelectionInDivision()
        {
            if (_customForm == null || OpenedContainer != null || _selectedSet.Count == 0) return;

            int insertAt = _customForm.Members.IndexOf(_selectedSet[0]);
            if (insertAt < 0) return;

            var division = new FormDivision { Label = "Division" };
            foreach (var section in _selectedSet)
            {
                if (_customForm.Members.Remove(section)) division.Sections.Add(section);
            }
            if (division.Sections.Count == 0) return;
            // It takes the combined claim of what it now holds, so grouping
            // changes nothing on the strip; the sections inside go on meaning
            // what they meant, now as shares within it (D55).
            division.RelativeWeight = System.Math.Clamp(division.WeightFromSections, 0.1, 50.0);
            _customForm.Members.Insert(System.Math.Min(insertAt, _customForm.Members.Count), division);

            TraceLogger.LogInspectorEvent("Sketch",
                $"{division.Sections.Count} section(s) placed in a new division — name it in the properties panel (Apply).");

            _selectedSet.Clear();
            _selectionAnchor = null;
            _selected = division;
            RefreshSketchBody();
            PropsLabelBox.Focus();
            PropsLabelBox.SelectAll();
        }

        /// <summary>
        /// "Place in section": wraps the selected contiguous run of sections in
        /// a NEW section at their position, which then holds them as its
        /// subsections (B5 amendment, 2026-07-29). It works at any level, since
        /// sections nest.
        /// <para>
        /// The new parent takes the COMBINED weight of what it now holds, so
        /// grouping changes nothing on the strip: the run occupied that much
        /// width before and the parent occupies it after. The subsections keep
        /// their own weights, which now read as shares inside the parent — the
        /// weight rule he ruled on (a parent keeps its own claim; its children
        /// divide it).
        /// </para>
        /// </summary>
        private void PlaceSelectionInSection()
        {
            if (_customForm == null || _selectedSet.Count == 0) return;
            if (CurrentLevelDepth + DeepestSelectedSubtree() > FormSection.MaxNestingDepth) return;

            int insertAt = LevelIndexOf(_selectedSet[0]);
            if (insertAt < 0) return;

            var parent = new FormSection { Kind = FormSectionKind.Custom, Label = "Section" };
            foreach (var section in _selectedSet)
            {
                if (LevelRemove(section)) parent.Subsections.Add(section);
            }
            if (parent.Subsections.Count == 0) return;

            parent.RelativeWeight = System.Math.Clamp(
                parent.Subsections.Sum(s => System.Math.Max(0.05, s.RelativeWeight)), 0.1, 50.0);
            LevelInsert(insertAt, parent);

            TraceLogger.LogInspectorEvent("Sketch",
                $"{parent.Subsections.Count} section(s) placed in a new section of weight " +
                $"{parent.RelativeWeight:0.##} — name it in the properties panel (Apply).");

            _selectedSet.Clear();
            _selectionAnchor = null;
            _selected = parent;
            RefreshSketchBody();
            PropsLabelBox.Focus();
            PropsLabelBox.SelectAll();
        }

        /// <summary>
        /// How many levels the deepest of the selected sections carries with
        /// it: 1 for a section holding nothing, more for one that already holds
        /// subsections. Wrapping the selection pushes that whole subtree one
        /// level down, which is what the nesting limit has to be checked
        /// against.
        /// </summary>
        private int DeepestSelectedSubtree() =>
            _selectedSet.Count == 0 ? 1 : _selectedSet.Max(SubtreeDepth);

        private static int SubtreeDepth(FormSection section) =>
            section.Subsections.Count == 0 ? 1 : 1 + section.Subsections.Max(SubtreeDepth);

        // ── Reaching a named level (the level a container's own members sit in) ─

        /// <summary>
        /// Index of a member in the level a container holds — or in the
        /// timeline's top level when the container is null.
        /// </summary>
        private int IndexInLevel(FormTimelineMember? container, FormTimelineMember member)
        {
            var children = ChildrenOf(container);
            if (children != null)
                return member is FormSection section ? children.IndexOf(section) : -1;
            return _customForm?.Members.IndexOf(member) ?? -1;
        }

        private void RemoveFromLevel(FormTimelineMember? container, int index)
        {
            var children = ChildrenOf(container);
            if (children != null)
            {
                if (index >= 0 && index < children.Count) children.RemoveAt(index);
                return;
            }
            if (_customForm != null && index >= 0 && index < _customForm.Members.Count)
                _customForm.Members.RemoveAt(index);
        }

        private void InsertIntoLevel(FormTimelineMember? container, int index, FormSection section)
        {
            var children = ChildrenOf(container);
            if (children != null)
            {
                children.Insert(System.Math.Clamp(index, 0, children.Count), section);
                return;
            }
            if (_customForm == null) return;
            _customForm.Members.Insert(
                System.Math.Clamp(index, 0, _customForm.Members.Count), section);
        }

        /// <summary>
        /// "Remove &amp; place right/left": moves the selected sections out of
        /// the opened container to sit immediately after/before it in the level
        /// that HOLDS it, in order — the whole timeline when a top-level
        /// container is open, the parent section's level when a nested one is.
        /// <para>
        /// A DIVISION emptied by the move is removed (confirmed 2026-07-13): a
        /// division is nothing but its sections. A SECTION emptied of its
        /// subsections STAYS — it is still a section, with its own weight and
        /// its own attributes.
        /// </para>
        /// <para>
        /// The view goes up one level so the landing spot is visible, and is
        /// laid out afresh rather than restored: that level's content is not
        /// what it was when the container was opened.
        /// </para>
        /// </summary>
        private void RemoveSelectionFromContainer(bool placeRight)
        {
            var container = OpenedContainer;
            if (_customForm == null || container == null || _selectedSet.Count == 0) return;

            // The grouping menu grays its item when the top-level exclusivity
            // forbids the move (D68 amendment); this guards the path itself.
            if (!RemovalLeavesNoMixedTopLevel()) return;

            var children = ChildrenOf(container);
            if (children == null) return;

            var holder = _openPath.Count > 1 ? _openPath[^2] : null;
            int containerIndex = IndexInLevel(holder, container);
            if (containerIndex < 0) return;

            var moved = new List<FormSection>();
            foreach (var section in _selectedSet)
            {
                if (children.Remove(section)) moved.Add(section);
            }
            if (moved.Count == 0) return;

            bool dissolved = container is FormDivision && children.Count == 0;
            if (dissolved) RemoveFromLevel(holder, containerIndex);

            int insertAt = placeRight
                ? (dissolved ? containerIndex : containerIndex + 1)
                : containerIndex;
            foreach (var section in moved)
                InsertIntoLevel(holder, insertAt++, section);

            TraceLogger.LogInspectorEvent("Sketch",
                $"{moved.Count} section(s) removed from {ContainerKindWord(container).ToLowerInvariant()} " +
                $"'{ContainerLabel(container)}' and placed {(placeRight ? "right" : "left")} of it" +
                (dissolved ? "; the emptied division was removed." : "."));

            // The level the sections landed in is not what it was when this
            // container was opened, so it is laid out afresh.
            _openPath.RemoveAt(_openPath.Count - 1);
            if (_viewBeforeOpen.Count > 0) _viewBeforeOpen.RemoveAt(_viewBeforeOpen.Count - 1);
            _selectedSet.Clear();
            _selectionAnchor = null;
            _selected = moved[0];
            RefreshSketchBody();
        }

        /// <summary>
        /// "Delete": removes the selected sections outright — from the main
        /// timeline or from the opened division (which stays, even if emptied;
        /// only Remove &amp; place dissolves an empty division).
        /// </summary>
        private void DeleteSelectionSet()
        {
            if (_selectedSet.Count == 0) return;

            int removedCount = 0;
            foreach (var section in _selectedSet)
            {
                if (!LevelRemove(section)) continue;
                removedCount++;
            }
            TraceLogger.LogInspectorEvent("Sketch", $"{removedCount} selected section(s) deleted.");

            _selectedSet.Clear();
            _selectionAnchor = null;
            _selected = null;
            RefreshSketchBody();
        }

        // ── Opening a placed attribute ─────────────────────────────────────────

        /// <summary>
        /// The name a section is referred to by in a message: its label when it
        /// has one, otherwise the display name of its kind.
        /// </summary>
        private static string SectionDisplayName(FormSection section)
        {
            if (section.Label.Length > 0) return section.Label;
            var archetype = FormSectionLibrary.All.FirstOrDefault(a => a.Kind == section.Kind);
            return archetype?.DisplayName ?? section.Kind.ToString();
        }

        /// <summary>
        /// Opens a placed attribute on the attribute definition control — the
        /// surface ruling A18 names for examining the atoms inside an attribute,
        /// which the sketch surface itself does not show (it shows the
        /// attribute's name, the attribute being what is placed).
        /// <para>
        /// The control is loaded with a COPY, so the attribute on the sketch is
        /// unchanged until the submit button hands the edited copy back; the
        /// copy is then written into the placed attribute in place, which keeps
        /// every lane, domain, and bottom-lane position exactly as it was.
        /// Closing the window without submitting changes nothing.
        /// </para>
        /// </summary>
        private void OpenAttributeForExamination(ZyAttribute attribute, string scopeDescription)
        {
            var definer = new Controls.AttributeDefinitionControl
            {
                SubmitCaptionOverride = "Apply the changes",
                // Changing an attribute already placed adds it nowhere (D469).
                ShowsScopeChoice = false,
                Margin = new Thickness(2),
            };
            definer.LoadAttribute(attribute);

            var window = new Dialogs.DialogLiteWindow
            {
                DialogTitle = $"Attribute — {attribute.DisplayName}",
                Title = $"Attribute — {attribute.DisplayName}",
                CornerButtonMode = Dialogs.DialogLiteCornerButtons.Close,
                HelpButtonToolTipText =
                    "The attribute placed on the sketch, opened for examination. The " +
                    "sketch surface shows an attribute by its name; this is where the " +
                    "atoms inside it are read and changed. “Apply the changes” writes " +
                    "what stands here back into the placed attribute; closing the " +
                    "window without it leaves the attribute as it was.",
                SizeToContent = SizeToContent.WidthAndHeight,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = Window.GetWindow(this),
                Content = definer,
            };
            if (Application.Current?.TryFindResource(typeof(Dialogs.DialogLiteWindow)) is Style style)
                window.Style = style;

            definer.AttributeDefined += (_, handover) =>
            {
                attribute.CopyFrom(handover.Attribute);
                TraceLogger.LogInspectorEvent("Sketch",
                    $"Attribute '{attribute.DisplayName}' edited in place " +
                    $"({attribute.Atoms.Count} atom(s)); it applies to {scopeDescription}.");
                RebuildTimeline();
            };
            definer.CloseRequested += (_, _) => window.Close();

            TraceLogger.LogInspectorEvent("Sketch",
                $"Attribute '{attribute.DisplayName}' opened; it applies to {scopeDescription}.");
            window.ShowDialog();
        }

        // ── Selection housekeeping ─────────────────────────────────────────────

        /// <summary>
        /// Clicking outside the timeline deselects (section, attribute, and
        /// lane selections alike). Clicks inside the timeline keep their own
        /// selection behavior, and three surfaces are exempt because they act on
        /// the selection rather than beside it: the properties panel, which is
        /// editing it, the palette control lane, and the drawer under the timeline.
        /// <para>
        /// The drawer's exemption is a fix (his report 2026-12-19: "Trying to set the
        /// Phrygian section tempo sets all tempos to that value"). The drawer is aimed at
        /// the selected block (D484 third amendment), so a press on its bar, or on "Set
        /// here" inside it, unselected the block and turned the drawer to the whole
        /// composition before the control was reached; the tempo typed next was the
        /// composition's.
        /// </para>
        /// <para>
        /// The lane's exemption is a fix, not a refinement. This handler
        /// TUNNELS from the control's root, so it ran before the lane's own
        /// controls saw the click — which meant that selecting an empty
        /// division and then reaching for the palette destroyed the selection
        /// on the way. The palette-mode toggle did it, and so did the very act
        /// of opening the form list, so a form pick could never see a selected
        /// division and D75's fill path was unreachable in the running app.
        /// </para>
        /// </summary>
        private void SketchView_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            // A new press is a new gesture: whatever edit burst was still open
            // is one finished edit now, pushed before this press changes
            // anything — so two quick distinct edits stay two history entries.
            CommitPendingSketchEdit();

            if (_selected == null && _selectedSet.Count == 0) return;
            if (e.OriginalSource is DependencyObject origin &&
                (IsWithin(origin, TimelineBorder) ||
                 IsWithin(origin, PropertiesPanel) ||
                 IsWithin(origin, ChannelBar) ||
                 IsWithin(origin, PaletteControlLane))) return;

            // Say WHAT took the selection away. A cleared selection is invisible
            // until something later depends on it — a form pick that quietly
            // becomes an append is exactly that — so the clearing itself is
            // logged with the element that caused it.
            if (_selected != null)
                TraceLogger.LogInspectorEvent("Sketch",
                    $"Selection cleared by a click outside the timeline, on a " +
                    $"{e.OriginalSource?.GetType().Name ?? "null"}.");

            _selected = null;
            _selectedSet.Clear();
            _selectionAnchor = null;
            RebuildTimeline();
            UpdatePropertiesPanel();
        }

        /// <summary>True when an element stands inside an attribute editor (D444 sixth amendment).</summary>
        private static bool WithinAttributeEditor(DependencyObject? node)
        {
            while (node != null)
            {
                if (node is AttributeDefinitionControl) return true;
                node = ParentOf(node);
            }
            return false;
        }

        private static bool IsWithin(DependencyObject? node, DependencyObject ancestor)
        {
            while (node != null)
            {
                if (ReferenceEquals(node, ancestor)) return true;
                node = ParentOf(node);
            }
            return false;
        }

        /// <summary>
        /// One step toward the root — and OUT OF A DROPPED-OPEN LIST when the
        /// visual tree ends.
        /// <para>
        /// A popup's contents live in a visual tree of their own whose root has
        /// NO visual parent, so a purely visual walk stops dead there and
        /// reports the click as having landed outside everything. That is what
        /// silently cleared the sketch's selection at the exact moment a form
        /// was picked (his report and the Inspector line that proved it,
        /// 2026-08-02: "Selection cleared by a click outside the timeline, on a
        /// TextBlock" — the TextBlock being the form's name in the open list).
        /// The pick then fell through to the append path and was refused,
        /// which from the outside looked like nothing happening at all.
        /// </para>
        /// <para>
        /// The logical parent bridges the gap: an item container's logical
        /// parent is the list that owns it, wherever its popup is drawn. The
        /// visual walk is still tried first, so nothing else about this changes.
        /// </para>
        /// </summary>
        private static DependencyObject? ParentOf(DependencyObject node)
        {
            if (node is Visual or System.Windows.Media.Media3D.Visual3D)
            {
                var visualParent = VisualTreeHelper.GetParent(node);
                if (visualParent != null) return visualParent;
            }
            return LogicalTreeHelper.GetParent(node)
                   ?? (node as FrameworkElement)?.TemplatedParent;
        }

        /// <summary>
        /// D199 fourth amendment: a press in the view gives the view the keyboard when
        /// the keyboard is not already inside it, so Ctrl+Z and Ctrl+Shift+Z reach the
        /// sketch after a click on anything in it. A control that takes the keyboard
        /// itself (a text box, a button) still takes it after this, being inside the view.
        /// <para>
        /// A press on the timeline or the lanes under it while one of the view's text
        /// boxes holds the keyboard also moves the keyboard to the view — after the
        /// press has acted, and only if that same box still holds it — so the box's
        /// number is taken (the Length and Tempo boxes act when they lose the keyboard)
        /// and the next Ctrl+Z is the sketch's, not the box's. The tempo box gives it up to
        /// a press anywhere in the view: "click anywhere else" is how a tempo is entered.
        /// </para>
        /// </summary>
        private void SketchView_PreviewMouseDown_TakeKeyboard(object sender, MouseButtonEventArgs e)
        {
            if (!IsKeyboardFocusWithin)
            {
                Keyboard.Focus(this);
                return;
            }
            if (Keyboard.FocusedElement is not System.Windows.Controls.Primitives.TextBoxBase box) return;
            if (e.OriginalSource is not DependencyObject origin) return;
            if (IsWithin(origin, box)) return;
            if (!ReferenceEquals(box, SigTempoBox)
                && !IsWithin(origin, TimelineBorder) && !IsWithin(origin, AttributeLanesHost)) return;
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, new Action(() =>
            {
                if (ReferenceEquals(Keyboard.FocusedElement, box)) Keyboard.Focus(this);
            }));
        }

        private void SketchView_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            // Ctrl+Z / Ctrl+Shift+Z inside an attribute editor (the Add Asset editor, the
            // Asset Create bar) belong to that editor's own history of the attribute being
            // entered (D444 sixth amendment, palette thread); the sketch's undo is left alone.
            if (e.Key == Key.Z
                && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control
                && e.OriginalSource is DependencyObject zOrigin
                && WithinAttributeEditor(zOrigin))
                return;

            // Never treat Delete as remove-block while the user is typing
            // in a properties text box — and a text box's own Ctrl+Z stays
            // its own text undo, while the box has typing of its own to take
            // back. A box with none (D199 fourth amendment) passes Ctrl+Z to
            // the sketch, and likewise Ctrl+Shift+Z when it has nothing to redo.
            if (e.OriginalSource is TextBox typingBox)
            {
                bool control = (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control;
                bool shift = (Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift;
                if (e.Key != Key.Z || !control) return;
                if (shift ? typingBox.CanRedo : typingBox.CanUndo) return;
            }

            // D484 tenth amendment: while the keyboard is in the Voice / Surface Channel Creation
            // drawer (the channel list, its buttons, its entry's lists), Delete takes out the
            // staff highlighted in the list — or does nothing — and never reaches the block
            // selected on the timeline, which the drawer is usually aimed at. In the time, key
            // and tempo beside the channel controls (D484 fourteenth amendment) it does neither.
            if (e.Key == Key.Delete &&
                (SignatureContent.IsKeyboardFocusWithin ||
                 (e.OriginalSource is DependencyObject keySource && IsWithin(keySource, SignatureContent))))
            {
                e.Handled = true;
                return;
            }
            if (e.Key == Key.Delete && ChannelBar.IsKeyboardFocusWithin)
            {
                RemoveSelectedChannel();
                e.Handled = true;
                return;
            }

            // Over the attribute lanes (D450 first amendment), Delete belongs to the lane:
            // it deletes the anchor pointed at, never the section selected on the strip.
            if (e.Key == Key.Delete &&
                (AttributeLanesHost.IsMouseOver || AttributeLanesHost.IsKeyboardFocusWithin))
                return;

            // Ctrl+Z / Ctrl+Shift+Z: the sketch's undo and redo (D199).
            if (e.Key == Key.Z &&
                (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
            {
                if ((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift)
                    RedoSketchEdit();
                else
                    UndoSketchEdit();
                e.Handled = true;
                return;
            }

            if (e.Key != Key.Delete || _selected == null) return;
            // The Delete key begins an edit with no mouse press in front of
            // it, so the burst boundary is drawn here — otherwise a deletion
            // within the settle window would merge into an unfinished wheel
            // or typing burst and one Ctrl+Z would take back both (D199
            // second amendment).
            CommitPendingSketchEdit();
            var removed = _selected;
            if (!LevelRemove(removed)) return;
            _selected = null;
            _selectedSet.Clear();
            _selectionAnchor = null;
            if (removed is FormDivision deletedDivision)
                TraceLogger.LogInspectorEvent("Sketch",
                    $"Division '{deletedDivision.Label}' deleted with its {deletedDivision.Sections.Count} section(s).");
            else if (removed is FormSection { HasSubsections: true } deletedParent)
                TraceLogger.LogInspectorEvent("Sketch",
                    $"Section '{SectionDisplayName(deletedParent)}' deleted with the " +
                    $"{deletedParent.SectionCountWithDescendants - 1} section(s) below it.");
            RefreshSketchBody();
            e.Handled = true;
        }


        // ── Section properties panel ─────────────────────────────────────────

        /// <summary>
        /// Shows the selected section's properties under the timeline, or hides
        /// the panel when nothing is selected. Programmatic control updates are
        /// guarded so they don't feed back into the model.
        /// </summary>
        private void UpdatePropertiesPanel()
        {
            // This runs on every change of selection, which is also every change
            // of where he is standing, so it is where the Navigator is told. The
            // call is guarded against no-change, so the other callers of this
            // method cost it nothing.
            SyncNavigatorHighlight();

            if (_selected == null)
            {
                PropertiesPanel.Visibility = Visibility.Collapsed;
                return;
            }

            _propsUpdating = true;
            try
            {
                if (_selected is FormDivision division)
                {
                    // A division edits its name and its WEIGHT — its own length
                    // claim since D55, which nothing but the user changes. No
                    // kind and no restates: those belong to sections.
                    PropsHeader.Text =
                        $"{division.Label} — Division ({division.Sections.Count} section{(division.Sections.Count == 1 ? "" : "s")})";
                    PropsLabelBox.Text = division.Label;
                    PropsRestatesRow.Visibility = Visibility.Collapsed;
                    PropsWeightRow.Visibility = Visibility.Visible;
                    double divisionWeight = division.EffectiveWeight;
                    PropsWeightSlider.Value = System.Math.Clamp(
                        divisionWeight, PropsWeightSlider.Minimum, PropsWeightSlider.Maximum);
                    PropsWeightText.Text = divisionWeight.ToString("0.00");
                    PropertiesPanel.Visibility = Visibility.Visible;
                    return;
                }

                var section = (FormSection)_selected;
                var archetype = FormSectionLibrary.All.FirstOrDefault(a => a.Kind == section.Kind);
                PropsHeader.Text = $"{section.Label} — {archetype?.DisplayName ?? section.Kind.ToString()}" +
                    (section.HasSubsections
                        ? $" ({section.Subsections.Count} subsection{(section.Subsections.Count == 1 ? "" : "s")})"
                        : "");
                PropsLabelBox.Text = section.Label;
                PropsWeightRow.Visibility = Visibility.Visible;
                PropsWeightSlider.Value = System.Math.Clamp(section.RelativeWeight, PropsWeightSlider.Minimum, PropsWeightSlider.Maximum);
                PropsWeightText.Text = section.RelativeWeight.ToString("0.00");

                bool isReturn = section.Kind == FormSectionKind.Return;
                PropsRestatesRow.Visibility = isReturn ? Visibility.Visible : Visibility.Collapsed;
                if (isReturn)
                {
                    PropsRestatesBox.Text = section.RestatesLabel ?? "";
                    PropsVariedCheck.IsChecked = section.IsVaried;
                }

                PropertiesPanel.Visibility = Visibility.Visible;
            }
            finally
            {
                _propsUpdating = false;
            }
        }

        /// <summary>
        /// The one explicit submit: applies the text fields (label, restates).
        /// A bare Enter never submits — standing ergonomics rule.
        /// </summary>
        private void PropsApply_Click(object sender, RoutedEventArgs e)
        {
            if (_selected == null) return;

            string label = PropsLabelBox.Text.Trim();
            switch (_selected)
            {
                case FormDivision division:
                    if (label.Length > 0 && label != division.Label)
                    {
                        TraceLogger.LogInspectorEvent("Sketch",
                            $"Division '{division.Label}' renamed to '{label}'.");
                        division.Label = label;
                    }
                    break;

                case FormSection section:
                    if (label.Length > 0) section.Label = label;
                    if (section.Kind == FormSectionKind.Return)
                    {
                        string restates = PropsRestatesBox.Text.Trim();
                        section.RestatesLabel = restates.Length > 0 ? restates : null;
                    }
                    break;
            }

            RefreshSketchBody();
        }

        private void PropsVaried_Changed(object sender, RoutedEventArgs e)
        {
            if (_propsUpdating || _selected is not FormSection section) return;
            section.IsVaried = PropsVariedCheck.IsChecked == true;
            RebuildTimeline();
        }

        private void PropsWeightSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_propsUpdating || _selected == null) return;
            SetMemberWeight(_selected, e.NewValue);
            PropsWeightText.Text = e.NewValue.ToString("0.00");
            RebuildTimeline();
        }

        // ── Drop indicator ─────────────────────────────────────────────────────

        /// <summary>
        /// Insertion index for a canvas-space X, computed from the BASE layout
        /// positions — the slide-apart during drag-over never feeds back into
        /// the index, so the gap doesn't jitter at block boundaries.
        /// </summary>
        private int InsertIndexFromX(double mouseX, out double indicatorX)
        {
            indicatorX = BlockPadding;
            int index = 0;

            foreach (var (block, baseLeft) in _layoutBlocks)
            {
                double mid = baseLeft + block.Width / 2;
                if (mouseX < mid)
                {
                    indicatorX = baseLeft - BlockPadding / 2;
                    return index;
                }
                indicatorX = baseLeft + block.Width + BlockPadding / 2;
                index++;
            }

            return System.Math.Min(index, CurrentLevel.Count);
        }

        private void ShowDropIndicator(int insertIndex, double x)
        {
            if (_dropIndicator == null)
            {
                _dropIndicator = new Rectangle
                {
                    Width = 3,
                    Fill = DropIndicatorBrush,
                    IsHitTestVisible = false,
                };
                TimelineCanvas.Children.Add(_dropIndicator);
            }
            _dropIndicator.Height = System.Math.Max(0, TimelineScroll.ViewportHeight - BlockPadding * 2 - TitleLaneHeight - PercentStripHeight);
            Canvas.SetLeft(_dropIndicator, System.Math.Max(0, x - 1.5));
            Canvas.SetTop(_dropIndicator, BlockPadding + TitleLaneHeight);

            // Slide the two sides apart around the insertion point so the landing
            // spot reads clearly — the indicator gets a margin on either side.
            for (int i = 0; i < _layoutBlocks.Count; i++)
            {
                var (block, baseLeft) = _layoutBlocks[i];
                Canvas.SetLeft(block, i < insertIndex ? baseLeft - InsertGap / 2 : baseLeft + InsertGap / 2);
            }
            foreach (var (mark, baseLeft, boundaryX) in _layoutMarks)
                Canvas.SetLeft(mark, boundaryX <= x + 0.1 ? baseLeft - InsertGap / 2 : baseLeft + InsertGap / 2);
        }

        private void HideDropIndicator()
        {
            if (_dropIndicator != null)
            {
                TimelineCanvas.Children.Remove(_dropIndicator);
                _dropIndicator = null;
            }

            // Put both sides back at their base positions.
            foreach (var (block, baseLeft) in _layoutBlocks)
                Canvas.SetLeft(block, baseLeft);
            foreach (var (mark, baseLeft, _) in _layoutMarks)
                Canvas.SetLeft(mark, baseLeft);
        }

        // ── The channel drawer (D165/D168) ─────────────────────────────────────
        // Moved here from the Composition Initialization dialog on 2026-08-14.
        // Right-clicking a division or a first-level section offers Add/Edit
        // Channels, which opens this drawer under the timeline, aimed at that
        // member. A creation button defines a channel in the composition's
        // resource pool AND instantiates it at the aimed member; the list shows
        // the member's instantiations; the Delete key removes an instantiation
        // (the definition stays in the pool; the − button that did it went with
        // D484 thirteenth amendment). Subsections never get the menu
        // (D168: nothing below the first section level holds or alters one).
        // Since D484 the composition block has the menu too, aimed at the
        // composition itself (its channels stand for the whole piece), and the
        // channel initialization is part of the drawer, resting disabled.
        // Since D484 fourth amendment a level's staves stand in every level inside
        // it that sets none of its own (SketchStaves), the list shows the staves
        // the aimed level HAS, and a change goes to every section or to the aimed
        // level only, as ChannelScopeToggle says.

        /// <summary>
        /// The level the channel drawer is aimed at: the composition (the
        /// <see cref="FormDefinition"/>) or a member. Null while no composition is bound,
        /// or after the aim went stale.
        /// </summary>
        private object? _channelAim;

        /// <summary>The aimed level's name, as the bar's title gives it.</summary>
        private string _channelAimLabel = "";

        /// <summary>
        /// The list the drawer shows: the staves standing at the aimed level — its own, or
        /// those of the level it follows (<see cref="SketchStaves.At"/>). Null while not aimed.
        /// </summary>
        private List<int>? _channelTargetIds;

        /// <summary>
        /// True (the starting state, taken again at each aim): a change goes to every section;
        /// false: to the aimed level only (D484 fourth amendment).
        /// </summary>
        private bool _channelEverySection = true;

        /// <summary>The resource the channel initialization is currently editing; null while it rests.</summary>
        private ChannelResource? _channelInitResource;

        /// <summary>What that channel held when the entry opened on it; Cancel puts it
        /// back (D484 second amendment).</summary>
        private (string Name, ClefType Clef, int MidiChannel, int MidiProgram, string Color,
            int Lowest, int Highest, int Octave, int Semitone, bool ColorChosen)? _channelInitAsOpened;


        /// <summary>
        /// One row of the channel list: a pool resource shaped for the list's
        /// bindings (the color square needs a Color, the pool stores a string).
        /// </summary>
        private sealed class ChannelRow
        {
            public ChannelRow(ChannelResource resource) => Resource = resource;

            public ChannelResource Resource { get; }
            public string ChannelName => Resource.Name;
            public int MidiChannel => Resource.MidiChannel;
            public int MidiProgram => Resource.MidiProgram;
            public ClefType ClefType => Resource.ClefType;

            /// <summary>
            /// The chant mode the voice's staff starts in, as the Notation marks it (D408):
            /// the mode's letter with A or P beneath. Null when the staff starts in no chant
            /// mode. The row shows it AFTER the clef sign, where a key signature stands (D484
            /// eleventh amendment, 2026-11-22; from the ninth amendment until then it stood in
            /// place of the clef sign, carrying the clef above it).
            /// </summary>
            public Services.Notation.ChantModeMark? ModeMark { get; init; }
            public FontFamily? ModeLetterFont { get; init; }
            public string ModeLetter => ModeMark?.Letter ?? "";
            public string ModeSubscript => ModeMark?.Subscript ?? "";
            public Visibility ModeMarkVisibility => ModeMark is null ? Visibility.Collapsed : Visibility.Visible;

            public Color DisplayColor
            {
                get
                {
                    try { return (Color)ColorConverter.ConvertFromString(Resource.DisplayColor); }
                    catch { return Color.FromRgb(0x1D, 0xDD, 0xE0); }
                }
            }

            public override string ToString() => ChannelName;
        }

        /// <summary>
        /// True when this member may set staves of its own (D168): a division, a
        /// division's own section, or a section at the top level; never a subsection
        /// (<see cref="SketchStaves.MayHoldStaves"/>).
        /// </summary>
        private bool MemberMayOwnChannels(FormTimelineMember member) =>
            _customForm != null && SketchSignatures.PathTo(_customForm, member) is { } path
                                && SketchStaves.MayHoldStaves(path);

        /// <summary>The name a member goes by in a drawer's title.</summary>
        private static string MemberLabel(FormTimelineMember member) => member switch
        {
            FormDivision d when d.Label.Length > 0 => d.Label,
            FormDivision => "(unnamed division)",
            FormSection s when s.Label.Length > 0 => s.Label,
            _ => "(unnamed section)",
        };

        /// <summary>
        /// The right-click menu of a timeline block: Add/Edit Channels (his order, D168) on
        /// a division or a first-level section, and Style, Time, Key and Tempo (D487 first
        /// amendment) on every member at every level.
        /// </summary>
        private void ShowMemberMenu(FormTimelineMember member)
        {
            string label = MemberLabel(member);
            var menu = DarkContextMenu.Create();
            if (MemberMayOwnChannels(member))
            {
                menu.Items.Add(ChannelMenuItem(member, label, "AddEditChannels"));
            }
            menu.Items.Add(SignatureMenuItem(member, label));
            ShowMenu(menu);
        }

        /// <summary>
        /// The composition block's right-click menu (D484, his order 2026-11-10): Add/Edit
        /// Channels aimed at the composition itself, whether it is still undivided or not;
        /// then its own Style, Time, Key and Tempo (D487 first amendment).
        /// </summary>
        private void ShowCompositionMenu()
        {
            if (_customForm is null) return;
            string label = $"{CompositionLabel()} (the whole composition)";
            var menu = DarkContextMenu.Create();
            menu.Items.Add(ChannelMenuItem(_customForm, label, "AddEditChannelsOfTheComposition"));
            menu.Items.Add(SignatureMenuItem(_customForm, label));
            ShowMenu(menu);
        }

        /// <summary>
        /// Raised after Write to the Score changed the score, and after the piano roll's undo
        /// or redo of it: the main window reloads the piano roll (D494 step 3).
        /// </summary>
        public event EventHandler? ScoreWritten;

        /// <summary>
        /// Raised after the channel drawer added a voice to the score (D484 fourth amendment,
        /// found on the way: a voice made in the Sketch never reached the Piano Roll, whose
        /// note lane is built from its channel view set only when told): the main window tells
        /// the Piano Roll its channels changed.
        /// </summary>
        public event EventHandler? VoicesChanged;

        /// <summary>
        /// The Create Score button (D494 first amendment, his words 2026-11-14: "The right to
        /// score shouldn't be per section. It should be for the whole composition, and therefore
        /// it shouldn't be accessed from the right-click. It should have a button."). It stands
        /// at the left end of an opened level's control lane, where the level's name stood, and
        /// since D494 second amendment at the bottom left of the composition's one rectangle
        /// too; it always writes the whole composition, whichever level the strip shows.
        /// </summary>
        private Button CreateScoreButton()
        {
            var item = new Button
            {
                Content = "Create Score",
                FontSize = 10,
                Padding = new Thickness(10, 0, 10, 0),
                Margin = new Thickness(4, 2, 0, 2),
            };
            System.Windows.Automation.AutomationProperties.SetAutomationId(item, "CreateScoreButton");
            SetCard(item, "Create Score", "CreateScore");
            item.Click += (_, _) => CreateScore();
            return item;
        }

        /// <summary>
        /// Create Score (D494 first amendment): checks that the composition has a voice and says
        /// so when it has none, writing nothing; else asks what fills the voices' empty bars. The
        /// time signatures, keys and tempos stand in the score already (D487 fifth amendment, D589);
        /// any that does not is written. It asks for no number of bars (D544 second amendment, his
        /// "Remove it", 2026-11-24: the Add X bars window is gone).
        /// </summary>
        internal void CreateScore()
        {
            if (_customForm is null || _composition is null) return;
            CommitPendingSketchEdit();
            ReadTimesTemposAndStylesFromScore();   // a change just made in the score is not written over

            // D544: every leaf holds its bars before anything is written at them (a piano roll
            // undo can have taken a leaf's bar away since the sketch last changed).
            if (!KeepBarsInStepWithSketch()) return;

            var missing = Services.Editing.SketchScoreWriter.Missing(_composition, _customForm);
            if (missing.Count > 0)
            {
                string text = "The score cannot be created yet. Still missing:\n\n" +
                              string.Join("\n", missing.Select(m => "• " + m)) +
                              "\n\nNothing was written.";
                TraceLogger.LogInspectorEvent("Sketch", "Create Score refused: " + string.Join(" | ", missing));
                Report(text, Window.GetWindow(this));
                return;
            }

            // D494 third amendment: where a voice holds a bar with nothing written in it,
            // he chooses what fills it — rests, or the artifacts it holds already.
            bool rests = false;
            if (Services.Editing.SketchScoreWriter.HasEmptyVoiceBars(_composition))
            {
                bool? chosen = WriteFillAskOverride != null ? WriteFillAskOverride() : AskFill(Window.GetWindow(this));
                if (chosen is null)
                {
                    TraceLogger.LogInspectorEvent("Sketch", "Create Score cancelled at the empty-bars question");
                    return;
                }
                rests = chosen.Value;
            }
            WriteToScore(rests);
        }

        /// <summary>A test's stand-in for the empty-bars question: true = rests, false =
        /// artifacts, null = Cancel. Null here asks him.</summary>
        internal Func<bool?>? WriteFillAskOverride { get; set; }

        /// <summary>
        /// The empty-bars question (D494 third amendment): true = fill with rests, false = leave
        /// the artifacts, null = cancelled (nothing written).
        /// </summary>
        private static bool? AskFill(Window? owner)
        {
            int pick;
            try
            {
                pick = MessageBoxLite.ShowChoices(
                    "Some voices have bars with nothing written in them. What should fill those bars?",
                    "Create Score", owner,
                    new[]
                    {
                        "Rests: each empty bar of each voice gets one rest the length of the bar",
                        "Artifacts: the empty bars keep the grey placeholders of unwritten time",
                    });
            }
            catch { return null; }
            return pick switch { 0 => true, 1 => false, _ => null };
        }

        /// <summary>The meter library the Write reads grouped meters from; a test sets its own.</summary>
        internal Func<IEnumerable<ZyMeter>>? WriteMeterSource { get; set; }

        /// <summary>A test's stand-in for the Erase / Push / Re-bar window; null asks him.</summary>
        internal Services.Editing.SketchMeterAsk? WriteMeterAskOverride { get; set; }

        /// <summary>A test's stand-in for the closing message; null shows it.</summary>
        internal Action<string>? WriteReportSink { get; set; }

        /// <summary>
        /// Write to the Score (D494 step 3): plans the leaves' bars as they stand (D544; no bar
        /// added, D544 second amendment), writes each member's own settings at its first bar,
        /// tells the main window, and says what was done.
        /// </summary>
        internal void WriteToScore(bool fillEmptyBarsWithRests = false)
        {
            if (_customForm is null || _composition is null) return;
            CommitPendingSketchEdit();
            var composition = _composition;
            var form = _customForm;
            var owner = Window.GetWindow(this);

            var plan = Services.Editing.SketchScoreWriter.Plan(composition, form, composition.Tempo, MemberLabel);
            Services.Editing.SketchScoreWriteResult result;
            try
            {
                result = Services.Editing.SketchScoreWriter.Write(composition, form, plan, MeterAsk(composition), MeterLibrary(),
                    afterUndoRedo: () => ScoreWritten?.Invoke(this, EventArgs.Empty),
                    fillEmptyBarsWithRests: fillEmptyBarsWithRests);
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("Sketch", $"Write to the Score failed: {ex.Message}");
                Report($"Nothing was written: {ex.Message}", owner);
                return;
            }

            TraceLogger.LogInspectorEvent("Sketch", "Write to the Score: " + result.Summary.Replace('\n', ' '));
            if (result.Changed) ScoreWritten?.Invoke(this, EventArgs.Empty);
            Report(result.Summary, owner);
        }

        /// <summary>The Erase / Push / Re-bar question for bars holding music (D494).</summary>
        private Services.Editing.SketchMeterAsk MeterAsk(Composition composition) =>
            WriteMeterAskOverride ?? ((stretch, first, last, meter) =>
            {
                var asked = MeterChangeChoiceDialog.Ask(Window.GetWindow(this), composition, first, last, meter, stretch.Name);
                return asked.Cancelled ? null : asked.Request;
            });

        /// <summary>The meter library, for the grouped meters a time signature names.</summary>
        private IEnumerable<ZyMeter> MeterLibrary()
        {
            try { return WriteMeterSource?.Invoke() ?? Services.MeterRegistry.Instance.GetAllMeters(); }
            catch { return Array.Empty<ZyMeter>(); }
        }

        private void Report(string text, Window? owner)
        {
            if (WriteReportSink != null) { WriteReportSink(text); return; }
            try { MessageBoxLite.Show(text, "Create Score", owner, mode: MessageBoxLiteMode.Informational); } catch { }
        }

        private static void ShowMenu(ContextMenu menu)
        {
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
            menu.IsOpen = true;
        }

        /// <summary>One Add/Edit Channels entry, aimed at the composition or a member.</summary>
        private MenuItem ChannelMenuItem(object aim, string label, string cardWords)
        {
            var addEdit = new MenuItem { Header = "Add/Edit Channels" };
            SetCard(addEdit, "Add/Edit Channels", cardWords);
            addEdit.Click += (_, _) => OpenChannelDrawer(aim, label);
            return addEdit;
        }

        /// <summary>One Style, Time, Key and Tempo entry, aimed at the composition or a member.</summary>
        private MenuItem SignatureMenuItem(object target, string label)
        {
            var item = new MenuItem { Header = "Style, Time, Key and Tempo" };
            SetCard(item, "Style, Time, Key and Tempo", "StyleTimeKeyAndTempo");
            item.Click += (_, _) => OpenSignatureDrawer(target, label);
            return item;
        }

        /// <summary>The help card of a control made here: its words are written in the page
        /// sketch-cards.md, so that they can be edited on the card.</summary>
        private static void SetCard(FrameworkElement control, string title, string key)
        {
            Help.HelpCard.SetTitle(control, title);
            Help.HelpCard.SetSuppressionKey(control, "SketchView." + key);
            Help.HelpCard.SetParts(control, () => new[] { Help.HelpPageCardWords.Part("sketch-cards.md", key) });
        }

        /// <summary>
        /// Opens the channel drawer under the timeline, aimed at the composition or one
        /// member. The bar's title names the aim so it is visible while the drawer stands
        /// open. The channel initialization rests until a clef is chosen (D484).
        /// </summary>
        private void OpenChannelDrawer(object aim, string label)
        {
            AimChannelDrawer(aim, label);
            // The drawer holds the time, key and tempo too (D484 fourteenth amendment):
            // they turn to the same level.
            AimSignatureDrawer(aim, label);

            ChannelBar.Visibility = Visibility.Visible;
            UpdateLayout();
            ChannelBar.IsOpen = true;
        }

        /// <summary>
        /// Aims the channel drawer at the composition or a member without rolling it open
        /// or shut (D484 third amendment). The choice of where a change goes returns to
        /// every section (D484 fourth amendment).
        /// </summary>
        private void AimChannelDrawer(object? aim, string label)
        {
            _channelAim = aim;
            _channelAimLabel = label;
            _channelEverySection = true;
            ShowChannelAim();
            RestChannelInitPanel();
        }

        /// <summary>The member the drawer is aimed at; null when it is the composition (or nothing).</summary>
        private FormTimelineMember? ChannelAimMember => _channelAim as FormTimelineMember;

        /// <summary>
        /// Shows the aimed level's staves (D484 fourth amendment): the list of the level
        /// whose staves stand there, the bar's title naming that level when it is not the
        /// aimed one; on a subsection the list stands but the controls are dead, since a
        /// subsection always has the staves of the section holding it. Then the Every
        /// section / This section only button, labelled for the aim.
        /// </summary>
        private void ShowChannelAim()
        {
            const string bar = "Voice / Surface Channel Creation";
            if (_customForm is null || _channelAim is null)
            {
                _channelTargetIds = null;
                ChannelBar.Title = bar;
                ChannelGroup.IsEnabled = false;
                RefreshChannelList();
                return;
            }

            var member = ChannelAimMember;
            var path = member is null ? null : SketchSignatures.PathTo(_customForm, member);
            bool holdsNone = member != null && (path is null || !SketchStaves.MayHoldStaves(path));
            var source = SketchStaves.At(_customForm, member);
            _channelTargetIds = source.Ids;

            string from = ReferenceEquals(source.Owner, _channelAim) ? ""
                : source.Owner is FormTimelineMember owner ? MemberLabel(owner) : "the whole composition";
            ChannelBar.SetTitle($"{bar} — ", _channelAimLabel, holdsNone
                ? $": a subsection holds no staves of its own; these are the staves of {from}"
                : from.Length > 0 ? $": the staves of {from}" : "",
                SignatureTextBrush);   // D487 sixth amendment: the name in gold
            // The clef row and the list go dead on a subsection; the time, key and tempo
            // beside them stay live (D484 fourteenth amendment), and the entry rests
            // disabled until a clef is chosen.
            ChannelGroup.IsEnabled = !holdsNone;

            ShowChannelScope(member, path, holdsNone);
            RefreshChannelList();
        }

        /// <summary>
        /// Labels the Every section / This section only button for the aim, in the state
        /// <see cref="_channelEverySection"/> holds. On a composition holding no members and
        /// on a subsection, where the two would do the same or nothing, it stays on screen
        /// greyed and dead (D484 fifth amendment: it had been hidden there, and could not be
        /// found).
        /// </summary>
        private void ShowChannelScope(FormTimelineMember? member, List<FormTimelineMember>? path, bool holdsNone)
        {
            if (_customForm is null)
            {
                ChannelScopeToggle.Visibility = Visibility.Collapsed;
                return;
            }
            bool idle = holdsNone || (member is null && _customForm.Members.Count == 0);
            bool divisions = _customForm.Members.Any(m => m is FormDivision);
            string every, only;
            if (holdsNone)
            {
                every = "Every section";
                only = "This section only";
            }
            else if (member is null)
            {
                every = divisions ? "Every division and section" : "Every section";
                only = divisions ? "Not divisions or sections with their own staves" : "Not sections with their own staves";
            }
            else if (member is FormDivision)
            {
                every = $"{_channelAimLabel} and all its sections";
                only = $"{_channelAimLabel}, not sections with their own staves";
            }
            else if (path is { Count: 2 })
            {
                every = $"Every section of {MemberLabel(path[0])}";
                only = "This section only";
            }
            else
            {
                every = divisions ? "The whole composition" : "Every section";
                only = "This section only";
            }
            ChannelScopeToggle.Visibility = Visibility.Visible;
            ChannelScopeToggle.IsEnabled = !idle;
            ChannelScopeToggle.Opacity = idle ? SurfaceChannelInitializationControl.DisabledOpacity : 1.0;
            WidestLabelWidth.SetFirstLabel(ChannelScopeToggle, every);
            WidestLabelWidth.SetSecondLabel(ChannelScopeToggle, only);
            ChannelScopeToggle.Content = _channelEverySection ? every : only;
            SplitBorderToggle.SetState(ChannelScopeToggle,
                _channelEverySection ? SplitBorderToggleState.Initial : SplitBorderToggleState.Alternate);
        }

        /// <summary>The Every section / This section only button: turns where the next change goes.</summary>
        private void ChannelScopeToggle_Click(object sender, RoutedEventArgs e)
        {
            _channelEverySection = !_channelEverySection;
            RefreshChannelScope();
            TraceLogger.LogInspectorEvent("Sketch", $"Channel changes go to: {ChannelScopeToggle.Content}");
        }

        /// <summary>
        /// Relabels the Every section / This section only button for the present aim, keeping
        /// its state: after a click on it, and at every rebuild of the strip, so the first
        /// section added to an undivided composition brings it alive at once.
        /// </summary>
        private void RefreshChannelScope()
        {
            if (_customForm is null || _channelAim is null) return;
            var member = ChannelAimMember;
            var path = member is null ? null : SketchSignatures.PathTo(_customForm, member);
            ShowChannelScope(member, path, member != null && (path is null || !SketchStaves.MayHoldStaves(path)));
        }

        // ── The drawers follow the selection (D484 third amendment) ──────────

        /// <summary>The level the selection last aimed the drawers at.</summary>
        private object? _lastSelectionAim;

        /// <summary>True when the drawers' aim was dropped (an undo replaced the members, a
        /// level left the form): the next rebuild aims them afresh.</summary>
        private bool _drawerAimStale;

        /// <summary>
        /// D484 third amendment (his words 2026-11-14: "I shouldn't have to right-click to
        /// load the drawers. Just clicking on one of the sections should cause the drawers to
        /// load the data for that section. I guess the drawer rollups should always be
        /// present."). The drawer bar stands under the timeline whenever a composition
        /// is bound, rolled open or shut as he left it, and its channel controls and its
        /// time, key and tempo (one drawer since D484 fourteenth amendment; there were two
        /// bars) are aimed at what is selected: the selected member; with none selected,
        /// the level the strip has opened; and on the composition's one rectangle, the
        /// composition. Called at every rebuild; it acts only when that level changes, so a
        /// right-click's aim stands until the selection moves.
        /// </summary>
        private void AimDrawersAtSelection()
        {
            if (_customForm is null || _composition is null)
            {
                _lastSelectionAim = null;
                _channelAim = null;
                _channelTargetIds = null;
                _signatureTarget = null;
                ChannelBar.Visibility = Visibility.Collapsed;
                return;
            }
            ChannelBar.Visibility = Visibility.Visible;

            object aim = _customForm;
            var member = _atComposition ? null : (_selected ?? OpenedContainer);
            var path = member is null ? null : SketchSignatures.PathTo(_customForm, member);
            if (member != null && path != null) aim = member;

            if (!_drawerAimStale && ReferenceEquals(aim, _lastSelectionAim))
            {
                RefreshChannelScope();   // a section added or removed may change what it offers
                return;
            }
            _drawerAimStale = false;
            _lastSelectionAim = aim;

            if (aim is FormTimelineMember m)
            {
                // Staves are set on a division, a division's own section, or a section at
                // the top level; a subsection shows those of the section holding it (D168,
                // D484 fourth amendment) — AimChannelDrawer tells them apart.
                string label = MemberLabel(m);
                AimChannelDrawer(m, label);
                AimSignatureDrawer(m, label);
            }
            else
            {
                string label = $"{CompositionLabel()} (the whole composition)";
                AimChannelDrawer(_customForm, label);
                AimSignatureDrawer(_customForm, label);
            }
        }

        /// <summary>The Aboensis font the mode letters are drawn in, from the shipped file;
        /// Segoe UI when it cannot be read.</summary>
        private static FontFamily ModeLetterFont => _modeLetterFont ??= LoadModeLetterFont();
        private static FontFamily? _modeLetterFont;

        private static FontFamily LoadModeLetterFont()
        {
            try { return new FontFamily(new Uri(AppContext.BaseDirectory), "./Resources/Fonts/#" + Services.Notation.ChantModeLetter.FontFamily); }
            catch { return new FontFamily("Segoe UI"); }
        }

        /// <summary>
        /// The mark of the mode the staff made from <paramref name="resource"/> starts
        /// in — the mode's signature standing on that staff at bar 1 (D484 ninth amendment).
        /// Null when the voice has no staff in the score yet or the staff starts in no
        /// lettered mode. Since the eleventh amendment the mark carries no clef: the row shows the
        /// voice's own clef sign and the mark after it, as a key signature stands.
        /// </summary>
        private Services.Notation.ChantModeMark? ModeMarkOfStaff(ChannelResource resource)
        {
            if (_composition is null || _composition.Measures.Count == 0) return null;
            var staff = _composition.ChannelMetadata.Values.FirstOrDefault(m =>
                m.Parameters.TryGetValue("ChannelResourceId", out var v) && v is int id && id == resource.Id);
            if (staff is null) return null;
            return _composition.ChannelKeySignatureAt(staff.ChannelIndex, _composition.Measures[0].StartTime)?.Signature
                is LetteredModeSignature mode ? Services.Notation.ChantModeLetter.For(mode) : null;
        }

        /// <summary>Refills the list with the staves standing at the aimed level.</summary>
        private void RefreshChannelList()
        {
            FillChannelList();
            RefreshStyleLines();   // the voices listed under the style are the list's (D599)
        }

        private void FillChannelList()
        {
            // The selected channel stays selected across a refill (the rows are made
            // anew each time).
            var selected = (ChannelListBox.SelectedItem as ChannelRow)?.Resource;

            ChannelListBox.Items.Clear();
            if (_channelTargetIds is null || _composition is null) return;

            foreach (int id in _channelTargetIds)
            {
                if (_composition.ChannelResources.Find(id) is { } resource)
                {
                    var row = new ChannelRow(resource)
                    {
                        ModeMark = ModeMarkOfStaff(resource),
                        ModeLetterFont = ModeLetterFont,
                    };
                    ChannelListBox.Items.Add(row);
                    if (ReferenceEquals(resource, selected)) ChannelListBox.SelectedItem = row;
                }
            }
        }

        /// <summary>
        /// The drawer's button lane: the clef buttons define-and-instantiate; the
        /// two arrows reorder the selected instantiation; − removes it. The
        /// function-channel buttons (frequency, bandwidth, lyrics/text) are
        /// glyphs without machinery, exactly as they were in the dialog this
        /// drawer moved from — see LOOSE_ENDS.
        /// </summary>
        private void ChannelCreateButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button b) return;

            ClefType? clef = b.Name switch
            {
                "TrebleClef" => ClefType.TrebleG,
                "Treble8vaClef" => ClefType.TrebleG_OctaveUp,
                "Treble8vaBossaClef" => ClefType.TrebleG_OctaveDown,
                "C_Clef" => ClefType.AltoC,
                "BaseClef" => ClefType.BassF,
                "Base8veClef" => ClefType.BassF,     // display octave via clef selection
                "Base8veBassiClef" => ClefType.BassF,
                "PrecussionClef" => ClefType.Percussion,
                _ => null,
            };
            if (clef is { } picked)
            {
                AddChannelAtTarget(picked);
                return;
            }

            // The arrows, told apart by their glyphs as in the dialog. The − button is
            // gone (D484 thirteenth amendment): the Delete key takes a staff out.
            string glyph = (b.Content as TextBlock)?.Text ?? "";
            if (_channelTargetIds is null || _customForm is null) return;

            if (glyph is "↑" or "↓")   // ↑ / ↓ : reorder the list shown
            {
                if (ChannelListBox.SelectedItem is not ChannelRow row) return;
                var ids = _channelTargetIds;
                int at = ids.IndexOf(row.Resource.Id);
                int to = glyph == "↑" ? at - 1 : at + 1;
                if (at < 0 || to < 0 || to >= ids.Count) return;
                (ids[at], ids[to]) = (ids[to], ids[at]);
                RefreshChannelList();
                ChannelListBox.SelectedIndex = to;
                RecordSketchEditIfChanged();
            }
        }

        /// <summary>
        /// D484 thirteenth amendment (his order 2026-11-25): "reduce the width of the list
        /// box so that its right edge is justified with the right edge of the down arrow
        /// button." The list's frame starts at the channel group's left edge, as the
        /// button row does (10px in from the drawer's edge since D484 fourteenth amendment),
        /// so its width is the ↓ button's right edge measured from there. Nothing is done
        /// while the row is not laid out (the drawer rolled shut).
        /// </summary>
        private void AlignChannelListToDownArrow()
        {
            if (ChannelDownButton.ActualWidth <= 0 || !ChannelDownButton.IsVisible) return;
            if (!ChannelGroup.IsAncestorOf(ChannelDownButton)) return;
            double right = ChannelDownButton
                .TransformToAncestor(ChannelGroup)
                .Transform(new Point(ChannelDownButton.ActualWidth, 0)).X;
            if (right > 0 && (double.IsNaN(ChannelListFrame.Width) || Math.Abs(ChannelListFrame.Width - right) > 0.5))
                ChannelListFrame.Width = right;
            // D484 fifteenth amendment: the entry's two buttons end under the list's right edge.
            if (right > 0 && (double.IsNaN(ChannelEditDecisionRow.Width) || Math.Abs(ChannelEditDecisionRow.Width - right) > 0.5))
                ChannelEditDecisionRow.Width = right;
        }

        /// <summary>
        /// Takes the staff highlighted in the channel list out of the aimed level, where the
        /// Every section / This section only button says — the Delete key while the drawer
        /// holds the keyboard (D484 tenth amendment; the − button that did the same was
        /// removed by the thirteenth). The staff's music in
        /// the score is not touched; Ctrl+Z puts the staff back. Nothing highlighted: nothing.
        /// </summary>
        private bool RemoveSelectedChannel()
        {
            if (_channelTargetIds is null || _customForm is null) return false;
            if (ChannelListBox.SelectedItem is not ChannelRow row) return false;
            int at = ChannelListBox.SelectedIndex;
            CommitPendingSketchEdit();
            SketchStaves.Remove(_customForm, ChannelAimMember, row.Resource.Id, _channelEverySection);
            if (ReferenceEquals(_channelInitResource, row.Resource)) RestChannelInitPanel();
            ShowChannelAim();
            RecordSketchEditIfChanged();
            RedrawIfStylesShownDiffer();
            TraceLogger.LogInspectorEvent("Sketch", $"Staff '{row.Resource.Name}' taken out of {ChannelBar.Title}.");
            // The row that took its place is highlighted, so Delete pressed again goes on.
            if (ChannelListBox.Items.Count > 0)
            {
                ChannelListBox.SelectedIndex = Math.Min(at, ChannelListBox.Items.Count - 1);
                ChannelListBox.UpdateLayout();
                (ChannelListBox.ItemContainerGenerator.ContainerFromIndex(ChannelListBox.SelectedIndex) as ListBoxItem)?.Focus();
            }
            return true;
        }

        /// <summary>
        /// Defines a channel in the pool, adds it at the aimed level — to every section or
        /// to that level only, as the scope button says (D484 fourth amendment) —
        /// materializes it in the score, and opens the channel initialization on
        /// it. The new channel's color is the one most distinct from the colors the
        /// composition's channels already carry (D484).
        /// </summary>
        private void AddChannelAtTarget(ClefType clef) => AddChannelCore(clef, ModeAtTheStartFor(clef));

        /// <summary>
        /// D484 seventh amendment (his "Yes", 2026-11-15, to "should a new voice take the
        /// composition's Mode by itself, without a mode button being pressed?"): the mode a
        /// voice added by a plain clef button starts in, at bar 1 — the one given there by the
        /// Sketch's key signature, a Mode attribute, or the idiom, read as the counterpoint agent
        /// reads it (D589). Null when none the agent writes is given, and for a percussion voice,
        /// which has no pitches for a mode to govern. Aeolian and Ionian count since they have
        /// letters of their own (D408 eighth amendment).
        /// </summary>
        private LetteredModeSignature? ModeAtTheStartFor(ClefType clef)
        {
            if (_composition is null || _composition.Measures.Count == 0
                || clef is ClefType.Percussion or ClefType.PercussionWithDrumMap) return null;
            var first = _composition.Measures[0];
            return Services.Composing.CounterpointModeReader
                .ModeOver(_composition, new ChrononSpan(first.StartTime, first.Duration), out _,
                    Services.Editing.ScoreStyles.ChannelsInTheLevelsStyle(_composition, first.StartTime))?.AsMarker();
        }

        private void AddChannelCore(ClefType clef, LetteredModeSignature? mode)
        {
            if (_channelTargetIds is null || _composition is null || _customForm is null) return;

            // "Voice N": the next number past every pool name of that form, so a
            // name is never reissued while its channel exists.
            int next = 1;
            foreach (var r in _composition.ChannelResources.Resources)
            {
                if (r.Name.StartsWith("Voice ", StringComparison.OrdinalIgnoreCase) &&
                    int.TryParse(r.Name.AsSpan(6), out var n) && n >= next)
                {
                    next = n + 1;
                }
            }

            var resource = _composition.ChannelResources.Add(new ChannelResource
            {
                Name = $"Voice {next}",
                ClefType = clef,
                DisplayColor = NextDistinctChannelColor(),
                // D484 sixteenth amendment: each new staff on the next MIDI channel.
                MidiChannel = NextMidiChannel(
                    _composition.ChannelResources.Resources.Select(r => r.MidiChannel), clef),
            });

            SketchStaves.Add(_customForm, ChannelAimMember, resource.Id, _channelEverySection);
            _composition.SyncSurfaceChannelsToInstantiations();
            bool styled = WriteStylesToScore();   // the new staff stands in its sections' styles
            mode = ModeForNewVoice(resource, clef, mode);
            if (mode != null) PlaceModeAtVoiceStart(resource, mode);
            VoicesChanged?.Invoke(this, EventArgs.Empty);
            if (styled) ScoreWritten?.Invoke(this, EventArgs.Empty);
            ShowChannelAim();
            ChannelListBox.SelectedIndex = _channelTargetIds?.IndexOf(resource.Id) ?? -1;
            RecordSketchEditIfChanged();
            RedrawIfStylesShownDiffer();

            OpenChannelInit(resource, clef);
        }

        /// <summary>
        /// The mode a new voice starts in (D408 seventh amendment, his rule 2026-11-22: "in a
        /// modal piece, all staves share the same mode"): the mode its fellow pitched
        /// staves stand in at bar 1; where they stand in none, none — the idiom's mode
        /// (<paramref name="idiomMode"/>, D484 seventh amendment) is taken only by the first
        /// pitched voice, or where the fellows share it. A percussion voice takes none.
        /// </summary>
        private LetteredModeSignature? ModeForNewVoice(ChannelResource resource, ClefType clef, LetteredModeSignature? idiomMode)
        {
            if (_composition is null || _composition.Measures.Count == 0) return null;
            if (clef is ClefType.Percussion or ClefType.PercussionWithDrumMap) return null;
            var staff = _composition.ChannelMetadata.Values.FirstOrDefault(m =>
                m.Parameters.TryGetValue("ChannelResourceId", out var v) && v is int id && id == resource.Id);
            if (staff is null) return idiomMode;
            ulong start = _composition.Measures[0].StartTime;
            if (Services.Editing.ModalStaves.ModeOfOtherStaves(_composition, start, staff.ChannelIndex) is { } shared)
                return shared;
            bool fellows = Services.Editing.ModalStaves.PitchedStaves(_composition).Any(ch => ch != staff.ChannelIndex);
            return fellows ? null : idiomMode;
        }

        /// <summary>
        /// Writes a mode's signature at the start of the staff made from
        /// <paramref name="resource"/> (D484 sixth amendment; since the eleventh only for the
        /// idiom's mode, seventh amendment, the mode buttons being withdrawn): a key-signature
        /// marker on that channel at bar 1, which the Notation draws as the mode's letter in
        /// the key signature's place after the staff's own clef (D408 sixth amendment) and the
        /// piano roll reads as the mode its notes move in.
        /// </summary>
        private void PlaceModeAtVoiceStart(ChannelResource resource, LetteredModeSignature mode)
        {
            if (_composition is null || _composition.Measures.Count == 0) return;
            var staff = _composition.ChannelMetadata.Values.FirstOrDefault(m =>
                m.Parameters.TryGetValue("ChannelResourceId", out var v) && v is int id && id == resource.Id);
            if (staff is null) return;
            ulong start = _composition.Measures[0].StartTime;
            MarkerPlacement.PlaceMarker(_composition.Measures, start,
                new ZyKeySignature(mode, 0, staff.ChannelIndex), staff.ChannelIndex);
            TraceLogger.LogInspectorEvent("Sketch", $"{resource.Name}: {mode.LaneName} from bar 1");
        }

        /// <summary>
        /// The color a new channel starts in (D484): the one most distinct from the
        /// colors every channel of the composition already carries — the pool's
        /// definitions and the score's surface channels alike.
        /// </summary>
        private string NextDistinctChannelColor()
        {
            if (_composition is null) return "#FFFFFF";
            var inUse = _composition.ChannelResources.Resources.Select(r => r.DisplayColor)
                .Concat(_composition.ChannelMetadata.Values.Where(m => m.IsSurface)
                    .Select(m => m.Parameters.TryGetValue("DisplayColor", out var v) ? v?.ToString() : null));
            return Services.Colors.ChannelColors.NextDistinct(inUse);
        }

        /// <summary>
        /// Opens the channel initialization on one resource: the clef is chosen, so
        /// its controls are enabled, seeded from the resource (D484).
        /// The entry's own two buttons stand under the list (D484 fifteenth and sixteenth
        /// amendments). <paramref name="existing"/>: opened by a double-click on the
        /// channel's row, so they read Keep Edits and Cancel and appear at the first change,
        /// their row's space kept from now on so nothing below moves when they appear. A
        /// channel just made with a clef button: Set Values and Cancel, shown at once.
        /// </summary>
        private void OpenChannelInit(ChannelResource resource, ClefType seedClef, bool existing = false)
        {
            _channelInitEditsExisting = existing;
            ChannelEntryKeepButton.Content = existing ? "Keep Edits" : "Set Values";
            ChannelEditDecisionRow.Visibility = existing ? Visibility.Hidden : Visibility.Visible;
            AlignChannelListToDownArrow();
            _channelInitResource = resource;
            _channelInitAsOpened = (resource.Name, resource.ClefType, resource.MidiChannel, resource.MidiProgram,
                resource.DisplayColor, resource.LowestPitch, resource.HighestPitch,
                resource.OctaveOffset, resource.SemitoneOffset, resource.ColorChosen);

            Color color;
            try { color = (Color)ColorConverter.ConvertFromString(resource.DisplayColor); }
            catch { color = Color.FromRgb(0xFF, 0xFF, 0xFF); }

            ChannelInitPanel.Open(new SurfaceChannelData(
                channelName: resource.Name,
                clefType: seedClef,
                lowestPitch: Math.Clamp(resource.LowestPitch, 0, 127),
                highestPitch: Math.Clamp(resource.HighestPitch, 0, 127),
                octaveOffset: resource.OctaveOffset,
                semitoneOffset: resource.SemitoneOffset,
                isPercussion: seedClef is ClefType.Percussion or ClefType.PercussionWithDrumMap,
                useDrumMap: seedClef == ClefType.PercussionWithDrumMap,
                midiChannel: Math.Clamp(resource.MidiChannel,
                    Services.Midi.StaffMidiNumbers.Lowest, Services.Midi.StaffMidiNumbers.Highest),
                midiProgram: Math.Max(0, resource.MidiProgram),
                displayColor: color)
            {
                ColorChosen = resource.ColorChosen,
            });
        }

        /// <summary>
        /// D522: the composition's channels as the color window's palette shows them, in the
        /// pool's order, each with its number (the channel's id in the pool), name, color and
        /// whether its color has been chosen; the channel the entry is open on marked as the
        /// one being colored.
        /// </summary>
        private IReadOnlyList<Dialogs.ChannelColorPatch> ChannelColorPalette()
        {
            if (_composition is null) return Array.Empty<Dialogs.ChannelColorPatch>();
            var patches = new List<Dialogs.ChannelColorPatch>();
            foreach (var r in _composition.ChannelResources.Resources)
            {
                Color c;
                try { c = (Color)ColorConverter.ConvertFromString(r.DisplayColor); }
                catch { c = Color.FromRgb(0xFF, 0xFF, 0xFF); }
                patches.Add(new Dialogs.ChannelColorPatch(r.Id, r.Name, c, r.ColorChosen,
                    ReferenceEquals(r, _channelInitResource)));
            }
            return patches;
        }

        /// <summary>
        /// The channel initialization's OK: write the entry into the resource — its
        /// ONE definition, so every member instantiating it sees the change —
        /// and into the channel already materialized from it, then put the entry
        /// at rest.
        /// </summary>
        private void ChannelInitPanel_Committed(object? sender, EventArgs e)
        {
            WriteChannelInitToResource();
            RestChannelInitPanel();
        }

        /// <summary>
        /// Writes the entry, as last captured, into the channel it is open on and
        /// shows it in the list. Called at every change he makes in the entry (D484
        /// second amendment) and at OK.
        /// </summary>
        private void WriteChannelInitToResource()
        {
            if (_channelInitResource is { } resource && _composition is not null)
            {
                resource.Name = ChannelInitPanel.ChannelName;
                resource.ClefType = ChannelInitPanel.SelectedClefType;
                resource.MidiChannel = ChannelInitPanel.MidiChannel;
                resource.MidiProgram = ChannelInitPanel.MidiProgram;
                resource.DisplayColor = ChannelInitPanel.DisplayColor.ToString();
                resource.ColorChosen = ChannelInitPanel.DisplayColorChosen;
                resource.LowestPitch = ChannelInitPanel.LowestPitch;
                resource.HighestPitch = ChannelInitPanel.HighestPitch;
                resource.OctaveOffset = ChannelInitPanel.OctaveOffset;
                resource.SemitoneOffset = ChannelInitPanel.SemitoneOffset;

                // The channel materialized from this resource, if any, follows it.
                _composition.MirrorResourceIntoMaterializedChannel(resource);

                RefreshChannelList();
                RecordSketchEditIfChanged();
            }
        }

        /// <summary>Double-click a row: edit that channel's one definition, its clef chosen.</summary>
        private void ChannelListBox_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (ChannelListBox.SelectedItem is ChannelRow row)
                OpenChannelInit(row.Resource, row.Resource.ClefType, existing: true);
        }

        /// <summary>
        /// True while the entry is open on a channel opened by a double-click on its row
        /// (D484 fifteenth amendment), so a change shows Keep Edits and Cancel.
        /// </summary>
        private bool _channelInitEditsExisting;

        /// <summary>
        /// D484 fifteenth amendment (his order 2026-11-30): "As soon as any value in that
        /// channel controls block has changed, two buttons should pop up, right-justified,
        /// with the voice list"; named by the sixteenth "Set Values (or Keep Edits,
        /// depending)" and "Cancel". For a channel opened by a double-click they are shown at
        /// the first change that leaves the entry differing from what it was opened with;
        /// once shown they stay until the entry closes, even if the value is set back. (For a
        /// channel just made they show from the start.)
        /// </summary>
        private void ShowEditDecisionIfChanged()
        {
            if (!_channelInitEditsExisting || ChannelEditDecisionRow.Visibility == Visibility.Visible) return;
            if (!ChannelInitPanel.HasChangedSinceOpened) return;
            ChannelEditDecisionRow.Visibility = Visibility.Visible;
            AlignChannelListToDownArrow();
        }

        /// <summary>Set Values / Keep Edits (D484 fifteenth and sixteenth amendments): OK's
        /// work in the modal window — the entry checked, written to the channel, and put at
        /// rest.</summary>
        private void ChannelEntryKeepButton_Click(object sender, RoutedEventArgs e) => ChannelInitPanel.Accept();

        /// <summary>The entry's Cancel (D484 fifteenth and sixteenth amendments): the channel
        /// given back what it held when its entry opened, and the entry put at rest.</summary>
        private void ChannelEntryCancelButton_Click(object sender, RoutedEventArgs e) => ChannelInitPanel.Abort();

        /// <summary>
        /// D484 sixteenth amendment (his words 2026-11-30: "As each staff is added, the
        /// channel number should be incremented"): the MIDI number a new staff starts on.
        /// Widened from 16 numbers to 48 by D281 fourth and seventh amendments (the MIDI
        /// thread's): a pitched staff takes the lowest number, 1 to 48, that no staff of
        /// the piece uses, passing over 10, 26 and 42, which General MIDI plays as drums
        /// on their ports; a percussion staff takes the lowest of those three that is
        /// free. Every definition in the composition's pool counts as in use: a staff
        /// taken out with the Delete key keeps its definition, and its staff stays in the
        /// score. With every number of its kind in use, a pitched staff takes 1 and a
        /// percussion staff 10. The rule itself is
        /// <see cref="Services.Midi.StaffMidiNumbers.NextFor"/>.
        /// </summary>
        internal static int NextMidiChannel(IEnumerable<int> inUse, ClefType clef)
            => Services.Midi.StaffMidiNumbers.NextFor(
                inUse, Services.Midi.StaffMidiNumbers.IsPercussionClef(clef));

        /// <summary>
        /// Puts the channel initialization at rest (D484): emptied, every control
        /// disabled until a clef is chosen, editing nothing. Its two buttons under the
        /// list go with it (D484 fifteenth amendment).
        /// </summary>
        private void RestChannelInitPanel()
        {
            _channelInitResource = null;
            _channelInitAsOpened = null;
            _channelInitEditsExisting = false;
            ChannelEditDecisionRow.Visibility = Visibility.Collapsed;
            ChannelInitPanel.Rest();
        }

        // ── Time and key signatures (D487 first amendment) ───────────────────

        private static readonly string[] SignatureAccidentals = { "♮", "♯", "♭" };

        /// <summary>The tempo nothing sets falls back to: the composition's own (D487 second
        /// amendment), 120 with no composition.</summary>
        private int StartingTempo => _composition?.Tempo ?? 120;

        /// <summary>
        /// What the signatures drawer is aimed at: the composition's
        /// <see cref="FormDefinition"/> or one <see cref="FormTimelineMember"/>, at any
        /// level. Null while the drawer is shut.
        /// </summary>
        private object? _signatureTarget;

        /// <summary>True while the drawer's controls are being filled, so their change
        /// events write nothing.</summary>
        private bool _signatureFilling;

        /// <summary>Fills the key's three lists once.</summary>
        private void InitializeSignatureLists()
        {
            _signatureFilling = true;
            try
            {
                SigLetterList.ItemsSource = Services.Notation.KeySignatureSpelling.Letters;
                SigAccidentalList.ItemsSource = SignatureAccidentals;
                SigModeList.ItemsSource = SketchSignatures.KeyModes.Select(m => m.Display).ToList();
            }
            finally { _signatureFilling = false; }
        }

        /// <summary>The meters the time-signature list offers; null reads the meter
        /// library. A test hands in its own so it never touches the user's library.</summary>
        internal Func<IEnumerable<ZyMeter>>? SignatureMeterSource { get; set; }

        /// <summary>
        /// The right-click entry Style, Time, Key and Tempo: opens the voice drawer under the
        /// timeline, whose time, key and tempo stand right of its channel controls (D484
        /// fourteenth amendment; they had a drawer of their own), aimed at the composition
        /// or one member; the bar's title names it. The time-signature list is read afresh
        /// from the meter library each time, ordered as the new-asset window orders it, so
        /// a meter made since is offered.
        /// </summary>
        private void OpenSignatureDrawer(object target, string label)
        {
            if (_customForm is null) return;
            OpenChannelDrawer(target, label);
        }

        /// <summary>
        /// Aims the time, key and tempo at the composition or one member without rolling the
        /// drawer open or shut (D484 third amendment). A drawer standing open shows the new
        /// level at once; one standing shut is filled when it rolls open. A tempo typed for
        /// the level the drawer stood on goes to that level before it turns to another.
        /// </summary>
        private void AimSignatureDrawer(object target, string label)
        {
            if (SigTempoBox.IsKeyboardFocusWithin) CommitSignatureTempo();
            _signatureTarget = target;
            if (ChannelBar.IsOpen) FillSignatureDrawer();
        }

        /// <summary>Reads the meter list afresh and shows the aimed level's settings.</summary>
        private void FillSignatureDrawer()
        {
            if (_customForm is null || _signatureTarget is null) return;
            _signatureFilling = true;
            try
            {
                var meters = SignatureMeterSource?.Invoke() ?? Services.MeterRegistry.Instance.GetAllMeters();
                SigMeterList.ItemsSource = NewAssetNameDialog.MeterChoices(meters);
            }
            finally { _signatureFilling = false; }
            RefreshSignaturePanel();
        }

        /// <summary>Drops the drawer's aim; the next rebuild aims it afresh. The bar stays
        /// on screen (D484 third amendment).</summary>
        private void CloseSignatureDrawer()
        {
            _signatureTarget = null;
            _drawerAimStale = true;
        }

        /// <summary>The member the drawer is aimed at; null when it is aimed at the
        /// composition (or shut).</summary>
        private FormTimelineMember? SignatureMember => _signatureTarget as FormTimelineMember;

        /// <summary>True when the drawer is aimed at the composition itself.</summary>
        private bool SignatureAtComposition => _signatureTarget is FormDefinition;

        /// <summary>
        /// Shows the aimed level's time and key: its own when it sets them (box ticked,
        /// lists live), else what it follows (box clear, lists greyed) with where that
        /// comes from. The composition carries no box. A member no longer in the form —
        /// deleted while the drawer stood open — shuts the drawer.
        /// </summary>
        private void RefreshSignaturePanel()
        {
            if (_customForm is null || _signatureTarget is null) return;
            var member = SignatureMember;
            if (member != null && SketchSignatures.PathTo(_customForm, member) is null)
            {
                CloseSignatureDrawer();
                return;
            }

            var time = SketchSignatures.TimeAt(_customForm, member);
            var key = SketchSignatures.KeyAt(_customForm, member);
            var tempo = SketchSignatures.TempoAt(_customForm, member, StartingTempo);
            bool atComposition = SignatureAtComposition;
            bool ownTime = atComposition || member?.TimeSignature != null;
            bool ownKey = atComposition || member?.KeySignature != null;
            bool ownTempo = atComposition || member?.InitialTempo != null;

            _signatureFilling = true;
            try
            {
                SigOwnTimeCheck.Visibility = atComposition ? Visibility.Hidden : Visibility.Visible;
                SigOwnKeyCheck.Visibility = atComposition ? Visibility.Hidden : Visibility.Visible;
                SigOwnTempoCheck.Visibility = atComposition ? Visibility.Hidden : Visibility.Visible;
                SigOwnTimeCheck.IsChecked = ownTime;
                SigOwnKeyCheck.IsChecked = ownKey;
                SigOwnTempoCheck.IsChecked = ownTempo;

                SigTempoBox.Text = tempo.Value.CrotchetsPerMinute.ToString(System.Globalization.CultureInfo.InvariantCulture);
                SigTempoBox.IsEnabled = ownTempo;
                SigTempoBox.Opacity = ownTempo ? 1.0 : 0.5;
                SigTempoSourceText.Text = SignatureSourceText(ownTempo, tempo.Owner);

                SigMeterList.SelectedIndex = MeterIndexFor(time.Value);
                SigMeterList.IsEnabled = ownTime;
                SigMeterList.Opacity = ownTime ? 1.0 : 0.5;

                var (letter, alteration) = Services.Notation.KeySignatureSpelling.SpellTonic(key.Value.Key);
                SigLetterList.SelectedIndex = letter;
                SigAccidentalList.SelectedIndex = alteration switch { 1 => 1, -1 => 2, _ => 0 };
                SigModeList.SelectedIndex = SketchSignatures.KeyModeIndex(key.Value.Mode, key.Value.Plagal);
                foreach (var list in new Control[] { SigLetterList, SigAccidentalList, SigModeList })
                {
                    list.IsEnabled = ownKey;
                    list.Opacity = ownKey ? 1.0 : 0.5;
                }

                SigTimeSourceText.Text = SignatureSourceText(ownTime, time.Owner);
                SigKeySourceText.Text = SignatureSourceText(ownKey, key.Owner);
            }
            finally { _signatureFilling = false; }
            RefreshStyleLines();
        }

        // ── The style, at the top of the drawer's lines (D599) ──

        // The styles the blocks were last drawn with.
        private Services.Editing.SketchStylesShown? _stylesDrawn;

        /// <summary>One voice's row under the style: its name and its own style list.</summary>
        private sealed record VoiceStyleRow(int Voice, TextBlock Name, DropList List);

        private readonly List<VoiceStyleRow> _voiceStyleRows = new();

        /// <summary>
        /// Shows the aimed level's style and, with two or more defined in Composition Initialization,
        /// each of its voices' (D599, his order 2026-12-23). With one ("in the usual case, only one
        /// style will have been defined, and these controls are not needed. The style just needs to
        /// be asserted in a label"), the line is its name alone; with none there is no line.
        /// </summary>
        private void RefreshStyleLines()
        {
            if (_composition is null || _customForm is null || _signatureTarget is null) return;
            var member = SignatureMember;
            if (member != null && SketchSignatures.PathTo(_customForm, member) is null) return;

            var styles = _composition.Idioms;
            var choices = Services.Editing.ScoreStyles.Choices(styles);
            var standing = SketchStyles.At(_customForm, member, styles);
            bool several = choices.Count > 1;
            bool own = several && (SignatureAtComposition || ReferenceEquals(standing?.Owner, member));
            static Visibility Shown(bool shown) => shown ? Visibility.Visible : Visibility.Collapsed;

            bool filling = _signatureFilling;
            _signatureFilling = true;
            try
            {
                SigStyleLabel.Visibility = Shown(choices.Count > 0);
                SigOnlyStyleText.Visibility = Shown(choices.Count == 1);
                SigOnlyStyleText.Text = choices.Count == 1 ? choices[0].Name : string.Empty;

                SigOwnStyleCheck.Visibility = !several ? Visibility.Collapsed
                    : SignatureAtComposition ? Visibility.Hidden : Visibility.Visible;
                SigOwnStyleCheck.IsChecked = own;
                double width = SigStyleList.WidthFor(choices.Select(c => c.Name));
                SigStyleList.Visibility = SigStyleSourceText.Visibility = Shown(several);
                ShowStyle(SigStyleList, choices, standing?.Value.Style, width);
                SigStyleList.IsEnabled = own;
                SigStyleList.Opacity = own ? 1.0 : 0.5;
                SigStyleSourceText.Text = several ? SignatureSourceText(own, standing?.Owner) : string.Empty;

                var voices = several
                    ? SketchStaves.At(_customForm, member).Ids
                        .Select(id => _composition.ChannelResources.Find(id)).OfType<ChannelResource>().ToList()
                    : new List<ChannelResource>();
                if (!voices.Select(v => v.Id).SequenceEqual(_voiceStyleRows.Select(r => r.Voice))) MakeVoiceStyleRows(voices);
                foreach (var (voice, row) in voices.Zip(_voiceStyleRows))
                {
                    row.Name.Text = voice.Name;
                    ShowStyle(row.List, choices, standing is { } s ? SketchStyles.Of(s.Value, voice.Id, styles) : null, width);
                    row.List.IsEnabled = own;
                    row.List.Opacity = own ? 1.0 : 0.5;
                }
                SigVoiceStyleScroll.Visibility = Shown(voices.Count > 0);
            }
            finally { _signatureFilling = filling; }
        }

        private static void ShowStyle(DropList list, List<Services.Editing.StyleChoice> choices, int? style, double width)
        {
            if (list.ItemsSource is not List<Services.Editing.StyleChoice> shown || !shown.SequenceEqual(choices)) list.ItemsSource = choices;
            list.SelectedIndex = style is int id ? choices.FindIndex(c => c.Id == id) : -1;
            list.Width = width;
        }

        /// <summary>Makes the voices' rows afresh, one for each voice of the level, in its order.
        /// The rows' columns are as wide as the lines' own, so that the lists stand in one column.</summary>
        private void MakeVoiceStyleRows(IReadOnlyList<ChannelResource> voices)
        {
            _voiceStyleRows.Clear();
            SigVoiceStyleRows.Children.Clear();
            foreach (var voice in voices)
            {
                int id = voice.Id;
                var row = new Grid { Height = 26 };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, SharedSizeGroup = "SigName" });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, SharedSizeGroup = "SigBox" });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                // The name stands under the word Style, set in, and may reach over the empty
                // place of the Set here box.
                var name = new TextBlock
                {
                    Foreground = SigOwnStyleCheck.Foreground,
                    Margin = new Thickness(14, 0, 8, 0),
                    MaxWidth = 150,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                Grid.SetColumnSpan(name, 2);
                row.Children.Add(name);

                var list = new DropList
                {
                    Height = 22,
                    FontSize = 11,
                    Margin = new Thickness(0, 0, 10, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                };
                System.Windows.Automation.AutomationProperties.SetAutomationId(list, $"VoiceStyleList{id}");
                SetCard(list, "Voice style", "VoiceStyle");
                list.SelectionChanged += (_, _) => VoiceStylePicked(id, list);
                Grid.SetColumn(list, 2);
                row.Children.Add(list);

                SigVoiceStyleRows.Children.Add(row);
                _voiceStyleRows.Add(new VoiceStyleRow(id, name, list));
            }
        }

        /// <summary>
        /// "Set here" for the style, as <see cref="SigOwnTime_Changed"/>: ticked, the level takes
        /// as its own the style it was following, its voices' included.
        /// </summary>
        private void SigOwnStyle_Changed(object sender, RoutedEventArgs e)
        {
            if (_signatureFilling || _composition is null || _customForm is null || SignatureMember is not { } member) return;
            member.Style = SigOwnStyleCheck.IsChecked == true
                ? SketchStyles.Inherited(_customForm, member, _composition.Idioms)?.Value.Copy()
                : null;
            StyleSet();
        }

        /// <summary>A style picked: the aimed level's own from now on.</summary>
        private void SigStyleList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_signatureFilling || _composition is null || _customForm is null || _signatureTarget is null) return;
            if (SigStyleList.SelectedItem is not Services.Editing.StyleChoice picked) return;
            if (SketchStyles.Set(_customForm, SignatureMember, picked.Id, _composition.Idioms)) StyleSet();
        }

        /// <summary>A style picked in a voice's row: that voice's own at the aimed level.</summary>
        private void VoiceStylePicked(int voice, DropList list)
        {
            if (_signatureFilling || _composition is null || _customForm is null || _signatureTarget is null) return;
            if (list.SelectedItem is not Services.Editing.StyleChoice picked) return;
            if (SketchStyles.SetVoice(_customForm, SignatureMember, voice, picked.Id, _composition.Idioms)) StyleSet();
        }

        /// <summary>After a style is set or dropped: the blocks and the drawer show it, and the rebuild
        /// writes it into the score (<see cref="WriteStylesToScore"/>) and draws the piano roll again.</summary>
        private void StyleSet()
        {
            SignatureChanged();
            ReturnKeyboardToSketch();
        }

        /// <summary>A voice added or taken out: the blocks are drawn again only when one would now
        /// show other styles.</summary>
        private void RedrawIfStylesShownDiffer()
        {
            if (_customForm is null || _composition is null || _composition.Idioms.AssignedCount < 2) return;
            if (!Services.Editing.ScoreStyles.Shown(_composition, _customForm).SameAs(_stylesDrawn)) RebuildTimeline();
        }

        /// <summary>
        /// The words beside a line: what the aimed level is set by. "Set here" for its
        /// own (or the composition's, which is always its own); otherwise "follows
        /// Exposition", "follows the composition", or "the starting value" when nothing
        /// above sets one.
        /// </summary>
        private string SignatureSourceText(bool own, object? owner)
        {
            if (SignatureAtComposition)
                return owner is FormDefinition ? "" : "the starting value; every level that sets none follows it";
            if (own) return "covers this level and everything inside it";
            return owner switch
            {
                FormTimelineMember m => $"follows {MemberLabel(m)}",
                FormDefinition => "follows the composition",
                _ => "follows the composition (its starting value)",
            };
        }

        /// <summary>The list entry for a stored time signature: the same meter label first,
        /// else the same numbers; −1 when the list holds neither.</summary>
        private int MeterIndexFor(SketchTimeSignature time)
        {
            if (SigMeterList.ItemsSource is not IReadOnlyList<Services.Notation.MeterChoice> choices) return -1;
            if (time.MeterLabel != null)
            {
                for (int i = 0; i < choices.Count; i++)
                    if (choices[i].Meter.Label == time.MeterLabel) return i;
            }
            for (int i = 0; i < choices.Count; i++)
            {
                var s = choices[i].Meter.Signature;
                if (s.BeatsPerMeasure == time.BeatsPerMeasure && s.BeatUnit == time.BeatUnit) return i;
            }
            return -1;
        }

        /// <summary>
        /// "Set here" for the time signature ticked or cleared: ticked, the level takes as
        /// its own the value it was following; cleared, it drops its own and follows the
        /// level enclosing it again.
        /// </summary>
        private void SigOwnTime_Changed(object sender, RoutedEventArgs e)
        {
            if (_signatureFilling || _customForm is null || SignatureMember is not { } member) return;
            bool own = SigOwnTimeCheck.IsChecked == true;
            member.TimeSignature = own
                ? SketchSignatures.InheritedTime(_customForm, member).Value.Copy()
                : null;
            TimeOrTempoSet();
            ReturnKeyboardToSketch();
        }

        /// <summary>"Set here" for the key, as <see cref="SigOwnTime_Changed"/>.</summary>
        private void SigOwnKey_Changed(object sender, RoutedEventArgs e)
        {
            if (_signatureFilling || _customForm is null || SignatureMember is not { } member) return;
            if (SigOwnKeyCheck.IsChecked != true) member.KeySignature = null;
            // D592 second amendment: with no key set anywhere above it, the level starts from the mode
            // a style or a placed attribute gives there, so that the box itself changes no mode.
            else if (SketchSignatures.InheritedKey(_customForm, member).Owner is null
                     && Services.Editing.KeyMeetsMode.StandingAt(_composition, member) is { } standing)
                SketchSignatures.SetKey(_customForm, member, standing);
            else
            {
                var followed = SketchSignatures.InheritedKey(_customForm, member).Value.Copy();
                if (!KeyMayBeSet(member, followed)) return;
                member.KeySignature = followed;
            }
            SignatureChanged();
            MirrorKeysToScore();
        }

        /// <summary>
        /// D589 second amendment: a key set or dropped in the Sketch is in the score at once, on
        /// every pitched staff at the stretch's first bar, as Create Score writes it; the main
        /// window then reloads the roll and tells the marker listeners.
        /// </summary>
        private bool MirrorKeysToScore()
        {
            ReturnKeyboardToSketch();
            if (_composition is null) return false;
            int written;
            try { written = Services.Editing.SketchKeyMirror.ToScore(_composition); }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("Sketch", "Writing the key into the score failed: " + ex.Message);
                return false;
            }
            if (written > 0) ScoreWritten?.Invoke(this, EventArgs.Empty);
            return written > 0;
        }

        /// <summary>The score's key signatures changed and the Sketch's members were read from them
        /// (D589 second amendment): the timeline and the signature panel are drawn again.</summary>
        public void ScoreKeysChanged() => SignatureChanged();

        /// <summary>
        /// The score's key signatures were read and no member's own changed. The blocks are drawn
        /// again only when one would now show another key or color (D487 fourth amendment): a key
        /// changed in the middle of a section decides whether the next section's begins there, and
        /// voices that came to agree or disagree decide whether a block shows a key at all.
        /// </summary>
        public void RedrawIfKeysShownDiffer()
        {
            if (_timelineAboutToBeDrawn || _customForm is null) return;
            if (Services.Editing.SketchKeyMirror.KeysShown(_composition, _customForm).SameAs(_keysDrawn)) return;
            RebuildTimeline();
        }

        // The keys the blocks on the strip were last drawn with.
        private Services.Editing.SketchKeysShown? _keysDrawn;

        // ── The time signatures and tempos, one with the score's (D487 fifth amendment) ──

        // The time signatures and tempos the blocks were last drawn with.
        private Services.Editing.SketchTimesAndTemposShown? _timesAndTemposDrawn;

        // The steps the Sketch's time signatures and tempos stand for in the score's history: the
        // Sketch's own Ctrl+Z takes the step itself back, notes erased or re-barred and all, while it
        // is still the next one there.
        private readonly HashSet<Services.IUndoableAction> _stepsInScoreHistory = new();

        // True while they are being written: the Erase / Push / Re-bar window may stand open, and the
        // score must not be read into the Sketch meanwhile.
        private bool _writingTimesAndTempos;

        private bool _timeTempoReadQueued;

        /// <summary>
        /// A time signature or a tempo set or dropped in the Sketch is in the score at once (D487
        /// fifth amendment, his "yes, build that and run it", 2026-12-19). Bars holding music ask
        /// Erase, Push or Re-bar; cancelled, the Sketch goes back to what the score has.
        /// </summary>
        private void TimeOrTempoSet()
        {
            if (_composition is null || _customForm is null) return;
            bool wrote = WriteTimesAndTempos();
            Services.Editing.SketchTimeTempoMirror.FromScore(_composition);
            SignatureChanged();
            if (wrote) ScoreWritten?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Writes the Sketch's time signatures and tempos into the score where they differ; true when the score changed.</summary>
        private bool WriteTimesAndTempos()
        {
            if (_composition is not { } composition || _writingTimesAndTempos) return false;
            _writingTimesAndTempos = true;
            try
            {
                var result = Services.Editing.SketchTimeTempoMirror.Write(composition, MeterAsk(composition), MeterLibrary(),
                    afterUndoRedo: () => AfterStepInScoreHistory(composition), nameOf: MemberLabel);
                if (result.Step != null) _stepsInScoreHistory.Add(result.Step);
                if (result.Cancelled) TraceLogger.LogInspectorEvent("Sketch", "Time signature not written: cancelled; the Sketch keeps the score's.");
                else if (result.Changed) TraceLogger.LogInspectorEvent("Sketch", "Written into the score: " + result.Summary);
                return result.Changed;
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("Sketch", "Writing the time signature or tempo into the score failed: " + ex.Message);
                return false;
            }
            finally { _writingTimesAndTempos = false; }
        }

        /// <summary>
        /// One of those steps was undone or redone, in the piano roll or by the Sketch's own Ctrl+Z:
        /// the bars are put in step, the keys set in the Sketch since are written again (the step
        /// puts the whole score back as it stood), and the score is drawn again.
        /// </summary>
        private void AfterStepInScoreHistory(Composition composition)
        {
            if (!ReferenceEquals(composition, _composition)) return;
            if (_holdScoreRedraw) { _scoreRedrawHeld = true; return; }
            WithScoreRedrawAfterKeys(() =>
            {
                _scoreRedrawHeld = true;
                SignatureChanged();
            });
        }

        /// <summary>
        /// After an undo, a redo or a Cancel of the Sketch: the score brought to the time signatures
        /// and tempos the Sketch now holds, by taking the Sketch's own steps back (or putting them
        /// in again) while they are the next ones in the score's history, else by writing them, the
        /// question asked where there is music.
        /// </summary>
        private void StandScoreAsSketch(bool goingBack)
        {
            if (_composition is not { } composition || _customForm is null) return;
            bool differed = false;
            while (Services.Editing.SketchTimeTempoMirror.Differs(composition, MeterLibrary()))
            {
                differed = true;
                var history = Services.UndoRedoManager.Instance;
                var step = goingBack ? history.NextUndo : history.NextRedo;
                if (step is null || !_stepsInScoreHistory.Contains(step))
                {
                    if (WriteTimesAndTempos()) _scoreRedrawHeld = true;
                    break;
                }
                if (goingBack) history.Undo(); else history.Redo();
            }
            if (Services.Editing.SketchTimeTempoMirror.FromScore(composition).Count == 0 && !differed) return;
            _sketchStateLastKnown = Services.Editing.SketchFormSnapshot.Capture(
                _customForm, composition.ChannelResources, composition.SketchPalette, composition);
            SignatureChanged();
        }

        /// <summary>
        /// The score may have changed: its time signatures, tempos and styles are read into the Sketch, and
        /// the blocks are drawn again when a level's own changed or a block would show another one
        /// or another color. The main window calls it after any marker change; the Sketch itself
        /// after any change of the piece.
        /// </summary>
        public void ReadTimesTemposAndStylesFromScore()
        {
            if (_composition is null || _customForm is null) return;
            if (_timelineAboutToBeDrawn || _writingTimesAndTempos || _restoringSketchState || _holdScoreRedraw) return;
            TakeModesChangedInScore();
            if (SketchGestureInProgress()) { QueueTimeTempoRead(System.TimeSpan.FromMilliseconds(250)); return; }
            if (!ReadTimesTemposAndStyles()
                && Services.Editing.SketchTimeTempoMirror.Shown(_composition, _customForm).SameAs(_timesAndTemposDrawn)
                && Services.Editing.ScoreStyles.Shown(_composition, _customForm).SameAs(_stylesDrawn)) return;
            SignatureChanged();
        }

        /// <summary>
        /// D592 second amendment: a key written in the score over a style's or a placed mode changes
        /// that Mode attribute, which is no edit of the Sketch; the states the Sketch's Ctrl+Z and
        /// its Cancel start from take it, unless an edit of the Sketch is under way, whose own it is.
        /// </summary>
        private void TakeModesChangedInScore()
        {
            if (_composition is null || _customForm is null || _sketchStatePendingBefore != null || _sketchStateLastKnown is not { } known) return;
            string now = Services.Editing.SketchFormSnapshot.Capture(
                _customForm, _composition.ChannelResources, _composition.SketchPalette, _composition);
            string taken = Services.Editing.SketchFormSnapshot.WithModesChanged(known, from: known, to: now);
            if (string.Equals(taken, known, StringComparison.Ordinal)) return;
            _sketchStateLastKnown = taken;
            if (_sketchStateAccepted != null)
                _sketchStateAccepted = Services.Editing.SketchFormSnapshot.WithModesChanged(_sketchStateAccepted, from: known, to: now);
        }

        /// <summary>
        /// Reads them, and the styles (D599 first amendment). A change made in the score is no edit of the Sketch: with no Sketch edit
        /// under way it is taken into the state the Sketch's history and its Cancel start from, so
        /// the Sketch's Ctrl+Z never takes it back. While one is under way the reading is its
        /// consequence and is recorded with it.
        /// </summary>
        private bool ReadTimesTemposAndStyles()
        {
            if (_composition is null || _customForm is null) return false;
            if (_writingTimesAndTempos || _restoringSketchState || SketchGestureInProgress()) return false;
            if (Services.Editing.SketchTimeTempoMirror.FromScore(_composition, apply: false).Count == 0
                && Services.Editing.SketchStyleMirror.FromScore(_composition, apply: false).Count == 0) return false;

            string Now() => Services.Editing.SketchFormSnapshot.Capture(_customForm, _composition.ChannelResources, _composition.SketchPalette, _composition);
            bool editUnderWay = _sketchStatePendingBefore != null || !string.Equals(Now(), _sketchStateLastKnown, StringComparison.Ordinal);
            var read = Services.Editing.SketchTimeTempoMirror.FromScore(_composition)
                .Concat(Services.Editing.SketchStyleMirror.FromScore(_composition)).ToList();
            _stylesStood = Services.Editing.SketchStyleMirror.Take(_composition);
            if (editUnderWay) return true;
            _sketchStateLastKnown = Now();
            if (_sketchStateAccepted != null)
                _sketchStateAccepted = Services.Editing.SketchFormSnapshot.WithRead(_sketchStateAccepted, _customForm, read);
            return true;
        }

        /// <summary>The score read once the change under way is done, however many notices it gives.</summary>
        private void QueueTimeTempoRead(System.TimeSpan? after = null)
        {
            if (_timeTempoReadQueued) return;
            _timeTempoReadQueued = true;
            void Read()
            {
                _timeTempoReadQueued = false;
                try { ReadTimesTemposAndStylesFromScore(); }
                catch (Exception ex)
                {
                    TraceLogger.LogInspectorEvent("Sketch", "Reading the time signatures and tempos from the score failed: " + ex.Message);
                }
            }
            if (after is not { } delay)
            {
                Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, new Action(Read));
                return;
            }
            var timer = new System.Windows.Threading.DispatcherTimer { Interval = delay };
            timer.Tick += (_, _) => { timer.Stop(); Read(); };
            timer.Start();
        }

        // True while RebuildTimeline puts the score's bars in step, before it draws the blocks.
        private bool _timelineAboutToBeDrawn;

        /// <summary>
        /// After a pick in the drawer's lists (drop lists take no keyboard focus, and the list
        /// entry that had it is gone with the closed list), the keyboard comes back to the
        /// Sketch, so that Ctrl+Z reaches the sketch's undo (his report 2026-12-17: "Undo doesn't
        /// seem to be working in the sketch window, particularly in the voice surface channel
        /// creation control").
        /// </summary>
        private void ReturnKeyboardToSketch()
        {
            if (Keyboard.FocusedElement is TextBox) return;   // typing in a box keeps its place
            Keyboard.Focus(this);
        }

        /// <summary>A time signature picked: the aimed level's own from now on.</summary>
        private void SigMeterList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_signatureFilling || _customForm is null || _signatureTarget is null) return;
            if (SigMeterList.SelectedItem is not Services.Notation.MeterChoice choice) return;
            var picked = new SketchTimeSignature
            {
                BeatsPerMeasure = choice.Meter.Signature.BeatsPerMeasure,
                BeatUnit = choice.Meter.Signature.BeatUnit,
                MeterLabel = choice.Meter.Label,
            };
            if (SignatureAtComposition) _customForm.TimeSignature = picked;
            else if (SignatureMember is { } member) member.TimeSignature = picked;
            TimeOrTempoSet();
            ReturnKeyboardToSketch();
        }

        /// <summary>A key list picked: the three lists name the aimed level's own key.</summary>
        private void SigKeyList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_signatureFilling || _customForm is null || _signatureTarget is null) return;
            int letter = System.Math.Max(0, SigLetterList.SelectedIndex);
            int alteration = SigAccidentalList.SelectedIndex switch { 1 => 1, 2 => -1, _ => 0 };
            var mode = SketchSignatures.KeyModes[System.Math.Clamp(SigModeList.SelectedIndex, 0, SketchSignatures.KeyModes.Count - 1)];
            var picked = SketchKeySignature.From(
                Services.Notation.KeySignatureSpelling.KeyOf(letter, alteration, mode.Mode), mode.Plagal);
            // The first section's key is the whole composition's (D589 fourth amendment).
            if (SignatureAtComposition || SignatureMember is not null)
            {
                if (!KeyMayBeSet(SignatureMember, picked)) return;
                SketchSignatures.SetKey(_customForm, SignatureMember, picked);
            }
            SignatureChanged();
            MirrorKeysToScore();
        }

        /// <summary>"Set here" for the initial tempo, as <see cref="SigOwnTime_Changed"/>.</summary>
        private void SigOwnTempo_Changed(object sender, RoutedEventArgs e)
        {
            if (_signatureFilling || _customForm is null || SignatureMember is not { } member) return;
            bool own = SigOwnTempoCheck.IsChecked == true;
            member.InitialTempo = own
                ? SketchSignatures.InheritedTempo(_customForm, member, StartingTempo).Value.Copy()
                : null;
            TimeOrTempoSet();
            ReturnKeyboardToSketch();
        }

        /// <summary>The tempo box takes digits only, typed or pasted.</summary>
        private void SigTempoBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
            => e.Handled = !e.Text.All(char.IsAsciiDigit);

        /// <summary>The Enter key does nothing in the tempo box (D4); a space is refused.</summary>
        private void SigTempoBox_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key is Key.Enter or Key.Return or Key.Space) e.Handled = true;
        }

        /// <summary>
        /// The tempo takes effect when the box loses the keyboard: a number becomes the aimed
        /// level's own initial tempo, brought within the 40 to 208 the score's tempo lane holds
        /// (D487 fifth amendment); a blank or unreadable box is refilled with what stands.
        /// </summary>
        private void SigTempoBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
            => CommitSignatureTempo();

        private void CommitSignatureTempo()
        {
            if (_signatureFilling || _customForm is null || _signatureTarget is null) return;
            if (!SigTempoBox.IsEnabled) return;
            if (!int.TryParse(SigTempoBox.Text.Trim(), System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out int typed))
            {
                RefreshSignaturePanel();
                return;
            }
            var picked = SketchTempo.Of(typed);
            // Only a change writes: the tempo already standing there, typed again (or left
            // as it was), sets nothing — so the composition is not given a tempo of its own
            // merely because the box once held the keyboard.
            int standing = SketchSignatures.TempoAt(_customForm, SignatureMember, StartingTempo).Value.CrotchetsPerMinute;
            if (standing == picked.CrotchetsPerMinute)
            {
                RefreshSignaturePanel();
                return;
            }
            if (SignatureAtComposition) _customForm.InitialTempo = picked;
            else if (SignatureMember is { } member) member.InitialTempo = picked;
            TimeOrTempoSet();
        }

        // The Length line (D487 third amendment) left this drawer 2026-11-22 (D74 second
        // amendment, his "it should go as well"): every leaf of the sketch holds its own bars (D544).

        /// <summary>After any change: the blocks redrawn with their signatures (the rebuild
        /// records the edit for undo), and the drawer refilled.</summary>
        private void SignatureChanged()
        {
            RebuildTimeline();
            RefreshSignaturePanel();
        }

        /// <summary>
        /// The parts of the signature line a block carries, "3/4 · G major · ♩ = 96", each with
        /// whether it is drawn gold (else white). All three stand on every block (D487 fourth and
        /// fifth amendments): gold where one begins at the block's first bar, white where it carries
        /// over from the bar before. The style stands before them while the composition has more
        /// than one (D599), as it stands over them in the drawer.
        /// </summary>
        internal static IReadOnlyList<(string Text, bool Gold)> SignatureLine(Services.Editing.SketchSettingShown? time,
            Services.Editing.SketchKeyShown? key, Services.Editing.SketchSettingShown? tempo = null,
            Services.Editing.SketchSettingShown? style = null)
        {
            var parts = new List<(string Text, bool Gold)>(4);
            if (style is { } s) parts.Add((s.Name, s.Begins));
            if (time is { } t) parts.Add((t.Name, t.Begins));
            if (key is { } k) parts.Add((k.Name, k.Begins));
            if (tempo is { } m) parts.Add((m.Name, m.Begins));
            return parts;
        }

        /// <summary>A signature line as a small text, each part in its color; null when it holds none.</summary>
        private static TextBlock? BuildSignatureLine(IReadOnlyList<(string Text, bool Gold)> parts)
        {
            if (parts.Count == 0) return null;
            var line = new TextBlock
            {
                FontSize = 9,
                Foreground = SignatureTextBrush,
                TextTrimming = TextTrimming.CharacterEllipsis,
                TextWrapping = TextWrapping.NoWrap,
                IsHitTestVisible = false,
            };
            foreach (var (text, gold) in parts)
            {
                if (line.Inlines.Count > 0) line.Inlines.Add(new System.Windows.Documents.Run(" · "));
                line.Inlines.Add(new System.Windows.Documents.Run(text)
                {
                    Foreground = gold ? SignatureTextBrush : Brushes.White,
                });
            }
            return line;
        }

        /// <summary>The signature line of a member's block, or null when it shows none. A member the
        /// shown keys do not name shows a key it sets itself, and else none.</summary>
        private TextBlock? BuildMemberSignatureLine(FormTimelineMember member, Thickness margin, HorizontalAlignment align)
        {
            Services.Editing.SketchKeyShown? key =
                _keysDrawn != null && _keysDrawn.Members.TryGetValue(member, out var shown) ? shown
                : member.KeySignature is { } own ? new Services.Editing.SketchKeyShown(own.Name, Begins: true)
                : null;
            Services.Editing.SketchTimeTempoShown? both =
                _timesAndTemposDrawn != null && _timesAndTemposDrawn.Members.TryGetValue(member, out var two) ? two : null;
            Services.Editing.SketchSettingShown? style =
                _stylesDrawn != null && _stylesDrawn.Members.TryGetValue(member, out var one) ? one : null;
            var line = BuildSignatureLine(SignatureLine(both?.Time, key, both?.Tempo, style));
            if (line == null) return null;
            line.Margin = margin;
            line.HorizontalAlignment = align;
            line.VerticalAlignment = VerticalAlignment.Top;
            return line;
        }

        /// <summary>The gold of a time signature, key or tempo that begins here; the piano roll's
        /// measure-number lane writes its time signatures in it too (D594).</summary>
        internal static readonly SolidColorBrush SignatureTextBrush = Frozen(Color.FromRgb(0xE0, 0xC8, 0x7A));

        private static SolidColorBrush Frozen(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }
    }
}
