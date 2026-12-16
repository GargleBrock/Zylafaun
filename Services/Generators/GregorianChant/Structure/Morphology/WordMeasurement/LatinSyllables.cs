using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement;

/// <summary>
/// THE SYLLABLES AND ACCENT OF A LATIN WORD BY RULE (D462 fourth amendment): what the measurement
/// reads from a chant's text to lay it against the melody's syllables. A syllable's nucleus is a
/// vowel or one of ae, oe, au; u after q (and after ng before a vowel) is a consonant, and so is i
/// before a vowel at the start of a word or between vowels. Between two nuclei one consonant goes
/// to the next syllable (x stays), of two or more the last goes on, a stop or f with l or r and
/// ch, ph, th, qu going on together. The accent: a word of two syllables on its first; of three or
/// more on the second-to-last when that syllable is heavy by its spelling (closed, a diphthong, or
/// the next syllable begins with x or z), on the third-to-last when the second-to-last ends in a
/// vowel standing before a vowel; otherwise the spelling does not settle it (null).
/// </summary>
public static class LatinSyllables
{
    private const string Vowels = "aeiouy";

    private static bool IsVowel(char c) => Vowels.IndexOf(c) >= 0;

    /// <summary>The word's letters, lower case, a to z only (accents and ligatures resolved:
    /// æ to ae, œ to oe, an accented vowel to its vowel).</summary>
    public static string Letters(string raw)
    {
        var sb = new StringBuilder();
        foreach (char c0 in (raw ?? "").Normalize(NormalizationForm.FormD).ToLowerInvariant())
        {
            char c = c0;
            if (c == 'æ') { sb.Append("ae"); continue; }
            if (c == 'œ') { sb.Append("oe"); continue; }
            if (c == 'ę') { sb.Append('e'); continue; }
            if (c >= 'a' && c <= 'z') sb.Append(c);
        }
        return sb.ToString();
    }

    private static bool IsVowelAt(string w, int i)
    {
        char c = w[i];
        if (!IsVowel(c)) return false;
        bool nextVowel = i + 1 < w.Length && IsVowel(w[i + 1]);
        if (c == 'u' && i > 0 && (w[i - 1] == 'q' || (w[i - 1] == 'g' && i >= 2 && w[i - 2] == 'n' && nextVowel))) return false;
        if (c == 'i' && nextVowel && (i == 0 || IsVowel(w[i - 1]))) return false;
        return true;
    }

    /// <summary>The word's syllables by rule; empty when it holds no vowel.</summary>
    public static string[] Syllabify(string raw)
    {
        string w = Letters(raw);
        if (w.Length == 0) return [];
        var nuclei = new List<(int Start, int End)>();
        for (int i = 0; i < w.Length; i++)
        {
            if (!IsVowelAt(w, i)) continue;
            if (nuclei.Count > 0 && nuclei[^1].End == i && nuclei[^1].End - nuclei[^1].Start == 1
                && w.Substring(i - 1, 2) is "ae" or "oe" or "au")
            {
                nuclei[^1] = (nuclei[^1].Start, i + 1);
                continue;
            }
            nuclei.Add((i, i + 1));
        }
        if (nuclei.Count == 0) return [];
        var cuts = new List<int>();
        for (int k = 0; k + 1 < nuclei.Count; k++)
        {
            int a = nuclei[k].End, b = nuclei[k + 1].Start;
            string cluster = w[a..b];
            int cut;
            if (cluster.Length == 0) cut = a;
            else if (cluster.Length == 1) cut = cluster == "x" ? b : a;
            else
            {
                string last2 = cluster[^2..];
                bool together = ("bcdgpt".Contains(last2[0]) || last2[0] == 'f') && (last2[1] == 'l' || last2[1] == 'r')
                    || last2 is "ch" or "ph" or "th" or "qu";
                cut = together ? b - 2 : b - 1;
                if (cluster == "qu") cut = a;
            }
            cuts.Add(cut);
        }
        var syllables = new List<string>();
        int from = 0;
        foreach (int c in cuts) { syllables.Add(w[from..c]); from = c; }
        syllables.Add(w[from..]);
        return [.. syllables];
    }

    /// <summary>The accented syllable counted from the word's end (1 its last, 2 the second-to-
    /// last, 3 the third-to-last) where the spelling settles it; null where it does not. A word
    /// of one syllable is accented on it.</summary>
    public static int? AccentFromEndByRule(IReadOnlyList<string> syllables)
    {
        int n = syllables.Count;
        if (n == 0 || syllables.Any(s => s.Length == 0)) return null;
        if (n == 1) return 1;
        if (n == 2) return 2;
        string p = syllables[n - 2], q = syllables[n - 1];
        char last = p[^1];
        bool closed = !IsVowel(last) && last != 'h';
        bool diphthong = p.Contains("ae", StringComparison.Ordinal) || p.Contains("oe", StringComparison.Ordinal)
            || p.Contains("au", StringComparison.Ordinal);
        bool xz = q[0] == 'x' || q[0] == 'z';
        if (closed || diphthong || xz) return 2;
        bool nextVowel = IsVowel(q[0]) && !(q[0] == 'i' && q.Length > 1 && IsVowel(q[1]));
        if (IsVowel(last) && (nextVowel || (q[0] == 'h' && q.Length > 1 && IsVowel(q[1])))) return 3;
        return null;
    }

    /// <summary>
    /// The key a word is looked up by in an accent list made from another edition: its letters
    /// with the spellings that differ between the manuscripts and the modern books made alike —
    /// j to i, v to u, y to i, k to c, ae and oe to e, ph to f, ch to h then every h dropped
    /// (michi, mihi), ti before a vowel to ci (gratia, gracia), and a doubled consonant single.
    /// </summary>
    public static string Key(string letters)
    {
        var s = new StringBuilder(letters.Length);
        foreach (char c in letters)
            s.Append(c switch { 'j' => 'i', 'v' => 'u', 'y' => 'i', 'k' => 'c', _ => c });
        string w = s.ToString().Replace("ae", "e", StringComparison.Ordinal).Replace("oe", "e", StringComparison.Ordinal)
            .Replace("ph", "f", StringComparison.Ordinal).Replace("ch", "h", StringComparison.Ordinal)
            .Replace("h", "", StringComparison.Ordinal);
        var t = new StringBuilder(w.Length);
        for (int i = 0; i < w.Length; i++)
        {
            char c = w[i];
            if (c == 't' && i + 2 < w.Length && w[i + 1] == 'i' && IsVowel(w[i + 2])) c = 'c';
            if (t.Length > 0 && t[^1] == c && !IsVowel(c)) continue;
            t.Append(c);
        }
        return t.ToString();
    }

    /// <summary>Whether <paramref name="syllable"/> carries an acute accent once decomposed (U+0301).</summary>
    internal static bool HasAcute(string syllable)
        => syllable.Normalize(NormalizationForm.FormD).IndexOf((char)0x0301) >= 0;
}
