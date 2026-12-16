using System.Collections.Generic;

namespace Zylafaun.Services.Generators.GregorianChant.Dynamics;

/// <summary>
/// Walks a per-note <see cref="ChantNoteAccentData"/> array and produces a
/// parallel <see cref="SemiologicalAccentOverlay"/> array. Implements the
/// three-tier synthesis rules documented in <c>project_semiological_design</c>:
/// Tier-1 direct flags, Tier-2 inferences aggregated into one episema
/// strength, Tier-3 frank ornament-idiom synthesis from contour.
///
/// <para>Pure function. No state. No interpretation — the resulting overlay is
/// then handed to <see cref="SemiologicalDynamicInterpreter"/>, which is the
/// only place tier weights and reductions are applied.</para>
/// </summary>
public static class SemiologicalSynthesisService
{
    /// <summary>
    /// Build a synthesis overlay matching the shape of <paramref name="data"/>.
    /// Empty input returns an empty array.
    /// </summary>
    public static SemiologicalAccentOverlay[] Synthesize(IReadOnlyList<ChantNoteAccentData> data)
    {
        int n = data.Count;
        if (n == 0)
            return [];

        // Pass 1: per-note independent flags + tier-3 contour rules.
        var stropha = new bool[n];
        var podatusFirst = new bool[n];
        var tonicInitial = new bool[n];
        var quilisma = new bool[n];
        var oriscus = new bool[n];
        var salicus = new bool[n];
        var preCadDrive = new bool[n];

        for (int i = 0; i < n; i++)
        {
            var d = data[i];

            // ── Tier 1 — stropha ─────────────────────────────────────
            if (i > 0
                && !d.IsFirstNoteOfSyllable
                && d.Pitch == data[i - 1].Pitch)
            {
                stropha[i] = true;
            }

            // ── Tier 2 — podatus first note ──────────────────────────
            if (d.IsFirstNoteOfSyllable
                && d.NeumeGroupSize == 2
                && i + 1 < n
                && data[i + 1].Pitch > d.Pitch)
            {
                podatusFirst[i] = true;
            }

            // ── Tier 2 — tonic neume initial ─────────────────────────
            if (d.IsTonicAccentSyllable && d.IsFirstNoteOfSyllable)
                tonicInitial[i] = true;

            // ── Tier 2 — pre-cadential drive ─────────────────────────
            if (i + 1 < n && data[i + 1].IsAtPhraseBoundary)
            {
                int terminal = data[i + 1].Pitch;
                if (terminal == d.ModalFinalPitch || terminal == d.ModalTenorPitch)
                    preCadDrive[i] = true;
            }

            // ── Tier 3 — synthetic quilisma approach ─────────────────
            // 3+ note syllable, next note still in syllable, ascending diatonic 3rd.
            // Pitch is a diatonic-letter index, so a 3rd is exactly +2 letter-steps.
            // Design memo: "first impl uses any ascending diatonic 3rd"; the
            // minor-3rd-only refinement is deferred.
            if (d.NeumeGroupSize >= 3
                && i + 1 < n
                && !data[i + 1].IsFirstNoteOfSyllable
                && data[i + 1].Pitch - d.Pitch == 2)
            {
                quilisma[i] = true;
            }

            // ── Tier 3 — synthetic oriscus position ──────────────────
            // 4+ note syllable; this note plus the two before plus one after all in same syllable;
            // descending or level into a single descending diatonic step.
            if (d.NeumeGroupSize >= 4
                && i >= 2 && i + 1 < n
                && !d.IsFirstNoteOfSyllable
                && !data[i - 1].IsFirstNoteOfSyllable
                && !data[i + 1].IsFirstNoteOfSyllable
                && data[i - 2].Pitch >= data[i - 1].Pitch
                && data[i - 1].Pitch >= d.Pitch
                && data[i + 1].Pitch == d.Pitch - 1)
            {
                oriscus[i] = true;
            }

            // ── Tier 3 — synthetic salicus middle ────────────────────
            // Mid-syllable note flanked by ascending neighbors on both sides.
            if (i >= 1 && i + 1 < n
                && !d.IsFirstNoteOfSyllable
                && !data[i + 1].IsFirstNoteOfSyllable
                && data[i - 1].Pitch < d.Pitch
                && d.Pitch < data[i + 1].Pitch)
            {
                salicus[i] = true;
            }
        }

        // Pass 2: phrase apex — scan each phrase, flag tied maxima.
        var phraseApex = new bool[n];
        FlagPhraseApex(data, phraseApex);

        // Pass 3: melisma apex — scan each syllable with size ≥ 4, flag tied maxima.
        var melismaApex = new bool[n];
        FlagMelismaApex(data, melismaApex);

        // Pass 4: aggregate Tier-2 episema strength + emit overlay records.
        var cfg = SemiologicalDynamicsConfig.Default;
        var overlay = new SemiologicalAccentOverlay[n];
        for (int i = 0; i < n; i++)
        {
            double s = 0.0;
            if (phraseApex[i])     s += cfg.WeightPhraseApex;
            if (melismaApex[i])    s += cfg.WeightMelismaApex;
            if (preCadDrive[i])    s += cfg.WeightPreCadentialDrive;
            if (podatusFirst[i])   s += cfg.WeightPodatus;
            if (tonicInitial[i])   s += cfg.WeightTonicInitial;
            if (s > 1.0) s = 1.0;
            if (s < 0.0) s = 0.0;

            overlay[i] = new SemiologicalAccentOverlay
            {
                IsStropha = stropha[i],
                SyntheticEpisemaStrength = s,
                IsPhraseApex = phraseApex[i],
                IsMelismaApex = melismaApex[i],
                IsPreCadentialDrive = preCadDrive[i],
                IsPodatusFirstNote = podatusFirst[i],
                IsTonicNeumeInitial = tonicInitial[i],
                IsSyntheticQuilismaApproach = quilisma[i],
                IsSyntheticOriscusPosition = oriscus[i],
                IsSyntheticSalicusMiddle = salicus[i],
            };
        }

        return overlay;
    }

    /// <summary>
    /// Build the synthesis overlay using a non-default <paramref name="cfg"/>.
    /// Currently only the Tier-2 per-rule weights affect the output; per-note
    /// flags are independent of the config.
    /// </summary>
    public static SemiologicalAccentOverlay[] Synthesize(
        IReadOnlyList<ChantNoteAccentData> data,
        SemiologicalDynamicsConfig cfg)
    {
        var raw = Synthesize(data);
        if (cfg == SemiologicalDynamicsConfig.Default || raw.Length == 0)
            return raw;

        // Re-aggregate strength using the supplied weights.
        for (int i = 0; i < raw.Length; i++)
        {
            var o = raw[i];
            double s = 0.0;
            if (o.IsPhraseApex)        s += cfg.WeightPhraseApex;
            if (o.IsMelismaApex)       s += cfg.WeightMelismaApex;
            if (o.IsPreCadentialDrive) s += cfg.WeightPreCadentialDrive;
            if (o.IsPodatusFirstNote)  s += cfg.WeightPodatus;
            if (o.IsTonicNeumeInitial) s += cfg.WeightTonicInitial;
            if (s > 1.0) s = 1.0;
            if (s < 0.0) s = 0.0;
            raw[i] = o with { SyntheticEpisemaStrength = s };
        }

        return raw;
    }

    private static void FlagPhraseApex(IReadOnlyList<ChantNoteAccentData> data, bool[] flag)
    {
        int n = data.Count;
        int phraseStart = 0;
        for (int i = 0; i < n; i++)
        {
            if (data[i].IsFirstNoteOfPhrase)
                phraseStart = i;

            if (data[i].IsAtPhraseBoundary || i == n - 1)
            {
                int maxPitch = int.MinValue;
                for (int k = phraseStart; k <= i; k++)
                    if (data[k].Pitch > maxPitch) maxPitch = data[k].Pitch;

                for (int k = phraseStart; k <= i; k++)
                    if (data[k].Pitch == maxPitch) flag[k] = true;

                // Next phrase begins after this boundary.
                phraseStart = i + 1;
            }
        }
    }

    private static void FlagMelismaApex(IReadOnlyList<ChantNoteAccentData> data, bool[] flag)
    {
        int n = data.Count;
        int i = 0;
        while (i < n)
        {
            // Find a syllable starting at i.
            if (!data[i].IsFirstNoteOfSyllable)
            {
                i++;
                continue;
            }

            int start = i;
            int end = i;
            for (int k = i + 1; k < n; k++)
            {
                if (data[k].IsFirstNoteOfSyllable) break;
                end = k;
            }

            int size = end - start + 1;
            if (size >= 4)
            {
                int maxPitch = int.MinValue;
                for (int k = start; k <= end; k++)
                    if (data[k].Pitch > maxPitch) maxPitch = data[k].Pitch;

                for (int k = start; k <= end; k++)
                    if (data[k].Pitch == maxPitch) flag[k] = true;
            }

            i = end + 1;
        }
    }
}
