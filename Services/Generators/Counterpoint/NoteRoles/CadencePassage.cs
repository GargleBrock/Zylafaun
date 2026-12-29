using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;

namespace Zylafaun.Services.Generators.Counterpoint.NoteRoles
{
    /// <summary>One voice's note in the passage; notes tied together are one.</summary>
    /// <param name="Step">The written letter counted from the bottom of the pitch range, seven to an octave.</param>
    /// <param name="Name">The written name without its octave: "E sharp".</param>
    /// <param name="OutsideTheMode">A tone the piece's scale does not hold.</param>
    /// <param name="BeginsASoggetto">The first note of an entry of imitation.</param>
    public sealed record PassageNote(ulong Start, ulong End, int Pitch, int Step, string Name,
        DissonanceRole Dissonance, bool OutsideTheMode, bool BeginsASoggetto)
    {
        public bool IsSuspended => Dissonance is DissonanceRole.Suspension76 or DissonanceRole.Suspension43
            or DissonanceRole.Suspension23 or DissonanceRole.Suspension98;
    }

    /// <summary>One voice by its name on the staff, with its notes from before the passage to after it.</summary>
    public sealed record PassageVoice(string Name, IReadOnlyList<PassageNote> Notes)
    {
        public PassageNote? At(ulong moment) => Notes.FirstOrDefault(n => n.Start <= moment && n.End > moment);

        /// <summary>The note that leads straight to <paramref name="note"/>; null after a rest.</summary>
        public PassageNote? Before(PassageNote note) => Notes.FirstOrDefault(n => n.End == note.Start);

        /// <summary>The note that follows <paramref name="note"/> at once; null before a rest.</summary>
        public PassageNote? After(PassageNote note) => Notes.FirstOrDefault(n => n.Start == note.End);
    }

    /// <summary>What sounds together: its name ("C major", "D, E and A" where it is no triad), and the
    /// pitch class of a triad's root, -1 where it is none.</summary>
    /// <param name="Major">Whether its third is major; null where it has none.</param>
    /// <param name="Lowest">The lowest note's name where that is not the triad's root.</param>
    /// <param name="RootName">The root's written name, "G"; null where the notes make no triad.</param>
    public sealed record PassageChord(string Name, int Root, bool? Major, IReadOnlySet<int> Tones, string? Lowest, string? RootName = null)
    {
        /// <summary>A major or minor triad none of whose notes is its fifth.</summary>
        public bool LacksItsFifth => Major is not null && !Tones.Contains((Root + 7) % 12) && !Tones.Contains((Root + 6) % 12);
    }

    /// <summary>One beat of the passage, counted from 1 in its measure. No chord: every voice rests.</summary>
    /// <param name="BeatsInMeasure">The number of beats its measure has.</param>
    public sealed record PassageBeat(ulong At, int Measure, int Beat, PassageChord? Chord, int BeatsInMeasure = 0);

    /// <summary>
    /// Ruling C50 ninth amendment (2026-12-28, his order: "The cadence markers should explain what's
    /// happening in the two beats before the cadence chord, the cadence chord, and the beat after the
    /// cadence chord"). A cadence read from the notes as they stand: the two beats before its chord, the
    /// chord with the number of beats it lasts, and the first beat on which something else sounds, or
    /// nothing. A beat is the time signature's.
    /// </summary>
    public sealed record CadencePassage(IReadOnlyList<PassageBeat> Before, PassageBeat Arrival, int BeatsHeld,
        PassageBeat? After, IReadOnlyList<PassageVoice> Voices)
    {
        private static readonly string[] Letters = { "C", "D", "E", "F", "G", "A", "B" };

        public static CadencePassage? Read(Composition? composition, CompositionCadence cadence)
        {
            if (composition is null) return null;
            var measures = composition.Measures;
            int here = measures.Select((m, i) => (m, i)).Where(x => x.m.StartTime <= cadence.Arrival && x.m.StartTime + x.m.Duration > cadence.Arrival)
                .Select(x => x.i).DefaultIfEmpty(-1).First();
            if (here < 0) return null;

            // The scale the agent wrote in: seven tones, or eight where B flat stands beside B.
            var scale = composition.Idioms[0].Idiom?.PitchClassSet;
            bool Outside(int pitch) => scale is { IsDefault: false, Length: 7 or 8 } held && !held.Contains(pitch % 12);

            // From the measure before the last one before the arrival to as far as the chord may be held.
            int first = Math.Max(0, here - 2);
            var voices = new List<PassageVoice>();
            foreach (var staff in measures.SelectMany(m => m.GetAllEvents()).OfType<ZyNote>().Where(n => n.MetricChronons is > 0).GroupBy(n => n.Channel).OrderBy(g => g.Key))
            {
                var notes = NotesOf(staff.Where(n => n.AbsoluteStartTime + n.MetricChronons!.Value > measures[first].StartTime).OrderBy(n => n.AbsoluteStartTime), Outside);
                string? name = composition.GetChannelMetadata(staff.Key)?.Name;
                voices.Add(new PassageVoice(string.IsNullOrWhiteSpace(name) ? $"Voice {staff.Key}" : name, notes));
            }

            var beats = BeatsFrom(measures, first).ToList();
            int at = beats.FindIndex(b => b.At == cadence.Arrival);
            if (at < 0) return null;
            PassageBeat Heard((ulong At, int Measure, int Beat, int Of) b) => new(b.At, b.Measure, b.Beat, ChordAt(voices, b.At), b.Of);
            var arrival = Heard(beats[at]);
            int next = at + 1;
            while (next < beats.Count && Lasts(arrival.Chord, ChordAt(voices, beats[next].At))) next++;
            return new CadencePassage(beats.Skip(Math.Max(0, at - 2)).Take(Math.Min(2, at)).Select(Heard).ToList(), arrival, next - at,
                next < beats.Count ? Heard(beats[next]) : null, voices);
        }

        /// <summary>The chord is still the same one: nothing sounds that does not belong to it.</summary>
        private static bool Lasts(PassageChord? chord, PassageChord? now)
            => chord is not null && now is not null && now.Tones.All(t => chord.Tones.Contains(t)
                || chord.Root >= 0 && (t - chord.Root + 12) % 12 is var up && (up == 7 || (chord.Major is { } major ? up == (major ? 4 : 3) : up is 3 or 4)));

        private static IEnumerable<(ulong At, int Measure, int Beat, int Of)> BeatsFrom(IReadOnlyList<Measure> measures, int first)
        {
            for (int i = first; i < measures.Count; i++)
            {
                ulong beat = ChrononTime.CHRONONS_PER_WHOLE_NOTE / (ulong)Math.Max(1, measures[i].Meter?.Signature.BeatUnit ?? 4);
                int count = 1;
                int of = (int)((measures[i].Duration + beat - 1) / beat);
                for (ulong t = 0; t < measures[i].Duration; t += beat) yield return (measures[i].StartTime + t, measures[i].MeasureNumber, count++, of);
            }
        }

        private static List<PassageNote> NotesOf(IEnumerable<ZyNote> staff, Func<int, bool> outside)
        {
            var notes = new List<PassageNote>();
            (int Point, int Ordinal)? before = null;
            foreach (var n in staff)
            {
                ulong end = n.AbsoluteStartTime + n.MetricChronons!.Value;
                var role = CounterpointNoteRole.Read(n.Role);
                // A note the user has given another pitch is no longer the dissonance it was composed as.
                var dissonance = n.AlteredByUser && n.Annotation is { } made && made.GeneratedPitch != n.MidiNoteNum ? DissonanceRole.None : role?.Dissonance ?? DissonanceRole.None;
                // A note tied over a bar line is stored in parts.
                if (n.Tie.HasFlag(TieFlags.Left) && notes.Count > 0 && notes[^1].End == n.AbsoluteStartTime && notes[^1].Pitch == n.MidiNoteNum)
                {
                    notes[^1] = notes[^1] with { End = end, Dissonance = dissonance == DissonanceRole.None ? notes[^1].Dissonance : dissonance };
                    continue;
                }
                var entry = role?.Entry is { State: ImitationEntryState.Realized or ImitationEntryState.Unrealized } e ? (e.Point, e.Ordinal) : ((int, int)?)null;
                var (step, name) = Written(n);
                notes.Add(new PassageNote(n.AbsoluteStartTime, end, n.MidiNoteNum, step, name, dissonance, outside(n.MidiNoteNum), entry is not null && entry != before));
                before = entry;
            }
            return notes;
        }

        private static (int Step, string Name) Written(ZyNote note)
        {
            if (note.Notated.HasPitch)
                return (7 * note.Notated.Octave + note.Notated.Letter, Letters[note.Notated.Letter]
                    + (note.Notated.AccidentalSemitones switch { 2 => " double sharp", 1 => " sharp", -1 => " flat", -2 => " double flat", _ => "" }));
            string plain = note.GetNoteName().TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9', '-');
            return (7 * (note.MidiNoteNum / 12 - 1) + Array.IndexOf(Letters, plain[..1]), plain[..1] + (plain.Length == 1 ? "" : plain[1] == '#' ? " sharp" : " flat"));
        }

        // ── The chord on a beat ─────────────────────────────────────────────────

        private static PassageChord? ChordAt(IReadOnlyList<PassageVoice> voices, ulong moment)
        {
            var sounding = voices.Select(v => (Voice: v, Note: v.At(moment))).Where(x => x.Note is not null).Select(x => (x.Voice, Note: x.Note!)).ToList();
            if (sounding.Count == 0) return null;
            var all = sounding.Select(x => x.Note).ToList();
            // A suspended note stands for the one it falls to; another dissonance belongs to no chord.
            var chord = Triad(all)
                ?? Triad(sounding.Select(x => x.Note.IsSuspended ? x.Voice.After(x.Note) ?? x.Note : x.Note).ToList())
                ?? Triad(sounding.Where(x => x.Note.Dissonance == DissonanceRole.None || x.Note.IsSuspended).Select(x => x.Note.IsSuspended ? x.Voice.After(x.Note) ?? x.Note : x.Note).ToList());
            if (chord is not null) return chord;
            // A root and its fifth, which many a last chord is.
            if (all.FirstOrDefault(r => all.All(n => (n.Pitch - r.Pitch + 120) % 12 is 0 or 7) && all.Any(n => (n.Pitch - r.Pitch + 120) % 12 == 7)) is { } bare)
                return new PassageChord($"{bare.Name} and {all.First(n => (n.Pitch - bare.Pitch + 120) % 12 == 7).Name}, no third", bare.Pitch % 12, null,
                    all.Select(n => n.Pitch % 12).ToHashSet(), all.MinBy(n => n.Pitch)!.Pitch % 12 == bare.Pitch % 12 ? null : all.MinBy(n => n.Pitch)!.Name, bare.Name);
            var names = all.OrderBy(n => n.Pitch).GroupBy(n => n.Pitch % 12).Select(g => g.First().Name).ToList();
            return new PassageChord(names.Count == 1 ? names[0] + " alone" : string.Join(", ", names.Take(names.Count - 1)) + " and " + names[^1],
                -1, null, all.Select(n => n.Pitch % 12).ToHashSet(), null);
        }

        private static readonly (int Third, int Fifth, string Kind)[] Triads = { (4, 7, " major"), (3, 7, " minor"), (3, 6, " diminished") };

        /// <summary>The triad those notes make, with or without its fifth; null where they make none.</summary>
        private static PassageChord? Triad(IReadOnlyList<PassageNote> notes)
        {
            if (notes.Count == 0) return null;
            var tones = notes.Select(n => n.Pitch % 12).ToHashSet();
            foreach (var (third, fifth, kind) in Triads)
                foreach (var root in notes)
                {
                    int Up(int pitchClass) => (pitchClass - root.Pitch % 12 + 12) % 12;
                    if (!tones.Any(t => Up(t) == third) || !tones.All(t => Up(t) is 0 || Up(t) == third || Up(t) == fifth) || fifth == 6 && !tones.Any(t => Up(t) == 6)) continue;
                    var lowest = notes.MinBy(n => n.Pitch)!;
                    return new PassageChord(root.Name + kind, root.Pitch % 12, third == 4, tones, lowest.Pitch % 12 == root.Pitch % 12 ? null : lowest.Name, root.Name);
                }
            return null;
        }
    }
}
