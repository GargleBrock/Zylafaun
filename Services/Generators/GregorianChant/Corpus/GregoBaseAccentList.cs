using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement;

namespace Zylafaun.Services.Generators.GregorianChant.Corpus;

/// <summary>
/// THE ACCENTS PRINTED IN THE SOLESMES BOOKS, as the GregoBase corpus transcribes them (D462
/// fourth amendment): every word of three syllables or more whose accented vowel the book marks
/// (Ju-rá-vi, cu-sto-dí-re), counted by its look-up key (<see cref="LatinSyllables.Key"/>), its
/// syllable count and its accented syllable counted from the end. A development input of the
/// word-library measurement only, like the Cantus Database folder: it lives outside every tree
/// (<see cref="DefaultPath"/>, the release v0.4 of github.com/bacor/gregobasecorpus, CC0), is
/// never in git and never shipped, and <see cref="TryLoad"/> returns null where it is absent.
/// </summary>
public sealed class GregoBaseAccentList
{
    public const string EnvironmentVariable = "ZYLAFAUN_GREGOBASE_CORPUS";
    public const string DefaultPath = @"E:\ZylaphonX\Corpora\GregoBase\v0.4";

    /// <summary>The share of a key's marked words that must agree on one accent for the list to
    /// settle it; [DESIGNER].</summary>
    public const double Agreement = 0.8;

    private readonly Dictionary<(string Key, int Syllables), Dictionary<int, int>> _counts;

    private GregoBaseAccentList(Dictionary<(string, int), Dictionary<int, int>> counts, string source, int files, int words)
    {
        _counts = counts;
        Source = source;
        Files = files;
        MarkedWords = words;
    }

    /// <summary>The folder read, in plain words.</summary>
    public string Source { get; }

    public int Files { get; }

    /// <summary>The words of three syllables or more with one accent marked.</summary>
    public int MarkedWords { get; }

    /// <summary>The distinct words (key and syllable count) in the list.</summary>
    public int DistinctWords => _counts.Count;

    public static string ResolveFolder()
    {
        var v = Environment.GetEnvironmentVariable(EnvironmentVariable);
        return string.IsNullOrWhiteSpace(v) ? DefaultPath : v.Trim();
    }

    /// <summary>The list read from the corpus's gabc files, or null where the folder is absent.</summary>
    public static GregoBaseAccentList? TryLoad(string? folder = null)
    {
        string root = folder ?? ResolveFolder();
        string gabc = Path.Combine(root, "gabc");
        if (!Directory.Exists(gabc)) return null;
        var counts = new Dictionary<(string, int), Dictionary<int, int>>();
        int files = 0, words = 0;
        foreach (var path in Directory.EnumerateFiles(gabc, "*.gabc").Order(StringComparer.Ordinal))
        {
            files++;
            foreach (var syllables in WordsOf(File.ReadAllText(path, Encoding.UTF8)))
            {
                if (syllables.Count < 3) continue;
                var marked = Enumerable.Range(0, syllables.Count).Where(i => LatinSyllables.HasAcute(syllables[i])).ToList();
                if (marked.Count != 1) continue;
                string letters = string.Concat(syllables.Select(LatinSyllables.Letters));
                if (letters.Length == 0) continue;
                var key = (LatinSyllables.Key(letters), syllables.Count);
                if (!counts.TryGetValue(key, out var byAccent)) counts[key] = byAccent = new Dictionary<int, int>();
                int fromEnd = syllables.Count - marked[0];
                byAccent[fromEnd] = byAccent.GetValueOrDefault(fromEnd) + 1;
                words++;
            }
        }
        return new GregoBaseAccentList(counts, $"the GregoBase corpus (github.com/bacor/gregobasecorpus, {files} gabc files)", files, words);
    }

    /// <summary>The accented syllable counted from the end for a word of these letters and this
    /// many syllables, where the books mark it and agree on it; null otherwise.</summary>
    public int? AccentFromEnd(string letters, int syllables)
    {
        if (!_counts.TryGetValue((LatinSyllables.Key(letters), syllables), out var byAccent)) return null;
        int total = byAccent.Values.Sum();
        var best = byAccent.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key).First();
        return best.Value >= Agreement * total ? best.Key : null;
    }

    private static readonly Regex DroppedTags = new(@"<(i|sp|v|alt|eu|nlba|pr|clear)>.*?</\1>", RegexOptions.Compiled | RegexOptions.Singleline);
    private static readonly Regex AnyTag = new(@"</?[a-z]*>", RegexOptions.Compiled);
    private static readonly Regex Bracketed = new(@"\[[^\]]*\]", RegexOptions.Compiled);

    /// <summary>
    /// The words of one gabc file, each as its syllables: the text before each bracketed note
    /// group is one syllable, a space in it begins a new word; the header (before the line
    /// "%%"), the markup the books print apart from the sung text (italic rubrics, special signs,
    /// text above the staff), translations in square brackets and an empty group's text are
    /// left out.
    /// </summary>
    internal static IEnumerable<List<string>> WordsOf(string gabc)
    {
        int body = gabc.IndexOf("%%", StringComparison.Ordinal);
        string text = body >= 0 ? gabc[(body + 2)..] : gabc;
        var current = new List<string>();
        int i = 0;
        while (i < text.Length)
        {
            int open = text.IndexOf('(', i);
            if (open < 0) break;
            string chunk = text[i..open];
            int close = text.IndexOf(')', open + 1);
            i = close < 0 ? text.Length : close + 1;
            chunk = DroppedTags.Replace(chunk, " ");
            chunk = AnyTag.Replace(chunk, "");
            chunk = Bracketed.Replace(chunk, " ");
            chunk = chunk.Replace("{", "", StringComparison.Ordinal).Replace("}", "", StringComparison.Ordinal);
            // a space (or a line break) begins a new word
            var parts = chunk.Split([' ', '\t', '\r', '\n'], StringSplitOptions.None);
            for (int p = 0; p < parts.Length; p++)
            {
                if (p > 0 && current.Count > 0)
                {
                    yield return current;
                    current = [];
                }
                string kept = new([.. parts[p].Normalize(NormalizationForm.FormD)
                    .Where(c => char.IsLetter(c) || c == (char)0x0301)]);
                if (LatinSyllables.Letters(kept).Length > 0) current.Add(kept.Normalize(NormalizationForm.FormC));
            }
        }
        if (current.Count > 0) yield return current;
    }
}
