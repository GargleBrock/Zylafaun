using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Zylafaun.Services.Generators.GregorianChant.Grammar;

/// <summary>
/// D502 (2026-11-14, his words at the opening of the piece "asdf5", where an Initium word
/// F E F E met a recitation word F E F F F and the line ran F E F E F E F: "The oscillation
/// that starts the piece goes on one too long"). An OSCILLATION is an unbroken run of notes
/// going back and forth between the same two pitches (a b a b ...), counted as the notes
/// sound, a struck repeat counted each time it is struck. Within a phrase it may run at most
/// <see cref="MaxNotes"/> notes (a b a b a b), across word joins as well as inside a word. A
/// repeated note, a third pitch or a rest ends it.
/// <para>D502 first amendment (2026-11-15, his "six" after the corpus measurement): the limit
/// was five; the Cantus corpus runs past five about 1.3 times in 1,000 notes, three quarters of
/// those six notes long, and a limit of six comes nearest it.</para>
/// </summary>
public static class AlternationLimit
{
    /// <summary>The longest oscillation allowed, in notes.</summary>
    public const int MaxNotes = 6;

    /// <summary>How many times a word that carries an oscillation past the limit is made again
    /// before it is kept as it stands; [DESIGNER].</summary>
    public const int Redraws = 12;

    /// <summary>The length in notes of the longest oscillation in <paramref name="notes"/>
    /// (2 for any two different neighbouring notes; 0 or 1 for fewer).</summary>
    public static int Longest(IReadOnlyList<int> notes) => LongestEndingAtOrAfter(notes, 0);

    /// <summary>
    /// True when the line made of <paramref name="preceding"/> (the notes already sounded in
    /// the phrase) followed by <paramref name="word"/> holds an oscillation longer than
    /// <see cref="MaxNotes"/> that reaches into the word — one lying wholly in the preceding
    /// notes is not this word's to answer for.
    /// </summary>
    public static bool Breaks(IReadOnlyList<int>? preceding, IReadOnlyList<int> word)
    {
        if (word.Count == 0) return false;
        int before = preceding?.Count ?? 0;
        // Only the last MaxNotes preceding notes can belong to a run the word lengthens past the limit.
        int skip = Math.Max(0, before - MaxNotes);
        var joined = new List<int>(before - skip + word.Count);
        for (int i = skip; i < before; i++) joined.Add(preceding![i]);
        joined.AddRange(word);
        return LongestEndingAtOrAfter(joined, before - skip) > MaxNotes;
    }

    /// <summary>The notes of a word as they sound: each degree once, or as many times as its
    /// repercussion count strikes it.</summary>
    public static List<int> Sounding(ImmutableArray<int> degrees, ImmutableArray<int> repercussionCounts)
    {
        var sounding = new List<int>(degrees.IsDefaultOrEmpty ? 0 : degrees.Length);
        if (degrees.IsDefaultOrEmpty) return sounding;
        for (int i = 0; i < degrees.Length; i++)
        {
            int strikes = !repercussionCounts.IsDefaultOrEmpty && i < repercussionCounts.Length && repercussionCounts[i] > 1
                ? repercussionCounts[i]
                : 1;
            for (int k = 0; k < strikes; k++) sounding.Add(degrees[i]);
        }
        return sounding;
    }

    private static int LongestEndingAtOrAfter(IReadOnlyList<int> notes, int from)
    {
        int longest = 0, run = notes.Count > 0 ? 1 : 0;
        for (int i = 1; i < notes.Count; i++)
        {
            if (notes[i] == notes[i - 1]) run = 1;
            else if (i >= 2 && run >= 2 && notes[i] == notes[i - 2]) run++;
            else run = 2;
            if (i >= from && run > longest) longest = run;
        }
        if (notes.Count == 1 && from == 0) longest = 1;
        return longest;
    }
}
