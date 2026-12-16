namespace Zylafaun.Views.Controls.StructuralTimeline;

/// <summary>
/// Represents the texture state (information density) for a phrase component.
/// Acts as a filter determining which intra-phrase cells are available and how
/// they interact with the structural arch, per MelodicArchitectureAndModalLogic.md.
/// </summary>
public enum TextureState
{
    /// <summary>
    /// Recitative Logic (The Discursive State): Maximum information density with minimal melodic kinetic energy.
    /// Used when the primary goal is delivery of text-rhythm material.
    /// Melody dominated by the Tuba (Tenor) with restricted pitch variation.
    /// Droppable components: primarily single-note Punctum cells with simple formulaic cadences.
    /// </summary>
    Recitative,

    /// <summary>
    /// Semi-Ornate Logic (The Balanced State): Moderate kinetic energy balancing information delivery with poetic weight.
    /// Applied when providing distinct melodic identity without obscuring the structural arch.
    /// Employs Neumatic Texture (2-4 notes per syllable) with semi-equalist motion.
    /// Droppable components: Compound Neume Clusters (Torculus, Porrectus) for neighbor-tone decoration.
    /// </summary>
    SemiOrnate,

    /// <summary>
    /// Ornate Logic (The Prolongation State): Low information density with high melodic kinetic energy.
    /// Applied for reflection upon or prolongation of a structural nucleus.
    /// Characterized by Melismatic Texture (5-60+ notes per syllable).
    /// Droppable components: Long Melismas and the Jubilus, typically centonized from mode-specific formulaic clusters.
    /// </summary>
    Ornate
}
