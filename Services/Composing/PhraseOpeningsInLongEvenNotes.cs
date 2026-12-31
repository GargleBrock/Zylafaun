using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;

namespace Zylafaun.Services.Composing;

/// <summary>
/// One phrase of the plan that the sounding melody opens in long even notes, where the
/// generated voices can sing a chordal block with the melody in the place of the point of
/// imitation (ruling C169 first amendment). Every time is in the technique's search time.
/// </summary>
/// <param name="Phrase">The phrase of the plan (its index among the plan's phrases).</param>
/// <param name="MelodyStart">The melody's first note of the phrase.</param>
/// <param name="Notes">How many long even notes the melody opens the phrase with.</param>
/// <param name="NoteLength">Their one length.</param>
/// <param name="BlockStart">The first measure of the block (the phrase's first measure).</param>
/// <param name="Measures">How many measures the block takes: those the long even notes fill,
/// struck only at a measure's start or middle by every sounding note, never the phrase's last.</param>
public sealed record PhraseOpeningInLongEvenNotes(
    int Phrase, long MelodyStart, int Notes, long NoteLength, long BlockStart, int Measures);

/// <summary>
/// Ruling C169 first amendment (2026-12-05, his answer "3" to C169's question: "the use of
/// blocks should be at the discretion of the user. When a melody opens a phrase in long, even
/// notes, notify the user of that option with a checkbox for whether or not to continue to have
/// that choice"): finds the phrases of the plan that the sounding melody opens in long even
/// notes. The plan's phrases are those the technique cuts from the melody
/// (<see cref="ChantLedPlanBuilder.BuildBars"/>), so this is a pure function of the melody as
/// the search reads it, and the question put before the agent runs names the phrases the
/// composition then has.
/// </summary>
public static class PhraseOpeningsInLongEvenNotes
{
    /// <summary>The fewest notes a run of long even notes holds (the session's choice).</summary>
    public const int FewestNotes = 3;

    private static readonly long Whole = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    /// <summary>The shortest note counted long: a minim (the session's choice; a chordal block
    /// moves in whole and half notes, C156 fourth amendment).</summary>
    public static long ShortestLongNote => Whole / 2;

    /// <summary>
    /// The phrases of the plan the melody opens in long even notes.
    /// <paramref name="heard"/> is the melody as the search hears it (the plan is cut from it);
    /// <paramref name="struck"/> every note of the melody as it is struck, with its length;
    /// <paramref name="soundingAttacks"/> the moments every sounding given note is struck, the
    /// other staves' too. A phrase is offered where (a) the melody's first notes of the phrase
    /// are at least <see cref="FewestNotes"/> notes of one length, a minim or longer, each
    /// struck where the one before ends; (b) the measures they fill from the phrase's first
    /// measure, each struck by every sounding note only at its start or its middle and none
    /// of them the phrase's last, make at least a breve (the least a block is).
    /// </summary>
    public static IReadOnlyList<PhraseOpeningInLongEvenNotes> Find(
        IReadOnlyList<VoiceEvent> heard, IReadOnlyList<VoiceEvent> struck, IReadOnlyList<long> soundingAttacks,
        ModeContext mode, bool strictCadenceTest, ChantLedPlanBuilder.SoggettoLengths soggettoTones, double fullStopShare = 0, ChantLedPlanBuilder.SectionLengths? lengths = null)
    {
        var found = new List<PhraseOpeningInLongEvenNotes>();
        if (heard.Count == 0 || struck.Count == 0) return found;
        var free = ChantLedPlanBuilder.BuildFree(heard, mode, strictCadenceTest, soggettoTones, lengths: lengths);
        // C182: the plan as the technique cuts it, its full stops too; a section after a full
        // stop begins a bar later than the melody's and is not offered.
        var plan = ChantLedPlanBuilder.BuildBars(heard, mode, strictCadenceTest, soggettoTones, fullStopShare: fullStopShare, lengths: lengths);
        var notes = struck.OrderBy(e => e.StartChronons).ToList();
        var attacks = soundingAttacks.Distinct().OrderBy(t => t).ToList();

        for (int p = 0; p < plan.Phrases.Count; p++)
        {
            long planStart = (long)plan.Phrases[p].Start, planEnd = (long)plan.Phrases[p].End;
            // The melody's section the phrase was made from: the one whose first measure it is.
            int k = Enumerable.Range(0, free.Phrases.Count)
                .FirstOrDefault(i => (i == 0 ? 0 : ((long)free.Phrases[i].Start + Whole - 1) / Whole * Whole) == planStart, -1);
            if (k < 0) continue;
            long melodyStart = (long)free.Phrases[k].Start;
            // The block begins on the phrase's first measure. The melody's phrase begins on it
            // or inside the measure before (where the plan's phrase begins at the next bar line);
            // a melody that enters a measure or more after it (the piece's first phrase, where
            // the span begins before the melody) is not offered.
            if (melodyStart > planStart || melodyStart <= planStart - Whole) continue;

            int first = notes.FindIndex(e => e.StartChronons == melodyStart);
            if (first < 0) continue;
            long length = notes[first].LengthChronons;
            if (length < ShortestLongNote) continue;
            // Whole notes and longer stand on bar lines; a run of them across the bar lines is a
            // syncopation, not a declamation the voices can strike with.
            if (length >= Whole && melodyStart % Whole != 0) continue;
            int count = 1;
            while (first + count < notes.Count
                   && notes[first + count].StartChronons == notes[first + count - 1].StartChronons + length
                   && notes[first + count].LengthChronons == length)
                count++;
            if (count < FewestNotes) continue;
            long runEnd = melodyStart + count * length;

            int measures = 0;
            for (long bar = planStart; bar + Whole <= runEnd && bar + Whole < planEnd; bar += Whole)
            {
                long middle = bar + Whole / 2;
                if (attacks.Any(t => t >= bar && t < bar + Whole && t != bar && t != middle)) break;
                measures++;
            }
            if (measures * Whole < Generators.Counterpoint.Texture.ChordalBlockPlanner.MinimumChronons) continue;
            found.Add(new PhraseOpeningInLongEvenNotes(p, melodyStart, count, length, planStart, measures));
        }
        return found;
    }
}
