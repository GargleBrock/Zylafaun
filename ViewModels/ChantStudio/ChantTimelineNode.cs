using System.ComponentModel;
using Zylafaun.Services.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.ViewModels.ChantStudio;

/// <summary>
/// Abstract base class for nodes in the structural timeline doubly linked list.
/// Position is derived at render time by traversing from head and accumulating durations.
/// Concrete subclasses: <see cref="ChantUnitNode"/>, <see cref="PhraseNode"/>, <see cref="WordNode"/>.
/// </summary>
public abstract class ChantTimelineNode : INotifyPropertyChanged
{
    private double _duration = 1.0;
    private PhraseComponentKind _phraseComponent;
    private TextureState? _textureState;
    private RealizationHint _realizationHint = RealizationHint.Any;
    private int? _mode;
    private string? _centoReference;
    private bool _hasMoraVoci;
    private double _realizationAlpha;
    private double _realizationBeta;
    private double _realizationGamma;
    private int? _nodeSeed;
    private bool _isLocked;
    private bool _isHole;

    /// <summary>
    /// Unique identifier for this node (used for control lookup).
    /// </summary>
    public Guid Id { get; private set; } = Guid.NewGuid();

    /// <summary>
    /// Restores the persisted identity of a recipe-rehydrated node.  This keeps
    /// piano-roll surface-note provenance connected to the matching word node
    /// after a melody asset is saved, closed, and reopened.
    /// </summary>
    public void RestoreId(Guid id)
    {
        if (id != Guid.Empty)
            Id = id;
    }

    /// <summary>
    /// Child nodes at the next deeper editing level.
    /// Populated when the user drills into this node and adds/loads content.
    /// Stored structurally on the node so the full hierarchy is always accessible
    /// without external bookkeeping dictionaries.
    /// </summary>
    public List<ChantTimelineNode> Children { get; } = [];

    /// <summary>
    /// Previous node in the timeline sequence. Null if this is the head.
    /// </summary>
    public ChantTimelineNode? Previous { get; internal set; }

    /// <summary>
    /// Next node in the timeline sequence. Null if this is the tail.
    /// </summary>
    public ChantTimelineNode? Next { get; internal set; }

    /// <summary>
    /// The reference to the containing list. Set by TimelineList on insertion.
    /// </summary>
    internal TimelineList? List { get; set; }

    /// <summary>
    /// Relative duration of this element (in abstract units, not pixels).
    /// Default is 1.0 (one "standard" unit). Can be resized to any positive value.
    /// Actual pixel width is computed at render time based on total duration and canvas width.
    /// </summary>
    public double Duration
    {
        get => _duration;
        set
        {
            if (value <= 0)
                throw new ArgumentOutOfRangeException(nameof(value), "Duration must be positive.");

            if (Math.Abs(_duration - value) > 0.0001)
            {
                _duration = value;
                OnPropertyChanged(nameof(Duration));
                List?.NotifyStructureChanged();
            }
        }
    }

    /// <summary>
    /// The macro-structural phrase component this node represents.
    /// Defines functional position within the phrase arch.
    /// </summary>
    public PhraseComponentKind PhraseComponent
    {
        get => _phraseComponent;
        set
        {
            if (_phraseComponent != value)
            {
                _phraseComponent = value;
                OnPropertyChanged(nameof(PhraseComponent));
                OnPropertyChanged(nameof(Label));
                OnPropertyChanged(nameof(Letter));
            }
        }
    }

    /// <summary>
    /// The texture state (information density) for this phrase component. Null
    /// means "inherit from the nearest ancestor that carries an explicit texture";
    /// a non-null value is an explicit override. Inheritance is resolved the same
    /// way as <see cref="Mode"/>: <see cref="PropagateTexture"/> pushes an explicit
    /// texture downward through the tree, stopping at nodes that already carry their
    /// own override. When nothing up the chain is set, generation falls back to
    /// <see cref="TextureState.SemiOrnate"/>.
    /// </summary>
    public TextureState? TextureState
    {
        get => _textureState;
        set
        {
            if (_textureState != value)
            {
                _textureState = value;
                OnPropertyChanged(nameof(TextureState));
            }
        }
    }

    /// <summary>
    /// Hint indicating which realization pathway to prefer for this component.
    /// </summary>
    public RealizationHint RealizationHint
    {
        get => _realizationHint;
        set
        {
            if (_realizationHint != value)
            {
                _realizationHint = value;
                OnPropertyChanged(nameof(RealizationHint));
            }
        }
    }

    /// <summary>
    /// The Modal mode for this node. Null means "inherit from parent context";
    /// values 1–9 represent an explicit mode assignment. Inheritance is resolved
    /// by <see cref="PropagateMode"/> which pushes a mode downward through the
    /// tree, stopping at nodes that already carry an explicit override.
    /// </summary>
    public int? Mode
    {
        get => _mode;
        set
        {
            if (_mode != value)
            {
                _mode = value;
                OnPropertyChanged(nameof(Mode));
            }
        }
    }

    /// <summary>
    /// Optional reference to a specific cento formula (e.g., "I.1", "T.3", "III.t.1").
    /// </summary>
    public string? CentoReference
    {
        get => _centoReference;
        set
        {
            if (_centoReference != value)
            {
                _centoReference = value;
                OnPropertyChanged(nameof(CentoReference));
            }
        }
    }

    /// <summary>
    /// Whether this node terminates with a Mora Voci (phrase-final lengthening) marker.
    /// </summary>
    public bool HasMoraVoci
    {
        get => _hasMoraVoci;
        set
        {
            if (_hasMoraVoci != value)
            {
                _hasMoraVoci = value;
                OnPropertyChanged(nameof(HasMoraVoci));
            }
        }
    }

    /// <summary>
    /// Realization weight toward α Stochastic. 0.0–1.0, sums with Beta and Gamma to 1.0.
    /// </summary>
    public double RealizationAlpha
    {
        get => _realizationAlpha;
        set
        {
            if (Math.Abs(_realizationAlpha - value) > 1e-9)
            {
                _realizationAlpha = value;
                OnPropertyChanged(nameof(RealizationAlpha));
            }
        }
    }

    /// <summary>
    /// Realization weight toward β Centonization. 0.0–1.0.
    /// </summary>
    public double RealizationBeta
    {
        get => _realizationBeta;
        set
        {
            if (Math.Abs(_realizationBeta - value) > 1e-9)
            {
                _realizationBeta = value;
                OnPropertyChanged(nameof(RealizationBeta));
            }
        }
    }

    /// <summary>
    /// Realization weight toward γ Corpus Fitting. 0.0–1.0.
    /// </summary>
    public double RealizationGamma
    {
        get => _realizationGamma;
        set
        {
            if (Math.Abs(_realizationGamma - value) > 1e-9)
            {
                _realizationGamma = value;
                OnPropertyChanged(nameof(RealizationGamma));
            }
        }
    }

    /// <summary>
    /// The seed stored on this node when it was last regenerated as the explicit
    /// target of a regeneration ("a storeable state change" — ISS-033). When null,
    /// this node derives its effective seed from its parent's effective seed via
    /// <see cref="EffectiveSeedForChild"/>, keyed by this node's structural position
    /// (its index in the parent's child list). A locked node always carries a stored seed so its subtree
    /// reproduces identically while unlocked siblings re-roll under a fresh seed.
    /// </summary>
    public int? NodeSeed
    {
        get => _nodeSeed;
        set
        {
            if (_nodeSeed != value)
            {
                _nodeSeed = value;
                OnPropertyChanged(nameof(NodeSeed));
            }
        }
    }

    /// <summary>
    /// Lock against parental reprogramming (ISS-033). When true, this node and its
    /// entire subtree are immune to ancestor-initiated regeneration — only direct
    /// user action on this node changes it. The lock is a separate axis from
    /// content provenance: it lets the user freeze system-generated content they
    /// want to keep. Regeneration of an ancestor treats a locked node as a fixed
    /// point and builds around it (its surface span is preserved verbatim).
    /// </summary>
    public bool IsLocked
    {
        get => _isLocked;
        set
        {
            if (_isLocked != value)
            {
                _isLocked = value;
                OnPropertyChanged(nameof(IsLocked));
            }
        }
    }

    /// <summary>
    /// Marks this node as a deliberate HOLE: a slot the user emptied (deleted a
    /// sub-unit phrase/word) that must keep its place in time and SOUND as a rest
    /// of its own <see cref="Duration"/> until it is refilled. A hole has no
    /// children and is NOT auto-completed by ordinary tree completion
    /// (<c>FinishTree</c> skips it, like an incomplete user-defined node) — only an
    /// explicit "Generate Missing" (which clears the flag first) or hand-editing the
    /// node fills it. Distinct from an ordinary empty/unbuilt node, which IS free to
    /// auto-complete. Chant-unit deletes collapse the timeline as before and never
    /// set this; it is a sub-unit (phrase/word) concept only.
    /// </summary>
    public bool IsHole
    {
        get => _isHole;
        set
        {
            if (_isHole != value)
            {
                _isHole = value;
                OnPropertyChanged(nameof(IsHole));
            }
        }
    }

    /// <summary>
    /// The effective generation seed for one of this node's children: the child's
    /// stored <see cref="NodeSeed"/> if it has one (i.e. it was individually
    /// regenerated), otherwise a value derived from <paramref name="myEffectiveSeed"/>
    /// (this node's own effective seed) and the child's STRUCTURAL POSITION — its index
    /// in <see cref="Children"/>. Keying on position (not the child's random
    /// <see cref="Id"/>) is what makes two independently built suites with the same root
    /// seed + settings reproduce identically, while still leaving each sibling's seed
    /// undisturbed when another sibling is regenerated in place.
    /// </summary>
    public int EffectiveSeedForChild(int myEffectiveSeed, ChantTimelineNode child)
        => child.NodeSeed ?? ChantSeedDerivation.DeriveChildSeed(myEffectiveSeed, Children.IndexOf(child));

    /// <summary>
    /// Display label for this node. Subclasses provide type-specific labels.
    /// </summary>
    public virtual string Label => PhraseComponent.GetDisplayName();

    /// <summary>
    /// Single-letter or short abbreviation for compact display.
    /// Subclasses provide type-specific abbreviations.
    /// </summary>
    public virtual string Letter => PhraseComponent.GetAbbreviation();

    /// <summary>
    /// Returns true if this node represents a terminal phrase.
    /// Terminal phrases (Cadential, Transitional, Alleluia) provide modal closure.
    /// </summary>
    public bool IsTerminal => PhraseComponent.GetCategory() == Zylafaun.Views.Controls.StructuralTimeline.PhraseCategory.Terminal;

    /// <summary>
    /// Returns true if this node is a Cauda (special terminal marker).
    /// Cauda has unique constraints: always last, only one allowed, distinct modal profile.
    /// </summary>
    public virtual bool IsCauda => PhraseComponent == PhraseComponentKind.Cauda;

    /// <summary>
    /// Creates a new timeline node with the specified phrase component and duration.
    /// </summary>
    protected ChantTimelineNode(PhraseComponentKind phraseComponent, double duration = 1.0)
    {
        if (duration <= 0)
            throw new ArgumentOutOfRangeException(nameof(duration), "Duration must be positive.");

        _phraseComponent = phraseComponent;
        _duration = duration;
    }

    /// <summary>
    /// Returns true if this node represents a chant unit.
    /// Subclasses override as appropriate.
    /// </summary>
    public virtual bool IsChantUnit => false;

    /// <summary>
    /// Returns true if this node is the head of its list.
    /// </summary>
    public bool IsHead => Previous == null && List != null;

    /// <summary>
    /// Returns true if this node is the tail of its list.
    /// </summary>
    public bool IsTail => Next == null && List != null;

    /// <summary>
    /// Gets the zero-based index of this node in the list by counting from head.
    /// Returns -1 if not in a list.
    /// </summary>
    public int Index
    {
        get
        {
            if (List == null) return -1;

            int index = 0;
            var current = List.Head;
            while (current != null)
            {
                if (ReferenceEquals(current, this))
                    return index;
                current = current.Next;
                index++;
            }
            return -1;
        }
    }

    /// <summary>
    /// Propagates the given <see cref="RealizationHint"/> downward through all
    /// descendants. Stops propagating along a branch when a node already has a
    /// non-default (<see cref="RealizationHint.Any"/>) hint — that node and its
    /// subtree are left untouched, preserving explicit user overrides.
    /// </summary>
    public void PropagateRealizationHint(RealizationHint hint)
    {
        foreach (var child in Children)
        {
            PropagateRealizationHintRecursive(child, hint);
        }
    }

    private static void PropagateRealizationHintRecursive(ChantTimelineNode node, RealizationHint hint)
    {
        // Stop when node already has an explicit (non-default) override
        if (node.RealizationHint != RealizationHint.Any)
            return;

        node.RealizationHint = hint;

        foreach (var child in node.Children)
        {
            PropagateRealizationHintRecursive(child, hint);
        }
    }

    /// <summary>
    /// Propagates the given mode (1–9) downward through all descendants.
    /// Stops propagating along a branch when a node already has a non-null
    /// <see cref="Mode"/> — that node and its subtree are left untouched,
    /// preserving explicit user overrides.
    /// </summary>
    public void PropagateMode(int mode)
    {
        foreach (var child in Children)
        {
            PropagateModeRecursive(child, mode);
        }
    }

    private static void PropagateModeRecursive(ChantTimelineNode node, int mode)
    {
        // Stop when node already has an explicit (non-null) mode override
        if (node.Mode != null)
            return;

        node.Mode = mode;

        foreach (var child in node.Children)
        {
            PropagateModeRecursive(child, mode);
        }
    }

    /// <summary>
    /// Propagates the given <see cref="TextureState"/> downward through all
    /// descendants. Stops propagating along a branch when a node already has a
    /// non-null <see cref="TextureState"/> override — that node and its subtree are
    /// left untouched, preserving explicit user overrides. This is the texture
    /// analogue of <see cref="PropagateMode"/>: a texture set at the suite/unit/phrase
    /// level flows into every descendant that has not overridden it.
    /// </summary>
    public void PropagateTexture(TextureState texture)
    {
        foreach (var child in Children)
        {
            PropagateTextureRecursive(child, texture);
        }
    }

    private static void PropagateTextureRecursive(ChantTimelineNode node, TextureState texture)
    {
        // Stop when node already has an explicit (non-null) texture override
        if (node.TextureState != null)
            return;

        node.TextureState = texture;

        foreach (var child in node.Children)
        {
            PropagateTextureRecursive(child, texture);
        }
    }

    /// <summary>
    /// Sets this node's <see cref="Duration"/> to the sum of its children's durations.
    /// Used to back-propagate concrete durations from leaf nodes (words) upward
    /// through the hierarchy so that parent nodes (phrases, units) reflect the
    /// true proportional weight of their contents.
    /// No-op if the node has no children.
    /// </summary>
    public void SumChildrenDurations()
    {
        if (Children.Count == 0)
            return;

        double total = 0;
        foreach (var child in Children)
            total += child.Duration;

        if (total > 0)
            Duration = total;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged(string propertyName)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
