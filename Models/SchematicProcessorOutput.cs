using System.Collections.Immutable;

namespace Zylafaun.Models;

/// <summary>
/// Immutable output produced by a <see cref="SchematicProcessor"/>.
///
/// Contains a sequence of timed pitch entries — each with an absolute MIDI pitch,
/// chronon start/duration, accent level, and target surface channel — ready for
/// integration into the composition blackboard.
///
/// Design note: per the copilot-instructions, generators do NOT write directly to
/// surface channels.  This output is handed to the blackboard system which splices
/// the entries into the composition's surface channel bars.
/// </summary>
public sealed record SchematicProcessorOutput
{
    /// <summary>
    /// The timed entries produced by the SchematicProcessor.
    /// Ordered by <see cref="TimedPitchEntry.ChrononStart"/>.
    /// </summary>
    public required ImmutableArray<TimedPitchEntry> Entries { get; init; }

    /// <summary>
    /// Total chronon span covered by all entries.
    /// Equals the SchematicProcessor node's Length.
    /// </summary>
    public ulong TotalChronons { get; init; }

    /// <summary>
    /// The mode used for degree → MIDI conversion.
    /// </summary>
    public int Mode { get; init; }

    /// <summary>
    /// MIDI note number of the modal finalis used for degree → MIDI conversion.
    /// </summary>
    public int FinalisMidi { get; init; }

    /// <summary>
    /// Local asset name ID that identifies this melody in the resource list.
    /// Null when the output has not been associated with a named resource.
    /// </summary>
    public string? ResourceNameId { get; init; }

    /// <summary>
    /// The structural flags of each entry, one per entry (repercussion soundings expanded,
    /// closure-policy bridge notes included) — what marks a cadence note. Empty when the
    /// word carried no flags. Read by the phrase's cadence approach (D434).
    /// </summary>
    public ImmutableArray<Zylafaun.DataAnalytics.Tonal.ChantNoteFlags> NoteFlags { get; init; }
        = ImmutableArray<Zylafaun.DataAnalytics.Tonal.ChantNoteFlags>.Empty;

    /// <summary>
    /// Per entry: true on the lengthened last sounding of a repercussion run (D278), after
    /// which a cadence approach begins. Empty when the word has no such sounding.
    /// </summary>
    public ImmutableArray<bool> ApproachStartsAfter { get; init; } = ImmutableArray<bool>.Empty;
}

/// <summary>
/// A single timed entry in the SchematicProcessor output.
/// Represents one note or rest to be placed on the composition surface.
/// All temporal values are in chronons (composition mode).
///
/// <para>When <see cref="MidiPitch"/> equals <see cref="RestPitch"/> (-1),
/// the entry represents a rest (phrase boundary, breath mark, etc.) rather
/// than a sounding note.  The generator is responsible for filling the
/// entire timeline — every chronon must be covered by either a note or
/// a rest entry.</para>
/// </summary>
public readonly record struct TimedPitchEntry(
    int MidiPitch,
    ulong ChrononStart,
    ulong ChrononDuration,
    double AccentWeight,
    int TargetChannel)
{
    /// <summary>
    /// Sentinel <see cref="MidiPitch"/> value indicating this entry is a rest,
    /// not a sounding note.  Valid MIDI pitches are 0–127.
    /// </summary>
    public const int RestPitch = -1;

    /// <summary>Returns <c>true</c> when this entry represents a rest.</summary>
    public bool IsRest => MidiPitch == RestPitch;

    /// <summary>
    /// <c>true</c> when this rest entry stands for a HOLE — a user-emptied phrase/word slot
    /// (a deleted sub-unit that holds its duration), as opposed to a generated breath/incisio/
    /// cadence rest. Always a rest (<see cref="IsRest"/> implied). Carried so the emitter can
    /// publish the slot's span and the load-time gap-fill can render it as a
    /// <see cref="Zylafaun.Models.ZyArtifact"/> rather than a <see cref="Zylafaun.Models.ZyRest"/>
    /// on the pseudo-metric channel. Default <c>false</c>.
    /// </summary>
    public bool IsHole { get; init; }

    /// <summary>
        /// Optional reverse structural link to the originating schematic and word.  Stamped by
    /// <see cref="SchematicProcessor"/> for every sounding note so that the
    /// emitted surface event can be searched upward through the schematic
    /// layer to the word that produced it.  Rest entries carry no
        /// progenitor link — they are timeline filler, not generated material.
    /// </summary>
    public ProgenitorLink? ProgenitorLink { get; init; }

    /// <summary>
    /// The D124 chant role record for this note (the chant vocabulary's
    /// annotation payload), stamped by <see cref="SchematicProcessor"/> for
    /// every sounding note and copied verbatim onto the emitted surface event.
    /// Rest entries stay untagged. Defaults to
    /// <see cref="NoteRoleRecord.Untagged"/> so paths that never mint roles
    /// remain byte-identical.
    /// </summary>
    public NoteRoleRecord Role { get; init; } = NoteRoleRecord.Untagged;
}
