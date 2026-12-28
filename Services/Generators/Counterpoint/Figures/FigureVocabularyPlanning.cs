using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Services.Generators.Counterpoint.Figures
{
    // ─────────────────────────────────────────────────────────────────────────
    // The per-piece figure vocabulary, Phase A (ruling C32, 2026-08-08; plan in
    // Design, etc/FIGURE_VOCABULARY_AND_LINE_SHAPE_PLAN.md).
    //
    // The vocabulary is the piece's own melodic stock: a small set of figures
    // extracted from the piece's cantus firmus BEFORE the joint voice search
    // runs, from which — in the later phases — every voice's line draws its
    // recurring material. Phase A only makes the vocabulary EXIST and be
    // VISIBLE (Inspector lines); nothing reads it yet, so every output is
    // byte-identical to the pre-Phase-A build.
    //
    // The planner is a PURE function of (chant, phrases, mode, options, seed)
    // — no search state, no UI (ruling D78). Figures are degree contours in
    // the MODE'S OWN scale (the same II.13.E discipline the imitation planner
    // uses), so a later statement at a degree offset re-sings the contour on
    // the mode's degrees, adjusting itself the way a tonal answer does.
    //
    // The named structural simplification (C32 §4, his sign-off): the
    // vocabulary is fixed before the search and never adapted during it — a
    // figure that proves contrapuntally awkward is stated less, never
    // reshaped.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>What part of its source phrase a figure derives from.
    /// Values are persisted in the D124 note-role record (the counterpoint
    /// payload view encodes them): append-only, never renumber.</summary>
    public enum FigureKind
    {
        /// <summary>The phrase head — the same soggetto the imitation planner
        /// states at the phrase's point of imitation.</summary>
        Soggetto = 0,
        /// <summary>The soggetto's opening tones.</summary>
        HeadCell = 1,
        /// <summary>The soggetto's closing tones.</summary>
        TailCell = 2,
        /// <summary>A salient stretch of the phrase's interior (his §7a
        /// answer, 2026-08-08: interior segments are admitted).</summary>
        InteriorSegment = 3,
    }

    /// <summary>
    /// One figure of the piece's vocabulary: a degree contour in the mode's
    /// own scale plus a rhythm, 2–6 tones. Identity for statement matching
    /// (Phase B) is (contour, rhythm), with exact 2:1 augmentation admitted
    /// as the same figure (his §7b answer) — the same identity the corpus
    /// body-saturation measurement used (§12, ISS-142).
    /// <paramref name="DegreeContour"/> holds the SIGNED DEGREE STEPS between
    /// successive tones (length = tone count − 1); <paramref name="CanonicalDurations"/>
    /// the chronon lengths, one per tone — the SOURCE TONES' OWN durations,
    /// which the C12 amendment (2026-08-09, the proportional cantus) made
    /// real rhythm: the chant arrives with its profile scaled to practice
    /// values, so a figure carries the rhythm it actually sounds with.
    /// <paramref name="FirstGivenIndex"/> is the chant given note the
    /// figure's first tone derives from (absolute index).
    /// </summary>
    public sealed record MelodicFigure(
        string Name,
        FigureKind Kind,
        int Phrase,
        IReadOnlyList<int> DegreeContour,
        IReadOnlyList<long> CanonicalDurations,
        int FirstGivenIndex)
    {
        public int ToneCount => DegreeContour.Count + 1;

        /// <summary>The contour as a compact readable string, e.g. "+1,-2,+1"
        /// — the form the Inspector lines and the tests read.</summary>
        public string ContourText =>
            string.Join(",", DegreeContour.Select(d => d >= 0 ? $"+{d}" : d.ToString()));
    }

    /// <summary>
    /// The piece's whole vocabulary. <paramref name="HeadFigureIndex"/> marks
    /// the FIRST phrase's soggetto as the piece-wide head figure (statable in
    /// any phrase — the corpus's cyclic head-motive practice at single-piece
    /// scale); −1 when the first phrase yielded no soggetto.
    /// </summary>
    public sealed record FigureVocabulary(
        IReadOnlyList<MelodicFigure> Figures,
        int HeadFigureIndex)
    {
        /// <summary>The figures statable in phrase <paramref name="p"/>: the
        /// phrase's own figures plus the piece's head figure.</summary>
        public IEnumerable<MelodicFigure> FiguresForPhrase(int p)
        {
            for (int i = 0; i < Figures.Count; i++)
                if (Figures[i].Phrase == p || i == HeadFigureIndex)
                    yield return Figures[i];
        }
    }

    /// <summary>The planner's user-facing values — practice-supported
    /// defaults, all data (ruling C20.6, the playground philosophy). The
    /// soggetto tone count is the agent's own (ruling C208: the composer hands
    /// it over), so the exposition and the vocabulary state the SAME object.</summary>
    public sealed record FigureVocabularyOptions(
        bool PlanVocabulary = true,
        int SoggettoToneCount = 4,
        // Cells are the soggetto's first/last tones — corpus §12 found the
        // 2-tone level near-saturated, so cells hold 3.
        int CellToneCount = 3,
        // His §7a answer: interior segments admitted. One per phrase keeps
        // the stock small (the closed-stock reading the §12 "top5" band
        // approximates); the tone count sits in the informative n=4–6 band.
        int InteriorSegmentsPerPhrase = 1,
        int InteriorSegmentToneCount = 4,
        // Aligned with the imitation planner: a phrase too short for a point
        // of imitation contributes no figures either.
        int MinPhraseGivenNotes = 8,
        // Ruling C42.4 (2026-08-11), for the free-fabric SOURCE vocabulary:
        // "I'd lower the minimum length for soggetto to five notes
        // occasionally dipping to four." A phrase under MinPhraseGivenNotes
        // but at least DipMinPhraseGivenNotes long is admitted when a seeded
        // draw falls under DipAdmissionRate — deterministic per (seed,
        // phrase). 0 = off, the PracticeDefault: the chant-clocked mode keeps
        // its eight-note minimum (C39.3) and its outputs are untouched.
        int DipMinPhraseGivenNotes = 0,
        double DipAdmissionRate = 0.0)
    {
        public static FigureVocabularyOptions PracticeDefault { get; } = new();
    }

    /// <summary>Builds the per-piece figure vocabulary (deterministic; the
    /// seed feeds only the C42.4 short-phrase admission draw — with the dip
    /// options off, every decision is forced and the seed is unread).</summary>
    public static class FigureVocabularyPlanner
    {
        private static readonly long Semibreve =
            checked((long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE);

        public static FigureVocabulary Plan(
            IReadOnlyList<VoiceEvent> cf,
            IReadOnlyList<(ulong Start, ulong End)> phrases,
            ModeContext mode,
            FigureVocabularyOptions options,
            long seed)
        {
            if (cf is null) throw new ArgumentNullException(nameof(cf));
            if (phrases is null) throw new ArgumentNullException(nameof(phrases));
            var empty = new FigureVocabulary(Array.Empty<MelodicFigure>(), -1);
            if (!options.PlanVocabulary || cf.Count == 0) return empty;

            if (mode.PitchClasses.IsDefaultOrEmpty) return empty;
            int[] scale = mode.PitchClasses
                .Select(pc => ((pc % 12) + 12) % 12).Distinct().OrderBy(x => x).ToArray();
            if (scale.Length < 5) return empty;

            // Phrase mapping — the imitation planner's reading exactly.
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

            var figures = new List<MelodicFigure>();
            int headFigureIndex = -1;

            for (int p = 0; p < phraseCount; p++)
            {
                int gFirst = firstOf[p], gLast = lastOf[p];
                if (gFirst < 0) continue;
                int givenCount = gLast - gFirst + 1;
                if (givenCount < options.MinPhraseGivenNotes)
                {
                    // C42.4: "occasionally dipping to four" — a phrase between
                    // the dip minimum and the standing minimum is admitted on
                    // a seeded per-phrase draw at the dip rate.
                    bool dips = options.DipMinPhraseGivenNotes > 0
                        && givenCount >= options.DipMinPhraseGivenNotes
                        && DipDraw(seed, p) < options.DipAdmissionRate;
                    if (!dips) continue;
                }

                // Per-phrase dedup: a figure whose contour repeats an
                // already-admitted same-phrase figure's adds nothing to the
                // stock (the canonical rhythms differ only with tone count).
                var phraseContours = new HashSet<string>();

                bool Admit(MelodicFigure fig)
                {
                    if (fig.DegreeContour.All(d => d == 0)) return false; // contourless
                    if (!phraseContours.Add(fig.ContourText + "#" + fig.ToneCount)) return false;
                    figures.Add(fig);
                    return true;
                }

                // The soggetto: the phrase head, truncated at the first tone
                // outside the mode's scale — the imitation planner's soggetto
                // derivation exactly, so the two state the same object. Its
                // rhythm is the source tones' own (the proportional cantus).
                var soggettoTones = HeadTones(cf, scale, gFirst, gLast, options.SoggettoToneCount);
                if (soggettoTones.Count >= 2)
                {
                    var soggetto = new MelodicFigure(
                        $"P{p + 1} soggetto", FigureKind.Soggetto, p,
                        Contour(soggettoTones, scale), Durations(soggettoTones), gFirst);
                    if (Admit(soggetto) && p == 0) headFigureIndex = figures.Count - 1;

                    // The cells: the soggetto's opening and closing tones.
                    // Only meaningful when strictly shorter than the soggetto.
                    int cell = Math.Min(options.CellToneCount, soggettoTones.Count - 1);
                    if (cell >= 2)
                    {
                        var headCell = soggettoTones.Take(cell).ToList();
                        var tailCell = soggettoTones.Skip(soggettoTones.Count - cell).ToList();
                        Admit(new MelodicFigure(
                            $"P{p + 1} head cell", FigureKind.HeadCell, p,
                            Contour(headCell, scale), Durations(headCell), gFirst));
                        Admit(new MelodicFigure(
                            $"P{p + 1} tail cell", FigureKind.TailCell, p,
                            Contour(tailCell, scale), Durations(tailCell),
                            gFirst + soggettoTones.Count - cell));
                    }
                }

                // Interior segments (his §7a answer): salient stretches of the
                // phrase BODY — after the soggetto's tones, before the cadence
                // zone (the cadence planner owns the last three given notes;
                // the imitation planner's cadenceStart = gLast − 2 is the same
                // bound). The semibreve-normalized chant carries no rhythmic
                // contrast, so salience here is MELODIC ([DESIGNER], flagged
                // for his tuning): leaps, contour turns, and touching the
                // phrase's registral extremes score; contourless windows are
                // excluded; chosen windows are disjoint; ties fall to the
                // earliest window — fully deterministic.
                int bodyStart = gFirst + Math.Max(2, soggettoTones.Count);
                int cadenceStart = gLast - 2;
                AdmitInteriorSegments(cf, scale, p, bodyStart, cadenceStart, options, Admit);
            }

            return new FigureVocabulary(figures, headFigureIndex);
        }

        /// <summary>One concise Inspector line per phrase carrying its
        /// figures, plus a header — the Phase A visibility the C32 plan
        /// gates on. Pure formatting; the caller logs the lines.</summary>
        public static IReadOnlyList<string> DescribeByPhrase(FigureVocabulary vocabulary)
        {
            var lines = new List<string>();
            if (vocabulary.Figures.Count == 0)
            {
                lines.Add("Figure vocabulary: empty (no phrase long enough, or no modal scale).");
                return lines;
            }
            string head = vocabulary.HeadFigureIndex >= 0
                ? $"; head figure = {vocabulary.Figures[vocabulary.HeadFigureIndex].Name} (statable in every phrase)"
                : string.Empty;
            lines.Add($"Figure vocabulary: {vocabulary.Figures.Count} figure(s){head}.");
            foreach (var byPhrase in vocabulary.Figures.GroupBy(f => f.Phrase).OrderBy(g => g.Key))
            {
                string entries = string.Join(" · ", byPhrase.Select(f =>
                    $"{KindLabel(f.Kind)}@g{f.FirstGivenIndex + 1}[{f.ContourText}]"));
                lines.Add($"P{byPhrase.Key + 1}: {entries}");
            }
            return lines;
        }

        private static string KindLabel(FigureKind kind) => kind switch
        {
            FigureKind.Soggetto => "soggetto",
            FigureKind.HeadCell => "head",
            FigureKind.TailCell => "tail",
            _ => "interior",
        };

        // ── Derivation pieces ────────────────────────────────────────────────

        /// <summary>The SLOT length of chant tone <paramref name="g"/>: to the
        /// next tone's start inside the phrase, so a C15 word-breath rest is
        /// folded back into its tone (a breath is prosody, not figure
        /// identity — a raw 3.5-minim breath-shortened sounding length would
        /// make the figure unrealizable by any free voice). Phrase-final
        /// tones keep their own length.</summary>
        private static long SlotDuration(IReadOnlyList<VoiceEvent> cf, int g, int gLast)
            => g < gLast
                ? cf[g + 1].StartChronons - cf[g].StartChronons
                : cf[g].LengthChronons;

        /// <summary>The phrase head's tones (pitch + slot duration), truncated
        /// at the first tone outside the mode's scale (a union-inflected tone
        /// has no single degree to transpose on) — the imitation planner's
        /// rule.</summary>
        private static List<(int Pitch, long Duration)> HeadTones(
            IReadOnlyList<VoiceEvent> cf, int[] scale, int gFirst, int gLast, int count)
        {
            int k = Math.Min(Math.Max(2, count), gLast - gFirst + 1);
            var tones = new List<(int, long)>(k);
            for (int i = 0; i < k; i++)
            {
                int pitch = cf[gFirst + i].Pitch;
                if (Array.IndexOf(scale, ((pitch % 12) + 12) % 12) < 0) break;
                tones.Add((pitch, SlotDuration(cf, gFirst + i, gLast)));
            }
            return tones;
        }

        private static IReadOnlyList<int> Contour(
            IReadOnlyList<(int Pitch, long Duration)> tones, int[] scale)
        {
            var steps = new int[tones.Count - 1];
            for (int i = 1; i < tones.Count; i++)
                steps[i - 1] = DegreeOf(tones[i].Pitch, scale) - DegreeOf(tones[i - 1].Pitch, scale);
            return steps;
        }

        /// <summary>The figure's CANONICAL rhythm: the source slot durations,
        /// halved until the longest is at most a semibreve. The chant's own
        /// presentation is then exactly the factor-2 augmentation the
        /// statement identity already admits (his §7b), and a free voice can
        /// state the figure at factor 1 in singable values — a chant phrase
        /// opening on a breve would otherwise make its soggetto unrealizable
        /// by any free voice ([DESIGNER], from the first Phase B gate's ~0%
        /// finding).</summary>
        private static IReadOnlyList<long> Durations(
            IReadOnlyList<(int Pitch, long Duration)> tones)
        {
            var durations = tones.Select(t => t.Duration).ToArray();
            while (durations.Max() > Semibreve && durations.All(d => d % 2 == 0))
                for (int i = 0; i < durations.Length; i++) durations[i] /= 2;
            return durations;
        }

        private static void AdmitInteriorSegments(
            IReadOnlyList<VoiceEvent> cf, int[] scale, int phrase,
            int bodyStart, int cadenceStart, FigureVocabularyOptions options,
            Func<MelodicFigure, bool> admit)
        {
            int n = Math.Max(2, options.InteriorSegmentToneCount);
            if (options.InteriorSegmentsPerPhrase <= 0) return;
            if (cadenceStart - bodyStart < n) return;

            // Phrase extremes over the body, for the extreme-touch score; the
            // body's PREVAILING duration (most common; ties to the shorter),
            // for the rhythm-contrast score — his salience criterion applied
            // inside the cantus, possible since the C12 amendment gave the
            // chant its rhythm back.
            int gLast = cadenceStart + 2;
            int lo = int.MaxValue, hi = int.MinValue;
            var durationCounts = new Dictionary<long, int>();
            for (int g = bodyStart; g < cadenceStart; g++)
            {
                lo = Math.Min(lo, cf[g].Pitch);
                hi = Math.Max(hi, cf[g].Pitch);
                long d = SlotDuration(cf, g, gLast);
                durationCounts[d] = durationCounts.TryGetValue(d, out int c) ? c + 1 : 1;
            }
            long prevailing = durationCounts
                .OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key)
                .First().Key;

            var candidates = new List<(int Start, int Score, MelodicFigure Fig)>();
            for (int g0 = bodyStart; g0 + n <= cadenceStart; g0++)
            {
                var tones = new List<(int Pitch, long Duration)>(n);
                for (int i = 0; i < n; i++)
                {
                    int pitch = cf[g0 + i].Pitch;
                    if (Array.IndexOf(scale, ((pitch % 12) + 12) % 12) < 0) { tones.Clear(); break; }
                    tones.Add((pitch, SlotDuration(cf, g0 + i, gLast)));
                }
                if (tones.Count < n) continue;
                var contour = Contour(tones, scale);
                if (contour.All(d => d == 0)) continue;

                int score = 0;
                for (int i = 0; i < contour.Count; i++)
                {
                    if (Math.Abs(contour[i]) >= 2) score += 2;              // a leap
                    if (i > 0 && Math.Sign(contour[i]) != 0
                        && Math.Sign(contour[i - 1]) != 0
                        && Math.Sign(contour[i]) != Math.Sign(contour[i - 1])) score += 1; // a turn
                }
                if (tones.Any(t => t.Pitch == hi) || tones.Any(t => t.Pitch == lo))
                    score += 1;                                             // touches an extreme
                // Rhythmic departure from the prevailing motion ([DESIGNER],
                // his criterion): each tone whose duration differs from the
                // body's prevailing value scores.
                score += tones.Count(t => t.Duration != prevailing);

                candidates.Add((g0, score, new MelodicFigure(
                    $"P{phrase + 1} interior", FigureKind.InteriorSegment, phrase,
                    contour, Durations(tones), g0)));
            }

            // Highest score first; earliest on a tie; chosen windows disjoint.
            var taken = new List<(int Start, int End)>();
            foreach (var c in candidates.OrderByDescending(c => c.Score).ThenBy(c => c.Start))
            {
                if (taken.Count >= options.InteriorSegmentsPerPhrase) break;
                if (taken.Any(t => c.Start < t.End && c.Start + n > t.Start)) continue;
                if (admit(c.Fig)) taken.Add((c.Start, c.Start + n));
            }
        }

        private static int DegreeOf(int pitch, int[] scale)
        {
            int pc = ((pitch % 12) + 12) % 12;
            int oct = (pitch - pc) / 12;
            return oct * scale.Length + Array.IndexOf(scale, pc);
        }

        /// <summary>The C42.4 short-phrase admission draw in [0, 1) —
        /// SplitMix64 finalization over (seed, phrase), the FormPlanner's
        /// pattern; no framework RNG, so the value never drifts between
        /// runtimes.</summary>
        private static double DipDraw(long seed, int phrase)
        {
            ulong z = (ulong)seed + 0x9E3779B97F4A7C15UL * (ulong)(phrase + 1);
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            z ^= z >> 31;
            return (z >> 11) * (1.0 / (1UL << 53));
        }
    }
}
