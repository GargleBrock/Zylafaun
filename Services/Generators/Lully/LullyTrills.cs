namespace Zylafaun.Services.Generators.Lully;

/// <summary>Where the dessus has a trill, by the shares counted in the scores.</summary>
public static class LullyTrills
{
    /// <summary>The name of a note's place in the table of trills: before the close, at it, or elsewhere; its length;
    /// where the line goes next; and how it came.</summary>
    public static string? Place(LullyStrainLine line, int index)
    {
        if (index == 0 || index + 1 >= line.On.Count || line.Length[index] < line.Meter.Unit) return null;
        long on = line.On[index], off = on + line.Length[index], unit = line.Meter.Unit;
        var phrase = line.PhraseAt(line.MeasureOf(on));
        long close = phrase.LastMeasure * line.Meter.Measure;
        bool before = off == close || line.On[index + 1] == close
            || (index + 2 < line.On.Count && line.On[index + 2] == close && line.Length[index + 1] < line.Length[index]);
        string place = before ? "before" : on == close ? "at" : "else";
        string length = line.Length[index] >= 2 * unit ? "long" : line.Length[index] > unit ? "dotted" : "beat";
        return $"{place} {length} {Way(line.Step[index + 1] - line.Step[index])} {Way(line.Step[index] - line.Step[index - 1])}";
    }

    private static string Way(int move) => move switch { 0 => "same", 1 => "up", -1 => "down", _ => "leap" };

    public static void Mark(LullyStrainLine line, IReadOnlyList<LullyNote> dessus, IReadOnlyDictionary<string, double> shares, Random random)
    {
        for (int i = 0; i < dessus.Count; i++)
            if (Place(line, i) is { } place && shares.TryGetValue(place, out double share) && random.NextDouble() < share && !(i > 0 && dessus[i - 1].Trill))
                dessus[i].Trill = true;
    }

    /// <summary>The line with its trills written in notes, at a tempo in quarter notes a minute: a shake in eight to twelve notes a second,
    /// from the note above, which is the scale's or the chord's where the trill stands.</summary>
    public static List<LullyNote> PlayedOut(IReadOnlyList<LullyNote> line, IReadOnlyList<LullyChordSpan> chords, int quartersPerMinute)
    {
        long shake = LullyNote.Quarter / 4;
        while (quartersPerMinute / 60.0 * LullyNote.Quarter / shake < 7.5) shake /= 2;
        var result = new List<LullyNote>();
        foreach (var note in line)
        {
            var chord = chords.LastOrDefault(c => c.On <= note.On);
            if (!note.Trill || note.Pitch is not { } pitch || chord == null) { result.Add(note); continue; }
            int letter = (pitch.Step + 1) % 7, member = chord.Chord.MemberOnLetter(letter);
            int fifths = member < 4 ? chord.Chord.NoteFifths(member) : chord.Key.ScaleFifths(letter, rising: false);
            result.AddRange(PlayedOut(note, LullyPitch.At(pitch.Step + 1, fifths), shake));
        }
        return result;
    }

    /// <summary>
    /// The notes a trill is played with: it begins on the note above, alternates, and rests on the written note for the
    /// last part of its length. <paramref name="beat"/> is the length of one shake.
    /// </summary>
    public static List<LullyNote> PlayedOut(LullyNote note, LullyPitch above, long shake)
    {
        var result = new List<LullyNote>();
        int shakes = (int)(note.Length * 2 / 3 / shake);
        shakes -= shakes % 2;
        if (shakes < 2) { result.Add(note); return result; }
        long at = note.On;
        for (int i = 0; i < shakes; i++)
        {
            bool last = i == shakes - 1;
            long length = last ? note.Off - at : shake;
            result.Add(new LullyNote { On = at, Length = length, Pitch = i % 2 == 0 ? above : note.Pitch });
            at += length;
        }
        return result;
    }
}
