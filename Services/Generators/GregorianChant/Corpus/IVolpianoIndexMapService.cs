using System.Collections.Immutable;
using Zylafaun.DataAnalytics.Analysis;

namespace Zylafaun.Services.Generators.GregorianChant.Corpus
{
    /// <summary>
    /// Sidecar service that bridges <see cref="PitchIndexRange"/> (indices into
    /// <see cref="CantusAnnotatedMelodyEntry.Pitches"/>) and
    /// <see cref="VolpianoCharRange"/> (character indices into
    /// <see cref="CantusAnnotatedMelodyEntry.Raw"/>).
    /// <para>
    /// Crossing the pitch-index ↔ Volpiano-char boundary is intentionally
    /// only legal through this service (no implicit conversion exists between
    /// the two range types).
    /// </para>
    /// <para>
    /// When converting a non-empty <see cref="PitchIndexRange"/> to a
    /// <see cref="VolpianoCharRange"/>, the service INCLUDES any leading
    /// dash run that immediately precedes the fragment's first pitch (dashes
    /// carry the metric data) and EXCLUDES any trailing dashes (those belong
    /// to the next fragment's leading run). The back-walk is clamped at the
    /// end of the Volpiano clef so it never consumes clef padding.
    /// </para>
    /// </summary>
    public interface IVolpianoIndexMapService
    {
        /// <summary>
        /// Returns (and caches) the per-entry pitch-index → Volpiano-char-span
        /// map for <paramref name="entry"/>.
        /// </summary>
        ImmutableArray<VolpianoPitchCharSpan> GetPitchToCharSpanMap(CantusAnnotatedMelodyEntry entry);

        /// <summary>
        /// Convert a <see cref="PitchIndexRange"/> on <paramref name="entry"/>'s
        /// pitch sequence into a <see cref="VolpianoCharRange"/> on its raw
        /// Volpiano string. Throws if the range is invalid or out of bounds.
        /// </summary>
        VolpianoCharRange Convert(CantusAnnotatedMelodyEntry entry, PitchIndexRange pitchRange);

        /// <summary>
        /// Non-throwing variant of <see cref="Convert"/>. Returns false and a
        /// default <see cref="VolpianoCharRange"/> when the range cannot be
        /// resolved (e.g. invalid bounds).
        /// </summary>
        bool TryConvert(CantusAnnotatedMelodyEntry entry, PitchIndexRange pitchRange, out VolpianoCharRange charRange);
    }
}
