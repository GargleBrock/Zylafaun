namespace Zylafaun.Services.Generators.Counterpoint
{
    /// <summary>
    /// The self-describing capability contract a contrapuntal generator exposes so
    /// the composition system knows how to consume it BEFORE running it:
    ///   • how many voices it handles (min..max), and
    ///   • whether one voice is a cantus firmus / lead melody that must be supplied.
    ///
    /// (Confirmed 2026-06-30 as a new descriptor.) When <see cref="RequiresCantusFirmus"/>
    /// is true the system must supply the CF as an asset, or — when none is supplied —
    /// the blackboard commissions one in-idiom (see <see cref="ICantusFirmusCommissioner"/>).
    /// </summary>
    public sealed record ContrapuntalCapabilities(
        int MinVoices,
        int MaxVoices,
        bool RequiresCantusFirmus,
        string IdiomId)
    {
        /// <summary>The Stage-1 first cut: 2 voices, one of them a required cantus firmus, modal.</summary>
        public static ContrapuntalCapabilities ModalTwoVoice { get; } =
            new(MinVoices: 2, MaxVoices: 2, RequiresCantusFirmus: true, IdiomId: "modal-counterpoint");
    }
}
