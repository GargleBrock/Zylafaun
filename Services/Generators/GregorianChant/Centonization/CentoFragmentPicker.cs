using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Modal;

namespace Zylafaun.Services.Generators.GregorianChant.Centonization
{
    public sealed class CentoFragmentPicker
    {
        private readonly ICentoFragmentSource _source;

        public CentoFragmentPicker(ICentoFragmentSource source)
        {
            _source = source ?? throw new ArgumentNullException(nameof(source));
        }

        /// <summary>
        /// Length-distance fragment selection. Scores each candidate in the
        /// <c>(mode, kind)</c> bucket by <c>|fragment.Length - targetLength|</c> with a
        /// length-descending tiebreaker, takes the top <see cref="TopK"/>, and samples
        /// uniformly. <c>targetLength &lt;= 0</c> short-circuits to uniform random over
        /// the full bucket.
        ///
        /// <para>
        /// <b>STATUS — THIS IS THE PRODUCTION SELECTOR. KEEP IT THAT WAY.</b>
        /// This overload looks weaker than its descriptor-aware sibling
        /// <see cref="Pick(int, CantusFunctionalKind, CentoSelectionContext, System.Random)"/>,
        /// but it is the deliberately chosen production path because length is the only
        /// fragment property that means the same thing regardless of how the upstream
        /// <see cref="Corpus.CantusFunctionalSegmenter"/> cut the bucket. The
        /// <see cref="CantusFunctionalKind"/> labels are positional artifacts —
        /// <c>Incipit</c> in particular is a residual "everything before the first
        /// medial cadence" slice with no musicological meaning — so any opening- or
        /// closing-degree-based ranking would be ranking against a label that does not
        /// mean what it suggests.
        /// </para>
        ///
        /// <para>
        /// Do not migrate callers off this overload until the corpus can be re-parsed
        /// at phrase-and-cadence granularity, which is out of scope and probably
        /// permanently so. The descriptor-aware overload exists for the narrow future
        /// case of bucket-meaning-independent signals (e.g. <c>PreviousTailDegree</c>
        /// for join smoothness); see its XML doc for the full rationale.
        /// </para>
        /// </summary>
        public CentoFragment? Pick(int mode, CantusFunctionalKind kind, int targetLength, Random rng)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));

            var candidates = _source.GetFragments(mode, kind).ToList();
            if (candidates.Count == 0) return null;

            if (targetLength <= 0)
                return candidates[rng.Next(candidates.Count)];

            var best = candidates
                .Select(f => new { f, d = Math.Abs(f.Degrees.Length - targetLength) })
                .OrderBy(x => x.d)
                .ThenByDescending(x => x.f.Degrees.Length)
                .Take(12)
                .Select(x => x.f)
                .ToList();

            return best.Count == 0 ? candidates[rng.Next(candidates.Count)] : best[rng.Next(best.Count)];
        }

        /// <summary>
        /// Filtered length-only fragment selection. Same scoring discipline as the
        /// production length-only <see cref="Pick(int, CantusFunctionalKind, int, System.Random)"/>
        /// overload — bucket is selected by <c>(mode, kind)</c>, candidates are ranked
        /// by length distance to <paramref name="targetLength"/> with a length-descending
        /// tiebreaker, and the top-K window is sampled uniformly — but the candidate
        /// list is first narrowed by <paramref name="filter"/>, evaluated against each
        /// fragment's mechanical <see cref="CentoFragmentDescriptors"/>.
        ///
        /// <para>
        /// This overload is the honest way to express a hard contextual constraint
        /// (e.g. Preparatio "terminal within a third of the next word's first note,
        /// penultimate moving toward it") without ranking against
        /// <see cref="CantusFunctionalKind"/> bucket meaning. The filter operates only
        /// on degree-sequence-derived facts, so it remains valid regardless of how the
        /// upstream segmenter cut the bucket.
        /// </para>
        ///
        /// <para>
        /// Returns <c>null</c> when no fragment in the bucket passes the filter; callers
        /// are expected to degrade to the unconstrained length-only overload (or
        /// equivalent fallback) so a passing constraint never produces an empty word.
        /// </para>
        /// </summary>
        public CentoFragment? Pick(
            int mode,
            CantusFunctionalKind kind,
            int targetLength,
            Func<CentoFragmentDescriptors, bool> filter,
            Random rng)
        {
            if (filter == null) throw new ArgumentNullException(nameof(filter));
            if (rng == null) throw new ArgumentNullException(nameof(rng));

            var candidates = _source.GetFragments(mode, kind)
                .Where(f => !f.Degrees.IsDefaultOrEmpty && filter(CentoFragmentDescriptors.From(f)))
                .ToList();

            if (candidates.Count == 0) return null;

            if (targetLength <= 0)
                return candidates[rng.Next(candidates.Count)];

            var best = candidates
                .Select(f => new { f, d = Math.Abs(f.Degrees.Length - targetLength) })
                .OrderBy(x => x.d)
                .ThenByDescending(x => x.f.Degrees.Length)
                .Take(TopK)
                .Select(x => x.f)
                .ToList();

            return best.Count == 0 ? candidates[rng.Next(candidates.Count)] : best[rng.Next(best.Count)];
        }

        /// <summary>
        /// Descriptor-aware fragment selection. Every signal on <paramref name="ctx"/> is
        /// optional; unset fields contribute nothing to the score. The picker computes a
        /// per-candidate penalty as the weighted sum of the active signals and samples
        /// uniformly from the top <see cref="TopK"/> lowest-penalty candidates, falling
        /// back to uniform random over the full bucket when no signals are set or the
        /// top-K window is empty.
        ///
        /// <para>
        /// All ranking signals are mechanical — derived from <see cref="CentoFragmentDescriptors"/> —
        /// so this method does not encode any musicological claim about the bucket
        /// (in particular nothing about <see cref="CantusFunctionalKind.Incipit"/> or
        /// "initium"-quality material; those concepts are out of scope at this layer).
        /// </para>
        ///
        /// <para>
        /// <b>STATUS — DORMANT BY DESIGN. DO NOT WIRE CALLERS WITHOUT EXPLICIT REVIEW.</b>
        /// As of stage 6 this overload exists but is intentionally not called from any
        /// production code path; <see cref="ChantWordProjector"/> and
        /// <see cref="DefaultMelodicSegmentBehavior"/> still use the legacy length-only
        /// <see cref="Pick(int, CantusFunctionalKind, int, System.Random)"/> overload.
        /// The reason is upstream, not here: the corpus's
        /// <see cref="CantusFunctionalKind"/> bucketing is produced by
        /// <see cref="Corpus.CantusFunctionalSegmenter"/>, which assigns labels by
        /// position (a backward final-landing search for <c>Termination</c>, a heuristic
        /// cadence-score for <c>Mediation</c>, and a <i>residual</i> "everything before
        /// the first medial cadence" rule for <c>Incipit</c>). Those labels are
        /// musicologically empty — most importantly, <c>Incipit</c> is neither an
        /// <i>incipit</i> in the mode-establishment sense nor an <i>initium</i> in the
        /// phrase-opening sense; it is just whatever bytes were left at the front of the
        /// melody.
        /// </para>
        ///
        /// <para>
        /// Adding a contextual signal (e.g. <c>DesiredOpeningDegree</c>) on top of a
        /// bucket whose role-meaning is unreliable does not improve selection quality —
        /// it just gives the appearance of role-aware picking while ranking against a
        /// label that does not mean what it says. Until the corpus can be re-parsed at
        /// phrase-and-cadence granularity (which we have explicitly decided is out of
        /// scope, possibly indefinitely), this overload should remain dormant; the
        /// legacy length-only selector is the honest choice because it makes no claim
        /// the corpus cannot back up.
        /// </para>
        ///
        /// <para>
        /// Permitted future use without a corpus reparse: signals that do <i>not</i>
        /// depend on the bucket meaning what its name suggests — for example,
        /// <c>PreviousTailDegree</c> for join smoothness across consecutive
        /// centonized fragments, which is a purely mechanical concern and is honest
        /// regardless of how the bucket was cut. If we ever wire callers, that signal
        /// is the first one safe to enable.
        /// </para>
        /// </summary>
        public CentoFragment? Pick(int mode, CantusFunctionalKind kind, CentoSelectionContext ctx, Random rng)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));

            var candidates = _source.GetFragments(mode, kind).ToList();
            if (candidates.Count == 0) return null;

            if (ctx.IsEmpty)
                return candidates[rng.Next(candidates.Count)];

            // Score each candidate by the sum of active penalties. Lower is better.
            // Weights are deliberately uniform-ish; the goal at this stage is to make
            // the dimensions visible in the ranker, not to tune them precisely.
            var scored = candidates
                .Select(f =>
                {
                    var d = CentoFragmentDescriptors.From(f);
                    double penalty = 0;

                    if (ctx.TargetLength is int tl && tl > 0)
                        penalty += Math.Abs(d.Length - tl) * LengthWeight;

                    if (ctx.DesiredOpeningDegree is int dod)
                        penalty += Math.Abs(d.OpeningDegree - dod) * OpeningWeight;

                    if (ctx.DesiredClosingDegree is int dcd)
                        penalty += Math.Abs(d.ClosingDegree - dcd) * ClosingWeight;

                    if (ctx.PreviousTailDegree is int ptd)
                        penalty += Math.Abs(d.OpeningDegree - ptd) * JoinWeight;

                    // Recitation tenor-fraction (the repercussion dial as a search
                    // criterion): penalize fragments whose share of reciting-tone notes
                    // is far from the requested share. Mechanical and mode-derived, so
                    // it is honest regardless of how the bucket was cut.
                    if (ctx.DesiredTenorShare is double dts)
                        penalty += Math.Abs(TenorShare(f) - dts) * TenorShareWeight;

                    return (fragment: f, penalty, length: d.Length);
                })
                .OrderBy(x => x.penalty)
                .ThenByDescending(x => x.length)
                .Take(TopK)
                .Select(x => x.fragment)
                .ToList();

            return scored.Count == 0
                ? candidates[rng.Next(candidates.Count)]
                : scored[rng.Next(scored.Count)];
        }

        public IReadOnlyList<int> PickOrFallbackDegrees(
            int mode,
            CantusFunctionalKind kind,
            int targetLength,
            Random rng,
            IReadOnlyList<int> fallbackDegrees)
        {
            var fragment = Pick(mode, kind, targetLength, rng);
            if (fragment == null) return fallbackDegrees;
            return fragment.Degrees;
        }

        /// <summary>
        /// Fraction of <paramref name="f"/>'s degrees that sound the mode's reciting
        /// tone (tenor). Mode-derived and degree-only — exactly the property the
        /// descriptor scope discipline permits. Returns 0 for an empty fragment or a
        /// mode outside 1..8 (the latter contributes no usable recitation signal).
        /// </summary>
        private static double TenorShare(CentoFragment f)
        {
            if (f.Degrees.IsDefaultOrEmpty) return 0.0;
            if (f.Mode < 1 || f.Mode > 8) return 0.0;

            int tenor = ModalContract.Get(f.Mode).TenorDegree;
            int onTenor = 0;
            for (int i = 0; i < f.Degrees.Length; i++)
                if (f.Degrees[i] == tenor) onTenor++;

            return (double)onTenor / f.Degrees.Length;
        }

        // Ranking constants. Held centrally so they're easy to tune later.
        private const int TopK = 12;
        private const double LengthWeight = 1.0;
        private const double OpeningWeight = 1.0;
        private const double ClosingWeight = 1.0;
        private const double JoinWeight = 1.0;

        // Tenor-share penalty weight. A full-share miss (1.0) costs ~6 length-units,
        // so the dial is a meaningful but not dominant signal next to length.
        private const double TenorShareWeight = 6.0;
    }
}
