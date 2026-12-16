using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Zylafaun.Services.Generators.ByzantineChant;

/// <summary>
/// One form of a mode as the library holds it: one source document read from one final, for
/// example the Plagal First sticheraric document <c>main/Formula5</c> counted from Pa. Every
/// formula of a form is counted from the same final in the same scale, so the formulas of one
/// form can be joined to one another; formulas of two forms cannot.
/// </summary>
public sealed record ByzantineModeForm
{
    /// <summary>The library's <c>profileId</c>, for example <c>main/Formula5|Pa</c>.</summary>
    public required string ProfileId { get; init; }
    public required string Document { get; init; }
    /// <summary>The mode, 1 to 8.</summary>
    public required int Mode { get; init; }
    public required ByzantineChantKind Kind { get; init; }
    /// <summary>The final's name: Ni, Pa, Vou, Ga, Di, Ke or Low Zo.</summary>
    public required string FinalName { get; init; }
    /// <summary>The scale the library tunes this document in, or null where it names none.</summary>
    public ByzantineScale? Scale { get; init; }
    /// <summary>True when the document is held in the library counted from more than one
    /// final; this form is then one of the alternatives.</summary>
    public bool IsOneOfSeveralFinals { get; init; }
    public required ImmutableArray<ByzantineFormula> Formulas { get; init; }

    /// <summary>The final as a scale step from Ni: Ni 0, Pa 1, Vou 2, Ga 3, Di 4, Ke 5,
    /// Low Zo -1.</summary>
    public int FinalStepFromNi => ByzantineScale.StepFromNi(FinalName);

    /// <summary>A name for lists: "First, sticheraric, final Pa (main/Formula1)".</summary>
    public string DisplayName
        => $"{ByzantineFormulaLibrary.ModeName(Mode)}, {Kind.ToString().ToLowerInvariant()}, final {FinalName} ({Document})";
}

/// <summary>
/// The St Anthony formula library in memory: every formula, and the forms (document and
/// final) they belong to. Read by <see cref="Load"/> from the folder
/// <see cref="ByzantineFormulaLibraryFolder"/> names. The library is private material kept
/// outside every source tree; nothing of it is compiled into the program.
/// </summary>
public sealed class ByzantineFormulaLibrary
{
    public const string LibraryFileName = "ExperimentalFormulaLibrary.jsonl";

    public ImmutableArray<ByzantineFormula> Formulas { get; }
    public ImmutableArray<ByzantineModeForm> Forms { get; }

    private ByzantineFormulaLibrary(ImmutableArray<ByzantineFormula> formulas)
    {
        Formulas = formulas;
        Forms = formulas
            .GroupBy(f => f.ProfileId, StringComparer.Ordinal)
            .Select(g =>
            {
                var first = g.First();
                return new ByzantineModeForm
                {
                    ProfileId = g.Key,
                    Document = first.Document,
                    Mode = first.Mode,
                    Kind = first.Kind,
                    FinalName = first.FinalName,
                    Scale = ByzantineScale.ById(g.Select(f => f.ScaleId).FirstOrDefault(id => id != null)),
                    IsOneOfSeveralFinals = g.Any(f => f.HasAlternativeFinals),
                    Formulas = g.ToImmutableArray(),
                };
            })
            .OrderBy(f => f.Mode).ThenBy(f => f.Kind).ThenBy(f => f.Document, StringComparer.Ordinal)
            .ThenBy(f => f.FinalName, StringComparer.Ordinal)
            .ToImmutableArray();
    }

    /// <summary>The form with this <c>profileId</c>, or null.</summary>
    public ByzantineModeForm? Form(string profileId)
        => Forms.FirstOrDefault(f => string.Equals(f.ProfileId, profileId, StringComparison.Ordinal));

    /// <summary>
    /// The form of <paramref name="document"/> to use when none is chosen. A document the
    /// library holds counted from several finals sounds the SAME pitches in each of them;
    /// only the pitch called the final (step 0) differs. The preferred form is the one whose
    /// final formulas most often end on its step 0; where the document has no final formulas
    /// or they decide nothing, the one whose medial formulas most often cadence on its step
    /// 0; then the first by name. Null when the library holds no such document.
    /// </summary>
    public ByzantineModeForm? PreferredFormOf(string document)
        => Forms.Where(f => string.Equals(f.Document, document, StringComparison.Ordinal))
            .OrderByDescending(f => f.Formulas.Count(x => x.Function == ByzantineFormulaFunction.Final && x.ExitDegree == 0))
            .ThenByDescending(f => f.Formulas.Count(x => x.Function == ByzantineFormulaFunction.Medial && x.ExitDegree == 0))
            .ThenBy(f => f.FinalName, StringComparer.Ordinal)
            .FirstOrDefault();

    /// <summary>The source documents, in the order of <see cref="Forms"/>.</summary>
    public IEnumerable<string> Documents => Forms.Select(f => f.Document).Distinct(StringComparer.Ordinal);

    /// <summary>The English name of mode 1 to 8.</summary>
    public static string ModeName(int mode) => mode switch
    {
        1 => "First",
        2 => "Second",
        3 => "Third",
        4 => "Fourth",
        5 => "Plagal First",
        6 => "Plagal Second",
        7 => "Grave",
        8 => "Plagal Fourth",
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "A Byzantine mode is numbered 1 to 8."),
    };

    /// <summary>Reads the library file of <paramref name="folder"/>.</summary>
    public static ByzantineFormulaLibrary Load(string folder)
    {
        string path = Path.Combine(folder, LibraryFileName);
        using var reader = new StreamReader(path);
        return Read(reader);
    }

    /// <summary>Reads library lines (one JSON object a line) from <paramref name="reader"/>.</summary>
    public static ByzantineFormulaLibrary Read(TextReader reader)
    {
        var formulas = ImmutableArray.CreateBuilder<ByzantineFormula>();
        int lineNumber = 0;
        while (reader.ReadLine() is { } line)
        {
            lineNumber++;
            if (string.IsNullOrWhiteSpace(line)) continue;
            try
            {
                using var doc = JsonDocument.Parse(line);
                formulas.Add(ReadFormula(doc.RootElement));
            }
            catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
            {
                throw new InvalidDataException($"Formula library line {lineNumber} could not be read: {ex.Message}", ex);
            }
        }
        return new ByzantineFormulaLibrary(formulas.ToImmutable());
    }

    private static ByzantineFormula ReadFormula(JsonElement e)
    {
        var degrees = e.GetProperty("finalRelative").EnumerateArray().Select(x => x.GetInt32()).ToImmutableArray();
        var durations = e.GetProperty("notatedDurationRational").EnumerateArray()
            .Select(x => new ByzantineBeats(x[0].GetInt32(), x[1].GetInt32())).ToImmutableArray();
        var starts = e.GetProperty("syllableBoundaries").EnumerateArray().Select(x => x.GetInt32()).ToImmutableArray();
        string accents = e.GetProperty("accentPattern").GetString() ?? "";

        if (degrees.Length == 0) throw new FormatException("the formula has no notes");
        if (durations.Length != degrees.Length) throw new FormatException("the notes and their lengths differ in number");
        if (durations.Any(d => d.Numerator <= 0 || d.Denominator <= 0)) throw new FormatException("a note length is not positive");
        if (starts.Length != accents.Length) throw new FormatException("the syllables and their accents differ in number");

        var moria = default(ImmutableArray<int>);
        if (e.TryGetProperty("theoreticalFinalRelativeMoria", out var m) && m.ValueKind == JsonValueKind.Array)
            moria = m.EnumerateArray().Select(x => x.GetInt32()).ToImmutableArray();

        string? printed = null;
        foreach (string name in new[] { "printedCrosswalk", "segmentPrintedCrosswalk" })
            if (printed == null && e.TryGetProperty(name, out var cross) && cross.ValueKind == JsonValueKind.Object
                && cross.TryGetProperty("printedLineIds", out var ids) && ids.ValueKind == JsonValueKind.Array
                && ids.GetArrayLength() > 0)
                printed = ids[0].GetString();

        string section = ByzantineFormulaHeadings.Tidy(Text(e, "sourceSection"));
        string subsection = ByzantineFormulaHeadings.Tidy(Text(e, "sourceSubsection"));

        return new ByzantineFormula
        {
            VariantId = e.GetProperty("variantId").GetString()!,
            ProfileId = e.GetProperty("profileId").GetString()!,
            Document = e.GetProperty("document").GetString()!,
            Mode = e.GetProperty("modeFamily").GetInt32(),
            FinalName = e.GetProperty("modeFinal").GetString()!,
            Kind = Enum.Parse<ByzantineChantKind>(e.GetProperty("genreHint").GetString()!),
            Section = section,
            Subsection = subsection.Length == 0 ? null : subsection,
            Function = ByzantineFormulaHeadings.FunctionOf(section),
            PrecedingDegree = e.GetProperty("precedingDegree").GetInt32(),
            Degrees = degrees,
            Durations = durations,
            AccentPattern = accents,
            SyllableStarts = starts,
            TheoreticalMoria = moria,
            ScaleId = Text(e, "theoreticalScaleId"),
            HasAlternativeFinals = e.TryGetProperty("requiresFinalProfileSelection", out var alt) && alt.ValueKind == JsonValueKind.True,
            PrintedLine = printed,
        };
    }

    private static string? Text(JsonElement e, string name)
        => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}

/// <summary>
/// Where the formula library lives: ONE folder outside every source tree, found through the
/// environment variable, the default path when the variable is unset (the arrangement of the
/// Cantus Database folder, <c>CantusDatabaseCorpusFolder</c>). The folder holds a copy of the
/// research package's Phase 3 files. The package states that the right to redistribute the
/// source or the formula data derived from it is not established, so the library is never in
/// git and never shipped. Where the folder is absent <see cref="TryLoad"/> returns null: the
/// tests skip, and the Byzantine generator is not available.
/// </summary>
public static class ByzantineFormulaLibraryFolder
{
    public const string EnvironmentVariable = "ZYLAFAUN_BYZANTINE_LIBRARY";
    public const string DefaultPath = @"E:\ZylaphonX\Corpora\Byzantine";

    public static string Resolve()
    {
        var v = Environment.GetEnvironmentVariable(EnvironmentVariable);
        return string.IsNullOrWhiteSpace(v) ? DefaultPath : v.Trim();
    }

    public static bool IsPresent(string? folder = null)
        => File.Exists(Path.Combine(folder ?? Resolve(), ByzantineFormulaLibrary.LibraryFileName));

    public static ByzantineFormulaLibrary? TryLoad(string? folder = null)
    {
        var f = folder ?? Resolve();
        return IsPresent(f) ? ByzantineFormulaLibrary.Load(f) : null;
    }
}
