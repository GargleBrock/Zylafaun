using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Navigation;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Infrastructure.StochasticChant.UI;
using Zylafaun.Services.Serialization;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.ChantStudio;

/// <summary>
/// Snapshots and rehydrates Diatonic Modal Monophony Studio inputs as a
/// <see cref="ChantGenerationRecipe"/>. Pure helpers — no UI subscriptions.
/// </summary>
public static class ChantGenerationRecipeService
{
    // ───────────────────────── BUILD ─────────────────────────

    public static ChantGenerationRecipe Build(
        ChantSuiteNode suiteRoot,
        int seed,
        RhythmApproach rhythmApproach,
        string storageScope,
        string compositionNameId,
        string? modePresetName,
        StochasticChantConfig? stochasticConfig,
        int? timeSignatureNumerator = null,
        int? timeSignatureDenominator = null)
    {
        if (suiteRoot is null) throw new ArgumentNullException(nameof(suiteRoot));

        var recipe = new ChantGenerationRecipe
        {
            // Keep the single legacy Seed field in sync with the root of the seed
            // tree (ISS-033) so old readers and the root-seed migration agree.
            Seed = suiteRoot.NodeSeed ?? seed,
            RhythmApproach = rhythmApproach,
            TimeSignatureNumerator = timeSignatureNumerator,
            TimeSignatureDenominator = timeSignatureDenominator,
            StorageScope = storageScope ?? "System",
            CompositionNameId = compositionNameId ?? string.Empty,
            ModePresetName = modePresetName,
            Stochastic = stochasticConfig?.Clone(),
            Suite = (ChantSuiteNodeSnapshot)CaptureNode(suiteRoot),

            // Capture the active rhythm-allocator tuning so regeneration is
            // rhythm-identical. Both allocators read these process-global statics
            // (ChantGenerationOptions.Current is never assigned), so this is the
            // exact parameter set that produced the durations being saved.
            // Both are captured regardless of approach so switching approach in a
            // rehydrated studio still reproduces. Records are immutable, so no clone.
            SolesmesRhythm = SolesmesRhythmAllocator.Parameters,
            PseudoMetricRhythm = PseudoMetricRhythmAllocator.Parameters,
            SemiologicalRhythm = SemiologicalRhythmAllocator.Parameters,
            RepercussionArticulation = RepercussionArticulationParameters.Current,

            // D479: the crotchet reference — the written tempo and the breath-time tempo.
            CrotchetMilliseconds = Zylafaun.Services.Generators.GregorianChant.ChantTempo.CrotchetMilliseconds,

            // D489 first amendment: the generator version carries the participating tones.
            ParticipatingTones = Zylafaun.Services.Generators.GregorianChant.Modal.ModeParticipatingTones.Declared(),

            // Conjunct-dominance and repercussion dials are now suite-level settings
            // (the source of truth moved off the process-global statics). Capture the
            // suite defaults; per-unit overrides ride on each unit's snapshot.
            ConjunctDominanceDial = suiteRoot.ConjunctDominanceDial,
            RepercussionDial = suiteRoot.RepercussionDial,

            // D229: the suite's full walker parameter record — every walker knob.
            // Same reproducibility contract as the dials; per-unit sparse overrides
            // ride on each unit's snapshot, per-phrase ones inside ContourOverrides.
            WalkerParameters = suiteRoot.WalkerParameters,

            // D294 eighty-seventh amendment: the word-morphology profile's suite setting.
            // Per-unit overrides ride on each unit's snapshot, per-phrase ones inside
            // ContourOverrides. (No library version: every piece reads the newest, D466.)
            WordMorphology = suiteRoot.WordMorphology,
            // D294 ninety-fifth amendment: what made the words.
            WordMaker = suiteRoot.WordMaker,
            // D572: the Experimental tab's switch; null when off.
            VaryModeBetweenUnits = suiteRoot.VaryModeBetweenUnits ? true : null,
            // C215: the length given from the Msrs box.
            WantedMeasures = suiteRoot.WantedMeasures,
            // D575: the Experimental tab's second switch; false when off, null when on.
            SomeAntiphonsWithoutBFlat = suiteRoot.SomeAntiphonsWithoutBFlat ? null : false,

            // Cell-elaboration dials (suite-level, 2026-07-07): part of the same
            // seed-reproducibility contract — elaboration draws from the seeded rng.
            CellElaborationDial = suiteRoot.CellElaborationDial,
            CellElaborationExtent = suiteRoot.CellElaborationExtent,
            CellElaborationDegree = suiteRoot.CellElaborationDegree,
            CellElaborationLowerPreference = suiteRoot.CellElaborationLowerPreference,
            CellElaborationQuickDeliveryShare = suiteRoot.CellElaborationQuickDeliveryShare
        };

        return recipe;
    }

    private static ChantTimelineNodeSnapshot CaptureNode(ChantTimelineNode node)
    {
        ChantTimelineNodeSnapshot snap = node switch
        {
            ChantSuiteNode c => new ChantSuiteNodeSnapshot
            {
                Title = c.Title,
                IsAutocompleteEnabled = c.IsAutocompleteEnabled,
                Assemblage = c.Assemblage,
                FramingMode = c.FramingMode,
                ArsisThesisDials = c.ArsisThesisDials,
                ThesisViolation = c.ThesisViolation,
                RestLengths = c.RestLengths
            },
            ChantUnitNode u => new ChantTimelineNodeSnapshot
            {
                Kind = "Unit",
                // Full profile is authoritative on reload; ChantLevelKind + preset
                // kind are kept for backward/forward-compatible readers.
                MorphologyProfile = ToProfileDto(u.MorphologyProfile),
                MorphologyPreset = u.MorphologyProfile.Preset,
                ChantLevelKind = u.ChantLevelKind,
                IsReprise = u.IsReprise,
                RepriseSourceIndex = u.RepriseSourceIndex,
                PerformingGroupOverride = u.PerformingGroupOverride,
                ContrafactumRepeat = u.ContrafactumRepeat,
                DifferentiaId = u.DifferentiaId,
                ConjunctDominanceDialOverride = u.ConjunctDominanceDialOverride,
                RepercussionDialOverride = u.RepercussionDialOverride,
                WalkerOverrides = u.WalkerOverrides,
                WordMorphologyOverride = u.WordMorphologyOverride,
                TenorPitchOrnament = u.TenorPitchOrnament,
                TenorRhythmOrnament = u.TenorRhythmOrnament,
                GeneralOrnament = u.GeneralOrnament,
                ArsisThesisDialOverrides = u.ArsisThesisDialOverrides,
                ThesisViolationOverride = u.ThesisViolationOverride,
                RestLengthOverrides = u.RestLengthOverrides
            },
            PhraseNode p => new ChantTimelineNodeSnapshot
            {
                Kind = "Phrase",
                PhraseTypeKind = p.PhraseTypeKind,
                ContourOverrides = p.ContourOverrides,
                ArsisThesisDialOverrides = p.ArsisThesisDialOverrides
            },
            WordNode w => new ChantTimelineNodeSnapshot
            {
                Kind = "Word",
                MelodicSegment = w.MelodicSegment,
                LastSchematic = w.LastSchematic is not null
                    ? CompositionMapper.ToDto(w.LastSchematic)
                    : null
            },
            _ => new ChantTimelineNodeSnapshot { Kind = "Generic" }
        };

        snap.NodeId = node.Id;
        snap.NodeSeed = node.NodeSeed;
        snap.IsLocked = node.IsLocked;
        snap.IsHole = node.IsHole;
        snap.Duration = node.Duration;
        snap.PhraseComponent = node.PhraseComponent;
        snap.TextureState = node.TextureState;
        snap.RealizationHint = node.RealizationHint;
        snap.Mode = node.Mode;
        snap.CentoReference = node.CentoReference;
        snap.HasMoraVoci = node.HasMoraVoci;
        snap.RealizationAlpha = node.RealizationAlpha;
        snap.RealizationBeta = node.RealizationBeta;
        snap.RealizationGamma = node.RealizationGamma;

        foreach (var child in node.Children)
            snap.Children.Add(CaptureNode(child));

        return snap;
    }

    // ───────────────────────── APPLY ─────────────────────────

    /// <summary>
    /// Rehydrates the chant suite tree on the given root from the recipe. The
    /// caller is responsible for subsequently applying rhythm approach, mode preset,
    /// stochastic config, and seed to the appropriate controls.
    /// </summary>
    public static void ApplyToSuite(ChantSuiteNode suiteRoot, ChantGenerationRecipe recipe)
    {
        if (suiteRoot is null) throw new ArgumentNullException(nameof(suiteRoot));
        if (recipe is null) throw new ArgumentNullException(nameof(recipe));

        var suiteSnap = recipe.Suite;
        suiteRoot.Title = suiteSnap.Title;
        suiteRoot.IsAutocompleteEnabled = suiteSnap.IsAutocompleteEnabled;
        suiteRoot.Assemblage = suiteSnap.Assemblage;
        suiteRoot.FramingMode = suiteSnap.FramingMode;
        // Suite-default stochastic-walk dials. Null on legacy recipes → keep the
        // node's current default (conjunct 1.0, repercussion RepercussionParameters.Default
        // = 0.65) rather than zeroing recitation/stepwiseness.
        if (recipe.ConjunctDominanceDial is double conjunctDefault)
            suiteRoot.ConjunctDominanceDial = conjunctDefault;
        if (recipe.RepercussionDial is double repercussionDefault)
            suiteRoot.RepercussionDial = repercussionDefault;
        // D229: the walker knob record. Null on legacy recipes → keep the node's
        // current record (Default = the historical literals).
        if (recipe.WalkerParameters is { } walkerParameters)
            suiteRoot.WalkerParameters = walkerParameters;
        // D294 eighty-seventh amendment: the profile's suite setting; a recipe from before
        // it carries none, every knob as counted. A library version a recipe names is not
        // read: every piece reads the newest shipped library (D466).
        suiteRoot.WordMorphology = recipe.WordMorphology
            ?? new Services.Generators.GregorianChant.Structure.Morphology.Profile.WordMorphologySettings();
        // D294 ninety-fifth amendment: a recipe from before it was made by the walker.
        suiteRoot.WordMaker = recipe.WordMaker
            ?? Services.Generators.GregorianChant.Structure.Morphology.Profile.ChantWordMaker.Walker;
        // D572: a recipe from before it, or saved with the switch off, is off.
        suiteRoot.VaryModeBetweenUnits = recipe.VaryModeBetweenUnits == true;
        // C215: the length given from the Msrs box; a recipe from before it has none.
        suiteRoot.WantedMeasures = recipe.WantedMeasures;
        // D575: on unless the recipe was saved with the switch off.
        suiteRoot.SomeAntiphonsWithoutBFlat = recipe.SomeAntiphonsWithoutBFlat != false;
        // Cell-elaboration dials. Null on legacy recipes → keep the node's current
        // values (dial 0 = inert, extent 1, degree 1).
        // Byte-identity: a recipe from before these fields existed was generated
        // with the dial at 0 and no direction preference, so a missing value maps
        // to that old world explicitly rather than keeping the suite's (now
        // corpus-calibrated) defaults — otherwise regeneration would not
        // reproduce the stored output.
        suiteRoot.CellElaborationDial = recipe.CellElaborationDial ?? 0.0;
        if (recipe.CellElaborationExtent is int cellElabExtent)
            suiteRoot.CellElaborationExtent = cellElabExtent;
        if (recipe.CellElaborationDegree is int cellElabDegree)
            suiteRoot.CellElaborationDegree = cellElabDegree;
        suiteRoot.CellElaborationLowerPreference = recipe.CellElaborationLowerPreference ?? 0.5;
        // Null → 0: a recipe from before the quick-delivery knob delivered every
        // figure syllable-paced, so a missing value maps to that old world.
        suiteRoot.CellElaborationQuickDeliveryShare = recipe.CellElaborationQuickDeliveryShare ?? 0.0;
        // Suite-default arsis/thesis dials. Null on legacy recipes → keep the node's
        // current default (Neutral) rather than overwriting it.
        if (suiteSnap.ArsisThesisDials is { } arsisThesisDials)
            suiteRoot.ArsisThesisDials = arsisThesisDials;
        if (suiteSnap.ThesisViolation is { } thesisViolation)
            suiteRoot.ThesisViolation = thesisViolation;
        // Suite-default graded rest lengths (ISS-073). Null on legacy recipes → keep the
        // node's current default (RestLengthControls.Default = quarter/eighth, byte-identical
        // to pre-feature behavior) rather than overwriting it.
        if (suiteSnap.RestLengths is { } restLengths)
            suiteRoot.RestLengths = restLengths;
        ApplyCommon(suiteRoot, suiteSnap);

        // Seed-tree migration (ISS-033): legacy recipes carry only the single
        // recipe.Seed and no per-node seeds. Anchor the seed tree by stamping the
        // root with recipe.Seed when it has none of its own, so every null-seeded
        // descendant derives deterministically from it. New recipes already carry
        // suiteRoot.NodeSeed and this is a no-op.
        if (suiteRoot.NodeSeed is null)
            suiteRoot.NodeSeed = recipe.Seed;

        suiteRoot.Children.Clear();
        foreach (var childSnap in suiteSnap.Children)
        {
            var child = MaterializeNode(childSnap);
            if (child != null)
                suiteRoot.Children.Add(child);
        }
    }

    private static ChantTimelineNode? MaterializeNode(ChantTimelineNodeSnapshot snap)
    {
        ChantTimelineNode? node = snap.Kind switch
        {
            "Unit" => new ChantUnitNode(
                ResolveUnitProfile(snap),
                snap.PhraseComponent,
                snap.Duration)
            {
                IsReprise = snap.IsReprise,
                RepriseSourceIndex = snap.RepriseSourceIndex,
                PerformingGroupOverride = snap.PerformingGroupOverride,
                ContrafactumRepeat = snap.ContrafactumRepeat,
                DifferentiaId = snap.DifferentiaId,
                ConjunctDominanceDialOverride = snap.ConjunctDominanceDialOverride,
                RepercussionDialOverride = snap.RepercussionDialOverride,
                WalkerOverrides = snap.WalkerOverrides,
                WordMorphologyOverride = snap.WordMorphologyOverride,
                TenorPitchOrnament = snap.TenorPitchOrnament,
                TenorRhythmOrnament = snap.TenorRhythmOrnament,
                GeneralOrnament = snap.GeneralOrnament,
                ArsisThesisDialOverrides = snap.ArsisThesisDialOverrides,
                ThesisViolationOverride = snap.ThesisViolationOverride,
                RestLengthOverrides = snap.RestLengthOverrides
            },
            "Phrase" => snap.PhraseTypeKind.HasValue
                ? new PhraseNode(snap.PhraseTypeKind.Value, snap.PhraseComponent, snap.Duration)
                : new PhraseNode(snap.PhraseComponent, snap.Duration),
            "Word" => new WordNode(snap.MelodicSegment ?? MelodicSegmentKind.Initium, snap.Duration),
            _ => null
        };

        if (node == null) return null;

        if (snap.NodeId is { } nodeId)
            node.RestoreId(nodeId);

        ApplyCommon(node, snap);

        // Restore the cached pitch list onto WordNode leaves so the WordEditorDialog
        // can display the annotated pitch list immediately on first open without
        // requiring the user to re-click Generate.
        if (node is WordNode wordNode && snap.LastSchematic is not null)
        {
            wordNode.LastSchematic = CompositionMapper.FromDto(snap.LastSchematic);
        }

        // Restore per-phrase contour overrides so a reloaded recipe regenerates with
        // the same overridden contour (records are immutable, so no clone needed).
        if (node is PhraseNode phraseNode)
        {
            phraseNode.ContourOverrides = snap.ContourOverrides;
            phraseNode.ArsisThesisDialOverrides = snap.ArsisThesisDialOverrides;
        }

        foreach (var childSnap in snap.Children)
        {
            var child = MaterializeNode(childSnap);
            if (child != null)
                node.Children.Add(child);
        }

        return node;
    }

    /// <summary>
    /// Resolves a unit's morphology profile from a snapshot, newest field wins:
    /// full dimension DTO → preset kind → legacy <see cref="ChantLevelKind"/>.
    /// </summary>
    private static MelodicMorphologyProfile ResolveUnitProfile(ChantTimelineNodeSnapshot snap)
    {
        if (snap.MorphologyProfile is { } dto)
            return FromProfileDto(dto);
        if (snap.MorphologyPreset is { } preset)
            return MorphologyPresetRegistry.Get(preset);
        return (snap.ChantLevelKind ?? ChantLevelKind.Antiphon).ToProfile();
    }

    private static MorphologyProfileDto ToProfileDto(MelodicMorphologyProfile p) => new()
    {
        Preset = p.Preset,
        DisplayName = p.DisplayName,
        Description = p.Description,
        Mode = p.Mode,
        Density = p.Density,
        Ambitus = p.Ambitus,
        Contour = p.Contour,
        Recitation = p.Recitation,
        Cadence = p.Cadence,
        Ornament = p.Ornament,
        Formula = p.Formula,
        Boundary = p.Boundary,
        Repetition = p.Repetition,
        DefaultPhraseSequence = [.. p.DefaultPhraseSequence],
        CorpusGenre = p.CorpusGenre
    };

    private static MelodicMorphologyProfile FromProfileDto(MorphologyProfileDto d) => new()
    {
        Preset = d.Preset,
        DisplayName = d.DisplayName,
        Description = d.Description,
        Mode = d.Mode,
        Density = d.Density,
        Ambitus = d.Ambitus,
        Contour = d.Contour,
        Recitation = d.Recitation,
        Cadence = d.Cadence,
        Ornament = d.Ornament,
        Formula = d.Formula,
        Boundary = d.Boundary,
        Repetition = d.Repetition,
        DefaultPhraseSequence = [.. d.DefaultPhraseSequence],
        CorpusGenre = d.CorpusGenre
    };

    private static void ApplyCommon(ChantTimelineNode node, ChantTimelineNodeSnapshot snap)
    {
        if (snap.Duration > 0) node.Duration = snap.Duration;

        // Seed tree + lock (ISS-033). Absent in legacy recipes → null/false.
        node.NodeSeed = snap.NodeSeed;
        node.IsLocked = snap.IsLocked;
        node.IsHole = snap.IsHole;

        // Word nodes derive PhraseComponent from MelodicSegment in their
        // constructor / setter (see WordNode). Older saved recipes were stamped
        // with the legacy PhraseComponentKind.Intonation default for every word
        // regardless of segment. To repair that legacy data on load without
        // erasing any explicit user edits made later, only honor the persisted
        // PhraseComponent on a WordNode when it differs from the legacy
        // default. Non-word nodes apply the persisted value unconditionally.
        if (node is WordNode)
        {
            if (snap.PhraseComponent != PhraseComponentKind.Intonation)
                node.PhraseComponent = snap.PhraseComponent;
        }
        else
        {
            node.PhraseComponent = snap.PhraseComponent;
        }

        node.TextureState = snap.TextureState;
        node.RealizationHint = snap.RealizationHint;
        node.Mode = snap.Mode;
        node.CentoReference = snap.CentoReference;
        node.HasMoraVoci = snap.HasMoraVoci;
        node.RealizationAlpha = snap.RealizationAlpha;
        node.RealizationBeta = snap.RealizationBeta;
        node.RealizationGamma = snap.RealizationGamma;
    }

    /// <summary>
    /// Resolves a mode-preset display name back to the matching catalog item,
    /// or null when no match is found.
    /// </summary>
    public static ModePresetCatalog.ModePresetItem? ResolveModePreset(string? presetName)
    {
        if (string.IsNullOrWhiteSpace(presetName)) return null;
        // Backward compat: older recipes saved names like "Mode I: Dorian - Authentic".
        // Strip a leading "Mode " so they still match the current "I: Dorian" form.
        string normalized = presetName.StartsWith("Mode ", StringComparison.OrdinalIgnoreCase)
            ? presetName.Substring(5)
            : presetName;
        return ModePresetCatalog.All.FirstOrDefault(p =>
            string.Equals(p.DisplayName, normalized, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(p.Name, normalized, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(p.DisplayName, presetName, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(p.Name, presetName, StringComparison.OrdinalIgnoreCase));
    }
}
