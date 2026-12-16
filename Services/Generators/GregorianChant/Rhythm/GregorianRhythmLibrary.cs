using System;
using System.Collections.Immutable;
using System.Linq;

namespace Zylafaun.Services.Generators.GregorianChant.Rhythm
{
    public static class GregorianRhythmLibrary
    {
        // Initial curated set (hand-authored). Source stays explicit/auditable.
        public static readonly ImmutableArray<GregorianRhythmTemplate> Templates =
        [
            // SHORT (4-6) - syllabic
            new("syll-4-final-even", "Syllabic 4 (final, even)", "HandAuthored:v0", RhythmCadenceKind.Final, RhythmDensity.Syllabic, 4, 4, [1,1,1,2]),
            new("syll-5-final-ramp", "Syllabic 5 (final, ramp)", "HandAuthored:v0", RhythmCadenceKind.Final, RhythmDensity.Syllabic, 5, 5, [1,1,1,2,2]),
            new("syll-6-medial-even", "Syllabic 6 (medial, even)", "HandAuthored:v0", RhythmCadenceKind.Medial, RhythmDensity.Syllabic, 6, 6, [1,1,1,1,1,2]),
            new("syll-6-final-ramp", "Syllabic 6 (final, ramp)", "HandAuthored:v0", RhythmCadenceKind.Final, RhythmDensity.Syllabic, 6, 6, [1,1,1,1,2,2]),

            // MEDIUM (7-9) - syllabic
            new("syll-8-medial-even", "Syllabic 8 (medial, even)", "HandAuthored:v0", RhythmCadenceKind.Medial, RhythmDensity.Syllabic, 8, 8, [1,1,1,1,1,1,1,2]),
            new("syll-8-final-cadence", "Syllabic 8 (final, cadence)", "HandAuthored:v0", RhythmCadenceKind.Final, RhythmDensity.Syllabic, 8, 8, [1,1,1,1,1,1,2,3]),
            new("syll-9-final-ramp", "Syllabic 9 (final, ramp)", "HandAuthored:v0", RhythmCadenceKind.Final, RhythmDensity.Syllabic, 9, 9, [1,1,1,1,1,1,1,2,3]),

            // MEDIUM (7-9) - neumatic-ish
            new("neu-8-medial-swell", "Neumatic-ish 8 (medial swell)", "HandAuthored:v0", RhythmCadenceKind.Medial, RhythmDensity.Neumaticish, 8, 8, [1,1,2,1,1,2,1,2]),
            new("neu-9-final-swell", "Neumatic-ish 9 (final swell)", "HandAuthored:v0", RhythmCadenceKind.Final, RhythmDensity.Neumaticish, 9, 9, [1,1,1,2,1,1,2,2,3]),

            // LONG (10-14) - syllabic
            new("syll-10-medial-even", "Syllabic 10 (medial, even)", "HandAuthored:v0", RhythmCadenceKind.Medial, RhythmDensity.Syllabic, 10, 10, [1,1,1,1,1,1,1,1,1,2]),
            new("syll-10-final-cadence", "Syllabic 10 (final, cadence)", "HandAuthored:v0", RhythmCadenceKind.Final, RhythmDensity.Syllabic, 10, 10, [1,1,1,1,1,1,1,1,2,3]),
            new("syll-12-final-ramp", "Syllabic 12 (final, ramp)", "HandAuthored:v0", RhythmCadenceKind.Final, RhythmDensity.Syllabic, 12, 12, [1,1,1,1,1,1,1,1,1,2,2,3]),
            new("syll-14-final-ramp", "Syllabic 14 (final, ramp)", "HandAuthored:v0", RhythmCadenceKind.Final, RhythmDensity.Syllabic, 14, 14, [1,1,1,1,1,1,1,1,1,1,2,2,2,3]),

            // LONG (10-14) - neumatic-ish
            new("neu-10-final-ramp", "Neumatic-ish 10 (final, ramp)", "HandAuthored:v0", RhythmCadenceKind.Final, RhythmDensity.Neumaticish, 10, 10, [1,1,1,1,1,2,1,2,2,3]),
            new("neu-12-final-swell", "Neumatic-ish 12 (final swell)", "HandAuthored:v0", RhythmCadenceKind.Final, RhythmDensity.Neumaticish, 12, 12, [1,1,2,1,1,2,1,1,2,2,2,3]),

            // VERY LONG (15-20) - recitation-heavy syllabic defaults
            new("syll-16-final-recite", "Syllabic 16 (final, recite)", "HandAuthored:v0", RhythmCadenceKind.Final, RhythmDensity.Syllabic, 15, 17, [1,1,1,1,1,1,1,1,1,1,1,1,1,2,2,3]),
            new("syll-18-final-recite", "Syllabic 18 (final, recite)", "HandAuthored:v0", RhythmCadenceKind.Final, RhythmDensity.Syllabic, 17, 19, [1,1,1,1,1,1,1,1,1,1,1,1,1,1,2,2,2,3]),
        ];

        public static GregorianRhythmTemplate GetDefault() => Templates[0];

        public static GregorianRhythmTemplate? TryGetById(string id)
            => Templates.FirstOrDefault(t => string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase));

        public static GregorianRhythmTemplate Choose(int syllables, RhythmCadenceKind cadenceKind, RhythmDensity density)
        {
            if (syllables <= 0) return GetDefault();

            var pool = Templates
                .Where(t => t.CadenceKind == cadenceKind && t.Density == density && t.SupportsSyllableCount(syllables))
                .ToList();

            if (pool.Count == 0)
            {
                pool = Templates
                    .Where(t => t.CadenceKind == cadenceKind && t.SupportsSyllableCount(syllables))
                    .ToList();
            }

            if (pool.Count == 0)
            {
                pool = Templates
                    .Where(t => t.SupportsSyllableCount(syllables))
                    .ToList();
            }

            if (pool.Count == 0) return GetDefault();

            return pool
                .OrderBy(t => Math.Abs(t.Units.Length - syllables))
                .First();
        }
    }
}
