using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Figures;

namespace Zylafaun.Tests;

/// <summary>Ruling C204 sixteenth amendment (2026-12-27): how long the held chord and the rest of a full stop
/// last in Gesualdo's style.</summary>
public class FullStopLengthsTests
{
    private static readonly long Bar = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;
    private static readonly long Minim = Bar / 2, Crotchet = Bar / 4;
    private static readonly (long, long)[] NotHalved = Array.Empty<(long, long)>();
    // Two sections: five measures with a chord of two and a silent one, then four.
    private static readonly (long Start, long End)[] Sections = { (0, 8 * Bar), (8 * Bar, 12 * Bar) };

    private static VoiceEvent Note(long start, long length, int pitch) => new(start, length, pitch);

    private static List<IReadOnlyList<VoiceEvent>> Piece(IEnumerable<VoiceEvent>? upperChord = null, long upperRests = 0, long lowerRests = 0)
    {
        List<VoiceEvent> Line(int pitch, IEnumerable<VoiceEvent> chord, long rests)
            => Enumerable.Range(0, 5).Select(m => Note(m * Bar, Bar, pitch)).Concat(chord)
                .Append(Note(8 * Bar + rests, Bar - rests, pitch)).Concat(Enumerable.Range(9, 3).Select(m => Note(m * Bar, Bar, pitch))).ToList();
        return new() { Line(64, upperChord ?? new[] { Note(5 * Bar, 2 * Bar, 64) }, upperRests), Line(48, new[] { Note(5 * Bar, 2 * Bar, 48) }, lowerRests) };
    }

    private static List<IReadOnlyList<VoiceEvent>> Sounding(IReadOnlyList<IReadOnlyList<VoiceEvent>> voices, double minim, double semibreve, double breve, double minimRest = 1, IReadOnlyList<(long, long)>? halved = null, IReadOnlyList<FullStop>? stops = null)
    {
        var parts = FullStopLengths.Choose(voices, stops ?? FullStopLengths.Find(voices, Sections, Bar).ToList(), halved ?? NotHalved, FullStopLengths.Chord(minim, semibreve, breve), FullStopLengths.Rest(minimRest, 1 - minimRest), 5, Bar);
        parts = SoundingTime.AtHalf(halved ?? NotHalved).Concat(parts).OrderBy(p => p.Start).ToList();
        return voices.Select(v => (IReadOnlyList<VoiceEvent>)SoundingTime.Mapped(v, parts)).ToList();
    }

    private static string Lengths(IReadOnlyList<VoiceEvent> line, long from, long to)
        => string.Join(" ", line.Where(e => e.StartChronons >= from && e.StartChronons < to).Select(e => $"{(double)e.StartChronons / Crotchet:0.##}:{(double)e.LengthChronons / Crotchet:0.##}"));

    [Fact]
    public void ASemibreveAndAMinim_TheNextSectionBeginsOnTheThirdCrotchet()
    {
        var made = Sounding(Piece(), 0, 1, 0);
        Assert.All(made, v => Assert.Equal("20:4 26:4", Lengths(v, 5 * Bar, 7 * Bar)));
        Assert.All(made, v => Assert.Equal(42 * Crotchet, v[^1].StartChronons + v[^1].LengthChronons));
    }

    [Fact]
    public void AfterOneSuchFullStop_TheLastChordIsHeldToTheMeasuresEnd()
    {
        var voices = Piece();
        var stops = FullStopLengths.Find(voices, Sections, Bar).ToList();
        SoundingPart? Last(IReadOnlyList<IReadOnlyList<VoiceEvent>> of, double semibreve, double minimRest)
        {
            var weights = FullStopLengths.Chord(0, semibreve, 1 - semibreve);
            return FullStopLengths.LastChord(of, FullStopLengths.Choose(of, stops, NotHalved, weights, FullStopLengths.Rest(minimRest, 1 - minimRest), 5, Bar), weights, 5, Bar);
        }
        // The piece would end at crotchet 42: its last chord, four crotchets from 38, lasts six.
        Assert.Equal(new SoundingPart(11 * Bar, 12 * Bar, 6 * Crotchet), Last(voices, 1, 1));
        // A semibreve and a semibreve of rest take whole measures away, and the full stop as composed none.
        Assert.Null(Last(voices, 1, 0));
        Assert.Null(Last(voices, 0, 0));

        // A last chord of a breve: a semibreve, or six crotchets to the measure's end; as composed where the weights give a breve.
        var breve = voices.Select(v => (IReadOnlyList<VoiceEvent>)v.Take(v.Count - 1).Append(Note(11 * Bar, 2 * Bar, v[^1].Pitch)).ToList()).ToList();
        Assert.Equal(new SoundingPart(11 * Bar, 13 * Bar, Bar), Last(breve, 1, 0));
        Assert.Equal(new SoundingPart(11 * Bar, 13 * Bar, 6 * Crotchet), Last(breve, 1, 1));
        Assert.Null(Last(breve, 0, 0));
    }

    [Fact]
    public void AMinimOrABreve_AsTheWeightsSay()
    {
        Assert.Equal("20:2 24:4", Lengths(Sounding(Piece(), 1, 0, 0)[0], 5 * Bar, 7 * Bar - 1));
        Assert.Equal("20:8", Lengths(Sounding(Piece(), 0, 0, 1)[0], 5 * Bar, 7 * Bar));
        // As composed in both tables: nothing is changed.
        Assert.Empty(FullStopLengths.Choose(Piece(), FullStopLengths.Find(Piece(), Sections, Bar).ToList(), NotHalved, FullStopLengths.ChordAsComposed, FullStopLengths.RestAsComposed, 5, Bar));
    }

    [Fact]
    public void TwoTriads_AreAMinimEach_AtASemibreveAndAtAMinim()
    {
        var turned = Piece(new[] { Note(5 * Bar, Bar, 64), Note(6 * Bar, Bar, 63) });
        foreach (double minim in new[] { 0.0, 1.0 })
        {
            var made = Sounding(turned, minim, 1 - minim, 0);
            Assert.Equal("20:2 22:2", Lengths(made[0], 5 * Bar, 6 * Bar));
            Assert.Equal("20:4", Lengths(made[1], 5 * Bar, 6 * Bar));
        }
    }

    [Fact]
    public void AVoiceACrotchetLate_StaysACrotchetLate_AndEndsWithTheOthers()
    {
        var made = Sounding(Piece(new[] { Note(5 * Bar + Crotchet, 2 * Bar - Crotchet, 64) }), 0, 1, 0);
        Assert.Equal("21:3", Lengths(made[0], 5 * Bar, 6 * Bar));
        Assert.Equal("20:4", Lengths(made[1], 5 * Bar, 6 * Bar));
    }

    [Fact]
    public void WhereTheNextSectionBeginsWithARestOfItsOwn_ThatRestIsCounted()
    {
        // Both voices rest a minim at the start of the section: that is the whole rest.
        Assert.All(Sounding(Piece(upperRests: Minim, lowerRests: Minim), 0, 1, 0), v => Assert.Equal("20:4 26:2", Lengths(v, 5 * Bar, 7 * Bar)));
        // One voice begins at once: the other's rest is its own.
        var made = Sounding(Piece(upperRests: Minim), 0, 1, 0);
        Assert.Equal("20:4 28:2", Lengths(made[0], 5 * Bar, 7 * Bar + Crotchet));
        Assert.Equal("20:4 26:4", Lengths(made[1], 5 * Bar, 7 * Bar));
        // At half the note values the minim they rest is a crotchet, and the silence is no longer than that.
        var halved = new[] { (8 * Bar, 12 * Bar) };
        Assert.All(Sounding(Piece(upperRests: Minim, lowerRests: Minim), 0, 1, 0, halved: halved), v => Assert.Equal("20:4 25:1 26:2", Lengths(v, 5 * Bar, 7 * Bar)));
    }

    [Fact]
    public void ARunThatLeadsIntoTheNextSection_StandsAsItIs_AndTheRestBeforeItIsShortened()
    {
        var stops = FullStopLengths.Find(Piece(), Sections, Bar).ToList();
        List<IReadOnlyList<VoiceEvent>> Led(long by)
        {
            var voices = Piece();
            voices[0] = voices[0].Append(Note(8 * Bar - by, by, 62)).OrderBy(e => e.StartChronons).ToList();
            return Sounding(voices, 0, 1, 0, stops: stops);
        }
        // A crotchet before the section: three crotchets of rest become one. A minim before it: two stay two.
        Assert.Equal("20:4 25:1 26:4", Lengths(Led(Crotchet)[0], 5 * Bar, 7 * Bar));
        Assert.Equal("20:4 26:2 28:4", Lengths(Led(Minim)[0], 5 * Bar, 7 * Bar + Crotchet));
    }

    [Fact]
    public void ThePiecesEnd_AndASectionThatEndsWithoutASilence_AreNoFullStops()
    {
        var voices = Piece();
        Assert.Single(FullStopLengths.Find(voices, Sections, Bar));
        Assert.Empty(FullStopLengths.Find(voices, new[] { (0L, 8 * Bar) }, Bar));
        Assert.Empty(FullStopLengths.Find(voices, new[] { (0L, 5 * Bar), (5 * Bar, 12 * Bar) }, Bar));
    }

    [Fact]
    public void TheTempoOfAFinishedPiece_IsTheTechniquesOwn()
    {
        Assert.Equal(132, Zylafaun.Services.Composing.ByLengthPitchTogetherWriting.Tempo);
        using (Zylafaun.Services.Composing.ByLengthPitchTogetherWriting.PutInForce(new() { Tempo = 90 }))
            Assert.Equal(90, Zylafaun.Services.Composing.ByLengthPitchTogetherWriting.Tempo);
        Assert.Equal(132, Zylafaun.Services.Composing.ByLengthPitchTogetherWriting.Tempo);
    }
}
