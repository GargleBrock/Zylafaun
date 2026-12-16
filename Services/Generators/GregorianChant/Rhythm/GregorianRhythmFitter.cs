using System.Collections.Immutable;
using System.Linq;

namespace Zylafaun.Services.Generators.GregorianChant.Rhythm
{
    public static class GregorianRhythmFitter
    {
        public static ImmutableArray<int> FitUnits(GregorianRhythmTemplate template, int targetSyllables)
        {
            if (targetSyllables <= 0) return ImmutableArray<int>.Empty;

            template.Validate();

            if (template.Units.Length == targetSyllables)
                return template.Units;

            if (template.Units.Length > targetSyllables)
                return template.Units.Take(targetSyllables).ToImmutableArray();

            var builder = template.Units.ToBuilder();
            while (builder.Count < targetSyllables)
                builder.Add(1);
            return builder.ToImmutable();
        }
    }
}
