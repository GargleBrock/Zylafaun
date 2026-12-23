using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.ViewModels;
using Zylafaun.ViewModels.ChantStudio;

namespace Zylafaun.Views
{
    public partial class DeepStructureControl : UserControl
    {
        private DeepStructureNode? _rootNode;
        private INavigableTreeRoot? _treeRoot;
        private Composition? _composition;
        private double _transparencyLevel = 0.60; // 0.0 = opaque, 1.0 = very transparent (default 60%)
        private double _edgeHeightFactor = 0.50; // 0.0-1.0, maps slider 0-100 (default 50%)
        private double _branchDepthFactor = 0.50; // 0.0-1.0, maps slider 0-100 (default 50%)

        // Per-view slider memory: the Perspective view and the Orthographic view
        // each recall the Height/Depth pair last used in that view. Saved on view
        // switch, restored by ApplyViewSliders.
        private double _perspectiveHeightFactor = 0.50, _perspectiveDepthFactor = 0.50;
        private double _treesHeightFactor = 0.50, _treesDepthFactor = 0.50;
        private bool _isRecallingViewSliders; // suppresses per-tick re-render during recall

        // View configuration
        private double _rootWidthRatio = 1.0;
        private const double HierarchySpacingBase = 2.625;
        private double HierarchySpacing => HierarchySpacingBase * (0.2 + _edgeHeightFactor * 1.6); // range: 20%-180% of base
        private const double BranchDepthSpacingBase = 9.6; // Doubled from 4.8 for better tree separation
        private double BranchDepthSpacing => BranchDepthSpacingBase * (0.2 + _branchDepthFactor * 1.6); // range: 20%-180% of base
        private const double IntraBranchZOffset = 0.5;
        private const double BoxHeight = 0.4;
        private const double BoxDepth = 0.3;
        private const double EdgeThickness = 0.025;
        private const double EdgeGap = 0.0;
        private const double ChildEdgeXOffset = 0.1;

        // Screen-space edge thickness target and label LOD. 1.5 at his word 2026-11-11 ("the
        // rods representing the tree's edges are too large in diameter"; was 3.5) — D493
        // first amendment. The thickness is fixed in world units when the tree is drawn,
        // so the rods grow on screen as the camera closes in.
        private const double EdgeThicknessPixels = 1.5;
        private const double LabelPixelThreshold = 9.0;
        private const double NodePixelThreshold = 1.0;

        // Minimum APPARENT width (pixels) for the selected node's box. Short
        // word leaves (Mediatio, Termination) can project well under a pixel;
        // without this clamp the selection-target cull exemption still yields
        // an imperceptible yellow sliver and the highlight looks broken on
        // exactly the cadential words the user inspects most (ISS-046).
        private const double MinSelectedNodePixels = 10.0;
        private const double EdgePixelThreshold = 1.0;

        // Cached max depth for edge scaling
        private int _maxDepthFromRoot = 1;

        // Cached rendering scale to preserve node positions
        private double? _cachedTimeScale = null;
        // Root length the cached timeScale was computed against. A rebuilt tree
        // with a different total duration (e.g. a newly created asset shown via
        // the same tree-root instance) must NOT reuse the cached scale — widths
        // are Length * timeScale, so a stale scale stretches the new tree.
        private ulong _cachedTimeScaleRootLength;
        private double _targetTimeScale = 0;
        private bool _isExpandingTree = false;

        // Saved just before the first auto-dolly-to-node; cleared on background click or Perspective
        private (Point3D pos, Vector3D look, Point3D pivot)? _preDoubleClickSnapshot = null;
        // TimeScale produced by FitTreeToView(); the "home" proportions for Perspective / background-click restore
        private double? _initialTimeScale = null;

        // Smooth XY camera tracking of the selected node (single-click, arrow keys, playback).
        // A fixed-duration ease-in-out tween that retargets in flight (no jump).
        private System.Windows.Threading.DispatcherTimer? _trackTimer;
        private Point3D _trackStartPos;
        private Vector3D _trackStartLook;
        private Point3D _trackTargetPos;
        private Point3D _trackTargetLook;
        private DateTime _trackStartTime;
        private int _trackDurationMs;
        private bool _trackActive;
        // Velocity profile for the active tween: true = ease-in-out (smooth accel
        // AND decel, used for the square-up rotation so it glides rather than
        // lurches); false = constant-velocity-then-ease-out (the XY follow, whose
        // held-arrow-key retargeting wants a steady speed, not a fresh ease-in
        // on every key repeat).
        private bool _trackEaseInOut;
        // One-shot gate so a single-click pan waits out the double-click window first.
        private System.Windows.Threading.DispatcherTimer? _singleClickTrackTimer;
        private DeepStructureNode? _pendingSingleClickNode;
        private const int CameraTrackDurationMs = 550; // ≥ half a second per the design

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern uint GetDoubleClickTime();

        // Mouse interaction state and pivot
        private Point _lastPos;
        private Point _downPos;
        private bool _lmbDown;
        private bool _rmbDown;
        private bool _mmbDown;
        private bool _isRotating;
        private bool _isPanning;
        private bool _isDollying; // middle-drag view-axis dolly in progress (a camera MOVE — this control has no zoom)
        private Point3D _pivot;
        private Transform3DGroup _sceneTransform = new Transform3DGroup();

        // Tree stack for push/pop navigation
        private readonly Stack<INavigableTreeRoot> _treeStack = new();

        // Selection and hit test mapping
        private readonly Dictionary<GeometryModel3D, DeepStructureNode> _nodeByModel = new();
        private readonly Dictionary<DeepStructureNode, Point3D> _nodeCenter = new();
        private readonly Dictionary<DeepStructureNode, double> _nodeWidth = new();

        // Wheel-dolly gesture state: the node the wheel dolly is closing on,
        // captured where the gesture STARTED. The centering drift moves the node
        // out from under the pointer, so it must not be re-hit-tested per notch;
        // a pointer move beyond a small threshold, or any mouse-button camera
        // action, starts a new gesture.
        private DeepStructureNode? _wheelDollyTargetNode;
        private Point _wheelDollyPointerAnchor;

        // Pose at the first notch of the current wheel-dolly gesture. The whole
        // approach is a single interpolation from this pose to the head-on end
        // pose, parameterized by radial distance to the target, so every notch —
        // in or out — lands on the same path and the drift is spread evenly over
        // the travel rather than bunched at the end.
        private bool _wheelDollyPoseCaptured;
        private bool _wheelDollyCentering;
        private Vector3D _wheelDollyStartDirFromTarget;
        private Vector3D _wheelDollyStartLook;
        private double _wheelDollyStartRadius;
        private DeepStructureNode? _selectedNode;
        private string? _selectedNodeId; // Persist selection across tree rebuilds
        private readonly HashSet<DeepStructureNode> _selectedNodes = new();
        private DeepStructureNode? _hoveredNode;

        // Secondary highlight set: nodes whose generated material is currently
        // being replayed elsewhere (e.g. originators of a reprise leaf that is
        // playing now). Rendered in light blue on labels, but the primary
        // (yellow) selection always wins on any node that appears in both.
        private readonly HashSet<DeepStructureNode> _secondarySourceNodes = new();

        // Reprise echo: when focus lands on a node belonging to a repeat, the matching
        // node in the repeat's SOURCE glows so the kinship is visible — blue for a
        // literal repeat, lime green for a contrafactum. The focused repeat node keeps
        // the normal yellow selection.
        //
        // Levels differ by trigger: at the WORD level (the concrete leaves) the source
        // word glows on ANY focus — playback, arrow keys, or click. At the lower
        // structural levels (Unit / Phrase) the source glows ONLY on a manual mouse
        // click; arrow/playback there shows nothing. _repriseEchoAllowStructural carries
        // that "this selection came from a click" fact. The echo is derived purely from
        // the current selection + that flag; the *Computed* fields guard recomputation so
        // it stays correct across every label restyle and full re-render, and it clears
        // the instant focus moves (the next selection recomputes from scratch).
        private DeepStructureNode? _repriseEchoComputedFor;
        private bool _repriseEchoComputedAllowStructural;
        private bool _repriseEchoAllowStructural;
        private DeepStructureNode? _repriseEchoSourceNode;
        private bool _repriseEchoSourceIsContrafactum;

        // The currently open Word editor (modeless dialog).  Held so that any
        // subsequent word selection — by click, programmatic SelectNodeById,
        // shift/ctrl gesture, or label click — retargets the same editor
        // window instead of leaving stale content visible.  Cleared on Closed.
        private Dialogs.WordEditorDialog? _wordEditor;

        /// <summary>
        /// Raised after the modeless Word Editor commits edits back to its
        /// current <see cref="WordNode"/>.  Exposed at the navigator level so
        /// MainWindow can coordinate piano-roll surface refresh without owning
        /// the editor window directly.
        /// </summary>
        public event EventHandler<WordEditorEventArgs>? WordEdited;

        /// <summary>
        /// Raised when the user explicitly requests regeneration from the Word
        /// Editor's stale indicator.
        /// </summary>
        public event EventHandler<WordEditorEventArgs>? WordRegenerateRequested;

        /// <summary>
        /// Raised by the node context menu's "Regeneration" option. The surface is the
        /// Diatonic Modal Monophony Studio's batch output, so the actual seed minting + subtree
        /// re-roll happens there (see
        /// <see cref="DiatonicModalMonophonyStudioWindow.RegenerateSubtreeFromNode"/>); MainWindow
        /// routes this event to the live studio.
        /// </summary>
        public event EventHandler<NodeRegenerateEventArgs>? NodeRegenerateRequested;

        /// <summary>
        /// Raised when the user picks Delete (or Delete All Children) from a node's
        /// Navigator context menu. The structural edit happens in the studio's
        /// timeline (see <see cref="DiatonicModalMonophonyStudioWindow.DeleteTimelineNode"/> /
        /// <see cref="DiatonicModalMonophonyStudioWindow.DeleteTimelineNodeChildren"/>); MainWindow
        /// routes this event to the live studio.
        /// </summary>
        public event EventHandler<NodeDeleteEventArgs>? NodeDeleteRequested;

        /// <summary>
        /// Raised when the user selects a node by clicking it in the navigator
        /// (single left-click). Fired ONLY from the click path — programmatic
        /// selection (<see cref="SelectNodeById(string)"/>, <see cref="SelectNode"/>,
        /// playback highlighting, the timeline→navigator sync) deliberately does
        /// NOT raise this, so the reverse navigator→timeline sync can't ping-pong.
        /// MainWindow routes this to the Diatonic Modal Monophony Studio timeline so the
        /// corresponding timeline node is revealed and highlighted.
        /// </summary>
        public event EventHandler<NodeSelectedEventArgs>? NodeSelected;

        /// <summary>
        /// Raised when the user chooses "Go to Mode Timeline" from the node-artifact
        /// dialog (double-clicking a HOLE — a deleted-slot placeholder — in the Navigator).
        /// MainWindow brings the Diatonic Modal Monophony Studio's structural timeline forward and
        /// selects the slot's node so it can be refilled there.
        /// </summary>
        public event EventHandler<NodeSelectedEventArgs>? NavigateToTimelineRequested;

        // Same modeless retargeting pattern for the phrase properties editor
        // so double-clicking another phrase updates the open dialog rather
        // than spawning a duplicate.
        private Dialogs.PhrasePropertiesDialog? _phraseEditor;

        // Single modeless Chant Suite Properties editor opened from the navigator.
        private Dialogs.ChantSuitePropertiesDialog? _suitePropertiesEditor;

        // Walks a deep node up to its owning ChantSuiteNode (the inheritance source
        // for unit-level dynamics overrides), falling back to the navigator root's
        // source node. Returns null if no suite is in the ancestry.
        private ChantSuiteNode? ResolveOwningSuite(DeepStructureNode? node)
        {
            for (var cur = node; cur != null; cur = cur.Parent)
                if (cur.SourceNode is ChantSuiteNode suite)
                    return suite;
            return _rootNode?.SourceNode as ChantSuiteNode;
        }

        // Track label visuals so they can be removed each render
        private readonly List<Viewport2DVisual3D> _labelVisuals = new();
        private readonly Dictionary<Viewport2DVisual3D, DeepStructureNode> _labelToNodeMap = new();
        private readonly Dictionary<DeepStructureNode, Border> _labelContainerByNode = new();

        // Help window instance
        private HelpWindow? _helpWindow;

        // IsHelpOpen dependency property for button highlighting
        public static readonly DependencyProperty IsHelpOpenProperty = DependencyProperty.Register(
            nameof(IsHelpOpen), typeof(bool), typeof(DeepStructureControl), new PropertyMetadata(false));

        public bool IsHelpOpen
        {
            get => (bool)GetValue(IsHelpOpenProperty);
            private set => SetValue(IsHelpOpenProperty, value);
        }

        // Track whether mouse is over the 3D viewport (for rotate icon color)
        private bool _mouseOverViewport;

        // Darker passive-gray for the rotate-view icon (visible against #2D2D30 toolbar)
        private static readonly Brush RotateIconPassiveBrush =
            (Brush)new SolidColorBrush(Color.FromRgb(0x50, 0x50, 0x50)).GetAsFrozen();

        // Two-pass rendering for proper transparency
        private List<GeometryModel3D>? _currentOpaqueModels;
        private List<GeometryModel3D>? _currentTransparentModels;

        public DeepStructureControl()
        {
            InitializeComponent();
            Loaded += DeepStructureControl_Loaded;
            IsVisibleChanged += DeepStructureControl_IsVisibleChanged;

            // Re-render when viewport gets actual dimensions (e.g., after AvalonDock tab switch)
            if (viewport != null)
                viewport.SizeChanged += Viewport_SizeChanged;

            AddHandler(PreviewMouseDownEvent, new MouseButtonEventHandler(HandleMouseDown), true);
            AddHandler(PreviewMouseMoveEvent, new MouseEventHandler(HandleMouseMove), true);
            AddHandler(PreviewMouseUpEvent, new MouseButtonEventHandler(HandleMouseUp), true);
            AddHandler(PreviewMouseWheelEvent, new MouseWheelEventHandler(HandleMouseWheel), true);
            AddHandler(PreviewKeyDownEvent, new KeyEventHandler(HandleKeyDown), true);
            AddHandler(PreviewKeyUpEvent, new KeyEventHandler(HandleKeyUp), true);

            if (viewport != null)
            {
                viewport.MouseEnter += Viewport_MouseEnter;
                viewport.MouseLeave += Viewport_MouseLeave;
            }

            MouseLeave += DeepStructureControl_MouseLeave;
        }

        /// <summary>
        /// The navigable tree root for visualization.
        /// Can be a Composition or any resource that implements INavigableTreeRoot.
        /// Setting this directly clears the tree stack (fresh start).
        /// Use <see cref="PushAndShow"/> to preserve the current tree on the stack.
        /// </summary>
        public INavigableTreeRoot? TreeRoot
        {
            get => _treeRoot;
            set
            {
                _treeStack.Clear();
                SetTreeRootInternal(value);
            }
        }

        private void SetTreeRootInternal(INavigableTreeRoot? value)
        {
            if (ReferenceEquals(_treeRoot, value)) return;

            // Unsubscribe from previous root if it was INotifyPropertyChanged
            if (_treeRoot is INotifyPropertyChanged oldNotify)
            {
                oldNotify.PropertyChanged -= OnTreeRootPropertyChanged;
            }

            // Selection belongs to the outgoing tree — clear it so stale references
            // don't cause the new tree's nodes to render as "different branch" (translucent).
            _selectedNode = null;
            _selectedNodes.Clear();
            _isolatedNode = null;      // isolation (D492) belongs to the outgoing tree too
            _isolatedNodeId = null;
            _secondarySourceNodes.Clear();
            _repriseEchoComputedFor = null;
            _repriseEchoComputedAllowStructural = false;
            _repriseEchoAllowStructural = false;
            _repriseEchoSourceNode = null;
            _repriseEchoSourceIsContrafactum = false;
            _hoveredNode = null;
            _preDoubleClickSnapshot = null;
            _initialTimeScale = null;

            _treeRoot = value;

            // Track composition separately for Composition-specific operations
            _composition = value as Composition;

            // Subscribe to new root if it's INotifyPropertyChanged
            if (_treeRoot is INotifyPropertyChanged newNotify)
            {
                newNotify.PropertyChanged += OnTreeRootPropertyChanged;
            }

            if (_treeRoot != null)
            {
                _rootNode = _treeRoot.RootNode;
                _treeRoot.RecalculateDeepStructureDistances();
                FitTreeToView();
            }
            else
            {
                _rootNode = null;
                ClearLabelVisuals();
                sceneModel.Children.Clear();
                ClearTranslucentLayer();
                _nodeByModel.Clear();
                _nodeCenter.Clear();
                _nodeWidth.Clear();
                _labelToNodeMap.Clear();
            }
            UpdateStatus();
        }

        /// <summary>
        /// Composition for backward compatibility and Composition-specific operations.
        /// Setting this also sets TreeRoot.
        /// </summary>
        public Composition? Composition
        {
            get => _composition;
            set => TreeRoot = value;
        }

        private void OnTreeRootPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            // Listen for RootNode changes (RootSheaf in Composition)
            if (e.PropertyName == nameof(Composition.RootSheaf) || e.PropertyName == "RootNode")
            {
                int childCount = _treeRoot?.RootNode?.Children.Count ?? -1;
                System.Diagnostics.Debug.WriteLine($"[Navigator] RootNode changed, children={childCount}, visible={IsVisible}, viewportW={viewport?.ActualWidth}");
                // This fires only for an IN-PLACE rebuild of the tree already on
                // screen (a brand-new tree comes through SetTreeRootInternal, which
                // frames it). Preserve the camera so an in-place rebuild — e.g. the
                // tree refresh triggered on playback start — does not re-fit and
                // jump the view to re-center the whole tree.
                Refresh(preserveCamera: true);
            }
        }

        /// <summary>
        /// Returns true if the navigator is currently displaying the given tree root.
        /// </summary>
        public bool IsShowingTree(INavigableTreeRoot root) => ReferenceEquals(_treeRoot, root);

        /// <summary>
        /// Pushes the current tree onto the stack and displays the new tree.
        /// If no tree is currently displayed, the new tree is shown directly.
        /// </summary>
        public void PushAndShow(INavigableTreeRoot newRoot)
        {
            // A tree waiting on the stack is taken from it, so that no tree stands there twice.
            if (_treeStack.Contains(newRoot))
            {
                var others = _treeStack.Where(t => !ReferenceEquals(t, newRoot)).Reverse().ToList();
                _treeStack.Clear();
                foreach (var other in others) _treeStack.Push(other);
            }
            if (_treeRoot != null && !ReferenceEquals(_treeRoot, newRoot))
            {
                _treeStack.Push(_treeRoot);
            }
            SetTreeRootInternal(newRoot);
        }

        /// <summary>
        /// Removes the current tree and restores the most recently pushed tree from the stack.
        /// If the stack is empty, the navigator is cleared.
        /// </summary>
        public void PopAndRestore()
        {
            if (_treeStack.Count > 0)
            {
                SetTreeRootInternal(_treeStack.Pop());
            }
            else
            {
                SetTreeRootInternal(null);
            }
        }

        /// <summary>
        /// Cycles through the roots in the navigation stack.
        /// The current root is pushed to the bottom of the stack and the next root is shown.
        /// If there is only one root (no stack), no change occurs.
        /// </summary>
        public void CycleRoots()
        {
            if (_treeRoot == null || _treeStack.Count == 0)
                return;

            // Collect all roots: stack (bottom-to-top) + current
            var allRoots = _treeStack.Reverse().ToList();
            allRoots.Add(_treeRoot);

            // Rotate: show the first stacked root, push current to the end
            _treeStack.Clear();
            var next = allRoots[0];
            for (int i = 1; i < allRoots.Count; i++)
                _treeStack.Push(allRoots[i]);

            // Reverse the stack so allRoots[1] is on bottom, current is on top
            var temp = _treeStack.ToArray();
            _treeStack.Clear();
            for (int i = temp.Length - 1; i >= 0; i--)
                _treeStack.Push(temp[i]);

            SetTreeRootInternal(next);
        }

        private void BtnCycleRoots_Click(object sender, RoutedEventArgs e)
        {
            CycleRoots();
        }

        /// <summary>
        /// Public entry point for external callers to request a scene refresh.
        /// Clears stale node references so the render pass can restore selection
        /// from _selectedNodeId against the new tree.
        ///
        /// When <paramref name="preserveCamera"/> is true the scene is re-rendered
        /// in place WITHOUT re-framing the tree — used when the tree is already on
        /// screen and the user has positioned the camera (e.g. the "ensure the
        /// chant tree is visible" call on playback start). Re-fitting there would
        /// yank the camera to re-center the whole tree, which reads as a jump.
        /// </summary>
        public void Refresh(bool preserveCamera = false)
        {
            if (_treeRoot != null)
            {
                _rootNode = _treeRoot.RootNode;
                _treeRoot.RecalculateDeepStructureDistances();
            }

            // Clear object references that belong to the old tree; the render pass
            // will re-establish _selectedNode from _selectedNodeId (line 913).
            _selectedNode = null;
            _selectedNodes.Clear();
            _hoveredNode = null;

            // The preserve-camera fast path reuses the cached timeScale, which is
            // only valid for the root length it was computed against. An in-place
            // rebuild that changed the total duration (e.g. a NEW asset shown via
            // the same tree-root instance) must re-frame, or the new tree renders
            // at the old asset's scale — extreme horizontal stretch.
            if (preserveCamera && _cachedTimeScale.HasValue
                && _rootNode != null && _rootNode.Length == _cachedTimeScaleRootLength)
                RenderScene(recalculateScale: false);
            else
                FitTreeToView();
        }

        /// <summary>
        /// Selects the node at the given ordinal index (left-to-right, 0-based)
        /// among nodes at the specified depth. Uses index rather than name so
        /// duplicate-named siblings (e.g., two "Stable Recitation") are correctly
        /// distinguished.
        /// </summary>
        public void SelectNodeByIndex(int depth, int ordinalIndex)
        {
            // Programmatic ("auto") selection — structural nodes stay quiet.
            _repriseEchoAllowStructural = false;

            // Collect nodes at the requested depth in left-to-right order.
            // _nodeByModel is keyed by GeometryModel3D (unordered), so we
            // sort by the node's Offset to recover the original timeline order.
            var nodesAtDepth = new List<DeepStructureNode>();
            foreach (var kvp in _nodeByModel)
            {
                if (kvp.Value.DepthFromRoot == depth)
                    nodesAtDepth.Add(kvp.Value);
            }

            if (nodesAtDepth.Count == 0)
                return;

            nodesAtDepth.Sort((a, b) => a.Offset.CompareTo(b.Offset));

            if (ordinalIndex < 0 || ordinalIndex >= nodesAtDepth.Count)
                return;

            var match = nodesAtDepth[ordinalIndex];

            // Keep ID synced so selection survives tree rebuilds
            _selectedNodeId = match.Id;

            _selectedNodes.Clear();
            _selectedNode = match;
            if (!_selectedNodes.Contains(match)) _selectedNodes.Add(match);

            UpdateSelectedNodeDisplay();
            UpdateSelectionHighlighting();
        }

        /// <summary>
        /// Selects the node that matches the given ID (from TimelineNode).
        /// </summary>
        public void SelectNodeById(string nodeId)
            => SelectNodeById(nodeId, highlightEntryIndex: null, openWordEditor: false);

        /// <summary>
        /// Selects the node that matches the given ID and optionally opens/retargets
        /// the word editor to highlight a source schematic entry.
        /// </summary>
        public void SelectNodeById(string nodeId, int? highlightEntryIndex, bool openWordEditor)
            => SelectNodeById(nodeId, highlightEntryIndex, openWordEditor, retargetOpenEditor: true);

        /// <summary>
        /// Selects a node by ID, with an explicit toggle for whether to retarget
        /// any already-open Word editor. The default-true overload preserves
        /// the original behavior: piano-roll selection sync, playback highlight,
        /// and timeline sync all want the editor to follow. The drag-release
        /// path passes <paramref name="retargetOpenEditor"/> = false because the
        /// user just blanked the editor explicitly via the manual cursor move
        /// and any auto-retarget here would visibly repopulate it before the
        /// user has indicated they want a word loaded.
        /// </summary>
        public void SelectNodeById(string nodeId, int? highlightEntryIndex, bool openWordEditor, bool retargetOpenEditor)
        {
            if (string.IsNullOrEmpty(nodeId)) return;

            // Programmatic selection (timeline sync, piano-roll, playback) is an "auto"
            // trigger — word-level focus lights its source, structural focus does not.
            _repriseEchoAllowStructural = false;

            // Store ID for future renders (e.g. tree rebuilds)
            _selectedNodeId = nodeId;

            // Search the full tree, not only _nodeByModel.  Very narrow word nodes
            // can be omitted from the rendered-geometry map by the label/detail LOD
            // pass, but a selected piano-roll note still needs to resolve to its
            // originating WordNode.
            DeepStructureNode? match = FindNodeById(_rootNode, nodeId);

            TraceLogger.LogInspectorEvent("LinkToTree",
                $"SelectNodeById('{nodeId}'): renderedNodes={_nodeByModel.Count}, match={(match != null ? match.Name : "<none>")}");

            if (match == null) return;

            _selectedNodes.Clear();
            _selectedNode = match;
            if (!_selectedNodes.Contains(match)) _selectedNodes.Add(match);

            UpdateSelectedNodeDisplay();

            // ALWAYS re-render for an externally pushed selection (piano-roll
            // note click / playback / timeline sync). Restyling the existing
            // scene is not enough on two counts (ISS-046 follow-up 3): a
            // narrow node may have been LOD-culled in the last render (nothing
            // to restyle — the Inspector logs "match=<word>" while the tree
            // shows no change), and even a rendered short word can sit at a
            // sub-pixel width where a recolor is imperceptible. The render
            // pass fixes both with the selection now set: the cull exemption
            // forces the node into the scene and the MinSelectedNodePixels
            // clamp widens it to a visible size. Arrow-key / in-scene click
            // paths keep the cheap restyle — their targets are already
            // visible, that's how the user hit them.
            RenderScene(recalculateScale: false);

            // Post-render ground truth for the Inspector: whether the matched
            // node actually has scene geometry now, and where the camera sits —
            // the decisive line when a highlight is reported invisible.
            bool inScene = _nodeCenter.TryGetValue(match, out var matchCenter);
            var camPos = (viewport?.Camera as PerspectiveCamera)?.Position;
            TraceLogger.LogInspectorEvent("LinkToTree",
                $"SelectNodeById('{nodeId}'): post-render inScene={inScene}"
                + (inScene ? $", center=({matchCenter.X:F1},{matchCenter.Y:F1},{matchCenter.Z:F1})" : "")
                + (camPos is { } cp ? $", cam=({cp.X:F1},{cp.Y:F1},{cp.Z:F1})" : ", cam=<none>"));

            // Square the view up to the tree if it is angled, mirroring an
            // in-navigator click — but never pan to re-center the node. The
            // camera position is left unchanged when already facing the tree
            // head-on; the highlight (re-rendered above with the cull exemption
            // + MinSelectedNodePixels clamp) is what makes the selection visible.
            if (IsVisible)
                StraightenCameraToNode(match, CameraTrackDurationMs);

            if (openWordEditor && match.SourceNode is WordNode wordNode)
            {
                ShowWordEditor(match, wordNode, highlightEntryIndex);
            }
            else if (retargetOpenEditor)
            {
                // Phase 1 sync: even when not opening a new editor, retarget any
                // already-open editor so external selection callers (piano roll,
                // structural timeline, playback) keep the editor in sync.
                RetargetOpenWordEditor(match, highlightEntryIndex);
            }
            // If retargetOpenEditor is false, the open editor is intentionally
            // left in whatever state it's in (typically blanked by a prior
            // ClearSelectionsForManualCursorMove call). The user must click a
            // note in the piano roll to repopulate it.
        }

        /// <summary>
        /// Selects a node by direct reference. Required for playback-driven highlighting
        /// because reprise word leaves share their originator's WordNode.Id, so
        /// <see cref="SelectNodeById(string)"/> would always resolve to the originator.
        /// </summary>
        public void SelectNode(DeepStructureNode node) => SelectNode(node, moveCamera: true);

        /// <summary>
        /// As <see cref="SelectNode(DeepStructureNode)"/>, but a caller that is
        /// merely REPORTING where it stands can pass
        /// <paramref name="moveCamera"/> false and leave the view alone.
        /// <para>
        /// The sketch does that (his order of 2026-08-02, that the sheaf nodes
        /// light up as he moves through his divisions and sections): the
        /// highlight follows every click he makes on the timeline, and a camera
        /// that squared itself up on each of them would be moving the view
        /// constantly for something he did not ask to look at.
        /// </para>
        /// </summary>
        public void SelectNode(DeepStructureNode node, bool moveCamera)
        {
            if (node == null) return;

            // Externally driven (playback, programmatic) — an "auto" trigger: word-level
            // focus lights its source, structural focus does not.
            _repriseEchoAllowStructural = false;

            _selectedNodeId = node.Id;
            _selectedNodes.Clear();
            _selectedNode = node;
            _selectedNodes.Add(node);

            UpdateSelectedNodeDisplay();

            // Same contract as SelectNodeById: an externally driven selection
            // must re-render, both so a LOD-culled node gains geometry (and a
            // center for the square-up below, which no-ops without one) and
            // so a sub-pixel word is widened to a visible size by the
            // MinSelectedNodePixels clamp.
            RenderScene(recalculateScale: false);

            // Playback-driven selection. Square the view up if it is angled, but do
            // NOT pan here — horizontal follow during playback is driven CONTINUOUSLY
            // from the playhead clock (see TrackPlaybackPosition), so the view glides
            // along WITH the sounding word instead of hopping to each new word's
            // centre. When a square-up tween runs it takes priority and the
            // continuous tracker yields to it. Gated upstream by the Link-to-Tree toggle.
            if (moveCamera && IsVisible)
                StraightenCameraToNode(node, CameraTrackDurationMs);
        }

        /// <summary>
        /// Returns all WordNode-bearing leaves in document (depth-first) order from the
        /// current navigator tree. Used by piano-roll playback to map cursor chronons
        /// onto the tree's word leaves so the primary highlight advances monotonically
        /// even through reprise material (which projects its own distinct DSN leaves).
        /// </summary>
        /// <summary>The voice the time-following last stood in (D509), kept so that playback,
        /// which names no voice, stays in the voice of the note last chosen.</summary>
        private string? _followVoiceName;

        /// <summary>
        /// D509 (his report 2026-11-15: "the tree leaf highlighting no longer follows the
        /// cursor"): on a composition's own generative tree — composed, or opened from its
        /// file, where neither the notes nor the nodes keep the links the chant tree is
        /// followed by — the leaf to highlight is found by TIME: the leaf whose span holds
        /// <paramref name="time"/>, in the voice named
        /// <paramref name="voiceName"/> (it carries its channel's name); with
        /// no such voice, in the voice last followed, else the first voice that has a
        /// leaf there. The view is not moved. False when the tree is not of that kind or no
        /// leaf holds the time.
        /// </summary>
        /// <summary>The node the highlight stands on, or null.</summary>
        public DeepStructureNode? HighlightedNode => _selectedNode;

        public bool SelectLeafAtTime(ulong time, string? voiceName)
        {
            if (_rootNode is null || !(TreeHasNoGeneratorBehindIt || IsByzantineChantTree)) return false;
            // D597: the Cantus is no voice; where it sounds it has a voice's phrases too.
            var voices = CantusTrunk.VoicesOf(_rootNode);
            if (!string.IsNullOrWhiteSpace(voiceName)
                && voices.Any(b => string.Equals(b.Name, voiceName, StringComparison.OrdinalIgnoreCase)))
                _followVoiceName = voiceName;

            DeepStructureNode? leaf = null;
            foreach (var voice in voices
                .OrderBy(b => string.Equals(b.Name, _followVoiceName, StringComparison.OrdinalIgnoreCase) ? 0 : 1))
            {
                leaf = voice.NodesNearestTheRoot.Select(n => LeafHolding(n.Node, n.Start, time)).FirstOrDefault(n => n is not null);
                if (leaf is not null) break;
            }
            if (leaf is null) return false;
            // D509 first amendment: the path from the leaf to the root is lit with it.
            bool pathWasLit = ReferenceEquals(PathLitFrom, leaf);
            _pathLitFrom = leaf;
            if (!ReferenceEquals(leaf, _selectedNode)) SelectNode(leaf, moveCamera: false);
            else if (!pathWasLit) RenderScene(recalculateScale: false);
            return true;
        }

        /// <summary>The leaf above <paramref name="node"/> whose span holds the time; offsets are
        /// counted from each parent's start, so the node's own start is handed down.</summary>
        private static DeepStructureNode? LeafHolding(DeepStructureNode node, ulong nodeStart, ulong time)
        {
            if (time < nodeStart || time >= nodeStart + node.Length) return null;
            // A note's sphere is drawn (D515 first amendment), so a note is a leaf like any other.
            if (node.Children.Count == 0) return node;
            foreach (var child in node.Children)
            {
                var found = LeafHolding(child, nodeStart + child.Offset, time);
                if (found is not null) return found;
            }
            return null;
        }

        public IReadOnlyList<DeepStructureNode> SnapshotWordLeaves()
        {
            var leaves = new List<DeepStructureNode>();
            CollectWordLeaves(_rootNode, leaves);
            return leaves;
        }

        private static void CollectWordLeaves(DeepStructureNode? node, List<DeepStructureNode> sink)
        {
            if (node == null) return;
            if (node.SourceNode is WordNode)
            {
                sink.Add(node);
                return; // word nodes are leaves for playback-mapping purposes
            }
            foreach (var child in node.Children)
                CollectWordLeaves(child, sink);
        }

        /// <summary>
        /// Sets (or clears) the secondary-source highlight set. Pass null or an
        /// empty collection to clear. Yellow primary selection always wins on any
        /// node that is also in the secondary set, so it's safe to include the
        /// currently-selected node.
        /// </summary>
        public void SetSecondarySourceHighlight(IEnumerable<DeepStructureNode>? nodes)
        {
            // Skip work if nothing is changing, to avoid unnecessary label restyles.
            bool wasEmpty = _secondarySourceNodes.Count == 0;
            _secondarySourceNodes.Clear();
            if (nodes != null)
            {
                foreach (var n in nodes)
                {
                    if (n != null) _secondarySourceNodes.Add(n);
                }
            }
            bool isEmpty = _secondarySourceNodes.Count == 0;
            if (wasEmpty && isEmpty) return;
            UpdateLabelSelectionHighlighting();
        }

        private void ShowWordEditor(DeepStructureNode node, WordNode wordNode, int? highlightEntryIndex)
        {
            if (_wordEditor is { } existing && existing.IsLoaded)
            {
                existing.LoadWord(node, wordNode, highlightEntryIndex);
                if (!Dialogs.MinimizedDialogManager.TryRestore(existing))
                {
                    if (!existing.IsVisible)
                        existing.Show();
                    existing.Activate();
                }
                ReturnFocusToNavigator();
            }
            else
            {
                var dlg = new Dialogs.WordEditorDialog(node, wordNode) { Owner = Window.GetWindow(this) };
                dlg.HighlightEntry(highlightEntryIndex);
                _wordEditor = dlg;
                dlg.WordEdited += WordEditor_WordEdited;
                dlg.RegenerateRequested += WordEditor_RegenerateRequested;
                dlg.Closed += (_, _) =>
                {
                    dlg.WordEdited -= WordEditor_WordEdited;
                    dlg.RegenerateRequested -= WordEditor_RegenerateRequested;
                    if (ReferenceEquals(_wordEditor, dlg))
                        _wordEditor = null;
                    RenderScene(recalculateScale: false);
                };
                dlg.Show();
                ReturnFocusToNavigator();
            }
        }

        private void WordEditor_WordEdited(object? sender, EventArgs e)
        {
            if (sender is not Dialogs.WordEditorDialog editor)
                return;

            var deepNode = FindNodeById(_rootNode, editor.CurrentWord.Id.ToString("N"));
            WordEdited?.Invoke(this, new WordEditorEventArgs(deepNode, editor.CurrentWord));
            UpdateLabelSelectionHighlighting();
        }

        private void WordEditor_RegenerateRequested(object? sender, EventArgs e)
        {
            if (sender is not Dialogs.WordEditorDialog editor)
                return;

            var deepNode = FindNodeById(_rootNode, editor.CurrentWord.Id.ToString("N"));
            WordRegenerateRequested?.Invoke(this, new WordEditorEventArgs(deepNode, editor.CurrentWord));
            UpdateLabelSelectionHighlighting();
        }

        public sealed class WordEditorEventArgs : EventArgs
        {
            public WordEditorEventArgs(DeepStructureNode? deepNode, WordNode word)
            {
                DeepNode = deepNode;
                Word = word;
            }

            public DeepStructureNode? DeepNode { get; }

            public WordNode Word { get; }
        }

        /// <summary>
        /// Which regenerate variant the Navigator context menu requested.
        /// <list type="bullet">
        /// <item><see cref="Full"/> — re-roll the node's entire subtree.</item>
        /// <item><see cref="Missing"/> — fill only empty branches, leaving existing nodes intact.</item>
        /// <item><see cref="Children"/> — re-roll each direct child's subtree, keeping the node's child set.</item>
        /// </list>
        /// </summary>
        public enum NodeRegenerateMode { Full, Missing, Children }

        public sealed class NodeRegenerateEventArgs : EventArgs
        {
            public NodeRegenerateEventArgs(DeepStructureNode node, NodeRegenerateMode mode = NodeRegenerateMode.Full)
            {
                Node = node;
                Mode = mode;
            }

            public DeepStructureNode Node { get; }

            public NodeRegenerateMode Mode { get; }
        }

        public sealed class NodeDeleteEventArgs : EventArgs
        {
            public NodeDeleteEventArgs(DeepStructureNode node, bool childrenOnly)
            {
                Node = node;
                ChildrenOnly = childrenOnly;
            }

            public DeepStructureNode Node { get; }

            /// <summary>True = delete only the node's children; false = delete the node and its subtree.</summary>
            public bool ChildrenOnly { get; }
        }

        public sealed class NodeSelectedEventArgs : EventArgs
        {
            public NodeSelectedEventArgs(DeepStructureNode node)
            {
                Node = node;
            }

            public DeepStructureNode Node { get; }
        }

        private static DeepStructureNode? FindNodeById(DeepStructureNode? root, string nodeId)
        {
            if (root == null) return null;

            var stack = new Stack<DeepStructureNode>();
            stack.Push(root);

            while (stack.Count > 0)
            {
                var node = stack.Pop();
                if (node.Id == nodeId)
                    return node;

                for (int i = node.Children.Count - 1; i >= 0; i--)
                    stack.Push(node.Children[i]);
            }

            return null;
        }

        public WordNode? FindWordNodeById(string nodeId)
        {
            var deepNode = FindNodeById(_rootNode, nodeId);
            return deepNode?.SourceNode as WordNode;
        }

        public void RefreshOpenWordEditor(string nodeId, int? highlightEntryIndex)
        {
            if (_wordEditor is not { } editor || !editor.IsLoaded)
                return;

            var deepNode = FindNodeById(_rootNode, nodeId);
            if (deepNode?.SourceNode is not WordNode wordNode)
                return;

            if (ReferenceEquals(editor.CurrentWord, wordNode))
            {
                editor.RefreshFromSource(highlightEntryIndex);
            }
            else
            {
                editor.LoadWord(deepNode, wordNode, highlightEntryIndex);
            }
        }

        /// <summary>
        /// Retargets the Word Editor at the given node's source <see cref="WordNode"/>
        /// only when the editor is already open. Never opens a new editor — Phase 1
        /// design rule: the Word Editor follows selection only when already visible.
        /// Same-word retarget short-circuits inside <see cref="Dialogs.WordEditorDialog.LoadWord(DeepStructureNode, WordNode)"/>.
        /// </summary>
        public void RetargetOpenWordEditor(DeepStructureNode node)
            => RetargetOpenWordEditor(node, highlightEntryIndex: null);

        /// <summary>
        /// Retargets the Word Editor at the given node and optionally highlights a
        /// specific schematic entry. No-op when the editor is closed.
        /// </summary>
        public void RetargetOpenWordEditor(DeepStructureNode node, int? highlightEntryIndex)
        {
            if (node == null) return;
            if (_wordEditor is not { } editor || !editor.IsLoaded)
                return;
            if (node.SourceNode is not WordNode wordNode)
                return;

            // LoadWord short-circuits when the same word + same highlight index
            // are already loaded, so calling on every selection change is cheap.
            editor.LoadWord(node, wordNode, highlightEntryIndex);
        }

        /// <summary>
        /// Variant used by piano-roll selection sync. Resolves the WordNode by
        /// id (originator wins for reprise leaves, per Phase 1 decision) and
        /// retargets the open Word Editor with the link's <see cref="ProgenitorLink.EntryIndex"/>
        /// as the highlight. No-op when the editor is closed or the source word
        /// cannot be resolved.
        /// </summary>
        public void RetargetOpenWordEditorForProgenitorLink(ProgenitorLink link)
        {
            if (_wordEditor is not { } editor || !editor.IsLoaded)
                return;
            if (string.IsNullOrEmpty(link.SourceWordId))
                return;

            var deepNode = FindNodeById(_rootNode, link.SourceWordId);
            if (deepNode?.SourceNode is not WordNode wordNode)
                return;

            editor.LoadWord(deepNode, wordNode, link.EntryIndex);
        }

        /// <summary>
        /// Clears any currently highlighted node selection. Used when an external
        /// linkage (e.g. piano-roll-to-tree highlight toggle) is turned off so any
        /// previously pushed highlight is removed.
        /// </summary>
        public void ClearSelection()
        {
            _selectedNodeId = null;
            _selectedNode = null;
            _selectedNodes.Clear();
            UpdateSelectedNodeDisplay();
            UpdateSelectionHighlighting();
        }

        /// <summary>
        /// Clears the tree node selection and blanks any open Word editor's
        /// visible content. Wired to the piano roll's manual-cursor-move events
        /// so that dragging the playhead or jumping via the transport buttons
        /// returns both surfaces to an empty state. Playback advancement does
        /// NOT trigger this — playback re-populates the editor on note-on.
        /// The editor refills next time the user clicks a note in the piano
        /// roll or playback fires the next note.
        /// </summary>
        public void ClearSelectionsForManualCursorMove()
        {
            // Only genuine USER scrubs reach here: programmatic seeks (navigator
            // node clicks) pass manual:false to SeekToTicks and never raise
            // PlayheadManuallyMoved, so this no longer wipes a navigator-made
            // selection (the old _suppressManualCursorClear flag is retired).
            ClearSelection();
            if (_wordEditor is { } editor && editor.IsLoaded)
                editor.ClearAllData();
        }

        /// <summary>
        /// Updates the open Word editor's entry highlight for a played or
        /// piano-roll-selected note. When the editor is already targeted at the
        /// note's source word, this is a cheap entry-only refresh via
        /// <see cref="Dialogs.WordEditorDialog.HighlightEntry"/>. When the note
        /// belongs to a different word, the editor is retargeted with the entry
        /// highlight pre-set. Callers are expected to throttle invocations
        /// during fast playback to avoid flicker.
        /// </summary>
        public void HighlightPlaybackNoteInOpenWordEditor(ProgenitorLink link)
        {
            if (_wordEditor is not { } editor || !editor.IsLoaded)
                return;
            if (string.IsNullOrEmpty(link.SourceWordId))
                return;

            var currentWord = editor.CurrentWord;
            bool sameWord = currentWord != null
                && string.Equals(currentWord.Id.ToString("N"), link.SourceWordId, System.StringComparison.OrdinalIgnoreCase);

            if (sameWord)
            {
                editor.HighlightEntry(link.EntryIndex);
                return;
            }

            // Different word: retarget. LoadWord short-circuits if the same
            // word + same highlight is already loaded, so this is safe to call
            // when the per-tick state hasn't actually changed words.
            var deepNode = FindNodeById(_rootNode, link.SourceWordId);
            if (deepNode?.SourceNode is not WordNode wordNode)
                return;
            editor.LoadWord(deepNode, wordNode, link.EntryIndex);
        }

        private async void BtnRunGenerator_Click(object sender, RoutedEventArgs e)
        {
            if (_composition == null)
            {
                txtStatus.Text = "No composition loaded";
                return;
            }

            txtStatus.Text = "Running DeepStructureGenerator...";
            try
            {
                var context = new Services.GenerationContext
                {
                    StartMeasure = 1,
                    EndMeasure = _composition.Measures.Count,
                    TargetChannels = _composition.GetSurfaceChannelsByScoreOrder().Select(c => c.ChannelIndex).ToList(),
                    Parameters = new Dictionary<string, object> { ["ClearExisting"] = true }
                };

                var generator = new Services.Generators.DeepStructureGenerator();
                var result = await generator.GenerateAsync(_composition, context);

                if (result.Success)
                {
                    _rootNode = _composition.RootSheaf;
                    _composition.RecalculateDeepStructureDistances();
                    RenderScene();
                    int sheafCount = _composition.EnumerateAllSheaves().Count();
                    txtStatus.Text = $"Generator completed: {result.EventsGenerated} events, {sheafCount} sheaves";
                    txtNodeCount.Text = $"Nodes: {CountNodes(_rootNode)}";
                }
                else
                {
                    txtStatus.Text = $"Generator failed: {result.ErrorMessage}";
                }
            }
            catch (Exception ex)
            {
                txtStatus.Text = $"Generator error: {ex.Message}";
            }
        }

        private async void BtnReset_Click(object sender, RoutedEventArgs e)
        {
            if (_composition == null)
            {
                txtStatus.Text = "No composition loaded";
                return;
            }

            txtStatus.Text = "Resetting deep structure...";
            try
            {
                // Clear view state
                _rootNode = null;
                _selectedNode = null;
                _selectedNodes.Clear();
                _nodeByModel.Clear();
                _nodeCenter.Clear();
                _nodeWidth.Clear();
                _labelToNodeMap.Clear();
                ClearLabelVisuals();
                sceneModel.Children.Clear();
                ClearTranslucentLayer();
                txtNodeCount.Text = "Nodes:0";

                txtStatus.Text = "Regenerating deep structure...";

                // Regenerate fresh structure (generator will clear existing structure internally)
                var context = new Services.GenerationContext
                {
                    StartMeasure = 1,
                    EndMeasure = _composition.Measures.Count,
                    TargetChannels = _composition.GetSurfaceChannelsByScoreOrder().Select(c => c.ChannelIndex).ToList(),
                    Parameters = new Dictionary<string, object> { ["ClearExisting"] = true }
                };

                var generator = new Services.Generators.DeepStructureGenerator();
                var result = await generator.GenerateAsync(_composition, context);

                if (result.Success)
                {
                    _rootNode = _composition.RootSheaf;
                    _composition.RecalculateDeepStructureDistances();

                    // Reset camera to centered view
                    BtnFaceOrtho_Click(sender, e);

                    int sheafCount = _composition.EnumerateAllSheaves().Count();
                    txtStatus.Text = $"Reset complete: {result.EventsGenerated} events, {sheafCount} sheaves";
                    txtNodeCount.Text = $"Nodes: {CountNodes(_rootNode)}";
                }
                else
                {
                    txtStatus.Text = $"Regeneration failed: {result.ErrorMessage}";
                }
            }
            catch (Exception ex)
            {
                txtStatus.Text = $"Reset error: {ex.Message}";
            }
        }

        private void DeepStructureControl_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (e.NewValue is true && _treeRoot != null)
            {
                // Defer render to post-layout so viewport has actual dimensions
                Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(() =>
                {
                    if (_treeRoot != null)
                    {
                        _rootNode = _treeRoot.RootNode;
                        int childCount = _rootNode?.Children.Count ?? 0;
                        System.Diagnostics.Debug.WriteLine($"[Navigator] IsVisibleChanged deferred render, children={childCount}, viewportW={viewport?.ActualWidth}");
                        FitTreeToView();
                    }
                }));
            }
        }

        private void Viewport_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            // Re-render when viewport transitions from zero to real dimensions
            bool wasZero = e.PreviousSize.Width < 1 || e.PreviousSize.Height < 1;
            bool isNonZero = e.NewSize.Width >= 1 && e.NewSize.Height >= 1;
            if (wasZero && isNonZero && _rootNode != null)
            {
                System.Diagnostics.Debug.WriteLine($"[Navigator] Viewport got dimensions {e.NewSize.Width:F0}x{e.NewSize.Height:F0}, children={_rootNode.Children.Count}");
                FitTreeToView();
            }
        }

        private void DeepStructureControl_Loaded(object sender, RoutedEventArgs e)
        {
            if (_treeRoot == null)
            {
                if (Window.GetWindow(this) is MainWindow mw && mw.pianoRollView?.DataContext is PianoRollViewModel vm)
                {
                    Composition = vm.Composition;
                }
            }
            _pivot = new Point3D(0, 0, 0);
            UpdateStatus();

            // The Navigator does NOT grab keyboard focus on load — doing so stole the
            // arrow keys from the piano roll the moment the tree was opened (ISS-069).
            // Focus follows an actual click on the Navigator viewport (HandleMouseDown).
        }

        /// <summary>
        /// Re-activates the main window and returns keyboard focus to this control
        /// so arrow-key navigation works immediately after a modeless dialog opens.
        /// Deferred to Input priority so it runs after the dialog's own Show/Activate.
        /// </summary>
        private void ReturnFocusToNavigator()
        {
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, new Action(() =>
            {
                try
                {
                    Window.GetWindow(this)?.Activate();
                    // Do NOT pull keyboard focus back to the Navigator after a modeless
                    // dialog opens — that stole the arrow keys from the piano roll during
                    // node inspection (ISS-069). Keep the main window active; focus stays
                    // where the user left it (e.g. the piano roll).
                }
                catch { }
            }));
        }

        private void UpdateStatus()
        {
            if (_treeRoot == null)
            {
                txtStatus.Text = "No tree loaded";
                txtNodeCount.Text = "Nodes: 0";
            }
            else
            {
                int nodeCount = _rootNode != null ? CountNodes(_rootNode) : 0;
                txtStatus.Text = _treeRoot.DisplayName;
                txtNodeCount.Text = $"Nodes: {nodeCount}";
            }
        }

        /// <summary>
        /// Updates the status bar to display the selected node's name in bright yellow
        /// </summary>
        private void UpdateSelectedNodeDisplay()
        {
            if (_selectedNode == null)
            {
                // No selection - show default tree info
                if (_treeRoot != null)
                {
                    txtStatus.Text = _treeRoot.DisplayName;
                    txtStatus.Foreground = Brushes.White;
                }
            }
            else
            {
                txtStatus.Text = GetNodeDisplayName(_selectedNode);
                txtStatus.Foreground = new SolidColorBrush(Color.FromRgb(255, 255, 0)); // Bright yellow
            }

            // Funnel: every selection path lands here.  If the modeless Word
            // editor is open and the new selection is a WordNode, retarget it
            // so the editor always reflects the current word, however selected.
            if (_wordEditor is { } editor && editor.IsLoaded
                && _selectedNode is { SourceNode: WordNode word } selNode)
            {
                editor.LoadWord(selNode, word);
            }
        }

        private void RenderScene(bool recalculateScale = true, bool includeLabels = true)
        {
            // Geometry is about to change; the playback tracker recomputes the tree's
            // horizontal extent on its next frame rather than walking it every frame.
            _trackBoundsValid = false;
            ClearLabelVisuals();

            sceneModel.Children.Clear();
            ClearTranslucentLayer();
            sceneModel.Transform = _sceneTransform;
            _nodeByModel.Clear();
            _nodeCenter.Clear();
            _nodeWidth.Clear();
            _labelToNodeMap.Clear();
            if (_rootNode == null) return;
            RefreshIsolatedBranch();

            System.Diagnostics.Debug.WriteLine($"[Navigator] RenderScene: rootChildren={_rootNode.Children.Count}, rootLength={_rootNode.Length}, vpW={viewport?.ActualWidth:F0}, vpH={viewport?.ActualHeight:F0}");

            double timeScale;

            if (recalculateScale || !_cachedTimeScale.HasValue)
            {
                // Calculate new timeScale based on current camera position
                // Use viewport dimensions (not UserControl's which includes toolbar/statusbar)
                double vpW = viewport?.ActualWidth ?? 0;
                double vpH = viewport?.ActualHeight ?? 0;
                double aspectRatio = vpW > 0 && vpH > 0 ? vpW / vpH : 1.75;
                double visibleWidth;
                double visibleHeight;
                if (viewport?.Camera is PerspectiveCamera pcam)
                {
                    Vector3D look = pcam.LookDirection; if (look.Length < 1e-6) look = new Vector3D(0, 0, -1); look.Normalize();
                    Point3D pivot = _pivot;
                    Vector3D toPivot = pivot - pcam.Position;
                    double d = Math.Abs(Vector3D.DotProduct(toPivot, look));
                    if (d < 0.01) d = 10.0;
                    double fovRadians = Math.Max(1e-3, pcam.FieldOfView) * Math.PI / 180.0;
                    visibleWidth = 2.0 * d * Math.Tan(fovRadians / 2.0);
                    visibleHeight = visibleWidth / Math.Max(1e-6, aspectRatio);
                }
                else if (viewport?.Camera is OrthographicCamera ocam)
                {
                    visibleWidth = Math.Max(0.01, ocam.Width);
                    visibleHeight = visibleWidth / Math.Max(1e-6, aspectRatio);
                }
                else
                {
                    visibleHeight = 10.0;
                    visibleWidth = visibleHeight * aspectRatio;
                }

                double targetRootWidth = visibleWidth * _rootWidthRatio;
                timeScale = targetRootWidth / _rootNode.Length;
                _cachedTimeScale = timeScale;
                _cachedTimeScaleRootLength = _rootNode.Length;
            }
            else
            {
                // Use cached timeScale to preserve node positions
                timeScale = _cachedTimeScale.Value;
            }

            // Removed zoom-based widthScale calculation - was causing unwanted tree widening
            double widthScale = 1.0;

            _maxDepthFromRoot = Math.Max(1, _rootNode.GetMaxDepthFromRoot());

            // Build navigation links for keyboard navigation and algorithms (idempotent)
            _rootNode.BuildNavigationLinks();
            RefreshCantusTrunk();

            // Pass 0: Calculate row heights (min height per visual depth row)
            // This ensures all nodes in a visual row have the same height (the minimum required by any node in that row)
            // satisfying the "all fonts must be the same size" constraint by unifying the box constraints.
            var rowHeights = new Dictionary<int, double>();
            CollectRowHeights(_rootNode, timeScale, rowHeights);

            // Pass 0.25: Calculate proportional row Y positions.
            // Edge length between row N and row N+1 is proportional to the height of row N.
            // Taller rows produce longer edges; shorter rows produce shorter edges.
            var rowYPositions = ComputeRowYPositions(rowHeights);

            _surfaceSphereRadius = SharedSurfaceSphereRadius(timeScale * widthScale, rowHeights, rowYPositions);

            // Pass 0.5: Calculate row font sizes (consistent font size per visual depth row)
            // Collect all proposed sizes per row, then pick the 25th percentile so that
            // the row font isn't dragged down by a single tiny outlier node.
            var rowFontSizes = new Dictionary<int, double>();
            if (includeLabels)
            {
                var rowFontSizeCandidates = new Dictionary<int, List<double>>();
                CollectRowFontSizes(_rootNode, timeScale, widthScale, 0, rowHeights, rowFontSizeCandidates, rowYPositions: rowYPositions);
                foreach (var kvp in rowFontSizeCandidates)
                {
                    var sizes = kvp.Value;
                    sizes.Sort();
                    // Use the 25th percentile: resistant to tiny-node outliers while
                    // still fitting most nodes without clipping.
                    int idx = Math.Max(0, (int)(sizes.Count * 0.25) - 1);
                    idx = Math.Clamp(idx, 0, sizes.Count - 1);
                    rowFontSizes[kvp.Key] = sizes[idx];
                }
            }

            // TWO-PASS RENDERING for proper transparency:
            // Pass 1: Collect all geometry (boxes and edges)
            var opaqueModels = new List<GeometryModel3D>();
            var transparentModels = new List<GeometryModel3D>();

            _currentOpaqueModels = opaqueModels;
            _currentTransparentModels = transparentModels;

            RenderNode(_rootNode, timeScale, widthScale, 0, maxDepthFromRoot: _maxDepthFromRoot, includeLabels: includeLabels, rowHeights: rowHeights, rowFontSizes: rowFontSizes, rowYPositions: rowYPositions);

            // Pass 2: Add to scene in correct order (opaque first, then transparent).
            // The transparent models go to a layer drawn after the labels (D492).
            foreach (var model in opaqueModels)
            {
                sceneModel.Children.Add(model);
            }
            PlaceTranslucentGeometry(transparentModels);

            _currentOpaqueModels = null;
            _currentTransparentModels = null;
        }

        private (double ux, double uy) UnitsPerPixelAt(Point3D world)
        {
            if (viewport?.Camera is PerspectiveCamera p)
            {
                Vector3D to = world - p.Position;
                Vector3D look = p.LookDirection; if (look.Length < 1e-6) look = new Vector3D(0, 0, -1); look.Normalize();
                double d = Math.Abs(Vector3D.DotProduct(to, look));
                double fov = Math.Max(1e-3, p.FieldOfView) * Math.PI / 180.0;
                double wWorld = 2.0 * d * Math.Tan(fov / 2.0);
                double hWorld = wWorld / (viewport!.ActualWidth / Math.Max(1.0, viewport.ActualHeight));
                return (wWorld / Math.Max(1.0, viewport.ActualWidth), hWorld / Math.Max(1.0, viewport.ActualHeight));
            }
            else if (viewport?.Camera is OrthographicCamera o)
            {
                // Pixels are square: the frustum is o.Width across ActualWidth pixels and
                // o.Width × ActualHeight / ActualWidth high across ActualHeight pixels, so a
                // pixel is the same length both ways. (It once gave o.Width / ActualHeight
                // for the height, which drew the edge-on view's labels out of shape.)
                double ux = o.Width / Math.Max(1.0, viewport.ActualWidth);
                return (ux, ux);
            }
            return (1.0 / Math.Max(1.0, viewport!.ActualWidth), 1.0 / Math.Max(1.0, viewport.ActualHeight));
        }

        private double EdgeWorldThicknessAt(Point3D center)
        {
            var (ux, _) = UnitsPerPixelAt(center);
            return Math.Max(ux * EdgeThicknessPixels, 0.0005);
        }

        private double EdgeDepthScaleByDepth(int depthFromRoot)
        {
            const double minScale = 0.7;
            double t = _maxDepthFromRoot <= 0 ? 0.0 : Math.Clamp((double)depthFromRoot / _maxDepthFromRoot, 0.0, 1.0);
            return 1.0 - (1.0 - minScale) * t;
        }

        private double EdgeThicknessFor(DeepStructureNode parent, DeepStructureNode child, Point3D center, double childProportion, double parentProjected, double childProjected)
        {
            int d = Math.Max(parent.DepthFromRoot, child.DepthFromRoot);
            double baseWorld = EdgeWorldThicknessAt(center);
            double depthScale = EdgeDepthScaleByDepth(d);
            double durationScale = Math.Clamp(childProportion, 0.4, 1.0);

            // Scale edges based on projected node sizes - edges get smaller when nodes are smaller
            double avgProjectedSize = (parentProjected + childProjected) / 2.0;
            double projectedScale = Math.Clamp(avgProjectedSize / 50.0, 0.2, 1.0); // 50px = full scale

            return baseWorld * depthScale * durationScale * projectedScale;
        }

        private void CollectRowHeights(DeepStructureNode node, double timeScale, Dictionary<int, double> minHeights,
            int? parentBranchIndex = null, int? parentRenderDepth = null)
        {
            // Consistent logic with RenderNode for depth tracking
            int renderDepth = parentRenderDepth.HasValue
                ? parentRenderDepth.Value + LevelsAboveParent(node)
                : node.DepthFromRoot;

            double width = (double)node.Length * timeScale;
            // Note: widthScale is effectively 1.0 since line 532

            double h = Math.Min(BoxHeight, width);

            if (!minHeights.TryGetValue(renderDepth, out double currentVal))
            {
                minHeights[renderDepth] = h;
            }
            else
            {
                // Consistent height: use the MAX height in the row.
                // This ensures that if any node needs full height, the whole row gets full height,
                // preventing big nodes from being flattened by a single tiny sibling.
                // This creates a uniform "track" height for the row, which aids label readability.
                if (h > currentVal) minHeights[renderDepth] = h;
            }

            foreach (var child in node.Children)
            {
                CollectRowHeights(child, timeScale, minHeights,
                    parentBranchIndex: node.BranchIndex,
                    parentRenderDepth: renderDepth);
            }
        }

        /// <summary>
        /// Computes cumulative Y positions for each render-depth row.
        /// The gap between row N and row N+1 is proportional to the height of row N.
        /// Taller parent rows produce longer edges; shorter rows produce shorter edges.
        /// The voices' phrases stand farther above the top of the root tree (D597 third
        /// amendment, <see cref="LateralChildrenHeightFactor"/>).
        /// Row 0 is always at Y=0.
        /// </summary>
        private Dictionary<int, double> ComputeRowYPositions(Dictionary<int, double> rowHeights)
        {
            var positions = new Dictionary<int, double>();
            if (rowHeights.Count == 0) return positions;

            int maxRow = rowHeights.Keys.Max();

            // Edge length = HierarchySpacing scaled by the parent row's height relative to BoxHeight.
            // A full-height (BoxHeight) row gets 100% of HierarchySpacing; shorter rows get proportionally less.
            double y = 0;
            positions[0] = 0;

            for (int row = 1; row <= maxRow; row++)
            {
                // Use the parent row's height to determine the edge gap
                double parentRowHeight = rowHeights.TryGetValue(row - 1, out double ph) ? ph : BoxHeight;
                double heightRatio = parentRowHeight / BoxHeight; // 0..1
                double edgeGap = HierarchySpacing * heightRatio;
                if (row == RowOfTheLateralChildren) edgeGap *= LateralChildrenHeightFactor;

                y += edgeGap;
                positions[row] = y;
            }

            return positions;
        }

        private double GetRowY(Dictionary<int, double>? rowYPositions, int renderDepth)
        {
            if (rowYPositions != null && rowYPositions.TryGetValue(renderDepth, out double y))
                return y;
            // Fallback to fixed spacing
            return renderDepth * HierarchySpacing;
        }

        private void CollectRowFontSizes(DeepStructureNode node, double timeScale, double widthScale,
            ulong parentAbsOffset, Dictionary<int, double> rowHeights, Dictionary<int, List<double>> rowFontSizes,
            double? parentY = null, string? parentPath = null, int? parentBranchIndex = null, int? parentRenderDepth = null, Dictionary<int, double>? rowYPositions = null)
        {
            string hierarchicalPath = parentPath == null ? "0" : parentPath;
            ulong absoluteStartFromRoot = parentAbsOffset + node.Offset;

            double baseWidth = (double)node.Length * timeScale;
            double width = baseWidth * widthScale;
            double scaledAbsStart = (double)absoluteStartFromRoot * timeScale * widthScale;
            double scaledRootHalf = ((double)_rootNode!.Length * timeScale * widthScale) / 2;
            double left = scaledAbsStart - scaledRootHalf;
            double x = left + (width / 2);

            double y;
            bool isLateralTransform = parentY.HasValue && parentRenderDepth.HasValue && LevelsAboveParent(node) == 0;
            int renderDepth;
            if (isLateralTransform)
            {
                y = parentY!.Value;
                renderDepth = parentRenderDepth ?? node.DepthFromRoot;
            }
            else if (parentRenderDepth.HasValue)
            {
                renderDepth = parentRenderDepth.Value + LevelsAboveParent(node);
                y = GetRowY(rowYPositions, renderDepth);
            }
            else
            {
                renderDepth = node.DepthFromRoot;
                y = GetRowY(rowYPositions, renderDepth);
            }

            double boxH;
            if (rowHeights != null && rowHeights.TryGetValue(renderDepth, out double minH))
            {
                boxH = minH;
            }
            else
            {
                boxH = Math.Min(BoxHeight, width);
            }

            if (boxH < BoxHeight)
            {
                y -= (BoxHeight - boxH) / 2.0;
            }

            double z = DepthOf(node);
            double boxD = BoxDepth;
            double frontZ = z + (boxD / 2);

            string labelText;
            if (node == _rootNode && _composition != null) labelText = $"Composition: {_composition.Title}";
            else if (!string.IsNullOrWhiteSpace(node.Name)) labelText = node.Name;
            else labelText = hierarchicalPath;

            var (ux, uy) = UnitsPerPixelAt(new Point3D(x, y, frontZ));

            double effectiveLabelHeight = Math.Min(boxH, Math.Max(boxH * 0.6, BoxHeight * 0.4));
            double labelHeight = effectiveLabelHeight;
            double boxWidthPixels = width * 0.8;
            double labelWidthWorld = Math.Min(width, Math.Max(0.05, boxWidthPixels));

            var (pixelWidth, pixelHeight) = LabelPixelSize(labelWidthWorld, labelHeight, ux, uy);

            double maxFontSizeH = pixelHeight * 0.6;
            double textLen = Math.Max(1, labelText.Length);
            double maxFontSizeW = pixelWidth / (textLen * 0.7);

            double maxFontSize = Math.Min(maxFontSizeH, maxFontSizeW);
            double proposedSize = Math.Max(6.0, maxFontSize);

            const double MaxFontSize = 1000.0;
            proposedSize = Math.Min(proposedSize, MaxFontSize);

            if (!rowFontSizes.TryGetValue(renderDepth, out var sizeList))
            {
                sizeList = new List<double>();
                rowFontSizes[renderDepth] = sizeList;
            }
            sizeList.Add(proposedSize);

            int normalChildIdx = 0;
            int lateralChildIdx = 0;
            foreach (var child in node.Children)
            {
                string childPath;
                bool isLateral = child.BranchIndex != node.BranchIndex;
                if (isLateral)
                {
                    childPath = $"{hierarchicalPath}:{lateralChildIdx}";
                    lateralChildIdx++;
                }
                else
                {
                    normalChildIdx++;
                    childPath = $"{hierarchicalPath}.{normalChildIdx}";
                }

                CollectRowFontSizes(child, timeScale, widthScale, absoluteStartFromRoot, rowHeights, rowFontSizes,
                    parentY: y,
                    parentPath: childPath,
                    parentBranchIndex: node.BranchIndex,
                    parentRenderDepth: renderDepth,
                    rowYPositions: rowYPositions);
            }
        }

        private void RenderNode(DeepStructureNode node, double timeScale, double widthScale, int nodeNumber = 0,
        double? parentLeft = null, double? parentRight = null,
        ulong? parentOffset = null, ulong? parentLength = null,
        double? parentY = null, string? parentPath = null, int? parentBranchIndex = null, int? parentRenderDepth = null, int? maxDepthFromRoot = null, bool includeLabels = true, Dictionary<int, double>? rowHeights = null, Dictionary<int, double>? rowFontSizes = null, Dictionary<int, double>? rowYPositions = null)
        {
            string hierarchicalPath = parentPath == null ? "0" : parentPath;
            node.HierarchicalPath = hierarchicalPath;

            double x, width;
            ulong absoluteStartFromRoot;
            if (parentOffset.HasValue)
            {
                absoluteStartFromRoot = parentOffset.Value + node.Offset;
            }
            else
            {
                absoluteStartFromRoot = node.Offset;
            }
            double baseWidth = (double)node.Length * timeScale;
            width = baseWidth * widthScale;
            double scaledAbsStart = (double)absoluteStartFromRoot * timeScale * widthScale;
            double scaledRootHalf = ((double)_rootNode!.Length * timeScale * widthScale) / 2;
            double left = scaledAbsStart - scaledRootHalf;
            x = left + (width / 2);

            double y;
            bool isLateralTransform = parentY.HasValue && parentRenderDepth.HasValue && LevelsAboveParent(node) == 0;
            int renderDepth;
            if (isLateralTransform)
            {
                y = parentY!.Value;
                renderDepth = parentRenderDepth ?? node.DepthFromRoot;
            }
            else if (parentRenderDepth.HasValue)
            {
                renderDepth = parentRenderDepth.Value + LevelsAboveParent(node);
                y = GetRowY(rowYPositions, renderDepth);
            }
            else
            {
                renderDepth = node.DepthFromRoot;
                y = GetRowY(rowYPositions, renderDepth);
            }

            double z = DepthOf(node);

            double projected = ProjectedWidthPixels(width, new Point3D(x, y, z));
            // Selection is tracked by REFERENCE. The persisted Id is only a
            // fallback to recover that reference after a tree rebuild drops it
            // (_selectedNode reset to null). Reprise word leaves SHARE their
            // originator's Id — both project from the same WordNode — so matching
            // purely by Id would co-select the originator alongside the played
            // reprise leaf, painting it yellow and depth-protruding it instead of
            // leaving it for the blue secondary-source highlight. Restrict the Id
            // match to the recovery case (no live reference) so exactly one node
            // is restored.
            bool referenceSelected = _selectedNode == node || _selectedNodes.Contains(node);
            bool idRecover = _selectedNode == null && _selectedNodeId != null && node.Id == _selectedNodeId;
            bool isSelectionTarget = referenceSelected || idRecover;

            // A SURFACE leaf represents a real, sounding event (a note/word); it must never
            // vanish. On a far lateral plane (e.g. the composed voice behind the CF) a short
            // leaf projects sub-pixel under perspective and would be culled — and a culled
            // node draws neither its box NOR its parent connector, so consecutive drops merge
            // into a hole WIDER than the drawn neighbors (the connector that would fill it is
            // gone too). Instead of culling, clamp such a leaf to a minimum drawn width so the
            // span stays rendered and its connector is drawn. Non-surface sub-pixel nodes are
            // still culled (a deep tree can have thousands of them; flooding the scene helps
            // no one). Mirrors the selected-node widening just below.
            bool keepAsMinWidthLeaf = node.IsSurface && node.Children.Count == 0
                                      && projected < NodePixelThreshold;
            if (projected < NodePixelThreshold && !isSelectionTarget && !keepAsMinWidthLeaf)
            {
                return;
            }
            if (keepAsMinWidthLeaf && projected > 0 && projected < NodePixelThreshold)
            {
                width *= NodePixelThreshold / projected;
                projected = NodePixelThreshold;
            }

            // Recover a dropped selection reference after a rebuild (Id match,
            // one node only — the first encountered sets _selectedNode, so
            // later same-Id leaves no longer qualify).
            if (idRecover)
            {
                _selectedNode = node;
                if (!_selectedNodes.Contains(node)) _selectedNodes.Add(node);
            }

            bool isSelected = _selectedNode == node || _selectedNodes.Contains(node);

            // Selection must be VISIBLE, not merely rendered: the cull
            // exemption above keeps a selected sub-pixel node in the scene,
            // but a 0.3px yellow sliver is indistinguishable from no highlight
            // at all. Widen the selected box to a minimum apparent size (and
            // let the label gate below see the widened projection). Slight
            // overlap of neighbors is acceptable for a selection marker.
            if (isSelected && projected > 0 && projected < MinSelectedNodePixels)
            {
                width *= MinSelectedNodePixels / projected;
                projected = MinSelectedNodePixels;
            }

            int? selectedBranch = _selectedNode?.BranchIndex;
            bool isDifferentTree = selectedBranch.HasValue && node.BranchIndex != selectedBranch.Value;
            Color boxColor = RestingBoxColor(node, isSelected);

            // A HOLE / artifact (a deleted slot) renders as a translucent "ghost" box so
            // the slot reads as a visible gap rather than a normal solid node — you see a
            // hole where the node was. Selection keeps a yellow tint; otherwise a dim warm
            // grey. Drawn translucent so it routes into the transparent-model pass below.
            if (node.IsHole)
            {
                const byte holeAlpha = 64;
                boxColor = isSelected
                    ? Color.FromArgb(holeAlpha, 255, 255, 0)
                    : Color.FromArgb(holeAlpha, 130, 120, 110);
            }

            // Outside an Alt+click isolated branch (D492): partly transparent, so it
            // routes into the transparent-model pass below, and kept from the hit tests.
            bool fadedByIsolation = IsFadedByIsolation(node);
            if (fadedByIsolation)
            {
                boxColor = IsolationFadedBoxColor(isSelected);
            }

            double boxH;
            if (rowHeights != null && rowHeights.TryGetValue(renderDepth, out double minH))
            {
                boxH = minH;
            }
            else
            {
                boxH = Math.Min(BoxHeight, width);
            }

            // Shorten from top down: Keep the bottom fixed (closest to parent).
            // Original Y (center) corresponds to BoxHeight (full height).
            // If boxH is smaller, the center must move down by half the difference.
            // New Bottom = (Y - Shift) - boxH/2 = Y - (MaxH - boxH)/2 - boxH/2 = Y - MaxH/2 + boxH/2 - boxH/2 = Y - MaxH/2.
            // This preserves the bottom edge position relative to the grid.
            if (boxH < BoxHeight)
            {
                y -= (BoxHeight - boxH) / 2.0;
            }

            // Every box keeps the same depth — selection is shown by color
            // (yellow) and the MinSelectedNodePixels widening, never by a depth
            // protrusion.
            double boxD = BoxDepth;

            // A note of the surface is not a node and gets no box and no label (D515). The
            // edge to it ends in a small sphere, the click target of D515's first amendment,
            // resting where the box's bottom would be; the edge runs into its centre.
            bool asSurfaceSphere = IsSurfaceNoteNode(node);
            GeometryModel3D box;
            if (asSurfaceSphere)
            {
                double radius = _surfaceSphereRadius; // one size for every note (D515 third amendment)
                y = y - boxH / 2.0 + radius;
                box = CreateSphere(x, y, z, radius, boxColor);
            }
            else
            {
                box = CreateBox(x, y, z, width, boxH, boxD, boxColor);
            }

            // Add to appropriate list based on transparency
            if (_currentOpaqueModels != null && _currentTransparentModels != null)
            {
                if (boxColor.A < 255)
                {
                    _currentTransparentModels.Add(box);
                }
                else
                {
                    _currentOpaqueModels.Add(box);
                }
            }
            else
            {
                // Fallback: add directly to scene (shouldn't happen)
                sceneModel.Children.Add(box);
            }

            _nodeByModel[box] = node;
            _nodeCenter[node] = new Point3D(x, y, z);
            _nodeWidth[node] = width;

            // Always attempt labels when uniform row font sizes exist — the Viewbox
            // will scale the text to fit inside small nodes.
            if (includeLabels && projected >= NodePixelThreshold && !asSurfaceSphere)
            {
                // Show labels for focused tree OR when transparency slider is at zero (no transparency applied).
                // Never label a HOLE: it is an empty placeholder, not a named node, and the
                // slot could hold any of several components — showing the deleted node's old
                // name would be misleading (and is what made deleted nodes look like they
                // "reappeared" on re-render).
                bool showLabel = (!FadesBesideSelectedBranch(node) || _transparencyLevel == 0.0) && !node.IsHole;

                if (showLabel)
                {
                    // Determine label text: use Name if available, otherwise use hierarchical path
                    string labelText;
                    if (node == _rootNode && _composition != null)
                    {
                        // Root node always shows "Composition: [title]"
                        labelText = $"Composition: {_composition.Title}";
                    }
                    else if (!string.IsNullOrWhiteSpace(node.Name))
                    {
                        labelText = node.Name;
                    }
                    else
                    {
                        // Fall back to hierarchical path if no name
                        labelText = hierarchicalPath;
                    }

                    double? uniformFontSize = null;
                    if (rowFontSizes != null && rowFontSizes.TryGetValue(renderDepth, out double fs))
                    {
                        uniformFontSize = fs;
                    }

                    double frontFaceZ = z + (boxD / 2) + 0.01; // Slight offset to prevent z-fighting with box face
                    AddTextLabelAtLeftEnd(x, y, frontFaceZ, labelText, width, node, boxH, uniformFontSize);
                }
            }

            double nodeLeft = x - (width / 2);
            double nodeRight = x + (width / 2);

            int normalChildIdx = 0;
            int lateralChildIdx = 0;
            foreach (var child in node.Children)
            {
                string childPath;
                bool isLateral = child.BranchIndex != node.BranchIndex;
                if (isLateral)
                {
                    childPath = $"{hierarchicalPath}:{lateralChildIdx}";
                    lateralChildIdx++;
                }
                else
                {
                    normalChildIdx++;
                    childPath = $"{hierarchicalPath}.{normalChildIdx}";
                }

                bool isChildLateralTransform = child.BranchIndex != node.BranchIndex;
                // D507, D597: a lateral branch stands on its parent's level, except a branch of
                // the root, of the Cantus or of one of its sections, which stands above it.
                int childRenderDepthVisual = renderDepth + LevelsAboveParent(child);
                bool childOnParentLevel = childRenderDepthVisual == renderDepth;
                double childY = childOnParentLevel
                ? y
                : GetRowY(rowYPositions, childRenderDepthVisual);

                // Look up child height to adjust its Y position (same top-down shortening logic)
                double childBoxH = BoxHeight;
                double childBaseWidth = (double)child.Length * timeScale;
                double childWidth = childBaseWidth * widthScale;

                // Keep surface leaves visible: clamp a sub-pixel surface leaf's world width up
                // to the min drawn width, matching the clamp inside its own RenderNode. Without
                // this the connector below is gated out (childProjected < EdgePixelThreshold),
                // so a kept-but-narrow far-plane note would still lack its connector, leaving
                // the wide holes. Uses the child's OWN depth (childZ) for units-per-pixel.
                if (child.IsSurface && child.Children.Count == 0)
                {
                    double childZForClamp = DepthOf(child);
                    var (uxChild, _) = UnitsPerPixelAt(new Point3D(0, childY, childZForClamp));
                    double minLeafWorld = uxChild * NodePixelThreshold;
                    if (childWidth < minLeafWorld) childWidth = minLeafWorld;
                }

                if (rowHeights != null && rowHeights.TryGetValue(childRenderDepthVisual, out double childMinH))
                {
                    childBoxH = childMinH;
                }
                else
                {
                    childBoxH = Math.Min(BoxHeight, childWidth);
                }

                if (childBoxH < BoxHeight)
                {
                    childY -= (BoxHeight - childBoxH) / 2.0;
                }

                double childZ = DepthOf(child);
                ulong childAbsStart = absoluteStartFromRoot + child.Offset;
                double childProportion = (double)child.Length / (double)_rootNode!.Length;
                double childScaledAbsStart = (double)childAbsStart * timeScale * widthScale;
                double childLeft = childScaledAbsStart - scaledRootHalf;
                double childX = childLeft + (childWidth / 2);

                Color baseEdgeColor = isChildLateralTransform ? Colors.Orange : Color.FromRgb(160, 160, 160);
                Color edgeColor = baseEdgeColor;
                if (isDifferentTree)
                {
                    // Calculate alpha based on transparency slider
                    byte alpha = (byte)(255 * (1.0 - _transparencyLevel * 0.9)); // Max 90% transparency

                    // Match box transparency
                    if (isChildLateralTransform)
                    {
                        // Orange edges - use semi-transparent version
                        edgeColor = Color.FromArgb(alpha, 255, 165, 0);
                    }
                    else
                    {
                        // Gray edges - use semi-transparent lighter gray
                        edgeColor = Color.FromArgb(alpha, 200, 200, 200);
                    }
                }
                // D509 first amendment: a line of the path from a chosen note's node to the root.
                if (IsLitPathLine(node, child))
                {
                    edgeColor = PathToRootColor;
                }
                if (fadedByIsolation)
                {
                    // The connector leaving an isolated-out node fades with it (D492);
                    // inside the isolated branch every parent is shown, so its
                    // connectors are drawn as they are.
                    edgeColor = WithIsolationFade(baseEdgeColor);
                }

                double edgeStartX, edgeStartY, edgeStartZ;
                double edgeEndX, edgeEndY, edgeEndZ;

                if (childOnParentLevel)
                {
                    edgeStartX = x; edgeStartY = y; edgeStartZ = z - (boxD / 2) - EdgeGap;
                    edgeEndX = childX; edgeEndY = childY; edgeEndZ = childZ + (boxD / 2) + EdgeGap;
                }
                else
                {
                    edgeStartX = x; edgeStartY = y + (boxH / 2) + EdgeGap; edgeStartZ = z;
                    edgeEndX = childX; edgeEndY = childY - (childBoxH / 2) - EdgeGap; edgeEndZ = childZ;
                }

                // A note's sphere (D493 second amendment): the rod is aimed at the sphere's
                // centre and runs into it to that centre. The sphere is drawn first so the
                // rod ends exactly where it stands.
                bool childIsSphere = IsSurfaceNoteNode(child) && !isChildLateralTransform;
                if (childIsSphere)
                {
                    RenderNode(child, timeScale, widthScale, 0, nodeLeft, nodeRight, absoluteStartFromRoot, node.Length, y, childPath, node.BranchIndex, renderDepth, maxDepthFromRoot, includeLabels, rowHeights, rowFontSizes, rowYPositions);
                    if (!_nodeCenter.TryGetValue(child, out var sphereCentre)) continue;
                    edgeEndX = sphereCentre.X; edgeEndY = sphereCentre.Y; edgeEndZ = sphereCentre.Z;
                }

                var mid = new Point3D((edgeStartX + edgeEndX) / 2.0, (edgeStartY + edgeEndY) / 2.0, (edgeStartZ + edgeEndZ) / 2.0);
                double childProjected = ProjectedWidthPixels(childWidth, new Point3D(childX, childY, childZ));
                double edgeThicknessWorld = EdgeThicknessFor(node, child, mid, childProportion, projected, childProjected);

                if (projected >= EdgePixelThreshold && childProjected >= EdgePixelThreshold)
                {
                    var edge = CreateEdge(edgeStartX, edgeStartY, edgeStartZ, edgeEndX, edgeEndY, edgeEndZ, edgeThicknessWorld, edgeColor);

                    // Add edge to appropriate list based on transparency
                    if (_currentOpaqueModels != null && _currentTransparentModels != null)
                    {
                        if (edgeColor.A < 255)
                        {
                            _currentTransparentModels.Add(edge);
                        }
                        else
                        {
                            _currentOpaqueModels.Add(edge);
                        }
                    }
                    else
                    {
                        sceneModel.Children.Add(edge);
                    }
                }

                if (!childIsSphere)
                    RenderNode(child, timeScale, widthScale, 0, nodeLeft, nodeRight, absoluteStartFromRoot, node.Length, y, childPath, node.BranchIndex, renderDepth, maxDepthFromRoot, includeLabels, rowHeights, rowFontSizes, rowYPositions);
            }
        }

        /// <summary>Fewest pixels a label's picture is drawn with, on its shorter side.</summary>
        private const double MinLabelPixels = 8.0;

        /// <summary>Most pixels a label's picture is drawn with, on its longer side.</summary>
        private const double MaxLabelPixels = 5000.0;

        /// <summary>
        /// The size in pixels of the picture a label's text is drawn into, for a label of
        /// <paramref name="worldWidth"/> by <paramref name="worldHeight"/> on its box. The
        /// picture is laid onto the label's place on the box, so it keeps that place's
        /// shape: when it must be drawn larger (a box thinner on screen than
        /// <see cref="MinLabelPixels"/>) or smaller (longer than
        /// <see cref="MaxLabelPixels"/>) than it shows, both sides change by the one
        /// factor. Changing one side alone stretched the letters wide on the thin boxes of
        /// a long piece (his report 2026-12-17, D591).
        /// </summary>
        internal static (double Width, double Height) LabelPixelSize(double worldWidth, double worldHeight, double ux, double uy)
        {
            double w = Math.Max(1e-9, worldWidth / Math.Max(ux, 1e-9));
            double h = Math.Max(1e-9, worldHeight / Math.Max(uy, 1e-9));
            double grow = Math.Max(1.0, MinLabelPixels / Math.Min(w, h));
            w *= grow; h *= grow;
            double shrink = Math.Min(1.0, MaxLabelPixels / Math.Max(w, h));
            return (w * shrink, h * shrink);
        }

        /// <summary>
        /// The label's plate, <paramref name="plateWidth"/> by <paramref name="height"/>,
        /// centred on the origin. The middle <paramref name="textWidth"/> shows the whole
        /// picture of the text; the two ends show the picture's left and right edge, the
        /// plate's colour, so the plate looks as one piece in every colour its label takes
        /// (D591).
        /// </summary>
        internal static MeshGeometry3D LabelPlateMesh(double plateWidth, double textWidth, double height)
        {
            var mesh = new MeshGeometry3D();
            double top = height / 2, bottom = -height / 2;
            void Quad(double left, double right, double uLeft, double uRight)
            {
                int i = mesh.Positions.Count;
                mesh.Positions.Add(new Point3D(left, bottom, 0)); mesh.TextureCoordinates.Add(new Point(uLeft, 1));
                mesh.Positions.Add(new Point3D(right, bottom, 0)); mesh.TextureCoordinates.Add(new Point(uRight, 1));
                mesh.Positions.Add(new Point3D(right, top, 0)); mesh.TextureCoordinates.Add(new Point(uRight, 0));
                mesh.Positions.Add(new Point3D(left, top, 0)); mesh.TextureCoordinates.Add(new Point(uLeft, 0));
                mesh.TriangleIndices.Add(i); mesh.TriangleIndices.Add(i + 1); mesh.TriangleIndices.Add(i + 2);
                mesh.TriangleIndices.Add(i); mesh.TriangleIndices.Add(i + 2); mesh.TriangleIndices.Add(i + 3);
            }
            double plateHalf = plateWidth / 2, textHalf = Math.Min(textWidth, plateWidth) / 2;
            bool ends = plateHalf - textHalf > plateWidth * 1e-6;
            if (ends) Quad(-plateHalf, -textHalf, 0, 0);
            Quad(-textHalf, textHalf, 0, 1);
            if (ends) Quad(textHalf, plateHalf, 1, 1);
            return mesh;
        }

        private double ProjectedWidthPixels(double worldWidth, Point3D center)
        {
            var (ux, _) = UnitsPerPixelAt(center);
            return worldWidth / Math.Max(ux, 1e-9);
        }

        private void ClearLabelVisuals()
        {
            if (viewport == null || _labelVisuals.Count == 0)
            {
                _labelContainerByNode.Clear();
                return;
            }
            foreach (var v in _labelVisuals)
            {
                try { viewport.Children.Remove(v); } catch { }
            }
            _labelVisuals.Clear();
            _labelContainerByNode.Clear();
        }

        private void AddTextLabelAtLeftEnd(double centerX, double y, double frontZ, string text, double boxWidth, DeepStructureNode node, double boxHeight, double? uniformFontSize = null)
        {
            // Ensure label doesn't disappear if box is very small.
            // Minimum label height relative to full box height keeps text legible,
            // but never exceed the actual box height so the label stays within bounds.
            double effectiveLabelHeight = Math.Min(boxHeight, Math.Max(boxHeight * 0.6, BoxHeight * 0.4));

            double maxLabelWidth = boxWidth * 0.8;
            double labelHeight = effectiveLabelHeight;
            double labelWidth = Math.Min(boxWidth, Math.Max(0.05, maxLabelWidth));

            var (ux, uy) = UnitsPerPixelAt(new Point3D(centerX, y, frontZ));

            double fontSize;
            if (uniformFontSize.HasValue)
            {
                fontSize = uniformFontSize.Value;
            }
            else
            {
                // Legacy behavior: Maximize height (Viewbox handles width constraint automatically by shrinking if needed)
                var (_, platePixelHeight) = LabelPixelSize(labelWidth, labelHeight, ux, uy);
                double fontSizeVal = Math.Max(6.0, platePixelHeight * 0.6);
                const double MaxFontSize = 1000.0;
                fontSize = Math.Min(fontSizeVal, MaxFontSize);
            }

            var textBlock = new TextBlock
            {
                Text = text,
                FontSize = fontSize,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.Black,
                Background = Brushes.Transparent,
                TextAlignment = TextAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Padding = new Thickness(2, 1, 2, 1),
                TextWrapping = TextWrapping.NoWrap,
                SnapsToDevicePixels = true,
                UseLayoutRounding = true,
                IsHitTestVisible = false
            };

            // D591: the picture the text is drawn into holds the text only, as wide as the
            // text is when it fills the label's height; the rest of the plate takes the
            // colour of the picture's edge. A picture as wide as a long box's plate ran past
            // the largest picture drawn and blurred when the camera came close.
            textBlock.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var natural = textBlock.DesiredSize;
            double textAspect = natural.Height > 0 ? natural.Width / natural.Height : 1.0;
            double textWidth = Math.Min(labelWidth, textAspect * labelHeight);
            var (pixelWidth, pixelHeight) = LabelPixelSize(textWidth, labelHeight, ux, uy);

            var material = new DiffuseMaterial { Brush = Brushes.White };
            Viewport2DVisual3D.SetIsVisualHostMaterial(material, true);

            var viewport2D = new Viewport2DVisual3D
            {
                Geometry = LabelPlateMesh(labelWidth, textWidth, labelHeight),
                Material = material
            };

            var transform = new Transform3DGroup();
            transform.Children.Add(new TranslateTransform3D(centerX, y, frontZ));
            viewport2D.Transform = transform;

            var container = new Border
            {
                Background = Brushes.White,
                BorderBrush = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                // The plate must not be what the pointer stands on: every redraw of the tree
                // replaces the plates, and WPF sends a press to the element the pointer last
                // stood on, gone or not, so the second press of a double-click was lost (D19
                // sixth amendment). A click on a plate is found by HitTestLabelNode.
                IsHitTestVisible = false,
                Width = pixelWidth,
                Height = pixelHeight,
                Child = new Viewbox
                {
                    Stretch = Stretch.Uniform,
                    // Allow both up and down scaling so small nodes still render
                    // text at the uniform row font size, shrunk to fit their box.
                    StretchDirection = StretchDirection.Both,
                    Child = textBlock
                }
            };

            viewport2D.Visual = container;
            viewport.Children.Add(viewport2D);
            _labelVisuals.Add(viewport2D);
            _labelToNodeMap[viewport2D] = node;
            _labelContainerByNode[node] = container;
            ApplyLabelSelectionStyle(node, container);
        }

        /// <summary>
        /// Recomputes the reprise-echo target (the source node to glow, and whether the
        /// repeat is a contrafactum) whenever the selection — or the click-vs-auto trigger
        /// behind it — changes. Cheap and idempotent: guarded so it only does real work
        /// when those inputs change, so it is safe to call once per label restyle and on
        /// every full re-render.
        ///
        /// Word-level focus glows on any trigger; structural (Unit / Phrase) focus glows
        /// only when <see cref="_repriseEchoAllowStructural"/> is set (a manual click).
        /// </summary>
        private void EnsureRepriseEchoCurrent()
        {
            if (ReferenceEquals(_repriseEchoComputedFor, _selectedNode)
                && _repriseEchoComputedAllowStructural == _repriseEchoAllowStructural)
                return;

            _repriseEchoComputedFor = _selectedNode;
            _repriseEchoComputedAllowStructural = _repriseEchoAllowStructural;
            _repriseEchoSourceNode = null;
            _repriseEchoSourceIsContrafactum = false;

            var sel = _selectedNode;
            if (sel == null)
                return;

            // At the structural levels the relationship is shown only on a manual click;
            // a word (the concrete leaf) shows it on any focus, including playback/arrows.
            bool isWord = sel.SourceNode is WordNode;
            if (!isWord && !_repriseEchoAllowStructural)
                return;

            var (source, isContrafactum) = FindCorrespondingSourceNode(sel);
            if (source != null && !ReferenceEquals(source, sel))
            {
                _repriseEchoSourceNode = source;
                _repriseEchoSourceIsContrafactum = isContrafactum;
            }
        }

        /// <summary>
        /// Given a focused node that lies within a repeat, returns the node at the same
        /// position within the repeat's SOURCE (and whether the repeat is a contrafactum).
        /// Climbs to the nearest enclosing repeat chant-unit, recording the child-index
        /// path, then walks the identical path down from the source unit — so a focused
        /// word maps to the source's corresponding word, a phrase to its source phrase,
        /// and the unit itself to the source unit. Returns (null, false) when the focus is
        /// not inside a repeat, the source can't be resolved, or the subtrees don't align.
        /// </summary>
        private (DeepStructureNode? source, bool isContrafactum) FindCorrespondingSourceNode(DeepStructureNode focused)
        {
            // Climb to the nearest enclosing repeat unit, recording the path of child
            // indices from the focused node up (indices[0] = focused's slot in its parent).
            var indices = new List<int>();
            var current = focused;
            ChantUnitNode? reprise = null;
            DeepStructureNode? repriseUnitDsn = null;
            while (current != null)
            {
                if (current.SourceNode is ChantUnitNode u && u.IsReprise)
                {
                    reprise = u;
                    repriseUnitDsn = current;
                    break;
                }
                var parent = current.Parent;
                if (parent == null)
                    break;
                int idx = parent.Children.IndexOf(current);
                if (idx < 0)
                    return (null, false);
                indices.Add(idx);
                current = parent;
            }

            if (reprise == null || repriseUnitDsn == null)
                return (null, false);

            var sourceUnitDsn = FindRepriseSourceNode(repriseUnitDsn, reprise);
            if (sourceUnitDsn == null)
                return (null, false);

            // Descend the source unit following the same indices (closest-to-unit first).
            var node = sourceUnitDsn;
            for (int i = indices.Count - 1; i >= 0; i--)
            {
                int idx = indices[i];
                if (idx < 0 || idx >= node.Children.Count)
                    return (null, false);   // subtrees don't line up
                node = node.Children[idx];
            }

            return (node, reprise.ContrafactumRepeat);
        }

        /// <summary>
        /// Finds the Navigator node holding the source unit of <paramref name="reprise"/>,
        /// among the repeat's unit-level siblings. Mirrors the timeline's reprise-partner
        /// resolution: the stamped <see cref="ChantUnitNode.RepriseSourceIndex"/> first,
        /// then a dynamic bookend fallback (exactly one other sibling of the same kind).
        /// </summary>
        private static DeepStructureNode? FindRepriseSourceNode(DeepStructureNode repriseDsn, ChantUnitNode reprise)
        {
            var parent = repriseDsn.Parent;
            if (parent == null)
                return null;

            var unitSiblings = parent.Children
                .Where(c => c.SourceNode is ChantUnitNode)
                .ToList();

            // 1. Stamped source index (the index among unit siblings).
            if (reprise.RepriseSourceIndex >= 0 && reprise.RepriseSourceIndex < unitSiblings.Count)
            {
                var stamped = unitSiblings[reprise.RepriseSourceIndex];
                if (!ReferenceEquals(stamped, repriseDsn))
                    return stamped;
            }

            // 2. Dynamic bookend: exactly one OTHER sibling shares the same kind.
            DeepStructureNode? only = null;
            foreach (var sibling in unitSiblings)
            {
                if (ReferenceEquals(sibling, repriseDsn))
                    continue;
                if (sibling.SourceNode is ChantUnitNode su && su.ChantLevelKind == reprise.ChantLevelKind)
                {
                    if (only != null)
                        return null;   // >1 match — ambiguous
                    only = sibling;
                }
            }
            return only;
        }

        private void ApplyLabelSelectionStyle(DeepStructureNode node, Border container)
        {
            EnsureRepriseEchoCurrent();

            bool isSelected = _selectedNode == node || _selectedNodes.Contains(node);
            bool isStaleWord = node.SourceNode is WordNode { IsSurfaceStale: true };

            // A node's selection / echo / stale state changes ONLY the label's fill
            // colour — never its geometry. The border is kept at zero in every state:
            // the label Border has a fixed size, so a thickness that grew with state
            // (0 → 2) ate into the content box and made the Viewbox shrink the text on
            // select. Holding the border at zero keeps the font steady, so only the
            // colour moves.
            container.BorderThickness = new Thickness(0);
            container.BorderBrush = Brushes.Transparent;

            // The label of an isolated-out node fades with its box (D492).
            container.Opacity = IsFadedByIsolation(node) ? IsolationFadeOpacity : 1.0;

            if (isSelected)
            {
                container.Background = new SolidColorBrush(Colors.Yellow);
            }
            else if (isStaleWord)
            {
                container.Background = new SolidColorBrush(Color.FromRgb(255, 232, 170));
            }
            else if (IsOnLitPath(node))
            {
                // D509 first amendment: a node between the chosen note's node and the root.
                container.Background = new SolidColorBrush(PathToRootColor);
            }
            else if (IsMadeWithSelection(node))
            {
                // D597: the phrase made from the selected section of the Cantus, or the
                // section the selected phrase was made from.
                container.Background = new SolidColorBrush(MadeWithSelectionColor);
            }
            else if (ReferenceEquals(node, _repriseEchoSourceNode))
            {
                // This node is the source of the currently-selected repeat. Glow it
                // lime green for a contrafactum repeat (same pitches, re-realized
                // rhythm), blue for a literal repeat. Yellow selection wins above.
                container.Background = _repriseEchoSourceIsContrafactum
                    ? new SolidColorBrush(Color.FromRgb(0xBD, 0xF2, 0x7A))  // lime
                    : new SolidColorBrush(Color.FromRgb(0x7E, 0xB6, 0xFF)); // blue
            }
            else if (_secondarySourceNodes.Contains(node))
            {
                // Light blue: marks the originator node whose material is being
                // replayed by the currently-highlighted reprise leaf. Yellow
                // selection always wins (handled by the branch above).
                container.Background = new SolidColorBrush(Color.FromRgb(173, 216, 230)); // LightBlue
            }
            else
            {
                container.Background = _cantusLine.Contains(node) ? new SolidColorBrush(CantusPlateColor) : Brushes.White;
            }
        }

        private void UpdateLabelSelectionHighlighting()
        {
            foreach (var kvp in _labelContainerByNode)
            {
                ApplyLabelSelectionStyle(kvp.Key, kvp.Value);
            }
        }

        private GeometryModel3D CreateBox(double centerX, double centerY, double centerZ, double width, double height, double depth, Color color)
        {
            var mesh = new MeshGeometry3D();
            double hw = width / 2, hh = height / 2, hd = depth / 2;
            Point3D v0 = new(centerX - hw, centerY - hh, centerZ - hd);
            Point3D v1 = new(centerX + hw, centerY - hh, centerZ - hd);
            Point3D v2 = new(centerX + hw, centerY + hh, centerZ - hd);
            Point3D v3 = new(centerX - hw, centerY + hh, centerZ - hd);
            Point3D v4 = new(centerX - hw, centerY - hh, centerZ + hd);
            Point3D v5 = new(centerX + hw, centerY - hh, centerZ + hd);
            Point3D v6 = new(centerX + hw, centerY + hh, centerZ + hd);
            Point3D v7 = new(centerX - hw, centerY + hh, centerZ + hd);

            mesh.Positions.Add(v0); mesh.Positions.Add(v1); mesh.Positions.Add(v2); mesh.Positions.Add(v3);
            mesh.Positions.Add(v5); mesh.Positions.Add(v4); mesh.Positions.Add(v7); mesh.Positions.Add(v6);
            mesh.Positions.Add(v4); mesh.Positions.Add(v0); mesh.Positions.Add(v3); mesh.Positions.Add(v7);
            mesh.Positions.Add(v1); mesh.Positions.Add(v5); mesh.Positions.Add(v6); mesh.Positions.Add(v2);
            mesh.Positions.Add(v3); mesh.Positions.Add(v2); mesh.Positions.Add(v6); mesh.Positions.Add(v7);
            mesh.Positions.Add(v4); mesh.Positions.Add(v5); mesh.Positions.Add(v1); mesh.Positions.Add(v0);

            // Winding order: counter-clockwise when viewed from outside → outward-pointing normals
            int[] indices = { 0, 2, 1, 0, 3, 2, 4, 6, 5, 4, 7, 6, 8, 10, 9, 8, 11, 10, 12, 14, 13, 12, 15, 14, 16, 18, 17, 16, 19, 18, 20, 22, 21, 20, 23, 22 };
            foreach (var index in indices) mesh.TriangleIndices.Add(index);

            var material = new DiffuseMaterial(new SolidColorBrush(color));
            return new GeometryModel3D(mesh, material) { BackMaterial = material };
        }

        private GeometryModel3D CreateEdge(double x1, double y1, double z1, double x2, double y2, double z2, double thickness, Color color)
        {
            var mesh = new MeshGeometry3D();
            double dx = x2 - x1, dy = y2 - y1, dz = z2 - z1;
            double length = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (length < 0.001) return new GeometryModel3D();

            double midX = (x1 + x2) / 2, midY = (y1 + y2) / 2, midZ = (z1 + z2) / 2;
            double radius = thickness / 2, halfLength = length / 2;
            int segments = 16;

            Point3D bottomCenter = new(0, -halfLength, 0), topCenter = new(0, halfLength, 0);
            var bottomRing = new Point3D[segments];
            var topRing = new Point3D[segments];
            for (int i = 0; i < segments; i++)
            {
                double angle = 2 * Math.PI * i / segments;
                double sx = radius * Math.Cos(angle), sz = radius * Math.Sin(angle);
                bottomRing[i] = new Point3D(sx, -halfLength, sz);
                topRing[i] = new Point3D(sx, halfLength, sz);
            }

            Vector3D edgeDir = new(dx / length, dy / length, dz / length);
            Vector3D yAxis = new(0, 1, 0);
            Vector3D rotAxis = Vector3D.CrossProduct(yAxis, edgeDir);
            double rotAxisLength = rotAxis.Length;
            Matrix3D transform = Matrix3D.Identity;
            if (rotAxisLength > 0.001)
            {
                rotAxis.Normalize();
                double cosAngle = Vector3D.DotProduct(yAxis, edgeDir);
                double angle = Math.Acos(Math.Clamp(cosAngle, -1.0, 1.0)) * 180.0 / Math.PI;
                var quaternion = new Quaternion(rotAxis, angle);
                transform.Rotate(quaternion);
            }
            else if (dy < 0)
            {
                transform.Rotate(new Quaternion(new Vector3D(1, 0, 0), 180));
            }

            var tb = transform.Transform(bottomCenter);
            var transformedBottomCenter = new Point3D(tb.X + midX, tb.Y + midY, tb.Z + midZ);
            var tt = transform.Transform(topCenter);
            var transformedTopCenter = new Point3D(tt.X + midX, tt.Y + midY, tt.Z + midZ);

            var transformedBottomRing = new Point3D[segments];
            var transformedTopRing = new Point3D[segments];
            for (int i = 0; i < segments; i++)
            {
                var pB = transform.Transform(bottomRing[i]);
                transformedBottomRing[i] = new Point3D(pB.X + midX, pB.Y + midY, pB.Z + midZ);

                var pT = transform.Transform(topRing[i]);
                transformedTopRing[i] = new Point3D(pT.X + midX, pT.Y + midY, pT.Z + midZ);
            }

            mesh.Positions.Add(transformedBottomCenter);
            for (int i = 0; i < segments; i++) mesh.Positions.Add(transformedBottomRing[i]);
            for (int i = 0; i < segments; i++) mesh.Positions.Add(transformedTopRing[i]);
            mesh.Positions.Add(transformedTopCenter);

            for (int i = 0; i < segments; i++)
            {
                int next = (i + 1) % segments;
                mesh.TriangleIndices.Add(0);
                mesh.TriangleIndices.Add(1 + next);
                mesh.TriangleIndices.Add(1 + i);
            }
            for (int i = 0; i < segments; i++)
            {
                int next = (i + 1) % segments;
                int bottom1 = 1 + i, bottom2 = 1 + next, top1 = 1 + segments + i, top2 = 1 + segments + next;
                mesh.TriangleIndices.Add(bottom1); mesh.TriangleIndices.Add(top1); mesh.TriangleIndices.Add(bottom2);
                mesh.TriangleIndices.Add(bottom2); mesh.TriangleIndices.Add(top1); mesh.TriangleIndices.Add(top2);
            }
            int topCenterIndex = 1 + 2 * segments;
            for (int i = 0; i < segments; i++)
            {
                int next = (i + 1) % segments;
                mesh.TriangleIndices.Add(topCenterIndex);
                mesh.TriangleIndices.Add(1 + segments + i);
                mesh.TriangleIndices.Add(1 + segments + next);
            }

            var material = new DiffuseMaterial(new SolidColorBrush(color));
            return new GeometryModel3D(mesh, material) { BackMaterial = material };
        }

        private async System.Threading.Tasks.Task RunTween(int durationMs, System.Action<double> onStep)
        {
            var tcs = new System.Threading.Tasks.TaskCompletionSource<bool>();
            int steps = Math.Max(1, durationMs / 15);
            int i = 0;
            var timer = new System.Windows.Threading.DispatcherTimer { Interval = System.TimeSpan.FromMilliseconds(15) };
            timer.Tick += (s, e) =>
            {
                i++;
                double t = Math.Min(1.0, i / (double)steps);
                double te = t < 0.5 ? 2 * t * t : -1 + (4 - 2 * t) * t;
                try { onStep(te); } catch { }
                if (t >= 1.0)
                {
                    timer.Stop();
                    tcs.TrySetResult(true);
                }
            };
            timer.Start();
            await tcs.Task;
        }

        /// <summary>The distance from which a box of this width spans four fifths of the view's
        /// width (FieldOfView is the horizontal angle: the view spans 2·d·tan(half) at depth d).</summary>
        private static double DistanceShowingWholeBox(PerspectiveCamera pcam, double boxWidth) =>
            boxWidth / (1.6 * Math.Tan(pcam.FieldOfView * Math.PI / 360.0));

        /// <summary>The farthest from a node that a double-click leaves the camera (D19 fifth
        /// amendment): a box wider than the view is from here (the root, the Cantus, a voice)
        /// runs off both sides of it, so that it too comes near.</summary>
        internal const double FarthestDoubleClickDistance = 8.0;

        /// <summary>How far from a box of this width a double-click brings the camera: where the
        /// whole box is seen, but never nearer than 3 units and never farther than
        /// <see cref="FarthestDoubleClickDistance"/>.</summary>
        private static double DoubleClickDistance(PerspectiveCamera pcam, double boxWidth) =>
            Math.Clamp(DistanceShowingWholeBox(pcam, boxWidth), 3.0, FarthestDoubleClickDistance);

        private async System.Threading.Tasks.Task AnimatePerpendicularDolly(PerspectiveCamera pcam, Point3D nodePos, double nodeWidth, Action? afterArrival)
        {
            // Phase 1: glide to a pose in front of the node, looking at it.
            // Routed through the unified camera glide so node focus moves exactly
            // like the Perspective / Orthographic transitions — one motion primitive, no jump.
            Point3D targetPos = nodePos + new Vector3D(0, 0, DoubleClickDistance(pcam, nodeWidth));
            await AnimateCameraTo(targetPos, nodePos, 420);

            afterArrival?.Invoke();

            // Phase 2: Expand tree horizontally after camera arrives
            if (_selectedNode != null && _cachedTimeScale.HasValue)
            {
                await AnimateTreeExpansionAsync(pcam, _selectedNode);
            }
        }

        /// <summary>
        /// Computes a perspective camera pose that frames the whole scene from the
        /// given view direction, by dollying back to the required distance
        /// (FOV 45, ~85% fill). Pure framing — geometry scale is never changed, so
        /// the resulting move is a clean dolly with nothing to pop. Returns
        /// ok=false when bounds aren't measurable yet (caller falls back to the
        /// snap fit; nothing is on screen to jump from in that case).
        /// </summary>
        private (bool ok, Point3D pos, Point3D lookAt) ComputeFramingTarget(Vector3D viewDir, Vector3D up)
        {
            if (viewport == null) return (false, default, default);
            var b = GetTotalBounds();
            if (b.IsEmpty) return (false, default, default);

            var center = new Point3D(b.X + b.SizeX / 2.0, b.Y + b.SizeY / 2.0, b.Z + b.SizeZ / 2.0);

            double vpW = viewport.ActualWidth, vpH = viewport.ActualHeight;
            double aspect = (vpW > 1 && vpH > 1) ? vpW / vpH : 16.0 / 9.0;
            const double fovDegrees = 45.0;
            double tanHalf = Math.Tan(fovDegrees * Math.PI / 180.0 / 2.0);
            const double fill = 0.85;

            var vd = viewDir; if (vd.LengthSquared < 1e-12) vd = new Vector3D(0, 0, -1); vd.Normalize();
            var right = Vector3D.CrossProduct(vd, up); if (right.LengthSquared < 1e-12) right = new Vector3D(1, 0, 0); right.Normalize();
            var trueUp = Vector3D.CrossProduct(right, vd); trueUp.Normalize();

            // Project the bounds' extents onto the two screen axes and the view axis.
            double horiz = Math.Abs(b.SizeX * right.X) + Math.Abs(b.SizeY * right.Y) + Math.Abs(b.SizeZ * right.Z);
            double vert = Math.Abs(b.SizeX * trueUp.X) + Math.Abs(b.SizeY * trueUp.Y) + Math.Abs(b.SizeZ * trueUp.Z);
            double depth = Math.Abs(b.SizeX * vd.X) + Math.Abs(b.SizeY * vd.Y) + Math.Abs(b.SizeZ * vd.Z);
            double halfDepth = depth / 2.0;

            double distForWidth = horiz / (2.0 * fill * tanHalf) + halfDepth;
            double distForHeight = (vert * aspect) / (2.0 * fill * tanHalf) + halfDepth;
            double dist = Math.Max(Math.Max(distForWidth, distForHeight), 3.0);

            return (true, center - vd * dist, center);
        }

        /// <summary>
        /// Ensures the viewport uses a PerspectiveCamera, converting in place from
        /// an orthographic one (same pose) if necessary. The Orthographic view runs
        /// its own camera type; every other pose runs this single perspective camera.
        /// Because <see cref="SwitchToOrthographicCamera"/> matched apparent scale
        /// at the pivot plane, the reverse swap here is visually seamless too.
        /// </summary>
        private void EnsurePerspectiveCamera()
        {
            if (viewport?.Camera is OrthographicCamera ocam)
            {
                viewport.Camera = new PerspectiveCamera
                {
                    Position = ocam.Position,
                    LookDirection = ocam.LookDirection.LengthSquared < 1e-12 ? new Vector3D(0, 0, -1) : ocam.LookDirection,
                    UpDirection = ocam.UpDirection.LengthSquared < 1e-12 ? new Vector3D(0, 1, 0) : ocam.UpDirection,
                    FieldOfView = 45.0
                };
            }
        }

        /// <summary>
        /// Swaps the perspective camera for an OrthographicCamera at the same pose.
        /// The frustum Width is chosen to equal the perspective camera's visible
        /// width at the pivot plane (WPF FieldOfView is horizontal), so geometry at
        /// the pivot distance keeps its exact on-screen size — no visual jump.
        /// </summary>
        private void SwitchToOrthographicCamera()
        {
            if (viewport?.Camera is not PerspectiveCamera pcam) return;

            var look = pcam.LookDirection;
            if (look.LengthSquared < 1e-12) look = new Vector3D(0, 0, -1);
            look.Normalize();
            double dist = Math.Abs(Vector3D.DotProduct(_pivot - pcam.Position, look));
            if (dist < 0.01) dist = 10.0;

            double fovRadians = Math.Max(1e-3, pcam.FieldOfView) * Math.PI / 180.0;
            viewport.Camera = new OrthographicCamera
            {
                Position = pcam.Position,
                LookDirection = pcam.LookDirection,
                UpDirection = pcam.UpDirection.LengthSquared < 1e-12 ? new Vector3D(0, 1, 0) : pcam.UpDirection,
                Width = 2.0 * dist * Math.Tan(fovRadians / 2.0)
            };
        }

        /// <summary>
        /// Gracefully glides the perspective camera to a target position + look
        /// target over <paramref name="durationMs"/>. The single entry point for
        /// jump-free view changes — it never teleports. Geometry is left untouched
        /// (no rescale), so only the camera moves and there is nothing to pop.
        /// Re-entrancy is gated by <see cref="_isExpandingTree"/>, which also
        /// blocks mouse camera input for the duration of the glide.
        /// </summary>
        private async System.Threading.Tasks.Task AnimateCameraTo(Point3D targetPos, Point3D lookAt, int durationMs = 400)
        {
            if (viewport?.Camera is not PerspectiveCamera pcam) return;
            if (_isExpandingTree) return;

            Point3D startPos = pcam.Position;
            Vector3D startLook = pcam.LookDirection;
            Vector3D targetLook = lookAt - targetPos;

            _isExpandingTree = true;
            try
            {
                await RunTween(durationMs, t =>
                {
                    pcam.Position = Lerp(startPos, targetPos, t);
                    pcam.LookDirection = new Vector3D(
                        startLook.X + (targetLook.X - startLook.X) * t,
                        startLook.Y + (targetLook.Y - startLook.Y) * t,
                        startLook.Z + (targetLook.Z - startLook.Z) * t);
                });

                // Land exactly on target; re-pivot future orbits about the new center.
                pcam.Position = targetPos;
                pcam.LookDirection = targetLook;
                _pivot = lookAt;
            }
            finally
            {
                _isExpandingTree = false;
            }
        }

        /// <summary>
        /// Schedules a single-click XY camera glide to <paramref name="node"/>, deferred
        /// by the system double-click interval so a double-click (which dollies in instead)
        /// pre-empts it. Each single click restarts the timer.
        /// </summary>
        private void ScheduleSingleClickTrack(DeepStructureNode node)
        {
            _pendingSingleClickNode = node;
            if (_singleClickTrackTimer == null)
            {
                _singleClickTrackTimer = new System.Windows.Threading.DispatcherTimer();
                _singleClickTrackTimer.Tick += (s, e) =>
                {
                    _singleClickTrackTimer!.Stop();
                    var n = _pendingSingleClickNode;
                    _pendingSingleClickNode = null;
                    if (n != null) TrackCameraToNode(n, CameraTrackDurationMs);
                };
            }
            _singleClickTrackTimer.Stop();
            uint dc = 0;
            try { dc = GetDoubleClickTime(); } catch { }
            _singleClickTrackTimer.Interval = System.TimeSpan.FromMilliseconds(dc > 0 ? dc : 500);
            _singleClickTrackTimer.Start();
        }

        /// <summary>
        /// Glides the camera across the XY plane at constant velocity (linear) so it
        /// faces <paramref name="node"/> head-on over <paramref name="durationMs"/>,
        /// preserving the current Z (view-axis) distance. Retargets in flight — a new node
        /// (held arrow keys, playback advance) restarts the linear move from wherever the
        /// camera currently is. No-op while a dolly/framing glide owns the camera, or
        /// when the node has no rendered center (LOD-culled).
        /// </summary>
        private void TrackCameraToNode(DeepStructureNode? node, int durationMs)
        {
            if (node == null || _isExpandingTree) return;
            if (viewport?.Camera is not PerspectiveCamera pcam) return;
            if (!_nodeCenter.TryGetValue(node, out var center)) return;

            // Pan in XY only; keep the camera's current Z so its view-axis distance is preserved.
            _trackTargetPos = new Point3D(center.X, center.Y, pcam.Position.Z);
            _trackTargetLook = center;
            _trackEaseInOut = false; // steady follow speed for held-arrow retargeting
            BeginCameraTrack(pcam, durationMs);
        }

        // Anything within this angle of the tree normal counts as "already facing
        // the tree" and is left untouched. It must clear the home view's built-in
        // downward tilt: FitTreeToView looks along (0,-0.1,-1), i.e. ~5.7° off the
        // (0,0,-1) normal. Without this dead-zone a pure pan — which keeps that
        // tilted look direction — would register as "angled" and the camera would
        // square up (and visibly swing an off-center tree) every time playback
        // started. ~8° leaves a safe margin above the 5.7° home tilt.
        private const double StraightenDeadZoneDeg = 8.0;

        /// <summary>
        /// Squares the view up to the tree: rotates the camera about
        /// <paramref name="node"/> so its look direction becomes the tree normal
        /// (0,0,-1) — fully head-on, both yaw AND pitch corrected. The rotation is
        /// a rigid orbit about the node, so the node keeps its on-screen position
        /// (it is NOT re-centered) and the camera-to-node distance is preserved.
        ///
        /// No-op when the view is already within <see cref="StraightenDeadZoneDeg"/>
        /// of the normal, which covers the slightly-tilted home view. A pure pan
        /// keeps that look direction, so it stays inside the dead-zone and the
        /// camera never moves just because playback started on an off-center tree;
        /// only a genuine orbit past the dead-zone triggers a (full) square-up.
        /// </summary>
        private void StraightenCameraToNode(DeepStructureNode? node, int durationMs)
        {
            if (node == null || _isExpandingTree) return;
            if (viewport?.Camera is not PerspectiveCamera pcam) return;
            if (!_nodeCenter.TryGetValue(node, out var pivot)) return;

            Vector3D look = pcam.LookDirection;
            if (look.LengthSquared < 1e-9) return;
            Vector3D lookUnit = look; lookUnit.Normalize();

            var normal = new Vector3D(0, 0, -1); // inward tree normal = fully head-on look
            double dot = Math.Max(-1.0, Math.Min(1.0, Vector3D.DotProduct(lookUnit, normal)));
            if (dot >= Math.Cos(StraightenDeadZoneDeg * Math.PI / 180.0)) return; // already facing the tree — leave it

            Vector3D axis = Vector3D.CrossProduct(lookUnit, normal);
            double angleDeg;
            if (axis.LengthSquared < 1e-12)
            {
                axis = new Vector3D(0, 1, 0); // looking along +Z: spin 180° about up
                angleDeg = 180.0;
            }
            else
            {
                axis.Normalize();
                angleDeg = Math.Acos(dot) * 180.0 / Math.PI;
            }

            var rot = new AxisAngleRotation3D(axis, angleDeg);
            // Orbit the camera position about the node, rotating the look vector by
            // the same rotation, so the node stays put on screen while the view
            // squares up fully to the normal (no residual yaw or pitch).
            Point3D targetPos = new RotateTransform3D(rot, pivot).Transform(pcam.Position);
            Vector3D targetDir = new RotateTransform3D(rot).Transform(look);

            _trackTargetPos = targetPos;
            _trackTargetLook = targetPos + targetDir; // look-AT point one view-vector ahead
            _trackEaseInOut = true; // glide the rotation: smooth accel + decel, no lurch
            BeginCameraTrack(pcam, durationMs);
        }

        // Cached horizontal extent of the rendered tree, used by the continuous
        // playback tracker so it doesn't walk all the geometry every frame. Stale
        // after any re-render; recomputed lazily on the next tracker call.
        private bool _trackBoundsValid;
        private double _trackBoundsLeft;
        private double _trackBoundsRight;

        /// <summary>
        /// Continuous playback follow-scroll. Called every frame from the piano
        /// roll's playback clock (NOT once per word) so the view glides along WITH
        /// the playhead instead of easing from one word's centre to the next.
        ///
        /// <paramref name="leaf"/> is the word leaf currently sounding;
        /// <paramref name="fractionWithinLeaf"/> (0..1) is how far the playhead has
        /// advanced through that leaf's time span, so the target is the actual
        /// sounding position inside the word, not just the word's centre.
        ///
        /// Behaviour:
        ///  • Pans in X ONLY (height, view-axis distance and look direction preserved — a pure
        ///    horizontal scroll), gliding a fixed fraction toward the target each
        ///    frame so the motion is continuous and the initial catch-up is smooth.
        ///  • CLAMPS the target to the tree's ends: near the finish the scroll stops
        ///    with the tree's right edge at the viewport edge and the highlight runs
        ///    on to the last node. No scroll at all when the whole tree fits.
        ///  • Yields while a tween (square-up / click glide / arrow follow) owns the
        ///    camera, then resumes once it lands.
        /// </summary>
        public void TrackPlaybackPosition(DeepStructureNode? leaf, double fractionWithinLeaf)
        {
            if (leaf == null || _isExpandingTree || !IsVisible) return;
            if (viewport?.Camera is not PerspectiveCamera pcam) return;
            if (_trackActive) return;            // a tween owns the camera — don't fight it
            if (!_cachedTimeScale.HasValue) return;
            if (!_nodeCenter.TryGetValue(leaf, out var center)) return;

            Vector3D look = pcam.LookDirection;
            if (look.LengthSquared < 1e-9) return;
            Vector3D lookUnit = look; lookUnit.Normalize();

            // The playhead's literal X inside the leaf's horizontal span.
            double f = Math.Clamp(fractionWithinLeaf, 0.0, 1.0);
            double width = (double)leaf.Length * _cachedTimeScale.Value;
            double playheadX = center.X + (f - 0.5) * width;

            // Tree extent (cached; recomputed once after each re-render).
            if (!_trackBoundsValid)
            {
                var b = GetTotalBounds();
                if (b.IsEmpty) return;
                _trackBoundsLeft = b.X;
                _trackBoundsRight = b.X + b.SizeX;
                _trackBoundsValid = true;
            }

            // Half the world width visible at the leaf's depth.
            double dist = Math.Abs(Vector3D.DotProduct(center - pcam.Position, lookUnit));
            double fovRad = Math.Max(1e-3, pcam.FieldOfView) * Math.PI / 180.0;
            double halfVisible = dist * Math.Tan(fovRad / 2.0);
            if (halfVisible <= 1e-6) return;

            // Whole tree fits across the viewport → never scroll; the highlight runs
            // to the end from wherever the view sits.
            if (_trackBoundsRight - _trackBoundsLeft <= 2.0 * halfVisible) return;

            // Centre the playhead, clamped so we never reveal empty space past either
            // end: minX pins the tree's left edge to the viewport's left edge, maxX
            // pins its right edge to the viewport's right edge.
            double minX = _trackBoundsLeft + halfVisible;
            double maxX = _trackBoundsRight - halfVisible;
            double targetX = Math.Clamp(playheadX, minX, maxX);

            // Glide a fixed fraction per frame: tracks the moving playhead tightly
            // while absorbing the initial catch-up and any tiny word-boundary step,
            // so the whole thing reads as one continuous scroll.
            const double FollowPerFrame = 0.30;
            double newX = pcam.Position.X + (targetX - pcam.Position.X) * FollowPerFrame;
            if (Math.Abs(newX - pcam.Position.X) < 1e-5) return; // already on target

            pcam.Position = new Point3D(newX, pcam.Position.Y, pcam.Position.Z);
            // Keep the orbit pivot under the view centre (look is ~level in X, so the
            // look-at X ≈ camera X) for sane mouse-orbit behaviour if grabbed mid-play.
            _pivot = new Point3D(newX + lookUnit.X * dist, _pivot.Y, _pivot.Z);
        }

        /// <summary>
        /// Starts (or retargets) the constant-velocity camera tween toward the
        /// already-set <see cref="_trackTargetPos"/>/<see cref="_trackTargetLook"/>.
        /// Shared by the XY follow (<see cref="TrackCameraToNode"/>) and the
        /// square-up rotation (<see cref="StraightenCameraToNode"/>).
        /// </summary>
        private void BeginCameraTrack(PerspectiveCamera pcam, int durationMs)
        {
            _trackStartPos = pcam.Position;
            _trackStartLook = pcam.LookDirection;
            _trackStartTime = DateTime.UtcNow;
            _trackDurationMs = Math.Max(1, durationMs);

            if (_trackTimer == null)
            {
                // Render priority (not the DispatcherTimer default of Background)
                // so the glide keeps ticking during playback, when repeated
                // RenderScene calls would otherwise starve a background timer and
                // the first tick could land past the full duration — a hard snap.
                _trackTimer = new System.Windows.Threading.DispatcherTimer(
                    System.Windows.Threading.DispatcherPriority.Render)
                {
                    Interval = System.TimeSpan.FromMilliseconds(15)
                };
                _trackTimer.Tick += CameraTrack_Tick;
            }
            if (!_trackActive)
            {
                _trackActive = true;
                _trackTimer.Start();
            }
        }

        private void CameraTrack_Tick(object? sender, EventArgs e)
        {
            // Yield the camera if a dolly/framing glide has taken over.
            if (_isExpandingTree || viewport?.Camera is not PerspectiveCamera pcam)
            {
                StopCameraTracking();
                return;
            }

            double elapsed = (DateTime.UtcNow - _trackStartTime).TotalMilliseconds;
            double t = Math.Min(1.0, elapsed / _trackDurationMs);

            double d;
            if (_trackEaseInOut)
            {
                // Ease-in-out (smooth accelerate then decelerate) — the square-up
                // rotation glides from rest to rest instead of lurching off at full
                // speed, which read as an instant jump.
                d = t < 0.5 ? 2 * t * t : -1 + (4 - 2 * t) * t;
            }
            else
            {
                // Velocity profile: constant velocity (linear in time) covering the first
                // 75% of the distance, then linear deceleration to zero over the last 25%.
                // Continuous velocity (1.25 -> 0); the constant phase ends at t = 0.6.
                if (t <= 0.6)
                {
                    d = 1.25 * t;
                }
                else
                {
                    double tau = (t - 0.6) / 0.4; // 0..1 across the ease-out
                    d = 0.75 + 0.5 * (tau - tau * tau / 2.0);
                }
            }

            Vector3D targetLook = _trackTargetLook - _trackTargetPos;
            pcam.Position = Lerp(_trackStartPos, _trackTargetPos, d);
            pcam.LookDirection = new Vector3D(
                _trackStartLook.X + (targetLook.X - _trackStartLook.X) * d,
                _trackStartLook.Y + (targetLook.Y - _trackStartLook.Y) * d,
                _trackStartLook.Z + (targetLook.Z - _trackStartLook.Z) * d);
            _pivot = _trackTargetLook;

            if (t >= 1.0)
            {
                pcam.Position = _trackTargetPos;
                pcam.LookDirection = targetLook;
                _pivot = _trackTargetLook;
                StopCameraTracking();
            }
        }

        private void StopCameraTracking()
        {
            _trackActive = false;
            _trackTimer?.Stop();
            _pendingSingleClickNode = null;
            _singleClickTrackTimer?.Stop();
        }

        /// <summary>
        /// Frames the whole scene from <paramref name="viewDir"/> with a graceful
        /// camera glide. Falls back to the instant <see cref="FitTreeToView"/> only
        /// when bounds aren't measurable yet (nothing on screen to jump from).
        /// </summary>
        private async System.Threading.Tasks.Task AnimateToFraming(Vector3D viewDir, Vector3D up)
        {
            if (viewport == null || _rootNode == null) return;
            if (viewport.ActualWidth < 1 || viewport.ActualHeight < 1) return;

            EnsurePerspectiveCamera();
            var (ok, pos, lookAt) = ComputeFramingTarget(viewDir, up);
            if (!ok) { FitTreeToView(); return; }
            await AnimateCameraTo(pos, lookAt, 400);
        }

        private System.Threading.Tasks.Task AnimateTreeExpansionAsync(PerspectiveCamera pcam, DeepStructureNode targetNode)
        {
            if (_rootNode == null || !_cachedTimeScale.HasValue) return System.Threading.Tasks.Task.CompletedTask;

            _isExpandingTree = true;
            double startTimeScale = _cachedTimeScale.Value;

            // Capture the pre-expansion ("home") proportions so Perspective / collapse can
            // always restore them. FitTreeToView normally records this, but it early-returns
            // without setting it when the viewport isn't measured yet or the bounds are empty
            // (common on first display) — and then both restore paths silently no-op, leaving
            // the tree stretched and the label text mis-proportioned. ??= keeps a real
            // FitTreeToView baseline when one exists; startTimeScale here is the unexpanded
            // scale (a prior expansion is guarded by _isExpandingTree, so we never capture an
            // already-stretched scale as "home").
            _initialTimeScale ??= startTimeScale;

            string labelText = targetNode.HierarchicalPath ?? "0";
            int labelLength = labelText.Length;

            double estimatedFontSize = BoxHeight * 0.6 * 100;
            double charWidthPixels = estimatedFontSize * 0.6;
            double labelWidthPixels = labelLength * charWidthPixels;

            double targetNodeWidthPixels = labelWidthPixels * 1.3;

            if (!_nodeCenter.TryGetValue(targetNode, out var nodeCenter))
            {
                _isExpandingTree = false;
                return System.Threading.Tasks.Task.CompletedTask;
            }

            var (ux, _) = UnitsPerPixelAt(nodeCenter);
            double targetNodeWidthWorld = targetNodeWidthPixels * ux;

            _targetTimeScale = targetNodeWidthWorld / targetNode.Length;

            if (startTimeScale >= _targetTimeScale)
            {
                _isExpandingTree = false;
                return System.Threading.Tasks.Task.CompletedTask;
            }

            int expansionSteps = 4;
            int currentStep = 0;
            var expansionTimer = new System.Windows.Threading.DispatcherTimer { Interval = System.TimeSpan.FromMilliseconds(75) };
            var tcs = new System.Threading.Tasks.TaskCompletionSource<bool>();

            expansionTimer.Tick += (s, e) =>
            {
                currentStep++;
                double t = Math.Min(1.0, currentStep / (double)expansionSteps);
                double te = t < 0.5 ? 2 * t * t : -1 + (4 - 2 * t) * t;

                try
                {
                    double currentTimeScale = startTimeScale + (_targetTimeScale - startTimeScale) * te;
                    _cachedTimeScale = currentTimeScale;

                    Point3D oldNodePos = _nodeCenter.ContainsKey(targetNode) ? _nodeCenter[targetNode] : new Point3D();

                    // Draw labels on every expansion step so text scales smoothly
                    // with the growing boxes, rather than staying hidden and popping
                    // in (already fitted) on the final step.
                    RenderScene(recalculateScale: false, includeLabels: true);

                    if (_nodeCenter.ContainsKey(targetNode))
                    {
                        Point3D newNodePos = _nodeCenter[targetNode];
                        Vector3D nodeDelta = newNodePos - oldNodePos;

                        pcam.Position += nodeDelta;
                        pcam.LookDirection = newNodePos - pcam.Position;

                        // Keep the orbit/dolly pivot locked onto the node as the
                        // expansion shifts its center. Without this, _pivot stays
                        // at the pre-expansion position and the first subsequent
                        // dolly re-aims LookDirection at that stale point — a
                        // violent angle swing to somewhere several nodes away.
                        _pivot = newNodePos;
                    }
                }
                catch { }

                if (t >= 1.0)
                {
                    expansionTimer.Stop();
                    _isExpandingTree = false;
                    tcs.TrySetResult(true);
                }
            };

            expansionTimer.Start();
            return tcs.Task;
        }

        /// <summary>
        /// Simultaneously animates the tree back to its initial proportions and the camera
        /// back to the position saved before the most recent auto-dolly. Called by the
        /// background-click handler after a double-click focus dolly.
        /// </summary>
        private async System.Threading.Tasks.Task AnimateReturnToInitialAsync(
            Point3D targetPos, Vector3D targetLook, Point3D targetPivot)
        {
            if (viewport?.Camera is not PerspectiveCamera pcam) return;
            if (!_initialTimeScale.HasValue || !_cachedTimeScale.HasValue) return;
            if (_isExpandingTree) return;

            double startTimeScale = _cachedTimeScale.Value;
            double endTimeScale = _initialTimeScale.Value;
            Point3D startPos = pcam.Position;
            Vector3D startLook = pcam.LookDirection;

            const int durationMs = 420;
            const int steps = 16;
            int currentStep = 0;
            _isExpandingTree = true;

            var tcs = new System.Threading.Tasks.TaskCompletionSource<bool>();
            var timer = new System.Windows.Threading.DispatcherTimer
            {
                Interval = System.TimeSpan.FromMilliseconds(durationMs / steps)
            };

            timer.Tick += (s, e) =>
            {
                currentStep++;
                double t = Math.Min(1.0, currentStep / (double)steps);
                double te = t < 0.5 ? 2 * t * t : -1 + (4 - 2 * t) * t; // ease in-out

                _cachedTimeScale = startTimeScale + (endTimeScale - startTimeScale) * te;
                pcam.Position = Lerp(startPos, targetPos, te);
                pcam.LookDirection = new Vector3D(
                    startLook.X + (targetLook.X - startLook.X) * te,
                    startLook.Y + (targetLook.Y - startLook.Y) * te,
                    startLook.Z + (targetLook.Z - startLook.Z) * te);

                RenderScene(recalculateScale: false, includeLabels: true);

                if (t >= 1.0)
                {
                    timer.Stop();
                    _cachedTimeScale = endTimeScale;
                    pcam.Position = targetPos;
                    pcam.LookDirection = targetLook;
                    _pivot = targetPivot;
                    _isExpandingTree = false;
                    RenderScene(recalculateScale: false);
                    tcs.TrySetResult(true);
                }
            };

            timer.Start();
            await tcs.Task;
        }

        private int CountNodes(DeepStructureNode node) => 1 + node.Children.Sum(CountNodes);

        private static void CollectBranchIndices(DeepStructureNode node, HashSet<int> indices)
        {
            indices.Add(node.BranchIndex);
            foreach (var child in node.Children)
                CollectBranchIndices(child, indices);
        }

        /// <summary>True from the edge-on view's button until the face-on view's: which Height and
        /// Depth settings are in force. What a click does never depends on it.</summary>
        private bool _isTreesMode;

        private void SetViewToggles(bool trees, bool ortho, bool perspective)
        {
            if (trees == _isTreesMode)
            {
                _isTreesMode = trees;
                return;
            }

            // Save the outgoing view's Height/Depth pair, then recall the
            // incoming view's remembered pair.
            if (_isTreesMode)
            {
                _treesHeightFactor = _edgeHeightFactor;
                _treesDepthFactor = _branchDepthFactor;
            }
            else
            {
                _perspectiveHeightFactor = _edgeHeightFactor;
                _perspectiveDepthFactor = _branchDepthFactor;
            }

            _isTreesMode = trees;

            ApplyViewSliders(
                trees ? _treesHeightFactor : _perspectiveHeightFactor,
                trees ? _treesDepthFactor : _perspectiveDepthFactor);
        }

        /// <summary>
        /// Sets the Height/Depth sliders (and their factors) to a recalled pair,
        /// re-rendering once instead of once per slider tick.
        /// </summary>
        private void ApplyViewSliders(double heightFactor, double depthFactor)
        {
            bool changed = Math.Abs(heightFactor - _edgeHeightFactor) > 1e-9
                        || Math.Abs(depthFactor - _branchDepthFactor) > 1e-9;

            _isRecallingViewSliders = true;
            try
            {
                if (sliderEdgeHeight != null) sliderEdgeHeight.Value = heightFactor * 100.0;
                if (sliderBranchDepth != null) sliderBranchDepth.Value = depthFactor * 100.0;
            }
            finally
            {
                _isRecallingViewSliders = false;
            }

            _edgeHeightFactor = heightFactor;
            _branchDepthFactor = depthFactor;

            if (changed && _rootNode != null)
                RenderScene(recalculateScale: false);
        }

        private void Viewport_MouseEnter(object sender, MouseEventArgs e)
        {
            _mouseOverViewport = true;
            UpdateRotateViewIcon();
        }

        private void Viewport_MouseLeave(object sender, MouseEventArgs e)
        {
            _mouseOverViewport = false;

            // Treat leaving the viewport as button release
            if (_isRotating || _isPanning || _isDollying || _lmbDown || _rmbDown || _mmbDown)
            {
                _isRotating = _isPanning = _isDollying = false;
                _lmbDown = _rmbDown = _mmbDown = false;
                if (Mouse.Captured == viewport) Mouse.Capture(null);
            }

            UpdateRotateViewIcon();
        }

        private void DeepStructureControl_MouseLeave(object sender, MouseEventArgs e)
        {
            if (_mouseOverViewport)
            {
                _mouseOverViewport = false;
                UpdateRotateViewIcon();
            }
        }

        /// <summary>
        /// Updates the rotate-view icon color based on interaction state:
        /// - Gray when mouse is outside the viewport
        /// - White when mouse is over the viewport
        /// - Highlight (LightTeal) when LMB is held (from press through drag)
        /// </summary>
        private void UpdateRotateViewIcon()
        {
            if (rotateViewIcon == null) return;

            if (_lmbDown)
            {
                rotateViewIcon.Stroke = (SolidColorBrush)FindResource("LightTealBrush");
            }
            else if (_mouseOverViewport)
            {
                rotateViewIcon.Stroke = Brushes.White;
            }
            else
            {
                rotateViewIcon.Stroke = RotateIconPassiveBrush;
            }
        }

        private void CenterSceneOnScreen()
        {
            if (viewport?.Camera == null) return;
            var bounds = SceneGeometryBounds();
            if (bounds.IsEmpty) return;

            double centerX = bounds.X + bounds.SizeX / 2.0;
            double minY = bounds.Y;
            double maxY = bounds.Y + bounds.SizeY;
            double centerY = (minY + maxY) / 2.0;
            double centerZ = bounds.Z + bounds.SizeZ / 2.0;

            if (viewport.Camera is OrthographicCamera ocam)
            {
                var dir = ocam.LookDirection; if (dir.LengthSquared < 1e-12) dir = new Vector3D(0, 0, -1);
                dir.Normalize();
                double back = 10.0;
                var center = new Point3D(centerX, centerY, centerZ);
                ocam.Position = center - dir * back;
                ocam.LookDirection = center - ocam.Position;
                _pivot = center;
            }
            else if (viewport.Camera is PerspectiveCamera pcam)
            {
                var center = new Point3D(centerX, centerY, centerZ);
                _pivot = center;
                var dir = pcam.LookDirection; if (dir.LengthSquared < 1e-12) dir = new Vector3D(0, 0, -1);
                double dist = dir.Length;
                dir.Normalize();
                pcam.Position = center - dir * dist;
                pcam.LookDirection = center - pcam.Position;
            }
        }

        /// <summary>
        /// Positions the camera so the entire tree fits within the viewport.
        /// Uses a bounds-based approach: render with a fixed timeScale, measure actual
        /// geometry via <see cref="GetBounds"/>, then compute the exact camera distance
        /// required to frame those bounds with margin.
        /// </summary>
        private void FitTreeToView()
        {
            _wheelDollyTargetNode = null; // reframing ends any wheel-dolly gesture
            if (_rootNode == null)
            {
                RenderScene();
                return;
            }
            if (viewport == null || viewport.ActualWidth < 1 || viewport.ActualHeight < 1)
                return;

            _sceneTransform.Children.Clear();

            double vpW = viewport.ActualWidth;
            double vpH = viewport.ActualHeight;
            double aspect = vpW / vpH;
            double fovDegrees = 45.0;
            double halfFov = (fovDegrees * Math.PI / 180.0) / 2.0;
            double tanHalf = Math.Tan(halfFov);

            // Fraction of viewport the content should fill (leave margin)
            double fillFraction = 0.85;

            // ── Pass 1: Render with a fixed, known timeScale ──────────────────
            // Choose a timeScale that maps the root node to a convenient world width.
            // The exact value doesn't matter — we'll measure and adjust.
            double referenceWorldWidth = 10.0; // arbitrary reference width in world units
            double pass1TimeScale = referenceWorldWidth / _rootNode.Length;

            // Set _rootWidthRatio to 1.0 so RenderScene doesn't further scale it
            _rootWidthRatio = 1.0;
            _cachedTimeScale = pass1TimeScale;
            // Every scale this fit computes (pass 1, final, fine-tune) is for the
            // current root, so the cached-scale validity length updates here once.
            _cachedTimeScaleRootLength = _rootNode.Length;

            // Place camera far back so nothing is clipped during measurement
            var tempCamera = new PerspectiveCamera
            {
                Position = new Point3D(0, 10, 200),
                LookDirection = new Vector3D(0, -0.1, -1),
                UpDirection = new Vector3D(0, 1, 0),
                FieldOfView = fovDegrees
            };
            viewport.Camera = tempCamera;

            // Enable labels to include them in bounds measurement
            RenderScene(recalculateScale: false, includeLabels: true);

            // ── Measure actual rendered bounds ────────────────────────────────
            var bounds = GetTotalBounds();
            if (bounds.IsEmpty)
                return;

            double bx = bounds.X + bounds.SizeX / 2.0;
            double by = bounds.Y + bounds.SizeY / 2.0;
            double bz = bounds.Z + bounds.SizeZ / 2.0;
            double bw = bounds.SizeX;  // full width
            double bh = bounds.SizeY;  // full height
            double bd = bounds.SizeZ;  // full depth

            var center = new Point3D(bx, by, bz);

            // ── Pass 2: Compute camera distance to frame bounds ───────────────
            // Camera looks along -Z from (center + (0,0,D)), where D is the
            // distance from the scene center.  The nearest geometry face is at
            // bz + bd/2, so effective distance to the near face = D - bd/2.
            //
            // For height: bh / fillFraction <= 2 * (D - bd/2) * tanHalf
            //   => D >= bh / (2 * fillFraction * tanHalf) + bd/2
            //
            // For width:  bw / fillFraction <= 2 * (D - bd/2) * tanHalf * aspect
            //   => D >= bw / (2 * fillFraction * tanHalf * aspect) + bd/2

            double halfDepth = bd / 2.0;

            // Updated for Horizontal FOV (WPF default):
            // visibleWidth = 2 * D * tanHalf.
            // distForWidth => bw / fill = 2 * (D-halfDepth) * tanHalf
            double distForWidth = bw / (2.0 * fillFraction * tanHalf) + halfDepth;

            // visibleHeight = visibleWidth / aspect
            // distForHeight => bh / fill = (2 * (D-halfDepth) * tanHalf) / aspect
            double distForHeight = (bh * aspect) / (2.0 * fillFraction * tanHalf) + halfDepth;

            double finalDistance = Math.Max(Math.Max(distForHeight, distForWidth), 3.0);

            _pivot = center;
            var camPos = new Point3D(bx, by, bz + halfDepth + finalDistance);
            // Point exactly at the center of the near face so the closest geometry
            // is never behind the camera.
            var lookTarget = new Point3D(bx, by, bz);

            var perspCamera = new PerspectiveCamera
            {
                Position = camPos,
                LookDirection = lookTarget - camPos,
                UpDirection = new Vector3D(0, 1, 0),
                FieldOfView = fovDegrees
            };
            viewport.Camera = perspCamera;

            // Recompute timeScale so WHOLE TREE (including labels/branches) fills fillFraction of visible width
            // Visible width at pivot distance D (Horizontal FOV):
            //   visibleW = 2 * D * tanHalf
            //   visibleH = visibleW / aspect
            //   targetTotalWidth = visibleW * fillFraction
            double visW = 2.0 * finalDistance * tanHalf;
            double visH = visW / aspect;

            // Calculate width expansion factor from Pass 1 results to avoid cropping lateral branches/labels
            // The measured bounds width 'bw' includes everything; referenceWorldWidth is just the root node
            double rootWidthPass1 = Math.Max(0.1, referenceWorldWidth);
            double widthRatio = Math.Max(1.0, bw / rootWidthPass1);

            double targetTotalWidth = visW * fillFraction;
            double targetRootWidth = targetTotalWidth / widthRatio;
            double finalTimeScale = targetRootWidth / _rootNode.Length;

            // Persist the calculated ratio so that subsequent interactions (dolly/pan) respect the total tree width
            _rootWidthRatio = fillFraction / widthRatio;

            _cachedTimeScale = finalTimeScale;
            RenderScene(recalculateScale: false);

            // ── Post-render fine-tune: verify the actual bounds still fit ──────
            var bounds2 = GetTotalBounds();
            if (!bounds2.IsEmpty)
            {
                double cx2 = bounds2.X + bounds2.SizeX / 2.0;
                double cy2 = bounds2.Y + bounds2.SizeY / 2.0;
                double cz2 = bounds2.Z + bounds2.SizeZ / 2.0;
                double w2 = bounds2.SizeX;
                double h2 = bounds2.SizeY;
                double d2 = bounds2.SizeZ;
                double halfD2 = d2 / 2.0;

                double dist2W = w2 / (2.0 * fillFraction * tanHalf) + halfD2;
                double dist2H = (h2 * aspect) / (2.0 * fillFraction * tanHalf) + halfD2;
                double dist2 = Math.Max(Math.Max(dist2H, dist2W), 3.0);

                center = new Point3D(cx2, cy2, cz2);
                _pivot = center;
                camPos = new Point3D(cx2, cy2, cz2 + halfD2 + dist2);
                perspCamera.Position = camPos;
                perspCamera.LookDirection = center - camPos;

                // Only re-render if distance changed significantly (avoids infinite loop)
                if (Math.Abs(dist2 - finalDistance) / Math.Max(finalDistance, 1.0) > 0.02)
                {
                    visW = 2.0 * dist2 * tanHalf;
                    visH = visW / aspect;
                    targetRootWidth = visW * fillFraction;
                    _cachedTimeScale = targetRootWidth / _rootNode.Length;
                    RenderScene(recalculateScale: false);
                }
            }

            // Record the proportions produced by this full fit so background-click and
            // Perspective can restore them after an auto-dolly expansion.
            _initialTimeScale = _cachedTimeScale;
        }

        /// <summary>
        /// The toolbar's face-on view button (⌖): shows the whole tree again — no isolation,
        /// no voice in focus (D492 second and third amendments) — and faces it. Recenter &amp;
        /// Face View on a node's menu faces the tree without this, keeping its node's focus.
        /// </summary>
        private void BtnFaceOrtho_Click(object sender, RoutedEventArgs e)
        {
            if (_rootNode != null) ShowWholeTree();
            FaceTheTree();
        }

        private void FaceTheTree()
        {
            if (_rootNode == null)
            {
                txtStatus.Text = "View: Perspective (no tree to display)";
                SetViewToggles(trees: false, ortho: false, perspective: true);
                return;
            }

            // Discard any pending restore snapshot — Perspective is its own definitive reset.
            _preDoubleClickSnapshot = null;
            StopCameraTracking(); // the framing glide owns the camera now

            // Snap tree proportions back to initial before computing the framing target,
            // so ComputeFramingTarget sees the correct (unexpanded) bounds.
            if (_initialTimeScale.HasValue && _cachedTimeScale.HasValue &&
                Math.Abs(_cachedTimeScale.Value - _initialTimeScale.Value) > 1e-9)
            {
                _cachedTimeScale = _initialTimeScale.Value;
                RenderScene(recalculateScale: false);
            }

            // Recall this view's Height/Depth pair BEFORE framing, so the glide
            // targets the geometry as it will actually be laid out.
            SetViewToggles(trees: false, ortho: false, perspective: true);

            // Graceful glide to the front-on framing pose (never snaps).
            // AnimateToFraming restores the perspective camera if the Orthographic
            // view left an orthographic one in place.
            _ = AnimateToFraming(new Vector3D(0, 0, -1), new Vector3D(0, 1, 0));

            txtStatus.Text = "View: Perspective (fit to screen)";
        }

        private async void BtnEdgeOrtho_Click(object sender, RoutedEventArgs e)
        {
            if (_rootNode == null)
            {
                txtStatus.Text = "View: Orthographic (no tree to display)";
                SetViewToggles(trees: true, ortho: false, perspective: false);
                return;
            }

            txtStatus.Text = "View: Orthographic";

            // Count distinct lateral branches (BranchIndex values) across all nodes
            var branchIndices = new HashSet<int>();
            CollectBranchIndices(_rootNode, branchIndices);
            string rootName = _treeRoot?.DisplayName ?? _rootNode.Name;
            txtNodeCount.Text = $"Trees: {branchIndices.Count} + root: {rootName}";

            SetViewToggles(trees: true, ortho: false, perspective: false);

            // Glide (perspective, one motion primitive) to the edge-on pose, then
            // swap to an orthographic camera scale-matched at the pivot so the swap
            // itself is invisible. The _isTreesMode re-check covers a Perspective
            // click landing while this glide was in flight.
            await AnimateToFraming(new Vector3D(-1, 0, 0), new Vector3D(0, 1, 0));
            if (_isTreesMode)
                SwitchToOrthographicCamera();
        }

        private void SliderTransparency_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            // Convert slider value (0-100) to transparency level (0.0-1.0)
            _transparencyLevel = e.NewValue / 100.0;

            // Re-render to apply new transparency level
            if (_rootNode != null)
            {
                RenderScene(recalculateScale: false);
            }
        }

        private void SliderEdgeHeight_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            // Convert slider value (0-100) to edge height factor (0.0-1.0)
            _edgeHeightFactor = e.NewValue / 100.0;

            // Re-render to apply new vertical separation
            if (_rootNode != null && !_isRecallingViewSliders)
            {
                RenderScene(recalculateScale: false);
            }
        }

        private void SliderBranchDepth_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            // Convert slider value (0-100) to branch depth factor (0.0-1.0)
            _branchDepthFactor = e.NewValue / 100.0;

            // Re-render to apply new horizontal tree separation
            if (_rootNode != null && !_isRecallingViewSliders)
            {
                RenderScene(recalculateScale: false);
            }
        }

        private void HelpButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_helpWindow == null || !_helpWindow.IsLoaded)
                {
                    _helpWindow = Zylafaun.Views.Help.HelpService.Show("navigator", Window.GetWindow(this));
                    _helpWindow.Closed += (_, __) => { _helpWindow = null; IsHelpOpen = false; };
                    IsHelpOpen = true;
                }
                else
                {
                    _helpWindow.Close();
                    IsHelpOpen = false;
                }
            }
            catch { }
        }

        public void Dolly(double units)
        {
            // Same axis-preserving dolly the mouse paths use (no pivot re-aim).
            // A dolly is always a real camera move — never a frustum/FOV zoom.
            if (viewport?.Camera is ProjectionCamera cam)
                DollyAlong(cam, units);
        }

        // ─────────────────────────────────────────────────────────────────────
        // Camera operations — the single source of truth for the navigator's
        // orbit / dolly math. Both projections take the same set: orbit around
        // the selection, view-plane moves (X/Y), and view-axis dollies (Z).
        //
        // USER RULING (2026-07-23, recorded in RULINGS.md — do not regress): every
        // camera action here is a DOLLY, a real movement of the camera through the
        // scene. None of them may be implemented as a zoom (a frustum/FOV/Width
        // change). This has been regressed to zoom twice; if you are a future
        // session reading the word "zoom" anywhere near this code, that word does
        // NOT describe the intended behavior of these operations. A true zoom is
        // planned as a SEPARATE, ADDITIONAL fourth degree of freedom (a dynamic
        // lens change added alongside the three dollies, as its own new operation)
        // — when it is built it must be a new method, never a rewrite of a dolly.
        //
        // Mouse handlers (HandleMouseMove, HandleMouseWheel) call these; they
        // mutate the live viewport.Camera and, where applicable, the orbit pivot
        // (_pivot). Callers own the surrounding concerns (gesture state,
        // e.Handled, _cachedTimeScale invalidation).
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>Orbits the camera (perspective or orthographic) around <paramref name="pivot"/> by mouse deltas (±0.25°/px).</summary>
        private static void OrbitCamera(ProjectionCamera cam, Point3D pivot, double dx, double dy)
        {
            var axisY = new Vector3D(0, 1, 0);
            var axisX = Vector3D.CrossProduct(cam.LookDirection, axisY);
            if (axisX.LengthSquared < 1e-12) axisX = new Vector3D(1, 0, 0); else axisX.Normalize();
            var rotY = new AxisAngleRotation3D(axisY, -dx * 0.25);
            var rotX = new AxisAngleRotation3D(axisX, dy * 0.25);
            var tY = new RotateTransform3D(rotY, pivot);
            var tX = new RotateTransform3D(rotX, pivot);
            cam.Position = tX.Transform(tY.Transform(cam.Position));
            // Rotate the look direction by the same rotation (orbit without re-centering).
            var originRotY = new RotateTransform3D(rotY);
            var originRotX = new RotateTransform3D(rotX);
            cam.LookDirection = originRotX.Transform(originRotY.Transform(cam.LookDirection));
        }

        /// <summary>
        /// Moves the camera in its view plane (screen X/Y) by mouse deltas — a
        /// lateral/vertical dolly, not a lens change. The scene follows the mouse.
        /// The pivot translates with the camera so the view-axis dolly clamp stays
        /// meaningful; the orbit target itself is re-resolved from the selection.
        /// </summary>
        private void MoveCameraInViewPlane(ProjectionCamera cam, double dx, double dy)
        {
            var right = Vector3D.CrossProduct(cam.LookDirection, cam.UpDirection);
            if (right.LengthSquared < 1e-12) right = new Vector3D(1, 0, 0); else right.Normalize();
            var up = cam.UpDirection; if (up.LengthSquared < 1e-12) up = new Vector3D(0, 1, 0); else up.Normalize();

            double scaleX, scaleY;
            if (cam is OrthographicCamera ocam)
            {
                // Pixel-true under parallel projection: one screen pixel = one
                // frustum-width fraction, regardless of distance.
                double vpW = Math.Max(1.0, viewport?.ActualWidth ?? 1.0);
                scaleX = scaleY = ocam.Width / vpW;
            }
            else
            {
                double dist = (_pivot - cam.Position).Length;
                scaleX = scaleY = 0.0025 * Math.Max(dist, 1.0);
            }

            var delta = (-right * dx * scaleX) + (up * dy * scaleY);
            cam.Position += delta;
            _pivot += delta;
        }

        /// <summary>Dollies the camera along its view axis from a vertical drag delta.</summary>
        private void DollyByDrag(ProjectionCamera cam, double dy)
        {
            double dist = (_pivot - cam.Position).Length;
            double move = -dy * 0.05 * Math.Max(dist, 1.0);
            DollyAlong(cam, move);
        }

        /// <summary>
        /// Dollies the camera from a mouse-wheel notch along the ray under the
        /// pointer, so the scene point under the pointer is what the camera
        /// approaches (or recedes from) and stays fixed at the pointer's screen
        /// position. Still a true dolly — a camera translation, never a lens
        /// change. The lateral component slides camera and pivot together (same
        /// pivot bookkeeping as MoveCameraInViewPlane); the forward component is
        /// the ordinary view-axis dolly, so fly-through is preserved. Under the
        /// orthographic projection the pointer ray is parallel to the view axis
        /// and this reduces to the plain view-axis dolly.
        /// </summary>
        private void DollyByWheel(ProjectionCamera cam, int wheelDelta, Point pointerPos)
        {
            if (cam is PerspectiveCamera pcam)
            {
                ResolveWheelDollyTarget(pointerPos);
                if (_wheelDollyTargetNode != null
                    && _nodeCenter.TryGetValue(_wheelDollyTargetNode, out var targetCenter)
                    && _nodeWidth.TryGetValue(_wheelDollyTargetNode, out var targetWorldWidth)
                    && DollyTowardTargetWithCentering(pcam, wheelDelta, targetCenter, targetWorldWidth))
                    return;

                // No node under the pointer where the gesture started: dolly along
                // the pointer's ray, so the scene point under the pointer holds its
                // screen position.
                if (TryGetPointerRayDirection(pcam, pointerPos, out var rayDir))
                {
                    double rayDist = (_pivot - cam.Position).Length;
                    double rayMove = (wheelDelta > 0 ? +1 : -1) * 0.08 * Math.Max(rayDist, 1.0);
                    var look = cam.LookDirection;
                    look.Normalize();
                    double axial = Vector3D.DotProduct(rayDir, look);
                    var slide = (rayDir - look * axial) * rayMove;
                    cam.Position += slide;
                    _pivot += slide;
                    DollyAlong(cam, rayMove * axial);
                    return;
                }
            }

            // Orthographic projection (the pointer ray is parallel to the view
            // axis) or degenerate geometry: the plain view-axis dolly.
            double dist = (_pivot - cam.Position).Length;
            DollyAlong(cam, (wheelDelta > 0 ? +1 : -1) * 0.08 * Math.Max(dist, 1.0));
        }

        /// <summary>
        /// Captures or keeps the node the wheel-dolly gesture is closing on. The
        /// target is hit-tested where the gesture STARTS and then held: the
        /// centering drift moves the node out from under the pointer, so
        /// re-hit-testing every notch would lose it. The gesture ends — and the
        /// next notch re-targets — when the pointer moves more than 8 px from
        /// where it captured, when the scene is rebuilt (the node leaves
        /// <c>_nodeCenter</c>), or when a mouse button starts another camera
        /// action. While no node is captured, each notch re-tests, so dollying
        /// into empty space picks up a node the moment one arrives under the
        /// pointer.
        /// </summary>
        private void ResolveWheelDollyTarget(Point pointerPos)
        {
            if (_wheelDollyTargetNode != null
                && Math.Abs(pointerPos.X - _wheelDollyPointerAnchor.X) <= 8.0
                && Math.Abs(pointerPos.Y - _wheelDollyPointerAnchor.Y) <= 8.0
                && _nodeCenter.ContainsKey(_wheelDollyTargetNode))
                return;

            _wheelDollyTargetNode = HitTestNodeOrLabel(pointerPos);
            _wheelDollyPointerAnchor = pointerPos;
            _wheelDollyPoseCaptured = false; // a new gesture captures a new start pose
        }

        /// <summary>
        /// One wheel notch of the targeted dolly. The whole gesture is one
        /// interpolation from the pose captured at its first notch to the END
        /// pose: camera on the tree-normal line through the target node, looking
        /// head-on along the normal, at the distance where the node's on-screen
        /// width is 80% of the viewport width. The interpolation parameter is
        /// the radial distance travelled toward the target, so screen-centering
        /// AND squaring-up to the tree normal are spread evenly over the travel
        /// and both complete exactly at the 80% distance, wherever the dolly
        /// started; dollying back out retraces the same path (receding straight
        /// along the start approach line once backed out past the start). Past
        /// the 80% distance the camera flies straight on through the node and
        /// out the far side (fly-through is required — never clamp at the
        /// target). Camera movement and rotation only — the focal length is
        /// never touched (the D19 ruling above). Returns false when the geometry
        /// is degenerate or the gesture began inside the 80% distance (nothing
        /// left to center or align); the caller falls back to the pointer-ray
        /// dolly.
        /// </summary>
        private bool DollyTowardTargetWithCentering(PerspectiveCamera pcam, int wheelDelta, Point3D target, double targetWorldWidth)
        {
            var look = pcam.LookDirection;
            if (look.LengthSquared < 1e-12 || targetWorldWidth < 1e-9) return false;
            look.Normalize();

            double tanHalf = Math.Tan(pcam.FieldOfView * Math.PI / 360.0);
            if (tanHalf < 1e-9) return false;
            double arrivalDist = DistanceShowingWholeBox(pcam, targetWorldWidth);

            var fromTarget = pcam.Position - target;
            double radius = fromTarget.Length;
            if (radius < 1e-6) return false;

            if (!_wheelDollyPoseCaptured)
            {
                _wheelDollyStartDirFromTarget = fromTarget / radius;
                _wheelDollyStartLook = look;
                _wheelDollyStartRadius = radius;
                _wheelDollyCentering = radius > arrivalDist + 1e-6;
                _wheelDollyPoseCaptured = true;
            }
            if (!_wheelDollyCentering) return false;

            double move = (wheelDelta > 0 ? +1 : -1) * 0.08 * Math.Max(radius, 1.0);

            if (radius <= arrivalDist + 1e-6)
            {
                // At or past the arrival distance: the pose is settled — fly
                // straight through the node and into the void.
                DollyAlong(pcam, move);
                return true;
            }

            // The tree's outward normal, taken on the side the gesture started
            // from (the same fixed tree normal StraightenCameraToNode squares up
            // to), so a view from behind the tree aligns to the back face rather
            // than swinging around to the front.
            var outwardNormal = new Vector3D(0, 0, _wheelDollyStartDirFromTarget.Z >= 0 ? 1 : -1);

            double newRadius = radius - move; // may pass 0 — that is the fly-through
            double t = Math.Clamp((_wheelDollyStartRadius - newRadius) / (_wheelDollyStartRadius - arrivalDist), 0.0, 1.0);

            var dirFromTarget = SlerpDirection(_wheelDollyStartDirFromTarget, outwardNormal, t);
            pcam.Position = target + dirFromTarget * newRadius;

            var newLook = SlerpDirection(_wheelDollyStartLook, -dirFromTarget, t);
            double axialDist = Vector3D.DotProduct(target - pcam.Position, newLook);
            if (axialDist > 0.05)
            {
                // Same bookkeeping as DollyAlong: the look vector's length is the
                // axial distance and the orbit pivot stays on the view axis.
                pcam.LookDirection = newLook * axialDist;
                _pivot = pcam.Position + newLook * axialDist;
            }
            else
            {
                pcam.LookDirection = newLook;
            }
            return true;
        }

        /// <summary>
        /// Interpolates between two unit vectors along the arc between them, at
        /// a constant angular rate in <paramref name="t"/> (0 gives <paramref name="a"/>,
        /// 1 gives <paramref name="b"/>).
        /// </summary>
        private static Vector3D SlerpDirection(Vector3D a, Vector3D b, double t)
        {
            double dot = Math.Clamp(Vector3D.DotProduct(a, b), -1.0, 1.0);
            double angle = Math.Acos(dot);
            if (angle < 1e-9) return a;
            double s = Math.Sin(angle);
            var v = a * (Math.Sin((1.0 - t) * angle) / s) + b * (Math.Sin(t * angle) / s);
            v.Normalize();
            return v;
        }

        /// <summary>
        /// Computes the unit world-space direction of the ray from the camera
        /// through the given viewport point. False when the viewport has no size
        /// or the camera vectors are degenerate.
        /// </summary>
        private bool TryGetPointerRayDirection(PerspectiveCamera pcam, Point pos, out Vector3D rayDir)
        {
            rayDir = default;
            double vpW = viewport?.ActualWidth ?? 0.0;
            double vpH = viewport?.ActualHeight ?? 0.0;
            if (vpW < 1.0 || vpH < 1.0) return false;

            var look = pcam.LookDirection;
            if (look.LengthSquared < 1e-12) return false;
            look.Normalize();
            var right = Vector3D.CrossProduct(look, pcam.UpDirection);
            if (right.LengthSquared < 1e-12) return false;
            right.Normalize();
            var up = Vector3D.CrossProduct(right, look);

            // WPF's PerspectiveCamera.FieldOfView is the HORIZONTAL field of view;
            // the vertical extent follows from the viewport's aspect ratio.
            double tanHalf = Math.Tan(pcam.FieldOfView * Math.PI / 360.0);
            double ndcX = (pos.X / vpW) * 2.0 - 1.0;
            double ndcY = 1.0 - (pos.Y / vpH) * 2.0;

            rayDir = look + right * (ndcX * tanHalf) + up * (ndcY * tanHalf * vpH / vpW);
            rayDir.Normalize();
            return true;
        }

        /// <summary>
        /// Core dolly: translate the camera along its CURRENT view direction by
        /// <paramref name="move"/> world units (forward positive) WITHOUT ever
        /// changing where it points. Crucially it does not re-aim at <c>_pivot</c>;
        /// re-aiming at a pivot that has drifted off the view ray (e.g. after a
        /// focus-dolly + tree-expansion) is what made the camera swing violently to
        /// a far, acute angle on the first dolly-back. Instead, while the pivot is
        /// still ahead it is re-projected onto the new view ray, so it stays valid
        /// for subsequent orbits and a stale pivot self-heals.
        ///
        /// FLY-THROUGH IS REQUIRED (user ruling 2026-07-23): the camera MUST be able
        /// to travel past the pivot and out the far side of the trees. Do not add a
        /// clamp that stops the camera at the pivot — that turns the dolly into a
        /// converging move-toward-a-point, which the user experiences as a zoom.
        /// Crossing is safe precisely because this method never re-aims at the
        /// pivot; once the pivot is reached or passed it is simply left at its
        /// world position (the next orbit re-resolves it from the selection).
        /// </summary>
        private void DollyAlong(ProjectionCamera cam, double move)
        {
            var dir = cam.LookDirection;
            if (dir.LengthSquared < 1e-12) dir = new Vector3D(0, 0, -1);
            dir.Normalize();

            double dist = (_pivot - cam.Position).Length;

            cam.Position += dir * move;

            double newDist = dist - move;
            if (newDist > 0.05)
            {
                // Pivot still ahead: keep it on the ray so orbit stays well-defined;
                // when it was already on-axis this leaves it fixed in world space
                // (normal dolly), and when it had drifted this snaps it back without
                // rotating.
                _pivot = cam.Position + dir * newDist;
                cam.LookDirection = dir * newDist;
            }
            else
            {
                // Reached or passed the pivot (fly-through). Leave _pivot at its
                // world position and keep flying straight; the wheel/drag step size
                // is floored (Math.Max(dist, 1.0) in the callers), so motion never
                // stalls at the crossing.
                cam.LookDirection = dir;
            }
        }

        /// <summary>Linear interpolation between two points (t in [0,1]).</summary>
        private static Point3D Lerp(Point3D a, Point3D b, double t) =>
            new Point3D(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t);

        /// <summary>Where a test's own presses fall: Windows gives the place of the real pointer,
        /// which a test must not move. Null in the program.</summary>
        internal Point? PointerPlaceInTests { get; set; }

        private Point PlaceInViewport(MouseEventArgs e) => PointerPlaceInTests ?? e.GetPosition(viewport);

        private void HandleMouseDown(object? sender, MouseButtonEventArgs e)
        {
            var pos = PlaceInViewport(e);
            if (!IsOverViewport(pos)) return;

            // Any button press starts a different camera gesture — the wheel
            // dolly's captured target is stale from here.
            _wheelDollyTargetNode = null;

            // Ensure keyboard focus for arrow key navigation - guard against missing input provider when control is re-hosted
            try
            {
                if (PresentationSource.FromVisual(this) != null && IsVisible && Focusable)
                {
                    Focus();
                }
            }
            catch { }

            if (e.ChangedButton == MouseButton.Left && e.ClickCount >= 2
                && NodeOfDoubleClickAt(pos) is { } doubleClicked)
            {
                _ = DoubleClickNode(doubleClicked);
                e.Handled = true;
                return;
            }
            _lastClickedNode = null;
            _lastPos = _downPos = pos;
            if (e.ChangedButton == MouseButton.Left) { _lmbDown = true; UpdateRotateViewIcon(); }
            else if (e.ChangedButton == MouseButton.Right) _rmbDown = true;
            else if (e.ChangedButton == MouseButton.Middle) _mmbDown = true;
            e.Handled = true;
        }

        /// <summary>
        /// Box-geometry hit test; returns the node whose model was hit, or null. An
        /// isolated-out node (D492) is passed through, as if it were not there.
        /// </summary>
        private DeepStructureNode? HitTestNode(Point pos)
        {
            DeepStructureNode? result = null;
            HitTestFilterCallback filter = d =>
                d is Viewport2DVisual3D
                    ? HitTestFilterBehavior.ContinueSkipSelfAndChildren
                    : HitTestFilterBehavior.Continue;
            HitTestResultCallback callback = r =>
            {
                if (r is RayHitTestResult ray && ray.ModelHit is GeometryModel3D gm && _nodeByModel.TryGetValue(gm, out var n)
                    && !IsFadedByIsolation(n))
                {
                    result = n;
                    return HitTestResultBehavior.Stop;
                }
                return HitTestResultBehavior.Continue;
            };
            VisualTreeHelper.HitTest(viewport, filter, callback, new PointHitTestParameters(pos));
            return result;
        }

        private void HandleMouseMove(object? sender, MouseEventArgs e)
        {
            var pos = PlaceInViewport(e);

            // Track whether the cursor is over the viewport bounds (Viewport3D has no
            // background, so its MouseEnter/Leave only fire over 3D geometry).
            bool overVp = IsOverViewport(pos);
            if (overVp != _mouseOverViewport)
            {
                _mouseOverViewport = overVp;
                UpdateRotateViewIcon();
            }

            // Mouse leaving the viewport is treated as a button release
            if (!overVp && (_lmbDown || _rmbDown || _mmbDown || _isRotating || _isPanning || _isDollying))
            {
                bool cameraMoved = _isRotating || _isPanning || _isDollying;
                _isRotating = _isPanning = _isDollying = false;
                _lmbDown = _rmbDown = _mmbDown = false;
                if (Mouse.Captured == viewport) Mouse.Capture(null);
                UpdateRotateViewIcon();
                if (cameraMoved) RedrawWhenTheCameraRests();
                return;
            }

            if (!_isRotating && !_isPanning && !_isDollying)
            {
                if (!overVp) return;

                // Hover hit-testing when idle (no buttons pressed)
                if (!_lmbDown && !_rmbDown && !_mmbDown)
                {
                    // Box first, then label; isolated-out nodes never light (D492).
                    DeepStructureNode? hitNode = HitTestNodeOrLabel(pos);

                    if (hitNode != _hoveredNode)
                    {
                        _hoveredNode = hitNode;
                        UpdateHoverHighlighting();
                    }
                }

                double ddx = Math.Abs(pos.X - _downPos.X);
                double ddy = Math.Abs(pos.Y - _downPos.Y);
                const double threshold = 3.0;
                if (_lmbDown && !_isRotating && (ddx > threshold || ddy > threshold)) { _isRotating = true; StopCameraTracking(); Mouse.Capture(viewport); UpdateRotateViewIcon(); }
                if (_rmbDown && !_isPanning && (ddx > threshold || ddy > threshold)) { _isPanning = true; StopCameraTracking(); Mouse.Capture(viewport); }
                if (_mmbDown && !_isDollying && (ddx > threshold || ddy > threshold)) { _isDollying = true; StopCameraTracking(); Mouse.Capture(viewport); }
            }

            var dx = pos.X - _lastPos.X;
            var dy = pos.Y - _lastPos.Y;
            _lastPos = pos;

            // Both projections take the identical manipulation set: orbit around
            // the selected node (root when nothing is selected), view-plane moves
            // (X/Y), and view-axis dollies (Z). Every move is a real camera
            // movement; zooming (frustum/FOV changes) is deliberately absent.
            if (viewport.Camera is ProjectionCamera cam)
            {
                if (_isRotating)
                {
                    if (_isExpandingTree) { e.Handled = true; return; } // Prevent rotation during expansion
                    RotateViewBy(dx, dy);
                    e.Handled = true; return;
                }
                if (_isPanning)
                {
                    if (_isExpandingTree) { e.Handled = true; return; } // Prevent camera moves during expansion
                    MoveCameraInViewPlane(cam, dx, dy);
                    e.Handled = true; return;
                }
                if (_isDollying)
                {
                    if (_isExpandingTree) { e.Handled = true; return; } // Prevent dollying during expansion
                    // True dolly: moves the camera along its view axis. Under the edge-on
                    // view's parallel projection it is not made at all (D19 second
                    // amendment): it moved nothing on screen and only cut away the parts
                    // of the tree the camera had passed.
                    if (cam is OrthographicCamera) { e.Handled = true; return; }
                    DollyByDrag(cam, dy);
                    e.Handled = true; return;
                }
                return;
            }
        }

        /// <summary>
        /// Rotates the view about the selected node (the root when nothing is selected) by a
        /// left-button drag. Rotating LEAVES the edge-on view: its parallel projection, under
        /// which the wheel and the middle-button drag do nothing, belongs to that one angle,
        /// so the perspective camera comes back, at the same place and looking the same way,
        /// and both work again (D19 third amendment, his report 2026-12-20). The edge-on
        /// view's button brings the edge-on view back.
        /// </summary>
        internal void RotateViewBy(double dx, double dy)
        {
            if (viewport.Camera is OrthographicCamera)
            {
                EnsurePerspectiveCamera();
                txtStatus.Text = "View: Perspective";
            }
            if (viewport.Camera is not ProjectionCamera cam) return;
            _pivot = GetOrbitPivot();
            OrbitCamera(cam, _pivot, dx, dy);
            // Note: geometry scale is intentionally NOT invalidated on camera
            // moves — moving the camera must never resize the tree (that pop
            // was the source of the "jump").
        }

        /// <summary>
        /// The point the camera orbits: the selected node's center, or the root
        /// node's center when nothing is selected. Falls back to the last pivot
        /// only when neither has scene geometry yet.
        /// </summary>
        private Point3D GetOrbitPivot()
        {
            if (_selectedNode != null && _nodeCenter.TryGetValue(_selectedNode, out var selectedCenter))
                return selectedCenter;
            if (_rootNode != null && _nodeCenter.TryGetValue(_rootNode, out var rootCenter))
                return rootCenter;
            return _pivot;
        }

        private void HandleMouseUp(object? sender, MouseButtonEventArgs e)
        {
            var pos = PlaceInViewport(e);
            bool overVp = IsOverViewport(pos);

            // Always end drag/button state regardless of cursor position
            if (_isRotating || _isPanning || _isDollying)
            {
                _isRotating = _isPanning = _isDollying = false;
                _lmbDown = _rmbDown = _mmbDown = false;
                if (Mouse.Captured == viewport) Mouse.Capture(null);
                UpdateRotateViewIcon();
                RedrawWhenTheCameraRests();
                e.Handled = true; return;
            }

            // If outside viewport, still clear button flags but skip selection logic
            if (!overVp)
            {
                if (e.ChangedButton == MouseButton.Left) _lmbDown = false;
                else if (e.ChangedButton == MouseButton.Right) _rmbDown = false;
                else if (e.ChangedButton == MouseButton.Middle) _mmbDown = false;
                UpdateRotateViewIcon();
                return;
            }

            if (e.ChangedButton == MouseButton.Left && _lmbDown)
            {
                _lmbDown = false;
                LeftClickAt(pos);
                e.Handled = true;
                return;
            }

            else if (e.ChangedButton == MouseButton.Right)
            {
                _rmbDown = false;
                if (RightClickAt(pos)) e.Handled = true;   // the release is spent opening the menu
            }
            else if (e.ChangedButton == MouseButton.Middle) { _mmbDown = false; }
        }

        /// <summary>
        /// A left click, the same in every view: on a node it selects the node, on empty space
        /// it clears the selection. It never opens a menu (D19 fourth amendment, his words
        /// 2026-12-21: the context menus "should only show up on a right-click").
        /// </summary>
        internal void LeftClickAt(Point pos)
        {
            // D509 first amendment: a click in the Navigator ends the path lit from a chosen note.
            _pathLitFrom = null;

            // Resolve the clicked node from box geometry, falling back to its label.
            // An isolated-out node is passed through (D492).
            DeepStructureNode? hitNode = _lastClickedNode = HitTestNodeOrLabel(pos);

            // Alt+click (D492): isolate the clicked node's branch, or, on the node
            // already isolated, on empty space or on a transparent node, show the
            // whole tree again. On a node it also selects it like a plain click;
            // anywhere else it does nothing more — the selection stays.
            bool alt = (Keyboard.Modifiers & ModifierKeys.Alt) == ModifierKeys.Alt;
            if (alt) _altClickedDuringAltHold = true;
            if (alt && hitNode == null)
            {
                ApplyIsolationClick(hitNode);
                return;
            }

            if (hitNode != null)
            {
                ClickNode(hitNode, multi: (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control, isolate: alt);
                return;
            }

            // Clicked on empty background — deselect all
            if (_selectedNode != null || _selectedNodes.Count > 0)
            {
                _selectedNode = null;
                _selectedNodeId = null;     // or the next redraw restores it by its Id
                _selectedNodes.Clear();
                UpdateSelectedNodeDisplay();
                UpdateSelectionHighlighting();

                if (_composition != null)
                    _composition.ClearSheafSelection();
            }

            // If a pre-focus-dolly snapshot is stored, animate camera and tree proportions back
            if (_preDoubleClickSnapshot.HasValue)
            {
                var snap = _preDoubleClickSnapshot.Value;
                _preDoubleClickSnapshot = null;
                StopCameraTracking(); // the return glide owns the camera now
                _ = AnimateReturnToInitialAsync(snap.pos, snap.look, snap.pivot);
            }
        }

        /// <summary>The node the last left click fell on; null after one on empty space, or once
        /// another button press has begun.</summary>
        private DeepStructureNode? _lastClickedNode;

        /// <summary>
        /// The node a double-click is on: the one its first click fell on. The first click may be
        /// turning the view to face the tree, and by the second the node can have moved out from
        /// under a pointer that has not moved at all (D19 fifth amendment).
        /// </summary>
        internal DeepStructureNode? NodeOfDoubleClickAt(Point pos) =>
            _lastClickedNode is { } first && _nodeCenter.ContainsKey(first) ? first : HitTestNodeOrLabel(pos);

        /// <summary>A right click, the same in every view: opens the menu of the node at
        /// <paramref name="pos"/>; false where there is none.</summary>
        internal bool RightClickAt(Point pos)
        {
            if (HitTestNodeOrLabel(pos) is not { } hitNode) return false;
            ShowNodeContextMenu(hitNode, pos);
            return true;
        }

        /// <summary>
        /// A double-click, the same in every view: selects the node and brings it to the middle
        /// of the view (D19 fourth amendment, his words 2026-12-21: it "should focus it in the
        /// center of the screen"), then opens its editor where it has one. In a perspective view
        /// the camera goes close to the node and faces it. The edge-on view stays edge-on, where
        /// there is no going nearer (D19): the camera slides until the node is in the middle.
        /// </summary>
        internal async System.Threading.Tasks.Task DoubleClickNode(DeepStructureNode node)
        {
            ToggleNodeSelection(node, multi: false);
            // The first click may have begun a turn to face the tree. The double-click ends it,
            // and a click on empty space later goes back to where that turn was going.
            (Point3D pos, Vector3D look)? turningTo =
                _trackActive ? (_trackTargetPos, _trackTargetLook - _trackTargetPos) : null;
            StopCameraTracking();
            UpdateSelectionHighlighting();

            if (node.IsHole)
            {
                // A HOLE is a deleted-slot placeholder, not an editable node — opening
                // its old properties would be misleading. Select it for context, then
                // explain it and offer to jump to the structural timeline to refill it.
                ShowHoleArtifactDialog(node);
                return;
            }

            if (!_nodeCenter.TryGetValue(node, out var center))
            {
                OpenNodeEditor(node);
                return;
            }

            _pivot = center;
            if (viewport.Camera is PerspectiveCamera pcam)
            {
                // Save camera pose once so background-click can restore it.
                var (restPos, restLook) = turningTo ?? (pcam.Position, pcam.LookDirection);
                _preDoubleClickSnapshot ??= (restPos, restLook, center);
                await AnimatePerpendicularDolly(pcam, center, _nodeWidth.GetValueOrDefault(node), afterArrival: () => OpenNodeEditor(node));
                RedrawWhenTheCameraRests(); // the labels were drawn for the distance it came from
            }
            else if (viewport.Camera is OrthographicCamera ocam)
            {
                await SlideEdgeOnViewTo(ocam, center);
                OpenNodeEditor(node);
            }
        }

        /// <summary>Slides the edge-on view's camera in its own plane until
        /// <paramref name="center"/> is in the middle of the view.</summary>
        private async System.Threading.Tasks.Task SlideEdgeOnViewTo(OrthographicCamera ocam, Point3D center)
        {
            if (_isExpandingTree) return;
            var look = ocam.LookDirection;
            if (look.LengthSquared < 1e-12) return;
            look.Normalize();
            var start = ocam.Position;
            var toNode = center - start;
            var target = start + (toNode - look * Vector3D.DotProduct(toNode, look));

            _isExpandingTree = true;
            try
            {
                await RunTween(420, t => ocam.Position = Lerp(start, target, t));
                ocam.Position = target;
                _pivot = center;
            }
            finally { _isExpandingTree = false; }
        }

        /// <summary>
        /// A left click on a node, in any view: selects it, moves the surface to
        /// it, and squares the camera to the tree. With <paramref name="isolate"/> (the
        /// Alt+click, D492) it also isolates the node's branch — AFTER the selection has
        /// moved, because the redraw that isolation makes decides from the selection
        /// which voice's labels are drawn (D492 first amendment).
        /// </summary>
        internal void ClickNode(DeepStructureNode hitNode, bool multi, bool isolate)
        {
            // Single click selects (and highlights) the node. It deliberately
            // does NOT open or retarget the Word Editor — that's double-click only.
            ToggleNodeSelection(hitNode, multi);
            if (_nodeCenter.TryGetValue(hitNode, out var c)) { _pivot = c; }

            if (isolate) ApplyIsolationClick(hitNode);

            UpdateSelectionHighlighting();
            TrySeekPianoRollToNodeHead(hitNode);
            // Click highlights in place — it deliberately does NOT pan the
            // camera to center the node. It does, however, square the view
            // up to the tree: if the camera is angled, rotate it about the
            // clicked node so it aims along the tree normal (no-op if already
            // head-on). Stoppable by the double-click dolly (StopCameraTracking).
            StraightenCameraToNode(hitNode, CameraTrackDurationMs);

            // Reverse sync: reveal + select the corresponding node in the
            // Diatonic Modal Monophony Studio timeline (changing drill level if needed).
            // Only fired here, on a genuine user click, so the timeline's
            // own selection-sync (which calls SelectNodeById) can't loop.
            NodeSelected?.Invoke(this, new NodeSelectedEventArgs(hitNode));

            // A note's click target (D515 first amendment): the Notation window opens if it
            // is not open, shows the score being worked on, and its cursor goes to the note.
            ShowSurfaceNoteInNotation(hitNode);
        }

        private void TrySeekPianoRollToNodeHead(DeepStructureNode node)
        {
            // Seek to the beginning of whatever span was clicked, at any level:
            // a word jumps to its own first note, a phrase/unit/suite jumps to the
            // first note of its earliest descendant word. Resolve that head word
            // leaf, then reuse the word-level seek path.
            var headWord = FirstWordLeaf(node);
            if (headWord == null)
                return;

            if (Window.GetWindow(this) is MainWindow mainWindow)
            {
                // The seeks below pass manual:false (they go through SeekToTicks),
                // so they move the cursor without raising PlayheadManuallyMoved —
                // the selection the navigator just made survives. No suppression
                // flag needed.

                // Compute the head word's OCCURRENCE INDEX: its position among the
                // navigator's same-id leaves in document order. Reprised material
                // shares the originator's WordNode.Id, so a word can appear several
                // times; this index says WHICH occurrence was clicked. (The whole
                // piece is doubled in strophic/repeat assets, so almost every word
                // has occurrence count > 1.)
                int occurrenceIndex = 0;
                bool headFound = false;
                foreach (var l in SnapshotWordLeaves())
                {
                    if (ReferenceEquals(l, headWord)) { headFound = true; break; }
                    if (string.Equals(l.Id, headWord.Id, System.StringComparison.OrdinalIgnoreCase))
                        occurrenceIndex++;
                }

                // Primary (exact, reprise-aware): seek to the clicked occurrence's
                // head note. Replaces the proportional estimate that landed a note
                // short on every reprised word.
                if (headFound && mainWindow.SeekPianoRollToWordOccurrence(headWord.Id, occurrenceIndex))
                    return;

                // Fallback: node-level earliest descendant event (covers a head
                // word with no surface notes / non-reprised spans).
                if (mainWindow.SeekPianoRollToFirstEventOfNode(node))
                    return;

                // Last resort: reference/proportional path, then head word id.
                if (mainWindow.SeekPianoRollToWordLeaf(headWord))
                    return;
                mainWindow.SeekPianoRollToFirstWordEvent(headWord.Id);
            }
        }

        /// <summary>
        /// Returns the earliest word leaf at or under <paramref name="node"/> in
        /// document order, or null if the subtree contains no word. A word node is
        /// its own head; otherwise children are searched in ascending-offset order
        /// so the result is the chronologically first word of the span.
        /// </summary>
        private static DeepStructureNode? FirstWordLeaf(DeepStructureNode node)
        {
            if (node.SourceNode is WordNode)
                return node;

            foreach (var child in node.Children.OrderBy(c => c.Offset))
            {
                var found = FirstWordLeaf(child);
                if (found != null)
                    return found;
            }
            return null;
        }

        private void ToggleNodeSelection(DeepStructureNode node, bool multi)
        {
            // Preserve legacy behavior for highlight state, but also publish selection to Composition.

            // This is the only mouse-click selection path, so it is the one trigger that
            // lets a structural (Unit / Phrase) node light its source. Word-level focus
            // glows regardless; arrow/playback paths clear this back to false.
            _repriseEchoAllowStructural = true;

            bool shift = (Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift;

            if (!multi && !shift)
            {
                _selectedNodes.Clear();
                _selectedNode = node;
                // Keep the id in sync (parity with SelectNodeById/SelectNodeByIndex)
                // so the selection survives a Navigator tree rebuild instead of
                // stranding on a stale node instance and silently losing its highlight.
                _selectedNodeId = node.Id;
                _selectedNodes.Add(node);
                UpdateSelectedNodeDisplay();

                if (_composition != null)
                {
                    _composition.SelectSingleNode(node);
                }
                return;
            }

            // Multi-selection gestures
            if (shift)
            {
                // Shift+click selects node + ancestors (structural selection)
                _selectedNode = node;
                _selectedNodes.Add(node);
                UpdateSelectedNodeDisplay();

                if (_composition != null)
                {
                    _composition.SelectNodeWithAncestors(node);

                    // Mirror composition state into local highlight set (so ancestors light up immediately)
                    _selectedNodes.Clear();
                    foreach (var sel in _composition.SelectedNodes)
                    {
                        _selectedNodes.Add(sel);
                    }
                    _selectedNode = node;
                }
                _selectedNodeId = node.Id;
                return;
            }

            // Ctrl+click toggles individual nodes regardless of relationships
            if (_selectedNodes.Contains(node))
            {
                _selectedNodes.Remove(node);
                if (_selectedNode == node) _selectedNode = _selectedNodes.FirstOrDefault();
            }
            else
            {
                _selectedNodes.Add(node);
                _selectedNode = node;
            }
            UpdateSelectedNodeDisplay();

            if (_composition != null)
            {
                _composition.ToggleMultiSelectNode(node);

                // Mirror composition state into local highlight set (so exclusivity rules apply)
                if (_composition.CurrentSheafSelectionMode == Composition.SheafSelectionMode.Multi)
                {
                    _selectedNodes.Clear();
                    foreach (var sel in _composition.SelectedNodes)
                    {
                        _selectedNodes.Add(sel);
                    }
                    _selectedNode = _selectedNodes.FirstOrDefault();
                }
            }

            _selectedNodeId = _selectedNode?.Id;
        }

        private void UpdateSelectionHighlighting()
        {
            // D597: where the selection lights other nodes than before, the tree is drawn again:
            // one lit in a branch that had faded has no label to recolor.
            if ((RefreshMadeWithSelection() | RefreshPathToRoot()) && _rootNode != null)
            {
                RenderScene(recalculateScale: false);
                return;
            }

            foreach (var kvp in _nodeByModel)
            {
                var model = kvp.Key;
                var node = kvp.Value;

                bool isSelected = node == _selectedNode || _selectedNodes.Contains(node);

                // An isolated-out node keeps its fade through every recolor (D492).
                if (IsFadedByIsolation(node))
                {
                    SetBoxColor(model, IsolationFadedBoxColor(isSelected));
                    continue;
                }

                // Mirror the RenderScene box-color logic so arrow-key navigation
                // and click-selection always match a full re-render.
                Color boxColor = RestingBoxColor(node, isSelected);

                // A HOLE must stay a translucent ghost through highlight updates — mirror
                // RenderScene. Otherwise this re-color snaps the deleted slot to a solid box
                // (the "deleted nodes turn solid on hover" bug).
                if (node.IsHole)
                {
                    const byte holeAlpha = 64;
                    boxColor = isSelected
                        ? Color.FromArgb(holeAlpha, 255, 255, 0)
                        : Color.FromArgb(holeAlpha, 130, 120, 110);
                }

                if (model.Material is DiffuseMaterial diffuse && diffuse.Brush is SolidColorBrush brush)
                {
                    brush.Color = boxColor;
                }
            }

            UpdateLabelSelectionHighlighting();
        }

        /// <summary>
        /// Updates box colors and status bar for hover highlighting.
        /// Priority: hovered (light blue) > normal/branch color. Selection is shown on labels.
        /// When cursor leaves a node, the status bar reverts to the selected node
        /// name (in yellow) or the default tree info.
        /// </summary>
        private void UpdateHoverHighlighting()
        {
            foreach (var kvp in _nodeByModel)
            {
                var model = kvp.Key;
                var node = kvp.Value;

                bool isHovered = _hoveredNode != null && node == _hoveredNode;
                bool isSelected = node == _selectedNode || _selectedNodes.Contains(node);

                // An isolated-out node keeps its fade and never lights (D492).
                if (IsFadedByIsolation(node))
                {
                    SetBoxColor(model, IsolationFadedBoxColor(isSelected));
                    continue;
                }

                Color boxColor = isHovered ? Color.FromRgb(140, 200, 255) : RestingBoxColor(node, isSelected);

                // A HOLE stays a translucent ghost even when hovered/selected — never snap
                // to solid. Mirror RenderScene, but keep a hover tint (still translucent).
                if (node.IsHole)
                {
                    const byte holeAlpha = 64;
                    boxColor = isHovered
                        ? Color.FromArgb(holeAlpha, 140, 200, 255)
                        : isSelected
                            ? Color.FromArgb(holeAlpha, 255, 255, 0)
                            : Color.FromArgb(holeAlpha, 130, 120, 110);
                }

                if (model.Material is DiffuseMaterial diffuse && diffuse.Brush is SolidColorBrush brush)
                {
                    brush.Color = boxColor;
                }
            }

            UpdateLabelSelectionHighlighting();

            // Update status bar: hovered node takes priority, then selected, then default
            if (_hoveredNode != null)
            {
                string displayName = GetNodeDisplayName(_hoveredNode);
                txtStatus.Text = displayName;
                txtStatus.Foreground = new SolidColorBrush(Color.FromRgb(140, 200, 255));
            }
            else if (_selectedNode != null)
            {
                // Revert to selected node display
                string displayName = GetNodeDisplayName(_selectedNode);
                txtStatus.Text = displayName;
                txtStatus.Foreground = new SolidColorBrush(Color.FromRgb(255, 255, 0));
            }
            else
            {
                // No hover, no selection — show default tree info
                if (_treeRoot != null)
                {
                    txtStatus.Text = _treeRoot.DisplayName;
                    txtStatus.Foreground = Brushes.White;
                }
            }
        }

        /// <summary>
        /// Returns the display name for a node (used by hover and selection status display).
        /// Format: "Level N: Name  ›  Parent  ›  Grandparent  ›  Root"
        /// The level number appears before the name and the ancestor path follows it.
        /// </summary>
        private string GetNodeDisplayName(DeepStructureNode node)
        {
            if (node == _rootNode && _treeRoot != null)
                return $"Level {node.DepthFromRoot}: {_treeRoot.DisplayName}";

            string name = !string.IsNullOrWhiteSpace(node.Name)
                ? node.Name
                : node.HierarchicalPath ?? "(unnamed)";

            string ancestorPath = BuildAncestorPath(node);
            if (string.IsNullOrEmpty(ancestorPath))
                return $"Level {node.DepthFromRoot}: {name}";

            return $"Level {node.DepthFromRoot}: {name}  \u203A  {ancestorPath}";
        }

        /// <summary>
        /// Walks up from a node's parent to the root, collecting display names
        /// separated by " › " to form a breadcrumb-style path.
        /// </summary>
        private string BuildAncestorPath(DeepStructureNode node)
        {
            var segments = new List<string>();
            var current = node.Parent;
            while (current != null)
            {
                if (current == _rootNode && _treeRoot != null)
                {
                    segments.Add(_treeRoot.DisplayName);
                }
                else if (!string.IsNullOrWhiteSpace(current.Name))
                {
                    segments.Add(current.Name);
                }
                else
                {
                    segments.Add(current.HierarchicalPath ?? "(unnamed)");
                }
                current = current.Parent;
            }
            return string.Join("  \u203A  ", segments);
        }


        /// <summary>
        /// Opens the appropriate parameter dialog for a deep structure node.
        /// Root composition sheaf uses dedicated composition dialog;
        /// nodes with a SourceNode use type-specific editors;
        /// other Sheaf nodes use generic SheafParameterDialog.
        /// </summary>
        /// <summary>
        /// Shown when the user double-clicks a HOLE (a deleted-slot placeholder) in the
        /// Navigator. Explains that the slot is a node artifact and offers to jump to the
        /// structural timeline to refill it ("Go to Mode Timeline") or dismiss ("Cancel").
        /// </summary>
        private void ShowHoleArtifactDialog(DeepStructureNode holeNode)
        {
            bool goToTimeline = Dialogs.MessageBoxLite.ShowConfirmOverride(
                "This is a node artifact — an empty placeholder left where a node was deleted. "
                + "It holds the slot's duration and sounds as silence until it is filled.\n\n"
                + "To fill it, go to the structural timeline and drop a component into the blank space.",
                "Node Artifact",
                Window.GetWindow(this),
                overrideButtonText: "Go to Mode Timeline",
                cancelButtonText: "Cancel");

            if (goToTimeline)
                NavigateToTimelineRequested?.Invoke(this, new NodeSelectedEventArgs(holeNode));
        }

        /// <summary>
        /// True when this node is the composition's root sheaf — the one node whose
        /// editor is the Composition Initialization window. The root-only menu entry
        /// and <see cref="OpenNodeEditor"/> ask the same question through this, so the
        /// entry cannot be offered on a node whose click would do nothing.
        /// </summary>
        private bool IsCompositionRootSheaf(DeepStructureNode node) =>
            node is Sheaf sheaf && _composition != null && sheaf == _composition.RootSheaf;

        private void OpenNodeEditor(DeepStructureNode node)
        {
            // Check if this is the root composition sheaf
            if (IsCompositionRootSheaf(node))
            {
                // Same modeless path as the main window's two menu routes (A9 and its
                // first amendment: the main window stays usable beside the dialog).
                // Only a MainWindow keeps the one-dialog-at-a-time guard; anywhere
                // else (the offscreen harness) falls back to plain modal.
                var mainWindow = Window.GetWindow(this) as MainWindow;
                if (mainWindow?.TryActivateOpenCompositionDialog() == true) return;

                var dialog = new CompositionDialog();

                if (_composition != null)
                {
                    dialog.LoadFromComposition(_composition);
                }

                void ApplyAcceptedEdits()
                {
                    if (_composition == null) return;

                    // Opened on an existing composition, so the window was frozen
                    // (D76) and nothing it showed could be edited. Applying anyway
                    // would be destructive for no gain: ApplyInitData rebuilds the
                    // channel table and empties the measure list whenever it is handed
                    // a channel blueprint, and the block below always hands it one.
                    if (dialog.IsInitializationFrozen)
                    {
                        RenderScene(recalculateScale: false);
                        return;
                    }

                    var init = dialog.BuildInitData();

                    // Preserve attributes across ApplyInitData, which may rebuild internal structures.
                    // (Meter display logic remains in CompositionDialog and is unaffected.)
                    // Read them from the dialog itself: this used to reach for a list box
                    // named AttributesList, which was removed from the Attributes drop bar
                    // on 2026-07-15 — so it found nothing and the reapply below cleared the
                    // composition's attributes to nothing every time through here.
                    var attrs = dialog.GetAttributes().ToList();

                    // No channel blueprint (D168): channels are defined in the
                    // sketch window and materialize by instantiation.
                    _composition.ApplyInitData(init);

                    // Reapply persisted attributes after any structural rebuild.
                    // Always set (even to empty) so ApplyInitData can't clobber them.
                    _composition.Attributes.Clear();
                    foreach (var a in attrs) _composition.Attributes.Add(a);

                    RenderScene(recalculateScale: false);
                }

                if (mainWindow != null)
                {
                    mainWindow.ShowCompositionDialogModeless(dialog, ApplyAcceptedEdits);
                }
                else
                {
                    dialog.Owner = Window.GetWindow(this);
                    if (dialog.ShowDialog() == true) ApplyAcceptedEdits();
                }

                return;
            }

            // Type-specific editors when SourceNode is a known ChantTimelineNode subclass
            if (node.SourceNode is ChantSuiteNode suiteNode)
            {
                // Modeless properties editor: reuse the open instance, else create
                // one and re-render the navigator scene when it closes.
                if (_suitePropertiesEditor is { IsLoaded: true } openSuite)
                {
                    if (openSuite.WindowState == WindowState.Minimized) openSuite.WindowState = WindowState.Normal;
                    openSuite.Activate();
                    ReturnFocusToNavigator();
                    return;
                }

                var dlg = new Dialogs.ChantSuitePropertiesDialog(suiteNode, _treeRoot?.DisplayName)
                {
                    Owner = Window.GetWindow(this),
                    WindowStartupLocation = WindowStartupLocation.CenterOwner
                };
                _suitePropertiesEditor = dlg;
                dlg.Closed += (_, _) =>
                {
                    if (ReferenceEquals(_suitePropertiesEditor, dlg)) _suitePropertiesEditor = null;
                    RenderScene(recalculateScale: false);
                    if (dlg.AutoCompleteOnClose)
                        RunAutoCompleteOnClose(suiteNode);
                };
                dlg.Show();
                ReturnFocusToNavigator();
                return;
            }

            if (node.SourceNode is ChantUnitNode unitNode)
            {
                // Pass the owning suite so the Dynamics affordance (per-unit override
                // of suite dynamics) is available from the navigator, not just the
                // structural timeline.
                var owningSuite = ResolveOwningSuite(node);
                var dlg = new Dialogs.ChantUnitPropertiesDialog(unitNode, owningSuite, deepNode: node) { Owner = Window.GetWindow(this) };
                if (dlg.ShowDialog() == true) RenderScene(recalculateScale: false);
                if (dlg.AutoCompleteOnClose)
                    RunAutoCompleteOnClose(unitNode);
                return;
            }

            if (node.SourceNode is PhraseNode phraseNode)
            {
                if (_phraseEditor is { } existing && existing.IsLoaded)
                {
                    Dialogs.MinimizedDialogManager.TryRestore(existing);
                    existing.LoadPhrase(phraseNode, node);
                    existing.Activate();
                    ReturnFocusToNavigator();
                }
                else
                {
                    var dlg = new Dialogs.PhrasePropertiesDialog(phraseNode, node) { Owner = Window.GetWindow(this) };
                    _phraseEditor = dlg;
                    // Drive arrow-key navigation through the navigator so
                    // the highlighted 3D node tracks the editor contents.
                    dlg.NavigationRequested += OnPhraseEditorNavigationRequested;
                    dlg.Closed += (_, _) =>
                    {
                        if (ReferenceEquals(_phraseEditor, dlg))
                            _phraseEditor = null;
                        RenderScene(recalculateScale: false);
                        if (dlg.AutoCompleteOnClose)
                            RunAutoCompleteOnClose(phraseNode);
                    };
                    dlg.Show();
                    ReturnFocusToNavigator();
                }
                return;
            }

            if (node.SourceNode is WordNode wordNode)
            {
                ShowWordEditor(node, wordNode, highlightEntryIndex: null);
                return;
            }

            // Other sheaves — open generic parameter dialog
            if (node is Sheaf sheaf)
            {
                var dialog2 = new SheafParameterDialog(sheaf)
                {
                    Owner = Window.GetWindow(this)
                };

                if (dialog2.ShowDialog() == true)
                {
                    // Changes were applied - refresh tree to show updated labels
                    RenderScene(recalculateScale: false);
                }
                return;
            }

            // A node with no editor of its own — every node of a stored or composed
            // generative tree: the double-click opens nothing (D508 sixth amendment, his
            // words 2026-12-11: "I don't think we want that dialog at all"). What the node
            // holds is under Contents in its right-click menu.
        }

        /// <summary>
        /// D508 sixth amendment (his words 2026-12-11: "We should access that kind of
        /// information from the right-click menu on a tree node"): what the node holds —
        /// name, role, voice, level, the number of branches from it and any generation
        /// records (<see cref="Services.Composing.TreeNodeContents"/>) — as the entries of
        /// the "Contents" submenu, one line each. The entries do nothing when clicked; a
        /// blank line of the text becomes a separator. No box opens.
        /// </summary>
        private MenuItem? BuildContentsSubmenu(DeepStructureNode node)
        {
            if (_rootNode is null) return null;
            string text = Services.Composing.TreeNodeContents.Describe(_rootNode, node, _composition);
            var contents = new MenuItem { Header = "Contents", ToolTip = "What this node holds; changes nothing" };
            foreach (var raw in text.Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                if (line.Trim().Length == 0)
                {
                    contents.Items.Add(new Separator());
                    continue;
                }
                // An underscore in a menu header marks an access key; doubled, it shows as itself.
                contents.Items.Add(new MenuItem { Header = line.Replace("_", "__"), StaysOpenOnClick = true });
            }
            return contents;
        }

        /// <summary>
        /// True when the tree shown has no generator behind it that the Navigator's menu
        /// could drive: a composition's own generative tree, composed or read from its file
        /// (D503). Its menu offers no Generate entries (D508) — they belong to the chant
        /// Studio's tree, and on this one they only raised the Studio's message.
        /// </summary>
        private bool TreeHasNoGeneratorBehindIt => _treeRoot is CompositionFormTreeRoot;

        /// <summary>
        /// D582: the tree of a Byzantine chant. Its leaves are followed by time, as a composed
        /// piece's are. Its menu offers neither the Generate nor the Delete entries, which are
        /// the Diatonic Modal Monophony Studio's; the Byzantine studio's own buttons do that work.
        /// </summary>
        private bool IsByzantineChantTree => _treeRoot is Services.Generators.ByzantineChant.ByzantineChantTreeRoot;

        /// <summary>
        /// Completes the subtree rooted at <paramref name="node"/> when a node's
        /// properties dialog (opened from the navigator) had "Auto-complete
        /// structure on close" ticked (ISS-020). Mirrors the structural
        /// timeline's behaviour: predefined nodes fill silently; incomplete
        /// user-defined (Inventio/Ficta) nodes prompt once before stochastic
        /// completion. Durations of pre-existing nodes are preserved. The
        /// navigator tree is rebuilt so the generated children appear.
        /// </summary>
        private void RunAutoCompleteOnClose(ChantTimelineNode node)
        {
            if (_treeRoot is not ChantTimelineTreeRoot ctr || ctr.ViewModel is not { } vm)
                return;

            bool includeUserDefined = true;
            int userDefinedCount = vm.CountIncompleteUserDefined(node);
            if (userDefinedCount > 0)
            {
                var answer = Zylafaun.Views.Dialogs.HouseMessageBox.Show(
                    Window.GetWindow(this),
                    $"This branch has {userDefinedCount} user-defined (Inventio/Ficta) node(s) " +
                    "with no structure yet.\n\nComplete them stochastically as well?",
                    "Auto-complete structure",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);
                includeUserDefined = answer == MessageBoxResult.Yes;
            }

            vm.CompleteSubtreePreservingLayout(node, includeUserDefined);

            // Notify the timeline that the tree was mutated outside TimelineList
            // so it re-projects AND the studio re-evaluates the asset-action gate
            // (Save Asset / Export). Without this, a tree built only from the
            // navigator leaves the Save Asset button disabled because its
            // enablement is driven by the timeline's StructureChanged (ISS-020).
            vm.NotifyTreeRehydrated();

            // Rebuild the navigator tree from the updated node hierarchy so the
            // newly generated children are projected, then re-render the scene.
            // (Rebuild raises RootNode-changed → Refresh → FitTreeToView, which
            // reframes the now-larger tree.)
            ctr.Rebuild(vm);
            RenderScene(recalculateScale: false);
        }

        /// <summary>
        /// Handles Left/Right arrow navigation forwarded from the modeless
        /// phrase properties dialog. Walks the timeline's PhraseNode
        /// siblings, finds the corresponding DeepStructureNode in the
        /// current scene, updates the 3D selection, and retargets the
        /// dialog.
        /// </summary>
        private void OnPhraseEditorNavigationRequested(object? sender, Dialogs.PhraseNavigationEventArgs e)
        {
            if (sender is not Dialogs.PhrasePropertiesDialog dlg) return;

            var current = dlg.CurrentPhrase;
            var cursor = e.Direction == Dialogs.PhraseNavigationDirection.Next ? current.Next : current.Previous;
            PhraseNode? targetPhrase = null;
            while (cursor != null)
            {
                if (cursor is PhraseNode p) { targetPhrase = p; break; }
                cursor = e.Direction == Dialogs.PhraseNavigationDirection.Next ? cursor.Next : cursor.Previous;
            }
            if (targetPhrase == null) return;

            // Find the DeepStructureNode that wraps the target phrase so we
            // can keep sheaf info populated and the 3D highlight in sync.
            DeepStructureNode? targetDeep = null;
            foreach (var dn in _nodeByModel.Values)
            {
                if (ReferenceEquals(dn.SourceNode, targetPhrase)) { targetDeep = dn; break; }
            }

            if (targetDeep != null)
            {
                SelectNodeById(targetDeep.Id);
            }

            dlg.LoadPhrase(targetPhrase, targetDeep);
        }

        /// <summary>The menu last opened on a node; null while none has been.</summary>
        internal ContextMenu? LastNodeMenu { get; private set; }

        /// <summary>The help page holding the words of the menu entries' cards.</summary>
        internal const string NavigatorMenuPage = "navigator-menu.md";

        private void ShowNodeContextMenu(DeepStructureNode node, Point screenPos)
        {
            var menu = LastNodeMenu = new ContextMenu();

            // D508 and its sixth amendment: what the node holds, first on every node's
            // menu, as a submenu of lines.
            if (BuildContentsSubmenu(node) is { } contents)
            {
                menu.Items.Add(contents);
                menu.Items.Add(new Separator());
            }

            // The composition's initializing values, FIRST on the root node's menu
            // (his order 2026-08-12). Until then the Composition Initialization window
            // had no way back once closed: File ▸ Edit Composition was removed on
            // 2026-08-03 and was the last menu item that opened it (ISS-091), leaving
            // only a double-click on this same root node, which is not discoverable.
            //
            // Root only, and tested the way OpenNodeEditor tests it, so the entry can
            // never appear on a node whose click would silently do nothing. The root
            // IS the composition; the nodes above it are its structure and carry their
            // own editors.
            if (IsCompositionRootSheaf(node))
            {
                var initializingValues = new MenuItem { Header = "Initializing Values" };
                initializingValues.Click += (_, __) => OpenNodeEditor(node);
                Help.HelpCard.SetTitle(initializingValues, "Initializing Values");
                // Every help card is editable (his order 2026-12-19): the words are in a help page.
                Help.HelpCard.SetSuppressionKey(initializingValues, "Navigator.InitializingValues");
                Help.HelpCard.SetParts(initializingValues,
                    () => new[] { Help.HelpPageCardWords.Part(NavigatorMenuPage, "InitializingValues") });
                menu.Items.Add(initializingValues);
                menu.Items.Add(new Separator());
            }

            // Re-rolls this node's subtree (mint a new seed on the node, prune, rebuild
            // from there — the child count may change). The studio enforces the
            // spine-lock model: a locked node freezes its ancestor chain to the root and
            // its whole subtree to the surface, so regenerating a node on a locked spine
            // prompts for an explicit override.
            // Three regenerate variants. "Entire Subtree" re-rolls everything below
            // (and the node's own seed); "Missing" fills only empty branches and leaves
            // existing nodes (and their melodies) untouched; "Children" re-rolls each
            // direct child's subtree while keeping the node's child set. "Children" is
            // meaningless on a leaf, so it's disabled there.
            if (!TreeHasNoGeneratorBehindIt && !IsByzantineChantTree)
            {
            var regenerateFull = new MenuItem { Header = "Generate/Regenerate (Entire Subtree)" };
            regenerateFull.Click += (_, __) => HandleRegenerate(node, NodeRegenerateMode.Full);
            menu.Items.Add(regenerateFull);

            var regenerateMissing = new MenuItem { Header = "Generate Missing" };
            regenerateMissing.Click += (_, __) => HandleRegenerate(node, NodeRegenerateMode.Missing);
            menu.Items.Add(regenerateMissing);

            // "Generate Children" builds only the immediate next level (e.g. a unit's
            // phrases, but not their words). Meaningless on a word leaf, which has no
            // child level.
            var regenerateChildren = new MenuItem
            {
                Header = "Generate Children",
                IsEnabled = !string.Equals(node.Role, "Component", StringComparison.Ordinal)
            };
            regenerateChildren.Click += (_, __) => HandleRegenerate(node, NodeRegenerateMode.Children);
            menu.Items.Add(regenerateChildren);

            menu.Items.Add(new Separator());
            }

            // Reframes the camera front-on and centered on the whole scene (and, in a
            // multi-branch structure, focuses the clicked node's branch). Replaces the
            // old mislabeled "Select to Root", which never selected the ancestor path.
            var recenterFace = new MenuItem { Header = "Recenter & Face View" };
            recenterFace.Click += (_, __) =>
            {
                _selectedNode = node;
                CenterSceneOnScreen();
                FaceTheTree();   // keeps this node's focus — not the toolbar's whole-tree reset
            };
            menu.Items.Add(recenterFace);

            // Branch isolation is only meaningful when lateral branches exist; on a
            // normal single-branch tree both options are visual no-ops, so omit them.
            if (HasLateralBranches())
            {
                var isolateBranch = new MenuItem { Header = "Isolate This Branch" };
                isolateBranch.Click += (_, __) =>
                {
                    _selectedNode = node;
                    RenderScene();
                };

                var showAllBranches = new MenuItem { Header = "Show All Branches" };
                showAllBranches.Click += (_, __) =>
                {
                    // Clear selection so every branch renders at full opacity.
                    _selectedNode = null;
                    _selectedNodes.Clear();
                    UpdateSelectedNodeDisplay();
                    RenderScene();
                };

                menu.Items.Add(new Separator());
                menu.Items.Add(isolateBranch);
                menu.Items.Add(showAllBranches);
            }

            // Structural deletion. Routed to the live studio (the chant surface is its
            // output). "Delete" removes the node and its subtree; "Delete All Children"
            // empties the node but keeps it. The root node can't be deleted from here.
            if (!IsByzantineChantTree)
            {
                menu.Items.Add(new Separator());

                var delete = new MenuItem { Header = "Delete", IsEnabled = !ReferenceEquals(node, _rootNode) };
                delete.Click += (_, __) => NodeDeleteRequested?.Invoke(this, new NodeDeleteEventArgs(node, childrenOnly: false));
                menu.Items.Add(delete);

                var deleteChildren = new MenuItem { Header = "Delete All Children", IsEnabled = node.Children.Count > 0 };
                deleteChildren.Click += (_, __) => NodeDeleteRequested?.Invoke(this, new NodeDeleteEventArgs(node, childrenOnly: true));
                menu.Items.Add(deleteChildren);
            }

            // Opened only once the mouse release that asked for it has been dealt with,
            // and any click already queued behind it (D508 sixth amendment). His report
            // 2026-12-11: the menu showed for a moment, then vanished and its first entry's
            // box opened — the menu, opened at the pointer while the release was still
            // being handled, took a click on the entry under the pointer.
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background,
                new Action(() => menu.IsOpen = true));
        }

        /// <summary>
        /// True when the rendered structure contains lateral branches (any node with
        /// <see cref="DeepStructureNode.BranchIndex"/> &ne; 0 — either side of the root
        /// plane). The branch-focus menu
        /// options only do something visible in that case; on a single-branch tree
        /// "Isolate This Branch" and "Show All Branches" would be no-ops.
        /// </summary>
        private bool HasLateralBranches()
        {
            if (_rootNode == null) return false;
            var stack = new Stack<DeepStructureNode>();
            stack.Push(_rootNode);
            while (stack.Count > 0)
            {
                var n = stack.Pop();
                // A lateral branch is any node OFF the central spine — either side of the
                // root plane. The two-sided counterpoint tree puts the dominant tree at a
                // NEGATIVE branch index (front, +Z), so test != 0, not > 0.
                if (n.BranchIndex != 0) return true;
                foreach (var c in n.Children) stack.Push(c);
            }
            return false;
        }

        private void HandleRegenerate(DeepStructureNode node, NodeRegenerateMode mode)
        {
            _selectedNode = node;
            NodeRegenerateRequested?.Invoke(this, new NodeRegenerateEventArgs(node, mode));
        }

        private void HandleMouseWheel(object? sender, MouseWheelEventArgs e)
        {
            var pos = e.GetPosition(viewport);
            if (!IsOverViewport(pos)) return;
            e.Handled = true;
            TurnWheelAt(pos, e.Delta);
        }

        /// <summary>One turn of the wheel with the pointer at <paramref name="pos"/> in the viewport.</summary>
        internal void TurnWheelAt(Point pos, int delta)
        {
            if (_isExpandingTree) return; // Prevent wheel dolly during expansion
            // D19 second amendment (his report 2026-11-15: "Parts of the tree are disappearing
            // while I do that, but there's no change in position of the camera"): under the
            // edge-on view's orthographic camera a move along the view axis changes the size
            // and place of nothing; its one effect was that the camera passed parts of the
            // tree, which then were no longer drawn. The wheel does nothing in that view;
            // rotating leaves it (RotateViewBy, third amendment).
            if (viewport.Camera is OrthographicCamera) return;
            if (viewport.Camera is ProjectionCamera cam)
            {
                StopCameraTracking(); // user is manually dollying
                // Always a true dolly (a camera movement) — never a frustum/FOV
                // zoom, in either projection. Directed along the pointer's ray.
                DollyByWheel(cam, delta, pos);
                RedrawWhenTheCameraRests();
            }
        }

        private bool IsOverViewport(Point p) => p.X >= 0 && p.Y >= 0 && p.X <= viewport.ActualWidth && p.Y <= viewport.ActualHeight;

        private void HandleKeyDown(object? sender, KeyEventArgs e)
        {
            // Escape shows the whole tree again: it ends an Alt+click isolation and the
            // voice focus a selection gives (D492 second and third amendments).
            if (e.Key == Key.Escape && (_isolatedNode != null || _selectedNode != null || _selectedNodes.Count > 0))
            {
                ShowWholeTree();
                e.Handled = true;
                return;
            }

            // Arrow key navigation for selected node
            if (_selectedNode == null) return;

            DeepStructureNode? newSelection = null;

            switch (e.Key)
            {
                case Key.Left:
                    // Move to previous node at same depth level (wraps across parents)
                    newSelection = FindPreviousAtSameDepth(_selectedNode);
                    break;

                case Key.Right:
                    // Move to next node at same depth level (wraps across parents)
                    newSelection = FindNextAtSameDepth(_selectedNode);
                    break;

                case Key.Up:
                    // Move DEEPER into tree (to first child) - UP the screen, HIGHER level number
                    newSelection = _selectedNode.Children.FirstOrDefault();
                    break;

                case Key.Down:
                    // Move SHALLOWER in tree (to parent) - DOWN the screen, LOWER level number
                    newSelection = _selectedNode.Parent;
                    break;
            }

            // The arrows do not step onto an isolated-out node (D492): along a level
            // they pass over it to the next shown node; up or down they stay put.
            if (newSelection != null && IsFadedByIsolation(newSelection))
            {
                newSelection = e.Key is Key.Left or Key.Right
                    ? StepAlongLevelPastIsolatedOut(_selectedNode, forward: e.Key == Key.Right)
                    : null;
            }

            if (newSelection != null)
            {
                // Update selection
                _selectedNodes.Clear();
                _selectedNode = newSelection;
                _selectedNodes.Add(newSelection);

                // Arrow navigation is an "auto" trigger: only word-level focus lights its
                // source; structural nodes stay quiet (they glow only on a manual click).
                _repriseEchoAllowStructural = false;

                // Update pivot to new node's center
                if (_nodeCenter.TryGetValue(newSelection, out var center))
                {
                    _pivot = center;
                }

                // Update UI - ONLY change selection highlighting, don't re-render entire scene
                UpdateSelectedNodeDisplay();
                UpdateSelectionHighlighting();  // Fast: just updates box colors
                TrackCameraToNode(newSelection, CameraTrackDurationMs); // glide the camera to follow the selection
            }

            // Always consume arrow keys to prevent WPF focus navigation
            // from moving focus to Viewport2DVisual3D label visuals
            if (e.Key is Key.Left or Key.Right or Key.Up or Key.Down)
            {
                e.Handled = true;
            }
        }

        private void HandleKeyUp(object? sender, KeyEventArgs e)
        {
            // After an Alt+click (D492), the Alt key's release is kept from Windows: left
            // to it, a released Alt can put the window into its keyboard menu mode, where
            // the next key — Escape — is spent leaving that mode instead of reaching the
            // Navigator (D492 third amendment).
            if (_altClickedDuringAltHold && e.Key == Key.System && e.SystemKey is Key.LeftAlt or Key.RightAlt)
            {
                _altClickedDuringAltHold = false;
                e.Handled = true;
            }
        }

        private DeepStructureNode? FindPreviousAtSameDepth(DeepStructureNode node)
        {
            if (_rootNode == null) return null;

            int depth = node.DepthFromRoot;
            var nodes = GetAllNodesAtDepth(depth);
            if (nodes.Count == 0) return null;

            int idx = nodes.IndexOf(node);
            if (idx < 0) return null;

            return nodes[(idx - 1 + nodes.Count) % nodes.Count];
        }

        private DeepStructureNode? FindNextAtSameDepth(DeepStructureNode node)
        {
            if (_rootNode == null) return null;

            int depth = node.DepthFromRoot;
            var nodes = GetAllNodesAtDepth(depth);
            if (nodes.Count == 0) return null;

            int idx = nodes.IndexOf(node);
            if (idx < 0) return null;

            return nodes[(idx + 1) % nodes.Count];
        }

        private List<DeepStructureNode> GetAllNodesAtDepth(int depth)
        {
            var result = new List<DeepStructureNode>();
            if (_rootNode == null) return result;

            // DepthFromRoot is a DAG depth annotation; we use it only for grouping, not for assuming uniform paths.
            var stack = new Stack<DeepStructureNode>();
            stack.Push(_rootNode);
            var visited = new HashSet<DeepStructureNode>();

            while (stack.Count > 0)
            {
                var n = stack.Pop();
                if (!visited.Add(n)) continue;

                if (n.DepthFromRoot == depth)
                {
                    result.Add(n);
                }

                foreach (var c in n.Children)
                {
                    stack.Push(c);
                }
            }

            // Stable ordering: by absolute offset (accumulated from root) for correct
            // left-to-right visual order.  Offset alone is parent-relative, which
            // interleaves children of different parents incorrectly.
            result.Sort((a, b) =>
            {
                ulong absA = ComputeAbsoluteOffset(a);
                ulong absB = ComputeAbsoluteOffset(b);
                int cmp = absA.CompareTo(absB);
                if (cmp != 0) return cmp;

                string ap = a.HierarchicalPath ?? string.Empty;
                string bp = b.HierarchicalPath ?? string.Empty;
                return string.CompareOrdinal(ap, bp);
            });

            return result;
        }

        private static ulong ComputeAbsoluteOffset(DeepStructureNode node)
        {
            ulong absolute = 0;
            var current = node;
            while (current != null)
            {
                absolute += current.Offset;
                current = current.Parent;
            }
            return absolute;
        }

        private Rect3D GetTotalBounds()
        {
            // 1. Scene geometry bounds (boxes and edges)
            var bounds = SceneGeometryBounds();

            // 2. Add label bounds
            // _labelVisuals contains Viewport2DVisual3D objects, which are Visual3D but expose Geometry via property.
            // They have a Transform property that positions them.
            foreach (var visual in _labelVisuals)
            {
                if (visual.Geometry != null)
                {
                    var geomBounds = visual.Geometry.Bounds;
                    if (!geomBounds.IsEmpty)
                    {
                        // Apply visual's transform to get world bounds
                        var transform = visual.Transform;
                        if (transform != null && !transform.Value.IsIdentity)
                        {
                            var transformed = transform.TransformBounds(geomBounds);
                            bounds.Union(transformed);
                        }
                        else
                        {
                            bounds.Union(geomBounds);
                        }
                    }
                }
            }

            return bounds;
        }

        private static Rect3D GetBounds(Model3D model)
        {
            var r = Rect3D.Empty;
            if (model is GeometryModel3D gm && gm.Geometry != null) r.Union(gm.Bounds);
            else if (model is Model3DGroup g) foreach (var c in g.Children) r.Union(GetBounds(c));
            return r;
        }
    }
}
