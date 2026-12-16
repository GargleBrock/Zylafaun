using System.Collections.Immutable;

namespace Zylafaun.Services.Generators.GregorianChant.Corpus
{
    /// <summary>
    /// Represents a single melody entry from the Cantus Index corpus.
    /// 
    /// <para><b>IMPORTANT: Ductus vs Full Melodies</b></para>
    /// <para>
    /// The corpus contains two distinct data types that MUST be handled differently:
    /// </para>
    /// <list type="bullet">
    ///   <item>
    ///     <term>Full Melodies</term>
    ///     <description>
    ///       Complete chant melodies with full Volpiano notation. These can be analyzed
    ///       directly for pitch sequences, contours, and melodic patterns.
    ///       Example IDs: "001225m3", "002036m1"
    ///     </description>
    ///   </item>
    ///   <item>
    ///     <term>Ductus (Psalm Tone Templates)</term>
    ///     <description>
    ///       Abbreviated skeletal melodic templates that require interpretation/expansion
    ///       before use. They use dash-separated tokens representing pitch points
    ///       (intonation, recitation, mediation, etc.).
    ///       <para>Note: the original corpus material called these "schematics";
    ///       that term is reserved here for <see cref="Zylafaun.Models.ChantSchematic"/>
    ///       (the word→surface interface). The corpus-side abstraction is "ductus".</para>
    ///       <para>Ductus ID ranges:</para>
    ///       <para>• mbos001 through mscb267 (Benedictines of Solesmes / Cantus Breviary)</para>
    ///       <para>• mtha001 through mtha230 (Thanhofer antiphonale)</para>
    ///     </description>
    ///   </item>
    /// </list>
    /// <para>
    /// Use <see cref="CantusMelodyEntryExtensions.IsDuctus"/> to check if an entry is a ductus.
    /// Do NOT treat ductus as if they were complete melodies — they require interpretation.
    /// </para>
    /// </summary>
    /// <param name="MelodyId">The unique melody identifier (e.g., "001225m3").</param>
    /// <param name="Genre">The genre letter code (e.g., "A" for Antiphon, "R" for Responsory). Empty if unknown.</param>
    /// <param name="Mode">The ecclesiastical mode (1-8), or 0 if unknown.</param>
    /// <param name="Raw">The raw Volpiano string.</param>
    /// <param name="RelativeSteps">Pitch degrees relative to the modal final.</param>
    public sealed record CantusMelodyEntry(
        string MelodyId,
        string Genre,
        int Mode,
        string Raw,
        ImmutableArray<int> RelativeSteps);
}
