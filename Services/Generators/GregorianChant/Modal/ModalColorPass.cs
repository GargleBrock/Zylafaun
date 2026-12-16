using System;
using System.Collections.Immutable;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Services.Generators.GregorianChant.Corpus.FlatInference;

namespace Zylafaun.Services.Generators.GregorianChant.Modal;

/// <summary>
/// The knobs of the unified modal-color pass (D236). Every number and ordering
/// here is a [DESIGNER] knob.
/// </summary>
public sealed record ModalColorOptions
{
    /// <summary>The frozen factory defaults.</summary>
    public static ModalColorOptions Default { get; } = new();

    /// <summary>
    /// The process-ambient options consulted when a caller passes none —
    /// the same pattern as <c>WalkerParameters.Current</c>. Starts at
    /// <see cref="Default"/>; settable so the knobs are live-tunable.
    /// </summary>
    public static ModalColorOptions Current { get; set; } = Default;

    /// <summary>
    /// [DESIGNER] D236(2): when a flattening rule (Strong class) and a raising
    /// figure fire on the SAME B, which wins. Default true — the flat wins:
    /// the medieval ordering held tritone avoidance to be necessity and
    /// cadential raising to be ornament, and ranked necessity first.
    /// </summary>
    public bool FlattenOutranksRaise { get; init; } = true;

    /// <summary>
    /// [DESIGNER] D236(4): score weight added for a note whose corpus carrier
    /// stored a flat (transcriber-marked or D233-inferred, equal standing per
    /// D235(3)). The stored testimony is Strong-tier: its presence alone lifts
    /// the note's class to Strong, so the weight matters only for the reported
    /// score. Default 3.0 — level with the strongest figure weight.
    /// </summary>
    public double StoredColorWeight { get; init; } = 3.0;

    /// <summary>
    /// [DESIGNER] Master switch for the flattening side (the D233 singers'
    /// rules + stored corpus color). Default true. The raising side is switched
    /// by <see cref="AccidentalInflectionPolicy"/> as before. Note: false does
    /// NOT restore the retired AccidentalInflectionPass — the raising figures
    /// now run in every mode (the old pass skipped Tritus 5/6), and D236(3)
    /// flipped the Tetrardus baked color underneath.
    /// </summary>
    public bool FlattenRulesEnabled { get; init; } = true;

    /// <summary>
    /// [DESIGNER] D236 first amendment (his rule 2026-11-23: "If there's an E natural nearby,
    /// you wouldn't want to have a flat, but if there's an F nearby, you would"): after a unit's
    /// words are generated, every B is decided again with <see cref="NearbyNotes"/> notes on each
    /// side in view, across word boundaries — the E a tritone from B-flat near: natural; the F a
    /// tritone from B natural near: flat; both: the nearer; neither: as this pass decided it —
    /// and B's on one pitch that follow one another are decided together, so a B-flat never
    /// stands beside a B natural (<see cref="ContextualBColour"/>). Default true; false = the
    /// colours of this pass alone, word by word, as before the amendment.
    /// </summary>
    public bool DecideBByNearbyEOrF { get; init; } = true;

    /// <summary>
    /// [DESIGNER] D236 first amendment: how many notes on each side of a B are "nearby" — two,
    /// where the corpus's antiphons show the E and the F deciding (at four the difference
    /// mostly blurs away).
    /// </summary>
    public int NearbyNotes { get; init; } = 2;

    /// <summary>
    /// [DESIGNER] D236 second amendment (his "1, build it" 2026-11-24), modes 1 and 2 only: a B
    /// below the final is natural — the antiphons never mark it flat (0 of 86), and the gamut has
    /// no B-flat in the low octave. The one exception: when the F a tritone from it is nearer
    /// than any E within <see cref="NearbyNotes"/>, it stays flat, because a natural there
    /// would sing a tritone against that F, which the hard tritone rules forbid. Default true;
    /// false = the first amendment's colours for these B's.
    /// </summary>
    public bool LowBNatural { get; init; } = true;

    /// <summary>
    /// [DESIGNER] D236 second amendment, modes 1 and 2 only: a B above the final with neither
    /// the E nor the F a tritone from it within <see cref="NearbyNotes"/>. The E or F that stands
    /// further out, up to <see cref="LineNotes"/> notes away, decides first (the nearer one: F
    /// flat, E natural). When there is neither, or both are equally near, the shape of the line
    /// decides: if any note within <see cref="LineNotes"/> on either side is higher than the B,
    /// the B is natural; if the B is the highest note there, it is flat. Default true; false = the
    /// mode's own B-flat (the first amendment's colours).
    /// </summary>
    public bool BWithNeitherNearByLine { get; init; } = true;

    /// <summary>
    /// [DESIGNER] D236 second amendment: how many notes on each side
    /// <see cref="BWithNeitherNearByLine"/> reads, for the further E or F and for the shape of
    /// the line. Three, the window the trial measured.
    /// </summary>
    public int LineNotes { get; init; } = 3;

    /// <summary>
    /// [DESIGNER] D236 second amendment, modes 1 and 2 only: B's on one pitch with at most one
    /// note between them (B A B, B c B) are decided together, from what stands around all of
    /// them, so a B-flat and a B natural are never sung one note apart. Default true; false =
    /// only B's that follow one another directly are decided together.
    /// </summary>
    public bool BsOneNoteApartAgree { get; init; } = true;

    /// <summary>
    /// [DESIGNER] D236 third amendment (his "1, build it" 2026-11-25), modes 1 and 2: the mode's
    /// scale itself gives a B below the final as B natural (<see cref="ModalContract.DegreeToSemitone"/>);
    /// the B above it stays the scale's B-flat. Every rule that reads the scale then hears the low
    /// B as natural: the word makers' tritone rules keep an F from it (B natural to F is the
    /// tritone, where B-flat to F was a fifth), and both colour passes read the baked colour at each
    /// B's own register. Measured (mode 2, low B's; antiphons / before / after): an F within two
    /// notes 8.6 / 12.0-14.1 / 8.5-9.0%; sung flat 0 / 13.3-16.5 / 5.4-8.0%. Read from
    /// <see cref="Current"/> at every scale reading. Default true; false = one B-flat in the whole
    /// scale, as before the amendment.
    /// </summary>
    public bool LowBNaturalInScale { get; init; } = true;

    /// <summary>
    /// [DESIGNER] D236 fourth amendment (his "1, build it" 2026-12-11, after his audit of "A1":
    /// D C A B-flat A G B-natural A in mode 7), modes 3, 4, 7 and 8, whose own B is natural: a
    /// figure of the D233 rules — the tritone leap, the outlined tritone, the lone B above A — makes
    /// a B flat only when the F a tritone from B natural (a fourth below or a fifth above) stands
    /// within <see cref="NearbyNotes"/> notes of it. The antiphons of these modes almost never mark
    /// a B flat for an F three or four notes away (0.5-7%), or for a lone B above A with no F near
    /// (mode 7: 3 of 1,031). Read by the word pass and so by the word makers' tritone gate (D239),
    /// which then hears such a B natural. Default true; false = every figure counts, as before.
    /// </summary>
    public bool FlatFiguresNeedTheFNear { get; init; } = true;

    /// <summary>
    /// [DESIGNER] D236 fourth amendment, every mode: B's on one pitch with one or two notes between
    /// them (B A B, B A G B) are decided together, from what stands around all of them, so a B-flat
    /// and a B natural are never sung within three notes of each other; with neither the E nor the
    /// F near, the group takes its first B's colour. Default true; false = B's that follow one
    /// another directly are decided together in every mode, and in modes 1 and 2 those one note
    /// apart too (<see cref="BsOneNoteApartAgree"/>).
    /// </summary>
    public bool BsTwoNotesApartAgree { get; init; } = true;

    /// <summary>
    /// [DESIGNER] D575 (his "1, build it" 2026-12-12), modes 1, 5 and 6, antiphons only: a share
    /// of the antiphons (<see cref="AntiphonsWithoutBFlatShareByMode"/>) sing no B-flat of their
    /// own — in such an antiphon a B with neither the E nor the F a tritone away within
    /// <see cref="NearbyNotes"/> notes is natural; a B with that F nearer stays flat, a B with
    /// that E nearer natural, as in every antiphon. Which antiphons is read off the antiphon's
    /// own notes, so the same notes always give the same answer. Measured in the eight
    /// manuscripts that mark a flat in half or more of their antiphons of these modes and have
    /// their staff-line ends transcribed: antiphons holding a B with no flat at all are 37.7%
    /// (mode 1), 30.2% (mode 5) and 13.9% (mode 6), where the program generated 10-23%, 2% and
    /// 2%. False here: the generator sets it from the suite's switch "Some antiphons without
    /// B-flat" (the Experimental tab, on at start).
    /// </summary>
    public bool SomeAntiphonsWithoutBFlat { get; init; }

    /// <summary>
    /// [DESIGNER] D575: the share of a mode's antiphons that sing no B-flat of their own, by
    /// mode number (index 0 unused): mode 1 a quarter, mode 5 three in ten, mode 6 about one in
    /// seven; the other modes none. The trial's values: B's that are flat, the antiphons (flat
    /// sign read to its staff line's end / to the antiphon's end) against the Walker / the
    /// Profile, before and with these shares: mode 5 61-76% against 89 / 87 and 71 / 69; mode 6
    /// 77-89 against 97 / 97 and 91 / 93; mode 1 46-58 against 76 / 69 and 69 / 58.
    /// </summary>
    public ImmutableArray<double> AntiphonsWithoutBFlatShareByMode { get; init; } =
        [0.0, 0.25, 0.0, 0.0, 0.0, 0.30, 0.14, 0.0, 0.0];

    /// <summary>The rule knobs shared with the corpus-side inference (ISS-189/D233).</summary>
    public FlatInferenceOptions Inference { get; init; } = FlatInferenceOptions.Default;

    /// <summary>
    /// [DESIGNER] D239: the gesture gate measures a framed tritone on the notes
    /// as they will SOUND — it consults this pass before judging the figure —
    /// so an authentic corpus figure outlining F–B whose B the rules sing flat
    /// is accepted rather than re-walked. Default true (his "option 2",
    /// 2026-08-25). False restores the pre-D239 gate, which reads the plain
    /// scale.
    /// </summary>
    public bool GateHearsColor { get; init; } = true;
}

/// <summary>
/// The unified modal-color pass (D236, replacing the AccidentalInflectionPass):
/// ONE decision per B note of a realized word, in either direction, relative to
/// the mode's baked scale color.
///
/// <para>Per B note it weighs: (a) the D233 flattening rules — tritone leap,
/// outlined tritone, una nota super la, soft-hexachord context, mode tendency —
/// run by the SAME core the corpus-side inference uses
/// (<see cref="FlatInferenceEngine.InferFromPitchIndices"/>); (b) stored corpus
/// color riding a copied fragment (D236(4), Strong-tier evidence); (c) the
/// raising figures the retired pass held — upper-neighbor C–B–C, and cadential
/// A–B–C into a structural cadence — gated by
/// <see cref="AccidentalInflectionPolicy"/>. A flat decision on a baked-natural
/// mode yields −1; a natural decision on a baked-flat mode yields +1; a B no
/// rule reaches keeps the mode's baked color (adjustment 0) — Undecidable is
/// NOT B-natural, it is the mode's own default. When flattening and raising
/// both fire, <see cref="ModalColorOptions.FlattenOutranksRaise"/> decides
/// (D236(2), default: the flat wins).</para>
///
/// <para>The pass operates on scale degrees relative to the finalis, never
/// mutates the degree storage, and returns an array for
/// <see cref="Models.ChantSchematic.SemitoneAdjustments"/>, applied at the
/// degree→semitone boundary. Runs for every church mode (1–9): modes with B♭
/// baked (Protus 1/2, Tritus 5/6) can only be raised; modes with B-natural
/// baked (Deuterus 3/4, Tetrardus 7/8 since D236(3), Aeolian 9) can only be
/// flattened. The baked colour is read at each B's own register: in Protus the
/// B below the final is baked natural (D236 third amendment), so it can only be
/// flattened.</para>
/// </summary>
public static class ModalColorPass
{
    /// <summary>
    /// Default policy per mode: <see cref="AccidentalInflectionPolicy.Contextual"/>
    /// for every valid church mode (1–9), <see cref="AccidentalInflectionPolicy.None"/>
    /// otherwise. D236 widened this from the retired pass's {1,2,7,8}: the
    /// flattening side matters most in exactly the baked-natural modes the old
    /// raising-only pass skipped.
    /// </summary>
    public static AccidentalInflectionPolicy DefaultPolicyForMode(int mode) => mode switch
    {
        >= 1 and <= 9 => AccidentalInflectionPolicy.Contextual,
        _ => AccidentalInflectionPolicy.None,
    };

    /// <summary>
    /// Computes per-note semitone adjustments for the given degree sequence.
    /// Returns an empty array when no adjustment applies (no work needed).
    /// </summary>
    /// <param name="degrees">Scale degrees relative to the modal finalis.</param>
    /// <param name="noteFlags">
    /// Per-note flags. May be empty; the cadential raising rule is then
    /// unavailable. When non-empty, must be the same length as
    /// <paramref name="degrees"/>.
    /// </param>
    /// <param name="contract">The modal contract whose scale is being rendered.</param>
    /// <param name="policy">
    /// Which raising rules apply. <see cref="AccidentalInflectionPolicy.None"/>
    /// disables the WHOLE pass (the plain-scale escape hatch, both directions).
    /// </param>
    /// <param name="storedColor">
    /// D235(1) stored corpus color, length-aligned with <paramref name="degrees"/>.
    /// Default/empty for non-corpus material. A length mismatch drops the
    /// evidence (absent evidence, never misaligned evidence).
    /// </param>
    /// <param name="options">Knobs; <see cref="ModalColorOptions.Default"/> when null.</param>
    public static ImmutableArray<int> ComputeSemitoneAdjustments(
        ImmutableArray<int> degrees,
        ImmutableArray<ChantNoteFlags> noteFlags,
        ModalContract contract,
        AccidentalInflectionPolicy policy,
        ImmutableArray<StoredFlatClass> storedColor = default,
        ModalColorOptions? options = null)
    {
        if (policy == AccidentalInflectionPolicy.None) return [];
        if (degrees.IsDefaultOrEmpty) return [];
        if (contract is null) throw new ArgumentNullException(nameof(contract));
        options ??= ModalColorOptions.Current;

        // ── Mode geometry ────────────────────────────────────────────────
        int finalIndex = VolpianoFinalIndex(contract.Mode);
        int finalLetter = Letter(finalIndex);
        int bStep = Mod7(LetterB - finalLetter);        // B's position in degree space
        int aStep = Mod7(bStep - 1);
        int cStep = Mod7(bStep + 1);

        // The mode's baked color at the B step is read off its own scale at each B's own
        // register (D236 third amendment: in modes 1 and 2 the B below the final is natural).
        int naturalSemis = Mod12(NaturalPitchClass[LetterB] - NaturalPitchClass[finalLetter]);

        int n = degrees.Length;
        bool flagsAvailable = !noteFlags.IsDefaultOrEmpty && noteFlags.Length == n;
        bool allowUpperNeighbor = policy == AccidentalInflectionPolicy.Contextual;
        bool colorAvailable = !storedColor.IsDefaultOrEmpty && storedColor.Length == n;

        // ── Flattening side: the shared D233 rule core over the line ─────
        // Indexed sparse lookup: flatWants[i] = true where the class counts.
        bool[]? flatWants = null;
        if (options.FlattenRulesEnabled)
        {
            var pitch = new int[n];
            for (int i = 0; i < n; i++) pitch[i] = degrees[i] + finalIndex;

            double modePrior = contract.Mode is >= 1 and <= 8
                ? options.Inference.ModePriorByMode[contract.Mode]
                : 0.0;

            // D236 fourth amendment: in the modes whose own B is natural a figure needs the F near.
            bool figuresNeedF = options.FlatFiguresNeedTheFNear && contract.Mode is 3 or 4 or 7 or 8;
            int reach = Math.Max(1, options.NearbyNotes);

            foreach (var b in FlatInferenceEngine.InferFromPitchIndices(
                pitch, modePrior, options.Inference))
            {
                var cls = b.Class;
                if (figuresNeedF && cls == FlatInferenceClass.Strong
                    && !HasTheFNear(pitch, b.NoteIndex, reach))
                    cls = FlatInferenceClass.Contextual;
                if (colorAvailable && storedColor[b.NoteIndex].TestifiesFlat())
                    cls = FlatInferenceClass.Strong; // D236(4): Strong-tier testimony
                if (!cls.CountsAsInferredFlat()) continue;
                flatWants ??= new bool[n];
                flatWants[b.NoteIndex] = true;
            }
        }

        // ── One decision per B ───────────────────────────────────────────
        int[]? adjustments = null;
        for (int i = 0; i < n; i++)
        {
            if (Mod7(degrees[i]) != bStep) continue;

            int bakedSemis = Mod12(contract.DegreeToSemitone(degrees[i]) - contract.DegreeToSemitone(0));
            bool bakedFlat = bakedSemis == naturalSemis - 1;
            bool bakedNatural = bakedSemis == naturalSemis;
            if (!bakedFlat && !bakedNatural) continue; // defensive: unrecognizable B step

            bool wantsFlat = flatWants is not null && flatWants[i];

            // Raising figures (the retired pass's rules, letter-based).
            bool wantsNatural = false;
            if (allowUpperNeighbor
                && i > 0 && i < n - 1
                && Mod7(degrees[i - 1]) == cStep
                && Mod7(degrees[i + 1]) == cStep)
            {
                wantsNatural = true;
            }
            if (!wantsNatural
                && flagsAvailable
                && i > 0 && i < n - 1
                && Mod7(degrees[i - 1]) == aStep
                && Mod7(degrees[i + 1]) == cStep
                && IsStructuralCadence(noteFlags[i + 1]))
            {
                wantsNatural = true;
            }

            // Resolve: collision → the precedence knob; else whichever spoke;
            // neither → the mode's baked color stands.
            int adjustment;
            if (wantsFlat && wantsNatural)
                adjustment = options.FlattenOutranksRaise
                    ? (bakedFlat ? 0 : -1)
                    : (bakedNatural ? 0 : 1);
            else if (wantsFlat)
                adjustment = bakedFlat ? 0 : -1;
            else if (wantsNatural)
                adjustment = bakedNatural ? 0 : 1;
            else
                adjustment = 0;

            if (adjustment != 0)
            {
                adjustments ??= new int[n];
                adjustments[i] = adjustment;
            }
        }

        return adjustments is null ? [] : ImmutableArray.Create(adjustments);
    }

    /// <summary>
    /// D236 fourth amendment: whether the F a tritone from the B natural at
    /// <paramref name="i"/> (a fourth below or a fifth above it, by letter) stands within
    /// <paramref name="reach"/> notes of it in the word.
    /// </summary>
    private static bool HasTheFNear(int[] pitch, int i, int reach)
    {
        for (int k = Math.Max(0, i - reach); k <= Math.Min(pitch.Length - 1, i + reach); k++)
        {
            if (k == i) continue;
            int dd = pitch[k] - pitch[i];
            if (dd == -3 || dd == 4) return true;
        }
        return false;
    }

    // ── D239: the gate's sounding-surface reading ────────────────────────

    /// <summary>
    /// The per-note adjustments an authored-material gate uses to judge a
    /// candidate word on the notes as they will SOUND (D239, his "option 2") —
    /// the same computation realization will make, minus the cadence flags
    /// that do not exist yet (under the default flatten-outranks-raise
    /// precedence the flat decisions agree exactly). Default/empty — the
    /// plain-scale reading — when <see cref="ModalColorOptions.GateHearsColor"/>
    /// is off or the mode is invalid.
    /// </summary>
    public static ImmutableArray<int> GateSoundingAdjustments(
        int mode,
        ImmutableArray<int> degrees,
        ImmutableArray<StoredFlatClass> storedColor = default)
    {
        if (!ModalColorOptions.Current.GateHearsColor) return default;
        if (!ModalContract.IsValidMode(mode)) return default;
        return ComputeSemitoneAdjustments(
            degrees, ImmutableArray<ChantNoteFlags>.Empty, ModalContract.Get(mode),
            DefaultPolicyForMode(mode), storedColor);
    }

    /// <summary>
    /// D239 cure policy, in one place: whether a never-acceptable hard-rule
    /// failure on authored material is CURED by the sounding-surface reading —
    /// the figure the plain scale condemned does not sound. Only the
    /// tritone-class judgments can be cured (a direct-step tritone whose
    /// colored pair no longer spans six semitones; a framed tritone absent
    /// from the colored line). Every other rule, and every failure when the
    /// adjustments are absent or misaligned, stands. One-directional by
    /// design: the cure removes failures, it never adds one — a tritone the
    /// color CREATES (a colored B♭ against an E in a baked-natural mode) is
    /// not detected here; that narrow window is a stated D239 limitation.
    /// </summary>
    internal static bool CuresNeverAcceptableFailure(
        Stochastic.StochasticWordGenerator.HardRuleFailure rule,
        int noteIndex,
        ImmutableArray<int> degrees,
        ModalContract contract,
        ImmutableArray<int> gateAdjustments)
    {
        if (gateAdjustments.IsDefaultOrEmpty
            || degrees.IsDefaultOrEmpty
            || gateAdjustments.Length != degrees.Length
            || contract is null)
            return false;

        int Sounding(int i) => contract.DegreeToSemitone(degrees[i]) + gateAdjustments[i];

        return rule switch
        {
            Stochastic.StochasticWordGenerator.HardRuleFailure.Tritone
                when noteIndex >= 1 && noteIndex < degrees.Length =>
                Math.Abs(Sounding(noteIndex - 1) - Sounding(noteIndex)) != 6,
            Stochastic.StochasticWordGenerator.HardRuleFailure.FramedTritone =>
                !Grammar.MelodicGrammarAnalyzer.ContainsFramedTritone(
                    degrees, contract, gateAdjustments),
            _ => false,
        };
    }

    // ── Letter arithmetic (shared convention with FlatInferenceEngine) ───

    /// <summary>Volpiano pitch index of the modal final: A=0 B=1 C=2 D=3 E=4 F=5 G=6.</summary>
    private static int VolpianoFinalIndex(int mode) => mode switch
    {
        1 or 2 => 3, // D
        3 or 4 => 4, // E
        5 or 6 => 5, // F
        7 or 8 => 6, // G
        9 => 0,      // A (Aeolian)
        _ => 3       // unknown: D, matching the corpus parser's default
    };

    private const int LetterB = 1;

    /// <summary>Semitone pitch class of each natural letter, A=0 … G=6 order.</summary>
    private static readonly int[] NaturalPitchClass = [9, 11, 0, 2, 4, 5, 7];

    private static int Letter(int pitchIndex) => Mod7(pitchIndex);

    private static bool IsStructuralCadence(ChantNoteFlags flags) =>
        (flags & (ChantNoteFlags.CadenceFinal | ChantNoteFlags.CadenceConfinal)) != 0;

    private static int Mod7(int v)
    {
        int r = v % 7;
        return r < 0 ? r + 7 : r;
    }

    private static int Mod12(int v)
    {
        int r = v % 12;
        return r < 0 ? r + 12 : r;
    }
}
