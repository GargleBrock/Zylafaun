using System;
using System.Collections.Generic;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant;

/// <summary>
/// The cadence approach across the words of a phrase (D434 first amendment, his "1b.
/// Yes."): the "never shorter" rule of <see cref="CadenceApproachSlowing"/> reaching back
/// over word joins, and the thesis broadening set by each phrase's rhythmic arsis–thesis
/// dial. Worked out before a unit is emitted, from each word's own lengths, and handed back
/// as the lengths each word is to take (<see cref="SchematicProcessor.DurationOverride"/>).
///
/// <para>The approach stays inside its phrase. It begins after a hole (an emptied word
/// slot, which sounds as a rest), after the lengthened last sounding of a repercussion
/// run (D278), and after an earlier cadence note. The breath marks placed later between
/// words are not seen here.</para>
/// </summary>
public static class PhraseCadenceApproach
{
    /// <summary>
    /// For each word of <paramref name="unit"/>: the note lengths it is to take, or null
    /// where its own lengths stand. <paramref name="realize"/> makes one word's output
    /// exactly as the emission will (null for a hole); <paramref name="grid"/> is the
    /// rhythm's grid (<see cref="CadenceApproachSlowing.GridFor"/>).
    ///
    /// <para>D443 tenth amendment: given <paramref name="tempoFactors"/> (Pseudo-metric), every
    /// word keeps its own lengths and the arsis and the thesis go to the tempo instead — the
    /// shaping is worked out with no grid, and each note it changes is written to
    /// <paramref name="tempoFactors"/> as its speed, drawn length over shaped length
    /// (<see cref="ChantTempoCurve"/>).</para>
    /// </summary>
    public static ulong[]?[] Plan(
        ChantMelodyGenerator.ChantUnitResult unit,
        Func<int, SchematicProcessorOutput?> realize,
        ulong grid,
        IDictionary<NoteTempoKey, double>? tempoFactors = null)
    {
        ArgumentNullException.ThrowIfNull(unit);
        ArgumentNullException.ThrowIfNull(realize);

        int wordCount = unit.Words.Count;
        var planned = new ulong[]?[wordCount];
        if (wordCount == 0)
            return planned;

        IReadOnlyList<int> starts = unit.PhraseStartIndices is { Count: > 0 } ps ? ps : new[] { 0 };
        for (int p = 0; p < starts.Count; p++)
        {
            int first = Math.Max(0, starts[p]);
            int last = p + 1 < starts.Count ? starts[p + 1] - 1 : wordCount - 1;
            if (last < first || first >= wordCount)
                continue;
            double thesis = unit.PhraseThesis is { } pt && p < pt.Count ? pt[p] : 0.0;
            double arsis = unit.PhraseArsis is { } pa && p < pa.Count ? pa[p] : 0.0;
            var strengths = unit.PhraseArsisStrengths is { } ps2 && p < ps2.Count
                ? ps2[p] : CadenceApproachSlowing.ArsisStrengths.Default;
            PlanPhrase(unit, first, Math.Min(last, wordCount - 1), thesis, arsis, strengths, realize, grid, planned, tempoFactors);
        }
        return planned;
    }

    /// <summary>
    /// The arsis urgency and Thesis Ritardando amounts of the phrase holding word
    /// <paramref name="word"/> (D443 and its second amendment), for the Solesmes rhythm's
    /// shaping by melodic direction. 0 and 0 where the unit carries no amounts.
    /// </summary>
    public static (double Arsis, double Thesis) BreathOfWord(ChantMelodyGenerator.ChantUnitResult unit, int word)
    {
        ArgumentNullException.ThrowIfNull(unit);
        int phrase = 0;
        if (unit.PhraseStartIndices is { Count: > 0 } starts)
            for (int p = 0; p < starts.Count; p++)
                if (starts[p] <= word) phrase = p;
        double arsis = unit.PhraseArsis is { } pa && phrase < pa.Count ? pa[phrase] : 0.0;
        double thesis = unit.PhraseThesis is { } pt && phrase < pt.Count ? pt[phrase] : 0.0;
        return (arsis, thesis);
    }

    /// <summary>
    /// True for the word kinds that are melismas (D443 fifth amendment): the Cauda, the Internal
    /// Melisma and the Terminal Melisma Appendage. A generated chant carries no syllables, so a
    /// melisma is known by its word kind (measured 2026-11-06: every word of 6667 is marked
    /// semi-ornate, and the Cauda holds 28% of its notes).
    /// </summary>
    public static bool IsMelisma(MelodicSegmentKind kind) => kind is MelodicSegmentKind.Cauda
        or MelodicSegmentKind.InternalMelisma or MelodicSegmentKind.TerminalMelismaAppendage;

    private static void PlanPhrase(
        ChantMelodyGenerator.ChantUnitResult unit, int first, int last, double thesis, double arsis,
        CadenceApproachSlowing.ArsisStrengths strengths, Func<int, SchematicProcessorOutput?> realize,
        ulong grid, ulong[]?[] planned, IDictionary<NoteTempoKey, double>? tempoFactors)
    {
        var durations = new List<ulong>();
        var keys = new List<NoteTempoKey?>();
        var pitches = new List<int>();
        var flags = new List<ChantNoteFlags>();
        var melisma = new List<bool>();
        var startsAfter = new List<bool>();
        var spans = new List<(int Word, int Start, int Count)>();

        for (int w = first; w <= last; w++)
        {
            if (unit.Words[w].IsRest)
            {
                // A hole sounds as a rest: the next approach begins after it.
                if (startsAfter.Count > 0)
                    startsAfter[^1] = true;
                continue;
            }
            var output = realize(w);
            if (output is null || output.Entries.IsDefaultOrEmpty)
                continue;

            int count = output.Entries.Length;
            spans.Add((w, durations.Count, count));
            bool hasFlags = output.NoteFlags.Length == count;
            bool hasStops = output.ApproachStartsAfter.Length == count;
            bool isMelisma = IsMelisma(unit.Words[w].Segment);
            for (int i = 0; i < count; i++)
            {
                melisma.Add(isMelisma);
                durations.Add(output.Entries[i].ChrononDuration);
                keys.Add(output.Entries[i].IsRest ? null : NoteTempoKey.Of(output.Entries[i].ProgenitorLink));
                pitches.Add(output.Entries[i].IsRest ? TimedPitchEntry.RestPitch : output.Entries[i].MidiPitch);
                flags.Add(hasFlags ? output.NoteFlags[i] : ChantNoteFlags.None);
                startsAfter.Add(hasStops && output.ApproachStartsAfter[i]);
            }
        }
        if (spans.Count == 0)
            return;

        // D443 eighth amendment (his "yes" 2026-11-11 to: "we have the words. Can we figure out
        // from them where the accelerando should end and the ritardando begin?"): the THESIS is
        // the word that carries a cadence mark — its approach (the ritardando, and the notes kept
        // from quickening) begins no earlier than that word's first note, and never more than
        // eight notes before the mark; the ARSIS runs through the words before it. So an approach
        // begins after every word's last note. An Initium's mark inside the phrase starts no
        // thesis: an initium is arsis. A phrase ending on a recitation word keeps its thesis there.
        int lastSounding = pitches.FindLastIndex(p => p >= 0);
        foreach (var (word, start, count) in spans)
        {
            int end = start + count - 1;
            startsAfter[end] = true;
            if (unit.Words[word].Segment == MelodicSegmentKind.Initium)
                for (int i = start; i <= end; i++)
                    if (i < lastSounding && CadenceApproachSlowing.IsCadenceMark(flags[i]))
                        flags[i] &= ~CadenceApproachSlowing.CadenceMarks;
        }

        var made = durations.ToArray();
        // D443 tenth amendment: under Pseudo-metric the shaping is worked out with no grid and
        // played through the tempo; the words keep the lengths the rhythm drew.
        if (tempoFactors is not null)
            grid = 1;
        // D443 seventh amendment: the ritardando's depth, from the phrase's breath.
        CadenceApproachSlowing.Apply(made, flags, grid, startsAfter, thesis, depth: strengths.RitardandoDepth);
        // D443 fifth amendment: the arsis read from the shape of the notes — each recitation
        // quickens (a step away and back slows a little, and recovers), a phrase opening into a
        // recitation at full strength with its first notes a little slow, a melodic opening
        // weaker, and every rise of a melisma quickening to an eased top and slowing as it
        // descends; outside every cadence approach.
        if (arsis > 0.0)
            CadenceApproachSlowing.Arsis(made, pitches, flags, melisma, arsis, strengths, grid, startsAfter);

        if (tempoFactors is not null)
        {
            for (int i = 0; i < made.Length; i++)
                if (pitches[i] >= 0 && made[i] > 0 && made[i] != durations[i] && keys[i] is { } key)
                    tempoFactors[key] = (double)durations[i] / made[i];
            return;
        }

        foreach (var (word, start, count) in spans)
        {
            bool changed = false;
            for (int i = 0; i < count && !changed; i++)
                changed = made[start + i] != durations[start + i];
            if (changed)
                planned[word] = made.AsSpan(start, count).ToArray();
        }
    }
}
