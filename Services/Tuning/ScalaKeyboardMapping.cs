using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Zylafaun.Services.Tuning
{
    /// <summary>
    /// A Scala keyboard mapping file (.kbm): the answer to "which MIDI key sounds
    /// which degree of the scale, and what actual frequency anchors the whole thing".
    /// A scale file on its own says only how big the intervals are; without a mapping
    /// it produces no frequency, so every tuning built here is a scale plus a mapping.
    ///
    /// <para><b>The seven values the file carries, in file order.</b></para>
    /// <list type="number">
    /// <item><description><see cref="MapSize"/> — how many keys the repeating pattern
    /// covers. A file value of 0 means the linear mapping (<see cref="IsLinearMapping"/>):
    /// degrees run onto keys one for one, with no mapping lines in the file at all.</description></item>
    /// <item><description><see cref="FirstMidiNote"/> — lowest key to retune.</description></item>
    /// <item><description><see cref="LastMidiNote"/> — highest key to retune. Keys
    /// outside this range are left at standard equal temperament; they still sound.</description></item>
    /// <item><description><see cref="MiddleNote"/> — the key the first entry of the
    /// pattern lands on.</description></item>
    /// <item><description><see cref="ReferenceNote"/> — the key whose actual frequency
    /// the next value states.</description></item>
    /// <item><description><see cref="ReferenceFrequencyHz"/> — that frequency, in Hz.
    /// This is the one value that fixes absolute pitch.</description></item>
    /// <item><description><see cref="FormalOctaveDegree"/> — which scale degree counts
    /// as the repeating interval, so it sets the pitch distance between one pattern
    /// and the next. Normally the scale's last degree, but the file may name a
    /// different one, which is why the scale's own period is not simply assumed.</description></item>
    /// </list>
    ///
    /// <para>After those come <see cref="MapSize"/> mapping lines, each a scale degree
    /// or the letter <c>x</c> for a key that is to sound nothing at all. Trailing
    /// unmapped keys may be left out of the file, so fewer lines than
    /// <see cref="MapSize"/> is legal and the missing ones are unmapped.</para>
    /// </summary>
    public sealed class ScalaKeyboardMapping
    {
        /// <summary>The frequency a mapping falls back to when the file states none.</summary>
        public const double DefaultReferenceFrequencyHz = 440.0;

        /// <summary>The key the first pattern entry lands on when no file says otherwise.</summary>
        public const int DefaultMiddleNote = 60;

        /// <summary>The key that carries <see cref="DefaultReferenceFrequencyHz"/> by convention.</summary>
        public const int DefaultReferenceNote = 69;

        private readonly int?[] _entries;

        public ScalaKeyboardMapping(
            int mapSize,
            int firstMidiNote,
            int lastMidiNote,
            int middleNote,
            int referenceNote,
            double referenceFrequencyHz,
            int formalOctaveDegree,
            IReadOnlyList<int?> entries,
            bool isLinearMapping = false,
            string? filePath = null)
        {
            if (mapSize < 0)
                throw new ArgumentOutOfRangeException(nameof(mapSize), mapSize, "A mapping size cannot be negative.");
            if (referenceFrequencyHz <= 0 || double.IsNaN(referenceFrequencyHz) || double.IsInfinity(referenceFrequencyHz))
                throw new ArgumentOutOfRangeException(nameof(referenceFrequencyHz), referenceFrequencyHz, "The reference frequency must be a positive number of Hz.");
            if (formalOctaveDegree < 0)
                throw new ArgumentOutOfRangeException(nameof(formalOctaveDegree), formalOctaveDegree, "The formal octave degree cannot be negative.");

            MapSize = mapSize;
            FirstMidiNote = Math.Clamp(firstMidiNote, 0, 127);
            LastMidiNote = Math.Clamp(lastMidiNote, 0, 127);
            if (FirstMidiNote > LastMidiNote)
                throw new ArgumentException($"The first key to retune ({FirstMidiNote}) is above the last ({LastMidiNote}).", nameof(firstMidiNote));

            MiddleNote = middleNote;
            ReferenceNote = referenceNote;
            ReferenceFrequencyHz = referenceFrequencyHz;
            FormalOctaveDegree = formalOctaveDegree;
            IsLinearMapping = isLinearMapping;
            FilePath = filePath;

            _entries = new int?[mapSize];
            if (entries is not null)
            {
                for (int i = 0; i < mapSize && i < entries.Count; i++)
                    _entries[i] = entries[i];
            }
        }

        public int MapSize { get; }

        public int FirstMidiNote { get; }

        public int LastMidiNote { get; }

        public int MiddleNote { get; }

        public int ReferenceNote { get; }

        public double ReferenceFrequencyHz { get; }

        public int FormalOctaveDegree { get; }

        /// <summary>
        /// True when the mapping is the linear one — degrees onto keys one for one.
        /// The scale supplies the pattern size in that case, so this is resolved
        /// against a scale by <see cref="ResolveAgainst"/> before any key is tuned.
        /// </summary>
        public bool IsLinearMapping { get; }

        public string? FilePath { get; }

        /// <summary>
        /// The pattern, one slot per key of the pattern. A null slot is a key the
        /// mapping deliberately leaves silent.
        /// </summary>
        public IReadOnlyList<int?> Entries => _entries;

        /// <summary>
        /// The mapping used when a scale file arrives with no keyboard mapping file:
        /// degrees run onto keys one for one from key 60, with key 69 at 440 Hz.
        /// </summary>
        public static ScalaKeyboardMapping Linear(
            double referenceFrequencyHz = DefaultReferenceFrequencyHz,
            int middleNote = DefaultMiddleNote,
            int referenceNote = DefaultReferenceNote) =>
            new(
                mapSize: 0,
                firstMidiNote: 0,
                lastMidiNote: 127,
                middleNote: middleNote,
                referenceNote: referenceNote,
                referenceFrequencyHz: referenceFrequencyHz,
                formalOctaveDegree: 0,
                entries: Array.Empty<int?>(),
                isLinearMapping: true);

        /// <summary>
        /// Returns a mapping with every value settled against a particular scale:
        /// a linear mapping gains the scale's note count as its pattern size and an
        /// identity pattern, and a formal octave degree of 0 or one past the end of
        /// the scale is replaced by the scale's own last degree. A mapping that is
        /// already fully specified is returned unchanged.
        /// </summary>
        public ScalaKeyboardMapping ResolveAgainst(ScalaScale scale)
        {
            ArgumentNullException.ThrowIfNull(scale);

            var octaveDegree = FormalOctaveDegree;
            if (octaveDegree <= 0 || octaveDegree > scale.DegreeCount)
                octaveDegree = scale.DegreeCount;

            if (!IsLinearMapping && MapSize > 0 && octaveDegree == FormalOctaveDegree)
                return this;

            var size = IsLinearMapping || MapSize == 0 ? scale.DegreeCount : MapSize;
            var entries = new int?[size];
            if (IsLinearMapping || MapSize == 0)
            {
                for (int i = 0; i < size; i++)
                    entries[i] = i;
            }
            else
            {
                for (int i = 0; i < size; i++)
                    entries[i] = _entries[i];
            }

            return new ScalaKeyboardMapping(
                size,
                FirstMidiNote,
                LastMidiNote,
                MiddleNote,
                ReferenceNote,
                ReferenceFrequencyHz,
                octaveDegree,
                entries,
                isLinearMapping: false,
                filePath: FilePath);
        }

        public static ScalaKeyboardMapping Load(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("A keyboard mapping file path is required.", nameof(path));
            if (!File.Exists(path))
                throw new FileNotFoundException($"Scala keyboard mapping file not found: {path}", path);

            using var reader = new StreamReader(path, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            return Parse(reader, path);
        }

        public static ScalaKeyboardMapping ParseText(string text, string? filePath = null)
        {
            using var reader = new StringReader(text ?? string.Empty);
            return Parse(reader, filePath);
        }

        public static ScalaKeyboardMapping Parse(TextReader reader, string? filePath = null)
        {
            ArgumentNullException.ThrowIfNull(reader);

            var lines = ScalaFileLine.ReadAll(reader);
            int cursor = 0;

            // Unlike the scale file, a keyboard mapping has no description line: the
            // very first value line is the pattern size. Blank lines carry nothing
            // here, so they are skipped throughout.
            int mapSize = ReadInt(lines, ref cursor, "the size of the mapping pattern", filePath);
            if (mapSize < 0)
                throw new ScalaFormatException($"The mapping size is negative ({mapSize}).", filePath);

            int firstNote = ReadInt(lines, ref cursor, "the first key to retune", filePath);
            int lastNote = ReadInt(lines, ref cursor, "the last key to retune", filePath);
            int middleNote = ReadInt(lines, ref cursor, "the middle key", filePath);
            int referenceNote = ReadInt(lines, ref cursor, "the reference key", filePath);
            double referenceFrequency = ReadDouble(lines, ref cursor, "the reference frequency", filePath);
            int formalOctaveDegree = ReadInt(lines, ref cursor, "the formal octave degree", filePath);

            if (referenceFrequency <= 0 || double.IsNaN(referenceFrequency) || double.IsInfinity(referenceFrequency))
                throw new ScalaFormatException(
                    $"The reference frequency is not a positive number of Hz ({referenceFrequency.ToString(CultureInfo.InvariantCulture)}).", filePath);
            if (formalOctaveDegree < 0)
                throw new ScalaFormatException($"The formal octave degree is negative ({formalOctaveDegree}).", filePath);

            // A size of 0 is the linear mapping and carries no pattern lines at all.
            var entries = new int?[mapSize];
            for (int i = 0; i < mapSize; i++)
            {
                var line = ScalaFileLine.NextValue(lines, ref cursor);
                if (line is null)
                    break; // trailing unmapped keys may be left out of the file

                var token = ScalaFileLine.FirstToken(line.Value.Text);
                if (token.Equals("x", StringComparison.OrdinalIgnoreCase))
                {
                    entries[i] = null;
                    continue;
                }

                if (!int.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out var degree))
                    throw new ScalaFormatException(
                        $"Mapping entry {i} is neither a scale degree nor \"x\": \"{token}\".", filePath, line.Value.Number);
                if (degree < 0)
                    throw new ScalaFormatException(
                        $"Mapping entry {i} is a negative scale degree ({degree}).", filePath, line.Value.Number);

                entries[i] = degree;
            }

            return new ScalaKeyboardMapping(
                mapSize,
                firstNote,
                lastNote,
                middleNote,
                referenceNote,
                referenceFrequency,
                formalOctaveDegree,
                entries,
                isLinearMapping: mapSize == 0,
                filePath: filePath);
        }

        private static int ReadInt(List<ScalaFileLine> lines, ref int cursor, string what, string? filePath)
        {
            var line = ScalaFileLine.NextValue(lines, ref cursor);
            if (line is null)
                throw new ScalaFormatException($"The file ends before {what}.", filePath);

            var token = ScalaFileLine.FirstToken(line.Value.Text);
            if (!int.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
                throw new ScalaFormatException($"{Capitalize(what)} is not a whole number: \"{token}\".", filePath, line.Value.Number);
            return value;
        }

        private static double ReadDouble(List<ScalaFileLine> lines, ref int cursor, string what, string? filePath)
        {
            var line = ScalaFileLine.NextValue(lines, ref cursor);
            if (line is null)
                throw new ScalaFormatException($"The file ends before {what}.", filePath);

            var token = ScalaFileLine.FirstToken(line.Value.Text);
            if (!double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
                throw new ScalaFormatException($"{Capitalize(what)} is not a number: \"{token}\".", filePath, line.Value.Number);
            return value;
        }

        private static string Capitalize(string text) =>
            text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

        public override string ToString() =>
            IsLinearMapping
                ? $"linear mapping, key {ReferenceNote} = {ReferenceFrequencyHz:0.###} Hz"
                : $"{MapSize}-key pattern from key {MiddleNote}, key {ReferenceNote} = {ReferenceFrequencyHz:0.###} Hz, period at degree {FormalOctaveDegree}";
    }
}
