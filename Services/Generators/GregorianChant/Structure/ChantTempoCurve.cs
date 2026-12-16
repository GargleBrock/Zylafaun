using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Curves;
using Zylafaun.Models.Resources.Melodies;

namespace Zylafaun.Services.Generators.GregorianChant.Structure;

/// <summary>
/// One generated note, as the arsis–thesis tempo plan knows it: the word schematic that made it,
/// its place in that word, and which strike of a repeated note it is. A note split at a bar line
/// keeps the same key in both halves.
/// </summary>
public readonly record struct NoteTempoKey(Guid SchematicId, int EntryIndex, int AttackSubIndex)
{
    /// <summary>The key of a note carrying <paramref name="link"/>; null for none.</summary>
    public static NoteTempoKey? Of(ProgenitorLink? link)
        => link is { } l && l.SchematicId != Guid.Empty ? new NoteTempoKey(l.SchematicId, l.EntryIndex, l.AttackSubIndex) : null;

    /// <summary>The key of a generated note event; null for any other event or a note with no provenance.</summary>
    public static NoteTempoKey? Of(ChannelEvent evt) => evt switch
    {
        ZyNote n => Of(n.ProgenitorLink),
        ZyAMNote a => Of(a.ProgenitorLink),
        _ => null,
    };
}

/// <summary>
/// D443 tenth amendment (his words 2026-11-12: "the pseudometric rhythm doesn't get this
/// treatment. Instead, it should modulate the tempo to achieve the same ends"): under
/// Pseudo-metric the arsis and the thesis leave the written lengths as the rhythm drew them and
/// play through the TEMPO instead. Each note's SPEED is its drawn length over the length the
/// arsis–thesis shaping would give it (above 1 quicker, below 1 slower); this builds the
/// asset's tempo curve from those speeds — the tempo the piano roll's playback follows and its
/// tempo lane shows.
///
/// <para>The curve holds each note's tempo through the note and steps to the next in the note's
/// last thirty-second (the playback reads the curve every thirty-second). Positions are counted
/// the way the asset's tempo lane counts them: whole-note bars of four crotchets, whatever the
/// piece's time signature (<c>ChannelSetHost</c>'s shadow composition).</para>
///
/// <para>D519 second amendment (his order 2026-12-07: "we want the tempo slider to give a range
/// of milliseconds per crochet"): the Crotchet slider is how long a WRITTEN crotchet lasts, and
/// the curve keeps it: each note's tempo is the written tempo × its speed × one factor, chosen
/// so that the chant's crotchets last the slider's length on average (rests and unshaped notes
/// counted, at speed 1). Every tempo is held within the slider's own range: no crotchet longer
/// than 800 ms (75 BPM, the thirteenth amendment's floor) and none quicker than the Tempo lane's
/// top, 208 BPM (ruling 2026-07-17); where that holds a tempo, the factor is found again so the
/// average stays. This replaces the twelfth amendment's quaver rule and the fourteenth's 500 ms
/// top, which set every chant between 150 and 208 crotchets a minute whatever the slider said.</para>
/// </summary>
public static class ChantTempoCurve
{
    /// <summary>The playback's sampling step and the length of each step between tempos: a thirty-second.</summary>
    private const ulong Step = ChrononTime.CHRONONS_PER_QUARTER_NOTE / 8;

    /// <summary>The slowest tempo a tempo-shaped chant may reach, in crotchets a minute: a crotchet
    /// of 800 ms, the Crotchet slider's longest (D443 thirteenth amendment).</summary>
    public static double SlowestBpm => 60000.0 / ChantTempo.MaximumCrotchetMilliseconds;

    /// <summary>
    /// True where the arsis and the thesis play through the tempo rather than the lengths: the
    /// Pseudo-metric rhythm (the fixed-value path on its eighth grid, not Free Metric).
    /// </summary>
    public static bool ShapesByTempo(RhythmApproach approach, RhythmRealizationParameters pseudoMetric)
        => approach == RhythmApproach.PseudoMetric && pseudoMetric is not null
           && pseudoMetric.PseudoMetric && !pseudoMetric.IsFreeMetric;

    /// <summary>The speed the emission's tempo plan gives <paramref name="evt"/>; 1 for a note it does not shape.</summary>
    public static double SpeedOf(SurfaceEmission emission, ChannelEvent evt)
    {
        if (emission.NoteTempoFactors.IsEmpty) return 1.0;
        return NoteTempoKey.Of(evt) is { } key && emission.NoteTempoFactors.TryGetValue(key, out double speed) ? speed : 1.0;
    }

    /// <summary>The Tempo lane's top, in crotchets a minute (ruling 2026-07-17).</summary>
    public const double TempoLaneTopBpm = 208.0;

    /// <summary>
    /// The tempo written on a piece whose emissions are written at <paramref name="lengthFactor"/>
    /// times their drawn length. D519 second amendment: the Crotchet slider's tempo in every case,
    /// the written crotchet lasting the slider's length; where the piece is written longer than
    /// drawn (Pseudo-metric) it is held at the Tempo lane's top, 208, which the Pseudo-metric
    /// page's slider does not pass (<see cref="ChantTempo.PseudoMetricMinimumCrotchetMilliseconds"/>).
    /// </summary>
    public static int WrittenTempoBpm(int lengthFactor)
        => lengthFactor <= 1
            ? ChantTempo.WrittenTempoBpm
            : (int)Math.Round(Math.Min(TempoLaneTopBpm, ChantTempo.QuartersPerMinute));

    /// <summary>The length factor of a piece's emissions (D519): the first emission's.</summary>
    public static int LengthFactorOf(IReadOnlyList<SurfaceEmission> emissions)
        => emissions.Count > 0 ? Math.Max(1, emissions[0].LengthFactor) : 1;

    /// <summary>
    /// The asset's tempo curve from the shaped notes (absolute start, length, speed) of a piece
    /// <paramref name="totalChronons"/> long written at <paramref name="writtenBpm"/>; null when
    /// no note is shaped (the asset then plays at its written tempo, as before).
    /// </summary>
    public static MelodyFunctionCurve? Build(
        IEnumerable<(ulong Start, ulong Length, double Speed)> notes, ulong totalChronons, double writtenBpm)
    {
        var sung = notes.Where(n => n.Length > 0 && double.IsFinite(n.Speed) && n.Speed > 0).ToList();
        var shaped = sung.Where(n => Math.Abs(n.Speed - 1.0) > 1e-9).OrderBy(n => n.Start).ToList();
        if (shaped.Count == 0 || totalChronons == 0)
            return null;

        // Runs of one tempo over [0, total): the shaped notes, the written tempo between them.
        var runs = new List<(ulong Start, ulong End, double Speed)>();
        ulong at = 0;
        foreach (var (start, length, speed) in shaped)
        {
            if (start < at) continue;   // overlapping (should not happen in a monophonic line)
            if (start > at) Add(runs, at, start, 1.0);
            ulong end = Math.Min(totalChronons, start + length);
            if (end <= start) continue;
            Add(runs, start, end, speed);
            at = end;
        }
        if (at < totalChronons) Add(runs, at, totalChronons, 1.0);

        int measures = (int)Math.Max(1, (totalChronons + ChrononTime.CHRONONS_PER_WHOLE_NOTE - 1) / ChrononTime.CHRONONS_PER_WHOLE_NOTE);
        var domain = new MeasureSpanEx(StartPositionEx.Create(1, 1), StartPositionEx.Create(measures + 1, 1));
        // D519 second amendment: the chant's crotchets last the slider's length on average.
        var tempos = TemposOf(runs, Math.Min(writtenBpm, TempoLaneTopBpm), SlowestBpm, TempoLaneTopBpm);

        var anchors = new List<MeteredAnchor>();
        for (int i = 0; i < runs.Count; i++)
        {
            var (start, end, _) = runs[i];
            double y = Composition.CurveYFromTempoBpm(tempos[i]);
            anchors.Add(new MeteredAnchor(PositionOf(start), y));
            if (end - start > Step)
                anchors.Add(new MeteredAnchor(PositionOf(end - Step), y));
        }
        anchors.Add(new MeteredAnchor(domain.End, Composition.CurveYFromTempoBpm(tempos[^1])));

        var segments = Enumerable.Repeat(new SegmentDef(CurveSegmentKind.Linear, new LinearParams()), anchors.Count - 1);
        var curve = new PiecewiseCurve(domain, anchors, segments) { Title = "Tempo" };
        return new MelodyFunctionCurve(Composition.TempoCurveName, curve);
    }

    /// <summary>
    /// D519 second amendment: each run's tempo, its speed × <paramref name="averageBpm"/> × one
    /// factor, held within <paramref name="slowestBpm"/>..<paramref name="quickestBpm"/>; the
    /// factor is chosen so the runs' crotchets last, on average over their length, what a crotchet
    /// lasts at <paramref name="averageBpm"/>. Where a held tempo keeps the average from being
    /// reached (every run held), the runs stay as near it as the limits allow.
    /// </summary>
    internal static double[] TemposOf(IReadOnlyList<(ulong Start, ulong End, double Speed)> runs,
        double averageBpm, double slowestBpm, double quickestBpm)
    {
        var tempos = new double[runs.Count];
        if (runs.Count == 0) return tempos;
        averageBpm = Math.Clamp(averageBpm, slowestBpm, quickestBpm);
        double wanted = runs.Sum(r => (double)(r.End - r.Start)) / averageBpm;
        double Tempo(int i, double factor) => Math.Clamp(averageBpm * runs[i].Speed * factor, slowestBpm, quickestBpm);
        double Time(double factor)
        {
            double time = 0;
            for (int i = 0; i < runs.Count; i++) time += (runs[i].End - runs[i].Start) / Tempo(i, factor);
            return time;
        }
        // The time falls as the factor grows; halve the interval (on a ratio scale) until exact.
        double low = 1e-4, high = 1e4;
        for (int pass = 0; pass < 200; pass++)
        {
            double middle = Math.Sqrt(low * high);
            if (Time(middle) > wanted) low = middle; else high = middle;
        }
        double found = Math.Sqrt(low * high);
        for (int i = 0; i < runs.Count; i++) tempos[i] = Tempo(i, found);
        return tempos;
    }

    private static void Add(List<(ulong Start, ulong End, double Speed)> runs, ulong start, ulong end, double speed)
    {
        if (end <= start) return;
        if (runs.Count > 0 && runs[^1].End == start && Math.Abs(runs[^1].Speed - speed) < 1e-9)
            runs[^1] = (runs[^1].Start, end, speed);
        else
            runs.Add((start, end, speed));
    }

    /// <summary>
    /// A chronon position on the asset tempo lane's grid: whole-note bars, crotchet beats, the
    /// rest a fraction of a crotchet (exact to a sixty-fourth of it, else the nearest).
    /// </summary>
    internal static StartPositionEx PositionOf(ulong chronons)
    {
        ulong whole = ChrononTime.CHRONONS_PER_WHOLE_NOTE, quarter = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        int measure = (int)(chronons / whole) + 1;
        ulong rem = chronons % whole;
        int beat = (int)(rem / quarter) + 1;
        ulong into = rem % quarter;
        if (into == 0) return StartPositionEx.Create(measure, beat);
        foreach (int den in new[] { 2, 4, 8, 16, 32, 64 })
            if (into * (ulong)den % quarter == 0)
                return StartPositionEx.Create(measure, beat, (int)(into * (ulong)den / quarter), den);
        int num = (int)Math.Min(63, Math.Round(into * 64.0 / quarter));
        return StartPositionEx.Create(measure, beat, num, 64);
    }
}
