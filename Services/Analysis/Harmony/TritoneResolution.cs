using System.Collections.Generic;

namespace Zylafaun.Services.Analysis.Harmony
{
    /// <summary>How a sonority's tritone moves into the next sonority (ISS-240, his
    /// definitions 2026-10-14). Ordered weakest to strongest.</summary>
    public enum TritoneResolutionKind
    {
        /// <summary>The sonority holds no tritone.</summary>
        None,
        /// <summary>A tritone sounds and none of the forms below follows.</summary>
        Unresolved,
        /// <summary>Partial: the two tritone parts move in contrary motion to a consonance,
        /// by step or by leap.</summary>
        PartialContrary,
        /// <summary>Partial: the half-step arrivals (the leading tone's rise, the other
        /// tone's fall) both sound in the next sonority, but not each in its own part.</summary>
        PartialTransferred,
        /// <summary>Full: both tones move a half step in contrary motion, each within the
        /// part that held it.</summary>
        Full,
    }

    /// <summary>The strongest resolution found, and the leading tone's pitch class when
    /// the resolution identifies one (the tone that rose a half step); -1 otherwise.</summary>
    public readonly record struct TritoneResolutionResult(TritoneResolutionKind Kind, int LeadingTonePc)
    {
        public static readonly TritoneResolutionResult NoTritone = new(TritoneResolutionKind.None, -1);
    }

    /// <summary>
    /// ISS-240: classifies a tritone's move from one sonority to the next. A sonority is
    /// given as its sounding (pitch, part) pairs — a part is a channel, and a pitch two
    /// parts double appears once per part. A tritone is two sounding pitches six half
    /// steps apart in any octaves; every such pair is tried, and the strongest result
    /// over all of them is returned.
    /// <list type="bullet">
    /// <item>Full — the rising tone's part sounds it a half step higher and the falling
    /// tone's part sounds it a half step lower.</item>
    /// <item>Partial, transferred — both half-step arrivals sound in the next sonority,
    /// in any parts.</item>
    /// <item>Partial, contrary — the two tritone parts each move, one up and one down, to
    /// pitches forming a consonance (unison/octave, third, fifth, sixth; the fourth is
    /// not counted). The leading tone is named only when the rise was a half step.</item>
    /// </list>
    /// </summary>
    public static class TritoneResolution
    {
        /// <summary>Consonant interval classes for the contrary partial: unison/octave,
        /// minor and major third, perfect fifth, minor and major sixth.</summary>
        private static readonly bool[] Consonant =
            { true, false, false, true, true, false, false, true, true, true, false, false };

        public static TritoneResolutionResult Classify(
            IReadOnlyList<(int Pitch, int Channel)> current,
            IReadOnlyList<(int Pitch, int Channel)> next)
        {
            var best = TritoneResolutionResult.NoTritone;
            var nextSet = new HashSet<(int, int)>();
            var nextPitches = new HashSet<int>();
            foreach (var n in next)
            {
                nextSet.Add((n.Pitch, n.Channel));
                nextPitches.Add(n.Pitch);
            }

            for (int i = 0; i < current.Count; i++)
            {
                for (int k = 0; k < current.Count; k++)
                {
                    if (i == k) continue;
                    var x = current[i];   // the candidate leading tone (rises)
                    var y = current[k];   // the tone that falls
                    if ((((y.Pitch - x.Pitch) % 12) + 12) % 12 != 6) continue;

                    var found = new TritoneResolutionResult(TritoneResolutionKind.Unresolved, -1);
                    int ltPc = ((x.Pitch % 12) + 12) % 12;
                    if (nextSet.Contains((x.Pitch + 1, x.Channel))
                        && nextSet.Contains((y.Pitch - 1, y.Channel)))
                    {
                        found = new(TritoneResolutionKind.Full, ltPc);
                    }
                    else if (nextPitches.Contains(x.Pitch + 1) && nextPitches.Contains(y.Pitch - 1))
                    {
                        found = new(TritoneResolutionKind.PartialTransferred, ltPc);
                    }
                    else
                    {
                        found = Stronger(found, ContraryToConsonance(x, y, current, next));
                    }
                    best = Stronger(best, found);
                }
            }
            return best;
        }

        /// <summary>The contrary partial for tritone tones x (rising) and y (falling): x's
        /// part moves up to a pitch it did not sound before, y's part moves down likewise,
        /// and the two arrivals form a consonance.</summary>
        private static TritoneResolutionResult ContraryToConsonance(
            (int Pitch, int Channel) x, (int Pitch, int Channel) y,
            IReadOnlyList<(int Pitch, int Channel)> current,
            IReadOnlyList<(int Pitch, int Channel)> next)
        {
            var result = new TritoneResolutionResult(TritoneResolutionKind.Unresolved, -1);
            foreach (var nx in next)
            {
                if (nx.Channel != x.Channel || nx.Pitch <= x.Pitch || Sounds(current, nx)) continue;
                foreach (var ny in next)
                {
                    if (ny.Channel != y.Channel || ny.Pitch >= y.Pitch || Sounds(current, ny)) continue;
                    if (!Consonant[(((nx.Pitch - ny.Pitch) % 12) + 12) % 12]) continue;
                    int lt = nx.Pitch - x.Pitch == 1 ? ((x.Pitch % 12) + 12) % 12 : -1;
                    var r = new TritoneResolutionResult(TritoneResolutionKind.PartialContrary, lt);
                    result = Stronger(result, r);
                }
            }
            return result;
        }

        private static bool Sounds(IReadOnlyList<(int Pitch, int Channel)> slice, (int Pitch, int Channel) n)
        {
            foreach (var s in slice) if (s == n) return true;
            return false;
        }

        /// <summary>The stronger kind wins; between equal kinds, one naming a leading tone
        /// wins over one that does not.</summary>
        private static TritoneResolutionResult Stronger(TritoneResolutionResult a, TritoneResolutionResult b)
        {
            if (b.Kind != a.Kind) return b.Kind > a.Kind ? b : a;
            return a.LeadingTonePc < 0 && b.LeadingTonePc >= 0 ? b : a;
        }
    }
}
