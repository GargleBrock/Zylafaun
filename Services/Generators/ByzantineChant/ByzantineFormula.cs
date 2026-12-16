using System;
using System.Collections.Immutable;
using System.Linq;

namespace Zylafaun.Services.Generators.ByzantineChant;

/// <summary>The kind of chant a formula document belongs to, as the St Anthony collection
/// divides it (the library's <c>genreHint</c>).</summary>
public enum ByzantineChantKind
{
    /// <summary>Short chant, mostly one note to a syllable (the heirmoi of the canons).</summary>
    Heirmologic,
    /// <summary>Somewhat more ornate chant (the stichera).</summary>
    Sticheraric,
    /// <summary>Slow, melismatic chant.</summary>
    Papadic,
    /// <summary>The formulas for psalm verses.</summary>
    Verses,
}

/// <summary>
/// What a formula does in a chant, read from the heading of the book section it stands in
/// (<see cref="ByzantineFormulaHeadings.FunctionOf"/>). The pitch a formula cadences on is NOT
/// read from the heading: it is the formula's own last pitch, <see cref="ByzantineFormula.ExitDegree"/>.
/// </summary>
public enum ByzantineFormulaFunction
{
    /// <summary>Opens a chant ("Initial Formulae", "Initial Syllable").</summary>
    Opening,
    /// <summary>Ends a phrase inside the chant (medial cadences and medial formulas, and the
    /// sections headed only by the accent's place).</summary>
    Medial,
    /// <summary>The cadence before the last one ("Semi-Final Formulae").</summary>
    SemiFinal,
    /// <summary>Ends the chant ("Final Cadences", "Ending Formulae").</summary>
    Final,
    /// <summary>Ends a hymn to the Theotokos ("Endings for Theotokia").</summary>
    TheotokionEnding,
    /// <summary>A short connecting formula ("Bridges").</summary>
    Bridge,
    /// <summary>The old slow sticheraric formulas, kept apart by the book.</summary>
    OldSticheraric,
    /// <summary>A formula holding a sign that changes the scale ("Formulae with Fthoras").
    /// The library does not interpret those signs, so these formulas are not used.</summary>
    Phthora,
    /// <summary>A section whose heading names none of the above ("Other Formulae").</summary>
    Other,
}

/// <summary>A notated length in beats (chronoi) as a fraction: 1/2 is half a beat.</summary>
public readonly record struct ByzantineBeats(int Numerator, int Denominator)
{
    public double Value => (double)Numerator / Denominator;
    public override string ToString() => Denominator == 1 ? Numerator.ToString() : $"{Numerator}/{Denominator}";
}

/// <summary>
/// One formula of the library: one line of <c>ExperimentalFormulaLibrary.jsonl</c>, the
/// experimental digitization (Phase 3) of St Anthony's Monastery, <i>Byzantine Music
/// Formulae</i>, version 2.0 (2010). Pitches are scale steps counted from the final of the
/// mode: 0 is the final, 1 the step above it, -1 the step below.
/// <para>Every formula of the library is machine-decoded and has NOT been checked by a
/// chanter (the library marks each one "requires human musical validation").</para>
/// </summary>
public sealed record ByzantineFormula
{
    /// <summary>The library's <c>variantId</c>: the source row and its segment, for example
    /// <c>main/Formula1:00054#segment1</c>. With <see cref="ProfileId"/> it is the key.</summary>
    public required string VariantId { get; init; }

    /// <summary>The library's <c>profileId</c>: the document and the final this reading of the
    /// row is counted from, for example <c>main/Formula5|Pa</c>. One source row can stand in
    /// the library twice, counted from two finals.</summary>
    public required string ProfileId { get; init; }

    /// <summary>The source document, for example <c>main/Formula1h</c>.</summary>
    public required string Document { get; init; }

    /// <summary>The mode, 1 to 8: First, Second, Third, Fourth, Plagal First, Plagal Second,
    /// Grave, Plagal Fourth.</summary>
    public required int Mode { get; init; }

    /// <summary>The name of the final the degrees are counted from: Ni, Pa, Vou, Ga, Di, Ke
    /// or Low Zo.</summary>
    public required string FinalName { get; init; }

    public required ByzantineChantKind Kind { get; init; }

    /// <summary>The heading of the book section, line breaks removed.</summary>
    public required string Section { get; init; }

    /// <summary>The heading under it, where the book has one.</summary>
    public string? Subsection { get; init; }

    public required ByzantineFormulaFunction Function { get; init; }

    /// <summary>The pitch the formula is written to follow. It is NOT sounded. Two formulas
    /// join exactly when the first one's <see cref="ExitDegree"/> equals the second one's
    /// PrecedingDegree.</summary>
    public required int PrecedingDegree { get; init; }

    /// <summary>The sounded notes, in scale steps from the final.</summary>
    public required ImmutableArray<int> Degrees { get; init; }

    /// <summary>The notated length of each note, in beats.</summary>
    public required ImmutableArray<ByzantineBeats> Durations { get; init; }

    /// <summary>One character a syllable: 1 an accented syllable, 0 an unaccented one, X either.</summary>
    public required string AccentPattern { get; init; }

    /// <summary>The index in <see cref="Degrees"/> of the first note of each syllable.</summary>
    public required ImmutableArray<int> SyllableStarts { get; init; }

    /// <summary>The library's theoretical tuning of each note in moria (72 to the octave)
    /// from the final, where the library gives one; default (empty) where it gives none.</summary>
    public ImmutableArray<int> TheoreticalMoria { get; init; }

    /// <summary>The library's name of the scale the theoretical tuning was computed in
    /// (<c>diatonicNi</c>, <c>softChromaticDi</c>, <c>hardChromaticPa</c>, <c>enharmonicGa</c>),
    /// or null.</summary>
    public string? ScaleId { get; init; }

    /// <summary>True when the library holds this row counted from more than one final, so that
    /// a final must be chosen before the formula is used.</summary>
    public bool HasAlternativeFinals { get; init; }

    /// <summary>The line of the printed book the row matched, for example <c>PDF:0027:013</c>
    /// (page 27, line 13), or null.</summary>
    public string? PrintedLine { get; init; }

    public int EntryDegree => Degrees[0];
    public int ExitDegree => Degrees[^1];
    public int SyllableCount => AccentPattern.Length;
    public int LowestDegree => Degrees.Min();
    public int HighestDegree => Degrees.Max();

    /// <summary>The formula's whole length in beats.</summary>
    public double TotalBeats => Durations.Sum(d => d.Value);
}

/// <summary>Reads a book section's heading into a <see cref="ByzantineFormulaFunction"/>.</summary>
public static class ByzantineFormulaHeadings
{
    /// <summary>
    /// The function a heading names. The book's spellings vary ("Fthoras", "Fthores",
    /// "Intial"), so the test is on word stems, in this order: a section with a scale-changing
    /// sign first, then the Theotokion endings, the old slow formulas, the semi-final, the
    /// final ("Final", "Ending"), the opening, the bridges; a heading naming a cadence, a
    /// medial formula or only the accent's place is Medial; anything else is Other.
    /// </summary>
    public static ByzantineFormulaFunction FunctionOf(string? section)
    {
        string s = (section ?? "").ToLowerInvariant();
        if (s.Contains("fthor")) return ByzantineFormulaFunction.Phthora;
        if (s.Contains("theotoki")) return ByzantineFormulaFunction.TheotokionEnding;
        if (s.Contains("old") && s.Contains("sticheraric")) return ByzantineFormulaFunction.OldSticheraric;
        if (s.Contains("semi-final")) return ByzantineFormulaFunction.SemiFinal;
        if (s.Contains("final") || s.Contains("ending formula")) return ByzantineFormulaFunction.Final;
        if (s.Contains("initial") || s.Contains("intial")) return ByzantineFormulaFunction.Opening;
        if (s.Contains("bridge")) return ByzantineFormulaFunction.Bridge;
        if (s.Contains("other formula")) return ByzantineFormulaFunction.Other;
        if (s.Contains("cadence") || s.Contains("medial") || s.Contains("accented on") || s.Contains("formulae"))
            return ByzantineFormulaFunction.Medial;
        return ByzantineFormulaFunction.Other;
    }

    /// <summary>A heading with its line breaks and runs of spaces made single spaces.</summary>
    public static string Tidy(string? heading)
        => string.Join(' ', (heading ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
