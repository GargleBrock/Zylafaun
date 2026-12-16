using System;
using System.IO;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Tuning
{
    /// <summary>
    /// Turns a Scala scale plus a Scala keyboard mapping into the 128-key
    /// <see cref="TuningTable"/> that FluidSynth's key-tuning call takes.
    ///
    /// <para><b>The arithmetic, in full.</b> For MIDI key <c>k</c>:</para>
    /// <list type="number">
    /// <item><description><c>d = k − middleNote</c> — how far the key sits from the key
    /// the pattern starts on.</description></item>
    /// <item><description><c>p = floor(d ÷ patternSize)</c> and <c>i = d − p × patternSize</c>
    /// — which repetition of the pattern the key falls in, and its slot inside that
    /// repetition. The division rounds toward negative infinity so that keys below the
    /// middle key land in slot 0 upward, not in a mirrored order.</description></item>
    /// <item><description><c>degree = pattern[i]</c>. A null slot means the key sounds
    /// nothing, and the walk stops here for that key.</description></item>
    /// <item><description><c>relativeCents = degreeCents(degree) + p × periodCents</c>,
    /// where <c>periodCents</c> is the cents of the degree the mapping names as its
    /// formal octave.</description></item>
    /// <item><description>The same walk gives <c>relativeCents</c> for the reference
    /// key. Since the mapping states that key's frequency outright, subtracting the
    /// two relative values and adding the reference key's absolute position turns the
    /// whole set of relative intervals into absolute pitches.</description></item>
    /// </list>
    ///
    /// <para><b>Degrees past the end of the scale</b> are not an error. A mapping may
    /// name a degree beyond the scale's last, and it may name a formal octave degree
    /// short of the scale's last, which makes degrees between the two overshoot. Both
    /// are handled by the same rule as the keyboard pattern itself: divide the degree
    /// by the formal octave degree, take the remainder inside the scale and add one
    /// period for each whole time round.</para>
    ///
    /// <para><b>Keys outside the mapping's retune range</b> keep standard equal
    /// temperament and go on sounding. That is what the range is for: it is not the
    /// same thing as a key the pattern marks silent.</para>
    /// </summary>
    public static class ScalaTuningBuilder
    {
        private const string LogCategory = "ScalaTuning";

        /// <summary>
        /// Reads a scale file and, when one is given, a keyboard mapping file, and
        /// builds the tuning table. With no mapping file the linear mapping is used:
        /// degrees onto keys one for one from key 60, with key 69 at 440 Hz.
        /// </summary>
        public static TuningTable FromFiles(string scalePath, string? keyboardMappingPath = null, string? name = null)
        {
            var scale = ScalaScale.Load(scalePath);
            var mapping = string.IsNullOrWhiteSpace(keyboardMappingPath)
                ? ScalaKeyboardMapping.Linear()
                : ScalaKeyboardMapping.Load(keyboardMappingPath);

            var tuningName = name ?? DefaultName(scale, scalePath, keyboardMappingPath);
            return Build(scale, mapping, tuningName);
        }

        public static TuningTable Build(ScalaScale scale, ScalaKeyboardMapping? mapping = null, string? name = null)
        {
            ArgumentNullException.ThrowIfNull(scale);

            var resolved = (mapping ?? ScalaKeyboardMapping.Linear()).ResolveAgainst(scale);
            var tuningName = name ?? (string.IsNullOrWhiteSpace(scale.Description) ? "Scala tuning" : scale.Description);

            var patternSize = resolved.MapSize;
            var octaveDegree = resolved.FormalOctaveDegree;
            var periodCents = octaveDegree >= 1 && octaveDegree <= scale.DegreeCount
                ? scale.CentsForDegree(octaveDegree)
                : 0.0;

            // A scale with no degrees, or a pattern with no slots, has no interval
            // structure at all. Rather than divide by zero, every key in the retune
            // range takes the reference pitch — which is literally what such a file
            // describes: one pitch, everywhere.
            var degenerate = patternSize < 1 || scale.DegreeCount < 1;
            if (degenerate)
            {
                TraceLogger.LogInspectorEvent(LogCategory,
                    $"'{tuningName}' has {scale.DegreeCount} degree(s) and a {patternSize}-key pattern: every retuned key takes the reference pitch {resolved.ReferenceFrequencyHz:0.###} Hz.");
            }

            var referenceAbsoluteCents = TuningTable.FrequencyHzToCents(resolved.ReferenceFrequencyHz);
            var referenceRelativeCents = degenerate
                ? 0.0
                : ReferenceRelativeCents(resolved, scale, patternSize, octaveDegree, periodCents, tuningName);

            var cents = new double[TuningTable.KeyCount];
            var mapped = new bool[TuningTable.KeyCount];
            int silentKeys = 0;

            for (int key = 0; key < TuningTable.KeyCount; key++)
            {
                if (key < resolved.FirstMidiNote || key > resolved.LastMidiNote)
                {
                    // Outside the retune range: standard pitch, still sounding.
                    cents[key] = key * 100.0;
                    mapped[key] = true;
                    continue;
                }

                if (degenerate)
                {
                    cents[key] = referenceAbsoluteCents;
                    mapped[key] = true;
                    continue;
                }

                if (!TryRelativeCents(resolved, scale, key, patternSize, octaveDegree, periodCents, out var relative))
                {
                    // The pattern marks this key silent. It still needs a pitch in the
                    // array FluidSynth receives, so it keeps its standard one; the
                    // false flag is what stops it sounding.
                    cents[key] = key * 100.0;
                    mapped[key] = false;
                    silentKeys++;
                    continue;
                }

                var absolute = referenceAbsoluteCents + (relative - referenceRelativeCents);
                if (double.IsNaN(absolute) || double.IsInfinity(absolute))
                {
                    TraceLogger.LogInspectorEvent(LogCategory,
                        $"'{tuningName}' produced no finite pitch for key {key}; that key keeps standard tuning.");
                    absolute = key * 100.0;
                }

                cents[key] = absolute;
                mapped[key] = true;
            }

            var table = new TuningTable(tuningName, cents, mapped);
            TraceLogger.LogInspectorEvent(LogCategory,
                $"Built '{tuningName}': {scale.DegreeCount} degree(s), period {scale.PeriodCents:0.###}c, {patternSize}-key pattern from key {resolved.MiddleNote}, key {resolved.ReferenceNote} = {resolved.ReferenceFrequencyHz:0.###} Hz, {silentKeys} silent key(s).");
            return table;
        }

        /// <summary>
        /// The reference key's position in the scale's relative cents. The mapping is
        /// expected to point at a key its own pattern maps; when it does not, there is
        /// no stated position for the key whose frequency anchors everything, so the
        /// slot's own index is read as the degree and the substitution is logged. The
        /// alternative — refusing the file — would reject a mapping that is otherwise
        /// entirely usable.
        /// </summary>
        private static double ReferenceRelativeCents(
            ScalaKeyboardMapping mapping,
            ScalaScale scale,
            int patternSize,
            int octaveDegree,
            double periodCents,
            string tuningName)
        {
            if (TryRelativeCents(mapping, scale, mapping.ReferenceNote, patternSize, octaveDegree, periodCents, out var relative))
                return relative;

            var d = mapping.ReferenceNote - mapping.MiddleNote;
            var p = FloorDiv(d, patternSize);
            var slot = d - p * patternSize;

            TraceLogger.LogInspectorEvent(LogCategory,
                $"'{tuningName}' names key {mapping.ReferenceNote} as its reference but its pattern leaves that key silent; reading slot {slot} as degree {slot} to place the reference.");

            return DegreeCents(scale, slot, octaveDegree, periodCents) + p * periodCents;
        }

        private static bool TryRelativeCents(
            ScalaKeyboardMapping mapping,
            ScalaScale scale,
            int key,
            int patternSize,
            int octaveDegree,
            double periodCents,
            out double relativeCents)
        {
            var d = key - mapping.MiddleNote;
            var p = FloorDiv(d, patternSize);
            var slot = d - p * patternSize;

            var degree = mapping.Entries[slot];
            if (degree is null)
            {
                relativeCents = 0.0;
                return false;
            }

            relativeCents = DegreeCents(scale, degree.Value, octaveDegree, periodCents) + p * periodCents;
            return true;
        }

        /// <summary>
        /// Cents of any scale degree, including degrees past the scale's last. The
        /// formal octave degree is the point of repetition, so a degree is reduced by
        /// whole periods until it lands inside the scale and one period is added back
        /// for each whole time round.
        /// </summary>
        private static double DegreeCents(ScalaScale scale, int degree, int octaveDegree, double periodCents)
        {
            if (octaveDegree < 1)
                return 0.0;

            var whole = FloorDiv(degree, octaveDegree);
            var remainder = degree - whole * octaveDegree; // 0 .. octaveDegree-1, so always inside the scale
            return scale.CentsForDegree(remainder) + whole * periodCents;
        }

        /// <summary>
        /// Division that rounds toward negative infinity. C#'s <c>/</c> rounds toward
        /// zero, which for a key below the middle key would put it in the wrong
        /// repetition of the pattern and give it the wrong slot.
        /// </summary>
        private static int FloorDiv(int numerator, int denominator)
        {
            var quotient = numerator / denominator;
            if ((numerator % denominator != 0) && ((numerator < 0) != (denominator < 0)))
                quotient--;
            return quotient;
        }

        private static string DefaultName(ScalaScale scale, string scalePath, string? keyboardMappingPath)
        {
            var baseName = string.IsNullOrWhiteSpace(scale.Description)
                ? Path.GetFileNameWithoutExtension(scalePath)
                : scale.Description;

            return string.IsNullOrWhiteSpace(keyboardMappingPath)
                ? baseName
                : $"{baseName} ({Path.GetFileNameWithoutExtension(keyboardMappingPath)})";
        }
    }
}
