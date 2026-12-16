using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Models;

/// <summary>
/// Immutable reverse structural link stamped onto each sounding surface event
/// (and the corresponding <see cref="TimedPitchEntry"/>) so the outer
/// leaves of the deep-structure tree can be traced upward to their
/// originating word through the schematic layer.
///
/// <para>The link is intentionally id-based rather than a direct object
/// reference: schematics are immutable value records and word nodes live
/// in the structural tree, so threading a hard reference would create
/// retention cycles and complicate serialization. Resolving a progenitor
/// link back to its source therefore goes:
/// <c>EntryIndex</c> → <c>SchematicId</c> → cached <see cref="ChantSchematic"/>
/// (e.g. <see cref="Zylafaun.ViewModels.ChantStudio.WordNode.LastSchematic"/>)
/// → <c>SourceWordId</c> → <see cref="DeepStructureNode"/> lookup by id.</para>
/// </summary>
/// <param name="SchematicId">
/// Stable identifier of the <see cref="ChantSchematic"/> that produced
/// this note. Matches <see cref="ChantSchematic.SchematicId"/>.
/// </param>
/// <param name="SourceWordId">
/// <see cref="DeepStructureNode.Id"/> of the originating
/// <see cref="Zylafaun.ViewModels.ChantStudio.WordNode"/>, or
/// <c>null</c> when the schematic was not produced by a word node
/// (e.g. corpus playback, ad-hoc generation).
/// </param>
/// <param name="EntryIndex">
/// Zero-based index of the originating
/// <see cref="TimedPitchEntry"/> within
/// <see cref="SchematicProcessorOutput.Entries"/>. Lets a surface event
/// be aligned back to the exact note slot in the schematic, which is
/// what enables shape-free reverse-lookup of structural metadata
/// (segment kind, phrase component, cadence flags, etc.).
/// </param>
/// <param name="SegmentKind">
/// The melodic segment kind that sourced the schematic. Duplicated here
/// so a downstream consumer can answer "what kind of word produced this
/// note?" without resolving back through the tree.
/// </param>
/// <param name="PhraseComponent">
/// The phrase component that contained the source word at emission time.
/// Same rationale as <paramref name="SegmentKind"/>: a fast local hint
/// for tools that don't want to do a full upward tree walk.
/// </param>
/// <param name="AttackSubIndex">
/// Which sounding of a repercussed (strophic) note this surface event is: 0 for the
/// first/only attack, 1 or 2 for the tail soundings of a bistropha/tristropha. With
/// repercussion expansion, several surface events share one <see cref="EntryIndex"/>
/// (the single structural note slot); this disambiguates them. 0 for every ordinary
/// note, so non-repercussed material is byte-identical.
/// </param>
/// <param name="SourceTag">
/// D483 (2026-11-10): the source word's material tag, copied from
/// <see cref="ChantSchematic.CentoReference"/> — which cell set (<c>cell:Mediatio/Tenor@m1</c>),
/// which stored word (<c>word store:Mediation|m1|37|12|58</c>: its stored position, mode,
/// occurrences, chants, and how many stored words fit the slot), or which profile figure
/// (<c>profile:Gregorian figure</c>). Null when the word records none (a walked word) or on
/// notes written before it. Read by the Event Data dialog's Annotations tab to say where the
/// note came from and why it was chosen (<c>ChantNoteExplanation</c>). Persisted.
/// </param>
/// <param name="Degree">
/// D483 first amendment (2026-11-10): the note's scale degree counted from the mode's final as
/// generated (0 = the final, negative below it), so the Annotations tab can say what the note is
/// in the mode — the final, the reciting tone. Null on notes written before it. Persisted.
/// </param>
/// <param name="Mode">
/// D483 first amendment: the mode (1–8, Aeolian 9) the note's word was made in; 0 when unknown.
/// Persisted.
/// </param>
/// <param name="RecitedDegree">
/// D488: for a note of a recitation word (Tenor, Flexa), the degree the word recites on — the
/// note it sounds most (<c>Grammar.RecitationOrnament.RecitedDegree</c>), which need not be the
/// mode's reciting tone; null on every other note. The Annotations tab measures a recitation's
/// ornaments from it. Persisted.
/// </param>
public readonly record struct ProgenitorLink(
    Guid SchematicId,
    string? SourceWordId,
    int EntryIndex,
    MelodicSegmentKind SegmentKind,
    PhraseComponentKind PhraseComponent,
    int AttackSubIndex = 0,
    string? SourceTag = null,
    int? Degree = null,
    int Mode = 0,
    int? RecitedDegree = null)
{
    /// <summary>
    /// The provenance a trailing rest inherits from the note it breathes after:
    /// the same source word, schematic, segment and phrase, but <see cref="EntryIndex"/>
    /// forced to <c>-1</c> to mark "a rest, not a schematic degree" (ISS-075 / ISS-076).
    ///
    /// <para>This is the single definition of the rule "a level's terminating rest belongs
    /// to the terminal word." Both the emitter (which stamps the rest at generation) and the
    /// gap-fill (which re-materializes it on merge/load) derive the owner from the note
    /// immediately before the rest — so re-stamping a gap reproduces the original emission
    /// stamp exactly. Returns <c>null</c> when the preceding note carries no provenance
    /// (e.g. a leading silence with no word before it).</para>
    /// </summary>
    public static ProgenitorLink? ForTrailingRest(ProgenitorLink? precedingNoteLink)
        => precedingNoteLink is { } link
            ? link with { EntryIndex = -1 }
            : (ProgenitorLink?)null;
}
