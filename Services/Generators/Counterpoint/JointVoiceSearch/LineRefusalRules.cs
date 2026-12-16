using System;
using System.Collections.Generic;

namespace Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch
{
    /// <summary>
    /// The facts a line refusal reads at one note of one voice (ruling C98):
    /// everything is passed in, nothing is read from a search, so a caller
    /// holding a finished score can build them as well as the four-voice
    /// search does.
    /// </summary>
    /// <param name="Mode">The piece's mode: its pitch collection, ficta
    /// licence and re-inflection pairs.</param>
    /// <param name="Florid">The voice writes florid lines. The banned melodic
    /// intervals and the high-note law judge florid lines only; a 1:1 voice
    /// keeps its own soft leap limit.</param>
    /// <param name="PreviousPitch">The voice's own previous note, across a rest
    /// if there is one; null at the voice's first note.</param>
    /// <param name="ContiguousWithPrevious">The previous note ends exactly where
    /// this one begins (no rest between).</param>
    /// <param name="PreviousValueClass">The previous note's value class, read
    /// from its length (<see cref="MelodicValueClasses.ClassOf"/>).</param>
    /// <param name="PreviousOnMinimGrid">The previous note was attacked on the
    /// minim grid (the strong or the weak minim of its semibreve).</param>
    /// <param name="AtPhraseLastOrPenultimate">This note lies in the phrase's
    /// last or penultimate given note.</param>
    /// <param name="IsClosingAttack">This note is the voice's last attack
    /// inside the phrase's last given note.</param>
    /// <param name="IsBottomVoice">The voice is the texture's lowest
    /// register.</param>
    /// <param name="InLastPhrase">This note lies in the piece's last
    /// phrase.</param>
    /// <param name="PhraseFinalPitch">The tone this phrase closes on (the given
    /// voice's last note in it); null when unknown.</param>
    /// <param name="PhraseHasActivePlan">A cadence plan still stands for this
    /// phrase (it then owns the phrase's ficta). False for a finished
    /// score, which carries no plans.</param>
    /// <param name="ChromaticPairLows">The lower pitch class of every chromatic
    /// pair this piece can sound (<see cref="LineRefusalRules.ChromaticPairLowsOf"/>).</param>
    /// <param name="PitchBeforePrevious">The voice's note before its previous one, where that
    /// one followed it with no rest between; null otherwise.</param>
    public readonly record struct LineNoteFacts(
        ModeContext Mode,
        bool Florid,
        int? PreviousPitch,
        bool ContiguousWithPrevious,
        MelodicValueClass PreviousValueClass,
        bool PreviousOnMinimGrid,
        bool AtPhraseLastOrPenultimate,
        bool IsClosingAttack,
        bool IsBottomVoice,
        bool InLastPhrase,
        int? PhraseFinalPitch,
        bool PhraseHasActivePlan,
        IReadOnlySet<int> ChromaticPairLows,
        int? PitchBeforePrevious = null);

    /// <summary>
    /// The refusals that read only a voice's own line and the note's place in
    /// its phrase — stage one of separating the four-voice search's refusals
    /// from the search (ruling C98, 2026-10-30). Each rule takes everything it
    /// reads as arguments, so the search and a caller holding a finished score
    /// (the corpus measurement asked in
    /// <c>Design, etc\CORPUS_MEASUREMENTS_WANTED_2026-10-30.md</c> item 3) run
    /// the same code. The search calls these in its candidate loop, in the
    /// order and under the names it always used; the rules that read the
    /// search's own plans keep that part in the search (a cadence pin passes
    /// the mode ban, and its arrival leap is judged by the fill limit).
    /// </summary>
    public static class LineRefusalRules
    {
        /// <summary>Test program only (ruling C170's measurement): true = a raised leading
        /// tone is allowed also to a tone the mode closes on by the semitone from above (D
        /// sharp to E), in the search and in the cadence plans, as before 2026-12-04. Set
        /// once for a run; false in the app.</summary>
        internal static bool ProbeRaisedToneToASemitoneCloseAllowed;

        /// <summary>Test program only (ruling C185's measurement): true = a voice may leap to
        /// and from a sharpened tone by any interval the melodic ban lets through, as before
        /// 2026-12-13. Set once for a run; false in the app.</summary>
        internal static bool ProbeSharpenedToneLeapsAllowed;

        /// <summary>Test program only (ruling C187's measurement): true = a voice may make any
        /// two leaps in a row the same way, as before 2026-12-13. Set once for a run; false in
        /// the app.</summary>
        internal static bool ProbeTwoLeapsOneWayAllowed;

        /// <summary>The refusal names, as the search counts and reports them.</summary>
        public const string ModeBan = "mode-ban";
        public const string MelodicBan = "melodic-ban";
        public const string SharpenedToneLeap = "sharpened-tone-leap";
        public const string TwoLeapsOneWay = "two-leaps-one-way";
        public const string HighNoteLaw = "high-note-law";
        public const string PieceFinal = "piece-final";
        public const string CadenceLeap = "cadence-leap";
        public const string ChromaticStep = "chromatic-step";
        public const string PieceEndMajorThirdApproach = "piece-end-major-third-approach";
        public const string PieceEndOtherTone = "piece-end-other-tone";
        public const string PieceEndUnplannedMajorThird = "piece-end-unplanned-major-third";

        /// <summary>Ruling C143 (2026-11-19): a voice closes the piece on the
        /// tone the piece closes on, its fifth or its major third, and on no
        /// other tone — the minor third among those refused. Palestrina's
        /// four-voice movements end on a sonority with a minor third in 1% of
        /// the Dorian, 2% of the Aeolian and none of the other modes', and with
        /// some other tone in 0 to 2% (7% of the Lydian). A rule of the style
        /// (<c>SonorityProfile.LastSonorityOtherTonesRefused</c>): the search
        /// asks it only where the style says so, together with
        /// <see cref="IsPieceEndMajorThird"/>, which keeps a voice from being
        /// left with no close; it is not among <see cref="Refusals"/>.</summary>
        public static bool RefusesPieceEndOtherTone(in LineNoteFacts f, int pitch)
            => f.IsClosingAttack && f.InLastPhrase && f.PhraseFinalPitch is int pieceClose
               && PitchClass(pitch - pieceClose) is not (0 or 4 or 7);

        /// <summary>Ruling C143: the major third over the tone the piece closes
        /// on, at a voice's closing attack in the last phrase, in a voice above
        /// the bottom. Where the style rules the last sonority, this tone is
        /// admitted even where it lies outside the mode (raised by ficta), so
        /// that a voice refused the minor third still has the close Palestrina
        /// gives it; without that, the refusal left the search with no close at
        /// all in 2 of 32 pieces of one stored agent.</summary>
        public static bool IsPieceEndMajorThird(in LineNoteFacts f, int pitch)
            => f.IsClosingAttack && f.InLastPhrase && !f.IsBottomVoice
               && f.PhraseFinalPitch is int pieceClose && PitchClass(pitch - pieceClose) == 4;

        /// <summary>Ruling C143: a voice closes the piece on the major third
        /// over the closing tone only from the second, the fourth or the fifth
        /// above that tone, or from the major third itself. In Palestrina's
        /// four-voice movements (400 voices closing on it) the voice comes
        /// from the fourth in 32 to 91% by mode, from the second in 3 to 36%,
        /// from the fifth in 0 to 46%, holds or repeats it in 2 to 8%, and
        /// comes from the mode's own minor third (a chromatic step), from the
        /// final or from the sixth in none. A rule of the style, like
        /// <see cref="RefusesPieceEndOtherTone"/>.</summary>
        public static bool RefusesPieceEndMajorThirdApproach(in LineNoteFacts f, int pitch)
            => f.IsClosingAttack && f.InLastPhrase && f.PhraseFinalPitch is int pieceClose
               && PitchClass(pitch - pieceClose) == 4
               && f.PreviousPitch is int from
               && PitchClass(from - pieceClose) is not (2 or 4 or 5 or 7);

        /// <summary>Ruling C14.6: a pitch outside the mode is refused, except
        /// the cadential ficta (<see cref="IsCadentialFicta"/>). An
        /// unconstrained mode (an empty collection) refuses nothing.</summary>
        public static bool RefusesOutOfMode(in LineNoteFacts f, int pitch)
            => !f.Mode.IsInMode(pitch) && !IsCadentialFicta(f, pitch);

        /// <summary>Ruling C18.1: the cadential ficta — the leading tone to
        /// the phrase's own closing tone, at the approach positions only (the
        /// phrase's penultimate given note, or its last before the closing
        /// attack), never in the bottom voice, and not where a cadence plan
        /// still stands (the plan then owns the phrase's ficta).</summary>
        public static bool IsCadentialFicta(in LineNoteFacts f, int pitch)
        {
            if (!f.Mode.AllowFicta) return false;
            if (!f.AtPhraseLastOrPenultimate) return false;
            if (f.PhraseHasActivePlan) return false;
            if (f.IsBottomVoice) return false;
            if (f.PhraseFinalPitch is not int phraseFinal) return false;
            if (f.IsClosingAttack) return false;
            // Ruling C170 (2026-12-04): no raised leading tone to a tone the mode closes on by
            // the semitone from above (D sharp to E: none in 361 of Palestrina's movements).
            if (!ProbeRaisedToneToASemitoneCloseAllowed && f.Mode.TakesNoRaisedLeadingTone(phraseFinal)) return false;
            return PitchClass(pitch) == PitchClass(phraseFinal - 1);
        }

        /// <summary>The banned melodic intervals of the florid vocabulary
        /// (2026-08-02, signed since ISS-132(a)): a tritone, a major sixth, a
        /// seventh, a descending minor sixth, or anything beyond the octave
        /// from the voice's previous note — judged on the CONTIGUOUS line only,
        /// florid voices only.</summary>
        public static bool RefusesMelodicInterval(in LineNoteFacts f, int pitch)
            => f.Florid && f.PreviousPitch is int prev && f.ContiguousWithPrevious
               && Imitation.FloridMelodicBan.Bans(pitch - prev);

        /// <summary>Ruling C185 (2026-12-13; his finding in "Aeolian seed 4, before": the
        /// soprano leaps from C up to G sharp, "the preparation, is all wrong"). Judged on the
        /// CONTIGUOUS line only, florid voices only, like the melodic ban. A sharpened tone is
        /// C sharp, F sharp or G sharp where the mode does not hold it (the raised leading
        /// tones, as in ruling C141).
        /// <para>A voice LEAPS TO a sharpened tone only by a third: from the minor third above
        /// it or the major third below it. In Palestrina's 499 four-voice movements (15,984
        /// sharpened notes come to with no rest between) it is come to by step or repeated at
        /// 97%, from the minor third above at 356, from the major third below at 118, from the
        /// major sixth below at 3 (the melodic ban refuses that one), and from no other tone:
        /// the augmented fifth below (C up to G sharp), the augmented second below (F up to G
        /// sharp), the diminished fourth above (C down to G sharp), the fourths and the fifths
        /// stand at none.</para>
        /// <para>A voice never LEAVES a sharpened tone by an augmented second down (G sharp to
        /// F: none of 15,253) or a diminished fourth up (G sharp to C: 2). By semitones these
        /// read as a minor third, a major third and a minor sixth, which is why the melodic
        /// ban, counted in semitones, let them through.</para></summary>
        public static bool RefusesSharpenedToneLeap(in LineNoteFacts f, int pitch)
        {
            if (ProbeSharpenedToneLeapsAllowed) return false;
            if (!f.Florid || !f.ContiguousWithPrevious || f.PreviousPitch is not int prev) return false;
            int move = pitch - prev;
            if (IsSharpenedTone(f.Mode, pitch) && Math.Abs(move) is > 2 and < 12 && move is not (-3 or 4))
                return true;
            return move is -3 or 4 && IsSharpenedTone(f.Mode, prev) && f.Mode.IsInMode(pitch);
        }

        /// <summary>C sharp, F sharp or G sharp where the mode does not hold it.</summary>
        internal static bool IsSharpenedTone(ModeContext mode, int pitch)
            => PitchClass(pitch) is 1 or 6 or 8 && !mode.IsInMode(pitch);

        /// <summary>Ruling C187 (2026-12-13; his Audit of that morning, the approach to the
        /// cadence of measure 9: the soprano leaps from G up to D and from D up to F sharp).
        /// Two leaps in a row the same way that together make a tritone, a major seventh or more
        /// than an octave, two major thirds, or an octave by way of its major or minor sixth, are
        /// refused (<see cref="Imitation.FloridMelodicBan.BansTwoLeaps"/>). Judged on the
        /// CONTIGUOUS line only, florid voices only, like the melodic ban.</summary>
        public static bool RefusesTwoLeapsOneWay(in LineNoteFacts f, int pitch)
            => !ProbeTwoLeapsOneWayAllowed && f.Florid && f.ContiguousWithPrevious
               && f.PreviousPitch is int prev && f.PitchBeforePrevious is int before
               && Imitation.FloridMelodicBan.BansTwoLeaps(prev - before, pitch - prev);

        /// <summary>Ruling C58, the high-note law: an upward leap departing an
        /// accented crotchet (a semiminim-class note attacked on the minim
        /// grid) is refused. Same scope as the melodic ban.</summary>
        public static bool RefusesHighNoteLaw(in LineNoteFacts f, int pitch)
            => f.Florid && f.PreviousPitch is int prev && f.ContiguousWithPrevious
               && AccentedCrotchetLeapBan.Bans(pitch - prev, f.PreviousValueClass, f.PreviousOnMinimGrid);

        /// <summary>Ruling C18.1: the piece's last phrase closes on the final —
        /// the bottom voice's closing tone must be the final's pitch
        /// class.</summary>
        public static bool RefusesPieceFinal(in LineNoteFacts f, int pitch)
            => f.IsClosingAttack && f.IsBottomVoice && f.InLastPhrase
               && f.PhraseFinalPitch is int pieceFinal
               && PitchClass(pitch) != PitchClass(pieceFinal);

        /// <summary>Ruling C18.2: a voice above the bottom arrives at its
        /// phrase close by step or repetition, never by leap. A cadence pin's
        /// licensed arrival (C20.4, bounded by C68's fill limit) is judged by
        /// <paramref name="pinnedFillLimitInterval"/> instead: the diatonic
        /// interval may not exceed it. Null = no pin (a finished score).</summary>
        public static bool RefusesCadenceLeap(in LineNoteFacts f, int pitch, int? pinnedFillLimitInterval = null)
            => f.IsClosingAttack && !f.IsBottomVoice && f.PreviousPitch is int arrivalFrom
               && (pinnedFillLimitInterval is int limit
                   ? DiatonicOrdinal(f.Mode, arrivalFrom, pitch) > limit
                   : Math.Abs(pitch - arrivalFrom) > 2);

        /// <summary>Rulings C16/C18.4: a direct melodic step between a
        /// collection tone and its re-inflection (B against B-flat, C against
        /// the cadential C-sharp) is refused — across a rest too.</summary>
        public static bool RefusesChromaticStep(in LineNoteFacts f, int pitch)
            => f.PreviousPitch is int from && Math.Abs(pitch - from) == 1
               && f.ChromaticPairLows.Contains(PitchClass(Math.Min(pitch, from)));

        /// <summary>Every line rule that refuses <paramref name="pitch"/>, in
        /// the search's order. For a caller holding a finished score: unlike
        /// the search, which stops at the first refusal, this names them all.
        /// The melodic ban and the high-note law are judged independently
        /// here; the search reaches the high-note law only when the melodic
        /// ban passed.</summary>
        public static List<string> Refusals(in LineNoteFacts f, int pitch)
        {
            var refusals = new List<string>();
            if (RefusesOutOfMode(f, pitch)) refusals.Add(ModeBan);
            if (RefusesMelodicInterval(f, pitch)) refusals.Add(MelodicBan);
            if (RefusesSharpenedToneLeap(f, pitch)) refusals.Add(SharpenedToneLeap);
            if (RefusesTwoLeapsOneWay(f, pitch)) refusals.Add(TwoLeapsOneWay);
            if (RefusesHighNoteLaw(f, pitch)) refusals.Add(HighNoteLaw);
            if (RefusesPieceFinal(f, pitch)) refusals.Add(PieceFinal);
            if (RefusesCadenceLeap(f, pitch)) refusals.Add(CadenceLeap);
            if (RefusesChromaticStep(f, pitch)) refusals.Add(ChromaticStep);
            return refusals;
        }

        /// <summary>The pitches from <paramref name="low"/> to
        /// <paramref name="high"/> that no line rule refuses.</summary>
        public static List<int> AllowedPitches(in LineNoteFacts f, int low, int high)
        {
            var allowed = new List<int>();
            for (int pitch = low; pitch <= high; pitch++)
                if (Refusals(f, pitch).Count == 0) allowed.Add(pitch);
            return allowed;
        }

        /// <summary>The diatonic interval ordinal between two pitches on the
        /// mode's scale: 1 = a unison, 2 = a second, 5 = a fifth.</summary>
        public static int DiatonicOrdinal(ModeContext mode, int a, int b)
        {
            int low = Math.Min(a, b), high = Math.Max(a, b);
            int ordinal = 1;
            for (int p = low + 1; p <= high; p++)
                if (mode.PitchClasses.Contains(PitchClass(p)))
                    ordinal++;
            return ordinal;
        }

        /// <summary>Rulings C16/C18.4: the chromatic pairs a piece can sound,
        /// each stored as the LOWER pitch class of its (pc, pc+1) pair — the
        /// mode's own re-inflections (B-flat beside B) plus, where the mode
        /// allows ficta, each phrase-final tone's leading-tone pair (C beside
        /// the cadential C-sharp) when the leading tone lies outside the mode
        /// and the tone below it inside.</summary>
        public static HashSet<int> ChromaticPairLowsOf(ModeContext mode, IEnumerable<int?> phraseFinals)
        {
            var lows = new HashSet<int>();
            if (!mode.InflectionPairLows.IsDefaultOrEmpty)
                foreach (var low in mode.InflectionPairLows)
                    lows.Add(PitchClass(low));
            if (mode.AllowFicta && !mode.PitchClasses.IsDefaultOrEmpty)
                foreach (var pf in phraseFinals)
                    if (pf is int t)
                    {
                        int ficta = PitchClass(t - 1);
                        int low = PitchClass(t - 2);
                        if (!mode.PitchClasses.Contains(ficta) && mode.PitchClasses.Contains(low))
                            lows.Add(low);
                    }
            return lows;
        }

        private static int PitchClass(int pitch) => ((pitch % 12) + 12) % 12;
    }
}
