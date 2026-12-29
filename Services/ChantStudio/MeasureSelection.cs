using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.ViewModels.ChantStudio;

namespace Zylafaun.Services.ChantStudio;

/// <summary>Which measures of a generated antiphon make the piece (ruling C215).</summary>
public enum MeasuresTaken
{
    /// <summary>All of them.</summary>
    All,
    /// <summary>From the first measure forward until the number asked for is filled.</summary>
    FromTheFirst,
    /// <summary>From the last measure backward until the number asked for is filled.</summary>
    FromTheLast,
    /// <summary>From both ends, a measure from each in turn, the first measure first, until
    /// they meet in the middle.</summary>
    FromBothEnds,
}

/// <summary>
/// The length asked for in the chant studio's Msrs box (ruling C215): how many measures, and
/// which measures of the generated antiphon fill them. On the suite and in its recipe, so a
/// piece opened again is the same piece.
/// </summary>
public sealed record WantedMeasures(int Count, MeasuresTaken Taken = MeasuresTaken.All);

/// <summary>
/// The measures of a generated antiphon that make the piece, and where each stands in it
/// (ruling C215). No note changes its length for the number's sake (C1): the cuts are made at
/// bar lines, and only a note held across a cut is shortened, to that bar line.
/// </summary>
public sealed class MeasureSelection
{
    private readonly (ulong From, ulong To, ulong NewFrom)[] _spans;

    /// <summary>How many measures the piece has.</summary>
    public int Count { get; }

    /// <summary>How many of them are taken from the front, and how many from the end.</summary>
    public (int FromTheFirst, int FromTheLast) Parts { get; }

    private MeasureSelection(int front, int back, int generated, ulong barWidth)
    {
        Count = front + back;
        Parts = (front, back);
        var spans = new List<(ulong, ulong, ulong)>(2);
        if (front > 0) spans.Add((0, (ulong)front * barWidth, 0));
        if (back > 0) spans.Add(((ulong)(generated - back) * barWidth, (ulong)generated * barWidth, (ulong)front * barWidth));
        _spans = spans.ToArray();
    }

    /// <summary>
    /// The selection for a piece of <paramref name="generated"/> measures; null when all of them
    /// are taken, or when the piece is no longer than the number asked for.
    /// </summary>
    public static MeasureSelection? Of(WantedMeasures? wanted, int generated, ulong barWidth)
    {
        if (wanted is null || wanted.Taken == MeasuresTaken.All || barWidth == 0
            || wanted.Count < 1 || wanted.Count >= generated)
            return null;
        return wanted.Taken switch
        {
            MeasuresTaken.FromTheFirst => new MeasureSelection(wanted.Count, 0, generated, barWidth),
            MeasuresTaken.FromTheLast => new MeasureSelection(0, wanted.Count, generated, barWidth),
            _ => new MeasureSelection((wanted.Count + 1) / 2, wanted.Count / 2, generated, barWidth),
        };
    }

    /// <summary>
    /// The selection for the suite's piece: only a suite that is one antiphon has one
    /// (<see cref="AntiphonLength.IsOneAntiphon"/>); with a second unit the piece is whole.
    /// </summary>
    public static MeasureSelection? Of(ChantSuiteNode suite, int generated, ulong barWidth)
        => AntiphonLength.IsOneAntiphon(suite) ? Of(suite.WantedMeasures, generated, barWidth) : null;

    /// <summary>The parts of a stretch of the generated piece that are taken, as they stand in the
    /// new one.</summary>
    public IEnumerable<(ulong Start, ulong Length)> Taken(ulong start, ulong length)
    {
        ulong end = start + length;
        foreach (var (from, to, newFrom) in _spans)
        {
            ulong s = Math.Max(start, from), e = Math.Min(end, to);
            if (e > s) yield return (newFrom + (s - from), e - s);
        }
    }

    /// <summary>Where a point of the generated piece stands in the new one; null when its measure is
    /// left out.</summary>
    public ulong? PlaceOf(ulong at)
    {
        foreach (var (from, to, newFrom) in _spans)
            if (at >= from && at < to) return newFrom + (at - from);
        return null;
    }

    /// <summary>Where the END of something stands in the new piece: an end on a bar line belongs to
    /// the measure before it.</summary>
    public ulong? PlaceOfEnd(ulong end)
        => end == 0 ? null : PlaceOf(end - 1) is { } last ? last + 1 : null;

    /// <summary>The notes taken, in the new piece's time order.</summary>
    public List<(ulong AbsStart, ulong Duration, ChannelEvent Source)> Notes(
        IEnumerable<(ulong AbsStart, ulong Duration, ChannelEvent Source)> notes)
        => notes.SelectMany(n => Taken(n.AbsStart, n.Duration).Select(t => (t.Start, t.Length, n.Source)))
            .OrderBy(n => n.Start).ToList();

    /// <summary>The notes' tempo speeds, taken with them.</summary>
    public List<(ulong Start, ulong Length, double Speed)> Tempos(
        IEnumerable<(ulong Start, ulong Length, double Speed)> notes)
        => notes.SelectMany(n => Taken(n.Start, n.Length).Select(t => (t.Start, t.Length, n.Speed)))
            .OrderBy(n => n.Start).ToList();
}
