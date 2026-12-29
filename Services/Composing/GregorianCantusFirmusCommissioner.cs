using System;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.ChantStudio;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.GregorianChant;

namespace Zylafaun.Services.Composing
{
    /// <summary>
    /// The production cantus-firmus commissioner (plan Phase 3): board-side, backed
    /// by the Gregorian generator through <see cref="HeadlessChantAssetPipeline"/>.
    /// Commissions a WHOLE melody asset from a recipe + seed in the requested mode,
    /// preserving the sealed-generator boundary: the counterpoint host never touches
    /// Gregorian; this commissioner (the blackboard's role) does.
    ///
    /// The generation recipe comes from a TEMPLATE: a metric, recipe-bearing asset
    /// in the user's melody store (a named one when configured, else the first
    /// suitable one). The template supplies the structural tree and every setting;
    /// the commission re-seeds it and forces the requested mode, so each call is a
    /// fresh, deterministic melody in that mode — same seed, same cantus firmus.
    /// The commissioned asset is returned directly and NOT registered in the store.
    /// </summary>
    public sealed class GregorianCantusFirmusCommissioner : ICantusFirmusCommissioner
    {
        private readonly string? _preferredTemplateName;

        private static readonly object GenerationLock = new();

        /// <param name="preferredTemplateName">Optional name of the store asset whose
        /// recipe serves as the template; when absent or unsuitable, the first metric,
        /// recipe-bearing asset (by name) is used.</param>
        public GregorianCantusFirmusCommissioner(string? preferredTemplateName = null)
            => _preferredTemplateName = preferredTemplateName;

        public MelodyAsset? Commission(
            ModeContext mode, ContrapuntalCapabilities capabilities, long seed)
            => Commission(mode, ModeAmbitus.Authentic, capabilities, seed);

        /// <summary>
        /// The chant of exactly the mode asked for, authentic or plagal (D473 second
        /// amendment; C152, 2026-11-22): the plagal mode is the church mode numbered one
        /// above its authentic mode (Hypodorian 2, Hypophrygian 4, Hypolydian 6,
        /// Hypomixolydian 8), on the same final and collection. Until C152 a plagal mode
        /// drew the authentic chant.
        /// </summary>
        public MelodyAsset? Commission(
            ModeContext mode, ModeAmbitus ambitus, ContrapuntalCapabilities capabilities, long seed)
            => Commission(mode, ambitus, seed, pseudoMetric: false);

        /// <summary>Ruling C217 (2026-12-29): the chant in Pseudo-metric, also where the template
        /// was made in Free Metric.</summary>
        public MelodyAsset? CommissionPseudoMetric(
            ModeContext mode, ModeAmbitus ambitus, ContrapuntalCapabilities capabilities, long seed)
            => Commission(mode, ambitus, seed, pseudoMetric: true);

        private MelodyAsset? Commission(ModeContext mode, ModeAmbitus ambitus, long seed, bool pseudoMetric)
        {
            var template = FindTemplate();
            if (template?.Recipe is null)
                return null; // no usable template in the store — the host defers

            // Ruling C170 (2026-12-04): Aeolian and Ionian are modes of the polyphony style
            // only; the chant generator keeps its eight (D414 fourteenth amendment) and has no
            // chant of either. A melody in one of them is the chant of the nearest church mode
            // RECAST DEGREE FOR DEGREE: Dorian's for Aeolian (his Dorian with B flat is
            // Aeolian's own scale), Lydian's for Ionian (his Lydian with B flat is Ionian's),
            // the plagal chant for the plagal mode. The session's choice, named in the ruling.
            int recastAs = RecastModeNumberFor(mode);          // 9 Aeolian, 11 Ionian, 0 = none
            int churchMode = (recastAs == 9 ? 1 : recastAs == 11 ? 5 : ChurchModeFor(mode))
                + (ambitus == ModeAmbitus.Plagal ? 1 : 0);
            int intSeed = unchecked((int)seed ^ (int)(seed >> 32));

            // One chant at a time (measured 2026-11-08): the generator repeats itself
            // exactly when called one at a time (64 of 64 seeds), but called from 32
            // threads at once 3 to 9 chants of 64 came out different, run to run —
            // state shared inside the generator. Probes and benches commission in
            // parallel, so the calls are taken in turn here.
            MelodyAsset? asset;
            lock (GenerationLock)
            {
                asset = HeadlessChantAssetPipeline.Generate(
                    template.Recipe,
                    intSeed,
                    resourceTitle: $"Commissioned CF (seed {seed})",
                    forceChurchMode: churchMode,
                    forcePseudoMetric: pseudoMetric);
            }

            // The counterpoint pipeline consumes metric CFs only; a template whose
            // rhythm approach emits a-metric surfaces cannot serve.
            if (asset is null || asset.BarKind == SurfaceBarKind.Ametric)
                return null;

            return recastAs == 0
                ? asset
                : RecastInto(asset, mode, recastAs + (ambitus == ModeAmbitus.Plagal ? 1 : 0));
        }

        /// <summary>Ruling C170: 9 where the context's final stands on the sixth degree of
        /// its diatonic collection (Aeolian), 11 where it stands on the first (Ionian), 0 for
        /// every other context (the four chant modes, and anything not diatonic).</summary>
        internal static int RecastModeNumberFor(ModeContext mode)
        {
            if (mode.PitchClasses.IsDefaultOrEmpty || mode.PitchClasses.Length != 7) return 0;
            int finalPc = ((mode.Finalis % 12) + 12) % 12;
            int[] majorSteps = { 0, 2, 4, 5, 7, 9, 11 };
            foreach (int degree in new[] { 5, 0 })
            {
                int tonicPc = ((finalPc - majorSteps[degree]) % 12 + 12) % 12;
                if (majorSteps.All(s => mode.PitchClasses.Contains((tonicPc + s) % 12)))
                    return degree == 5 ? 9 : 11;
            }
            return 0;
        }

        /// <summary>The scale degree (0 = the final) a note stands on, by its semitones above
        /// the final within the octave (as <see cref="CounterpointAgentApplication.SoggettoSourceOf"/>
        /// reads it): a second is one or two semitones, a third three or four, the fourth five
        /// or six, the fifth seven, a sixth eight or nine, a seventh ten or eleven.</summary>
        private static readonly int[] DegreeOfSemitones = { 0, 1, 1, 2, 2, 3, 3, 4, 5, 5, 6, 6 };

        /// <summary>
        /// Ruling C170: the chant recast into <paramref name="mode"/>, degree for degree. The
        /// whole is moved by the fewest semitones that put its final on the mode's final; a
        /// note on the chant's n-th degree above its final becomes the n-th degree of the mode
        /// above its final (so a Dorian chant's B and B flat both become Aeolian's sixth). Its
        /// rhythm, its phrases and its recipe are the chant's own; it names
        /// <paramref name="modeNumber"/> (9 to 12) and the new final.
        /// </summary>
        internal static MelodyAsset RecastInto(MelodyAsset chant, ModeContext mode, int modeNumber)
        {
            var notes = chant.Bars.OfType<ChannelBar_Voice>().SelectMany(b => b.Notes).ToList();
            if (notes.Count == 0) return chant;
            int final = chant.FinalisMidi ?? notes[^1].MidiNoteNum;
            int move = (((mode.Finalis - final) % 12) + 12) % 12;
            if (move > 6) move -= 12;
            int movedFinal = final + move;
            var steps = Enumerable.Range(0, 12).Where(s => mode.IsInMode(movedFinal + s)).ToArray();
            if (steps.Length != 7) return chant;
            foreach (var note in notes)
            {
                int above = note.MidiNoteNum - final;
                int octave = (int)Math.Floor(above / 12.0);
                int degree = DegreeOfSemitones[above - 12 * octave];
                note.MidiNoteNum = Math.Clamp(movedFinal + 12 * octave + steps[degree], 0, 127);
            }
            return chant with { Mode = modeNumber, FinalisMidi = movedFinal };
        }

        /// <summary>
        /// The template asset: the preferred name when it is metric and carries a
        /// recipe; else the first such asset by name. Null when the store has none.
        /// </summary>
        private MelodyAsset? FindTemplate()
        {
            var manager = MelodyAssetManager.Instance;

            if (_preferredTemplateName is not null
                && manager.Get(_preferredTemplateName) is { } preferred
                && IsSuitable(preferred))
            {
                return preferred;
            }

            return manager.GetAll()
                .Where(IsSuitable)
                .OrderBy(a => a.ResourceNameId, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault();
        }

        private static bool IsSuitable(MelodyAsset asset) =>
            asset.Recipe is not null && asset.BarKind != SurfaceBarKind.Ametric;

        /// <summary>
        /// Map the engine's resolved <see cref="ModeContext"/> (finalis + pitch-class
        /// set) onto a church-mode number (1–8) for the chant generator: find which
        /// diatonic degree the finalis occupies in the given collection — Dorian(1),
        /// Phrygian(3), Lydian(5), Mixolydian(7). Unmatched or unconstrained contexts
        /// fall back to Dorian.
        /// </summary>
        internal static int ChurchModeFor(ModeContext mode)
        {
            if (mode.PitchClasses.IsDefaultOrEmpty)
                return 1;

            int finalPc = ((mode.Finalis % 12) + 12) % 12;
            int[] majorSteps = { 0, 2, 4, 5, 7, 9, 11 };

            // Degree of the finalis within the collection when the collection is the
            // diatonic set rooted at some tonic: try each degree, check membership.
            for (int degree = 0; degree < majorSteps.Length; degree++)
            {
                int tonicPc = ((finalPc - majorSteps[degree]) % 12 + 12) % 12;
                var candidate = majorSteps.Select(s => (tonicPc + s) % 12).OrderBy(x => x);
                if (candidate.SequenceEqual(mode.PitchClasses.OrderBy(x => x)))
                {
                    return degree switch
                    {
                        1 => 1, // Dorian
                        2 => 3, // Phrygian
                        3 => 5, // Lydian
                        4 => 7, // Mixolydian
                        _ => 1, // Ionian/Aeolian/Locrian have no church number here — Dorian fallback
                    };
                }
            }

            return 1;
        }
    }
}
