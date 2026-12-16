using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Generators.GregorianChant.Corpus
{
    public static class CantusDerivedCodegenService
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = false
        };

        public static void WriteGeneratedSources(
            string repositoryRoot,
            CantusMelodyCorpus sourceCorpus,
            CantusMelodyCorpus inferredCorpus,
            CantusFunctionalIndex functionalIndex)
        {
            if (string.IsNullOrWhiteSpace(repositoryRoot)) throw new ArgumentException("repositoryRoot required", nameof(repositoryRoot));
            if (sourceCorpus == null) throw new ArgumentNullException(nameof(sourceCorpus));
            if (inferredCorpus == null) throw new ArgumentNullException(nameof(inferredCorpus));
            if (functionalIndex == null) throw new ArgumentNullException(nameof(functionalIndex));

            // Load genre data from Genre.json if available
            var genreMap = CantusGenreLoader.LoadGenreMapFromRepository(repositoryRoot);

            // Build shared mode defaults once so both main app and DataAnalytics outputs stay in sync.
            var modeDefaultsByMode = BuildModeDefaults(inferredCorpus);

            // Main app embedded sources (unchanged behavior).
            var outDir = Path.Combine(repositoryRoot, "Generated", "Cantus");
            Directory.CreateDirectory(outDir);

            WriteFunctionalIndexSource(Path.Combine(outDir, "GeneratedCantusFunctionalIndex.cs"), functionalIndex);
            WriteModeDefaultsSource(Path.Combine(outDir, "GeneratedCantusModeDefaults.cs"), modeDefaultsByMode);
            WriteMelodyCorpusSource(Path.Combine(outDir, "GeneratedCantusMelodyCorpus.cs"), sourceCorpus, genreMap);

            // DataAnalytics project payloads for offline analysis.
            var analyticsDir = Path.Combine(repositoryRoot, "DataAnalytics", "Generated", "Cantus");
            Directory.CreateDirectory(analyticsDir);

            WriteAnalyticsFunctionalIndex(Path.Combine(analyticsDir, "GeneratedCantusFunctionalIndex.cs"), functionalIndex);
            WriteAnalyticsModeDefaults(Path.Combine(analyticsDir, "GeneratedCantusModeDefaults.cs"), modeDefaultsByMode);
            WriteAnalyticsMelodyCorpus(Path.Combine(analyticsDir, "GeneratedCantusMelodyCorpus.cs"), sourceCorpus, genreMap);
        }

        /// <summary>
        /// Re-parses the existing GeneratedCantusMelodyCorpus.cs file using the corrected CantusMelodyParser,
        /// extracting melody entries and regenerating with correct RelativeSteps arrays.
        /// </summary>
        /// <param name="repositoryRoot">Root of the repository containing Generated/Cantus.</param>
        /// <returns>The number of melody entries reparsed.</returns>
        public static int ReparseGeneratedCorpus(string repositoryRoot)
            => ReparseGeneratedCorpus(repositoryRoot, CancellationToken.None, progress: null);

        /// <summary>
        /// Re-parses the existing GeneratedCantusMelodyCorpus.cs file using the corrected CantusMelodyParser,
        /// extracting melody entries and regenerating with correct RelativeSteps arrays.
        /// </summary>
        /// <param name="repositoryRoot">Root of the repository containing Generated/Cantus.</param>
        /// <param name="cancellationToken">Cancellation token for cooperative cancellation.</param>
        /// <param name="progress">Optional progress callback for status messages.</param>
        /// <returns>The number of melody entries reparsed.</returns>
        public static int ReparseGeneratedCorpus(string repositoryRoot, CancellationToken cancellationToken, IProgress<string>? progress)
        {
            if (string.IsNullOrWhiteSpace(repositoryRoot))
                throw new ArgumentException("repositoryRoot required", nameof(repositoryRoot));

            cancellationToken.ThrowIfCancellationRequested();

            var generatedPath = Path.Combine(repositoryRoot, "Generated", "Cantus", "GeneratedCantusMelodyCorpus.cs");
            if (!File.Exists(generatedPath))
                throw new FileNotFoundException("Generated corpus file not found.", generatedPath);

            progress?.Report("Reading generated melody corpus source...");

            var content = File.ReadAllText(generatedPath, Encoding.UTF8);

            // Load genre data from Genre.json if available
            var genreMap = CantusGenreLoader.LoadGenreMapFromRepository(repositoryRoot);

            // Regex to match each CantusMelodyEntry constructor call:
            // New format: new CantusMelodyEntry("ID", "Genre", Mode, "RawVolpiano", ImmutableArray.Create<int>(...))
            // Old format (backward compat): new CantusMelodyEntry("ID", Mode, "RawVolpiano", ImmutableArray.Create<int>(...), "Genre"?)
            var newFormatPattern = new Regex(
                @"new\s+CantusMelodyEntry\s*\(\s*""(?<id>[^""]+)"",\s*""(?<genre>[^""]*)"",\s*(?<mode>\d+),\s*""(?<raw>[^""]*)"",\s*ImmutableArray\.Create<int>\([^)]*\)\s*\)",
                RegexOptions.Compiled | RegexOptions.Singleline);

            var oldFormatPattern = new Regex(
                @"new\s+CantusMelodyEntry\s*\(\s*""(?<id>[^""]+)"",\s*(?<mode>\d+),\s*""(?<raw>[^""]*)"",\s*ImmutableArray\.Create<int>\([^)]*\)(?:\s*,\s*""(?<genre>[^""]*)"")?\s*\)",
                RegexOptions.Compiled | RegexOptions.Singleline);

            var matches = newFormatPattern.Matches(content);
            bool isNewFormat = matches.Count > 0;
            if (!isNewFormat)
                matches = oldFormatPattern.Matches(content);

            if (matches.Count == 0)
                throw new InvalidOperationException("No CantusMelodyEntry entries found in generated file.");

            progress?.Report($"Found {matches.Count} generated melody entries to reparse.");

            // Extract and reparse each entry
            var entries = new List<CantusMelodyEntry>(matches.Count);
            for (int i = 0; i < matches.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var match = matches[i];
                var melodyId = match.Groups["id"].Value;
                var mode = int.Parse(match.Groups["mode"].Value, CultureInfo.InvariantCulture);
                var rawVolpiano = match.Groups["raw"].Value;

                // Get genre from Genre.json (preferred) or from existing generated file (fallback)
                var genre = genreMap.TryGetValue(melodyId, out var g) ? g : 
                    (match.Groups["genre"].Success ? match.Groups["genre"].Value : "");

                // Unescape C# string escapes (\\, \", \r, \n)
                rawVolpiano = rawVolpiano
                    .Replace("\\n", "\n")
                    .Replace("\\r", "\r")
                    .Replace("\\\"", "\"")
                    .Replace("\\\\", "\\");

                // Re-parse with corrected parser, including genre
                var reparsed = CantusMelodyParser.Parse(melodyId, mode, rawVolpiano, genre);
                entries.Add(reparsed);

                if ((i + 1) % 250 == 0 || i + 1 == matches.Count)
                    progress?.Report($"Reparsed {i + 1}/{matches.Count} melody entries...");
            }

            // Extract Source and License from the existing file
            var sourceMatch = Regex.Match(content, @"new\s+CantusMelodyCorpus\s*\(\s*""(?<source>[^""]*)"",\s*""(?<license>[^""]*)""");
            string source = sourceMatch.Success ? sourceMatch.Groups["source"].Value : "cantusindex.org";
            string license = sourceMatch.Success ? sourceMatch.Groups["license"].Value : "CC BY-NC-SA 4.0";

            // Unescape
            source = source.Replace("\\n", "\n").Replace("\\r", "\r").Replace("\\\"", "\"").Replace("\\\\", "\\");
            license = license.Replace("\\n", "\n").Replace("\\r", "\r").Replace("\\\"", "\"").Replace("\\\\", "\\");

            // Rebuild corpus
            var corpus = new CantusMelodyCorpus(source, license, ImmutableArray.CreateRange(entries));

            // Write corrected melody corpus file (genre data already incorporated from Genre.json)
            progress?.Report("Writing regenerated melody corpus source...");
            cancellationToken.ThrowIfCancellationRequested();
            WriteMelodyCorpusSource(generatedPath, corpus, genreMap);

            // Rebuild mode defaults from the corrected corpus
            progress?.Report("Computing mode statistics diagnostics...");
            cancellationToken.ThrowIfCancellationRequested();
            var stats = CantusModeStatisticsExtractor.Compute(corpus);
            
            // Write diagnostic output to verify statistics
            var diagPath = Path.Combine(repositoryRoot, "Generated", "Cantus", "ModeStatisticsDiagnostic.txt");
            var diagSb = new StringBuilder();
            diagSb.AppendLine($"Generated: {DateTime.Now:O}");
            diagSb.AppendLine($"Corpus entries: {corpus.Melodies.Length}");
            diagSb.AppendLine();
            foreach (var kvp in stats.OrderBy(k => k.Key))
            {
                var s = kvp.Value;
                diagSb.AppendLine($"Mode {s.Mode}: Dominant={s.DominantRelative}, Melodies={s.MelodyCount}");
                diagSb.AppendLine($"  DegreeFrequency:");
                foreach (var df in s.DegreeFrequency.OrderByDescending(d => d.Value).Take(8))
                {
                    diagSb.AppendLine($"    [{df.Key}] = {df.Value:P2}");
                }
                diagSb.AppendLine();
            }
            File.WriteAllText(diagPath, diagSb.ToString());

            // Write suspicious entries diagnostic (pitch centroid far from expected modal region)
            var suspiciousPath = Path.Combine(repositoryRoot, "Generated", "Cantus", "SuspiciousEntriesDiagnostic.txt");
            var suspiciousSb = new StringBuilder();
            suspiciousSb.AppendLine($"Generated: {DateTime.Now:O}");
            suspiciousSb.AppendLine("Entries with pitch centroid far from expected modal region");
            suspiciousSb.AppendLine("(Expected: authentic modes center around final 0 to dominant ~4-5)");
            suspiciousSb.AppendLine();

            // Expected dominant by mode (approximate)
            var expectedDominant = new Dictionary<int, int>
            {
                [1] = 4, [2] = 4,  // D modes, dominant A
                [3] = 4, [4] = 4,  // E modes, dominant B (but often treated as 4)
                [5] = 4, [6] = 4,  // F modes, dominant C
                [7] = 4, [8] = 4   // G modes, dominant D
            };

            int suspiciousCount = 0;
            foreach (var m in corpus.Melodies)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (m.RelativeSteps.IsDefaultOrEmpty || m.RelativeSteps.Length < 3)
                    continue;

                // Compute centroid
                double centroid = m.RelativeSteps.Average();
                int minDegree = m.RelativeSteps.Min();
                int maxDegree = m.RelativeSteps.Max();

                // Expected range for a mode: roughly -2 to +8 for authentic, -5 to +5 for plagal
                // Flag if centroid is far from expected (above 5 suggests upper-register anomaly)
                bool isSuspicious = false;
                string reason = "";

                if (centroid > 6.0)
                {
                    isSuspicious = true;
                    reason = $"Centroid too high ({centroid:F1}) - may be transposed or wrong mode";
                }
                else if (centroid < -2.0)
                {
                    isSuspicious = true;
                    reason = $"Centroid too low ({centroid:F1}) - may be transposed or wrong mode";
                }
                else if (minDegree > 4)
                {
                    isSuspicious = true;
                    reason = $"All degrees above dominant (min={minDegree}) - likely transposition issue";
                }
                else if (maxDegree < -2)
                {
                    isSuspicious = true;
                    reason = $"All degrees below final (max={maxDegree}) - likely transposition issue";
                }

                if (isSuspicious)
                {
                    suspiciousCount++;
                    suspiciousSb.AppendLine($"{m.MelodyId} (Mode {m.Mode}): {reason}");
                    suspiciousSb.AppendLine($"  Range: [{minDegree}, {maxDegree}], Centroid: {centroid:F2}");
                    suspiciousSb.AppendLine($"  Degrees: [{string.Join(", ", m.RelativeSteps.Take(15))}{(m.RelativeSteps.Length > 15 ? ", ..." : "")}]");
                    suspiciousSb.AppendLine();
                }
            }

            suspiciousSb.Insert(suspiciousSb.ToString().IndexOf('\n') + 1, $"Suspicious entries: {suspiciousCount} of {corpus.Melodies.Length}\n");
            File.WriteAllText(suspiciousPath, suspiciousSb.ToString());

            // Ductus vs Full Melody Analysis
            progress?.Report("Writing ductus/full melody diagnostics...");
            cancellationToken.ThrowIfCancellationRequested();
            WriteDuctusAnalysis(repositoryRoot, corpus);

            // Contour Classification Analysis
            progress?.Report("Writing contour diagnostics...");
            cancellationToken.ThrowIfCancellationRequested();
            WriteContourAnalysis(repositoryRoot, corpus);
            
            progress?.Report("Building generated mode defaults and functional index...");
            cancellationToken.ThrowIfCancellationRequested();
            var modeDefaultsByMode = BuildModeDefaults(corpus);
            var modeDefaultsPath = Path.Combine(repositoryRoot, "Generated", "Cantus", "GeneratedCantusModeDefaults.cs");
            WriteModeDefaultsSource(modeDefaultsPath, modeDefaultsByMode);

            // Rebuild functional index from the corrected corpus
            var (_, functionalIndex) = CantusFunctionalDatasetBuilder.Build(corpus);
            var functionalIndexPath = Path.Combine(repositoryRoot, "Generated", "Cantus", "GeneratedCantusFunctionalIndex.cs");
            WriteFunctionalIndexSource(functionalIndexPath, functionalIndex);

            // Also update DataAnalytics versions
            var analyticsDir = Path.Combine(repositoryRoot, "DataAnalytics", "Generated", "Cantus");
            if (Directory.Exists(analyticsDir))
            {
                cancellationToken.ThrowIfCancellationRequested();
                WriteAnalyticsMelodyCorpus(Path.Combine(analyticsDir, "GeneratedCantusMelodyCorpus.cs"), corpus, genreMap);
                WriteAnalyticsModeDefaults(Path.Combine(analyticsDir, "GeneratedCantusModeDefaults.cs"), modeDefaultsByMode);
                WriteAnalyticsFunctionalIndex(Path.Combine(analyticsDir, "GeneratedCantusFunctionalIndex.cs"), functionalIndex);
            }

            progress?.Report("Reparse complete.");

            return entries.Count;
        }

        private static void WriteFunctionalIndexSource(string path, CantusFunctionalIndex index)
        {
            var sb = new StringBuilder(256 * 1024);
            sb.AppendLine("// <auto-generated />");
            sb.AppendLine("using System;");
            sb.AppendLine("using System.Collections.Immutable;");
            sb.AppendLine("using Zylafaun.Services.Generators.GregorianChant.Corpus;");
            sb.AppendLine();
            sb.AppendLine("namespace Zylafaun.Generated.Cantus");
            sb.AppendLine("{");
            sb.AppendLine("    internal static class GeneratedCantusFunctionalIndex");
            sb.AppendLine("    {");
            sb.AppendLine("        private static CantusFunctionalIndex? _cached;");
            sb.AppendLine();
            sb.AppendLine("        public static CantusFunctionalIndex Get()");
            sb.AppendLine("        {");
            sb.AppendLine("            if (_cached != null) return _cached;");
            sb.AppendLine();
            sb.AppendLine($"            var obj = new CantusFunctionalIndex(\"{EscapeString(index.Source)}\", \"{EscapeString(index.License)}\",");
            sb.AppendLine("                ImmutableArray.Create(");

            for (int mi = 0; mi < index.Modes.Length; mi++)
            {
                var modeBucket = index.Modes[mi];
                sb.Append("                    new CantusFunctionalIndexModeBucket(");
                sb.Append(modeBucket.Mode);
                sb.AppendLine(",");
                sb.AppendLine("                        ImmutableArray.Create(");

                for (int fi = 0; fi < modeBucket.Functions.Length; fi++)
                {
                    var functionBucket = modeBucket.Functions[fi];
                    sb.Append("                            new CantusFunctionalIndexFunctionBucket(");
                    sb.Append("CantusFunctionalKind.");
                    sb.Append(functionBucket.Kind);
                    sb.AppendLine(",");
                    sb.AppendLine("                                ImmutableArray.Create(");

                    for (int ii = 0; ii < functionBucket.Items.Length; ii++)
                    {
                        var item = functionBucket.Items[ii];
                        sb.Append("                                    new CantusFunctionalIndexItem(");
                        sb.Append("\"");
                        sb.Append(EscapeString(item.MelodyId));
                        sb.Append("\", ");
                        sb.Append("new PitchIndexRange(");
                        sb.Append(item.Range.StartIndex);
                        sb.Append(", ");
                        sb.Append(item.Range.EndIndex);
                        sb.Append(")");
                        sb.Append(", ");
                        sb.Append(item.Confidence.ToString("0.0################", CultureInfo.InvariantCulture));
                        sb.Append(")");
                        sb.AppendLine(ii == functionBucket.Items.Length - 1 ? string.Empty : ",");
                    }

                    sb.Append("                                )");
                    sb.AppendLine(")" + (fi == modeBucket.Functions.Length - 1 ? string.Empty : ","));
                }

                sb.Append("                        )");
                sb.AppendLine(")" + (mi == index.Modes.Length - 1 ? string.Empty : ","));
            }

            sb.AppendLine("                ));");
            sb.AppendLine();
            sb.AppendLine("            _cached = obj;");
            sb.AppendLine("            return obj;");
            sb.AppendLine("        }");
            sb.AppendLine("    }");
            sb.AppendLine("}");

            File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        }

        private static void WriteAnalyticsFunctionalIndex(string path, CantusFunctionalIndex index)
        {
            var sb = new StringBuilder(256 * 1024);
            sb.AppendLine("// <auto-generated />");
            sb.AppendLine("using System;");
            sb.AppendLine("using System.Collections.Generic;");
            sb.AppendLine("using System.Collections.Immutable;");
            sb.AppendLine();
            sb.AppendLine("namespace Zylafaun.DataAnalytics.Generated.Cantus");
            sb.AppendLine("{");
            sb.AppendLine("    public static class GeneratedCantusFunctionalIndex");
            sb.AppendLine("    {");
            sb.AppendLine("        private static CantusFunctionalIndexDto? _cached;");
            sb.AppendLine();
            sb.AppendLine("        public static CantusFunctionalIndexDto Get()");
            sb.AppendLine("        {");
            sb.AppendLine("            if (_cached != null) return _cached;");
            sb.AppendLine();
            sb.AppendLine($"            var obj = new CantusFunctionalIndexDto(\"{EscapeString(index.Source)}\", \"{EscapeString(index.License)}\",");
            sb.AppendLine("                ImmutableArray.Create(");

            for (int mi = 0; mi < index.Modes.Length; mi++)
            {
                var modeBucket = index.Modes[mi];
                sb.Append("                    new CantusFunctionalIndexModeBucketDto(");
                sb.Append(modeBucket.Mode);
                sb.AppendLine(",");
                sb.AppendLine("                        ImmutableArray.Create(");

                for (int fi = 0; fi < modeBucket.Functions.Length; fi++)
                {
                    var functionBucket = modeBucket.Functions[fi];
                    sb.Append("                            new CantusFunctionalIndexFunctionBucketDto(");
                    sb.Append("CantusFunctionalKindDto.");
                    sb.Append(functionBucket.Kind);
                    sb.AppendLine(",");
                    sb.AppendLine("                                ImmutableArray.Create(");

                    for (int ii = 0; ii < functionBucket.Items.Length; ii++)
                    {
                        var item = functionBucket.Items[ii];
                        sb.Append("                                    new CantusFunctionalIndexItemDto(");
                        sb.Append("\"");
                        sb.Append(EscapeString(item.MelodyId));
                        sb.Append("\", ");
                        sb.Append("new CantusIndexRangeDto(");
                        sb.Append(item.Range.StartIndex);
                        sb.Append(", ");
                        sb.Append(item.Range.EndIndex);
                        sb.Append(")");
                        sb.Append(", ");
                        sb.Append(item.Confidence.ToString("0.0################", CultureInfo.InvariantCulture));
                        sb.Append(")");
                        sb.AppendLine(ii == functionBucket.Items.Length - 1 ? string.Empty : ",");
                    }

                    sb.Append("                                )");
                    sb.AppendLine(")" + (fi == modeBucket.Functions.Length - 1 ? string.Empty : ","));
                }

                sb.Append("                        )");
                sb.AppendLine(")" + (mi == index.Modes.Length - 1 ? string.Empty : ","));
            }

            sb.AppendLine("                ));");
            sb.AppendLine();
            sb.AppendLine("            _cached = obj;");
            sb.AppendLine("            return obj;");
            sb.AppendLine("        }");
            sb.AppendLine("    }");
            sb.AppendLine();
            sb.AppendLine("    public sealed record CantusFunctionalIndexDto(string Source, string License, ImmutableArray<CantusFunctionalIndexModeBucketDto> Modes);");
            sb.AppendLine("    public sealed record CantusFunctionalIndexModeBucketDto(int Mode, ImmutableArray<CantusFunctionalIndexFunctionBucketDto> Functions);");
            sb.AppendLine("    public sealed record CantusFunctionalIndexFunctionBucketDto(CantusFunctionalKindDto Kind, ImmutableArray<CantusFunctionalIndexItemDto> Items);");
            sb.AppendLine("    public sealed record CantusFunctionalIndexItemDto(string MelodyId, CantusIndexRangeDto Range, double Confidence);");
            sb.AppendLine("    public readonly record struct CantusIndexRangeDto(int StartIndex, int EndIndex);");
            sb.AppendLine("    public enum CantusFunctionalKindDto { Incipit = 0, Mediation = 1, Termination = 2, Melisma = 3 }");
            sb.AppendLine("}");

            File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        }

        private static void WriteAnalyticsModeDefaults(string path, IReadOnlyDictionary<int, ModeProfileDefaults> defaultsByMode)
        {
            var sb = new StringBuilder(64 * 1024);
            sb.AppendLine("// <auto-generated />");
            sb.AppendLine("using System;");
            sb.AppendLine("using System.Collections.Generic;");
            sb.AppendLine();
            sb.AppendLine("namespace Zylafaun.DataAnalytics.Generated.Cantus");
            sb.AppendLine("{");
            sb.AppendLine("    public static class GeneratedCantusModeDefaults");
            sb.AppendLine("    {");
            sb.AppendLine("        private static IReadOnlyDictionary<int, ModeProfileDefaultsDto>? _cached;");
            sb.AppendLine();
            sb.AppendLine("        public static IReadOnlyDictionary<int, ModeProfileDefaultsDto> GetAll()");
            sb.AppendLine("        {");
            sb.AppendLine("            if (_cached != null) return _cached;");
            sb.AppendLine("            var dict = new Dictionary<int, ModeProfileDefaultsDto>(8);");

            for (int mode = 1; mode <= 8; mode++)
            {
                var d = defaultsByMode[mode];
                sb.AppendLine($"            dict[{mode}] = new ModeProfileDefaultsDto");
                sb.AppendLine("            {");
                sb.AppendLine($"                ModeNumber = {d.ModeNumber},");
                sb.AppendLine($"                IsAuthentic = {(d.IsAuthentic ? "true" : "false")},");
                sb.AppendLine($"                Final = {d.Final},");
                sb.AppendLine($"                Dominant = {d.Dominant},");
                sb.AppendLine($"                AmbitusLow = {d.AmbitusLow},");
                sb.AppendLine($"                AmbitusHigh = {d.AmbitusHigh},");

                sb.AppendLine("                PreferredDegrees = new Dictionary<int, float>");
                sb.AppendLine("                {");
                foreach (var kvp in d.PreferredDegrees.OrderBy(k => k.Key))
                {
                    sb.AppendLine($"                    [{kvp.Key}] = {kvp.Value.ToString("0.0################", CultureInfo.InvariantCulture)}f,");
                }
                sb.AppendLine("                },");

                sb.AppendLine("                AvoidedDegrees = new Dictionary<int, float>");
                sb.AppendLine("                {");
                foreach (var kvp in d.AvoidedDegrees.OrderBy(k => k.Key))
                {
                    sb.AppendLine($"                    [{kvp.Key}] = {kvp.Value.ToString("0.0################", CultureInfo.InvariantCulture)}f,");
                }
                sb.AppendLine("                },");

                sb.AppendLine("                IncipitPreferredDegrees = new Dictionary<int, float>");
                sb.AppendLine("                {");
                foreach (var kvp in d.IncipitPreferredDegrees.OrderBy(k => k.Key))
                {
                    sb.AppendLine($"                    [{kvp.Key}] = {kvp.Value.ToString("0.0################", CultureInfo.InvariantCulture)}f,");
                }
                sb.AppendLine("                },");
                sb.AppendLine($"                IncipitLockInWindowSize = {d.IncipitLockInWindowSize},");
                sb.AppendLine("                ConfusionPriorityModes = new List<int>");
                sb.AppendLine("                {");
                foreach (var rival in d.ConfusionPriorityModes)
                {
                    sb.AppendLine($"                    {rival},");
                }
                sb.AppendLine("                },");

                sb.AppendLine("                RecitingTonePolicy = new RecitingTonePolicyDto");
                sb.AppendLine("                {");
                sb.AppendLine($"                    DominantAttractionWeight = {d.RecitingTonePolicy.DominantAttractionWeight.ToString("0.0################", CultureInfo.InvariantCulture)}f,");
                sb.AppendLine($"                    AllowedRecitationDeviation = {d.RecitingTonePolicy.AllowedRecitationDeviation},");
                sb.AppendLine($"                    RecitationStabilityBonus = {d.RecitingTonePolicy.RecitationStabilityBonus.ToString("0.0################", CultureInfo.InvariantCulture)}f,");
                sb.AppendLine($"                    RecitationDeviationPenalty = {d.RecitingTonePolicy.RecitationDeviationPenalty.ToString("0.0################", CultureInfo.InvariantCulture)}f,");
                sb.AppendLine("                }");

                sb.AppendLine("            };");
            }

            sb.AppendLine();
            sb.AppendLine("            _cached = dict;");
            sb.AppendLine("            return dict;");
            sb.AppendLine("        }");
            sb.AppendLine("    }");
            sb.AppendLine();
            sb.AppendLine("    public sealed class ModeProfileDefaultsDto");
            sb.AppendLine("    {");
            sb.AppendLine("        public int ModeNumber { get; set; }");
            sb.AppendLine("        public bool IsAuthentic { get; set; }");
            sb.AppendLine("        public int Final { get; set; }");
            sb.AppendLine("        public int Dominant { get; set; }");
            sb.AppendLine("        public int AmbitusLow { get; set; }");
            sb.AppendLine("        public int AmbitusHigh { get; set; }");
            sb.AppendLine("        public Dictionary<int, float> PreferredDegrees { get; set; } = new();");
            sb.AppendLine("        public Dictionary<int, float> AvoidedDegrees { get; set; } = new();");
            sb.AppendLine("        public Dictionary<int, float> IncipitPreferredDegrees { get; set; } = new();");
            sb.AppendLine("        public int IncipitLockInWindowSize { get; set; }");
            sb.AppendLine("        public List<int> ConfusionPriorityModes { get; set; } = new();");
            sb.AppendLine("        public RecitingTonePolicyDto RecitingTonePolicy { get; set; } = new();");
            sb.AppendLine("    }");
            sb.AppendLine();
            sb.AppendLine("    public sealed class RecitingTonePolicyDto");
            sb.AppendLine("    {");
            sb.AppendLine("        public float DominantAttractionWeight { get; set; }");
            sb.AppendLine("        public int AllowedRecitationDeviation { get; set; }");
            sb.AppendLine("        public float RecitationStabilityBonus { get; set; }");
            sb.AppendLine("        public float RecitationDeviationPenalty { get; set; }");
            sb.AppendLine("    }");
            sb.AppendLine("}");

            File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        }

        private static void WriteAnalyticsMelodyCorpus(string path, CantusMelodyCorpus corpus, IReadOnlyDictionary<string, string> genreMap)
        {
            var sb = new StringBuilder(256 * 1024);
            sb.AppendLine("// <auto-generated />");
            sb.AppendLine("using System;");
            sb.AppendLine("using System.Collections.Generic;");
            sb.AppendLine("using System.Collections.Immutable;");
            sb.AppendLine();
            sb.AppendLine("namespace Zylafaun.DataAnalytics.Generated.Cantus");
            sb.AppendLine("{");
            sb.AppendLine("    public static class GeneratedCantusMelodyCorpus");
            sb.AppendLine("    {");
            sb.AppendLine("        private static CantusMelodyCorpusDto? _cached;");
            sb.AppendLine();
            sb.AppendLine("        public static CantusMelodyCorpusDto Get()");
            sb.AppendLine("        {");
            sb.AppendLine("            if (_cached != null) return _cached;");
            sb.AppendLine();
            sb.AppendLine("            var melodies = ImmutableArray.Create(");

            for (int i = 0; i < corpus.Melodies.Length; i++)
            {
                var m = corpus.Melodies[i];
                var genre = genreMap.TryGetValue(m.MelodyId, out var g) ? g : "";

                sb.Append("                new CantusMelodyEntryDto(");
                sb.Append("\"");
                sb.Append(EscapeString(m.MelodyId));
                sb.Append("\", ");
                sb.Append("\"");
                sb.Append(EscapeString(genre));
                sb.Append("\", ");
                sb.Append(m.Mode);
                sb.Append(", ");
                sb.Append("\"");
                sb.Append(EscapeString(m.Raw));
                sb.Append("\", ");
                sb.Append("ImmutableArray.Create<int>(");
                for (int s = 0; s < m.RelativeSteps.Length; s++)
                {
                    sb.Append(m.RelativeSteps[s]);
                    if (s < m.RelativeSteps.Length - 1) sb.Append(", ");
                }
                sb.Append(")");
                sb.Append(", ");
                if (corpus.ListPageByMelodyId != null && corpus.ListPageByMelodyId.TryGetValue(m.MelodyId, out var page))
                {
                    sb.Append(page);
                }
                else
                {
                    sb.Append("(int?)null");
                }
                sb.Append(")");
                sb.AppendLine(i == corpus.Melodies.Length - 1 ? string.Empty : ",");
            }

            sb.AppendLine("            );");
            sb.AppendLine();

            sb.AppendLine("            var listPageByMelodyId = new Dictionary<string, int>();");
            if (corpus.ListPageByMelodyId != null && corpus.ListPageByMelodyId.Count > 0)
            {
                foreach (var kvp in corpus.ListPageByMelodyId.OrderBy(k => k.Key, StringComparer.Ordinal))
                {
                    sb.AppendLine($"            listPageByMelodyId[\"{EscapeString(kvp.Key)}\"] = {kvp.Value};");
                }
            }

            sb.AppendLine();
            sb.AppendLine($"            var obj = new CantusMelodyCorpusDto(\"{EscapeString(corpus.Source)}\", \"{EscapeString(corpus.License)}\", melodies, listPageByMelodyId);");
            sb.AppendLine();
            sb.AppendLine("            _cached = obj;");
            sb.AppendLine("            return obj;");
            sb.AppendLine("        }");
            sb.AppendLine("    }");
            sb.AppendLine();
            sb.AppendLine("    public sealed record CantusMelodyCorpusDto(string Source, string License, ImmutableArray<CantusMelodyEntryDto> Melodies, Dictionary<string, int> ListPageByMelodyId);");
            sb.AppendLine("    public sealed record CantusMelodyEntryDto(string MelodyId, string Genre, int Mode, string Raw, ImmutableArray<int> RelativeSteps, int? ListPage);");
            sb.AppendLine("}");

            File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        }

        private static IReadOnlyDictionary<int, ModeProfileDefaults> BuildModeDefaults(CantusMelodyCorpus inferredCorpus)
        {
            var stats = CantusModeStatisticsExtractor.Compute(inferredCorpus);
            var incipitProfiles = ModalIncipitProfileAnalyzer.BuildProfiles(inferredCorpus);
            var confusionPriorityModes = ModalIncipitProfileAnalyzer.BuildConfusionPriorityModes(incipitProfiles);
            var defaultsByMode = new Dictionary<int, ModeProfileDefaults>();

            for (int mode = 1; mode <= 8; mode++)
            {
                if (!stats.TryGetValue(mode, out var s))
                {
                    var any = stats.Values.FirstOrDefault();
                    s = any ?? new CantusModeStatistics(
                        Mode: mode,
                        MelodyCount: 0,
                        FinalRelativeIndex: 0,
                        AmbitusLowRelative: -5,
                        AmbitusHighRelative: 8,
                        DominantRelative: 5,
                        DegreeFrequency: new Dictionary<int, double>(),
                        IncipitLockInWindowSize: ModePresets.GetEmpiricalIncipitLockInWindowSize(mode));
                }
                else
                {
                    if (!incipitProfiles.TryGetValue(mode, out var incipitProfile))
                    {
                        throw new InvalidOperationException(
                            $"Corpus-derived incipit profile missing for mode {mode} during code generation.");
                    }

                    s = s with
                    {
                        IncipitLockInWindowSize = incipitProfile.LockInWindowSize,
                        IncipitWindowDegreeDistribution = incipitProfile.IncipitWindowDegreeDistribution
                            .ToDictionary(kv => kv.Key, kv => kv.Value)
                    };
                }

                var profile = CorpusDerivedModePresetFactory.CreateFromCorpus(s);
                profile.ModeNumber = mode;
                profile.IsAuthentic = mode % 2 == 1;
                profile.ConfusionPriorityModes = confusionPriorityModes.TryGetValue(mode, out var rivals)
                    ? rivals.ToList()
                    : ModePresets.GetEmpiricalConfusionPriorityModes(mode);

                defaultsByMode[mode] = new ModeProfileDefaults
                {
                    ModeNumber = profile.ModeNumber,
                    IsAuthentic = profile.IsAuthentic,
                    Final = profile.Final,
                    Dominant = profile.Dominant,
                    AmbitusLow = profile.AmbitusLow,
                    AmbitusHigh = profile.AmbitusHigh,
                    PreferredDegrees = profile.PreferredDegrees ?? new Dictionary<int, float>(),
                    AvoidedDegrees = profile.AvoidedDegrees ?? new Dictionary<int, float>(),
                    IncipitPreferredDegrees = profile.IncipitPreferredDegrees ?? new Dictionary<int, float>(),
                    IncipitLockInWindowSize = profile.IncipitLockInWindowSize,
                    ConfusionPriorityModes = profile.ConfusionPriorityModes ?? new List<int>(),
                    RecitingTonePolicy = profile.RecitingTonePolicy ?? new RecitingTonePolicy()
                };
            }

            return defaultsByMode;
        }

        private static void WriteModeDefaultsSource(string path, IReadOnlyDictionary<int, ModeProfileDefaults> defaultsByMode)
        {
            var sb = new StringBuilder(64 * 1024);
            sb.AppendLine("// <auto-generated />");
            sb.AppendLine("using System;");
            sb.AppendLine("using System.Collections.Generic;");
            sb.AppendLine("using Zylafaun.Services.Infrastructure.StochasticChant.Core;");
            sb.AppendLine();
            sb.AppendLine("namespace Zylafaun.Generated.Cantus");
            sb.AppendLine("{");
            sb.AppendLine("    internal static class GeneratedCantusModeDefaults");
            sb.AppendLine("    {");
            sb.AppendLine("        private static IReadOnlyDictionary<int, ModeProfileDefaults>? _cached;");
            sb.AppendLine();
            sb.AppendLine("        public static IReadOnlyDictionary<int, ModeProfileDefaults> GetAll()");
            sb.AppendLine("        {");
            sb.AppendLine("            if (_cached != null) return _cached;");
            sb.AppendLine("            var dict = new Dictionary<int, ModeProfileDefaults>(8);");

            for (int mode = 1; mode <= 8; mode++)
            {
                var d = defaultsByMode[mode];
                sb.AppendLine($"            dict[{mode}] = new ModeProfileDefaults");
                sb.AppendLine("            {");
                sb.AppendLine($"                ModeNumber = {d.ModeNumber},");
                sb.AppendLine($"                IsAuthentic = {(d.IsAuthentic ? "true" : "false")},");
                sb.AppendLine($"                Final = {d.Final},");
                sb.AppendLine($"                Dominant = {d.Dominant},");
                sb.AppendLine($"                AmbitusLow = {d.AmbitusLow},");
                sb.AppendLine($"                AmbitusHigh = {d.AmbitusHigh},");

                sb.AppendLine("                PreferredDegrees = new Dictionary<int, float>");
                sb.AppendLine("                {");
                foreach (var kvp in d.PreferredDegrees.OrderBy(k => k.Key))
                {
                    sb.AppendLine($"                    [{kvp.Key}] = {kvp.Value.ToString("0.0################", CultureInfo.InvariantCulture)}f,");
                }
                sb.AppendLine("                },");

                sb.AppendLine("                AvoidedDegrees = new Dictionary<int, float>");
                sb.AppendLine("                {");
                foreach (var kvp in d.AvoidedDegrees.OrderBy(k => k.Key))
                {
                    sb.AppendLine($"                    [{kvp.Key}] = {kvp.Value.ToString("0.0################", CultureInfo.InvariantCulture)}f,");
                }
                sb.AppendLine("                },");

                sb.AppendLine("                IncipitPreferredDegrees = new Dictionary<int, float>");
                sb.AppendLine("                {");
                foreach (var kvp in d.IncipitPreferredDegrees.OrderBy(k => k.Key))
                {
                    sb.AppendLine($"                    [{kvp.Key}] = {kvp.Value.ToString("0.0################", CultureInfo.InvariantCulture)}f,");
                }
                sb.AppendLine("                },");
                sb.AppendLine($"                IncipitLockInWindowSize = {d.IncipitLockInWindowSize},");
                sb.AppendLine("                ConfusionPriorityModes = new List<int>");
                sb.AppendLine("                {");
                foreach (var rival in d.ConfusionPriorityModes)
                {
                    sb.AppendLine($"                    {rival},");
                }
                sb.AppendLine("                },");

                sb.AppendLine("                RecitingTonePolicy = new RecitingTonePolicy");
                sb.AppendLine("                {");
                sb.AppendLine($"                    DominantAttractionWeight = {d.RecitingTonePolicy.DominantAttractionWeight.ToString("0.0################", CultureInfo.InvariantCulture)}f,");
                sb.AppendLine($"                    AllowedRecitationDeviation = {d.RecitingTonePolicy.AllowedRecitationDeviation},");
                sb.AppendLine($"                    RecitationStabilityBonus = {d.RecitingTonePolicy.RecitationStabilityBonus.ToString("0.0################", CultureInfo.InvariantCulture)}f,");
                sb.AppendLine($"                    RecitationDeviationPenalty = {d.RecitingTonePolicy.RecitationDeviationPenalty.ToString("0.0################", CultureInfo.InvariantCulture)}f,");
                sb.AppendLine("                }");

                sb.AppendLine("            };\n");
            }

            sb.AppendLine("            _cached = dict;");
            sb.AppendLine("            return dict;");
            sb.AppendLine("        }");
            sb.AppendLine("    }");
            sb.AppendLine("}");

            File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        }

        private static void WriteMelodyCorpusSource(string path, CantusMelodyCorpus corpus, IReadOnlyDictionary<string, string> genreMap)
        {
            var sb = new StringBuilder(256 * 1024);
            sb.AppendLine("// <auto-generated />");
            sb.AppendLine("using System;");
            sb.AppendLine("using System.Collections.Generic;");
            sb.AppendLine("using System.Collections.Immutable;");
            sb.AppendLine("using Zylafaun.Services.Generators.GregorianChant.Corpus;");
            sb.AppendLine();
            sb.AppendLine("namespace Zylafaun.Generated.Cantus");
            sb.AppendLine("{");
            sb.AppendLine("    public static class GeneratedCantusMelodyCorpus");
            sb.AppendLine("    {");
            sb.AppendLine("        private static CantusMelodyCorpus? _cached;");
            sb.AppendLine();
            sb.AppendLine("        public static CantusMelodyCorpus Get()");
            sb.AppendLine("        {");
            sb.AppendLine("            if (_cached != null) return _cached;");
            sb.AppendLine();
            sb.AppendLine("            var melodies = ImmutableArray.Create(");

            for (int i = 0; i < corpus.Melodies.Length; i++)
            {
                var m = corpus.Melodies[i];
                var genre = genreMap.TryGetValue(m.MelodyId, out var g) ? g : "";

                sb.Append("                new CantusMelodyEntry(");
                sb.Append("\"");
                sb.Append(EscapeString(m.MelodyId));
                sb.Append("\", ");
                sb.Append("\"");
                sb.Append(EscapeString(genre));
                sb.Append("\", ");
                sb.Append(m.Mode);
                sb.Append(", ");
                sb.Append("\"");
                sb.Append(EscapeString(m.Raw));
                sb.Append("\", ");
                sb.Append("ImmutableArray.Create<int>(");
                for (int s = 0; s < m.RelativeSteps.Length; s++)
                {
                    sb.Append(m.RelativeSteps[s]);
                    if (s < m.RelativeSteps.Length - 1) sb.Append(", ");
                }
                sb.Append(")");
                sb.Append(")");
                sb.AppendLine(i == corpus.Melodies.Length - 1 ? string.Empty : ",");
            }

            sb.AppendLine("            );");
            sb.AppendLine();

            if (corpus.ListPageByMelodyId == null || corpus.ListPageByMelodyId.Count == 0)
            {
                sb.AppendLine($"            var obj = new CantusMelodyCorpus(\"{EscapeString(corpus.Source)}\", \"{EscapeString(corpus.License)}\", melodies);");
            }
            else
            {
                sb.AppendLine("            var listPageByMelodyId = new Dictionary<string, int>");
                sb.AppendLine("            {");
                foreach (var kvp in corpus.ListPageByMelodyId.OrderBy(k => k.Key, StringComparer.Ordinal))
                {
                    sb.AppendLine($"                [\"{EscapeString(kvp.Key)}\"] = {kvp.Value},");
                }
                sb.AppendLine("            };");
                sb.AppendLine();
                sb.AppendLine($"            var obj = new CantusMelodyCorpus(\"{EscapeString(corpus.Source)}\", \"{EscapeString(corpus.License)}\", melodies, listPageByMelodyId);");
            }

            sb.AppendLine();
            sb.AppendLine("            _cached = obj;");
            sb.AppendLine("            return obj;");
            sb.AppendLine("        }");
            sb.AppendLine("    }");
            sb.AppendLine("}");

            File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        }

        private static string EscapeString(string value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            return value
                .Replace("\\", "\\\\", StringComparison.Ordinal)
                .Replace("\"", "\\\"", StringComparison.Ordinal)
                .Replace("\r", "\\r", StringComparison.Ordinal)
                .Replace("\n", "\\n", StringComparison.Ordinal);
        }

        private static void WriteByteArray(StringBuilder sb, byte[] bytes, string indent)
        {
            const int perLine = 32;
            for (int i = 0; i < bytes.Length; i += perLine)
            {
                sb.Append(indent);
                int end = Math.Min(bytes.Length, i + perLine);
                for (int j = i; j < end; j++)
                {
                    sb.Append(bytes[j]);
                    sb.Append(',');
                }
                sb.AppendLine();
            }
        }

        private static bool IsDuctus(string rawVolpiano)
        {
            // Ductus entries have format: "1-x-x-x-..." (single-dash separators, syllabic).
            // Full melodies have: "x--y--z---..." (double/triple dashes for syllable/word boundaries).
            // Historically these were called "schematics" in the source corpus; renamed here so
            // the term "schematic" can be reserved for ChantSchematic (word→surface interface).
            if (string.IsNullOrWhiteSpace(rawVolpiano))
                return false;

            return rawVolpiano.StartsWith("1-", StringComparison.Ordinal) &&
                   !rawVolpiano.Contains("--", StringComparison.Ordinal);
        }

        private static void WriteDuctusAnalysis(string repositoryRoot, CantusMelodyCorpus corpus)
        {
            var outPath = Path.Combine(repositoryRoot, "Generated", "Cantus", "DuctusVsFullAnalysis.txt");
            var sb = new StringBuilder();
            sb.AppendLine($"Generated: {DateTime.Now:O}");
            sb.AppendLine("Ductus vs Full Melody Analysis");
            sb.AppendLine(new string('=', 60));
            sb.AppendLine();

            var ductusEntries = new List<CantusMelodyEntry>();
            var fullMelodies = new List<CantusMelodyEntry>();

            foreach (var m in corpus.Melodies)
            {
                if (IsDuctus(m.Raw))
                    ductusEntries.Add(m);
                else
                    fullMelodies.Add(m);
            }

            sb.AppendLine($"Total entries: {corpus.Melodies.Length}");
            sb.AppendLine($"Ductus entries: {ductusEntries.Count}");
            sb.AppendLine($"Full melodies: {fullMelodies.Count}");
            sb.AppendLine();

            // Ductus summary by mode
            sb.AppendLine("DUCTUS BY MODE");
            sb.AppendLine(new string('-', 40));
            var ductusByMode = ductusEntries.GroupBy(m => m.Mode).OrderBy(g => g.Key);
            foreach (var g in ductusByMode)
            {
                var validEntries = g.Where(m => !m.RelativeSteps.IsDefaultOrEmpty).ToList();
                double avgLength = validEntries.Count > 0 ? validEntries.Average(m => m.RelativeSteps.Length) : 0;
                double avgCentroid = validEntries.Count > 0 ? validEntries.Average(m => m.RelativeSteps.Average()) : 0;
                sb.AppendLine($"Mode {g.Key}: {g.Count()} entries, avg length {avgLength:F1}, avg centroid {avgCentroid:F2}");
            }
            sb.AppendLine();

            // Full melody summary by mode
            sb.AppendLine("FULL MELODIES BY MODE");
            sb.AppendLine(new string('-', 40));
            var fullByMode = fullMelodies.GroupBy(m => m.Mode).OrderBy(g => g.Key);
            foreach (var g in fullByMode)
            {
                var validEntries = g.Where(m => !m.RelativeSteps.IsDefaultOrEmpty).ToList();
                double avgLength = validEntries.Count > 0 ? validEntries.Average(m => m.RelativeSteps.Length) : 0;
                double avgCentroid = validEntries.Count > 0 ? validEntries.Average(m => m.RelativeSteps.Average()) : 0;
                sb.AppendLine($"Mode {g.Key}: {g.Count()} entries, avg length {avgLength:F1}, avg centroid {avgCentroid:F2}");
            }
            sb.AppendLine();

            // Cross-reference: compare ductus vs full centroid by mode
            sb.AppendLine("CROSS-REFERENCE: DUCTUS VS FULL CENTROID BY MODE");
            sb.AppendLine(new string('-', 40));
            for (int mode = 1; mode <= 8; mode++)
            {
                var ductusMode = ductusEntries.Where(m => m.Mode == mode && !m.RelativeSteps.IsDefaultOrEmpty).ToList();
                var fullMode = fullMelodies.Where(m => m.Mode == mode && !m.RelativeSteps.IsDefaultOrEmpty).ToList();

                double ductusCentroid = ductusMode.Count > 0 ? ductusMode.Average(m => m.RelativeSteps.Average()) : double.NaN;
                double fullCentroid = fullMode.Count > 0 ? fullMode.Average(m => m.RelativeSteps.Average()) : double.NaN;
                double delta = (!double.IsNaN(ductusCentroid) && !double.IsNaN(fullCentroid)) ? ductusCentroid - fullCentroid : double.NaN;

                sb.AppendLine($"Mode {mode}: Ductus={ductusCentroid:F2}, Full={fullCentroid:F2}, Delta={delta:+0.00;-0.00;0.00}");
            }
            sb.AppendLine();

            // Normalization experiment: shift ductus down by 2 and 3 degrees
            sb.AppendLine("NORMALIZATION EXPERIMENT: SHIFT DUCTUS DOWN");
            sb.AppendLine(new string('-', 40));
            sb.AppendLine("Testing if shifting ductus degrees improves alignment with full melodies.");
            sb.AppendLine();

            foreach (int shift in new[] { 2, 3 })
            {
                sb.AppendLine($"SHIFT DOWN BY {shift} DEGREES:");
                double totalOriginalError = 0;
                double totalShiftedError = 0;
                int modesCompared = 0;

                for (int mode = 1; mode <= 8; mode++)
                {
                    var ductusMode = ductusEntries.Where(m => m.Mode == mode && !m.RelativeSteps.IsDefaultOrEmpty).ToList();
                    var fullMode = fullMelodies.Where(m => m.Mode == mode && !m.RelativeSteps.IsDefaultOrEmpty).ToList();

                    if (ductusMode.Count == 0 || fullMode.Count == 0) continue;

                    double ductusCentroid = ductusMode.Average(m => m.RelativeSteps.Average());
                    double fullCentroid = fullMode.Average(m => m.RelativeSteps.Average());
                    double shiftedCentroid = ductusCentroid - shift;

                    double originalDelta = ductusCentroid - fullCentroid;
                    double shiftedDelta = shiftedCentroid - fullCentroid;

                    totalOriginalError += Math.Abs(originalDelta);
                    totalShiftedError += Math.Abs(shiftedDelta);
                    modesCompared++;

                    string improvement = Math.Abs(shiftedDelta) < Math.Abs(originalDelta) ? "BETTER" : 
                                        Math.Abs(shiftedDelta) > Math.Abs(originalDelta) ? "WORSE" : "SAME";

                    sb.AppendLine($"  Mode {mode}: Original={ductusCentroid:F2}, Shifted={shiftedCentroid:F2}, Full={fullCentroid:F2}, " +
                                  $"OrigDelta={originalDelta:+0.00;-0.00;0.00}, ShiftDelta={shiftedDelta:+0.00;-0.00;0.00} [{improvement}]");
                }

                double avgOriginalError = modesCompared > 0 ? totalOriginalError / modesCompared : 0;
                double avgShiftedError = modesCompared > 0 ? totalShiftedError / modesCompared : 0;
                string overallResult = avgShiftedError < avgOriginalError ? "IMPROVEMENT" : "NO IMPROVEMENT";

                sb.AppendLine($"  SUMMARY: Avg original error={avgOriginalError:F2}, Avg shifted error={avgShiftedError:F2} [{overallResult}]");
                sb.AppendLine();
            }

            // List ductus ID prefixes
            sb.AppendLine("DUCTUS ID PREFIXES");
            sb.AppendLine(new string('-', 40));
            var prefixes = ductusEntries
                .Select(m => new string(m.MelodyId.TakeWhile(c => !char.IsDigit(c)).ToArray()))
                .GroupBy(p => p)
                .OrderByDescending(g => g.Count());
            foreach (var g in prefixes)
            {
                sb.AppendLine($"  {g.Key}: {g.Count()}");
            }
            sb.AppendLine();

            // Per-prefix centroid analysis
            sb.AppendLine("PER-PREFIX CENTROID ANALYSIS");
            sb.AppendLine(new string('-', 40));
            sb.AppendLine("Comparing each ductus source against full melody centroids by mode.");
            sb.AppendLine();

            string GetPrefix(string melodyId) => new string(melodyId.TakeWhile(c => !char.IsDigit(c)).ToArray());

            var prefixGroups = ductusEntries
                .Where(m => !m.RelativeSteps.IsDefaultOrEmpty)
                .GroupBy(m => GetPrefix(m.MelodyId))
                .OrderByDescending(g => g.Count())
                .ToList();

            foreach (var prefixGroup in prefixGroups)
            {
                sb.AppendLine($"PREFIX: {prefixGroup.Key} ({prefixGroup.Count()} entries)");

                // Overall centroid for this prefix
                double prefixOverallCentroid = prefixGroup.Average(m => m.RelativeSteps.Average());
                sb.AppendLine($"  Overall centroid: {prefixOverallCentroid:F2}");
                sb.AppendLine();

                // By mode comparison
                for (int mode = 1; mode <= 8; mode++)
                {
                    var prefixModeEntries = prefixGroup.Where(m => m.Mode == mode).ToList();
                    var fullModeEntries = fullMelodies.Where(m => m.Mode == mode && !m.RelativeSteps.IsDefaultOrEmpty).ToList();

                    if (prefixModeEntries.Count == 0) continue;

                    double prefixCentroid = prefixModeEntries.Average(m => m.RelativeSteps.Average());
                    double fullCentroid = fullModeEntries.Count > 0 ? fullModeEntries.Average(m => m.RelativeSteps.Average()) : double.NaN;
                    double delta = !double.IsNaN(fullCentroid) ? prefixCentroid - fullCentroid : double.NaN;

                    // Suggest shift
                    int suggestedShift = !double.IsNaN(delta) ? -(int)Math.Round(delta) : 0;
                    string shiftNote = suggestedShift != 0 ? $" (suggest shift {suggestedShift:+0;-0;0})" : "";

                    sb.AppendLine($"  Mode {mode}: n={prefixModeEntries.Count}, centroid={prefixCentroid:F2}, full={fullCentroid:F2}, delta={delta:+0.00;-0.00;0.00}{shiftNote}");
                }
                sb.AppendLine();
            }

            // Summary: recommended corrections by prefix
            sb.AppendLine("RECOMMENDED CORRECTIONS BY PREFIX");
            sb.AppendLine(new string('-', 40));
            foreach (var prefixGroup in prefixGroups)
            {
                var prefixModeCentroids = new List<double>();
                var fullModeCentroids = new List<double>();

                for (int mode = 1; mode <= 8; mode++)
                {
                    var prefixModeEntries = prefixGroup.Where(m => m.Mode == mode).ToList();
                    var fullModeEntries = fullMelodies.Where(m => m.Mode == mode && !m.RelativeSteps.IsDefaultOrEmpty).ToList();

                    if (prefixModeEntries.Count > 0 && fullModeEntries.Count > 0)
                    {
                        prefixModeCentroids.Add(prefixModeEntries.Average(m => m.RelativeSteps.Average()));
                        fullModeCentroids.Add(fullModeEntries.Average(m => m.RelativeSteps.Average()));
                    }
                }

                if (prefixModeCentroids.Count > 0)
                {
                    double avgDelta = 0;
                    for (int i = 0; i < prefixModeCentroids.Count; i++)
                    {
                        avgDelta += prefixModeCentroids[i] - fullModeCentroids[i];
                    }
                    avgDelta /= prefixModeCentroids.Count;

                    int recommendedShift = -(int)Math.Round(avgDelta);
                    string recommendation = recommendedShift == 0 ? "No shift needed" : $"Shift by {recommendedShift:+0;-0;0} degrees";

                    sb.AppendLine($"  {prefixGroup.Key}: avg delta={avgDelta:+0.00;-0.00;0.00} -> {recommendation}");
                }
            }

            File.WriteAllText(outPath, sb.ToString(), Encoding.UTF8);
        }

        private enum ContourShape { Arch, InvertedArch, Rising, Falling, Plateau, Oscillating, Unknown }

        private static ContourShape ClassifyContour(ImmutableArray<int> degrees)
        {
            if (degrees.IsDefaultOrEmpty || degrees.Length < 4)
                return ContourShape.Unknown;

            int len = degrees.Length;
            int apex = degrees.Max();
            int nadir = degrees.Min();
            int apexIdx = Array.IndexOf(degrees.ToArray(), apex);
            int nadirIdx = Array.IndexOf(degrees.ToArray(), nadir);

            double apexPos = (double)apexIdx / (len - 1);
            double nadirPos = (double)nadirIdx / (len - 1);

            int range = apex - nadir;
            if (range <= 2)
                return ContourShape.Plateau;

            // Count direction changes
            int changes = 0;
            int lastDir = 0;
            for (int i = 1; i < len; i++)
            {
                int dir = degrees[i].CompareTo(degrees[i - 1]);
                if (dir != 0 && dir != lastDir)
                {
                    changes++;
                    lastDir = dir;
                }
            }

            double changeRate = (double)changes / (len - 1);
            if (changeRate > 0.6)
                return ContourShape.Oscillating;

            // Rising: apex in final third, nadir in first third
            if (apexPos > 0.66 && nadirPos < 0.33)
                return ContourShape.Rising;

            // Falling: apex in first third, nadir in final third
            if (apexPos < 0.33 && nadirPos > 0.66)
                return ContourShape.Falling;

            // Arch: apex in middle, nadir at edges
            if (apexPos > 0.25 && apexPos < 0.75 && (nadirPos < 0.25 || nadirPos > 0.75))
                return ContourShape.Arch;

            // Inverted arch: nadir in middle, apex at edges
            if (nadirPos > 0.25 && nadirPos < 0.75 && (apexPos < 0.25 || apexPos > 0.75))
                return ContourShape.InvertedArch;

            return ContourShape.Unknown;
        }

        private static void WriteContourAnalysis(string repositoryRoot, CantusMelodyCorpus corpus)
        {
            var outPath = Path.Combine(repositoryRoot, "Generated", "Cantus", "ContourAnalysis.txt");
            var sb = new StringBuilder();
            sb.AppendLine($"Generated: {DateTime.Now:O}");
            sb.AppendLine("Contour Classification Analysis");
            sb.AppendLine(new string('=', 60));
            sb.AppendLine();

            var ductusEntries = corpus.Melodies.Where(m => IsDuctus(m.Raw) && !m.RelativeSteps.IsDefaultOrEmpty).ToList();
            var fullMelodies = corpus.Melodies.Where(m => !IsDuctus(m.Raw) && !m.RelativeSteps.IsDefaultOrEmpty).ToList();

            // Classify all entries
            var ductusContours = ductusEntries.Select(m => (m, ClassifyContour(m.RelativeSteps))).ToList();
            var fullContours = fullMelodies.Select(m => (m, ClassifyContour(m.RelativeSteps))).ToList();

            sb.AppendLine("DUCTUS CONTOUR DISTRIBUTION");
            sb.AppendLine(new string('-', 40));
            foreach (var g in ductusContours.GroupBy(x => x.Item2).OrderByDescending(g => g.Count()))
            {
                sb.AppendLine($"  {g.Key}: {g.Count()} ({100.0 * g.Count() / ductusContours.Count:F1}%)");
            }
            sb.AppendLine();

            sb.AppendLine("FULL MELODY CONTOUR DISTRIBUTION");
            sb.AppendLine(new string('-', 40));
            foreach (var g in fullContours.GroupBy(x => x.Item2).OrderByDescending(g => g.Count()))
            {
                sb.AppendLine($"  {g.Key}: {g.Count()} ({100.0 * g.Count() / fullContours.Count:F1}%)");
            }
            sb.AppendLine();

            // Contour by mode for ductus entries - full distribution
            sb.AppendLine("DUCTUS CONTOUR BY MODE (FULL DISTRIBUTION)");
            sb.AppendLine(new string('-', 40));
            for (int mode = 1; mode <= 8; mode++)
            {
                var modeEntries = ductusContours.Where(x => x.m.Mode == mode).ToList();
                if (modeEntries.Count == 0) continue;

                sb.AppendLine($"Mode {mode}: {modeEntries.Count} entries");
                foreach (var g in modeEntries.GroupBy(x => x.Item2).OrderByDescending(g => g.Count()))
                {
                    sb.AppendLine($"    {g.Key}: {g.Count()} ({100.0 * g.Count() / modeEntries.Count:F1}%)");
                }
            }
            sb.AppendLine();

            // Contour by mode for full melodies - full distribution
            sb.AppendLine("FULL MELODY CONTOUR BY MODE (FULL DISTRIBUTION)");
            sb.AppendLine(new string('-', 40));
            for (int mode = 1; mode <= 8; mode++)
            {
                var modeEntries = fullContours.Where(x => x.m.Mode == mode).ToList();
                if (modeEntries.Count == 0) continue;

                sb.AppendLine($"Mode {mode}: {modeEntries.Count} entries");
                foreach (var g in modeEntries.GroupBy(x => x.Item2).OrderByDescending(g => g.Count()))
                {
                    sb.AppendLine($"    {g.Key}: {g.Count()} ({100.0 * g.Count() / modeEntries.Count:F1}%)");
                }
            }
            sb.AppendLine();

            // Interval profile summary
            sb.AppendLine("INTERVAL PROFILE (Step vs Leap)");
            sb.AppendLine(new string('-', 40));

            double ComputeStepRatio(ImmutableArray<int> deg)
            {
                if (deg.Length < 2) return 0;
                int steps = 0;
                for (int i = 1; i < deg.Length; i++)
                {
                    if (Math.Abs(deg[i] - deg[i - 1]) <= 1) steps++;
                }
                return (double)steps / (deg.Length - 1);
            }

            double ductusStepRatio = ductusEntries.Count > 0 ? ductusEntries.Average(m => ComputeStepRatio(m.RelativeSteps)) : 0;
            double fullStepRatio = fullMelodies.Count > 0 ? fullMelodies.Average(m => ComputeStepRatio(m.RelativeSteps)) : 0;

            sb.AppendLine($"Ductus entries: avg step ratio = {ductusStepRatio:P1}");
            sb.AppendLine($"Full melodies: avg step ratio = {fullStepRatio:P1}");
            sb.AppendLine();

            // Sample entries by contour type
            sb.AppendLine("SAMPLE ENTRIES BY CONTOUR TYPE");
            sb.AppendLine(new string('-', 40));
            foreach (ContourShape shape in Enum.GetValues<ContourShape>())
            {
                var samples = fullContours.Where(x => x.Item2 == shape).Take(3).ToList();
                if (samples.Count == 0) continue;

                sb.AppendLine($"{shape}:");
                foreach (var (m, _) in samples)
                {
                    sb.AppendLine($"  {m.MelodyId} (Mode {m.Mode}): [{string.Join(",", m.RelativeSteps.Take(12))}{(m.RelativeSteps.Length > 12 ? "..." : "")}]");
                }
            }

            File.WriteAllText(outPath, sb.ToString(), Encoding.UTF8);
        }
    }
}
