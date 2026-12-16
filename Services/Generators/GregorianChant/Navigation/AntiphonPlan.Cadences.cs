using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant.Navigation;

/// <summary>[DESIGNER] switch of D517's third amendment; process-ambient like
/// <see cref="Structure.Morphology.Profile.WordRegisterOptions.Current"/>.</summary>
public sealed record AntiphonPlanOptions
{
    public static AntiphonPlanOptions Default { get; } = new();
    public static AntiphonPlanOptions Current { get; set; } = Default;

    /// <summary>D517 third amendment: an antiphon's phrase ends with each cadence word inside it —
    /// a closing cadence (on the final) or a medial cadence (on the reciting tone) — and the plan is
    /// drawn from the antiphons' phrases so read (one phrase or more). Default true; false = the
    /// phrases between the marks written between notes, mostly the manuscripts' staff-line ends
    /// (two phrases or more), as before.</summary>
    public bool PhrasesEndAtCadences { get; init; } = true;

    /// <summary>D517 fourth amendment: the number of phrases and each phrase's number of words
    /// are taken together from one of the folder's antiphons of the mode
    /// (<c>AntiphonPlan.Layouts.cs</c>). Default true; false = the number of phrases drawn, then
    /// each phrase's number of words on its own by its place, as the third amendment built it.
    /// Read only with <see cref="PhrasesEndAtCadences"/> on.</summary>
    public bool LayoutFromARealAntiphon { get; init; } = true;
}

/// <summary>
/// D517 THIRD AMENDMENT (2026-12-02, his "1, build it" to the phrase trial): AN ANTIPHON'S PHRASE
/// ENDS WITH EACH CADENCE WORD INSIDE IT, a closing cadence word (a cadence landing on the final,
/// the classifier's interior Termination) or a medial cadence word (landing on the reciting tone,
/// Mediatio); the antiphon's last phrase ends with its last word. An antiphon with no cadence word
/// inside it is one phrase. The tables below are the folder's antiphons so read (the population of
/// the tables in <c>AntiphonPlan.cs</c>, 15,079 antiphons), counted as those are: the number of
/// phrases (1 to <see cref="CadenceMaxPhrases"/>; antiphons of more phrases left out of that table
/// only), each phrase's number of words by its place — the only phrase, the first, an inner, the
/// last (1 to <see cref="CadenceMaxPhraseWords"/>; longer phrases left out of that table only) —
/// and each word's kind by place, position and the kind of the word before, pooled and by mode.
/// <c>AntiphonPlanTests</c> measures them again when the corpus folder is present.
/// <para>Measured in the trial (2026-12-01, the Profile, 720 suites a mode): words an antiphon
/// 12.35 against the antiphons' 12.58 (the staff-line phrases 13.68); with D512's first amendment
/// and D294's hundred-and-fifth amendment every pitch's share off the antiphons', mean of the eight
/// modes, 3.14 with the Profile tab's switches off (before 3.41) and 2.74 with its range switch on
/// (before 2.77).</para>
/// </summary>
public static partial class AntiphonPlan
{
    public const int CadenceMaxPhrases = 8;
    public const int CadenceMaxPhraseWords = 40;

    /// <summary>Antiphons by their number of phrases, 1 to <see cref="CadenceMaxPhrases"/>.</summary>
    internal static readonly long[] CadencePhraseCounts =
    [
        5168, 4706, 2895, 1282, 556, 276, 84, 48,
    ];

    /// <summary>The same by mode (lines, modes 1 to 8).</summary>
    internal static readonly long[][] CadencePhraseCountsByMode =
    [
        [1296, 1136, 598, 280, 121, 81, 26, 14], // mode 1
        [263, 366, 240, 101, 78, 16, 4, 4], // mode 2
        [590, 287, 64, 20, 7, 2, 2, 0], // mode 3
        [546, 499, 227, 116, 42, 21, 8, 7], // mode 4
        [106, 135, 160, 87, 45, 18, 5, 3], // mode 5
        [224, 79, 252, 87, 33, 19, 6, 6], // mode 6
        [892, 760, 393, 145, 57, 23, 10, 4], // mode 7
        [1251, 1444, 961, 446, 173, 96, 23, 10], // mode 8
    ];

    /// <summary>Antiphons of one phrase by their number of words, 1 to
    /// <see cref="CadenceMaxPhraseWords"/>.</summary>
    internal static readonly long[] CadenceOnlyPhraseWords =
    [
        0, 103, 394, 481, 413, 348, 448, 492, 465, 506, 451, 323, 181, 140, 72, 94, 77, 37, 37, 18, 19, 17, 14, 7, 13, 2, 5, 1, 1, 5, 1, 1, 0, 0, 0, 0, 0, 0, 0, 1,
    ];

    internal static readonly long[][] CadenceOnlyPhraseWordsByMode =
    [
        [0, 9, 96, 115, 116, 80, 90, 107, 112, 150, 96, 86, 56, 40, 23, 35, 28, 13, 10, 3, 9, 6, 1, 2, 4, 2, 3, 0, 0, 2, 1, 1, 0, 0, 0, 0, 0, 0, 0, 0], // mode 1
        [0, 12, 16, 22, 10, 21, 67, 37, 22, 9, 12, 24, 5, 1, 0, 0, 3, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], // mode 2
        [0, 0, 0, 5, 26, 16, 34, 56, 94, 74, 63, 43, 28, 38, 20, 24, 12, 9, 12, 10, 3, 8, 5, 1, 3, 0, 1, 1, 1, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], // mode 3
        [0, 17, 69, 69, 34, 37, 37, 67, 68, 48, 27, 18, 11, 8, 4, 7, 7, 6, 3, 0, 0, 0, 1, 0, 6, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1], // mode 4
        [0, 0, 3, 20, 9, 22, 20, 1, 10, 2, 1, 9, 0, 1, 3, 0, 2, 2, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], // mode 5
        [0, 9, 48, 65, 49, 8, 7, 7, 2, 5, 6, 7, 2, 1, 3, 2, 0, 1, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], // mode 6
        [0, 1, 10, 15, 19, 42, 81, 128, 76, 141, 170, 84, 48, 20, 15, 16, 11, 3, 4, 0, 0, 2, 5, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], // mode 7
        [0, 55, 152, 170, 150, 122, 112, 89, 81, 77, 76, 52, 31, 31, 4, 10, 14, 2, 5, 5, 7, 1, 2, 3, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], // mode 8
    ];

    /// <summary>First phrases (of antiphons of two phrases or more) by their number of words.</summary>
    internal static readonly long[] CadenceFirstPhraseWords =
    [
        0, 4600, 1339, 964, 710, 561, 396, 310, 235, 197, 167, 81, 93, 68, 50, 44, 28, 22, 8, 6, 6, 8, 5, 2, 5, 1, 0, 2, 2, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0,
    ];

    internal static readonly long[][] CadenceFirstPhraseWordsByMode =
    [
        [0, 1109, 226, 180, 152, 127, 87, 106, 40, 67, 44, 15, 26, 30, 27, 15, 12, 7, 3, 0, 0, 3, 1, 1, 4, 1, 0, 1, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], // mode 1
        [0, 271, 113, 97, 85, 74, 66, 24, 14, 13, 15, 8, 10, 1, 7, 6, 1, 3, 0, 2, 0, 1, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], // mode 2
        [0, 83, 77, 49, 23, 14, 19, 14, 20, 11, 27, 13, 5, 1, 0, 6, 7, 5, 2, 0, 0, 2, 3, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0], // mode 3
        [0, 515, 107, 56, 59, 59, 41, 17, 16, 14, 13, 6, 8, 9, 1, 4, 0, 2, 1, 0, 1, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], // mode 4
        [0, 153, 124, 55, 38, 18, 17, 15, 8, 4, 8, 2, 5, 2, 0, 2, 1, 2, 1, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], // mode 5
        [0, 324, 35, 31, 28, 12, 15, 14, 5, 6, 7, 2, 0, 1, 1, 1, 0, 2, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], // mode 6
        [0, 496, 278, 165, 115, 86, 36, 57, 48, 42, 23, 13, 18, 6, 7, 1, 2, 1, 0, 0, 3, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], // mode 7
        [0, 1649, 379, 331, 210, 171, 115, 63, 84, 40, 30, 22, 21, 18, 7, 9, 5, 0, 0, 2, 2, 1, 1, 1, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], // mode 8
    ];

    /// <summary>Phrases between the first and the last by their number of words.</summary>
    internal static readonly long[] CadenceInnerPhraseWords =
    [
        670, 1649, 1760, 1439, 1034, 755, 546, 411, 296, 220, 176, 133, 118, 79, 48, 50, 29, 17, 18, 9, 8, 6, 8, 3, 6, 2, 1, 1, 2, 3, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0,
    ];

    internal static readonly long[][] CadenceInnerPhraseWordsByMode =
    [
        [176, 403, 390, 288, 270, 201, 118, 101, 87, 58, 64, 33, 35, 27, 12, 16, 8, 7, 3, 3, 4, 3, 6, 0, 3, 2, 1, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], // mode 1
        [45, 151, 169, 111, 90, 65, 64, 31, 28, 6, 16, 7, 7, 2, 2, 2, 2, 1, 2, 0, 1, 1, 1, 1, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0], // mode 2
        [3, 15, 16, 27, 10, 12, 5, 9, 14, 5, 4, 7, 1, 3, 1, 4, 1, 2, 4, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], // mode 3
        [61, 157, 133, 126, 76, 65, 45, 45, 36, 20, 21, 18, 19, 9, 7, 3, 2, 1, 2, 2, 0, 0, 0, 1, 1, 0, 0, 1, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], // mode 4
        [63, 118, 144, 85, 65, 33, 36, 19, 13, 13, 14, 4, 8, 1, 1, 0, 2, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], // mode 5
        [34, 101, 132, 158, 106, 43, 27, 26, 20, 16, 8, 3, 6, 3, 3, 3, 0, 0, 1, 0, 0, 0, 0, 1, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], // mode 6
        [66, 212, 183, 180, 90, 81, 58, 32, 27, 32, 14, 19, 12, 16, 11, 10, 8, 1, 3, 0, 2, 1, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], // mode 7
        [222, 492, 593, 464, 327, 255, 193, 148, 71, 70, 35, 42, 30, 18, 11, 12, 6, 5, 3, 3, 1, 1, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], // mode 8
    ];

    /// <summary>Last phrases (of antiphons of two phrases or more) by their number of words.</summary>
    internal static readonly long[] CadenceLastPhraseWords =
    [
        676, 1358, 1439, 1163, 984, 937, 760, 635, 541, 358, 243, 225, 162, 91, 103, 50, 44, 28, 26, 21, 14, 22, 8, 7, 3, 3, 1, 3, 0, 1, 3, 0, 2, 0, 0, 0, 0, 0, 0, 0,
    ];

    internal static readonly long[][] CadenceLastPhraseWordsByMode =
    [
        [128, 262, 294, 276, 254, 202, 167, 158, 119, 86, 81, 67, 56, 35, 24, 25, 9, 4, 7, 9, 3, 9, 1, 5, 2, 2, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], // mode 1
        [87, 162, 157, 101, 71, 75, 50, 30, 17, 21, 10, 11, 5, 1, 5, 2, 1, 1, 0, 2, 0, 3, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], // mode 2
        [6, 19, 35, 37, 29, 32, 30, 31, 38, 25, 12, 18, 5, 5, 22, 6, 9, 7, 5, 1, 2, 1, 3, 1, 0, 0, 0, 0, 0, 0, 3, 0, 0, 0, 0, 0, 0, 0, 0, 0], // mode 3
        [57, 110, 121, 95, 93, 79, 91, 89, 66, 34, 19, 9, 16, 13, 12, 5, 5, 3, 2, 2, 2, 4, 0, 0, 1, 0, 1, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], // mode 4
        [47, 84, 80, 61, 51, 33, 21, 23, 18, 13, 9, 4, 2, 6, 3, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], // mode 5
        [175, 75, 51, 34, 36, 20, 20, 13, 20, 9, 4, 6, 7, 3, 3, 1, 0, 0, 2, 3, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 2, 0, 0, 0, 0, 0, 0, 0], // mode 6
        [53, 146, 116, 166, 191, 173, 142, 116, 86, 42, 48, 50, 27, 8, 8, 4, 5, 5, 1, 2, 4, 1, 1, 0, 0, 1, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], // mode 7
        [123, 500, 585, 393, 259, 323, 239, 175, 177, 128, 60, 60, 44, 20, 26, 7, 13, 8, 9, 2, 3, 4, 3, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], // mode 8
    ];

    /// <summary>Words by kind (columns as <see cref="WordKinds"/>), keyed "place|position|kind of
    /// the word before", place only / first / inner / last (<see cref="PlaceOf"/>).</summary>
    internal static readonly (string Key, long[] Counts)[] CadenceWordKindCounts =
    [
        ("first|closing|Body", [0, 0, 0, 2396, 2582]),
        ("first|closing|Initium", [0, 0, 0, 2147, 2453]),
        ("first|closing|Tenor", [0, 0, 0, 233, 100]),
        ("first|closing|any", [0, 0, 0, 4776, 5135]),
        ("first|inside|Body", [0, 15135, 520, 0, 0]),
        ("first|inside|Initium", [0, 4629, 682, 0, 0]),
        ("first|inside|Tenor", [0, 869, 0, 0, 0]),
        ("first|inside|any", [0, 20633, 1202, 0, 0]),
        ("first|opening|any", [9911, 0, 0, 0, 0]),
        ("first|opening|none", [9911, 0, 0, 0, 0]),
        ("inner|closing|Body", [0, 0, 0, 3824, 4700]),
        ("inner|closing|Tenor", [0, 0, 0, 206, 101]),
        ("inner|closing|any", [0, 0, 0, 4030, 4801]),
        ("inner|inside|Body", [0, 27152, 676, 0, 0]),
        ("inner|inside|Tenor", [0, 658, 0, 0, 0]),
        ("inner|inside|any", [0, 27810, 676, 0, 0]),
        ("inner|opening|Mediatio", [0, 3824, 216, 0, 0]),
        ("inner|opening|Termination", [0, 4718, 73, 0, 0]),
        ("inner|opening|any", [0, 8542, 289, 0, 0]),
        ("inner|sole|Mediatio", [0, 0, 0, 212, 162]),
        ("inner|sole|Termination", [0, 0, 0, 102, 194]),
        ("inner|sole|any", [0, 0, 0, 314, 356]),
        ("last|closing|Body", [0, 0, 0, 0, 9169]),
        ("last|closing|Tenor", [0, 0, 0, 0, 66]),
        ("last|closing|any", [0, 0, 0, 0, 9235]),
        ("last|inside|Body", [0, 36139, 581, 0, 0]),
        ("last|inside|Tenor", [0, 733, 0, 0, 0]),
        ("last|inside|any", [0, 36872, 581, 0, 0]),
        ("last|opening|Mediatio", [0, 4212, 175, 0, 0]),
        ("last|opening|Termination", [0, 4805, 43, 0, 0]),
        ("last|opening|any", [0, 9017, 218, 0, 0]),
        ("last|sole|Mediatio", [0, 0, 0, 0, 319]),
        ("last|sole|Termination", [0, 0, 0, 0, 357]),
        ("last|sole|any", [0, 0, 0, 0, 676]),
        ("only|closing|Body", [0, 0, 0, 0, 5035]),
        ("only|closing|Initium", [0, 0, 0, 0, 103]),
        ("only|closing|Tenor", [0, 0, 0, 0, 30]),
        ("only|closing|any", [0, 0, 0, 0, 5168]),
        ("only|inside|Body", [0, 27643, 538, 0, 0]),
        ("only|inside|Initium", [0, 4472, 593, 0, 0]),
        ("only|inside|Tenor", [0, 1101, 0, 0, 0]),
        ("only|inside|any", [0, 33216, 1131, 0, 0]),
        ("only|opening|any", [5168, 0, 0, 0, 0]),
        ("only|opening|none", [5168, 0, 0, 0, 0]),
    ];

    internal static readonly (int Mode, string Key, long[] Counts)[] CadenceWordKindCountsByMode =
    [
        (1, "first|closing|Body", [0, 0, 0, 566, 576]),
        (1, "first|closing|Initium", [0, 0, 0, 698, 411]),
        (1, "first|closing|Tenor", [0, 0, 0, 33, 2]),
        (1, "first|closing|any", [0, 0, 0, 1297, 989]),
        (1, "first|inside|Body", [0, 4309, 84, 0, 0]),
        (1, "first|inside|Initium", [0, 964, 213, 0, 0]),
        (1, "first|inside|Tenor", [0, 262, 0, 0, 0]),
        (1, "first|inside|any", [0, 5535, 297, 0, 0]),
        (1, "first|opening|any", [2286, 0, 0, 0, 0]),
        (1, "first|opening|none", [2286, 0, 0, 0, 0]),
        (1, "inner|closing|Body", [0, 0, 0, 971, 1120]),
        (1, "inner|closing|Tenor", [0, 0, 0, 48, 6]),
        (1, "inner|closing|any", [0, 0, 0, 1019, 1126]),
        (1, "inner|inside|Body", [0, 7330, 144, 0, 0]),
        (1, "inner|inside|Tenor", [0, 178, 0, 0, 0]),
        (1, "inner|inside|any", [0, 7508, 144, 0, 0]),
        (1, "inner|opening|Mediatio", [0, 1109, 76, 0, 0]),
        (1, "inner|opening|Termination", [0, 948, 12, 0, 0]),
        (1, "inner|opening|any", [0, 2057, 88, 0, 0]),
        (1, "inner|sole|Mediatio", [0, 0, 0, 42, 51]),
        (1, "inner|sole|Termination", [0, 0, 0, 32, 51]),
        (1, "inner|sole|any", [0, 0, 0, 74, 102]),
        (1, "last|closing|Body", [0, 0, 0, 0, 2158]),
        (1, "last|closing|any", [0, 0, 0, 0, 2158]),
        (1, "last|inside|Body", [0, 9585, 80, 0, 0]),
        (1, "last|inside|Tenor", [0, 122, 0, 0, 0]),
        (1, "last|inside|any", [0, 9707, 80, 0, 0]),
        (1, "last|opening|Mediatio", [0, 1037, 40, 0, 0]),
        (1, "last|opening|Termination", [0, 1079, 2, 0, 0]),
        (1, "last|opening|any", [0, 2116, 42, 0, 0]),
        (1, "last|sole|Mediatio", [0, 0, 0, 0, 35]),
        (1, "last|sole|Termination", [0, 0, 0, 0, 93]),
        (1, "last|sole|any", [0, 0, 0, 0, 128]),
        (1, "only|closing|Body", [0, 0, 0, 0, 1286]),
        (1, "only|closing|Initium", [0, 0, 0, 0, 9]),
        (1, "only|closing|Tenor", [0, 0, 0, 0, 1]),
        (1, "only|closing|any", [0, 0, 0, 0, 1296]),
        (1, "only|inside|Body", [0, 7641, 77, 0, 0]),
        (1, "only|inside|Initium", [0, 1151, 136, 0, 0]),
        (1, "only|inside|Tenor", [0, 212, 0, 0, 0]),
        (1, "only|inside|any", [0, 9004, 213, 0, 0]),
        (1, "only|opening|any", [1296, 0, 0, 0, 0]),
        (1, "only|opening|none", [1296, 0, 0, 0, 0]),
        (2, "first|closing|Body", [0, 0, 0, 211, 324]),
        (2, "first|closing|Initium", [0, 0, 0, 60, 211]),
        (2, "first|closing|Tenor", [0, 0, 0, 2, 4]),
        (2, "first|closing|any", [0, 0, 0, 273, 539]),
        (2, "first|inside|Body", [0, 1583, 30, 0, 0]),
        (2, "first|inside|Initium", [0, 531, 10, 0, 0]),
        (2, "first|inside|Tenor", [0, 34, 0, 0, 0]),
        (2, "first|inside|any", [0, 2148, 40, 0, 0]),
        (2, "first|opening|any", [812, 0, 0, 0, 0]),
        (2, "first|opening|none", [812, 0, 0, 0, 0]),
        (2, "inner|closing|Body", [0, 0, 0, 233, 488]),
        (2, "inner|closing|Tenor", [0, 0, 0, 17, 25]),
        (2, "inner|closing|any", [0, 0, 0, 250, 513]),
        (2, "inner|inside|Body", [0, 2191, 69, 0, 0]),
        (2, "inner|inside|Tenor", [0, 44, 0, 0, 0]),
        (2, "inner|inside|any", [0, 2235, 69, 0, 0]),
        (2, "inner|opening|Mediatio", [0, 226, 3, 0, 0]),
        (2, "inner|opening|Termination", [0, 520, 14, 0, 0]),
        (2, "inner|opening|any", [0, 746, 17, 0, 0]),
        (2, "inner|sole|Mediatio", [0, 0, 0, 1, 16]),
        (2, "inner|sole|Termination", [0, 0, 0, 9, 19]),
        (2, "inner|sole|any", [0, 0, 0, 10, 35]),
        (2, "last|closing|Body", [0, 0, 0, 0, 705]),
        (2, "last|closing|Tenor", [0, 0, 0, 0, 20]),
        (2, "last|closing|any", [0, 0, 0, 0, 725]),
        (2, "last|inside|Body", [0, 1961, 48, 0, 0]),
        (2, "last|inside|Tenor", [0, 67, 0, 0, 0]),
        (2, "last|inside|any", [0, 2028, 48, 0, 0]),
        (2, "last|opening|Mediatio", [0, 236, 14, 0, 0]),
        (2, "last|opening|Termination", [0, 450, 25, 0, 0]),
        (2, "last|opening|any", [0, 686, 39, 0, 0]),
        (2, "last|sole|Mediatio", [0, 0, 0, 0, 37]),
        (2, "last|sole|Termination", [0, 0, 0, 0, 50]),
        (2, "last|sole|any", [0, 0, 0, 0, 87]),
        (2, "only|closing|Body", [0, 0, 0, 0, 247]),
        (2, "only|closing|Initium", [0, 0, 0, 0, 12]),
        (2, "only|closing|Tenor", [0, 0, 0, 0, 4]),
        (2, "only|closing|any", [0, 0, 0, 0, 263]),
        (2, "only|inside|Body", [0, 1132, 38, 0, 0]),
        (2, "only|inside|Initium", [0, 245, 6, 0, 0]),
        (2, "only|inside|Tenor", [0, 40, 0, 0, 0]),
        (2, "only|inside|any", [0, 1417, 44, 0, 0]),
        (2, "only|opening|any", [263, 0, 0, 0, 0]),
        (2, "only|opening|none", [263, 0, 0, 0, 0]),
        (3, "first|closing|Body", [0, 0, 0, 200, 87]),
        (3, "first|closing|Initium", [0, 0, 0, 78, 5]),
        (3, "first|closing|Tenor", [0, 0, 0, 12, 0]),
        (3, "first|closing|any", [0, 0, 0, 290, 92]),
        (3, "first|inside|Body", [0, 1216, 26, 0, 0]),
        (3, "first|inside|Initium", [0, 270, 29, 0, 0]),
        (3, "first|inside|Tenor", [0, 43, 0, 0, 0]),
        (3, "first|inside|any", [0, 1529, 55, 0, 0]),
        (3, "first|opening|any", [382, 0, 0, 0, 0]),
        (3, "first|opening|none", [382, 0, 0, 0, 0]),
        (3, "inner|closing|Body", [0, 0, 0, 71, 66]),
        (3, "inner|closing|Tenor", [0, 0, 0, 3, 0]),
        (3, "inner|closing|any", [0, 0, 0, 74, 66]),
        (3, "inner|inside|Body", [0, 684, 10, 0, 0]),
        (3, "inner|inside|Tenor", [0, 8, 0, 0, 0]),
        (3, "inner|inside|any", [0, 692, 10, 0, 0]),
        (3, "inner|opening|Mediatio", [0, 93, 1, 0, 0]),
        (3, "inner|opening|Termination", [0, 46, 0, 0, 0]),
        (3, "inner|opening|any", [0, 139, 1, 0, 0]),
        (3, "inner|sole|Termination", [0, 0, 0, 0, 3]),
        (3, "inner|sole|any", [0, 0, 0, 0, 3]),
        (3, "last|closing|Body", [0, 0, 0, 0, 376]),
        (3, "last|closing|any", [0, 0, 0, 0, 376]),
        (3, "last|inside|Body", [0, 2427, 22, 0, 0]),
        (3, "last|inside|Tenor", [0, 30, 0, 0, 0]),
        (3, "last|inside|any", [0, 2457, 22, 0, 0]),
        (3, "last|opening|Mediatio", [0, 260, 7, 0, 0]),
        (3, "last|opening|Termination", [0, 108, 1, 0, 0]),
        (3, "last|opening|any", [0, 368, 8, 0, 0]),
        (3, "last|sole|Mediatio", [0, 0, 0, 0, 3]),
        (3, "last|sole|Termination", [0, 0, 0, 0, 3]),
        (3, "last|sole|any", [0, 0, 0, 0, 6]),
        (3, "only|closing|Body", [0, 0, 0, 0, 590]),
        (3, "only|closing|any", [0, 0, 0, 0, 590]),
        (3, "only|inside|Body", [0, 4697, 65, 0, 0]),
        (3, "only|inside|Initium", [0, 445, 145, 0, 0]),
        (3, "only|inside|Tenor", [0, 210, 0, 0, 0]),
        (3, "only|inside|any", [0, 5352, 210, 0, 0]),
        (3, "only|opening|any", [590, 0, 0, 0, 0]),
        (3, "only|opening|none", [590, 0, 0, 0, 0]),
        (4, "first|closing|Body", [0, 0, 0, 150, 249]),
        (4, "first|closing|Initium", [0, 0, 0, 258, 257]),
        (4, "first|closing|Tenor", [0, 0, 0, 8, 8]),
        (4, "first|closing|any", [0, 0, 0, 416, 514]),
        (4, "first|inside|Body", [0, 1183, 43, 0, 0]),
        (4, "first|inside|Initium", [0, 390, 25, 0, 0]),
        (4, "first|inside|Tenor", [0, 52, 0, 0, 0]),
        (4, "first|inside|any", [0, 1625, 68, 0, 0]),
        (4, "first|opening|any", [930, 0, 0, 0, 0]),
        (4, "first|opening|none", [930, 0, 0, 0, 0]),
        (4, "inner|closing|Body", [0, 0, 0, 295, 484]),
        (4, "inner|closing|Tenor", [0, 0, 0, 11, 3]),
        (4, "inner|closing|any", [0, 0, 0, 306, 487]),
        (4, "inner|inside|Body", [0, 2787, 46, 0, 0]),
        (4, "inner|inside|Tenor", [0, 52, 0, 0, 0]),
        (4, "inner|inside|any", [0, 2839, 46, 0, 0]),
        (4, "inner|opening|Mediatio", [0, 293, 18, 0, 0]),
        (4, "inner|opening|Termination", [0, 480, 2, 0, 0]),
        (4, "inner|opening|any", [0, 773, 20, 0, 0]),
        (4, "inner|sole|Mediatio", [0, 0, 0, 8, 18]),
        (4, "inner|sole|Termination", [0, 0, 0, 5, 30]),
        (4, "inner|sole|any", [0, 0, 0, 13, 48]),
        (4, "last|closing|Body", [0, 0, 0, 0, 872]),
        (4, "last|closing|Tenor", [0, 0, 0, 0, 1]),
        (4, "last|closing|any", [0, 0, 0, 0, 873]),
        (4, "last|inside|Body", [0, 3696, 56, 0, 0]),
        (4, "last|inside|Tenor", [0, 81, 0, 0, 0]),
        (4, "last|inside|any", [0, 3777, 56, 0, 0]),
        (4, "last|opening|Mediatio", [0, 350, 23, 0, 0]),
        (4, "last|opening|Termination", [0, 497, 3, 0, 0]),
        (4, "last|opening|any", [0, 847, 26, 0, 0]),
        (4, "last|sole|Mediatio", [0, 0, 0, 0, 25]),
        (4, "last|sole|Termination", [0, 0, 0, 0, 32]),
        (4, "last|sole|any", [0, 0, 0, 0, 57]),
        (4, "only|closing|Body", [0, 0, 0, 0, 527]),
        (4, "only|closing|Initium", [0, 0, 0, 0, 17]),
        (4, "only|closing|Tenor", [0, 0, 0, 0, 2]),
        (4, "only|closing|any", [0, 0, 0, 0, 546]),
        (4, "only|inside|Body", [0, 2510, 48, 0, 0]),
        (4, "only|inside|Initium", [0, 494, 35, 0, 0]),
        (4, "only|inside|Tenor", [0, 81, 0, 0, 0]),
        (4, "only|inside|any", [0, 3085, 83, 0, 0]),
        (4, "only|opening|any", [546, 0, 0, 0, 0]),
        (4, "only|opening|none", [546, 0, 0, 0, 0]),
        (5, "first|closing|Body", [0, 0, 0, 168, 121]),
        (5, "first|closing|Initium", [0, 0, 0, 135, 18]),
        (5, "first|closing|Tenor", [0, 0, 0, 15, 0]),
        (5, "first|closing|any", [0, 0, 0, 318, 139]),
        (5, "first|inside|Body", [0, 555, 47, 0, 0]),
        (5, "first|inside|Initium", [0, 260, 44, 0, 0]),
        (5, "first|inside|Tenor", [0, 76, 0, 0, 0]),
        (5, "first|inside|any", [0, 891, 91, 0, 0]),
        (5, "first|opening|any", [457, 0, 0, 0, 0]),
        (5, "first|opening|none", [457, 0, 0, 0, 0]),
        (5, "inner|closing|Body", [0, 0, 0, 326, 208]),
        (5, "inner|closing|Tenor", [0, 0, 0, 19, 4]),
        (5, "inner|closing|any", [0, 0, 0, 345, 212]),
        (5, "inner|inside|Body", [0, 1341, 57, 0, 0]),
        (5, "inner|inside|Tenor", [0, 59, 0, 0, 0]),
        (5, "inner|inside|any", [0, 1400, 57, 0, 0]),
        (5, "inner|opening|Mediatio", [0, 384, 21, 0, 0]),
        (5, "inner|opening|Termination", [0, 148, 4, 0, 0]),
        (5, "inner|opening|any", [0, 532, 25, 0, 0]),
        (5, "inner|sole|Mediatio", [0, 0, 0, 32, 11]),
        (5, "inner|sole|Termination", [0, 0, 0, 4, 16]),
        (5, "inner|sole|any", [0, 0, 0, 36, 27]),
        (5, "last|closing|Body", [0, 0, 0, 0, 381]),
        (5, "last|closing|Tenor", [0, 0, 0, 0, 29]),
        (5, "last|closing|any", [0, 0, 0, 0, 410]),
        (5, "last|inside|Body", [0, 1156, 53, 0, 0]),
        (5, "last|inside|Tenor", [0, 35, 0, 0, 0]),
        (5, "last|inside|any", [0, 1191, 53, 0, 0]),
        (5, "last|opening|Mediatio", [0, 226, 11, 0, 0]),
        (5, "last|opening|Termination", [0, 173, 0, 0, 0]),
        (5, "last|opening|any", [0, 399, 11, 0, 0]),
        (5, "last|sole|Mediatio", [0, 0, 0, 0, 14]),
        (5, "last|sole|Termination", [0, 0, 0, 0, 33]),
        (5, "last|sole|any", [0, 0, 0, 0, 47]),
        (5, "only|closing|Body", [0, 0, 0, 0, 100]),
        (5, "only|closing|Tenor", [0, 0, 0, 0, 6]),
        (5, "only|closing|any", [0, 0, 0, 0, 106]),
        (5, "only|inside|Body", [0, 423, 15, 0, 0]),
        (5, "only|inside|Initium", [0, 80, 26, 0, 0]),
        (5, "only|inside|Tenor", [0, 35, 0, 0, 0]),
        (5, "only|inside|any", [0, 538, 41, 0, 0]),
        (5, "only|opening|any", [106, 0, 0, 0, 0]),
        (5, "only|opening|none", [106, 0, 0, 0, 0]),
        (6, "first|closing|Body", [0, 0, 0, 75, 83]),
        (6, "first|closing|Initium", [0, 0, 0, 202, 122]),
        (6, "first|closing|Tenor", [0, 0, 0, 0, 3]),
        (6, "first|closing|any", [0, 0, 0, 277, 208]),
        (6, "first|inside|Body", [0, 472, 1, 0, 0]),
        (6, "first|inside|Initium", [0, 151, 10, 0, 0]),
        (6, "first|inside|Tenor", [0, 8, 0, 0, 0]),
        (6, "first|inside|any", [0, 631, 11, 0, 0]),
        (6, "first|opening|any", [485, 0, 0, 0, 0]),
        (6, "first|opening|none", [485, 0, 0, 0, 0]),
        (6, "inner|closing|Body", [0, 0, 0, 358, 288]),
        (6, "inner|closing|Tenor", [0, 0, 0, 5, 7]),
        (6, "inner|closing|any", [0, 0, 0, 363, 295]),
        (6, "inner|inside|Body", [0, 1815, 19, 0, 0]),
        (6, "inner|inside|Tenor", [0, 10, 0, 0, 0]),
        (6, "inner|inside|any", [0, 1825, 19, 0, 0]),
        (6, "inner|opening|Mediatio", [0, 362, 1, 0, 0]),
        (6, "inner|opening|Termination", [0, 293, 2, 0, 0]),
        (6, "inner|opening|any", [0, 655, 3, 0, 0]),
        (6, "inner|sole|Mediatio", [0, 0, 0, 7, 11]),
        (6, "inner|sole|Termination", [0, 0, 0, 3, 13]),
        (6, "inner|sole|any", [0, 0, 0, 10, 24]),
        (6, "last|closing|Body", [0, 0, 0, 0, 308]),
        (6, "last|closing|Tenor", [0, 0, 0, 0, 2]),
        (6, "last|closing|any", [0, 0, 0, 0, 310]),
        (6, "last|inside|Body", [0, 1119, 8, 0, 0]),
        (6, "last|inside|Tenor", [0, 8, 0, 0, 0]),
        (6, "last|inside|any", [0, 1127, 8, 0, 0]),
        (6, "last|opening|Mediatio", [0, 113, 1, 0, 0]),
        (6, "last|opening|Termination", [0, 195, 1, 0, 0]),
        (6, "last|opening|any", [0, 308, 2, 0, 0]),
        (6, "last|sole|Mediatio", [0, 0, 0, 0, 155]),
        (6, "last|sole|Termination", [0, 0, 0, 0, 20]),
        (6, "last|sole|any", [0, 0, 0, 0, 175]),
        (6, "only|closing|Body", [0, 0, 0, 0, 215]),
        (6, "only|closing|Initium", [0, 0, 0, 0, 9]),
        (6, "only|closing|any", [0, 0, 0, 0, 224]),
        (6, "only|inside|Body", [0, 546, 1, 0, 0]),
        (6, "only|inside|Initium", [0, 215, 0, 0, 0]),
        (6, "only|inside|Tenor", [0, 1, 0, 0, 0]),
        (6, "only|inside|any", [0, 762, 1, 0, 0]),
        (6, "only|opening|any", [224, 0, 0, 0, 0]),
        (6, "only|opening|none", [224, 0, 0, 0, 0]),
        (7, "first|closing|Body", [0, 0, 0, 528, 243]),
        (7, "first|closing|Initium", [0, 0, 0, 466, 30]),
        (7, "first|closing|Tenor", [0, 0, 0, 117, 13]),
        (7, "first|closing|any", [0, 0, 0, 1111, 286]),
        (7, "first|inside|Body", [0, 2073, 138, 0, 0]),
        (7, "first|inside|Initium", [0, 715, 186, 0, 0]),
        (7, "first|inside|Tenor", [0, 194, 0, 0, 0]),
        (7, "first|inside|any", [0, 2982, 324, 0, 0]),
        (7, "first|opening|any", [1397, 0, 0, 0, 0]),
        (7, "first|opening|none", [1397, 0, 0, 0, 0]),
        (7, "inner|closing|Body", [0, 0, 0, 621, 324]),
        (7, "inner|closing|Tenor", [0, 0, 0, 48, 1]),
        (7, "inner|closing|any", [0, 0, 0, 669, 325]),
        (7, "inner|inside|Body", [0, 3103, 87, 0, 0]),
        (7, "inner|inside|Tenor", [0, 93, 0, 0, 0]),
        (7, "inner|inside|any", [0, 3196, 87, 0, 0]),
        (7, "inner|opening|Mediatio", [0, 746, 54, 0, 0]),
        (7, "inner|opening|Termination", [0, 193, 1, 0, 0]),
        (7, "inner|opening|any", [0, 939, 55, 0, 0]),
        (7, "inner|sole|Mediatio", [0, 0, 0, 37, 24]),
        (7, "inner|sole|Termination", [0, 0, 0, 2, 3]),
        (7, "inner|sole|any", [0, 0, 0, 39, 27]),
        (7, "last|closing|Body", [0, 0, 0, 0, 1344]),
        (7, "last|closing|any", [0, 0, 0, 0, 1344]),
        (7, "last|inside|Body", [0, 5645, 109, 0, 0]),
        (7, "last|inside|Tenor", [0, 163, 0, 0, 0]),
        (7, "last|inside|any", [0, 5808, 109, 0, 0]),
        (7, "last|opening|Mediatio", [0, 896, 54, 0, 0]),
        (7, "last|opening|Termination", [0, 394, 0, 0, 0]),
        (7, "last|opening|any", [0, 1290, 54, 0, 0]),
        (7, "last|sole|Mediatio", [0, 0, 0, 0, 8]),
        (7, "last|sole|Termination", [0, 0, 0, 0, 45]),
        (7, "last|sole|any", [0, 0, 0, 0, 53]),
        (7, "only|closing|Body", [0, 0, 0, 0, 890]),
        (7, "only|closing|Initium", [0, 0, 0, 0, 1]),
        (7, "only|closing|Tenor", [0, 0, 0, 0, 1]),
        (7, "only|closing|any", [0, 0, 0, 0, 892]),
        (7, "only|inside|Body", [0, 5705, 183, 0, 0]),
        (7, "only|inside|Initium", [0, 749, 142, 0, 0]),
        (7, "only|inside|Tenor", [0, 324, 0, 0, 0]),
        (7, "only|inside|any", [0, 6778, 325, 0, 0]),
        (7, "only|opening|any", [892, 0, 0, 0, 0]),
        (7, "only|opening|none", [892, 0, 0, 0, 0]),
        (8, "first|closing|Body", [0, 0, 0, 498, 899]),
        (8, "first|closing|Initium", [0, 0, 0, 250, 1399]),
        (8, "first|closing|Tenor", [0, 0, 0, 46, 70]),
        (8, "first|closing|any", [0, 0, 0, 794, 2368]),
        (8, "first|inside|Body", [0, 3744, 151, 0, 0]),
        (8, "first|inside|Initium", [0, 1348, 165, 0, 0]),
        (8, "first|inside|Tenor", [0, 200, 0, 0, 0]),
        (8, "first|inside|any", [0, 5292, 316, 0, 0]),
        (8, "first|opening|any", [3162, 0, 0, 0, 0]),
        (8, "first|opening|none", [3162, 0, 0, 0, 0]),
        (8, "inner|closing|Body", [0, 0, 0, 949, 1722]),
        (8, "inner|closing|Tenor", [0, 0, 0, 55, 55]),
        (8, "inner|closing|any", [0, 0, 0, 1004, 1777]),
        (8, "inner|inside|Body", [0, 7901, 244, 0, 0]),
        (8, "inner|inside|Tenor", [0, 214, 0, 0, 0]),
        (8, "inner|inside|any", [0, 8115, 244, 0, 0]),
        (8, "inner|opening|Mediatio", [0, 611, 42, 0, 0]),
        (8, "inner|opening|Termination", [0, 2090, 38, 0, 0]),
        (8, "inner|opening|any", [0, 2701, 80, 0, 0]),
        (8, "inner|sole|Mediatio", [0, 0, 0, 85, 31]),
        (8, "inner|sole|Termination", [0, 0, 0, 47, 59]),
        (8, "inner|sole|any", [0, 0, 0, 132, 90]),
        (8, "last|closing|Body", [0, 0, 0, 0, 3025]),
        (8, "last|closing|Tenor", [0, 0, 0, 0, 14]),
        (8, "last|closing|any", [0, 0, 0, 0, 3039]),
        (8, "last|inside|Body", [0, 10550, 205, 0, 0]),
        (8, "last|inside|Tenor", [0, 227, 0, 0, 0]),
        (8, "last|inside|any", [0, 10777, 205, 0, 0]),
        (8, "last|opening|Mediatio", [0, 1094, 25, 0, 0]),
        (8, "last|opening|Termination", [0, 1909, 11, 0, 0]),
        (8, "last|opening|any", [0, 3003, 36, 0, 0]),
        (8, "last|sole|Mediatio", [0, 0, 0, 0, 42]),
        (8, "last|sole|Termination", [0, 0, 0, 0, 81]),
        (8, "last|sole|any", [0, 0, 0, 0, 123]),
        (8, "only|closing|Body", [0, 0, 0, 0, 1180]),
        (8, "only|closing|Initium", [0, 0, 0, 0, 55]),
        (8, "only|closing|Tenor", [0, 0, 0, 0, 16]),
        (8, "only|closing|any", [0, 0, 0, 0, 1251]),
        (8, "only|inside|Body", [0, 4989, 111, 0, 0]),
        (8, "only|inside|Initium", [0, 1093, 103, 0, 0]),
        (8, "only|inside|Tenor", [0, 198, 0, 0, 0]),
        (8, "only|inside|any", [0, 6280, 214, 0, 0]),
        (8, "only|opening|any", [1251, 0, 0, 0, 0]),
        (8, "only|opening|none", [1251, 0, 0, 0, 0]),
    ];

    private static readonly Dictionary<string, long[]> CadenceKindsByKey =
        CadenceWordKindCounts.ToDictionary(e => e.Key, e => e.Counts);

    private static readonly Dictionary<(int Mode, string Key), long[]> CadenceKindsByModeAndKey =
        CadenceWordKindCountsByMode.ToDictionary(e => (e.Mode, e.Key), e => e.Counts);

    /// <summary>D517 third amendment: the plan drawn from the antiphons' phrases as cadences end
    /// them — the number of phrases, each phrase's number of words by its place, then word by word
    /// the antiphon's first word the opening word, its last the closing word, every other word's
    /// kind by place, position and the word before; each from the mode's line where it holds
    /// <see cref="ThinLine"/> or more, else every mode's. The phrase types are by place, the last
    /// phrase's first: an antiphon of one phrase is a Cadential phrase.
    /// D517 fourth amendment: with <paramref name="layoutFromARealAntiphon"/> (null: the switch
    /// <see cref="AntiphonPlanOptions.LayoutFromARealAntiphon"/>, on) the number of phrases and
    /// each phrase's number of words are one real antiphon's of the mode, taken together
    /// (<c>AntiphonPlan.Layouts.cs</c>); the kinds are drawn as above.</summary>
    private static IReadOnlyList<PlannedPhrase> DrawEndingAtCadences(Random rng, int? mode, bool? layoutFromARealAntiphon = null)
    {
        int[] counts;
        if (layoutFromARealAntiphon ?? AntiphonPlanOptions.Current.LayoutFromARealAntiphon)
            counts = [.. LayoutTableOf(mode).Draw(rng)];
        else
        {
            counts = new int[1 + DrawIndex(LineOfMode(CadencePhraseCountsByMode, mode, CadencePhraseCounts), rng)];
            for (int q = 0; q < counts.Length; q++)
            {
                var (place, _) = PlaceOf(q, counts.Length, 0, 2);
                counts[q] = 1 + DrawIndex(place switch
                {
                    "only" => LineOfMode(CadenceOnlyPhraseWordsByMode, mode, CadenceOnlyPhraseWords),
                    "first" => LineOfMode(CadenceFirstPhraseWordsByMode, mode, CadenceFirstPhraseWords),
                    "last" => LineOfMode(CadenceLastPhraseWordsByMode, mode, CadenceLastPhraseWords),
                    _ => LineOfMode(CadenceInnerPhraseWordsByMode, mode, CadenceInnerPhraseWords),
                }, rng);
            }
        }
        int phrases = counts.Length;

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
                    long[]? line = mode is int m && CadenceKindsByModeAndKey.TryGetValue((m, key), out var ml) && ml.Sum() >= ThinLine ? ml : null;
                    if (line is null && (!CadenceKindsByKey.TryGetValue(key, out line) || line.Sum() <= 0))
                        CadenceKindsByKey.TryGetValue($"{place}|{position}|any", out line);
                    // a place the antiphons never fill (none is drawn from their tables) takes an ordinary word
                    kind = line is null || line.Sum() <= 0 ? MelodicSegmentKind.Body : WordKinds[DrawIndex(line, rng)];
                }
                words.Add(kind);
                before = kind.ToString();
            }
            lists.Add(words);
        }

        return [.. lists.Select((words, q) => new PlannedPhrase(
            q == phrases - 1 ? LastType : q == 0 ? FirstType : InnerType, [.. words]))];
    }
}
