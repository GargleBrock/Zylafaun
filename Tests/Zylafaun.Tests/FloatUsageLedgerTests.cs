using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The ledger for ruling D391: double is the floating-point type throughout Zylafaun,
    /// float only where an audio library's sample format requires it. Existing float
    /// outside the audio path is converted opportunistically, not as a sweep (D391 first
    /// amendment, his order 2026-10-22), and this test is how a session knows what has and
    /// has not been done:
    ///   - <see cref="PendingConversion"/> names every file that still uses float where
    ///     double belongs. A session that edits one of them converts it in the same commit
    ///     and deletes its line here.
    ///   - <see cref="AudioPath"/> names where float stays for good.
    /// The two facts keep the ledger truthful in both directions: a listed file that no
    /// longer uses float fails (its line was not struck), and float in any file outside the
    /// list and the audio path fails (new float, or a struck file not fully converted).
    /// Only code lines count; the word in a comment does not.
    /// </summary>
    public class FloatUsageLedgerTests
    {
        /// <summary>This file names the keyword in its own code, so it is not scanned.</summary>
        private const string ThisFile = "Tests/Zylafaun.Tests/FloatUsageLedgerTests.cs";

        /// <summary>Where float remains by D391: 32-bit samples are the audio libraries' format.</summary>
        private static readonly string[] AudioPath =
        {
            "Services/Playback/",                              // NAudio sample providers, the CLAP bridge, the convolution reverb
            "Services/SoundfontPlayer.cs",                     // the SoundFont mix
            "Tools/ScalaTuningAudition/",                      // renders audio to measure a tuning
            "Tools/ByzantineChantAudition/",                   // renders a chant to a sound file through FluidSynth's sample buffers
            "Tests/Zylafaun.Tests/ClapPluginRendererTests.cs", // exercises the CLAP bridge's sample buffers
            "Tests/Zylafaun.Tests/SoundOutputReopenTests.cs",  // reads a block of samples from the click provider
            "Tests/Zylafaun.Tests/SynfulOrchestraPlaybackTests.cs", // reads the plug-in's sample buffers
            "Tests/Zylafaun.Tests/PluginOutputTests.cs",       // the plugin output's samples in the SoundFont mix (D611)
            "Tests/Zylafaun.Tests/PluginOutputProbe.cs",       // reads the plugin output's sample buffers (D611)
            "Tests/Zylafaun.Tests/SynfulVibratoProbe.cs",      // reads the plug-in's sample buffers
        };

        /// <summary>
        /// Files still using float where double belongs, as of 2026-10-22 (31 files). Strike a
        /// line when its file is converted. The two generated files are rewritten by
        /// CantusDerivedCodegenService, so they come off the list together with the service.
        /// </summary>
        private static readonly string[] PendingConversion =
        {
            // the stochastic chant core and its window
            "Services/Infrastructure/StochasticChant/Core/CadenceDetector.cs",
            "Services/Infrastructure/StochasticChant/Core/CadencePattern.cs",
            "Services/Infrastructure/StochasticChant/Core/ConstraintFilter.cs",
            "Services/Infrastructure/StochasticChant/Core/CorpusDerivedConstraintDefaults.cs",
            "Services/Infrastructure/StochasticChant/Core/CorpusDerivedEmbeddedModeDefaults.cs",
            "Services/Infrastructure/StochasticChant/Core/CorpusDerivedLeapPolicyProvider.cs",
            "Services/Infrastructure/StochasticChant/Core/CorpusDerivedModePresetFactory.cs",
            "Services/Infrastructure/StochasticChant/Core/CorpusDerivedScoringWeightsProvider.cs",
            "Services/Infrastructure/StochasticChant/Core/LeapPolicy.cs",
            "Services/Infrastructure/StochasticChant/Core/ModePresets.cs",
            "Services/Infrastructure/StochasticChant/Core/ModeProfile.cs",
            "Services/Infrastructure/StochasticChant/Core/PhrasePlan.cs",
            "Services/Infrastructure/StochasticChant/Core/ScoringModel.cs",
            "Services/Infrastructure/StochasticChant/Core/StochasticChantConfig.cs",
            "Services/Infrastructure/StochasticChant/Core/StochasticChantEvaluator.cs",
            "Services/Infrastructure/StochasticChant/Core/StochasticChantGenerator.cs",
            "Services/Infrastructure/StochasticChant/Core/StochasticSelector.cs",
            "Services/Infrastructure/StochasticChant/Core/TraceLogger.cs",
            "Services/Infrastructure/StochasticChant/UI/StochasticChantGenerator.xaml.cs",
            // the corpus codegen and the two files it writes
            "Services/Generators/GregorianChant/Corpus/CantusDerivedCodegenService.cs",
            "Generated/Cantus/GeneratedCantusModeDefaults.cs",
            "DataAnalytics/Generated/Cantus/GeneratedCantusModeDefaults.cs",
            // chant weights in the generator, the editors and a dialog
            "Services/Generators/GregorianChant/Ductus/Ductus.cs",
            "Views/Controls/DegreeWeightsEditor.xaml.cs",
            "Views/Controls/HistogramEditorControl.xaml.cs",
            "Views/Controls/ModeFrameworkControl.xaml.cs",
            "Views/Controls/RecitingTonePolicyEditor.xaml.cs",
            "Views/Dialogs/CadenceFormulaDialog.xaml.cs",
            // tests that assert on those values
            "Tests/Zylafaun.Tests/ConsecutiveLeapRejectionTests.cs",
            "Tests/Zylafaun.Tests/GregorianChantTests.cs",
            "Tests/Zylafaun.Tests/LeapDirectionBiasTests.cs",
        };

        private static readonly Regex FloatKeyword = new(@"\bfloat\b", RegexOptions.Compiled);

        private static string RepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Zylafaun.csproj")))
                dir = dir.Parent;
            Assert.NotNull(dir);
            return dir!.FullName;
        }

        /// <summary>True when a code line (not a comment) uses the float keyword.</summary>
        private static bool UsesFloatInCode(string path)
        {
            foreach (string raw in File.ReadLines(path))
            {
                string line = raw.TrimStart();
                if (line.StartsWith("//", StringComparison.Ordinal)
                    || line.StartsWith("*", StringComparison.Ordinal)
                    || line.StartsWith("/*", StringComparison.Ordinal))
                    continue;
                int comment = line.IndexOf("//", StringComparison.Ordinal);
                if (comment >= 0) line = line.Substring(0, comment);
                if (FloatKeyword.IsMatch(line)) return true;
            }
            return false;
        }

        private static SortedSet<string> FilesUsingFloat(string root)
        {
            var result = new SortedSet<string>(StringComparer.Ordinal);
            foreach (string path in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
            {
                string rel = Path.GetRelativePath(root, path).Replace('\\', '/');
                if (rel.StartsWith("bin/", StringComparison.Ordinal) || rel.StartsWith("obj/", StringComparison.Ordinal)
                    || rel.Contains("/bin/", StringComparison.Ordinal) || rel.Contains("/obj/", StringComparison.Ordinal))
                    continue;
                if (rel == ThisFile) continue;
                if (UsesFloatInCode(path)) result.Add(rel);
            }
            return result;
        }

        private static bool InAudioPath(string rel)
            => AudioPath.Any(zone => zone.EndsWith('/')
                ? rel.StartsWith(zone, StringComparison.Ordinal)
                : rel == zone);

        [Fact]
        public void FloatAppearsOnlyInTheAudioPathOrOnThePendingList()
        {
            string root = RepoRoot();
            var offenders = FilesUsingFloat(root)
                .Where(rel => !InAudioPath(rel) && !PendingConversion.Contains(rel))
                .ToList();

            Assert.True(offenders.Count == 0,
                "D391: double is the floating-point type; float only in the audio path. "
                + "These files use float and are on neither list:\n" + string.Join("\n", offenders)
                + "\nNew code: use double. A converted file: finish converting it. "
                + "A file deliberately left for later: add it to PendingConversion in this test.");
        }

        [Fact]
        public void EveryPendingFileStillUsesFloat()
        {
            string root = RepoRoot();
            var stale = PendingConversion
                .Where(rel => !File.Exists(Path.Combine(root, rel)) || !UsesFloatInCode(Path.Combine(root, rel)))
                .ToList();

            Assert.True(stale.Count == 0,
                "These PendingConversion entries no longer use float (converted, moved, or deleted). "
                + "Strike them from the list:\n" + string.Join("\n", stale));
        }
    }
}
