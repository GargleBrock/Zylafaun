using System.Collections.Generic;

namespace Zylafaun.Models.Sketch
{
    /// <summary>
    /// One draggable entry in the Construct-Custom palette: a section kind
    /// with its display identity. GlyphLetter is the letter shown in the square
    /// palette block (parallel to the chant palette's lettered squares); the
    /// palette maps Category to the same colors the chant palette uses.
    /// </summary>
    public sealed record FormSectionArchetype(
        FormSectionKind Kind,
        string DisplayName,
        string GlyphLetter,
        FormSectionCategory Category,
        string Description,
        double DefaultWeight);

    /// <summary>
    /// The initial section vocabulary for constructing arbitrary forms
    /// (AESTHETIC_REGIONS_MODEL.md §9, set 2026-07-04). This is the source the
    /// Construct-Custom palette is populated from. Deliberately small; revise
    /// from real sketching experience rather than speculation.
    /// </summary>
    public static class FormSectionLibrary
    {
        public static IReadOnlyList<FormSectionArchetype> All { get; } = new[]
        {
            new FormSectionArchetype(
                FormSectionKind.Section, "Section", "S",
                FormSectionCategory.Neutral,
                "A neutral section; give it functional meaning later, or leave " +
                "it purely structural.",
                1.0),

            new FormSectionArchetype(
                FormSectionKind.Introduction, "Introduction", "I",
                FormSectionCategory.Initial,
                "Prefatory material that frames what follows; typically lighter " +
                "weight than a statement.",
                0.5),

            new FormSectionArchetype(
                FormSectionKind.Statement, "Statement", "A",
                FormSectionCategory.Initial,
                "Presents primary material — the section that later sections " +
                "refer back to.",
                1.0),

            new FormSectionArchetype(
                FormSectionKind.Contrast, "Contrast", "B",
                FormSectionCategory.Medial,
                "Departs from stated material: another key area, character, or texture.",
                1.0),

            new FormSectionArchetype(
                FormSectionKind.Return, "Return", "A′",
                FormSectionCategory.Terminal,
                "Restates earlier material, literally or varied; set which label it restates.",
                1.0),

            new FormSectionArchetype(
                FormSectionKind.Transition, "Transition", "T",
                FormSectionCategory.Connective,
                "Connective passage carrying one section into the next; typically brief.",
                0.25),

            new FormSectionArchetype(
                FormSectionKind.Closing, "Closing", "C",
                FormSectionCategory.Terminal,
                "Terminal material that ends a span: codetta at small scale, coda at large.",
                0.5),
        };
    }
}
