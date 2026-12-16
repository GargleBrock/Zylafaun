using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Zylafaun.Services.Generators.GregorianChant.Navigation;

namespace Zylafaun.Services.Generators.GregorianChant.Structure.Morphology;

/// <summary>
/// Inflects a <see cref="TemplateRow"/>'s base phrase sequence by the delta between
/// a unit's dimensions and the row's baseline dimensions. A unit whose dimensions equal the baseline
/// yields the sequence unchanged (Δ=0 identity). Otherwise a fixed pipeline applies:
/// length-invariant substitutions first (Formula, Cadence), then structural
/// add/remove passes (Repetition, Recitation, Density, Ornament), each respecting
/// the row's count band and protected anchors.
///
/// <para>Anchors (never removed): index 0 (first phrase), the last phrase, and any
/// value in <see cref="TemplateRow.SignaturePhrases"/>. Substitution MAY change an
/// anchor's phrase to a variant; it is never removed. v1 uses fixed insertion/
/// removal positions, so the result is deterministic by construction (no RNG).</para>
/// </summary>
public static class PhraseStructureTransform
{
    // Recitation-family phrases (the "tenor axis" the Recitation dimension multiplies).
    private static readonly ImmutableHashSet<PhraseTypeKind> RecitationKinds =
    [
        PhraseTypeKind.StableRecitation, PhraseTypeKind.FormulaicRecitation,
        PhraseTypeKind.MetricRecitation, PhraseTypeKind.DirectRecitation
    ];

    // Interior melisma-family phrases the Density/Ornament dimensions add or strip.
    private static readonly ImmutableHashSet<PhraseTypeKind> MelismaKinds =
    [
        PhraseTypeKind.OpenMelisma, PhraseTypeKind.ExtendedMelisma, PhraseTypeKind.Elaborative,
        PhraseTypeKind.MelismaticBridge, PhraseTypeKind.FreeMelisma, PhraseTypeKind.DescentMelisma,
        PhraseTypeKind.MelismaticSummary
    ];

    public static ImmutableArray<PhraseTypeKind> Transform(TemplateRow row, MelodicMorphologyProfile unit)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(unit);

        var baseline = row.Baseline;
        if (DimensionsEqual(unit, baseline))
            return row.PhraseSequence; // Δ=0 identity

        var list = row.PhraseSequence.ToList();

        // 1. Substitutions (length-invariant; may revise an anchor's variant).
        ApplyFormula(list, Math.Sign((int)unit.Formula - (int)baseline.Formula));
        if (unit.Cadence != baseline.Cadence)
            ApplyCadence(list, unit.Cadence);

        // 2. Structural passes (respect count band + protected anchors).
        if (unit.Repetition != baseline.Repetition)
            ApplyRepetition(list, unit.Repetition, row);
        ApplyRecitation(list, (int)unit.Recitation - (int)baseline.Recitation, unit, row);
        ApplyDensity(list, (int)unit.Density - (int)baseline.Density, row);
        ApplyOrnament(list, (int)unit.Ornament - (int)baseline.Ornament, row);

        return [.. list];
    }

    // ── Substitution rules ──────────────────────────────────────────────────

    private static void ApplyFormula(List<PhraseTypeKind> list, int dir)
    {
        if (dir == 0) return;
        for (int i = 0; i < list.Count; i++)
            list[i] = dir > 0 ? Formulaicize(list[i]) : Genericize(list[i]);
    }

    private static PhraseTypeKind Formulaicize(PhraseTypeKind k) => k switch
    {
        PhraseTypeKind.StableRecitation or PhraseTypeKind.MetricRecitation
            or PhraseTypeKind.DirectRecitation => PhraseTypeKind.FormulaicRecitation,
        PhraseTypeKind.Intonation => PhraseTypeKind.FormulaicInitium,
        PhraseTypeKind.Cadential or PhraseTypeKind.DirectCadence => PhraseTypeKind.FormulaicCadence,
        _ => k
    };

    private static PhraseTypeKind Genericize(PhraseTypeKind k) => k switch
    {
        PhraseTypeKind.FormulaicRecitation or PhraseTypeKind.FormulaicMedial => PhraseTypeKind.StableRecitation,
        PhraseTypeKind.FormulaicInitium => PhraseTypeKind.Intonation,
        PhraseTypeKind.FormulaicCadence or PhraseTypeKind.FormulaClosure
            or PhraseTypeKind.FormulaicTerminal => PhraseTypeKind.Cadential,
        _ => k
    };

    private static void ApplyCadence(List<PhraseTypeKind> list, CadentialGoal goal)
    {
        if (list.Count == 0) return;
        list[^1] = goal switch
        {
            CadentialGoal.Final => PhraseTypeKind.DirectCadence,
            CadentialGoal.Tenor or CadentialGoal.Mediant => PhraseTypeKind.HalfCadence,
            CadentialGoal.FormulaSpecific => PhraseTypeKind.FormulaicCadence,
            CadentialGoal.Participant or CadentialGoal.Subfinal => PhraseTypeKind.FormulaClosure,
            _ => list[^1]
        };
    }

    // ── Structural rules ────────────────────────────────────────────────────

    private static void ApplyRepetition(List<PhraseTypeKind> list, RepetitionBehavior target, TemplateRow row)
    {
        switch (target)
        {
            case RepetitionBehavior.Strophic:
                if (CanAdd(list, row) && list[^1] != PhraseTypeKind.StrophicRepeat)
                    list.Add(PhraseTypeKind.StrophicRepeat);
                break;

            case RepetitionBehavior.Responsorial:
                if (CanAdd(list, row))
                    InsertBeforeLast(list, PhraseTypeKind.Iterative);
                break;

            case RepetitionBehavior.Reprise:
                if (CanAdd(list, row))
                    InsertBeforeLast(list, list[0]);
                break;

            case RepetitionBehavior.Paired:
                // Duplicate the medial block (between first and last) once, capped by band.
                var medial = list.Skip(1).Take(Math.Max(0, list.Count - 2)).ToList();
                foreach (var p in medial)
                {
                    if (!CanAdd(list, row)) break;
                    InsertBeforeLast(list, p);
                }
                break;

            case RepetitionBehavior.Through:
                // Strip repeat markers down to the band floor.
                RemoveWhile(list, row, k => k is PhraseTypeKind.StrophicRepeat or PhraseTypeKind.Iterative);
                break;
        }
    }

    private static void ApplyRecitation(List<PhraseTypeKind> list, int delta, MelodicMorphologyProfile unit, TemplateRow row)
    {
        if (delta > 0)
        {
            var recitation = unit.Formula == FormulaDependence.Pervasive
                ? PhraseTypeKind.FormulaicRecitation
                : PhraseTypeKind.StableRecitation;

            for (int k = 0; k < delta && CanAdd(list, row); k++)
            {
                int idx = LastInteriorIndex(list, RecitationKinds);
                if (idx >= 0) list.Insert(idx + 1, list[idx]);
                else InsertBeforeLast(list, recitation);
            }
        }
        else if (delta < 0)
        {
            for (int k = 0; k < -delta; k++)
                if (!RemoveOneInterior(list, row, RecitationKinds.Contains)) break;
        }
    }

    private static void ApplyDensity(List<PhraseTypeKind> list, int delta, TemplateRow row)
    {
        if (delta > 0)
        {
            for (int k = 0; k < delta && CanAdd(list, row); k++)
                InsertBeforeLast(list, k == 0 ? PhraseTypeKind.OpenMelisma : PhraseTypeKind.ExtendedMelisma);
        }
        else if (delta < 0)
        {
            for (int k = 0; k < -delta; k++)
                if (!RemoveOneInterior(list, row, MelismaKinds.Contains)) break;
        }
    }

    private static void ApplyOrnament(List<PhraseTypeKind> list, int delta, TemplateRow row)
    {
        if (delta > 0)
        {
            for (int k = 0; k < delta && CanAdd(list, row); k++)
                InsertBeforeLast(list, k == 0 ? PhraseTypeKind.MelismaticSummary : PhraseTypeKind.ExtendedMelisma);
        }
        else if (delta < 0)
        {
            for (int k = 0; k < -delta; k++)
                if (!RemoveOneInterior(list, row,
                        p => p is PhraseTypeKind.MelismaticSummary or PhraseTypeKind.ExtendedMelisma)) break;
        }
    }

    // ── Helpers ─────────────────────────────────────────────────────────────

    private static bool CanAdd(List<PhraseTypeKind> list, TemplateRow row) => list.Count < row.MaxPhrases;

    private static void InsertBeforeLast(List<PhraseTypeKind> list, PhraseTypeKind phrase) =>
        list.Insert(Math.Max(1, list.Count - 1), phrase);

    /// <summary>Last index strictly between first and last whose phrase is in <paramref name="kinds"/>.</summary>
    private static int LastInteriorIndex(List<PhraseTypeKind> list, ImmutableHashSet<PhraseTypeKind> kinds)
    {
        for (int i = list.Count - 2; i >= 1; i--)
            if (kinds.Contains(list[i])) return i;
        return -1;
    }

    /// <summary>
    /// Removes one interior (non-anchor) phrase matching <paramref name="match"/> if the
    /// band floor permits. Anchors = index 0, last, and signature phrases. Returns
    /// false when none can be removed.
    /// </summary>
    private static bool RemoveOneInterior(List<PhraseTypeKind> list, TemplateRow row, Func<PhraseTypeKind, bool> match)
    {
        if (list.Count <= row.MinPhrases) return false;
        for (int i = 1; i < list.Count - 1; i++)
        {
            if (row.SignaturePhrases.Contains(list[i])) continue;
            if (match(list[i])) { list.RemoveAt(i); return true; }
        }
        return false;
    }

    // Interior-only removal of every match. The terminal anchor is preserved even
    // when it is itself a repeat marker (e.g. a Hymn ending in StrophicRepeat):
    // dropping it would leave the unit without a closing phrase. Such a unit would
    // rarely be routed here anyway, since Repetition is a high-weight match dimension.
    private static void RemoveWhile(List<PhraseTypeKind> list, TemplateRow row, Func<PhraseTypeKind, bool> match)
    {
        while (RemoveOneInterior(list, row, match)) { }
    }

    private static bool DimensionsEqual(MelodicMorphologyProfile a, MelodicMorphologyProfile b) =>
        a.Mode == b.Mode && a.Density == b.Density && a.Ambitus == b.Ambitus &&
        a.Contour == b.Contour && a.Recitation == b.Recitation && a.Cadence == b.Cadence &&
        a.Ornament == b.Ornament && a.Formula == b.Formula && a.Boundary == b.Boundary &&
        a.Repetition == b.Repetition;
}
