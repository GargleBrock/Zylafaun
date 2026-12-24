using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch
{
    // ─────────────────────────────────────────────────────────────────────────
    // The style shape chooser (RULINGS C10-10/11): the OTHER of the two florid
    // choosers. Where FuxFloridShapeChooser applies named pedagogical rules,
    // this one draws each given note's shape from a WEIGHT TABLE carried by the
    // style — the same kind of data as the rule-weight bags the styles already
    // hold, not code.
    //
    // Ruling C10-10: this tier's job is to approximate the school's or
    // composer's style, not to run a species exercise. The weights are what
    // make one style's surface differ from another's.
    //
    // PROVENANCE: the Late Renaissance polyphony and Roman school tables are
    // [DESIGNER-FROM-CORPUS] (ruling C25, 2026-08-06) — fitted to the measured
    // Palestrina corpus note-duration mix (PALESTRINA_CORPUS_HEURISTICS.md §5:
    // semibreve:minim:crotchet ≈ 25:38:19 per notes, minim syncopes ~7 per 100
    // notes), with the honest caveats that the corpus voices are all free (not
    // composed against a semibreve cantus) and the shape vocabulary has no
    // dotted-figure or quaver-pair shape. His ear rules at audition. The
    // Stile antico table and the balanced fallback remain [DESIGNER] drafts.
    // Every other style falls back to the balanced default until its own
    // research is done.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>One style's weights over the florid shapes. A weight of 0
    /// excludes a shape entirely; the values are relative, not percentages.</summary>
    public sealed record StyleFloridWeights(
        int SingleNote, int TwoNotes, int FourNotes, int SuspensionAttack)
    {
        /// <summary>The balanced fallback for a style with no researched table.</summary>
        public static readonly StyleFloridWeights Balanced =
            new(SingleNote: 20, TwoNotes: 35, FourNotes: 25, SuspensionAttack: 20);

        public int WeightOf(GivenNoteRhythm shape) => shape switch
        {
            GivenNoteRhythm.SingleNote => SingleNote,
            GivenNoteRhythm.TwoNotes => TwoNotes,
            GivenNoteRhythm.FourNotes => FourNotes,
            GivenNoteRhythm.SuspensionAttack => SuspensionAttack,
            // Ruling C33 (2026-08-09), ISS-139 option 2, [DESIGNER] TEMPORARY:
            // no corpus-measured weight exists yet for the sung preparation, so
            // it draws exactly as often as the rest-entered figure it stands in
            // for, until the corpus is measured (ISS-139 option 1) and this
            // mirror is replaced with a fitted value.
            GivenNoteRhythm.TwoNotesTied => SuspensionAttack,
            _ => 0,
        };
    }

    /// <summary>The weights over the C48 close-arrival devices — what each
    /// voice draws at a phrase-final given note. Parameterized on his
    /// 2026-08-13 instruction ("that might be useful as a knob"); the
    /// defaults are the [DESIGNER-FROM-CORPUS] fit recorded in C48. No UI
    /// sets these yet — callers pass a record or take the default.</summary>
    public sealed record CloseArrivalWeights(
        int SingleNote, int TwoNotes, int RestThenNote)
    {
        /// <summary>The C48 fit: 70 strike-and-hold, 19 still-resolving,
        /// 11 rest-then-late-entry (§2.5's measured 11%).</summary>
        public static readonly CloseArrivalWeights Default = new(
            SingleNote: 70, TwoNotes: 19, RestThenNote: 11);

        public int WeightOf(GivenNoteRhythm shape) => shape switch
        {
            GivenNoteRhythm.SingleNote => SingleNote,
            GivenNoteRhythm.TwoNotes => TwoNotes,
            GivenNoteRhythm.RestThenNote => RestThenNote,
            _ => 0,
        };
    }

    public sealed class StyleFloridShapeChooser : IFloridShapeChooser
    {
        /// <summary>Per-style tables. [DESIGNER] drafts throughout — see the file
        /// header. Keyed by the style label the timeline shows.</summary>
        public static readonly IReadOnlyDictionary<string, StyleFloridWeights> ByStyle =
            new Dictionary<string, StyleFloridWeights>(StringComparer.Ordinal)
            {
                // The measured Palestrina surface (C25): far more undivided
                // semibreves than the first draft guessed (the corpus moves in
                // minims and semibreves — crotchet runs are the seasoning, not
                // the fabric), syncopes at their measured rate. Fitted from the
                // corpus note mix; see the file header for the fit caveats.
                ["Late Renaissance polyphony"] = new(SingleNote: 45, TwoNotes: 30, FourNotes: 10, SuspensionAttack: 15),

                // Roman school reads the same measured surface (C25.4): the
                // preset registry already shares Baseline R between the two
                // labels, and ByStyle membership is what lets a style realize
                // florid at all (RealizationMannerPolicy.StyleAssignedSpecies).
                ["Roman school"] = new(SingleNote: 45, TwoNotes: 30, FourNotes: 10, SuspensionAttack: 15),

                // Lassus (C155 tenth amendment): a copy of Palestrina's row until his
                // own is measured. Without a row the style would not be written florid.
                [StyleSettingsPresets.Lassus] = new(SingleNote: 45, TwoNotes: 30, FourNotes: 10, SuspensionAttack: 15),

                // Gesualdo (ruling C204): a copy of Lassus's row until his own is measured.
                [StyleSettingsPresets.Gesualdo] = new(SingleNote: 45, TwoNotes: 30, FourNotes: 10, SuspensionAttack: 15),

                // The hardened seventeenth-century imitation of that surface:
                // the same devices, more schematic — fewer of the fastest value,
                // more of the plain division.
                ["Stile antico"] = new(SingleNote: 15, TwoNotes: 45, FourNotes: 15, SuspensionAttack: 25),
            };

        private readonly StyleFloridWeights _weights;
        private readonly CloseArrivalWeights _closeWeights;
        // C85 Phase 2a: the run ladder's data and register flag. A null
        // profile disables the ladder entirely — every caller that does not
        // pass one keeps its exact pre-2a output.
        private readonly RunProfile? _runProfile;
        private readonly bool _bottomRegister;

        /// <summary>The chooser for a style label; an unseeded label gets the
        /// balanced fallback rather than a guess at its surface.</summary>
        public StyleFloridShapeChooser(
            string? styleLabel, CloseArrivalWeights? closeWeights = null,
            RunProfile? runProfile = null, bool bottomRegister = false)
        {
            _weights = styleLabel is not null && ByStyle.TryGetValue(styleLabel, out var w)
                ? w : StyleFloridWeights.Balanced;
            _closeWeights = closeWeights ?? CloseArrivalWeights.Default;
            _runProfile = runProfile;
            _bottomRegister = bottomRegister;
        }

        public StyleFloridShapeChooser(
            StyleFloridWeights weights, CloseArrivalWeights? closeWeights = null,
            RunProfile? runProfile = null, bool bottomRegister = false)
        {
            _weights = weights ?? throw new ArgumentNullException(nameof(weights));
            _closeWeights = closeWeights ?? CloseArrivalWeights.Default;
            _runProfile = runProfile;
            _bottomRegister = bottomRegister;
        }

        /// <summary>The weights this chooser is using — the Inspector reports
        /// them, since with no named rules the table IS the explanation.</summary>
        public StyleFloridWeights Weights => _weights;

        /// <summary>The C48 close-arrival device weights in use.</summary>
        public CloseArrivalWeights CloseWeights => _closeWeights;

        /// <summary>The C85 run profile in use, null when the ladder is off —
        /// exposed so a caller rebuilding a chooser variant (the bass pattern
        /// in MultiVoiceComposer) can carry it forward.</summary>
        public RunProfile? RunProfile => _runProfile;

        // ── the run ladder (C85 Phase 2a) ────────────────────────────────────
        // A shape's sung parts, for shapes that divide the slot EQUALLY; 0 for
        // the tie/rest shapes, which break a chain of short notes.
        private static int EqualPartsOf(GivenNoteRhythm s) => s switch
        {
            GivenNoteRhythm.SingleNote => 1,
            GivenNoteRhythm.TwoNotes => 2,
            GivenNoteRhythm.ThreeNotes => 3,
            GivenNoteRhythm.FourNotes => 4,
            _ => 0,
        };

        /// <summary>Whether a shape on a slot of this length yields only SHORT
        /// notes — semiminim class or below, the engine counterpart of C84's
        /// "at most half the walking value" with the corpus's minim walking
        /// value. The class machinery is C53's, shared, so the two readings
        /// cannot drift.</summary>
        private static bool IsQuick(GivenNoteRhythm s, long slotLen)
        {
            int parts = EqualPartsOf(s);
            if (parts == 0 || slotLen <= 0) return false;
            return MelodicValueClasses.ClassOf(slotLen / parts)
                is MelodicValueClass.Fusa or MelodicValueClass.Semiminim;
        }

        /// <summary>The chain of short notes immediately behind this slot, in
        /// notes — the ladder's memory. Stops at the first slot whose length
        /// is unknown or whose shape is not an unbroken quick division.</summary>
        private static int TrailingShortNotes(
            IReadOnlyList<GivenNoteRhythm> previous, IReadOnlyList<long?>? previousLens)
        {
            if (previousLens is null) return 0;
            int k = 0;
            for (int i = previous.Count - 1; i >= 0 && i < previousLens.Count + 1; i--)
            {
                if (i >= previousLens.Count || previousLens[i] is not long len) break;
                if (!IsQuick(previous[i], len)) break;
                k += EqualPartsOf(previous[i]);
            }
            return k;
        }

        /// <summary>P(the run continues past k notes | it reached k), from the
        /// profile's length shares (index 0 = 3 notes … last = 10 or more).
        /// Past the table, the profile's beyond-table knob. Clamped away from
        /// 0 and 1 so the scaling below never excludes a shape outright — the
        /// ladder is soft throughout.</summary>
        private double ContinueShareAt(int k)
        {
            var sh = _runProfile!.LengthShares;
            double p;
            if (sh is null || sh.Count == 0 || k >= 10) p = _runProfile.ContinuationBeyondTableShare;
            else
            {
                double tail = 0, total = 0;
                for (int n = 3; n <= 10; n++)
                {
                    double s = sh[Math.Min(n - 3, sh.Count - 1)];
                    if (n >= k) { total += s; if (n > k) tail += s; }
                }
                p = total > 0 ? tail / total : _runProfile.ContinuationBeyondTableShare;
            }
            return Math.Clamp(p, 0.02, 0.95);
        }

        /// <summary>The ladder's weight adjustment over the main palette, applied
        /// in place to <paramref name="weights"/>, one per shape of
        /// <paramref name="palette"/>. With a run in being (three or more trailing
        /// short notes), quick shapes are rescaled so their draw share approximates
        /// the length table's continue-odds at this length; otherwise INITIATION of
        /// quick motion is scaled by the phrase-position placement shares and the
        /// bottom register's measured restraint. Every adjustment multiplies — none
        /// excludes — and a positive weight never falls below 1, so the ladder is
        /// soft in both directions. (2026-11-05: the ladder used to wrap the weight
        /// function in a new delegate on every call; the weights are now worked out
        /// once per call into stack space and scaled there — the same numbers,
        /// nothing allocated.)</summary>
        private void ApplyRunLadder(
            ReadOnlySpan<GivenNoteRhythm> palette, Span<int> weights,
            IReadOnlyList<GivenNoteRhythm> previous,
            IReadOnlyList<long?>? previousLens, double? phrasePosition, long? slotLen,
            int? handoffGapSlots, double? runIntentScale)
        {
            if (_runProfile is null || slotLen is not long len) return;
            bool anyQuick = false, anyOther = false;
            for (int i = 0; i < palette.Length; i++)
                if (weights[i] > 0) { if (IsQuick(palette[i], len)) anyQuick = true; else anyOther = true; }
            if (!anyQuick || !anyOther) return;

            int k = TrailingShortNotes(previous, previousLens);
            double quickScale;
            if (k >= 3)
            {
                double pc = ContinueShareAt(k);
                double quickSum = 0, otherSum = 0;
                for (int i = 0; i < palette.Length; i++)
                {
                    int w = weights[i];
                    if (IsQuick(palette[i], len)) quickSum += w; else otherSum += w;
                }
                quickScale = pc / (1 - pc) * otherSum / Math.Max(1, quickSum);
            }
            else
            {
                quickScale = 1.0;
                if (phrasePosition is double pos)
                    quickScale *= 3.0 * (pos < 1.0 / 3 ? _runProfile.OpeningThirdShare
                                       : pos < 2.0 / 3 ? _runProfile.MiddleThirdShare
                                       : _runProfile.ClosingThirdShare);
                if (_bottomRegister) quickScale *= _runProfile.BottomVoiceRunRateScale;
                // C85 Phase 4a: the handoff (C84.2). A decided run end in
                // ANOTHER voice within two of its short-note slots scales
                // initiation up, so quick motion tends to be taken up where
                // quick motion just stopped. The three gap classes divide
                // the profile's fitted seam mix (seamless against the two
                // delay slots); the peak multiplier is the hand-set
                // HandoffInitiationScale, 1 = off. MOMENTUM ONLY: nothing
                // here reads or constrains the seam's pitch interval —
                // whether the line crosses is a finding, not a rule (C84).
                if (handoffGapSlots is int gapClass and >= 0 and <= 2)
                {
                    double wSeamless = _runProfile.SeamlessSeamShare;
                    double wOneSlot = (1 - wSeamless) * _runProfile.OneSlotDelayShare;
                    double wTwoSlot = (1 - wSeamless) * _runProfile.TwoSlotDelayShare;
                    double wMax = Math.Max(wSeamless, Math.Max(wOneSlot, wTwoSlot));
                    double w = gapClass == 0 ? wSeamless : gapClass == 1 ? wOneSlot : wTwoSlot;
                    if (wMax > 0 && w > 0)
                        quickScale *= 1 + (_runProfile.HandoffInitiationScale - 1) * (w / wMax);
                }
                // Ruling C89: a planned run-chain intent at this given note.
                // The plan asked for quick motion HERE, in this voice; the
                // realization stays a scaling of initiation — a SOFT intent
                // the search can still refuse on pitch grounds (D285 then
                // negotiates the failure), never a hard constraint. The
                // intent's own scale is the D285 strengthened-retry channel.
                if (runIntentScale is double intent and > 0)
                    quickScale *= _runProfile.IntentInitiationScale * intent;
                if (quickScale == 1.0) return;
            }
            for (int i = 0; i < palette.Length; i++)
            {
                int w = weights[i];
                if (w <= 0 || !IsQuick(palette[i], len)) continue;
                weights[i] = Math.Max(1, (int)Math.Round(w * quickScale));
            }
        }

        /// <summary>The most shapes a palette holds: the main palette's five.</summary>
        private const int MaxPalette = 5;

        /// <summary>The structural palette and the position-adjusted weights the
        /// two public forms share, so <see cref="Choose"/> and
        /// <see cref="WeightedShapes"/> can never disagree. Fills
        /// <paramref name="palette"/> and <paramref name="weights"/> (at least
        /// <see cref="MaxPalette"/> long) and returns the shape count. The shapes
        /// stand in the order the palette has always had — SingleNote, TwoNotes,
        /// FourNotes, SuspensionAttack, TwoNotesTied — each admitted by the same
        /// tests that used to remove it from a list.</summary>
        private int PaletteAt(int givenIndex, int givenCount, bool isPhraseLast, bool isPhrasePenultimate,
            long? givenLengthChronons,
            IReadOnlyList<GivenNoteRhythm> previous,
            IReadOnlyList<long?>? previousLengthChronons, double? phrasePosition,
            int? handoffGapSlots, double? runIntentScale,
            Span<GivenNoteRhythm> palette, Span<int> weights)
        {
            // Two structural facts hold whatever the weights say, because they
            // are about what a tie IS, not about style: a tie needs something
            // before it to prepare and something after it to resolve onto.
            // TwoNotesTied is the sung form of the same tie figure (ruling C33,
            // ISS-139 option 2) and is excluded at the same positions as its
            // rest-entered sibling SuspensionAttack, for the same reason.
            bool tiesOut = givenIndex == 0 || givenIndex >= givenCount - 1 || isPhraseLast;

            // Ruling C54 (2026-08-18, ISS-152): shapes are admitted by the
            // slot's value class, read from the §16.3 span-division census —
            // a minim span divides into at most TWO sung parts (three attacks
            // 0.4%, four once per 26,000 spans); a semibreve span divides
            // freely up to four. So: the four-part division needs a slot of
            // semibreve class or longer; every two-part shape needs at least
            // a minim-class slot; a slot below minim class carries one note
            // only. A null length — a caller with no slot duration — filters
            // nothing, so older callers keep their exact output.
            var slotClass = MelodicValueClasses.ClassOf(givenLengthChronons);
            bool shortSlot = slotClass is MelodicValueClass.Fusa or MelodicValueClass.Semiminim;
            bool fourOut = slotClass == MelodicValueClass.Minim;

            // C54 FIRST AMENDMENT (2026-08-18, his "2b. I want
            // Station-conditioned mapping"): the admission additionally
            // tightens at the SUSPENSION station — the phrase-penultimate
            // given note, the chooser-grain counterpart of §13's suspension
            // regime. §16.3 by-station: the suspension cell suppresses
            // division (two equal semiminims fall to 0.5% of its minim spans
            // against 4.4% in the body — about one ninth) and sustains more
            // (the undivided semibreve rises 30.4% → 43.0%). So at the
            // penultimate the four-part division is excluded outright, the
            // two-part division draws at a quarter of its table weight, and
            // the sustained single note at half again — while the suspension
            // shapes keep their C14.4/C33 tripling, that station being
            // exactly where the figure lives. The arrival station needs no
            // row here: the C48 close palette below is its ruled form.
            // [DESIGNER-FROM-CORPUS] drafts.
            if (isPhrasePenultimate)
                fourOut = true;

            // Ruling C48 (2026-08-13): the close is NOT a joint freeze. The
            // corpus places the strike-together-and-hold texture at text
            // declamation, not at cadences (PALESTRINA_CORPUS_HEURISTICS.md
            // §7.4: only 9% of homorhythmic blocks end at a suspension
            // cadence), and 30% of cadence arrivals are unsettled (§2.6: a
            // voice's suspension still resolving; §2.5: the free lowest voice
            // enters from rest 11%; §2.7: a voice rests at the resolution
            // moment, 171 events). So at a phrase-final given note each voice
            // draws an ARRIVAL DEVICE instead of the forced single note:
            //   SingleNote   — strike the arrival and hold (the majority);
            //   TwoNotes     — motion through the first half, the arrival
            //                  tone on the second (the still-resolving voice);
            //   RestThenNote — silent first half, the tone struck late (the
            //                  rest-at-the-resolution-moment voice).
            // The run shapes stay excluded, so a close never subdivides into
            // runs (C45's promise stands), and the tie shapes stay excluded
            // (nothing follows a close to resolve onto). Weights come from
            // the CloseArrivalWeights record (parameterized 2026-08-13 on
            // his instruction; default 70/19/11 = the [DESIGNER-FROM-CORPUS]
            // fit — the ~30% unsettled-arrival share split between the
            // moving and the resting devices, the resting share at §2.5's
            // measured 11%). The piece's FIRST given note keeps the plain
            // single note: an opening has no arrival to stagger into. The
            // engine's cadence rules already judge "the voice's LAST attack
            // inside the phrase-final given note" (C14.2), so the arrival
            // tone stays constrained to the final or its fifth whichever
            // device carries it.
            if (isPhraseLast)
            {
                // C54 applies at the close too: the two-part arrival devices
                // divide the slot, so a close slot below minim class takes the
                // plain strike-and-hold only. (C45 keeps closes at a semibreve
                // or longer, so this guard is a backstop, not the usual path.)
                if (givenIndex == 0 || shortSlot)
                {
                    palette[0] = GivenNoteRhythm.SingleNote; weights[0] = 1;
                    return 1;
                }
                palette[0] = GivenNoteRhythm.SingleNote;
                palette[1] = GivenNoteRhythm.TwoNotes;
                palette[2] = GivenNoteRhythm.RestThenNote;
                for (int i = 0; i < 3; i++) weights[i] = _closeWeights.WeightOf(palette[i]);
                return 3;
            }

            int n = 0;
            palette[n++] = GivenNoteRhythm.SingleNote;
            if (!shortSlot)
            {
                palette[n++] = GivenNoteRhythm.TwoNotes;
                if (!fourOut) palette[n++] = GivenNoteRhythm.FourNotes;
                if (!tiesOut)
                {
                    palette[n++] = GivenNoteRhythm.SuspensionAttack;
                    palette[n++] = GivenNoteRhythm.TwoNotesTied;
                }
            }
            for (int i = 0; i < n; i++) weights[i] = PositionWeight(palette[i], isPhrasePenultimate);

            // C85 Phase 2a: the run ladder's soft adjustment, last, over the
            // position-adjusted table — it multiplies weights and never edits
            // the palette, so every earlier gate (C54, C14.4, C48) stands.
            ApplyRunLadder(palette[..n], weights[..n], previous,
                previousLengthChronons, phrasePosition, givenLengthChronons,
                handoffGapSlots, runIntentScale);
            return n;
        }

        /// <summary>Ruling C14.4 (2026-08-03) [DESIGNER]: the cadential suspension is
        /// the style's closing device — at the phrase-penultimate given note
        /// the suspension shape draws at triple weight, so the 7-6/4-3 close
        /// stops being a one-in-four accident. Every other position keeps
        /// the style table exactly. C33 extends the triple weight to
        /// TwoNotesTied, the same closing device in its sung form.</summary>
        private int PositionWeight(GivenNoteRhythm s, bool isPhrasePenultimate)
        {
            int baseWeight = _weights.WeightOf(s);
            if (!isPhrasePenultimate) return baseWeight;
            // C14.4/C33 (unchanged): the cadential suspension shapes at
            // triple weight. C54 first amendment: the remaining division
            // suppressed, the sustained note raised (§16.3's suspension
            // cell; the four-part division is already out of the palette).
            return s switch
            {
                GivenNoteRhythm.SuspensionAttack or GivenNoteRhythm.TwoNotesTied
                    => baseWeight * 3,
                GivenNoteRhythm.TwoNotes => Math.Max(1, baseWeight / 4),
                GivenNoteRhythm.SingleNote => baseWeight * 3 / 2,
                _ => baseWeight,
            };
        }

        /// <summary>Ruling C27 Phase 2a: the table stops dictating and starts
        /// pricing — the same palette and position-adjusted weights the draw
        /// used, handed to the engine as candidates. Weight-0 shapes are
        /// excluded here so the engine never wastes a figure candidate on one.</summary>
        public IReadOnlyList<(GivenNoteRhythm Shape, int Weight)> WeightedShapes(
            int givenIndex, int givenCount, bool isPhraseLast, bool isPhrasePenultimate,
            IReadOnlyList<GivenNoteRhythm> previous,
            long? givenLengthChronons = null,
            IReadOnlyList<long?>? previousLengthChronons = null,
            double? phrasePosition = null,
            int? handoffGapSlots = null,
            double? runIntentScale = null)
        {
            var result = new List<(GivenNoteRhythm, int)>(MaxPalette);
            WeightedShapesInto(result,
                givenIndex, givenCount, isPhraseLast, isPhrasePenultimate, previous,
                givenLengthChronons, previousLengthChronons, phrasePosition,
                handoffGapSlots, runIntentScale);
            return result;
        }

        /// <summary>The joint engine's form of <see cref="WeightedShapes"/>: the
        /// same palette and weights, written into the caller's list (2026-11-06;
        /// the engine keeps one list for the answer).</summary>
        public void WeightedShapesInto(
            List<(GivenNoteRhythm Shape, int Weight)> into,
            int givenIndex, int givenCount, bool isPhraseLast, bool isPhrasePenultimate,
            IReadOnlyList<GivenNoteRhythm> previous,
            long? givenLengthChronons = null,
            IReadOnlyList<long?>? previousLengthChronons = null,
            double? phrasePosition = null,
            int? handoffGapSlots = null,
            double? runIntentScale = null)
        {
            Span<GivenNoteRhythm> palette = stackalloc GivenNoteRhythm[MaxPalette];
            Span<int> weights = stackalloc int[MaxPalette];
            int n = PaletteAt(
                givenIndex, givenCount, isPhraseLast, isPhrasePenultimate,
                givenLengthChronons, previous, previousLengthChronons, phrasePosition,
                handoffGapSlots, runIntentScale, palette, weights);
            into.Clear();
            for (int i = 0; i < n; i++)
                if (weights[i] > 0) into.Add((palette[i], weights[i]));
            // A table that excludes everything still has to write the note.
            if (into.Count == 0) into.Add((GivenNoteRhythm.SingleNote, 1));
        }

        public GivenNoteRhythm Choose(
            int givenIndex, int givenCount, bool isPhraseLast, bool isPhrasePenultimate,
            IReadOnlyList<GivenNoteRhythm> previous, long seed,
            long? givenLengthChronons = null,
            IReadOnlyList<long?>? previousLengthChronons = null,
            double? phrasePosition = null,
            int? handoffGapSlots = null,
            double? runIntentScale = null)
        {
            Span<GivenNoteRhythm> palette = stackalloc GivenNoteRhythm[MaxPalette];
            Span<int> weights = stackalloc int[MaxPalette];
            int n = PaletteAt(
                givenIndex, givenCount, isPhraseLast, isPhrasePenultimate,
                givenLengthChronons, previous, previousLengthChronons, phrasePosition,
                handoffGapSlots, runIntentScale, palette, weights);

            int total = 0;
            for (int i = 0; i < n; i++) total += weights[i];
            if (total <= 0) return GivenNoteRhythm.SingleNote;

            long draw = (long)(Pick(seed, givenIndex) % (ulong)total);
            for (int i = 0; i < n; i++)
            {
                draw -= weights[i];
                if (draw < 0) return palette[i];
            }
            return palette[n - 1];
        }

        /// <summary>SplitMix64 over (seed, given note), salted differently from
        /// the Fux chooser so the two do not draw the same sequence.</summary>
        private static ulong Pick(long seed, int givenIndex)
        {
            unchecked
            {
                ulong z = (ulong)seed
                    + 0x9E3779B97F4A7C15UL * (ulong)(givenIndex + 1)
                    + 0xA24BAED4963EE407UL;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }
    }
}
