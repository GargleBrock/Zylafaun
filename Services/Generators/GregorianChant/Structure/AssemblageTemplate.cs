using System.Collections.Frozen;
using System.Collections.Immutable;

namespace Zylafaun.Services.Generators.GregorianChant.Structure;

/// <summary>
/// Defines a single slot in an assemblage template.
/// Each slot represents a chant unit that occupies a position in the liturgical sequence.
/// </summary>
/// <param name="Kind">The <see cref="ChantLevelKind"/> for this slot.</param>
/// <param name="Label">Display label for this slot (e.g., "Antiphon Repeat").</param>
/// <param name="IsReprise">True if this slot reprises an earlier slot's material.</param>
/// <param name="RepriseSourceIndex">Index of the slot being reprised (0-based), or -1 if not a reprise.</param>
/// <param name="Group">
/// The performing group tradition assigns this slot when it differs from what the slot's Kind implies
/// (ruling A22 table) — e.g. a Responsory-kind Verse slot is sung by the solo choir. Null = derive
/// from the Kind. Copied onto the created unit as its performing-group override, which the
/// responsorial-section tag derivation reads first.
/// </param>
public readonly record struct AssemblageSlot(
    ChantLevelKind Kind,
    string Label,
    bool IsReprise = false,
    int RepriseSourceIndex = -1,
    Zylafaun.Models.PerformingGroup? Group = null);

/// <summary>
/// Defines the aural plausibility constraints for an assemblage template.
/// </summary>
/// <param name="RequiresModalUnity">All units must share a single mode.</param>
/// <param name="PrefersModalVariety">Distinct modes across units are preferred.</param>
/// <param name="ModalMatchPairs">Pairs of slot indices where modes must match (e.g., psalm tone matches antiphon).</param>
/// <param name="PreferredDensity">Preferred melodic density hint (null = no preference).</param>
/// <param name="ConsistentDensity">All units should share similar melodic density.</param>
public readonly record struct AssemblageConstraints(
    bool RequiresModalUnity = false,
    bool PrefersModalVariety = false,
    ImmutableArray<(int SlotA, int SlotB)> ModalMatchPairs = default,
    string? PreferredDensity = null,
    bool ConsistentDensity = false)
{
    /// <summary>No constraints.</summary>
    public static AssemblageConstraints None => new();
}

/// <summary>
/// Provides the historically-informed chant unit sequence for each <see cref="AssemblageKind"/>.
/// Used by <see cref="ViewModels.ChantStudio.StructuralTimelineViewModel.FinishTree"/> to
/// populate Level 1 children of the Chant Suite.
/// </summary>
/// <remarks>
/// These templates provide DEFAULT CUSTOMARY behavior, not mandates.
/// Nothing is obligatory — everything is typed, tagged, and parameterized.
/// The system provides historically-informed defaults but users retain full creative control.
/// </remarks>
public static class AssemblageTemplate
{
    // ═══════════════════════════════════════════════════════════════════════
    // Template registry
    // ═══════════════════════════════════════════════════════════════════════

    private static readonly FrozenDictionary<AssemblageKind, ImmutableArray<AssemblageSlot>> _templates =
        BuildTemplates();

    private static readonly FrozenDictionary<AssemblageKind, AssemblageConstraints> _constraints =
        BuildConstraints();

    /// <summary>
    /// Returns the slot sequence for the specified assemblage kind.
    /// </summary>
    public static ImmutableArray<AssemblageSlot> GetSlots(AssemblageKind kind)
        => _templates.TryGetValue(kind, out var slots) ? slots : _templates[AssemblageKind.Antiphonal];

    /// <summary>
    /// Returns the <see cref="ChantLevelKind"/> sequence for the specified assemblage kind.
    /// Convenience method that extracts just the kind from each slot.
    /// </summary>
    public static ImmutableArray<ChantLevelKind> GetChantUnitSequence(AssemblageKind kind)
        => [.. GetSlots(kind).Select(s => s.Kind)];

    /// <summary>
    /// Returns the aural plausibility constraints for the specified assemblage kind.
    /// </summary>
    public static AssemblageConstraints GetConstraints(AssemblageKind kind)
        => _constraints.TryGetValue(kind, out var c) ? c : AssemblageConstraints.None;

    /// <summary>
    /// All available assemblage kinds.
    /// </summary>
    public static IReadOnlyList<AssemblageKind> All { get; } =
        Enum.GetValues<AssemblageKind>().ToImmutableArray();

    // ═══════════════════════════════════════════════════════════════════════
    // Template definitions
    // ═══════════════════════════════════════════════════════════════════════

    private static FrozenDictionary<AssemblageKind, ImmutableArray<AssemblageSlot>> BuildTemplates()
    {
        var dict = new Dictionary<AssemblageKind, ImmutableArray<AssemblageSlot>>
        {
            // 1. Antiphonal (Standard):
            //    [Antiphon] → [Psalm/Canticle Tone] → [Gloria Patri Tone] → [Antiphon Repeat]
            [AssemblageKind.Antiphonal] =
            [
                new(ChantLevelKind.Antiphon,    "Antiphon"),
                new(ChantLevelKind.PsalmTone,   "Psalm Tone"),
                new(ChantLevelKind.GloriaPatri, "Gloria Patri"),
                new(ChantLevelKind.Antiphon,    "Antiphon Repeat", IsReprise: true, RepriseSourceIndex: 0)
            ],

            // 2. Responsorial (Prolix / Great Responsory):
            //    [Respond] → [Verse] → [Repetenda (Partial Respond)]
            [AssemblageKind.ResponsorialProlix] =
            [
                new(ChantLevelKind.Responsory,  "Respond"),
                new(ChantLevelKind.Responsory,  "Verse", Group: Zylafaun.Models.PerformingGroup.SoloistChoir),
                new(ChantLevelKind.Responsory,  "Repetenda", IsReprise: true, RepriseSourceIndex: 0)
            ],

            // 3. Responsorial (Short):
            //    [Respond] → [Verse] → [Respond Repeat]
            [AssemblageKind.ResponsorialShort] =
            [
                new(ChantLevelKind.Responsory,  "Respond"),
                new(ChantLevelKind.Responsory,  "Verse", Group: Zylafaun.Models.PerformingGroup.SoloistChoir),
                new(ChantLevelKind.Responsory,  "Respond Repeat", IsReprise: true, RepriseSourceIndex: 0)
            ],

            // 4. Mass Ordinary (Cyclic):
            //    [Kyrie] → [Gloria] → [Credo] → [Sanctus] → [Agnus Dei]
            [AssemblageKind.MassOrdinary] =
            [
                new(ChantLevelKind.Kyrie,           "Kyrie"),
                new(ChantLevelKind.GloriaInExcelsis, "Gloria"),
                new(ChantLevelKind.Credo,           "Credo"),
                new(ChantLevelKind.Sanctus,         "Sanctus"),
                new(ChantLevelKind.AgnusDei,        "Agnus Dei")
            ],

            // 5. Mass Proper (Variable):
            //    [Introit] → [Gradual] → [Alleluia] → [Offertory] → [Communion]
            [AssemblageKind.MassProper] =
            [
                new(ChantLevelKind.Introit,    "Introit"),
                new(ChantLevelKind.Gradual,    "Gradual"),
                new(ChantLevelKind.Alleluia,   "Alleluia"),
                new(ChantLevelKind.Offertory,  "Offertory"),
                new(ChantLevelKind.Communion,  "Communion")
            ],

            // 6. Strophic (Hymnal):
            //    [Stanza] → [Stanza] → [Stanza] → [Amen]
            [AssemblageKind.Strophic] =
            [
                new(ChantLevelKind.Hymn,              "Stanza 1"),
                new(ChantLevelKind.Hymn,              "Stanza 2"),
                new(ChantLevelKind.Hymn,              "Stanza 3"),
                new(ChantLevelKind.BenedicamusDomino, "Amen")
            ],

            // 7. Directum (Tract):
            //    [Verse 1] → [Verse 2] → [Verse 3] → [Verse 4]
            [AssemblageKind.Directum] =
            [
                new(ChantLevelKind.Tract, "Verse 1"),
                new(ChantLevelKind.Tract, "Verse 2"),
                new(ChantLevelKind.Tract, "Verse 3"),
                new(ChantLevelKind.Tract, "Verse 4")
            ],

            // 8. Litany (Iterative):
            //    [Invocation] → [Response] → [Invocation] → [Response]
            [AssemblageKind.LitanyIterative] =
            [
                new(ChantLevelKind.Litany, "Invocation"),
                new(ChantLevelKind.Litany, "Response"),
                new(ChantLevelKind.Litany, "Invocation"),
                new(ChantLevelKind.Litany, "Response")
            ]
        };

        return dict.ToFrozenDictionary();
    }

    // ═══════════════════════════════════════════════════════════════════════
    // Aural plausibility constraints
    // ═══════════════════════════════════════════════════════════════════════

    private static FrozenDictionary<AssemblageKind, AssemblageConstraints> BuildConstraints()
    {
        var dict = new Dictionary<AssemblageKind, AssemblageConstraints>
        {
            // Antiphonal: Psalm Tone (slot 1) must match Antiphon (slot 0) mode;
            //             Termination must lead to Antiphon initial.
            [AssemblageKind.Antiphonal] = new(
                RequiresModalUnity: true,
                ModalMatchPairs: [(0, 1), (0, 2)]),

            // Responsorial (Prolix): Verse (slot 1) must match Respond (slot 0) mode.
            [AssemblageKind.ResponsorialProlix] = new(
                RequiresModalUnity: true,
                ModalMatchPairs: [(0, 1)]),

            // Responsorial (Short): Verse (slot 1) must match Respond (slot 0) mode.
            [AssemblageKind.ResponsorialShort] = new(
                RequiresModalUnity: true,
                ModalMatchPairs: [(0, 1)]),

            // Mass Ordinary: No modal constraint; consistent melodic density.
            [AssemblageKind.MassOrdinary] = new(
                ConsistentDensity: true,
                PreferredDensity: "Neumatic"),

            // Mass Proper: Modal variety preferred; high melodic density.
            [AssemblageKind.MassProper] = new(
                PrefersModalVariety: true,
                PreferredDensity: "Melismatic"),

            // Strophic: All stanzas share the same mode.
            [AssemblageKind.Strophic] = new(
                RequiresModalUnity: true),

            // Directum: All verses share the same formulaic mode (typically Mode 2 or 8).
            [AssemblageKind.Directum] = new(
                RequiresModalUnity: true),

            // Litany: All invocations/responses share the same mode.
            [AssemblageKind.LitanyIterative] = new(
                RequiresModalUnity: true)
        };

        return dict.ToFrozenDictionary();
    }
}
