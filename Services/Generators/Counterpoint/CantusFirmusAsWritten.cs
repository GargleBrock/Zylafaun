using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.GregorianChant;

namespace Zylafaun.Services.Generators.Counterpoint
{
    /// <summary>What is done with the notes of a chosen cantus firmus that are shorter than
    /// a quaver (ruling C12 fourth amendment, 2026-11-13, his four choices).</summary>
    public enum ShortCantusNoteTreatment
    {
        /// <summary>The short notes are removed and every later note moves back to close the
        /// space, each time; the melody becomes shorter.</summary>
        RemoveAndCloseUp,

        /// <summary>The whole melody is lengthened by the smallest whole-number factor that
        /// makes its shortest note a quaver or longer; no note is removed.</summary>
        LengthenWholeMelody,

        /// <summary>The short notes are removed and their time is given to their neighbours:
        /// a run of them is split in half, the first half lengthening the note before and
        /// the second half making the note after begin earlier; all of it goes to the note
        /// before when a rest (or the end) follows, and to the note after when a rest (or
        /// the start) precedes.</summary>
        AbsorbIntoNeighbours,

        /// <summary>The short notes are removed and their time is left empty, marked in the
        /// written piece as undefined time (artifacts) for the user to fill.</summary>
        LeaveEmptyForTheUser,
    }

    /// <summary>
    /// Ruling C12 fourth amendment (2026-11-13, his "I expected the eighth notes to be
    /// interpreted as quavers"): a melody the user CHOOSES as the cantus firmus keeps its
    /// rhythm as written, and no note of it is shorter than a quaver. The semibreve rule
    /// (C12) no longer applies to it; it still applies to a cantus firmus commissioned
    /// automatically. The result is a counterpoint-internal melody, never stored: its notes
    /// in one bar at their times, its mode and final kept, no generator recipe (so the
    /// semibreve rule passes it by and its phrases are told by its rests of a minim or more).
    /// </summary>
    public static class CantusFirmusAsWritten
    {
        /// <summary>The shortest note a cantus firmus may hold.</summary>
        public static readonly long Quaver = (long)(ChrononTime.CHRONONS_PER_WHOLE_NOTE / 8);

        /// <summary>The melody to compose against, and the stretches left empty for the user
        /// (start and end in chronons from the melody's start; empty unless the treatment
        /// was <see cref="ShortCantusNoteTreatment.LeaveEmptyForTheUser"/>).</summary>
        public sealed record Kept(MelodyAsset Melody, IReadOnlyList<(long Start, long End)> EmptyStretches);

        /// <summary>How many of the melody's notes (tied chains as one) are shorter than a quaver.</summary>
        public static int ShortNoteCount(MelodyAsset melody)
        {
            if (melody is null) throw new ArgumentNullException(nameof(melody));
            return MultiVoiceComposer.ReadCfEvents(melody).Count(e => e.LengthChronons < Quaver);
        }

        /// <summary>
        /// The melody with its rhythm kept. <paramref name="treatment"/> is applied to the
        /// notes shorter than a quaver; it must be given when there are any.
        /// </summary>
        public static Kept Keep(MelodyAsset melody, ShortCantusNoteTreatment? treatment = null)
        {
            if (melody is null) throw new ArgumentNullException(nameof(melody));
            var events = MultiVoiceComposer.ReadCfEvents(melody).OrderBy(e => e.StartChronons).ToList();
            long extent = Math.Max((long)melody.TotalChronons,
                events.Count == 0 ? 0 : events.Max(e => e.StartChronons + e.LengthChronons));
            var empty = new List<(long Start, long End)>();
            bool anyShort = events.Any(e => e.LengthChronons < Quaver);
            if (anyShort)
            {
                if (treatment is null)
                    throw new ArgumentException(
                        "The melody holds notes shorter than a quaver; a treatment must be named.", nameof(treatment));
                switch (treatment.Value)
                {
                    case ShortCantusNoteTreatment.RemoveAndCloseUp:
                        (events, extent) = RemoveAndCloseUp(events, extent);
                        break;
                    case ShortCantusNoteTreatment.LengthenWholeMelody:
                        (events, extent) = Lengthen(events, extent);
                        break;
                    case ShortCantusNoteTreatment.AbsorbIntoNeighbours:
                        events = Absorb(events);
                        break;
                    default:
                        foreach (var run in ShortRuns(events))
                            empty.Add((events[run.First].StartChronons,
                                events[run.Last].StartChronons + events[run.Last].LengthChronons));
                        events = events.Where(e => e.LengthChronons >= Quaver).ToList();
                        break;
                }
            }

            return new Kept(Rebuilt(melody, events, extent), empty);
        }

        /// <summary>
        /// Test program only (2026-11-29, his question whether the chant should be measured at
        /// twice its lengths): a kept melody with every start and length multiplied by
        /// <paramref name="factor"/>, so that its ordinary crotchet becomes a minim at factor 2.
        /// The app never calls it.
        /// </summary>
        public static MelodyAsset LengthenedBy(MelodyAsset kept, long factor)
        {
            if (kept is null) throw new ArgumentNullException(nameof(kept));
            if (factor < 1) throw new ArgumentOutOfRangeException(nameof(factor));
            var events = MultiVoiceComposer.ReadCfEvents(kept).OrderBy(e => e.StartChronons).ToList();
            long extent = Math.Max((long)kept.TotalChronons,
                events.Count == 0 ? 0 : events.Max(e => e.StartChronons + e.LengthChronons));
            return Rebuilt(kept, events.Select(e => e with
            {
                StartChronons = checked(e.StartChronons * factor),
                LengthChronons = checked(e.LengthChronons * factor),
            }).ToList(), checked(extent * factor));
        }

        /// <summary>The melody moved by <paramref name="semitones"/>, its final with it, its rhythm, its
        /// phrases and its recipe as they are (ruling C219: a chant in the octave of those who sing it).</summary>
        public static MelodyAsset Transposed(MelodyAsset melody, int semitones)
        {
            if (melody is null) throw new ArgumentNullException(nameof(melody));
            if (semitones == 0) return melody;
            var events = MultiVoiceComposer.ReadCfEvents(melody).OrderBy(e => e.StartChronons)
                .Select(e => e with { Pitch = e.Pitch + semitones }).ToList();
            return Rebuilt(melody, events, (long)melody.TotalChronons) with
            {
                BarKind = melody.BarKind,
                Recipe = melody.Recipe,
                GeneratorProvenance = melody.GeneratorProvenance,
                FinalisMidi = melody.FinalisMidi + semitones,
            };
        }

        private static MelodyAsset Rebuilt(MelodyAsset melody, List<VoiceEvent> events, long extent)
        {
            var bar = new ChannelBar_Voice(channelIndex: 0, measureNumber: 1);
            foreach (var e in events)
                bar.AddEventDirect(new ZyNote((ulong)e.StartChronons, (ulong)e.LengthChronons, e.Pitch,
                    velocity: 90, channel: 0, sourceKind: EventSourceKind.Generated)
                {
                    AbsoluteStartTime = (ulong)e.StartChronons,
                    MetricChronons = (ulong)e.LengthChronons,
                });
            return melody with
            {
                Bars = ImmutableArray.Create<ChannelBar>(bar),
                BarKind = SurfaceBarKind.Metric,
                TotalChronons = (ulong)Math.Max(1L, extent),
                Recipe = null,
                GeneratorProvenance = null,
            };
        }

        private static (List<VoiceEvent> Events, long Extent) RemoveAndCloseUp(List<VoiceEvent> events, long extent)
        {
            var result = new List<VoiceEvent>(events.Count);
            long removed = 0;
            foreach (var e in events)
            {
                if (e.LengthChronons < Quaver) { removed += e.LengthChronons; continue; }
                result.Add(e with { StartChronons = e.StartChronons - removed });
            }
            return (result, extent - removed);
        }

        private static (List<VoiceEvent> Events, long Extent) Lengthen(List<VoiceEvent> events, long extent)
        {
            long shortest = events.Min(e => e.LengthChronons);
            long factor = (Quaver + shortest - 1) / shortest;       // the smallest whole number reaching a quaver
            return (events.Select(e => e with
            {
                StartChronons = checked(e.StartChronons * factor),
                LengthChronons = checked(e.LengthChronons * factor),
            }).ToList(), checked(extent * factor));
        }

        /// <summary>The runs of short notes that follow one another with no rest between.</summary>
        private static List<(int First, int Last)> ShortRuns(List<VoiceEvent> events)
        {
            var runs = new List<(int First, int Last)>();
            int i = 0;
            while (i < events.Count)
            {
                if (events[i].LengthChronons >= Quaver) { i++; continue; }
                int j = i;
                while (j + 1 < events.Count && events[j + 1].LengthChronons < Quaver
                       && events[j + 1].StartChronons == events[j].StartChronons + events[j].LengthChronons)
                    j++;
                runs.Add((i, j));
                i = j + 1;
            }
            return runs;
        }

        private static List<VoiceEvent> Absorb(List<VoiceEvent> events)
        {
            var result = events.ToList();
            foreach (var (first, last) in ShortRuns(events))
            {
                long runStart = events[first].StartChronons;
                long runEnd = events[last].StartChronons + events[last].LengthChronons;
                // A neighbour takes the time only when it is a kept note touching the run.
                bool before = first > 0 && events[first - 1].LengthChronons >= Quaver
                    && events[first - 1].StartChronons + events[first - 1].LengthChronons == runStart;
                bool after = last + 1 < events.Count && events[last + 1].LengthChronons >= Quaver
                    && events[last + 1].StartChronons == runEnd;
                long split = before && after ? runStart + (runEnd - runStart) / 2
                    : before ? runEnd
                    : runStart;
                if (before)
                    result[first - 1] = result[first - 1] with
                    {
                        LengthChronons = split - result[first - 1].StartChronons,
                    };
                if (after)
                    result[last + 1] = result[last + 1] with
                    {
                        StartChronons = split,
                        LengthChronons = result[last + 1].StartChronons + result[last + 1].LengthChronons - split,
                    };
            }
            return result.Where(e => e.LengthChronons >= Quaver).ToList();
        }
    }
}
