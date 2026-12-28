using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.GregorianChant.Structure;

namespace Zylafaun.Services.Generators.Counterpoint.Cadences
{
    /// <summary>
    /// Ruling C212 (2026-12-28; his report of piece 296: "the A having a rest after it ... makes
    /// that pause feel abrupt, cut off"): in the styles Early organum and Drone, the last note of a
    /// generated chant before each breath stands out from the notes before it by his own formula
    /// (D443 nineteenth amendment, <see cref="CadenceFinalLength"/>). The chant generator does this in
    /// Pseudo-metric proper only; in Free Metric a cadence inside a phrase had its rest and no longer note.
    /// <para>A note too short is lengthened to the next written value. The rest after it stays at
    /// least a crotchet, or as it was where it was shorter, and every later note moves by a whole
    /// number of crotchets, so it stands to the crotchets of the bar as it did.</para>
    /// </summary>
    public static class ChantLastNoteLengthening
    {
        private const long Bar = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        private const long Crotchet = Bar / 4;

        /// <summary>The chant, its phrases in the new times, and the starts of the notes lengthened.</summary>
        public sealed record Result(MelodyAsset Melody, IReadOnlyList<ChrononSpan> Phrases, IReadOnlyList<long> LengthenedAt);

        /// <summary>Lengthens the last note before each breath of the chant that is shorter than
        /// the rule asks; the chant's own last note only so far that it still ends with its bar.</summary>
        /// <param name="rule">Where his numbers stand: the ratio for a medial cadence, the weight
        /// of the spread, the slope and the look-back. A ratio of 0 lengthens nothing.</param>
        public static Result Apply(MelodyAsset chant, IReadOnlyList<ChrononSpan> phrases, RhythmRealizationParameters rule)
        {
            if (chant is null) throw new ArgumentNullException(nameof(chant));
            if (phrases is null) throw new ArgumentNullException(nameof(phrases));
            if (rule is null) throw new ArgumentNullException(nameof(rule));
            var notes = MultiVoiceComposer.ReadCfEvents(chant).OrderBy(e => e.StartChronons).ToList();
            var adds = new List<(int Index, long Add, long Shift, SourceRelationKind Relation)>();
            int next = 0;
            foreach (var part in EarlyOrganumWriter.Parts(notes))
            {
                next += part.Count;
                if (next == notes.Count) break;
                long add = Needs(part, rule);
                if (add == 0) continue;
                long rest = notes[next].StartChronons - EndOf(part[^1]);
                long least = add + Math.Min(rest, Crotchet) - rest;
                adds.Add((next - 1, add, Math.Max(0, least + Crotchet - 1) / Crotchet * Crotchet, SourceRelationKind.LengthenedAtABreath));
            }
            if (adds.Count == 0) return new Result(chant, phrases, Array.Empty<long>());

            long end = EndOf(notes[^1]);
            long over = adds.Sum(a => a.Shift) % Bar;
            if (end % Bar == 0 && over != 0)
                adds.Add((notes.Count - 1, Bar - over, Bar - over, SourceRelationKind.LengthenedAtABreath));

            var (melody, moved, startsOf) = ChantCloseLengthening.WithNotesLengthened(chant, phrases, notes, adds);
            return new Result(melody, moved, startsOf(SourceRelationKind.LengthenedAtABreath));
        }

        private static long EndOf(VoiceEvent note) => note.StartChronons + note.LengthChronons;

        /// <summary>The time to add to the last note of a stretch between two breaths; 0 where it is
        /// long enough, or where no note stands before it.</summary>
        internal static long Needs(IReadOnlyList<VoiceEvent> part, RhythmRealizationParameters rule)
        {
            var last = part[^1];
            var before = part.Take(part.Count - 1).Select(n => (n.LengthChronons / (double)Crotchet,
                (last.StartChronons - n.StartChronons - n.LengthChronons / 2.0) / Crotchet));
            if (CadenceFinalLength.Required(before, rule.CadenceFinalLookBackBars * Bar / Crotchet,
                    rule.CadenceFinalMedialRatio, rule.CadenceFinalSpreadWeight, rule.CadenceFinalNearSlope) is not double required
                || last.LengthChronons / (double)Crotchet >= required - 1e-6)
                return 0;
            return Math.Max(0, (long)Math.Round(CadenceFinalLength.RaiseTo(required) * Crotchet) - last.LengthChronons);
        }
    }
}
