using System.Collections.Generic;

namespace Zylafaun.Models.Curves
{
    // ============================================================================
    // LEGACY LOAD FORMAT ONLY (ruling D104, 2026-08-05).
    //
    // The VelocityAftertouchEnvelope class that lived here — a single
    // composition-wide list of onset times with one velocity value per onset,
    // merged across all voice channels — is retired. Velocity is note data: it
    // lives on ZyNote.Velocity (with ZyNote.SemiologicalOffset as the
    // interpreter's separate additive term, ZyNote.EffectiveVelocity as the
    // sounding value), and aftertouch lives on ZyNote.AftertouchAnchors /
    // AftertouchSegmentKinds. The velocity lane is a view of the notes.
    //
    // The snapshot types below remain ONLY so melody-asset files saved before
    // D104 (ISS-022 velocity-lane persistence) still deserialize; on load their
    // values are applied once onto the matching notes and new saves never write
    // them. Do not add new writers.
    // ============================================================================

    /// <summary>Legacy (pre-D104) per-onset velocity entry. Chronon is absolute.</summary>
    public readonly record struct VelocityEntry(ulong Chronon, double Velocity);

    /// <summary>Legacy (pre-D104) aftertouch entry. Both chronons are absolute;
    /// OwnerChronon is the onset of the note the anchor rode between.</summary>
    public readonly record struct AftertouchEntry(ulong OwnerChronon, ulong Chronon, double Velocity);

    /// <summary>Legacy (pre-D104) sub-segment interpolation kind entry.</summary>
    public readonly record struct SegmentKindEntry(ulong OwnerChronon, int SubIndex, AftertouchSegmentKind Kind);

    /// <summary>
    /// Legacy (pre-D104) snapshot of velocity-lane edits, persisted in melody
    /// assets (ISS-022). Read-only compatibility: applied onto the notes at load.
    /// </summary>
    public sealed class VelocityEnvelopeSnapshot
    {
        public double DefaultVelocity { get; set; } = 0.5;
        public List<VelocityEntry> Velocities { get; set; } = new();
        public List<AftertouchEntry> Aftertouch { get; set; } = new();
        public List<SegmentKindEntry> SegmentKinds { get; set; } = new();

        public bool IsEmpty => Velocities.Count == 0 && Aftertouch.Count == 0 && SegmentKinds.Count == 0;
    }
}
