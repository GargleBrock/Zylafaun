namespace Zylafaun.Models
{
    /// <summary>
    /// How a pitch outside the key signature is written when nothing else names its spelling
    /// (D475 second amendment, his order 2026-11-13: "a field after the key-&amp;-mode signature
    /// to indicate accidental preference when they're not in the signature, like C natural
    /// major is used for chromatic music, atonal music, etc., and the composer might prefer
    /// one particular default accidental over another"). Held by a key-signature marker
    /// (<see cref="ZyKeySignature.ChromaticSpelling"/>) and by a saved melody asset.
    /// <see cref="Flats"/> is the house default every note was spelled by before it.
    /// </summary>
    public enum ChromaticSpelling
    {
        /// <summary>A black-key pitch outside the key is written as the letter above lowered (E♭, not D♯).</summary>
        Flats = 0,

        /// <summary>A black-key pitch outside the key is written as the letter below raised (D♯, not E♭).</summary>
        Sharps = 1,
    }
}
