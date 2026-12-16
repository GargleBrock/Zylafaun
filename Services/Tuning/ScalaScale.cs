using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Zylafaun.Services.Tuning
{
    /// <summary>
    /// One pitch line of a Scala scale file. The file writes the value either as a
    /// cents number (any token containing a period) or as a frequency ratio, and
    /// both forms are kept: <see cref="Cents"/> is what the tuning arithmetic uses,
    /// while <see cref="RatioNumerator"/>/<see cref="RatioDenominator"/> are non-null
    /// only for a ratio line and exist so a display can show the ratio the author
    /// actually wrote instead of a rounded cents number.
    /// </summary>
    public readonly struct ScalaPitch
    {
        public ScalaPitch(double cents, long? ratioNumerator, long? ratioDenominator, string sourceText)
        {
            Cents = cents;
            RatioNumerator = ratioNumerator;
            RatioDenominator = ratioDenominator;
            SourceText = sourceText;
        }

        /// <summary>Interval above the scale's 1/1, in cents.</summary>
        public double Cents { get; }

        public long? RatioNumerator { get; }

        public long? RatioDenominator { get; }

        /// <summary>The value token exactly as it stood in the file.</summary>
        public string SourceText { get; }

        public bool IsRatio => RatioNumerator.HasValue && RatioDenominator.HasValue;

        public static ScalaPitch FromCents(double cents) =>
            new(cents, null, null, cents.ToString("0.#####", CultureInfo.InvariantCulture));

        public static ScalaPitch FromRatio(long numerator, long denominator)
        {
            if (numerator <= 0 || denominator <= 0)
                throw new ArgumentOutOfRangeException(nameof(numerator), "A Scala ratio needs a positive numerator and denominator.");

            var cents = 1200.0 * Math.Log2((double)numerator / denominator);
            return new ScalaPitch(cents, numerator, denominator, $"{numerator}/{denominator}");
        }

        public override string ToString() => SourceText;
    }

    /// <summary>
    /// A Scala scale file (.scl): a description line, a note count, and that many
    /// pitch lines.
    ///
    /// <para><b>Degree numbering.</b> The scale's 1/1 — 0 cents — is degree 0 and is
    /// <i>not</i> written in the file; the file's first pitch line is degree 1. So a
    /// file declaring 12 notes describes degrees 1 through 12, and
    /// <see cref="DegreeCount"/> is 12 while there are 13 distinct degree numbers
    /// (0 through 12) that <see cref="CentsForDegree"/> will answer directly.</para>
    ///
    /// <para><b>The last degree is the period, not necessarily an octave.</b> The
    /// final pitch line is the interval at which the scale repeats. It is 2/1 in most
    /// files, but Scala allows any interval (the Bohlen-Pierce scale repeats at 3/1),
    /// so nothing here assumes 1200 cents. Which degree counts as the period when a
    /// keyboard mapping is in play is the mapping's decision, not the scale's — see
    /// <see cref="ScalaKeyboardMapping.FormalOctaveDegree"/>.</para>
    ///
    /// <para><b>What this reader accepts beyond the strict format.</b> Blank lines
    /// among the pitch values are skipped rather than treated as errors (real files
    /// in circulation contain them); a comment line is any line whose first non-blank
    /// character is <c>!</c>; and anything after the value token on a pitch line is
    /// ignored, as the format requires. Pitch values are not required to ascend and
    /// negative cents values are accepted — Scala itself permits descending and
    /// exotic scales, so rejecting them would refuse valid files.</para>
    /// </summary>
    public sealed class ScalaScale
    {
        private readonly ScalaPitch[] _degrees;

        public ScalaScale(string description, IReadOnlyList<ScalaPitch> degrees, string? filePath = null)
        {
            Description = description ?? string.Empty;
            _degrees = degrees is null ? Array.Empty<ScalaPitch>() : System.Linq.Enumerable.ToArray(degrees);
            FilePath = filePath;
        }

        /// <summary>The file's description line. May be empty; the line itself is required.</summary>
        public string Description { get; }

        /// <summary>Full path the scale was read from, or null when it was built in memory.</summary>
        public string? FilePath { get; }

        /// <summary>Degrees 1..N, in file order. Degree 0 (the implicit 1/1) is not in this list.</summary>
        public IReadOnlyList<ScalaPitch> Degrees => _degrees;

        /// <summary>N — the note count the file declares, which is the number of pitch lines.</summary>
        public int DegreeCount => _degrees.Length;

        /// <summary>
        /// Cents of the last degree: the interval at which the scale repeats. Zero for
        /// the degenerate 0-note scale, which has no repetition at all.
        /// </summary>
        public double PeriodCents => _degrees.Length == 0 ? 0.0 : _degrees[^1].Cents;

        /// <summary>
        /// Cents above 1/1 for a degree in 0..<see cref="DegreeCount"/>. Degree 0 is
        /// 0 cents by definition. Degrees outside that range throw — extending a
        /// degree number past the end of the scale is the keyboard mapping's job
        /// (<see cref="ScalaTuningBuilder"/>), because only the mapping knows which
        /// degree is the period.
        /// </summary>
        public double CentsForDegree(int degree)
        {
            if (degree == 0)
                return 0.0;
            if (degree < 0 || degree > _degrees.Length)
                throw new ArgumentOutOfRangeException(nameof(degree), degree,
                    $"This scale has degrees 0 through {_degrees.Length}.");
            return _degrees[degree - 1].Cents;
        }

        public static ScalaScale Load(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("A scale file path is required.", nameof(path));
            if (!File.Exists(path))
                throw new FileNotFoundException($"Scala scale file not found: {path}", path);

            using var reader = new StreamReader(path, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            return Parse(reader, path);
        }

        public static ScalaScale ParseText(string text, string? filePath = null)
        {
            using var reader = new StringReader(text ?? string.Empty);
            return Parse(reader, filePath);
        }

        public static ScalaScale Parse(TextReader reader, string? filePath = null)
        {
            ArgumentNullException.ThrowIfNull(reader);

            var lines = ScalaFileLine.ReadAll(reader);
            int cursor = 0;

            // The description is the first line that is not a comment. A blank line
            // IS the description (an empty one) — it must not be skipped, or a file
            // with no description would lose its note count to this slot.
            var descriptionLine = ScalaFileLine.NextNonComment(lines, ref cursor);
            if (descriptionLine is null)
                throw new ScalaFormatException("The file has no description line; a Scala scale file needs one even when it is empty.", filePath);
            var description = descriptionLine.Value.Text.Trim();

            var countLine = ScalaFileLine.NextValue(lines, ref cursor);
            if (countLine is null)
                throw new ScalaFormatException("The file ends before the note count.", filePath);

            var countToken = ScalaFileLine.FirstToken(countLine.Value.Text);
            if (!int.TryParse(countToken, NumberStyles.Integer, CultureInfo.InvariantCulture, out var declaredCount))
                throw new ScalaFormatException($"The note count is not a whole number: \"{countToken}\".", filePath, countLine.Value.Number);
            if (declaredCount < 0)
                throw new ScalaFormatException($"The note count is negative ({declaredCount}).", filePath, countLine.Value.Number);

            var degrees = new List<ScalaPitch>(declaredCount);
            for (int i = 0; i < declaredCount; i++)
            {
                var pitchLine = ScalaFileLine.NextValue(lines, ref cursor);
                if (pitchLine is null)
                    throw new ScalaFormatException(
                        $"The file declares {declaredCount} note(s) but holds only {i}.", filePath);

                degrees.Add(ParsePitch(pitchLine.Value, filePath));
            }

            return new ScalaScale(description, degrees, filePath);
        }

        private static ScalaPitch ParsePitch(ScalaFileLine line, string? filePath)
        {
            var token = ScalaFileLine.FirstToken(line.Text);
            if (token.Length == 0)
                throw new ScalaFormatException("A pitch line is empty.", filePath, line.Number);

            // The format's own rule: a value carrying a period is a cents value,
            // anything else is a ratio. A bare whole number is therefore the ratio
            // n/1, NOT n cents — "2" means the octave, "2.0" means 2 cents.
            if (token.Contains('.'))
            {
                if (!double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out var cents))
                    throw new ScalaFormatException($"\"{token}\" is not a cents value.", filePath, line.Number);
                if (double.IsNaN(cents) || double.IsInfinity(cents))
                    throw new ScalaFormatException($"\"{token}\" is not a finite cents value.", filePath, line.Number);
                return new ScalaPitch(cents, null, null, token);
            }

            long numerator;
            long denominator = 1;
            var slash = token.IndexOf('/');
            if (slash >= 0)
            {
                var left = token[..slash];
                var right = token[(slash + 1)..];
                if (!long.TryParse(left, NumberStyles.Integer, CultureInfo.InvariantCulture, out numerator) ||
                    !long.TryParse(right, NumberStyles.Integer, CultureInfo.InvariantCulture, out denominator))
                    throw new ScalaFormatException($"\"{token}\" is not a ratio of two whole numbers.", filePath, line.Number);
            }
            else if (!long.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out numerator))
            {
                throw new ScalaFormatException($"\"{token}\" is neither a cents value nor a ratio.", filePath, line.Number);
            }

            if (numerator <= 0 || denominator <= 0)
                throw new ScalaFormatException(
                    $"\"{token}\" is not a usable ratio: both numbers must be greater than zero.", filePath, line.Number);

            return ScalaPitch.FromRatio(numerator, denominator);
        }

        /// <summary>
        /// The n equal divisions of the octave, built in memory. n = 12 is standard
        /// equal temperament, which is what every key sounds at when no tuning is
        /// applied — so this is the reference a test compares against.
        /// </summary>
        public static ScalaScale EqualDivisionsOfTheOctave(int divisions)
        {
            if (divisions < 1)
                throw new ArgumentOutOfRangeException(nameof(divisions), divisions, "At least one division is required.");

            var degrees = new List<ScalaPitch>(divisions);
            for (int i = 1; i <= divisions; i++)
                degrees.Add(i == divisions ? ScalaPitch.FromRatio(2, 1) : ScalaPitch.FromCents(1200.0 * i / divisions));

            return new ScalaScale($"{divisions} equal divisions of the octave", degrees);
        }

        public override string ToString() =>
            $"{(string.IsNullOrEmpty(Description) ? "(no description)" : Description)} — {DegreeCount} note(s), period {PeriodCents:0.###} cents";
    }

    /// <summary>
    /// One line of a Scala file with its 1-based number, plus the shared line-walking
    /// both the .scl and .kbm readers do. Kept internal: it is a detail of reading
    /// those two formats, not something a caller has any use for.
    /// </summary>
    internal readonly struct ScalaFileLine
    {
        public ScalaFileLine(string text, int number)
        {
            Text = text;
            Number = number;
        }

        public string Text { get; }

        public int Number { get; }

        public bool IsComment
        {
            get
            {
                foreach (var c in Text)
                {
                    if (char.IsWhiteSpace(c))
                        continue;
                    return c == '!';
                }
                return false; // an all-blank line is not a comment
            }
        }

        public bool IsBlank => Text.AsSpan().IsWhiteSpace();

        public static List<ScalaFileLine> ReadAll(TextReader reader)
        {
            var lines = new List<ScalaFileLine>();
            string? raw;
            int number = 0;
            while ((raw = reader.ReadLine()) is not null)
                lines.Add(new ScalaFileLine(raw, ++number));
            return lines;
        }

        /// <summary>Next line that is not a comment. A blank line qualifies.</summary>
        public static ScalaFileLine? NextNonComment(List<ScalaFileLine> lines, ref int cursor)
        {
            while (cursor < lines.Count)
            {
                var line = lines[cursor++];
                if (!line.IsComment)
                    return line;
            }
            return null;
        }

        /// <summary>Next line carrying a value: neither a comment nor blank.</summary>
        public static ScalaFileLine? NextValue(List<ScalaFileLine> lines, ref int cursor)
        {
            while (cursor < lines.Count)
            {
                var line = lines[cursor++];
                if (!line.IsComment && !line.IsBlank)
                    return line;
            }
            return null;
        }

        /// <summary>
        /// The first whitespace-delimited token of a line. Both formats state that
        /// anything after the value on a line is ignored, so trailing prose on a
        /// pitch line is normal and must not be read as part of the value.
        /// </summary>
        public static string FirstToken(string text)
        {
            var span = text.AsSpan().Trim();
            for (int i = 0; i < span.Length; i++)
            {
                if (char.IsWhiteSpace(span[i]))
                    return span[..i].ToString();
            }
            return span.ToString();
        }
    }
}
