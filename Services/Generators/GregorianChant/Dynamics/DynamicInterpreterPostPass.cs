using System;
using System.Collections.Generic;
using Zylafaun.Models;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Generators.GregorianChant.Dynamics;

/// <summary>
/// Post-emission pass that runs an <see cref="IDynamicInterpreter"/> across a
/// unit's notes and stamps the computed signed MIDI offsets onto the unit's
/// emitted <see cref="ZyNote"/> events via <c>ZyNote.SemiologicalOffset</c>.
/// The dialog-driven envelope composer reads those offsets later and adds them
/// to the gestural arch velocity before the final 0..127 clamp.
///
/// <para><b>Lookup contract.</b> Each emission event carries a
/// <see cref="ProgenitorLink"/> identifying its source schematic
/// (<see cref="ProgenitorLink.SchematicId"/>) and the note's index inside
/// that schematic's <see cref="Models.SchematicProcessorOutput.Entries"/>
/// array (<see cref="ProgenitorLink.EntryIndex"/>). Tie segments inherit the
/// same link, so all segments of a split note receive the same offset.</para>
///
/// <para><b>No clamping.</b> The interpreter emits unbounded signed deltas;
/// the composer's final clamp is the only one. When the user-chosen Max plus
/// the offset would exceed 127 the composer reports it; the offset itself is
/// never silently truncated.</para>
/// </summary>
public static class DynamicInterpreterPostPass
{
    /// <summary>
    /// Apply interpreter-computed offsets to every emission produced from
    /// <paramref name="units"/>. The two lists are zipped in order; if their
    /// lengths differ the shorter one wins (defensive — matches what the
    /// coordinator pipeline produces in normal use).
    /// </summary>
    public static void Apply(
        IReadOnlyList<ChantMelodyGenerator.ChantUnitResult> units,
        IReadOnlyList<SurfaceEmission> emissions,
        DynamicInterpretationMethod method,
        SemiologicalDynamicsConfig? semiologicalConfig = null)
    {
        if (method == DynamicInterpretationMethod.None) return;
        if (units is null || emissions is null) return;

        IDynamicInterpreter interpreter = method switch
        {
            DynamicInterpretationMethod.Semiological =>
                new SemiologicalDynamicInterpreter(semiologicalConfig),
            // Solesmes / PseudoMetric not yet implemented — fall back to no-op.
            _ => throw new NotSupportedException(
                $"Dynamic interpreter '{method}' is not yet implemented."),
        };

        int unitsTouched = Math.Min(units.Count, emissions.Count);
        for (int i = 0; i < unitsTouched; i++)
            ApplyToUnit(units[i], emissions[i], interpreter);
    }

    /// <summary>
    /// Returns the number of events whose semiological offset was stamped, or
    /// -1 when the unit / emission was empty and the call short-circuited.
    /// </summary>
    private static int ApplyToUnit(
        ChantMelodyGenerator.ChantUnitResult unit,
        SurfaceEmission emission,
        IDynamicInterpreter interpreter)
    {
        if (unit.Words.Count == 0) return -1;
        if (emission.Events.Length == 0) return -1;

        var bundle = ChantNoteAccentDataBuilder.BuildForUnit(unit);
        if (bundle.Flat.Length == 0) return -1;

        int[] offsets = interpreter.ComputeOffsets(bundle.Flat);
        if (offsets.Length != bundle.Flat.Length) return -1;

        // Split flat offsets back per-schematic so we can look up by
        // (SchematicId, EntryIndex) — the natural progenitor-link join.
        var perSchematic = new Dictionary<Guid, int[]>(bundle.Spans.Length);
        foreach (var span in bundle.Spans)
        {
            var slice = new int[span.Length];
            for (int k = 0; k < span.Length; k++)
                slice[k] = offsets[span.StartIndex + k];
            perSchematic[span.SchematicId] = slice;
        }

        int stamped = 0;
        foreach (var evt in emission.Events)
        {
            ProgenitorLink? link = evt switch
            {
                ZyNote zn => zn.ProgenitorLink,
                ZyAMNote za => za.ProgenitorLink,
                _ => null,
            };
            if (link is not { } l) continue;
            if (!perSchematic.TryGetValue(l.SchematicId, out var slice)) continue;
            if (l.EntryIndex < 0 || l.EntryIndex >= slice.Length) continue;

            int offset = slice[l.EntryIndex];
            switch (evt)
            {
                case ZyNote zn:
                    // ZyNote flows through the dialog's envelope composer
                    // (PianoRollView.ComputeVelocityWrites), which reads
                    // SemiologicalOffset and adds it to the arch velocity
                    // before the final clamp. Don't touch Velocity here.
                    zn.SemiologicalOffset = offset;
                    stamped++;
                    break;
                case ZyAMNote za:
                    // ZyAMNote (a-metric chant) is not sculpted by the
                    // dialog's envelope, so the offset has to be baked into
                    // Velocity directly to reach the MIDI output. Clamp here
                    // — ZyAMNote.Velocity is an auto-property without one.
                    za.Velocity = Math.Clamp(za.Velocity + offset, 0, 127);
                    stamped++;
                    break;
            }
        }
        return stamped;
    }
}
