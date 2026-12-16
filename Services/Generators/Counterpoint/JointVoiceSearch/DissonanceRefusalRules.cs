namespace Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch
{
    /// <summary>The metric class of one attack, in the three-way form the
    /// corpus's grid takes (ruling D109, ISS-135(a)): the strong minim (the
    /// semibreve's own first attack), the weak minim (its mid-point), or
    /// between minims. Ungridded = the voice starts no note there.</summary>
    public enum NoteMetricClass
    {
        Ungridded,
        StrongMinim,
        WeakMinim,
        OffTheMinimGrid,
    }

    /// <summary>
    /// The dissonance refusals — stage two of separating the four-voice
    /// search's refusals from the search (ruling C98, 2026-10-30): the pair
    /// gate of the treatment grammar, the consonance ceiling of the whole
    /// vertical with its outlier and attribution tests, the preparation and
    /// resolution of a suspended tone, and the resolution a voice owes after
    /// a dissonance. Each takes everything it reads as arguments; the search
    /// calls them where it always judged these, under the same names, and a
    /// caller holding a finished score calls them through
    /// <see cref="FinishedScoreRuleCheck"/>. What stays in the search is its
    /// own bookkeeping: the promises it makes for notes not yet written (its
    /// obligations) and the memo of tensions already computed.
    /// </summary>
    public static class DissonanceRefusalRules
    {
        /// <summary>The refusal names, as the search counts and reports them.</summary>
        public const string PairCategorical = "pair-categorical";
        public const string TensionOutlier = "tension-outlier";
        public const string SonorityUnresolvable = "sonority-unresolvable";
        public const string SonorityUnprepared = "sonority-unprepared";
        public const string SonorityUnresolved = "sonority-fixed-unresolved";
        public const string SonorityBoundary = "sonority-boundary";
        public const string ObligationRestricted = "obligation-restricted";

        /// <summary>A treatment-grammar charge at or above this is a violation
        /// (refused), below it a price.</summary>
        public const double ViolationClassThreshold = 0.999;

        /// <summary>The ceiling a vertical held through another voice's attack
        /// gets (the transitional allowance, 2026-08-04): 1.5 times the
        /// attack ceiling.</summary>
        public const double TransitionalLimitScale = 1.5;

        /// <summary>Ruling C29.2, one pair of the gate: a pair containing the
        /// lowest tone, or the candidate struck against a sustained tone, is
        /// judged in full; an upper pair attacking together has only the exit
        /// its previous dissonance owes judged (its strike is the consonance
        /// ceiling's business). True = some charge reaches the violation
        /// class.</summary>
        public static bool PairRefuses(GrammarParser parser, in CandidateContext pair,
            bool pairHoldsTheLowestTone, bool partnerAttacksHere, IReadOnlySet<string>? refused = null)
        {
            var scope = pairHoldsTheLowestTone || !partnerAttacksHere
                ? TreatmentAnalysisScope.Full
                : TreatmentAnalysisScope.ExitTreatment;
            // Into a reused list without the detail text (2026-11-04): this gate
            // runs once per candidate pitch per partner and reads the penalty alone.
            var charges = parser.AnalyzeCharges(in pair,
                _chargeScratch ??= new System.Collections.Generic.List<TreatmentCharge>(8), details: false, scope);
            foreach (var charge in charges)
            {
                if (charge.BasePenalty >= ViolationClassThreshold)
                    return true;
                // C115: a device the style refuses outright (RuleWeights.Refused)
                // refuses at any base — the licence is not for sale there.
                if (refused is not null && refused.Contains(charge.RuleId))
                    return true;
            }
            return false;
        }

        [System.ThreadStatic] private static System.Collections.Generic.List<TreatmentCharge>? _chargeScratch;

        /// <summary>Ruling D109: the metric class of an attack from the voice's
        /// attacks inside its semibreve — how many (<paramref name="attacksInSemibreve"/>),
        /// which one this is (<paramref name="attackIndex"/>, from 0), and
        /// whether its slot is strong (a single attack off the semibreve's start
        /// is the suspension attack, a weak minim).</summary>
        public static NoteMetricClass MetricClassOf(int attacksInSemibreve, int attackIndex, bool isStrong)
        {
            int n = attacksInSemibreve, i = attackIndex;
            if (n <= 0 || i < 0) return NoteMetricClass.Ungridded;
            if (i == 0)
                return n == 1 && !isStrong ? NoteMetricClass.WeakMinim : NoteMetricClass.StrongMinim;
            if ((n == 2 && i == 1) || (n == 4 && i == 2)) return NoteMetricClass.WeakMinim;
            return NoteMetricClass.OffTheMinimGrid;
        }

        /// <summary>Ruling D109: the style's scale on the consonance ceiling for
        /// one metric class; no profile, or a scale of 1.0, is the flat ceiling.</summary>
        public static double MetricCeilingScale(SonorityProfile? profile, NoteMetricClass metric)
            => profile is not SonorityProfile p ? 1.0 : metric switch
            {
                NoteMetricClass.OffTheMinimGrid => p.OffGridCeilingScale,
                NoteMetricClass.StrongMinim => p.StrongMinimCeilingScale,
                NoteMetricClass.WeakMinim => p.WeakMinimCeilingScale,
                _ => 1.0,
            };

        /// <summary>The consonance ceiling a vertical must stay under
        /// (C9-25 / D50.1, gated by metric class under D109).</summary>
        public static double StableLimit(SonorityPolicy policy, double limitScale, double metricScale)
            => policy.Limit * limitScale * metricScale;

        /// <summary>Ruling C69: a vertical whose tension exceeds the
        /// class-scaled ceiling by the style's outlier factor is refused
        /// outright (no preparation or resolution can admit it). The
        /// transitional allowance does not enter (C69 first amendment).</summary>
        public static bool IsOutlier(SonorityPolicy policy, SonorityProfile? profile, double tension, double metricScale)
            => profile is SonorityProfile p && tension > policy.Limit * metricScale * p.OutlierTensionScale;

        /// <summary>The tone whose removal drops the vertical's tension the
        /// most (its index in <paramref name="pitches"/>, and the drop); the
        /// first such tone on ties.</summary>
        public static (int Culprit, double MaxDrop) Culprit(SonorityPolicy policy, ReadOnlySpan<int> pitches, double tension)
        {
            int culprit = -1; double maxDrop = double.NegativeInfinity;
            for (int k = 0; k < pitches.Length; k++)
            {
                double drop = tension - policy.TensionWithout(pitches, k);
                if (drop > maxDrop) { maxDrop = drop; culprit = k; }
            }
            return (culprit, maxDrop);
        }

        /// <summary>Over the ceiling even without its worst tone: no single
        /// suspended tone can account for the vertical.</summary>
        public static bool IsUnresolvable(double tension, double maxDrop, double stableLimit)
            => tension - maxDrop > stableLimit;

        /// <summary>Ruling C60: a suspended tone is PREPARED — it does not
        /// attack here (held through), or it re-strikes the pitch its own
        /// previous note carried, that note abutting it.</summary>
        public static bool IsPrepared(bool attacksHere, int? previousPitch, bool previousAbuts, int pitch)
            => !attacksHere || (previousAbuts && previousPitch == pitch);

        /// <summary>The suspended tone resolves down by step — its next note a
        /// semitone or a whole tone below it.</summary>
        public static bool ResolvesDownByStep(int struck, int? next)
            => next is int n && (n == struck - 1 || n == struck - 2);

        /// <summary>A voice that owes the resolution of a tone it suspended
        /// (<paramref name="owedFromStruck"/>; null = owes nothing) may sound
        /// only the step or whole step below it.</summary>
        public static bool ObligationAllows(int? owedFromStruck, int pitch)
            => owedFromStruck is not int s || pitch == s - 1 || pitch == s - 2;

        /// <summary>Ruling C101: a strike against a HELD tone judged from the
        /// held voice's side — the held tone's suspension, the dissonance its
        /// own and not the striking voice's. Licensed when the held tone was
        /// consonant against the striking voice when it was struck
        /// (<paramref name="heldPrepared"/>), the clash is in the suspension
        /// vocabulary (7-6, 4-3, 9-8 with the held tone above, 2-3 with it
        /// below), and the held tone resolves down by step to a consonance
        /// against the strike: its written next note where
        /// <paramref name="resolutionWritten"/>, else one of the two steps below
        /// it, to which the caller binds the held voice. The caller tests the
        /// metric place: the strike falls on a semibreve onset.</summary>
        public static bool HeldToneSuspensionLicensed(GrammarParser parser,
            int heldPitch, int strikePitch, bool heldPrepared, int? resolutionPitch, bool resolutionWritten)
        {
            if (!heldPrepared) return false;
            if (parser.ClassifyVertical(Math.Abs(heldPitch - strikePitch)) != ConsonanceClass.Dissonance) return false;
            if (GrammarParser.HeldSuspensionSubtype(heldPitch, strikePitch) is null) return false;
            if (resolutionWritten)
                return resolutionPitch is int r && ResolvesDownByStep(heldPitch, r)
                    && parser.ClassifyVertical(Math.Abs(r - strikePitch)) != ConsonanceClass.Dissonance;
            for (int step = 1; step <= 2; step++)
                if (parser.ClassifyVertical(Math.Abs(heldPitch - step - strikePitch)) != ConsonanceClass.Dissonance)
                    return true;
            return false;
        }

        /// <summary>Ruling C101: where the tone the attribution names was
        /// struck fresh (unprepared), the first HELD tone among
        /// <paramref name="held"/> whose removal alone brings the vertical to
        /// the ceiling — the held voice's suspension, carrying the dissonance
        /// instead — or −1.</summary>
        public static int HeldToneUnderCeiling(SonorityPolicy policy, ReadOnlySpan<int> pitches, ReadOnlySpan<bool> held,
            double stableLimit, int except)
        {
            for (int k = 0; k < pitches.Length; k++)
            {
                if (k == except || !held[k]) continue;
                if (policy.TensionWithout(pitches, k) <= stableLimit) return k;
            }
            return -1;
        }
    }
}
