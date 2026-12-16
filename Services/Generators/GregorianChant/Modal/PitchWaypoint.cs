using System.Collections.Immutable;

namespace Zylafaun.Services.Generators.GregorianChant.Modal;

/// <summary>
/// Classifies a pitch waypoint's role in the melodic trajectory.
/// </summary>
public enum WaypointKind
{
    /// <summary>
    /// A registral peak — the melody approaches from below, touches this degree,
    /// then departs downward.
    /// </summary>
    Maximum,

    /// <summary>
    /// A registral valley — the melody approaches from above, touches this degree,
    /// then departs upward.
    /// </summary>
    Minimum,

    /// <summary>
    /// A sustained recitation zone near the Tenor. The melody arrives and stays
    /// in a narrow band around this degree. Inferred when two consecutive identical
    /// maxima at the Tenor degree are detected.
    /// </summary>
    RecitationZone
}

/// <summary>
/// A pitch waypoint in the melodic trajectory specification. Each waypoint defines
/// a target scale degree and its approximate temporal placement (as chant-section progress).
///
/// <para>The scorer uses waypoints to bias candidate selection: approaching a maximum
/// from below, touching it, then departing downward — and symmetrically for minima.
/// Between consecutive maxima, the melody must descend below both peaks (implicit valley).
/// Two consecutive identical maxima at the Tenor degree are interpreted as a recitation zone.</para>
///
/// <para>All degrees are scale degrees relative to the Finalis (finalis = 0, each
/// ascending step = +1, octave = +7).</para>
/// </summary>
/// <param name="Degree">Target scale degree for this waypoint.</param>
/// <param name="Progress">
/// Approximate chant-section progress [0, 1] where this waypoint should occur.
/// The scorer applies a tolerance envelope around this point.
/// </param>
/// <param name="Kind">Whether this is a maximum, minimum, or recitation zone.</param>
public sealed record PitchWaypoint(int Degree, double Progress, WaypointKind Kind)
{
    /// <summary>
    /// Creates a maximum waypoint.
    /// </summary>
    public static PitchWaypoint Max(int degree, double progress) =>
        new(degree, progress, WaypointKind.Maximum);

    /// <summary>
    /// Creates a minimum waypoint.
    /// </summary>
    public static PitchWaypoint Min(int degree, double progress) =>
        new(degree, progress, WaypointKind.Minimum);

    /// <summary>
    /// Creates a recitation zone waypoint (sustained plateau near the given degree).
    /// </summary>
    public static PitchWaypoint Recitation(int degree, double progress) =>
        new(degree, progress, WaypointKind.RecitationZone);
}

/// <summary>
/// The phase of interaction between the current chant-section progress and a waypoint.
/// Used by the scorer to determine what bias to apply.
/// </summary>
public enum WaypointPhase
{
    /// <summary>Chant-section progress is before any waypoint's influence zone.</summary>
    BeforeAll,

    /// <summary>Approaching a waypoint — melody should be moving toward its degree.</summary>
    Approach,

    /// <summary>At or very near a waypoint — melody should be touching its degree.</summary>
    Arrival,

    /// <summary>Departing a waypoint — melody should be moving away from its degree.</summary>
    Departure,

    /// <summary>
    /// Between two waypoints, in the inter-waypoint valley/ridge. The melody should
    /// be below both surrounding maxima (or above both surrounding minima).
    /// </summary>
    InterWaypoint,

    /// <summary>Chant-section progress is past the last waypoint's influence zone.</summary>
    AfterAll,

    /// <summary>Inside a recitation zone — melody should hover near the Tenor.</summary>
    Sustain
}

/// <summary>
/// Contextual information about the active waypoint phase at a given chant-section progress.
/// Returned by <see cref="WaypointSequence.GetContext"/>.
/// </summary>
/// <param name="Phase">The current phase of waypoint interaction.</param>
/// <param name="ActiveWaypoint">
/// The waypoint being approached, arrived at, departed from, or sustained.
/// Null when <see cref="Phase"/> is <see cref="WaypointPhase.BeforeAll"/>,
/// <see cref="WaypointPhase.AfterAll"/>, or <see cref="WaypointPhase.InterWaypoint"/>.
/// </param>
/// <param name="PreviousWaypoint">
/// The most recently passed waypoint, if any. Used for inter-waypoint valley calculation.
/// </param>
/// <param name="NextWaypoint">
/// The next upcoming waypoint, if any. Used for inter-waypoint valley calculation.
/// </param>
/// <param name="PhaseIntensity">
/// How strongly the phase applies, in [0, 1]. For Approach: 0 at phase start, 1 near
/// the waypoint. For Departure: 1 just past the waypoint, 0 at phase end.
/// For Sustain: always 1.0.
/// </param>
public sealed record WaypointContext(
    WaypointPhase Phase,
    PitchWaypoint? ActiveWaypoint,
    PitchWaypoint? PreviousWaypoint,
    PitchWaypoint? NextWaypoint,
    double PhaseIntensity);

/// <summary>
/// An ordered, immutable sequence of <see cref="PitchWaypoint"/> entries defining the
/// melodic trajectory specification for a chant section. Provides phase-aware context
/// queries for the scorer.
///
/// <para><b>Invariants:</b></para>
/// <list type="bullet">
///   <item>Waypoints are ordered by <see cref="PitchWaypoint.Progress"/> (ascending).</item>
///   <item>Progress values are in [0, 1].</item>
///   <item>Consecutive identical maxima at the same degree are collapsed into a
///     <see cref="WaypointKind.RecitationZone"/> spanning their progress range.</item>
/// </list>
///
/// <para>The tolerance radius around each waypoint defines the Approach/Arrival/Departure
/// zones. Default radius is 0.1 (10% of chant-section progress on each side).</para>
/// </summary>
public sealed class WaypointSequence
{
    /// <summary>
    /// Default tolerance radius around each waypoint's progress value.
    /// Approach zone = [progress - radius, progress - arrivalRadius].
    /// Arrival zone = [progress - arrivalRadius, progress + arrivalRadius].
    /// Departure zone = [progress + arrivalRadius, progress + radius].
    /// </summary>
    public const double DefaultRadius = 0.10;

    /// <summary>
    /// The inner radius defining the "arrival" zone (very close to the waypoint).
    /// </summary>
    public const double ArrivalRadius = 0.03;

    /// <summary>
    /// The waypoints in this sequence, ordered by progress.
    /// </summary>
    public ImmutableArray<PitchWaypoint> Waypoints { get; }

    /// <summary>
    /// True if this sequence has no waypoints (no trajectory constraint).
    /// </summary>
    public bool IsEmpty => Waypoints.IsDefaultOrEmpty;

    private WaypointSequence(ImmutableArray<PitchWaypoint> waypoints)
    {
        Waypoints = waypoints;
    }

    /// <summary>
    /// Creates a <see cref="WaypointSequence"/> from the given waypoints, applying
    /// validation and recitation zone detection.
    /// </summary>
    /// <param name="waypoints">
    /// Waypoints in progress order. Two consecutive <see cref="WaypointKind.Maximum"/>
    /// entries at the same degree that matches the Tenor are collapsed into a single
    /// <see cref="WaypointKind.RecitationZone"/>.
    /// </param>
    /// <param name="tenorDegree">
    /// The Tenor degree for recitation zone detection. Pass
    /// <see cref="ModalContract.TenorDegree"/>.
    /// </param>
    public static WaypointSequence Create(
        IReadOnlyList<PitchWaypoint> waypoints, int tenorDegree)
    {
        if (waypoints is null || waypoints.Count == 0)
            return new WaypointSequence([]);

        // Sort by progress
        var sorted = waypoints.OrderBy(w => w.Progress).ToList();

        // Detect recitation zones: consecutive identical maxima at the Tenor degree
        var processed = ImmutableArray.CreateBuilder<PitchWaypoint>(sorted.Count);
        int i = 0;
        while (i < sorted.Count)
        {
            if (i + 1 < sorted.Count
                && sorted[i].Kind == WaypointKind.Maximum
                && sorted[i + 1].Kind == WaypointKind.Maximum
                && sorted[i].Degree == sorted[i + 1].Degree
                && sorted[i].Degree == tenorDegree)
            {
                // Collapse into a recitation zone at the midpoint
                double midProgress = (sorted[i].Progress + sorted[i + 1].Progress) / 2.0;
                processed.Add(PitchWaypoint.Recitation(tenorDegree, midProgress));
                i += 2;
            }
            else
            {
                processed.Add(sorted[i]);
                i++;
            }
        }

        return new WaypointSequence(processed.ToImmutable());
    }

    /// <summary>
    /// Returns an empty waypoint sequence (no trajectory constraint).
    /// </summary>
    public static WaypointSequence Empty { get; } = new([]);

    /// <summary>
    /// Queries the waypoint context at the given chant-section progress. The result
    /// describes which phase the melody is in and which waypoints are relevant.
    /// </summary>
    /// <param name="chantSectionProgress">Current chant-section progress in [0, 1].</param>
    /// <returns>
    /// A <see cref="WaypointContext"/> describing the active phase, intensity,
    /// and surrounding waypoints.
    /// </returns>
    public WaypointContext GetContext(double chantSectionProgress)
    {
        if (IsEmpty)
            return new WaypointContext(WaypointPhase.BeforeAll, null, null, null, 0.0);

        // Find the nearest waypoints
        PitchWaypoint? prev = null;
        PitchWaypoint? next = null;

        for (int i = 0; i < Waypoints.Length; i++)
        {
            var wp = Waypoints[i];

            // Check if we're within this waypoint's influence zone
            double radius = wp.Kind == WaypointKind.RecitationZone
                ? DefaultRadius * 2.0  // Recitation zones are wider
                : DefaultRadius;

            double low = wp.Progress - radius;
            double high = wp.Progress + radius;

            if (chantSectionProgress >= low && chantSectionProgress <= high)
            {
                // We're in this waypoint's zone
                PitchWaypoint? prevWp = i > 0 ? Waypoints[i - 1] : null;
                PitchWaypoint? nextWp = i + 1 < Waypoints.Length ? Waypoints[i + 1] : null;

                if (wp.Kind == WaypointKind.RecitationZone)
                {
                    return new WaypointContext(
                        WaypointPhase.Sustain, wp, prevWp, nextWp, 1.0);
                }

                double arrivalLow = wp.Progress - ArrivalRadius;
                double arrivalHigh = wp.Progress + ArrivalRadius;

                if (chantSectionProgress >= arrivalLow && chantSectionProgress <= arrivalHigh)
                {
                    // Arrival zone
                    return new WaypointContext(
                        WaypointPhase.Arrival, wp, prevWp, nextWp, 1.0);
                }
                else if (chantSectionProgress < wp.Progress)
                {
                    // Approach zone
                    double approachSpan = wp.Progress - ArrivalRadius - low;
                    double intensity = approachSpan > 0
                        ? (chantSectionProgress - low) / approachSpan
                        : 1.0;
                    return new WaypointContext(
                        WaypointPhase.Approach, wp, prevWp, nextWp, intensity);
                }
                else
                {
                    // Departure zone
                    double departSpan = high - (wp.Progress + ArrivalRadius);
                    double intensity = departSpan > 0
                        ? 1.0 - (chantSectionProgress - arrivalHigh) / departSpan
                        : 1.0;
                    return new WaypointContext(
                        WaypointPhase.Departure, wp, prevWp, nextWp, intensity);
                }
            }

            // Track bounding waypoints for inter-waypoint detection
            if (wp.Progress < chantSectionProgress)
                prev = wp;
            else if (next == null && wp.Progress > chantSectionProgress)
                next = wp;
        }

        // Not in any waypoint's zone
        if (prev == null)
            return new WaypointContext(WaypointPhase.BeforeAll, null, null, next, 0.0);

        if (next == null)
            return new WaypointContext(WaypointPhase.AfterAll, null, prev, null, 0.0);

        // Between two waypoints — inter-waypoint valley or ridge
        double span = next.Progress - prev.Progress;
        double mid = (prev.Progress + next.Progress) / 2.0;
        double interIntensity = span > 0
            ? 1.0 - Math.Abs(chantSectionProgress - mid) / (span / 2.0)
            : 0.0;
        return new WaypointContext(
            WaypointPhase.InterWaypoint, null, prev, next, Math.Clamp(interIntensity, 0.0, 1.0));
    }
}
