namespace Zylafaun.Services.Generators.Lully;

/// <summary>A phrase of a strain: its first measure, how many measures it has, how it closes and in which key.</summary>
public sealed record LullyPhrase(int FirstMeasure, int Measures, LullyClose Close, LullyKey Key)
{
    /// <summary>The earlier phrase of the strain whose opening this one takes over, -1 for none, and for how many measures.</summary>
    public int OpensLike { get; init; } = -1;
    public int MeasuresAlike { get; init; }

    /// <summary>What the phrase is called in the piece's tree, where it is more than a phrase; null elsewhere.</summary>
    public string? Name { get; init; }

    public int LastMeasure => FirstMeasure + Measures - 1;
}

/// <summary>How a phrase closes: on the tonic after the dominant, on the dominant, or another way.</summary>
public enum LullyClose { OnTonic, OnDominant, Other }

/// <summary>
/// One strain while its outer voices are being made (or read from a score): the dessus as a growing list of notes, the
/// bass note of every chord, and the places the choices of the next note look back to. Times are ticks from the
/// strain's first bar line, so an upbeat has a time below zero.
/// </summary>
public sealed class LullyStrainLine
{
    public LullyMeter Meter { get; }
    public IReadOnlyList<LullyChordSpan> Chords { get; set; }
    public IReadOnlyList<LullyPhrase> Phrases { get; set; }
    public long End { get; set; }

    public List<long> On { get; } = new();
    public List<long> Length { get; } = new();
    public List<int> Step { get; } = new();
    public List<int> BassStep { get; } = new();      // one for each chord

    public LullyStrainLine(LullyMeter meter, IReadOnlyList<LullyChordSpan> chords, IReadOnlyList<LullyPhrase> phrases, long end)
    {
        Meter = meter; Chords = chords; Phrases = phrases; End = end;
    }

    public LullyStrainLine Copy()
    {
        var copy = new LullyStrainLine(Meter, Chords, Phrases, End);
        copy.On.AddRange(On); copy.Length.AddRange(Length); copy.Step.AddRange(Step); copy.BassStep.AddRange(BassStep);
        return copy;
    }

    public int ChordAt(long time)
    {
        int low = 0, high = Chords.Count - 1, found = 0;
        while (low <= high)
        {
            int middle = (low + high) / 2;
            if (Chords[middle].On <= time) { found = middle; low = middle + 1; } else high = middle - 1;
        }
        return found;
    }

    /// <summary>The measure a time belongs to; the upbeat belongs to the measure that follows it.</summary>
    public int MeasureOf(long time) => (int)Math.Floor((time + Meter.Upbeat) / (double)Meter.Measure);

    public LullyPhrase PhraseAt(int measure)
    {
        foreach (var phrase in Phrases) if (measure <= phrase.LastMeasure) return phrase;
        return Phrases[^1];
    }

    /// <summary>The place in the dessus of a note that begins at a time and has a length, or -1.</summary>
    public int NoteAt(long on, long length, int before)
    {
        int low = 0, high = before - 1;
        while (low <= high)
        {
            int middle = (low + high) / 2;
            if (On[middle] == on) return Length[middle] == length ? middle : -1;
            if (On[middle] < on) low = middle + 1; else high = middle - 1;
        }
        return -1;
    }

    /// <summary>What is known when note <paramref name="index"/> of the dessus is chosen; its time and length and those of the note after it are known.</summary>
    public LullyMelodyContext MelodyContext(int index, long nextOn)
    {
        long on = On[index], length = Length[index];
        int chord = ChordAt(on), measure = MeasureOf(on);
        var phrase = PhraseAt(measure);
        long closeAt = phrase.LastMeasure * Meter.Measure;
        var c = new LullyMelodyContext
        {
            Previous = -1, PreviousMove = 9, BassBefore = -1,
            BassNow = chord < BassStep.Count ? BassStep[chord] : -1,
            Strength = Meter.Strength(on), Length = Meter.LengthClass(length),
            Chord = Chords[chord].Chord, Key = Chords[chord].Key,
            CloseKind = (int)phrase.Close, MeasuresToClose = Math.Clamp(phrase.LastMeasure - measure, 0, 3),
            Close = on <= closeAt && on + length > closeAt,
            BeforeClose = on < closeAt && nextOn >= closeAt && on + length <= closeAt,
            Highest = -1, Line = this, FirstArriving = chord + 1, Arriving = ArrivingUnder(index), PreviousHeldAs = -1, PreviousSeventh = -1,
        };
        int next = nextOn < End ? ChordAt(nextOn) : chord;
        c.ChordChangesNext = next != chord; c.NextChord = Chords[next].Chord;
        long phraseStart = (phrase.FirstMeasure * Meter.Measure) - Meter.Upbeat;
        for (int k = index - 1; k >= 0 && On[k] >= phraseStart; k--) if (Step[k] > c.Highest) c.Highest = Step[k];
        if (index > 0)
        {
            c.Previous = Step[index - 1];
            int before = ChordAt(On[index - 1]);
            c.BassBefore = before < BassStep.Count ? BassStep[before] : -1;
            c.PreviousMove = index > 1 ? LullyOuterVoiceChoices.MoveBucket(Step[index - 1] - Step[index - 2]) : 9;
            c.PreviousLength = Meter.LengthClass(Length[index - 1]);
            c.PreviousMember = Chords[before].Chord.MemberOnLetter(((Step[index - 1] % 7) + 7) % 7);
            c.SameChord = before == chord;
            int arrived = ArrivingUnder(index - 1);
            if (arrived > 0) c.PreviousHeldAs = LullyOuterVoiceChoices.HeldAs(FifthsOf(index - 1), Chords[before + arrived].Chord);
            c.PreviousSeventh = LullySevenths.KindOf(FifthsOf(index - 1), Chords[before + arrived].Chord.BassFifths, Chords[before + arrived].Chord);
            c.PreviousPassed = arrived == 0 && Meter.Strength(On[index - 1]) == 3;
        }
        (c.MoveBack1, c.NoteBack1) = Back(index, 1); (c.MoveBack2, c.NoteBack2) = Back(index, 2);
        (c.MoveBack4, c.NoteBack4) = Back(index, 4); (c.MoveBack8, c.NoteBack8) = Back(index, 8);
        return c;
    }

    /// <summary>How many chords begin under a note of the dessus while it sounds.</summary>
    public int ArrivingUnder(int index)
    {
        long off = On[index] + Length[index];
        int chord = ChordAt(On[index]), count = 0;
        while (chord + count + 1 < Chords.Count && Chords[chord + count + 1].On < off) count++;
        return count;
    }

    // a note's place on the line of fifths: as its chord has it, or as the key has it where it stands outside the chord
    private int FifthsOf(int index)
    {
        var span = Chords[ChordAt(On[index])];
        int letter = ((Step[index] % 7) + 7) % 7, member = span.Chord.MemberOnLetter(letter);
        return member != 4 ? span.Chord.NoteFifths(member) : span.Key.ScaleFifths(letter, rising: false);
    }

    /// <summary>True for a leading tone of the dessus that is still held when the minor chord on its tonic begins. It has to rise to
    /// the tonic: of the places in Lully's scores where a note is held so, it does in every one.</summary>
    public bool MustRise(int index)
    {
        int arriving = ArrivingUnder(index);
        if (arriving == 0) return false;
        int fifths = FifthsOf(index), chord = ChordAt(On[index]);
        for (int c = chord + 1; c <= chord + arriving; c++)
            if (Chords[c].Chord is { Kind: LullyChordKind.Minor or LullyChordKind.MinorSeventh } held && fifths - held.Root == 5) return true;
        return false;
    }

    /// <summary>True when a note of the dessus that has to rise does not: the next one is another, or a rest or the end comes after it.</summary>
    public bool FailsToRise(int index)
        => MustRise(index) && (index + 1 >= Step.Count || Step[index + 1] != Step[index] + 1 || On[index + 1] != On[index] + Length[index]);

    // the move made at the same place some measures before, where the notes there had the same lengths
    private (int Move, int Note) Back(int index, int measures)
    {
        if (index == 0) return (LullyOuterVoiceChoices.NoLikePlace, 0);
        long shift = measures * Meter.Measure;
        int there = NoteAt(On[index] - shift, Length[index], index);
        if (there < 1 || On[there - 1] != On[index - 1] - shift) return (LullyOuterVoiceChoices.NoLikePlace, 0);
        return (Step[there] - Step[there - 1], Step[there]);
    }

    /// <summary>What is known when the bass note of a chord is chosen.</summary>
    public LullyBassContext BassContext(int chord)
    {
        var span = Chords[chord];
        int measure = MeasureOf(span.On);
        var phrase = PhraseAt(measure);
        long closeAt = phrase.LastMeasure * Meter.Measure;
        var c = new LullyBassContext
        {
            Previous = chord > 0 ? BassStep[chord - 1] : -1,
            PreviousMove = chord > 1 ? LullyOuterVoiceChoices.MoveBucket(BassStep[chord - 1] - BassStep[chord - 2]) : 9,
            Close = span.On <= closeAt && span.Off > closeAt, BeforeClose = span.Off == closeAt,
            CloseKind = (int)phrase.Close, Strength = Meter.Strength(span.On),
        };
        (c.MoveBack1, _) = BassBack(chord, 1); (c.MoveBack2, _) = BassBack(chord, 2);
        (c.MoveBack4, c.NoteBack4) = BassBack(chord, 4); (c.MoveBack8, _) = BassBack(chord, 8);
        return c;
    }

    private (int Move, int Note) BassBack(int chord, int measures)
    {
        if (chord == 0) return (LullyOuterVoiceChoices.NoLikePlace, 0);
        long at = Chords[chord].On - (measures * Meter.Measure);
        int there = ChordAt(at);
        if (there < 1 || there >= chord || Chords[there].On != at || Chords[there - 1].On != Chords[chord - 1].On - (measures * Meter.Measure)) return (LullyOuterVoiceChoices.NoLikePlace, 0);
        return (BassStep[there] - BassStep[there - 1], BassStep[there]);
    }
}
