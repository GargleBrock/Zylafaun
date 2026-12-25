using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch
{
    /// <summary>One note of a finished score, in engine chronons.</summary>
    public readonly record struct ScoreNote(long Start, long Length, int Pitch);

    /// <summary>A finished score for the rule check (ruling C98): the voices
    /// TOP TO BOTTOM in score order, each its notes in time order with no
    /// overlaps inside a voice; the mode; and the cadence arrivals in time
    /// order — the instant each cadence arrives and the pitch it resolves to.
    /// The arrivals define the phrases: a phrase runs from one semibreve after
    /// the previous arrival to one semibreve after its own, its last given
    /// note the semibreve starting at its arrival and its penultimate the
    /// semibreve before.</summary>
    public sealed record FinishedScore(
        IReadOnlyList<IReadOnlyList<ScoreNote>> Voices,
        ModeContext Mode,
        IReadOnlyList<(long Arrival, int FinalPitch)> Arrivals);

    /// <summary>The style the rules judge by: the treatment grammar for the
    /// pairs, the tension policy and the sonority profile for the whole
    /// vertical, the melodic profile the grammar reads.</summary>
    public sealed record RuleCheckStyle(
        GrammarParser Parser,
        SonorityPolicy Sonority,
        SonorityProfile? SonorityProfile,
        MelodicProfile? MelodicStyle,
        // C115: the licence devices the style refuses outright (the agent's
        // ResolvedRefusedDevices); null = none.
        IReadOnlySet<string>? Refused = null,
        // C153 first amendment: which of the three rules of the weak minim the
        // style's weights name (GrammarParser.WeakMinimRulesOf); None = none.
        WeakMinimRules WeakMinimRules = WeakMinimRules.None);

    /// <summary>One note's check: the refusals of the pitch the score wrote,
    /// and every pitch in the range asked that no rule refuses.</summary>
    public sealed record NoteRuleCheck(
        int Voice, int NoteIndex, int WrittenPitch,
        IReadOnlyList<string> WrittenRefusals,
        IReadOnlyList<int> AllowedPitches);

    /// <summary>
    /// The four-voice search's refusals asked of a note in a finished score
    /// (ruling C98; <c>Design, etc\CORPUS_MEASUREMENTS_WANTED_2026-10-30.md</c>
    /// item 3): the note's pitch is replaced by a candidate, every other note
    /// stands as written, and the shared rules (<see cref="LineRefusalRules"/>,
    /// <see cref="DissonanceRefusalRules"/>) judge it — the line rules at the
    /// note, the resolution the voice owes from its previous note, the pair
    /// gate and the consonance ceiling at its attack, and both again at every
    /// other voice's attack while it is held (the transitional ceiling there).
    /// The facts are built from the score, not from a search; where a score
    /// has nothing to say — the search's own plans — the fact is "none".
    /// <para>The score's equivalents, the counterpoint thread's choices: a
    /// voice's attacks inside one semibreve give its subdivision count and
    /// index; an attack is strong at the semibreve's start, or on an even
    /// index when the voice writes four or more attacks there; a suspended
    /// tone resolves at its voice's next written note (the search's
    /// promises are read as the notes the score actually wrote); the
    /// consonance ceiling's "first tone on ties" counts the other voices in
    /// score order and the candidate last.</para>
    /// </summary>
    public static class FinishedScoreRuleCheck
    {
        private const long Semibreve = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;

        /// <summary>Checks one note: the refusals of its written pitch, and the
        /// pitches from <paramref name="lowest"/> to <paramref name="highest"/>
        /// no rule refuses.</summary>
        public static NoteRuleCheck Check(FinishedScore score, RuleCheckStyle style,
            int voice, int noteIndex, int lowest, int highest)
        {
            int written = score.Voices[voice][noteIndex].Pitch;
            var allowed = new List<int>();
            for (int pitch = lowest; pitch <= highest; pitch++)
                if (Refusals(score, style, voice, noteIndex, pitch).Count == 0) allowed.Add(pitch);
            return new NoteRuleCheck(voice, noteIndex, written,
                Refusals(score, style, voice, noteIndex, written), allowed);
        }

        /// <summary>Every rule refusing <paramref name="pitch"/> at the note,
        /// by the names the search counts them under; "-spanned" marks a
        /// refusal at another voice's attack while the note is held.</summary>
        public static List<string> Refusals(FinishedScore score, RuleCheckStyle style,
            int voice, int noteIndex, int pitch)
        {
            var view = new ScoreView(score, voice, noteIndex, pitch);
            var refusals = new List<string>();
            var note = view.Note(voice, noteIndex);

            // The resolution owed from the previous note.
            if (noteIndex > 0 && OwesResolution(view, style, voice, noteIndex - 1)
                && !DissonanceRefusalRules.ObligationAllows(view.Note(voice, noteIndex - 1).Pitch, pitch))
                refusals.Add(DissonanceRefusalRules.ObligationRestricted);

            // The line rules.
            refusals.AddRange(LineRefusalRules.Refusals(view.LineFacts(voice, noteIndex), pitch));

            // The pair gate at the attack.
            var partners = view.SoundingAt(note.Start, except: voice);
            if (partners.Count > 0)
            {
                int low = Math.Min(pitch, partners.Min(p => p.Pitch));
                foreach (var (other, otherIndex, otherPitch) in partners)
                {
                    var ctx = view.PairContext(voice, noteIndex, other, otherIndex, style.MelodicStyle, style.WeakMinimRules);
                    bool attacks = view.Note(other, otherIndex).Start == note.Start;
                    // C101: a strike against a held tone whose suspension it is.
                    if (!attacks && HeldSuspension(view, style, other, otherIndex, voice, note.Start, written: true))
                        ctx = ctx with { PartnerHeldSuspension = true };
                    if (DissonanceRefusalRules.PairRefuses(style.Parser, in ctx,
                            otherPitch == low || pitch == low, attacks, style.Refused))
                    { refusals.Add(DissonanceRefusalRules.PairCategorical); break; }
                }
            }

            // The consonance ceiling at the attack.
            var metric = view.MetricClass(voice, noteIndex);
            if (SonorityRefusal(view, style, note.Start, voice, 1.0, metric, selfFallback: false,
                    candidateIsWeakMinimDevice: IsWeakMinimDevice(view, style, voice, noteIndex)) is string atAttack)
                refusals.Add(atAttack);

            // Every other voice's attack while the note is held.
            foreach (long t in view.OtherAttacksDuring(voice, noteIndex))
            {
                foreach (var (attacker, attackerIndex, _) in view.SoundingAt(t, except: voice))
                {
                    if (view.Note(attacker, attackerIndex).Start != t) continue;
                    var ctx = view.SpannedAttackerContext(attacker, attackerIndex, voice, noteIndex, style.MelodicStyle, style.WeakMinimRules);
                    // C101: the attack is the held note's suspension.
                    if (HeldSuspension(view, style, voice, noteIndex, attacker, t, written: true))
                        ctx = ctx with { PartnerHeldSuspension = true };
                    if (DissonanceRefusalRules.PairRefuses(style.Parser, in ctx,
                            pairHoldsTheLowestTone: true, partnerAttacksHere: false, style.Refused))
                    { refusals.Add("pair-spanned"); break; }
                }
                if (SonorityRefusal(view, style, t, voice, DissonanceRefusalRules.TransitionalLimitScale,
                        NoteMetricClass.Ungridded, selfFallback: true) is string spanned)
                    refusals.Add(spanned + "-spanned");
            }
            return refusals.Distinct().ToList();
        }

        /// <summary>The consonance ceiling at one instant, the note of
        /// <paramref name="voice"/> sounding there carrying its candidate
        /// pitch: null = accepted, else the refusal's name.</summary>
        private static string? SonorityRefusal(ScoreView view, RuleCheckStyle style, long t, int voice,
            double limitScale, NoteMetricClass metric, bool selfFallback, bool candidateIsWeakMinimDevice = false)
        {
            var sounding = view.SoundingAt(t, except: voice);
            int ownIndex = view.SoundingIndex(voice, t);
            if (ownIndex < 0) return null;
            var pitches = sounding.Select(s => s.Pitch).Append(view.Note(voice, ownIndex).Pitch).ToArray();
            double metricScale = DissonanceRefusalRules.MetricCeilingScale(style.SonorityProfile, metric);
            double stable = DissonanceRefusalRules.StableLimit(style.Sonority, limitScale, metricScale);
            double tension = style.Sonority.Tension(pitches);
            if (tension <= stable) return null;
            // C153 first amendment, as the search reads it: a strike the grammar
            // licenses as a device of the weak minim, which alone carries the
            // dissonance, is admitted where its next note is the step down.
            if (candidateIsWeakMinimDevice && style.Sonority.TensionWithout(pitches, pitches.Length - 1) <= stable)
            {
                var device = view.Note(voice, ownIndex);
                int? deviceNext = ownIndex + 1 < view.Count(voice) ? view.Note(voice, ownIndex + 1).Pitch : null;
                return DissonanceRefusalRules.ResolvesDownByStep(device.Pitch, deviceNext)
                    ? null : DissonanceRefusalRules.SonorityUnresolved;
            }
            if (DissonanceRefusalRules.IsOutlier(style.Sonority, style.SonorityProfile, tension, metricScale))
                return DissonanceRefusalRules.TensionOutlier;
            var (culprit, maxDrop) = DissonanceRefusalRules.Culprit(style.Sonority, pitches, tension);
            if (DissonanceRefusalRules.IsUnresolvable(tension, maxDrop, stable))
                return DissonanceRefusalRules.SonorityUnresolvable;

            bool candidateIsCulprit = culprit == pitches.Length - 1;
            int culpritVoice = candidateIsCulprit ? voice : sounding[culprit].Voice;
            int culpritIndex = candidateIsCulprit ? ownIndex : sounding[culprit].Index;
            var held = view.Note(culpritVoice, culpritIndex);
            bool attacksHere = held.Start == t;
            int? previous = culpritIndex > 0 ? view.Note(culpritVoice, culpritIndex - 1).Pitch : null;
            bool abuts = culpritIndex > 0 && view.Abuts(culpritVoice, culpritIndex - 1, culpritIndex);
            // C60 first amendment (2026-11-13): every voice's preparation is read with
            // the abutment test, the placing voice's and another voice's alike, as the
            // search reads it. A note re-struck after a rest is not prepared.
            bool prepared = DissonanceRefusalRules.IsPrepared(attacksHere, previous, abuts, held.Pitch);
            int? next = culpritIndex + 1 < view.Count(culpritVoice)
                ? view.Note(culpritVoice, culpritIndex + 1).Pitch : null;
            if (prepared && DissonanceRefusalRules.ResolvesDownByStep(held.Pitch, next)) return null;
            // C101: a fresh strike named the culprit — a held tone whose removal
            // alone brings the vertical to the ceiling carries the dissonance as
            // its suspension, resolving down by step at its next note.
            if (!prepared && t % Semibreve == 0
                && HeldToneCarrying(view, style, t, voice, ownIndex, sounding, pitches, stable, culprit) >= 0)
                return null;
            if (!candidateIsCulprit && selfFallback)
            {
                // The held candidate takes the suspension itself when dropping
                // it alone brings the vertical under the ceiling (held, so
                // prepared by construction) — and resolves at its next note.
                var own = view.Note(voice, ownIndex);
                int? ownNext = ownIndex + 1 < view.Count(voice) ? view.Note(voice, ownIndex + 1).Pitch : null;
                if (style.Sonority.TensionWithout(pitches, pitches.Length - 1) <= stable
                    && DissonanceRefusalRules.ResolvesDownByStep(own.Pitch, ownNext))
                    return null;
            }
            return prepared ? DissonanceRefusalRules.SonorityUnresolved : DissonanceRefusalRules.SonorityUnprepared;
        }

        /// <summary>Ruling C153 first amendment (2026-11-22): whether the note's
        /// strike is a device of the weak minim by the treatment grammar's own
        /// reading — the consonant fourth against the held lowest voice, or the
        /// descending passing crotchet against a held note it is dissonant with
        /// (the search's <c>WeakMinimDeviceStrike</c> read from the score).</summary>
        private static bool IsWeakMinimDevice(ScoreView view, RuleCheckStyle style, int voice, int index)
        {
            if ((style.WeakMinimRules & (WeakMinimRules.ConsonantFourth | WeakMinimRules.PassingCrotchet)) == 0)
                return false;
            var note = view.Note(voice, index);
            foreach (var (other, otherIndex, otherPitch) in view.SoundingAt(note.Start, except: voice))
            {
                if (view.Note(other, otherIndex).Start == note.Start) continue;
                var ctx = view.PairContext(voice, index, other, otherIndex, style.MelodicStyle, style.WeakMinimRules);
                if (GrammarParser.IsConsonantFourthStrike(in ctx)) return true;
                if (GrammarParser.IsPassingCrotchetOnWeakMinimStrike(in ctx)
                    && style.Parser.ClassifyVertical(Math.Abs(note.Pitch - otherPitch)) == ConsonanceClass.Dissonance)
                    return true;
            }
            return false;
        }

        /// <summary>Whether the voice's note at <paramref name="index"/> was
        /// the suspended tone of some vertical it sounded in (at its attack,
        /// or at another voice's attack while held), so its next note owes the
        /// resolution.</summary>
        private static bool OwesResolution(ScoreView view, RuleCheckStyle style, int voice, int index)
        {
            // C153 first amendment: a device of the weak minim owes the step down.
            if (IsWeakMinimDevice(view, style, voice, index)) return true;
            var note = view.Note(voice, index);
            var instants = new List<(long T, double Scale, NoteMetricClass Metric)>
                { (note.Start, 1.0, view.MetricClass(voice, index)) };
            foreach (long t in view.OtherAttacksDuring(voice, index))
                instants.Add((t, DissonanceRefusalRules.TransitionalLimitScale, NoteMetricClass.Ungridded));
            foreach (var (t, scale, metric) in instants)
            {
                var sounding = view.SoundingAt(t, except: voice);
                var pitches = sounding.Select(s => s.Pitch).Append(note.Pitch).ToArray();
                double metricScale = DissonanceRefusalRules.MetricCeilingScale(style.SonorityProfile, metric);
                double stable = DissonanceRefusalRules.StableLimit(style.Sonority, scale, metricScale);
                double tension = style.Sonority.Tension(pitches);
                if (tension <= stable) continue;
                if (DissonanceRefusalRules.IsOutlier(style.Sonority, style.SonorityProfile, tension, metricScale)) continue;
                var (culprit, maxDrop) = DissonanceRefusalRules.Culprit(style.Sonority, pitches, tension);
                if (DissonanceRefusalRules.IsUnresolvable(tension, maxDrop, stable)) continue;
                if (culprit == pitches.Length - 1) return true;
                // C101: the note carried a fresh strike's dissonance as its suspension.
                if (t != note.Start && t % Semibreve == 0)
                {
                    var c = culprit < sounding.Count ? view.Note(sounding[culprit].Voice, sounding[culprit].Index) : note;
                    if (c.Start == t
                        && HeldToneCarrying(view, style, t, voice, index, sounding, pitches, stable, culprit, anyResolution: true)
                           == pitches.Length - 1)
                        return true;
                }
            }
            // C101: the note held into another voice's strike as its suspension.
            foreach (long t in view.OtherAttacksDuring(voice, index))
            {
                if (t == note.Start || t % Semibreve != 0) continue;
                foreach (var (attacker, attackerIndex, _) in view.SoundingAt(t, except: voice))
                    if (view.Note(attacker, attackerIndex).Start == t
                        && HeldSuspension(view, style, voice, index, attacker, t, written: false))
                        return true;
            }
            return false;
        }

        /// <summary>C101: whether a strike by <paramref name="strikerVoice"/> at
        /// <paramref name="t"/> (a semibreve onset) against the note of
        /// <paramref name="heldVoice"/> held there is that note's suspension —
        /// the held note begun before <paramref name="t"/>, consonant against
        /// the striking voice when struck, in the vocabulary, and resolving down
        /// by step to a consonance against the strike: its written next note,
        /// or, <paramref name="written"/> false, a step below it.</summary>
        private static bool HeldSuspension(ScoreView view, RuleCheckStyle style, int heldVoice, int heldIndex,
            int strikerVoice, long t, bool written)
        {
            if (t % Semibreve != 0) return false;
            var held = view.Note(heldVoice, heldIndex);
            if (held.Start >= t) return false;
            int strikeIndex = view.SoundingIndex(strikerVoice, t);
            if (strikeIndex < 0) return false;
            int strike = view.Note(strikerVoice, strikeIndex).Pitch;
            int prepIndex = view.SoundingIndex(strikerVoice, held.Start);
            bool prepared = prepIndex < 0
                || style.Parser.ClassifyVertical(Math.Abs(held.Pitch - view.Note(strikerVoice, prepIndex).Pitch))
                   != ConsonanceClass.Dissonance;
            int? next = heldIndex + 1 < view.Count(heldVoice) ? view.Note(heldVoice, heldIndex + 1).Pitch : null;
            return DissonanceRefusalRules.HeldToneSuspensionLicensed(style.Parser, held.Pitch, strike,
                prepared, next, written);
        }

        /// <summary>C101: the index in <paramref name="pitches"/> (the sounding
        /// notes, then the voice's own) of the first HELD tone whose removal
        /// alone brings the vertical to the ceiling and whose next note resolves
        /// down by step (<paramref name="anyResolution"/>: whatever its next
        /// note), or −1.</summary>
        private static int HeldToneCarrying(ScoreView view, RuleCheckStyle style, long t, int voice, int ownIndex,
            IReadOnlyList<(int Voice, int Index, int Pitch)> sounding, int[] pitches, double stable, int culprit,
            bool anyResolution = false)
        {
            var held = new bool[pitches.Length];
            var notes = new (int Voice, int Index)[pitches.Length];
            for (int k = 0; k < sounding.Count; k++) notes[k] = (sounding[k].Voice, sounding[k].Index);
            notes[^1] = (voice, ownIndex);
            for (int k = 0; k < pitches.Length; k++) held[k] = view.Note(notes[k].Voice, notes[k].Index).Start != t;
            while (true)
            {
                int k = DissonanceRefusalRules.HeldToneUnderCeiling(style.Sonority, pitches, held, stable, culprit);
                if (k < 0) return -1;
                held[k] = false;
                var (v, i) = notes[k];
                int? next = i + 1 < view.Count(v) ? view.Note(v, i + 1).Pitch : null;
                if (anyResolution || DissonanceRefusalRules.ResolvesDownByStep(pitches[k], next)) return k;
            }
        }

        /// <summary>The score read with one note's pitch replaced.</summary>
        private sealed class ScoreView
        {
            private readonly FinishedScore _score;
            private readonly int _voice, _index, _pitch;
            private readonly HashSet<int> _chromaticPairLows;

            public ScoreView(FinishedScore score, int voice, int index, int pitch)
            {
                _score = score; _voice = voice; _index = index; _pitch = pitch;
                _chromaticPairLows = LineRefusalRules.ChromaticPairLowsOf(score.Mode,
                    score.Arrivals.Select(a => (int?)a.FinalPitch));
            }

            public int Count(int voice) => _score.Voices[voice].Count;

            public ScoreNote Note(int voice, int index)
            {
                var n = _score.Voices[voice][index];
                return voice == _voice && index == _index ? n with { Pitch = _pitch } : n;
            }

            public bool Abuts(int voice, int earlier, int later)
            {
                var a = _score.Voices[voice][earlier];
                return a.Start + a.Length == _score.Voices[voice][later].Start;
            }

            /// <summary>The index of the voice's note sounding at
            /// <paramref name="t"/>, or −1.</summary>
            public int SoundingIndex(int voice, long t)
            {
                var notes = _score.Voices[voice];
                for (int i = 0; i < notes.Count; i++)
                {
                    if (notes[i].Start > t) break;
                    if (t < notes[i].Start + notes[i].Length) return i;
                }
                return -1;
            }

            /// <summary>The other voices sounding at <paramref name="t"/>, in
            /// score order: (voice, note index, pitch).</summary>
            public List<(int Voice, int Index, int Pitch)> SoundingAt(long t, int except)
            {
                var result = new List<(int, int, int)>();
                for (int v = 0; v < _score.Voices.Count; v++)
                {
                    if (v == except) continue;
                    int i = SoundingIndex(v, t);
                    if (i >= 0) result.Add((v, i, Note(v, i).Pitch));
                }
                return result;
            }

            /// <summary>Every instant strictly inside the note's span at which
            /// another voice attacks.</summary>
            public List<long> OtherAttacksDuring(int voice, int index)
            {
                var note = _score.Voices[voice][index];
                var instants = new SortedSet<long>();
                for (int v = 0; v < _score.Voices.Count; v++)
                {
                    if (v == voice) continue;
                    foreach (var n in _score.Voices[v])
                        if (n.Start > note.Start && n.Start < note.Start + note.Length) instants.Add(n.Start);
                }
                return instants.ToList();
            }

            private (int Count, int Index) Subdivision(int voice, int index)
            {
                var notes = _score.Voices[voice];
                long sb = notes[index].Start / Semibreve * Semibreve;
                int count = 0, at = 0;
                foreach (var n in notes)
                {
                    if (n.Start < sb || n.Start >= sb + Semibreve) continue;
                    if (n.Start < notes[index].Start) at++;
                    count++;
                }
                return (count, at);
            }

            public bool IsStrong(int voice, int index)
            {
                var (count, at) = Subdivision(voice, index);
                return _score.Voices[voice][index].Start % Semibreve == 0 || (count >= 4 && at % 2 == 0);
            }

            public NoteMetricClass MetricClass(int voice, int index)
            {
                var (count, at) = Subdivision(voice, index);
                return DissonanceRefusalRules.MetricClassOf(count, at, IsStrong(voice, index));
            }

            /// <summary>The phrase holding an instant: its index, start, arrival
            /// and final pitch (see <see cref="FinishedScore"/>).</summary>
            private (int Phrase, long Start, long Arrival, int? Final) PhraseAt(long t)
            {
                var arrivals = _score.Arrivals;
                long start = 0;
                for (int p = 0; p < arrivals.Count; p++)
                {
                    if (t < arrivals[p].Arrival + Semibreve) return (p, start, arrivals[p].Arrival, arrivals[p].FinalPitch);
                    start = arrivals[p].Arrival + Semibreve;
                }
                return arrivals.Count == 0
                    ? (0, 0, long.MaxValue, null)
                    : (arrivals.Count - 1, start, arrivals[^1].Arrival, arrivals[^1].FinalPitch);
            }

            private bool IsClosingAttack(int voice, int index, long arrival)
            {
                var notes = _score.Voices[voice];
                long s = notes[index].Start;
                if (s < arrival || s >= arrival + Semibreve) return false;
                return index + 1 >= notes.Count || notes[index + 1].Start >= arrival + Semibreve;
            }

            public LineNoteFacts LineFacts(int voice, int index)
            {
                var note = Note(voice, index);
                var (phrase, _, arrival, final) = PhraseAt(note.Start);
                var prev = index > 0 ? Note(voice, index - 1) : (ScoreNote?)null;
                return new LineNoteFacts(
                    Mode: _score.Mode,
                    Florid: true,
                    PreviousPitch: prev?.Pitch,
                    ContiguousWithPrevious: index > 0 && Abuts(voice, index - 1, index),
                    PreviousValueClass: prev is ScoreNote p ? MelodicValueClasses.ClassOf(p.Length) : default,
                    PreviousOnMinimGrid: prev is ScoreNote q && q.Start % (Semibreve / 2) == 0,
                    AtPhraseLastOrPenultimate: note.Start >= arrival - Semibreve && note.Start < arrival + Semibreve,
                    IsClosingAttack: IsClosingAttack(voice, index, arrival),
                    IsBottomVoice: voice == _score.Voices.Count - 1,
                    InLastPhrase: phrase == Math.Max(0, _score.Arrivals.Count - 1),
                    PhraseFinalPitch: final,
                    PhraseHasActivePlan: false,
                    ChromaticPairLows: _chromaticPairLows,
                    PitchBeforePrevious: index > 1 && Abuts(voice, index - 2, index - 1) ? Note(voice, index - 2).Pitch : null);
            }

            /// <summary>Whether the note begins where the voice's note before it ended. A voice's
            /// first note after a rest has no vertical before (ruling C203 first amendment, as the
            /// search judges it).</summary>
            private bool FollowsItsNoteBefore(int voice, int index) => index > 0 && Abuts(voice, index - 1, index);

            /// <summary>The pair context of the note against another voice's
            /// note sounding at its attack — the search's <c>PairContext</c>
            /// read from the score.</summary>
            public CandidateContext PairContext(int voice, int index, int other, int otherIndex, MelodicProfile? style,
                WeakMinimRules weakMinimRules = WeakMinimRules.None)
            {
                var note = Note(voice, index);
                var partner = Note(other, otherIndex);
                // The partner's pitch at its last attack before this instant (its
                // held note itself when it began earlier) and its next attack.
                int? partnerPrev = !FollowsItsNoteBefore(voice, index) ? null
                    : partner.Start < note.Start ? partner.Pitch
                    : otherIndex > 0 ? Note(other, otherIndex - 1).Pitch : null;
                // C115: the partner's pitch at this note's next onset (its end) — the
                // held note itself where it sounds on past that, else its next note.
                int? partnerNext = partner.Start + partner.Length > note.Start + note.Length ? partner.Pitch
                    : otherIndex + 1 < Count(other) ? Note(other, otherIndex + 1).Pitch : null;
                return Context(voice, index, partner.Pitch, partnerPrev, partnerNext,
                    note.Pitch != partner.Pitch ? note.Pitch > partner.Pitch : voice < other, style,
                    partnerHeld: partner.Start < note.Start,
                    partnerIsLowest: IsLowestSoundingAt(note.Start, partner.Pitch, except: voice), weakMinimRules,
                    partnerHoldsPastTheLine: partner.Start + partner.Length > (note.Start / Semibreve + 1) * Semibreve);
            }

            /// <summary>The attacker-perspective context while the note is held
            /// — the search's <c>SpannedAttackerContext</c> read from the score:
            /// the attacker is the grammar's candidate, the held note its
            /// reference.</summary>
            public CandidateContext SpannedAttackerContext(int attacker, int attackerIndex,
                int holder, int holderIndex, MelodicProfile? style,
                WeakMinimRules weakMinimRules = WeakMinimRules.None)
            {
                var held = Note(holder, holderIndex);
                var attack = Note(attacker, attackerIndex);
                int? prevReference = null;
                if (FollowsItsNoteBefore(attacker, attackerIndex))
                {
                    long prevAttack = Note(attacker, attackerIndex - 1).Start;
                    int sounding = SoundingIndex(holder, prevAttack);
                    if (sounding >= 0) prevReference = Note(holder, sounding).Pitch;
                }
                int? nextReference = attackerIndex + 1 < Count(attacker)
                    && Note(attacker, attackerIndex + 1).Start < held.Start + held.Length
                    ? held.Pitch : null;
                return Context(attacker, attackerIndex, held.Pitch, prevReference, nextReference,
                    attack.Pitch != held.Pitch ? attack.Pitch > held.Pitch : attacker < holder, style,
                    partnerHeld: held.Start < attack.Start,
                    partnerIsLowest: IsLowestSoundingAt(attack.Start, held.Pitch, except: attacker), weakMinimRules,
                    partnerHoldsPastTheLine: held.Start + held.Length > (attack.Start / Semibreve + 1) * Semibreve);
            }

            private CandidateContext Context(int voice, int index, int reference, int? prevReference,
                int? nextReference, bool upper, MelodicProfile? style,
                bool partnerHeld = false, bool partnerIsLowest = false,
                WeakMinimRules weakMinimRules = WeakMinimRules.None, bool partnerHoldsPastTheLine = false)
            {
                var note = Note(voice, index);
                var (_, start, arrival, final) = PhraseAt(note.Start);
                var (count, at) = Subdivision(voice, index);
                ScoreNote? prev = index > 0 ? Note(voice, index - 1) : null;
                ScoreNote? prevPrev = index > 1 ? Note(voice, index - 2) : null;
                return new CandidateContext(
                    CfPitch: reference,
                    CandidatePitch: note.Pitch,
                    PrevCfPitch: prevReference,
                    PrevFreePitch: prev?.Pitch,
                    FreeIsUpper: upper,
                    IsFirst: note.Start < start + Semibreve,
                    IsLast: note.Start >= arrival && note.Start < arrival + Semibreve,
                    IsPenultimate: note.Start >= arrival - Semibreve && note.Start < arrival,
                    Mode: _score.Mode,
                    IsStrongPosition: IsStrong(voice, index),
                    PrevPrevFreePitch: prevPrev?.Pitch,
                    NextCfPitch: nextReference,
                    IsFirstSpecies: false,
                    SubdivisionCount: count > 0 ? count : null,
                    SubdivisionIndex: at,
                    CandidateDurationChronons: note.Length,
                    PrevOwnDurationChronons: prev?.Length,
                    FreeIsBottomRegister: voice == _score.Voices.Count - 1,
                    PhraseFinalPitch: final,
                    CadencePlanned: false,
                    MelodicStyle: style,
                    PrevIsContiguous: index > 0 && Abuts(voice, index - 1, index),
                    PrevPrevIsContiguous: index == 0 || (index > 1 && Abuts(voice, index - 2, index - 1)),
                    // C153 first amendment: the facts the rules of the weak minim read,
                    // filled only where the style names one of them.
                    StrikePlace: weakMinimRules != WeakMinimRules.None ? PlaceInSemibreve(note.Start) : null,
                    PrevStrikePlace: weakMinimRules != WeakMinimRules.None && prev is ScoreNote before
                        ? PlaceInSemibreve(before.Start) : null,
                    PartnerHeld: weakMinimRules != WeakMinimRules.None && partnerHeld,
                    PartnerIsLowest: weakMinimRules != WeakMinimRules.None && partnerIsLowest,
                    PartnerHoldsPastTheLine: weakMinimRules != WeakMinimRules.None && partnerHoldsPastTheLine,
                    WeakMinimRules: weakMinimRules);
            }

            /// <summary>C153 first amendment: the crotchet place (0 to 3) of an instant
            /// in its semibreve, or null off the crotchets.</summary>
            private static int? PlaceInSemibreve(long t)
                => t % (Semibreve / 4) == 0 ? (int)(t % Semibreve / (Semibreve / 4)) : null;

            /// <summary>C153 first amendment: whether no voice but
            /// <paramref name="except"/> sounds below <paramref name="pitch"/> at
            /// <paramref name="t"/>.</summary>
            private bool IsLowestSoundingAt(long t, int pitch, int except)
            {
                foreach (var (_, _, other) in SoundingAt(t, except))
                    if (other < pitch) return false;
                return true;
            }
        }
    }
}
