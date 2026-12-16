using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Services.Generators.Counterpoint.Figures
{
    // ─────────────────────────────────────────────────────────────────────────
    // Ruling C32 Phase B (2026-08-09): statement matching — ONE implementation
    // shared by the engine's candidate pricing and the body-saturation
    // analyzer, so the thing being rewarded and the thing being measured can
    // never drift apart. A STATEMENT of a figure is an exact realization: the
    // figure's degree contour at some transposition on the mode's own scale,
    // and its duration sequence at a uniform factor of 1 or 2 (his §7b
    // answer: 2:1 augmentation admitted from the start) — the same identity
    // the corpus body-saturation measurement used (ISS-142, heuristics §12).
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>Statement matching over (pitch, duration) sequences.</summary>
    public static class FigureStatementMatcher
    {
        /// <summary>The admitted uniform rhythm factors (his §7b).</summary>
        private static readonly long[] RhythmFactors = { 1, 2 };

        /// <summary>The longest prefix of <paramref name="figure"/> that the
        /// LAST tones of <paramref name="sequence"/> realize (the sequence's
        /// final tone maps to the prefix's final tone): contour matched by
        /// degree steps on <paramref name="scale"/>, rhythm matched at one
        /// uniform factor. Returns the prefix length (2..ToneCount), or 0 when
        /// not even a two-tone prefix matches. A full-length return is a
        /// COMPLETED statement.</summary>
        public static int MatchedPrefixEndingAtLast(
            IReadOnlyList<(int Pitch, long Duration)> sequence,
            MelodicFigure figure, int[] scale)
        {
            int k = figure.ToneCount;
            for (int j = Math.Min(k, sequence.Count); j >= 2; j--)
            {
                if (Matches(sequence, sequence.Count - j, j, figure, scale)) return j;
            }
            return 0;
        }

        /// <summary>Whether <paramref name="sequence"/>'s tones at
        /// [<paramref name="start"/>, start + <paramref name="length"/>) realize
        /// the first <paramref name="length"/> tones of the figure.</summary>
        public static bool Matches(
            IReadOnlyList<(int Pitch, long Duration)> sequence,
            int start, int length, MelodicFigure figure, int[] scale)
        {
            if (length < 2 || length > figure.ToneCount) return false;
            if (start < 0 || start + length > sequence.Count) return false;

            for (int i = 0; i < length; i++)
                if (!InScale(sequence[start + i].Pitch, scale)) return false;

            for (int i = 1; i < length; i++)
            {
                int step = DegreeOf(sequence[start + i].Pitch, scale)
                         - DegreeOf(sequence[start + i - 1].Pitch, scale);
                if (step != figure.DegreeContour[i - 1]) return false;
            }

            foreach (long f in RhythmFactors)
            {
                bool ok = true;
                for (int i = 0; i < length && ok; i++)
                    if (sequence[start + i].Duration != figure.CanonicalDurations[i] * f) ok = false;
                if (ok) return true;
            }
            return false;
        }

        public static bool InScale(int pitch, int[] scale)
            => Array.IndexOf(scale, ((pitch % 12) + 12) % 12) >= 0;

        public static int DegreeOf(int pitch, int[] scale)
        {
            int pc = ((pitch % 12) + 12) % 12;
            int oct = (pitch - pc) / 12;
            return oct * scale.Length + Array.IndexOf(scale, pc);
        }

        /// <summary>The mode's scale as sorted pitch classes, or null when the
        /// mode cannot carry degree arithmetic (fewer than 5 classes).</summary>
        public static int[]? ScaleOf(ModeContext mode)
        {
            if (mode.PitchClasses.IsDefaultOrEmpty) return null;
            int[] scale = mode.PitchClasses
                .Select(pc => ((pc % 12) + 12) % 12).Distinct().OrderBy(x => x).ToArray();
            return scale.Length < 5 ? null : scale;
        }
    }

    /// <summary>The Phase B gate's number (plan §5, gated against the corpus
    /// §12 band): how much of the generated BODY lies inside completed
    /// statements. Body = each phrase's tones minus the entry zone (the span
    /// of its first 4 given notes) and the cadence zone (its last 2) — the
    /// corpus measurement's own definition, adopted so the two numbers stay
    /// commensurable.</summary>
    public sealed record BodySaturationReport(
        int BodyTones,
        int CoveredBodyTones,
        int CompletedStatements)
    {
        public double Share => BodyTones == 0 ? 0.0 : (double)CoveredBodyTones / BodyTones;
    }

    /// <summary>Measures body saturation over solved florid voices.</summary>
    public static class FigureStatementAnalyzer
    {
        public static BodySaturationReport Measure(
            IReadOnlyList<IReadOnlyList<VoiceEvent>> floridVoices,
            FigureVocabulary vocabulary,
            IReadOnlyList<VoiceEvent> cf,
            IReadOnlyList<(ulong Start, ulong End)> phrases,
            ModeContext mode)
        {
            var scale = FigureStatementMatcher.ScaleOf(mode);
            if (scale is null || vocabulary.Figures.Count == 0 || cf.Count == 0)
                return new BodySaturationReport(0, 0, 0);

            // The body chronon spans, per phrase: from the start of the 5th
            // given note to the start of the (last−1)th — the §12 zone bounds.
            int PhraseOf(long start)
            {
                int p = 0;
                for (int i = 0; i < phrases.Count; i++)
                    if (phrases[i].Start <= (ulong)start) p = i; else break;
                return p;
            }
            int phraseCount = Math.Max(1, phrases.Count);
            var firstOf = new int[phraseCount];
            var lastOf = new int[phraseCount];
            for (int p = 0; p < phraseCount; p++) { firstOf[p] = -1; lastOf[p] = -1; }
            for (int g = 0; g < cf.Count; g++)
            {
                int p = PhraseOf(cf[g].StartChronons);
                if (firstOf[p] < 0) firstOf[p] = g;
                lastOf[p] = g;
            }
            var bodySpans = new List<(long Start, long End, int Phrase)>();
            for (int p = 0; p < phraseCount; p++)
            {
                if (firstOf[p] < 0) continue;
                int bodyFirst = firstOf[p] + 4, bodyLast = lastOf[p] - 2;
                if (bodyFirst > bodyLast) continue;
                bodySpans.Add((cf[bodyFirst].StartChronons,
                    cf[bodyLast].StartChronons + cf[bodyLast].LengthChronons, p));
            }

            (bool InBody, int Phrase) Classify(long start)
            {
                foreach (var s in bodySpans)
                    if (start >= s.Start && start < s.End) return (true, s.Phrase);
                return (false, -1);
            }

            int bodyTones = 0, covered = 0, statements = 0;
            foreach (var voice in floridVoices)
            {
                var tones = voice.OrderBy(e => e.StartChronons).ToList();
                var seq = tones.Select(e => (e.Pitch, e.LengthChronons)).ToList();
                var isCovered = new bool[tones.Count];

                // Statements never span the voice's own rests (C26: silence
                // breaks the line) — split into contiguous runs.
                int runStart = 0;
                for (int i = 0; i <= tones.Count; i++)
                {
                    bool breaks = i == tones.Count
                        || (i > 0 && tones[i - 1].StartChronons + tones[i - 1].LengthChronons
                            != tones[i].StartChronons);
                    if (!breaks) continue;

                    for (int s = runStart; s < i; s++)
                    {
                        int phrase = PhraseOf(tones[s].StartChronons);
                        foreach (var fig in vocabulary.FiguresForPhrase(phrase))
                        {
                            int k = fig.ToneCount;
                            if (s + k > i) continue;
                            if (!FigureStatementMatcher.Matches(seq, s, k, fig, scale)) continue;
                            statements++;
                            for (int t = s; t < s + k; t++) isCovered[t] = true;
                        }
                    }
                    runStart = i;
                }

                for (int t = 0; t < tones.Count; t++)
                {
                    if (!Classify(tones[t].StartChronons).InBody) continue;
                    bodyTones++;
                    if (isCovered[t]) covered++;
                }
            }
            return new BodySaturationReport(bodyTones, covered, statements);
        }
    }
}
