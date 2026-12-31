using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint.NoteRoles;
using Zylafaun.Services.Generators.Lully;

namespace Zylafaun.Services.Composing
{
    /// <summary>
    /// Ruling D608 third amendment (2026-12-30, his "There are no annotations on any of these", then "add the
    /// cadence boxes"): the cadences of a piece in Lully's style, written on its notes, so that the piano roll
    /// shows a box for each. Each phrase ends with one, on the tonic or on the dominant of the key it has come to; a
    /// phrase that ends on another chord makes no cadence. The chords tell the kind.
    /// </summary>
    internal static class LullyCadences
    {
        /// <summary>Where a phrase of a strain comes to its close, and on which note: the first chord of the phrase's
        /// last measure that stands on the tonic or, for a half cadence, on the dominant. Null where there is none.</summary>
        public static (long At, int Goal, LullyKey Key, NoteCadenceKind Kind)? CloseOf(LullyStrain strain, LullyPhrase phrase)
        {
            if (phrase.Close == LullyClose.Other) return null;
            bool half = phrase.Close == LullyClose.OnDominant;
            int goal = phrase.Key.Tonic + (half ? 1 : 0);
            long from = phrase.LastMeasure * strain.Meter.Measure, to = from + strain.Meter.Measure - strain.Meter.Upbeat;
            int at = strain.Chords.ToList().FindIndex(c => c.Off > from && c.On < to && c.Chord is { Position: 0 } chord && chord.Root == goal);
            if (at < 0) return null;
            int before = at - 1;
            while (before >= 0 && strain.Chords[before].Chord.Root == goal) before--;
            var kind = half ? NoteCadenceKind.HalfCadence : before < 0 ? NoteCadenceKind.LowestByAnotherWay : KindAfter(strain.Chords[before].Chord, goal);
            return (Math.Max(from, strain.Chords[at].On), goal, phrase.Key, kind);
        }

        /// <summary>The kind of a cadence on the tonic, by the chord before it: which chord it is, and which of its notes is in the bass.</summary>
        private static NoteCadenceKind KindAfter(LullyChord before, int tonic) => (before.Root - tonic, before.Position) switch
        {
            (1, 0) => NoteCadenceKind.LowestFromTheFifth,
            (1, 1) or (5, 0) => NoteCadenceKind.LowestRisesByStep,
            (1, 2) or (5, 1) => NoteCadenceKind.LowestStepsDownAWholeTone,
            (-1, 0) => NoteCadenceKind.LowestFromTheFourth,
            _ => NoteCadenceKind.LowestByAnotherWay,
        };

        /// <summary>Writes the cadences on the notes of the parts. <paramref name="closes"/> are in the order they are played.</summary>
        /// <param name="homeTonic">The piece's tonic on the line of fifths.</param>
        public static void Write(Composition score, IReadOnlyList<int> channels, IReadOnlyList<(ulong At, int Goal, LullyKey Key, NoteCadenceKind Kind, bool EndsThePiece)> closes, int homeTonic)
        {
            var parts = channels.Select(c => score.Measures.SelectMany(m => m.GetChannelBar(c)!.Events.OfType<ZyNote>()).OrderBy(n => n.AbsoluteStartTime).ToList()).ToList();
            for (int number = 1; number <= closes.Count; number++)
            {
                var close = closes[number - 1];
                int goal = Tone(close.Goal);
                var there = parts.Select(part =>
                {
                    int i = part.FindIndex(n => n.AbsoluteStartTime == close.At && !n.Tie.HasFlag(TieFlags.Left));
                    var before = i > 0 && End(part[i - 1]) == close.At ? part[i - 1] : null;
                    int? sounds = (i >= 0 ? part[i] : part.FirstOrDefault(n => n.AbsoluteStartTime <= close.At && End(n) > close.At))?.MidiNoteNum;
                    return (Struck: i >= 0 ? part[i] : null, Before: before, At: new CadenceNoteReader.AtArrival(sounds, i >= 0, before?.MidiNoteNum));
                }).ToList();
                bool rises = there.Any(v => CadenceNoteReader.MovesTo(v.At, goal) is 1 or 2);
                foreach (var (struck, before, at) in there)
                {
                    if (struck is null) continue;
                    var cadence = new NoteCadenceRecord(number, NoteCadencePlace.Arrival, close.Kind, rises, Suspension: false, Full: true, Evaded: false,
                        close.EndsThePiece, AtALineEnding: false, goal, Mod12(goal - Tone(homeTonic)),
                        Mod12(struck.MidiNoteNum - goal) != 0 ? NoteCadenceVoicePart.StrikesAnotherNote : CadenceNoteReader.MovesTo(at, goal) switch
                        {
                            1 or 2 => NoteCadenceVoicePart.RisesByStep,
                            -1 or -2 => NoteCadenceVoicePart.FallsByStep,
                            _ => NoteCadenceVoicePart.ReachesTheGoal,
                        },
                        Mod12(struck.MidiNoteNum - goal), SingsThrough: false, NotesBeforeArrival: 0, new CadenceKey(close.Key.Tonic, close.Key.Minor));
                    struck.Annotation = Recorded(struck, cadence);
                    // A note that belongs to the cadence before, one chord earlier, stays with it.
                    if (before is { Annotation: null })
                        before.Annotation = Recorded(before, cadence with { Place = NoteCadencePlace.LastBeforeArrival, NotesBeforeArrival = 1 });
                }
            }
        }

        /// <summary>The note with its cadence. The notes were drawn, not weighed one against another by rules, so the
        /// record holds no tension and no charge.</summary>
        private static NoteAnnotationRecord Recorded(ZyNote note, NoteCadenceRecord cadence)
            => new(note.MidiNoteNum, (long)note.AbsoluteStartTime, (long)(note.MetricChronons ?? 0), NoteBindingKind.StylesChances,
                ShapeDrawn: 255, WrittenAgainstGiven: -1, TensionAtAdmission: 0, TensionCeiling: 0, Array.Empty<NoteChargeEntry>(), cadence);

        private static ulong End(ZyNote note) => note.AbsoluteStartTime + (note.MetricChronons ?? 0);
        private static int Tone(int fifths) => Mod12(fifths * 7);
        private static int Mod12(int n) => ((n % 12) + 12) % 12;
    }
}
