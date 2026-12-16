using Zylafaun.Services.Generators.GregorianChant.Centonization;
using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.ViewModels.ChantStudio;

namespace Zylafaun.Services.Generators.GregorianChant;

/// <summary>
/// Frozen input snapshot for <see cref="IUnitStrategy.Generate"/>.
/// Captures all per-unit generation inputs so each strategy is a pure function over explicit state.
/// </summary>
public sealed record ChantUnitStrategyRequest(
    ChantUnitNode UnitNode,
    CentoFragmentPicker? FragmentPicker,
    Random Rng,
    double RealizationAlpha,
    double RealizationBeta,
    double RealizationGamma,
    FormulaMemory FormulaMemory,
    // Intra-unit contrafactum intensity from the suite root, in [0, 1].
    // Plumbed per word into ChantWordProjector.ContrafactumIntraUnit and
    // from there into the projection engine. Default 0 means today's
    // behavior is preserved bit-for-bit for callers that don't opt in.
    double ContrafactumIntraUnit = 0.0,
    // Seed-tree mode (ISS-033). When set, this unit's effective seed; phrase and
    // word seeds derive from it so each word's stochastic content depends only on
    // its own (stored or derived) seed — regenerating one word does not shift the
    // others. When null, the strategy uses the shared <see cref="Rng"/> stream
    // (legacy behavior, bit-identical for callers that don't opt in).
    int? UnitSeed = null,
    // Spine-lock model (ISS-034): true when the suite root is locked, which freezes
    // every node's content. Threaded here because the suite root is not otherwise
    // reachable from a unit strategy; the unit's own lock and each phrase's lock are
    // read directly. A word is preserved when it or ANY ancestor (phrase / unit /
    // suite root) is locked — an explicit lock freezes its whole subtree to the surface.
    bool SuiteRootLocked = false,
    // Suite-default arsis/thesis dials (ISS-070 Stage 6) — the concrete floor of the
    // suite→unit→phrase cascade, threaded here because the suite root is not otherwise
    // reachable from a unit strategy (same reason as SuiteRootLocked). The projector
    // resolves the per-phrase Registral breath from this + the unit/phrase override bags.
    // Null = ArsisThesisControls.Neutral, which keeps the registral breath inert
    // (byte-identical) for callers that don't supply it.
    ArsisThesisControls? ArsisThesisSuiteDefault = null,
    // D294 ninety-fifth amendment: the word-morphology profile, when the suite's words
    // are the profile's; null = the walker makes every word (byte-identical).
    Structure.Morphology.Profile.ProfileWordSource? Profile = null
);
