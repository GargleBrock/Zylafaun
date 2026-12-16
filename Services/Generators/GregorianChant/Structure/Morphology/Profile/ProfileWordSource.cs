using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Zylafaun.Services.Generators.GregorianChant.Centonization.Syllabic;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;

/// <summary>
/// What the profile needs to make one suite's words (D294 ninety-fifth amendment): the
/// library version the suite names, the suite's own settings, and the cell sets the user's
/// cells are read from. Built once per generation when the suite's word maker is the
/// profile; each word then asks it for its request, or is left to the walker.
/// </summary>
public sealed class ProfileWordSource
{
    public required WordMorphologyLibrary Library { get; init; }
    public required WordMorphologySettings Suite { get; init; }
    public ImmutableArray<FunctionalCellSet> CellSets { get; init; } = [];

    /// <summary>
    /// The kinds the WALKER still makes under the profile, whatever their rows: the four
    /// closing kinds, whose formulas (the psalm-tone ending's differentia landing, the
    /// tract close, the Amen, the gradual-verse close) live in the walker's machinery and
    /// whose own measured figures are not yet wired (ninety-fifth amendment (dd)). The kinds
    /// with no row at all (Flexa, Preparatio, Inventio, Transitus, Cadential Extension,
    /// Terminal Melisma Appendage) fall to the walker by having none.
    /// </summary>
    public static readonly ImmutableHashSet<MelodicSegmentKind> WalkerKinds =
    [
        MelodicSegmentKind.ConjunctiveClosure,
        MelodicSegmentKind.SoftDescentClosure,
        MelodicSegmentKind.FinalisLandingClosure,
        MelodicSegmentKind.EmphaticFinalisLandingClosure,
    ];

    /// <summary>The source for <paramref name="root"/>, reading the newest shipped library
    /// (D466: every piece, a saved one too, regenerates with it), or null when its words are
    /// the walker's or no library can be read (the walker then makes them, and the reason
    /// is logged).</summary>
    public static ProfileWordSource? For(ChantSuiteNode root, ImmutableArray<FunctionalCellSet> cellSets)
    {
        ArgumentNullException.ThrowIfNull(root);
        if (root.WordMaker != ChantWordMaker.Profile) return null;
        int? version = WordMorphologyLibraryStore.NewestVersion();
        if (version is not int v)
        {
            TraceLogger.LogInspectorEvent("WordProfile", "No word-morphology library is shipped; the walker makes every word.");
            return null;
        }
        var read = WordMorphologyLibraryStore.Read(v);
        if (read.Library is null)
        {
            TraceLogger.LogInspectorEvent("WordProfile", $"Library version {v} could not be read ({read.Problem}); the walker makes every word.");
            return null;
        }
        return new ProfileWordSource
        {
            Library = read.Library,
            Suite = root.WordMorphology,
            CellSets = cellSets.IsDefault ? [] : cellSets,
        };
    }

    /// <summary>The profile request for <paramref name="word"/>, its row chosen by kind and
    /// its phrase's place in the unit (ninety-first) and its knobs the nearest set (eighty-
    /// seventh); null when the walker makes the word.</summary>
    public ProfileWordRequest? RequestFor(WordNode word, PhraseNode phrase, ChantUnitNode unit, int mode)
    {
        ArgumentNullException.ThrowIfNull(word);
        return RequestFor(word.MelodicSegment, phrase, unit, mode);
    }

    /// <summary>The profile request for a word of <paramref name="kind"/> in
    /// <paramref name="phrase"/> — the kind the word has when it is made, which the studio's
    /// own passes may have changed (a stranded Preparatio made a Mediatio, FUNC-PREP-02).</summary>
    public ProfileWordRequest? RequestFor(MelodicSegmentKind kind, PhraseNode phrase, ChantUnitNode unit, int mode)
    {
        // the library's rows are modes 1–8; a word in any other mode is the walker's
        if (WalkerKinds.Contains(kind) || mode is < 1 or > 8) return null;
        var (opens, closes) = WordProfileRow.PlaceOf(phrase, unit);
        string row = WordProfileRow.RowOf(kind, opens, closes);
        var contract = ModalContract.Get(mode);
        var knobs = WordMorphologySettingsResolver.Resolve(
            row, phrase.ContourOverrides?.WordMorphology, unit.WordMorphologyOverride, Suite);
        var tables = WordMorphologyTables.Resolve(
            Library, row, mode, contract.TenorDegree, knobs, WordMorphologySettingsResolver.InnerNotesStrength(Suite));
        if (tables is null) return null;
        var registerOptions = WordRegisterOptions.Current;
        var register = RegisterFor(mode, registerOptions);
        return new ProfileWordRequest
        {
            Tables = tables,
            // Ninety-seventh amendment: the mode's register as the antiphons sing it.
            Register = register,
            Context = HeldFillContext.For(mode, recitationWord: row == nameof(MelodicSegmentKind.Tenor)) with
            {
                // Ninety-eighth amendment: each move of the fill as the antiphons' words move on
                // from the note it leaves.
                Register = register,
                // Ninety-seventh and ninety-ninth amendments: in a plagal mode (2, 4, 6, 8) the
                // words may go above the mode's own top, up to the octave above the final.
                HighestNote = registerOptions.HighestNote(mode),
                // D488 first amendment: a Tenor or a Flexa word recites; its ornaments stay within a third.
                OrnamentsWithinAThird = kind is MelodicSegmentKind.Tenor or MelodicSegmentKind.Flexa,
                // D489: and it recites on the reciting tone, or on a participating tone.
                RecitesOnTheModesTones = kind is MelodicSegmentKind.Tenor or MelodicSegmentKind.Flexa,
                ParticipatingTones = ModeParticipatingTones.For(mode),
            },
            UserCells = ClosingFigures.UserCellsFor(row, mode, CellSets),
            // D462 third and fourth amendments: the words made with their syllables, when the suite says so.
            Syllables = SyllableModel,
            // D574: an F and a B a tritone apart as seldom as in the antiphons, unless the suite says not.
            FAndBAsInTheAntiphons = Suite.FAndBAsInTheAntiphons != false,
        };
    }

    /// <summary>
    /// D294 hundredth amendment: the range drawn for <paramref name="unit"/>, an antiphon about
    /// to be made in <paramref name="mode"/>, when the suite's switch is on; null when it is off,
    /// the mode is not 1–8 or the library holds no antiphons for it (library version 7 on). The
    /// plan's words are the unit's word nodes.
    /// </summary>
    public AntiphonRangeDraw? DrawAntiphonRange(ChantUnitNode unit, int mode, Random rng)
    {
        ArgumentNullException.ThrowIfNull(unit);
        ArgumentNullException.ThrowIfNull(rng);
        if (Suite.RangeFromARealAntiphon != true || mode is < 1 or > 8) return null;
        if (Library.Register.IsDefaultOrEmpty) return null;
        var tables = Library.Register.FirstOrDefault(t => t.Mode == mode);
        if (tables is null || tables.Antiphons.IsDefaultOrEmpty) return null;
        int words = 0;
        void Count(ChantTimelineNode node)
        {
            if (node is WordNode) words++;
            foreach (var child in node.Children) Count(child);
        }
        Count(unit);
        return AntiphonRange.Draw(tables, words, Suite.HighestNoteAsOftenAsThatAntiphon == true, rng);
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<WordSyllableTables, WordSyllableModel> SyllableModels = new();

    /// <summary>D462 third and fourth amendments: the library's syllable model when the suite's switch
    /// <see cref="WordMorphologySettings.SyllablesWithTheMelody"/> is on and the library holds syllable
    /// tables (version 14 on); null otherwise. Made once per library.</summary>
    public WordSyllableModel? SyllableModel
        => Suite.SyllablesWithTheMelody == true && Library.Syllables is { } tables
            ? SyllableModels.GetValue(tables, t => new WordSyllableModel(t))
            : null;

    private readonly Dictionary<(int Mode, WordRegisterOptions Options), WordRegister?> _registers = new();

    /// <summary>The mode's register, made once per source and set of knobs.</summary>
    private WordRegister? RegisterFor(int mode, WordRegisterOptions options)
    {
        lock (_registers)
        {
            if (!_registers.TryGetValue((mode, options), out var r))
                _registers[(mode, options)] = r = WordRegister.For(Library, mode, options);
            return r;
        }
    }
}
