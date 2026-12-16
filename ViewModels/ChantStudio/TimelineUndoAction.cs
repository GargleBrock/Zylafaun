using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.ViewModels.ChantStudio;

/// <summary>
/// Types of undoable actions on the timeline.
/// </summary>
public enum TimelineActionType
{
    /// <summary>Node was added to the timeline.</summary>
    AddNode,

    /// <summary>Node was removed from the timeline.</summary>
    RemoveNode,

    /// <summary>Node was moved to a different position (reordered).</summary>
    MoveNode,

    /// <summary>Node's duration was resized.</summary>
    ResizeNode
}

/// <summary>
/// Captures the state needed to undo/redo an action on the timeline.
/// </summary>
public sealed class TimelineUndoAction
{
    /// <summary>Type of action performed.</summary>
    public TimelineActionType ActionType { get; init; }

    /// <summary>The node that was affected.</summary>
    public required ChantTimelineNode Node { get; init; }

    /// <summary>Node's duration before the action (for resize).</summary>
    public double PreviousDuration { get; init; }

    /// <summary>Node's duration after the action (for resize).</summary>
    public double NewDuration { get; init; }

    /// <summary>Previous node in list before the action (for move/reorder).</summary>
    public ChantTimelineNode? PreviousPredecessor { get; init; }

    /// <summary>Previous node in list after the action (for move/reorder).</summary>
    public ChantTimelineNode? NewPredecessor { get; init; }

    /// <summary>For AddNode: phrase component and other initial properties.</summary>
    public PhraseComponentKind? PhraseComponent { get; init; }

    /// <summary>Human-readable description of the action.</summary>
    public string Description { get; init; } = string.Empty;
}
