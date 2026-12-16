using System;
using System.Collections.Generic;

namespace Zylafaun.Services.Generators.GregorianChant.Grammar;

/// <summary>
/// D502 second amendment (2026-11-15, his words: "oscillations in a voice should be penalized
/// if there are oscillations in its past measure"). An oscillation here is an unbroken run of
/// at least <see cref="MinNotes"/> notes going back and forth between two pitches (a b a b),
/// counted as <see cref="AlternationLimit"/> counts it. A word that makes one beginning within
/// <see cref="WindowNotes"/> notes after the end of an earlier one in its phrase is penalized:
/// it is kept only with the chance <see cref="KeepChance"/>, otherwise made again.
/// <para>MEASURED (Cantus Database folder, phrases between the marks written between notes, mostly
/// the manuscript's staff-line ends: D295 first amendment; not measured again): real chant does not
/// avoid a second oscillation soon after one; it is MORE likely there (four notes or more,
/// within eight notes: 1.37 times as likely after an oscillation as after any note; antiphons
/// 1.13). The generator, before this rule, made it 1.78 times as likely (12 stored recipes x 40
/// seeds); with the keep chance 0.65 it makes it 1.44 (within six notes 1.37, corpus 1.44), the
/// whole corpus's level (the session's choice of target; 0.5 gives 1.19, near the antiphons').</para>
/// <para>The session's choices, his to change: four notes or more, since a three-note a b a is
/// a neighbour note and the generator already matches the corpus there; "its past measure" is
/// the eight notes sounded before, because pitches are chosen before the rhythm and bar lines
/// exist (eight ordinary quavers fill a 4/4 bar of the Pseudo-metric rhythm); the phrase is the
/// scope, as for the limit.</para>
/// </summary>
public static class OscillationSpacing
{
    /// <summary>The shortest run that counts as an oscillation for this rule, in notes.</summary>
    public const int MinNotes = 4;

    /// <summary>How many notes back "its past measure" reaches.</summary>
    public const int WindowNotes = 8;

    /// <summary>The chance a word that crowds an oscillation onto an earlier one is kept;
    /// calibrated against the corpus (see the class remarks).</summary>
    public const double KeepChance = 0.65;

    /// <summary>
    /// True when <paramref name="word"/>, after <paramref name="preceding"/> (the notes already
    /// sounded in the phrase), makes an oscillation of at least <see cref="MinNotes"/> notes
    /// (one the preceding notes alone did not already hold) that begins within
    /// <see cref="WindowNotes"/> notes after the end of an earlier oscillation of that length.
    /// </summary>
    public static bool Crowds(IReadOnlyList<int>? preceding, IReadOnlyList<int> word)
    {
        if (word.Count == 0) return false;
        int before = preceding?.Count ?? 0;
        var line = new List<int>(before + word.Count);
        if (preceding is not null) line.AddRange(preceding);
        line.AddRange(word);
        var runs = Runs(line);
        for (int k = 0; k < runs.Count; k++)
        {
            var (start, end) = runs[k];
            if (end < before) continue;                       // wholly in the preceding notes
            if (before - start >= MinNotes) continue;         // already an oscillation before the word
            for (int j = 0; j < k; j++)
                if (runs[j].End <= start && start - runs[j].End <= WindowNotes) return true;
        }
        return false;
    }

    /// <summary>The maximal oscillations of at least <see cref="MinNotes"/> notes, as (first
    /// note, last note) indices; a repeated note or a third pitch ends one.</summary>
    internal static List<(int Start, int End)> Runs(IReadOnlyList<int> notes)
    {
        var runs = new List<(int, int)>();
        if (notes.Count < 2) return runs;
        int run = 1, runStart = 0;
        void Emit(int end) { if (end - runStart + 1 >= MinNotes) runs.Add((runStart, end)); }
        for (int i = 1; i < notes.Count; i++)
        {
            if (notes[i] == notes[i - 1]) { Emit(i - 1); run = 1; runStart = i; }
            else if (i >= 2 && run >= 2 && notes[i] == notes[i - 2]) run++;
            else { Emit(i - 1); run = 2; runStart = i - 1; }
        }
        Emit(notes.Count - 1);
        return runs;
    }
}
