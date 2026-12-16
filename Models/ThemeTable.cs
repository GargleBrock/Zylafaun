using System.Collections.Generic;

namespace Zylafaun.Models
{
    /// <summary>
    /// One entry of a composition's FROZEN theme table (ruling D141): a piece
    /// of thematic material — a soggetto, a cell, an interior segment, later a
    /// motif — recorded at the moment it entered the work. The ROW INDEX is
    /// the theme ID the notes carry (the D124 role record's 16-bit index
    /// field, bytes 6–7 — 64k IDs per work); "every note that is part of a
    /// soggetto is marked as such" by carrying its row's index. Frozen like
    /// <see cref="CantusSourceTone"/>: written once when the piece is
    /// assembled (and by the file loader), touched by no editing surface —
    /// an entry records what a note was derived from as a fact of history,
    /// not what the score currently says. Persisted in saved compositions:
    /// rows are append-only in meaning — never reorder.
    /// <para><paramref name="Kind"/> is a PLAIN BYTE here (the D124
    /// plain-bytes doctrine): its values are the counterpoint vocabulary's
    /// FigureKind (Soggetto 0, HeadCell 1, TailCell 2, InteriorSegment 3 —
    /// append-only, never renumber), read through that vocabulary. His D141
    /// condition: each type is identified as such, so a category search reads
    /// the table's kind fields, collects the row indices, and finds the notes
    /// carrying them.</para>
    /// <para><paramref name="DegreeContour"/> holds the signed degree steps
    /// between successive tones (tone count − 1 entries);
    /// <paramref name="CanonicalDurations"/> the chronon length of each tone;
    /// <paramref name="Phrase"/> the 0-based chant phrase the material was
    /// extracted from; <paramref name="FirstGivenIndex"/> the chant given
    /// note its first tone derives from. Membership only rides the notes —
    /// no tone-within-theme is stored (D141.3); a reader wanting that detail
    /// derives it by comparing the note against this entry's tones.</para>
    /// </summary>
    public sealed record ThemeTableEntry(
        string Name,
        byte Kind,
        int Phrase,
        IReadOnlyList<int> DegreeContour,
        IReadOnlyList<long> CanonicalDurations,
        int FirstGivenIndex);
}
