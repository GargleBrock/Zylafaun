using System.Collections.Immutable;
using System.Linq;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant.Navigation;

/// <summary>
/// Provides predefined palette item collections for each editing level.
/// </summary>
public static class PaletteItemCollections
{
    /// <summary>Builds a chant-unit palette item from a morphology category preset.</summary>
    private static ChantLevelPaletteItem Cat(MorphologyPresetKind preset) =>
        new(MorphologyPresetRegistry.Get(preset));
    // ═══════════════════════════════════════════════════════════════════════════
    // Level 3 / Composition Level: Chant-Level Units
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Palette items for the Composition level (chant-level units). These are the
    /// ten musically-distinct morphology categories — purely musical descriptions
    /// of melodic shape and form, with no liturgical-genre names.
    /// </summary>
    public static ImmutableArray<ChantLevelPaletteItem> ChantLevelItems { get; } =
    [
        // Through-composed (no structural return)
        Cat(MorphologyPresetKind.CompactModal),         // Compact Arch
        Cat(MorphologyPresetKind.RecitationalAxis),     // Tenor Recitation
        Cat(MorphologyPresetKind.ExtendedFormulaChain), // Extended Formula Chain
        Cat(MorphologyPresetKind.OrnateFormulaChain),   // Ornate Soloistic
        Cat(MorphologyPresetKind.LongLinearContinuity), // Linear Continuity

        // Refrain / responsorial return
        Cat(MorphologyPresetKind.ResponsorialRefrain),  // Responsorial Refrain
        Cat(MorphologyPresetKind.MelismaticRefrain),    // Melismatic Refrain

        // Repeated / patterned
        Cat(MorphologyPresetKind.PatternedRepetition),  // Strophic Skeleton
        Cat(MorphologyPresetKind.PairedAcclamation),    // Paired Acclamation

        // Free composition
        Cat(MorphologyPresetKind.Free)
    ];

    /// <summary>
    /// Palette items shown at the Chant Suite level: the liturgical assemblage
    /// templates (each expands into its prescribed chant-unit sequence) plus an
    /// inventio (user-defined unit). Replaces the assemblage combo that used to
    /// live in the Suite Properties dialog (ISS-005).
    /// </summary>
    public static ImmutableArray<PaletteItem> SuiteAssemblageItems { get; } =
    [
        .. AssemblageTemplate.All.Select(k => (PaletteItem)new AssemblagePaletteItem(k)),
        new InventioPaletteItem()
    ];

    // ═══════════════════════════════════════════════════════════════════════════
    // Level 2 / ChantUnit Level: Phrase-Level Units (13 Functional Types)
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Palette items for the ChantUnit level - all 42 functional phrase types.
    /// These are consistent across all chant genres. Genre-specific highlighting
    /// is applied by the PaletteProviderService based on GenrePhraseConfiguration.
    /// </summary>
    public static ImmutableArray<PhraseLevelPaletteItem> PhraseLevelItems { get; } =
    [
        // Initial phrases (9)
        new PhraseLevelPaletteItem(PhraseTypeKind.Intonation),
        new PhraseLevelPaletteItem(PhraseTypeKind.DirectRecitation),
        new PhraseLevelPaletteItem(PhraseTypeKind.Exclamatory),
        new PhraseLevelPaletteItem(PhraseTypeKind.MetricHead),
        new PhraseLevelPaletteItem(PhraseTypeKind.MelismaticIntonation),
        new PhraseLevelPaletteItem(PhraseTypeKind.FinalisIntonation),
        new PhraseLevelPaletteItem(PhraseTypeKind.DeepIntonation),
        new PhraseLevelPaletteItem(PhraseTypeKind.FormulaicInitium),
        new PhraseLevelPaletteItem(PhraseTypeKind.MetricOpening),

        // Medial phrases (11)
        new PhraseLevelPaletteItem(PhraseTypeKind.StableRecitation),
        new PhraseLevelPaletteItem(PhraseTypeKind.Progressive),
        new PhraseLevelPaletteItem(PhraseTypeKind.Elaborative),
        new PhraseLevelPaletteItem(PhraseTypeKind.Parenthetical),
        new PhraseLevelPaletteItem(PhraseTypeKind.AscendingMedial),
        new PhraseLevelPaletteItem(PhraseTypeKind.FormulaicMedial),
        new PhraseLevelPaletteItem(PhraseTypeKind.HighProgressive),
        new PhraseLevelPaletteItem(PhraseTypeKind.FormulaicRecitation),
        new PhraseLevelPaletteItem(PhraseTypeKind.MetricRecitation),
        new PhraseLevelPaletteItem(PhraseTypeKind.IterativeExtension),
        new PhraseLevelPaletteItem(PhraseTypeKind.OpenMelisma),

        // Terminal phrases (12)
        new PhraseLevelPaletteItem(PhraseTypeKind.Cadential),
        new PhraseLevelPaletteItem(PhraseTypeKind.Transitional),
        new PhraseLevelPaletteItem(PhraseTypeKind.MelismaticSummary),
        new PhraseLevelPaletteItem(PhraseTypeKind.Cauda),
        new PhraseLevelPaletteItem(PhraseTypeKind.DirectCadence),
        new PhraseLevelPaletteItem(PhraseTypeKind.FormulaClosure),
        new PhraseLevelPaletteItem(PhraseTypeKind.FormulaicCadence),
        new PhraseLevelPaletteItem(PhraseTypeKind.FormulaicTerminal),
        new PhraseLevelPaletteItem(PhraseTypeKind.ExtendedMelisma),
        new PhraseLevelPaletteItem(PhraseTypeKind.DescentMelisma),
        new PhraseLevelPaletteItem(PhraseTypeKind.HalfCadence),
        new PhraseLevelPaletteItem(PhraseTypeKind.StrophicRepeat),

        // Connective phrases (5)
        new PhraseLevelPaletteItem(PhraseTypeKind.Bridge),
        new PhraseLevelPaletteItem(PhraseTypeKind.Iterative),
        new PhraseLevelPaletteItem(PhraseTypeKind.ProgressiveBridge),
        new PhraseLevelPaletteItem(PhraseTypeKind.FreeMelisma),
        new PhraseLevelPaletteItem(PhraseTypeKind.MelismaticBridge),

        // Special (1)
        new PhraseLevelPaletteItem(PhraseTypeKind.Climactic),

        // Free composition (4)
        new PhraseLevelPaletteItem(PhraseTypeKind.Inventio),
        new PhraseLevelPaletteItem(PhraseTypeKind.MediatioInventa),
        new PhraseLevelPaletteItem(PhraseTypeKind.Terminatio),
        new PhraseLevelPaletteItem(PhraseTypeKind.Transitus)
    ];

    // ═══════════════════════════════════════════════════════════════════════════
    // Level 1 / Phrase Level: Melodic Segments (sub-phrase components)
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Palette items for the Phrase level (melodic segments).
    /// Uses structurally-named segment kinds (post-rename/cull).
    /// </summary>
    public static ImmutableArray<MelodicSegmentPaletteItem> ComponentLevelItems { get; } =
    [
        // Opening segments
        new MelodicSegmentPaletteItem(MelodicSegmentKind.Initium),
        new MelodicSegmentPaletteItem(MelodicSegmentKind.HighOpening),

        // Sustained/Body segments
        new MelodicSegmentPaletteItem(MelodicSegmentKind.Tenor),
        new MelodicSegmentPaletteItem(MelodicSegmentKind.Body),
        new MelodicSegmentPaletteItem(MelodicSegmentKind.WideBody),

        // Inflection segments
        new MelodicSegmentPaletteItem(MelodicSegmentKind.Flexa),
        new MelodicSegmentPaletteItem(MelodicSegmentKind.Mediatio),
        new MelodicSegmentPaletteItem(MelodicSegmentKind.InternalMelisma),

        // Terminal segments
        new MelodicSegmentPaletteItem(MelodicSegmentKind.Preparatio),
        new MelodicSegmentPaletteItem(MelodicSegmentKind.Termination),
        new MelodicSegmentPaletteItem(MelodicSegmentKind.ConjunctiveClosure),
        new MelodicSegmentPaletteItem(MelodicSegmentKind.SoftDescentClosure),
        new MelodicSegmentPaletteItem(MelodicSegmentKind.FinalisLandingClosure),
        new MelodicSegmentPaletteItem(MelodicSegmentKind.EmphaticFinalisLandingClosure),

        // Free / Generative segments
        new MelodicSegmentPaletteItem(MelodicSegmentKind.Inventio),
        new MelodicSegmentPaletteItem(MelodicSegmentKind.Transitus),

        // Appendage
        new MelodicSegmentPaletteItem(MelodicSegmentKind.Cauda),
        new MelodicSegmentPaletteItem(MelodicSegmentKind.TerminalMelismaAppendage),
        new MelodicSegmentPaletteItem(MelodicSegmentKind.CadentialExtension)
    ];

    // ═══════════════════════════════════════════════════════════════════════════
    // Grouped Collections (for UI with sections)
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Chant-level items grouped by category.
    /// </summary>
    public static ImmutableArray<(string GroupName, ImmutableArray<ChantLevelPaletteItem> Items)> ChantLevelItemsGrouped { get; } =
    [
        ("Through-composed", [
            Cat(MorphologyPresetKind.CompactModal),
            Cat(MorphologyPresetKind.RecitationalAxis),
            Cat(MorphologyPresetKind.ExtendedFormulaChain),
            Cat(MorphologyPresetKind.OrnateFormulaChain),
            Cat(MorphologyPresetKind.LongLinearContinuity)
        ]),
        ("Refrain", [
            Cat(MorphologyPresetKind.ResponsorialRefrain),
            Cat(MorphologyPresetKind.MelismaticRefrain)
        ]),
        ("Repeated", [
            Cat(MorphologyPresetKind.PatternedRepetition),
            Cat(MorphologyPresetKind.PairedAcclamation)
        ]),
        ("Free", [
            Cat(MorphologyPresetKind.Free)
        ])
    ];

    /// <summary>
    /// Phrase-level items grouped by functional category (42 types total).
    /// Consistent across all genres; highlighting varies per GenrePhraseConfiguration.
    /// </summary>
    public static ImmutableArray<(string GroupName, ImmutableArray<PhraseLevelPaletteItem> Items)> PhraseLevelItemsGrouped { get; } =
    [
        ("Initial", [
            new PhraseLevelPaletteItem(PhraseTypeKind.Intonation),
            new PhraseLevelPaletteItem(PhraseTypeKind.DirectRecitation),
            new PhraseLevelPaletteItem(PhraseTypeKind.Exclamatory),
            new PhraseLevelPaletteItem(PhraseTypeKind.MetricHead),
            new PhraseLevelPaletteItem(PhraseTypeKind.MelismaticIntonation),
            new PhraseLevelPaletteItem(PhraseTypeKind.FinalisIntonation),
            new PhraseLevelPaletteItem(PhraseTypeKind.DeepIntonation),
            new PhraseLevelPaletteItem(PhraseTypeKind.FormulaicInitium),
            new PhraseLevelPaletteItem(PhraseTypeKind.MetricOpening)
        ]),
        ("Medial", [
            new PhraseLevelPaletteItem(PhraseTypeKind.StableRecitation),
            new PhraseLevelPaletteItem(PhraseTypeKind.Progressive),
            new PhraseLevelPaletteItem(PhraseTypeKind.Elaborative),
            new PhraseLevelPaletteItem(PhraseTypeKind.Parenthetical),
            new PhraseLevelPaletteItem(PhraseTypeKind.AscendingMedial),
            new PhraseLevelPaletteItem(PhraseTypeKind.FormulaicMedial),
            new PhraseLevelPaletteItem(PhraseTypeKind.HighProgressive),
            new PhraseLevelPaletteItem(PhraseTypeKind.FormulaicRecitation),
            new PhraseLevelPaletteItem(PhraseTypeKind.MetricRecitation),
            new PhraseLevelPaletteItem(PhraseTypeKind.IterativeExtension),
            new PhraseLevelPaletteItem(PhraseTypeKind.OpenMelisma)
        ]),
        ("Terminal", [
            new PhraseLevelPaletteItem(PhraseTypeKind.Cadential),
            new PhraseLevelPaletteItem(PhraseTypeKind.Transitional),
            new PhraseLevelPaletteItem(PhraseTypeKind.MelismaticSummary),
            new PhraseLevelPaletteItem(PhraseTypeKind.Cauda),
            new PhraseLevelPaletteItem(PhraseTypeKind.DirectCadence),
            new PhraseLevelPaletteItem(PhraseTypeKind.FormulaClosure),
            new PhraseLevelPaletteItem(PhraseTypeKind.FormulaicCadence),
            new PhraseLevelPaletteItem(PhraseTypeKind.FormulaicTerminal),
            new PhraseLevelPaletteItem(PhraseTypeKind.ExtendedMelisma),
            new PhraseLevelPaletteItem(PhraseTypeKind.DescentMelisma),
            new PhraseLevelPaletteItem(PhraseTypeKind.HalfCadence),
            new PhraseLevelPaletteItem(PhraseTypeKind.StrophicRepeat)
        ]),
        ("Connective", [
            new PhraseLevelPaletteItem(PhraseTypeKind.Bridge),
            new PhraseLevelPaletteItem(PhraseTypeKind.Iterative),
            new PhraseLevelPaletteItem(PhraseTypeKind.ProgressiveBridge),
            new PhraseLevelPaletteItem(PhraseTypeKind.FreeMelisma),
            new PhraseLevelPaletteItem(PhraseTypeKind.MelismaticBridge)
        ]),
        ("Special", [
            new PhraseLevelPaletteItem(PhraseTypeKind.Climactic)
        ]),
        ("Free Composition", [
            new PhraseLevelPaletteItem(PhraseTypeKind.Inventio),
            new PhraseLevelPaletteItem(PhraseTypeKind.MediatioInventa),
            new PhraseLevelPaletteItem(PhraseTypeKind.Terminatio),
            new PhraseLevelPaletteItem(PhraseTypeKind.Transitus)
        ])
    ];

    /// <summary>
    /// Melodic segment items grouped by functional category.
    /// </summary>
    public static ImmutableArray<(string GroupName, ImmutableArray<MelodicSegmentPaletteItem> Items)> ComponentLevelItemsGrouped { get; } =
    [
        ("Opening", [
            new MelodicSegmentPaletteItem(MelodicSegmentKind.Initium),
            new MelodicSegmentPaletteItem(MelodicSegmentKind.HighOpening)
        ]),
        ("Sustained / Body", [
            new MelodicSegmentPaletteItem(MelodicSegmentKind.Tenor),
            new MelodicSegmentPaletteItem(MelodicSegmentKind.Body),
            new MelodicSegmentPaletteItem(MelodicSegmentKind.WideBody)
        ]),
        ("Inflection", [
            new MelodicSegmentPaletteItem(MelodicSegmentKind.Flexa),
            new MelodicSegmentPaletteItem(MelodicSegmentKind.Mediatio),
            new MelodicSegmentPaletteItem(MelodicSegmentKind.InternalMelisma)
        ]),
        ("Terminal", [
            new MelodicSegmentPaletteItem(MelodicSegmentKind.Preparatio),
            new MelodicSegmentPaletteItem(MelodicSegmentKind.Termination),
            new MelodicSegmentPaletteItem(MelodicSegmentKind.ConjunctiveClosure),
            new MelodicSegmentPaletteItem(MelodicSegmentKind.SoftDescentClosure),
            new MelodicSegmentPaletteItem(MelodicSegmentKind.FinalisLandingClosure),
            new MelodicSegmentPaletteItem(MelodicSegmentKind.EmphaticFinalisLandingClosure)
        ]),
        ("Appendage", [
            new MelodicSegmentPaletteItem(MelodicSegmentKind.Cauda),
            new MelodicSegmentPaletteItem(MelodicSegmentKind.TerminalMelismaAppendage),
            new MelodicSegmentPaletteItem(MelodicSegmentKind.CadentialExtension)
        ])
    ];
}
