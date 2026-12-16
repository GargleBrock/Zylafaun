namespace Zylafaun.Services.Generators.GregorianChant.Structure.Morphology;

// Dimension enums for MelodicMorphologyProfile.
//
// These describe a chant unit purely in melodic-morphological terms — what the
// surface looks like, where it gravitates, how it cadences — with no reference
// to text, prosody, or liturgical placement. Every dimension is a coarse, ordered
// classification chosen so users can read and edit it without needing musicology
// vocabulary specific to any one repertory. The dimensions form a metric space
// (weighted hybrid distance in PhraseStructureMatcher), not a vector space.

/// <summary>
/// Local note-event density per structural unit.
/// Replaces the syllabic / neumatic / melismatic dimension without invoking text.
/// </summary>
public enum MelodicDensity
{
    /// <summary>Few notes per structural unit; recitational surface.</summary>
    Sparse,
    /// <summary>Small note groups, clear contour.</summary>
    Moderate,
    /// <summary>Frequent internal turns, more local pitch activity.</summary>
    Dense,
    /// <summary>Long note-groups, high local motion at cadences and span ends.</summary>
    HighlyOrnate
}

/// <summary>
/// Range of pitch space the unit habitually occupies, expressed in coarse,
/// non-modal terms (no plagal/authentic distinction at this level — that is
/// captured separately by <see cref="ModeBehavior"/>).
/// </summary>
public enum AmbitusClass
{
    Narrow,
    Moderate,
    Wide
}

/// <summary>
/// The dominant melodic shape over a unit.
/// </summary>
public enum ContourClass
{
    /// <summary>Rises to an apex then descends.</summary>
    Arch,
    /// <summary>Generally descending overall.</summary>
    Descent,
    /// <summary>Generally ascending overall.</summary>
    Ascent,
    /// <summary>Circles a structural pitch without strong direction.</summary>
    Circling,
    /// <summary>Oscillates around the tenor / reciting pitch.</summary>
    TenorOscillation,
    /// <summary>Drives toward the final.</summary>
    FinalDirected,
    /// <summary>Built from a chain of reusable melodic formulas.</summary>
    FormulaChain
}

/// <summary>
/// How strongly the unit gravitates around the tenor / reciting pitch.
/// </summary>
public enum RecitationDependence
{
    /// <summary>Free melodic motion; tenor barely felt.</summary>
    None,
    /// <summary>Tenor present as a structural pole among others.</summary>
    Light,
    /// <summary>Long stability around the reciting pitch.</summary>
    Strong,
    /// <summary>The unit is essentially a recitation around the tenor with cadential inflections.</summary>
    Dominant
}

/// <summary>
/// What kind of pitch the unit's cadences prefer to land on.
/// </summary>
public enum CadentialGoal
{
    Final,
    Tenor,
    Mediant,
    Participant,
    Subfinal,
    /// <summary>Cadence shape is determined by a learned formula rather than a degree.</summary>
    FormulaSpecific
}

/// <summary>
/// How active the local note surface is relative to structural motion.
/// </summary>
public enum OrnamentLoad
{
    Low,
    Moderate,
    High,
    Saturated
}

/// <summary>
/// Whether the unit should be built from reusable melodic cells or freer
/// modal motion.
/// </summary>
public enum FormulaDependence
{
    /// <summary>Free modal motion; formulas not used.</summary>
    Free,
    /// <summary>Some formulas at boundaries, free motion in between.</summary>
    BoundaryFormulas,
    /// <summary>Most material assembled from reusable cells.</summary>
    Pervasive
}

/// <summary>
/// The structural scale at which the unit operates.
/// </summary>
public enum BoundaryScale
{
    Cell,
    Subphrase,
    Phrase,
    Cadence,
    LargerSpan
}

/// <summary>
/// How the unit handles repetition / return.
/// </summary>
public enum RepetitionBehavior
{
    /// <summary>No structural repetition; through-motion.</summary>
    Through,
    /// <summary>Paired repetition of contour units.</summary>
    Paired,
    /// <summary>A reprise of earlier material.</summary>
    Reprise,
    /// <summary>Responsorial-style return to a refrain shape.</summary>
    Responsorial,
    /// <summary>A reusable melodic skeleton repeated stanza-style.</summary>
    Strophic
}

/// <summary>
/// How strongly the modal poles (final / tenor) organize the unit's phrase shape.
/// Replaces the authentic / plagal / formal-module taxonomy without invoking
/// liturgical frame names.
/// </summary>
public enum ModeBehavior
{
    /// <summary>Modal poles are weakly felt; surface contour dominates.</summary>
    Weak,
    /// <summary>Final and tenor are clearly polarized; standard modal declaration.</summary>
    Polarized,
    /// <summary>Tenor dominates; final used mainly at closure.</summary>
    TenorDominant,
    /// <summary>Final dominates; tenor visited but not insisted on.</summary>
    FinalDominant,
    /// <summary>Modal poles are subordinate to a learned formula vocabulary.</summary>
    FormulaSubordinated
}
