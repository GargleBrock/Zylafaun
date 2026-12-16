using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace Zylafaun.Models.Resources
{
    /// <summary>
    /// Builds ChannelSchematic from span intents using precedence selection and inference arbitration.
    /// </summary>
    public sealed class ChannelSchematicBuilder
    {
        private readonly SurfaceSpanStore _store;
        private readonly ISpanResolutionService _resolver;
        private readonly PrecedenceSelectionService _selector;
        private readonly IInferenceArbiter _arbiter;

        public ChannelSchematicBuilder(
            SurfaceSpanStore store,
            ISpanResolutionService resolver,
            PrecedenceSelectionService selector,
            IInferenceArbiter? arbiter = null)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _resolver = resolver ?? throw new ArgumentNullException(nameof(resolver));
            _selector = selector ?? throw new ArgumentNullException(nameof(selector));
            _arbiter = arbiter ?? new StubInferenceArbiter();
        }

        public ChannelSchematic Build(int channelIndex, Span segment)
        {
            var winners = _selector.SelectWinningDescriptors(channelIndex, segment);
            if (winners.IsEmpty)
            {
                return new ChannelSchematic(channelIndex, segment, null, null, null,
                    Array.Empty<ResolvedResource>(), Array.Empty<KeyValuePair<string, object?>>(), Array.Empty<SurfaceSpanDescriptor>());
            }

            var resolvedByCat = new Dictionary<int, List<ResolvedResource>>();
            var allResolved = new List<ResolvedResource>();
            foreach (var d in winners)
            {
                var res = _resolver.ResolveResources(d);
                if (res.Count == 0) continue;
                allResolved.AddRange(res);
                if (!resolvedByCat.TryGetValue(d.Precedence, out var list))
                {
                    list = new List<ResolvedResource>();
                    resolvedByCat[d.Precedence] = list;
                }
                list.AddRange(res);
            }

            ResolvedResource? foundation = null;
            ResolvedResource? structural = null;
            ResolvedResource? role = null;
            var localCandidates = new List<ResolvedResource>();

            if (resolvedByCat.TryGetValue(PrecedencePolicy.Foundation, out var f) && f.Count > 0)
                foundation = f[0];
            if (resolvedByCat.TryGetValue(PrecedencePolicy.Structural, out var s) && s.Count > 0)
                structural = s[0];

            // Robust pick: if structural is still null, use any resolved structural kind (Progression/Cadence) from allResolved
            if (structural is null)
            {
                structural = allResolved.FirstOrDefault(r => r.Kind == ResourceKind.Progression || r.Kind == ResourceKind.Cadence);
            }

            if (structural is null)
            {
                // Fallback: direct lookup for structural spans overlapping the segment
                var all = _store.Query(channelIndex, segment);
                foreach (var d in all)
                {
                    if (d.Precedence == PrecedencePolicy.Structural)
                    {
                        var res = _resolver.ResolveResources(d);
                        if (res.Count > 0)
                        {
                            structural = res[0];
                            break;
                        }
                    }
                }
            }

            if (resolvedByCat.TryGetValue(PrecedencePolicy.LocalRoleOrMotif, out var l) && l.Count > 0)
            {
                // Choose a single role if present; pass motifs to arbiter
                var roleRes = l.FirstOrDefault(x => x.Kind == ResourceKind.Role);
                if (roleRes != null) role = roleRes;
                localCandidates.AddRange(l.Where(x => x.Kind != ResourceKind.Role));
            }

            // Fallback: ensure a role is selected even if motif won the LocalIntent category
            if (role is null)
            {
                var allLocal = _store.Query(channelIndex, segment).Where(d => d.Precedence == PrecedencePolicy.LocalRoleOrMotif);
                foreach (var d in allLocal)
                {
                    var res = _resolver.ResolveResources(d);
                    var r = res.FirstOrDefault(x => x.Kind == ResourceKind.Role);
                    if (r != null)
                    {
                        role = r;
                        break;
                    }
                }
            }

            var (locals, influences) = _arbiter.Arbitrate(channelIndex, segment, localCandidates);

            return new ChannelSchematic(
                channelIndex,
                segment,
                foundation,
                structural,
                role,
                locals,
                influences,
                winners.ToArray());
        }
    }
}
