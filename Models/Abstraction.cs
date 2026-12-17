// -------------------------------------------------------------------------------------------------
// Abstraction Base Class for the Hierarchical Musical Composition System (Zy)
// Version:1.0
// Language: C#10+
// Project intent: Provide a robust, ontology‑agnostic base for "abstractions as knowledge sources"
// that interact via a blackboard, participate in a goal‑stack execution model, publish resources,
// and support localized overrides and internal backtracking without violating surface integrity.
// -------------------------------------------------------------------------------------------------
// Key properties satisfied (mapped to spec):
// • Bottom‑up with controlled overrides: Abstraction enforces dependency validation and publishes
// resources upward only. Localized overrides are recorded with span bounds and provenance.
// • Temporal completeness & sectioning: Each Abstraction declares temporal sections (Spans) and
// publishes only coherent spans; parent readiness depends on immediate child completion.
// • Ontology‑agnostic: Resource types are open (string/Enum extensible), semantics live in concrete
// subclasses. Blackboard is type‑agnostic and indexes availability/constraints only.
// • Lateral/multi‑tree: TreeId + Dimension model supports independent trees and unidirectional
// resource provision across trees at surface only.
// • Surface rule: Overrides originate from user/surface; Abstraction records/obeys them but does
// not mutate surface artifacts. Backtracking is internal, transactional, and non‑persisting.
// • Provenance: Every published span/resource carries provenance (origin, lineage, timestamps).
// -------------------------------------------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using Zylafaun.Models.Symbols;

namespace Zylafaun.Models
{
    #region Core Contracts (Blackboard/Goals/Resources)

    /// <summary>
    /// Immutable [start,end) half‑open temporal span in chronons.
    /// Chronons are the metric position grid for composition mode (see ChrononTime.cs).
    /// Not to be confused with MIDI ticks (performance mode) - chronons represent exact metric divisions.
    /// 1 whole note = ChrononTime.CHRONONS_PER_WHOLE_NOTE chronons (123,361,433,395,200 since 2026-11-06), allowing exact representation of all standard rhythms and tuplets to 23.
    /// </summary>
    public readonly record struct Span(ulong Start, ulong End)
    {
        public bool IsEmpty => End <= Start;
        public bool Overlaps(Span other) => !(other.End <= Start || End <= other.Start);
        public Span Intersect(Span other) => new(Math.Max(Start, other.Start), Math.Min(End, other.End));
        public override string ToString() => $"[{Start},{End})";
    }

    /// <summary>
    /// Provenance for any datum or resource flowing through the system.
    /// </summary>
    public sealed record Provenance(
    string SourceAbstractionId,
    OriginKind Origin,
    DateTimeOffset Timestamp,
    string? InitiatingUser = null,
    string? Lineage = null)
    {
        public static Provenance Generated(string id) => new(id, OriginKind.Generated, DateTimeOffset.UtcNow);
        public static Provenance UserEdit(string id, string user) => new(id, OriginKind.UserAssigned, DateTimeOffset.UtcNow, user);
        public Provenance WithLineage(string lineage) => this with { Lineage = lineage };
    }

    public enum OriginKind { Generated, UserAssigned, BacktrackInternal }

    /// <summary>
    /// Resource descriptor (type‑agnostic engine; semantics live in concrete types and consumers).
    /// </summary>
    public interface IResource
    {
        string Type { get; } // e.g., "RhythmPattern", "PitchSet", "VoiceLeadingConstraints" …
        Span Time { get; }
        Provenance Provenance { get; }
        object Payload { get; } // opaque, concrete abstractions agree on shape
    }

    public sealed record Resource(string Type, Span Time, Provenance Provenance, object Payload) : IResource;

    /// <summary>
    /// Blackboard is an index of states, constraints, and resource metadata. It does not own payloads.
    /// 
    /// FUTURE EXTENSION: Bidirectional flow (surface → deep structure analysis) will add
    /// observation publication for pattern extraction. See: md files\BIDIRECTIONAL_FLOW_ARCHITECTURE.md
    /// 
    /// Planned additions (not yet implemented):
    /// - void PublishObservation(Observation observation);
    /// - IEnumerable<Observation> QueryObservations(Span within, string? category = null);
    /// 
    /// These will enable reverse flow (user-created surface events → extracted abstractions → reuse)
    /// alongside current forward flow (abstractions → generated surface events).
    /// </summary>
    public interface IBlackboard
    {
        // Publication and discovery (current: abstractions → surface)
        void PublishResource(IResource resource);
        IEnumerable<IResource> QueryResources(string type, Span within, string? treeId = null);

        // Completion/constraint markers
        void MarkCompleted(string abstractionId, Span span, string? notation = null);
        bool IsCompleted(string abstractionId, Span span);

        void PublishConstraint(Constraint constraint);
        IEnumerable<Constraint> QueryConstraints(Span within);

        // Symbol metadata (abstraction → blackboard)
        void UpdateSymbolSet(string abstractionId, SymbolSetSnapshot snapshot);
        SymbolSetSnapshot GetSymbolSet(string abstractionId);

        /// <summary>The attributes in force over the current pass (D534); empty before the first.</summary>
        Attributes.SharedAttributeStore AttributeStore { get; }

        /// <summary>Begins a pass: <paramref name="store"/> takes the place of the last pass's attributes.</summary>
        void BeginAttributePass(Attributes.SharedAttributeStore store);

        // Goal stack interaction (abstracted behind the board to keep base class light)
        void EnqueueGoal(Goal goal);

        // FUTURE: Pattern extraction (surface → abstractions)
        // void PublishObservation(Observation observation);
        // IEnumerable<Observation> QueryObservations(Span within, string? category = null);
    }

    /// <summary>
    /// Dedicated goal queue contract to decouple scheduling from the blackboard.
    /// </summary>
    public interface IGoalQueue
    {
        void EnqueueGoal(Goal goal);
        bool TryDequeueGoal([MaybeNullWhen(false)] out Goal goal);
    }

    public sealed record Constraint(string Name, Span Time, object? Payload, Provenance Provenance);

    /// <summary>
    /// Completion marker with optional notation for debugging/tracking.
    /// Notation examples: "Generated by DeepStructureGenerator", "User completed manually", etc.
    /// </summary>
    public sealed record CompletionMarker(
     string AbstractionId,
     Span Span,
     DateTimeOffset Timestamp,
     string? Notation = null);

    // Legacy type for WPF binding (retained for compatibility)
    public sealed record CompletionEntry(string Id, Span Span, string? Notation = null);

    /// <summary>
    /// Priority‑ordered unit of work placed by control strategy or by user intervention.
    /// 
    /// Primary goals (top-level construction tasks initiated by user/CompositionRoot) 
    /// reference their associated sheaf via SheafId. This creates a bidirectional link:
    /// - Each sheaf in the deep structure tree may have an associated primary goal
    /// - Subgoals (internal construction steps) may have SheafId = null
    /// 
    /// Goal stack stores system state - the stack IS the state of active construction tasks.
    /// Bottom-up construction: children complete before parents complete.
    /// </summary>
    public sealed record Goal(
    string TargetAbstractionId,
    string Action, // e.g., "ConstructSection", "IntegrateFixedPoints"
    Span DomainSpan,
    GoalPriority Priority,
    ImmutableDictionary<string, object?> Args,
    // --- Extended scheduling/provenance fields (optional) ---
    string? Id = null,
    string? TreeId = null,
    string? Dimension = null,
    DateTimeOffset? CreatedAt = null,
    DateTimeOffset? NotBefore = null,
    DateTimeOffset? Deadline = null,
    string? CorrelationId = null,
    string? ParentGoalId = null,
    string? IdempotencyKey = null,
    int MaxAttempts = 1,
    int Attempt = 0,
    // --- Sheaf linkage (primary goals only) ---
    string? SheafId = null); // Links primary goal to its associated sheaf in deep structure tree

    public enum GoalPriority { Low, Normal, High, Critical }


    /// <summary>
    /// Audit trail entry capturing goal stack state changes.
    /// This is incidental recording of stack operations (Push/Pop/Defer/Fail) for replay and debugging.
    /// The goal stack itself IS the state - this audit trail just records changes over time.
    /// </summary>
    public sealed record GoalStackEntry(
    string EventType, // "Push", "Pop", "Defer", "Fail"
    Goal Goal,
    DateTimeOffset Timestamp,
    string? Reason = null); // Optional explanation (e.g., "Dependencies not met", "Completed successfully")

    /// <summary>
    /// Override records (surface/user edits) applied to an Abstraction's immediate deep structures.
    /// </summary>
    public sealed record OverrideRecord(
    Span Time,
    string Reason, // e.g., "UserMoveNote", "TransposePassage", "ChangeMeter"
    Provenance Provenance);

    /// <summary>
    /// Result of a construction attempt.
    /// </summary>
    public readonly struct BuildResult
    {
        public bool Success { get; }
        public bool Deferred { get; }
        public string? Message { get; }
        public IReadOnlyList<IResource> Published { get; }

        private BuildResult(bool success, bool deferred, string? message, IReadOnlyList<IResource> published)
        {
            Success = success; Deferred = deferred; Message = message; Published = published;
        }
        public static BuildResult Ok(params IResource[] published) => new(true, false, null, published);
        public static BuildResult Defer(string? message = null) => new(false, true, message, Array.Empty<IResource>());
        public static BuildResult Fail(string message) => new(false, false, message, Array.Empty<IResource>());
    }

    #endregion

    #region Knowledge Source Contract

    public interface IKnowledgeSource
    {
        string Id { get; }
        string Dimension { get; } // e.g., "rhythm", "harmony", "motivic", "texture"
        string TreeId { get; } // lateral tree identity per dimension

        /// <summary>Activation predicate: inspect blackboard to decide readiness for a time span.</summary>
        bool CanActivate(IBlackboard board, Span span);

        /// <summary>Hard dependency validation against blackboard state/resources.</summary>
        bool ValidateDependencies(IBlackboard board, Span span, [NotNullWhen(false)] out string? reason);

        /// <summary>
        /// Attempt to construct coherent content for the span. Must be binary success/failure or defer.
        /// On success, publish resources and mark completion via blackboard.
        /// </summary>
        BuildResult Construct(IBlackboard board, Span span, CancellationToken ct = default);

        /// <summary>Return current override regions (user/surface fixed spans) respecting immutability.</summary>
        IReadOnlyList<OverrideRecord> GetOverrides();

        /// <summary>Record a surface/user override localized to this abstraction's immediate deep structures.</summary>
        void ApplyOverride(OverrideRecord @override);

        /// <summary>Backtracking transactional guard: internal, non‑surface state adjustment.</summary>
        BacktrackScope BeginBacktrack(string reason);
    }

    /// <summary>
    /// Disposable scope indicating an internal backtracking attempt. While active, any temporary
    /// state changes are tagged as OriginKind.BacktrackInternal and must not affect overrides or
    /// surface artifacts. On dispose, the temporary state is either committed (if caller decides
    /// to treat as success) or discarded.
    /// </summary>
    public struct BacktrackScope : IDisposable
    {
        private readonly Action<bool> _end;
        private readonly string _reason;
        private bool _commit;
        internal BacktrackScope(Action<bool> end, string reason) { _end = end; _reason = reason; _commit = false; }
        public void Commit() => _commit = true;
        public void Dispose() => _end(_commit);
        public override string ToString() => $"BacktrackScope({_reason})";
    }

    #endregion

    #region Abstraction Base Class

    /// <summary>
    /// Base class implementing the common policy for abstractions as knowledge sources.
    /// Concrete subclasses supply musical logic and resource semantics.
    /// </summary>
    public abstract class Abstraction : IKnowledgeSource, IDisposable
    {
        private readonly List<OverrideRecord> _overrides = new();
        private readonly List<object> _ephemeralState = new(); // discarded unless backtrack committed
        private readonly SymbolSet _symbols = new();

        // Core identity and construction
        protected Abstraction(string id, string dimension, string treeId)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Dimension = dimension ?? throw new ArgumentNullException(nameof(dimension));
            TreeId = treeId ?? throw new ArgumentNullException(nameof(treeId));

            // UI collection initialization
            _childrenObservable = new ObservableCollection<Abstraction>();
            ChildrenObservable = new ReadOnlyObservableCollection<Abstraction>(_childrenObservable);
        }

        public string Id { get; }
        public string Dimension { get; }
        public string TreeId { get; }

        /// <summary>
        /// High-speed symbol inventory attached to this abstraction for blackboard reasoning.
        /// </summary>
        public SymbolSet Symbols => _symbols;

        // --- Ownership / hierarchy support ---
        private readonly List<Abstraction> _children = new();
        private readonly object _childrenLock = new();
        // UI observable backing collection (kept in sync with _children)
        private readonly ObservableCollection<Abstraction> _childrenObservable;
        /// <summary>
        /// WPF-friendly observable collection for UI binding. Always kept in sync with AddChild/RemoveChild.
        /// Updates are marshaled to the application's Dispatcher when available.
        /// </summary>
        public ReadOnlyObservableCollection<Abstraction> ChildrenObservable { get; }
        /// <summary>
        /// Immediate children owned by this abstraction. Parent is responsible for disposing/persisting children.
        /// </summary>
        public IReadOnlyList<Abstraction> Children => _children.ToImmutableArray();

        /// <summary>
        /// Parent abstraction if this node is attached to a parent; null otherwise.
        /// </summary>
        public Abstraction? Parent { get; private set; }

        /// <summary>
        /// Add a child. Enforces acyclic ownership (throws on cycle) and sets the child's Parent.
        /// </summary>
        public void AddChild(Abstraction child)
        {
            if (child == null) throw new ArgumentNullException(nameof(child));
            if (ReferenceEquals(child, this)) throw new InvalidOperationException("Cannot add self as child.");
            lock (_childrenLock)
            {
                if (IsAncestor(child)) throw new InvalidOperationException("Adding child would create a cycle.");
                if (child.Parent != null) throw new InvalidOperationException("Child already has a parent.");
                _children.Add(child);
                child.Parent = this;
                // update persisted id list
                if (!_persistedChildIds.Contains(child.Id)) _persistedChildIds.Add(child.Id);
            }
            // update observable collection outside lock (marshal if needed)
            AddToObservable(child);
        }

        /// <summary>
        /// Remove a child. Returns true if removed.
        /// </summary>
        public bool RemoveChild(Abstraction child)
        {
            if (child == null) return false;
            var removed = false;
            lock (_childrenLock)
            {
                removed = _children.Remove(child);
                if (removed) child.Parent = null;
                if (removed) _persistedChildIds.Remove(child.Id);
            }
            if (removed) RemoveFromObservable(child);
            return removed;
        }

        private bool IsAncestor(Abstraction node)
        {
            // Return true if 'this' appears in the ancestry of 'node' (which would create a cycle).
            var cur = this;
            var p = node;
            while (p != null)
            {
                if (ReferenceEquals(p, cur)) return true;
                p = p.Parent;
            }
            return false;
        }

        /// <summary>
        /// Dispose pattern: parent disposes children when disposed.
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!disposing) return;
            // Dispose children under lock to avoid races.
            Abstraction[] kids;
            lock (_childrenLock)
            {
                kids = _children.ToArray();
                _children.Clear();
                _persistedChildIds.Clear();
            }
            foreach (var c in kids)
            {
                try { c.Dispose(); } catch { /* swallow to avoid partial cleanup failures */ }
            }
            // Also clear observable on UI thread
            try { Application.Current?.Dispatcher?.Invoke(() => _childrenObservable.Clear()); } catch { }
        }

        // ---------------- Activation & Validation ----------------
        public abstract bool CanActivate(IBlackboard board, Span span);
        public abstract bool ValidateDependencies(IBlackboard board, Span span, [NotNullWhen(false)] out string? reason);

        // ---------------- Construction Template Method ----------------
        public BuildResult Construct(IBlackboard board, Span span, CancellationToken ct = default)
        {
            if (span.IsEmpty) return BuildResult.Fail("Empty span.");
            if (IsOverridden(span)) return BuildResult.Defer("Span overridden by user/surface edits.");

            // Parent must wait for immediate children to be completed before attempting construction.
            if (!AllImmediateChildrenCompleted(board, span))
                return BuildResult.Defer("Waiting for immediate children to complete.");

            if (!ValidateDependencies(board, span, out var reason))
                return BuildResult.Defer($"Dependencies not satisfied: {reason}");

            // Create goal object for auditing and goal stack visibility (direct execution, not scheduled)
            var goal = new Goal(
             TargetAbstractionId: Id,
             Action: "Construct",
             DomainSpan: span,
             Priority: GoalPriority.Normal,
             Args: ImmutableDictionary<string, object?>.Empty,
             TreeId: TreeId,
             Dimension: Dimension);

            // Fire "Push" event BEFORE execution to show goal being added to stack
            if (board is InMemoryBlackboard pushBoard)
            {
                pushBoard.FireGoalEnqueued(goal);
            }

            // Let concrete class attempt build. Must obey immutability of overridden regions.
            var result = BuildInternal(board, span, ct);

            if (result.Success)
            {
                foreach (var res in result.Published)
                {
                    // Enforce upward‑only flow; resource is expected to carry provenance already.
                    board.PublishResource(res);
                }
                // Mark completion with automatic notation showing which abstraction completed
                board.MarkCompleted(Id, span, $"Completed by {Id} ({Dimension})");
                    PublishSymbols(board);

                // Fire lifecycle event for auditing
                if (board is InMemoryBlackboard completeBoard)
                {
                    completeBoard.FireGoalLifecycleEvent("Completed", goal, null);
                }
            }
            else if (result.Deferred)
            {
                // Fire deferred event for auditing
                if (board is InMemoryBlackboard deferBoard)
                {
                    deferBoard.FireGoalLifecycleEvent("Deferred", goal, result.Message);
                }
            }
            else // Failed
            {
                // Fire failed event for auditing
                if (board is InMemoryBlackboard failBoard)
                {
                    failBoard.FireGoalLifecycleEvent("Failed", goal, result.Message);
                }
            }

            return result;
        }

        /// <summary>
        /// Concrete construction hook. Implement binary success/failure/deferral. Never mutate surface
        /// or overridden spans. Use Publish helper to stage resources.
        /// </summary>
        protected abstract BuildResult BuildInternal(IBlackboard board, Span span, CancellationToken ct);

        /// <summary>
        /// Return true if all immediate children have marked completion for the given span on the board.
        /// Parent uses this to enforce bottom-up construction ordering.
        /// </summary>
        public bool AllImmediateChildrenCompleted(IBlackboard board, Span span)
        {
            if (board == null) throw new ArgumentNullException(nameof(board));
            Abstraction[] kids;
            lock (_childrenLock)
            {
                kids = _children.ToArray();
            }
            foreach (var c in kids)
            {
                if (!board.IsCompleted(c.Id, span)) return false;
            }
            return true;
        }

        // ---------------- Overrides (Surface/User) ----------------
        public IReadOnlyList<OverrideRecord> GetOverrides() => _overrides.ToImmutableArray();

        public void ApplyOverride(OverrideRecord @override)
        {
            if (@override.Time.IsEmpty) return;
            _overrides.Add(@override);
            // Overrides block auto‑regeneration within the affected span until cleared.
        }

        protected bool IsOverridden(Span span) => _overrides.Any(o => o.Time.Overlaps(span));

        /// <summary>
        /// Clear overrides within the given span (e.g., user explicitly removes an override flag).
        /// </summary>
        public void ClearOverrides(Span span)
        {
            _overrides.RemoveAll(o => o.Time.Overlaps(span));
        }

        // ---------------- Backtracking Support ----------------
        public BacktrackScope BeginBacktrack(string reason)
        {
            // Start a transactional region; ephemeral state recorded but not committed unless requested.
            return new BacktrackScope(EndBacktrack, reason);
        }

        private void EndBacktrack(bool commit)
        {
            if (!commit)
            {
                // Discard ephemeral state.
                _ephemeralState.Clear();
            }
            else
            {
                // Promote ephemeral state to durable internal state (concrete class decides shape).
                OnCommitBacktrack();
                _ephemeralState.Clear();
            }
        }

        /// <summary>
        /// Record ephemeral internal state; will be cleared unless backtrack commits.
        /// </summary>
        protected void TrackEphemeral(object state) => _ephemeralState.Add(state);

        /// <summary>
        /// Concrete classes may atomically fold ephemeral changes into durable state on commit.
        /// </summary>
        protected virtual void OnCommitBacktrack() { }

        /// <summary>
        /// Upsert a symbol entry attached to this abstraction.
        /// </summary>
        protected bool SetSymbol(ZySymbol symbol, object? value, SymbolValueType valueType = SymbolValueType.None, SymbolSource source = SymbolSource.Generator)
            => _symbols.Upsert(symbol, value, valueType, source);

        /// <summary>
        /// Remove a symbol entry from this abstraction.
        /// </summary>
        protected bool RemoveSymbol(ZySymbol symbol) => _symbols.Remove(symbol);

        /// <summary>
        /// Clear all symbols attached to this abstraction.
        /// </summary>
        protected void ClearSymbols() => _symbols.Clear();

        /// <summary>
        /// Publish the current symbol snapshot to the blackboard.
        /// </summary>
        protected void PublishSymbols(IBlackboard board)
        {
            if (board == null) throw new ArgumentNullException(nameof(board));
            board.UpdateSymbolSet(Id, _symbols.Snapshot());
        }

        // ---------------- Utilities ----------------
        protected static Resource ResourceOf(
        string type,
        Span time,
        object payload,
        Provenance? provenance = null)
        => new(type, time, provenance ?? Provenance.Generated("unknown"), payload);

        private static string ComputeIdempotencyKey(string targetId, string action, Span domainSpan, string? treeId, string? dimension, ImmutableDictionary<string, object?> args)
        {
            var sb = new StringBuilder();
            sb.Append(targetId).Append('|').Append(action).Append('|')
                .Append(domainSpan.Start).Append(':').Append(domainSpan.End).Append('|')
                .Append(treeId ?? string.Empty).Append('|')
                .Append(dimension ?? string.Empty).Append('|');
            foreach (var kv in args.OrderBy(k => k.Key, StringComparer.Ordinal))
            {
                sb.Append(kv.Key).Append('=').Append(kv.Value?.ToString() ?? "<null>").Append(';');
            }
            using var sha = SHA256.Create();
            var bytes = Encoding.UTF8.GetBytes(sb.ToString());
            var hash = sha.ComputeHash(bytes);
            return Convert.ToHexString(hash).ToLowerInvariant();
        }

        protected void EnqueueSubgoal(IBlackboard board, string action, Span domainSpan, GoalPriority prio, params (string Key, object? Val)[] args)
        {
            var dict = args.ToImmutableDictionary(kv => kv.Key, kv => kv.Val);
            var key = ComputeIdempotencyKey(Id, action, domainSpan, TreeId, Dimension, dict);
            board.EnqueueGoal(new Goal(
            Id,
            action,
            domainSpan,
            prio,
            dict,
            Id: Guid.NewGuid().ToString("n"),
            TreeId: TreeId,
            Dimension: Dimension,
            CreatedAt: DateTimeOffset.UtcNow,
            IdempotencyKey: key));
        }

        #region Lateral Branching and Partition Weaving (non-breaking helpers)

        /// <summary>
        /// Payload for a lateral branching plan published on the blackboard as a Resource with Type="BranchPlan".
        /// Cuts are absolute tick positions within the parent span (exclusive of Start/End is allowed).
        /// </summary>
        public sealed record BranchPlanPayload(
        string BranchId,
        ulong[] Cuts,
        ImmutableDictionary<string, object?>? Attributes = null);

        /// <summary>
        /// Create a blackboard Resource that carries a branch plan for later weaving.
        /// This uses the existing IBlackboard.PublishResource surface without changing interfaces.
        /// </summary>
        protected static Resource MakeBranchPlanResource(string branchId, Span parent, IEnumerable<ulong> cuts,
        ImmutableDictionary<string, object?>? attributes = null,
        Provenance? provenance = null)
        {
            var arr = cuts?.ToArray() ?? Array.Empty<ulong>();
            var payload = new BranchPlanPayload(branchId, arr, attributes);
            return ResourceOf("BranchPlan", parent, payload, provenance ?? Provenance.Generated(branchId));
        }

        /// <summary>
        /// Query BranchPlan resources in the given span.
        /// </summary>
        protected static IReadOnlyList<(string BranchId, Span Parent, ulong[] Cuts, ImmutableDictionary<string, object?>? Attributes)>
        GetBranchPlans(IBlackboard board, Span within)
        {
            var list = new List<(string, Span, ulong[], ImmutableDictionary<string, object?>?)>();
            foreach (var res in board.QueryResources("BranchPlan", within))
            {
                if (res.Payload is BranchPlanPayload bp)
                {
                    list.Add((bp.BranchId, res.Time, bp.Cuts, bp.Attributes));
                }
            }
            return list;
        }

        /// <summary>
        /// Result of weaving multiple branch partitions into a least-common refined sequence of slices.
        /// SegmentIndexByBranch maps a BranchId to an array the same length as Slices; each value is the
        /// index of the branch's segment that covers that slice (0-based), or -1 if the branch does not contribute.
        /// </summary>
        public sealed record WeaveResult(
        IReadOnlyList<Span> Slices,
        IReadOnlyDictionary<string, int[]> SegmentIndexByBranch);

        /// <summary>
        /// Deterministically weave multiple sets of cut points into a refined partition that fully covers the parent span.
        /// - Ensures parent.Start and parent.End are included
        /// - Deduplicates and sorts cuts
        /// - Produces slices [p[i], p[i+1])
        /// - Computes per-branch segment index mapping for downstream selection/merging
        /// </summary>
        public static WeaveResult WeavePartitions(Span parent, IEnumerable<(string BranchId, IEnumerable<ulong> Cuts)> branches)
        {
            if (parent.IsEmpty) return new WeaveResult(Array.Empty<Span>(), new Dictionary<string, int[]>());

            //1) Collect union of cut points including parent bounds
            var points = new SortedSet<ulong> { parent.Start, parent.End };
            var branchCuts = new Dictionary<string, ulong[]>(StringComparer.Ordinal);
            foreach (var (id, cuts) in branches)
            {
                var arr = cuts?.Where(c => c > parent.Start && c < parent.End).Distinct().ToArray() ?? Array.Empty<ulong>();
                branchCuts[id] = arr.OrderBy(x => x).ToArray();
                foreach (var c in arr) points.Add(c);
            }

            //2) Build slices from consecutive points
            var pts = points.ToArray();
            var slices = new List<Span>(Math.Max(0, pts.Length - 1));
            for (int i = 0; i < pts.Length - 1; i++)
            {
                var a = pts[i];
                var b = pts[i + 1];
                if (b > a) slices.Add(new Span(a, b));
            }

            //3) For each branch, compute segment index per slice
            var map = new Dictionary<string, int[]>(StringComparer.Ordinal);
            foreach (var kvp in branchCuts)
            {
                var id = kvp.Key;
                var cutsArr = kvp.Value;
                // A branch's own partition points are [parent.Start] + cuts + [parent.End]
                var ownPts = new ulong[cutsArr.Length + 2];
                ownPts[0] = parent.Start;
                Array.Copy(cutsArr, 0, ownPts, 1, cutsArr.Length);
                ownPts[^1] = parent.End;
                // Segment index is the largest index j such that ownPts[j] <= slice.Start
                var segIdx = new int[slices.Count];
                int j = 0;
                for (int i = 0; i < slices.Count; i++)
                {
                    var s = slices[i];
                    while (j + 1 < ownPts.Length && ownPts[j + 1] <= s.Start) j++;
                    segIdx[i] = j; // always within [0, ownPts.Length-2]
                }
                map[id] = segIdx;
            }

            return new WeaveResult(slices, map);
        }

        #endregion

        #region Persistence & UI helpers for Children

        // Persisted child ids (single source-of-truth for storage)
        private readonly List<string> _persistedChildIds = new();

        /// <summary>
        /// Return a snapshot of child ids intended for persistence.
        /// </summary>
        public IEnumerable<string> GetPersistedChildIds()
        {
            lock (_childrenLock) return _persistedChildIds.ToArray();
        }

        /// <summary>
        /// Set persisted child ids (does not resolve objects). Useful during load-before-resolve step.
        /// </summary>
        public void SetPersistedChildIds(IEnumerable<string> ids)
        {
            if (ids == null) throw new ArgumentNullException(nameof(ids));
            lock (_childrenLock)
            {
                _persistedChildIds.Clear();
                foreach (var id in ids) if (!string.IsNullOrEmpty(id) && !_persistedChildIds.Contains(id)) _persistedChildIds.Add(id);
            }
        }

        /// <summary>
        /// Resolve persisted child ids using the provided resolver and attach resolved abstractions as children.
        /// Resolver must return null for missing entries; missing ids are ignored but left in persisted list for diagnostics.
        /// </summary>
        public void PopulateChildrenFromResolver(Func<string, Abstraction?> resolver)
        {
            if (resolver == null) throw new ArgumentNullException(nameof(resolver));
            string[] ids;
            lock (_childrenLock) ids = _persistedChildIds.ToArray();
            foreach (var id in ids)
            {
                var child = resolver(id);
                if (child == null) continue; // unresolved
                                             // AddChild will update persisted list/observable and set Parent
                if (child.Parent == null) AddChild(child);
            }
        }

        private void AddToObservable(Abstraction child)
        {
            try
            {
                var app = Application.Current;
                if (app?.Dispatcher != null && !app.Dispatcher.CheckAccess())
                {
                    app.Dispatcher.BeginInvoke(new Action(() => { try { _childrenObservable.Add(child); } catch { } }));
                }
                else
                {
                    _childrenObservable.Add(child);
                }
            }
            catch { /* best-effort UI update */ }
        }

        private void RemoveFromObservable(Abstraction child)
        {
            try
            {
                var app = Application.Current;
                if (app?.Dispatcher != null && !app.Dispatcher.CheckAccess())
                {
                    app.Dispatcher.BeginInvoke(new Action(() => { try { _childrenObservable.Remove(child); } catch { } }));
                }
                else
                {
                    _childrenObservable.Remove(child);
                }
            }
            catch { /* best-effort UI update */ }
        }

        #endregion
    }

    #endregion

    #region Minimal In‑Memory Blackboard (reference impl for tests)

    /// <summary>
    /// A minimal, single‑process in‑memory blackboard to support unit testing and prototypes.
    /// Production systems are expected to provide a concurrent/async implementation.
    /// 
    /// Goal Stack Architecture:
    /// - _goalStack: The stack IS the system state (active construction tasks)
    /// - _auditTrail: Incidental recording of stack changes for replay/debugging
    /// - Bottom-up construction: children complete before parents
    /// </summary>
    public sealed class InMemoryBlackboard : IBlackboard, IGoalQueue
    {
        private readonly Dictionary<string, List<IResource>> _resourcesByType = new(StringComparer.Ordinal);
        private readonly List<Constraint> _constraints = new();
        private readonly List<CompletionMarker> _completed = new();
        private readonly Stack<Goal> _goalStack = new(); // STATE: active construction tasks
        private readonly List<GoalStackEntry> _auditTrail = new(); // RECORDING: stack changes over time
        private readonly HashSet<string> _pendingGoalKeys = new(StringComparer.Ordinal);
        private readonly Dictionary<string, Abstraction> _abstractionRegistry = new(StringComparer.Ordinal);
        private readonly Dictionary<string, Sheaf> _sheafRegistry = new(StringComparer.Ordinal); // Sheaf lookup by Id
        private readonly Dictionary<string, SymbolSetSnapshot> _symbolSets = new(StringComparer.Ordinal);
        private Composition? _composition; // Composition tree for sheaf placement
        private readonly object _sync = new();

        // Goal lifecycle events for auditing
        public event Action<Goal>? GoalEnqueued;
        public event Action<string, Goal, string?>? GoalLifecycleEvent; // (eventType, goal, reason)

        /// <summary>
        /// Set the composition for sheaf tree management.
        /// When primary goals are pushed, their associated sheaves will be added to this composition's tree.
        /// </summary>
        public void SetComposition(Composition composition)
        {
            _composition = composition;
        }

        /// <summary>
        /// Current composition instance bound to this blackboard (if any).
        /// </summary>
        public Composition? Composition => _composition;

        /// <inheritdoc/>
        public Attributes.SharedAttributeStore AttributeStore { get; private set; } = new();

        /// <inheritdoc/>
        public void BeginAttributePass(Attributes.SharedAttributeStore store)
            => AttributeStore = store ?? throw new ArgumentNullException(nameof(store));

        /// <summary>
        /// Register an abstraction so it can be invoked when its goals are processed.
        /// </summary>
        public void RegisterAbstraction(Abstraction abstraction)
        {
            if (abstraction == null) throw new ArgumentNullException(nameof(abstraction));
            lock (_sync)
            {
                _abstractionRegistry[abstraction.Id] = abstraction;
            }
        }

        /// <summary>
        /// Unregister an abstraction (cleanup).
        /// </summary>
        public void UnregisterAbstraction(string abstractionId)
        {
            lock (_sync)
            {
                _abstractionRegistry.Remove(abstractionId);
            }
        }

        /// <summary>
        /// Get registered abstraction by ID.
        /// </summary>
        public Abstraction? GetAbstraction(string abstractionId)
        {
            lock (_sync)
            {
                return _abstractionRegistry.TryGetValue(abstractionId, out var abs) ? abs : null;
            }
        }

        /// <summary>
        /// Register a sheaf so it can be linked when its construction goal is pushed.
        /// </summary>
        public void RegisterSheaf(Sheaf sheaf)
        {
            if (sheaf == null) throw new ArgumentNullException(nameof(sheaf));
            lock (_sync)
            {
                _sheafRegistry[sheaf.Id] = sheaf;
            }
        }

        /// <summary>
        /// Get registered sheaf by ID.
        /// </summary>
        public Sheaf? GetSheaf(string sheafId)
        {
            lock (_sync)
            {
                return _sheafRegistry.TryGetValue(sheafId, out var sheaf) ? sheaf : null;
            }
        }

        public void ClearAll()
        {
            lock (_sync)
            {
                _resourcesByType.Clear();
                _constraints.Clear();
                _completed.Clear();
                _pendingGoalKeys.Clear();
                _goalStack.Clear();
                _auditTrail.Clear();
                _symbolSets.Clear();
                AttributeStore = new();
            }
        }

        public void PublishResource(IResource resource)
        {
            lock (_sync)
            {
                if (!_resourcesByType.TryGetValue(resource.Type, out var list))
                {
                    list = new List<IResource>();
                    _resourcesByType[resource.Type] = list;
                }
                list.Add(resource);
            }
        }

        public IEnumerable<IResource> QueryResources(string type, Span within, string? treeId = null)
        {
            lock (_sync)
            {
                if (!_resourcesByType.TryGetValue(type, out var bucket)) return Array.Empty<IResource>();
                return bucket.Where(r => r.Time.Overlaps(within)).ToArray();
            }
        }

        public void MarkCompleted(string abstractionId, Span span, string? notation = null)
        {
            lock (_sync) _completed.Add(new CompletionMarker(abstractionId, span, DateTimeOffset.UtcNow, notation));
        }

        public bool IsCompleted(string abstractionId, Span span)
        {
            lock (_sync) return _completed.Any(c => c.AbstractionId == abstractionId && c.Span.Overlaps(span));
        }

        public void PublishConstraint(Constraint constraint)
        {
            lock (_sync) _constraints.Add(constraint);
        }

        public IEnumerable<Constraint> QueryConstraints(Span within)
        {
            lock (_sync) return _constraints.Where(c => c.Time.Overlaps(within)).ToArray();
        }

        public void UpdateSymbolSet(string abstractionId, SymbolSetSnapshot snapshot)
        {
            if (string.IsNullOrWhiteSpace(abstractionId))
                throw new ArgumentException("Abstraction id is required.", nameof(abstractionId));
            if (snapshot == null)
                throw new ArgumentNullException(nameof(snapshot));

            lock (_sync)
            {
                if (snapshot.Symbols.Count == 0)
                {
                    _symbolSets.Remove(abstractionId);
                }
                else
                {
                    _symbolSets[abstractionId] = snapshot;
                }
            }
        }

        public SymbolSetSnapshot GetSymbolSet(string abstractionId)
        {
            if (string.IsNullOrWhiteSpace(abstractionId))
                throw new ArgumentException("Abstraction id is required.", nameof(abstractionId));

            lock (_sync)
            {
                return _symbolSets.TryGetValue(abstractionId, out var snapshot)
                    ? snapshot
                    : SymbolSetSnapshot.Empty;
            }
        }

        // Snapshot helpers for inspector
        public IReadOnlyList<IResource> ResourcesSnapshot()
        {
            lock (_sync) return _resourcesByType.Values.SelectMany(v => v).ToArray();
        }
        public IReadOnlyList<Constraint> ConstraintsSnapshot()
        {
            lock (_sync) return _constraints.ToArray();
        }
        public IReadOnlyList<CompletionMarker> CompletionsSnapshot()
        {
            lock (_sync) return _completed.ToArray();
        }

        // Legacy snapshot for compatibility
        public IReadOnlyList<CompletionEntry> CompletionsLegacySnapshot()
        {
            lock (_sync)
            {
                return _completed.Select(c => new CompletionEntry(c.AbstractionId, c.Span, c.Notation)).ToArray();
            }
        }

        // Raw tuple snapshot (deprecated, use CompletionsSnapshot)
        public IReadOnlyList<(string Id, Span Span)> CompletionsRawSnapshot()
        {
            lock (_sync) return _completed.Select(c => (c.AbstractionId, c.Span)).ToArray();
        }
        public IReadOnlyList<Goal> PendingGoalsSnapshot()
        {
            lock (_sync)
            {
                return _goalStack.ToArray();
            }
        }

        private static string EnsureKey(Goal goal)
        {
            if (!string.IsNullOrEmpty(goal.IdempotencyKey)) return goal.IdempotencyKey!;
            // Compute a simple key if missing. Order args by key for determinism.
            var sb = new StringBuilder();
            sb.Append(goal.TargetAbstractionId).Append('|').Append(goal.Action).Append('|')
                .Append(goal.DomainSpan.Start).Append(':').Append(goal.DomainSpan.End).Append('|')
                .Append(goal.TreeId ?? string.Empty).Append('|')
                .Append(goal.Dimension ?? string.Empty).Append('|');
            foreach (var kv in goal.Args.OrderBy(k => k.Key, StringComparer.Ordinal))
            {
                sb.Append(kv.Key).Append('=').Append(kv.Value?.ToString() ?? "<null>").Append(';');
            }
            using var sha = SHA256.Create();
            var bytes = Encoding.UTF8.GetBytes(sb.ToString());
            var hash = sha.ComputeHash(bytes);
            return Convert.ToHexString(hash).ToLowerInvariant();
        }

        public void EnqueueGoal(Goal goal)
        {
            lock (_sync)
            {
                var key = EnsureKey(goal);
                if (_pendingGoalKeys.Contains(key)) return; // de-dupe
                _pendingGoalKeys.Add(key);
                _goalStack.Push(goal with { IdempotencyKey = key });

                // Record Push event to audit trail
                _auditTrail.Add(new GoalStackEntry("Push", goal, DateTimeOffset.UtcNow));

                // If this is a primary goal with a sheaf, add the sheaf to the composition tree
                if (!string.IsNullOrEmpty(goal.SheafId) && _composition != null)
                {
                    var sheaf = GetSheaf(goal.SheafId);
                    if (sheaf != null)
                    {
                        // Skip placing the root sheaf - it's already the composition's root
                        if (sheaf != _composition.RootSheaf)
                        {
                            try
                            {
                                // Place sheaf in composition tree (parent must be Sheaf type, not base DeepStructureNode)
                                // For root sheaf of composition, parent should be null
                                var parentSheaf = sheaf.Parent as Sheaf;
                                _composition.PlaceSheaf(sheaf, parentSheaf);
                            }
                            catch (Exception ex)
                            {
                                System.Diagnostics.Debug.WriteLine($"Failed to place sheaf '{sheaf.Name}' (ID: {sheaf.Id}): {ex.Message}");
                            }
                        }
                    }
                }

                GoalEnqueued?.Invoke(goal);
            }
        }

        public bool TryDequeueGoal([MaybeNullWhen(false)] out Goal goal)
        {
            lock (_sync)
            {
                if (_goalStack.TryPop(out var g))
                {
                    goal = g;
                    if (!string.IsNullOrEmpty(g.IdempotencyKey)) _pendingGoalKeys.Remove(g.IdempotencyKey!);

                    // Record Pop event to audit trail
                    _auditTrail.Add(new GoalStackEntry("Pop", g, DateTimeOffset.UtcNow, "Dequeued for execution"));

                    return true;
                }
                goal = default; return false;
            }
        }

        /// <summary>
        /// Fire goal lifecycle event for auditing. Public to allow abstractions to report events.
        /// Also records Defer/Fail events to audit trail.
        /// </summary>
        public void FireGoalLifecycleEvent(string eventType, Goal goal, string? reason)
        {
            // Record lifecycle events to audit trail for stack visualization
            lock (_sync)
            {
                if (eventType == "Deferred" || eventType == "Failed")
                {
                    _auditTrail.Add(new GoalStackEntry(eventType == "Deferred" ? "Defer" : "Fail", goal, DateTimeOffset.UtcNow, reason));
                }
            }
            GoalLifecycleEvent?.Invoke(eventType, goal, reason);
        }

        /// <summary>
        /// Fire goal enqueued event for auditing. Public to allow abstractions to report push events.
        /// </summary>
        public void FireGoalEnqueued(Goal goal)
        {
            GoalEnqueued?.Invoke(goal);
        }

        /// <summary>
        /// Get a snapshot of the audit trail (incidental recording of stack changes).
        /// Separate from the goal stack state itself.
        /// </summary>
        public IReadOnlyList<GoalStackEntry> AuditTrailSnapshot()
        {
            lock (_sync) return _auditTrail.ToArray();
        }
    }

    #endregion

    #region Example Concrete Abstraction (ExampleRhythmAbstraction)

    /// <summary>
    /// Example concrete abstraction implementing a simple rhythmic filler to demonstrate the base API.
    /// Semantics are trivial; replace with real musical logic.
    /// </summary>
    public sealed class ExampleRhythmAbstraction : Abstraction
    {
        public ExampleRhythmAbstraction(string id, string treeId) : base(id, dimension: "rhythm", treeId: treeId) { }

        public override bool CanActivate(IBlackboard board, Span span)
        {
            // Activate if not completed and not overridden.
            return !((board as InMemoryBlackboard)?.IsCompleted(Id, span) ?? false) && !GetOverrides().Any(o => o.Time.Overlaps(span));
        }

        public override bool ValidateDependencies(IBlackboard board, Span span, [NotNullWhen(false)] out string? reason)
        {
            // Require a meter constraint and an available tempo function over the span
            var hasMeter = board.QueryConstraints(span).Any(c => c.Name == "Meter");
            var hasTempoFunc = board.QueryResources("TempoFunction", span).Any();
            if (!hasMeter) { reason = "Missing Meter constraint"; return false; }
            if (!hasTempoFunc) { reason = "Missing TempoFunction"; return false; }
            reason = null; return true;
        }

        protected override BuildResult BuildInternal(IBlackboard board, Span span, CancellationToken ct)
        {
            // Trivial generation: publish a dummy rhythm pattern resource per beat.
            var prov = Provenance.Generated(Id);
            var payload = new { Pattern = "x..x..x.", Resolution = 8 };
            var res = ResourceOf("RhythmPattern", span, payload, prov);
            return BuildResult.Ok(res);
        }
    }

    #endregion
}
