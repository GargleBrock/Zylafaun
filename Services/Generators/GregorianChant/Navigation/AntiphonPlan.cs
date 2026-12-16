using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant.Navigation;

/// <summary>
/// D517 (2026-11-15). AN ANTIPHON'S PHRASE PLAN IS DRAWN FROM THE CORPUS: how many phrases and
/// how many words each phrase holds. D532 (2026-11-19): AND EACH WORD'S KIND — the antiphon's
/// first word the opening word (Initium), its last the closing word (Termination), every other
/// word drawn from the corpus's kinds at its place (the phrase's first word, a word inside it,
/// its last word, a phrase of one word; in the first, an inner or the last phrase) given the
/// kind of the word before it.
/// <para>MEASURED (Cantus Database folder): antiphons, full melodies with no gap, modes 1-8, not
/// transposed, the antiphon proper alone (cut at the double bar before the Euouae when the text
/// carries one), ending on the final, classed word by word by the word library's classifier
/// (<c>CorpusMorphemeKindClassifier</c>); phrases are the stretches between the marks written
/// between notes (Volpiano digits 0-7), a word placed in the phrase its first note sounds in;
/// 12,673 antiphons holding two phrases or more. <c>AntiphonPlanTests</c> measures the counts
/// again when the corpus folder is present.</para>
/// <para>D517 second amendment (2026-12-01): the psalm-tone ending written after an antiphon's
/// double bar is cut off whatever the antiphon's text says (before, only where it said
/// "euouae"): 1,711 antiphons had been counted with the ending still on, as a last phrase of
/// one word (last phrases of one word 3,061 -> 1,804), and some 2,300 whose ending does not
/// close on the final had been left out. Counted again from 15,079 antiphons, 12,673 of them
/// with two phrases or more.</para>
/// <para>D295 first amendment (2026-11-30): nearly all of those marks are the digit 7, which is
/// where the manuscript's staff line ends, not a division of the melody (the Cantus Database's
/// Volpiano Protocols); it no longer ends a word, and these tables were counted again with the
/// words so read. The phrases still run between every mark, the 7 included, so they follow the
/// scribes' staff lines, and the antiphons written on one line (13%; 16% since D517's second
/// amendment) are left out; what an antiphon's phrase is to be is open.</para>
/// <para>Before D517 every antiphon had the same hand-set plan of three phrases and seven words.
/// Between D517 and D532 every phrase before the last ended on a cadence word (a closing word
/// 25-35% of the time, a medial one otherwise) and every other word was ordinary or a
/// recitation word; the corpus ends 61% of its first phrases and 87% of its inner phrases on
/// an ordinary word, and its cadence words sit mostly inside phrases. Generated antiphons had
/// 1.40 closing and 1.07 medial cadence words (corpus 1.78 and 0.64), and a medial cadence
/// word stood right before 10.6% of closing words (corpus 1.5%).</para>
/// <para>D532 first amendment (2026-11-21): every table here is also held by mode
/// (<c>AntiphonPlan.ByMode.cs</c>); a unit with a mode draws from its mode's lines, the pooled
/// lines below standing where a mode's line is thin or the unit has no mode.</para>
/// </summary>
public static partial class AntiphonPlan
{
    /// <summary>Antiphons by their number of phrases, 2 to 8 (the 0.4% with more are left out).</summary>
    internal static readonly long[] PhraseCounts = [7268, 3444, 1141, 443, 188, 88, 51];

    /// <summary>First phrases by their number of words, 1 to 16 (the opening word counted;
    /// longer ones, 0.2%, left out).</summary>
    internal static readonly long[] FirstPhraseWords =
        [2990, 1500, 1391, 1275, 1143, 1104, 925, 799, 540, 368, 259, 165, 84, 58, 45, 17];

    /// <summary>Phrases between the first and the last by their number of words, 1 to 16
    /// (phrases where no word begins, 0.9%, and longer ones, 0.4%, left out).</summary>
    internal static readonly long[] InnerPhraseWords =
        [91, 251, 813, 1175, 1078, 1014, 1026, 933, 823, 578, 385, 298, 177, 133, 72, 21];

    /// <summary>Last phrases by their number of words, 1 to 16 (the closing word counted).</summary>
    internal static readonly long[] LastPhraseWords =
        [1804, 1726, 1613, 1436, 1257, 1137, 900, 726, 510, 334, 207, 145, 80, 47, 22, 15];

    /// <summary>The kinds a word is drawn among, in the order of <see cref="WordKindCounts"/>'
    /// columns.</summary>
    internal static readonly MelodicSegmentKind[] WordKinds =
    [
        MelodicSegmentKind.Initium, MelodicSegmentKind.Body, MelodicSegmentKind.Tenor,
        MelodicSegmentKind.Mediatio, MelodicSegmentKind.Termination,
    ];

    /// <summary>D532: words by kind (columns as <see cref="WordKinds"/>), keyed "place|position|
    /// kind of the word before" — place first / inner / last phrase; position opening (the
    /// phrase's first word), inside, closing (its last word), sole (a phrase of one word); the
    /// word before is the previous word of the antiphon, across a division mark too ("none" for
    /// the antiphon's first word). A key whose row is missing falls back to "place|position|any"
    /// (every word before).</summary>
    internal static readonly (string Key, long[] Counts)[] WordKindCounts =
    [
        ("first|opening|any", [9683, 0, 0, 0, 0]),
        ("first|opening|none", [9683, 0, 0, 0, 0]),
        ("first|inside|any", [0, 27684, 1337, 2635, 2850]),
        ("first|inside|Initium", [0, 4785, 707, 1217, 1474]),
        ("first|inside|Body", [0, 17852, 485, 1224, 1269]),
        ("first|inside|Tenor", [0, 904, 0, 140, 40]),
        ("first|inside|Mediatio", [0, 1900, 116, 39, 33]),
        ("first|inside|Termination", [0, 2243, 29, 15, 34]),
        ("first|closing|any", [0, 7663, 523, 627, 870]),
        ("first|closing|Initium", [0, 820, 200, 220, 260]),
        ("first|closing|Body", [0, 5666, 270, 355, 563]),
        ("first|closing|Tenor", [0, 207, 0, 33, 13]),
        ("first|closing|Mediatio", [0, 476, 43, 12, 16]),
        ("first|closing|Termination", [0, 494, 10, 7, 18]),
        ("first|sole|any", [2990, 0, 0, 0, 0]),
        ("first|sole|none", [2990, 0, 0, 0, 0]),
        ("inner|opening|any", [0, 7059, 308, 647, 792]),
        ("inner|opening|Initium", [0, 1097, 140, 264, 362]),
        ("inner|opening|Body", [0, 4664, 121, 326, 376]),
        ("inner|opening|Tenor", [0, 291, 0, 42, 19]),
        ("inner|opening|Mediatio", [0, 422, 36, 10, 17]),
        ("inner|opening|Termination", [0, 585, 11, 5, 18]),
        ("inner|inside|any", [0, 37565, 811, 2300, 2577]),
        ("inner|inside|Body", [0, 31793, 697, 2096, 2401]),
        ("inner|inside|Tenor", [0, 762, 0, 103, 50]),
        ("inner|inside|Mediatio", [0, 2263, 87, 68, 52]),
        ("inner|inside|Termination", [0, 2747, 27, 33, 74]),
        ("inner|closing|any", [0, 7166, 206, 395, 1039]),
        ("inner|closing|Body", [0, 6166, 171, 352, 948]),
        ("inner|closing|Tenor", [0, 161, 0, 22, 21]),
        ("inner|closing|Mediatio", [0, 398, 30, 14, 35]),
        ("inner|closing|Termination", [0, 441, 5, 7, 35]),
        ("inner|sole|any", [0, 60, 4, 12, 15]),
        ("inner|sole|Initium", [0, 41, 4, 10, 12]),
        ("inner|sole|Body", [0, 14, 0, 1, 2]),
        ("inner|sole|Tenor", [0, 3, 0, 0, 1]),
        ("inner|sole|Mediatio", [0, 0, 0, 1, 0]),
        ("inner|sole|Termination", [0, 2, 0, 0, 0]),
        ("last|opening|any", [0, 8825, 213, 574, 549]),
        ("last|opening|Initium", [0, 697, 67, 152, 109]),
        ("last|opening|Body", [0, 6824, 119, 357, 412]),
        ("last|opening|Tenor", [0, 299, 0, 40, 17]),
        ("last|opening|Mediatio", [0, 465, 20, 15, 6]),
        ("last|opening|Termination", [0, 540, 7, 10, 5]),
        ("last|inside|any", [0, 29916, 340, 1286, 1711]),
        ("last|inside|Body", [0, 25996, 284, 1185, 1618]),
        ("last|inside|Tenor", [0, 448, 0, 32, 34]),
        ("last|inside|Mediatio", [0, 1553, 38, 46, 28]),
        ("last|inside|Termination", [0, 1919, 18, 23, 31]),
        ("last|closing|any", [0, 0, 0, 0, 10161]),
        ("last|closing|Body", [0, 0, 0, 0, 9658]),
        ("last|closing|Tenor", [0, 0, 0, 0, 39]),
        ("last|closing|Mediatio", [0, 0, 0, 0, 195]),
        ("last|closing|Termination", [0, 0, 0, 0, 269]),
        ("last|sole|any", [0, 0, 0, 0, 1804]),
        ("last|sole|Initium", [0, 0, 0, 0, 35]),
        ("last|sole|Body", [0, 0, 0, 0, 1673]),
        ("last|sole|Tenor", [0, 0, 0, 0, 21]),
        ("last|sole|Mediatio", [0, 0, 0, 0, 42]),
        ("last|sole|Termination", [0, 0, 0, 0, 33]),
    ];

    private static readonly Dictionary<string, long[]> KindsByKey =
        WordKindCounts.ToDictionary(e => e.Key, e => e.Counts);

    /// <summary>The phrase types the plan's phrases carry, for the walker's contour (the words
    /// come from the plan, not from the type): the first an Intonation, the last a Cadential
    /// phrase, those between Progressive.</summary>
    public const PhraseTypeKind FirstType = PhraseTypeKind.Intonation;
    public const PhraseTypeKind InnerType = PhraseTypeKind.Progressive;
    public const PhraseTypeKind LastType = PhraseTypeKind.Cadential;

    /// <summary>One phrase of a drawn plan.</summary>
    public sealed record PlannedPhrase(PhraseTypeKind Type, ImmutableArray<MelodicSegmentKind> Words);

    /// <summary>The place and position keys a word of a plan is drawn by (D532); D517 third
    /// amendment: the phrase of an antiphon of one phrase is in the place "only".</summary>
    internal static (string Place, string Position) PlaceOf(int phrase, int phrases, int word, int words)
        => (phrases == 1 ? "only" : phrase == 0 ? "first" : phrase == phrases - 1 ? "last" : "inner",
            words == 1 ? "sole" : word == 0 ? "opening" : word == words - 1 ? "closing" : "inside");

    /// <summary>
    /// One antiphon's plan: the number of phrases drawn; each phrase's number of words drawn by
    /// its place; then, word by word in order, the antiphon's first word the opening word, its
    /// last word the closing word, and every other word's kind drawn from the corpus's kinds at
    /// its place given the kind of the word before it (D532). Each count and kind is drawn from
    /// the corpus's antiphons of <paramref name="mode"/> where its line there is not thin, else
    /// from every mode's (D532 first amendment); with no mode, every mode's throughout.
    /// D517 third amendment: with <paramref name="phrasesEndAtCadences"/> (null: the switch
    /// <see cref="AntiphonPlanOptions.PhrasesEndAtCadences"/>, on) the phrases are those the
    /// antiphons' cadence words end (<c>AntiphonPlan.Cadences.cs</c>), one phrase or more; off,
    /// the phrases between the marks written between notes, as below, two or more.
    /// D517 fourth amendment: with <paramref name="layoutFromARealAntiphon"/> (null: the switch
    /// <see cref="AntiphonPlanOptions.LayoutFromARealAntiphon"/>, on) the phrases ending at
    /// cadences and their numbers of words are one real antiphon's of the mode, taken together
    /// (<c>AntiphonPlan.Layouts.cs</c>); off, each drawn on its own, as the third amendment built it.
    /// </summary>
    public static IReadOnlyList<PlannedPhrase> Draw(Random rng, int? mode = null, bool? phrasesEndAtCadences = null,
        bool? layoutFromARealAntiphon = null)
    {
        ArgumentNullException.ThrowIfNull(rng);
        // D517 third amendment: the phrases end at the antiphons' cadences (AntiphonPlan.Cadences.cs).
        if (phrasesEndAtCadences ?? AntiphonPlanOptions.Current.PhrasesEndAtCadences)
            return DrawEndingAtCadences(rng, mode, layoutFromARealAntiphon);
        int phrases = 2 + DrawIndex(LineOfMode(PhraseCountsByMode, mode, PhraseCounts), rng);
        var counts = new int[phrases];
        for (int q = 0; q < phrases; q++)
            counts[q] = 1 + DrawIndex(
                q == 0 ? LineOfMode(FirstPhraseWordsByMode, mode, FirstPhraseWords)
                : q == phrases - 1 ? LineOfMode(LastPhraseWordsByMode, mode, LastPhraseWords)
                : LineOfMode(InnerPhraseWordsByMode, mode, InnerPhraseWords), rng);

        var lists = new List<List<MelodicSegmentKind>>(phrases);
        string before = "none";
        for (int q = 0; q < phrases; q++)
        {
            var words = new List<MelodicSegmentKind>(counts[q]);
            for (int i = 0; i < counts[q]; i++)
            {
                MelodicSegmentKind kind;
                if (q == 0 && i == 0) kind = MelodicSegmentKind.Initium;
                else if (q == phrases - 1 && i == counts[q] - 1) kind = MelodicSegmentKind.Termination;
                else
                {
                    var (place, position) = PlaceOf(q, phrases, i, counts[q]);
                    string key = $"{place}|{position}|{before}";
                    var line = KindLineOfMode(mode, key);
                    if (line is null && (!KindsByKey.TryGetValue(key, out line) || line.Sum() <= 0))
                        line = KindsByKey[$"{place}|{position}|any"];
                    kind = WordKinds[DrawIndex(line, rng)];
                }
                words.Add(kind);
                before = kind.ToString();
            }
            lists.Add(words);
        }

        return [.. lists.Select((words, q) => new PlannedPhrase(
            q == 0 ? FirstType : q == phrases - 1 ? LastType : InnerType, [.. words]))];
    }

    private static int DrawIndex(IReadOnlyList<long> counts, Random rng)
        => DrawIndex(counts.Select(c => (double)c).ToArray(), rng);

    private static int DrawIndex(IReadOnlyList<double> weights, Random rng)
    {
        double total = 0;
        foreach (var w in weights) total += w;
        double u = rng.NextDouble() * total, c = 0;
        for (int i = 0; i < weights.Count; i++)
        {
            c += weights[i];
            if (u < c) return i;
        }
        return weights.Count - 1;
    }
}
