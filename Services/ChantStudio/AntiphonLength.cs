using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Navigation;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.ChantStudio;

/// <summary>
/// What a search for an antiphon of a wanted length found: the seed that gives one, if any did,
/// and for every length met the first seed that gave it.
/// </summary>
public sealed record AntiphonLengthsFound(int Wanted, int? Seed, SortedDictionary<int, int> SeedOfLength)
{
    /// <summary>The lengths found that are longer than the wanted one, shortest first.</summary>
    public IReadOnlyList<int> Longer => SeedOfLength.Keys.Where(l => l > Wanted).ToList();

    /// <summary>The shortest and the longest antiphon met; 0 when none was made.</summary>
    public int Shortest => SeedOfLength.Count > 0 ? SeedOfLength.Keys.First() : 0;
    public int Longest => SeedOfLength.Count > 0 ? SeedOfLength.Keys.Last() : 0;
}

/// <summary>
/// An antiphon of a wanted number of measures (ruling C215; his order 2026-12-28, "make the Msrs
/// box work for single antiphons first"). Note lengths are never stretched or squeezed to reach
/// it (C1): antiphons are made, seed after seed, until one ends in the wanted measure, and that
/// seed is the piece's. No window is needed (D78).
/// </summary>
public static class AntiphonLength
{
    /// <summary>How many seeds have their antiphon's words counted, which takes no note.</summary>
    public const int SeedsCounted = 20_000;

    /// <summary>How many antiphons whose number of words may fit are made before the search gives
    /// up, and how many more are then made of the nearest numbers of words, to say which lengths
    /// can be had.</summary>
    private const int FittingAtMost = 600, NearestAtMost = 200;

    /// <summary>How many antiphons are made first, whatever their words, to learn how many measures a
    /// word takes under the settings; and how much further than those a word may go.</summary>
    private const int MadeToLearn = 32;
    private const double Margin = 1.2;

    /// <summary>True when the suite is one antiphon and nothing else.</summary>
    public static bool IsOneAntiphon(ChantSuiteNode? suite)
        => suite is { Children.Count: 1 }
           && suite.Children[0] is ChantUnitNode { ChantLevelKind: ChantLevelKind.Antiphon, IsReprise: false };

    /// <summary>True when a wanted length can be given to the suite: one antiphon, nothing in it
    /// locked, in a rhythm that is written in measures.</summary>
    public static bool CanBeGiven(ChantSuiteNode? suite, RhythmApproach approach)
        => approach == RhythmApproach.PseudoMetric && IsOneAntiphon(suite) && !HoldsLock(suite!);

    /// <summary>True when the node or anything in it is locked.</summary>
    public static bool HoldsLock(ChantTimelineNode node)
        => node.IsLocked || node.Children.Any(HoldsLock);

    /// <summary>
    /// Lays every unit of the suite out again from <paramref name="seed"/>: the units stay, and
    /// their phrases and words are drawn anew. A unit holding a lock stays as it is. The same seed
    /// gives the same piece, whatever stood there before.
    /// </summary>
    public static void DrawAgain(StructuralTimelineViewModel timeline, ChantSuiteNode suite, int seed)
    {
        timeline.Seed = seed;
        suite.NodeSeed = seed;
        foreach (var unit in suite.Children)
        {
            if (HoldsLock(unit)) continue;
            unit.NodeSeed = null;
            unit.Children.Clear();
        }
        timeline.CompleteSubtreePreservingLayout(suite, includeUserDefined: true, skipLocked: true);
    }

    /// <summary>
    /// Makes antiphons with <paramref name="recipe"/>'s settings, from <paramref name="firstSeed"/>
    /// on, until one ends in measure <paramref name="wanted"/>. An antiphon whose number of words
    /// cannot give that length is passed over unmade. The first seed in order is returned, however
    /// many are made at once, so the same start gives the same antiphon.
    /// </summary>
    public static AntiphonLengthsFound Find(ChantGenerationRecipe recipe, int wanted, int firstSeed)
    {
        var seedOfLength = new SortedDictionary<int, int>();
        using var settings = new RecipeSettingsInForce(recipe);
        int? mode = recipe.VaryModeBetweenUnits == true ? recipe.Suite.Mode : recipe.Suite.Children[0].Mode ?? recipe.Suite.Mode;

        var learned = Enumerable.Range(0, MadeToLearn).Select(i => SeedAt(firstSeed, i)).ToList();
        var rates = new List<double>();
        if (MakeUntil(learned, (seed, length) => rates.Add(length / (double)WordsOf(seed, mode))) is int early)
            return new AntiphonLengthsFound(wanted, early, seedOfLength);
        if (rates.Count == 0)
            return new AntiphonLengthsFound(wanted, null, seedOfLength);
        rates.Sort();
        double least = rates[0] / Margin, most = rates[^1] * Margin, middle = rates[rates.Count / 2];

        var words = new int[SeedsCounted];
        Parallel.For(0, SeedsCounted, i => words[i] = WordsOf(SeedAt(firstSeed, i), mode));
        bool MayFit(int i) => words[i] * least <= wanted && wanted <= words[i] * most;

        var fitting = Enumerable.Range(MadeToLearn, SeedsCounted - MadeToLearn).Where(MayFit).Take(FittingAtMost).ToList();
        if (MakeUntil(fitting.Select(i => SeedAt(firstSeed, i)).ToList()) is int found)
            return new AntiphonLengthsFound(wanted, found, seedOfLength);

        var made = fitting.ToHashSet();
        var nearest = Enumerable.Range(MadeToLearn, SeedsCounted - MadeToLearn).Where(i => !made.Contains(i))
            .OrderBy(i => Math.Abs(words[i] * middle - wanted)).ThenBy(i => i).Take(NearestAtMost);
        return new AntiphonLengthsFound(wanted, MakeUntil(nearest.Select(i => SeedAt(firstSeed, i)).ToList()), seedOfLength);

        // Makes the seeds' antiphons in order and notes their lengths, until one has the wanted one.
        int? MakeUntil(List<int> seeds, Action<int, int>? each = null)
        {
            int atOnce = Math.Clamp(Environment.ProcessorCount / 2, 1, 16);
            var lengths = new int[atOnce];
            for (int from = 0; from < seeds.Count; from += atOnce)
            {
                int count = Math.Min(atOnce, seeds.Count - from);
                Parallel.For(0, count, new ParallelOptions { MaxDegreeOfParallelism = atOnce },
                    i => lengths[i] = Make(recipe, seeds[from + i])?.Bars.Length ?? 0);
                for (int i = 0; i < count; i++)
                {
                    if (lengths[i] < 1) continue;
                    seedOfLength.TryAdd(lengths[i], seeds[from + i]);
                    each?.Invoke(seeds[from + i], lengths[i]);
                    if (lengths[i] == wanted) return seeds[from + i];
                }
            }
            return null;
        }
    }

    /// <summary>How many words the antiphon of a seed has: its plan as
    /// <see cref="StructuralTimelineViewModel.FinishTree"/> draws it, the first thing drawn from the
    /// seed of the suite's first unit.</summary>
    internal static int WordsOf(int seed, int? mode)
        => AntiphonPlan.Draw(new Random(ChantSeedDerivation.DeriveChildSeed(seed, 0)), mode).Sum(p => p.Words.Length);

    /// <summary>The seeds tried, one after another; never below zero, as the Seed box shows
    /// them.</summary>
    private static int SeedAt(int firstSeed, int tried) => unchecked(firstSeed + tried) & int.MaxValue;

    /// <summary>The whole antiphon a seed gives; null when it gives none.</summary>
    internal static MelodyAsset? Make(ChantGenerationRecipe recipe, int seed)
        => HeadlessChantAssetPipeline.Generate(recipe, seed, "Msrs", transformTree: suite =>
        {
            suite.WantedMeasures = null;
            DrawAgain(new StructuralTimelineViewModel(), suite, seed);
        });

    /// <summary>
    /// The recipe's process-wide settings, put in force once round the whole search. The pipeline
    /// puts them in force and takes them out again round every antiphon; with several made at
    /// once, one would take them out while another still reads them.
    /// </summary>
    private sealed class RecipeSettingsInForce : IDisposable
    {
        private readonly SolesmesParameters _solesmes = SolesmesRhythmAllocator.Parameters;
        private readonly RhythmRealizationParameters _pseudoMetric = PseudoMetricRhythmAllocator.Parameters;
        private readonly double _conjunct = Generators.GregorianChant.Stochastic.ConjunctDominanceParameters.Dial;
        private readonly double _repercussion = Generators.GregorianChant.Stochastic.RepercussionParameters.Dial;
        private readonly double _crotchet = ChantTempo.CrotchetMilliseconds;

        public RecipeSettingsInForce(ChantGenerationRecipe recipe)
        {
            if (recipe.SolesmesRhythm != null) SolesmesRhythmAllocator.Parameters = recipe.SolesmesRhythm;
            if (recipe.PseudoMetricRhythm != null) PseudoMetricRhythmAllocator.Parameters = recipe.PseudoMetricRhythm;
            if (recipe.ConjunctDominanceDial is double conjunct) Generators.GregorianChant.Stochastic.ConjunctDominanceParameters.Dial = conjunct;
            if (recipe.RepercussionDial is double repercussion) Generators.GregorianChant.Stochastic.RepercussionParameters.Dial = repercussion;
            if (recipe.CrotchetMilliseconds is double crotchet) ChantTempo.CrotchetMilliseconds = crotchet;
        }

        public void Dispose()
        {
            SolesmesRhythmAllocator.Parameters = _solesmes;
            PseudoMetricRhythmAllocator.Parameters = _pseudoMetric;
            Generators.GregorianChant.Stochastic.ConjunctDominanceParameters.Dial = _conjunct;
            Generators.GregorianChant.Stochastic.RepercussionParameters.Dial = _repercussion;
            ChantTempo.CrotchetMilliseconds = _crotchet;
        }
    }
}
