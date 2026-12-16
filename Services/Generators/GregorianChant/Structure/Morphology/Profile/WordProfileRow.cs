using System;
using System.Linq;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;

/// <summary>
/// Which row of the word-morphology library a studio word reads (D294 ninety-first
/// amendment, his "2b"): by its kind AND its phrase's place in its unit. The corpus's
/// Initium is the chant's opening only — a later phrase opens with a Body word — and its
/// Termination is the chant's last word, an earlier phrase closing on the final being the
/// interior close. So an Initium heading a phrase after the unit's first reads the Body
/// row, and a Termination in a phrase before the unit's last reads the interior close's
/// row. Every other kind reads its own row. The studio's kinds and phrase templates are
/// not changed; only the lookup is.
/// <para>The row's name is what <see cref="WordMorphologyTables.Resolve"/> and the knobs
/// (<see cref="WordMorphologySettings.Resolve"/>) are looked up by, so the word takes the
/// tables AND the knobs of the row it reads. A kind the library holds no row of resolves to
/// no tables there.</para>
/// </summary>
public static class WordProfileRow
{
    /// <summary>The library's row of the interior close on the final (D294 eleventh
    /// amendment), which no studio kind carries as its own name.</summary>
    public const string InteriorCloseRow = "InternalTermination";

    /// <summary>The library row a word of <paramref name="kind"/> reads.</summary>
    /// <param name="phraseOpensUnit">The word's phrase is the first phrase of its unit.</param>
    /// <param name="phraseClosesUnit">The word's phrase is the last phrase of its unit.</param>
    public static string RowOf(MelodicSegmentKind kind, bool phraseOpensUnit, bool phraseClosesUnit) => kind switch
    {
        MelodicSegmentKind.Initium when !phraseOpensUnit => nameof(MelodicSegmentKind.Body),
        MelodicSegmentKind.Termination when !phraseClosesUnit => InteriorCloseRow,
        _ => kind.ToString(),
    };

    /// <summary>The library row <paramref name="word"/> reads in <paramref name="phrase"/> of
    /// <paramref name="unit"/>. The unit's first and last phrases are its first and last
    /// phrase children, a hole phrase among them — as the unit's final cadence is placed
    /// (the last phrase owns it, ISS-061) — so a phrase emptied by hand keeps its place.</summary>
    public static string RowOf(WordNode word, PhraseNode phrase, ChantUnitNode unit)
    {
        if (word is null) throw new ArgumentNullException(nameof(word));
        var (opens, closes) = PlaceOf(phrase, unit);
        return RowOf(word.MelodicSegment, opens, closes);
    }

    /// <summary>Whether <paramref name="phrase"/> is the first and whether it is the last
    /// phrase of <paramref name="unit"/>.</summary>
    public static (bool OpensUnit, bool ClosesUnit) PlaceOf(PhraseNode phrase, ChantUnitNode unit)
    {
        if (phrase is null) throw new ArgumentNullException(nameof(phrase));
        if (unit is null) throw new ArgumentNullException(nameof(unit));
        var phrases = unit.Children.OfType<PhraseNode>().ToList();
        return (phrases.Count == 0 || ReferenceEquals(phrases[0], phrase),
                phrases.Count == 0 || ReferenceEquals(phrases[^1], phrase));
    }
}
