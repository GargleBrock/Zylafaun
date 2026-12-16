using System;
using System.Collections.Generic;

namespace Zylafaun.Services.Generators.GregorianChant.Ductus
{
    /// <summary>
    /// Diatonic-step utilities used by Phase 1 identity elaborators.
    /// The C-natural diatonic ladder is used; <see cref="DiatonicPitch.BFlat"/> is treated
    /// as an alternate spelling of <see cref="DiatonicPitch.B"/> for stepping purposes.
    /// A real accidental-aware ladder is deferred (see DiatonicPitch type-level remarks).
    ///
    /// <para><b>Octave convention (arbitrary, chosen 2025-12):</b> the anchor pitch is at
    /// relative octave 0. The wrap boundary is between <see cref="DiatonicPitch.B"/> and
    /// <see cref="DiatonicPitch.C"/> — i.e. C begins a new octave. Stepping up past B
    /// increments the relative octave; stepping down past C decrements it.</para>
    /// </summary>
    internal static class DiatonicLadder
    {
        // C-based octave-letter ordering: C=0, D=1, E=2, F=3, G=4, A=5, B=6.
        // This ordering is what makes B→C the natural octave boundary.
        private static int LetterIndex(DiatonicPitch p) => p switch
        {
            DiatonicPitch.C => 0,
            DiatonicPitch.D => 1,
            DiatonicPitch.E => 2,
            DiatonicPitch.F => 3,
            DiatonicPitch.G => 4,
            DiatonicPitch.A => 5,
            DiatonicPitch.B => 6,
            DiatonicPitch.BFlat => 6, // accidental ignored at the ladder layer
            _ => throw new ArgumentOutOfRangeException(nameof(p), p, "Unknown DiatonicPitch")
        };

        private static DiatonicPitch FromLetterIndex(int idx) => idx switch
        {
            0 => DiatonicPitch.C,
            1 => DiatonicPitch.D,
            2 => DiatonicPitch.E,
            3 => DiatonicPitch.F,
            4 => DiatonicPitch.G,
            5 => DiatonicPitch.A,
            6 => DiatonicPitch.B,
            _ => throw new ArgumentOutOfRangeException(nameof(idx))
        };

        /// <summary>
        /// Step <paramref name="pitch"/> by <paramref name="diatonicSteps"/> diatonic degrees
        /// (positive = up, negative = down). Returns the resulting natural pitch and the
        /// signed octave delta relative to the anchor (see octave convention above).
        /// </summary>
        public static (DiatonicPitch Pitch, int OctaveDelta) StepBy(DiatonicPitch pitch, int diatonicSteps)
        {
            int anchorIdx = LetterIndex(pitch);
            int absolute = anchorIdx + diatonicSteps;
            // Mathematical floor mod (C# % is remainder, not modulo) so negative steps wrap correctly.
            int letterMod = ((absolute % 7) + 7) % 7;
            int octaveDelta = (absolute - letterMod) / 7;
            return (FromLetterIndex(letterMod), octaveDelta);
        }
    }

    /// <summary>
    /// Texture-aware elaborator base: emits one structural note per skeletal offset and
    /// inserts ornamenting notes (passing tones, neighbors) between consecutive anchors
    /// when <see cref="TextureProfile.NotesPerEventHint"/> exceeds 1.0. Density is
    /// computed as <c>round(NotesPerEventHint - 1)</c> ornaments per skeletal gap, so:
    /// <list type="bullet">
    ///   <item>Syllabic (~1.0) → identity output (one note per offset).</item>
    ///   <item>Neumatic (~2.5) → about 2 ornaments per gap (passing tones for leaps,
    ///         neighbors for steps/repeats).</item>
    ///   <item>Melismatic (~6.0) → about 5 ornaments per gap, mixing passing tones with
    ///         alternating upper/lower neighbors when the gap is too small to absorb them.</item>
    /// </list>
    /// <para>Ornamentation is intentionally deterministic per ductus shape so generation
    /// is reproducible; perceptual variety comes from the variety of selected ductus and
    /// the per-word texture, not from RNG inside the elaborator.</para>
    /// <para><b>Expandable flag is informational, not gating:</b> in this playground build,
    /// any ductus may receive texture-driven ornamentation. The original "source-attested
    /// formulae stay note-per-event" rule was treating the catalogue as a treatise; in
    /// practice it caused most words to emit identical material across seeds because the
    /// dominant per-bucket entry is source-attested. Texture (Syllabic vs. Neumatic vs.
    /// Melismatic) is now the only thing that decides whether ornaments are inserted.</para>
    /// </summary>
    internal abstract class IdentityElaboratorBase : IDuctusElaborator
    {
        public abstract ModalFunction TargetFunction { get; }

        public IReadOnlyList<ElaboratedNote> Elaborate(
            Ductus ductus,
            TextureProfile texture,
            PhraseFractionBudget budget)
            => Elaborate(ductus, texture, budget, DuctusElaborationSettings.Default, new Random(0));

        public IReadOnlyList<ElaboratedNote> Elaborate(
            Ductus ductus,
            TextureProfile texture,
            PhraseFractionBudget budget,
            DuctusElaborationSettings settings,
            Random rng)
        {
            if (ductus is null) throw new ArgumentNullException(nameof(ductus));
            if (texture is null) throw new ArgumentNullException(nameof(texture));
            if (budget is null) throw new ArgumentNullException(nameof(budget));
            if (settings is null) throw new ArgumentNullException(nameof(settings));
            if (rng is null) throw new ArgumentNullException(nameof(rng));
            if (!ductus.Validate(out var dErr)) throw new ArgumentException("Invalid ductus: " + dErr, nameof(ductus));
            if (!budget.Validate(out var bErr)) throw new ArgumentException("Invalid budget: " + bErr, nameof(budget));
            if (ductus.ModalFunction != TargetFunction)
                throw new ArgumentException(
                    $"Elaborator for {TargetFunction} cannot realize a {ductus.ModalFunction} ductus.",
                    nameof(ductus));

            // Resolve the anchor degrees into (pitch, octave) anchors first so both the
            // AbsoluteSkeleton and offset paths share the same ornamentation logic below.
            var anchors = new List<ElaboratedNote>(ductus.Offsets.Count);

            if (ductus.AbsoluteSkeleton is { Count: > 0 } abs)
            {
                // AbsoluteSkeleton carries pitch letters only; no source-of-truth octave
                // exists at this layer, so anchors live at relative octave 0. A future
                // revision may attach octave information to the catalogue's absolute skeletons.
                for (int i = 0; i < abs.Count; i++)
                    anchors.Add(ElaboratedNote.Structural(abs[i], 0));
            }
            else
            {
                // Offsets are target-relative; the selector resolves Target against the
                // active ModeProfile when null. Fall back to the ductus's nominal Final
                // pitch (D) so output is deterministic in degraded contexts.
                var anchor = ductus.Target ?? DiatonicPitch.D;
                foreach (var offset in ductus.Offsets)
                {
                    var (pitch, octave) = DiatonicLadder.StepBy(anchor, offset);
                    anchors.Add(ElaboratedNote.Structural(pitch, octave));
                }
            }

            // Syllabic texture (NotesPerEventHint ~= 1) is the only thing that suppresses
            // ornamentation now — one note per syllable is the defining property of
            // recitative, regardless of whether the ductus came from a source-attested
            // formula or a scholarly/corpus entry. The Expandable flag is retained on the
            // catalogue for documentation purposes but no longer gates ornamentation here.
            int ornamentsPerGap = Math.Max(0, (int)Math.Round(texture.NotesPerEventHint - 1.0));
            if (ornamentsPerGap == 0 || anchors.Count < 2)
                return SmoothExposedLeaps(anchors, texture.Kind, settings, rng);

            // Walk each pair of consecutive anchors and fill the gap between them with
            // (a) diatonic passing tones for leaps and (b) alternating upper/lower
            // neighbors around the lower anchor for steps, repeats, or any leftover
            // ornament budget after passing tones are exhausted. The sign of the gap
            // determines the direction of motion; neighbors flip direction every other
            // ornament so melismas don't drift away from the structural pitch.
            var notes = new List<ElaboratedNote>(anchors.Count + (anchors.Count - 1) * ornamentsPerGap);
            for (int i = 0; i < anchors.Count; i++)
            {
                notes.Add(anchors[i]);
                if (i == anchors.Count - 1) break;

                var from = anchors[i];
                var to = anchors[i + 1];
                int signedGap = DiatonicGap(from, to); // signed ladder steps: + up, - down
                int absGap = Math.Abs(signedGap);
                int direction = signedGap == 0 ? +1 : Math.Sign(signedGap);

                // Passing tones first (only meaningful when |gap| >= 2; one tone per
                // intermediate degree). Cap at the ornament budget so a wide leap in a
                // Neumatic phrase doesn't suddenly emit a melismatic run.
                int passingTones = Math.Min(Math.Max(0, absGap - 1), ornamentsPerGap);
                for (int k = 1; k <= passingTones; k++)
                    notes.Add(StepAndOrnament(from, direction * k));

                // Remaining budget becomes neighbor ornaments around `from`. Alternate
                // upper/lower so the figure resolves back toward the anchor.
                int remaining = ornamentsPerGap - passingTones;
                for (int k = 0; k < remaining; k++)
                {
                    int neighborStep = (k % 2 == 0) ? +1 : -1;
                    notes.Add(StepAndOrnament(from, neighborStep));
                }
            }

            return SmoothExposedLeaps(notes, texture.Kind, settings, rng);
        }

        // Compute the signed diatonic-step distance from `from` to `to`, taking the
        // octave delta into account so cross-octave gaps fill in the correct direction.
        private static int DiatonicGap(ElaboratedNote from, ElaboratedNote to)
        {
            int fromAbs = AbsoluteLadderIndex(from);
            int toAbs = AbsoluteLadderIndex(to);
            return toAbs - fromAbs;
        }

        // Final safety pass over the emitted surface. The ductus skeleton may encode a
        // structural leap (for example finalis→tenor), but texture decides how much of
        // that leap may be heard directly. Syllabic chant may expose a third; neumatic
        // and melismatic chant must fill larger gaps so the surface moves by step while
        // original anchors remain structural for rhythm allocation.
        private static IReadOnlyList<ElaboratedNote> SmoothExposedLeaps(
            IReadOnlyList<ElaboratedNote> notes,
            TextureKind textureKind,
            DuctusElaborationSettings settings,
            Random rng)
        {
            if (notes.Count < 2) return notes;

            bool needsSmoothing = false;
            for (int i = 0; i < notes.Count - 1; i++)
            {
                if (LeapPolicy.IsLeap(DiatonicGap(notes[i], notes[i + 1])))
                {
                    needsSmoothing = true;
                    break;
                }
            }
            if (!needsSmoothing) return notes;

            var smoothed = new List<ElaboratedNote>(notes.Count + 4);
            int postLeapDirectionToHeal = 0;
            int postLeapOppositeStepsRemaining = 0;
            for (int i = 0; i < notes.Count; i++)
            {
                smoothed.Add(notes[i]);
                if (i == notes.Count - 1) break;

                int gap = DiatonicGap(notes[i], notes[i + 1]);
                int absGap = Math.Abs(gap);
                bool leap = LeapPolicy.IsLeap(gap);
                bool postLeapHealingBlocksLeap = leap && postLeapOppositeStepsRemaining > 0;
                bool exposeLeap = leap
                    && !postLeapHealingBlocksLeap
                    && LeapPolicy.ShouldExposeLeap(gap, textureKind, settings, rng);

                if (leap && exposeLeap)
                {
                    postLeapDirectionToHeal = -Math.Sign(gap);
                    postLeapOppositeStepsRemaining = settings.PostLeapOppositeStepsRequired;
                    continue;
                }

                if (absGap > LeapPolicy.MelismaticMaxExposedDiatonicGap)
                {
                    int direction = Math.Sign(gap);
                    for (int step = LeapPolicy.MelismaticMaxExposedDiatonicGap; step < absGap; step += LeapPolicy.MelismaticMaxExposedDiatonicGap)
                    {
                        smoothed.Add(StepAndOrnament(notes[i], direction * step));
                        CountPostLeapHealingStep(direction, ref postLeapDirectionToHeal, ref postLeapOppositeStepsRemaining);
                    }
                }
                else
                {
                    CountPostLeapHealingStep(Math.Sign(gap), ref postLeapDirectionToHeal, ref postLeapOppositeStepsRemaining);
                }
            }
            return smoothed;
        }

        private static void CountPostLeapHealingStep(
            int stepDirection,
            ref int postLeapDirectionToHeal,
            ref int postLeapOppositeStepsRemaining)
        {
            if (postLeapOppositeStepsRemaining <= 0 || stepDirection == 0)
                return;

            if (stepDirection == postLeapDirectionToHeal)
            {
                postLeapOppositeStepsRemaining--;
                if (postLeapOppositeStepsRemaining == 0)
                    postLeapDirectionToHeal = 0;
            }
        }

        // Convert a (pitch, octave) anchor into an absolute step index on the C-based
        // diatonic ladder so DiatonicGap can subtract two anchors directly.
        private static int AbsoluteLadderIndex(ElaboratedNote n)
        {
            int letter = n.Pitch switch
            {
                DiatonicPitch.C => 0,
                DiatonicPitch.D => 1,
                DiatonicPitch.E => 2,
                DiatonicPitch.F => 3,
                DiatonicPitch.G => 4,
                DiatonicPitch.A => 5,
                DiatonicPitch.B => 6,
                DiatonicPitch.BFlat => 6,
                _ => 0,
            };
            return n.Octave * 7 + letter;
        }

        // Step `from` by `steps` diatonic degrees and return the result as an Ornament
        // note (preserves octave wrap semantics so neighbors near the B↔C boundary
        // land on the correct relative octave).
        private static ElaboratedNote StepAndOrnament(ElaboratedNote from, int steps)
        {
            var (pitch, octaveDelta) = DiatonicLadder.StepBy(from.Pitch, steps);
            return ElaboratedNote.Ornament(pitch, from.Octave + octaveDelta);
        }
    }

    internal sealed class InitiumIdentityElaborator : IdentityElaboratorBase
    {
        public override ModalFunction TargetFunction => ModalFunction.Initium;
    }

    internal sealed class TenorIdentityElaborator : IdentityElaboratorBase
    {
        public override ModalFunction TargetFunction => ModalFunction.Tenor;
    }

    internal sealed class FlexIdentityElaborator : IdentityElaboratorBase
    {
        public override ModalFunction TargetFunction => ModalFunction.Flex;
    }

    internal sealed class MediatioIdentityElaborator : IdentityElaboratorBase
    {
        public override ModalFunction TargetFunction => ModalFunction.Mediatio;
    }

    /// <summary>
    /// Identity elaborator for <see cref="ModalFunction.PhraseBody"/>. Named PhraseBody
    /// (not Corpus) to avoid clashing with the existing corpus-related types in this codebase.
    /// </summary>
    internal sealed class PhraseBodyIdentityElaborator : IdentityElaboratorBase
    {
        public override ModalFunction TargetFunction => ModalFunction.PhraseBody;
    }

    internal sealed class TerminatioIdentityElaborator : IdentityElaboratorBase
    {
        public override ModalFunction TargetFunction => ModalFunction.Terminatio;
    }
}
