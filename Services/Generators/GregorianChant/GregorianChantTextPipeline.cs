using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant.Centonization;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Rhythm;

namespace Zylafaun.Services.Generators.GregorianChant
{
    /// <summary>
    /// Minimal text-driven chant stub: syllables -> degree pattern -> a-metric notes on an AmetricSurface channel.
    /// This is a placeholder until full text/syllable/stress/neume pipeline is implemented.
    /// </summary>
    public class GregorianChantTextPipeline
    {
        private readonly int _baseMidi;

        public GregorianChantTextPipeline(int baseMidi = 60)
        {
            _baseMidi = Math.Clamp(baseMidi, 0, 127);
        }

        public int EnsureAmetricChannel(Composition composition, string channelName = "Chant (a-metric)")
        {
            // Stamp generator provenance: a composition carrying a Gregorian a-metric
            // surface channel is, by construction, a Gregorian. Drives the transport's
            // chant-aware "advance to next rest" (for all Gregorian and only Gregorian).
            composition.GeneratorProvenance = Composition.GeneratorGregorian;

            var existing = composition.GetSurfaceChannelsByScoreOrder()
                .FirstOrDefault(c => c.ChannelKind == ChannelKind.AmetricPitchSurface);
            if (existing != null)
                return existing.ChannelIndex;

            int scoreOrder = composition.GetSurfaceChannelsByScoreOrder().Count();
            return composition.CreateAmetricSurfaceChannel(channelName, scoreOrder);
        }

        /// <summary>
        /// Generate a simple a-metric chant line from text. Uses a fixed degree pattern as a placeholder.
        /// </summary>
        public IReadOnlyList<ZyAMNote> GenerateAmetricChant(string text, Composition composition)
        {
            if (composition == null) throw new ArgumentNullException(nameof(composition));

            var tokens = TokenizeWithPunctuation(text);
            var syllables = tokens.Where(t => t.Kind == TokenKind.Syllable).Select(t => t.Text).ToList();

            var channelIndex = EnsureAmetricChannel(composition);
            var measure = composition.Measures.FirstOrDefault();
            var metadata = composition.GetChannelMetadata(channelIndex);
            if (measure == null || metadata == null) return Array.Empty<ZyAMNote>();

            var bar = measure.GetChannelBar(channelIndex) as ChannelBar_AMetricVoice
                      ?? measure.InitializeChannelBar(channelIndex, metadata) as ChannelBar_AMetricVoice;
            if (bar == null) return Array.Empty<ZyAMNote>();

            var template = GregorianRhythmLibrary.Choose(syllables.Count, DetermineCadenceKind(tokens), RhythmDensity.Syllabic);
            var units = GregorianRhythmFitter.FitUnits(template, syllables.Count);

            int mode = GuessModeFromText(tokens);
            var degreePattern = BuildCentoDegreePattern(mode, syllables.Count);

            var notes = new List<ZyAMNote>(syllables.Count);

            ulong cursor = 0;
            int syllableIndex = 0;

            foreach (var token in tokens)
            {
                switch (token.Kind)
                {
                    case TokenKind.Syllable:
                        int degree = degreePattern[syllableIndex % degreePattern.Count];
                        int midi = Math.Clamp(_baseMidi + degree, 0, 127);

                        ulong dur = (ulong)Math.Max(1, units[syllableIndex]);
                        var note = new ZyAMNote(startTime: cursor, duration: dur, pitch: midi, channel: channelIndex);
                        bar.AddEvent(note, composition);
                        notes.Add(note);

                        cursor += dur;
                        syllableIndex++;
                        break;

                    case TokenKind.PauseShort:
                        {
                            const ulong durShort = 1;
                            bar.AddEvent(new ZyAMArtifact("pause-short", startTime: cursor, duration: durShort, channel: channelIndex), composition);
                            cursor += durShort;
                            break;
                        }

                    case TokenKind.PauseMedium:
                        {
                            const ulong durMed = 2;
                            bar.AddEvent(new ZyAMArtifact("pause-medium", startTime: cursor, duration: durMed, channel: channelIndex), composition);
                            cursor += durMed;
                            break;
                        }

                    case TokenKind.PauseLong:
                        {
                            const ulong durLong = 3;
                            bar.AddEvent(new ZyAMArtifact("pause-long", startTime: cursor, duration: durLong, channel: channelIndex), composition);
                            cursor += durLong;
                            break;
                        }
                }
            }

            return notes;
        }

        private static int GuessModeFromText(List<Token> tokens)
        {
            var cadence = DetermineCadenceKind(tokens);
            return cadence == RhythmCadenceKind.Final ? 1 : 2;
        }

        /// <summary>
        /// Builds a centonized degree pattern (incipit + mediation + termination) for preview/testing
        /// without requiring a <see cref="Composition"/>. Uses the same source resolution chain as
        /// the in-pipeline generator: Cantus generated index ? markdown catalog ? inline fallback.
        /// </summary>
        public static IReadOnlyList<int> BuildPreviewDegreePattern(int mode, int syllables, int seed)
        {
            return BuildCentoDegreePattern(mode, syllables, new Random(seed));
        }

        private static IReadOnlyList<int> BuildCentoDegreePattern(int mode, int syllables)
            => BuildCentoDegreePattern(mode, syllables, new Random(HashCode.Combine(mode, syllables)));

        private static IReadOnlyList<int> BuildCentoDegreePattern(int mode, int syllables, Random rng)
        {
            var fallback = new List<int>(new[] { 0, 1, 0, -1 });
            if (syllables <= 0) return fallback;

            // D288: the Cantus corpus source is quotation and sits behind the
            // policy gate; the markdown catalog (scholarship formulas, not the
            // Cantus corpus) and the inline fallback remain.
            ICentoFragmentSource source =
                (CorpusQuotationPolicy.QuotationEnabled ? TryCreateCantusSource() : null)
                ?? TryCreateMarkdownSource() ?? new InlineFallbackCentoFragmentSource();
            var picker = new CentoFragmentPicker(source);

            int incLen = Math.Clamp(syllables / 4, 2, 8);
            int medLen = Math.Clamp(syllables / 2, 2, 14);
            int termLen = Math.Clamp(syllables / 4, 2, 10);

            var incipit = picker.PickOrFallbackDegrees(mode, CantusFunctionalKind.Incipit, incLen, rng, fallback);
            var mediation = picker.PickOrFallbackDegrees(mode, CantusFunctionalKind.Mediation, medLen, rng, fallback);
            var termination = picker.PickOrFallbackDegrees(mode, CantusFunctionalKind.Termination, termLen, rng, fallback);

            var combined = new List<int>(incipit.Count + mediation.Count + termination.Count);
            combined.AddRange(incipit);
            combined.AddRange(mediation);
            combined.AddRange(termination);

            if (combined.Count == 0) return fallback;
            return combined;
        }

        private static ICentoFragmentSource? TryCreateCantusSource()
        {
            if (!CantusGeneratedDataAccess.HasGeneratedFunctionalIndex) return null;
            if (!CantusGeneratedDataAccess.HasGeneratedMelodyCorpus) return null;

            var index = CantusGeneratedDataAccess.TryGetGeneratedFunctionalIndex();
            if (index == null) return null;

            var melodies = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
            if (melodies == null) return null;

            return new CantusIndexCentoFragmentSource(index, melodies);
        }

        private static ICentoFragmentSource? TryCreateMarkdownSource()
        {
            try
            {
                var path = System.IO.Path.Combine(AppContext.BaseDirectory, "md files", "GregorianCentonizationCentos.md");
                if (!System.IO.File.Exists(path)) return null;
                return MarkdownCentoFragmentSource.LoadFromFile(path);
            }
            catch
            {
                return null;
            }
        }

        private sealed class InlineFallbackCentoFragmentSource : ICentoFragmentSource
        {
            public IEnumerable<CentoFragment> GetFragments(int mode, CantusFunctionalKind kind)
            {
                // Preserve prior behavior deterministically.
                // Inline fallback has no Volpiano backing and no source CantusAnnotatedMelodyEntry,
                // so the Volpiano/metric/back-ref fields are populated with sentinel values
                // (empty Volpiano, zero-filled length-aligned metric data, empty MelodyId,
                // default PitchIndexRange). Construction here does NOT need
                // VolpianoIndexMapService because there is no entry to convert against.
                var degrees = new[] { 0, 1, 0, -1 }.ToImmutableArray();
                yield return new CentoFragment(
                    mode,
                    kind,
                    "inline:fallback",
                    "fallback",
                    degrees,
                    Volpiano: string.Empty,
                    LeadingDashCounts: ImmutableArray.Create(new byte[degrees.Length]),
                    SourceMelodyId: string.Empty,
                    SourcePitchRange: default,
                    FlatClasses: ImmutableArray.Create(
                        new Corpus.FlatInference.StoredFlatClass[degrees.Length]));
            }
        }

        private enum TokenKind { Syllable, PauseShort, PauseMedium, PauseLong }
        private readonly record struct Token(TokenKind Kind, string Text);

        private static List<Token> TokenizeWithPunctuation(string text)
        {
            var result = new List<Token>();
            if (string.IsNullOrWhiteSpace(text)) return result;

            // Very simple: split words, but preserve punctuation pauses.
            var parts = text.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var raw in parts)
            {
                string w = raw.Trim();
                if (w.Length == 0) continue;

                // peel trailing punctuation
                char last = w[w.Length - 1];
                string core = ".,;:!?".Contains(last) ? w.Substring(0, w.Length - 1) : w;

                if (!string.IsNullOrWhiteSpace(core))
                {
                    // TODO: real syllabification; for now "syllable" == word
                    result.Add(new Token(TokenKind.Syllable, core));
                }

                if (last == ',') result.Add(new Token(TokenKind.PauseShort, ","));
                else if (last == ';' || last == ':') result.Add(new Token(TokenKind.PauseMedium, last.ToString()));
                else if (last == '.' || last == '!' || last == '?') result.Add(new Token(TokenKind.PauseLong, last.ToString()));
            }

            return result;
        }

        private static RhythmCadenceKind DetermineCadenceKind(List<Token> tokens)
        {
            for (int i = tokens.Count - 1; i >= 0; i--)
            {
                if (tokens[i].Kind == TokenKind.PauseLong)
                    return RhythmCadenceKind.Final;
                if (tokens[i].Kind == TokenKind.PauseShort || tokens[i].Kind == TokenKind.PauseMedium)
                    return RhythmCadenceKind.Medial;
            }
            return RhythmCadenceKind.Final;
        }
    }
}
