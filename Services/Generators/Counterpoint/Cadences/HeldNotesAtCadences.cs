using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Services.Generators.Counterpoint.Cadences
{
    /// <summary>What a voice does at a cadence's arrival that can be turned into a held note.</summary>
    public enum HeldNoteKind
    {
        /// <summary>The voice strikes the fifth above the goal's note again: the two notes become one.</summary>
        FifthStruckAgain,
        /// <summary>The voice falls from the fourth above the goal's note to the third: the fourth is
        /// held a minim longer and the third comes a minim later.</summary>
        FourthFallsToTheThird,
        /// <summary>As above, where the third lasts a minim only: the third takes the place of the
        /// voice's next note, which is left out.</summary>
        FourthFallsInTheNextNotesPlace,
    }

    /// <summary>One such place: the voice, its note before the arrival (the next note is the one it
    /// strikes there), the arrival, and what the voice does.</summary>
    public readonly record struct HeldNotePlace(int Voice, int NoteIndex, long Arrival, HeldNoteKind Kind);

    /// <summary>
    /// Ruling C188 eleventh amendment (2026-12-16, his "see what we can do to get closer to
    /// Palestrina's figure"): the places of a FINISHED score where a voice strikes a note at a
    /// cadence's arrival that it could hold over from before. The search tries such a note first
    /// (tenth amendment) and loses most of them when it comes back through the cadence for a cause
    /// elsewhere; here the finished music is read, and the search puts the held note in where no
    /// rule of the style refuses it (<see cref="JointVoiceSearchEngine"/>,
    /// HoldNotesOverArrivals). Read from the notes alone, not from a plan: a cadence is a voice
    /// rising a semitone from a sharpened note onto the start of a measure, four voices sounding,
    /// the lowest of them on the goal's note.
    /// </summary>
    public static class HeldNotesAtCadences
    {
        private const long Semibreve = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        private const long Minim = Semibreve / 2;
        /// <summary>The longest note the pieces hold: a breve.</summary>
        private const long Longest = 2 * Semibreve;

        /// <param name="everyKind">C204 thirtieth amendment, for a style with its own formulas: the
        /// cadences on a semitone of the scale too, the lowest voice falling to the goal by a fifth or
        /// a step (or rising a fourth), and those on a whole tone over a lowest voice that falls a
        /// semitone.</param>
        public static List<HeldNotePlace> Find(IReadOnlyList<IReadOnlyList<ScoreNote>> voices, ModeContext mode, bool everyKind = false)
        {
            var found = new List<HeldNotePlace>();
            for (int rising = 0; rising < voices.Count; rising++)
                for (int i = 1; i < voices[rising].Count; i++)
                {
                    var goal = voices[rising][i];
                    var sharpened = voices[rising][i - 1];
                    long arrival = goal.Start;
                    int rise = goal.Pitch - sharpened.Pitch;
                    if (arrival % Semibreve != 0 || goal.Length < Minim || sharpened.Start + sharpened.Length != arrival) continue;
                    bool onASharpenedNote = rise == 1 && LineRefusalRules.IsSharpenedTone(mode, sharpened.Pitch);
                    if (!onASharpenedNote && !(everyKind && rise is (1 or 2))) continue;
                    var at = voices.Select(v => SoundingAt(v, arrival)).ToList();
                    if (at.Count(n => n >= 0) < 4) continue;
                    int lowestThere = Enumerable.Range(0, voices.Count).Where(v => at[v] >= 0).Min(v => voices[v][at[v]].Pitch);
                    if (Mod12(goal.Pitch - lowestThere) != 0) continue;
                    // The lowest voice: the lowest just before the arrival; where two share that note,
                    // the one lower at the arrival.
                    var before = voices.Select(v => SoundingAt(v, arrival - 1)).ToList();
                    if (before.Count(n => n >= 0) < 4) continue;
                    int lowest = Enumerable.Range(0, voices.Count).Where(v => before[v] >= 0 && at[v] >= 0)
                        .OrderBy(v => voices[v][before[v]].Pitch).ThenBy(v => voices[v][at[v]].Pitch).First();
                    if (lowest == rising) continue;
                    if (!onASharpenedNote)
                    {
                        int fall = voices[lowest][before[lowest]].Pitch - voices[lowest][at[lowest]].Pitch;
                        if (rise == 1 ? fall is not (1 or 2 or 7 or -5) : fall != 1) continue;
                    }
                    for (int v = 0; v < voices.Count; v++)
                    {
                        if (v == rising || v == lowest || before[v] < 0 || at[v] != before[v] + 1) continue;
                        var held = voices[v][before[v]];
                        var struck = voices[v][at[v]];
                        // A minim or longer, struck on a minim of the measure, and ending at the arrival.
                        if (struck.Start != arrival || held.Start + held.Length != arrival
                            || held.Length < Minim || held.Start % Minim != 0) continue;
                        int from = Mod12(held.Pitch - goal.Pitch);
                        if (from == 7 && struck.Pitch == held.Pitch && struck.Length >= Minim
                            && held.Length + struck.Length <= Longest)
                            found.Add(new HeldNotePlace(v, before[v], arrival, HeldNoteKind.FifthStruckAgain));
                        else if (from == 5 && held.Pitch - struck.Pitch is 1 or 2 && held.Length + Minim <= Longest
                            && !AnotherVoiceHasTheThird(voices, v, goal.Pitch, arrival))
                        {
                            if (struck.Length >= Semibreve)
                                found.Add(new HeldNotePlace(v, before[v], arrival, HeldNoteKind.FourthFallsToTheThird));
                            else if (struck.Length == Minim && at[v] + 1 < voices[v].Count && voices[v][at[v] + 1] is var next
                                && next.Start == arrival + Minim && next.Length >= Minim)
                                found.Add(new HeldNotePlace(v, before[v], arrival, HeldNoteKind.FourthFallsInTheNextNotesPlace));
                        }
                    }
                }
            return found.Distinct().OrderBy(p => p.Arrival).ThenBy(p => p.Voice).ToList();
        }

        /// <summary>The voices with the note held at <paramref name="place"/>.</summary>
        public static IReadOnlyList<IReadOnlyList<ScoreNote>> WithTheNoteHeld(
            IReadOnlyList<IReadOnlyList<ScoreNote>> voices, HeldNotePlace place)
        {
            var line = voices[place.Voice].ToList();
            var held = line[place.NoteIndex];
            var struck = line[place.NoteIndex + 1];
            if (place.Kind == HeldNoteKind.FifthStruckAgain)
            {
                line[place.NoteIndex] = held with { Length = held.Length + struck.Length };
                line.RemoveAt(place.NoteIndex + 1);
            }
            else if (place.Kind == HeldNoteKind.FourthFallsInTheNextNotesPlace)
            {
                line[place.NoteIndex] = held with { Length = held.Length + Minim };
                line[place.NoteIndex + 1] = line[place.NoteIndex + 2] with { Pitch = struck.Pitch };
                line.RemoveAt(place.NoteIndex + 2);
            }
            else
            {
                line[place.NoteIndex] = held with { Length = held.Length + Minim };
                line[place.NoteIndex + 1] = struck with { Start = struck.Start + Minim, Length = struck.Length - Minim };
            }
            var all = voices.ToList();
            all[place.Voice] = line;
            return all;
        }

        /// <summary>The first rule of the style that the held note breaks and the notes as they
        /// stood did not, or null where it breaks none. Every note sounding from the held note's
        /// start to the end of the note after it is asked, in every voice.
        /// <para>The rule check's answers on PAIRS at the arrival are set aside and the pairs
        /// judged here: the check knows neither of the two things the search allows at a held
        /// arrival (tenth amendment, 3a and 3b), a fourth between two notes that both stand above
        /// the goal's note in the lowest voice, and a held note whose fall lies inside the phrase's
        /// last measure. A fifth held instead of struck again changes no interval. A held fourth
        /// must be consonant just before the arrival with every voice but the rising one, stand
        /// for its minim against the goal's note, its fifth and its sixth only, and fall without
        /// parallel fifths or octaves.</para></summary>
        public static string? RuleBroken(FinishedScore before, HeldNotePlace place, RuleCheckStyle style)
        {
            if (place.Kind != HeldNoteKind.FifthStruckAgain && FourthRefused(before, place, style) is { } why) return why;
            var after = before with { Voices = WithTheNoteHeld(before.Voices, place) };
            long from = before.Voices[place.Voice][place.NoteIndex].Start;
            var struck = before.Voices[place.Voice][place.NoteIndex + 1];
            long until = struck.Start + struck.Length + 1;
            if (place.Kind == HeldNoteKind.FourthFallsInTheNextNotesPlace)
            {
                var left = before.Voices[place.Voice][place.NoteIndex + 2];
                until = left.Start + left.Length + 1;
            }
            if (NewParallels(before.Voices, after.Voices, new[] { place.Voice }, from, until)) return "parallel fifths or octaves";
            // Pairs judged above: the held note's own, those of the notes struck at the arrival, and
            // (at the fall) another voice striking its own note again, which owes nothing.
            return FirstNewRule(before, after, place.Voice, from, until, style, (v, i) =>
                v == place.Voice ? i == place.NoteIndex
                : after.Voices[v][i].Start == place.Arrival
                  || (place.Kind != HeldNoteKind.FifthStruckAgain && i > 0 && after.Voices[v][i].Start == place.Arrival + Minim
                      && after.Voices[v][i - 1].Pitch == after.Voices[v][i].Pitch));
        }

        /// <summary>Ruling C188 twelfth amendment (2026-12-16): the places where a voice holds the
        /// fourth over the arrival for a minim and the other voice strikes the fifth there for a
        /// semibreve or more, coming from the fourth or the fifth: it can strike the SIXTH beside
        /// the held fourth and fall to the fifth as the fourth falls to the third (Palestrina: a
        /// sixth beside the fourth at 4.3 in 100 cadences; the program none). NoteIndex = the
        /// voice's note at the arrival; Sixth = the note it strikes, of the mode.</summary>
        public static List<(int Voice, int NoteIndex, long Arrival, int Sixth)> FindSixths(
            IReadOnlyList<IReadOnlyList<ScoreNote>> voices, ModeContext mode)
        {
            var found = new List<(int, int, long, int)>();
            for (int rising = 0; rising < voices.Count; rising++)
                for (int i = 1; i < voices[rising].Count; i++)
                {
                    var goal = voices[rising][i];
                    var sharpened = voices[rising][i - 1];
                    long arrival = goal.Start;
                    if (arrival % Semibreve != 0 || goal.Length < Minim || goal.Pitch - sharpened.Pitch != 1
                        || sharpened.Start + sharpened.Length != arrival
                        || !LineRefusalRules.IsSharpenedTone(mode, sharpened.Pitch)) continue;
                    bool fourthHeld = false;
                    for (int v = 0; v < voices.Count && !fourthHeld; v++)
                    {
                        int h = SoundingAt(voices[v], arrival);
                        fourthHeld = v != rising && h >= 0 && h + 1 < voices[v].Count && voices[v][h].Start < arrival
                            && voices[v][h].Start + voices[v][h].Length == arrival + Minim
                            && Mod12(voices[v][h].Pitch - goal.Pitch) == 5 && voices[v][h].Pitch - voices[v][h + 1].Pitch is 1 or 2;
                    }
                    if (!fourthHeld) continue;
                    for (int v = 0; v < voices.Count; v++)
                    {
                        int at = SoundingAt(voices[v], arrival);
                        if (v == rising || at < 1) continue;
                        var fifth = voices[v][at];
                        var before = voices[v][at - 1];
                        if (fifth.Start != arrival || fifth.Length < Semibreve || Mod12(fifth.Pitch - goal.Pitch) != 7
                            || before.Start + before.Length != arrival || fifth.Pitch - before.Pitch is not (0 or 2)) continue;
                        int sixth = mode.IsInMode(fifth.Pitch + 1) ? fifth.Pitch + 1 : fifth.Pitch + 2;
                        if (mode.IsInMode(sixth)) found.Add((v, at, arrival, sixth));
                    }
                }
            return found.Distinct().OrderBy(p => p.Item3).ToList();
        }

        /// <summary>The voices with the sixth struck at the arrival and the fifth a minim later.</summary>
        public static IReadOnlyList<IReadOnlyList<ScoreNote>> WithTheSixth(
            IReadOnlyList<IReadOnlyList<ScoreNote>> voices, int voice, int noteIndex, int sixth)
        {
            var line = voices[voice].ToList();
            var fifth = line[noteIndex];
            line[noteIndex] = new ScoreNote(fifth.Start, Minim, sixth);
            line.Insert(noteIndex + 1, new ScoreNote(fifth.Start + Minim, fifth.Length - Minim, fifth.Pitch));
            var all = voices.ToList();
            all[voice] = line;
            return all;
        }

        /// <summary>The first rule of the style the sixth breaks that was not broken before, or
        /// null.</summary>
        public static string? SixthRefused(FinishedScore before, int voice, int noteIndex, int sixth, RuleCheckStyle style)
        {
            var fifth = before.Voices[voice][noteIndex];
            long falls = fifth.Start + Minim, measureEnds = fifth.Start + Semibreve;
            // The pairs of this measure are judged here, as the held fourth's are: beside the sixth only
            // the goal's note and the fourth, beside the fifth after it only the goal's note and the
            // third. (The rule check refuses a fifth struck under a goal's note that is held above it,
            // a fourth between two upper voices, which the search allows at such an arrival.)
            int goal = fifth.Pitch - 7;
            for (int v = 0; v < before.Voices.Count; v++)
            {
                if (v == voice) continue;
                foreach (int i in Overlapping(before.Voices[v], fifth.Start, falls))
                    if (Mod12(before.Voices[v][i].Pitch - goal) is not (0 or 5)) return "a note that the sixth cannot stand against";
                foreach (int i in Overlapping(before.Voices[v], falls, measureEnds))
                    if (Mod12(before.Voices[v][i].Pitch - goal) is not (0 or 3 or 4)) return "a note that the fifth after it cannot stand against";
            }
            return FirstNewRule(before, before with { Voices = WithTheSixth(before.Voices, voice, noteIndex, sixth) },
                voice, fifth.Start - 1, fifth.Start + fifth.Length + 1, style,
                (v, i) => v == voice ? i == noteIndex || i == noteIndex + 1 : before.Voices[v][i].Start < measureEnds);
        }

        /// <summary>One way to bring a voice back to the fifth at an arrival: the notes there that
        /// change pitch (their lengths stay), and what the voice did instead.</summary>
        public sealed record FifthLeft(long Arrival, string What, IReadOnlyList<(int Voice, long Start, int Pitch)> Changes);

        /// <summary>Ruling C188 twelfth amendment (2026-12-16): the places where, the lowest voice
        /// standing on the fifth under the sharpened note, another voice stands on the fifth too and
        /// strikes another note at the arrival. Palestrina's voice strikes or holds the fifth there at
        /// 47 in 100 of all his cadences, the program's at 36. It can strike the fifth again where no
        /// other voice has it. Where the other voice leapt from the second to the fifth, the two
        /// changed places: that voice then takes the third. NOT taken: the fall from the fifth to the
        /// third while the other voice has the goal's note, a formula of his own (8 in 100).</summary>
        public static List<FifthLeft> FindFifthsLeft(IReadOnlyList<IReadOnlyList<ScoreNote>> voices, ModeContext mode)
        {
            var found = new List<FifthLeft>();
            for (int rising = 0; rising < voices.Count; rising++)
                for (int i = 1; i < voices[rising].Count; i++)
                {
                    var goal = voices[rising][i];
                    var sharpened = voices[rising][i - 1];
                    long arrival = goal.Start;
                    if (arrival % Semibreve != 0 || goal.Length < Minim || goal.Pitch - sharpened.Pitch != 1
                        || sharpened.Start + sharpened.Length != arrival
                        || !LineRefusalRules.IsSharpenedTone(mode, sharpened.Pitch)) continue;
                    var at = voices.Select(v => SoundingAt(v, arrival)).ToList();
                    var before = voices.Select(v => SoundingAt(v, arrival - 1)).ToList();
                    var sounding = Enumerable.Range(0, voices.Count).Where(v => at[v] >= 0 && before[v] >= 0).ToList();
                    if (sounding.Count != 4 || !sounding.Contains(rising)) continue;
                    int Before(int v) => voices[v][before[v]].Pitch;
                    int At(int v) => voices[v][at[v]].Pitch;
                    int lowest = sounding.OrderBy(Before).ThenBy(At).First();
                    if (lowest == rising || Mod12(Before(lowest) - goal.Pitch) != 7 || Mod12(At(lowest) - goal.Pitch) != 0) continue;
                    var others = sounding.Where(v => v != rising && v != lowest).ToList();
                    foreach (int v in others)
                    {
                        int w = others.First(o => o != v);
                        if (Mod12(Before(v) - goal.Pitch) != 7 || At(v) == Before(v) || voices[v][at[v]].Start != arrival
                            || voices[v][at[v]].Length < Minim || Before(v) < At(lowest)) continue;
                        int to = Mod12(At(v) - goal.Pitch), otherAt = Mod12(At(w) - goal.Pitch);
                        if (to == 7)
                        {
                            // Back to the octave it came from, or the note before in the octave it goes to.
                            found.Add(new FifthLeft(arrival, "the fifth in another octave", new[] { (v, arrival, Before(v)) }));
                            if (At(v) > Before(lowest))
                                found.Add(new FifthLeft(arrival, "the fifth in another octave, the note before moved", new[] { (v, voices[v][before[v]].Start, At(v)) }));
                        }
                        else if (otherAt == 7)
                        {
                            // The two changed places: the other came from the second.
                            if (to is not (3 or 4) || Mod12(Before(w) - goal.Pitch) != 2 || voices[w][at[w]].Start != arrival) continue;
                            found.Add(new FifthLeft(arrival, "two voices changing places",
                                new[] { (v, arrival, Before(v)), (w, arrival, Before(w) + to - 2) }));
                        }
                        else if (!(to is 3 or 4 && otherAt == 0))
                            found.Add(new FifthLeft(arrival, to is 8 or 9 ? "the sixth" : to == 0 ? "the goal's note" : "another note",
                                new[] { (v, arrival, Before(v)) }));
                    }
                }
            return found.OrderBy(p => p.Arrival).ToList();
        }

        /// <summary>The voices with the notes at the arrival changed.</summary>
        public static IReadOnlyList<IReadOnlyList<ScoreNote>> WithTheFifthKept(
            IReadOnlyList<IReadOnlyList<ScoreNote>> voices, FifthLeft place)
        {
            var all = voices.ToList();
            foreach (var (voice, start, pitch) in place.Changes)
                all[voice] = all[voice].Select(n => n.Start == start ? n with { Pitch = pitch } : n).ToList();
            return all;
        }

        /// <summary>The first rule of the style that the changed notes break and the notes as they
        /// stood did not, or null.</summary>
        public static string? FifthKeptRefused(FinishedScore before, FifthLeft place, RuleCheckStyle style)
        {
            var after = before with { Voices = WithTheFifthKept(before.Voices, place) };
            long from = place.Changes.Min(c => c.Start), until = place.Arrival;
            int own = place.Changes[0].Voice, kept = SoundingAt(after.Voices[own], place.Arrival);
            int goal = after.Voices[own][kept].Pitch - 7;
            foreach (var (voice, start, _) in place.Changes)
                until = Math.Max(until, after.Voices[voice].Where(n => n.Start == start).Max(n => n.Start + n.Length));
            // The chord is judged here: from the arrival on the fifth stands against the goal's note,
            // its third and its fifth only, the goal's note in the lowest voice. (The rule check reads
            // a goal's note a fourth above the fifth as a dissonance, and then asks both voices to
            // leave it as one; the search allows that fourth, the goal's note sounding below.)
            for (int v = 0; v < after.Voices.Count; v++)
                foreach (int i in Overlapping(after.Voices[v], place.Arrival, until))
                    if (after.Voices[v][i].Start <= place.Arrival && Mod12(after.Voices[v][i].Pitch - goal) is not (0 or 3 or 4 or 7)) return "a note that the fifth cannot stand against";
            for (long t = place.Arrival; t < until; t += Minim / 2)
            {
                int low = after.Voices.Select(v => SoundingAt(v, t) is >= 0 and int i ? v[i].Pitch : int.MaxValue).Min();
                if (SoundingAt(after.Voices[own], t) == kept && low == after.Voices[own][kept].Pitch) return "the fifth would be the lowest note";
            }
            if (NewParallels(before.Voices, after.Voices, place.Changes.Select(c => c.Voice).ToList(), from, until)) return "parallel fifths or octaves";
            // The fourth against the goal's note is set aside, and with it the exit the rule check asks
            // of it. Not set aside: a changed voice's next note that is dissonant where it is struck,
            // since it is now reached from another note than before (a passing note reached by a leap).
            var changed = place.Changes.Select(c => c.Voice).ToHashSet();
            return FirstNewRule(before, after, own, from, until + 1, style, (v, i) =>
            {
                var note = after.Voices[v][i];
                if (note.Start < place.Arrival || note.Start > until) return false;
                if (note.Start > place.Arrival && changed.Contains(v)) return ConsonantWhereStruck(after.Voices, v, i);
                return note.Start == until || Mod12(note.Pitch - goal) is 0 or 3 or 4 or 7;
            });
        }

        /// <summary>Whether a note is consonant with every voice sounding where it is struck; a fourth
        /// or a tritone between two voices that both stand above the lowest is.</summary>
        private static bool ConsonantWhereStruck(IReadOnlyList<IReadOnlyList<ScoreNote>> voices, int voice, int index)
        {
            var note = voices[voice][index];
            var others = new List<int>();
            for (int v = 0; v < voices.Count; v++)
                if (v != voice && SoundingAt(voices[v], note.Start) is >= 0 and int i) others.Add(voices[v][i].Pitch);
            if (others.Count == 0) return true;
            int lowest = Math.Min(note.Pitch, others.Min());
            return others.All(p => (Math.Abs(p - note.Pitch) % 12) switch
            {
                0 or 3 or 4 or 7 or 8 or 9 => true,
                5 or 6 => p != lowest && note.Pitch != lowest,
                _ => false,
            });
        }

        /// <summary>Whether a changed voice and another move together from one fifth to another, or
        /// from one octave or unison to another, where they did not before.</summary>
        private static bool NewParallels(IReadOnlyList<IReadOnlyList<ScoreNote>> before,
            IReadOnlyList<IReadOnlyList<ScoreNote>> after, IReadOnlyList<int> changed, long from, long until)
        {
            foreach (int v in changed)
                foreach (var note in after[v])
                    if (note.Start >= from && note.Start <= until)
                        for (int u = 0; u < after.Count; u++)
                            if (u != v && ParallelAt(after, v, u, note.Start) && !ParallelAt(before, v, u, note.Start)) return true;
            return false;
        }

        private static bool ParallelAt(IReadOnlyList<IReadOnlyList<ScoreNote>> voices, int v, int u, long t)
        {
            int v1 = SoundingAt(voices[v], t), u1 = SoundingAt(voices[u], t), v0 = SoundingAt(voices[v], t - 1), u0 = SoundingAt(voices[u], t - 1);
            if (v1 < 0 || u1 < 0 || v0 < 0 || u0 < 0) return false;
            int a = voices[v][v0].Pitch, b = voices[u][u0].Pitch, c = voices[v][v1].Pitch, d = voices[u][u1].Pitch;
            return a != c && b != d && Math.Abs(a - b) % 12 is (0 or 7) and int first && Math.Abs(c - d) % 12 == first;
        }

        /// <summary>The first rule broken after the change that was not broken before it. A note that
        /// stood at the same moment is compared with itself; one at a new moment with every note its
        /// voice had in the stretch.</summary>
        private static string? FirstNewRule(FinishedScore before, FinishedScore after, int own, long from, long until,
            RuleCheckStyle style, Func<int, int, bool> pairsJudgedElsewhere)
        {
            for (int v = 0; v < before.Voices.Count; v++)
            {
                var stood = new Dictionary<long, List<string>>();
                foreach (int i in Overlapping(before.Voices[v], from, until))
                    stood[before.Voices[v][i].Start] = FinishedScoreRuleCheck.Refusals(before, style, v, i, before.Voices[v][i].Pitch);
                foreach (int i in Overlapping(after.Voices[v], from, until))
                {
                    var had = stood.TryGetValue(after.Voices[v][i].Start, out var same) ? same : stood.Values.SelectMany(r => r).ToList();
                    foreach (string rule in FinishedScoreRuleCheck.Refusals(after, style, v, i, after.Voices[v][i].Pitch))
                        if (!had.Contains(rule)
                            && !(rule is "pair-spanned" or DissonanceRefusalRules.PairCategorical && pairsJudgedElsewhere(v, i)))
                            return (v == own ? "the voice itself: " : "another voice: ") + rule;
                }
            }
            return null;
        }

        private static string? FourthRefused(FinishedScore score, HeldNotePlace place, RuleCheckStyle style)
        {
            var own = score.Voices[place.Voice];
            int held = own[place.NoteIndex].Pitch, fall = own[place.NoteIndex + 1].Pitch;
            long fallsAt = place.Arrival + Minim;
            for (int v = 0; v < score.Voices.Count; v++)
            {
                if (v == place.Voice) continue;
                var line = score.Voices[v];
                int before = SoundingAt(line, place.Arrival - 1);
                // The rising voice stands a tritone from the fourth: both sound above the lowest voice's note.
                if (before >= 0 && Math.Abs(line[before].Pitch - held) % 12 != 6
                    && style.Parser.ClassifyVertical(Math.Abs(line[before].Pitch - held)) == ConsonanceClass.Dissonance)
                    return "the fourth is dissonant before the arrival";
                foreach (int i in Overlapping(line, place.Arrival, fallsAt))
                    if (Mod12(line[i].Pitch - held) is not (7 or 2 or 3 or 4))
                        return "a note that the held fourth cannot stand against";
                int then = SoundingAt(line, fallsAt), last = SoundingAt(line, fallsAt - 1);
                if (then >= 0 && last >= 0 && line[then].Start == fallsAt && line[then].Pitch != line[last].Pitch
                    && Math.Abs(line[then].Pitch - fall) % 12 is (0 or 7) and int now && Math.Abs(line[last].Pitch - held) % 12 == now)
                    return "parallel fifths or octaves at the fall";
            }
            return null;
        }

        private static IEnumerable<int> Overlapping(IReadOnlyList<ScoreNote> line, long from, long until)
        {
            for (int i = 0; i < line.Count && line[i].Start < until; i++)
                if (line[i].Start + line[i].Length > from) yield return i;
        }

        /// <summary>Whether another voice sounds the third, or the second or fourth, above the
        /// goal's note within the arrival's first minim: the held fourth would stand against it.</summary>
        private static bool AnotherVoiceHasTheThird(IReadOnlyList<IReadOnlyList<ScoreNote>> voices, int own, int goal, long arrival)
        {
            for (int v = 0; v < voices.Count; v++)
                if (v != own)
                    foreach (int i in Overlapping(voices[v], arrival, arrival + Minim))
                        if (Mod12(voices[v][i].Pitch - goal) is >= 1 and <= 6) return true;
            return false;
        }

        private static int SoundingAt(IReadOnlyList<ScoreNote> line, long time)
        {
            for (int i = 0; i < line.Count && line[i].Start <= time; i++)
                if (line[i].Start + line[i].Length > time) return i;
            return -1;
        }

        private static int Mod12(int n) => ((n % 12) + 12) % 12;
    }
}
