using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace Zylafaun.Services.Generators.ByzantineChant;

/// <summary>How a phrase ends: inside the chant, or as the chant's last phrase.</summary>
public enum ByzantineClosure
{
    Medial,
    Final,
}

/// <summary>The part a formula may take in a chant (<see cref="ByzantineAssemblerSettings.RoleOf"/>).</summary>
public enum ByzantineFormulaRole
{
    /// <summary>The formula is not used.</summary>
    NotUsed,
    /// <summary>May stand first in the chant's first phrase.</summary>
    Opening,
    /// <summary>May stand anywhere in a phrase that ends inside the chant, and before the
    /// closing formulas of the last phrase.</summary>
    Medial,
    /// <summary>Stands directly before a final formula.</summary>
    SemiFinal,
    /// <summary>Ends the chant.</summary>
    Final,
}

/// <summary>What is asked of one phrase.</summary>
public sealed record ByzantinePhrasePlan
{
    public ByzantineClosure Closure { get; init; } = ByzantineClosure.Medial;

    /// <summary>The pitch the phrase must end on, in scale steps from the final; null leaves
    /// it free. Not read for a <see cref="ByzantineClosure.Final"/> phrase, which ends as the
    /// form's closing formulas end.</summary>
    public int? TargetDegree { get; init; }

    /// <summary>The phrase's syllables, one character each: 1 accented, 0 unaccented. Null
    /// asks for no particular syllables: the formulas are chosen first and the phrase's
    /// accent pattern is what they carry.</summary>
    public string? AccentPattern { get; init; }

    /// <summary>With no <see cref="AccentPattern"/>: the number of formulas in the phrase;
    /// null draws it between 1 and <see cref="ByzantineAssemblerSettings.MaxFormulasPerPhrase"/>.</summary>
    public int? FormulaCount { get; init; }

    /// <summary>A phrase already built that stands as it is: it is not searched, and the
    /// phrases before and after it are built to join it. Null builds the phrase.</summary>
    public ByzantinePhrase? Kept { get; init; }
}

/// <summary>What is asked of a whole chant: its phrases in order.</summary>
public sealed record ByzantineChantPlan
{
    public required ImmutableArray<ByzantinePhrasePlan> Phrases { get; init; }

    /// <summary>The pitch the chant is taken to follow (its first formula's
    /// <see cref="ByzantineFormula.PrecedingDegree"/>); null takes the form's own
    /// (<see cref="ByzantineChantAssembler.StartDegreeOf"/>).</summary>
    public int? StartDegree { get; init; }

    /// <summary>
    /// The cadence pitches of the St Anthony workshop's First Mode sticheraric example
    /// (<i>Byzantine Music Formulae</i>, pages 13 to 21; the package's
    /// <c>FirstModeSticheraricGrammar.json</c>): Pa, Ga, Ga, Pa, Ga, Pa, Pa, and the last
    /// phrase closing on Pa. In steps from the final Pa: 0 2 2 0 2 0 0, then the close.
    /// </summary>
    public static readonly ImmutableArray<int> FirstModeSticheraricWorkshopTargets = ImmutableArray.Create(0, 2, 2, 0, 2, 0, 0);

    /// <summary>
    /// A plan of <paramref name="phraseCount"/> phrases for <paramref name="form"/> with no
    /// syllables asked: every phrase but the last ends inside the chant on a free pitch, the
    /// last closes the chant. For the First Mode sticheraric document (<c>main/Formula1</c>)
    /// the phrases take the workshop's cadence pitches, repeated or cut to the count.
    /// </summary>
    public static ByzantineChantPlan Default(ByzantineModeForm form, int phraseCount = 8)
    {
        if (phraseCount < 1) throw new ArgumentOutOfRangeException(nameof(phraseCount));
        bool workshop = form.Document == "main/Formula1" && form.FinalName == "Pa";
        var phrases = ImmutableArray.CreateBuilder<ByzantinePhrasePlan>();
        for (int i = 0; i < phraseCount - 1; i++)
            phrases.Add(new ByzantinePhrasePlan
            {
                TargetDegree = workshop ? FirstModeSticheraricWorkshopTargets[i % FirstModeSticheraricWorkshopTargets.Length] : null,
            });
        phrases.Add(new ByzantinePhrasePlan { Closure = ByzantineClosure.Final });
        return new ByzantineChantPlan { Phrases = phrases.ToImmutable() };
    }
}

/// <summary>The settings of the formula search.</summary>
public sealed record ByzantineAssemblerSettings
{
    /// <summary>The most formulas in one phrase. 3 is the research package's own limit.</summary>
    public int MaxFormulasPerPhrase { get; init; } = 3;

    /// <summary>True: a formula's syllable fits a phrase's syllable only with the same accent
    /// (a formula's X fits either). False: an accented syllable may also take a formula's
    /// unaccented place, never the reverse (the workshop, page 16).</summary>
    public bool StrictAccents { get; init; } = true;

    /// <summary>For a phrase with an accent pattern no chain of formulas covers: sing its
    /// first syllables on the pitch the phrase starts from, one beat each, as few as let the
    /// rest be covered. The workshop does this by hand (page 13, "filler"); the research
    /// package did not automate it. False leaves such a phrase unbuilt.</summary>
    public bool ReciteLeadingSyllables { get; init; } = true;

    /// <summary>A formula is not taken again within this many formulas when another fits.</summary>
    public int RepeatDistance { get; init; } = 8;

    /// <summary>True takes, at every choice, the first fitting formula in the library's
    /// order (by <c>variantId</c>) and draws nothing: the order of the package's reference
    /// search, kept so its recorded trials can be reproduced.</summary>
    public bool FirstPathFound { get; init; }

    /// <summary>The part each formula may take; null uses <see cref="ByzantineChantAssembler.DefaultRoleOf"/>.</summary>
    public Func<ByzantineFormula, ByzantineFormulaRole>? RoleOf { get; init; }
}

/// <summary>One built phrase: its formulas in order.</summary>
public sealed record ByzantinePhrase
{
    public required ByzantinePhrasePlan Plan { get; init; }
    /// <summary>The pitch the phrase follows (not sounded), in steps from the final.</summary>
    public required int StartDegree { get; init; }
    /// <summary>Syllables sung on <see cref="StartDegree"/> before the first formula
    /// (<see cref="ByzantineAssemblerSettings.ReciteLeadingSyllables"/>).</summary>
    public int RecitedSyllables { get; init; }
    public required ImmutableArray<ByzantineFormula> Formulas { get; init; }
    /// <summary>The phrase's syllables as built: 1 accented, 0 unaccented.</summary>
    public required string AccentPattern { get; init; }
    public int ExitDegree => Formulas.Length > 0 ? Formulas[^1].ExitDegree : StartDegree;
}

/// <summary>One sounded note of a built chant.</summary>
/// <param name="Degree">Scale steps from the final.</param>
/// <param name="Beats">Notated length in beats.</param>
/// <param name="PhraseIndex">The phrase the note belongs to.</param>
/// <param name="FormulaIndex">The formula within the phrase; -1 for a recited syllable.</param>
/// <param name="StartsSyllable">True when a syllable begins on this note.</param>
/// <param name="Accented">True when that syllable is accented.</param>
public readonly record struct ByzantineChantNote(
    int Degree, ByzantineBeats Beats, int PhraseIndex, int FormulaIndex, bool StartsSyllable, bool Accented);

/// <summary>A built chant, or the reason none was built.</summary>
public sealed record ByzantineChant
{
    public required ByzantineModeForm Form { get; init; }
    public required int Seed { get; init; }
    public required ImmutableArray<ByzantinePhrase> Phrases { get; init; }
    /// <summary>Null when the chant was built; otherwise what could not be done, in words.</summary>
    public string? Failure { get; init; }
    public bool IsBuilt => Failure == null;

    /// <summary>The chant's notes in order.</summary>
    public IEnumerable<ByzantineChantNote> Notes()
    {
        for (int p = 0; p < Phrases.Length; p++)
        {
            var phrase = Phrases[p];
            for (int s = 0; s < phrase.RecitedSyllables; s++)
                yield return new ByzantineChantNote(phrase.StartDegree, new ByzantineBeats(1, 1), p, -1, true, phrase.AccentPattern[s] == '1');
            int syllable = phrase.RecitedSyllables;
            for (int f = 0; f < phrase.Formulas.Length; f++)
            {
                var formula = phrase.Formulas[f];
                int next = 0;
                for (int n = 0; n < formula.Degrees.Length; n++)
                {
                    bool starts = next < formula.SyllableStarts.Length && formula.SyllableStarts[next] == n;
                    bool accented = starts && phrase.AccentPattern[syllable] == '1';
                    if (starts) { next++; syllable++; }
                    yield return new ByzantineChantNote(formula.Degrees[n], formula.Durations[n], p, f, starts, accented);
                }
            }
        }
    }
}

/// <summary>
/// The Byzantine chant generator: assembles a chant from recorded formulas of ONE form of the
/// library. Nothing is composed note by note. A phrase is a chain of formulas in which each
/// formula is written to follow the pitch the one before it ends on (an exact join), and no
/// note of a formula is changed, moved or transposed. The method is the research package's
/// own (its <c>phrase_grammar.py</c>, written for the First Mode sticheraric document),
/// widened to every form by reading each formula's part from its book heading
/// (<see cref="DefaultRoleOf"/>) and its cadence pitch from its own last note.
/// <list type="bullet">
///   <item>A phrase that ends inside the chant is one to
///   <see cref="ByzantineAssemblerSettings.MaxFormulasPerPhrase"/> medial formulas; in the
///   chant's first phrase an opening formula stands first where the form has one that fits.</item>
///   <item>The last phrase ends with a final formula, with a semi-final formula directly
///   before it where the form has semi-final formulas that lead to it (the book's First Mode
///   pattern, sections M or N then O). A form with no final formulas ends on a medial formula
///   that cadences on <see cref="ClosingDegreeOf"/>.</item>
///   <item>Where several formulas fit, one is drawn EVENLY among them: the library holds no
///   count of how often chanters use each formula, and the package warns that the number of
///   formulas in a book section is not such a count.</item>
/// </list>
/// The same form, plan, settings and seed always give the same chant.
/// </summary>
public static class ByzantineChantAssembler
{
    /// <summary>The part a formula takes by its book heading: opening, medial, semi-final and
    /// final formulas take those parts. Not used: the formulas with a scale-changing sign
    /// (the library does not interpret the sign), the old slow sticheraric formulas, the
    /// endings for Theotokia, the bridges and the sections under other headings.</summary>
    public static ByzantineFormulaRole DefaultRoleOf(ByzantineFormula f) => f.Function switch
    {
        ByzantineFormulaFunction.Opening => ByzantineFormulaRole.Opening,
        ByzantineFormulaFunction.Medial => ByzantineFormulaRole.Medial,
        ByzantineFormulaFunction.SemiFinal => ByzantineFormulaRole.SemiFinal,
        ByzantineFormulaFunction.Final => ByzantineFormulaRole.Final,
        _ => ByzantineFormulaRole.NotUsed,
    };

    /// <summary>The pitch a chant of <paramref name="form"/> is taken to follow when its plan
    /// names none: the pitch most opening formulas follow where the form has opening
    /// formulas; otherwise the final (0) where a medial formula follows it; otherwise the
    /// pitch most medial formulas follow.</summary>
    public static int StartDegreeOf(ByzantineModeForm form, ByzantineAssemblerSettings? settings = null)
    {
        var space = new FormSpace(form, settings ?? new ByzantineAssemblerSettings());
        return space.StartDegree;
    }

    /// <summary>The pitch a chant of a form WITHOUT final formulas ends on: the final (0)
    /// where a medial formula cadences on it, otherwise the pitch most medial formulas
    /// cadence on.</summary>
    public static int ClosingDegreeOf(ByzantineModeForm form, ByzantineAssemblerSettings? settings = null)
    {
        var space = new FormSpace(form, settings ?? new ByzantineAssemblerSettings());
        return space.ClosingDegree;
    }

    /// <summary>Builds the chant <paramref name="plan"/> asks for from the formulas of
    /// <paramref name="form"/>. A chant that cannot be built is returned with
    /// <see cref="ByzantineChant.Failure"/> set and the phrases built before the failure.</summary>
    public static ByzantineChant Assemble(
        ByzantineModeForm form, ByzantineChantPlan plan, int seed, ByzantineAssemblerSettings? settings = null)
    {
        settings ??= new ByzantineAssemblerSettings();
        var space = new FormSpace(form, settings);
        var rng = new Random(seed);
        int count = plan.Phrases.Length;
        if (count == 0)
            return new ByzantineChant { Form = form, Seed = seed, Phrases = ImmutableArray<ByzantinePhrase>.Empty, Failure = "The plan holds no phrase." };

        var searches = new PhraseSearch[count];
        for (int i = 0; i < count; i++)
            searches[i] = new PhraseSearch(space, plan.Phrases[i], isFirstPhrase: i == 0, settings);

        // From the last phrase back: the pitches each phrase may start from so that it and
        // every phrase after it can be built.
        var startable = new ulong[count + 1];
        startable[count] = ulong.MaxValue;
        for (int i = count - 1; i >= 0; i--)
            foreach (int degree in space.Degrees)
                if ((searches[i].ReachableExits(degree) & startable[i + 1]) != 0)
                    startable[i] |= Bit(degree);

        var built = ImmutableArray.CreateBuilder<ByzantinePhrase>();
        var recent = new Queue<ByzantineFormula>();
        int start = plan.StartDegree ?? space.StartDegree;
        for (int i = 0; i < count; i++)
        {
            var phrase = searches[i].Build(start, startable[i + 1], rng, recent);
            if (phrase == null)
                return new ByzantineChant
                {
                    Form = form, Seed = seed, Phrases = built.ToImmutable(),
                    Failure = $"Phrase {i + 1} of {count} cannot be built from {ByzantineScale.NameOfStep(form.FinalStepFromNi + start)}: "
                        + "no chain of the form's formulas joins exactly, fits what the phrase asks, and leaves the following phrases buildable.",
                };
            built.Add(phrase);
            foreach (var f in phrase.Formulas)
            {
                recent.Enqueue(f);
                while (recent.Count > Math.Max(0, settings.RepeatDistance)) recent.Dequeue();
            }
            start = phrase.ExitDegree;
        }
        return new ByzantineChant { Form = form, Seed = seed, Phrases = built.ToImmutable() };
    }

    /// <summary>True when a formula's syllables fit a phrase's from the syllable
    /// <paramref name="at"/> on (<see cref="ByzantineAssemblerSettings.StrictAccents"/>).</summary>
    internal static bool AccentsFit(string formula, string phrase, int at, bool strict)
    {
        for (int i = 0; i < formula.Length; i++)
        {
            char want = formula[i], have = phrase[at + i];
            if (want == 'X' || want == have) continue;
            if (!strict && want == '0' && have == '1') continue;
            return false;
        }
        return true;
    }

    // A pitch (scale steps from the final) as one bit of a 64-bit set. The library's
    // formulas lie within -8 to 11; the set holds -24 to 39.
    private const int DegreeOffset = 24;
    private static ulong Bit(int degree)
    {
        int index = degree + DegreeOffset;
        if (index < 0 || index > 63) throw new InvalidOperationException($"The pitch {degree} steps from the final is outside the range the search holds.");
        return 1UL << index;
    }

    /// <summary>One form's formulas, sorted and indexed for the search.</summary>
    private sealed class FormSpace
    {
        public readonly ByzantineModeForm Form;
        /// <summary>Formulas with a part, in the library's order, by the pitch they follow.</summary>
        public readonly Dictionary<int, List<(ByzantineFormula Formula, ByzantineFormulaRole Role)>> ByPreceding = new();
        public readonly List<int> Degrees;
        public readonly bool HasFinal, HasSemiFinal, HasOpening;
        /// <summary>The pitches the form's semi-final formulas end on, as a set.</summary>
        public readonly ulong SemiFinalExits;
        public readonly int StartDegree, ClosingDegree;

        public FormSpace(ByzantineModeForm form, ByzantineAssemblerSettings settings)
        {
            Form = form;
            var roleOf = settings.RoleOf ?? DefaultRoleOf;
            var used = form.Formulas
                .Select(f => (Formula: f, Role: roleOf(f)))
                .Where(x => x.Role != ByzantineFormulaRole.NotUsed)
                .OrderBy(x => x.Formula.VariantId, StringComparer.Ordinal)
                .ThenBy(x => x.Formula.ProfileId, StringComparer.Ordinal)
                .ToList();
            var degrees = new SortedSet<int>();
            foreach (var x in used)
            {
                if (!ByPreceding.TryGetValue(x.Formula.PrecedingDegree, out var list))
                    ByPreceding[x.Formula.PrecedingDegree] = list = new();
                list.Add(x);
                degrees.Add(x.Formula.PrecedingDegree);
                degrees.Add(x.Formula.ExitDegree);
                if (x.Role == ByzantineFormulaRole.SemiFinal) SemiFinalExits |= Bit(x.Formula.ExitDegree);
            }
            Degrees = degrees.ToList();
            HasFinal = used.Any(x => x.Role == ByzantineFormulaRole.Final);
            HasSemiFinal = used.Any(x => x.Role == ByzantineFormulaRole.SemiFinal);
            HasOpening = used.Any(x => x.Role == ByzantineFormulaRole.Opening);

            var medial = used.Where(x => x.Role == ByzantineFormulaRole.Medial).Select(x => x.Formula).ToList();
            var openings = used.Where(x => x.Role == ByzantineFormulaRole.Opening).Select(x => x.Formula).ToList();
            StartDegree = openings.Count > 0 ? Commonest(openings.Select(f => f.PrecedingDegree))
                : medial.Any(f => f.PrecedingDegree == 0) || medial.Count == 0 ? 0
                : Commonest(medial.Select(f => f.PrecedingDegree));
            ClosingDegree = medial.Any(f => f.ExitDegree == 0) || medial.Count == 0 ? 0
                : Commonest(medial.Select(f => f.ExitDegree));
        }

        // The commonest value; of equally common values the lowest.
        private static int Commonest(IEnumerable<int> values)
            => values.GroupBy(v => v).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).First().Key;
    }

    /// <summary>
    /// The search for one phrase. Its states are (syllables covered, the pitch reached, the
    /// part of the formula just placed, the number of formulas placed); for a phrase with no
    /// accent pattern "syllables covered" is not counted. For every state the set of pitches
    /// the phrase can still end on is computed once; building then takes, at each step, a
    /// formula after which the phrase can still end where it must, so nothing is taken back.
    /// </summary>
    private sealed class PhraseSearch
    {
        private readonly FormSpace _space;
        private readonly ByzantinePhrasePlan _plan;
        private readonly bool _isFirstPhrase;
        private readonly ByzantineAssemblerSettings _settings;
        private readonly string? _accents;
        private readonly int _maxFormulas;
        private readonly Dictionary<(int Pos, int Degree, ByzantineFormulaRole Previous, int Placed), ulong> _exits = new();

        public PhraseSearch(FormSpace space, ByzantinePhrasePlan plan, bool isFirstPhrase, ByzantineAssemblerSettings settings)
        {
            _space = space;
            _plan = plan;
            _isFirstPhrase = isFirstPhrase;
            _settings = settings;
            _accents = string.IsNullOrEmpty(plan.AccentPattern) ? null : plan.AccentPattern;
            if (_accents != null && _accents.Any(c => c is not ('0' or '1')))
                throw new ArgumentException("A phrase's accent pattern holds only 0 and 1.", nameof(plan));
            _maxFormulas = Math.Max(1, settings.MaxFormulasPerPhrase);
        }

        /// <summary>The pitches the phrase can end on when it follows <paramref name="startDegree"/>.</summary>
        public ulong ReachableExits(int startDegree)
        {
            if (_plan.Kept is { } kept) return kept.StartDegree == startDegree ? Bit(kept.ExitDegree) : 0;
            ulong all = 0;
            foreach (int lead in LeadIns())
                foreach (int count in FormulaCounts(null))
                    all |= Exits(lead, startDegree, ByzantineFormulaRole.NotUsed, 0, count);
            return all;
        }

        public ByzantinePhrase? Build(int startDegree, ulong allowedExits, Random rng, IReadOnlyCollection<ByzantineFormula> recent)
        {
            if (_plan.Kept is { } kept) return (ReachableExits(startDegree) & allowedExits) != 0 ? kept : null;
            foreach (int lead in LeadIns())
                foreach (int count in FormulaCounts(rng))
                {
                    if ((Exits(lead, startDegree, ByzantineFormulaRole.NotUsed, 0, count) & allowedExits) == 0) continue;
                    var chain = new List<ByzantineFormula>();
                    int pos = lead, degree = startDegree;
                    var previous = ByzantineFormulaRole.NotUsed;
                    while (!IsComplete(pos, degree, previous, chain.Count, count))
                    {
                        var fitting = Candidates(pos, degree, previous, chain.Count, count)
                            .Where(c => (AfterExits(c, pos, chain.Count, count) & allowedExits) != 0)
                            .ToList();
                        if (fitting.Count == 0) throw new InvalidOperationException("The phrase search lost a path it had counted.");
                        var pick = Pick(fitting, rng, recent, chain);
                        chain.Add(pick.Formula);
                        pos += _accents == null ? 0 : pick.Formula.SyllableCount;
                        degree = pick.Formula.ExitDegree;
                        previous = pick.Role;
                    }
                    string accents = _accents ?? string.Concat(chain.Select(f => f.AccentPattern.Replace('X', '0')));
                    return new ByzantinePhrase
                    {
                        Plan = _plan, StartDegree = startDegree, RecitedSyllables = lead,
                        Formulas = chain.ToImmutableArray(), AccentPattern = accents,
                    };
                }
            return null;
        }

        private (ByzantineFormula Formula, ByzantineFormulaRole Role) Pick(
            List<(ByzantineFormula Formula, ByzantineFormulaRole Role)> fitting, Random rng,
            IReadOnlyCollection<ByzantineFormula> recent, List<ByzantineFormula> chain)
        {
            if (_settings.FirstPathFound) return fitting[0];
            // In the first phrase an opening formula stands first where one fits.
            if (_isFirstPhrase && chain.Count == 0 && fitting.Any(c => c.Role == ByzantineFormulaRole.Opening))
                fitting = fitting.Where(c => c.Role == ByzantineFormulaRole.Opening).ToList();
            var fresh = fitting.Where(c => !recent.Contains(c.Formula) && !chain.Contains(c.Formula)).ToList();
            var pool = fresh.Count > 0 ? fresh : fitting;
            return pool[rng.Next(pool.Count)];
        }

        // The numbers of recited leading syllables to try, fewest first. Only a phrase with
        // an accent pattern can recite, and only when the setting allows it.
        private IEnumerable<int> LeadIns()
        {
            yield return 0;
            if (_accents == null || !_settings.ReciteLeadingSyllables) yield break;
            for (int lead = 1; lead < _accents.Length; lead++) yield return lead;
        }

        // The numbers of formulas to try. A phrase with an accent pattern is not counted in
        // formulas (0 stands for "up to the most allowed"). A phrase without one takes the
        // plan's count, or a drawn one first and then the others.
        private IEnumerable<int> FormulaCounts(Random? rng)
        {
            if (_accents != null) { yield return 0; yield break; }
            if (_plan.FormulaCount is int fixedCount) { yield return Math.Max(1, fixedCount); yield break; }
            var counts = Enumerable.Range(1, _maxFormulas).ToList();
            if (rng != null && !_settings.FirstPathFound)
            {
                int first = counts[rng.Next(counts.Count)];
                counts.Remove(first);
                counts.Insert(0, first);
            }
            foreach (int c in counts) yield return c;
        }

        private bool IsFinalPhrase => _plan.Closure == ByzantineClosure.Final;

        // True when the chain so far is a whole phrase.
        private bool IsComplete(int pos, int degree, ByzantineFormulaRole previous, int placed, int count)
        {
            if (placed == 0) return false;
            if (_accents != null ? pos != _accents.Length : placed != count) return false;
            if (!IsFinalPhrase)
                return previous is ByzantineFormulaRole.Medial or ByzantineFormulaRole.Opening
                    && (_plan.TargetDegree is not int target || degree == target);
            return _space.HasFinal
                ? previous == ByzantineFormulaRole.Final
                : previous is ByzantineFormulaRole.Medial or ByzantineFormulaRole.Opening && degree == _space.ClosingDegree;
        }

        // The formulas that may be placed next in this state (before the test of where the
        // phrase can still end).
        private IEnumerable<(ByzantineFormula Formula, ByzantineFormulaRole Role)> Candidates(
            int pos, int degree, ByzantineFormulaRole previous, int placed, int count)
        {
            if (previous == ByzantineFormulaRole.Final) yield break;               // nothing follows a final formula
            if (_accents != null ? placed >= _maxFormulas : placed >= count) yield break;
            if (!_space.ByPreceding.TryGetValue(degree, out var list)) yield break;
            foreach (var c in list)
            {
                var f = c.Formula;
                switch (c.Role)
                {
                    case ByzantineFormulaRole.Opening:
                        if (!_isFirstPhrase || placed != 0) continue;
                        break;
                    case ByzantineFormulaRole.Medial:
                        break;
                    case ByzantineFormulaRole.SemiFinal:
                        if (!IsFinalPhrase) continue;
                        break;
                    case ByzantineFormulaRole.Final:
                        if (!IsFinalPhrase) continue;
                        // A final formula written to follow a pitch the semi-final formulas
                        // end on is taken only directly after a semi-final formula.
                        if ((_space.SemiFinalExits & Bit(f.PrecedingDegree)) != 0 && previous != ByzantineFormulaRole.SemiFinal) continue;
                        break;
                    default:
                        continue;
                }
                // A semi-final formula is followed by a final formula and nothing else.
                if (previous == ByzantineFormulaRole.SemiFinal && c.Role != ByzantineFormulaRole.Final) continue;
                if (_accents != null)
                {
                    int end = pos + f.SyllableCount;
                    if (end > _accents.Length || !AccentsFit(f.AccentPattern, _accents, pos, _settings.StrictAccents)) continue;
                    // A final formula ends the phrase's syllables.
                    if (c.Role == ByzantineFormulaRole.Final && end != _accents.Length) continue;
                }
                yield return c;
            }
        }


        private ulong AfterExits((ByzantineFormula Formula, ByzantineFormulaRole Role) c, int pos, int placed, int count)
            => Exits(pos + (_accents == null ? 0 : c.Formula.SyllableCount), c.Formula.ExitDegree, c.Role, placed + 1, count);

        // The pitches the phrase can end on from this state.
        private ulong Exits(int pos, int degree, ByzantineFormulaRole previous, int placed, int count)
        {
            if (IsComplete(pos, degree, previous, placed, count)) return Bit(degree);
            // The count is part of the state only for a phrase without an accent pattern,
            // where it differs between calls; it is folded into "placed" by counting down.
            var key = (pos, degree, previous, _accents == null ? placed - count : placed);
            if (_exits.TryGetValue(key, out ulong known)) return known;
            ulong exits = 0;
            foreach (var c in Candidates(pos, degree, previous, placed, count))
                exits |= AfterExits(c, pos, placed, count);
            _exits[key] = exits;
            return exits;
        }
    }
}
