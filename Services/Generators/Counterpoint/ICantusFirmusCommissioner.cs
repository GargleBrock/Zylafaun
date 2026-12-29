using Zylafaun.Models.Resources.Melodies;

namespace Zylafaun.Services.Generators.Counterpoint
{
    /// <summary>
    /// The board-side role that supplies a cantus firmus when the contrapuntal
    /// generator requires one and none was supplied. Per the locked separation
    /// (blackboard commissions WHOLE assets; generators are sealed black boxes the
    /// board never reaches inside), the contrapuntal host does NOT invoke another
    /// generator itself — it declares the unmet CF dependency and the BLACKBOARD
    /// satisfies it through a commissioner like this, in accordance with the idiom.
    ///
    /// A real implementation runs an idiom-appropriate melody generator (e.g. the
    /// Gregorian generator for the modal idiom) and returns its finished asset.
    /// That live wiring is a later, separate task; this interface is the seam.
    /// </summary>
    public interface ICantusFirmusCommissioner
    {
        /// <summary>
        /// Produce a cantus-firmus melody asset suitable for the given idiom and
        /// mode, deterministically for <paramref name="seed"/>. Returns null when no
        /// CF could be commissioned (the host then defers).
        /// </summary>
        MelodyAsset? Commission(ModeContext mode, ContrapuntalCapabilities capabilities, long seed);

        /// <summary>
        /// The cantus firmus of exactly the mode asked for, authentic or plagal (D473 second
        /// amendment; C152, 2026-11-22). A commissioner that knows no plagal melody supplies
        /// the authentic one: this default calls the method above.
        /// </summary>
        MelodyAsset? Commission(
            ModeContext mode, Zylafaun.Models.ModeAmbitus ambitus, ContrapuntalCapabilities capabilities, long seed)
            => Commission(mode, capabilities, seed);

        /// <summary>
        /// The same cantus firmus in the Pseudo-metric rhythm, whatever rhythm the commissioner's
        /// own settings have (ruling C217). A commissioner that knows no rhythms supplies its melody
        /// as it is.
        /// </summary>
        MelodyAsset? CommissionPseudoMetric(
            ModeContext mode, Zylafaun.Models.ModeAmbitus ambitus, ContrapuntalCapabilities capabilities, long seed)
            => Commission(mode, ambitus, capabilities, seed);
    }
}
