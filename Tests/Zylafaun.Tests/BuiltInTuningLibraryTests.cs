using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using Zylafaun.Models.Resources.Tunings;
using Zylafaun.Services;
using Zylafaun.Services.Tuning;

namespace Zylafaun.Tests;

/// <summary>
/// The tuning library that ships with the program (ruling D135 with his option D,
/// 2026-08-10). Every file is checked against the definition of the temperament it
/// claims to be, so a mistyped digit fails the build rather than quietly mistuning a
/// composition. The values are not compared against another program's output — each
/// test states the property that defines the temperament and checks the file has it.
/// </summary>
public class BuiltInTuningLibraryTests
{
    /// <summary>A pure fifth, 3/2, in cents.</summary>
    private const double PureFifth = 701.9550008653874;

    /// <summary>The Pythagorean comma: twelve pure fifths less seven octaves.</summary>
    private const double PythagoreanComma = 23.460010384649;

    /// <summary>The syntonic comma, 81/80.</summary>
    private const double SyntonicComma = 21.5062895967;

    private static string LibraryFolder =>
        Path.Combine(AppContext.BaseDirectory, "Resources", "Tunings");

    private static TuningAsset Load(string name)
    {
        var asset = TuningAssetRegistry.ReadBuiltInTunings(LibraryFolder)
            .FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.Ordinal));
        Assert.True(asset.Name is not null, $"No built-in tuning named '{name}' was found in {LibraryFolder}.");
        Assert.True(asset.Asset is not null, $"The built-in tuning '{name}' could not be read.");
        return asset.Asset!;
    }

    /// <summary>The twelve fifths of an octave-repeating twelve-note tuning, in cents.</summary>
    private static double[] FifthsOf(TuningTable table) =>
        Enumerable.Range(60, 12).Select(k => table.CentsFor(k + 7) - table.CentsFor(k)).ToArray();

    [Fact]
    public void TheLibraryShipsBesideTheExeAndEveryFileInItCanBeRead()
    {
        Assert.True(Directory.Exists(LibraryFolder),
            $"The built-in tuning library did not reach the output folder: {LibraryFolder}");

        var found = TuningAssetRegistry.ReadBuiltInTunings(LibraryFolder);
        Assert.True(found.Count >= 28, $"Expected at least 28 built-in tunings, found {found.Count}.");

        var unreadable = found.Where(t => t.Asset is null).Select(t => t.Name).ToList();
        Assert.True(unreadable.Count == 0, "These shipped tuning files could not be read: " + string.Join(", ", unreadable));

        // Every one of them must also produce 128 finite pitches, not merely parse.
        foreach (var (name, asset) in found)
        {
            var table = asset!.BuildTuningTable();
            Assert.All(table.ToPitchArray(), cents => Assert.True(double.IsFinite(cents), $"{name} produced a pitch that is not finite."));
        }
    }

    [Theory]
    [InlineData("12-tone equal temperament", 12)]
    [InlineData("19-tone equal temperament", 19)]
    [InlineData("24-tone equal temperament", 24)]
    [InlineData("31-tone equal temperament", 31)]
    [InlineData("53-tone equal temperament", 53)]
    public void AnEqualDivisionHasEqualSteps(string name, int divisions)
    {
        var table = Load(name).BuildTuningTable();
        var step = 1200.0 / divisions;

        // Four decimal places, not more: the shipped files carry six, so a difference
        // of two stored values can be a millionth of a cent out. Ten-thousandths of a
        // cent is still four orders of magnitude finer than anything audible.
        for (int key = 60; key < 60 + divisions; key++)
            Assert.Equal(step, table.CentsFor(key + 1) - table.CentsFor(key), 4);

        // And the whole run of them closes at the octave.
        Assert.Equal(1200.0, table.CentsFor(60 + divisions) - table.CentsFor(60), 4);
    }

    [Fact]
    public void QuarterCommaMeantoneHasPureMajorThirds()
    {
        // The property the temperament exists to produce: tempering each fifth by a
        // quarter of the syntonic comma makes four fifths, less two octaves, land on a
        // pure 5/4.
        var table = Load("Quarter-comma meantone").BuildTuningTable();

        Assert.Equal(1.25, table.FrequencyHz(64) / table.FrequencyHz(60), 6);
        Assert.Equal(PureFifth - SyntonicComma / 4.0, table.CentsFor(67) - table.CentsFor(60), 4);
    }

    [Fact]
    public void ThirdCommaMeantoneHasPureMinorThirds()
    {
        var table = Load("Third-comma meantone").BuildTuningTable();

        Assert.Equal(6.0 / 5.0, table.FrequencyHz(63) / table.FrequencyHz(60), 6);
        Assert.Equal(PureFifth - SyntonicComma / 3.0, table.CentsFor(67) - table.CentsFor(60), 4);
    }

    [Fact]
    public void SixthCommaMeantoneTempersEachFifthBySixthOfTheSyntonicComma()
    {
        var table = Load("Sixth-comma meantone").BuildTuningTable();
        Assert.Equal(PureFifth - SyntonicComma / 6.0, table.CentsFor(67) - table.CentsFor(60), 4);
    }

    [Fact]
    public void TwoSeventhCommaMeantoneLeavesBothThirdsEquallyNarrow()
    {
        // Zarlino's design intent, 1558: tempering each fifth by two sevenths of the
        // syntonic comma leaves the major third and the minor third each narrow by a
        // seventh of that comma, so neither is favoured at the other's cost. That
        // even-handedness is the property the temperament exists to produce, and it
        // is what separates it from quarter-comma (pure major thirds) and
        // third-comma (pure minor thirds).
        var table = Load("Two-seventh-comma meantone").BuildTuningTable();

        Assert.Equal(PureFifth - SyntonicComma * 2.0 / 7.0, table.CentsFor(67) - table.CentsFor(60), 4);

        var pureMajorThird = 1200.0 * Math.Log2(5.0 / 4.0);
        var pureMinorThird = 1200.0 * Math.Log2(6.0 / 5.0);
        Assert.Equal(pureMajorThird - SyntonicComma / 7.0, table.CentsFor(64) - table.CentsFor(60), 4);
        Assert.Equal(pureMinorThird - SyntonicComma / 7.0, table.CentsFor(63) - table.CentsFor(60), 4);
    }

    /// <summary>
    /// The step from each degree to the next, in cents to three places. None of the
    /// extended meantone chains carries a keyboard mapping, so the linear mapping puts
    /// their degrees on consecutive keys from 60 and a step is one key.
    /// </summary>
    private static List<double> StepsOf(TuningTable table, int degreeCount) =>
        Enumerable.Range(60, degreeCount)
            .Select(k => Math.Round(table.CentsFor(k + 1) - table.CentsFor(k), 3))
            .ToList();

    /// <summary>
    /// The extended meantone chains, each the same chain of fifths as its twelve-note
    /// parent carried further so that both members of a split accidental are present.
    /// Three properties are checked for each: the octave arrives where the degree count
    /// says it does, the tempered fifth and the parent's characteristic third survive
    /// the extension, and — the property that keeps a chain from being confused with the
    /// equal temperament of the same size — there are exactly two step sizes, in the
    /// stated numbers. 19-tone equal has every step at 63.158 cents and 31-tone equal
    /// every step at 38.710, so a matching count of two unequal steps rules both out.
    ///
    /// The degree numbers are not the semitone numbers of a twelve-note octave: once
    /// D-sharp and E-flat are both present as degrees of their own, the fifth is eleven
    /// degrees up in a nineteen-note chain and eighteen in a thirty-one.
    /// </summary>
    [Theory]
    [InlineData("Quarter-comma meantone (19 notes)", 19, 11, 6, 76.049, 12, 41.059, 7)]
    [InlineData("Quarter-comma meantone (31 notes)", 31, 18, 10, 41.059, 19, 34.990, 12)]
    [InlineData("Two-seventh-comma meantone (19 notes)", 19, 11, 6, 70.672, 12, 50.276, 7)]
    [InlineData("Two-seventh-comma meantone (31 notes)", 31, 18, 10, 50.276, 19, 20.397, 12)]
    public void AnExtendedMeantoneChainKeepsItsFifthAndIsNotTheEqualTemperamentOfTheSameSize(
        string name, int degreeCount, int fifthDegree, int majorThirdDegree,
        double stepA, int countA, double stepB, int countB)
    {
        var table = Load(name).BuildTuningTable();
        var quarterComma = name.StartsWith("Quarter-comma", StringComparison.Ordinal);
        var temperedFifth = quarterComma
            ? PureFifth - SyntonicComma / 4.0
            : PureFifth - SyntonicComma * 2.0 / 7.0;

        Assert.Equal(1200.0, table.CentsFor(60 + degreeCount) - table.CentsFor(60), 4);
        Assert.Equal(temperedFifth, table.CentsFor(60 + fifthDegree) - table.CentsFor(60), 4);

        // Quarter-comma is defined by its pure major third; two-seventh-comma by a major
        // third narrow of pure by a seventh of the syntonic comma. Extending the chain
        // must not disturb either.
        var pureMajorThird = 1200.0 * Math.Log2(5.0 / 4.0);
        var expectedThird = quarterComma ? pureMajorThird : pureMajorThird - SyntonicComma / 7.0;
        Assert.Equal(expectedThird, table.CentsFor(60 + majorThirdDegree) - table.CentsFor(60), 3);

        var steps = StepsOf(table, degreeCount);
        Assert.Equal(
            new List<double> { stepA, stepB }.OrderBy(s => s).ToList(),
            steps.Distinct().OrderBy(s => s).ToList());
        Assert.Equal(countA, steps.Count(s => s == stepA));
        Assert.Equal(countB, steps.Count(s => s == stepB));
    }

    [Fact]
    public void TheFourteenNoteQuarterCommaChainIsAPartialChainAndHasThreeStepSizes()
    {
        // Gibelius 1666: twelve notes plus the split D-sharp/E-flat and G-sharp/A-flat,
        // so the chain runs A-flat to D-sharp. Being a partial chain rather than a full
        // one, it does NOT have the two step sizes the nineteen- and thirty-one-note
        // chains have — the places where the chain simply stops leave the wide
        // 117.108-cent step of the twelve-note keyboard standing beside the narrow ones.
        // That third step size is the signature of a partial chain, not a defect.
        var table = Load("Quarter-comma meantone (14 notes)").BuildTuningTable();

        Assert.Equal(1200.0, table.CentsFor(74) - table.CentsFor(60), 4);
        Assert.Equal(PureFifth - SyntonicComma / 4.0, table.CentsFor(68) - table.CentsFor(60), 4);
        Assert.Equal(1.25, table.FrequencyHz(65) / table.FrequencyHz(60), 6);

        var steps = StepsOf(table, 14);
        Assert.Equal(
            new List<double> { 41.059, 76.049, 117.108 },
            steps.Distinct().OrderBy(s => s).ToList());
    }

    [Fact]
    public void TheEqualBeatingMeantoneIsIrregularAndItsNarrowestFifthIsTheTwoSeventhCommaFifth()
    {
        // Ellis no. 8. Every other meantone in the library is regular: eleven fifths of
        // one size and a wolf. This one has twelve different sizes, which is what an
        // equal-beating scheme costs — a fifth's beat rate depends on how high it is
        // sounded, so equal rates require unequal sizes. It carries the two-seventh-comma
        // name because that is where its narrowest fifth sits.
        var fifths = FifthsOf(Load("Equal-beating meantone (Ellis no. 8)").BuildTuningTable());

        Assert.Equal(12, fifths.Select(f => Math.Round(f, 3)).Distinct().Count());

        var withoutWolf = fifths.OrderBy(f => f).Take(11).ToList();
        Assert.Equal(PureFifth - SyntonicComma * 2.0 / 7.0, withoutWolf.Min(), 3);
        Assert.Equal(698.675, withoutWolf.Max(), 3);
        Assert.Equal(729.520, fifths.Max(), 3);
    }

    [Fact]
    public void PythagoreanHasPureFifthsEverywhereButTheWolf()
    {
        var fifths = FifthsOf(Load("Pythagorean").BuildTuningTable());

        var pure = fifths.Count(f => Math.Abs(f - PureFifth) < 0.001);
        Assert.Equal(11, pure);

        // The twelfth absorbs the whole Pythagorean comma.
        var wolf = fifths.Single(f => Math.Abs(f - PureFifth) >= 0.001);
        Assert.Equal(PureFifth - PythagoreanComma, wolf, 4);
    }

    [Theory]
    [InlineData("Werckmeister III", 4)]     // four fifths narrowed by a quarter comma each
    [InlineData("Vallotti", 6)]             // six narrowed by a sixth each
    [InlineData("Young", 6)]
    [InlineData("Kellner", 5)]              // five narrowed by a fifth each
    public void AWellTemperamentClosesTheCircleWithNoWolf(string name, int temperedFifths)
    {
        var fifths = FifthsOf(Load(name).BuildTuningTable());

        // Every fifth usable: none strays far enough from pure to be a wolf. The
        // widest deviation among these is Werckmeister's 5.87 cents; 13 cents is the
        // threshold that also separates them from sixth-comma meantone, whose wolf is
        // 15.97 cents wide — the narrowest wolf in the library.
        Assert.All(fifths, f => Assert.True(Math.Abs(f - PureFifth) < 13.0,
            $"{name} has a fifth {f:0.###} cents wide, which is a wolf."));

        var pure = fifths.Count(f => Math.Abs(f - PureFifth) < 0.001);
        Assert.Equal(12 - temperedFifths, pure);

        // The tempering is shared out evenly among the tempered fifths, and the whole
        // of the Pythagorean comma is accounted for.
        var totalNarrowing = fifths.Sum(f => PureFifth - f);
        Assert.Equal(PythagoreanComma, totalNarrowing, 4);
    }

    [Fact]
    public void KirnbergerIIIHasAPureMajorThirdOnCAndNoWolf()
    {
        var table = Load("Kirnberger III").BuildTuningTable();
        var fifths = FifthsOf(table);

        Assert.Equal(1.25, table.FrequencyHz(64) / table.FrequencyHz(60), 6);
        Assert.All(fifths, f => Assert.True(Math.Abs(f - PureFifth) < 13.0));
        Assert.Equal(PythagoreanComma, fifths.Sum(f => PureFifth - f), 4);
    }

    [Fact]
    public void KirnbergerIIHasAPureMajorThirdOnCAndNoWolf()
    {
        var table = Load("Kirnberger II").BuildTuningTable();
        var fifths = FifthsOf(table);

        Assert.Equal(1.25, table.FrequencyHz(64) / table.FrequencyHz(60), 6);
        Assert.All(fifths, f => Assert.True(Math.Abs(f - PureFifth) < 13.0));
        Assert.Equal(PythagoreanComma, fifths.Sum(f => PureFifth - f), 4);
    }

    [Fact]
    public void VallottiAndYoungAreTheSameTemperamentStartedAtADifferentPlace()
    {
        // Both narrow six consecutive fifths by a sixth of the comma; Young's run
        // starts one fifth higher, so the two differ but their multisets of fifths
        // match exactly.
        var vallotti = FifthsOf(Load("Vallotti").BuildTuningTable()).OrderBy(f => f).ToArray();
        var young = FifthsOf(Load("Young").BuildTuningTable()).OrderBy(f => f).ToArray();

        for (int i = 0; i < 12; i++)
            Assert.Equal(vallotti[i], young[i], 4);

        var vallottiTable = Load("Vallotti").BuildTuningTable();
        var youngTable = Load("Young").BuildTuningTable();
        Assert.NotEqual(vallottiTable.CentsFor(65), youngTable.CentsFor(65), 3);  // F differs
    }

    [Fact]
    public void JustIntonationIsBuiltFromWholeNumberRatios()
    {
        var fiveLimit = Load("Five-limit just intonation").BuildTuningTable();
        Assert.Equal(1.25, fiveLimit.FrequencyHz(64) / fiveLimit.FrequencyHz(60), 9);   // 5/4
        Assert.Equal(1.5, fiveLimit.FrequencyHz(67) / fiveLimit.FrequencyHz(60), 9);    // 3/2
        Assert.Equal(6.0 / 5.0, fiveLimit.FrequencyHz(63) / fiveLimit.FrequencyHz(60), 9);

        var ptolemy = Load("Ptolemy's intense diatonic").BuildTuningTable();
        // Seven degrees, so the eighth key up is the octave.
        Assert.Equal(2.0, ptolemy.FrequencyHz(67) / ptolemy.FrequencyHz(60), 9);
        Assert.Equal(1.25, ptolemy.FrequencyHz(62) / ptolemy.FrequencyHz(60), 9);       // third degree = 5/4

        var harmonics = Load("Harmonic series 8 to 16").BuildTuningTable();
        // Harmonics 8..16 over a fundamental: each key is the next whole harmonic.
        for (int h = 9; h <= 16; h++)
            Assert.Equal(h / 8.0, harmonics.FrequencyHz(60 + (h - 8)) / harmonics.FrequencyHz(60), 9);
    }

    [Fact]
    public void BohlenPierceRepeatsAtTheTritaveAndNotAtTheOctave()
    {
        var table = Load("Bohlen-Pierce").BuildTuningTable();

        Assert.Equal(3.0, table.FrequencyHz(73) / table.FrequencyHz(60), 6);
        Assert.NotEqual(2.0, table.FrequencyHz(72) / table.FrequencyHz(60), 3);
    }

    [Fact]
    public void TheBaroquePitchEntryCarriesItsKeyboardMappingAndSoundsAt415()
    {
        var asset = Load("Quarter-comma meantone at A=415");

        Assert.True(asset.HasKeyboardMapping);

        var low = asset.BuildTuningTable();
        Assert.Equal(415.0, low.FrequencyHz(69), 6);

        // Same temperament, only re-anchored: the intervals are identical to the
        // 440 entry's, and the whole thing sits a quarter tone or so lower.
        var normal = Load("Quarter-comma meantone").BuildTuningTable();
        var shift = 1200.0 * Math.Log2(415.0 / 440.0);
        for (int key = 0; key < TuningTable.KeyCount; key++)
            Assert.Equal(normal.CentsFor(key) + shift, low.CentsFor(key), 6);
    }

    [Fact]
    public void EveryEntryDescribesItselfWithoutError()
    {
        // The Assets panel shows this line for each entry; a file that cannot be read
        // would show "cannot be read" there instead of its degree count.
        foreach (var (name, asset) in TuningAssetRegistry.ReadBuiltInTunings(LibraryFolder))
        {
            var description = asset!.DescribeBriefly();
            Assert.DoesNotContain("cannot be read", description);
            Assert.Contains("degrees", description);
        }
    }

    [Fact]
    public void ScaleAndMappingFilesAreThePairedShippedForm()
    {
        // The entries that ship a keyboard mapping, named outright. This test is the
        // place a change says so out loud, rather than letting a stray .kbm attach
        // itself to the wrong scale by sharing its name.
        var withMapping = TuningAssetRegistry.ReadBuiltInTunings(LibraryFolder)
            .Where(t => t.Asset!.HasKeyboardMapping)
            .Select(t => t.Name)
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToList();

        Assert.Equal(new List<string>
        {
            "Byzantine diatonic",
            "Byzantine enharmonic",
            "Byzantine hard chromatic",
            "Byzantine soft chromatic",
            "Daseian scale (Musica enchiriadis)",
            "Gregorian gamut (Pythagorean)",
            "Gregorian gamut (just thirds)",
            "Quarter-comma meantone at A=415",
        }, withMapping);
    }

    [Fact]
    public void TheDaseianScaleRepeatsAtTheFifthAndBreaksTheOctave()
    {
        // Musica enchiriadis, 9th century: the same tetrachord from fifth to fifth.
        // The octave failing to come out right is the whole point of it, not a defect.
        var asset = Load("Daseian scale (Musica enchiriadis)");
        var scale = ScalaScale.ParseText(asset.ScaleFileText);
        var table = asset.BuildTuningTable();

        Assert.Equal(4, scale.DegreeCount);
        Assert.Equal(701.955, scale.PeriodCents, 3);

        // Tone, semitone, tone — and the fourth degree closes the tetrachord's fifth.
        Assert.Equal(203.910, scale.CentsForDegree(1), 3);          // 9/8
        Assert.Equal(90.225, scale.CentsForDegree(2) - scale.CentsForDegree(1), 3);   // 256/243
        Assert.Equal(203.910, scale.CentsForDegree(3) - scale.CentsForDegree(2), 3);
        Assert.Equal(498.045, scale.CentsForDegree(3), 3);          // 4/3

        // Four keys up is a fifth, always.
        for (int key = 60; key <= 100; key++)
            Assert.Equal(1.5, table.FrequencyHz(key + 4) / table.FrequencyHz(key), 6);

        // Eight keys up is therefore two fifths, a ninth — NOT an octave.
        Assert.Equal(2.25, table.FrequencyHz(68) / table.FrequencyHz(60), 6);

        // The augmented octaves the treatise is known for. With four keys to the
        // fifth, the B flat of the lowest tetrachord sits on key 62 and the B natural
        // two tetrachords up on key 69; F sits on key 66 and F sharp on key 73. Each
        // pair is an octave plus an apotome, 2187/2048, apart — 1313.685 cents.
        const double octavePlusApotome = 1313.685;
        Assert.Equal(octavePlusApotome, table.CentsFor(69) - table.CentsFor(62), 3);
        Assert.Equal(octavePlusApotome, table.CentsFor(73) - table.CentsFor(66), 3);
        Assert.Equal(2187.0 / 2048, table.FrequencyHz(69) / (2.0 * table.FrequencyHz(62)), 9);
    }

    [Fact]
    public void TheJustGamutPutsPureThirdsAndSixthsWhereThePythagoreanOneHasWideOnes()
    {
        // Odington's and Marchetto's testimony that singers did not sing Pythagorean
        // thirds, taken at its word: same eight gamut degrees, 5-limit thirds.
        var just = Load("Gregorian gamut (just thirds)").BuildTuningTable();
        var pythagorean = Load("Gregorian gamut (Pythagorean)").BuildTuningTable();

        Assert.Equal(1.25, just.FrequencyHz(64) / just.FrequencyHz(60), 9);       // E, 5/4
        Assert.Equal(5.0 / 3, just.FrequencyHz(69) / just.FrequencyHz(60), 9);    // A, 5/3
        Assert.Equal(15.0 / 8, just.FrequencyHz(71) / just.FrequencyHz(60), 9);   // B natural

        // The two gamuts agree on the notes built from fifths alone and part by a
        // syntonic comma on the thirds and sixths.
        foreach (var key in new[] { 60, 62, 65, 67, 70, 72 })
            Assert.Equal(pythagorean.CentsFor(key), just.CentsFor(key), 4);

        const double syntonicComma = 21.506;
        foreach (var key in new[] { 64, 69, 71 })
            Assert.Equal(syntonicComma, pythagorean.CentsFor(key) - just.CentsFor(key), 2);

        // B flat stays a pure fourth above F, which is what it is there for.
        Assert.Equal(4.0 / 3, just.FrequencyHz(70) / just.FrequencyHz(65), 9);

        // Same silent keys as the Pythagorean gamut: it is the same gamut.
        foreach (var key in new[] { 61, 63, 66, 68 })
            Assert.False(just.IsMapped(key));
    }

    // ───────────────────────── chant tunings ─────────────────────────

    /// <summary>One morion: the 72nd part of the octave the 1881 committee measures in.</summary>
    private const double Morion = 1200.0 / 72.0;

    [Theory]
    // genus, the tetrachord in moria; the octave is tetrachord + 12 + tetrachord.
    [InlineData("Byzantine diatonic", 12, 10, 8)]
    [InlineData("Byzantine soft chromatic", 8, 14, 8)]
    [InlineData("Byzantine hard chromatic", 6, 20, 4)]
    [InlineData("Byzantine enharmonic", 12, 12, 6)]
    public void AByzantineGenusIsItsTetrachordTwiceWithADisjunctiveToneBetween(
        string name, int first, int second, int third)
    {
        var asset = Load(name);
        var scale = ScalaScale.ParseText(asset.ScaleFileText);

        // Seven degrees to the octave: Ni Pa Vou Ga Di Ke Zo, then Ni again.
        Assert.Equal(7, scale.DegreeCount);
        Assert.Equal(1200.0, scale.PeriodCents, 6);

        var expected = new[] { first, second, third, 12, first, second, third };
        Assert.Equal(72, expected.Sum());

        var previous = 0.0;
        for (int degree = 1; degree <= 7; degree++)
        {
            var step = scale.CentsForDegree(degree) - previous;
            Assert.Equal(expected[degree - 1] * Morion, step, 4);
            previous = scale.CentsForDegree(degree);
        }

        // Every degree lands on a whole morion — the point of the 72-part octave.
        for (int degree = 1; degree <= 7; degree++)
        {
            var moria = scale.CentsForDegree(degree) / Morion;
            Assert.Equal(Math.Round(moria), moria, 4);
        }

        // Each tetrachord spans a fourth (30 moria) and the fifth degree is a fifth
        // (42 moria) above the base — true of every genus, which is what makes them
        // interchangeable within a mode.
        Assert.Equal(30 * Morion, scale.CentsForDegree(3), 4);
        Assert.Equal(42 * Morion, scale.CentsForDegree(4), 4);
    }

    [Fact]
    public void TheHardChromaticGenusCarriesTheAugmentedSecond()
    {
        // Its 20-morion step is what sets this genus apart by ear: a third of an
        // octave between two adjacent degrees.
        var scale = ScalaScale.ParseText(Load("Byzantine hard chromatic").ScaleFileText);
        var step = scale.CentsForDegree(2) - scale.CentsForDegree(1);

        Assert.Equal(20 * Morion, step, 4);
        Assert.Equal(333.333, step, 3);
    }

    [Theory]
    [InlineData("Byzantine diatonic")]
    [InlineData("Byzantine soft chromatic")]
    [InlineData("Byzantine hard chromatic")]
    [InlineData("Byzantine enharmonic")]
    public void AByzantineGenusPutsItsSevenDegreesOnTheWhiteKeysAndSilencesTheRest(string name)
    {
        var table = Load(name).BuildTuningTable();

        // Ni Pa Vou Ga Di Ke Zo on the white keys from middle C.
        foreach (var key in new[] { 60, 62, 64, 65, 67, 69, 71, 72 })
            Assert.True(table.IsMapped(key), $"{name}: key {key} should sound.");

        // The black keys have no pitch in this genus and sound nothing.
        foreach (var key in new[] { 61, 63, 66, 68, 70 })
            Assert.False(table.IsMapped(key), $"{name}: key {key} should sound nothing.");

        Assert.True(table.HasUnmappedKeys);

        // Ni is anchored on middle C and stays there whichever genus is chosen, so
        // swapping genus moves the notes above the base and not the base itself.
        Assert.Equal(261.625565, table.FrequencyHz(60), 5);
        Assert.Equal(2.0, table.FrequencyHz(72) / table.FrequencyHz(60), 6);

        // Ga is a fourth and Di a fifth above Ni in every genus.
        Assert.Equal(500.0, table.CentsFor(65) - table.CentsFor(60), 4);
        Assert.Equal(700.0, table.CentsFor(67) - table.CentsFor(60), 4);
    }

    [Fact]
    public void TheGeneraShareTheirFixedDegreesAndPartOnlyOnTheMovableOnes()
    {
        var names = new[] { "Byzantine diatonic", "Byzantine soft chromatic", "Byzantine hard chromatic", "Byzantine enharmonic" };
        var tables = names.Select(n => Load(n).BuildTuningTable()).ToList();

        // Ni, Ga, Di and the octave are the fixed degrees: the base, the fourth, the
        // fifth and the octave stand in the same place in every genus, which is what
        // lets a mode change genus part-way through a chant.
        foreach (var table in tables)
            foreach (var key in new[] { 60, 65, 67, 72 })
                Assert.Equal(tables[0].CentsFor(key), table.CentsFor(key), 4);

        // The movable degrees are the two inside each tetrachord — Pa and Vou. No two
        // genera agree on both of them, so all four scales are distinct.
        var movable = tables
            .Select(t => (Pa: Math.Round(t.CentsFor(62) - t.CentsFor(60), 3),
                          Vou: Math.Round(t.CentsFor(64) - t.CentsFor(60), 3)))
            .ToList();
        Assert.Equal(movable.Count, movable.Distinct().Count());

        // Diatonic and enharmonic do share Pa — both open with a 12-morion tone —
        // and part at Vou, where 10 moria meets 12.
        Assert.Equal(movable[0].Pa, movable[3].Pa, 3);
        Assert.NotEqual(movable[0].Vou, movable[3].Vou, 3);
        Assert.Equal(10 * Morion, movable[0].Vou - movable[0].Pa, 3);
        Assert.Equal(12 * Morion, movable[3].Vou - movable[3].Pa, 3);
    }

    [Fact]
    public void SeventyTwoEqualTemperamentIsTheFrameworkTheMoriaAreCountedIn()
    {
        var table = Load("72-tone equal temperament").BuildTuningTable();

        for (int key = 60; key < 60 + 72 && key < 127; key++)
            Assert.Equal(Morion, table.CentsFor(key + 1) - table.CentsFor(key), 4);

        // Every Byzantine degree of every genus is reachable in it.
        foreach (var name in new[] { "Byzantine diatonic", "Byzantine soft chromatic", "Byzantine hard chromatic", "Byzantine enharmonic" })
        {
            var scale = ScalaScale.ParseText(Load(name).ScaleFileText);
            for (int degree = 1; degree <= scale.DegreeCount; degree++)
            {
                var moria = scale.CentsForDegree(degree) / Morion;
                Assert.Equal(Math.Round(moria), moria, 4);
            }
        }
    }

    [Fact]
    public void TheGregorianGamutIsThePythagoreanDiatonicWithBothFormsOfB()
    {
        var asset = Load("Gregorian gamut (Pythagorean)");
        var scale = ScalaScale.ParseText(asset.ScaleFileText);
        var table = asset.BuildTuningTable();

        // Eight degrees: the seven diatonic ones plus the single alteration the
        // medieval gamut admits, B flat beside B natural.
        Assert.Equal(8, scale.DegreeCount);
        Assert.All(scale.Degrees, d => Assert.True(d.IsRatio, "The gamut is written as exact Pythagorean ratios."));

        // Each degree is what the monochord division gives, by pure fifths only.
        var expected = new (int Key, double Ratio)[]
        {
            (60, 1.0),            // C
            (62, 9.0 / 8),        // D
            (64, 81.0 / 64),      // E
            (65, 4.0 / 3),        // F
            (67, 3.0 / 2),        // G
            (69, 27.0 / 16),      // A
            (70, 16.0 / 9),       // B flat, b molle
            (71, 243.0 / 128),    // B natural, b durum
            (72, 2.0),            // C
        };

        foreach (var (key, ratio) in expected)
        {
            Assert.True(table.IsMapped(key), $"Key {key} should sound.");
            Assert.Equal(ratio, table.FrequencyHz(key) / table.FrequencyHz(60), 9);
        }

        // The remaining black keys have no pitch in the gamut.
        foreach (var key in new[] { 61, 63, 66, 68 })
            Assert.False(table.IsMapped(key), $"Key {key} should sound nothing.");

        // B flat and B natural are an apotome apart — the Pythagorean chromatic
        // semitone, 2187/2048, and the only such pair the gamut has.
        Assert.Equal(2187.0 / 2048, table.FrequencyHz(71) / table.FrequencyHz(70), 9);
    }
}
