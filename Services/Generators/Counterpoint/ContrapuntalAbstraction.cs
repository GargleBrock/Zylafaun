using System;
using System.Collections.Generic;
using System.Threading;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;

namespace Zylafaun.Services.Generators.Counterpoint
{
    // ─────────────────────────────────────────────────────────────────────────
    // Stage 3 — the thin blackboard host for the pure counterpoint engine.
    //
    // The host coordinates; the engine selects the notes. The host:
    //   • exposes its CAPABILITIES (voice count + requires-CF) for the system to read;
    //   • DEFERS when a required cantus firmus is neither supplied nor commissionable;
    //   • on build: resolves the CF (supplied, else commissioned by the board-side
    //     ICantusFirmusCommissioner — decision A), reads it via the adapter, runs the
    //     engine, writes the free voice back to an asset, and publishes it as a resource.
    //
    // The host holds NO reference to any other generator: auto-CF creation goes
    // through the commissioner (the blackboard's role), preserving the sealed-
    // generator boundary. The engine stays pure; only the adapter touches asset types.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>Resource Type string under which a generated counterpoint voice is published.</summary>
    public static class CounterpointResourceTypes
    {
        public const string CounterpointVoice = "CounterpointVoice";
    }

    /// <summary>Payload published by <see cref="ContrapuntalAbstraction"/>: the generated free voice as an asset, plus its report.</summary>
    public sealed record CounterpointVoicePayload(
        MelodyAsset FreeVoiceAsset,
        IReadOnlyList<RuleViolation> Violations,
        MelodyAsset CantusFirmusUsed);

    /// <summary>Blackboard host wrapping <see cref="ContrapuntalEngine"/>.</summary>
    public sealed class ContrapuntalAbstraction : Abstraction
    {
        private readonly ContrapuntalEngine _engine;
        private readonly IIdiomRuleset _idiom;
        private readonly TextureTopology _topology;
        private readonly RuleWeights _weights;
        private readonly ModeContext _fallbackMode;
        private readonly long _seed;
        private readonly string _outputNameId;

        private readonly MelodyAsset? _suppliedCantusFirmus;
        private readonly ICantusFirmusCommissioner? _commissioner;

        public ContrapuntalCapabilities Capabilities { get; }

        public ContrapuntalAbstraction(
            string id,
            ContrapuntalCapabilities capabilities,
            IIdiomRuleset idiom,
            TextureTopology topology,
            RuleWeights weights,
            ModeContext fallbackMode,
            long seed,
            string outputNameId,
            MelodyAsset? suppliedCantusFirmus = null,
            ICantusFirmusCommissioner? commissioner = null,
            string dimension = "Counterpoint",
            string treeId = "default")
            : base(id, dimension, treeId)
        {
            Capabilities = capabilities ?? throw new ArgumentNullException(nameof(capabilities));
            _engine = new ContrapuntalEngine();
            _idiom = idiom ?? throw new ArgumentNullException(nameof(idiom));
            _topology = topology ?? throw new ArgumentNullException(nameof(topology));
            _weights = weights ?? throw new ArgumentNullException(nameof(weights));
            _fallbackMode = fallbackMode;
            _seed = seed;
            _outputNameId = string.IsNullOrWhiteSpace(outputNameId)
                ? throw new ArgumentException("outputNameId must not be empty.", nameof(outputNameId))
                : outputNameId;
            _suppliedCantusFirmus = suppliedCantusFirmus;
            _commissioner = commissioner;
        }

        public override bool CanActivate(IBlackboard board, Span span)
            => ValidateDependencies(board, span, out _);

        public override bool ValidateDependencies(IBlackboard board, Span span, out string? reason)
        {
            reason = null;
            if (!Capabilities.RequiresCantusFirmus)
                return true;

            // A CF is required: it must be supplied, or commissionable by the board.
            if (_suppliedCantusFirmus is not null) return true;
            if (_commissioner is not null) return true;

            reason = "cantus firmus required but neither supplied nor commissionable";
            return false;
        }

        protected override BuildResult BuildInternal(IBlackboard board, Span span, CancellationToken ct)
        {
            // Resolve the cantus firmus: supplied wins; else commission one (the
            // board's role). The host never invokes a melody generator directly.
            MelodyAsset? cf = _suppliedCantusFirmus;
            if (cf is null && Capabilities.RequiresCantusFirmus)
            {
                cf = _commissioner?.Commission(_fallbackMode, Capabilities, _seed);
                if (cf is null)
                    return BuildResult.Defer("cantus firmus could not be commissioned");
            }

            if (cf is null)
                return BuildResult.Fail("no cantus firmus available and none required — nothing to solve against");

            // Ruling C12: an imported modal chant CF is normalized to semibreves.
            cf = CantusFirmusSemibreveNormalizer.Normalize(cf);

            // Read the given voice + resolve the mode from the asset's self-description
            // (the blackboard's fuller layered resolution would refine _fallbackMode upstream).
            GivenVoice given;
            ModeContext mode;
            try
            {
                given = CounterpointAssetAdapter.ReadGivenVoice(cf);
                mode = CounterpointAssetAdapter.ReadModeContext(cf, _fallbackMode);
            }
            catch (Exception ex)
            {
                return BuildResult.Fail($"failed to read cantus firmus asset: {ex.Message}");
            }

            // Run the pure engine.
            var outcome = _engine.Solve(given, _topology, _idiom, _weights, mode, _seed);

            // Write the free voice back to an asset and publish it as a resource.
            var freeAsset = CounterpointAssetAdapter.WriteFreeVoice(outcome, _outputNameId, mode);
            var payload = new CounterpointVoicePayload(freeAsset, outcome.Violations, cf);
            var resource = new Resource(
                Type: CounterpointResourceTypes.CounterpointVoice,
                Time: span,
                Provenance: Provenance.Generated(Id),
                Payload: payload);

            return BuildResult.Ok(resource);
        }
    }
}
