// ++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++
// This file is a C# translation of part of SCAMP (Suite for Computer-Assisted Music in
// Python): src/scamp/quantization.py, with the helper functions it needs from
// src/scamp/utilities.py and the default values from src/scamp/settings.py.
// Copyright © 2020 Marc Evanstein <marc@marcevanstein.com>.
// Translated and adapted for Zylafaun, 2026.
//
// This program is free software: you can redistribute it and/or modify it under the terms of
// the GNU General Public License as published by the Free Software Foundation, either version
// 3 of the License, or (at your option) any later version.
//
// This program is distributed in the hope that it will be useful, but WITHOUT ANY WARRANTY;
// without even the implied warranty of MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.
// See the GNU General Public License for more details.
//
// You should have received a copy of the GNU General Public License along with this program.
// If not, see <http://www.gnu.org/licenses/>.
// ++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++

using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Midi.Quantization
{
    // Ruling D327: the quantizer for recorded MIDI input is SCAMP's, translated.
    //
    // WHAT IS TRANSLATED: the time signature's division into beats, the beat / measure /
    // whole-take schemes, the choice of the best divisor for each beat, and the snapping
    // of note starts and ends to that divisor's grid.
    //
    // WHAT IS LEFT OUT, and why: inner split points (SCAMP's notes may be several tied
    // segments; a played MIDI note is one), glissando control points and pitch envelopes
    // (no such thing arrives over MIDI in), chord collapsing and separation into
    // non-overlapping voices (notation's concern, not the piano roll's), and the beat
    // hierarchies built on SCAMP's MetricStructure (used only to engrave the result).
    //
    // UNITS: every time and length here is in QUARTER NOTES, as in the original. The
    // quantizer does not know about seconds or tempo — whatever supplies the beat
    // (ruling D314) has already turned arrival times into quarter-note positions.

    /// <summary>SCAMP's default quantization settings.</summary>
    public static class QuantizationDefaults
    {
        /// <summary>How much accurate note starts count when a beat's divisor is chosen.</summary>
        public const double OnsetWeighting = 1.0;
        /// <summary>How much accurate note ends count when a beat's divisor is chosen.</summary>
        public const double TerminationWeighting = 0.5;
        /// <summary>The largest divisor tried for a beat.</summary>
        public const int MaxDivisor = 8;
        /// <summary>The preference for simple divisors — see <see cref="BeatQuantizationScheme"/>.</summary>
        public const double SimplicityPreference = 2.0;
    }

    /// <summary>The arithmetic helpers the quantizer needs (SCAMP's utilities.py).</summary>
    public static class QuantizationMath
    {
        /// <summary>The prime factors of n, smallest first.</summary>
        public static List<int> PrimeFactor(int n)
        {
            int i = 2;
            var primes = new List<int>();
            while (i * i <= n)
            {
                while (n % i == 0)
                {
                    n /= i;
                    primes.Add(i);
                }
                i++;
            }
            if (n != 1)
                primes.Add(n);
            return primes;
        }

        public static bool IsPrime(int a)
        {
            if (a < 2) return false;
            for (int x = 2; x * x <= a; x++)
                if (a % x == 0) return false;
            return true;
        }

        /// <summary>
        /// The indigestibility of a number per Clarence Barlow ("On Musiquantics"):
        /// 2(p-1)²/p for a prime, and the sum over the prime factors otherwise.
        /// </summary>
        public static double Indigestibility(int n)
        {
            if (n <= 0) throw new ArgumentOutOfRangeException(nameof(n));
            if (IsPrime(n))
                return 2.0 * ((n - 1) * (double)(n - 1)) / n;
            double total = 0;
            foreach (int factor in PrimeFactor(n))
                total += Indigestibility(factor);
            return total;
        }

        /// <summary>The multiple of factor closest to x.</summary>
        public static double RoundToMultiple(double x, double factor) => Math.Round(x / factor) * factor;

        public static bool IsMultiple(double x, double y) => RoundToMultiple(x, y) == x;

        public static bool IsPowerOfTwo(int n) => n > 0 && (n & (n - 1)) == 0;

        /// <summary>
        /// A length as a fraction in lowest terms. Stands in for Python's
        /// Fraction(x).limit_denominator(); beat lengths are small dyadic numbers, so the
        /// first denominator that fits is exact.
        /// </summary>
        public static (int Numerator, int Denominator) ToFraction(double x)
        {
            for (int denominator = 1; denominator <= 4096; denominator++)
            {
                double numerator = x * denominator;
                double rounded = Math.Round(numerator);
                if (Math.Abs(numerator - rounded) < 1e-9)
                    return ((int)rounded, denominator);
            }
            throw new ArgumentException($"Length {x} is not a simple fraction.", nameof(x));
        }

        public static int Gcd(int a, int b)
        {
            a = Math.Abs(a); b = Math.Abs(b);
            while (b != 0) (a, b) = (b, a % b);
            return a;
        }
    }

    /// <summary>
    /// The time signature of a measure, and how it divides into beats. The numerator may
    /// be several numbers for an additive meter (3+2+2 over 8).
    /// </summary>
    public sealed class QuantizationTimeSignature
    {
        public IReadOnlyList<int> NumeratorParts { get; }
        public int Denominator { get; }
        /// <summary>The length of each beat, in quarter notes. Sums to the measure length.</summary>
        public IReadOnlyList<double> BeatLengths { get; }

        public bool IsAdditive => NumeratorParts.Count > 1;
        public int Numerator => NumeratorParts.Sum();

        public QuantizationTimeSignature(int numerator, int denominator, IReadOnlyList<double>? beatLengths = null)
            : this(new[] { numerator }, denominator, beatLengths) { }

        public QuantizationTimeSignature(IReadOnlyList<int> numeratorParts, int denominator, IReadOnlyList<double>? beatLengths = null)
        {
            if (numeratorParts == null || numeratorParts.Count == 0 || numeratorParts.Any(p => p <= 0))
                throw new ArgumentException("Time signature numerator must be positive.", nameof(numeratorParts));
            if (!QuantizationMath.IsPowerOfTwo(denominator))
                throw new ArgumentException("Time signature denominator must be a power of two.", nameof(denominator));
            NumeratorParts = numeratorParts.ToArray();
            Denominator = denominator;
            BeatLengths = beatLengths?.ToArray() ?? CalculateDefaultBeatLengths();
        }

        /// <summary>The length of the measure in quarter notes.</summary>
        public double MeasureLength => 4.0 * Numerator / Denominator;

        private double[] CalculateDefaultBeatLengths()
        {
            if (!IsAdditive)
            {
                int numerator = NumeratorParts[0];
                if (Denominator <= 4 || numerator % 3 == 0)
                {
                    // if the denominator is 4 or less, the denominator is the beat; if not, but
                    // the numerator is a multiple of 3, it is a compound meter
                    double beatLength = Denominator > 4 ? 4.0 / Denominator * 3 : 4.0 / Denominator;
                    int beatCount = (int)Math.Round(MeasureLength / beatLength);
                    return Enumerable.Repeat(beatLength, beatCount).ToArray();
                }

                // the denominator is 8 or more and the numerator is not a multiple of 3: a run
                // of duple beats, closed by a triple beat if the numerator is odd
                double dupleBeatLength = 4.0 / Denominator * 2;
                double tripleBeatLength = 4.0 / Denominator * 3;
                if (numerator == 1)
                    return new[] { 4.0 / Denominator }; // the odd cases of 1/8, 1/16 and such
                if (numerator % 2 == 0)
                    return Enumerable.Repeat(dupleBeatLength, numerator / 2).ToArray();
                return Enumerable.Repeat(dupleBeatLength, numerator / 2 - 1).Append(tripleBeatLength).ToArray();
            }

            if (Denominator <= 4)
                // quarter note or slower: each denominator value is a beat, groupings ignored
                return Enumerable.Repeat(4.0 / Denominator, Numerator).ToArray();
            // eighth or faster: each grouping is a beat
            return NumeratorParts.Select(x => 4.0 / Denominator * x).ToArray();
        }

        public override string ToString() => $"{string.Join("+", NumeratorParts)}/{Denominator}";
    }

    /// <summary>
    /// How one beat may be divided. Each allowed divisor carries an UNDESIRABILITY, the
    /// factor its fitting error is multiplied by; the lowest possible is 1.
    ///
    /// <para>The simplicity preference runs from 0 upward. At 0 all divisors are treated
    /// alike — a 7 is as good as a 4. At 1 a divisor's error is weighted by its
    /// indigestibility, at 2 by the indigestibility squared, and so on.</para>
    /// </summary>
    public sealed class BeatQuantizationScheme
    {
        /// <summary>The beat's length in quarter notes.</summary>
        public double Length { get; }
        public IReadOnlyList<(int Divisor, double Undesirability)> QuantizationDivisions { get; }

        public BeatQuantizationScheme(double length, IReadOnlyList<(int Divisor, double Undesirability)> divisions)
        {
            if (divisions == null || divisions.Count == 0)
                throw new ArgumentException("A beat needs at least one allowed divisor.", nameof(divisions));
            if (!QuantizationMath.IsPowerOfTwo(QuantizationMath.ToFraction(length).Denominator))
                throw new ArgumentException("Beat length must be some multiple of a power of 2 division of the bar.", nameof(length));
            Length = length;
            QuantizationDivisions = divisions.ToArray();
        }

        public BeatQuantizationScheme(double length, IReadOnlyList<int> divisors,
            double simplicityPreference = QuantizationDefaults.SimplicityPreference)
            : this(length, WithUndesirabilities(length, divisors, simplicityPreference)) { }

        /// <summary>Allows every divisor from 2 up to <paramref name="maxDivisor"/>.</summary>
        public static BeatQuantizationScheme FromMaxDivisor(double length,
            int maxDivisor = QuantizationDefaults.MaxDivisor,
            double simplicityPreference = QuantizationDefaults.SimplicityPreference)
            => new(length, Enumerable.Range(2, Math.Max(0, maxDivisor - 1)).ToArray(), simplicityPreference);

        /// <summary>
        /// Allows the divisors from 2 up to <paramref name="maxDivisor"/> whose
        /// indigestibility does not exceed <paramref name="maxDivisorIndigestibility"/> — a
        /// hard limit, where the simplicity preference only penalizes.
        /// </summary>
        public static BeatQuantizationScheme FromMaxDivisorIndigestibility(double length, int maxDivisor,
            double maxDivisorIndigestibility,
            double simplicityPreference = QuantizationDefaults.SimplicityPreference)
        {
            var allDivisors = Enumerable.Range(2, Math.Max(0, maxDivisor - 1)).ToArray();
            var allIndigestibilities = DivisorIndigestibilities(length, allDivisors);
            var divisions = new List<(int, double)>();
            for (int i = 0; i < allDivisors.Length; i++)
                if (allIndigestibilities[i] <= maxDivisorIndigestibility)
                    divisions.Add((allDivisors[i], Math.Pow(allIndigestibilities[i], simplicityPreference)));
            return new BeatQuantizationScheme(length, divisions);
        }

        private static (int, double)[] WithUndesirabilities(double length, IReadOnlyList<int> divisors, double simplicityPreference)
        {
            if (divisors == null || divisors.Count == 0)
                throw new ArgumentException("A beat needs at least one allowed divisor.", nameof(divisors));
            if (divisors.Count == 1)
                // only one way to divide the beat, so give it undesirability 1, whatever it is
                return new[] { (divisors[0], 1.0) };
            var indigestibilities = DivisorIndigestibilities(length, divisors);
            return divisors.Select((d, i) => (d, Math.Pow(indigestibilities[i], simplicityPreference))).ToArray();
        }

        /// <summary>
        /// The indigestibility of each divisor RELATIVE to how the beat most naturally
        /// divides. A length written as a fraction in lowest terms has its numerator as its
        /// natural division: 1.5 is 3/2, so 3 is natural. For that beat a divisor of 6 is
        /// 6/3 = 2/1, indigestibility(2) = 1; a divisor of 2 is 2/3, irreducible,
        /// indigestibility(2) + indigestibility(3) = 3.667 — right for a compound beat.
        ///
        /// <para>A divisor of 3 there gives 3/3 = 1, indigestibility 0, which would win
        /// whatever was played. So when the natural division is not 1, one is added to
        /// every divisor's figure.</para>
        /// </summary>
        public static double[] DivisorIndigestibilities(double length, IReadOnlyList<int> divisors)
        {
            int lengthNumerator = QuantizationMath.ToFraction(length).Numerator;
            var result = new double[divisors.Count];
            for (int i = 0; i < divisors.Count; i++)
            {
                int gcd = QuantizationMath.Gcd(divisors[i], lengthNumerator);
                double indigestibility = QuantizationMath.Indigestibility(divisors[i] / gcd)
                                         + QuantizationMath.Indigestibility(lengthNumerator / gcd);
                if (lengthNumerator > 1)
                    indigestibility += 1;
                result[i] = indigestibility;
            }
            return result;
        }

        public override string ToString()
            => $"BeatQuantizationScheme({Length}, [{string.Join(", ", QuantizationDivisions.OrderBy(x => x.Undesirability).Select(x => x.Divisor))}])";
    }

    /// <summary>How one measure is quantized: its time signature and a scheme for each beat.</summary>
    public sealed class MeasureQuantizationScheme
    {
        public QuantizationTimeSignature TimeSignature { get; }
        public IReadOnlyList<BeatQuantizationScheme> BeatSchemes { get; }
        /// <summary>The measure's length in quarter notes.</summary>
        public double Length { get; }

        public MeasureQuantizationScheme(IReadOnlyList<BeatQuantizationScheme> beatSchemes, QuantizationTimeSignature timeSignature)
        {
            TimeSignature = timeSignature ?? throw new ArgumentNullException(nameof(timeSignature));
            Length = timeSignature.MeasureLength;
            if (beatSchemes == null || beatSchemes.Sum(b => b.Length) != Length)
                throw new ArgumentException("Beat lengths must add up to the measure length.", nameof(beatSchemes));
            BeatSchemes = beatSchemes.ToArray();
        }

        /// <summary>
        /// Every beat of the time signature follows the same rule. With a
        /// <paramref name="maxDivisorIndigestibility"/> the divisors are capped by it as well.
        /// </summary>
        public static MeasureQuantizationScheme FromTimeSignature(QuantizationTimeSignature timeSignature,
            int maxDivisor = QuantizationDefaults.MaxDivisor,
            double? maxDivisorIndigestibility = null,
            double simplicityPreference = QuantizationDefaults.SimplicityPreference)
        {
            var beatSchemes = timeSignature.BeatLengths.Select(beatLength =>
                maxDivisorIndigestibility is double cap
                    ? BeatQuantizationScheme.FromMaxDivisorIndigestibility(beatLength, maxDivisor, cap, simplicityPreference)
                    : BeatQuantizationScheme.FromMaxDivisor(beatLength, maxDivisor, simplicityPreference)).ToArray();
            return new MeasureQuantizationScheme(beatSchemes, timeSignature);
        }

        public override string ToString() => $"MeasureQuantizationScheme({TimeSignature})";
    }

    /// <summary>
    /// How a whole take is quantized: a list of measure schemes. When the list runs out,
    /// either it starts over (<see cref="Loop"/>) or the last scheme keeps being used.
    /// </summary>
    public sealed class QuantizationScheme
    {
        public IReadOnlyList<MeasureQuantizationScheme> MeasureSchemes { get; }
        public bool Loop { get; }

        public QuantizationScheme(IReadOnlyList<MeasureQuantizationScheme> measureSchemes, bool loop = false)
        {
            if (measureSchemes == null || measureSchemes.Count == 0)
                throw new ArgumentException("A quantization scheme needs at least one measure.", nameof(measureSchemes));
            MeasureSchemes = measureSchemes.ToArray();
            Loop = loop;
        }

        /// <summary>One time signature for the whole take.</summary>
        public static QuantizationScheme FromTimeSignature(QuantizationTimeSignature timeSignature,
            int maxDivisor = QuantizationDefaults.MaxDivisor,
            double? maxDivisorIndigestibility = null,
            double simplicityPreference = QuantizationDefaults.SimplicityPreference)
            => FromTimeSignatureList(new[] { timeSignature }, false, maxDivisor, maxDivisorIndigestibility, simplicityPreference);

        /// <summary>A time signature for each measure in turn.</summary>
        public static QuantizationScheme FromTimeSignatureList(IReadOnlyList<QuantizationTimeSignature> timeSignatures,
            bool loop = false,
            int maxDivisor = QuantizationDefaults.MaxDivisor,
            double? maxDivisorIndigestibility = null,
            double simplicityPreference = QuantizationDefaults.SimplicityPreference)
            => new(timeSignatures.Select(ts => MeasureQuantizationScheme.FromTimeSignature(
                ts, maxDivisor, maxDivisorIndigestibility, simplicityPreference)).ToArray(), loop);

        /// <summary>The measures of this scheme, without end, each with its start in quarter notes.</summary>
        public IEnumerable<(MeasureQuantizationScheme Scheme, double Start)> MeasureSchemeIterator()
        {
            double t = 0;
            while (Loop || t == 0)
            {
                // when looping, this runs through the list forever and never reaches the loop below
                foreach (var measureScheme in MeasureSchemes)
                {
                    yield return (measureScheme, t);
                    t += measureScheme.Length;
                }
            }
            while (true)
            {
                var last = MeasureSchemes[MeasureSchemes.Count - 1];
                yield return (last, t);
                t += last.Length;
            }
        }

        /// <summary>The beats of this scheme, without end, each with its start in quarter notes.</summary>
        public IEnumerable<(BeatQuantizationScheme Scheme, double Start)> BeatSchemeIterator()
        {
            foreach (var (measureScheme, measureStart) in MeasureSchemeIterator())
            {
                double t = measureStart;
                foreach (var beatScheme in measureScheme.BeatSchemes)
                {
                    yield return (beatScheme, t);
                    t += beatScheme.Length;
                }
            }
        }
    }

    /// <summary>
    /// A note to be quantized, in quarter notes from the start of the take. The quantizer
    /// moves <see cref="Start"/> and <see cref="End"/> in place; <see cref="Tag"/> is the
    /// caller's and is not looked at.
    /// </summary>
    public sealed class QuantizableNote
    {
        public double Start { get; set; }
        public double End { get; set; }
        public object? Tag { get; set; }

        public QuantizableNote(double start, double end, object? tag = null)
        {
            Start = start;
            End = end;
            Tag = tag;
        }

        public double Length => End - Start;
    }

    /// <summary>
    /// How one beat was quantized. <see cref="Divisor"/> is null for a beat in which no
    /// note started or ended.
    /// </summary>
    public readonly record struct QuantizedBeat(double StartBeat, double StartBeatInMeasure, double Length, int? Divisor);

    /// <summary>How one measure was quantized.</summary>
    public sealed record QuantizedMeasure(double StartBeat, double MeasureLength,
        IReadOnlyList<QuantizedBeat> Beats, QuantizationTimeSignature TimeSignature);

    /// <summary>The record of a quantized take: the divisor chosen for every beat.</summary>
    public sealed record QuantizationRecord(IReadOnlyList<QuantizedMeasure> QuantizedMeasures);

    public static class BeatQuantizer
    {
        /// <summary>
        /// Quantizes the notes in place, beat by beat: for each beat the divisor that best
        /// fits the starts and ends falling in it is chosen, and those starts and ends are
        /// moved onto that divisor's grid. Returns which divisor each beat took.
        /// </summary>
        public static QuantizationRecord Quantize(IReadOnlyList<QuantizableNote> notes, QuantizationScheme quantizationScheme,
            double onsetWeighting = QuantizationDefaults.OnsetWeighting,
            double terminationWeighting = QuantizationDefaults.TerminationWeighting)
        {
            if (notes == null) throw new ArgumentNullException(nameof(notes));
            if (quantizationScheme == null) throw new ArgumentNullException(nameof(quantizationScheme));

            // (time, note) pairs, read off before anything is moved, in time order
            var rawOnsets = new Queue<(double Time, QuantizableNote Note)>(
                notes.Select(n => (n.Start, n)).OrderBy(x => x.Start));
            var rawTerminations = new Queue<(double Time, QuantizableNote Note)>(
                notes.Select(n => (n.End, n)).OrderBy(x => x.End));

            var beatDivisors = new List<int?>();
            using var beatSchemes = quantizationScheme.BeatSchemeIterator().GetEnumerator();

            while (rawOnsets.Count + rawTerminations.Count > 0)
            {
                // First, use all the onsets and terminations in this beat to determine the best divisor
                beatSchemes.MoveNext();
                var (beatScheme, beatStart) = beatSchemes.Current;
                double beatEnd = beatStart + beatScheme.Length;

                var onsetsInThisBeat = new List<(double Time, QuantizableNote Note)>();
                while (rawOnsets.Count > 0 && rawOnsets.Peek().Time < beatEnd)
                    onsetsInThisBeat.Add(rawOnsets.Dequeue());

                var terminationsInThisBeat = new List<(double Time, QuantizableNote Note)>();
                while (rawTerminations.Count > 0 && rawTerminations.Peek().Time < beatEnd)
                    terminationsInThisBeat.Add(rawTerminations.Dequeue());

                if (onsetsInThisBeat.Count + terminationsInThisBeat.Count == 0)
                {
                    // an empty beat, nothing to see here
                    beatDivisors.Add(null);
                    continue;
                }

                int bestDivisor = GetBestDivisorForBeat(beatScheme, beatStart,
                    onsetsInThisBeat.Select(x => x.Time).ToArray(),
                    terminationsInThisBeat.Select(x => x.Time).ToArray(),
                    onsetWeighting, terminationWeighting);
                beatDivisors.Add(bestDivisor);

                // Now, quantize all of the notes that start or end in this beat accordingly
                double divisionLength = beatScheme.Length / bestDivisor;
                foreach (var (onset, note) in onsetsInThisBeat)
                {
                    double divisionsAfterBeatStart = Math.Round((onset - beatStart) / divisionLength);
                    note.Start = beatStart + divisionsAfterBeatStart * divisionLength;
                }

                foreach (var (termination, note) in terminationsInThisBeat)
                {
                    double divisionsAfterBeatStart = Math.Round((termination - beatStart) / divisionLength);
                    note.End = beatStart + divisionsAfterBeatStart * divisionLength;

                    if (note.Length <= 0)
                    {
                        // the quantization collapsed the note's start and end onto the same
                        // point: make it a single division long. (Where the end landed BEFORE
                        // the start, the original can still leave a zero length; here the
                        // note always comes out one division long. For the same-point case
                        // the two agree exactly.)
                        if (note.Start + divisionLength <= beatEnd)
                            // there is room, so the end goes one division after the start
                            note.End = note.Start + divisionLength;
                        else
                        {
                            // otherwise the start goes one division before the end
                            note.End = note.Start;
                            note.Start -= divisionLength;
                        }
                    }
                }
            }

            double lastNoteEndBeat = notes.Count > 0 ? Math.Max(0, notes.Max(n => n.End)) : 0;
            return ConstructQuantizationRecord(beatDivisors, lastNoteEndBeat, quantizationScheme);
        }

        /// <summary>
        /// Tries each allowed division of the beat and returns the best fit: the sum of
        /// squared distances from each start and end to its nearest grid point, starts and
        /// ends weighted, the whole multiplied by the divisor's undesirability.
        /// </summary>
        public static int GetBestDivisorForBeat(BeatQuantizationScheme beatScheme, double beatStartTime,
            IReadOnlyList<double> onsetsInBeat, IReadOnlyList<double> terminationsInBeat,
            double onsetWeighting = QuantizationDefaults.OnsetWeighting,
            double terminationWeighting = QuantizationDefaults.TerminationWeighting)
        {
            int bestDivisor = beatScheme.QuantizationDivisions[0].Divisor;
            double bestError = double.PositiveInfinity;

            foreach (var (divisor, undesirability) in beatScheme.QuantizationDivisions)
            {
                double divisionLength = beatScheme.Length / divisor;
                double totalSquaredOnsetError = 0;
                double totalSquaredTerminationError = 0;

                foreach (double onset in onsetsInBeat)
                {
                    double timeSinceBeatStart = onset - beatStartTime;
                    double error = timeSinceBeatStart - QuantizationMath.RoundToMultiple(timeSinceBeatStart, divisionLength);
                    totalSquaredOnsetError += error * error;
                }

                foreach (double termination in terminationsInBeat)
                {
                    double timeSinceBeatStart = termination - beatStartTime;
                    double error = timeSinceBeatStart - QuantizationMath.RoundToMultiple(timeSinceBeatStart, divisionLength);
                    totalSquaredTerminationError += error * error;
                }

                double thisDivErrorScore = undesirability * (terminationWeighting * totalSquaredTerminationError +
                                                             onsetWeighting * totalSquaredOnsetError);

                if (thisDivErrorScore < bestError)
                {
                    bestDivisor = divisor;
                    bestError = thisDivErrorScore;
                }
            }

            return bestDivisor;
        }

        // endBeat covers the case in which the last note ends at the very end of a measure:
        // its end is quantized in the first beat of the next measure, so there is a divisor
        // for that measure but no notes in it. Stopping at endBeat avoids recording it.
        private static QuantizationRecord ConstructQuantizationRecord(List<int?> beatDivisors, double endBeat,
            QuantizationScheme quantizationScheme)
        {
            var quantizedMeasures = new List<QuantizedMeasure>();
            int next = 0;

            foreach (var (measureScheme, measureStartBeat) in quantizationScheme.MeasureSchemeIterator())
            {
                double t = measureStartBeat;
                var beats = new List<QuantizedBeat>();
                foreach (var beatScheme in measureScheme.BeatSchemes)
                {
                    int? divisor = next < beatDivisors.Count ? beatDivisors[next++] : null;
                    beats.Add(new QuantizedBeat(t, t - measureStartBeat, beatScheme.Length, divisor));
                    t += beatScheme.Length;
                }

                quantizedMeasures.Add(new QuantizedMeasure(measureStartBeat, measureScheme.Length, beats, measureScheme.TimeSignature));

                if (next >= beatDivisors.Count || t >= endBeat)
                    break;
            }

            return new QuantizationRecord(quantizedMeasures);
        }
    }
}
