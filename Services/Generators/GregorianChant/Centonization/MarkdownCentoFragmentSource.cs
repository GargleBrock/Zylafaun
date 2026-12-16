using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Zylafaun.Services.Generators.GregorianChant.Corpus;

namespace Zylafaun.Services.Generators.GregorianChant.Centonization
{
    public sealed class MarkdownCentoFragmentSource : ICentoFragmentSource
    {
        private readonly IReadOnlyList<CentoFragment> _fragments;

        public MarkdownCentoFragmentSource(string markdown)
        {
            if (markdown == null) throw new ArgumentNullException(nameof(markdown));
            _fragments = Parse(markdown);
        }

        public static MarkdownCentoFragmentSource LoadFromFile(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("path required", nameof(path));
            return new MarkdownCentoFragmentSource(File.ReadAllText(path));
        }

        public IEnumerable<CentoFragment> GetFragments(int mode, CantusFunctionalKind kind)
            => _fragments.Where(f => f.Mode == mode && f.Kind == kind);

        private static IReadOnlyList<CentoFragment> Parse(string markdown)
        {
            var mode = 0;
            var list = new List<CentoFragment>();

            foreach (var rawLine in markdown.Split('\n'))
            {
                var line = rawLine.Trim();
                if (line.Length == 0) continue;

                var modeMatch = Regex.Match(line, @"^####\s+Mode\s+(?<m>\d+)\b", RegexOptions.IgnoreCase);
                if (modeMatch.Success)
                {
                    mode = int.Parse(modeMatch.Groups["m"].Value, CultureInfo.InvariantCulture);
                    continue;
                }

                if (mode < 1 || mode > 8) continue;

                // Table rows: | **I.1** | D-F-G-a | ... |
                if (!line.StartsWith('|')) continue;
                var cols = line.Split('|').Select(c => c.Trim()).Where(c => c.Length > 0).ToArray();
                if (cols.Length < 2) continue;

                var code = StripMarkdownBold(cols[0]);
                var seq = cols[1];
                if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(seq)) continue;

                if (code.Equals("Code", StringComparison.OrdinalIgnoreCase)) continue;
                if (seq.Equals("Sequence", StringComparison.OrdinalIgnoreCase)) continue;
                if (seq.StartsWith(":---")) continue;

                var kind = InferKind(code);
                if (kind == null) continue;

                // Sequence tokens are note names; we can store them as degrees relative to first token for now.
                var tokens = seq.Split(new[] { '-', ' ' }, StringSplitOptions.RemoveEmptyEntries)
                                .Select(t => t.Trim('.', ',', ';', ':'))
                                .Where(t => t.Length > 0)
                                .ToArray();
                if (tokens.Length == 0) continue;

                var degrees = ToRelativeDegrees(tokens);
                if (degrees.IsDefaultOrEmpty) continue;

                // Markdown-table fragments have no Volpiano backing and no source
                // CantusAnnotatedMelodyEntry, so the Volpiano/metric/back-ref fields
                // are populated with sentinel values:
                //   • Volpiano = ""                      (no raw slice exists)
                //   • LeadingDashCounts = zero-filled    (preserves 1:1 alignment with Degrees)
                //   • SourceMelodyId = ""                (no corpus entry)
                //   • SourcePitchRange = default          (no corpus pitch range)
                //   • FlatClasses = all-None             (no source melody to color from)
                // Construction here does NOT need VolpianoIndexMapService because there
                // is no CantusAnnotatedMelodyEntry to convert against.
                list.Add(new CentoFragment(
                    Mode: mode,
                    Kind: kind.Value,
                    Id: $"md:{mode}:{code}",
                    Label: code,
                    Degrees: degrees,
                    Volpiano: string.Empty,
                    LeadingDashCounts: ImmutableArray.Create(new byte[degrees.Length]),
                    SourceMelodyId: string.Empty,
                    SourcePitchRange: default,
                    FlatClasses: ImmutableArray.Create(
                        new Corpus.FlatInference.StoredFlatClass[degrees.Length])));
            }

            return list;
        }

        private static string StripMarkdownBold(string s)
        {
            s = s.Trim();
            if (s.StartsWith("**", StringComparison.Ordinal) && s.EndsWith("**", StringComparison.Ordinal) && s.Length >= 4)
                return s.Substring(2, s.Length - 4).Trim();
            return s;
        }

        private static CantusFunctionalKind? InferKind(string code)
        {
            if (code.Length == 0) return null;

            // Common prefixes in the document: i (initium), r (recitation), m (mediant), t (termination)
            // Map initium/recitation => Incipit; mediant => Mediation; termination => Termination.
            var c = code.Trim();

            if (c.StartsWith("I.", StringComparison.OrdinalIgnoreCase) || c.Contains(".i.", StringComparison.OrdinalIgnoreCase) || c.Contains("i.", StringComparison.OrdinalIgnoreCase) || c.Contains("Init", StringComparison.OrdinalIgnoreCase) || c.Contains("Intonation", StringComparison.OrdinalIgnoreCase))
                return CantusFunctionalKind.Incipit;

            if (c.StartsWith("R.", StringComparison.OrdinalIgnoreCase) || c.Contains(".r.", StringComparison.OrdinalIgnoreCase) || c.StartsWith("B", StringComparison.OrdinalIgnoreCase))
                return CantusFunctionalKind.Melisma;

            if (c.StartsWith("M.", StringComparison.OrdinalIgnoreCase) || c.Contains(".m.", StringComparison.OrdinalIgnoreCase) || c.StartsWith("C", StringComparison.OrdinalIgnoreCase) || c.Contains("Mediant", StringComparison.OrdinalIgnoreCase) || c.Contains("Mediant", StringComparison.OrdinalIgnoreCase))
                return CantusFunctionalKind.Mediation;

            if (c.StartsWith("T.", StringComparison.OrdinalIgnoreCase) || c.Contains(".t.", StringComparison.OrdinalIgnoreCase) || c.StartsWith("D", StringComparison.OrdinalIgnoreCase))
                return CantusFunctionalKind.Termination;

            return null;
        }

        private static ImmutableArray<int> ToRelativeDegrees(string[] noteTokens)
        {
            // Very rough: map pitch letters A-G into diatonic index, ignore octave/case, ignore accidentals.
            // Then compute relative steps from the first token.
            static int? map(string token)
            {
                if (token.Length == 0) return null;
                char ch = char.ToUpperInvariant(token[0]);
                return ch switch
                {
                    'C' => 0,
                    'D' => 1,
                    'E' => 2,
                    'F' => 3,
                    'G' => 4,
                    'A' => 5,
                    'B' => 6,
                    _ => null
                };
            }

            var mapped = noteTokens.Select(map).Where(v => v.HasValue).Select(v => v!.Value).ToArray();
            if (mapped.Length == 0) return ImmutableArray<int>.Empty;

            int root = mapped[0];
            var rel = mapped.Select(m => m - root).ToImmutableArray();
            return rel;
        }
    }
}
