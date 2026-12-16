using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Zylafaun.Services.Generators.GregorianChant.Rhythm
{
    public enum RhythmCadenceKind
    {
        Medial,
        Final
    }

    public enum RhythmDensity
    {
        Syllabic,
        Neumaticish
    }

    /// <summary>
    /// A compact a-metric rhythm template expressed as relative "units" per syllable.
    /// This is deliberately abstract (no chronons/ticks): it drives relative lengthening and pauses.
    /// </summary>
    public sealed record GregorianRhythmTemplate(
        string Id,
        string DisplayName,
        string Source,
        RhythmCadenceKind CadenceKind,
        RhythmDensity Density,
        int MinSyllables,
        int MaxSyllables,
        ImmutableArray<int> Units)
    {
        public void Validate()
        {
            if (string.IsNullOrWhiteSpace(Id)) throw new ArgumentException("Id required", nameof(Id));
            if (string.IsNullOrWhiteSpace(Source)) throw new ArgumentException("Source required", nameof(Source));
            if (MinSyllables <= 0) throw new ArgumentException("MinSyllables must be positive", nameof(MinSyllables));
            if (MaxSyllables < MinSyllables) throw new ArgumentException("MaxSyllables must be >= MinSyllables", nameof(MaxSyllables));
            if (Units.IsDefaultOrEmpty) throw new ArgumentException("Units required", nameof(Units));
            foreach (var u in Units)
            {
                if (u <= 0) throw new ArgumentException("Units must be positive", nameof(Units));
            }
        }

        public bool SupportsSyllableCount(int syllables) => syllables >= MinSyllables && syllables <= MaxSyllables;
    }
}
