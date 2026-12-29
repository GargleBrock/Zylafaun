using System.Collections.Immutable;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Threading;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Ductus;
using Zylafaun.Services.Generators.GregorianChant.Navigation;
using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.ViewModels.ChantStudio;

/// <summary>
/// ViewModel for the structural timeline control.
/// Owns the <see cref="TimelineList"/> node collection, drill-down navigation state,
/// undo/redo stacks, and all node CRUD operations. The View binds to this and
/// handles only visual rendering and mouse/keyboard interaction.
/// </summary>
public sealed class StructuralTimelineViewModel : INotifyPropertyChanged
{
    // ═══════════════════════════════════════════════════════════════════════════
    // State
    // ═══════════════════════════════════════════════════════════════════════════

    private EditingContext? _editingContext;
    private ChantLevelKind? _currentGenre;
    private string _statusText = "Drag items onto the timeline";
    private int _seed;

    // The root node of the composition (Level 0). The studio's suite starts on the
    // word-morphology profile (D294 ninety-fifth amendment); a recipe sets its own.
    private readonly ChantSuiteNode _ChantSuiteRoot = new()
    {
        WordMaker = Services.Generators.GregorianChant.Structure.Morphology.Profile.ChantWordMaker.Profile,
    };

    // Drill-down navigation state
    // Top-level nodes are stashed here when the user drills deeper.
    private readonly List<ChantTimelineNode> _topLevelNodes = [];
    // Stack of nodes drilled into, bottom = first drill, top = most recent.
    // Each node's Children list holds the next level's content.
    private readonly Stack<ChantTimelineNode> _drillStack = new();
    private readonly Dictionary<EditingLevel, Guid> _drillDownIndices = [];

    // Undo/Redo
    private readonly Stack<TimelineUndoAction> _undoStack = new();
    private readonly Stack<TimelineUndoAction> _redoStack = new();
    private const int MaxUndoDepth = 50;
    private bool _isUndoRedoOperation;
    private bool _isRestoringLevel;

    // Deep structure projection
    private Composition? _composition;
    private DispatcherTimer? _projectionDebounceTimer;

    // ═══════════════════════════════════════════════════════════════════════════
    // Constructor
    // ═══════════════════════════════════════════════════════════════════════════

    public StructuralTimelineViewModel()
    {
        Nodes = new TimelineList();
        Nodes.StructureChanged += OnStructureChangedForProjection;

        // Seed the suite root's dynamics from the user's last-used Dynamics dialog
        // settings (persisted) so a new session/chant starts at the values they
        // last chose rather than the factory defaults.
        ChantDynamicsDefaults.ApplyTo(_ChantSuiteRoot);
        // Likewise seed the suite-default arsis/thesis breath (ISS-070 Stage 4); null
        // setting → the starting breath (D443 ninth amendment: ritardando and arsis at half).
        ChantArsisThesisDefaults.ApplyTo(_ChantSuiteRoot);
        // Likewise seed the suite-default graded rest lengths (ISS-073); null setting →
        // RestLengthControls.Default, so this is byte-identical until a default is saved.
        ChantRestLengthDefaults.ApplyTo(_ChantSuiteRoot);

        // Initialize with default Chant Suite node (Composition Root)
        Nodes.Append(_ChantSuiteRoot);
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // Properties
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// The root node of the Chant Suite/composition.
    /// Used by the navigator to render the root even when the timeline is empty.
    /// </summary>
    public ChantSuiteNode ChantSuiteRoot => _ChantSuiteRoot;

    /// <summary>
    /// The doubly linked list of timeline nodes. This is the primary data model.
    /// </summary>
    public TimelineList Nodes { get; }

    /// <summary>
    /// The editing context that manages navigation state and level transitions.
    /// </summary>
    public EditingContext? EditingContext
    {
        get => _editingContext;
        set
        {
            if (ReferenceEquals(_editingContext, value))
                return;

            if (_editingContext != null)
            {
                _editingContext.Navigated -= OnEditingContextNavigated;
                _editingContext.PropertyChanged -= OnEditingContextPropertyChanged;
            }

            _editingContext = value;

            if (_editingContext != null)
            {
                _editingContext.Navigated += OnEditingContextNavigated;
                _editingContext.PropertyChanged += OnEditingContextPropertyChanged;
            }

            OnPropertyChanged();
            OnPropertyChanged(nameof(CurrentLevel));
            LevelChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// The current chant genre being edited.
    /// </summary>
    public ChantLevelKind? CurrentGenre
    {
        get => _currentGenre;
        set
        {
            if (_currentGenre == value)
                return;
            _currentGenre = value;
            OnPropertyChanged();
            GenreChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// Human-readable status text for display.
    /// </summary>
    public string StatusText
    {
        get => _statusText;
        set
        {
            if (_statusText == value)
                return;
            _statusText = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Convenience accessor for the current editing level.
    /// </summary>
    public EditingLevel CurrentLevel => _editingContext?.CurrentLevel ?? EditingLevel.CompositionRoot;

    /// <summary>
    /// The random seed used by <see cref="FinishTree"/> to create reproducible generation results.
    /// Synced from the generation lane's seed control.
    /// </summary>
    public int Seed
    {
        get => _seed;
        set
        {
            if (_seed == value) return;
            _seed = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Returns true if there are actions that can be undone.
    /// </summary>
    public bool CanUndo => _undoStack.Count > 0;

    /// <summary>
    /// Returns true if there are actions that can be redone.
    /// </summary>
    public bool CanRedo => _redoStack.Count > 0;

    /// <summary>
    /// Checks whether a proposed NameID is unique within the current composition context.
    /// Compares against the Composition title (if bound) and the ChantSuiteRoot title.
    /// Pass <paramref name="excludeNode"/> to skip the self-check when the caller is
    /// validating the name of a node that has already been written to.
    /// </summary>
    public bool IsNameIdUnique(string nameId, ChantTimelineNode? excludeNode = null)
    {
        if (string.IsNullOrWhiteSpace(nameId))
            return false;

        // Check against existing ChantSuiteRoot title (if already set to something non-default)
        if (!ReferenceEquals(_ChantSuiteRoot, excludeNode) &&
            _ChantSuiteRoot.Title != "New Chant Suite" &&
            string.Equals(_ChantSuiteRoot.Title, nameId, StringComparison.OrdinalIgnoreCase))
            return false;

        // Check against Composition.Title if a composition is bound
        if (_composition != null &&
            string.Equals(_composition.Title, nameId, StringComparison.OrdinalIgnoreCase))
            return false;

        return true;
    }

    /// <summary>
    /// Generates a machine-created NameID based on timestamp and a short random suffix.
    /// Format: "Chant-YYYYMMDD-XXXX" where XXXX is a 4-char hex suffix.
    /// </summary>
    public static string GenerateMachineNameId()
    {
        var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        var suffix = Guid.NewGuid().ToString("N")[..4].ToUpperInvariant();
        return $"Chant-{stamp}-{suffix}";
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // Events (for View to subscribe to)
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>Raised when the editing level changes (for View to update palette/breadcrumbs).</summary>
    public event EventHandler? LevelChanged;

    /// <summary>Raised when the current genre changes (for View to update palette highlighting).</summary>
    public event EventHandler? GenreChanged;

    /// <summary>
    /// Raised when <see cref="FinishTree"/> has drawn an antiphon's phrases and the words in them
    /// (C215): the moment at which a length asked for in the Msrs box is given to it. Not raised
    /// for phrases that stood there before, nor for phrases drawn without their words.
    /// </summary>
    public event EventHandler? AntiphonDrawn;

    /// <summary>Raised when a navigation event occurs (drill-down/up).</summary>
    public event EventHandler<NavigationEventArgs>? Navigated;

    // ═══════════════════════════════════════════════════════════════════════════
    // Node CRUD Operations
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Appends a phrase component node to the end of the timeline.
    /// Cauda-aware: inserts before any trailing Cauda.
    /// </summary>
    public void AppendNode(PhraseComponentKind phraseComponent)
    {
        var node = new PhraseNode(phraseComponent);
        AppendNodeToList(node);
        StatusText = $"Appended {phraseComponent}";
    }

    /// <summary>
    /// Appends a phrase type node to the timeline.
    /// </summary>
    public void AppendPhraseType(PhraseTypeKind phraseType)
    {
        var metadata = PhraseTypeRegistry.GetMetadata(phraseType);
        var componentKind = MapPhraseTypeToComponent(phraseType);
        var node = new PhraseNode(phraseType, componentKind);
        AppendNodeToList(node);
        StatusText = $"Added {metadata.DisplayName}";
    }

    /// <summary>
    /// Appends a chant unit node to the timeline.
    /// </summary>
    public void AppendChantUnit(ChantLevelKind chantKind)
    {
        var node = new ChantUnitNode(chantKind);
        Nodes.Append(node);
        StatusText = $"Added {chantKind.DisplayName()}";
    }

    /// <summary>
    /// Appends a chant unit node built from a melodic-morphology profile.
    /// User-facing status text uses the profile's descriptive display name.
    /// </summary>
    public void AppendChantUnit(MelodicMorphologyProfile profile)
    {
        var node = new ChantUnitNode(profile);
        Nodes.Append(node);
        StatusText = $"Added {profile.DisplayName}";
    }

    /// <summary>
    /// Appends a pre-configured chant unit node to the timeline.
    /// </summary>
    public void AppendChantUnit(ChantUnitNode node)
    {
        Nodes.Append(node);
        StatusText = $"Added {node.ChantLevelKind.DisplayName()}";
    }

    /// <summary>
    /// Expands a liturgical assemblage template into its prescribed chant-unit
    /// sequence and appends those units to the current (Chant Suite) timeline.
    /// Mirrors the slot expansion in <see cref="FinishTree"/>, but for on-demand
    /// palette adds rather than autocomplete. Reprise indices are made absolute
    /// against the units already in the suite, so repeats resolve correctly when
    /// several assemblages are stacked into one suite.
    /// </summary>
    public void AppendAssemblage(AssemblageKind kind)
    {
        int baseIndex = Nodes.OfType<ChantUnitNode>().Count();
        var slots = AssemblageTemplate.GetSlots(kind);

        foreach (var slot in slots)
        {
            var node = new ChantUnitNode(slot.Kind)
            {
                IsReprise = slot.IsReprise,
                RepriseSourceIndex = slot.IsReprise ? baseIndex + slot.RepriseSourceIndex : -1,
                PerformingGroupOverride = slot.Group
            };
            Nodes.Append(node);
        }

        // Record the chosen assemblage on the suite root for reference/serialization.
        if (ChantSuiteRoot != null)
            ChantSuiteRoot.Assemblage = kind;

        StatusText = $"Added {kind.DisplayName()} ({slots.Length} units)";
    }

    /// <summary>
    /// Creates a repeated chant unit from the given source unit and appends it to the end.
    /// If the source is already a reprise, the original source index is preserved.
    /// </summary>
    public bool CreateRepeatChantUnit(ChantUnitNode sourceNode)
    {
        if (sourceNode == null)
            return false;

        int sourceIndex = sourceNode.IsReprise && sourceNode.RepriseSourceIndex >= 0
            ? sourceNode.RepriseSourceIndex
            : sourceNode.Index;

        if (sourceIndex < 0)
            return false;

        var repeatNode = new ChantUnitNode(sourceNode.ChantLevelKind, sourceNode.PhraseComponent, sourceNode.Duration)
        {
            IsReprise = true,
            RepriseSourceIndex = sourceIndex,
            PerformingGroupOverride = sourceNode.PerformingGroupOverride,
            DifferentiaId = sourceNode.DifferentiaId,
            TextureState = sourceNode.TextureState,
            RealizationHint = sourceNode.RealizationHint,
            Mode = sourceNode.Mode,
            CentoReference = sourceNode.CentoReference,
            HasMoraVoci = sourceNode.HasMoraVoci,
            RealizationAlpha = sourceNode.RealizationAlpha,
            RealizationBeta = sourceNode.RealizationBeta,
            RealizationGamma = sourceNode.RealizationGamma
        };

        Nodes.Append(repeatNode);

        RecordUndoableAction(new TimelineUndoAction
        {
            ActionType = TimelineActionType.AddNode,
            Node = repeatNode,
            NewPredecessor = repeatNode.Previous,
            PhraseComponent = repeatNode.PhraseComponent,
            Description = $"Create Repeat ({sourceNode.ChantLevelKind.DisplayName()})"
        });

        StatusText = $"Created repeat of {sourceNode.ChantLevelKind.DisplayName()}";
        return true;
    }

    /// <summary>
    /// Appends a melodic segment node to the timeline.
    /// Cauda-aware: inserts before any trailing Cauda.
    /// </summary>
    public void AppendMelodicSegment(MelodicSegmentKind segment)
    {
        var node = new WordNode(segment);
        AppendNodeToList(node);
        StatusText = $"Appended {segment.GetDisplayName()}";
    }

    /// <summary>
    /// Appends a Cauda to the timeline. Only one Cauda is allowed.
    /// </summary>
    public void AppendCauda()
    {
        foreach (var existingNode in Nodes)
        {
            if (existingNode.IsCauda)
            {
                StatusText = "Cauda already exists \u2014 only one allowed";
                return;
            }
        }

        var node = new PhraseNode(PhraseComponentKind.Cauda);
        Nodes.InsertLast(node);
        StatusText = "Appended Cauda (terminal marker)";
    }

    /// <summary>
    /// Inserts a phrase type node relative to a target node.
    /// </summary>
    /// <param name="phraseType">The phrase type to insert.</param>
    /// <param name="target">The target node; null means insert at head.</param>
    /// <param name="insertBefore">True to insert before target, false to insert after.</param>
    public void InsertPhraseType(PhraseTypeKind phraseType, ChantTimelineNode? target, bool insertBefore)
    {
        var metadata = PhraseTypeRegistry.GetMetadata(phraseType);
        var componentKind = MapPhraseTypeToComponent(phraseType);
        var node = new PhraseNode(phraseType, componentKind);
        InsertNodeRelative(node, target, insertBefore);
        RecordUndoableAction(new TimelineUndoAction
        {
            ActionType = TimelineActionType.AddNode,
            Node = node,
            PhraseComponent = componentKind,
            NewPredecessor = node.Previous,
            Description = $"Add {metadata.DisplayName}"
        });
        StatusText = $"Inserted {metadata.DisplayName}";
    }

    /// <summary>
    /// Inserts a phrase component node relative to a target node.
    /// </summary>
    public void InsertNode(PhraseComponentKind phraseComponent, ChantTimelineNode? target, bool insertBefore)
    {
        var node = new PhraseNode(phraseComponent);
        InsertNodeRelative(node, target, insertBefore);
        RecordUndoableAction(new TimelineUndoAction
        {
            ActionType = TimelineActionType.AddNode,
            Node = node,
            PhraseComponent = phraseComponent,
            NewPredecessor = node.Previous,
            Description = $"Add {phraseComponent}"
        });
        StatusText = $"Inserted {phraseComponent}";
    }

    /// <summary>
    /// Inserts a chant unit node relative to a target node.
    /// </summary>
    public void InsertChantUnit(ChantLevelKind chantKind, ChantTimelineNode? target, bool insertBefore)
    {
        var node = new ChantUnitNode(chantKind);
        InsertNodeRelative(node, target, insertBefore);
        StatusText = $"Inserted {chantKind.DisplayName()}";
    }

    /// <summary>
    /// Inserts a chant unit node built from a melodic-morphology profile.
    /// User-facing status text uses the profile's descriptive display name.
    /// </summary>
    public void InsertChantUnit(MelodicMorphologyProfile profile, ChantTimelineNode? target, bool insertBefore)
    {
        var node = new ChantUnitNode(profile);
        InsertNodeRelative(node, target, insertBefore);
        StatusText = $"Inserted {profile.DisplayName}";
    }

    /// <summary>
    /// Inserts a melodic segment node relative to a target node.
    /// </summary>
    public void InsertMelodicSegment(MelodicSegmentKind segment, ChantTimelineNode? target, bool insertBefore)
    {
        var node = new WordNode(segment);
        InsertNodeRelative(node, target, insertBefore);
        StatusText = $"Inserted {segment.GetDisplayName()}";
    }

    /// <summary>
    /// Deletes a node from the timeline with undo support.
    /// If the deleted node was the drilled-into node at the current level,
    /// all deeper saved children and drill-down state are discarded.
    /// </summary>
    public void DeleteNode(ChantTimelineNode node)
    {
        var predecessor = node.Previous;
        RecordUndoableAction(new TimelineUndoAction
        {
            ActionType = TimelineActionType.RemoveNode,
            Node = node,
            PreviousPredecessor = predecessor,
            PhraseComponent = node.PhraseComponent,
            Description = $"Delete {node.PhraseComponent}"
        });
        Nodes.Remove(node);

        // If this node was the drilled-into node at the current level,
        // its children (saved in deeper levels) are now orphaned — discard them.
        CleanUpOrphanedDrillDownState(node.Id, CurrentLevel);

        StatusText = $"Deleted {node.PhraseComponent}";
    }

    /// <summary>
    /// Clears drill-down state when a node that was drilled into is deleted.
    /// The node's own Children list is automatically orphaned with the node.
    /// </summary>
    private void CleanUpOrphanedDrillDownState(Guid deletedId, EditingLevel level)
    {
        if (!_drillDownIndices.TryGetValue(level, out Guid drilledId) || drilledId != deletedId)
            return;

        int levelOntology = level.OntologyLevel();

        foreach (EditingLevel el in Enum.GetValues<EditingLevel>())
        {
            if (el.OntologyLevel() <= levelOntology)
                _drillDownIndices.Remove(el);
        }

        // Remove drill stack entries at or below this level
        var remaining = new Stack<ChantTimelineNode>();
        foreach (var entry in _drillStack.Reverse())
        {
            if (entry.Id == deletedId)
                break;
            remaining.Push(entry);
        }
        _drillStack.Clear();
        foreach (var entry in remaining.Reverse())
            _drillStack.Push(entry);

        System.Diagnostics.Debug.WriteLine(
            $"[CleanUpOrphanedDrillDownState] Cleared drill-down state at and below {level} for deleted node {deletedId}");
    }

    /// <summary>
    /// Duplicates a node and inserts the clone immediately after it.
    /// </summary>
    public void DuplicateNode(ChantTimelineNode node)
    {
        ChantTimelineNode clone = node switch
        {
            WordNode w => new WordNode(w.MelodicSegment, w.Duration),
            PhraseNode p => p.PhraseTypeKind.HasValue
                ? new PhraseNode(p.PhraseTypeKind.Value, p.PhraseComponent, p.Duration)
                : new PhraseNode(p.PhraseComponent, p.Duration),
            ChantUnitNode u => new ChantUnitNode(u.ChantLevelKind, u.PhraseComponent, u.Duration),
            _ => new PhraseNode(node.PhraseComponent, node.Duration)
        };

        clone.TextureState = node.TextureState;
        clone.RealizationHint = node.RealizationHint;
        clone.Mode = node.Mode;
        clone.CentoReference = node.CentoReference;
        clone.HasMoraVoci = node.HasMoraVoci;

        Nodes.InsertAfter(node, clone);

        RecordUndoableAction(new TimelineUndoAction
        {
            ActionType = TimelineActionType.AddNode,
            Node = clone,
            NewPredecessor = node,
            PhraseComponent = clone.PhraseComponent,
            Description = $"Duplicate {node.PhraseComponent}"
        });

        StatusText = $"Duplicated {node.PhraseComponent}";
    }

    /// <summary>
    /// Clears the current level's nodes and any saved child-level snapshots.
    /// Parent-level snapshots (more abstract / higher ontology) are preserved
    /// so the user can drill back up to an intact parent structure.
    /// At the root level (ChantCycle), this is a full reset.
    /// </summary>
    public void ClearNodes()
    {
        System.Diagnostics.Debug.WriteLine($"[ClearNodes] START — Level={CurrentLevel}, Genre={_currentGenre}, NodeCount={Nodes.Count}");
        _undoStack.Clear();
        _redoStack.Clear();

        int currentOntology = CurrentLevel.OntologyLevel();

        foreach (EditingLevel level in Enum.GetValues<EditingLevel>())
        {
            if (level.OntologyLevel() <= currentOntology)
                _drillDownIndices.Remove(level);
        }

        // Clear drill stack entries at or below the current level
        var remaining = new Stack<ChantTimelineNode>();
        foreach (var entry in _drillStack.Reverse())
        {
            // Keep entries above the current ontology level
            remaining.Push(entry);
        }
        _drillStack.Clear();
        // Only re-push entries that are above the current level.
        // Since the stack represents a chain from top down, and we're clearing
        // "at and below" the current level, the stack should be cleared entirely
        // when at the top level, and partially otherwise.
        if (CurrentLevel != EditingLevel.ChantSuite)
        {
            foreach (var entry in remaining.Reverse())
                _drillStack.Push(entry);
        }

        if (CurrentLevel == EditingLevel.CompositionRoot)
        {
            CurrentGenre = null;
            _topLevelNodes.Clear();
            // At root level, "clear" means reset to default root node
            Nodes.Clear();
            Nodes.Append(_ChantSuiteRoot);
            StatusText = "Reset to default Chant Suite";
            return;
        }

        if (CurrentLevel == EditingLevel.ChantSuite)
        {
            CurrentGenre = null;
            _topLevelNodes.Clear();
        }

        // Clear nodes AFTER state cleanup so that the StructureChanged event
        // (which triggers tree rebuilds in the navigator) sees consistent state.
        Nodes.Clear();
        System.Diagnostics.Debug.WriteLine($"[ClearNodes] DONE — NodeCount={Nodes.Count}");

        StatusText = "Timeline cleared";
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // Undo / Redo
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Undoes the last action.
    /// </summary>
    public void Undo()
    {
        if (!CanUndo)
            return;

        var action = _undoStack.Pop();
        _isUndoRedoOperation = true;

        try
        {
            switch (action.ActionType)
            {
                case TimelineActionType.AddNode:
                    Nodes.Remove(action.Node);
                    break;
                case TimelineActionType.RemoveNode:
                    if (action.PreviousPredecessor != null)
                        Nodes.InsertAfter(action.PreviousPredecessor, action.Node);
                    else
                        Nodes.InsertFirst(action.Node);
                    break;
                case TimelineActionType.MoveNode:
                    Nodes.MoveAfter(action.Node, action.PreviousPredecessor);
                    break;
                case TimelineActionType.ResizeNode:
                    action.Node.Duration = action.PreviousDuration;
                    break;
            }

            _redoStack.Push(action);
            StatusText = $"Undo: {action.Description}";
        }
        finally
        {
            _isUndoRedoOperation = false;
        }
    }

    /// <summary>
    /// Redoes the last undone action.
    /// </summary>
    public void Redo()
    {
        if (!CanRedo)
            return;

        var action = _redoStack.Pop();
        _isUndoRedoOperation = true;

        try
        {
            switch (action.ActionType)
            {
                case TimelineActionType.AddNode:
                    if (action.NewPredecessor != null)
                        Nodes.InsertAfter(action.NewPredecessor, action.Node);
                    else
                        Nodes.InsertFirst(action.Node);
                    break;
                case TimelineActionType.RemoveNode:
                    Nodes.Remove(action.Node);
                    break;
                case TimelineActionType.MoveNode:
                    Nodes.MoveAfter(action.Node, action.NewPredecessor);
                    break;
                case TimelineActionType.ResizeNode:
                    action.Node.Duration = action.NewDuration;
                    break;
            }

            _undoStack.Push(action);
            StatusText = $"Redo: {action.Description}";
        }
        finally
        {
            _isUndoRedoOperation = false;
        }
    }

    /// <summary>
    /// Records an action for undo support. No-op during undo/redo replay.
    /// </summary>
    public void RecordUndoableAction(TimelineUndoAction action)
    {
        if (_isUndoRedoOperation)
            return;

        _undoStack.Push(action);
        _redoStack.Clear();

        while (_undoStack.Count > MaxUndoDepth)
        {
            var items = _undoStack.ToList();
            items.RemoveAt(items.Count - 1);
            _undoStack.Clear();
            for (int i = items.Count - 1; i >= 0; i--)
                _undoStack.Push(items[i]);
        }
    }

    /// <summary>
    /// Clears undo/redo stacks (e.g., after drill-down level change).
    /// </summary>
    public void ClearUndoHistory()
    {
        _undoStack.Clear();
        _redoStack.Clear();
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // Drill-Down Navigation
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Handles double-click drill-down on a node.
    /// Saves the current level's nodes into the node tree, then navigates deeper.
    /// </summary>
    public void DrillDownIntoNode(ChantTimelineNode node)
    {
        var currentLevel = CurrentLevel;

        if (currentLevel == EditingLevel.CompositionRoot && _editingContext != null)
        {
            StashCurrentNodesToTree();
            _drillDownIndices[currentLevel] = node.Id;
            _drillStack.Push(node);

            string suiteName = node is ChantSuiteNode cn && !string.IsNullOrWhiteSpace(cn.Title)
                ? $"Chant Suite: {cn.Title}"
                : "Chant Suite";
            _editingContext.DrillDownToSuite(suiteName);
        }
        else if (currentLevel == EditingLevel.ChantSuite && _editingContext != null)
        {
            StashCurrentNodesToTree();
            _drillDownIndices[currentLevel] = node.Id;
            _drillStack.Push(node);

            string chantId = node.Id.ToString();
            string chantName = node is ChantUnitNode u
                ? u.ChantLevelKind.DisplayName()
                : node.Label;
            _editingContext.DrillDownToChant(chantId, chantName);
        }
        else if (currentLevel == EditingLevel.ChantUnit && _editingContext != null)
        {
            StashCurrentNodesToTree();
            _drillDownIndices[currentLevel] = node.Id;
            _drillStack.Push(node);

            int phraseIndex = GetNodeIndex(node);
            string phraseName = node.Label;
            _editingContext.DrillDownToPhrase(phraseIndex, $"Phrase {phraseIndex + 1} \u2014 {phraseName}");
        }
    }

    /// <summary>
    /// Drills up one level.
    /// </summary>
    public void DrillUp()
    {
        _editingContext?.DrillUp();
    }

    /// <summary>
    /// Drills all the way up to the Composition Root so the whole node tree is
    /// authoritative (each DrillUp saves the current level's buffer into its parent's
    /// Children). Structural edits issued from the Navigator (delete, regenerate,
    /// generate children) call this first so they operate on the live tree and are not
    /// blocked by the drill-path guard. Bounded against a malformed drill stack.
    /// </summary>
    public void DrillToRoot()
    {
        int guard = 0;
        while (CurrentLevel != EditingLevel.CompositionRoot && guard++ < 32)
            DrillUp();
    }

    /// <summary>
    /// Navigates to a specific breadcrumb level.
    /// </summary>
    public void NavigateTo(EditingLevel level)
    {
        _editingContext?.NavigateTo(level);
    }

    /// <summary>
    /// Navigates the drill stack so that <paramref name="target"/> is shown as a
    /// selectable item at the resulting level — drilling up to the root and then
    /// back down through the target's ancestors as needed. Used by the
    /// navigator→timeline selection sync so clicking a node in the 3D Navigator
    /// reveals the matching timeline node even when it lives at a deeper (or
    /// shallower) level than the one currently displayed.
    ///
    /// Returns false (leaving navigation unchanged from the root) when the target
    /// cannot be resolved within the current node tree — e.g. a reprise-borrowed
    /// leaf whose source node lives in another subtree, or a node from a stale
    /// tree. Reuses the existing <see cref="DrillUp"/>/<see cref="DrillDownIntoNode"/>
    /// flow rather than mutating drill state directly, so the stash/restore
    /// invariants (ISS-027) are preserved.
    /// </summary>
    public bool NavigateToNode(ChantTimelineNode target)
    {
        if (target == null || _editingContext == null)
            return false;

        // Drill all the way up first. Drilling up runs SaveNodesToNodeChildren on
        // the way, so once we reach the root every node's Children list is
        // authoritative and safe to search for the target's path.
        int upGuard = 0;
        while (CurrentLevel != EditingLevel.CompositionRoot && upGuard++ < 16)
            DrillUp();

        // Build the path root → target over the persistent node tree.
        var path = new List<ChantTimelineNode>();
        if (!TryFindNodePath(Nodes.ToList(), target, path))
            return false;

        // Drill into every node on the path except the target itself, so the
        // target ends up displayed as a selectable item. Each ancestor must be
        // present in the live Nodes list before we drill into it, otherwise
        // DrillDownIntoNode would stash the wrong level.
        for (int i = 0; i < path.Count - 1; i++)
        {
            var ancestor = path[i];
            if (!CurrentNodesContains(ancestor))
                return false;
            DrillDownIntoNode(ancestor);
        }

        return true;
    }

    private bool CurrentNodesContains(ChantTimelineNode node)
    {
        for (var cur = Nodes.Head; cur != null; cur = cur.Next)
            if (ReferenceEquals(cur, node))
                return true;
        return false;
    }

    private static bool TryFindNodePath(
        IReadOnlyList<ChantTimelineNode> roots,
        ChantTimelineNode target,
        List<ChantTimelineNode> path)
    {
        foreach (var node in roots)
        {
            path.Add(node);
            if (ReferenceEquals(node, target))
                return true;
            if (TryFindNodePath(node.Children, target, path))
                return true;
            path.RemoveAt(path.Count - 1);
        }
        return false;
    }

    /// <summary>
    /// The node that was most recently drilled into (top of drill stack).
    /// </summary>
    public ChantTimelineNode? DrilledIntoNode => _drillStack.Count > 0 ? _drillStack.Peek() : null;

    /// <summary>
    /// True when <paramref name="node"/> is on the active drill path — i.e. it is the
    /// node currently drilled into, or one of its ancestors on the way down. While
    /// drilled in, the live <see cref="Nodes"/> buffer shadows the drilled node's
    /// <see cref="ChantTimelineNode.Children"/>, so a caller that re-rolls this node's
    /// structure would either fight the live buffer (if it is the drilled node) or
    /// orphan the user's current view (if it is an ancestor). Such callers must refuse
    /// until the user navigates back up. When the stack is empty every node's Children
    /// is authoritative, so this returns false for all nodes.
    /// </summary>
    public bool IsNodeOnActiveDrillPath(ChantTimelineNode node)
        => node != null && _drillStack.Contains(node);

    /// <summary>
    /// Returns all top-level timeline nodes (the Chant Suite level).
    /// When the user is at the top level, returns current Nodes;
    /// otherwise returns the stashed top-level nodes.
    /// </summary>
    public IReadOnlyList<ChantTimelineNode> TopLevelNodes
    {
        get
        {
            if (_drillStack.Count == 0)
                return Nodes.ToList();
            return _topLevelNodes;
        }
    }

    /// <summary>
    /// The composition to project deep structure into.
    /// When set, timeline structure changes are automatically projected (debounced)
    /// into the composition's deep structure DAG for the 3D Navigator.
    /// </summary>
    public Composition? Composition
    {
        get => _composition;
        set
        {
            if (ReferenceEquals(_composition, value))
                return;
            _composition = value;
            OnPropertyChanged();
            ScheduleProjection();
        }
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // Genre Configuration
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Initializes the timeline with the default phrase sequence for the current genre.
    /// </summary>
    /// <returns>True if the timeline was initialized.</returns>
    public bool InitializeFromGenreConfiguration()
    {
        if (!_currentGenre.HasValue)
            return false;

        var config = GenrePhraseConfigurationProvider.Instance.GetConfiguration(_currentGenre.Value);
        var defaultSequence = config.DefaultPhraseSequence;

        if (defaultSequence.Length == 0)
            return false;

        Nodes.Clear();

        foreach (var phraseType in defaultSequence)
        {
            var componentKind = MapPhraseTypeToComponent(phraseType);
            var node = new PhraseNode(phraseType, componentKind);
            Nodes.Append(node);
        }

        StatusText = $"Initialized {config.DisplayName} with {defaultSequence.Length} default phrases";
        return true;
    }

    /// <summary>
    /// Returns the default phrase sequence for the specified genre.
    /// </summary>
    public static IReadOnlyList<PhraseTypeKind> GetDefaultSequenceForGenre(ChantLevelKind genre)
        => GenrePhraseConfigurationProvider.Instance.GetDefaultSequence(genre);

    // ═══════════════════════════════════════════════════════════════════════════
    // Mapping
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Maps PhraseTypeKind to PhraseComponentKind for ChantTimelineNode creation.
    /// The 42 phrase types collapse to 13 rendering components based on functional similarity.
    /// </summary>
    public static PhraseComponentKind MapPhraseTypeToComponent(PhraseTypeKind phraseType)
    {
        return phraseType switch
        {
            // Initial phrases
            PhraseTypeKind.Intonation => PhraseComponentKind.Intonation,
            PhraseTypeKind.DirectRecitation => PhraseComponentKind.DirectRecitation,
            PhraseTypeKind.Exclamatory => PhraseComponentKind.Exclamatory,
            PhraseTypeKind.MetricHead => PhraseComponentKind.Intonation,
            PhraseTypeKind.MelismaticIntonation => PhraseComponentKind.Intonation,
            PhraseTypeKind.FinalisIntonation => PhraseComponentKind.Intonation,
            PhraseTypeKind.DeepIntonation => PhraseComponentKind.Intonation,
            PhraseTypeKind.FormulaicInitium => PhraseComponentKind.Intonation,
            PhraseTypeKind.MetricOpening => PhraseComponentKind.Intonation,

            // Medial phrases
            PhraseTypeKind.StableRecitation => PhraseComponentKind.StableRecitation,
            PhraseTypeKind.Progressive => PhraseComponentKind.Progressive,
            PhraseTypeKind.Elaborative => PhraseComponentKind.Elaborative,
            PhraseTypeKind.Parenthetical => PhraseComponentKind.Parenthetical,
            PhraseTypeKind.AscendingMedial => PhraseComponentKind.Progressive,
            PhraseTypeKind.FormulaicMedial => PhraseComponentKind.StableRecitation,
            PhraseTypeKind.HighProgressive => PhraseComponentKind.Progressive,
            PhraseTypeKind.FormulaicRecitation => PhraseComponentKind.StableRecitation,
            PhraseTypeKind.MetricRecitation => PhraseComponentKind.StableRecitation,
            PhraseTypeKind.IterativeExtension => PhraseComponentKind.Elaborative,
            PhraseTypeKind.OpenMelisma => PhraseComponentKind.Elaborative,

            // Terminal phrases
            PhraseTypeKind.Cadential => PhraseComponentKind.Cadential,
            PhraseTypeKind.Transitional => PhraseComponentKind.Transitional,
            PhraseTypeKind.MelismaticSummary => PhraseComponentKind.MelismaticSummary,
            PhraseTypeKind.Cauda => PhraseComponentKind.Cauda,
            PhraseTypeKind.DirectCadence => PhraseComponentKind.Cadential,
            PhraseTypeKind.FormulaClosure => PhraseComponentKind.Cadential,
            PhraseTypeKind.FormulaicCadence => PhraseComponentKind.Cadential,
            PhraseTypeKind.FormulaicTerminal => PhraseComponentKind.Cadential,
            PhraseTypeKind.ExtendedMelisma => PhraseComponentKind.Elaborative,
            PhraseTypeKind.DescentMelisma => PhraseComponentKind.Elaborative,
            PhraseTypeKind.HalfCadence => PhraseComponentKind.Transitional,
            PhraseTypeKind.StrophicRepeat => PhraseComponentKind.Cadential,

            // Connective phrases
            PhraseTypeKind.Bridge => PhraseComponentKind.Bridge,
            PhraseTypeKind.Iterative => PhraseComponentKind.Iterative,
            PhraseTypeKind.ProgressiveBridge => PhraseComponentKind.Bridge,
            PhraseTypeKind.FreeMelisma => PhraseComponentKind.Elaborative,
            PhraseTypeKind.MelismaticBridge => PhraseComponentKind.Bridge,

            // Special
            PhraseTypeKind.Climactic => PhraseComponentKind.Elaborative,

            // Free composition
            PhraseTypeKind.Inventio => PhraseComponentKind.Intonation,
            PhraseTypeKind.MediatioInventa => PhraseComponentKind.StableRecitation,
            PhraseTypeKind.Terminatio => PhraseComponentKind.Cadential,
            PhraseTypeKind.Transitus => PhraseComponentKind.Bridge,

            _ => PhraseComponentKind.StableRecitation
        };
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // Internal Helpers
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Appends a node to the list, inserting before any trailing Cauda.
    /// </summary>
    private void AppendNodeToList(ChantTimelineNode node)
    {
        if (Nodes.Tail?.IsCauda == true)
            Nodes.InsertBefore(Nodes.Tail, node);
        else
            Nodes.InsertLast(node);
    }

    /// <summary>
    /// Inserts a node relative to a target, respecting Cauda constraints.
    /// </summary>
    private void InsertNodeRelative(ChantTimelineNode node, ChantTimelineNode? target, bool insertBefore)
    {
        if (Nodes.Count == 0)
        {
            Nodes.InsertFirst(node);
            return;
        }

        if (target == null)
        {
            // No target — append to end (Cauda-aware)
            if (Nodes.Tail?.IsCauda == true)
                Nodes.InsertBefore(Nodes.Tail, node);
            else
                Nodes.InsertLast(node);
            return;
        }

        if (target.IsCauda)
        {
            // Never insert after Cauda — always before
            Nodes.InsertBefore(target, node);
            return;
        }

        if (insertBefore)
        {
            Nodes.InsertBefore(target, node);
        }
        else
        {
            // If next is Cauda, insert before it instead of after target
            if (target.Next?.IsCauda == true)
                Nodes.InsertBefore(target.Next, node);
            else
                Nodes.InsertAfter(target, node);
        }
    }

    /// <summary>
    /// Saves current Nodes into the drilled-into node's Children list.
    /// </summary>
    // ⚠ DESTRUCTIVE / DIRECTIONAL: this treats the flat editing list `Nodes` as the
    // single source of truth and OVERWRITES parentNode.Children with it (Clear +
    // re-add). It is the correct direction ONLY when `Nodes` is current.
    //
    // Any code path that builds the tree by writing straight to a node's `.Children`
    // (e.g. FinishTree / CompleteSubtreePreservingLayout) while the user is drilled in
    // leaves `Nodes` stale — and the next sync here will WIPE the freshly built
    // subtree. Such code MUST reload `Nodes` from the drilled node's `.Children`
    // before the coalesced sync fires. This exact gap caused ISS-027's follow-on bug:
    // navigator auto-complete generated a full tree, then this method cleared it
    // (rootChildren=0) because `Nodes` still held the pre-completion level.
    // See CompleteSubtreePreservingLayout.
    private void SaveNodesToNodeChildren(ChantTimelineNode parentNode)
    {
        parentNode.Children.Clear();
        var current = Nodes.Head;
        while (current != null)
        {
            parentNode.Children.Add(current);
            current = current.Next;
        }
    }

    /// <summary>
    /// Stashes current Nodes into the node tree before drilling deeper.
    /// If at top level (stack empty), saves to <see cref="_topLevelNodes"/>;
    /// otherwise saves to the current drilled-into node's Children.
    /// </summary>
    private void StashCurrentNodesToTree()
    {
        if (_drillStack.Count > 0)
        {
            SaveNodesToNodeChildren(_drillStack.Peek());
        }
        else
        {
            _topLevelNodes.Clear();
            var current = Nodes.Head;
            while (current != null)
            {
                _topLevelNodes.Add(current);
                current = current.Next;
            }
        }
    }

    /// <summary>
    /// Restores parent level nodes from the node tree after drilling up.
    /// If the stack is now empty, restores from <see cref="_topLevelNodes"/>;
    /// otherwise restores from the current top-of-stack node's Children.
    /// </summary>
    private void RestoreParentLevelFromTree()
    {
        List<ChantTimelineNode> parentNodes;

        if (_drillStack.Count > 0)
        {
            parentNodes = _drillStack.Peek().Children;
        }
        else
        {
            parentNodes = _topLevelNodes;
        }

        _isRestoringLevel = true;
        try
        {
            Nodes.Clear();
            if (parentNodes.Count > 0)
            {
                foreach (var node in parentNodes)
                {
                    node.Previous = null;
                    node.Next = null;
                    node.List = null;
                    Nodes.Append(node);
                }
                StatusText = $"Restored {parentNodes.Count} items";
            }
            else
            {
                var level = CurrentLevel;
                StatusText = level switch
                {
                    EditingLevel.CompositionRoot => "No root node found \u2014 resetting",
                    EditingLevel.ChantSuite => "No Chant Suite structure \u2014 add chant units to begin",
                    EditingLevel.ChantUnit => "No chant unit structure \u2014 add phrases to begin",
                    EditingLevel.Phrase => "No phrase structure \u2014 add components to begin",
                    _ => "Timeline cleared"
                };

                if (level == EditingLevel.CompositionRoot)
                {
                    Nodes.Append(_ChantSuiteRoot);
                }
            }
        }
        finally
        {
            _isRestoringLevel = false;
        }
    }

    private void LoadContentForDrilledLevel(EditingLevel targetLevel, ChantTimelineNode drilledNode)
    {
        _isRestoringLevel = true;
        try
        {
            if (drilledNode.Children.Count > 0)
            {
                // Restore previously created children from the node itself.
                Nodes.Clear();
                foreach (var node in drilledNode.Children)
                {
                    node.Previous = null;
                    node.Next = null;
                    node.List = null;
                    Nodes.Append(node);
                }

                // Set genre context if drilling into a chant unit level
                if (targetLevel == EditingLevel.ChantUnit && drilledNode is ChantUnitNode restoredUnit)
                {
                    CurrentGenre = restoredUnit.ChantLevelKind;
                }

                ClearUndoHistory();
                StatusText = $"Restored {Nodes.Count} items";
                return;
            }

            // No saved children — start with an empty timeline.
            // Defaults are available on demand via the context menu ("Load Defaults").
            Nodes.Clear();
            ClearUndoHistory();

            if (targetLevel == EditingLevel.ChantUnit && drilledNode is ChantUnitNode emptyUnit)
            {
                CurrentGenre = emptyUnit.ChantLevelKind;
                StatusText = $"Editing {emptyUnit.ChantLevelKind.DisplayName()} \u2014 add phrases or right-click a node for defaults";
            }
            else if (targetLevel == EditingLevel.Phrase)
            {
                string phraseName = drilledNode is PhraseNode emptyPhrase && emptyPhrase.PhraseTypeKind.HasValue
                    ? PhraseTypeRegistry.GetDisplayName(emptyPhrase.PhraseTypeKind.Value)
                    : drilledNode.PhraseComponent.ToString();
                StatusText = $"Editing {phraseName} \u2014 add segments or right-click a node for defaults";
            }
            else
            {
                StatusText = "Add items to the timeline";
            }
        }
        finally
        {
            _isRestoringLevel = false;
        }
    }

    /// <summary>
    /// Populates the timeline with the default phrase sequence for the given genre.
    /// Called on demand from the context menu ("Load Defaults").
    /// </summary>
    public void LoadChantUnitPhrases(ChantLevelKind chantKind)
    {
        Nodes.Clear();
        CurrentGenre = chantKind;

        var defaultSequence = GenrePhraseConfigurationProvider.Instance.GetDefaultSequence(chantKind);

        if (defaultSequence.Count == 0)
        {
            // Fallback when no genre-specific default sequence is registered.
            // Three phrases is the historical median across the legacy
            // ChantUnitDefinition table and matches the morphology presets'
            // typical short-form layout.
            const int FallbackPhraseCount = 3;
            CreateDefaultPhraseStructure(FallbackPhraseCount);
            StatusText = $"Loaded fallback structure with {FallbackPhraseCount} phrases";
            return;
        }

        double durationPerPhrase = Math.Max(1.0, 6.0 / defaultSequence.Count);

        if (Nodes.Count > 0)
        {
            System.Diagnostics.Debug.WriteLine($"WARNING: Nodes were unexpectedly added after Clear(). Count={Nodes.Count}. Clearing again.");
            Nodes.Clear();
        }

        foreach (var phraseType in defaultSequence)
        {
            var componentKind = MapPhraseTypeToComponent(phraseType);
            var node = new PhraseNode(phraseType, componentKind, durationPerPhrase);
            Nodes.Append(node);
        }

        if (Nodes.Count != defaultSequence.Count)
        {
            System.Diagnostics.Debug.WriteLine($"ERROR: Node count mismatch! Expected {defaultSequence.Count}, got {Nodes.Count}");
            Nodes.Clear();
            foreach (var phraseType in defaultSequence)
            {
                var componentKind = MapPhraseTypeToComponent(phraseType);
                var node = new PhraseNode(phraseType, componentKind, durationPerPhrase);
                Nodes.Append(node);
            }
        }

        ClearUndoHistory();

        var config = GenrePhraseConfigurationProvider.Instance.GetConfiguration(chantKind);
        StatusText = $"Loaded {config.DisplayName} structure ({Nodes.Count} phrases)";
    }

    private void CreateDefaultPhraseStructure(int phraseCount)
    {
        double durationPerPhrase = Math.Max(1.0, 6.0 / phraseCount);

        for (int i = 0; i < phraseCount; i++)
        {
            PhraseComponentKind component;
            if (i == 0)
                component = PhraseComponentKind.Intonation;
            else if (i == phraseCount - 1)
                component = PhraseComponentKind.Cadential;
            else
                component = PhraseComponentKind.StableRecitation;

            var node = new PhraseNode(component, durationPerPhrase);
            Nodes.Append(node);
        }
    }

    /// <summary>
    /// Populates the timeline with the default melodic segments for the given phrase node.
    /// Called on demand from the context menu ("Load Defaults").
    /// </summary>
    public void LoadPhraseComponents(ChantTimelineNode phraseNode)
    {
        Nodes.Clear();

        var segments = phraseNode is PhraseNode pn && pn.PhraseTypeKind.HasValue
            ? GetSegmentsForPhraseType(pn.PhraseTypeKind.Value)
            : GetSegmentsForComponent(phraseNode.PhraseComponent);

        foreach (var (segment, duration) in segments)
        {
            var node = new WordNode(segment, duration);
            Nodes.Append(node);
        }

        ClearUndoHistory();

        string phraseName = phraseNode is PhraseNode pn2 && pn2.PhraseTypeKind.HasValue
            ? PhraseTypeRegistry.GetDisplayName(pn2.PhraseTypeKind.Value)
            : phraseNode.PhraseComponent.ToString();
        StatusText = $"Editing {phraseName} \u2014 {Nodes.Count} segments";
    }

    /// <summary>
    /// Recursively completes the subtree from the given node downward,
    /// populating children with genre/formal-module defaults at each level.
    /// Nodes that already have children are left untouched.
    /// At the leaf (WordNode) level, generates and caches a <see cref="ChantSchematic"/>
    /// so the word editor displays a stable result without re-rolling on open.
    /// </summary>
    /// <param name="node">The root node to complete.</param>
    /// <param name="rng">Optional RNG instance. When <c>null</c>, a new <see cref="Random"/>
    /// seeded from <see cref="Seed"/> is created for reproducible generation.</param>
    /// <returns>The total number of nodes created.</returns>
    /// <summary>
    /// Returns true if <paramref name="node"/> is a user-defined node — an
    /// Inventio chant unit (<see cref="ChantLevelKind.UndefinedChant"/>) or a
    /// Ficta phrase (Inventio / MediatioInventa / Terminatio / Transitus) — that
    /// has no children yet (i.e. its structure has not been authored). These are
    /// the nodes whose stochastic auto-completion is gated behind a prompt.
    /// </summary>
    public static bool IsIncompleteUserDefined(ChantTimelineNode node) =>
        node.Children.Count == 0 &&
        (
            (node is ChantUnitNode u && u.ChantLevelKind == ChantLevelKind.UndefinedChant) ||
            (node is PhraseNode p && p.PhraseTypeKind is { } pk && IsFictaPhrase(pk))
        );

    private static bool IsFictaPhrase(PhraseTypeKind kind) =>
        kind is PhraseTypeKind.Inventio
             or PhraseTypeKind.MediatioInventa
             or PhraseTypeKind.Terminatio
             or PhraseTypeKind.Transitus;

    /// <summary>
    /// Counts incomplete user-defined (Inventio/Ficta) nodes in the subtree
    /// rooted at <paramref name="root"/> (inclusive). Used to decide whether the
    /// auto-complete flow needs to prompt before completing them stochastically.
    /// </summary>
    public int CountIncompleteUserDefined(ChantTimelineNode root)
    {
        int count = 0;
        var stack = new Stack<ChantTimelineNode>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            var n = stack.Pop();
            if (IsIncompleteUserDefined(n)) count++;
            foreach (var child in n.Children)
                stack.Push(child);
        }
        return count;
    }

    /// <summary>
    /// Completes the subtree rooted at <paramref name="node"/> via
    /// <see cref="FinishTree"/>, preserving the durations of all pre-existing
    /// nodes so the timeline's time distribution is not distorted by the
    /// duration roll-up (a 1.0 unit would otherwise balloon to Σ of its new
    /// children). Only freshly generated children keep their generated
    /// durations. Returns the number of nodes created. Shared by the structural
    /// timeline and the 3D Navigator (ISS-020).
    /// </summary>
    public int CompleteSubtreePreservingLayout(ChantTimelineNode node, bool includeUserDefined, bool skipLocked = false, int maxDepth = int.MaxValue)
    {
        var preExisting = new Dictionary<ChantTimelineNode, double>();
        CollectDurations(node, preExisting);

        // Suppress the synchronous, per-Duration-set projection sync while the
        // subtree is being built. Without this, FinishTree's own duration writes
        // re-enter SyncNodesToTree → SaveNodesToNodeChildren, which Clears and
        // rebuilds the very Children list FinishTree is enumerating ("Collection
        // was modified"). The chokepoint coalesces every write in this scope into a
        // single StructureChanged fired when the scope closes. Nestable, so a
        // CompleteSubtree called within another bulk op defers to the outer scope.
        int created;
        using (Nodes.SuspendNotifications())
        {
            created = FinishTree(node, skipUserDefined: !includeUserDefined, skipLocked: skipLocked, maxDepth: maxDepth);

            foreach (var (existing, duration) in preExisting)
                existing.Duration = duration;

            // FinishTree wrote the new subtree straight onto the tree's Children. When
            // the user is drilled into a node (e.g. BeginCreation drills into the suite),
            // the flat editing list (Nodes) still reflects the pre-completion level, so
            // the coalesced post-build sync (SyncNodesToTree → SaveNodesToNodeChildren)
            // would clear the drilled node's Children and rebuild them from that stale
            // list — wiping everything just generated (the navigator then projected an
            // empty tree, rootChildren=0). Reload Nodes from the drilled level first so
            // the final sync writes the freshly built subtree back intact. Still inside
            // the suspended scope, so these appends don't fire per-node syncs.
            if (_drillStack.Count > 0)
            {
                var drilled = _drillStack.Peek();
                Nodes.Clear();
                foreach (var child in drilled.Children)
                    Nodes.Append(child);
            }

            // Guarantee exactly one coalesced sync on scope close, even if no
            // in-list Duration write happened to fire during the build. (When this
            // is a nested scope, the outermost scope absorbs it — one sync total.)
            Nodes.NotifyStructureChanged();
        }

        return created;
    }

    /// <summary>D572: <paramref name="mode"/> on <paramref name="node"/> and on every node inside it.</summary>
    private static void SetModeThroughout(ChantTimelineNode node, int mode)
    {
        node.Mode = mode;
        foreach (var child in node.Children)
            SetModeThroughout(child, mode);
    }

    private static void CollectDurations(ChantTimelineNode node, Dictionary<ChantTimelineNode, double> map)
    {
        map[node] = node.Duration;
        foreach (var child in node.Children)
            CollectDurations(child, map);
    }

    public int FinishTree(
        ChantTimelineNode node,
        Random? rng = null,
        ObligationState? carriedObligation = null,
        bool skipUserDefined = false,
        int? effectiveSeed = null,
        bool skipLocked = false,
        int maxDepth = int.MaxValue)
    {
        // Seed-tree mode (ISS-033) is the production path (no explicit rng passed):
        // each node builds its own Random from its effective seed, and children derive
        // their seeds from this node's, so the preview matches the authoritative
        // surface (GenerateMelodies reads the same root seed) and regenerating one
        // subtree leaves the others identical. When a caller passes an explicit rng
        // (existing unit tests), the legacy single-shared-stream behavior is preserved
        // bit-for-bit.
        bool seedTree = rng is null;
        if (seedTree && effectiveSeed is null)
            effectiveSeed = node.NodeSeed ?? Seed;
        var nodeRng = rng ?? new Random(effectiveSeed!.Value);
        int created = 0;

        // A deliberate HOLE (user-emptied sub-unit slot that sounds as a rest) is
        // never auto-filled by ordinary completion — it persists, and its whole
        // (empty) subtree with it, until an explicit Generate Missing clears the
        // flag first. Skip the node and everything under it.
        if (node.IsHole)
            return created;

        // Spine-lock skip (Generate Missing): a locked node freezes its whole
        // vertical spine, so completing "missing" structure must not fill empties
        // inside a locked subtree. Returning here also prunes the recursion below
        // it. Default callers (auto-complete, tests) pass skipLocked=false and are
        // unaffected.
        if (skipLocked && node.IsLocked)
            return created;

        // When auto-completing a branch, the caller may decline to fill in
        // user-defined nodes (Inventio units / Ficta phrases) — leave any that
        // are still empty untouched so the user can shape them by hand. Nodes
        // that already have children are completed normally below (ISS-005).
        if (skipUserDefined && IsIncompleteUserDefined(node))
            return created;

        if (node is ChantSuiteNode suiteNode)
        {
            // Level: CompositionRoot → populate with assemblage template if empty
            if (node.Children.Count == 0)
            {
                // When no explicit assemblage is set, the seed selects the template.
                var assemblage = suiteNode.Assemblage
                    ?? AssemblageTemplate.All[nodeRng.Next(AssemblageTemplate.All.Count)];

                // Store the resolved assemblage so the user can see what was chosen.
                suiteNode.Assemblage = assemblage;

                var slots = AssemblageTemplate.GetSlots(assemblage);
                foreach (var slot in slots)
                {
                    var child = new ChantUnitNode(slot.Kind)
                    {
                        IsReprise = slot.IsReprise,
                        RepriseSourceIndex = slot.RepriseSourceIndex,
                        PerformingGroupOverride = slot.Group
                    };
                    node.Children.Add(child);
                    created++;
                }
            }

            // D572 (the Experimental tab): each unit takes a drawn mode, never the same
            // twice in a row, the last unit's the first's; set on the unit and on
            // everything inside it, so a mode an earlier pass left on its phrases and
            // words does not stay. The draw has a stream of its own, so the rest of the
            // tree draws as it would with the switch off.
            if (suiteNode.VaryModeBetweenUnits && node.Mode is int framingMode)
            {
                var units = node.Children.OfType<ChantUnitNode>().ToList();
                var modeRng = seedTree
                    ? new Random(unchecked(effectiveSeed!.Value * 1_000_003 + 572))
                    : new Random(nodeRng.Next());
                var drawn = Services.Generators.GregorianChant.Structure.UnitModeVariation.Draw(
                    framingMode,
                    units.Select(u => u.IsReprise ? u.RepriseSourceIndex : -1).ToList(),
                    units.Select(u => skipLocked && u.IsLocked ? u.Mode : null).ToList(),
                    modeRng);
                for (int i = 0; i < units.Count; i++)
                    SetModeThroughout(units[i], drawn[i]);
            }

            // Anchor first and last chant units to the cycle's mode so
            // bookend chants default to the user-specified mode even when
            // interior chants later receive different mode overrides.
            if (node.Mode is int cycleMode)
            {
                var units = node.Children.OfType<ChantUnitNode>().ToList();
                if (units.Count > 0)
                {
                    units[0].Mode ??= cycleMode;
                    units[^1].Mode ??= cycleMode;
                }

                node.PropagateMode(cycleMode);
            }

            // Recurse into chant unit children (skipped when only this level was
            // requested — e.g. "Generate Children" populates units but not phrases).
            if (maxDepth > 1)
            {
                foreach (var child in node.Children)
                {
                    created += seedTree
                        ? FinishTree(child, rng: null, carriedObligation: null,
                            skipUserDefined: skipUserDefined,
                            effectiveSeed: node.EffectiveSeedForChild(effectiveSeed!.Value, child),
                            skipLocked: skipLocked, maxDepth: maxDepth - 1)
                        : FinishTree(child, rng, skipUserDefined: skipUserDefined, skipLocked: skipLocked, maxDepth: maxDepth - 1);
                }
            }

            // Mirror durations onto reprise units so they match their
            // source even before GenerateMelodies runs.
            var unitChildren = node.Children.OfType<ChantUnitNode>().ToList();
            foreach (var child in unitChildren)
            {
                if (child.IsReprise && child.RepriseSourceIndex >= 0
                    && child.RepriseSourceIndex < unitChildren.Count)
                {
                    var source = unitChildren[child.RepriseSourceIndex];
                    if (!source.IsReprise)
                        child.Duration = source.Duration;
                }
            }

            // Roll up: parent duration = sum of children
            RollUpDuration(node);
        }
        else if (node is ChantUnitNode unitNode)
        {
            // Reprise units reuse their source unit's material at generation time.
            // Skip child population so GenerateMelodies can copy wholesale.
            if (unitNode.IsReprise)
                return created;

            // Level: ChantCycle → populate with default phrases if empty
            bool antiphonDrawn = unitNode.ChantLevelKind == ChantLevelKind.Antiphon
                && node.Children.Count == 0 && maxDepth > 1;
            if (node.Children.Count == 0)
            {
                // Phrase skeleton source: the genre table. (The morphology-derived
                // skeleton behind the Morph. phrases box was dropped by D463. The
                // corpus-fitting stop that left a unit with no phrases when γ dominated
                // went with the three-point mixer, D375.)
                IReadOnlyList<PhraseTypeKind> defaultSequence =
                    GenrePhraseConfigurationProvider.Instance
                        .GetDefaultSequence(unitNode.ChantLevelKind);

                if (unitNode.ChantLevelKind == ChantLevelKind.Antiphon)
                {
                    // D517: an antiphon's plan is drawn from the corpus — its phrases, the
                    // words of each, how each closes, its recitation words; from the
                    // antiphons of the unit's own mode (D532 first amendment).
                    foreach (var planned in AntiphonPlan.Draw(nodeRng, unitNode.Mode))
                    {
                        var child = new PhraseNode(planned.Type, MapPhraseTypeToComponent(planned.Type), planned.Words.Length)
                        {
                            PlannedWords = planned.Words,
                        };
                        node.Children.Add(child);
                        created++;
                    }
                }
                else if (defaultSequence.Count > 0)
                {
                    double durationPerPhrase = Math.Max(1.0, 6.0 / defaultSequence.Count);
                    foreach (var phraseType in defaultSequence)
                    {
                        var componentKind = MapPhraseTypeToComponent(phraseType);
                        var child = new PhraseNode(phraseType, componentKind, durationPerPhrase);
                        node.Children.Add(child);
                        created++;
                    }
                }
            }

            // Propagate mode before recursion so children have context
            if (node.Mode is int unitMode)
                node.PropagateMode(unitMode);

            // Texture is inherited+overrideable the same way as mode: an explicit
            // unit texture flows down to phrases/words that have not overridden it.
            if (node.TextureState is TextureState unitTexture)
                node.PropagateTexture(unitTexture);

            // Recurse into phrase children, threading scalar obligation across
            // the phrase boundary (continuity_and_obligation_model.md §3.1):
            // multiply the previous phrase's final state by (t_close, t_link),
            // where t_close = 1 - R and t_link = C come from the boundary's
            // terminal component. Strong cadences erase carryover; weak ones
            // partially decay it; non-cadence endings let close persist and
            // halve link. Reset per ChantUnit — units are self-contained.
            ObligationState? phraseCarryover = null;
            // Recurse into phrase children (skipped when only this level was requested —
            // "Generate Children" on a unit populates phrases but not their words).
            if (maxDepth > 1)
            {
                foreach (var child in node.Children)
                {
                    created += seedTree
                        ? FinishTree(child, rng: null, phraseCarryover, skipUserDefined,
                            effectiveSeed: node.EffectiveSeedForChild(effectiveSeed!.Value, child),
                            skipLocked: skipLocked, maxDepth: maxDepth - 1)
                        : FinishTree(child, rng, phraseCarryover, skipUserDefined, skipLocked: skipLocked, maxDepth: maxDepth - 1);
                    if (child is PhraseNode finishedPhrase
                        && finishedPhrase.ObligationStateAtEnd is { } finalState)
                    {
                        var (finality, continuity) = DeriveBoundaryFactors(finishedPhrase);
                        phraseCarryover = finalState.ApplyBoundaryInheritance(finality, continuity);
                    }
                }
            }

            // Roll up: parent duration = sum of children
            RollUpDuration(node);

            if (antiphonDrawn)
                AntiphonDrawn?.Invoke(this, EventArgs.Empty);
        }
        else if (node is PhraseNode phraseNode)
        {
            // Level: ChantUnit → populate with default segments if empty
            if (node.Children.Count == 0)
            {
                var segments = phraseNode.PlannedWords is { } planned
                    ? planned.Select(k => (Segment: k, Duration: 1.0)).ToArray()
                    : phraseNode.PhraseTypeKind.HasValue
                        ? GetSegmentsForPhraseType(phraseNode.PhraseTypeKind.Value)
                        : GetSegmentsForComponent(phraseNode.PhraseComponent);

                foreach (var (segment, duration) in segments)
                {
                    var child = new WordNode(segment, duration);
                    node.Children.Add(child);
                    created++;
                }
            }

            // Propagate mode before recursion so WordNode leaves have context
            if (node.Mode is int phraseMode)
                node.PropagateMode(phraseMode);

            // Same for texture: an explicit phrase texture flows into its words.
            if (node.TextureState is TextureState phraseTexture)
                node.PropagateTexture(phraseTexture);

            // ── Phrase-level realization through the orchestrator ──────────
            // The cell layer (cadential cells for Mediatio / Termination /
            // FinalisLandingClosure / EmphaticFinalisLandingClosure) and the
            // Mediatio-promotion pass live inside ChantPhraseOrchestrator.
            // Generating WordNode leaves one-at-a-time bypasses both, so cells
            // never apply to cadences. We collect the phrase's WordNode leaves
            // here, build their projectors, and run them as a single phrase so
            // cell pre-planning, mediatio promotion, and cross-word anchoring
            // all happen on the seed-reproducible rng the studio threads in.
            var wordChildren = node.Children.OfType<WordNode>().ToList();
            if (wordChildren.Count > 0 && !DuctusPipelineSwitch.Active)
            {
                // Schematic generation is skipped when the Ductus pipeline is
                // active: DuctusMelodyGenerator.GenerateMelodies will overwrite
                // every WordNode's LastSchematic moments later, and the Stochastic
                // projector pass here would only contribute an intermediate
                // state that causes the Word editor to disagree with the MIDI
                // surface for the brief window between FinishTree and the
                // coordinator's dispatched pipeline. Tree structure still gets
                // built (children populated above), just no schematic content.
                int phraseModeForWords = (node.Mode ?? 1);
                int finalisMidiForPhrase = ChantMelodyGenerator.DefaultFinalisMidi(phraseModeForWords);

                // Build projectors only for WordNodes whose schematic is not
                // already cached. Words with a cached schematic are skipped so
                // re-finalizing a partially-finished tree is idempotent.
                var pendingWords = new List<WordNode>(wordChildren.Count);
                var pendingProjectors = new List<ChantWordProjector>(wordChildren.Count);
                // D374: the unit's last word draws from the word store's Cadence position.
                var holdingUnit = UnitHolding(node);
                var unitLastWord = holdingUnit is not null
                    && ReferenceEquals(holdingUnit.Children.OfType<PhraseNode>().LastOrDefault(), node)
                    ? wordChildren.LastOrDefault(x => !x.IsHole) : null;
                foreach (var w in wordChildren)
                {
                    if (w.LastSchematic is not null) continue;

                    int mode = w.Mode ?? phraseModeForWords;
                    int finalisMidi = w.Mode.HasValue
                        ? ChantMelodyGenerator.DefaultFinalisMidi(mode)
                        : finalisMidiForPhrase;

                    // Seed-tree mode: each word draws from its own seed (derived from
                    // this phrase's effective seed), so regenerating one word is
                    // independent of its phrase-mates. Legacy mode shares the stream.
                    var wordRng = seedTree
                        ? new Random(node.EffectiveSeedForChild(effectiveSeed!.Value, w))
                        : nodeRng;

                    pendingWords.Add(w);
                    pendingProjectors.Add(new ChantWordProjector
                    {
                        Id = $"finish-{w.Id:N}",
                        Name = w.Label,
                        Offset = 0,
                        Length = 1,
                        SegmentKind = w.MelodicSegment,
                        Texture = w.TextureState ?? TextureState.SemiOrnate,
                        // D375: the most specific slider that is set wins, as in generation.
                        Hint = w.RealizationHint == RealizationHint.Any
                            ? ChantSuiteNode.RealizationHintFor(
                                (_ChantSuiteRoot.RealizationAlpha,
                                 _ChantSuiteRoot.RealizationBeta,
                                 _ChantSuiteRoot.RealizationGamma),
                                holdingUnit, node, w, wordRng)
                            : w.RealizationHint,
                        EndsUnit = ReferenceEquals(w, unitLastWord),
                        CentoReference = w.CentoReference,
                        Mode = mode,
                        FinalisMidi = finalisMidi,
                        FragmentPicker = Zylafaun.Services.Generators.GregorianChant.Centonization.CentoFragmentPickerProvider.Instance,
                        Rng = wordRng,
                        // Register licensing (2026-06-11): same policy as the
                        // ProjectorPipelineUnitStrategy build — the phrase type
                        // declares who owns the high register.
                        RegisterCeilingDegree = Zylafaun.Services.Generators.GregorianChant
                            .PhraseTypeRegisterPolicy.CeilingFor(
                                (node as PhraseNode)?.PhraseTypeKind, mode)
                    });
                }

                if (pendingProjectors.Count > 0)
                {
                    try
                    {
                        using var draftWalker = DraftWalkerScope(holdingUnit);
                        // Reuse the same seeded rng for the cell layer so the
                        // entire chant — including which cell variant lands on
                        // each cadence — is reproducible from the studio Seed.
                        // Thread `carriedObligation` (final state of the prior
                        // phrase in this ChantUnit, tracked in the parent
                        // iteration) as the starting obligation pressure so
                        // continuity carries across the phrase boundary.
                        var projectionResult = ChantPhraseOrchestrator.ProjectPhrase(
                            pendingProjectors,
                            mode: phraseModeForWords,
                            chantSectionState: null,
                            cancellationToken: default,
                            cellPlanner: null,
                            cellRng: nodeRng,
                            initialObligation: carriedObligation);

                        // Persist the post-phrase scalar obligation state on
                        // the PhraseNode. Properties panel reads this for the
                        // obligation indicator (GENERATOR_OVERHAUL_HANDOFF.md);
                        // future work can also thread it into the next phrase's
                        // initialObligation to model cross-phrase carryover.
                        phraseNode.ObligationStateAtEnd = projectionResult.FinalObligation;

                        for (int i = 0; i < pendingProjectors.Count; i++)
                        {
                            var cwd = pendingProjectors[i];
                            var w = pendingWords[i];
                            if (cwd.Output is { } schematic && schematic.Degrees.Length > 0)
                            {
                                w.LastSchematic = schematic;
                                w.Duration = schematic.Degrees.Length;
                            }
                        }
                    }
                    catch
                    {
                        // Generation failure is non-fatal; leaves remain empty
                        // and a subsequent FinishTree pass can retry.
                    }
                }
            }

            // Recurse into any non-WordNode children (defensive: today the
            // PhraseNode populator only emits WordNode leaves, but if a future
            // change introduces deeper structure, those branches still need
            // their own FinishTree pass).
            if (maxDepth > 1)
            {
                foreach (var child in node.Children)
                {
                    if (child is WordNode) continue;
                    created += seedTree
                        ? FinishTree(child, rng: null, carriedObligation: null,
                            skipUserDefined: skipUserDefined,
                            effectiveSeed: node.EffectiveSeedForChild(effectiveSeed!.Value, child),
                            skipLocked: skipLocked, maxDepth: maxDepth - 1)
                        : FinishTree(child, rng, skipUserDefined: skipUserDefined, skipLocked: skipLocked, maxDepth: maxDepth - 1);
                }
            }

            // Roll up: parent duration = sum of children
            RollUpDuration(node);
        }
        else if (node is WordNode wordNode)
        {
            // Leaf level: generate and cache schematic if not already present.
            // Skipped when the Ductus pipeline is active for the same reason
            // as the phrase-level block above — DuctusMelodyGenerator will fill
            // LastSchematic via the coordinator's dispatch, and running the
            // Stochastic projector here only creates intermediate-state drift.
            if (wordNode.LastSchematic is null && !DuctusPipelineSwitch.Active)
            {
                int mode = wordNode.Mode ?? 1;
                int finalisMidi = ChantMelodyGenerator.DefaultFinalisMidi(mode);

                var cwd = new ChantWordProjector
                {
                    Id = $"finish-{wordNode.Id:N}",
                    Name = wordNode.Label,
                    Offset = 0,
                    Length = 1,
                    SegmentKind = wordNode.MelodicSegment,
                    Texture = wordNode.TextureState ?? TextureState.SemiOrnate,
                    // D375: the most specific slider that is set wins, as in generation.
                    Hint = wordNode.RealizationHint == RealizationHint.Any
                        ? ChantSuiteNode.RealizationHintFor(
                            (_ChantSuiteRoot.RealizationAlpha,
                             _ChantSuiteRoot.RealizationBeta,
                             _ChantSuiteRoot.RealizationGamma),
                            UnitHolding(wordNode), PhraseHolding(wordNode), wordNode, nodeRng)
                        : wordNode.RealizationHint,
                    CentoReference = wordNode.CentoReference,
                    Mode = mode,
                    FinalisMidi = finalisMidi,
                    FragmentPicker = Zylafaun.Services.Generators.GregorianChant.Centonization.CentoFragmentPickerProvider.Instance,
                    Rng = nodeRng
                };

                try
                {
                    using (DraftWalkerScope(UnitHolding(wordNode)))
                        cwd.Project();
                    if (cwd.Output is { } schematic && schematic.Degrees.Length > 0)
                    {
                        wordNode.LastSchematic = schematic;
                        wordNode.Duration = schematic.Degrees.Length;
                    }
                }
                catch
                {
                    // Generation failure is non-fatal; leave LastSchematic null
                }
            }
        }

        return created;
    }

    /// <summary>
    /// Derives the boundary inheritance factors (R, C) per
    /// continuity_and_obligation_model.md §3.1 from a finished phrase's
    /// terminal word. R (finality) and C (continuity strength) are looked
    /// up from the terminal word's <see cref="PhraseComponentDefinition"/>.
    /// Falls back to a Neutral boundary (no closure decay, midway link
    /// decay) when the phrase has no WordNode children — defensive only,
    /// since the FinishTree caller already gates on a non-null final state
    /// which implies at least one word produced output.
    /// </summary>
    private static (double Finality, double ContinuityStrength) DeriveBoundaryFactors(PhraseNode phrase)
    {
        var lastWord = phrase.Children.OfType<WordNode>().LastOrDefault();
        if (lastWord is null)
            return (0.0, BoundaryConstraint.Neutral.ContinuityStrength);

        var componentKind = MelodicSegmentToPhraseComponent.Map(lastWord.MelodicSegment);
        var def = PhraseComponentDefinition.ForKind(componentKind);
        return (def.Finality, def.CreateBoundaryConstraint().ContinuityStrength);
    }

    /// <summary>
    /// D435 ninth amendment (2026-12-10): the tree's draft makes each word under the suite's
    /// Walker record (the Walker tab's settings, with the unit's overrides), as generation does.
    /// The draft's note count is the count generation then obeys for the opening word and the
    /// ordinary words (D294 hundred-and-sixth amendment), so a Walker setting that decides a
    /// count acts only when it reaches the draft. Until this amendment the draft ran under the
    /// Walker's start values with the one switch "Length by the next word" taken from the suite
    /// (D435 eighth amendment), and "Note count from the corpus" at 0 did nothing to an ordinary
    /// word. With every Walker setting at its start value the draft is as it was.
    /// </summary>
    private Services.Generators.GregorianChant.Stochastic.WalkerParameters.WalkerScope DraftWalkerScope(ChantUnitNode? unit)
    {
        var suite = unit?.WalkerOverrides is { IsEmpty: false } overrides
            ? overrides.Apply(_ChantSuiteRoot.WalkerParameters)
            : _ChantSuiteRoot.WalkerParameters;
        return Services.Generators.GregorianChant.Stochastic.WalkerParameters.BeginScope(suite);
    }

    /// <summary>The chant unit holding a phrase or word (the tree has no parent links), or null.</summary>
    private ChantUnitNode? UnitHolding(ChantTimelineNode node)
        => _ChantSuiteRoot.Children.OfType<ChantUnitNode>()
            .FirstOrDefault(u => u.Children.Any(p => ReferenceEquals(p, node) || p.Children.Any(w => ReferenceEquals(w, node))));

    /// <summary>The phrase holding a word, or null.</summary>
    private PhraseNode? PhraseHolding(ChantTimelineNode word)
        => _ChantSuiteRoot.Children.OfType<ChantUnitNode>()
            .SelectMany(u => u.Children.OfType<PhraseNode>())
            .FirstOrDefault(p => p.Children.Any(w => ReferenceEquals(w, word)));

    /// <summary>
    /// Updates a parent node's duration to equal the sum of its children's durations.
    /// Called after recursion in <see cref="FinishTree"/> so that leaf-level duration
    /// changes (from schematic generation) propagate upward through the hierarchy.
    /// </summary>
    private static void RollUpDuration(ChantTimelineNode node)
    {
        if (node.Children.Count == 0)
            return;

        double total = 0;
        foreach (var child in node.Children)
            total += child.Duration;

        if (total > 0)
            node.Duration = total;
    }

    /// <summary>
    /// Returns the default melodic segment sequence for a given phrase type.
    /// Each phrase type maps to a segment breakdown informed by its tripartite profile.
    /// Also used by <see cref="ChantTimelineTreeRoot"/> to populate default children
    /// for non-drilled siblings in the 3D Navigator tree.
    /// </summary>
    internal static (MelodicSegmentKind Segment, double Duration)[] GetSegmentsForPhraseType(
        PhraseTypeKind phraseType) => phraseType switch
    {
        // ── Initial phrases ───────────────────────────────────────────────
        PhraseTypeKind.Intonation =>
        [
            (MelodicSegmentKind.Initium, 1.0),
            (MelodicSegmentKind.Tenor, 1.5),
            (MelodicSegmentKind.Termination, 1.0)
        ],
        PhraseTypeKind.DirectRecitation =>
        [
            (MelodicSegmentKind.Tenor, 2.0),
            (MelodicSegmentKind.Termination, 1.0)
        ],
        PhraseTypeKind.Exclamatory =>
        [
            (MelodicSegmentKind.Initium, 1.2),
            (MelodicSegmentKind.Tenor, 1.0),
            (MelodicSegmentKind.Preparatio, 0.8),
            (MelodicSegmentKind.Termination, 1.0)
        ],
        PhraseTypeKind.MetricHead =>
        [
            (MelodicSegmentKind.Initium, 1.0),
            (MelodicSegmentKind.Tenor, 1.5),
            (MelodicSegmentKind.Termination, 1.0)
        ],
        PhraseTypeKind.MelismaticIntonation =>
        [
            (MelodicSegmentKind.Initium, 1.2),
            (MelodicSegmentKind.Tenor, 1.5),
            (MelodicSegmentKind.Cauda, 1.5)
        ],
        PhraseTypeKind.FinalisIntonation =>
        [
            (MelodicSegmentKind.Initium, 1.0),
            (MelodicSegmentKind.Tenor, 1.5)
        ],
        PhraseTypeKind.DeepIntonation =>
        [
            (MelodicSegmentKind.Initium, 1.2),
            (MelodicSegmentKind.Tenor, 2.0)
        ],
        PhraseTypeKind.FormulaicInitium =>
        [
            (MelodicSegmentKind.Initium, 1.2),
            (MelodicSegmentKind.Tenor, 1.5)
        ],
        PhraseTypeKind.MetricOpening =>
        [
            (MelodicSegmentKind.Initium, 1.0),
            (MelodicSegmentKind.Tenor, 1.5)
        ],

        // ── Medial phrases ────────────────────────────────────────────────
        PhraseTypeKind.StableRecitation =>
        [
            (MelodicSegmentKind.Tenor, 2.5),
            (MelodicSegmentKind.Termination, 1.0)
        ],
        PhraseTypeKind.Progressive =>
        [
            (MelodicSegmentKind.Tenor, 1.5),
            (MelodicSegmentKind.Preparatio, 1.0),
            (MelodicSegmentKind.Termination, 1.0)
        ],
        PhraseTypeKind.Elaborative =>
        [
            (MelodicSegmentKind.Initium, 0.8),
            (MelodicSegmentKind.Tenor, 1.5),
            (MelodicSegmentKind.Cauda, 1.5)
        ],
        PhraseTypeKind.Parenthetical =>
        [
            (MelodicSegmentKind.Tenor, 1.5),
            (MelodicSegmentKind.Termination, 0.8)
        ],
        PhraseTypeKind.AscendingMedial =>
        [
            (MelodicSegmentKind.Initium, 0.8),
            (MelodicSegmentKind.Tenor, 1.5),
            (MelodicSegmentKind.Termination, 1.0)
        ],
        PhraseTypeKind.FormulaicMedial =>
        [
            (MelodicSegmentKind.Tenor, 1.5),
            (MelodicSegmentKind.Mediatio, 1.2)
        ],
        PhraseTypeKind.HighProgressive =>
        [
            (MelodicSegmentKind.Tenor, 1.5),
            (MelodicSegmentKind.Preparatio, 1.0),
            (MelodicSegmentKind.Termination, 1.0)
        ],
        PhraseTypeKind.FormulaicRecitation =>
        [
            (MelodicSegmentKind.Initium, 1.0),
            (MelodicSegmentKind.Tenor, 1.5),
            (MelodicSegmentKind.Mediatio, 1.0),
            (MelodicSegmentKind.Tenor, 1.5),
            (MelodicSegmentKind.Termination, 1.0)
        ],
        PhraseTypeKind.MetricRecitation =>
        [
            (MelodicSegmentKind.Tenor, 1.5),
            (MelodicSegmentKind.Preparatio, 0.8),
            (MelodicSegmentKind.Termination, 1.0)
        ],
        PhraseTypeKind.IterativeExtension =>
        [
            (MelodicSegmentKind.Tenor, 2.0),
            (MelodicSegmentKind.Cauda, 1.5)
        ],
        PhraseTypeKind.OpenMelisma =>
        [
            (MelodicSegmentKind.Tenor, 1.0),
            (MelodicSegmentKind.Cauda, 2.5)
        ],

        // ── Terminal phrases ──────────────────────────────────────────────
        PhraseTypeKind.Cadential =>
        [
            (MelodicSegmentKind.Preparatio, 1.0),
            (MelodicSegmentKind.Termination, 1.2)
        ],
        PhraseTypeKind.Transitional =>
        [
            (MelodicSegmentKind.Tenor, 1.2),
            (MelodicSegmentKind.Preparatio, 0.8),
            (MelodicSegmentKind.ConjunctiveClosure, 1.2)
        ],
        PhraseTypeKind.MelismaticSummary =>
        [
            (MelodicSegmentKind.Tenor, 0.8),
            (MelodicSegmentKind.Cauda, 2.0)
        ],
        PhraseTypeKind.Cauda =>
        [
            (MelodicSegmentKind.Cauda, 2.5)
        ],
        PhraseTypeKind.DirectCadence =>
        [
            (MelodicSegmentKind.Tenor, 1.0),
            (MelodicSegmentKind.Termination, 1.2)
        ],
        PhraseTypeKind.FormulaClosure =>
        [
            (MelodicSegmentKind.Termination, 1.5)
        ],
        PhraseTypeKind.FormulaicCadence =>
        [
            (MelodicSegmentKind.Tenor, 1.2),
            (MelodicSegmentKind.Preparatio, 1.0),
            (MelodicSegmentKind.Termination, 1.2)
        ],
        PhraseTypeKind.FormulaicTerminal =>
        [
            (MelodicSegmentKind.Tenor, 1.2),
            (MelodicSegmentKind.Preparatio, 1.0),
            (MelodicSegmentKind.Termination, 1.2)
        ],
        PhraseTypeKind.ExtendedMelisma =>
        [
            (MelodicSegmentKind.Cauda, 3.0)
        ],
        PhraseTypeKind.DescentMelisma =>
        [
            (MelodicSegmentKind.Preparatio, 0.8),
            (MelodicSegmentKind.Cauda, 2.5)
        ],
        PhraseTypeKind.HalfCadence =>
        [
            (MelodicSegmentKind.Tenor, 1.2),
            (MelodicSegmentKind.Preparatio, 1.0),
            (MelodicSegmentKind.Termination, 1.0)
        ],
        PhraseTypeKind.StrophicRepeat =>
        [
            (MelodicSegmentKind.Tenor, 1.0),
            (MelodicSegmentKind.Preparatio, 1.0),
            (MelodicSegmentKind.Termination, 1.2)
        ],

        // ── Connective phrases ────────────────────────────────────────────
        PhraseTypeKind.Bridge =>
        [
            (MelodicSegmentKind.Tenor, 1.0),
            (MelodicSegmentKind.Termination, 0.8)
        ],
        PhraseTypeKind.Iterative =>
        [
            (MelodicSegmentKind.Tenor, 2.0),
            (MelodicSegmentKind.Termination, 1.0)
        ],
        PhraseTypeKind.ProgressiveBridge =>
        [
            (MelodicSegmentKind.Tenor, 1.5),
            // Mediatio, NOT Preparatio: a bridge resets pitch for the next phrase;
            // it articulates medially and must not end on an unresolved cadence-
            // preparation (a Preparatio with no following Termination strands it —
            // it abuts the next phrase's Tenor). See FUNC-PREP-02 / ISS-074.
            (MelodicSegmentKind.Mediatio, 1.0)
        ],
        PhraseTypeKind.FreeMelisma =>
        [
            (MelodicSegmentKind.Tenor, 1.0),
            (MelodicSegmentKind.Cauda, 2.5)
        ],
        PhraseTypeKind.MelismaticBridge =>
        [
            (MelodicSegmentKind.Tenor, 1.5),
            // Mediatio, NOT Preparatio (see ProgressiveBridge above / ISS-074):
            // a bridge is non-cadential, so its tail is a medial articulation,
            // not a stranded cadence-preparation.
            (MelodicSegmentKind.Mediatio, 1.0)
        ],

        // ── Special ───────────────────────────────────────────────────────
        PhraseTypeKind.Climactic =>
        [
            (MelodicSegmentKind.Tenor, 1.0),
            (MelodicSegmentKind.Cauda, 2.5)
        ],

        // ── Free composition ──────────────────────────────────────────────
        PhraseTypeKind.Inventio =>
        [
            (MelodicSegmentKind.Initium, 1.0),
            (MelodicSegmentKind.Tenor, 1.5)
        ],
        PhraseTypeKind.MediatioInventa =>
        [
            (MelodicSegmentKind.Tenor, 1.5),
            (MelodicSegmentKind.Mediatio, 1.0),
            (MelodicSegmentKind.Tenor, 1.5)
        ],
        PhraseTypeKind.Terminatio =>
        [
            (MelodicSegmentKind.Preparatio, 1.0),
            (MelodicSegmentKind.Termination, 1.2)
        ],
        PhraseTypeKind.Transitus =>
        [
            (MelodicSegmentKind.Tenor, 1.5),
            // Mediatio, NOT Preparatio (see ProgressiveBridge above / ISS-074):
            // a transitus connects to the next phrase medially; it does not
            // prepare a cadence that never arrives.
            (MelodicSegmentKind.Mediatio, 1.0)
        ],

        // ── Fallback ─────────────────────────────────────────────────────
        _ =>
        [
            (MelodicSegmentKind.Initium, 1.0),
            (MelodicSegmentKind.Tenor, 1.5),
            (MelodicSegmentKind.Termination, 1.0)
        ]
    };

    /// <summary>
    /// Returns the default melodic segment sequence based on phrase component kind
    /// (fallback when no PhraseTypeKind is set).
    /// </summary>
    private static (MelodicSegmentKind Segment, double Duration)[] GetSegmentsForComponent(
        PhraseComponentKind component) => component switch
    {
        PhraseComponentKind.Intonation =>
        [
            (MelodicSegmentKind.Initium, 1.0),
            (MelodicSegmentKind.Tenor, 1.5),
            (MelodicSegmentKind.Termination, 1.0)
        ],
        PhraseComponentKind.StableRecitation =>
        [
            (MelodicSegmentKind.Tenor, 2.5),
            (MelodicSegmentKind.Termination, 1.0)
        ],
        PhraseComponentKind.Progressive =>
        [
            (MelodicSegmentKind.Tenor, 1.5),
            (MelodicSegmentKind.Preparatio, 1.0),
            (MelodicSegmentKind.Termination, 1.0)
        ],
        PhraseComponentKind.Elaborative =>
        [
            (MelodicSegmentKind.Initium, 0.8),
            (MelodicSegmentKind.Tenor, 1.5),
            (MelodicSegmentKind.Cauda, 1.5)
        ],
        PhraseComponentKind.Cadential =>
        [
            (MelodicSegmentKind.Preparatio, 1.0),
            (MelodicSegmentKind.Termination, 1.2)
        ],
        PhraseComponentKind.Transitional =>
        [
            (MelodicSegmentKind.Tenor, 1.2),
            (MelodicSegmentKind.Preparatio, 0.8),
            (MelodicSegmentKind.ConjunctiveClosure, 1.2)
        ],
        PhraseComponentKind.Parenthetical =>
        [
            (MelodicSegmentKind.Tenor, 1.5),
            (MelodicSegmentKind.Termination, 0.8)
        ],
        PhraseComponentKind.Bridge =>
        [
            (MelodicSegmentKind.Tenor, 1.0),
            (MelodicSegmentKind.Termination, 0.8)
        ],
        PhraseComponentKind.Cauda =>
        [
            (MelodicSegmentKind.Cauda, 2.5)
        ],
        _ =>
        [
            (MelodicSegmentKind.Initium, 1.0),
            (MelodicSegmentKind.Tenor, 1.5),
            (MelodicSegmentKind.Termination, 1.0)
        ]
    };

    private int GetNodeIndex(ChantTimelineNode target)
    {
        int index = 0;
        var current = Nodes.Head;
        while (current != null)
        {
            if (ReferenceEquals(current, target))
                return index;
            index++;
            current = current.Next;
        }
        return -1;
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // EditingContext Event Handlers
    // ═══════════════════════════════════════════════════════════════════════════

    private void OnEditingContextNavigated(object? sender, NavigationEventArgs e)
    {
        if (e.IsDrillDown && _drillStack.Count > 0)
        {
            var drilledNode = _drillStack.Peek();
            LoadContentForDrilledLevel(e.ToLevel, drilledNode);
        }
        else if (e.IsDrillUp)
        {
            // Save current nodes into the drilled-into node's Children
            if (_drillStack.Count > 0)
            {
                var drilledNode = _drillStack.Pop();
                SaveNodesToNodeChildren(drilledNode);
            }

            // Restore the parent level's nodes
            RestoreParentLevelFromTree();

            if (e.ToLevel == EditingLevel.ChantSuite)
            {
                CurrentGenre = null;
            }
        }

        // Re-raise for the View
        OnPropertyChanged(nameof(CurrentLevel));
        Navigated?.Invoke(this, e);
        LevelChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnEditingContextPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(Services.Generators.GregorianChant.Navigation.EditingContext.CurrentLevel)
            or nameof(Services.Generators.GregorianChant.Navigation.EditingContext.Breadcrumbs))
        {
            OnPropertyChanged(nameof(CurrentLevel));
            LevelChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// Gets the status text for the current editing level.
    /// </summary>
    public string GetStatusTextForLevel()
    {
        return CurrentLevel switch
        {
            EditingLevel.CompositionRoot => "Composition Root \u2014 Double-click to edit content, Right-click for properties",
            EditingLevel.ChantSuite => "Drag Components (Antiphon, Hymn, Tract) onto the timeline",
            EditingLevel.ChantUnit => "Build Prime Colon structure. Differentia will comply with subsequent Intonation",
            EditingLevel.Phrase => GetGenreSpecificPhraseStatusText(),
            EditingLevel.Component => "Edit component parameters (Texture, Realization, Cento reference)",
            _ => "Drag items onto the timeline"
        };
    }

    private string GetGenreSpecificPhraseStatusText()
    {
        if (!_currentGenre.HasValue)
            return "Drag phrase components onto the timeline";

        var sequence = GenrePhraseConfigurationProvider.Instance.GetDefaultSequence(_currentGenre.Value);
        if (sequence.Count == 0)
            return "Drag phrase components onto the timeline";

        var phraseNames = sequence.Select(pt => PhraseTypeRegistry.GetMetadata(pt).DisplayName);
        return $"Default: {string.Join(" \u2192 ", phraseNames)}";
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // Absolute Timeline Fractions
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Computes the absolute position of the current timeline view within the
    /// whole composition, expressed as (AbsoluteStart, AbsoluteFraction) in [0,1].
    /// At the top level both values are (0.0, 1.0). When drilled deeper, the
    /// fractions are recursively composed through the drill stack so that ruler
    /// labels and per-node percentages reflect absolute composition position.
    /// </summary>
    public (double AbsoluteStart, double AbsoluteFraction) GetAbsoluteTimelineFractions()
    {
        if (_drillStack.Count == 0)
            return (0.0, 1.0);

        // Walk the drill stack bottom-to-top (oldest drill first)
        var stack = _drillStack.Reverse().ToList();
        double absoluteStart = 0.0;
        double absoluteFraction = 1.0;

        for (int i = 0; i < stack.Count; i++)
        {
            var drilledNode = stack[i];

            // Determine the sibling list at this level
            IReadOnlyList<ChantTimelineNode> siblings;
            if (i == 0)
                siblings = _topLevelNodes.Count > 0 ? _topLevelNodes : [drilledNode];
            else
                siblings = stack[i - 1].Children;

            if (siblings.Count == 0)
                continue;

            double totalSiblingDuration = 0;
            foreach (var s in siblings)
                totalSiblingDuration += s.Duration;

            if (totalSiblingDuration <= 0)
                continue;

            double offsetDuration = 0;
            foreach (var s in siblings)
            {
                if (s.Id == drilledNode.Id)
                    break;
                offsetDuration += s.Duration;
            }

            absoluteStart += (offsetDuration / totalSiblingDuration) * absoluteFraction;
            absoluteFraction *= drilledNode.Duration / totalSiblingDuration;
        }

        return (absoluteStart, absoluteFraction);
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // Deep Structure Projection
    // ═══════════════════════════════════════════════════════════════════════════

    private void OnStructureChangedForProjection(object? sender, EventArgs e)
    {
        // A bulk subtree completion would otherwise fire this synchronously on every
        // Duration write, and the sync below (SaveNodesToNodeChildren) would
        // Clear+rebuild the Children list FinishTree is mid-enumeration over. That is
        // now prevented at the source: CompleteSubtreePreservingLayout wraps the build
        // in TimelineList.SuspendNotifications, so this handler runs ONCE after the
        // build finishes — by which point that method has reloaded `Nodes` from the
        // drilled level so this sync writes the built subtree back instead of wiping it.
        SyncNodesToTree();
        ScheduleProjection();
    }

    /// <summary>
    /// Forces a refresh of the deep-structure projection after the Chant Suite
    /// tree has been mutated outside of <see cref="TimelineList"/> (for example,
    /// by <see cref="Services.ChantStudio.ChantGenerationRecipeService.ApplyToSuite"/>
    /// when a recipe is rehydrated). Without this, the projector keeps showing
    /// the pre-rehydration state because no <see cref="TimelineList.StructureChanged"/>
    /// event was fired by the bulk tree rebuild.
    /// </summary>
    public void NotifyTreeRehydrated()
    {
        Nodes.NotifyStructureChanged();
    }

    /// <summary>
    /// Syncs the current <see cref="Nodes"/> content back into the node tree
    /// so that the navigator and projector always see the live state.
    /// At the top level this updates <see cref="_topLevelNodes"/>;
    /// when drilled in, it updates the drilled-into node's <see cref="ChantTimelineNode.Children"/>.
    /// </summary>
    private void SyncNodesToTree()
    {
        if (_isRestoringLevel)
            return;

        if (_drillStack.Count > 0)
        {
            SaveNodesToNodeChildren(_drillStack.Peek());
        }
        else
        {
            _topLevelNodes.Clear();
            var current = Nodes.Head;
            while (current != null)
            {
                _topLevelNodes.Add(current);
                current = current.Next;
            }
        }
    }

    /// <summary>
    /// Schedules a debounced projection of the timeline into the composition's deep structure.
    /// Uses a throttled timer to provide live updates during continuous interactions (like dragging/resizing),
    /// while still coalescing high-frequency events.
    /// </summary>
    private void ScheduleProjection()
    {
        if (_composition == null)
            return;

        if (_projectionDebounceTimer == null)
        {
            _projectionDebounceTimer = new DispatcherTimer
            {
                // 50ms interval allows ~20fps updates during dragging, providing responsive feedback
                // without overwhelming the UI thread with re-projections.
                Interval = System.TimeSpan.FromMilliseconds(50)
            };
            _projectionDebounceTimer.Tick += OnProjectionDebounceTimerTick;
        }

        // Only start if not running (Throttle pattern).
        // This ensures updates happen periodically during continuous interaction,
        // rather than waiting until interaction stops (Debounce pattern).
        if (!_projectionDebounceTimer.IsEnabled)
        {
            _projectionDebounceTimer.Start();
        }
    }

    private void OnProjectionDebounceTimerTick(object? sender, EventArgs e)
    {
        _projectionDebounceTimer?.Stop();

        if (_composition == null)
            return;

        try
        {
            int count = ChantDeepStructureProjector.ProjectToDeepStructure(this, _composition);
            System.Diagnostics.Debug.WriteLine($"[ChantProjection] Projected {count} sheaves to deep structure");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[ChantProjection] Error: {ex.Message}");
        }
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // INotifyPropertyChanged
    // ═══════════════════════════════════════════════════════════════════════════

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
