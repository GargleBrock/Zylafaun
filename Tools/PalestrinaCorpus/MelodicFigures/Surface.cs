namespace MelodicFigures;

/// <summary>One note of one voice, with everything the measurements need already resolved:
/// its spelling, its duration class, its accent position, and whether it ever sounds
/// dissonant. NOTHING here is reduced or removed — this commission measures the surface.</summary>
public sealed class SurfaceNote
{
    public required CorpusNote Note;
    public required NoteSpelling Spelling;
    public required string DurationClass, DurationCode;
    public required string MinimAccent, CrotchetPosition, CrotchetAccent;
    /// <summary>True when the note is dissonant against the sounding set at ANY instant while it
    /// sounds — sampled at its onset and at every attack-or-release boundary inside it. A note
    /// consonant at onset that turns dissonant when another voice moves is dissonant here,
    /// because a figure's dissonance is a fact about the sounding, not about the attack.</summary>
    public bool Dissonant;
    /// <summary>True when the note is dissonant at its own onset specifically. Reported beside
    /// the above for the quaver measurement, where approach and departure make the distinction
    /// meaningful.</summary>
    public bool DissonantAtOnset;

    public long OnTick => Note.OnTick;
    public long OffTick => Note.OffTick;
    public long Dur => Note.Dur;
    public int Pitch => Note.Pitch;
    public int DiatonicStep => Spelling.DiatonicStep;
}

/// <summary>One melodic motion between two ADJACENT notes of one voice. Adjacent means no gap:
/// the second begins exactly where the first ends. Any rest breaks adjacency, per the
/// commission, so a motion never spans a rest.</summary>
public sealed class Motion
{
    public required SurfaceNote From, To;
    public required int GenericSteps;      // signed diatonic step difference, up positive
    public required int Semitones;         // signed sounding difference
    public required string Name;           // "+M2", "-m3", …
    public int Size => Math.Abs(GenericSteps);
    public string Kind => Vocab.MotionKind(GenericSteps);
    public string Dir => Vocab.Direction(GenericSteps);
}

/// <summary>One voice's surface: its notes in order, and the motions between adjacent ones.
/// MotionAfter[i] is the motion leaving note i (null when note i is the last of its
/// adjacency run); so MotionAfter[i-1] is the motion arriving at note i.</summary>
public sealed class SurfaceVoice
{
    public required string Name, Position;
    public required List<SurfaceNote> Notes;
    public required List<Motion?> MotionAfter;
}

public static class SurfaceBuilder
{
    /// <summary>Builds every voice's surface for one movement. Returns null when the movement
    /// carries no spelling — every measurement in this commission names intervals by quality,
    /// which an unspelled source cannot support, and guessing a spelling from semitones would
    /// invent the very facts being measured.</summary>
    public static List<SurfaceVoice>? Build(Movement mov)
    {
        if (!mov.HasSpelling) return null;

        // Every attack-or-release boundary in the movement, once: the sampling grid the
        // dissonance test walks inside each note. Same construction DissonanceAnalyzer uses.
        var bounds = new SortedSet<long>();
        foreach (var v in mov.Voices)
            foreach (var n in v.Notes) { bounds.Add(n.OnTick); bounds.Add(n.OffTick); }
        var boundaryList = bounds.ToList();

        var voices = new List<SurfaceVoice>(mov.Voices.Count);
        foreach (var v in mov.Voices)
        {
            var notes = new List<SurfaceNote>(v.Notes.Count);
            foreach (var n in v.Notes)
            {
                if (n.Spelling is not { } sp) continue;      // a voice may be partly unspelled
                var (minimAccent, crotchetPos) = Vocab.AccentAt(mov, n.OnTick);
                var sn = new SurfaceNote
                {
                    Note = n,
                    Spelling = sp,
                    DurationClass = Vocab.DurationClass(n.Dur),
                    DurationCode = Vocab.DurationCode(n.Dur),
                    MinimAccent = minimAccent,
                    CrotchetPosition = crotchetPos,
                    CrotchetAccent = crotchetPos switch
                    {
                        "first-crotchet" => "accented",
                        "second-crotchet" => "unaccented",
                        _ => "off-crotchet",
                    },
                };
                sn.DissonantAtOnset = DissonanceAnalyzer.DissonantAt(mov, v, n, n.OnTick);
                sn.Dissonant = sn.DissonantAtOnset || DissonantLater(mov, v, n, boundaryList);
                notes.Add(sn);
            }

            var motions = new List<Motion?>(notes.Count);
            for (int i = 0; i < notes.Count; i++)
            {
                if (i + 1 >= notes.Count || notes[i + 1].OnTick != notes[i].OffTick)
                {
                    motions.Add(null);                       // a rest, or the end of the voice
                    continue;
                }
                var a = notes[i]; var b = notes[i + 1];
                int steps = b.DiatonicStep - a.DiatonicStep;
                int semis = b.Pitch - a.Pitch;
                motions.Add(new Motion
                {
                    From = a, To = b,
                    GenericSteps = steps, Semitones = semis,
                    Name = Vocab.Name(steps, semis),
                });
            }

            voices.Add(new SurfaceVoice
            {
                Name = v.Name, Position = v.Position, Notes = notes, MotionAfter = motions,
            });
        }
        return voices;
    }

    /// <summary>Whether the note becomes dissonant at any boundary strictly inside it.</summary>
    static bool DissonantLater(Movement mov, VoicePart voice, CorpusNote n, List<long> boundaries)
    {
        int i = boundaries.BinarySearch(n.OnTick);
        if (i < 0) i = ~i; else i++;
        for (; i < boundaries.Count && boundaries[i] < n.OffTick; i++)
            if (DissonanceAnalyzer.DissonantAt(mov, voice, n, boundaries[i])) return true;
        return false;
    }
}
