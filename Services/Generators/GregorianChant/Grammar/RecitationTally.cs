using System.Collections.Generic;

namespace Zylafaun.Services.Generators.GregorianChant.Grammar;

/// <summary>
/// D489 first amendment (his words: "what I meant by that was that the normal dominant
/// reciting tone always has precedence and should occur more often"): one chant's count of
/// its recitation words — those on the mode's reciting tone, those on a participating tone —
/// kept as the words are made, in order. A recitation on a participating tone is offered only
/// while, after it, the reciting tone is still recited on more often: so the chant's first two
/// recitations are on the reciting tone, and at every point, the end included, the reciting
/// tone leads. A chant with one or two recitation words never recites on a participating tone.
/// </summary>
public sealed class RecitationTally
{
    private static readonly IReadOnlySet<int> None = new HashSet<int>();

    /// <summary>Recitation words so far on the mode's reciting tone.</summary>
    public int OnRecitingTone { get; private set; }

    /// <summary>Recitation words so far on a participating tone.</summary>
    public int OnParticipatingTone { get; private set; }

    /// <summary>The participating tones the next recitation word may recite on:
    /// <paramref name="declared"/> while one more recitation on them leaves the reciting tone
    /// ahead, else none.</summary>
    public IReadOnlySet<int> Allowed(IReadOnlySet<int> declared)
        => declared.Count > 0 && OnParticipatingTone + 1 < OnRecitingTone ? declared : None;

    /// <summary>Counts a recitation word just made, by the pitch it recites on
    /// (<see cref="RecitationOrnament.RecitedDegree"/>); a word reciting elsewhere is not
    /// counted.</summary>
    public void Record(IReadOnlyList<int> degrees, int tenorDegree, IReadOnlySet<int> declared)
    {
        if (RecitationOrnament.RecitedDegree(degrees, tenorDegree) is not int recited) return;
        if (recited == tenorDegree) OnRecitingTone++;
        else if (declared.Contains(recited)) OnParticipatingTone++;
    }
}
