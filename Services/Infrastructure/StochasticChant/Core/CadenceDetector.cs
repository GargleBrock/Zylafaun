using System.Collections.Generic;
using System.Collections.Immutable;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant.Modal;

namespace Zylafaun.Services.Infrastructure.StochasticChant.Core
{
    /// <summary>
    /// Scans trailing pitch entries at a word boundary for cadence pattern matches
    /// against a <see cref="CadenceDetectionTable"/>.
    ///
    /// Pure-function design: no state, no side effects. The caller decides what
    /// rest treatment to apply when a cadence is detected.
    ///
    /// <para>Degree sequences in <see cref="CadencePattern"/> are relative to the
    /// cadence target tone:
    /// <list type="bullet">
    ///   <item><see cref="CadenceTarget.Final"/> patterns: degree 0 = the modal final.</item>
    ///   <item><see cref="CadenceTarget.Tenor"/> patterns: degree 0 = the modal tenor.
    ///         The detector offsets degrees by <see cref="ModalContract.TenorDegree"/>
    ///         before matching against absolute scale degrees.</item>
    /// </list></para>
    /// </summary>
    public static class CadenceDetector
    {
        /// <summary>
        /// Result of a cadence detection attempt.
        /// </summary>
        public readonly record struct DetectionResult(
            bool Detected,
            CadenceTarget Target,
            string PatternId);

        public static readonly DetectionResult NoMatch = new(false, default, string.Empty);

        /// <summary>
        /// Checks whether the trailing entries up to <paramref name="endIndex"/> (inclusive)
        /// match any cadence pattern in the table.
        /// </summary>
        /// <param name="entries">All timed pitch entries generated so far.</param>
        /// <param name="endIndex">
        /// Index of the last entry to consider (typically the last entry of the
        /// most recently processed word).
        /// </param>
        /// <param name="contract">Modal contract for the active mode.</param>
        /// <param name="finalisMidi">MIDI note number of the modal final.</param>
        /// <param name="table">The cadence detection table to match against.</param>
        /// <returns>
        /// A <see cref="DetectionResult"/> with <c>Detected = true</c> and the matching
        /// pattern's target and ID if a match is found; otherwise <see cref="NoMatch"/>.
        /// When multiple patterns match, the one with the highest <see cref="CadencePattern.Weight"/>
        /// is returned.
        /// </returns>
        public static DetectionResult Detect(
            IReadOnlyList<TimedPitchEntry> entries,
            int endIndex,
            ModalContract contract,
            int finalisMidi,
            CadenceDetectionTable table)
        {
            if (entries.Count == 0 || endIndex < 0 || endIndex >= entries.Count)
                return NoMatch;

            DetectionResult best = NoMatch;
            float bestWeight = 0f;

            // Check final cadence patterns (degree 0 = finalis, offset = 0).
            foreach (var pattern in table.FinalCadences)
            {
                if (TryMatchPattern(entries, endIndex, pattern, contract, finalisMidi, degreeOffset: 0))
                {
                    if (pattern.Weight > bestWeight)
                    {
                        best = new DetectionResult(true, CadenceTarget.Final, pattern.Id);
                        bestWeight = pattern.Weight;
                    }
                }
            }

            // Check tenor cadence patterns (degree 0 = tenor, offset = TenorDegree).
            foreach (var pattern in table.TenorCadences)
            {
                if (TryMatchPattern(entries, endIndex, pattern, contract, finalisMidi, degreeOffset: contract.TenorDegree))
                {
                    if (pattern.Weight > bestWeight)
                    {
                        best = new DetectionResult(true, CadenceTarget.Tenor, pattern.Id);
                        bestWeight = pattern.Weight;
                    }
                }
            }

            // Check participatory cadence patterns. Participatory pitches are not
            // structurally fixed by the mode framework, so the "target tone" is the
            // actual landing pitch of the candidate terminal — i.e. pattern degree 0
            // is anchored to the terminal entry's own diatonic degree.
            if (!table.ParticipatoryCadences.IsDefaultOrEmpty &&
                TryGetDiatonicDegree(entries[endIndex].MidiPitch, contract, finalisMidi, out int terminalDegree))
            {
                foreach (var pattern in table.ParticipatoryCadences)
                {
                    if (TryMatchPattern(entries, endIndex, pattern, contract, finalisMidi, degreeOffset: terminalDegree))
                    {
                        if (pattern.Weight > bestWeight)
                        {
                            best = new DetectionResult(true, CadenceTarget.Participatory, pattern.Id);
                            bestWeight = pattern.Weight;
                        }
                    }
                }
            }

            return best;
        }

        /// <summary>
        /// Checks whether the trailing entries ending at <paramref name="endIndex"/>
        /// match the given pattern's degree sequence.
        /// </summary>
        /// <param name="degreeOffset">
        /// Scale degree offset applied to pattern degrees before comparison.
        /// 0 for final cadences; <see cref="ModalContract.TenorDegree"/> for tenor cadences.
        /// </param>
        private static bool TryMatchPattern(
            IReadOnlyList<TimedPitchEntry> entries,
            int endIndex,
            CadencePattern pattern,
            ModalContract contract,
            int finalisMidi,
            int degreeOffset)
        {
            int seqLen = pattern.DegreeSequence.Count;
            int startIndex = endIndex - seqLen + 1;

            // Not enough entries to match.
            if (startIndex < 0)
                return false;

            for (int i = 0; i < seqLen; i++)
            {
                if (!TryGetDiatonicDegree(entries[startIndex + i].MidiPitch, contract, finalisMidi, out int degree))
                    return false;

                // Pattern degrees are relative to the target tone.
                // Offset converts to absolute scale degrees (relative to finalis).
                int expectedAbsoluteDegree = pattern.DegreeSequence[i] + degreeOffset;

                if (degree != expectedAbsoluteDegree)
                    return false;
            }

            return true;
        }

        /// <summary>
        /// Converts a MIDI pitch to a diatonic scale degree relative to the finalis
        /// using the modal contract's scale intervals.
        /// </summary>
        private static bool TryGetDiatonicDegree(
            int midiPitch,
            ModalContract contract,
            int finalisMidi,
            out int degree)
        {
            int semitoneOffset = midiPitch - finalisMidi;

            // Search a reasonable range of degrees (-14 to +14 covers two octaves).
            for (int d = -14; d <= 14; d++)
            {
                if (contract.DegreeToSemitone(d) == semitoneOffset)
                {
                    degree = d;
                    return true;
                }
            }

            degree = 0;
            return false;
        }
    }
}
