namespace Zylafaun.Services.Generators.GregorianChant.Ductus
{
    /// <summary>
    /// Strength of evidence for a ductus family, from CHANT_MODAL_DUCTUS_CATALOGUE_V0_1.
    /// Drives selector behavior (see <see cref="EvidenceWeights"/>):
    /// <list type="bullet">
    ///   <item><see cref="SourceAttested"/> entries serve as hard templates for psalm-tone-class genres.</item>
    ///   <item><see cref="ScholarlyFunctional"/> and <see cref="CorpusExpected"/> serve as probabilistic templates for freer chant.</item>
    /// </list>
    /// </summary>
    public enum EvidenceClass
    {
        /// <summary>Directly present in psalm-tone / Liber-style formula tradition.</summary>
        SourceAttested,

        /// <summary>Supported as modal-function behavior; not necessarily a fixed named formula.</summary>
        ScholarlyFunctional,

        /// <summary>Common enough to model, but should be verified against the chosen corpus.</summary>
        CorpusExpected,
    }
}
