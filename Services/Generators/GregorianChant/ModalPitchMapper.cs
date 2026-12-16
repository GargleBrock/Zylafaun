using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Zylafaun.Services.Generators.GregorianChant
{
    public static class ModalPitchMapper
    {
        public static ImmutableArray<int> DegreesToMidiPitches(
            int modeNumber,
            IReadOnlyList<int> degrees,
            int finalMidiPitch)
        {
            if (modeNumber < 1 || modeNumber > 9) throw new ArgumentOutOfRangeException(nameof(modeNumber));
            if (degrees == null) throw new ArgumentNullException(nameof(degrees));

            var scaleSteps = GetModeScaleSemitoneSteps(modeNumber);

            var result = ImmutableArray.CreateBuilder<int>(degrees.Count);
            foreach (var d in degrees)
            {
                result.Add(finalMidiPitch + DegreeToSemitoneOffset(scaleSteps, d));
            }

            return result.MoveToImmutable();
        }

        public static int DegreeToSemitoneOffset(ImmutableArray<int> scaleSteps, int degree)
        {
            if (scaleSteps.Length != 7) throw new ArgumentException("expected 7 scale steps", nameof(scaleSteps));

            int octaves = Math.DivRem(degree, 7, out int mod);
            if (mod < 0)
            {
                mod += 7;
                octaves -= 1;
            }

            int semitones = octaves * 12;
            for (int i = 0; i < mod; i++)
                semitones += scaleSteps[i];

            return semitones;
        }

        public static ImmutableArray<int> GetModeScaleSemitoneSteps(int modeNumber)
        {
            // Modes on white keys (natural notes), expressed as steps between consecutive degrees.
            // Degree 0 is the modal final.
            // Authentic/plagal variants share the same diatonic collection here.
            return modeNumber switch
            {
                1 or 2 => ImmutableArray.Create(2, 1, 2, 2, 2, 1, 2), // Dorian
                3 or 4 => ImmutableArray.Create(1, 2, 2, 2, 1, 2, 2), // Phrygian
                5 or 6 => ImmutableArray.Create(2, 2, 2, 1, 2, 2, 1), // Lydian
                7 or 8 => ImmutableArray.Create(2, 2, 1, 2, 2, 1, 2), // Mixolydian
                9 => ImmutableArray.Create(2, 1, 2, 2, 1, 2, 2),      // Aeolian (A, all natural)
                _ => throw new ArgumentOutOfRangeException(nameof(modeNumber))
            };
        }
    }
}
