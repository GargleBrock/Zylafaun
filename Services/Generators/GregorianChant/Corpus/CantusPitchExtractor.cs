using System.Collections.Generic;

namespace Zylafaun.Services.Generators.GregorianChant.Corpus
{
    /// <summary>
    /// The absolute Volpiano pitch indices of a melody string (a = 0, '8' = −2, '9' = −1,
    /// j = 8 …). Since D465's third amendment (2026-11-08, ISS-253 Step 3) it reads the
    /// melody parser's own walk (<see cref="CantusMelodyParser.PitchIndices"/>); until then
    /// it held a third copy of the clef strip, division-mark and ".." rules, kept "aligned"
    /// by hand. Checked before the change: the two gave the same notes for all 61,110 strings
    /// of the catalogue and the Cantus Database folder.
    /// </summary>
    public static class CantusPitchExtractor
    {
        public static IReadOnlyList<int> ExpandToPitchIndices(string raw)
            => CantusMelodyParser.PitchIndices(raw);
    }
}
