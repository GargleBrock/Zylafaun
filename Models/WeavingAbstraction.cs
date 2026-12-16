using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using System.Diagnostics.CodeAnalysis;

namespace Zylafaun.Models
{
    public sealed class WeavingAbstraction : Abstraction
    {
        // Minimal payload to avoid dependency on removed types.
        // Parent is a metric Span and BranchKeys determine which BranchPlan resources to weave.
        private sealed record WeaveRequestPayload(Span Parent, ImmutableArray<string> BranchKeys);

        // Minimal aligned result payload published as an "AlignedSlices" resource.
        private sealed record AlignedSlicesPayload(
            Span Parent,
            ImmutableArray<string> BranchKeys,
            IReadOnlyList<Span> Slices,
            IReadOnlyDictionary<string, int[]> SegmentIndexByBranch);

        public WeavingAbstraction(string id, string treeId) : base(id, dimension: "control", treeId: treeId) { }

        public override bool CanActivate(IBlackboard board, Span span)
        {
            return !board.IsCompleted(Id, span) || board.QueryResources("WeaveRequest", span).Any();
        }

        public override bool ValidateDependencies(IBlackboard board, Span span, [NotNullWhen(false)] out string? reason)
        {
            var req = board.QueryResources("WeaveRequest", span).FirstOrDefault();
            if (req == null) { reason = "No WeaveRequest"; return false; }

            if (req.Payload is not WeaveRequestPayload wr) { reason = "Invalid WeaveRequest payload"; return false; }

            var plans = board.QueryResources("BranchPlan", span).ToList();
            var availableKeys = new HashSet<string>(plans.Select(BranchKeyOf), StringComparer.Ordinal);
            if (!wr.BranchKeys.All(k => availableKeys.Contains(k))) { reason = "Missing BranchPlan(s)"; return false; }

            reason = null;
            return true;
        }

        protected override BuildResult BuildInternal(IBlackboard board, Span span, CancellationToken ct)
        {
            var req = board.QueryResources("WeaveRequest", span).FirstOrDefault();
            if (req == null || req.Payload is not WeaveRequestPayload wr) return BuildResult.Defer("No request");

            var plans = board.QueryResources("BranchPlan", wr.Parent).ToList();
            var branches = new List<(string BranchId, IEnumerable<ulong> Cuts)>();

            foreach (var key in wr.BranchKeys)
            {
                var plan = plans.FirstOrDefault(p => BranchKeyOf(p) == key);
                if (plan?.Payload is not Abstraction.BranchPlanPayload bp) continue;
                branches.Add((bp.BranchId, bp.Cuts));
            }

            var result = WeavePartitions(wr.Parent, branches);
            var payload = new AlignedSlicesPayload(wr.Parent, wr.BranchKeys, result.Slices, result.SegmentIndexByBranch);
            var res = ResourceOf("AlignedSlices", wr.Parent, payload, Provenance.Generated(Id));
            board.PublishResource(res);

            board.MarkCompleted(Id, wr.Parent);
            return BuildResult.Ok(res);
        }

        private static string BranchKeyOf(IResource res)
        {
            if (res.Payload is Abstraction.BranchPlanPayload bp)
            {
                var tree = res.Provenance.SourceAbstractionId;
                return $"{tree}:{bp.BranchId}";
            }
            return res.Provenance.SourceAbstractionId;
        }
    }
}
