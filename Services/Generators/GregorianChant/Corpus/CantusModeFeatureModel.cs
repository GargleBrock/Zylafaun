using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace Zylafaun.Services.Generators.GregorianChant.Corpus
{
    public sealed record CantusModeFeatureModel(
        int Mode,
        int SampleCount,
        int AmbitusLowRelative,
        int AmbitusHighRelative,
        int DominantRelative,
        double DominantPresenceRate,
        double FinalRepeatRate,
        IReadOnlyDictionary<int, double> DegreeFrequency)
    {
        public bool IsUsable => SampleCount > 0;
        public bool IsAuthentic => Mode % 2 == 1;
    }

    public static class CantusModeFeatureModelBuilder
    {
        public static IReadOnlyDictionary<int, CantusModeFeatureModel> Build(CantusMelodyCorpus corpus)
        {
            if (corpus == null) throw new ArgumentNullException(nameof(corpus));

            var stats = CantusModeStatisticsExtractor.Compute(corpus);
            var dict = new Dictionary<int, CantusModeFeatureModel>();

            for (int mode = 1; mode <= 8; mode++)
            {
                if (!stats.TryGetValue(mode, out var s))
                    continue;

                // Estimate per-melody rates.
                int total = 0;
                int dominantPresent = 0;
                int finalRepeat = 0;

                foreach (var m in corpus.Melodies.Where(m => m.Mode == mode))
                {
                    var pitches = CantusPitchExtractor.ExpandToPitchIndices(m.Raw);
                    if (pitches.Count == 0) continue;

                    total++;

                    int final = pitches[^1];
                    if (pitches.Count >= 2 && pitches[^2] == final)
                        finalRepeat++;

                    if (s.DominantRelative != 0)
                    {
                        int domAbs = final + s.DominantRelative;
                        if (pitches.Contains(domAbs))
                            dominantPresent++;
                    }
                }

                double domRate = total == 0 ? 0.0 : dominantPresent / (double)total;
                double finalRepeatRate = total == 0 ? 0.0 : finalRepeat / (double)total;

                dict[mode] = new CantusModeFeatureModel(
                    Mode: mode,
                    SampleCount: s.MelodyCount,
                    AmbitusLowRelative: s.AmbitusLowRelative,
                    AmbitusHighRelative: s.AmbitusHighRelative,
                    DominantRelative: s.DominantRelative,
                    DominantPresenceRate: domRate,
                    FinalRepeatRate: finalRepeatRate,
                    DegreeFrequency: s.DegreeFrequency);
            }

            return dict;
        }
    }
}
