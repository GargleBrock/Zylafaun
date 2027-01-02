using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Generators.Lully;
using Zylafaun.Services.Serialization;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling D608: dances and ouvertures in Lully's style. The values are those the program carries; how
/// near the pieces come to Lully's is measured outside the program, by the tool that made the values.
/// </summary>
public class LullyStyleTests
{
    private const ulong Quarter = ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4;

    /// <summary>Five of every kind, composed at once, for composing takes a second or two each in this
    /// build: those with an even seed with their strains repeated, the others not.</summary>
    private static readonly Lazy<Dictionary<(string Dance, int Seed), LullyStylePiece>> Composed = new(() =>
    {
        var jobs = LullyStyleComposer.Kinds.SelectMany(d => Enumerable.Range(1, 5).Select(seed => (d, seed))).ToList();
        var pieces = new LullyStylePiece[jobs.Count];
        Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = 16 }, i => pieces[i] = Compose(jobs[i].d, jobs[i].seed));
        return jobs.Zip(pieces).ToDictionary(x => x.First, x => x.Second);
    });

    private static LullyStylePiece Compose(string dance, int seed)
        => LullyStyleComposer.Compose(new LullyStyleRequest(dance, seed, StrainsRepeated: seed % 2 == 0, Strains: LullyStyleComposer.HasOneStrain(dance) ? new[] { 57 } : null));

    private static List<ZyNote> Notes(Composition score, int channel)
        => score.Measures.SelectMany(m => m.GetChannelBar(channel)!.Events.OfType<ZyNote>().OrderBy(n => n.StartTime)).ToList();

    private static List<ZyNote> Notes(Composition score, string staff)
        => Notes(score, score.GetSurfaceChannelsByScoreOrder().Single(c => c.Name == staff).ChannelIndex);

    private static readonly string[] Strings = { "Violins", "Violas 1", "Violas 2", "Violas 3", "Cellos" };

    private static bool HasTrios(LullyStylePiece piece) => piece.Music.Strains[0].Phrases.Any(p => p.Name?.Contains("trio") == true);

    /// <summary>The staves of a piece, from the top: woodwinds, then strings.</summary>
    private static IEnumerable<string> StavesOf(LullyStylePiece piece)
    {
        bool flutes = piece.Music.Kind == "Passacaille";
        string upper = flutes ? "Flutes" : "Oboes";
        return (HasTrios(piece) ? new[] { upper + " 1", upper + " 2" } : new[] { upper }).Concat(flutes ? Array.Empty<string>() : new[] { "Bassoons" }).Concat(Strings);
    }

    /// <summary>The staves that have a composed part from beginning to end, and which part it is. Where some couplets
    /// are for three parts, the violins and two of the viola staves have other things to play in them.</summary>
    private static IEnumerable<(string Staff, int Part)> WholeParts(LullyStylePiece piece)
        => HasTrios(piece) ? new[] { (StavesOf(piece).First(), 0), (Strings[2], 2), (Strings[4], 4) } : Strings.Select((s, p) => (s, p));

    private static string Line(LullyStylePiece piece, int part) => string.Join(" ", piece.Music.Strains.SelectMany(s => s.Parts[part]).Select(n => $"{n.On} {n.Pitch}"));

    public static TheoryData<string> Kinds => new(LullyStyleComposer.Kinds);

    /// <summary>The strains in the order they stand in the score: in an ouverture the fast one and the slow close repeat together.</summary>
    private static List<LullyStrain> InOrder(LullyStylePiece piece, bool repeated)
    {
        var s = piece.Music.Strains;
        if (!repeated || LullyStyleComposer.HasOneStrain(piece.Music.Kind)) return s.ToList();
        return piece.Music.Kind == "Ouverture" ? new[] { s[0], s[0] }.Concat(s.Skip(1)).Concat(s.Skip(1)).ToList() : s.SelectMany(x => new[] { x, x }).ToList();
    }

    [Fact]
    public void EveryKind_HasItsValues_AndLullysFormsAndKeys()
    {
        foreach (string dance in LullyStyleComposer.Kinds)
        {
            Assert.True(LullyStyleTables.InProgram.Dances.ContainsKey(dance), dance);
            Assert.NotEmpty(LullyStyleComposer.FormsOf(dance));
            Assert.InRange(LullyStyleComposer.TempoOf(dance), 40, 200);
        }
        Assert.Contains(1, LullyStyleComposer.TonicsOf(minor: true));   // G minor
        Assert.Contains(0, LullyStyleComposer.TonicsOf(minor: false));  // C major
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void TheScore_IsFilled_BarByBar_InThePiecesMeters(string dance)
    {
        foreach (var ((_, seed), piece) in Composed.Value.Where(p => p.Key.Dance == dance))
        {
            var score = piece.Composition;
            var meter = piece.Music.Strains[0].Meter;
            var channels = score.GetSurfaceChannelsByScoreOrder().ToList();
            Assert.Equal(StavesOf(piece), channels.Select(c => c.Name));
            var meters = InOrder(piece, seed % 2 == 0).SelectMany(s => Enumerable.Repeat(s.Meter, s.Measures)).ToList();
            if (meter.Upbeat > 0) meters.Insert(0, meter);
            Assert.Equal(meters.Select(m => (ulong)m.Beats * ChrononTime.CHRONONS_PER_WHOLE_NOTE / (ulong)m.BeatValue), score.Measures.Select(m => m.Duration));
            foreach (var measure in score.Measures)
            {
                foreach (var channel in channels)
                {
                    ulong at = 0;
                    foreach (var e in measure.GetChannelBar(channel.ChannelIndex)!.Events.OrderBy(e => e.StartTime))
                    {
                        Assert.IsNotType<ZyArtifact>(e);
                        Assert.Equal(at, e.StartTime);
                        at += e.MetricChronons ?? 0;
                    }
                    Assert.Equal(measure.Duration, at);
                }
            }
            // The last bar holds the last chord.
            Assert.All(channels, c => Assert.NotEmpty(score.Measures[^1].GetChannelBar(c.ChannelIndex)!.Events.OfType<ZyNote>()));
        }
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void EveryNote_IsSpelledAsItWasComposed(string dance)
    {
        foreach (var ((_, seed), piece) in Composed.Value.Where(p => p.Key.Dance == dance && p.Key.Seed % 2 == 1))
        {
            var channels = piece.Composition.GetSurfaceChannelsByScoreOrder().ToList();
            foreach (var (name, p) in WholeParts(piece))
            {
                var composed = piece.Music.Strains.SelectMany(s => s.Parts[p]).Where(n => n.Pitch != null).Select(n => n.Pitch!.Value).ToList();
                var written = Notes(piece.Composition, name).Where(n => (n.Tie & TieFlags.Left) == 0).ToList();
                Assert.Equal(composed.Select(c => (c.Letter, c.Alteration, c.Octave, c.Midi)),
                    written.Select(n => (n.Notated.Letter, n.Notated.AccidentalSemitones, n.Notated.Octave, n.MidiNoteNum)));
            }
        }
    }

    /// <summary>The parts stay inside the ranges of Lully's, every part ends with its strain, and the piece ends on its tonic. A lowest note may be flat.</summary>
    [Fact]
    public void TheParts_KeepLullysRanges_AndTheBasseEndsOnTheTonic()
    {
        (int Low, int High)[] ranges = { (61, 85), (56, 78), (51, 75), (47, 72), (34, 66) };
        var faults = new List<string>();
        foreach (var ((kind, seed), piece) in Composed.Value)
        {
            var dance = piece.Music;
            for (int p = 0; p < 5; p++)
                foreach (var note in dance.Strains.SelectMany(s => s.Parts[p]).Where(n => n.Pitch != null))
                    if (note.Pitch!.Value.Midi < ranges[p].Low || note.Pitch.Value.Midi > ranges[p].High) faults.Add($"{kind} {seed}: part {p} has {note.Pitch}");
            if (dance.Strains[^1].Parts[4][^1].Pitch!.Value.Fifths != dance.Tonic) faults.Add($"{kind} {seed}: ends on {dance.Strains[^1].Parts[4][^1].Pitch}");
            foreach (var strain in dance.Strains)
                foreach (var part in strain.Parts)
                    if (part[^1].Off != strain.End) faults.Add($"{kind} {seed}: a part ends at {part[^1].Off}, its strain at {strain.End}");
        }
        Assert.True(faults.Count == 0, string.Join("\n", faults.Take(20)));
    }

    [Fact]
    public void TheSameRequest_IsTheSameDance_AndAnotherSeedAnother()
    {
        var first = Composed.Value[("Gavotte", 5)];
        var again = Compose("Gavotte", 5);
        for (int p = 0; p < 5; p++) Assert.Equal(Line(first, p), Line(again, p));
        Assert.NotEqual(Line(first, 0), Line(Composed.Value[("Gavotte", 4)], 0));
    }

    [Fact]
    public void WhatIsAskedFor_IsComposed()
    {
        var piece = LullyStyleComposer.Compose(new LullyStyleRequest("Menuet", 11, Minor: true, Tonic: 1, Strains: new[] { 8, 12 },
            Parts: LullyParts.DessusAndBasse, StrainsRepeated: false, QuartersPerMinute: 132, Instruments: LullyInstruments.StringsAlone));
        var channels = piece.Composition.GetSurfaceChannelsByScoreOrder().ToList();
        Assert.Equal("Menuet in G minor, Lully's style, 11", piece.Composition.Title);
        Assert.Equal(new[] { "Violins", "Cellos" }, channels.Select(c => c.Name));
        Assert.Equal(20, piece.Composition.Measures.Count);
        Assert.Equal(132, piece.Composition.Tempo);
        Assert.Equal(7, Notes(piece.Composition, channels[1].ChannelIndex)[^1].MidiNoteNum % 12);
        Assert.Throws<ArgumentException>(() => LullyStyleComposer.Compose(new LullyStyleRequest("Polka", 1)));
    }

    /// <summary>In the fast strain of an ouverture every part begins with the motive, one after another, and the
    /// motive stands wherever it was meant to.</summary>
    [Fact]
    public void InAnOuverture_ThePartsEnterWithTheMotive()
    {
        foreach (var (_, piece) in Composed.Value.Where(p => p.Key.Dance == "Ouverture"))
        {
            Assert.Equal((2, 2), (piece.Music.Strains[0].Meter.Beats, piece.Music.Strains[0].Meter.BeatValue));
            var fast = piece.Music.Strains[1];
            Assert.Equal((6, 4), (fast.Meter.Beats, fast.Meter.BeatValue));
            var theme = fast.Theme!;
            Assert.True(theme.Statements.Count >= 5);
            var enters = Enumerable.Range(0, 5).Select(theme.Enters).ToList();
            Assert.Equal(enters.Distinct().OrderBy(x => x), enters);
            for (int p = 0; p < 5; p++) Assert.Equal(enters[p], fast.Parts[p][0].On);
            foreach (var s in theme.Statements)
                foreach (var note in theme.Motive.Notes)
                    Assert.Contains(fast.Parts[s.Part], n => n.On == s.Start + note.On && n.Length == note.Length && n.Pitch!.Value.Step == note.Step + s.Shift);
        }
    }

    [Fact]
    public void AnOuverture_HasTwoTempos_AndItsStrainsInTheTree()
    {
        var piece = Composed.Value[("Ouverture", 2)];
        var (score, strains) = (piece.Composition, piece.Music.Strains);
        int fast = (2 * strains[0].Measures) + 1;
        Assert.Equal(96, score.Tempo);
        Assert.Equal(96, TempoLine.AtStartOf(score, 1), 0.5);
        Assert.Equal(96, TempoLine.JustBefore(score, fast), 0.5);
        Assert.Equal(162, TempoLine.AtStartOf(score, fast), 0.5);
        var names = piece.Tree.Children.Select(s => s.Name).ToList();
        Assert.Equal(new[] { "Slow strain", "Slow strain again", "Fast strain" }, names.Take(3));
        Assert.Equal(strains.Count == 3 ? new[] { "Slow close", "Fast strain again", "Slow close again" } : new[] { "Fast strain again" }, names.Skip(3));
        if (strains.Count == 3) Assert.Equal(96, TempoLine.AtStartOf(score, fast + strains[1].Measures), 0.5);
    }

    /// <summary>A chaconne is couplets of four measures from the tonic to the dominant, each said twice on the same chords, and a
    /// last measure on the tonic. In a trio quinte and basse rest and the taille has the bass.</summary>
    [Theory]
    [InlineData("Chaconne", false)]
    [InlineData("Passacaille", true)]
    public void AChaconne_StandsOnItsGrounds(string kind, bool minor)
    {
        int trios = 0;
        foreach (var piece in Composed.Value.Where(p => p.Key.Dance == kind).Select(p => p.Value))
        {
            var strain = Assert.Single(piece.Music.Strains);
            long measure = strain.Meter.Measure;
            Assert.Equal((57, minor, 57), (strain.Measures, piece.Music.Minor, piece.Composition.Measures.Count));
            string Chords(int first) => string.Join(" ", strain.Chords.Where(c => c.On >= first * measure && c.On < (first + 4) * measure).Select(c => $"{c.On - (first * measure)} {c.Chord}"));
            LullyChordSpan At(long time) => strain.Chords.Last(c => c.On <= time);
            for (int first = 0; first < 56; first += 4)
            {
                Assert.Equal(piece.Music.Tonic, At(first * measure).Chord.Root);
                Assert.Equal(piece.Music.Tonic + 1, At(((first + 4) * measure) - 1).Chord.Root);
                if (first % 8 == 0) Assert.Equal(Chords(first), Chords(first + 4));
            }
            Assert.Equal((piece.Music.Tonic, 0), (strain.Chords[^1].Chord.Root, strain.Chords[^1].Chord.Position));

            var names = piece.Tree.Children.Select(c => c.Name).ToList();
            Assert.Equal(14, names.Count);
            Assert.Equal(new[] { "Couplet 1", "Couplet 1 again" }, names.Take(2));
            for (int k = 0; k < 14; k++)
            {
                if (!names[k].Contains("trio")) continue;
                trios++;
                long from = (4 * k * measure) + strain.Meter.Unit, to = 4 * (k + 1) * measure;
                foreach (int silent in new[] { 3, 4 }) Assert.DoesNotContain(strain.Parts[silent], n => n.On < to && n.Off > from);
                foreach (int sounding in new[] { 0, 1, 2 }) Assert.Contains(strain.Parts[sounding], n => n.On >= from && n.On < to);
                foreach (var chord in strain.Chords.Where(c => c.On >= from && c.On < to))
                    Assert.Contains(strain.Parts[2], n => n.On <= chord.On && n.Off > chord.On && n.Pitch!.Value.Fifths == chord.Chord.BassFifths);
            }
        }
        Assert.True(trios > 0);
    }

    [Fact]
    public void AnUpbeat_StandsAtTheEndOfTheFirstBar()
    {
        var score = Composed.Value[("Bourrée", 4)].Composition;
        foreach (var channel in score.GetSurfaceChannelsByScoreOrder())
        {
            var first = score.Measures[0].GetChannelBar(channel.ChannelIndex)!.Events.OrderBy(e => e.StartTime).ToList();
            Assert.IsType<ZyRest>(first[0]);
            Assert.Equal(3 * Quarter, first[0].MetricChronons);
            Assert.All(first.Skip(1), e => Assert.IsType<ZyNote>(e));
        }
    }

    [Fact]
    public void TheTree_IsTheDance_ItsStrains_AndTheirPhrases()
    {
        var piece = Composed.Value[("Gavotte", 2)];
        var strains = piece.Tree.Children.ToList();
        ulong bar = piece.Composition.Measures[0].Duration;
        Assert.Same(piece.Tree, piece.Composition.GenerativeTree);
        Assert.Equal("Gavotte", piece.Tree.Name);
        Assert.Equal(2 * piece.Music.Strains.Count, strains.Count);
        Assert.Equal(new[] { "Strain 1", "Strain 1 again" }, strains.Take(2).Select(s => s.Name));
        Assert.Equal(piece.Music.Strains[0].Phrases.Count, strains[0].Children.Count());
        Assert.Equal((ulong)piece.Composition.Measures.Count * bar, piece.Tree.Length);
        // The second strain begins with its upbeat, half a bar before the bar line.
        Assert.Equal(bar / 2, strains[2].Offset % bar);
    }

    [Fact]
    public void ATrill_IsWrittenInNotes_FromTheNoteAbove_AndKeepsItsLength()
    {
        // A dotted quarter on B, G in the bass, in C minor: the note above is C.
        var note = new LullyNote { On = 0, Length = LullyNote.Quarter * 3 / 2, Pitch = new LullyPitch(34, 0), Trill = true };
        var chord = new LullyChordSpan(0, LullyNote.Whole, new LullyChord(1, LullyChordKind.Major, 0), new LullyKey(0, true), new LullyPitch(18, 0));
        var played = LullyTrills.PlayedOut(new[] { note }, new[] { chord }, quartersPerMinute: 120);
        Assert.True(played.Count >= 4);
        Assert.Equal(note.Length, played.Sum(n => n.Length));
        Assert.Equal(new LullyPitch(35, 0), played[0].Pitch);
        Assert.Equal(note.Pitch, played[^1].Pitch);
        // Written out in a dance, the time is the same and more notes stand in it.
        var plain = Composed.Value[("Sarabande", 4)].Composition;
        var trilled = LullyStyleComposer.Compose(new LullyStyleRequest("Sarabande", 4, Trills: LullyTrillWriting.WrittenInNotes)).Composition;
        int dessus = plain.GetSurfaceChannelsByScoreOrder().First().ChannelIndex;
        Assert.Equal(plain.Measures.Count, trilled.Measures.Count);
        Assert.True(Notes(trilled, dessus).Count > Notes(plain, dessus).Count);
    }

    [Fact]
    public void ThePiece_IsSavedAndReadAgain()
    {
        string path = Path.Combine(Path.GetTempPath(), $"lully-{Guid.NewGuid():N}.zycomp");
        try
        {
            var written = Composed.Value[("Entrée", 2)].Composition;
            CompositionFileService.Save(written, path, storeDerivedAnnotations: true, storeGenerativeTree: true);
            var read = CompositionFileService.Load(path).Composition;
            var (a, b) = (written.GetSurfaceChannelsByScoreOrder().ToList(), read.GetSurfaceChannelsByScoreOrder().ToList());
            Assert.Equal(a.Select(c => (c.Name, c.Instrument)), b.Select(c => (c.Name, c.Instrument)));
            for (int p = 0; p < a.Count; p++)
                Assert.Equal(Told(written, a[p].ChannelIndex), Told(read, b[p].ChannelIndex));
        }
        finally { File.Delete(path); }

        static IEnumerable<(ulong, ulong?, int, int, int, TieFlags)> Told(Composition score, int channel)
            => Notes(score, channel).Select(n => (n.AbsoluteStartTime, n.MetricChronons, n.Notated.Letter, n.Notated.AccidentalSemitones, n.Notated.Octave, n.Tie)).ToList();
    }

    // ── D608 third amendment ────────────────────────────────────────────────

    private static LullyStrainLine LineOf(LullyStrain strain)
    {
        var line = new LullyStrainLine(strain.Meter, strain.Chords, strain.Phrases, strain.End);
        foreach (var note in strain.Parts[0]) { line.On.Add(note.On); line.Length.Add(note.Length); line.Step.Add(note.Pitch!.Value.Step); }
        return line;
    }

    /// <summary>The place he heard: F sharp over D major, held on while G minor begins under it.</summary>
    [Theory]
    [InlineData(LullyChordKind.Minor, 32, true)]     // G: it rises
    [InlineData(LullyChordKind.Minor, 30, false)]    // E: it does not
    [InlineData(LullyChordKind.Major, 30, true)]     // over G major it may fall, as it does in Lully
    public void ALeadingToneHeldOverTheMinorTonic_HasToRise(LullyChordKind tonic, int next, bool allowed)
    {
        const long quarter = LullyNote.Quarter;
        var key = new LullyKey(1, tonic == LullyChordKind.Minor);
        var chords = new[]
        {
            new LullyChordSpan(0, 2 * quarter, new LullyChord(2, LullyChordKind.Major, 0), key, default),
            new LullyChordSpan(2 * quarter, quarter, new LullyChord(1, tonic, 0), key, default),
            new LullyChordSpan(3 * quarter, 3 * quarter, new LullyChord(0, LullyChordKind.Major, 0), key, default),
        };
        var line = new LullyStrainLine(new LullyMeter(3, 4, 0), chords, new[] { new LullyPhrase(0, 2, LullyClose.OnTonic, key) }, 6 * quarter);
        line.On.AddRange(new[] { 0, 3 * quarter }); line.Length.AddRange(new[] { 3 * quarter, 3 * quarter }); line.Step.AddRange(new[] { 31, next });
        Assert.Equal(1, line.ArrivingUnder(0));
        Assert.Equal(!allowed, line.FailsToRise(0));
        Assert.Equal(5, LullyOuterVoiceChoices.HeldAs(6, chords[1].Chord));
    }

    [Fact]
    public void InEveryPiece_ALeadingToneHeldOverTheMinorTonicRises()
    {
        Assert.All(Composed.Value, piece => Assert.All(piece.Value.Music.Strains, strain =>
        {
            var line = LineOf(strain);
            Assert.DoesNotContain(Enumerable.Range(0, line.Step.Count), line.FailsToRise);
        }));
    }

    /// <summary>D608 fourth amendment: the last chord but one is the dominant on its root, the last the tonic on its own.</summary>
    [Theory, MemberData(nameof(Kinds))]
    public void EveryPiece_EndsFromTheDominantToTheTonic(string kind)
    {
        for (int seed = 1; seed <= 5; seed++)
        {
            var piece = Composed.Value[(kind, seed)];
            var chords = piece.Music.Strains[^1].Chords;
            Assert.True(chords[^1].Chord is { Position: 0 } end && end.Root == piece.Music.Tonic);
            Assert.True(chords[^2].Chord.IsDominantOnItsRootIn(piece.Music.Tonic), $"{kind} {seed}: {chords[^2].Chord}");
            Assert.Equal(NoteCadenceKind.LowestFromTheFifth, Zylafaun.Services.Generators.Counterpoint.NoteRoles.CompositionCadences.Read(piece.Composition)[^1].Cadence.Kind);
        }
    }

    // ── D608 fifth amendment ────────────────────────────────────────────────

    /// <summary>The place he heard, check 330, measure 3, beat 3: the dessus goes from F to E flat, the haute-contre from C to D, and both strike.
    /// Where one of the two notes was there before, or they stand a third apart, nothing is refused.</summary>
    [Theory]
    [InlineData(29, 28, false, true)]     // E flat after F, D after C: refused
    [InlineData(29, 29, false, false)]    // the D was there before
    [InlineData(29, 28, true, false)]     // the E flat was there before
    [InlineData(28, 28, false, false)]    // the haute-contre keeps its C, a third below
    public void NoInnerPartStrikesASecondWithTheDessus(int hauteContre, int before, bool dessusThereBefore, bool refused)
    {
        var context = new LullyInnerContext
        {
            HasBefore = true, Before = new LullyBeat(31, before, 26, 24, 24), DessusNow = 30, BassNow = 24, DessusThereBefore = dessusThereBefore,
            Chord = new LullyChord(-1, LullyChordKind.DominantSeventh, 0), ChordBefore = new LullyChord(-1, LullyChordKind.DominantSeventh, 0), Key = new LullyKey(1, true), KeyBefore = new LullyKey(1, true),
        };
        Assert.Equal(refused, LullyInnerChoices.StrikesASecond(context, 1, hauteContre));
        // The values of a second have a number no other choice uses: the basse's figures once read them.
        var features = new LullyFeatureList(new int[LullyInnerChoices.MostFeatures]);
        LullyInnerChoices.Chord(context, hauteContre, 26, 24, ref features);
        int figures = LullyBassFigureWriter.Feature(new[] { new LullyFigureNote(0, LullyNote.Quarter, 0, false) }, 0) / LullyWeights.Feature(1, 0);
        Assert.DoesNotContain(features.Features.ToArray(), f => f / LullyWeights.Feature(1, 0) == figures);
    }

    /// <summary>In every piece, on the beats and between them, but for the motive's own notes in an ouverture's fast strain.</summary>
    [Theory, MemberData(nameof(Kinds))]
    public void InEveryPiece_NoInnerPartStrikesASecondWithTheDessus(string kind)
    {
        for (int seed = 1; seed <= 5; seed++)
            foreach (var (strain, number) in Composed.Value[(kind, seed)].Music.Strains.Select((s, i) => (s, i)))
            {
                if (kind == "Ouverture" && number == 1) continue;
                for (int part = 1; part <= 3; part++)
                    foreach (var note in strain.Parts[part])
                    {
                        if (strain.Parts[0].FirstOrDefault(n => n.On == note.On) is not { } dessus || Math.Abs(dessus.Pitch!.Value.Step - note.Pitch!.Value.Step) != 1) continue;
                        Assert.True(ThereBefore(strain.Parts[0], dessus) || ThereBefore(strain.Parts[part], note), $"{kind} {seed}, strain {number + 1}, part {part + 1}, quarter {note.On / (double)LullyNote.Quarter:0.##}: {note.Pitch} against {dessus.Pitch}");
                    }
            }

        static bool ThereBefore(IReadOnlyList<LullyNote> part, LullyNote note) => part.Any(n => n.Off == note.On && n.Pitch == note.Pitch);
    }

    /// <summary>Found while the seventh amendment was tested: a dessus that goes from E to E flat has a new note (a bourrée), and the quinte struck
    /// F a semitone above the basse's E (the gavotte of check 332, measure 3).</summary>
    [Fact]
    public void ANoteWithAnotherAlterationIsNew_AndNoInnerPartStrikesAMinorSecondWithTheBasse()
    {
        var context = new LullyInnerContext
        {
            HasBefore = true, Before = new LullyBeat(37, 35, 31, 25, 22), DessusNow = 37, DessusNew = true, DessusThereBefore = true, BassNow = 23, BassNew = true,
            DessusPitch = new LullyPitch(37, -1), BassPitch = new LullyPitch(23, 0),
            Chord = new LullyChord(0, LullyChordKind.Major, 1), ChordBefore = new LullyChord(0, LullyChordKind.Major, 0), Key = new LullyKey(0, false), KeyBefore = new LullyKey(0, false),
        };
        Assert.True(LullyInnerChoices.StrikesASecond(context, 1, 36));
        Assert.True(LullyInnerChoices.StrikesTheBasse(context, 3, new LullyPitch(24, 0)));      // F over E
        Assert.False(LullyInnerChoices.StrikesTheBasse(context, 3, new LullyPitch(24, 1)));     // F sharp over E: Lully has it 9 times
        Assert.False(LullyInnerChoices.StrikesTheBasse(context with { Before = new LullyBeat(37, 35, 31, 24, 22) }, 3, new LullyPitch(24, 0)));   // the F was there before
        // the haute-contre goes from C sharp to C under a D that comes with it: a new note, though its letter is the old one
        var chromatic = new LullyInnerContext
        {
            HasBefore = true, Before = new LullyBeat(40, 35, 31, 26, 19), DessusNow = 36, DessusNew = true, DessusPitch = new LullyPitch(36, 0), BassNow = 22,
            Chord = new LullyChord(2, LullyChordKind.DominantSeventh, 1), ChordBefore = new LullyChord(3, LullyChordKind.Major, 0), Key = new LullyKey(1, false), KeyBefore = new LullyKey(2, false),
        };
        Assert.True(LullyInnerChoices.StrikesASecond(chromatic, 1, 35));
        Assert.False(LullyInnerChoices.StrikesASecond(chromatic with { ChordBefore = new LullyChord(0, LullyChordKind.Major, 0), KeyBefore = new LullyKey(1, false) }, 1, 35));
    }

    [Theory, MemberData(nameof(Kinds))]
    public void InEveryPiece_NoInnerPartStrikesAMinorSecondWithTheBasse(string kind)
    {
        for (int seed = 1; seed <= 5; seed++)
            foreach (var (strain, number) in Composed.Value[(kind, seed)].Music.Strains.Select((s, i) => (s, i)))
            {
                if (kind == "Ouverture" && number == 1) continue;
                for (int part = 1; part <= 3; part++)
                    foreach (var note in strain.Parts[part])
                    {
                        if (strain.Parts[4].FirstOrDefault(n => n.On == note.On)?.Pitch is not LullyPitch basse || note.Pitch is not LullyPitch pitch) continue;
                        if (Math.Abs(basse.Step - pitch.Step) != 1 || Math.Abs(basse.Midi - pitch.Midi) != 1) continue;
                        Assert.True(strain.Parts[4].Any(n => n.Off == note.On && n.Pitch == basse) || strain.Parts[part].Any(n => n.Off == note.On && n.Pitch == pitch),
                            $"{kind} {seed}, strain {number + 1}, part {part + 1}, quarter {note.On / (double)LullyNote.Quarter:0.##}: {pitch} against {basse}");
                    }
            }
    }

    // ── D608 seventh amendment ──────────────────────────────────────────────

    /// <summary>The place he heard, a chaconne in F major, measure 9, beat 2: after a rest the dessus comes to F over the haute-contre's E, and the
    /// basse has F too. Lully comes to such a note by step only, and never to the basse's own.</summary>
    [Theory]
    [InlineData(31, 0, 30, 0, false, true, true, true)]      // F over E after a rest, F in the basse: refused
    [InlineData(31, 0, 30, 0, true, true, true, true)]       // by step, but still the basse's note
    [InlineData(31, 0, 30, 0, false, false, true, true)]     // another note in the basse, but not by step
    [InlineData(31, 0, 30, 0, true, false, true, false)]     // by step over another note in the basse: Lully has it
    [InlineData(38, 0, 30, 0, true, true, true, true)]       // an octave more between them, on a beat
    [InlineData(38, 0, 30, 0, true, true, false, false)]     // the same between two beats
    [InlineData(30, 0, 31, 0, true, false, true, true)]      // to the note next below a kept one, on a beat
    [InlineData(32, 0, 31, 0, false, true, true, false)]     // a tone above the kept note
    public void TheDessus_ComesAgainstAKeptNote_OnlyAsInLully(int dessus, int dessusSign, int kept, int keptSign, bool byStep, bool onTheBassNote, bool onABeat, bool refused)
        => Assert.Equal(refused, LullySevenths.DessusStrikesAgainst(new LullyPitch(dessus, dessusSign), new LullyPitch(kept, keptSign), byStep, onTheBassNote, onABeat));

    [Fact]
    public void ASeventhOverTheBass_IsToldByItsKind()
    {
        var f7 = new LullyChord(-1, LullyChordKind.MajorSeventh, 0);
        Assert.Equal(0, LullySevenths.KindOf(4, -1, f7));                                                               // E over F
        Assert.Equal(1, LullySevenths.KindIn(new LullyChord(1, LullyChordKind.DominantSeventh, 0)));                    // F over G, with B
        Assert.Equal(2, LullySevenths.KindIn(new LullyChord(2, LullyChordKind.MinorSeventh, 0)));                       // C over D, with F
        Assert.Equal(-1, LullySevenths.KindIn(new LullyChord(2, LullyChordKind.MinorSeventh, 1)));                      // the third in the bass
        Assert.Equal(-1, LullySevenths.KindOf(3, -1, f7));                                                              // A over F
        Assert.True(LullySevenths.Prepares(new LullyChord(0, LullyChordKind.Major, 0), f7));                            // C major has the E
        Assert.False(LullySevenths.Prepares(new LullyChord(-1, LullyChordKind.Major, 0), f7));                          // F major has not
    }

    /// <summary>Measure 7 of the same piece had an A flat in F major: chords in which Lully writes no fifth had been read as half-diminished.
    /// In major only the chord on the leading tone is one, but for those that have their diminished fifth in the basse, as Lully writes it.</summary>
    [Fact]
    public void InMajor_OnlyTheChordOnTheLeadingTone_IsHalfDiminished()
    {
        var values = LullyStyleTables.InProgram;
        Assert.All(values.Major.Chords.Where(c => c.Kind == LullyChordKind.HalfDiminishedSeventh), c => Assert.Contains(c.Root, new[] { 5, 6 }));
        Assert.All(values.Grounds.Where(g => !g.Minor).SelectMany(g => g.Chords).Where(c => c.Chord is { Kind: LullyChordKind.HalfDiminishedSeventh, Position: 0 }), c => Assert.Equal(5, c.Chord.Root));
    }

    [Theory, MemberData(nameof(Kinds))]
    public void InEveryPiece_TheDessusComesAgainstKeptNotes_OnlyAsInLully(string kind)
    {
        for (int seed = 1; seed <= 5; seed++)
            foreach (var (strain, number) in Composed.Value[(kind, seed)].Music.Strains.Select((s, i) => (s, i)))
            {
                if (kind == "Ouverture" && number == 1) continue;     // the motive stands where it is stated
                var dessus = strain.Parts[0];
                for (int i = 1; i < dessus.Count; i++)
                {
                    long at = dessus[i].On;
                    var before = dessus[i - 1].Off == at ? dessus[i - 1].Pitch : null;
                    if (before == dessus[i].Pitch) continue;
                    bool byStep = before is LullyPitch came && Math.Abs(came.Step - dessus[i].Pitch!.Value.Step) == 1;
                    bool onTheBassNote = strain.Parts[4].FirstOrDefault(n => n.On <= at && n.Off > at)?.Pitch!.Value.Letter == dessus[i].Pitch!.Value.Letter;
                    for (int part = 1; part <= 3; part++)
                        if (strain.Parts[part].FirstOrDefault(n => n.On <= at && n.Off > at) is { } kept && (kept.On < at || strain.Parts[part].Any(n => n.Off == at && n.Pitch == kept.Pitch)))
                            Assert.False(LullySevenths.DessusStrikesAgainst(dessus[i].Pitch!.Value, kept.Pitch!.Value, byStep, onTheBassNote, (at - strain.Chords[0].On) % strain.Meter.Unit == 0),
                                $"{kind} {seed}, strain {number + 1}, part {part + 1}, quarter {at / (double)LullyNote.Quarter:0.##}: {dessus[i].Pitch} against {kept.Pitch}");
                }
            }
    }

    /// <summary>The F over E over the basse's F is refused where the dessus had its F already, too (measure 41 of the same chaconne, made again).</summary>
    [Fact]
    public void TheDessusNeverHasTheBassNote_RightAboveAMajorSeventh()
    {
        var context = new LullyInnerContext { DessusNow = 31, DessusPitch = new LullyPitch(31, 0), BassNow = 24, BassPitch = new LullyPitch(24, 0) };
        Assert.True(LullyInnerChoices.LiesUnderTheBassNote(context, new LullyPitch(30, 0)));                                                    // E under F, F in the basse
        Assert.False(LullyInnerChoices.LiesUnderTheBassNote(context, new LullyPitch(30, -1)));                                                  // E flat
        Assert.False(LullyInnerChoices.LiesUnderTheBassNote(context, new LullyPitch(23, 0)));                                                   // an octave lower
        Assert.False(LullyInnerChoices.LiesUnderTheBassNote(context with { BassNow = 22, BassPitch = new LullyPitch(22, 0) }, new LullyPitch(30, 0)));    // D in the basse
        foreach (var ((kind, seed), piece) in Composed.Value)
            foreach (var (strain, number) in piece.Music.Strains.Select((s, i) => (s, i)))
            {
                if (kind == "Ouverture" && number == 1) continue;     // the motive stands where it is stated
                LullyPitch? At(int part, long at) => strain.Parts[part].FirstOrDefault(n => n.On <= at && n.Off > at)?.Pitch;
                for (long at = strain.Chords[0].On; at < strain.End; at += strain.Meter.Unit)
                {
                    if (At(0, at) is not LullyPitch dessus || At(4, at) is not LullyPitch basse || dessus.Fifths != basse.Fifths) continue;
                    for (int part = 1; part <= 3; part++)
                        Assert.False(At(part, at) is LullyPitch under && dessus.Step - under.Step == 1 && dessus.Midi - under.Midi == 1,
                            $"{kind} {seed}, strain {number + 1}, part {part + 1}, quarter {at / (double)LullyNote.Quarter:0.##}");
                }
            }
    }

    /// <summary>In Lully's scores 149 of 192 major sevenths over the bass were there before in the same part. Before this amendment 49 in 100
    /// of the program's were.</summary>
    [Fact]
    public void MostMajorSeventhsOverTheBass_WereThereBefore()
    {
        int there = 0, all = 0;
        foreach (var strain in Composed.Value.Values.SelectMany(p => p.Music.Strains))
        {
            LullyNote? At(int part, long at) => strain.Parts[part].FirstOrDefault(n => n.On <= at && n.Off > at);
            for (long at = strain.Chords[0].On + strain.Meter.Unit; at < strain.End; at += strain.Meter.Unit)
                for (int part = 0; part < 4; part++)
                {
                    if (At(part, at)?.Pitch is not LullyPitch seventh || At(4, at)?.Pitch is not LullyPitch bass) continue;
                    if (seventh.Fifths - bass.Fifths != 5 || (((seventh.Step - bass.Step) % 7) + 7) % 7 != 6) continue;
                    if (At(part, at - strain.Meter.Unit)?.Pitch == seventh && At(4, at - strain.Meter.Unit)?.Pitch == bass) continue;
                    all++;
                    if (At(part, at - 1)?.Pitch == seventh) there++;
                }
        }
        Assert.InRange(there / (double)all, 0.62, 0.95);
    }

    /// <summary>A note is held through a change of chord the more often, the more notes the two chords share, as in Lully's scores.</summary>
    [Fact]
    public void ANoteIsHeldThroughAChangeOfChord_WhereTheChordsShareNotes()
    {
        int[] held = new int[4], all = new int[4];
        foreach (var strain in Composed.Value.Values.SelectMany(p => p.Music.Strains))
        {
            var line = LineOf(strain);
            var under = Enumerable.Range(0, line.On.Count).SelectMany(i => Enumerable.Range(line.ChordAt(line.On[i]) + 1, line.ArrivingUnder(i))).ToHashSet();
            for (int c = 1; c < strain.Chords.Count; c++)
            {
                int shared = Math.Min(3, strain.Chords[c - 1].Chord.SharedWith(strain.Chords[c].Chord));
                all[shared]++;
                if (under.Contains(c)) held[shared]++;
            }
        }
        double Few() => (held[0] + held[1]) / (double)(all[0] + all[1]);
        double Many() => (held[2] + held[3]) / (double)(all[2] + all[3]);
        Assert.True(Many() > 2 * Few(), $"{Many():0.000} against {Few():0.000}");
    }

    [Theory, MemberData(nameof(Kinds))]
    public void EveryPhrase_HasItsCadenceBox(string kind)
    {
        for (int seed = 1; seed <= 5; seed++)
        {
            var piece = Composed.Value[(kind, seed)];
            var cadences = Zylafaun.Services.Generators.Counterpoint.NoteRoles.CompositionCadences.Read(piece.Composition);
            var phrases = InOrder(piece, seed % 2 == 0).SelectMany(s => s.Phrases).ToList();
            Assert.Equal(phrases.Count, cadences.Count);
            Assert.Equal(phrases.Select(p => p.Close == LullyClose.OnDominant), cadences.Select(c => c.Cadence.Kind == NoteCadenceKind.HalfCadence));
            Assert.Equal(phrases.Select(p => new CadenceKey(p.Key.Tonic, p.Key.Minor)), cadences.Select(c => c.Cadence.Key));
            Assert.All(cadences, c => Assert.False(c.Cadence.Evaded));
            Assert.All(cadences.Where(c => c.Cadence.Kind != NoteCadenceKind.HalfCadence), c => Assert.Equal(c.Cadence.Key!.TonicPitchClass, c.Cadence.GoalPitchClass));
            Assert.Contains(cadences, c => c.Cadence.Kind == NoteCadenceKind.LowestFromTheFifth);
            Assert.DoesNotContain(cadences, c => c.Cadence.Kind is NoteCadenceKind.LowestGoesElsewhere or NoteCadenceKind.NotCompleted);
            Assert.All(cadences, c => Assert.NotNull(CadencePassage(piece.Composition, c)));
            Assert.Equal(cadences.Count - 1, cadences.FindIndex(c => c.Cadence.EndsThePiece));
            Assert.Equal(0, cadences[^1].Cadence.GoalAboveFinal);
            Assert.NotNull(piece.Composition.GetAnnotationChannel());
        }

        static object? CadencePassage(Composition score, Zylafaun.Services.Generators.Counterpoint.NoteRoles.CompositionCadence cadence)
            => Zylafaun.Services.Generators.Counterpoint.NoteRoles.CadencePassage.Read(score, cadence);
    }

    [Fact]
    public void ACadenceBox_SpeaksOfTheKey_NotOfAMode()
    {
        var piece = LullyStyleComposer.Compose(new LullyStyleRequest("Sarabande", 1, true, 1));
        var cadences = Zylafaun.Services.Generators.Counterpoint.NoteRoles.CompositionCadences.Read(piece.Composition);
        var told = cadences.Select(c => string.Join(" / ", Zylafaun.Views.EventPropertiesDialog.CadenceLines(c)
            .Concat(Zylafaun.Views.CadencePassageWords.Lines(piece.Composition, c).Select(l => l.Text)))).ToList();
        if (Environment.GetEnvironmentVariable("LULLY_BOXES") is { Length: > 0 } file) File.WriteAllLines(file, told);
        Assert.All(told, t => { Assert.DoesNotContain("mode", t); Assert.DoesNotContain("sings", t); Assert.DoesNotContain("clausula", t); });
        Assert.Contains(told, t => t.StartsWith("[Half cadence](glossary:deceptive-half-perfect-authentic-phrygian-half) on "));
        Assert.Contains("G is the [tonic](glossary:tonal-tonality-tonic) of G minor", told[^1]);
        Assert.Equal("F sharp", new CadenceKey(5, true).NameOf(6));
        Assert.Equal("B flat major", new CadenceKey(-2, false).Name);
    }

    [Fact]
    public void TheCadences_AreSavedWithThePiece()
    {
        string path = Path.Combine(Path.GetTempPath(), $"lully-{Guid.NewGuid():N}.zycomp");
        try
        {
            var written = Composed.Value[("Menuet", 2)].Composition;
            CompositionFileService.Save(written, path, storeDerivedAnnotations: true, storeGenerativeTree: true);
            Assert.Equal(Zylafaun.Services.Generators.Counterpoint.NoteRoles.CompositionCadences.Read(written),
                Zylafaun.Services.Generators.Counterpoint.NoteRoles.CompositionCadences.Read(CompositionFileService.Load(path).Composition));
        }
        finally { File.Delete(path); }
    }

    // ── D608 ninth amendment ────────────────────────────────────────────────

    /// <summary>The user's report of 2027-01-01 on the canarie in G minor, 360615: "The runs of sixteenths are essentially unintelligible. And the
    /// surfeit of notes obscures the rhythm". Lully's three canaries have no beat with all six sixteenths struck and no quick sixteenth in the
    /// basse; dotted and even eighths meet in 26 of 100 of his beats, and met in 50 of the program's.</summary>
    [Fact]
    public void ACanarie_KeepsItsDottedBeat()
    {
        int beats = 0, mixed = 0;
        foreach (var piece in SideBySide.Compose(Enumerable.Range(1, 11).Select(i => (long)i).Append(360615), seed => LullyStyleComposer.Compose(new LullyStyleRequest("Canarie", seed))))
            foreach (var strain in piece.Music.Strains)
                for (long beat = -strain.Meter.Upbeat; beat + LullyBeatRhythms.Beat <= strain.End; beat += LullyBeatRhythms.Beat)
                {
                    int all = strain.Parts.Aggregate(0, (places, part) => places | LullyBeatRhythms.Struck(part, beat)), basse = LullyBeatRhythms.Struck(strain.Parts[4], beat);
                    beats++;
                    Assert.NotEqual("xxxxxx", LullyBeatRhythms.Write(all));
                    Assert.Equal(0, basse & LullyBeatRhythms.Read(".x...x"));
                    if ((all & LullyBeatRhythms.Read("..xx..")) == LullyBeatRhythms.Read("..xx..")) mixed++;
                }
        Assert.True(beats > 300);
        Assert.True(mixed * 100 < 36 * beats, $"{mixed} of {beats}");
    }

    /// <summary>His word of 2027-01-01 on pieces 363 and 364, one canarie at 150 and at 106 quarter notes a minute: "106 is right, make that the default."</summary>
    [Fact]
    public void ACanarie_IsAt106QuartersAMinute() => Assert.Equal(106, LullyStyleComposer.TempoOf("Canarie"));

    [Fact]
    public void ABeat_CostsTheMoreTheSeldomerLullyHasIt_AndOnlyInTheCanarie()
    {
        var dances = LullyStyleTables.InProgram.Dances;
        Assert.All(dances.Where(d => d.Key != "Canarie"), d => { Assert.False(d.Value.Together.Counts); Assert.Equal(0, d.Value.Together.Cost(0, 63)); Assert.False(d.Value.OfTheBasse.HasNot(63)); });
        var together = dances["Canarie"].Together;
        int P(string places) => LullyBeatRhythms.Read(places);
        Assert.Equal(96, dances["Canarie"].BeatRhythms.Values.Sum());
        Assert.Equal(0, together.Cost(P("x..xx."), P("x.....")));                           // struck already
        Assert.InRange(together.Cost(P("x..xx."), P("..x...")), 0.5, 2);                    // an even eighth against the dotted beat
        Assert.True(together.Cost(P("x..xx."), P(".....x")) > 0);
        Assert.Equal(LullyBeatRhythms.Nowhere, together.Cost(P("x.xxxx"), P(".x....")));    // all six
        Assert.True(dances["Canarie"].OfTheBasse.HasNot(P("....xx")));
        Assert.False(dances["Canarie"].OfTheBasse.HasNot(P("x..xx.")));
        Assert.Equal(-LullyBeatRhythms.Beat, LullyBeatRhythms.BeatOf(-1));
        Assert.Equal("..x...", LullyBeatRhythms.Write(LullyBeatRhythms.At(LullyNote.Quarter / 2, 0)));
    }

    // ── D608 eighth amendment ───────────────────────────────────────────────

    /// <summary>The user's report of 2026-12-30: "the annotation lane does not show the harmonic tension values."</summary>
    [Theory, MemberData(nameof(Kinds))]
    public void WhereverANoteIsStruck_TheLaneHasItsTension(string kind)
    {
        foreach (int seed in new[] { 1, 2 })
        {
            var score = Composed.Value[(kind, seed)].Composition;
            var loaded = CompositionMapper.FromFileDto(CompositionMapper.ToFileDto(score, null, storeDerivedTags: true));
            foreach (var piece in new[] { score, loaded })
            {
                var tags = piece.Measures.SelectMany(m => m.GetChannelBar(piece.GetAnnotationChannel()!.ChannelIndex)!.Events.OfType<ZyHarmonicTension>()).ToList();
                var struck = piece.GetSurfaceChannelsByScoreOrder().SelectMany(c => Notes(piece, c.ChannelIndex)).Where(n => !n.Tie.HasFlag(TieFlags.Left)).Select(n => n.AbsoluteStartTime).Distinct().Order();
                Assert.Equal(struck, tags.Select(t => t.AbsoluteStartTime));
                Assert.True(tags.Average(t => t.Tension) > 5);
            }
        }
    }

    [Fact]
    public void WhatSoundsTogether_IsNamedByTheNotesAboveTheBass()
    {
        var bass = Pitch("E3");
        ulong heard = new[] { "C4", "G#4", "B4", "E5" }.Aggregate(0UL, (all, note) => all | LullySonority.Bit(bass, Pitch(note)));
        Assert.Equal("3 5 b6", LullySonority.Name(heard));   // the chord of the chaconne's measure 54, "I don't believe that's right"
        Assert.Equal(heard, LullySonority.Read("3 5 b6"));
        var tables = LullyStyleTables.InProgram;
        Assert.Equal(0, tables.SonorityCost(LullySonority.Read("3 5")));
        Assert.Equal(LullyStyleTables.SonorityRare, tables.SonorityCost(LullySonority.Read(tables.Sonorities.First(s => s.Value == 1).Key)));
        Assert.Equal(LullyStyleTables.SonorityNowhere, tables.SonorityCost(LullySonority.Read("b2 #4 7")));
        Assert.All(tables.Sonorities.Keys, name => Assert.Equal(name, LullySonority.Name(LullySonority.Read(name))));

        static LullyPitch Pitch(string name) => new(((name[^1] - '0') * 7) + "CDEFGAB".IndexOf(name[0]), name.Contains('#') ? 1 : 0);
    }

    /// <summary>In 1,000 beats of Lully's 3.7 have a sonority that no other piece of his has. The writer had 7.9 that he has nowhere, and now 1.</summary>
    [Fact]
    public void HardlyAnythingSoundsTogether_ThatLullyHasNowhere()
    {
        int beats = 0, nowhere = 0;
        var known = LullyStyleTables.InProgram.Sonorities;
        foreach (var piece in Composed.Value.Values)
            foreach (var strain in piece.Music.Strains)
                for (long at = strain.Chords[0].On; at < strain.Chords[^1].Off; at += strain.Meter.Unit)
                {
                    var now = strain.Parts.Select(part => part.FirstOrDefault(n => n.On <= at && n.Off > at && n.Pitch != null)?.Pitch).ToList();
                    if (now[^1] is not { } bass || now.Count(p => p != null) < 3) continue;
                    beats++;
                    if (!known.ContainsKey(LullySonority.Name(now.Where(p => p != null).Aggregate(0UL, (all, p) => all | LullySonority.Bit(bass, p!.Value))))) nowhere++;
                }
        Assert.True(beats > 5000);
        Assert.True(nowhere * 1000 < 3.7 * beats, $"{nowhere} of {beats}");
    }

    // ── D608 sixth amendment ────────────────────────────────────────────────

    private static List<(ulong On, ulong Length, int Pitch, TieFlags Tie)> Played(Composition score, string staff)
        => Notes(score, staff).Select(n => (n.AbsoluteStartTime, n.MetricChronons ?? 0, n.MidiNoteNum, n.Tie)).ToList();

    /// <summary>Oboes with the violins and bassoons with the cellos, note for note; nothing doubles the violas.</summary>
    [Theory, MemberData(nameof(Kinds))]
    public void WoodwindsDoubleTheOuterParts_AndNoneOfTheInnerOnes(string kind)
    {
        foreach (var (_, piece) in Composed.Value.Where(p => p.Key.Dance == kind))
        {
            var score = piece.Composition;
            var staves = StavesOf(piece).ToList();
            if (!HasTrios(piece)) Assert.Equal(Played(score, Strings[0]), Played(score, staves[0]));
            if (staves.Contains("Bassoons")) Assert.Equal(Played(score, Strings[4]), Played(score, "Bassoons"));
            Assert.Equal(kind == "Passacaille", !staves.Contains("Bassoons"));
            // Every staff has an instrument the notation and a General MIDI synthesizer know by that name.
            foreach (var channel in score.GetSurfaceChannelsByScoreOrder())
            {
                string instrument = channel.Instrument!.Name;
                Assert.Equal(instrument, Zylafaun.Services.Notation.ClefPractice.Recognise(instrument)!.Family);
                Assert.Contains(instrument, Enumerable.Range(0, Zylafaun.Services.Midi.GeneralMidiSounds.Count).Select(Zylafaun.Services.Midi.GeneralMidiSounds.Name));
                Assert.StartsWith(instrument.ToLowerInvariant(), channel.Name.Split('(')[^1].ToLowerInvariant());
            }
        }
    }

    /// <summary>In a couplet for three parts the woodwinds have the two upper ones, the three viola staves the bass
    /// together, and violins, cellos and bassoons are silent from its second beat on. No note of the piece is lost or added.</summary>
    [Theory, InlineData("Chaconne", "Oboes"), InlineData("Passacaille", "Flutes")]
    public void InACoupletForThreeParts_TheWoodwindsPlayAlone_OverTheViolas(string kind, string upper)
    {
        int trios = 0;
        foreach (var (_, piece) in Composed.Value.Where(p => p.Key.Dance == kind))
        {
            var (score, strain) = (piece.Composition, Assert.Single(piece.Music.Strains));
            ulong measure = score.Measures[0].Duration, beat = Quarter;
            var staves = StavesOf(piece).ToDictionary(s => s, s => Notes(score, s));
            // Consecutive phrases of one couplet make one time.
            foreach (var trio in strain.Phrases.Where(p => p.Name!.Contains("trio") && !p.Name.EndsWith("again")))
            {
                trios++;
                ulong from = ((ulong)trio.FirstMeasure * measure) + beat, to = (ulong)(trio.FirstMeasure + 8) * measure;
                List<(ulong, int)> In(string staff) => staves[staff].Where(n => n.AbsoluteStartTime >= from && n.AbsoluteStartTime < to).Select(n => (n.AbsoluteStartTime, n.MidiNoteNum)).ToList();
                foreach (string silent in new[] { Strings[0], Strings[4], "Bassoons" }.Where(staves.ContainsKey))
                    Assert.DoesNotContain(staves[silent], n => n.AbsoluteStartTime < to && n.AbsoluteStartTime + n.MetricChronons > from);
                Assert.NotEmpty(In(upper + " 1"));
                Assert.NotEmpty(In(upper + " 2"));
                Assert.NotEqual(In(upper + " 1"), In(upper + " 2"));
                Assert.NotEmpty(In(Strings[2]));
                Assert.Equal(In(Strings[2]), In(Strings[1]));
                Assert.Equal(In(Strings[2]), In(Strings[3]));
            }
            // The doubled notes counted once, the score holds the composed ones.
            var composed = strain.Parts.SelectMany(p => p).Where(n => n.Pitch != null)
                .Select(n => ((ulong)n.On * (ChrononTime.CHRONONS_PER_WHOLE_NOTE / (ulong)LullyNote.Whole), n.Pitch!.Value.Midi)).ToHashSet();
            var written = staves.Values.SelectMany(s => s).Where(n => !n.Tie.HasFlag(TieFlags.Left)).Select(n => (n.AbsoluteStartTime, n.MidiNoteNum)).ToHashSet();
            Assert.True(composed.SetEquals(written), $"{composed.Except(written).Count()} lost, {written.Except(composed).Count()} added");
        }
        Assert.True(trios > 0);
    }

    [Fact]
    public void StringsAlone_AreTheFiveParts_WithoutDoublings()
    {
        foreach (string kind in new[] { "Gavotte", "Chaconne" })
        {
            var request = new LullyStyleRequest(kind, 3, Strains: kind == "Chaconne" ? new[] { 57 } : null, StrainsRepeated: false);
            var alone = LullyStyleComposer.Compose(request with { Instruments = LullyInstruments.StringsAlone });
            Assert.Equal(Strings, alone.Composition.GetSurfaceChannelsByScoreOrder().Select(c => c.Name));
            for (int p = 0; p < 5; p++)
            {
                Assert.Equal(Line(Composed.Value[(kind, 3)], p), Line(alone, p));
                Assert.Equal(alone.Music.Strains.SelectMany(s => s.Parts[p]).Count(n => n.Pitch != null), Notes(alone.Composition, Strings[p]).Count(n => !n.Tie.HasFlag(TieFlags.Left)));
            }
        }
    }

    /// <summary>Every instrument can play what it is given, but for the B flat and B below the cello's lowest string, which
    /// the basse de violon had.</summary>
    [Fact]
    public void EveryInstrument_CanPlayItsNotes()
    {
        var lowest = new Dictionary<string, int> { ["Flute"] = 60, ["Oboe"] = 58, ["Bassoon"] = 34, ["Violin"] = 55, ["Viola"] = 48, ["Cello"] = 34 };
        int cello = 0, belowTheString = 0;
        foreach (var (key, piece) in Composed.Value)
            foreach (var channel in piece.Composition.GetSurfaceChannelsByScoreOrder())
            {
                var notes = Notes(piece.Composition, channel.ChannelIndex);
                Assert.True(notes.Min(n => n.MidiNoteNum) >= lowest[channel.Instrument!.Name], $"{key}: {channel.Name} goes down to {notes.Min(n => n.MidiNoteNum)}");
                if (channel.Instrument.Name != "Cello") continue;
                cello += notes.Count;
                belowTheString += notes.Count(n => n.MidiNoteNum < 36);
            }
        if (Environment.GetEnvironmentVariable("LULLY_RANGES") is { Length: > 0 } file) File.WriteAllText(file, $"{belowTheString} of {cello} notes of the cellos lie below C");
        Assert.True(belowTheString * 50 < cello, $"{belowTheString} of {cello}");
    }

    /// <summary>With LULLY_SCORES a folder, the pieces of its Guide.txt are written there. LULLY_OWN names the
    /// folder of Lully's own dances that stand beside generated ones, written by the measuring tool.</summary>
    [Fact]
    public void ListeningPieces()
    {
        string folder = Environment.GetEnvironmentVariable("LULLY_SCORES") ?? "", own = Environment.GetEnvironmentVariable("LULLY_OWN") ?? "";
        if (folder.Length == 0) return;
        Directory.CreateDirectory(folder);
        var pieces = new List<(string Title, Func<LullyStylePiece> Make)>();
        void Generated(string title, LullyStyleRequest request) => pieces.Add((title, () => LullyStyleComposer.Compose(request)));
        void Lullys(string title, string file, int tempo) => pieces.Add((title, () =>
        {
            var dance = System.Text.Json.JsonSerializer.Deserialize<LullyPiece>(File.ReadAllText(Path.Combine(own, file)))!;
            return LullyStyleComposer.Write(dance, new LullyStyleRequest(dance.Kind, 0, QuartersPerMinute: tempo));
        }));
        Generated("329 Menuet in G minor", new LullyStyleRequest("Menuet", 1, true, 1));
        Generated("330 Sarabande in G minor", new LullyStyleRequest("Sarabande", 1, true, 1));
        Generated("331 the sarabande of 330 with its trills", new LullyStyleRequest("Sarabande", 1, true, 1, Trills: LullyTrillWriting.WrittenInNotes));
        Generated("332 Gavotte in A minor", new LullyStyleRequest("Gavotte", 1, true, 3));
        Generated("333 Bourrée in C major", new LullyStyleRequest("Bourrée", 1, false, 0));
        Generated("334 Marche in C major", new LullyStyleRequest("Marche", 1, false, 0));
        Generated("335 Entrée in D minor", new LullyStyleRequest("Entrée", 1, true, 2));
        Generated("336 Canarie in F major", new LullyStyleRequest("Canarie", 1, false, -1));
        // Pairs in one key and form, one of the two by Lully (LWV 59, 8, 53 and 61; the last two 59 and 56): Answers.txt says which.
        Generated("337 menuet in F major, the first", new LullyStyleRequest("Menuet", 2, false, -1, new[] { 8, 12 }));
        Lullys("338 menuet in F major, the second", "menuet.json", LullyStyleComposer.TempoOf("Menuet"));
        Lullys("339 sarabande in G minor, the first", "sarabande.json", LullyStyleComposer.TempoOf("Sarabande"));
        Generated("340 sarabande in G minor, the second", new LullyStyleRequest("Sarabande", 2, true, 1, new[] { 8, 14 }));
        Lullys("341 gavotte in A minor, the first", "gavotte.json", LullyStyleComposer.TempoOf("Gavotte"));
        Generated("342 gavotte in A minor, the second", new LullyStyleRequest("Gavotte", 2, true, 3, new[] { 4, 10 }));
        Generated("343 bourrée in F major, the first", new LullyStyleRequest("Bourrée", 2, false, -1, new[] { 8, 10 }));
        Lullys("344 bourrée in F major, the second", "bourree.json", LullyStyleComposer.TempoOf("Bourrée"));
        Generated("345 Ouverture in G minor", new LullyStyleRequest("Ouverture", 1, true, 1));
        Generated("346 Ouverture in C major", new LullyStyleRequest("Ouverture", 1, false, 0));
        Generated("347 Chaconne in G major", new LullyStyleRequest("Chaconne", 1, false, 1, new[] { 81 }));
        Generated("348 Passacaille in G minor", new LullyStyleRequest("Passacaille", 1, true, 1, new[] { 57 }));
        Generated("349 ouverture in F major, the first", new LullyStyleRequest("Ouverture", 2, false, -1, new[] { 13, 31, 13 }));
        Lullys("350 ouverture in F major, the second", "ouverture.json", LullyStyleComposer.TempoOf("Ouverture"));
        Lullys("351 chaconne in G major, the first", "chaconne.json", LullyStyleComposer.TempoOf("Chaconne"));
        Generated("352 chaconne in G major, the second", new LullyStyleRequest("Chaconne", 2, false, 1, new[] { 57 }));
        // The piece in which he heard the sevenths over the bass (ruling D608 seventh amendment): the number composes another piece since.
        Generated("354 Chaconne in F major", new LullyStyleRequest("Chaconne", 354805));
        // The canarie whose sixteenths he could not follow (ruling D608 ninth amendment), at the tempo it had then and at the one he chose, the kind's own since.
        Generated("363 Canarie in G minor", new LullyStyleRequest("Canarie", 360615, QuartersPerMinute: 150));
        Generated("364 the canarie of 363, slower", new LullyStyleRequest("Canarie", 360615));
        Parallel.ForEach(pieces, new ParallelOptions { MaxDegreeOfParallelism = 16 }, piece =>
        {
            var score = piece.Make().Composition;
            score.Title = piece.Title;
            (score.SoundfontOutputEnabled, score.PluginOutputEnabled) = (false, true);   // through SynfulOrchestra, each staff its instrument
            if (score.Definition is { } definition) score.RestoreDefinition(definition with { Title = piece.Title });
            CompositionFileService.Save(score, Path.Combine(folder, piece.Title + ".zycomp"), storeDerivedAnnotations: true, storeGenerativeTree: true);
        });
    }
}
