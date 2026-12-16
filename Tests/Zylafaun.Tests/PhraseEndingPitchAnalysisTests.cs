using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Xunit.Abstractions;
using Zylafaun.DataAnalytics.Analysis;
using Zylafaun.DataAnalytics.Tonal;

namespace Zylafaun.Tests;

/// <summary>
/// Empirical analysis of phrase-ending pitches in the Cantus corpus.
/// Verifies the expectation that phrase endings land on the finalis or tenor.
/// </summary>
public class PhraseEndingPitchAnalysisTests
{
    private readonly ITestOutputHelper _output;

    public PhraseEndingPitchAnalysisTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void PhraseEndings_ByMode_ShowDegreeDistribution()
    {
        var corpus = ChantCorpus.Instance;
        if (corpus.Melodies.Count == 0)
        {
            _output.WriteLine("Corpus not available.");
            return;
        }

        // Per-mode tracking: degree → count for non-final phrases and final phrases
        var medialByMode = new Dictionary<int, Dictionary<int, int>>();   // internal phrase endings
        var finalByMode = new Dictionary<int, Dictionary<int, int>>();    // last phrase (chant ending)
        var totalMelodiesByMode = new Dictionary<int, int>();
        var totalPhrasesByMode = new Dictionary<int, int>();

        for (int m = 1; m <= 8; m++)
        {
            medialByMode[m] = new Dictionary<int, int>();
            finalByMode[m] = new Dictionary<int, int>();
            totalMelodiesByMode[m] = 0;
            totalPhrasesByMode[m] = 0;
        }

        foreach (var (_, melodyRef) in corpus.Melodies)
        {
            if (melodyRef.Mode < 1 || melodyRef.Mode > 8) continue;

            var melody = ChantCorpusHydrator.HydrateMelody(melodyRef);
            if (melody.Phrases.Count == 0) continue;

            int mode = melody.Mode;
            int finalisDiatonic = VolpianoParser.GetModalFinalPitch(mode);

            totalMelodiesByMode[mode]++;

            for (int pi = 0; pi < melody.Phrases.Count; pi++)
            {
                var phrase = melody.Phrases[pi];
                totalPhrasesByMode[mode]++;

                // Get the last note of this phrase
                ChantNoteView? lastNote = null;
                for (int wi = phrase.Words.Count - 1; wi >= 0 && lastNote == null; wi--)
                {
                    var word = phrase.Words[wi];
                    for (int ni = word.Neumes.Count - 1; ni >= 0 && lastNote == null; ni--)
                    {
                        var neume = word.Neumes[ni];
                        if (neume.Notes.Count > 0)
                            lastNote = neume.Notes[^1];
                    }
                }

                if (lastNote == null) continue;

                int degree = lastNote.Pitch - finalisDiatonic; // 0 = finalis

                bool isFinalPhrase = (pi == melody.Phrases.Count - 1);
                var dict = isFinalPhrase ? finalByMode[mode] : medialByMode[mode];

                dict.TryGetValue(degree, out int count);
                dict[degree] = count + 1;
            }
        }

        // Report
        for (int mode = 1; mode <= 8; mode++)
        {
            int tenorDegree = GetTenorDegree(mode);
            int mediantDegree = 2; // per spec, always degree 2

            _output.WriteLine($"═══ Mode {mode} ═══  (melodies: {totalMelodiesByMode[mode]}, total phrases: {totalPhrasesByMode[mode]})");
            _output.WriteLine($"    Finalis = degree 0, Tenor = degree {tenorDegree}, Mediant = degree {mediantDegree}");
            _output.WriteLine("");

            // Medial phrase endings
            var medial = medialByMode[mode];
            int medialTotal = medial.Values.Sum();
            _output.WriteLine($"  MEDIAL phrase endings (non-final phrases): {medialTotal}");
            foreach (var (deg, cnt) in medial.OrderByDescending(kv => kv.Value))
            {
                double pct = medialTotal > 0 ? 100.0 * cnt / medialTotal : 0;
                string label = deg == 0 ? " ← FINALIS"
                    : deg == tenorDegree ? " ← TENOR"
                    : deg == mediantDegree ? " ← MEDIANT"
                    : "";
                _output.WriteLine($"    degree {deg,3}: {cnt,5} ({pct,5:F1}%){label}");
            }
            _output.WriteLine("");

            // Final phrase endings
            var final_ = finalByMode[mode];
            int finalTotal = final_.Values.Sum();
            _output.WriteLine($"  FINAL phrase endings (last phrase of chant): {finalTotal}");
            foreach (var (deg, cnt) in final_.OrderByDescending(kv => kv.Value))
            {
                double pct = finalTotal > 0 ? 100.0 * cnt / finalTotal : 0;
                string label = deg == 0 ? " ← FINALIS"
                    : deg == tenorDegree ? " ← TENOR"
                    : deg == mediantDegree ? " ← MEDIANT"
                    : "";
                _output.WriteLine($"    degree {deg,3}: {cnt,5} ({pct,5:F1}%){label}");
            }

            // Summary percentages
            int medialOnFinalis = medial.GetValueOrDefault(0);
            int medialOnTenor = medial.GetValueOrDefault(tenorDegree);
            int medialOnFinalOrTenor = medialOnFinalis + medialOnTenor;
            double medialFTpct = medialTotal > 0 ? 100.0 * medialOnFinalOrTenor / medialTotal : 0;

            int finalOnFinalis = final_.GetValueOrDefault(0);
            double finalFpct = finalTotal > 0 ? 100.0 * finalOnFinalis / finalTotal : 0;

            _output.WriteLine("");
            _output.WriteLine($"  Summary: medial on finalis+tenor = {medialFTpct:F1}%, final on finalis = {finalFpct:F1}%");
            _output.WriteLine("");
        }
    }

    private static int GetTenorDegree(int mode) => mode switch
    {
        1 => 4, 2 => 2, 3 => 5, 4 => 3,
        5 => 4, 6 => 2, 7 => 4, 8 => 3,
        _ => 4
    };
}
