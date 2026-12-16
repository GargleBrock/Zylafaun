using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Styles;

namespace Zylafaun.Tests
{
    /// <summary>
    /// What each value of the Style Library means (ruling C155, sixth amendment,
    /// 2026-11-25: "help cards first"). The meanings are written in one help page,
    /// Help\Content\style-library-values.md, which the cards read; every value of
    /// every style has one, and the page holds none for a value that does not exist.
    /// </summary>
    public class StyleValueMeaningsTests
    {
        private static StyleValueMeanings ThePage()
        {
            string path = StyleValueMeanings.DefaultFilePath;
            Assert.True(File.Exists(path), "The page of the values' meanings is not beside the program: " + path);
            return StyleValueMeanings.Load(path);
        }

        /// <summary>Every value of every style the library holds, by path.</summary>
        private static IEnumerable<string> EveryValuePath()
        {
            var library = new StyleLibrary();
            return library.Index.SelectMany(e => library.ValuesOf(e.Name)).Select(v => v.Path).Distinct(StringComparer.Ordinal);
        }

        [Fact]
        public void EveryValueOfEveryStyle_HasAMeaning()
        {
            var page = ThePage();
            var missing = EveryValuePath()
                .Where(p => page.Of(p) is null)
                .Select(StyleValueMeanings.KeyOf)
                .Distinct(StringComparer.Ordinal)
                .ToList();
            Assert.True(missing.Count == 0,
                $"{missing.Count} value(s) have no meaning in {StyleValueMeanings.FileName}:\n  " + string.Join("\n  ", missing));
        }

        [Fact]
        public void EveryGroupOfValues_HasAMeaning()
        {
            var page = ThePage();
            var groups = EveryValuePath()
                .Where(p => p.Contains(StyleValueTree.Separator))
                .Select(p => p.Substring(0, p.IndexOf(StyleValueTree.Separator)))
                .Distinct(StringComparer.Ordinal);
            var missing = groups.Where(g => page.OfGroup(g) is null).ToList();
            Assert.True(missing.Count == 0, "Groups with no meaning: " + string.Join(", ", missing));
        }

        /// <summary>The Studio's refinement drawer (Configure Style Refinement) reads its
        /// rules' descriptions from the page too; every rule it described before the page
        /// existed still has its description, dissonance duration among them, which no
        /// style weighs.</summary>
        [Fact]
        public void EveryRuleTheStudioDescribedBefore_KeepsItsDescription()
        {
            var page = ThePage();
            string[] described =
            {
                ModalRuleKeys.PassingTone, ModalRuleKeys.NeighborTone, ModalRuleKeys.Suspension76,
                ModalRuleKeys.Suspension43, ModalRuleKeys.Suspension23, ModalRuleKeys.Cambiata,
                ModalRuleKeys.Anticipation, ModalRuleKeys.UnlicensedDissonance, ModalRuleKeys.SuspensionPreparation,
                ModalRuleKeys.ResolutionDownByStep, ModalRuleKeys.ResolutionImmediacy, ModalRuleKeys.Suspension98,
                ModalRuleKeys.EscapeTone, ModalRuleKeys.DissonanceDuration, ModalRuleKeys.ConsonantFourth,
                ModalRuleKeys.PassingCrotchetOnWeakMinim, ModalRuleKeys.AscendingPassingMinim,
                ModalRuleKeys.WeakBeatStruckDissonance, "dissonance-density", "suspension-chains",
            };
            var missing = described.Where(id => page.OfRule(id) is null).ToList();
            Assert.True(missing.Count == 0, "Rules that lost their description: " + string.Join(", ", missing));
            Assert.All(ModalRuleCatalogue.All.Where(r => page.OfRule(r.RuleId) is { } m),
                r => Assert.Equal(r.DisplayName, page.OfRule(r.RuleId)!.Heading));
        }

        [Fact]
        public void ThePage_HoldsNoMeaningForAValueThatDoesNotExist()
        {
            var page = ThePage();
            var paths = EveryValuePath().ToList();
            var keys = new HashSet<string>(paths.Select(StyleValueMeanings.KeyOf), StringComparer.Ordinal);
            var used = new HashSet<string>(StringComparer.Ordinal);
            foreach (string path in paths)
            {
                if (page.Of(path) is { } meaning) used.Add(meaning.Key);
                if (path.Contains(StyleValueTree.Separator)) used.Add(path.Substring(0, path.IndexOf(StyleValueTree.Separator)));
            }
            used.Add("StyleOwnValues");
            foreach (var rule in ModalRuleCatalogue.All)
                used.Add(StyleValueMeanings.RuleWeightGroup + StyleValueTree.Separator + rule.RuleId);

            var stale = page.Entries.Keys.Where(k => !used.Contains(k)).OrderBy(k => k, StringComparer.Ordinal).ToList();
            Assert.True(stale.Count == 0,
                $"{stale.Count} meaning(s) in {StyleValueMeanings.FileName} name no value of any style:\n  " + string.Join("\n  ", stale));
        }

        [Theory]
        [InlineData("MelodicProfile/PeakRetouchPrice", "MelodicProfile/PeakRetouchPrice")]
        [InlineData("ByLengthPitchTogether/Dorian/MovePrices/Leap", "ByLengthPitchTogether/MovePrices/Leap")]
        [InlineData("ByLengthPitchTogether/AllModes/RockingPrice", "ByLengthPitchTogether/RockingPrice")]
        [InlineData("ByLengthPitchTogether/Hypophrygian/MovePricesByVoice/2/3", "ByLengthPitchTogether/MovePricesByVoice")]
        [InlineData("CadenceProfile/LastBassWaysPhrygian/FifthFalls", "CadenceProfile/LastBassWays/FifthFalls")]
        [InlineData("CadenceProfile/LastCloseProcedures/Mixolydian/Procedure", "CadenceProfile/LastCloseProcedures/Procedure")]
        [InlineData("SonorityProfile/TwoFormFlatShareDorian", "SonorityProfile/TwoFormFlatShare")]
        [InlineData("RunProfile/LengthShares/4", "RunProfile/LengthShares")]
        [InlineData("RuleWeightSettings/passing-tone", "RuleWeightSettings/passing-tone")]
        [InlineData("FreeVoicesAbove", "FreeVoicesAbove")]
        public void AValuesKey_LeavesOutModesAndTheNumbersOfAListsMembers(string path, string key) =>
            Assert.Equal(key, StyleValueMeanings.KeyOf(path));

        [Fact]
        public void ThePageIsRead_HeadingKeyAndMeaning_AndAHeadingWithNoKeyHoldsNone()
        {
            var page = StyleValueMeanings.Parse(
                "# The page's title\n\nAn opening paragraph.\n\n"
                + "## Run profile\n`RunProfile`\n\nThe group's meaning.\n\n"
                + "### Length shares\n\n`RunProfile/LengthShares`\n\nFirst line\nsecond line.\n\nA second paragraph.\n\n"
                + "### Arch share\n`RunProfile/ArchShare`\nOne line.\n\n"
                + "## Notes\n\nText under a heading before any key line: the heading holds no meaning.\n\n`RunProfile/BowlShare`\n\nnot a meaning\n");

            Assert.Equal(new[] { "RunProfile", "RunProfile/ArchShare", "RunProfile/LengthShares" }, page.Entries.Keys.OrderBy(k => k, StringComparer.Ordinal));
            Assert.Equal("The group's meaning.", page.OfGroup("RunProfile")!.Text);
            var lengths = page.Of("RunProfile/LengthShares/3")!;
            Assert.Equal("Length shares", lengths.Heading);
            Assert.Equal("First line second line.\n\nA second paragraph.", lengths.Text);
            Assert.Equal("One line.", page.Of("RunProfile/ArchShare")!.Text);
            // A value with no meaning of its own never takes its group's.
            Assert.Null(page.Of("RunProfile/BowlShare"));
        }
    }
}
