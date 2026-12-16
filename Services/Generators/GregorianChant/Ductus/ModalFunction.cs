namespace Zylafaun.Services.Generators.GregorianChant.Ductus
{
    /// <summary>
    /// The six modal functions that can carry a ductus, per CHANT_MODAL_DUCTUS_CATALOGUE_V0_1.
    /// Ductus is NOT cadence-specific: cadence (<see cref="Terminatio"/>) is one of six functions,
    /// each with its own characteristic directed pitch-motion before neumatic elaboration.
    /// </summary>
    public enum ModalFunction
    {
        /// <summary>Phrase opening, oriented toward the first stable structural pitch (typically the tenor).</summary>
        Initium,

        /// <summary>Sustained or prolonged structural pitch (the recitation tone).</summary>
        Tenor,

        /// <summary>Minor internal inflection away from the tenor, normally lower; subordinate punctuation.</summary>
        Flex,

        /// <summary>Medial punctuation; closes the first half of a bipartite phrase.</summary>
        Mediatio,

        /// <summary>
        /// Sustained phrase body: tenor / modal-pole / ambitus / neighbor motions
        /// prolonged before medial or terminal articulation.
        /// </summary>
        PhraseBody,

        /// <summary>Closing function; resolves the local modal process into a cadential target.</summary>
        Terminatio,
    }
}
