using System;

namespace Zylafaun.Models
{
    /// <summary>
    /// One tone of a composition's FROZEN embedded source (ruling D124.2; built
    /// with the counterpoint thread's Stage C): the cantus-firmus chant EXACTLY
    /// as it stood before the C12 normalization — absolute time, duration,
    /// pitch and tie flags, one entry per stored note in absolute-time order.
    /// Per-note provenance (<see cref="NoteProvenance.SourceIndex"/>) points
    /// into this list by plain index, which is safe because the list is frozen
    /// by construction: written once when the piece is assembled (and by the
    /// file loader), touched by no editing surface. Tie flags are kept so a
    /// reader can walk a tied chain from its head — a provenance index always
    /// names a chain HEAD, and the Right/Left flags recover the rest of the
    /// sound (the D124.3.5 chain-head reading). Persisted in saved
    /// compositions: rows are append-only in meaning — never reorder.
    /// </summary>
    public readonly record struct CantusSourceTone(
        ulong StartChronons, ulong DurationChronons, int Pitch, TieFlags Tie);
}
