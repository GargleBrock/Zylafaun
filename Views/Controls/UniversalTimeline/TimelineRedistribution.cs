namespace Zylafaun.Views.Controls.UniversalTimeline;

/// <summary>
/// Pure redistribution arithmetic for the universal timeline. The timeline is a
/// bounded domain that its units always tile contiguously: there are no gaps and
/// no overlaps, so every edit is a redistribution of the fixed whole among the
/// units. Weights are relative; the renderer normalizes them to the visible width.
///
/// The three drag operations (the timeline's interaction grammar):
/// - <see cref="PlainDrag"/>: the dragged unit AND everything on the side it moves
///   toward compress proportionally; the opposite side expands into the room.
/// - <see cref="ShiftDrag"/>: the dragged unit keeps its size and translates; only
///   the side it moves toward compresses, the opposite side expands.
/// - <see cref="EdgeDrag"/>: the grabbed edge moves while the unit's opposite edge
///   stays stationary; the units beyond the grabbed edge compress (or expand) to
///   make room. Units on the stationary side are untouched.
///
/// All deltas are signed fractions of the whole domain (+ = toward higher indices).
/// Compression is strictly proportional and clamped so no unit falls below
/// <see cref="MinFraction"/> of the whole; a drag simply stops at the limit.
/// </summary>
public static class TimelineRedistribution
{
    /// <summary>Smallest share of the whole domain a unit may be compressed to.</summary>
    public const double MinFraction = 0.02;

    private const double Epsilon = 1e-9;

    /// <summary>
    /// Body drag without modifier: the unit at <paramref name="index"/> and every
    /// unit on the side it moves toward shrink; the opposite side expands.
    /// Returns true if any weight changed.
    /// </summary>
    public static bool PlainDrag(IList<double> weights, int index, double deltaFraction)
    {
        if (index < 0 || index >= weights.Count) return false;
        return deltaFraction > 0
            ? Transfer(weights, compressFrom: index, compressTo: weights.Count - 1,
                       expandFrom: 0, expandTo: index - 1, deltaFraction)
            : Transfer(weights, compressFrom: 0, compressTo: index,
                       expandFrom: index + 1, expandTo: weights.Count - 1, -deltaFraction);
    }

    /// <summary>
    /// Body drag with Shift held: the unit keeps its size and translates; the side
    /// it moves toward compresses and the opposite side expands. Returns true if
    /// any weight changed.
    /// </summary>
    public static bool ShiftDrag(IList<double> weights, int index, double deltaFraction)
    {
        if (index < 0 || index >= weights.Count) return false;
        return deltaFraction > 0
            ? Transfer(weights, compressFrom: index + 1, compressTo: weights.Count - 1,
                       expandFrom: 0, expandTo: index - 1, deltaFraction)
            : Transfer(weights, compressFrom: 0, compressTo: index - 1,
                       expandFrom: index + 1, expandTo: weights.Count - 1, -deltaFraction);
    }

    /// <summary>
    /// Edge drag: the grabbed edge of the unit at <paramref name="index"/> moves by
    /// <paramref name="deltaFraction"/> while its opposite edge stays stationary.
    /// Units beyond the grabbed edge absorb the change; units on the stationary
    /// side are untouched. Returns true if any weight changed.
    /// </summary>
    public static bool EdgeDrag(IList<double> weights, int index, bool leftEdge, double deltaFraction)
    {
        if (index < 0 || index >= weights.Count) return false;
        if (leftEdge)
        {
            // Moving the left edge left (delta < 0) grows the unit; the units to
            // the left compress. Moving it right shrinks the unit; they expand.
            return deltaFraction < 0
                ? Transfer(weights, compressFrom: 0, compressTo: index - 1,
                           expandFrom: index, expandTo: index, -deltaFraction)
                : Transfer(weights, compressFrom: index, compressTo: index,
                           expandFrom: 0, expandTo: index - 1, deltaFraction);
        }
        // Right edge: moving right (delta > 0) grows the unit; the units to the
        // right compress. Moving left shrinks it; they expand.
        return deltaFraction > 0
            ? Transfer(weights, compressFrom: index + 1, compressTo: weights.Count - 1,
                       expandFrom: index, expandTo: index, deltaFraction)
            : Transfer(weights, compressFrom: index, compressTo: index,
                       expandFrom: index + 1, expandTo: weights.Count - 1, -deltaFraction);
    }

    /// <summary>
    /// Symmetric resize about the unit's center (the scroll-wheel manipulation):
    /// growing by <paramref name="deltaFraction"/> takes half from each side so the
    /// unit's center stays put; shrinking gives half back to each side. A unit at
    /// either terminus routes the whole change to its one available side. Returns
    /// true if any weight changed.
    /// </summary>
    public static bool SymmetricResize(IList<double> weights, int index, double deltaFraction)
    {
        if (index < 0 || index >= weights.Count) return false;
        bool hasLeft = index > 0;
        bool hasRight = index < weights.Count - 1;
        if (!hasLeft && !hasRight) return false;

        double perSide = hasLeft && hasRight ? deltaFraction / 2 : deltaFraction;
        bool changed = false;
        if (deltaFraction > 0)
        {
            // Grow the unit: compress each side toward it.
            if (hasLeft)
                changed |= Transfer(weights, 0, index - 1, index, index, perSide);
            if (hasRight)
                changed |= Transfer(weights, index + 1, weights.Count - 1, index, index, perSide);
        }
        else
        {
            // Shrink the unit: give the released span back to each side.
            if (hasLeft)
                changed |= Transfer(weights, index, index, 0, index - 1, -perSide);
            if (hasRight)
                changed |= Transfer(weights, index, index, index + 1, weights.Count - 1, -perSide);
        }
        return changed;
    }

    /// <summary>
    /// The weight a newly inserted unit should get: the mean of the existing units,
    /// so insertion reads as "one more, equal citizen" and normalization compresses
    /// everything else proportionally.
    /// </summary>
    public static double DefaultInsertWeight(IReadOnlyList<double> weights)
    {
        if (weights.Count == 0) return 1.0;
        double sum = 0;
        foreach (double w in weights) sum += w;
        return sum / weights.Count;
    }

    /// <summary>
    /// Moves <paramref name="amountFraction"/> (a positive fraction of the whole)
    /// from the compress group to the expand group, scaling each group strictly
    /// proportionally. The compression is clamped so no compressed unit falls
    /// below <see cref="MinFraction"/> of the whole. No-op (false) when either
    /// group is empty or the compress group is already at its floor.
    /// </summary>
    private static bool Transfer(IList<double> weights,
        int compressFrom, int compressTo, int expandFrom, int expandTo, double amountFraction)
    {
        if (compressFrom > compressTo || expandFrom > expandTo) return false;
        if (amountFraction <= Epsilon) return false;

        double total = 0;
        foreach (double w in weights) total += w;
        if (total <= Epsilon) return false;

        double compressSum = 0, compressMin = double.MaxValue;
        for (int i = compressFrom; i <= compressTo; i++)
        {
            compressSum += weights[i];
            if (weights[i] < compressMin) compressMin = weights[i];
        }
        double expandSum = 0;
        for (int i = expandFrom; i <= expandTo; i++) expandSum += weights[i];
        if (compressSum <= Epsilon || expandSum <= Epsilon) return false;

        // Strict proportionality: the group scale factor may not push the group's
        // smallest unit below the floor.
        double minWeight = MinFraction * total;
        double lowestScale = compressMin <= minWeight ? 1.0 : minWeight / compressMin;
        double maxTransfer = compressSum * (1.0 - lowestScale);
        double transfer = Math.Min(amountFraction * total, maxTransfer);
        if (transfer <= Epsilon) return false;

        double compressScale = (compressSum - transfer) / compressSum;
        double expandScale = (expandSum + transfer) / expandSum;
        for (int i = compressFrom; i <= compressTo; i++) weights[i] *= compressScale;
        for (int i = expandFrom; i <= expandTo; i++) weights[i] *= expandScale;
        return true;
    }
}
