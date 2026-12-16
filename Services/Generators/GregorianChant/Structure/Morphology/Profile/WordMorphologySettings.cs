using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;

/// <summary>
/// The LOW / TYPICAL / HIGH knobs of a counted field (D294 seventy-first and seventy-third
/// amendments): each a value of the field (a note count, a range in steps, an entry or exit
/// degree from its anchor). Null = the table's own measured value.
/// </summary>
public sealed record CountedFieldKnobs
{
    public int? Low { get; init; }
    public int? Typical { get; init; }
    public int? High { get; init; }
}

/// <summary>A per-share slider of the contour table (eighty-second amendment): one range
/// group (0 a step or less, 1 two or three steps, 2 four or more) and one contour class
/// (the measurement's label order), and the multiplier on its share (1 = as counted).</summary>
public sealed record ContourShareSetting(int RangeGroup, int Contour, double Multiplier);

/// <summary>A per-share slider of the apex-third table: one contour class, one third (0 early,
/// 1 middle, 2 late), and the multiplier on its share.</summary>
public sealed record ApexShareSetting(int Contour, int ApexThird, double Multiplier);

/// <summary>A per-cell slider of the move-after-move table (eighty-fourth amendment): one line
/// (the previous move, <c>WordShapeTableAccumulator.PreviousMoveLabels</c> order), one next
/// move in degrees, and the multiplier on its share.</summary>
public sealed record MoveCellSetting(int Line, int Move, double Multiplier);

/// <summary>A per-degree slider of the inner-notes table (eighty-fifth amendment): a degree
/// from the final and the multiplier on its share.</summary>
public sealed record InnerDegreeSetting(int Degree, double Multiplier);

/// <summary>
/// The knobs and sliders of the word-morphology profile for one word kind, or for all kinds
/// (D294 seventy-first to eighty-fifth amendments). Every field is optional: null means
/// "not set here" — on the suite, as counted; on a unit or phrase override, inherited.
/// A NAMED KNOB is a number, 0 = as counted; it multiplies the weight of each share by
/// e^(value × the share's feature), so +1 multiplies the favoured end by about 2.7 against
/// the neutral, and a positive value moves the table toward the FIRST-named end of the knob
/// (rising, arched, early, more repeats, wider leaps, up, turning back, toward the final,
/// toward the reciting tone, higher, narrower). Every knob and slider RE-WEIGHTS: a value
/// the table does not hold is never added (seventy-third amendment (2)), save by the
/// counted fields' empty-region rule. All carry the caveat: they are for creative
/// departures from the real chants, never for correction (seventy-eighth, eighty-third).
/// </summary>
public sealed record WordKindKnobs
{
    // counted fields (seventy-first, seventy-third amendments)
    public CountedFieldKnobs? NoteCount { get; init; }
    public CountedFieldKnobs? Ambitus { get; init; }
    public CountedFieldKnobs? Entry { get; init; }
    public CountedFieldKnobs? Exit { get; init; }

    // the shape tables (eighty-second amendment)
    /// <summary>Rising (Ascent, Arch) against falling (Descent, Trough).</summary>
    public double? ContourRisingFalling { get; init; }
    /// <summary>Arched (Arch, Trough, Oscillation) against straight (Ascent, Descent).</summary>
    public double? ContourArchedStraight { get; init; }
    /// <summary>Early against late; the middle third unmoved.</summary>
    public double? ApexEarlyLate { get; init; }
    public ImmutableArray<ContourShareSetting>? ContourShares { get; init; }
    public ImmutableArray<ApexShareSetting>? ApexShares { get; init; }

    // the move-after-move table (eighty-fourth amendment)
    public double? MoveRepeat { get; init; }
    /// <summary>Graded by width: a third once, a fourth twice, a fifth three times.</summary>
    public double? MoveLeapWidth { get; init; }
    public double? MoveUpDown { get; init; }
    /// <summary>On the lines after a moving note: against the previous move's direction,
    /// against with it.</summary>
    public double? MoveTurnBackCarryOn { get; init; }
    /// <summary>The same, on the two lines after a third or more only.</summary>
    public double? MoveTurnBackAfterLeap { get; init; }
    public ImmutableArray<MoveCellSetting>? MoveCells { get; init; }

    // the inner-notes table (eighty-fifth amendment)
    public double? InnerTowardFinal { get; init; }
    public double? InnerTowardRecitingTone { get; init; }
    /// <summary>Tilts the table by degree, evenly: a quarter of the value per degree.</summary>
    public double? InnerHighLow { get; init; }
    /// <summary>By the square of the distance from the table's typical degree, in steps of four.</summary>
    public double? InnerNarrowWide { get; init; }
    public ImmutableArray<InnerDegreeSetting>? InnerDegrees { get; init; }

    // the closing figure (ninety-third amendment)
    /// <summary>For a cadence word (Mediatio, the interior close, the Termination ending the
    /// melody): the chance, 0 to 1, that its closing figure is drawn from the user's cells
    /// instead of the Gregorian figures; null = 0, the Gregorian figures always. Not a
    /// re-weighting: a choice between two sources, made anew for every cadence word.</summary>
    public double? UserCellProbability { get; init; }
}

/// <summary>
/// The word-morphology profile's SETTINGS at one node of the suite tree (D294 eighty-seventh
/// amendment): on the suite, the full setting (an unset knob there is "as counted"); on a
/// unit or a phrase, a SPARSE override naming only what it changes. Keyed by word kind,
/// "all kinds" allowed. The hand values the calibration phase fits are read from the
/// suite's settings only.
/// </summary>
public sealed record WordMorphologySettings
{
    /// <summary>The knobs for every word kind.</summary>
    public WordKindKnobs? AllKinds { get; init; }

    /// <summary>The knobs for one word kind, by its name (a <c>MelodicSegmentKind</c> or a
    /// measured row kind such as "InternalTermination").</summary>
    public ImmutableDictionary<string, WordKindKnobs>? ByKind { get; init; }

    /// <summary>HAND VALUE (suite only): the strength with which the inner-notes table
    /// weighs the walker's fill, 0 none to 1 full (seventy-ninth and eighty-fifth
    /// amendments); null = the ruled start, NONE since the ninety-eighth amendment (one half
    /// before: the moves from each note now carry which notes a word lands on, and the two
    /// together counted the landing note twice). Calibration's to fit, no caveat.</summary>
    public double? InnerNotesStrength { get; init; }

    public const double DefaultInnerNotesStrength = 0;

    /// <summary>D294 hundredth amendment (suite only): each antiphon the Profile makes takes its
    /// lowest and highest notes from a real antiphon of its mode with about as many words, is
    /// made with the register tables counted in the antiphons of that range, and is made again,
    /// its plan kept, until it sounds those two notes (<see cref="AntiphonRange"/>). Null or
    /// false: off, as before; off at start.</summary>
    public bool? RangeFromARealAntiphon { get; init; }

    /// <summary>D294 hundredth amendment (suite only), acting only while
    /// <see cref="RangeFromARealAntiphon"/> is on: the antiphon also sounds its highest note as
    /// often as the real antiphon does — no word is kept that would sound it more often, and the
    /// antiphon is made again until it sounds it exactly as often. Null or false: off; off at
    /// start.</summary>
    public bool? HighestNoteAsOftenAsThatAntiphon { get; init; }

    /// <summary>D462 third and fourth amendments (suite only): each word the Profile makes is made
    /// with its syllables — its syllable count and accented syllable drawn first, as the antiphons'
    /// words of its kind and length have them, then each note drawn together with what it begins (a
    /// syllable, a neume inside it, or nothing), knowing the whole of its neume so far and its
    /// syllable's place from the accent (<see cref="SyllabicWordFill"/>); a closing word's figure is
    /// chosen and laid on its last syllables by its accent. The notes are marked with what they
    /// begin and the accent. Needs a library with syllable tables (version 14 on). Null or false:
    /// off, as before; off at start.</summary>
    public bool? SyllablesWithTheMelody { get; init; }

    /// <summary>D574 (suite only): in modes 3, 4, 7 and 8 the Profile's words, and the joins between
    /// them, sing an F and a B a tritone apart with one note between them about as seldom as the
    /// antiphons do (<see cref="Grammar.FAndBFigures"/>). Null or true: on, the start; false: off, as
    /// before. The Walker has its own switch
    /// (<see cref="Stochastic.WalkerIntervalWeights.FAndBAsInTheAntiphons"/>).</summary>
    public bool? FAndBAsInTheAntiphons { get; init; }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsEmpty => AllKinds is null && (ByKind is null || ByKind.Count == 0) && InnerNotesStrength is null
        && RangeFromARealAntiphon is null && HighestNoteAsOftenAsThatAntiphon is null && SyllablesWithTheMelody is null
        && FAndBAsInTheAntiphons is null;
}

/// <summary>
/// Resolves the knobs that govern one word kind at one place in the suite tree: for each
/// knob, the NEAREST setting wins — the phrase over the unit over the suite (eighty-seventh
/// amendment (4)) — and at one node the kind's own setting over its "all kinds" setting.
/// Per-share, per-cell and per-degree sliders are laid on one another from the farthest to
/// the nearest, each slider's own cell taken from the nearest node that sets it.
/// </summary>
public static class WordMorphologySettingsResolver
{
    /// <param name="nearestFirst">The settings from the phrase, its unit and the suite, nearest
    /// first; nulls are skipped.</param>
    public static WordKindKnobs Resolve(string kind, params WordMorphologySettings?[] nearestFirst)
    {
        var layers = new List<WordKindKnobs>();
        foreach (var s in nearestFirst)
        {
            if (s is null) continue;
            if (s.ByKind is not null && s.ByKind.TryGetValue(kind, out var own)) layers.Add(own);
            if (s.AllKinds is not null) layers.Add(s.AllKinds);
        }

        double? FirstValue(Func<WordKindKnobs, double?> get) => layers.Select(get).FirstOrDefault(v => v is not null);
        CountedFieldKnobs? Counted(Func<WordKindKnobs, CountedFieldKnobs?> get)
        {
            var found = layers.Select(get).Where(c => c is not null).ToList();
            if (found.Count == 0) return null;
            return new CountedFieldKnobs
            {
                Low = found.Select(c => c!.Low).FirstOrDefault(v => v is not null),
                Typical = found.Select(c => c!.Typical).FirstOrDefault(v => v is not null),
                High = found.Select(c => c!.High).FirstOrDefault(v => v is not null),
            };
        }
        ImmutableArray<T>? Overlay<T, TKey>(Func<WordKindKnobs, ImmutableArray<T>?> get, Func<T, TKey> keyOf) where TKey : notnull
        {
            var cells = new Dictionary<TKey, T>();
            bool any = false;
            foreach (var layer in Enumerable.Reverse(layers))
            {
                if (get(layer) is not { } set) continue;
                any = true;
                foreach (var cell in set) cells[keyOf(cell)] = cell;
            }
            return any ? [.. cells.Values] : null;
        }

        return new WordKindKnobs
        {
            NoteCount = Counted(k => k.NoteCount),
            Ambitus = Counted(k => k.Ambitus),
            Entry = Counted(k => k.Entry),
            Exit = Counted(k => k.Exit),
            ContourRisingFalling = FirstValue(k => k.ContourRisingFalling),
            ContourArchedStraight = FirstValue(k => k.ContourArchedStraight),
            ApexEarlyLate = FirstValue(k => k.ApexEarlyLate),
            ContourShares = Overlay(k => k.ContourShares, c => (c.RangeGroup, c.Contour)),
            ApexShares = Overlay(k => k.ApexShares, c => (c.Contour, c.ApexThird)),
            MoveRepeat = FirstValue(k => k.MoveRepeat),
            MoveLeapWidth = FirstValue(k => k.MoveLeapWidth),
            MoveUpDown = FirstValue(k => k.MoveUpDown),
            MoveTurnBackCarryOn = FirstValue(k => k.MoveTurnBackCarryOn),
            MoveTurnBackAfterLeap = FirstValue(k => k.MoveTurnBackAfterLeap),
            MoveCells = Overlay(k => k.MoveCells, c => (c.Line, c.Move)),
            InnerTowardFinal = FirstValue(k => k.InnerTowardFinal),
            InnerTowardRecitingTone = FirstValue(k => k.InnerTowardRecitingTone),
            InnerHighLow = FirstValue(k => k.InnerHighLow),
            InnerNarrowWide = FirstValue(k => k.InnerNarrowWide),
            InnerDegrees = Overlay(k => k.InnerDegrees, c => c.Degree),
            UserCellProbability = FirstValue(k => k.UserCellProbability),
        };
    }

    /// <summary>The inner-notes strength: the suite's hand value, else one half.</summary>
    public static double InnerNotesStrength(WordMorphologySettings? suite)
        => Math.Clamp(suite?.InnerNotesStrength ?? WordMorphologySettings.DefaultInnerNotesStrength, 0.0, 1.0);
}
