using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Composing
{
    /// <summary>
    /// Ruling C224 stage 3 (2027-01-01): CHOIRS THAT ANSWER EACH OTHER inside one span. His words:
    /// "Palestrina often writes for two choirs, so we might want to have eight voices", and the
    /// user holds voices silent "by placing rests in the voices they want to hold silent and
    /// artifacts in the voices they want written over a given passage assigned to the agent". His
    /// choice of 2027-01-01 ("1"): the program builds an answering choir's music as Palestrina's
    /// own figures say, with nothing given by the user; where the user wrote notes in a staff of
    /// the answering choir, those are the given melody instead.
    /// <para>THE STAVES SAY WHAT HAPPENS. In each staff of the span a whole measure of undefined
    /// time (an artifact) is to be written, a whole measure of rests the user set is silent, and
    /// a measure with notes is given. Staves with the same measures to be written are one CHOIR.
    /// Each run of such measures is one STRETCH of that choir. The stretches are composed in the
    /// order they begin, each as the agent composes a span today, so a choir that comes in while
    /// another still sings (they share a measure) hears that choir's notes and is written to
    /// agree with them.</para>
    /// <para>WHAT AN ANSWER IS BUILT ON (counted in 46 movements of Palestrina's four Masses for
    /// two choirs, 305 places where one choir takes over from the other; report
    /// "PALESTRINA_TWO_CHOIRS.md" in the research folder): the answering choir repeats the other
    /// choir's lowest voice in 38 of 100, at another pitch a fourth or fifth away in 71 of 80, in
    /// 72 of 100 moved by the interval from that choir's first chord to its last; both outer
    /// voices are new in 41, and its first chord has the root of the other's last chord in 77. So
    /// the stretch's given melody, where the user gave none, is drawn at <see cref="BassRepeatedShare"/>:
    /// the choir before's LOWEST voice, moved within the mode so that it begins on the note that
    /// voice ended on, in this choir's lowest staff, the other voices written above it; otherwise
    /// the choir before's SECOND voice from the bottom, moved the same way, in this choir's second
    /// staff from the bottom, so that the top voice and the lowest voice are both written new.
    /// THE SESSION'S CHOICE for the second kind, named to him: the count compared the outer voices
    /// only, and the program has no way yet to write a stretch on no given melody at all.</para>
    /// <para>The first stretch of all needs a melody the user wrote in one of its staves. Each
    /// stretch holds two to five staves. Passages in which two choirs sing together for longer than
    /// the measure they share are not yet written as one texture: the later choir is written
    /// around the earlier one's notes.</para>
    /// </summary>
    public static class CounterpointChoirsApplication
    {
        /// <summary>The share of the answers built on the other choir's lowest voice (Palestrina's 38 in 100).</summary>
        public const double BassRepeatedShare = 0.38;

        /// <summary>How many seeds are tried in turn for one stretch before the application gives it up.</summary>
        public const int SeedsTriedForAStretch = 12;

        /// <summary>What a staff's measure says to the agent.</summary>
        public enum MeasureMark
        {
            /// <summary>Nothing for the agent: notes or rests the program wrote, or a measure partly filled.</summary>
            LeftAsItIs,
            /// <summary>A whole measure of undefined time: the agent writes it.</summary>
            Written,
            /// <summary>A whole measure of rests the user set: the voice is silent.</summary>
            Silent,
            /// <summary>Notes stand there: they are given.</summary>
            Given,
        }

        /// <summary>One stretch of one choir: its staves from the highest down, its whole measures
        /// (numbered from 1 as the score numbers them), and its time in the score.</summary>
        public sealed record Stretch(IReadOnlyList<int> Staves, int FirstMeasure, int LastMeasure, ulong Start, ulong End)
        {
            public ChrononSpan Span => new(Start, End - Start);
        }

        /// <summary>What became of one stretch: what its given melody was, the staff it stands in,
        /// and the agent's own outcome there.</summary>
        public sealed record StretchOutcome(Stretch Stretch, string GivenMelody, int MelodyStaff, CounterpointAgentApplication.Outcome Outcome);

        /// <summary>The whole application: whether every stretch was written, what to tell the
        /// user, and the stretches in the order they were composed.</summary>
        public sealed record ChoirsOutcome(bool Success, string Message, IReadOnlyList<StretchOutcome> Stretches);

        /// <summary>What the measure of that staff says to the agent.</summary>
        public static MeasureMark MarkOf(Measure measure, int channel)
        {
            if (measure.GetChannelBar(channel) is not { } bar || measure.Duration == 0) return MeasureMark.LeftAsItIs;
            if (bar.Events.OfType<ZyNote>().Any()) return MeasureMark.Given;
            if (CounterpointAgentApplication.FilledByRestsTheUserSet(bar, measure.Duration)) return MeasureMark.Silent;
            ulong undefined = 0;
            foreach (var e in bar.Events)
            {
                if (e is ZyArtifact or ZyAMArtifact || (e is ZyRest { SourceKind: EventSourceKind.Artifact } standsForOne && !standsForOne.AlteredByUser))
                    undefined += e.MetricChronons ?? 0UL;
                else if (e is ZyRest) return MeasureMark.LeftAsItIs;
            }
            return undefined >= measure.Duration ? MeasureMark.Written : MeasureMark.LeftAsItIs;
        }

        /// <summary>
        /// The stretches of the span, in the order they are composed (by their first measure, then
        /// by their highest staff): for each staff that holds a measure to be written, its engaged
        /// measures are those to be written and those with given notes; staves with the same
        /// engaged measures are one choir; each run of them is a stretch.
        /// </summary>
        public static IReadOnlyList<Stretch> StretchesOf(Composition score, ChrononSpan span)
        {
            if (score is null) throw new ArgumentNullException(nameof(score));
            ulong end = span.Start + span.Duration;
            var measures = score.Measures.OrderBy(m => m.StartTime)
                .Where(m => m.StartTime >= span.Start && m.StartTime + m.Duration <= end && m.Duration > 0).ToList();
            var staves = score.GetSurfaceChannelsByScoreOrder().Select(c => c.ChannelIndex).ToList();
            var engagedBy = new Dictionary<int, bool[]>();
            foreach (int staff in staves)
            {
                var marks = measures.Select(m => MarkOf(m, staff)).ToArray();
                if (!marks.Contains(MeasureMark.Written)) continue;
                engagedBy[staff] = marks.Select(m => m is MeasureMark.Written or MeasureMark.Given).ToArray();
            }
            var stretches = new List<Stretch>();
            foreach (var choir in engagedBy.GroupBy(s => string.Concat(s.Value.Select(e => e ? '1' : '0')))
                         .Select(g => g.Select(s => s.Key).OrderBy(staves.IndexOf).ToList()))
            {
                bool[] engaged = engagedBy[choir[0]];
                for (int i = 0; i < engaged.Length; i++)
                {
                    if (!engaged[i]) continue;
                    int first = i;
                    while (i + 1 < engaged.Length && engaged[i + 1]
                           && measures[i + 1].StartTime == measures[i].StartTime + measures[i].Duration) i++;
                    stretches.Add(new Stretch(choir, measures[first].MeasureNumber, measures[i].MeasureNumber,
                        measures[first].StartTime, measures[i].StartTime + measures[i].Duration));
                }
            }
            return stretches.OrderBy(s => s.Start).ThenBy(s => staves.IndexOf(s.Staves[0])).ToList();
        }

        /// <summary>
        /// Applies <paramref name="agent"/> over the span, choir by choir and stretch by stretch
        /// (see the class). A stretch that cannot be written ends the application; the stretches
        /// written before it stand.
        /// </summary>
        public static ChoirsOutcome Apply(
            Composition score, ChrononSpan span, CounterpointStyleAgentDefinition agent, long seed,
            Func<SearchTimeGovernor?>? timeGovernorForEach = null, bool captureAnnotations = true)
        {
            if (score is null) throw new ArgumentNullException(nameof(score));
            if (agent is null) throw new ArgumentNullException(nameof(agent));
            var done = new List<StretchOutcome>();
            var stretches = StretchesOf(score, span);
            if (stretches.Count == 0)
                return new ChoirsOutcome(false, "No staff holds a whole measure of undefined time in the span; there is nothing for the agent to write.", done);
            if (!CounterpointAgentApplication.MelodyStandsAmongTheVoices(agent))
                return new ChoirsOutcome(false, "Choirs that answer each other are written only by an agent whose melody sounds as it stands "
                    + "(the writing technique By length pitch together, or the Soggetto source Cantus firmus).", done);
            string NameOf(int staff) => score.GetChannelMetadata(staff)?.Name is { Length: > 0 } n ? n : $"Channel {staff}";
            string Where(Stretch s) => s.FirstMeasure == s.LastMeasure ? $"measure {s.FirstMeasure}" : $"measures {s.FirstMeasure} to {s.LastMeasure}";

            Stretch? before = null;
            PolyphonyModeSignature? modeBefore = null;
            for (int i = 0; i < stretches.Count; i++)
            {
                var stretch = stretches[i];
                StretchOutcome Failed(string why)
                    => new(stretch, "", -1, new CounterpointAgentApplication.Outcome(false, why));
                ChoirsOutcome Stop(StretchOutcome failed)
                {
                    done.Add(failed);
                    return new ChoirsOutcome(false,
                        $"The stretch of {Where(stretch)} ({NameOf(stretch.Staves[0])} to {NameOf(stretch.Staves[^1])}) was not written: {failed.Outcome.Message}"
                        + (done.Count > 1 ? $" The {done.Count - 1} stretch(es) before it are written." : ""), done);
                }
                if (stretch.Staves.Count is < 2 or > 5)
                    return Stop(Failed($"a choir holds two to five staves, and this one holds {stretch.Staves.Count}."));

                // The given melody: the staff in which the user wrote notes, else one drawn from the choir before.
                var given = stretch.Staves
                    .Select(staff => (Staff: staff, Notes: CounterpointAgentApplication.EventsIn(score, staff, stretch.Span).Count))
                    .Where(x => x.Notes > 0).OrderByDescending(x => x.Notes).ToList();
                int melodyStaff;
                string melodyIs;
                if (given.Count > 0)
                {
                    melodyStaff = given[0].Staff;
                    melodyIs = $"the melody standing in {NameOf(melodyStaff)}";
                }
                else if (before is null || modeBefore is null)
                    return Stop(Failed("it is the first stretch, and no staff of it holds a melody. Write a melody in one of its staves."));
                else
                {
                    bool bassRepeated = stretch.Staves.Count < 3 || before.Staves.Count < 3
                        || Generators.Counterpoint.Cadences.LineEndingClosePlanner.Roll(seed, i, 0, 0x224) < BassRepeatedShare;
                    int fromStaff = before.Staves[bassRepeated ? ^1 : ^2];
                    melodyStaff = stretch.Staves[bassRepeated ? ^1 : ^2];
                    bool lastOfAll = i == stretches.Count - 1;
                    var line = AnswerOf(CounterpointAgentApplication.EventsIn(score, fromStaff, before.Span),
                        CounterpointRequest.ModeContextOf(modeBefore), (long)(stretch.End - stretch.Start), endsOnTheFinal: lastOfAll);
                    if (line.Count == 0)
                        return Stop(Failed($"{NameOf(fromStaff)} holds no notes in {Where(before)} to build the answer on."));
                    PieceAssembler.WriteOverSpan(score, melodyStaff,
                        line.Select(e => e with { StartChronons = e.StartChronons + (long)stretch.Start }).ToList(), stretch.Start, stretch.End);
                    string moved = lastOfAll ? "moved to begin where it ended, its last note the mode's final" : "moved to begin where it ended";
                    melodyIs = bassRepeated
                        ? $"the lowest voice of {Where(before)} ({NameOf(fromStaff)}), {moved}, in {NameOf(melodyStaff)}"
                        : $"the second voice from the bottom of {Where(before)} ({NameOf(fromStaff)}), {moved}, in {NameOf(melodyStaff)}: the top and the lowest voice are new";
                }

                // The agent for this stretch: as many voices above and below the melody as the choir has staves there.
                int at = stretch.Staves.ToList().IndexOf(melodyStaff);
                int above = at, below = stretch.Staves.Count - 1 - at;
                var own = agent with
                {
                    TextureSection = new List<TextureUnitEntry>
                    {
                        new("cf-free-above-below", 1.0, FreeVoicesAbove: above, FreeVoicesBelow: below),
                    },
                };
                var voices = CounterpointAgentApplication.GeneratedVoicesOf(own);
                var others = stretch.Staves.Where(s => s != melodyStaff).ToList();
                if (voices.Count != others.Count)
                    return Stop(Failed($"the agent writes {voices.Count} voice(s) beside the melody, and the choir has {others.Count} staves for them."));
                var voiceStaves = voices.Select((v, k) => new CounterpointAgentApplication.VoiceStaff(v, others[k])).ToList();

                var prepared = CounterpointAgentApplication.Prepare(score, stretch.Span, own, seed + i, melodyStaff,
                    timeGovernor: timeGovernorForEach?.Invoke(), captureAnnotations: captureAnnotations, voiceStaves: voiceStaves);
                if (prepared.Request is null)
                    return Stop(new StretchOutcome(stretch, melodyIs, melodyStaff, new CounterpointAgentApplication.Outcome(false, prepared.Message, Mode: prepared.Mode)));
                // A stretch is short, and a short passage now and then finds no way under one seed:
                // the seeds after it are tried in turn, one at a time, so that the same seed of the
                // application always writes the same piece.
                CounterpointAgentDeployment.DeploymentResult result = null!;
                long seedWritten = seed + i;
                for (int attempt = 0; attempt < SeedsTriedForAStretch; attempt++)
                {
                    seedWritten = seed + i + 100L * attempt;
                    result = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(),
                        prepared.Request with { Seed = seedWritten, TimeGovernor = timeGovernorForEach?.Invoke() ?? prepared.Request.TimeGovernor });
                    if (result.Success) break;
                }
                var outcome = CounterpointAgentApplication.Place(score, stretch.Span, prepared, result);
                var written = new StretchOutcome(stretch, melodyIs, melodyStaff, outcome);
                if (!outcome.Success) return Stop(written);
                done.Add(written);
                TraceLogger.LogInspectorEvent("CounterpointAgents",
                    $"C224: the choir {NameOf(stretch.Staves[0])} to {NameOf(stretch.Staves[^1])} is written in {Where(stretch)} (seed {seedWritten}), on {melodyIs}.");
                before = stretch;
                modeBefore = prepared.Mode;
            }
            int choirs = stretches.Select(s => string.Join(",", s.Staves)).Distinct().Count();
            return new ChoirsOutcome(true, $"{done.Count} stretch(es) of {choirs} choir(s) written over the span.", done);
        }

        /// <summary>
        /// The line an answer is built on: <paramref name="voice"/> (a voice of the choir before,
        /// times from that stretch's start) from its first note on, moved within the mode by as
        /// many steps of the scale as lie from its first note to its last, taken the short way
        /// round (a fourth up, not a fifth down), so that it begins on the note it ended on; cut
        /// at <paramref name="length"/>. A note outside the mode's scale takes the scale's note
        /// below it first.
        /// </summary>
        /// <param name="endsOnTheFinal">The span's last stretch: the line's last note is the mode's
        /// final, the one nearest the note it would have ended on, so that the piece closes there
        /// (the session's choice: found 2027-01-01, a piece whose last answer closed on the fifth
        /// degree; moving the WHOLE line to end on the final was tried and made it begin on a
        /// note that clashed with the other choir's last chord).</param>
        public static IReadOnlyList<VoiceEvent> AnswerOf(IReadOnlyList<VoiceEvent> voice, ModeContext mode, long length, bool endsOnTheFinal = false)
        {
            var notes = voice.OrderBy(e => e.StartChronons).ToList();
            if (notes.Count == 0 || length <= 0) return Array.Empty<VoiceEvent>();
            var scale = mode.PitchClasses.Select(pc => ((pc % 12) + 12) % 12).Distinct().OrderBy(pc => pc).ToArray();
            if (scale.Length == 0) return Array.Empty<VoiceEvent>();
            // A pitch as a step of the scale, counted through the octaves.
            int StepOf(int pitch)
            {
                int pc = ((pitch % 12) + 12) % 12, octave = (pitch - pc) / 12;
                int index = Array.FindLastIndex(scale, s => s <= pc);
                return index < 0 ? (octave - 1) * scale.Length + scale.Length - 1 : octave * scale.Length + index;
            }
            int PitchOf(int step)
            {
                int octave = (int)Math.Floor(step / (double)scale.Length), index = step - octave * scale.Length;
                return octave * 12 + scale[index];
            }
            long from = notes[0].StartChronons;
            // The notes that fall inside the stretch: the last of them is the one the line ends on there.
            var kept = notes.Where(n => n.StartChronons - from < length).ToList();
            int move = StepOf(notes[^1].Pitch) - StepOf(notes[0].Pitch);
            move = ((move % scale.Length) + scale.Length) % scale.Length;
            if (move > scale.Length / 2) move -= scale.Length;
            var answer = new List<VoiceEvent>();
            foreach (var note in kept)
            {
                long start = note.StartChronons - from;
                answer.Add(new VoiceEvent(start, Math.Min(note.LengthChronons, length - start), PitchOf(StepOf(note.Pitch) + move)));
            }
            if (endsOnTheFinal)
            {
                // The final nearest the note the line would have ended on.
                int would = answer[^1].Pitch, finalPc = ((mode.Finalis % 12) + 12) % 12;
                int below = would - ((((would - finalPc) % 12) + 12) % 12), above = below + 12;
                answer[^1] = answer[^1] with { Pitch = would - below <= above - would ? below : above };
            }
            return answer;
        }
    }
}
