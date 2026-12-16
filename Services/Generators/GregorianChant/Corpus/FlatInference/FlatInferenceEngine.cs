using System;
using System.Collections.Immutable;

namespace Zylafaun.Services.Generators.GregorianChant.Corpus.FlatInference;

/// <summary>One B note's inference result: where it is, what spoke for it, and the class assigned.</summary>
public sealed record InferredFlat(
    int NoteIndex,
    FlatEvidence Evidence,
    double Score,
    FlatInferenceClass Class);

/// <summary>
/// The ISS-189 flat-inference engine: for every B in a corpus melody (marked or
/// not), reports which of the singers' rules speak for singing it flat and the
/// resulting confidence class. Deterministic, windowless (D78), and consuming
/// nothing but the entry's degree array and mode.
///
/// <para>What the engine does NOT do: it never asserts a B♮ — a B no rule
/// reaches is Undecidable, not natural; and nothing downstream consumes a class
/// until HE rules which classes count (the ISS-189 gate). Pitch identity comes
/// from letter arithmetic on the absolute Volpiano pitch index (degree + the
/// mode's final index), so B means the letter B at any octave.</para>
/// </summary>
public static class FlatInferenceEngine
{
    /// <summary>Letter of an absolute pitch index (a=0 … g=6, repeating).</summary>
    private static int Letter(int pitchIndex) => ((pitchIndex % 7) + 7) % 7;

    private const int LetterB = 1;   // b, j, q
    private const int LetterE = 4;   // e, l (the hard-hexachord mi above la)
    private const int LetterF = 5;   // f, m

    /// <summary>
    /// The final's absolute pitch index for a church mode — the same table the
    /// parser uses; unknown modes read as D-final, exactly reproducing how a
    /// mode-0 entry's stored degrees were computed, so pitch identity stays exact.
    /// </summary>
    private static int FinalIndex(int mode) => mode switch
    {
        1 or 2 => 3,
        3 or 4 => 4,
        5 or 6 => 5,
        7 or 8 => 6,
        _ => 3
    };

    /// <summary>
    /// Runs the rules over every B note of <paramref name="entry"/>. Returns one
    /// <see cref="InferredFlat"/> per B, including the Undecidable ones, ordered
    /// by note index. Empty when the melody holds no B at all.
    /// </summary>
    public static ImmutableArray<InferredFlat> Infer(
        CantusMelodyEntry entry, FlatInferenceOptions? options = null)
    {
        if (entry is null) throw new ArgumentNullException(nameof(entry));
        options ??= FlatInferenceOptions.Default;

        var degrees = entry.RelativeSteps;
        if (degrees.IsDefaultOrEmpty) return ImmutableArray<InferredFlat>.Empty;

        int final = FinalIndex(entry.Mode);
        int n = degrees.Length;

        // Absolute pitch indices once.
        var pitch = new int[n];
        for (int i = 0; i < n; i++) pitch[i] = degrees[i] + final;

        double modePrior = entry.Mode is >= 1 and <= 8
            ? options.ModePriorByMode[entry.Mode]
            : 0.0;

        return InferFromPitchIndices(pitch, modePrior, options);
    }

    /// <summary>
    /// The shared rule core (D236): runs the five singers' rules over a line
    /// given as absolute Volpiano pitch indices (letter = index mod 7). This is
    /// the SAME procedure the corpus front end above uses — the unified
    /// modal-color pass calls it for generated lines, so corpus inference and
    /// generation coloring can never drift apart. Returns one result per B
    /// note, Undecidable ones included, ordered by note index.
    /// </summary>
    public static ImmutableArray<InferredFlat> InferFromPitchIndices(
        ReadOnlySpan<int> pitch, double modePrior, FlatInferenceOptions options)
    {
        if (options is null) throw new ArgumentNullException(nameof(options));
        int n = pitch.Length;
        if (n == 0) return ImmutableArray<InferredFlat>.Empty;

        var results = ImmutableArray.CreateBuilder<InferredFlat>();
        for (int i = 0; i < n; i++)
        {
            if (Letter(pitch[i]) != LetterB) continue;

            var evidence = FlatEvidence.None;
            double score = 0;

            // Rule 1 — the direct tritone leap: an adjacent note is the F a
            // fourth below this very B (letter distance 3 downward).
            bool leap =
                (i > 0 && pitch[i - 1] == pitch[i] - 3) ||
                (i < n - 1 && pitch[i + 1] == pitch[i] - 3);
            if (leap && ((i > 0 && Letter(pitch[i - 1]) == LetterF) ||
                         (i < n - 1 && Letter(pitch[i + 1]) == LetterF)))
            {
                evidence |= FlatEvidence.TritoneLeap;
                score += options.TritoneLeapWeight;
            }

            // Window for rules 2 and 4.
            int lo = Math.Max(0, i - options.WindowNotes);
            int hi = Math.Min(n - 1, i + options.WindowNotes);

            // Rule 2 — the outlined tritone: the F a fourth below occurs in the
            // window (not necessarily adjacent).
            if (!evidence.HasFlag(FlatEvidence.TritoneLeap))
            {
                for (int k = lo; k <= hi; k++)
                {
                    if (k != i && pitch[k] == pitch[i] - 3)
                    {
                        evidence |= FlatEvidence.OutlinedTritone;
                        score += options.OutlinedTritoneWeight;
                        break;
                    }
                }
            }

            // Rule 3 — "una nota super la": a lone B as upper neighbor above A
            // (the note one letter below on BOTH sides).
            if (i > 0 && i < n - 1
                && pitch[i - 1] == pitch[i] - 1
                && pitch[i + 1] == pitch[i] - 1)
            {
                evidence |= FlatEvidence.UpperNeighborAboveLa;
                score += options.UpperNeighborWeight;
            }

            // Rule 4 — soft-hexachord context: every window note lies within the
            // hexachord span F (a fourth below the B) up to D (a third above),
            // the F itself is present, and the E above the B (the hard
            // hexachord's mi) is absent.
            bool inSpan = true, hasF = false, hasEAbove = false;
            for (int k = lo; k <= hi; k++)
            {
                if (pitch[k] < pitch[i] - 3 || pitch[k] > pitch[i] + 2) inSpan = false;
                if (pitch[k] == pitch[i] - 3 && Letter(pitch[k]) == LetterF) hasF = true;
                if (Letter(pitch[k]) == LetterE && pitch[k] > pitch[i]) hasEAbove = true;
            }
            if (inSpan && hasF && !hasEAbove)
            {
                evidence |= FlatEvidence.SoftHexachordContext;
                score += options.SoftHexachordWeight;
            }

            // Rule 5 — the mode prior (score always; evidence flag only when it
            // favors the flat).
            score += modePrior;
            if (modePrior > 0) evidence |= FlatEvidence.ModePrior;

            // D233: the leap shares Strong with the other figures — the
            // calibration refused it a privileged class.
            var cls =
                evidence.HasFlag(FlatEvidence.TritoneLeap)
                    || evidence.HasFlag(FlatEvidence.OutlinedTritone)
                    || evidence.HasFlag(FlatEvidence.UpperNeighborAboveLa) ? FlatInferenceClass.Strong
                : evidence.HasFlag(FlatEvidence.SoftHexachordContext)
                    || evidence.HasFlag(FlatEvidence.ModePrior) ? FlatInferenceClass.Contextual
                : FlatInferenceClass.Undecidable;

            results.Add(new InferredFlat(i, evidence, score, cls));
        }
        return results.ToImmutable();
    }
}
