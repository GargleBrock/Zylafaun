using System.Collections.Generic;
using System.Linq;
using Zylafaun.Services.Generators.GregorianChant.Corpus;

namespace Zylafaun.Services.Infrastructure.StochasticChant.Core
{
    /// <summary>
    /// Predefined mode profiles for common Gregorian modes.
    /// All parameters are explicit and hand-designed (non-learned).
    ///
    /// Authentic/plagal classification is explicit via <see cref="ModeProfile.IsAuthentic"/>.
    /// Corpus-derived defaults remain preferred when available, but these presets provide
    /// a complete eight-mode baseline including empirically measured incipit lock-in windows.
    /// </summary>
    public static class ModePresets
    {
        public static int GetEmpiricalIncipitLockInWindowSize(int modeNumber) => modeNumber switch
        {
            1 => 15,
            2 => 30,
            3 => 7,
            4 => 30,
            5 => 30,
            6 => 1,
            7 => 10,
            8 => 20,
            // Mode 9 (Aeolian) has NO corpus, so no empirical value exists. Dorian's
            // window is borrowed as an analytic stand-in: Aeolian shares the Protus
            // interval structure, so its modal identity should lock in comparably.
            9 => 15,
            _ => throw new ArgumentOutOfRangeException(nameof(modeNumber), modeNumber, "Mode must be between 1 and 9.")
        };

        public static List<int> GetEmpiricalConfusionPriorityModes(int modeNumber) => modeNumber switch
        {
            1 => new List<int> { 7, 5 },
            2 => new List<int> { 4, 7 },
            3 => new List<int> { 1, 4 },
            4 => new List<int> { 2, 7 },
            5 => new List<int> { 1, 7 },
            6 => new List<int> { 8, 2 },
            7 => new List<int> { 1, 2 },
            8 => new List<int> { 6, 2 },
            // Analytic stand-in (no corpus): the Protus modes share Aeolian's
            // interval vector, so they are its most plausible confusion rivals.
            9 => new List<int> { 1, 2 },
            _ => throw new ArgumentOutOfRangeException(nameof(modeNumber), modeNumber, "Mode must be between 1 and 9.")
        };

        /// <summary>
        /// Mode I - Dorian (authentic)
        /// Final: D, Dominant: A
        /// ✅ FULLY TESTED AND FUNCTIONAL
        /// </summary>
        public static ModeProfile Dorian => new()
        {
            ModeName = "Dorian (Mode I - Authentic)",
            ModeNumber = 1,
            IsAuthentic = true,
            Final = 0,           // D
            Dominant = 4,        // A (fifth above D, scale degree 4)
            ParticipatingTones = new HashSet<int>(),  // default: none (user opt-in)
            AmbitusLow = -3,     // B below final (corpus-verified)
            AmbitusHigh = 11,    // G above final (corpus-verified)
            PreferredDegrees = new Dictionary<int, float>
            {
                { 0, 1.5f },     // Final (D)
                { 2, 1.0f },     // F
                { 4, 2.0f },     // A (dominant)
                { 6, 0.8f }      // C
            },
            AvoidedDegrees = new Dictionary<int, float>
            {
                { 6, -0.5f },    // B (avoid tritone emphasis)
                { -1, -0.3f }    // C# below
            },
            IncipitLockInWindowSize = GetEmpiricalIncipitLockInWindowSize(1),
            ConfusionPriorityModes = GetEmpiricalConfusionPriorityModes(1),
            FinalApproachPatterns = new List<CadencePattern>
            {
                BuiltInCadencePatterns.DorianAuthentic,
                BuiltInCadencePatterns.SimpleDescent,
                BuiltInCadencePatterns.ExtendedAuthentic,
                BuiltInCadencePatterns.DirectToFinal
            },
            MediationCadencePatterns = new List<CadencePattern>
            {
                BuiltInCadencePatterns.ToDominant(4),   // A, this mode's dominant
                BuiltInCadencePatterns.UpperMediation,
                BuiltInCadencePatterns.RecitationHold
            },
            RecitingTonePolicy = new RecitingTonePolicy
            {
                DominantAttractionWeight = 5.0f,
                AllowedRecitationDeviation = 2,
                RecitationStabilityBonus = 3.0f
            },
            InitiumLeapFrequency = 0.30f,
            BoundaryLeapFrequency = 0.05f,
            LeapDirectionBiasStrength = 1.0f
        };

        /// <summary>
        /// Mode II - Hypodorian (plagal)
        /// Final: D, Dominant: A
        /// ⚠️ NOT VALIDATED - May produce incorrect behavior
        /// </summary>
        public static ModeProfile Hypodorian => new()
        {
            ModeName = "Hypodorian (Mode II - Plagal)",
            ModeNumber = 2,
            IsAuthentic = false,
            Final = 0,           // D
            Dominant = 2,        // F (third above D, scale degree 2)
            ParticipatingTones = new HashSet<int>(),  // default: none (user opt-in)
            AmbitusLow = -4,     // A below final (corpus-verified)
            AmbitusHigh = 9,     // E above final (corpus-verified)
            PreferredDegrees = new Dictionary<int, float>
            {
                { 0, 1.6f },     // Final (D)
                { 2, 1.7f },     // F (dominant)
                { 1, 1.0f },     // E
                { -1, 0.7f }     // A below
            },
            AvoidedDegrees = new Dictionary<int, float>
            {
                { 6, -0.4f },    // B (leaning tone, avoid emphasis)
                { 8, -0.4f }     // C# (avoid augmented sound)
            },
            IncipitLockInWindowSize = GetEmpiricalIncipitLockInWindowSize(2),
            ConfusionPriorityModes = GetEmpiricalConfusionPriorityModes(2),
            FinalApproachPatterns = new List<CadencePattern>
            {
                BuiltInCadencePatterns.DorianAuthentic,
                BuiltInCadencePatterns.SimpleDescent,
                BuiltInCadencePatterns.DirectToFinal
            },
            MediationCadencePatterns = new List<CadencePattern>
            {
                BuiltInCadencePatterns.ToDominant(2)    // F, this mode's dominant
            },
            RecitingTonePolicy = new RecitingTonePolicy
            {
                DominantAttractionWeight = 4.5f,
                AllowedRecitationDeviation = 2,
                RecitationStabilityBonus = 3.0f
            },
            InitiumLeapFrequency = 0.05f,
            BoundaryLeapFrequency = 0.02f,
            LeapDirectionBiasStrength = 0.5f
        };

        /// <summary>
        /// Mode III - Phrygian (authentic)
        /// Final: E, Dominant: C (minor sixth above in practice, but C = B in medieval)
        /// ⚠️ NOT VALIDATED - May produce incorrect behavior
        /// </summary>
        public static ModeProfile Phrygian => new()
        {
            ModeName = "Phrygian (Mode III - Authentic)",
            ModeNumber = 3,
            IsAuthentic = true,
            Final = 0,           // E
            Dominant = 5,        // C (sixth above E, historically shifted from B)
            ParticipatingTones = new HashSet<int>(),  // default: none (user opt-in)
            AmbitusLow = -4,     // B below final (corpus-verified)
            AmbitusHigh = 9,     // F above final (corpus-verified)
            PreferredDegrees = new Dictionary<int, float>
            {
                { 0, 1.5f },     // Final (E)
                { 2, 1.2f },     // G
                { 5, 2.0f },     // C (dominant)
                { 3, 0.8f }      // A
            },
            AvoidedDegrees = new Dictionary<int, float>
            {
                { 5, -0.5f },    // Avoid A (creates augmented feeling)
            },
            IncipitLockInWindowSize = GetEmpiricalIncipitLockInWindowSize(3),
            ConfusionPriorityModes = GetEmpiricalConfusionPriorityModes(3),
            FinalApproachPatterns = new List<CadencePattern>
            {
                BuiltInCadencePatterns.PhrygianHalf,
                BuiltInCadencePatterns.SimpleDescent,
                BuiltInCadencePatterns.ExtendedAuthentic,
                BuiltInCadencePatterns.DirectToFinal
            },
            MediationCadencePatterns = new List<CadencePattern>
            {
                BuiltInCadencePatterns.ToDominant(5),   // C, this mode's dominant
                BuiltInCadencePatterns.SubdominantPause
            },
            RecitingTonePolicy = new RecitingTonePolicy
            {
                DominantAttractionWeight = 3.0f,  // Weaker recitation pull
                AllowedRecitationDeviation = 3,
                RecitationStabilityBonus = 2.0f
            },
            InitiumLeapFrequency = 0.15f,
            BoundaryLeapFrequency = 0.03f,
            LeapDirectionBiasStrength = 1.0f
        };

        /// <summary>
        /// Mode IV - Hypophrygian (plagal)
        /// Final: E, Dominant: C (minor sixth above)
        /// ⚠️ NOT VALIDATED - May produce incorrect behavior
        /// </summary>
        public static ModeProfile Hypophrygian => new()
        {
            ModeName = "Hypophrygian (Mode IV - Plagal)",
            ModeNumber = 4,
            IsAuthentic = false,
            Final = 0,           // E
            Dominant = 3,        // A (fourth above E, scale degree 3)
            ParticipatingTones = new HashSet<int>(),  // default: none (user opt-in)
            AmbitusLow = -4,     // B below final (corpus-verified)
            AmbitusHigh = 9,     // F above final (corpus-verified)
            PreferredDegrees = new Dictionary<int, float>
            {
                { 0, 1.6f },     // Final (E)
                { 1, 1.1f },     // F
                { 3, 1.7f },     // A (dominant)
                { 2, 0.7f }      // G
            },
            AvoidedDegrees = new Dictionary<int, float>
            {
                { 5, -0.4f },    // Avoid A (creates augmented feeling)
            },
            IncipitLockInWindowSize = GetEmpiricalIncipitLockInWindowSize(4),
            ConfusionPriorityModes = GetEmpiricalConfusionPriorityModes(4),
            FinalApproachPatterns = new List<CadencePattern>
            {
                BuiltInCadencePatterns.PhrygianHalf,
                BuiltInCadencePatterns.SimpleDescent,
                BuiltInCadencePatterns.DirectToFinal
            },
            MediationCadencePatterns = new List<CadencePattern>
            {
                BuiltInCadencePatterns.ToDominant(3),   // A, this mode's dominant
                BuiltInCadencePatterns.SubdominantPause,
                BuiltInCadencePatterns.RecitationHold
            },
            RecitingTonePolicy = new RecitingTonePolicy
            {
                DominantAttractionWeight = 3.5f,
                AllowedRecitationDeviation = 3,
                RecitationStabilityBonus = 2.0f
            },
            InitiumLeapFrequency = 0.05f,
            BoundaryLeapFrequency = 0.02f,
            LeapDirectionBiasStrength = 0.5f
        };

        /// <summary>
        /// Mode V - Lydian (authentic)
        /// Final: F, Dominant: C (fifth above)
        /// ⚠️ NOT VALIDATED - May produce incorrect behavior
        /// </summary>
        public static ModeProfile Lydian => new()
        {
            ModeName = "Lydian (Mode V - Authentic)",
            ModeNumber = 5,
            IsAuthentic = true,
            Final = 0,           // F
            Dominant = 4,        // C (fifth above, corpus-verified)
            ParticipatingTones = new HashSet<int>(),  // default: none (user opt-in)
            AmbitusLow = -4,     // C below final (corpus-verified)
            AmbitusHigh = 8,     // D above final (corpus-verified)
            PreferredDegrees = new Dictionary<int, float>
            {
                { 0, 1.5f },     // Final (F)
                { 4, 1.0f },     // B? (characteristic tritone)
                { 5, 2.0f },     // C (dominant)
                { 7, 0.9f }      // D
            },
            AvoidedDegrees = new Dictionary<int, float>
            {
                { 3, -0.3f },    // Slight avoid of B? (mode wants B?)
            },
            IncipitLockInWindowSize = GetEmpiricalIncipitLockInWindowSize(5),
            ConfusionPriorityModes = GetEmpiricalConfusionPriorityModes(5),
            FinalApproachPatterns = new List<CadencePattern>
            {
                BuiltInCadencePatterns.SimpleDescent,
                BuiltInCadencePatterns.ExtendedAuthentic,
                BuiltInCadencePatterns.DirectToFinal
            },
            MediationCadencePatterns = new List<CadencePattern>
            {
                BuiltInCadencePatterns.ToDominant(4)    // C over F / D over G: this mode's dominant
            },
            RecitingTonePolicy = new RecitingTonePolicy
            {
                DominantAttractionWeight = 5.0f,
                AllowedRecitationDeviation = 2,
                RecitationStabilityBonus = 3.5f
            },
            InitiumLeapFrequency = 0.45f,
            BoundaryLeapFrequency = 0.05f,
            LeapDirectionBiasStrength = 1.0f
        };

        /// <summary>
        /// Mode VI - Hypolydian (plagal)
        /// Final: F, Dominant: C (fifth above)
        /// ⚠️ NOT VALIDATED - May produce incorrect behavior
        /// </summary>
        public static ModeProfile Hypolydian => new()
        {
            ModeName = "Hypolydian (Mode VI - Plagal)",
            ModeNumber = 6,
            IsAuthentic = false,
            Final = 0,           // F
            Dominant = 2,        // A (third above, corpus-verified)
            ParticipatingTones = new HashSet<int>(),  // default: none (user opt-in)
            AmbitusLow = -5,     // C below final (corpus-verified)
            AmbitusHigh = 8,     // D above final (corpus-verified)
            PreferredDegrees = new Dictionary<int, float>
            {
                { 0, 1.6f },     // Final (F)
                { 5, 1.8f },     // C (dominant)
                { 4, 0.9f },     // B (avoid augmented second)
                { 3, 0.8f }      // D (plagal characteristic)
            },
            AvoidedDegrees = new Dictionary<int, float>
            {
                { 3, -0.2f }     // Slight avoid of D (plagal flavor)
            },
            IncipitLockInWindowSize = GetEmpiricalIncipitLockInWindowSize(6),
            ConfusionPriorityModes = GetEmpiricalConfusionPriorityModes(6),
            FinalApproachPatterns = new List<CadencePattern>
            {
                BuiltInCadencePatterns.SimpleDescent,
                BuiltInCadencePatterns.DirectToFinal,
                BuiltInCadencePatterns.UpperMediation
            },
            MediationCadencePatterns = new List<CadencePattern>
            {
                BuiltInCadencePatterns.ToDominant(2),   // A, this mode's dominant
                BuiltInCadencePatterns.UpperMediation
            },
            RecitingTonePolicy = new RecitingTonePolicy
            {
                DominantAttractionWeight = 4.5f,
                AllowedRecitationDeviation = 2,
                RecitationStabilityBonus = 3.0f
            },
            InitiumLeapFrequency = 0.05f,
            BoundaryLeapFrequency = 0.02f,
            LeapDirectionBiasStrength = 0.5f
        };

        /// <summary>
        /// Mode VII - Mixolydian (authentic)
        /// Final: G, Dominant: D (fifth above)
        /// ⚠️ NOT VALIDATED - May produce incorrect behavior
        /// </summary>
        public static ModeProfile Mixolydian => new()
        {
            ModeName = "Mixolydian (Mode VII - Authentic)",
            ModeNumber = 7,
            IsAuthentic = true,
            Final = 0,           // G
            Dominant = 4,        // D (fifth above, corpus-verified)
            ParticipatingTones = new HashSet<int>(),  // default: none (user opt-in)
            AmbitusLow = -1,     // F below final (corpus profile: mode 7 spans -1..7)
            AmbitusHigh = 8,     // E above final (corpus-verified)
            PreferredDegrees = new Dictionary<int, float>
            {
                { 0, 1.5f },     // Final (G)
                { 5, 2.0f },     // D (dominant)
                { 7, 1.0f },     // F (characteristic subtonic)
                { 2, 0.9f }      // A
            },
            AvoidedDegrees = new Dictionary<int, float>
            {
                { 8, -0.4f },    // F# would create major feel
            },
            IncipitLockInWindowSize = GetEmpiricalIncipitLockInWindowSize(7),
            ConfusionPriorityModes = GetEmpiricalConfusionPriorityModes(7),
            FinalApproachPatterns = new List<CadencePattern>
            {
                BuiltInCadencePatterns.SimpleDescent,
                BuiltInCadencePatterns.ExtendedAuthentic,
                BuiltInCadencePatterns.DirectToFinal
            },
            MediationCadencePatterns = new List<CadencePattern>
            {
                BuiltInCadencePatterns.ToDominant(4)    // C over F / D over G: this mode's dominant
            },
            RecitingTonePolicy = new RecitingTonePolicy
            {
                DominantAttractionWeight = 5.0f,
                AllowedRecitationDeviation = 2,
                RecitationStabilityBonus = 3.0f
            },
            InitiumLeapFrequency = 0.40f,
            BoundaryLeapFrequency = 0.05f,
            LeapDirectionBiasStrength = 1.0f
        };

        /// <summary>
        /// Mode VIII - Hypomixolydian (plagal)
        /// Final: G, Dominant: D (fifth above)
        /// ⚠️ NOT VALIDATED - May produce incorrect behavior
        /// </summary>
        public static ModeProfile Hypomixolydian => new()
        {
            ModeName = "Hypomixolydian (Mode VIII - Plagal)",
            ModeNumber = 8,
            IsAuthentic = false,
            Final = 0,           // G
            Dominant = 3,        // C (fourth above, corpus-verified)
            ParticipatingTones = new HashSet<int>(),  // default: none (user opt-in)
            AmbitusLow = -5,     // C below final (corpus-verified)
            AmbitusHigh = 7,     // F above final (corpus-verified)
            PreferredDegrees = new Dictionary<int, float>
            {
                { 0, 1.6f },     // Final (G)
                { 5, 1.8f },     // D (dominant)
                { 7, 1.0f },     // F (leaning tone)
                { 2, 0.8f }      // A
            },
            AvoidedDegrees = new Dictionary<int, float>
            {
                { 8, -0.4f },    // F# would create major feel
            },
            IncipitLockInWindowSize = GetEmpiricalIncipitLockInWindowSize(8),
            ConfusionPriorityModes = GetEmpiricalConfusionPriorityModes(8),
            FinalApproachPatterns = new List<CadencePattern>
            {
                BuiltInCadencePatterns.SimpleDescent,
                BuiltInCadencePatterns.DirectToFinal
            },
            MediationCadencePatterns = new List<CadencePattern>
            {
                BuiltInCadencePatterns.ToDominant(3)    // C, this mode's dominant
            },
            RecitingTonePolicy = new RecitingTonePolicy
            {
                DominantAttractionWeight = 4.5f,
                AllowedRecitationDeviation = 2,
                RecitationStabilityBonus = 3.0f
            },
            InitiumLeapFrequency = 0.10f,
            BoundaryLeapFrequency = 0.02f,
            LeapDirectionBiasStrength = 0.5f
        };

        /// <summary>
        /// Mode IX - Aeolian (authentic). Final: A, Dominant: E.
        /// Post-Gregorian modal extension (Glarean); NO corpus exists, so every
        /// numeric table here is hand-designed, inherited from Dorian — the mode
        /// whose Protus interval structure Aeolian shares — as a tuning stand-in.
        /// Cadential cells/patterns are deliberately the same degree patterns
        /// (user decision 2026-07-07: Aeolian inherits the cadential cells).
        /// </summary>
        public static ModeProfile Aeolian => new()
        {
            ModeName = "Aeolian (Mode IX - Authentic)",
            ModeNumber = 9,
            IsAuthentic = true,
            Final = 0,           // A
            Dominant = 4,        // E (fifth above A, scale degree 4)
            ParticipatingTones = new HashSet<int>(),  // default: none (user opt-in)
            AmbitusLow = -3,     // F below final (mirrors Dorian's span; no corpus to verify)
            AmbitusHigh = 11,    // D above the octave (mirrors Dorian's span; no corpus to verify)
            PreferredDegrees = new Dictionary<int, float>
            {
                { 0, 1.5f },     // Final (A)
                { 2, 1.0f },     // C (mediant)
                { 4, 2.0f },     // E (dominant)
                { 6, 0.8f }      // G (subtonium degree, cadence approach)
            },
            AvoidedDegrees = new Dictionary<int, float>
            {
                { 5, -0.3f }     // F: soft-avoid emphasis (tritone with B; upper neighbor of the dominant)
            },
            IncipitLockInWindowSize = GetEmpiricalIncipitLockInWindowSize(9),
            ConfusionPriorityModes = GetEmpiricalConfusionPriorityModes(9),
            FinalApproachPatterns = new List<CadencePattern>
            {
                BuiltInCadencePatterns.DorianAuthentic,
                BuiltInCadencePatterns.SimpleDescent,
                BuiltInCadencePatterns.ExtendedAuthentic,
                BuiltInCadencePatterns.DirectToFinal
            },
            MediationCadencePatterns = new List<CadencePattern>
            {
                BuiltInCadencePatterns.ToDominant(4),   // A, this mode's dominant
                BuiltInCadencePatterns.UpperMediation,
                BuiltInCadencePatterns.RecitationHold
            },
            RecitingTonePolicy = new RecitingTonePolicy
            {
                DominantAttractionWeight = 5.0f,
                AllowedRecitationDeviation = 2,
                RecitationStabilityBonus = 3.0f
            },
            InitiumLeapFrequency = 0.30f,   // authentic P5 initium A→E (Dorian's value)
            BoundaryLeapFrequency = 0.05f,
            LeapDirectionBiasStrength = 1.0f
        };

        /// <summary>
        /// Gets all predefined mode presets.
        /// </summary>
        public static List<ModeProfile> GetAllModes()
        {
            return new List<ModeProfile>
            {
                Dorian,
                Hypodorian,
                Phrygian,
                Hypophrygian,
                Lydian,
                Hypolydian,
                Mixolydian,
                Hypomixolydian,
                Aeolian
            };
        }

        /// <summary>
        /// Gets a mode by name (case-insensitive).
        /// </summary>
        public static ModeProfile? GetModeByName(string name)
        {
            var normalized = name.ToLowerInvariant();

            // Aeolian must be tested BEFORE the Dorian arm: "mode ix" contains the
            // substring "mode i", which would otherwise match as Dorian.
            if (normalized.Contains("aeolian") || normalized.Contains("mode ix") || normalized.Contains("mode 9"))
                return Aeolian;
            if (normalized.Contains("dorian") || normalized.Contains("mode i") || normalized.Contains("mode 1"))
                return Dorian;
            if (normalized.Contains("hypodorian") || normalized.Contains("mode ii") || normalized.Contains("mode 2"))
                return Hypodorian;
            if (normalized.Contains("phrygian") || normalized.Contains("mode iii") || normalized.Contains("mode 3"))
                return Phrygian;
            if (normalized.Contains("hypophrygian") || normalized.Contains("mode iv") || normalized.Contains("mode 4"))
                return Hypophrygian;
            if (normalized.Contains("lydian") || normalized.Contains("mode v") || normalized.Contains("mode 5"))
                return Lydian;
            if (normalized.Contains("hypolydian") || normalized.Contains("mode vi") || normalized.Contains("mode 6"))
                return Hypolydian;
            if (normalized.Contains("mixolydian") || normalized.Contains("mode vii") || normalized.Contains("mode 7"))
                return Mixolydian;
            if (normalized.Contains("hypomixolydian") || normalized.Contains("mode viii") || normalized.Contains("mode 8"))
                return Hypomixolydian;

            return null;
        }

        private static IReadOnlyDictionary<int, ModeProfile>? _corpusDefaults;

        private static IReadOnlyDictionary<int, ModeProfileDefaults>? _embeddedCorpusModeDefaults;

        public static IReadOnlyDictionary<int, ModeProfileDefaults> GetEmbeddedCorpusDerivedDefaults()
        {
            if (_embeddedCorpusModeDefaults != null)
                return _embeddedCorpusModeDefaults;

            _embeddedCorpusModeDefaults = CorpusDerivedEmbeddedModeDefaults.GetAll();
            return _embeddedCorpusModeDefaults;
        }

        public static ModeProfileDefaults GetEmbeddedCorpusDerivedDefaultsForMode(int modeNumber)
            => CorpusDerivedEmbeddedModeDefaults.GetOrThrow(modeNumber);

        public static IReadOnlyDictionary<int, ModeProfile> GetCorpusDerivedDefaults(CantusMelodyCorpus corpus)
        {
            if (_corpusDefaults != null)
                return _corpusDefaults;

            var stats = CantusModeStatisticsExtractor.Compute(corpus);
            var incipitProfiles = ModalIncipitProfileAnalyzer.BuildProfiles(corpus);
            var confusionPriorityModes = ModalIncipitProfileAnalyzer.BuildConfusionPriorityModes(incipitProfiles);
            var result = new Dictionary<int, ModeProfile>();

            foreach (var kvp in stats)
            {
                if (!incipitProfiles.TryGetValue(kvp.Key, out var incipitProfile))
                {
                    throw new InvalidOperationException(
                        $"Corpus-derived incipit profile missing for mode {kvp.Key}. " +
                        "Empirical incipit lock-in data must be present before constructing corpus-derived mode defaults.");
                }

                var enriched = kvp.Value with
                {
                    IncipitLockInWindowSize = incipitProfile.LockInWindowSize,
                    IncipitWindowDegreeDistribution = incipitProfile.IncipitWindowDegreeDistribution
                        .ToDictionary(x => x.Key, x => x.Value)
                };

                var profile = CorpusDerivedModePresetFactory.CreateFromCorpus(enriched);
                if (confusionPriorityModes.TryGetValue(kvp.Key, out var rivals))
                    profile.ConfusionPriorityModes = rivals.ToList();

                result[kvp.Key] = profile;
            }

            _corpusDefaults = result;
            return _corpusDefaults;
        }

        public static ModeProfile GetModeOrCorpusDefault(int modeNumber, CantusMelodyCorpus? corpus)
        {
            var match = GetAllModes().FirstOrDefault(m => m.ModeNumber == modeNumber);
            if (match != null)
                return match;

            if (corpus != null)
            {
                var defaults = GetCorpusDerivedDefaults(corpus);
                if (defaults.TryGetValue(modeNumber, out var fromCorpus))
                    return fromCorpus;
            }

            return Dorian;
        }
    }

    /// <summary>
    /// Predefined phrase plan templates.
    /// </summary>
    public static class PhrasePlanPresets
    {
        /// <summary>
        /// Simple single-phrase chant (20 notes).
        /// </summary>
        public static PhrasePlan SimpleChant => new()
        {
            NumPhrases = 1,
            Phrases = new List<PhraseDefinition>
            {
                new PhraseDefinition
                {
                    TargetNoteCount = 20,
                    ApexPosition = 0.6f,
                    ApexTargetDegree = 7,
                    EndingCadenceId = "dorian-authentic",
                    ZoneRatios = new ZoneRatios
                    {
                        Intonation = 0.15f,
                        Recitation = 0.50f,
                        Mediation = 0.20f,
                        Termination = 0.15f
                    }
                }
            }
        };

        /// <summary>
        /// Two-phrase antiphon structure.
        /// </summary>
        public static PhrasePlan Antiphon => new()
        {
            NumPhrases = 2,
            Phrases = new List<PhraseDefinition>
            {
                new PhraseDefinition
                {
                    TargetNoteCount = 15,
                    ApexPosition = 0.5f,
                    ApexTargetDegree = 5,
                    EndingCadenceId = "simple-descent",
                    ZoneRatios = new ZoneRatios
                    {
                        Intonation = 0.20f,
                        Recitation = 0.45f,
                        Mediation = 0.20f,
                        Termination = 0.15f
                    }
                },
                new PhraseDefinition
                {
                    TargetNoteCount = 18,
                    ApexPosition = 0.65f,
                    ApexTargetDegree = 7,
                    EndingCadenceId = "extended-authentic",
                    ZoneRatios = new ZoneRatios
                    {
                        Intonation = 0.15f,
                        Recitation = 0.50f,
                        Mediation = 0.20f,
                        Termination = 0.15f
                    }
                }
            }
        };

        /// <summary>
        /// Extended psalm tone structure (4 phrases).
        /// </summary>
        public static PhrasePlan PsalmTone => new()
        {
            NumPhrases = 4,
            Phrases = new List<PhraseDefinition>
            {
                // Intonation phrase
                new PhraseDefinition
                {
                    TargetNoteCount = 8,
                    ApexPosition = 0.7f,
                    ApexTargetDegree = 5,
                    EndingCadenceId = "to-dominant"
                },
                // First recitation
                new PhraseDefinition
                {
                    TargetNoteCount = 12,
                    ApexPosition = 0.5f,
                    ApexTargetDegree = 5,
                    EndingCadenceId = "recitation-hold"
                },
                // Second recitation
                new PhraseDefinition
                {
                    TargetNoteCount = 12,
                    ApexPosition = 0.5f,
                    ApexTargetDegree = 5,
                    EndingCadenceId = "upper-mediation"
                },
                // Final cadence
                new PhraseDefinition
                {
                    TargetNoteCount = 10,
                    ApexPosition = 0.6f,
                    ApexTargetDegree = 7,
                    EndingCadenceId = "extended-authentic"
                }
            }
        };
    }
}
