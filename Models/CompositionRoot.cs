using System.Collections.Immutable;

namespace Zylafaun.Models
{
    /// <summary>
    /// Root sheaf/orchestrator for composition completion.
    /// - Ensures core constraints exist
    /// - Ensures a TempoFunction exists (default expressive or flat)
    /// - Enqueues sub-goals for participating abstractions
    /// - Completes when all targets complete the span
    /// </summary>
    public sealed class CompositionRoot : Abstraction
    {
        private readonly SurfaceChannelCreator _channelCreator;
        private readonly TempoFunctionAbstraction _tempoFunc;
        private readonly ImmutableArray<Abstraction> _targets;
        private bool _assessed;

        /// <param name="id">Unique id for this root abstraction</param>
        /// <param name="treeId">Logical tree id</param>
        /// <param name="channelCreator">Surface channel creator</param>
        /// <param name="tempoFunc">Tempo function abstraction</param>
        /// <param name="targets">Target abstractions that must complete for the span</param>
        public CompositionRoot(
            string id,
            string treeId,
            SurfaceChannelCreator channelCreator,
            TempoFunctionAbstraction tempoFunc,
            params Abstraction[] targets)
            : base(id, dimension: "control", treeId: treeId)
        {
            _channelCreator = channelCreator ?? throw new ArgumentNullException(nameof(channelCreator));
            _tempoFunc = tempoFunc ?? throw new ArgumentNullException(nameof(tempoFunc));
            _targets = targets?.ToImmutableArray() ?? ImmutableArray<Abstraction>.Empty;
        }

        public override bool CanActivate(IBlackboard board, Span span) => !span.IsEmpty;
        public override bool ValidateDependencies(IBlackboard board, Span span, out string? reason) { reason = null; return true; }

        protected override BuildResult BuildInternal(IBlackboard board, Span span, CancellationToken ct)
        {
            if (span.IsEmpty) return BuildResult.Fail("Empty span");

            if (!_assessed)
            {
                var hasMeter = board.QueryConstraints(span).Any(c => c.Name == "Meter");
                var hasKey = board.QueryConstraints(span).Any(c => c.Name == "Key");
                if (!(hasMeter && hasKey)) return BuildResult.Defer("Waiting for core constraints (Meter/Key)");

                // Ensure surface channels exist (call directly)
                var hasSurfaceChannels = board.QueryResources("SurfaceChannels", span).Any();
                if (!hasSurfaceChannels)
                {
                    var result = _channelCreator.Construct(board, span, ct);
                    if (!result.Success) return BuildResult.Defer("Ensuring surface channels exist");
                }

                // Ensure TempoFunction exists (call directly)
                var hasTempoFunc = board.QueryResources("TempoFunction", span).Any();
                if (!hasTempoFunc)
                {
                    var result = _tempoFunc.Construct(board, span, ct);
                    if (!result.Success) return BuildResult.Defer("Ensuring TempoFunction");
                }

                // Call target abstractions directly
                foreach (var target in _targets)
                {
                    if (board.IsCompleted(target.Id, span)) continue;
                    var result = target.Construct(board, span, ct);
                    if (!result.Success) return BuildResult.Defer($"Waiting for {target.Id}");
                }
                
                _assessed = true;
                return BuildResult.Ok();
            }

            // Check if all targets completed
            var allDone = _targets.All(t => board.IsCompleted(t.Id, span));
            if (!allDone)
            {
                foreach (var target in _targets)
                {
                    if (board.IsCompleted(target.Id, span)) continue;
                    var result = target.Construct(board, span, ct);
                    if (!result.Success) return BuildResult.Defer($"Waiting for {target.Id}");
                }
            }

            return BuildResult.Ok();
        }
    }
}
