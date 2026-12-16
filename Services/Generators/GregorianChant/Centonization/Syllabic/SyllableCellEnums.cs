namespace Zylafaun.Services.Generators.GregorianChant.Centonization.Syllabic;

// Closed vocabularies for the chant-cell layer.
//
// Each value here is a contract: downstream realization/centonization code is
// expected to know what to do with it. Adding a new member is a deliberate act
// that the compiler and the consuming subsystems get to weigh in on -- exactly
// the property strings would not give us. The "Unknown" sentinel exists so that
// forward-tolerant loaders can surface unrecognised tokens in the editor
// rather than crashing.

/// <summary>Discriminator for which subsystem a cell belongs to.</summary>
public enum CellKind
{
    Unknown = 0,
    FinalResolutionCell,
}

/// <summary>The intended musical / centonization use of a cell.</summary>
public enum CellFunction
{
    Unknown = 0,
    Mediatio,
    PhraseFinal,

    // Preparatory phrase-opening / pre-cadential approach. No built-in cells exist
    // for this slot yet; the planner returns a structured Missing so callers can
    // surface a diagnostic rather than silently fall through.
    Preparatio,
}

/// <summary>The structural pitch the cell is aimed at (relative to the mode).</summary>
public enum CellTargetRole
{
    Unknown = 0,
    Tenor,
    ModeFinal,
}
