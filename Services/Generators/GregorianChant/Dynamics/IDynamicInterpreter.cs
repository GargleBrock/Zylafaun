using System.Collections.Generic;

namespace Zylafaun.Services.Generators.GregorianChant.Dynamics;

/// <summary>
/// Computes per-note signed MIDI offsets for a generated chant from per-note
/// accent data. Three planned implementations (Solesmes, Semiological,
/// PseudoMetric) are selected independently from rhythmic-interpretation method
/// via the <see cref="DynamicInterpretationMethod"/> enum. See
/// <c>project_dynamics_interpretation_plan</c> memory for the architectural
/// contract.
///
/// <para>The offset is added by the composer (<c>PianoRollView.ComputeVelocityWrites</c>)
/// to the gestural envelope velocity (Min/Mid/Max arch + pitch contour) before
/// the final 0..127 clamp. Interpreters never clamp themselves — they produce
/// a clean signed delta that composes additively with the macro layer.</para>
/// </summary>
public interface IDynamicInterpreter
{
    /// <summary>
    /// Produce one signed MIDI offset per sounding note. Output length must
    /// equal <paramref name="accentData"/>'s length. Values are unbounded;
    /// the composer is responsible for the final clamp.
    /// </summary>
    int[] ComputeOffsets(IReadOnlyList<ChantNoteAccentData> accentData);
}

/// <summary>
/// User-selectable dynamic-interpretation method. The post-emission pass runs
/// per <see cref="ChantGenerationOptions.DynamicInterpretation"/> and stamps
/// each note's <c>ZyNote.SemiologicalOffset</c> (or equivalent) from the
/// chosen interpreter. The dialog-driven envelope composer adds that offset
/// to its arch velocity before clamping.
/// </summary>
public enum DynamicInterpretationMethod
{
    /// <summary>
    /// No interpreter runs. Notes carry <c>null</c> semiological offsets, which
    /// the composer treats as zero. The envelope arch is the sole velocity
    /// contributor.
    /// </summary>
    None = 0,

    /// <summary>
    /// Semiological — three-tier interpretation that recreates Solesmes/Cardine
    /// semiological-school dynamics from neume position, contour, and prosody.
    /// Default.
    /// </summary>
    Semiological = 1,

    /// <summary>Solesmes phrase-arch — placeholder; not yet implemented.</summary>
    Solesmes = 2,

    /// <summary>PseudoMetric duration-driven — placeholder; not yet implemented.</summary>
    PseudoMetric = 3,
}
