using System;
using Zylafaun.ViewModels.ChantStudio;

namespace Zylafaun.Services.Generators.GregorianChant.Ductus
{
    /// <summary>
    /// Effective per-word realization weights between the two ways a word is made (D375):
    /// α stochastic (the walker) and β centonization. Always normalized so
    /// Alpha + Beta == 1.0.
    ///
    /// <para>A node still stores three numbers (α, β, γ). γ was the corpus-fitting corner of
    /// the retired three-point mixer (D288, D375 item 3); a stored γ is read as centonization
    /// (D375 item 4: β and γ both meant "use corpus material"). The slider never writes one.</para>
    ///
    /// <para><b>Resolution rule:</b> walk word → phrase → unit → suite. The first node whose
    /// stored vector has any non-zero component wins; deeper nodes override shallower ones.
    /// If every ancestor's vector is all-zero, default to pure α=1 so behavior matches
    /// Phase 1 (identity-elaborated stochastic) instead of silently producing nothing.</para>
    ///
    /// <para>The <see cref="ChantTimelineNode"/> tree currently has no <c>Parent</c> link, so
    /// the generator threads the ancestor chain top-down rather than walking up from the
    /// word. This keeps resolution allocation-free and deterministic.</para>
    /// </summary>
    internal readonly record struct RealizationVector(double Alpha, double Beta)
    {
        /// <summary>Pure α — current Phase 1 identity-elaboration behavior.</summary>
        public static readonly RealizationVector PureAlpha = new(1.0, 0.0);

        /// <summary>
        /// Resolve the effective vector for a word given its ancestor chain. The deepest
        /// non-all-zero node wins; its stored triple is normalized.
        /// Pass nulls for missing ancestors (e.g. a word with no phrase parent during tests).
        /// </summary>
        public static RealizationVector Resolve(
            ChantSuiteNode? suite,
            ChantUnitNode? unit,
            PhraseNode? phrase,
            WordNode? word)
        {
            // Walk shallow → deep so deeper non-zero overrides win without extra branching.
            RealizationVector effective = PureAlpha;

            void Try(ChantTimelineNode? n)
            {
                if (n is null) return;
                double a = n.RealizationAlpha;
                double b = n.RealizationBeta;
                double g = n.RealizationGamma;
                if (a == 0.0 && b == 0.0 && g == 0.0) return;
                effective = Normalize(a, b, g);
            }

            Try(suite);
            Try(unit);
            Try(phrase);
            Try(word);

            return effective;
        }

        /// <summary>
        /// Normalize a stored (α, β, γ) triple into the two shares: α over the sum, and
        /// β + γ over the sum (D375 item 4). Negative components are clamped to zero; an
        /// all-zero input falls back to <see cref="PureAlpha"/>.
        /// </summary>
        public static RealizationVector Normalize(double alpha, double beta, double gamma)
        {
            double a = Math.Max(0.0, alpha);
            double b = Math.Max(0.0, beta) + Math.Max(0.0, gamma);
            double sum = a + b;
            if (sum <= 0.0) return PureAlpha;
            return new RealizationVector(a / sum, b / sum);
        }

        /// <summary>
        /// Sample α or β according to the vector's weights using the supplied RNG — one
        /// draw, deterministic for a fixed RNG state so seeded reproduction of generated
        /// chant continues to hold under Phase 2 dispatch.
        /// </summary>
        public RealizationPath Sample(Random rng)
        {
            ArgumentNullException.ThrowIfNull(rng);
            return rng.NextDouble() < Alpha ? RealizationPath.Alpha : RealizationPath.Beta;
        }
    }

    /// <summary>
    /// Selected realization pathway for a single word.
    /// </summary>
    internal enum RealizationPath
    {
        /// <summary>α — stochastic identity-elaborated ductus (Phase 1 behavior).</summary>
        Alpha,

        /// <summary>β — centonization: ductus selection relaxed to allow cross-mode borrowing.</summary>
        Beta

        // γ (corpus fitting: a finished corpus fragment plus bridge phrases) was removed
        // with the three-point mixer (D375, D288).
    }
}
