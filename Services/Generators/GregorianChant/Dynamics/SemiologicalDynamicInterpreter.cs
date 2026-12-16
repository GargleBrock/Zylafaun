using System;
using System.Collections.Generic;

namespace Zylafaun.Services.Generators.GregorianChant.Dynamics;

/// <summary>
/// Computes signed MIDI offsets for a generated chant using the semiological
/// (Cardine / Solesmes-after-1960s) interpretation of dynamic nuance.
/// The two-phase algorithm produces a per-note offset that the composer adds
/// to the dialog-driven envelope velocity before the final 0..127 clamp:
///
/// <list type="number">
///   <item><b>Within-syllable shape</b> (steps 1–4: neume position, Tier-1
///         direct reductions, Tier-2 episema boost, Tier-3 ornament idioms) —
///         summed into a raw shape value per note, then mean-zero centered
///         per syllable so the syllable's average loudness is unchanged.
///         The dialog owns overall loudness; the interpreter owns relative
///         articulation within a syllable.</item>
///   <item><b>Structural pulldowns</b> (step 5: mora vocis at phrase
///         boundaries and major divisio) — added after centering, so they
///         intentionally pull the average down at structural pauses.</item>
/// </list>
///
/// <para>No clamping happens here. The interpreter emits unbounded signed
/// deltas; clamping is the composer's job at the point where envelope + offset
/// hit the MIDI ceiling.</para>
/// </summary>
public sealed class SemiologicalDynamicInterpreter : IDynamicInterpreter
{
    private readonly SemiologicalDynamicsConfig _cfg;

    public SemiologicalDynamicInterpreter(SemiologicalDynamicsConfig? cfg = null)
    {
        _cfg = cfg ?? SemiologicalDynamicsConfig.Default;
    }

    public SemiologicalDynamicsConfig Config => _cfg;

    /// <summary>
    /// Production entry point: synthesize the overlay from the supplied data
    /// then compute one offset per note.
    /// </summary>
    public int[] ComputeOffsets(IReadOnlyList<ChantNoteAccentData> accentData)
    {
        var overlay = SemiologicalSynthesisService.Synthesize(accentData, _cfg);
        return Compute(accentData, overlay);
    }

    /// <summary>
    /// Compute offsets from data + a pre-built overlay. Internal so tests
    /// can feed hand-crafted overlays and exercise interpreter math
    /// independently from the synthesis rules.
    /// </summary>
    internal int[] Compute(
        IReadOnlyList<ChantNoteAccentData> data,
        IReadOnlyList<SemiologicalAccentOverlay> overlay)
    {
        if (data.Count != overlay.Count)
            throw new ArgumentException(
                "data and overlay must have equal length.", nameof(overlay));

        int n = data.Count;
        if (n == 0) return Array.Empty<int>();

        // Phase 1 — within-syllable shape (uncentered): steps 1-4 summed.
        var rawShape = new double[n];
        for (int i = 0; i < n; i++)
            rawShape[i] = ComputeWithinSyllableShape(data[i], overlay[i]);

        // Phase 2 — per-syllable mean-zero centering. Walk contiguous runs
        // delimited by IsFirstNoteOfSyllable; the first note always starts a
        // syllable even if its flag is false (defensive — unit-prefix data
        // produced by the builder shouldn't violate this, but the algorithm
        // stays well-defined if it does).
        var centered = new double[n];
        int syllableStart = 0;
        for (int i = 1; i <= n; i++)
        {
            bool boundary = (i == n) || data[i].IsFirstNoteOfSyllable;
            if (!boundary) continue;

            // Syllable spans [syllableStart, i).
            double sum = 0;
            for (int k = syllableStart; k < i; k++) sum += rawShape[k];
            double mean = sum / (i - syllableStart);
            for (int k = syllableStart; k < i; k++) centered[k] = rawShape[k] - mean;
            syllableStart = i;
        }

        // Phase 3 — structural pulldowns (step 5) added uncentered.
        var result = new int[n];
        for (int i = 0; i < n; i++)
        {
            double structural = 0;
            if (data[i].IsAtPhraseBoundary) structural -= _cfg.PhraseBoundaryReduction;
            if (data[i].IsAtMajorDivisio)   structural -= _cfg.MajorDivisioReduction;
            result[i] = (int)Math.Round(centered[i] + structural);
        }
        return result;
    }

    // Steps 1-4 of the semiological algorithm, expressed as a per-note raw
    // shape value (no per-syllable centering yet). Same constants as the
    // original absolute-velocity implementation; the interior-position taper
    // still floors at InteriorFloor so deep neumes don't keep tapering.
    private double ComputeWithinSyllableShape(ChantNoteAccentData d, SemiologicalAccentOverlay o)
    {
        // Step 1 — base by neume position
        double v;
        if (d.IsFirstNoteOfSyllable && d.NeumeGroupSize == 1)
            v = _cfg.SingleNoteBase;
        else if (d.IsFirstNoteOfSyllable)
            v = _cfg.NeumeInitialBase;
        else
            v = Math.Max(_cfg.InteriorFloor,
                _cfg.NeumeInitialBase - _cfg.InteriorTaper * d.NeumePositionIndex);

        // Step 2 — Tier 1 direct reductions
        if (d.IsLiquescent) v -= _cfg.LiquescentReduction;
        if (o.IsStropha)    v -= _cfg.StrophaReduction;

        // Step 3 — Tier 2 episema boost (master slider)
        v += o.SyntheticEpisemaStrength * _cfg.EpisemaMaxBoost * _cfg.Tier2SynthesisStrength;

        // Step 4 — Tier 3 (each rule its own slider)
        if (o.IsSyntheticQuilismaApproach)
            v -= _cfg.QuilismaLightening * _cfg.Tier3QuilismaStrength;
        if (o.IsSyntheticOriscusPosition)
            v -= _cfg.OriscusLightening * _cfg.Tier3OriscusStrength;
        if (o.IsSyntheticSalicusMiddle)
            v += _cfg.SalicusLift * _cfg.Tier3SalicusStrength;

        return v;
    }
}
