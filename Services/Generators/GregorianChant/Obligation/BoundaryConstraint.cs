namespace Zylafaun.Services.Generators.GregorianChant.Obligation;

/// <summary>
/// Defines the scope of a boundary constraint.
/// </summary>
public enum BoundaryScope
{
    /// <summary>
    /// Constraint applies only to the immediately following component.
    /// </summary>
    NextOnly,

    /// <summary>
    /// Constraint persists until explicitly cleared or satisfied.
    /// </summary>
    Persistent
}

/// <summary>
/// Represents a boundary constraint emitted by a component (typically a cadence).
/// Constrains the entry characteristics of subsequent components.
/// </summary>
/// <remarks>
/// From continuity_and_obligation_model.md:
/// Historically named differentiae are simply BoundaryConstraints with strong defaults.
/// Continuity is scored, not required.
/// </remarks>
/// <param name="ContinuityStrength">
/// C ∈ [0,1] — How strongly the constraint influences subsequent entry.
/// Higher values make pitch matching more important.
/// </param>
/// <param name="EntryPitchConstraint">
/// Optional pitch set that the next component should match.
/// When present, S_pitch = match(entryPitchConstraint, X.startPitchSet).
/// </param>
/// <param name="Scope">
/// Whether the constraint applies only to the next component or persists.
/// </param>
/// <param name="NamedDifferentia">
/// Optional metadata identifying a historically named differentia (e.g., "1D", "3a").
/// </param>
public readonly record struct BoundaryConstraint(
    double ContinuityStrength,
    PitchConstraint? EntryPitchConstraint = null,
    BoundaryScope Scope = BoundaryScope.NextOnly,
    string? NamedDifferentia = null)
{
    /// <summary>
    /// Neutral boundary with no constraints (C = 0.5, no pitch constraint).
    /// </summary>
    public static readonly BoundaryConstraint Neutral = new(0.5);

    /// <summary>
    /// Strong boundary typically emitted after a strong cadence (C = 0, resets continuity).
    /// </summary>
    public static readonly BoundaryConstraint StrongClosure = new(0.0);

    /// <summary>
    /// Weak boundary typically emitted after a weak cadence (C = 0.7, allows carryover).
    /// </summary>
    public static readonly BoundaryConstraint WeakClosure = new(0.7);

    /// <summary>
    /// Creates a differentia-style boundary with strong pitch constraint.
    /// </summary>
    /// <param name="entryPitch">Required entry pitch (modal scale degree relative to finalis; 0 = finalis).</param>
    /// <param name="name">Optional differentia name (e.g., "1D").</param>
    public static BoundaryConstraint Differentia(int entryPitch, string? name = null)
        => new(0.9, new PitchConstraint(entryPitch), BoundaryScope.NextOnly, name);

    /// <summary>
    /// Creates a differentia-style boundary with pitch range constraint.
    /// </summary>
    /// <param name="minPitch">Minimum entry pitch (modal scale degree relative to finalis; 0 = finalis).</param>
    /// <param name="maxPitch">Maximum entry pitch (modal scale degree relative to finalis; 0 = finalis).</param>
    /// <param name="name">Optional differentia name.</param>
    public static BoundaryConstraint DifferentiaRange(int minPitch, int maxPitch, string? name = null)
        => new(0.9, new PitchConstraint(minPitch, maxPitch), BoundaryScope.NextOnly, name);

    /// <summary>
    /// Returns the finality value R for obligation inheritance.
    /// </summary>
    /// <remarks>
    /// R = 1.0 after strong cadence (C near 0)
    /// R = 0.4 after weak cadence (C near 0.7)
    /// R = 0.0 otherwise
    /// </remarks>
    public double Finality => ContinuityStrength switch
    {
        <= 0.1 => 1.0,  // Strong closure
        <= 0.5 => 0.4,  // Weak closure
        _ => 0.0        // Open continuation
    };

    /// <summary>
    /// Returns true if this constraint has a pitch requirement.
    /// </summary>
    public bool HasPitchConstraint => EntryPitchConstraint.HasValue;

    /// <summary>
    /// Returns true if this is a named differentia.
    /// </summary>
    public bool IsDifferentia => !string.IsNullOrEmpty(NamedDifferentia);

    public override string ToString()
    {
        var parts = new List<string> { $"C={ContinuityStrength:F2}" };
        if (EntryPitchConstraint.HasValue)
            parts.Add($"pitch={EntryPitchConstraint.Value}");
        if (!string.IsNullOrEmpty(NamedDifferentia))
            parts.Add($"diff={NamedDifferentia}");
        if (Scope == BoundaryScope.Persistent)
            parts.Add("persistent");
        return $"BC({string.Join(", ", parts)})";
    }
}

/// <summary>
/// Represents a pitch constraint for boundary continuity, expressed in modal scale degrees
/// relative to the finalis (0 = finalis, positive = above, negative = below).
/// Can specify a single degree or an inclusive range.
/// </summary>
/// <remarks>
/// All values are diatonic scale degrees in the mode under consideration. Semitones are
/// not used at this layer — modal pitch decisions operate exclusively in scale-degree space.
/// </remarks>
/// <param name="MinPitch">Minimum acceptable scale degree relative to finalis, inclusive.</param>
/// <param name="MaxPitch">Maximum acceptable scale degree relative to finalis, inclusive.</param>
public readonly record struct PitchConstraint(int MinPitch, int MaxPitch)
{
    /// <summary>Finalis (scale degree 0).</summary>
    public static readonly PitchConstraint Finalis = new(0, 0);

    /// <summary>Sub-finalis region (degrees -1..0, allowing lower neighbor approach).</summary>
    public static readonly PitchConstraint SubFinalis = new(-1, 0);

    /// <summary>Tenor region (typically degrees 4..5, the modal reciting tone neighborhood).</summary>
    public static readonly PitchConstraint Tenor = new(4, 5);

    /// <summary>Upper ambitus region (degrees 6..8, top of the typical modal range).</summary>
    public static readonly PitchConstraint UpperAmbitus = new(6, 8);

    /// <summary>Confinalis region (typically degrees 2..3, secondary modal pole).</summary>
    public static readonly PitchConstraint Confinalis = new(2, 3);

    /// <summary>Wide range covering the typical modal ambitus (degrees -1..8).</summary>
    public static readonly PitchConstraint ModalAmbitus = new(-1, 8);

    /// <summary>Non-finalis (any degree except finalis, effectively open ending).</summary>
    public static readonly PitchConstraint NonFinalis = new(1, 8);
    /// <summary>
    /// Creates a constraint requiring a specific pitch.
    /// </summary>
    public PitchConstraint(int pitch) : this(pitch, pitch) { }

    /// <summary>
    /// Returns true if this constraint is satisfied by the given pitch.
    /// </summary>
    public bool IsSatisfiedBy(int pitch) => pitch >= MinPitch && pitch <= MaxPitch;

    /// <summary>
    /// Returns true if this is a single-pitch constraint.
    /// </summary>
    public bool IsSinglePitch => MinPitch == MaxPitch;

    /// <summary>
    /// Computes match score for continuity scoring.
    /// Returns 1.0 if pitch is in range, otherwise decays with distance measured in scale degrees.
    /// </summary>
    /// <param name="pitch">Candidate pitch (scale degree relative to finalis) to score.</param>
    /// <param name="sigma">Decay parameter measured in scale degrees (default 1.5 ≈ a third).</param>
    public double Match(int pitch, double sigma = 1.5)
    {
        if (IsSatisfiedBy(pitch))
            return 1.0;

        var distance = pitch < MinPitch ? MinPitch - pitch : pitch - MaxPitch;
        return Math.Exp(-distance / sigma);
    }

    public override string ToString() => IsSinglePitch ? $"{MinPitch}" : $"[{MinPitch}-{MaxPitch}]";
}

/// <summary>
/// Describes the internal melodic behavior of a phrase type.
/// </summary>
public enum PhraseBehavior
{
    /// <summary>Ascending motion toward target pitch.</summary>
    Ascent,

    /// <summary>Descending motion toward target pitch.</summary>
    Descent,

    /// <summary>Maintains reciting tone with minor fluctuations.</summary>
    Recitation,

    /// <summary>Higher concentration of notes per syllable (melismatic).</summary>
    Melismatic,

    /// <summary>Moves between two pitch regions.</summary>
    Progressive,

    /// <summary>Short, formulaic pattern with restricted range.</summary>
    Formulaic,

    /// <summary>
    /// Stepwise motion to a structural cadence pitch — the finalis or the tenor.
    /// In musicological usage the term <i>cadential</i> denotes landing on one of
    /// the mode's two structural cadence degrees; profiles tagged
    /// <see cref="Cadential"/> are expected to honor that meaning, and any
    /// <c>ExitConstraint</c> paired with this behavior should resolve to
    /// <see cref="PitchConstraint.Finalis"/> or <see cref="PitchConstraint.Tenor"/>.
    /// Exits that land elsewhere (e.g. <see cref="PitchConstraint.Confinalis"/>
    /// for an open / half cadence) should use <see cref="HalfCadence"/> instead,
    /// and connector exits without a structural cadence target should use
    /// <see cref="Progressive"/>.
    /// </summary>
    Cadential,

    /// <summary>
    /// Open / half cadence: stepwise motion landing on a non-structural cadence
    /// pitch (typically the confinalis or another open degree) that suspends
    /// resolution rather than closing on the finalis or tenor.
    /// </summary>
    HalfCadence,

    /// <summary>Repeats melodic contour of preceding phrase.</summary>
    Iterative,

    /// <summary>Rhythmically governed by poetic meter.</summary>
    Metric,

    /// <summary>Highly virtuosic, wide range.</summary>
    Virtuosic
}

/// <summary>
/// Defines the functional pitch profile for a phrase type.
/// Used by generators to constrain melodic motion based on structural role.
/// </summary>
/// <param name="EntryConstraint">Expected pitch region at phrase start.</param>
/// <param name="Behavior">Internal melodic behavior description.</param>
/// <param name="ExitConstraint">Expected pitch region at phrase end.</param>
/// <param name="Description">Human-readable description of the functional role.</param>
public readonly record struct PhrasePitchProfile(
    PitchConstraint EntryConstraint,
    PhraseBehavior Behavior,
    PitchConstraint ExitConstraint,
    string? Description = null)
{
    /// <summary>
    /// Default profile for unknown phrase types (wide ambitus, neutral behavior).
    /// </summary>
    public static readonly PhrasePitchProfile Default = new(
        PitchConstraint.ModalAmbitus,
        PhraseBehavior.Recitation,
        PitchConstraint.ModalAmbitus,
        "Default profile with no specific constraints");

    /// <summary>
    /// Returns true if this profile has meaningful entry constraints.
    /// </summary>
    public bool HasEntryConstraint => EntryConstraint != PitchConstraint.ModalAmbitus;

    /// <summary>
    /// Returns true if this profile has meaningful exit constraints.
    /// </summary>
    public bool HasExitConstraint => ExitConstraint != PitchConstraint.ModalAmbitus;

    public override string ToString() =>
        $"Entry={EntryConstraint} → {Behavior} → Exit={ExitConstraint}";
}
