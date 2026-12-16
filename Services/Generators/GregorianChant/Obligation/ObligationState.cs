namespace Zylafaun.Services.Generators.GregorianChant.Obligation;

/// <summary>
/// Represents the current obligation state during chant generation.
/// Tracks need-for-closure (O_close) and need-for-continuity (O_link).
/// </summary>
/// <remarks>
/// From continuity_and_obligation_model.md:
/// - O_close >= 0: need-for-closure (rising value makes cadences more likely)
/// - O_link >= 0: need-for-continuity / interface satisfaction
/// 
/// Obligation is scalar pressure, not rule enforcement.
/// </remarks>
public readonly record struct ObligationState(double Close, double Link)
{
    /// <summary>
    /// Initial state with no obligation.
    /// </summary>
    public static readonly ObligationState Zero = new(0.0, 0.0);

    /// <summary>
    /// Applies generation from a phrase component (adds obligation).
    /// Generation is applied first, before discharge.
    /// </summary>
    /// <param name="genClose">Closure obligation generated.</param>
    /// <param name="genLink">Continuity obligation generated.</param>
    /// <returns>New state with added obligation.</returns>
    public ObligationState ApplyGeneration(double genClose, double genLink)
        => new(Close + genClose, Link + genLink);

    /// <summary>
    /// Applies generation from an obligation vector.
    /// </summary>
    public ObligationState ApplyGeneration(ObligationVector gen)
        => ApplyGeneration(gen.Close, gen.Link);

    /// <summary>
    /// Applies discharge from a phrase component (reduces obligation).
    /// Discharge is applied after generation. Values are clamped at >= 0.
    /// </summary>
    /// <param name="disClose">Closure obligation discharged.</param>
    /// <param name="disLink">Continuity obligation discharged.</param>
    /// <returns>New state with reduced obligation (clamped to non-negative).</returns>
    public ObligationState ApplyDischarge(double disClose, double disLink)
        => new(Math.Max(0.0, Close - disClose), Math.Max(0.0, Link - disLink));

    /// <summary>
    /// Applies discharge from an obligation vector.
    /// </summary>
    public ObligationState ApplyDischarge(ObligationVector dis)
        => ApplyDischarge(dis.Close, dis.Link);

    /// <summary>
    /// Applies strong cadence discharge (clears all obligation).
    /// </summary>
    /// <returns>Zero obligation state.</returns>
    public ObligationState ApplyStrongCadence() => Zero;

    /// <summary>
    /// Applies boundary inheritance based on finality and continuity strength.
    /// </summary>
    /// <param name="finality">R value: 1.0 after strong cadence, 0.4 after weak, 0.0 otherwise.</param>
    /// <param name="continuityStrength">C value from BoundaryConstraint [0,1].</param>
    /// <returns>New state with inheritance applied.</returns>
    /// <remarks>
    /// From continuity_and_obligation_model.md:
    /// t_close = 1 - R
    /// t_link = C
    /// O_close *= t_close
    /// O_link *= t_link
    /// Strong closure suppresses inheritance; weak closure allows carryover.
    /// </remarks>
    public ObligationState ApplyBoundaryInheritance(double finality, double continuityStrength)
    {
        var tClose = 1.0 - finality;
        var tLink = continuityStrength;
        return new(Close * tClose, Link * tLink);
    }

    /// <summary>
    /// Injects link obligation from a differentia-like boundary constraint.
    /// </summary>
    /// <param name="continuityStrength">C value from BoundaryConstraint.</param>
    /// <returns>New state with injected link obligation.</returns>
    /// <remarks>
    /// From continuity_and_obligation_model.md:
    /// O_link += 0.8 * C
    /// The next component now "owes" a compatible entry.
    /// </remarks>
    public ObligationState InjectDifferentiaObligation(double continuityStrength)
        => new(Close, Link + 0.8 * continuityStrength);

    /// <summary>
    /// Returns true if there is significant closure pressure.
    /// </summary>
    public bool HasClosurePressure => Close > 0.5;

    /// <summary>
    /// Returns true if there is significant continuity pressure.
    /// </summary>
    public bool HasContinuityPressure => Link > 0.5;

    public override string ToString() => $"O(close={Close:F2}, link={Link:F2})";
}

/// <summary>
/// Represents an obligation generation or discharge vector.
/// </summary>
public readonly record struct ObligationVector(double Close, double Link)
{
    /// <summary>
    /// Zero vector (no generation or discharge).
    /// </summary>
    public static readonly ObligationVector Zero = new(0.0, 0.0);

    /// <summary>
    /// Infinite discharge (clears all obligation, used by strong cadence).
    /// </summary>
    public static readonly ObligationVector Infinite = new(double.PositiveInfinity, double.PositiveInfinity);

    public override string ToString() => $"({Close:F2}, {Link:F2})";
}
