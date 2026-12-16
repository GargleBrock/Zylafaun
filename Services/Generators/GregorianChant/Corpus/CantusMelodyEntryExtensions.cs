using System.Text.RegularExpressions;

namespace Zylafaun.Services.Generators.GregorianChant.Corpus
{
    /// <summary>
    /// Extension methods for <see cref="CantusMelodyEntry"/>.
    /// </summary>
    public static class CantusMelodyEntryExtensions
    {
        // Regex patterns for ductus ID ranges (formerly called "schematic" in the
        // upstream corpus material; renamed here so the term "schematic" can be
        // reserved for ChantSchematic, the word→surface interface):
        // mbos001-mscb267 (Benedictines of Solesmes / Cantus Breviary)
        // mtha001-mtha230 (Thanhofer antiphonale)
        private static readonly Regex DuctusIdPattern = new(
            @"^m(bos|scb|tha)\d+$",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        /// <summary>
        /// Returns true if this entry is a ductus (psalm tone template) rather than a full melody.
        ///
        /// <para><b>IMPORTANT: Ductus require interpretation before use.</b></para>
        /// <para>
        /// Ductus are abbreviated skeletal melodic templates that cannot be used directly
        /// as melodies. They use dash-separated tokens representing pitch points
        /// (intonation, recitation, mediation, termination).
        /// </para>
        ///
        /// <para>Ductus ID ranges in the corpus:</para>
        /// <list type="bullet">
        ///   <item>mbos001 through mscb267 (Benedictines of Solesmes / Cantus Breviary)</item>
        ///   <item>mtha001 through mtha230 (Thanhofer antiphonale)</item>
        /// </list>
        ///
        /// <para>Detection uses two methods:</para>
        /// <list type="number">
        ///   <item>Melody ID pattern matching (primary)</item>
        ///   <item>Lack of scansion markers "--" in the Volpiano (secondary fallback)</item>
        /// </list>
        ///
        /// <para>Note: the original corpus material called these "schematics".
        /// That term is reserved in this codebase for <see cref="Zylafaun.Models.ChantSchematic"/>
        /// (the word→surface interface), so the corpus-side abstraction is named "ductus" here.</para>
        /// </summary>
        public static bool IsDuctus(this CantusMelodyEntry entry)
        {
            if (entry == null || string.IsNullOrWhiteSpace(entry.MelodyId))
                return false;

            // Primary: check melody ID pattern
            if (DuctusIdPattern.IsMatch(entry.MelodyId))
                return true;

            // Secondary fallback: ductus entries lack scansion markers (multiple consecutive dashes).
            // If the raw string contains "--" it has scansion, so it's a full melody.
            return !entry.Raw.Contains("--");
        }

        /// <summary>
        /// Returns true if this entry is a full melody (not a ductus template).
        /// Full melodies can be analyzed directly for pitch sequences and melodic patterns.
        /// They contain multiple consecutive dashes ("--" or "---") indicating phrase/word boundaries.
        /// </summary>
        public static bool IsFullMelody(this CantusMelodyEntry entry)
        {
            return !entry.IsDuctus();
        }
    }
}
