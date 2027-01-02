using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace Zylafaun.Services.Generators.Counterpoint.Figures;

/// <summary>Where a figure stands against the beat, a crotchet as it sounds (ruling C204, thirty-fifth amendment, his three).</summary>
[JsonConverter(typeof(JsonStringEnumConverter<FigurePlacement>))]
public enum FigurePlacement
{
    /// <summary>The composing code gives the last note its length.</summary>
    LastNoteFallsOnABeat,
    /// <summary>The last note keeps the length it was written with, and the voice's next note begins on the beat.</summary>
    LastNoteEndsImmediatelyBeforeABeat,
    /// <summary>The last note stands wherever the lengths before it put it. The composing code gives it its length, up to the next beat at the least.</summary>
    FirstNoteStartsOnABeat,
}

/// <summary>
/// A figure the user entered (ruling C204, twenty-second amendment): its name, the lengths of its notes but the last in
/// semiquavers, and the moves from each note to the next in degrees of the scale (1: a step up, -2: a third down, 0: the same
/// note), the move into the last note among them; the length the last note was written with, and where the figure stands against
/// the beat. All figures stand in one list (<c>EnteredFigureLibrary</c>); every style holds two weights for each, one as an
/// ornament in one voice, one taken up from voice to voice.
/// </summary>
public sealed record EnteredFigure(string Name, int[] Lengths, int[] Moves, int LastLength = EnteredFigure.Beat,
    FigurePlacement Placement = FigurePlacement.LastNoteFallsOnABeat)
{
    /// <summary>A crotchet in semiquavers.</summary>
    public const int Beat = 4;

    /// <summary>The three places against the beat, in the words of the Figure window's list.</summary>
    public static readonly IReadOnlyList<(FigurePlacement Placement, string Words)> Placements = new[]
    {
        (FigurePlacement.LastNoteFallsOnABeat, "The last note falls on a beat"),
        (FigurePlacement.LastNoteEndsImmediatelyBeforeABeat, "The last note ends immediately before a beat"),
        (FigurePlacement.FirstNoteStartsOnABeat, "The first note starts on a beat, the last note can land anywhere"),
    };

    /// <summary>His limits (2026-12-30), the last note not counted: twelve notes, eight for an ornament, and an ornament two crotchets long at the most,
    /// counted up to the beat it leads to: a last note that stands before that beat is counted in.</summary>
    public const int FewestNotes = 3, MostNotes = 12, MostNotesOfAnOrnament = 8, MostSemiquaversOfAnOrnament = 8;

    /// <summary>The notes before the last.</summary>
    [JsonIgnore]
    public int NoteCount => Lengths.Length;

    /// <summary>The time from the first note to the last, in semiquavers.</summary>
    [JsonIgnore]
    public int Semiquavers => Lengths.Sum();

    /// <summary>Whether a style holds a weight for it as an ornament.</summary>
    [JsonIgnore]
    public bool CanBeAnOrnament => NoteCount <= MostNotesOfAnOrnament && AsRunShape().Lengths.Sum() <= MostSemiquaversOfAnOrnament;

    /// <summary>In which semiquaver of a beat the first note begins.</summary>
    [JsonIgnore]
    public int Offset => Placement switch
    {
        FigurePlacement.FirstNoteStartsOnABeat => 0,
        FigurePlacement.LastNoteEndsImmediatelyBeforeABeat => (Beat - (Semiquavers + LastLength) % Beat) % Beat,
        _ => (Beat - Semiquavers % Beat) % Beat,
    };

    /// <summary>As the points of imitation read it.</summary>
    public QuickFigure AsQuickFigure()
        => new(Offset, Lengths, Moves) { LastLength = Placement == FigurePlacement.LastNoteEndsImmediatelyBeforeABeat ? LastLength : null };

    /// <summary>As the runs in one voice read it: the notes before the beat the figure leads to. Where the last note stands on that beat, the move into it is
    /// the figure's; where it stands before it, any move may follow.</summary>
    public RunShape AsRunShape() => AsQuickFigure().BeforeTheBeat is var lengths && lengths.Length > Lengths.Length
        ? new(Name, lengths, Moves) : new(Name, Lengths, Moves[..^1]) { LastMove = Moves[^1] };

    /// <summary>Why these notes are no figure, in plain words; null where they are one.</summary>
    public static string? WhatIsWrong(IReadOnlyList<int> lengths, IReadOnlyList<int> moves, int lastLength = Beat)
    {
        if (lengths.Count < FewestNotes) return $"A figure has {InWords(FewestNotes)} notes or more before its last note.";
        if (lengths.Count > MostNotes) return $"A figure has {InWords(MostNotes)} notes at the most before its last note. This one has {lengths.Count}.";
        if (moves.Count != lengths.Count) return "The figure's moves do not fit its notes.";
        if (lengths.Any(l => l < 1) || lastLength < 1) return "A figure holds no note shorter than a semiquaver, and no triplets.";
        foreach (int move in moves)
        {
            if (Math.Abs(move) == 6) return "The figure holds a leap of a seventh, which no voice sings.";
            if (move == -5) return "The figure holds a leap of a sixth down, which no voice sings.";
            if (Math.Abs(move) > 7) return "The figure holds a leap wider than an octave, which no voice sings.";
        }
        return null;
    }

    private static string InWords(int number) => number switch { 3 => "three", 8 => "eight", 12 => "twelve", _ => number.ToString(System.Globalization.CultureInfo.InvariantCulture) };
}

/// <summary>The entered figures a style uses, with its weights, and how many times in 100 crotchets of the piece as it sounds.</summary>
public sealed record EnteredFigureShares(double OrnamentsPer100Crotchets, IReadOnlyList<(EnteredFigure Figure, double Weight)> Ornaments,
    double PointsPer100Crotchets, IReadOnlyList<(EnteredFigure Figure, double Weight)> TakenUp)
{
    public bool AnyOrnament => OrnamentsPer100Crotchets > 0 && Ornaments.Any(f => f.Weight > 0);
    public bool AnyTakenUp => PointsPer100Crotchets > 0 && TakenUp.Any(f => f.Weight > 0);
    public bool Any => AnyOrnament || AnyTakenUp;
}
