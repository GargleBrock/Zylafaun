using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Xunit;
using Zylafaun.Services.Generators.ByzantineChant;

namespace Zylafaun.Tests;

/// <summary>
/// The Byzantine phrase assembler. The first tests run on a small made-up library and need
/// nothing on the machine. The others read the St Anthony formula library and skip when its
/// folder (<see cref="ByzantineFormulaLibraryFolder"/>) is absent. Setting
/// ZYLAFAUN_BYZANTINE_ASSEMBLY_REPORT to a file path makes
/// <see cref="EveryFormBuildsChants_Measured"/> write its table there.
/// </summary>
public class ByzantineChantAssemblerTests
{
    private static readonly Lazy<ByzantineFormulaLibrary?> Library = new(() => ByzantineFormulaLibraryFolder.TryLoad());

    // ── A made-up form: final on step 0, cadences on 0 and 2 ──────────────────

    private static string Line(string id, string section, int preceding, int[] notes, string accents)
    {
        // One note a syllable, one beat each.
        string starts = string.Join(",", Enumerable.Range(0, accents.Length));
        string durations = string.Join(",", notes.Select(_ => "[1,1]"));
        return "{\"variantId\":\"t/F:" + id + "#segment1\",\"profileId\":\"t/F|Pa\",\"document\":\"t/F\",\"modeFamily\":1,"
            + "\"modeFinal\":\"Pa\",\"genreHint\":\"Sticheraric\",\"sourceSection\":\"" + section + "\",\"sourceSubsection\":null,"
            + "\"precedingDegree\":" + preceding + ",\"finalRelative\":[" + string.Join(",", notes) + "],"
            + "\"notatedDurationRational\":[" + durations + "],\"accentPattern\":\"" + accents + "\","
            + "\"syllableBoundaries\":[" + starts + "],\"requiresFinalProfileSelection\":false,\"theoreticalScaleId\":\"diatonicNi\"}";
    }

    private static ByzantineModeForm MadeUpForm()
    {
        var lines = new[]
        {
            Line("001", "A) Medial Cadences on Pa", 0, new[] { 1, 0 }, "10"),
            Line("002", "A) Medial Cadences on Pa", 0, new[] { -1, 0, 0 }, "010"),
            Line("003", "B) Medial Cadences on Ga", 0, new[] { 1, 2 }, "01"),
            Line("004", "B) Medial Cadences on Ga", 2, new[] { 3, 2 }, "10"),
            Line("005", "A) Medial Cadences on Pa", 2, new[] { 1, 0 }, "10"),
            Line("006", "C) Semi-Final Formulae Pa - Di", 0, new[] { 1, 2, 3 }, "010"),
            Line("007", "D) Final Cadences Di - Pa", 3, new[] { 2, 1, 0 }, "100"),
            Line("008", "E) Formulae with Fthoras", 0, new[] { 4, 0 }, "10"),
        };
        return ByzantineFormulaLibrary.Read(new StringReader(string.Join("\n", lines))).Forms.Single();
    }

    private static void AssertJoinsExactly(ByzantineChant chant)
    {
        int degree = chant.Phrases[0].StartDegree;
        foreach (var phrase in chant.Phrases)
        {
            Assert.Equal(degree, phrase.StartDegree);
            foreach (var f in phrase.Formulas)
            {
                Assert.Equal(degree, f.PrecedingDegree);
                degree = f.ExitDegree;
            }
        }
    }

    [Fact]
    public void AChantIsAChainOfFormulasThatJoinExactly_AndClosesThroughSemiFinalAndFinal()
    {
        var form = MadeUpForm();
        for (int seed = 1; seed <= 30; seed++)
        {
            var chant = ByzantineChantAssembler.Assemble(form, ByzantineChantPlan.Default(form, 5), seed);
            Assert.True(chant.IsBuilt, chant.Failure);
            Assert.Equal(5, chant.Phrases.Length);
            AssertJoinsExactly(chant);
            // The formula with a scale-changing sign is never taken.
            Assert.DoesNotContain(chant.Phrases.SelectMany(p => p.Formulas), f => f.Function == ByzantineFormulaFunction.Phthora);
            // The last two formulas are the semi-final and the final, and the chant ends on the final.
            var last = chant.Phrases[^1].Formulas;
            Assert.Equal(ByzantineFormulaFunction.Final, last[^1].Function);
            Assert.Equal(ByzantineFormulaFunction.SemiFinal, last[^2].Function);
            Assert.Equal(0, chant.Phrases[^1].ExitDegree);
            // Before the last phrase no semi-final or final formula stands.
            Assert.All(chant.Phrases.Take(4).SelectMany(p => p.Formulas), f => Assert.Equal(ByzantineFormulaFunction.Medial, f.Function));
            Assert.All(chant.Phrases, p => Assert.InRange(p.Formulas.Length, 1, 3));
        }
    }

    [Fact]
    public void TheSameSeedGivesTheSameChant_AndSeedsDiffer()
    {
        var form = MadeUpForm();
        var plan = ByzantineChantPlan.Default(form, 6);
        string Ids(int seed) => string.Join(" ", ByzantineChantAssembler.Assemble(form, plan, seed).Phrases
            .Select(p => string.Join("+", p.Formulas.Select(f => f.VariantId[4..7]))));
        Assert.Equal(Ids(7), Ids(7));
        Assert.True(Enumerable.Range(1, 20).Select(Ids).Distinct().Count() > 5);
    }

    [Fact]
    public void APhraseEndsOnThePitchItsPlanNames()
    {
        var form = MadeUpForm();
        var plan = new ByzantineChantPlan
        {
            Phrases = ImmutableArray.Create(
                new ByzantinePhrasePlan { TargetDegree = 2 },
                new ByzantinePhrasePlan { TargetDegree = 2 },
                new ByzantinePhrasePlan { TargetDegree = 0 },
                new ByzantinePhrasePlan { Closure = ByzantineClosure.Final }),
        };
        for (int seed = 1; seed <= 20; seed++)
        {
            var chant = ByzantineChantAssembler.Assemble(form, plan, seed);
            Assert.True(chant.IsBuilt, chant.Failure);
            Assert.Equal(new[] { 2, 2, 0, 0 }, chant.Phrases.Select(p => p.ExitDegree).ToArray());
            AssertJoinsExactly(chant);
        }
    }

    [Fact]
    public void APhraseWithAnAccentPatternTakesFormulasThatFitIt()
    {
        var form = MadeUpForm();
        // 0 1 | 1 0 : formula 003 (0 to 2, "01") then 004 (2 to 2, "10").
        var plan = new ByzantineChantPlan
        {
            Phrases = ImmutableArray.Create(new ByzantinePhrasePlan { AccentPattern = "0110", TargetDegree = 2 }),
        };
        var chant = ByzantineChantAssembler.Assemble(form, plan, 1);
        Assert.True(chant.IsBuilt, chant.Failure);
        Assert.Equal(new[] { "t/F:003#segment1", "t/F:004#segment1" }, chant.Phrases[0].Formulas.Select(f => f.VariantId).ToArray());
        Assert.Equal("0110", chant.Phrases[0].AccentPattern);
        var notes = chant.Notes().ToList();
        Assert.Equal(new[] { 1, 2, 3, 2 }, notes.Select(n => n.Degree).ToArray());
        Assert.Equal(new[] { false, true, true, false }, notes.Select(n => n.Accented).ToArray());
    }

    [Fact]
    public void LeadingSyllablesAreRecitedOnlyWhenTheSettingAllowsIt()
    {
        var form = MadeUpForm();
        // Five syllables ending "10" on step 0: no chain covers 0 0 0 1 0 whole, but with the
        // first syllable recited the rest is formula 002 ("010") ... which leaves "0 | 010"
        // short by one, so two formulas are needed: recite two, then 002.
        var plan = new ByzantineChantPlan
        {
            Phrases = ImmutableArray.Create(new ByzantinePhrasePlan { AccentPattern = "00010", TargetDegree = 0 }),
        };
        var refused = ByzantineChantAssembler.Assemble(form, plan, 1, new ByzantineAssemblerSettings { ReciteLeadingSyllables = false });
        Assert.False(refused.IsBuilt);
        Assert.Contains("Phrase 1 of 1", refused.Failure);

        var recited = ByzantineChantAssembler.Assemble(form, plan, 1);
        Assert.True(recited.IsBuilt, recited.Failure);
        Assert.Equal(2, recited.Phrases[0].RecitedSyllables);
        Assert.Equal(new[] { 0, 0, -1, 0, 0 }, recited.Notes().Select(n => n.Degree).ToArray());
        Assert.Equal(new[] { -1, -1, 0, 0, 0 }, recited.Notes().Select(n => n.FormulaIndex).ToArray());
    }

    [Fact]
    public void AnAccentedSyllableMayTakeAnUnaccentedPlaceOnlyWhenAccentsAreNotStrict()
    {
        var form = MadeUpForm();
        var plan = new ByzantineChantPlan
        {
            Phrases = ImmutableArray.Create(new ByzantinePhrasePlan { AccentPattern = "11", TargetDegree = 0 }),
        };
        var strict = new ByzantineAssemblerSettings { ReciteLeadingSyllables = false };
        Assert.False(ByzantineChantAssembler.Assemble(form, plan, 1, strict).IsBuilt);
        var loose = ByzantineChantAssembler.Assemble(form, plan, 1, strict with { StrictAccents = false });
        Assert.True(loose.IsBuilt, loose.Failure);
        Assert.Equal("t/F:001#segment1", loose.Phrases[0].Formulas.Single().VariantId);
    }

    [Fact]
    public void AChantIsWrittenOnTheWhiteKeys_ABeatAQuarterNote_ARestBetweenPhrases()
    {
        var form = MadeUpForm(); // the final is Pa: step 0 is written on D (key 62)
        var plan = new ByzantineChantPlan
        {
            Phrases = ImmutableArray.Create(
                new ByzantinePhrasePlan { AccentPattern = "10", TargetDegree = 0 },   // formula 001: steps 1 0
                new ByzantinePhrasePlan { AccentPattern = "01", TargetDegree = 2 }),  // formula 003: steps 1 2
        };
        var chant = ByzantineChantAssembler.Assemble(form, plan, 1);
        Assert.True(chant.IsBuilt, chant.Failure);
        var notes = ByzantineChantSurface.ToNotes(chant);
        ulong quarter = Zylafaun.Models.ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        Assert.Equal(new[] { 64, 62, 64, 65 }, notes.Select(n => n.Key).ToArray());
        Assert.Equal(new[] { 0UL, quarter, 3 * quarter, 4 * quarter }, notes.Select(n => n.StartChronons).ToArray());
        Assert.All(notes, n => Assert.Equal(quarter, n.LengthChronons));
        // With no rest asked the phrases follow one another directly.
        Assert.Equal(2 * quarter, ByzantineChantSurface.ToNotes(chant, restBeatsBetweenPhrases: 0)[2].StartChronons);
        Assert.Same(ByzantineScale.Diatonic, ByzantineChantSurface.ScaleOf(form));
        Assert.False(ByzantineChantSurface.ScaleIsAssumed(form));
    }

    // ── The St Anthony library ────────────────────────────────────────────────

    /// <summary>The package's reference search took sections A to I as medial formulas (A to
    /// D only where they end on Pa, E to I only where they end on Ga), M and N as semi-final
    /// formulas where they end on Di, and O as final formulas where they follow Di.</summary>
    private static ByzantineFormulaRole PackageRoleOf(ByzantineFormula f)
    {
        string letter = f.Section.Split(')')[0].Trim();
        if (letter.Length != 1) return ByzantineFormulaRole.NotUsed;
        char c = letter[0];
        if (c is >= 'A' and <= 'D') return f.ExitDegree == 0 ? ByzantineFormulaRole.Medial : ByzantineFormulaRole.NotUsed;
        if (c is >= 'E' and <= 'I') return f.ExitDegree == 2 ? ByzantineFormulaRole.Medial : ByzantineFormulaRole.NotUsed;
        if (c is 'M' or 'N') return f.ExitDegree == 3 ? ByzantineFormulaRole.SemiFinal : ByzantineFormulaRole.NotUsed;
        if (c == 'O') return f.PrecedingDegree == 3 ? ByzantineFormulaRole.Final : ByzantineFormulaRole.NotUsed;
        return ByzantineFormulaRole.NotUsed;
    }

    [Fact]
    public void ThePackagesFirstModeTrialsAreReproducedNoteForNote()
    {
        var library = Library.Value;
        string trialsPath = Path.Combine(ByzantineFormulaLibraryFolder.Resolve(), "PhraseGrammarTrials.json");
        if (library == null || !File.Exists(trialsPath)) return; // the library folder is not on this machine

        var form = library.Form("main/Formula1|Pa")!;
        var settings = new ByzantineAssemblerSettings
        {
            FirstPathFound = true, ReciteLeadingSyllables = false, StrictAccents = true,
            MaxFormulasPerPhrase = 3, RoleOf = PackageRoleOf,
        };
        using var doc = JsonDocument.Parse(File.ReadAllText(trialsPath));

        // The workshop's eight phrases: each is tried on its own, following the cadence
        // pitch planned for the phrase before it.
        int[] goals = { 0, 2, 2, 0, 2, 0, 0, 0 };
        var trials = doc.RootElement.GetProperty("workshopPhraseTrials").EnumerateArray().ToList();
        Assert.Equal(8, trials.Count);
        int built = 0;
        for (int i = 0; i < 8; i++)
        {
            var trial = trials[i];
            bool isFinal = i == 7;
            var plan = new ByzantineChantPlan
            {
                StartDegree = i == 0 ? 0 : goals[i - 1],
                Phrases = ImmutableArray.Create(new ByzantinePhrasePlan
                {
                    AccentPattern = trial.GetProperty("requestedAccentPattern").GetString(),
                    Closure = isFinal ? ByzantineClosure.Final : ByzantineClosure.Medial,
                    TargetDegree = isFinal ? null : goals[i],
                }),
            };
            Assert.Equal(plan.StartDegree, trial.GetProperty("precedingDegree").GetInt32());
            var chant = ByzantineChantAssembler.Assemble(form, plan, 0, settings);
            if (trial.GetProperty("status").GetString() == "no_exact_recorded_path")
            {
                Assert.False(chant.IsBuilt, $"phrase {i + 1}: the package found no path");
                continue;
            }
            Assert.True(chant.IsBuilt, $"phrase {i + 1}: {chant.Failure}");
            AssertSameAsTrial(trial, chant, $"phrase {i + 1}");
            built++;
        }
        Assert.Equal(7, built);

        // The package's separate closing test: the pattern 100100, a semi-final then a final.
        var closing = doc.RootElement.GetProperty("independentFinalCadenceTest");
        var closingPlan = new ByzantineChantPlan
        {
            StartDegree = 0,
            Phrases = ImmutableArray.Create(new ByzantinePhrasePlan
            {
                AccentPattern = closing.GetProperty("requestedAccentPattern").GetString(),
                Closure = ByzantineClosure.Final,
            }),
        };
        var closed = ByzantineChantAssembler.Assemble(form, closingPlan, 0, settings);
        Assert.True(closed.IsBuilt, closed.Failure);
        AssertSameAsTrial(closing, closed, "closing test");
        Assert.Equal(new[] { 3, 2, 1, 0, 1, 2, 3, 2, 2, 1, 0, 1, 0, 0 }, closed.Notes().Select(n => n.Degree).ToArray());

        static void AssertSameAsTrial(JsonElement trial, ByzantineChant chant, string what)
        {
            var wantIds = trial.GetProperty("constituents").EnumerateArray().Select(c => c.GetProperty("variantId").GetString()).ToArray();
            var gotIds = chant.Phrases.Single().Formulas.Select(f => f.VariantId).ToArray();
            Assert.True(wantIds.SequenceEqual(gotIds), $"{what}: package {string.Join(" ", wantIds)}; built {string.Join(" ", gotIds)}");
            var wantNotes = trial.GetProperty("finalRelative").EnumerateArray().Select(x => x.GetInt32()).ToArray();
            Assert.Equal(wantNotes, chant.Notes().Select(n => n.Degree).ToArray());
            var wantBeats = trial.GetProperty("notatedDurationRational").EnumerateArray().Select(x => (x[0].GetInt32(), x[1].GetInt32())).ToArray();
            Assert.Equal(wantBeats, chant.Notes().Select(n => (n.Beats.Numerator, n.Beats.Denominator)).ToArray());
        }
    }

    [Fact]
    public void ADocumentHeldFromSeveralFinalsSoundsTheSamePitchesInEach()
    {
        var library = Library.Value;
        if (library == null) return;

        int compared = 0;
        foreach (var group in library.Forms.GroupBy(f => f.Document).Where(g => g.Count() > 1))
        {
            var first = group.First();
            var firstNotes = first.Formulas.ToDictionary(f => f.VariantId, f => f.Degrees.Select(d => d + first.FinalStepFromNi).ToArray());
            foreach (var other in group.Skip(1))
                foreach (var f in other.Formulas)
                {
                    Assert.True(firstNotes.TryGetValue(f.VariantId, out var notes), $"{f.VariantId} is not in {first.ProfileId}");
                    Assert.Equal(notes, f.Degrees.Select(d => d + other.FinalStepFromNi).ToArray());
                    compared++;
                }
        }
        Assert.True(compared > 1000);
    }

    /// <summary>A measurement with one check: every form of the library builds chants of
    /// eight phrases, for forty seeds, with every join exact. The table of what was built is
    /// written to the file ZYLAFAUN_BYZANTINE_ASSEMBLY_REPORT names.</summary>
    [Fact]
    public void EveryFormBuildsChants_Measured()
    {
        var library = Library.Value;
        if (library == null) return;

        const int seeds = 40;
        var sb = new StringBuilder();
        var neverBuilt = new List<string>();
        foreach (var form in library.Forms)
        {
            var plan = ByzantineChantPlan.Default(form, 8);
            int built = 0, formulas = 0, notes = 0;
            double beats = 0;
            var distinct = new HashSet<string>();
            var endings = new SortedDictionary<int, int>();
            string? failure = null;
            for (int seed = 1; seed <= seeds; seed++)
            {
                var chant = ByzantineChantAssembler.Assemble(form, plan, seed);
                if (!chant.IsBuilt) { failure ??= chant.Failure; continue; }
                built++;
                AssertJoinsExactly(chant);
                foreach (var f in chant.Phrases.SelectMany(p => p.Formulas)) { formulas++; distinct.Add(f.VariantId); }
                var all = chant.Notes().ToList();
                notes += all.Count;
                beats += all.Sum(n => n.Beats.Value);
                int end = chant.Phrases[^1].ExitDegree;
                endings[end] = endings.GetValueOrDefault(end) + 1;
            }
            if (built == 0) neverBuilt.Add($"{form.ProfileId}: {failure}");
            sb.AppendLine($"{form.DisplayName,-62} built {built,2}/{seeds}"
                + (built == 0 ? $"  {failure}" :
                    $"  formulas/chant {(double)formulas / built,4:0.0}  notes {(double)notes / built,5:0.0}  beats {beats / built,5:0.0}"
                    + $"  distinct formulas used {distinct.Count,3} of {form.Formulas.Length,3}"
                    + $"  starts on {ByzantineChantAssembler.StartDegreeOf(form)}  ends on {string.Join(" ", endings.Select(e => $"{e.Key}:{e.Value}"))}"));
        }
        string? reportPath = Environment.GetEnvironmentVariable("ZYLAFAUN_BYZANTINE_ASSEMBLY_REPORT");
        if (!string.IsNullOrWhiteSpace(reportPath)) File.WriteAllText(reportPath, sb.ToString());
        Assert.True(neverBuilt.Count == 0, "Forms that built no chant:\n" + string.Join("\n", neverBuilt));
    }
}
