using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Navigation;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.CorpusMeasurement;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>D517: an antiphon's phrase plan is drawn from the corpus.</summary>
public class AntiphonPlanTests
{
    /// <summary>D517 third amendment: with the switch on (the start) an antiphon has one phrase or
    /// more of up to forty words, the last phrase's type standing for a one-phrase antiphon, and
    /// every phrase before the last ends with a cadence word; off, two phrases or more of up to
    /// sixteen words, as before. D517 fourth amendment: with its switch on (the start) the
    /// phrases and their numbers of words are one real antiphon's, so as many as the antiphons
    /// have (<see cref="AntiphonPlan.LayoutMaxPhrases"/>, <see cref="AntiphonPlan.LayoutMaxPhraseWords"/>).</summary>
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public void Every_plan_opens_closes_and_fills_its_phrases_by_the_rules(bool phrasesEndAtCadences, bool layoutFromARealAntiphon)
    {
        int maxPhrases = layoutFromARealAntiphon ? AntiphonPlan.LayoutMaxPhrases : 8;
        int maxWords = layoutFromARealAntiphon ? AntiphonPlan.LayoutMaxPhraseWords : phrasesEndAtCadences ? AntiphonPlan.CadenceMaxPhraseWords : 16;
        for (int seed = 0; seed < 2000; seed++)
        {
            var plan = AntiphonPlan.Draw(new Random(seed), null, phrasesEndAtCadences, layoutFromARealAntiphon);
            Assert.InRange(plan.Count, phrasesEndAtCadences ? 1 : 2, maxPhrases);
            if (plan.Count > 1) Assert.Equal(AntiphonPlan.FirstType, plan[0].Type);
            Assert.Equal(AntiphonPlan.LastType, plan[^1].Type);
            Assert.Equal(MelodicSegmentKind.Initium, plan[0].Words[0]);
            Assert.Equal(MelodicSegmentKind.Termination, plan[^1].Words[^1]);
            for (int q = 0; q < plan.Count; q++)
            {
                var words = plan[q].Words;
                Assert.InRange(words.Length, 1, maxWords);
                if (q > 0 && q < plan.Count - 1) Assert.Equal(AntiphonPlan.InnerType, plan[q].Type);
                if (phrasesEndAtCadences && q < plan.Count - 1)
                    Assert.True(words[^1] is MelodicSegmentKind.Mediatio or MelodicSegmentKind.Termination, $"seed {seed}: phrase {q} ends on {words[^1]}");
                if (phrasesEndAtCadences)
                    for (int i = 0; i < words.Length - 1; i++)
                        Assert.False(words[i] is MelodicSegmentKind.Mediatio or MelodicSegmentKind.Termination, $"seed {seed}: a cadence word inside phrase {q}");
                for (int i = 0; i < words.Length; i++)
                {
                    bool opening = q == 0 && i == 0;
                    bool closing = q == plan.Count - 1 && i == words.Length - 1;
                    if (opening || closing) continue;
                    // D532: every other word one of the four drawn kinds — never the opening word.
                    Assert.True(words[i] is MelodicSegmentKind.Body or MelodicSegmentKind.Tenor
                        or MelodicSegmentKind.Mediatio or MelodicSegmentKind.Termination, $"seed {seed}: {words[i]}");
                }
            }
        }
    }

    /// <summary>D517 third amendment: the plans of phrases ending at cadences follow the corpus's
    /// antiphons (15,079): 12.58 words an antiphon (the staff-line plan gives 13.7), 1.68 closing
    /// and 0.60 medial cadence words, 0.27 recitation words, 34% of one phrase; a medial cadence
    /// word seldom right before a closing word. Both ways of drawing the phrases and their
    /// numbers of words (D517 fourth amendment's switch on and off).</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Plans_of_phrases_ending_at_cadences_follow_the_measured_rates(bool layoutFromARealAntiphon)
    {
        int n = 20000;
        long words = 0, closing = 0, medial = 0, recitation = 0, onePhrase = 0, closingWithBefore = 0, medialRightBeforeClosing = 0;
        for (int seed = 0; seed < n; seed++)
        {
            var plan = AntiphonPlan.Draw(new Random(seed), null, phrasesEndAtCadences: true, layoutFromARealAntiphon);
            var all = plan.SelectMany(p => p.Words).ToList();
            words += all.Count;
            closing += all.Count(k => k == MelodicSegmentKind.Termination);
            medial += all.Count(k => k == MelodicSegmentKind.Mediatio);
            recitation += all.Count(k => k == MelodicSegmentKind.Tenor);
            if (plan.Count == 1) onePhrase++;
            for (int i = 1; i < all.Count; i++)
                if (all[i] == MelodicSegmentKind.Termination)
                {
                    closingWithBefore++;
                    if (all[i - 1] == MelodicSegmentKind.Mediatio) medialRightBeforeClosing++;
                }
        }
        Assert.InRange((double)words / n, 12.0, 13.2);
        Assert.InRange((double)closing / n, 1.5, 1.9);
        Assert.InRange((double)medial / n, 0.5, 0.7);
        Assert.InRange((double)recitation / n, 0.2, 0.35);
        Assert.InRange((double)onePhrase / n, 0.30, 0.40);
        Assert.InRange((double)medialRightBeforeClosing / closingWithBefore, 0.0, 0.05);
    }

    /// <summary>D532: the plans' word kinds follow the corpus's — closing and medial cadence
    /// words per antiphon, phrases before the last mostly ending on an ordinary word, and a
    /// medial cadence word seldom right before a closing word. (The staff-line plan, D517's
    /// third amendment's switch off.)</summary>
    [Fact]
    public void Plans_follow_the_measured_rates()
    {
        int n = 20000;
        long words = 0, closing = 0, medial = 0, recitation = 0, innerEnds = 0, innerEndsOrdinary = 0,
            closingWithBefore = 0, medialRightBeforeClosing = 0;
        for (int seed = 0; seed < n; seed++)
        {
            var plan = AntiphonPlan.Draw(new Random(seed), null, phrasesEndAtCadences: false);
            var all = plan.SelectMany(p => p.Words).ToList();
            words += all.Count;
            closing += all.Count(k => k == MelodicSegmentKind.Termination);
            medial += all.Count(k => k == MelodicSegmentKind.Mediatio);
            recitation += all.Count(k => k == MelodicSegmentKind.Tenor);
            for (int q = 1; q < plan.Count - 1; q++)
            {
                innerEnds++;
                if (plan[q].Words[^1] == MelodicSegmentKind.Body) innerEndsOrdinary++;
            }
            for (int i = 1; i < all.Count; i++)
                if (all[i] == MelodicSegmentKind.Termination)
                {
                    closingWithBefore++;
                    if (all[i - 1] == MelodicSegmentKind.Mediatio) medialRightBeforeClosing++;
                }
        }
        // the corpus (the five kinds the plan draws): 13.3 words; inner phrases end on an
        // ordinary word 81.2% (86.9% before D517's second amendment, 2026-12-01: an antiphon's
        // last phrase had been counted as an inner one wherever the psalm-tone ending stood
        // after it); a medial cadence word right before a closing word 1.5%
        Assert.InRange((double)words / n, 12.0, 14.5);
        Assert.InRange((double)closing / n, 1.5, 2.1);
        Assert.InRange((double)medial / n, 0.5, 0.85);
        Assert.InRange((double)recitation / n, 0.2, 0.4);
        Assert.InRange((double)innerEndsOrdinary / innerEnds, 0.76, 0.87);
        Assert.InRange((double)medialRightBeforeClosing / closingWithBefore, 0.0, 0.05);
    }

    /// <summary>D532 first amendment: the tables by mode, summed over the eight modes, are the
    /// pooled tables exactly.</summary>
    [Fact]
    public void The_tables_by_mode_add_up_to_the_pooled_tables()
    {
        static long[] Sum(long[][] t) => Enumerable.Range(0, t[0].Length).Select(i => t.Sum(l => l[i])).ToArray();
        Assert.Equal(AntiphonPlan.PhraseCounts, Sum(AntiphonPlan.PhraseCountsByMode));
        Assert.Equal(AntiphonPlan.FirstPhraseWords, Sum(AntiphonPlan.FirstPhraseWordsByMode));
        Assert.Equal(AntiphonPlan.InnerPhraseWords, Sum(AntiphonPlan.InnerPhraseWordsByMode));
        Assert.Equal(AntiphonPlan.LastPhraseWords, Sum(AntiphonPlan.LastPhraseWordsByMode));
        foreach (var (key, pooled) in AntiphonPlan.WordKindCounts)
        {
            var summed = new long[pooled.Length];
            foreach (var (_, k, counts) in AntiphonPlan.WordKindCountsByMode.Where(e => e.Key == key))
                for (int i = 0; i < summed.Length; i++) summed[i] += counts[i];
            Assert.True(pooled.SequenceEqual(summed), $"{key}: pooled [{string.Join(", ", pooled)}], by mode [{string.Join(", ", summed)}]");
        }
        Assert.All(AntiphonPlan.WordKindCountsByMode, e => Assert.Contains(AntiphonPlan.WordKindCounts, p => p.Key == e.Key));

        // D517 third amendment: the same of the tables of phrases ending at cadences.
        Assert.Equal(AntiphonPlan.CadencePhraseCounts, Sum(AntiphonPlan.CadencePhraseCountsByMode));
        Assert.Equal(AntiphonPlan.CadenceOnlyPhraseWords, Sum(AntiphonPlan.CadenceOnlyPhraseWordsByMode));
        Assert.Equal(AntiphonPlan.CadenceFirstPhraseWords, Sum(AntiphonPlan.CadenceFirstPhraseWordsByMode));
        Assert.Equal(AntiphonPlan.CadenceInnerPhraseWords, Sum(AntiphonPlan.CadenceInnerPhraseWordsByMode));
        Assert.Equal(AntiphonPlan.CadenceLastPhraseWords, Sum(AntiphonPlan.CadenceLastPhraseWordsByMode));
        foreach (var (key, pooled) in AntiphonPlan.CadenceWordKindCounts)
        {
            var summed = new long[pooled.Length];
            foreach (var (_, k, counts) in AntiphonPlan.CadenceWordKindCountsByMode.Where(e => e.Key == key))
                for (int i = 0; i < summed.Length; i++) summed[i] += counts[i];
            Assert.True(pooled.SequenceEqual(summed), $"{key}: pooled [{string.Join(", ", pooled)}], by mode [{string.Join(", ", summed)}]");
        }
        Assert.All(AntiphonPlan.CadenceWordKindCountsByMode, e => Assert.Contains(AntiphonPlan.CadenceWordKindCounts, p => p.Key == e.Key));
        // an antiphon of one phrase of one word would have no closing word: the antiphons have none
        Assert.Equal(0, AntiphonPlan.CadenceOnlyPhraseWords[0]);
    }

    private static (double ClosingAfterOpening, double OneClosingWord, double NoRecitation) PlanRates(int? mode, int n = 20000)
    {
        long closingAfterOpening = 0, oneClosing = 0, noRecitation = 0;
        for (int seed = 0; seed < n; seed++)
        {
            var all = AntiphonPlan.Draw(new Random(seed), mode).SelectMany(p => p.Words).ToList();
            if (all.Count > 1 && all[1] == MelodicSegmentKind.Termination) closingAfterOpening++;
            if (all.Count(k => k == MelodicSegmentKind.Termination) == 1) oneClosing++;
            if (!all.Contains(MelodicSegmentKind.Tenor)) noRecitation++;
        }
        return ((double)closingAfterOpening / n, (double)oneClosing / n, (double)noRecitation / n);
    }

    /// <summary>D532 first amendment: a unit of a mode draws its mode's plan. Mode 3's corpus
    /// almost never puts the closing word straight after the opening word and mostly holds one
    /// closing word; mode 6's mostly no recitation word — the pooled plan did not.</summary>
    [Fact]
    public void A_mode_draws_the_plan_of_its_own_antiphons()
    {
        var pooled = PlanRates(null);
        var mode3 = PlanRates(3);
        var mode6 = PlanRates(6);
        Assert.True(mode3.ClosingAfterOpening < 0.03 && pooled.ClosingAfterOpening > 0.08,
            $"closing straight after opening: mode 3 {mode3.ClosingAfterOpening:P1}, pooled {pooled.ClosingAfterOpening:P1}");
        Assert.True(mode3.OneClosingWord > 0.7 && mode3.OneClosingWord > pooled.OneClosingWord + 0.15,
            $"one closing word: mode 3 {mode3.OneClosingWord:P1}, pooled {pooled.OneClosingWord:P1}");
        Assert.True(mode6.NoRecitation > 0.85 && mode6.NoRecitation > pooled.NoRecitation + 0.05,
            $"no recitation word: mode 6 {mode6.NoRecitation:P1}, pooled {pooled.NoRecitation:P1}");
        // Every mode's plan keeps the rules.
        for (int m = 1; m <= 8; m++)
            for (int seed = 0; seed < 300; seed++)
            {
                foreach (var (cadences, layout) in new[] { (true, true), (true, false), (false, false) })
                {
                    var plan = AntiphonPlan.Draw(new Random(seed), m, cadences, layout);
                    Assert.InRange(plan.Count, cadences ? 1 : 2, layout ? AntiphonPlan.LayoutMaxPhrases : 8);
                    Assert.Equal(MelodicSegmentKind.Initium, plan[0].Words[0]);
                    Assert.Equal(MelodicSegmentKind.Termination, plan[^1].Words[^1]);
                    Assert.All(plan, p => Assert.InRange(p.Words.Length, 1,
                        layout ? AntiphonPlan.LayoutMaxPhraseWords : cadences ? AntiphonPlan.CadenceMaxPhraseWords : 16));
                }
            }
    }

    [Fact]
    public void A_mode_outside_the_tables_draws_the_pooled_plan()
    {
        for (int seed = 0; seed < 200; seed++)
        {
            var pooled = AntiphonPlan.Draw(new Random(seed));
            var none = AntiphonPlan.Draw(new Random(seed), 9);
            Assert.Equal(pooled.SelectMany(p => p.Words), none.SelectMany(p => p.Words));
        }
    }

    [Fact]
    public void An_antiphon_unit_takes_its_drawn_plan_and_other_kinds_their_genre_table()
    {
        var vm = new StructuralTimelineViewModel();
        var unit = new ChantUnitNode(MorphologyPresetRegistry.Get(MorphologyPresetKind.CompactModal)) { Mode = 1 };
        Assert.Equal(ChantLevelKind.Antiphon, unit.ChantLevelKind);
        vm.FinishTree(unit, new Random(5), maxDepth: 2);
        var phrases = unit.Children.OfType<PhraseNode>().ToList();
        Assert.InRange(phrases.Count, 1, AntiphonPlan.LayoutMaxPhrases);
        foreach (var p in phrases)
        {
            Assert.NotNull(p.PlannedWords);
            Assert.Equal(p.PlannedWords!.Value.ToArray(), p.Children.OfType<WordNode>().Select(w => w.MelodicSegment).ToArray());
        }
        Assert.DoesNotContain(phrases.SelectMany(p => p.Children.OfType<WordNode>()), w => w.MelodicSegment == MelodicSegmentKind.Preparatio);
    }

    /// <summary>D517 third amendment: the tables of the phrases the antiphons' cadence words end
    /// are the corpus's, measured again from the Cantus Database folder (skipped when it is
    /// absent); printed as the source writes them.</summary>
    [Fact]
    public void The_shipped_cadence_counts_match_the_corpus()
    {
        var corpus = CantusDatabaseCorpusFolder.TryLoad();
        if (corpus is null) return;
        var opt = WordMorphologyMeasurementOptions.Default;
        var segOptions = CorpusMeasurementOptions.Default;
        var cadenceTable = CadenceDetectionTable.CreateDefault();
        int maxPhrases = AntiphonPlan.CadenceMaxPhrases, maxWords = AntiphonPlan.CadenceMaxPhraseWords;
        string[] places = ["only", "first", "inner", "last"];
        // [slot 0 = every mode, 1-8]
        var phraseCounts = Enumerable.Range(0, 9).Select(_ => new long[maxPhrases]).ToArray();
        var words = places.ToDictionary(p => p, _ => Enumerable.Range(0, 9).Select(_ => new long[maxWords]).ToArray());
        var kinds = Enumerable.Range(0, 9).Select(_ => new Dictionary<string, long[]>()).ToArray();

        foreach (var r in corpus.Records)
        {
            if (r.Genre != "A" || !r.HasMelody || !r.IsFullMelody() || r.HasMissingMusicMarker()
                || r.Mode is < 1 or > 8 || r.Transposed) continue;
            if (ConjunctiveClosureMeasurementService.WithoutEuouae(r) is not { } melody) continue;
            var degrees = melody.DegreesFromFinal;
            if (degrees.Length < 3 || degrees[^1] != 0) continue;
            if (CantusMelodyParser.PitchCharSpans(melody.Volpiano).Length != degrees.Length) continue;
            var c = CorpusMorphemeKindClassifier.Classify(melody, opt, segOptions, cadenceTable);
            if (!c.PositionallyClassified) continue;
            var ws = c.Units
                .Where(u => u.ChainPosition is null && u.Kind is MelodicSegmentKind.Initium or MelodicSegmentKind.Tenor
                    or MelodicSegmentKind.Body or MelodicSegmentKind.Mediatio or MelodicSegmentKind.Termination)
                .OrderBy(u => u.NoteIndices[0]).ToList();
            int n = ws.Count;
            if (n < 1) continue;
            // a phrase ends with each cadence word inside the antiphon (closing or medial)
            var phraseOf = new int[n];
            int q = 0;
            for (int w = 0; w < n; w++)
            {
                phraseOf[w] = q;
                if (w < n - 1 && ws[w].Kind is MelodicSegmentKind.Termination or MelodicSegmentKind.Mediatio) q++;
            }
            int phrases = q + 1;
            foreach (int slot in new[] { 0, r.Mode })
            {
                if (phrases <= maxPhrases) phraseCounts[slot][phrases - 1]++;
                string before = "none";
                for (int p = 0; p < phrases; p++)
                {
                    var inPhrase = Enumerable.Range(0, n).Where(w => phraseOf[w] == p).Select(w => ws[w]).ToList();
                    for (int wi = 0; wi < inPhrase.Count; wi++)
                    {
                        var (place, position) = AntiphonPlan.PlaceOf(p, phrases, wi, inPhrase.Count);
                        int col = Array.IndexOf(AntiphonPlan.WordKinds, inPhrase[wi].Kind);
                        foreach (string key in new[] { $"{place}|{position}|any", $"{place}|{position}|{before}" })
                        {
                            if (!kinds[slot].TryGetValue(key, out var line)) kinds[slot][key] = line = new long[AntiphonPlan.WordKinds.Length];
                            line[col]++;
                        }
                        before = inPhrase[wi].Kind.ToString();
                    }
                    if (inPhrase.Count < 1 || inPhrase.Count > maxWords) continue;
                    words[AntiphonPlan.PlaceOf(p, phrases, 0, inPhrase.Count).Place][slot][inPhrase.Count - 1]++;
                }
            }
        }

        static string Pooled(long[] l) => $"        {string.Join(", ", l)},";
        static string ByMode(long[][] t) => string.Join("\n", Enumerable.Range(1, 8).Select(m => $"        [{string.Join(", ", t[m])}], // mode {m}"));
        var sb = new System.Text.StringBuilder("MEASURED:\n");
        sb.Append("phrases:\n").Append(Pooled(phraseCounts[0])).Append("\nphrases by mode:\n").Append(ByMode(phraseCounts)).Append('\n');
        foreach (string p in places)
            sb.Append($"{p}:\n").Append(Pooled(words[p][0])).Append($"\n{p} by mode:\n").Append(ByMode(words[p])).Append('\n');
        sb.Append("kinds pooled:\n").Append(string.Join("\n", kinds[0].OrderBy(kv => kv.Key, StringComparer.Ordinal)
            .Select(kv => $"        (\"{kv.Key}\", [{string.Join(", ", kv.Value)}]),"))).Append('\n');
        sb.Append("kinds by mode:\n").Append(string.Join("\n", Enumerable.Range(1, 8).SelectMany(m => kinds[m].OrderBy(kv => kv.Key, StringComparer.Ordinal)
            .Select(kv => $"        ({m}, \"{kv.Key}\", [{string.Join(", ", kv.Value)}]),")))).Append('\n');
        string all = sb.ToString();

        Assert.True(AntiphonPlan.CadencePhraseCounts.SequenceEqual(phraseCounts[0]), all);
        Assert.True(AntiphonPlan.CadenceOnlyPhraseWords.SequenceEqual(words["only"][0]), all);
        Assert.True(AntiphonPlan.CadenceFirstPhraseWords.SequenceEqual(words["first"][0]), all);
        Assert.True(AntiphonPlan.CadenceInnerPhraseWords.SequenceEqual(words["inner"][0]), all);
        Assert.True(AntiphonPlan.CadenceLastPhraseWords.SequenceEqual(words["last"][0]), all);
        Assert.True(AntiphonPlan.CadencePhraseCountsByMode.Length == 8, all);
        for (int m = 1; m <= 8; m++)
        {
            Assert.True(AntiphonPlan.CadencePhraseCountsByMode[m - 1].SequenceEqual(phraseCounts[m]), all);
            Assert.True(AntiphonPlan.CadenceOnlyPhraseWordsByMode[m - 1].SequenceEqual(words["only"][m]), all);
            Assert.True(AntiphonPlan.CadenceFirstPhraseWordsByMode[m - 1].SequenceEqual(words["first"][m]), all);
            Assert.True(AntiphonPlan.CadenceInnerPhraseWordsByMode[m - 1].SequenceEqual(words["inner"][m]), all);
            Assert.True(AntiphonPlan.CadenceLastPhraseWordsByMode[m - 1].SequenceEqual(words["last"][m]), all);
        }
        Assert.True(AntiphonPlan.CadenceWordKindCounts.Length == kinds[0].Count, all);
        foreach (var (key, counts) in AntiphonPlan.CadenceWordKindCounts)
            Assert.True(kinds[0].TryGetValue(key, out var line) && line.SequenceEqual(counts), $"{key}\n" + all);
        Assert.True(AntiphonPlan.CadenceWordKindCountsByMode.Length == Enumerable.Range(1, 8).Sum(m => kinds[m].Count), all);
        foreach (var (m, key, counts) in AntiphonPlan.CadenceWordKindCountsByMode)
            Assert.True(kinds[m].TryGetValue(key, out var line) && line.SequenceEqual(counts), $"mode {m} {key}\n" + all);
    }

    /// <summary>The table's entries of one mode as the source writes them, in order: the layout,
    /// then "*" and the number of antiphons when more than one.</summary>
    private static List<string> LayoutEntries(IEnumerable<(string Layout, long Antiphons)> layouts)
        => [.. layouts
            .Select(l => (Words: l.Layout.Split('.').Select(int.Parse).ToImmutableArray(), l.Antiphons))
            .OrderBy(l => l.Words, AntiphonPlan.LayoutOrder)
            .Select(l => l.Antiphons == 1 ? AntiphonPlan.LayoutKey(l.Words) : $"{AntiphonPlan.LayoutKey(l.Words)}*{l.Antiphons}")];

    /// <summary>D517 fourth amendment: the table of the antiphons' layouts is the corpus's,
    /// measured again from the Cantus Database folder (skipped when it is absent) as the cadence
    /// tables are; printed as the source writes it. Development run: with the environment
    /// variable ZYLAFAUN_ANTIPHON_LAYOUTS naming a text file, the measured table is written
    /// there in source form and nothing is checked.</summary>
    [Fact]
    public void The_shipped_layouts_match_the_corpus()
    {
        var corpus = CantusDatabaseCorpusFolder.TryLoad();
        if (corpus is null) return;
        var opt = WordMorphologyMeasurementOptions.Default;
        var segOptions = CorpusMeasurementOptions.Default;
        var cadenceTable = CadenceDetectionTable.CreateDefault();
        var measured = Enumerable.Range(0, 9).Select(_ => new Dictionary<string, long>()).ToArray();
        foreach (var r in corpus.Records)
        {
            if (r.Genre != "A" || !r.HasMelody || !r.IsFullMelody() || r.HasMissingMusicMarker()
                || r.Mode is < 1 or > 8 || r.Transposed) continue;
            if (ConjunctiveClosureMeasurementService.WithoutEuouae(r) is not { } melody) continue;
            var degrees = melody.DegreesFromFinal;
            if (degrees.Length < 3 || degrees[^1] != 0) continue;
            if (CantusMelodyParser.PitchCharSpans(melody.Volpiano).Length != degrees.Length) continue;
            var c = CorpusMorphemeKindClassifier.Classify(melody, opt, segOptions, cadenceTable);
            if (!c.PositionallyClassified) continue;
            var ws = c.Units
                .Where(u => u.ChainPosition is null && u.Kind is MelodicSegmentKind.Initium or MelodicSegmentKind.Tenor
                    or MelodicSegmentKind.Body or MelodicSegmentKind.Mediatio or MelodicSegmentKind.Termination)
                .OrderBy(u => u.NoteIndices[0]).ToList();
            if (ws.Count < 1) continue;
            // a phrase ends with each cadence word inside the antiphon (closing or medial)
            var counts = new List<int> { 0 };
            for (int w = 0; w < ws.Count; w++)
            {
                counts[^1]++;
                if (w < ws.Count - 1 && ws[w].Kind is MelodicSegmentKind.Termination or MelodicSegmentKind.Mediatio) counts.Add(0);
            }
            string key = AntiphonPlan.LayoutKey(counts);
            measured[r.Mode][key] = measured[r.Mode].GetValueOrDefault(key) + 1;
        }

        var sb = new System.Text.StringBuilder();
        for (int m = 1; m <= 8; m++)
        {
            sb.Append($"        [ // mode {m}: {measured[m].Values.Sum():N0} antiphons, {measured[m].Count:N0} layouts\n");
            var line = new System.Text.StringBuilder();
            foreach (string entry in LayoutEntries(measured[m].Select(kv => (kv.Key, kv.Value))))
            {
                if (line.Length > 0 && line.Length + 1 + entry.Length > 100)
                {
                    sb.Append($"            \"{line}\",\n");
                    line.Clear();
                }
                if (line.Length > 0) line.Append(' ');
                line.Append(entry);
            }
            if (line.Length > 0) sb.Append($"            \"{line}\",\n");
            sb.Append("        ],\n");
        }
        string all = sb.ToString();
        if (Environment.GetEnvironmentVariable("ZYLAFAUN_ANTIPHON_LAYOUTS") is { Length: > 0 } path)
        {
            System.IO.File.WriteAllText(path, all);
            return;
        }

        Assert.True(AntiphonPlan.LayoutsByMode.Length == 8, "MEASURED:\n" + all);
        for (int m = 1; m <= 8; m++)
        {
            var shipped = AntiphonPlan.LayoutsByMode[m - 1].SelectMany(l => l.Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToList();
            Assert.True(shipped.SequenceEqual(LayoutEntries(measured[m].Select(kv => (kv.Key, kv.Value)))), $"mode {m}\nMEASURED:\n" + all);
        }
    }

    /// <summary>D517 fourth amendment: the layouts hold the very antiphons the third amendment's
    /// tables count — by mode the antiphons of one to eight phrases, and the words of the only,
    /// the first, the inner and the last phrases up to forty — and the antiphons those tables
    /// leave out (more than eight phrases; a phrase of more than forty words).</summary>
    [Fact]
    public void The_layouts_hold_the_antiphons_the_cadence_tables_count()
    {
        int maxPhrases = AntiphonPlan.CadenceMaxPhrases, maxWords = AntiphonPlan.CadenceMaxPhraseWords;
        long antiphons = 0;
        for (int m = 1; m <= 8; m++)
        {
            var phraseCounts = new long[maxPhrases];
            var words = new[] { "only", "first", "inner", "last" }.ToDictionary(p => p, _ => new long[maxWords]);
            foreach (var layout in AntiphonPlan.LayoutsOf(m))
            {
                int phrases = layout.PhraseWords.Length;
                antiphons += layout.Antiphons;
                if (phrases <= maxPhrases) phraseCounts[phrases - 1] += layout.Antiphons;
                for (int p = 0; p < phrases; p++)
                    if (layout.PhraseWords[p] <= maxWords)
                        words[AntiphonPlan.PlaceOf(p, phrases, 0, 2).Place][layout.PhraseWords[p] - 1] += layout.Antiphons;
            }
            Assert.Equal(AntiphonPlan.CadencePhraseCountsByMode[m - 1], phraseCounts);
            Assert.Equal(AntiphonPlan.CadenceOnlyPhraseWordsByMode[m - 1], words["only"]);
            Assert.Equal(AntiphonPlan.CadenceFirstPhraseWordsByMode[m - 1], words["first"]);
            Assert.Equal(AntiphonPlan.CadenceInnerPhraseWordsByMode[m - 1], words["inner"]);
            Assert.Equal(AntiphonPlan.CadenceLastPhraseWordsByMode[m - 1], words["last"]);
        }
        // every mode's layouts together are the pooled layouts (a unit with no mode draws those)
        Assert.Equal(antiphons, AntiphonPlan.LayoutsOf(null).Sum(l => l.Antiphons));
        Assert.True(AntiphonPlan.LayoutMaxPhrases > maxPhrases);
        Assert.True(AntiphonPlan.LayoutMaxPhraseWords > maxWords);
    }

    /// <summary>D517 fourth amendment: a plan's phrases and their numbers of words are one real
    /// antiphon's of the unit's mode (every mode's for a unit with no mode). (The switch read
    /// from <see cref="AntiphonPlanOptions.Current"/>: <c>PhrasesEndAtCadencesTests</c>, serial.)</summary>
    [Fact]
    public void A_plans_phrases_and_their_numbers_of_words_are_one_real_antiphons()
    {
        foreach (int? mode in new int?[] { null, 1, 2, 3, 4, 5, 6, 7, 8 })
        {
            var layouts = AntiphonPlan.LayoutsOf(mode).Select(l => AntiphonPlan.LayoutKey(l.PhraseWords)).ToHashSet();
            for (int seed = 0; seed < 500; seed++)
            {
                var plan = AntiphonPlan.Draw(new Random(seed), mode, layoutFromARealAntiphon: true);
                Assert.Contains(AntiphonPlan.LayoutKey(plan.Select(p => p.Words.Length)), layouts);
            }
        }
    }

    /// <summary>D517 fourth amendment, what it is for: an antiphon's number of words follows its
    /// mode's antiphons (within 1.5% in every mode), and in a two-phrase antiphon a long first
    /// phrase goes with a short last one as in the antiphons; drawn each on its own (the switch
    /// off) the two phrases' numbers of words do not depend on each other.</summary>
    [Fact]
    public void Plans_keep_the_antiphons_lengths_and_how_their_phrases_go_together()
    {
        static double Correlation(List<(int First, int Last)> pairs)
        {
            double n = pairs.Count, mx = pairs.Average(p => p.First), my = pairs.Average(p => p.Last);
            double cov = pairs.Sum(p => (p.First - mx) * (p.Last - my)) / n;
            double vx = pairs.Sum(p => (p.First - mx) * (p.First - mx)) / n, vy = pairs.Sum(p => (p.Last - my) * (p.Last - my)) / n;
            return cov / Math.Sqrt(vx * vy);
        }

        int n = 20000;
        for (int m = 1; m <= 8; m++)
        {
            var layouts = AntiphonPlan.LayoutsOf(m);
            double antiphonsWords = (double)layouts.Sum(l => l.PhraseWords.Sum() * l.Antiphons) / layouts.Sum(l => l.Antiphons);
            long words = 0;
            var rng = new Random(m * 131);
            for (int i = 0; i < n; i++) words += AntiphonPlan.Draw(rng, m).Sum(p => p.Words.Length);
            Assert.InRange((double)words / n, antiphonsWords * 0.985, antiphonsWords * 1.015);
        }

        var together = new List<(int, int)>();
        var apart = new List<(int, int)>();
        var rngOn = new Random(11);
        var rngOff = new Random(11);
        for (int i = 0; i < n; i++)
        {
            var on = AntiphonPlan.Draw(rngOn, 1);
            if (on.Count == 2) together.Add((on[0].Words.Length, on[1].Words.Length));
            var off = AntiphonPlan.Draw(rngOff, 1, layoutFromARealAntiphon: false);
            if (off.Count == 2) apart.Add((off[0].Words.Length, off[1].Words.Length));
        }
        // mode 1's antiphons: -0.28
        Assert.InRange(Correlation(together), -0.40, -0.18);
        Assert.InRange(Correlation(apart), -0.05, 0.05);
    }

    /// <summary>The shipped counts are the corpus's, measured again from the Cantus Database
    /// folder (skipped when it is absent).</summary>
    [Fact]
    public void The_shipped_counts_match_the_corpus()
    {
        var corpus = CantusDatabaseCorpusFolder.TryLoad();
        if (corpus is null) return;
        var opt = WordMorphologyMeasurementOptions.Default;
        var segOptions = CorpusMeasurementOptions.Default;
        var cadenceTable = CadenceDetectionTable.CreateDefault();
        var phraseCounts = new long[7];
        var first = new long[16]; var inner = new long[16]; var last = new long[16];
        var kinds = new Dictionary<string, long[]>();
        // D532 first amendment: the same, by mode.
        long[][] ByMode(int width) => Enumerable.Range(0, 8).Select(_ => new long[width]).ToArray();
        var phraseCountsByMode = ByMode(7);
        var firstByMode = ByMode(16); var innerByMode = ByMode(16); var lastByMode = ByMode(16);
        var kindsByMode = new Dictionary<(int, string), long[]>();
        int mode = 0;
        void Count(string key, MelodicSegmentKind kind)
        {
            int col = Array.IndexOf(AntiphonPlan.WordKinds, kind);
            if (!kinds.TryGetValue(key, out var line)) kinds[key] = line = new long[AntiphonPlan.WordKinds.Length];
            line[col]++;
            if (!kindsByMode.TryGetValue((mode, key), out var modeLine))
                kindsByMode[(mode, key)] = modeLine = new long[AntiphonPlan.WordKinds.Length];
            modeLine[col]++;
        }

        foreach (var r in corpus.Records)
        {
            if (r.Genre != "A" || !r.HasMelody || !r.IsFullMelody() || r.HasMissingMusicMarker()
                || r.Mode is < 1 or > 8 || r.Transposed) continue;
            if (ConjunctiveClosureMeasurementService.WithoutEuouae(r) is not { } melody) continue;
            var degrees = melody.DegreesFromFinal;
            if (degrees.Length < 3 || degrees[^1] != 0) continue;
            var raw = melody.Volpiano;
            var spans = CantusMelodyParser.PitchCharSpans(raw);
            if (spans.Length != degrees.Length) continue;
            var c = CorpusMorphemeKindClassifier.Classify(melody, opt, segOptions, cadenceTable);
            if (!c.PositionallyClassified) continue;
            var phraseOf = new int[degrees.Length];
            int p = 0;
            for (int i = 1; i < degrees.Length; i++)
            {
                for (int k = spans[i - 1].CharEnd; k < spans[i].CharEnd - 1 && k < raw.Length; k++)
                    if (raw[k] >= '0' && raw[k] <= '7') { p++; break; }
                phraseOf[i] = p;
            }
            int phrases = p + 1;
            if (phrases == 1) continue;
            mode = r.Mode;
            if (phrases <= 8) { phraseCounts[phrases - 2]++; phraseCountsByMode[mode - 1][phrases - 2]++; }
            var words = c.Units
                .Where(u => u.ChainPosition is null && u.Kind is MelodicSegmentKind.Initium or MelodicSegmentKind.Tenor
                    or MelodicSegmentKind.Body or MelodicSegmentKind.Mediatio or MelodicSegmentKind.Termination)
                .OrderBy(u => u.NoteIndices[0]).ToList();
            // D532: each word's kind by place and position, alone and given the word before.
            string before = "none";
            for (int q = 0; q < phrases; q++)
            {
                var inPhrase = words.Where(w => phraseOf[w.NoteIndices[0]] == q).ToList();
                for (int wi = 0; wi < inPhrase.Count; wi++)
                {
                    var (place, position) = AntiphonPlan.PlaceOf(q, phrases, wi, inPhrase.Count);
                    Count($"{place}|{position}|any", inPhrase[wi].Kind);
                    Count($"{place}|{position}|{before}", inPhrase[wi].Kind);
                    before = inPhrase[wi].Kind.ToString();
                }
            }
            for (int q = 0; q < phrases; q++)
            {
                int count = words.Count(w => phraseOf[w.NoteIndices[0]] == q);
                if (count < 1 || count > 16) continue;
                (q == 0 ? first : q == phrases - 1 ? last : inner)[count - 1]++;
                (q == 0 ? firstByMode : q == phrases - 1 ? lastByMode : innerByMode)[mode - 1][count - 1]++;
            }
        }
        // D295 first amendment (2026-11-30): the count tables are printed as the source writes
        // them, so they can be put in when the corpus reading changes.
        static string Lines(long[][] t) => string.Join("\n", t.Select((l, m) => $"        [{string.Join(", ", l)}], // mode {m + 1}"));
        string measuredByMode = string.Join("\n", kindsByMode.OrderBy(kv => kv.Key.Item1).ThenBy(kv => kv.Key.Item2, StringComparer.Ordinal)
            .Select(kv => $"        ({kv.Key.Item1}, \"{kv.Key.Item2}\", [{string.Join(", ", kv.Value)}]),"));
        // The pooled kinds in the source's own order, any new key after them.
        var sourceOrder = AntiphonPlan.WordKindCounts.Select(e => e.Key).ToList();
        string measured = string.Join("\n", kinds.OrderBy(kv => sourceOrder.IndexOf(kv.Key) is int i && i >= 0 ? i : int.MaxValue)
            .ThenBy(kv => kv.Key, StringComparer.Ordinal)
            .Select(kv => $"        (\"{kv.Key}\", [{string.Join(", ", kv.Value)}]),"));
        string all = "MEASURED:\nphrases:\n" + Lines(phraseCountsByMode) + "\nfirst:\n" + Lines(firstByMode)
            + "\ninner:\n" + Lines(innerByMode) + "\nlast:\n" + Lines(lastByMode)
            + $"\npooled:\n    [{string.Join(", ", phraseCounts)}]\n    [{string.Join(", ", first)}]\n    [{string.Join(", ", inner)}]\n    [{string.Join(", ", last)}]"
            + "\nkinds by mode:\n" + measuredByMode + "\nkinds pooled:\n" + measured;
        for (int m = 0; m < 8; m++)
        {
            Assert.True(AntiphonPlan.PhraseCountsByMode[m].SequenceEqual(phraseCountsByMode[m]), all);
            Assert.True(AntiphonPlan.FirstPhraseWordsByMode[m].SequenceEqual(firstByMode[m]), all);
            Assert.True(AntiphonPlan.InnerPhraseWordsByMode[m].SequenceEqual(innerByMode[m]), all);
            Assert.True(AntiphonPlan.LastPhraseWordsByMode[m].SequenceEqual(lastByMode[m]), all);
        }
        Assert.True(AntiphonPlan.WordKindCountsByMode.Length == kindsByMode.Count, all);
        foreach (var (m, key, counts) in AntiphonPlan.WordKindCountsByMode)
            Assert.True(kindsByMode.TryGetValue((m, key), out var line) && line.SequenceEqual(counts), $"mode {m} {key}\n" + all);
        Assert.True(AntiphonPlan.PhraseCounts.SequenceEqual(phraseCounts), all);
        Assert.True(AntiphonPlan.FirstPhraseWords.SequenceEqual(first), all);
        Assert.True(AntiphonPlan.InnerPhraseWords.SequenceEqual(inner), all);
        Assert.True(AntiphonPlan.LastPhraseWords.SequenceEqual(last), all);
        Assert.True(AntiphonPlan.WordKindCounts.Length == kinds.Count, all);
        foreach (var (key, counts) in AntiphonPlan.WordKindCounts)
            Assert.True(kinds.TryGetValue(key, out var line) && line.SequenceEqual(counts), $"{key}\n" + all);
    }
}
