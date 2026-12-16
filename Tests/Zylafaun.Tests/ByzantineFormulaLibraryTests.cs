using System;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;
using Zylafaun.Services.Generators.ByzantineChant;

namespace Zylafaun.Tests;

/// <summary>
/// The reader of the St Anthony formula library and the four scales its formulas are tuned
/// in. The tests that need the library skip when its folder
/// (<see cref="ByzantineFormulaLibraryFolder"/>) is not on the machine. Setting
/// ZYLAFAUN_BYZANTINE_REPORT to a file path makes <see cref="TheFormsOfTheLibrary_Measured"/>
/// write its table there.
/// </summary>
public class ByzantineFormulaLibraryTests
{
    private static readonly Lazy<ByzantineFormulaLibrary?> Library = new(() => ByzantineFormulaLibraryFolder.TryLoad());

    [Theory]
    [InlineData("A) Accented on Last Syllable", ByzantineFormulaFunction.Medial)]
    [InlineData("A) Medial Cadences on Di", ByzantineFormulaFunction.Medial)]
    [InlineData("C) Medial Formulae Pa - Ke", ByzantineFormulaFunction.Medial)]
    [InlineData("B) Cadences on Di", ByzantineFormulaFunction.Medial)]
    [InlineData("A) Initial Formulae: Di - Zo", ByzantineFormulaFunction.Opening)]
    [InlineData("A) Intial Formulae Ga - Ke", ByzantineFormulaFunction.Opening)]
    [InlineData("A) Initial Syllable", ByzantineFormulaFunction.Opening)]
    [InlineData("M) Semi-Final Formulae Ga - Di", ByzantineFormulaFunction.SemiFinal)]
    [InlineData("H) Semi-final Formulae: Ke - Ga", ByzantineFormulaFunction.SemiFinal)]
    [InlineData("O) Final Cadences Di - Pa", ByzantineFormulaFunction.Final)]
    [InlineData("J) Other Final Cadences", ByzantineFormulaFunction.Final)]
    [InlineData("F) Ending Formulae", ByzantineFormulaFunction.Final)]
    [InlineData("P) Final Cadence for Theotokia", ByzantineFormulaFunction.TheotokionEnding)]
    [InlineData("G) Endings for Theotokia*", ByzantineFormulaFunction.TheotokionEnding)]
    [InlineData("G) Bridges", ByzantineFormulaFunction.Bridge)]
    [InlineData("L) Old (slow) Sticheraric Formulae", ByzantineFormulaFunction.OldSticheraric)]
    [InlineData("AB) Old Sticheraric Formulae", ByzantineFormulaFunction.OldSticheraric)]
    [InlineData("K) Formulae with Fthoras", ByzantineFormulaFunction.Phthora)]
    [InlineData("E) Formulae with Fthores", ByzantineFormulaFunction.Phthora)]
    [InlineData("M) Fthoras", ByzantineFormulaFunction.Phthora)]
    [InlineData("F) Other Formulae", ByzantineFormulaFunction.Other)]
    [InlineData("I) Ga - High Nee - Ga", ByzantineFormulaFunction.Other)]
    public void AHeadingNamesItsFunction(string heading, ByzantineFormulaFunction expected)
        => Assert.Equal(expected, ByzantineFormulaHeadings.FunctionOf(heading));

    [Fact]
    public void ALibraryLineIsRead()
    {
        // The package's own worked example (Research/03_DigitizationHistory.md): First Mode
        // sticheraric, Pa the final, five notes on two syllables, five beats.
        const string line = "{\"id\":\"main/Formula1:00054\",\"profileId\":\"main/Formula1|Pa\",\"document\":\"main/Formula1\",\"modeFamily\":1,\"modeFinal\":\"Pa\",\"genreHint\":\"Sticheraric\",\"sourceSection\":\"A) Accented on Last Syllable\",\"sourceSubsection\":null,\"precedingDegree\":0,\"entryDegree\":-1,\"exitDegree\":0,\"finalRelative\":[-1,-2,-1,1,0],\"notatedDurationRational\":[[1,2],[1,2],[1,1],[1,1],[2,1]],\"accentPattern\":\"01\",\"syllableBoundaries\":[0,3],\"printedCrosswalk\":{\"printedLineIds\":[\"PDF:0027:013\"]},\"requiresFinalProfileSelection\":false,\"variantId\":\"main/Formula1:00054#segment1\",\"theoreticalFinalRelativeMoria\":[-12,-20,-12,10,0],\"theoreticalScaleId\":\"diatonicNi\"}";
        var library = ByzantineFormulaLibrary.Read(new StringReader(line));
        var f = Assert.Single(library.Formulas);
        Assert.Equal("main/Formula1:00054#segment1", f.VariantId);
        Assert.Equal(1, f.Mode);
        Assert.Equal(ByzantineChantKind.Sticheraric, f.Kind);
        Assert.Equal(ByzantineFormulaFunction.Medial, f.Function);
        Assert.Equal(0, f.PrecedingDegree);
        Assert.Equal(new[] { -1, -2, -1, 1, 0 }, f.Degrees);
        Assert.Equal(-1, f.EntryDegree);
        Assert.Equal(0, f.ExitDegree);
        Assert.Equal(5.0, f.TotalBeats);
        Assert.Equal(2, f.SyllableCount);
        Assert.Equal(new[] { 0, 3 }, f.SyllableStarts);
        Assert.Equal("PDF:0027:013", f.PrintedLine);
        Assert.False(f.HasAlternativeFinals);
        var form = Assert.Single(library.Forms);
        Assert.Equal("main/Formula1|Pa", form.ProfileId);
        Assert.Same(ByzantineScale.Diatonic, form.Scale);
        Assert.Equal(1, form.FinalStepFromNi);
    }

    [Fact]
    public void TheDegreeNamesAreScaleStepsFromNi()
    {
        Assert.Equal(0, ByzantineScale.StepFromNi("Ni"));
        Assert.Equal(1, ByzantineScale.StepFromNi("Pa"));
        Assert.Equal(4, ByzantineScale.StepFromNi("Di"));
        Assert.Equal(-1, ByzantineScale.StepFromNi("Low Zo"));
        Assert.Equal(7, ByzantineScale.StepFromNi("High Nee"));
        Assert.Equal("Low Zo", ByzantineScale.NameOfStep(-1));
        Assert.Equal("High Ni", ByzantineScale.NameOfStep(7));
        Assert.Equal("Ke", ByzantineScale.NameOfStep(5));
    }

    [Fact]
    public void TheScalesStandAsTheLibraryTunesThem()
    {
        // Diatonic from Ni: Ni 0, Pa 12, Vou 22, Ga 30, Di 42, Ke 54, Zo 64, High Ni 72.
        Assert.Equal(new[] { 0, 12, 22, 30, 42, 54, 64, 72 },
            Enumerable.Range(0, 8).Select(ByzantineScale.Diatonic.MoriaFromNi).ToArray());
        // Soft chromatic, 8 14 8 12 8 14 8 from Di: Pa stands 12 above Ni, Vou 8 above Pa.
        Assert.Equal(new[] { 0, 12, 20, 34, 42, 50, 64, 72 },
            Enumerable.Range(0, 8).Select(ByzantineScale.SoftChromatic.MoriaFromNi).ToArray());
        // Hard chromatic, 6 20 4 12 6 20 4 from Pa.
        Assert.Equal(new[] { 0, 4, 10, 30, 34, 46, 52, 72 },
            Enumerable.Range(0, 8).Select(ByzantineScale.HardChromatic.MoriaFromNi).ToArray());
        // Enharmonic, 12 12 6 12 12 12 6 from Ga.
        Assert.Equal(new[] { 0, 12, 24, 30, 42, 54, 60, 72 },
            Enumerable.Range(0, 8).Select(ByzantineScale.Enharmonic.MoriaFromNi).ToArray());
        // Below Ni the scale repeats at the octave.
        Assert.Equal(-8, ByzantineScale.Diatonic.MoriaFromNi(-1));
        // The package's example: First Mode, final Pa; the step below the final is 12 moria
        // under it, two steps below 20 under it, one above 10 over it.
        Assert.Equal(-12, ByzantineScale.Diatonic.MoriaFromFinal(1, -1));
        Assert.Equal(-20, ByzantineScale.Diatonic.MoriaFromFinal(1, -2));
        Assert.Equal(10, ByzantineScale.Diatonic.MoriaFromFinal(1, 1));
    }

    [Fact]
    public void EachScaleBuildsATuningOnTheWhiteKeys()
    {
        foreach (var scale in ByzantineScale.All)
        {
            var asset = scale.BuildTuning();
            Assert.True(asset.TryBuildTuningTable(out var table, out var error), error);
            Assert.NotNull(table);
            // The black keys sound nothing.
            Assert.False(table!.IsMapped(61));
            // Each white key stands its scale's moria above the diatonic Ni (middle C at its
            // ordinary pitch), octave by octave.
            for (int step = -7; step <= 14; step++)
            {
                int key = ByzantineScale.KeyOfStep(step);
                Assert.True(table.IsMapped(key));
                Assert.Equal(6000.0 + scale.SoundingMoriaFromDiatonicNi(step) * ByzantineScale.CentsPerMorion, table.CentsFor(key), 2);
            }
            // The scale's base degree stands where the diatonic scale has that degree.
            Assert.Equal(ByzantineScale.Diatonic.MoriaFromNi(scale.BaseStepFromNi), scale.SoundingMoriaFromDiatonicNi(scale.BaseStepFromNi));
        }
        // Ni is middle C in every scale but the hard chromatic, whose Ni stands 4 moria under
        // its Pa: 8 moria above middle C.
        Assert.Equal(0, ByzantineScale.Diatonic.SoundingMoriaFromDiatonicNi(0));
        Assert.Equal(0, ByzantineScale.SoftChromatic.SoundingMoriaFromDiatonicNi(0));
        Assert.Equal(0, ByzantineScale.Enharmonic.SoundingMoriaFromDiatonicNi(0));
        Assert.Equal(8, ByzantineScale.HardChromatic.SoundingMoriaFromDiatonicNi(0));
        Assert.Equal(12, ByzantineScale.HardChromatic.SoundingMoriaFromDiatonicNi(1));
        Assert.Equal(62, ByzantineScale.KeyOfStep(1));
        Assert.Equal(59, ByzantineScale.KeyOfStep(-1));
        Assert.Equal(72, ByzantineScale.KeyOfStep(7));
    }

    [Fact]
    public void TheLibraryHoldsThePackagesCounts()
    {
        var library = Library.Value;
        if (library == null) return; // the library folder is not on this machine

        // The package's Phase 3 report: 7,010 profiled records, 6,291 with a theoretical tuning.
        Assert.Equal(7010, library.Formulas.Length);
        Assert.Equal(6291, library.Formulas.Count(f => !f.TheoreticalMoria.IsDefault));
        Assert.Equal(7010, library.Formulas.Select(f => (f.VariantId, f.ProfileId)).Distinct().Count());
        Assert.Equal(Enumerable.Range(1, 8), library.Forms.Select(f => f.Mode).Distinct().OrderBy(m => m));
        Assert.All(library.Formulas, f =>
        {
            Assert.Equal(f.Degrees.Length, f.Durations.Length);
            Assert.Equal(f.AccentPattern.Length, f.SyllableStarts.Length);
            Assert.Equal(0, f.SyllableStarts[0]);
            Assert.True(f.AccentPattern.All(c => c is '0' or '1' or 'X'));
        });
    }

    [Fact]
    public void EveryTheoreticalTuningOfTheLibraryIsRecomputed()
    {
        var library = Library.Value;
        if (library == null) return;

        int checkedCount = 0;
        foreach (var form in library.Forms.Where(f => f.Scale != null))
            foreach (var f in form.Formulas.Where(f => !f.TheoreticalMoria.IsDefault))
            {
                var mine = f.Degrees.Select(d => form.Scale!.MoriaFromFinal(form.FinalStepFromNi, d)).ToArray();
                Assert.True(mine.SequenceEqual(f.TheoreticalMoria),
                    $"{f.VariantId} [{f.ProfileId}]: library {string.Join(",", f.TheoreticalMoria)}, computed {string.Join(",", mine)}");
                checkedCount++;
            }
        Assert.Equal(6291, checkedCount);
    }

    /// <summary>A measurement, not a check: what each form holds, by function, and how its
    /// formulas join. Written to the file ZYLAFAUN_BYZANTINE_REPORT names.</summary>
    [Fact]
    public void TheFormsOfTheLibrary_Measured()
    {
        var library = Library.Value;
        string? reportPath = Environment.GetEnvironmentVariable("ZYLAFAUN_BYZANTINE_REPORT");
        if (library == null || string.IsNullOrWhiteSpace(reportPath)) return;

        var sb = new StringBuilder();
        foreach (var form in library.Forms)
        {
            var fs = form.Formulas;
            string Count(ByzantineFormulaFunction fn) => fs.Count(f => f.Function == fn).ToString();
            var medial = fs.Where(f => f.Function == ByzantineFormulaFunction.Medial).ToList();
            var finals = fs.Where(f => f.Function == ByzantineFormulaFunction.Final).ToList();
            var semis = fs.Where(f => f.Function == ByzantineFormulaFunction.SemiFinal).ToList();
            var openings = fs.Where(f => f.Function == ByzantineFormulaFunction.Opening).ToList();
            string Hist(System.Collections.Generic.IEnumerable<int> xs)
                => string.Join(" ", xs.GroupBy(x => x).OrderBy(g => g.Key).Select(g => $"{g.Key}:{g.Count()}"));
            var medialStarts = medial.Select(f => f.PrecedingDegree).ToHashSet();
            int deadEnds = medial.Count(f => !medialStarts.Contains(f.ExitDegree));
            sb.AppendLine($"== {form.DisplayName}  scale {form.Scale?.Id ?? "none"}  formulas {fs.Length}");
            sb.AppendLine($"   opening {Count(ByzantineFormulaFunction.Opening)} medial {medial.Count} semi-final {semis.Count} final {finals.Count} theotokion {Count(ByzantineFormulaFunction.TheotokionEnding)} bridge {Count(ByzantineFormulaFunction.Bridge)} old {Count(ByzantineFormulaFunction.OldSticheraric)} phthora {Count(ByzantineFormulaFunction.Phthora)} other {Count(ByzantineFormulaFunction.Other)}");
            sb.AppendLine($"   medial from: {Hist(medial.Select(f => f.PrecedingDegree))}");
            sb.AppendLine($"   medial to:   {Hist(medial.Select(f => f.ExitDegree))}   (medial formulas no medial formula can follow: {deadEnds})");
            sb.AppendLine($"   medial syllables: {Hist(medial.Select(f => f.SyllableCount))}");
            if (openings.Count > 0) sb.AppendLine($"   opening from>to: {Hist2(openings)}");
            if (semis.Count > 0) sb.AppendLine($"   semi-final from>to: {Hist2(semis)}");
            sb.AppendLine($"   final from>to: {Hist2(finals)}");
            sb.AppendLine($"   range: {fs.Min(f => f.LowestDegree)} to {fs.Max(f => f.HighestDegree)}");
        }
        File.WriteAllText(reportPath, sb.ToString());

        static string Hist2(System.Collections.Generic.IEnumerable<ByzantineFormula> xs)
            => string.Join(" ", xs.GroupBy(f => (f.PrecedingDegree, f.ExitDegree)).OrderBy(g => g.Key)
                .Select(g => $"{g.Key.PrecedingDegree}>{g.Key.ExitDegree}:{g.Count()}"));
    }
}
