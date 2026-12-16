using System.Diagnostics;
using System.Collections.Immutable;
using System.IO;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Corpus;

namespace Zylafaun.Services.Infrastructure.StochasticChant.Core
{
    /// <summary>
    /// Main orchestrator for Stochastic chant generation.
    /// Implements the full pipeline: ModeProfile ? PhrasePlan ? CandidateProposer 
    /// ? ConstraintFilter ? ScoringModel ? StochasticSelector ? TraceLogger
    /// </summary>
    public class StochasticChantCompositionGenerator : ICompositionGenerator
    {
        private readonly bool _applyDistanceCadenceOverride;

        private static void ApplyGeneratedModeDefaultsIfAvailable(ModeProfile mode)
        {
            if (mode == null)
                return;

            var generatedDefaults = CantusGeneratedDataAccess.TryGetGeneratedModeDefaults();
            if (generatedDefaults != null && generatedDefaults.TryGetValue(mode.ModeNumber, out var defaults))
            {
                mode.ConfusionPriorityModes = defaults.ConfusionPriorityModes?.ToList() ?? new List<int>();
                return;
            }

            if (mode.ModeNumber is >= 1 and <= 9 && (mode.ConfusionPriorityModes == null || mode.ConfusionPriorityModes.Count == 0))
            {
                mode.ConfusionPriorityModes = ModePresets.GetEmpiricalConfusionPriorityModes(mode.ModeNumber);
            }
        }

        private void UpdatePhraseIncipitLockInState(StochasticChantPitchContext context)
        {
            if (context == null || context.IncipitLockedIn)
                return;

            if (_incipitProfiles == null || _incipitProfiles.Count == 0)
                return;

            int phraseLength = context.History.Count - context.PhraseStartIndex;
            if (phraseLength <= 0 || phraseLength > context.IncipitWindowSize)
                return;

            var partialIncipit = new int[phraseLength];
            for (int i = 0; i < phraseLength; i++)
                partialIncipit[i] = context.History[context.PhraseStartIndex + i];

            var score = ModalIncipitProfileAnalyzer.ScorePartialIncipit(
                partialIncipit,
                _mode.ModeNumber,
                _incipitProfiles);

            if (score.IsLockedIn)
                context.IncipitLockedIn = true;
        }

        private static void LogFallbackEvent(string category, string message)
        {
            TraceLogger.LogInspectorEvent($"Fallback.{category}", message);
        }

        private static int? GetEffectiveUpperLimit(StochasticChantPitchContext context)
        {
            if (context == null)
                return null;

            if (context.DegreesAboveDominantLimit.HasValue)
                return context.ModeDominant + context.DegreesAboveDominantLimit.Value;

            return null;
        }

        private static int ClampToUpperLimitIfStrict(int degree, StochasticChantPitchContext context)
        {
            if (context == null)
                return degree;

            // Only hard-clamp when the exceed probability is zero.
            if (context.ExceedUpperLimitProbability > 0f)
                return degree;

            var ceiling = GetEffectiveUpperLimit(context);
            return ceiling.HasValue ? Math.Min(degree, ceiling.Value) : degree;
        }

        private static bool ShouldAllowAtOrAboveUpperLimit(int candidateDegree, StochasticChantPitchContext context, StochasticSelector selector)
        {
            if (context == null)
                return true;

            var ceiling = GetEffectiveUpperLimit(context);
            if (!ceiling.HasValue)
                return true;

            // Below ceiling is always allowed.
            int distanceFromCeiling = candidateDegree - ceiling.Value;
            if (distanceFromCeiling < 0)
                return true;

            float baseProb = Math.Clamp(context.ExceedUpperLimitProbability, 0f, 0.2f);
            if (baseProb <= 0f)
                return false;

            // Curve policy:
            // - == ceiling uses p
            // - > ceiling uses p/2, p/4, ... by distance
            // - Each time the melody has previously exceeded the ceiling, halve the allowance probability.
            float distanceFactor = (float)(1.0 / Math.Pow(2.0, distanceFromCeiling));
            float historyFactor = (float)(1.0 / Math.Pow(2.0, Math.Max(0, context.UpperLimitExceedCount)));
            float effectiveProb = baseProb * distanceFactor * historyFactor;
            return selector.GetNextRandom() < effectiveProb;
        }

        private static void UpdateReturnToDominantDecayState(int committedDegree, StochasticChantPitchContext context)
        {
            if (context == null)
                return;

            if (!context.EnableReturnToDominantDecayBias)
            {
                context.ReturnToDominantDecayCurrent = 0.0f;
                return;
            }

            var ceiling = GetEffectiveUpperLimit(context);
            if (ceiling.HasValue && committedDegree > ceiling.Value)
            {
                context.ReturnToDominantDecayCurrent = Math.Max(0.0f, context.ReturnToDominantDecayBiasStrength);
                context.UpperLimitExceedCount++;
                return;
            }

            float rate = Math.Clamp(context.ReturnToDominantDecayRate, 0.0f, 1.0f);
            context.ReturnToDominantDecayCurrent *= rate;
        }

        public const string GenerationModeParameterKey = "StochasticChant.GenerationMode";
        public const string GenerationNonceParameterKey = "StochasticChant.GenerationNonce";

        public const string UseCantusInternalPhraseAmbitusParameterKey = "StochasticChant.UseCantusInternalPhraseAmbitus";
        public const string CantusInternalPhraseAmbitusMinOverrideParameterKey = "StochasticChant.CantusInternalPhraseAmbitusMinOverride";
        public const string CantusInternalPhraseAmbitusMaxOverrideParameterKey = "StochasticChant.CantusInternalPhraseAmbitusMaxOverride";
        public const string CantusInternalPhraseAmbitusMaxSpanOverrideParameterKey = "StochasticChant.CantusInternalPhraseAmbitusMaxSpanOverride";

        public const string FinalPhraseEndingWindowMaxAllowedDegreeParameterKey = "StochasticChant.FinalPhraseEndingWindowMaxAllowedDegree";

        private enum GenerationMode
        {
            Deterministic = 0,
            Exploratory = 1
        }

        private static bool GetBoolParameter(GenerationContext context, string key, bool defaultValue)
        {
            if (context?.Parameters == null)
                return defaultValue;

            if (!context.Parameters.TryGetValue(key, out var v) || v is null)
                return defaultValue;

            return v switch
            {
                bool b => b,
                string s when bool.TryParse(s, out var parsed) => parsed,
                int i => i != 0,
                long l => l != 0,
                _ => defaultValue
            };
        }

        private static int? GetIntParameter(GenerationContext context, string key)
        {
            if (context?.Parameters == null)
                return null;

            if (!context.Parameters.TryGetValue(key, out var v) || v is null)
                return null;

            return v switch
            {
                int i => i,
                long l => unchecked((int)l),
                string s when int.TryParse(s, out var parsed) => parsed,
                _ => null
            };
        }

        public string GeneratorName => "Stochastic Chant Generator";

        private readonly ModeProfile _mode;
        private readonly PhrasePlan _phrasePlan;
        private readonly LeapPolicy _leapPolicy;
        private readonly ScoringWeights _weights;
        private readonly int _seed;
        private readonly bool _verboseLogging;

        private readonly int _maxRepeatRun;

        private readonly bool _hardRejectAmbitusViolation;
        private readonly bool _hardRejectMaxRepeatRunExceeded;
        private readonly bool _hardRejectMaxLeapSizeExceeded;
        private readonly bool _hardRejectForbiddenDegrees;
        private readonly bool _hardRejectUnreachableCadence;

        private readonly bool _hardRejectSiteOscillation;
        private readonly bool _hardRejectSmoothHillContours;
        private readonly bool _hardRejectRepeatedPatterns3To5;
        private readonly bool _hardRejectConsecutiveLeapsInStrictMode;
        private readonly bool _hardRejectUnhealedLeapsInStrictMode;

        // Probability-based constraints
        private readonly float _oscillationAllowance;
        private readonly int _smoothHillContourLimit;
        private readonly float _repeatedPatternAllowance;
        private readonly float _consecutiveLeapsAllowance;
        private readonly float _unhealedLeapsAllowance;
        private readonly int _maxDirectionalRun;

        // Upper pitch limit (relative to dominant)
        private readonly int _degreesAboveDominantLimit;
        private readonly float _exceedUpperLimitProbability;

        // Return-to-dominant decay bias
        private readonly bool _enableReturnToDominantDecayBias;
        private readonly float _returnToDominantDecayBiasStrength;
        private readonly float _returnToDominantDecayRate;

        // Phrase style
        private readonly PhraseStyle _phraseStyle;

        // Incipit constraints
        private readonly bool _avoidSubtonicInIncipit;
        private readonly int _incipitWindowSize;

        // Modal incipit profiles for generation-time modal clarity scoring
        private readonly IReadOnlyDictionary<int, ModalIncipitProfile>? _incipitProfiles;

        private static readonly string CantusCorpusPathParameterKey = "StochasticChant.CantusCorpusPath";

        public StochasticChantCompositionGenerator(
            ModeProfile mode,
            PhrasePlan phrasePlan,
            LeapPolicy leapPolicy,
            ScoringWeights weights,
            int seed = 42,
            bool verboseLogging = false,
            bool hardRejectSiteOscillation = false,
            int maxRepeatRun = 3,
            bool hardRejectAmbitusViolation = true,
            bool hardRejectMaxRepeatRunExceeded = true,
            bool hardRejectMaxLeapSizeExceeded = true,
            bool hardRejectForbiddenDegrees = true,
            bool hardRejectSmoothHillContours = true,
            bool hardRejectRepeatedPatterns3To5 = true,
            bool hardRejectConsecutiveLeapsInStrictMode = true,
            bool hardRejectUnhealedLeapsInStrictMode = true,
            bool hardRejectUnreachableCadence = true,
            float oscillationAllowance = 0.0f,
            int smoothHillContourLimit = 7,
            float repeatedPatternAllowance = 0.0f,
            float consecutiveLeapsAllowance = 0.0f,
            float unhealedLeapsAllowance = 0.0f,
            int maxDirectionalRun = 10,
            int degreesAboveDominantLimit = 2,
            float exceedUpperLimitProbability = 0.05f,
            bool enableReturnToDominantDecayBias = true,
            float returnToDominantDecayBiasStrength = 3.0f,
            float returnToDominantDecayRate = 0.6f,
            bool applyDistanceCadenceOverride = true,
            PhraseStyle phraseStyle = PhraseStyle.Melodic,
            bool avoidSubtonicInIncipit = true,
            int incipitWindowSize = 5)
        {
            _mode = mode ?? throw new ArgumentNullException(nameof(mode));
            ApplyGeneratedModeDefaultsIfAvailable(_mode);
            _phrasePlan = phrasePlan ?? throw new ArgumentNullException(nameof(phrasePlan));
            _leapPolicy = leapPolicy ?? throw new ArgumentNullException(nameof(leapPolicy));
            _weights = weights ?? throw new ArgumentNullException(nameof(weights));
            _seed = seed;
            _verboseLogging = verboseLogging;
            _applyDistanceCadenceOverride = applyDistanceCadenceOverride;

            _maxRepeatRun = maxRepeatRun;
            _hardRejectAmbitusViolation = hardRejectAmbitusViolation;
            _hardRejectMaxRepeatRunExceeded = hardRejectMaxRepeatRunExceeded;
            _hardRejectMaxLeapSizeExceeded = hardRejectMaxLeapSizeExceeded;
            _hardRejectForbiddenDegrees = hardRejectForbiddenDegrees;
            _hardRejectUnreachableCadence = hardRejectUnreachableCadence;

            _hardRejectSiteOscillation = hardRejectSiteOscillation;
            _hardRejectSmoothHillContours = hardRejectSmoothHillContours;
            _hardRejectRepeatedPatterns3To5 = hardRejectRepeatedPatterns3To5;
            _hardRejectConsecutiveLeapsInStrictMode = hardRejectConsecutiveLeapsInStrictMode;
            _hardRejectUnhealedLeapsInStrictMode = hardRejectUnhealedLeapsInStrictMode;

            // Probability-based constraints - use values directly, no fallback logic
            _oscillationAllowance = oscillationAllowance;
            _smoothHillContourLimit = smoothHillContourLimit;
            _repeatedPatternAllowance = repeatedPatternAllowance;
            _consecutiveLeapsAllowance = consecutiveLeapsAllowance;
            _unhealedLeapsAllowance = unhealedLeapsAllowance;
            _maxDirectionalRun = maxDirectionalRun;

            // Upper pitch limit (relative to dominant)
            _degreesAboveDominantLimit = degreesAboveDominantLimit;
            _exceedUpperLimitProbability = exceedUpperLimitProbability;

            _enableReturnToDominantDecayBias = enableReturnToDominantDecayBias;
            _returnToDominantDecayBiasStrength = returnToDominantDecayBiasStrength;
            _returnToDominantDecayRate = returnToDominantDecayRate;

            _phraseStyle = phraseStyle;

            // Incipit constraints
            _avoidSubtonicInIncipit = avoidSubtonicInIncipit;
            _incipitWindowSize = incipitWindowSize == 5
                ? mode.IncipitLockInWindowSize
                : incipitWindowSize;

            // Build modal incipit profiles from corpus (if available) for generation-time guidance
            var corpus = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
            _incipitProfiles = corpus != null
                ? ModalIncipitProfileAnalyzer.BuildProfiles(corpus)
                : null;

            // Validate configurations
            if (!_mode.Validate(out string modeError))
                throw new ArgumentException($"Invalid ModeProfile: {modeError}");

            if (!_phrasePlan.Validate(out string planError))
                throw new ArgumentException($"Invalid PhrasePlan: {planError}");

            if (!_leapPolicy.Validate(out string leapError))
                throw new ArgumentException($"Invalid LeapPolicy: {leapError}");
        }

        private static GenerationMode GetMode(GenerationContext context)
        {
            if (context?.Parameters == null)
                return GenerationMode.Deterministic;

            if (!context.Parameters.TryGetValue(GenerationModeParameterKey, out var v) || v is null)
                return GenerationMode.Deterministic;

            if (v is GenerationMode m)
                return m;

            if (v is string s && Enum.TryParse<GenerationMode>(s, ignoreCase: true, out var parsed))
                return parsed;

            if (v is int i && Enum.IsDefined(typeof(GenerationMode), i))
                return (GenerationMode)i;

            return GenerationMode.Deterministic;
        }

        private static int GetNonce(GenerationContext context)
        {
            if (context?.Parameters == null)
                return 0;

            if (!context.Parameters.TryGetValue(GenerationNonceParameterKey, out var v) || v is null)
                return 0;

            return v switch
            {
                int i => i,
                long l => unchecked((int)l),
                _ => 0
            };
        }

        private static int MixSeed(int baseSeed, int nonce)
        {
            unchecked
            {
                // Simple stable mixing to derive a different deterministic seed per nonce.
                int h = 17;
                h = (h * 31) + baseSeed;
                h = (h * 31) + nonce;
                return h;
            }
        }

        private static int MixSeed(int baseSeed, int a, int b)
        {
            unchecked
            {
                int h = 17;
                h = (h * 31) + baseSeed;
                h = (h * 31) + a;
                h = (h * 31) + b;
                return h;
            }
        }

        public async Task<GenerationResult> GenerateAsync(
            Composition composition,
            GenerationContext context,
            IProgress<GenerationProgress>? progress = null,
            CancellationToken cancellationToken = default)
        {
            var stopwatch = Stopwatch.StartNew();
            var result = new GenerationResult();

            try
            {
                var mode = GetMode(context);
                var nonce = GetNonce(context);
                var effectiveSeed = mode == GenerationMode.Exploratory ? MixSeed(_seed, nonce) : _seed;


                Debug.WriteLine("\n" + new string('=', 80));
                Debug.WriteLine("STOCHASTIC CHANT GENERATOR - STARTING");
                Debug.WriteLine(new string('=', 80));
                Debug.WriteLine($" Mode: {_mode.ModeName}");
                Debug.WriteLine($" Phrases: {_phrasePlan.NumPhrases}");
                Debug.WriteLine($" Leap Policy: {(_leapPolicy.StrictMode ? "Strict" : "Soft")}");
                Debug.WriteLine($" Seed: {_seed} (effective={effectiveSeed}, mode={mode}, nonce={nonce})");
                Debug.WriteLine($" Constraints: consecutiveLeapsAllowance={_consecutiveLeapsAllowance}, unhealedLeapsAllowance={_unhealedLeapsAllowance}, maxLeapSize={_leapPolicy.MaxAllowedLeapSize}");
                Debug.WriteLine($" LeapPolicy: ConsecutiveLeapAllowed={_leapPolicy.ConsecutiveLeapAllowed}, RequireImmediateHealing={_leapPolicy.RequireImmediateHealing}");
                Debug.WriteLine($" LeapPenalties: Small={_leapPolicy.SmallLeapPenalty}, Medium={_leapPolicy.MediumLeapPenalty}, Large={_leapPolicy.LargeLeapPenalty}");
                Debug.WriteLine($" UpperLimit: dominant={_mode.Dominant}, +{_degreesAboveDominantLimit}=ceiling {_mode.Dominant + _degreesAboveDominantLimit}, exceedProb={_exceedUpperLimitProbability:P0}");
                
                // Diagnostic: show PreferredDegrees
                Debug.WriteLine($" PreferredDegrees ({_mode.PreferredDegrees.Count} entries):");
                foreach (var kvp in _mode.PreferredDegrees.OrderByDescending(x => x.Value).Take(5))
                {
                    Debug.WriteLine($"   degree {kvp.Key}: {kvp.Value:F4}");
                }

                // Initialize pipeline components
                var proposer = new CandidateProposer(_mode, _leapPolicy);
                var filter = new ConstraintFilter(
                    _mode,
                    _leapPolicy,
                    maxRepeatRun: _maxRepeatRun,
                    hardRejectSiteOscillation: _hardRejectSiteOscillation,
                    hardRejectAmbitusViolation: _hardRejectAmbitusViolation,
                    hardRejectMaxRepeatRunExceeded: _hardRejectMaxRepeatRunExceeded,
                    hardRejectMaxLeapSizeExceeded: _hardRejectMaxLeapSizeExceeded,
                    hardRejectForbiddenDegrees: _hardRejectForbiddenDegrees,
                    hardRejectSmoothHillContours: _hardRejectSmoothHillContours,
                    hardRejectRepeatedPatterns3To5: _hardRejectRepeatedPatterns3To5,
                    hardRejectConsecutiveLeapsInStrictMode: _hardRejectConsecutiveLeapsInStrictMode,
                    hardRejectUnhealedLeapsInStrictMode: _hardRejectUnhealedLeapsInStrictMode,
                    hardRejectUnreachableCadence: _hardRejectUnreachableCadence,
                    oscillationAllowance: _oscillationAllowance,
                    smoothHillContourLimit: _smoothHillContourLimit,
                    repeatedPatternAllowance: _repeatedPatternAllowance,
                    consecutiveLeapsAllowance: _consecutiveLeapsAllowance,
                    unhealedLeapsAllowance: _unhealedLeapsAllowance,
                    maxDirectionalRun: _maxDirectionalRun,
                    seed: effectiveSeed);
                    var scorer = new ScoringModel(_mode, _leapPolicy, _weights, _incipitProfiles);
                    // Lower selectionSpread (0.3) makes selection more deterministic when scores differ.
                    // With high degree preference scores (~45 points), the preferred degree will win
                    // with near-certainty when it's a valid candidate.
                    var selector = new StochasticSelector(effectiveSeed, SelectionMode.Softmax, selectionSpread: 0.3f);
                var logger = new TraceLogger(_verboseLogging);

                // Generate melody
                var (melody, corpusAudit) = await GenerateMelodyAsync(
                    context,
                    proposer, filter, scorer, selector, logger,
                    effectiveSeed,
                    progress, cancellationToken);

                // Skip distance cadence override if there's a very high preference degree (> 0.5)
                // because the override would replace generated notes with corpus-sampled degrees
                // that ignore the user's histogram preferences
                bool hasVeryHighPreference = _mode.PreferredDegrees.Values.Any(v => v > 0.5f);
                if (_applyDistanceCadenceOverride && !hasVeryHighPreference)
                {
                    ApplyDistanceCadenceOverride(melody, effectiveSeed);
                }

                // Convert to composition events
                await Task.Run(() =>
                {
                    WriteToComposition(composition, context, melody);
                }, cancellationToken);

                // Export trace
                string trace = logger.ExportTrace(TraceFormat.HumanReadable);
                Debug.WriteLine("\n=== GENERATION TRACE ===");
                Debug.WriteLine(trace);

                var summary = logger.GetSummary();
                Debug.WriteLine($"\n=== SUMMARY ===");
                Debug.WriteLine($"Total notes: {summary.TotalSteps}");
                Debug.WriteLine($"Steps: {summary.StepCount}, Leaps: {summary.LeapCount}, Repeats: {summary.RepeatCount}");
                Debug.WriteLine($"Average score: {summary.AverageScore:F2}");

                result.Success = true;
                result.EventsGenerated = melody.Count;
                result.Duration = stopwatch.Elapsed;
                result.AdditionalData["Message"] = $"Generated {melody.Count} notes in {_phrasePlan.NumPhrases} phrases";
                result.AdditionalData["Trace"] = trace;
                result.AdditionalData["MelodyDegrees"] = melody;

                result.AdditionalData["CantusCorpusPath"] = corpusAudit.CorpusPath;
                result.AdditionalData["CantusCorpusLoaded"] = corpusAudit.CorpusLoaded;
                result.AdditionalData["CantusCorpusLoadError"] = corpusAudit.CorpusLoadError;
                result.AdditionalData["CantusCorpusMelodyCount"] = corpusAudit.MelodyCount;
                result.AdditionalData["CantusCorpusModeNumber"] = corpusAudit.CorpusModeNumber;
                result.AdditionalData["CantusCorpusSelectedMelodyIds"] = corpusAudit.SelectedMelodyIds;
                result.AdditionalData["CantusCorpusPhraseCount"] = corpusAudit.TotalPhrases;
                result.AdditionalData["CantusCorpusPhrasesUsingCorpus"] = corpusAudit.PhrasesUsingCorpus;

                Debug.WriteLine($"\nCompleted in {stopwatch.ElapsedMilliseconds}ms");
                Debug.WriteLine(new string('=', 80));
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.ErrorMessage = ex.Message;
                Debug.WriteLine($"ERROR: {ex.Message}");
                Debug.WriteLine(ex.StackTrace);
            }

            return result;
        }

        private void ApplyDistanceCadenceOverride(List<int> melody, int effectiveSeed)
        {
            if (melody == null || melody.Count < 4)
                return;

            var corpus = CantusGeneratedMelodyCorpusAccess.TryGetGeneratedMelodyCorpus();
            if (corpus == null || corpus.Melodies.IsDefaultOrEmpty)
                return;

            int mode = _mode.ModeNumber;
            var offsets = new[] { -6, -5, -4, -3, -2, -1, 0 };
            var table = BuildDistanceTable(corpus, mode, offsets);
            if (table == null || table.Count == 0)
                return;

            var rng = new Random(DeterministicHash.Combine(effectiveSeed, mode, melody.Count));

            int tailLength = Math.Min(offsets.Length, melody.Count);
            var sampled = SampleBackwardCadence(table, offsets[^tailLength..], rng);
            if (sampled == null || sampled.Count == 0)
                return;

            // Replace tail of melody with sampled tail (aligned to end)
            int start = melody.Count - sampled.Count;
            for (int i = 0; i < sampled.Count; i++)
            {
                melody[start + i] = sampled[i];
            }
        }

        private Dictionary<int, int> BuildDistanceTable(CantusMelodyCorpus corpus, int mode, int[] offsets)
        {
            var table = new Dictionary<int, int>(); // key: (offset<<16)|deg
            foreach (var m in corpus.Melodies)
            {
                if (m.Mode != mode || m.RelativeSteps.IsDefaultOrEmpty || m.RelativeSteps.Length < offsets.Length)
                    continue;

                var steps = m.RelativeSteps;
                foreach (var off in offsets)
                {
                    int idx = steps.Length + off;
                    int deg = off == 0 ? 0 : (idx >= 0 && idx < steps.Length ? steps[idx] : 0);
                    int key = (off << 16) ^ (deg & 0xFFFF);
                    table[key] = table.TryGetValue(key, out var c) ? c + 1 : 1;
                }
            }
            return table;
        }

        private int SampleFromTable(Dictionary<int, int> table, int offset, Random rng)
        {
            var filtered = table.Where(kvp => (kvp.Key >> 16) == offset).ToArray();
            if (filtered.Length == 0)
            {
                LogFallbackEvent("DistanceTable.EmptyOffset",
                    $"No distance-table entries for offset={offset}; returning fallback degree=0");
                return 0;
            }

            int total = filtered.Sum(kvp => kvp.Value);
            int ticket = rng.Next(1, total + 1);
            int acc = 0;
            foreach (var kvp in filtered.OrderByDescending(k => k.Value))
            {
                acc += kvp.Value;
                if (ticket <= acc)
                    return unchecked((short)(kvp.Key & 0xFFFF));
            }
            return unchecked((short)(filtered[0].Key & 0xFFFF));
        }

        private List<int> SampleBackwardCadence(Dictionary<int, int> table, int[] offsets, Random rng)
        {
            var seq = new List<int>(offsets.Length);
            int prev = 0; // final
            int prevIntervalAbs = 0;

            // offsets are negative increasing to 0; ensure we process from closest to final outward
            Array.Sort(offsets);

            for (int i = offsets.Length - 1; i >= 0; i--)
            {
                int off = offsets[i];
                if (off == 0)
                {
                    seq.Insert(0, 0);
                    continue;
                }

                int sampled = SampleFromTable(table, off, rng);
                int originalSampled = sampled;
                int interval = sampled - prev;
                if (Math.Abs(interval) > 2)
                {
                    sampled = prev + Math.Sign(interval) * 2;
                    LogFallbackEvent("DistanceCadence.IntervalClamp",
                        $"Offset={off}; sampled={originalSampled} clamped to {sampled} to enforce max step/leap size 2 relative to prev={prev}");
                    interval = sampled - prev;
                }
                if (prevIntervalAbs >= 2 && Math.Abs(interval) >= 2)
                {
                    sampled = prev; // avoid consecutive leaps
                    LogFallbackEvent("DistanceCadence.ConsecutiveLeapPrevented",
                        $"Offset={off}; sampled={originalSampled} adjusted to {sampled} to avoid consecutive leaps (prevIntervalAbs={prevIntervalAbs})");
                    interval = 0;
                }

                seq.Insert(0, sampled);
                prevIntervalAbs = Math.Abs(interval);
                prev = sampled;
            }

            // Trim to last 4 notes (closest to final)
            return seq.Count <= 4 ? seq : seq[^4..].ToList();
        }

        private sealed record CantusCorpusAudit(
            bool CorpusLoaded,
            string? CorpusPath,
            string? CorpusLoadError,
            int? MelodyCount,
            int? CorpusModeNumber,
            List<string> SelectedMelodyIds,
            int TotalPhrases,
            int PhrasesUsingCorpus);

        private static string? TryGetCantusCorpusPathOverride(GenerationContext context)
        {
            if (context?.Parameters == null)
                return null;

            if (!context.Parameters.TryGetValue(CantusCorpusPathParameterKey, out var v) || v is null)
                return null;

            var s = v as string;
            return string.IsNullOrWhiteSpace(s) ? null : s;
        }

        private static CantusMelodyCorpusIndex? TryLoadCantusIndex(
            out bool corpusLoaded,
            out string? corpusPath,
            out string? corpusLoadError,
            out int? melodyCount,
            out int? corpusModeNumber)
        {
            corpusLoaded = false;
            corpusPath = null;
            corpusLoadError = null;
            melodyCount = null;
            corpusModeNumber = null;

            try
            {
                // Prefer generated-code corpus. If it's not present, do not fall back to JSON.
                var corpus = CantusGeneratedMelodyCorpusAccess.TryGetGeneratedMelodyCorpus();
                if (corpus == null)
                {
                    corpusLoaded = false;
                    corpusPath = null;
                    corpusLoadError = "Generated Cantus melody corpus not available; JSON loading is disabled.";
                    Debug.WriteLine("Cantus corpus substitution disabled: no generated melody corpus.");
                    return null;
                }

                var idx = new CantusMelodyCorpusIndex(corpus);

                corpusLoaded = true;
                corpusPath = "generated";
                melodyCount = corpus.Melodies.Length;
                corpusModeNumber = corpus.Melodies.Length > 0 ? corpus.Melodies[0].Mode : null;

                Debug.WriteLine("Cantus corpus loaded (generated code).");
                return idx;
            }
            catch (Exception ex)
            {
                corpusLoadError = ex.Message;
                Debug.WriteLine($"Cantus corpus load failed: {ex.Message}");
                Debug.WriteLine(ex.StackTrace);
                return null;
            }
        }

        private async Task<(List<int> Melody, CantusCorpusAudit Audit)> GenerateMelodyAsync(
            GenerationContext context,
            CandidateProposer proposer,
            ConstraintFilter filter,
            ScoringModel scorer,
            StochasticSelector selector,
            TraceLogger logger,
            int effectiveSeed,
            IProgress<GenerationProgress>? progress,
            CancellationToken cancellationToken)
        {
            var melody = new List<int>();
            var genContext = new StochasticChantPitchContext
            {
                UseCantusAmbitusProfile = true,
                UseCantusAmbitusProfileForInternalPhrases = GetBoolParameter(context, UseCantusInternalPhraseAmbitusParameterKey, defaultValue: true),
                CantusInternalPhraseAmbitusMinOverride = GetIntParameter(context, CantusInternalPhraseAmbitusMinOverrideParameterKey),
                CantusInternalPhraseAmbitusMaxOverride = GetIntParameter(context, CantusInternalPhraseAmbitusMaxOverrideParameterKey),
                CantusInternalPhraseAmbitusMaxSpanOverride = GetIntParameter(context, CantusInternalPhraseAmbitusMaxSpanOverrideParameterKey),
                FinalPhraseEndingWindowMaxAllowedDegree = GetIntParameter(context, FinalPhraseEndingWindowMaxAllowedDegreeParameterKey) ?? 5,
                ModeDominant = _mode.Dominant,
                DegreesAboveDominantLimit = _degreesAboveDominantLimit,
                ExceedUpperLimitProbability = _exceedUpperLimitProbability,
                EnableReturnToDominantDecayBias = _enableReturnToDominantDecayBias,
                ReturnToDominantDecayBiasStrength = _returnToDominantDecayBiasStrength,
                ReturnToDominantDecayRate = _returnToDominantDecayRate,
                ReturnToDominantDecayCurrent = 0.0f,
                PhraseStyle = _phraseStyle,
                AvoidSubtonicInIncipit = _avoidSubtonicInIncipit,
                IncipitWindowSize = _incipitWindowSize,
                IncipitLockedIn = false
            };
            int stepIndex = 0;

            var selectedMelodyIds = new List<string>();
            var usedCorpusMelodyIds = new HashSet<string>(StringComparer.Ordinal);
            int phrasesUsingCorpus = 0;

            // Corpus usage is disabled for stochastic generation; always operate stochastically.
            bool corpusLoaded = false;
            string? corpusPath = "disabled";
            string? corpusLoadError = "Corpus usage disabled for stochastic generator";
            int? melodyCount = null;
            int? corpusModeNumber = null;
            CantusCorpusCandidateProposer? cantusProposer = null;

            // Calculate total melody length upfront for melody-wide ending constraint.
            int totalMelodyLength = 0;
            for (int pi = 0; pi < _phrasePlan.NumPhrases; pi++)
            {
                totalMelodyLength += _phrasePlan.Phrases[pi].TargetNoteCount;
            }

            for (int phraseIndex = 0; phraseIndex < _phrasePlan.NumPhrases; phraseIndex++)
            {
                if (cancellationToken.IsCancellationRequested)
                    break;

                var phraseDef = _phrasePlan.Phrases[phraseIndex];

                // Determine if this is the final phrase
                bool isFinalPhrase = (phraseIndex == _phrasePlan.NumPhrases - 1);

                // Mark the phrase boundary in history so phrase-local constraints can operate on this segment.
                genContext.PhraseStartIndex = genContext.History.Count;
                genContext.IncipitLockedIn = false;
                genContext.IncipitWindowSize = _incipitWindowSize;

                // Search in appropriate cadence set (pattern-based)
                var cadencePattern = ResolveOrSynthesizeCadencePattern(
                    proposer,
                    filter,
                    scorer,
                    effectiveSeed,
                    phraseIndex,
                    isFinalPhrase,
                    phraseDef.EndingCadenceId);

                genContext.CurrentPhraseIndex = phraseIndex;
                genContext.IsFinalPhrase = isFinalPhrase;
                genContext.TargetCadencePattern = cadencePattern;

                // Generate phrase notes (excluding cadence)
                int notesToGenerate = phraseDef.TargetNoteCount - cadencePattern.DegreeSequence.Count;
                int cadenceDegreeCount = cadencePattern.DegreeSequence.Count;

                for (int noteIndex = 0; noteIndex < notesToGenerate; noteIndex++)
                {
                    if (cancellationToken.IsCancellationRequested)
                        break;

                    // Update context
                    genContext.PhrasePosition = (float)noteIndex / notesToGenerate;
                    genContext.CurrentZone = phraseDef.GetZoneForNoteIndex(noteIndex);
                    genContext.RemainingNotesBeforeCadence = notesToGenerate - noteIndex;
                    genContext.RemainingNotesInPhrase = (notesToGenerate - noteIndex) + cadenceDegreeCount;

                    // Track melody-wide remaining notes for cross-phrase ending constraint.
                    genContext.RemainingNotesInMelody = totalMelodyLength - genContext.History.Count;

                    genContext.MetricalProxyPosition = noteIndex;
                    genContext.MetricalProxyPeriod = Math.Max(1, notesToGenerate);

                    // Generate next note
                    int nextDegree = GenerateNextNote(
                        proposer, filter, scorer, selector, logger,
                        genContext, stepIndex);

                    melody.Add(nextDegree);
                    genContext.History.Add(nextDegree);

                    UpdatePhraseIncipitLockInState(genContext);
                    UpdateReturnToDominantDecayState(nextDegree, genContext);

                    // Update leap tracking
                    if (genContext.History.Count >= 2)
                    {
                        int prevDegree = genContext.History[^2];
                        if (CandidateProposer.IsLeap(prevDegree, nextDegree))
                        {
                            genContext.StepsSinceLastLeap = 0;
                            genContext.RequiredStepwiseWindow = SelectStepwiseWindow(selector);
                        }
                        else
                        {
                            genContext.StepsSinceLastLeap++;
                        }
                    }

                    stepIndex++;

                    // Report progress
                    progress?.Report(new GenerationProgress
                    {
                        CurrentMeasure = phraseIndex + 1,
                        TotalMeasures = _phrasePlan.NumPhrases,
                        EventsGenerated = stepIndex,
                        StatusMessage = $"Phrase {phraseIndex + 1}/{_phrasePlan.NumPhrases}, Note {noteIndex + 1}/{notesToGenerate}"
                    });
                }

                // Append cadence
                int degreeIndex = 0;
                foreach (var degree in cadencePattern.DegreeSequence)
                {
                    genContext.RemainingNotesInPhrase = cadencePattern.DegreeSequence.Count - degreeIndex;
                    genContext.RemainingNotesInMelody = totalMelodyLength - genContext.History.Count;

                    bool isLastCadenceDegree = degreeIndex == cadencePattern.DegreeSequence.Count - 1;
                    var toAppend = degree;

                    // Apply melody-wide ending constraint during cadence append too.
                    if (!filter.IsValidCandidate(toAppend, genContext, out var rejectionReason))
                    {
                        toAppend = ReselectCadenceDegree(
                            proposer,
                            filter,
                            scorer,
                            selector,
                            logger,
                            genContext,
                            requestedDegree: degree,
                            rejectionReason);
                    }

                    // Apply upper-limit gating (probabilistic) to cadence degrees as well.
                    // If gating rejects, reselect using the same cadence-aware fallback path.
                    if (!ShouldAllowAtOrAboveUpperLimit(toAppend, genContext, selector))
                    {
                        toAppend = ReselectCadenceDegree(
                            proposer,
                            filter,
                            scorer,
                            selector,
                            logger,
                            genContext,
                            requestedDegree: degree,
                            rejectionReason: "Upper-limit gating");
                    }

                    // Always resolve the final phrase to the final degree.
                    if (genContext.IsFinalPhrase && isLastCadenceDegree)
                        toAppend = _mode.Final;

                    // If strict upper limit (exceed probability is zero), clamp BEFORE committing to output.
                    // IMPORTANT: clamp both the melody output and the history-driving context, otherwise
                    // `MelodyDegrees` can contain values that `History` never actually used.
                    toAppend = ClampToUpperLimitIfStrict(toAppend, genContext);

                    melody.Add(toAppend);
                    genContext.History.Add(toAppend);
                    UpdatePhraseIncipitLockInState(genContext);
                    UpdateReturnToDominantDecayState(toAppend, genContext);
                    stepIndex++;

                    degreeIndex++;
                }

                // Capture phrase ending context for inter-phrase transition scoring.
                // The next phrase's incipit will use this to evaluate melodic continuity.
                if (genContext.History.Count >= 1)
                {
                    genContext.PreviousPhraseEndingDegree = genContext.History[^1];

                    if (genContext.History.Count >= 2)
                    {
                        int lastDegree = genContext.History[^1];
                        int secondLastDegree = genContext.History[^2];
                        genContext.PreviousPhraseEndingDirection = CandidateProposer.GetMotionDirection(secondLastDegree, lastDegree);
                    }
                    else
                    {
                        genContext.PreviousPhraseEndingDirection = 0;
                    }
                }
            }

            var audit = new CantusCorpusAudit(
                CorpusLoaded: corpusLoaded,
                CorpusPath: corpusPath,
                CorpusLoadError: corpusLoadError,
                MelodyCount: melodyCount,
                CorpusModeNumber: corpusModeNumber,
                SelectedMelodyIds: selectedMelodyIds,
                TotalPhrases: _phrasePlan.NumPhrases,
                PhrasesUsingCorpus: phrasesUsingCorpus);

            return await Task.FromResult((melody, audit));
        }

        private int ReselectCadenceDegree(
            CandidateProposer proposer,
            ConstraintFilter filter,
            ScoringModel scorer,
            StochasticSelector selector,
            TraceLogger logger,
            StochasticChantPitchContext genContext,
            int requestedDegree,
            string rejectionReason)
        {
            int currentDegree = genContext.History.Count > 0 ? genContext.History[^1] : _mode.Final;

            // This reselection is for a cadence degree at phrase end; ensure terminal-window constraints apply.
            genContext.RemainingNotesInPhrase = 1;

            // If the requested degree is the final, prefer preserving it if it is valid.
            if (requestedDegree == _mode.Final && filter.IsValidCandidate(requestedDegree, genContext, out _))
                return requestedDegree;

            var candidates = genContext.TargetCadencePattern is CadencePattern cadence
                ? proposer.ProposeCandidatesForCadence(currentDegree, cadence, remainingNotes: 1)
                : proposer.ProposeCandidates(currentDegree);

            var valid = filter.FilterCandidates(candidates, genContext);

            // Apply the same curve-based gating to cadence reselection candidates.
            valid = valid
                .Where(c => ShouldAllowAtOrAboveUpperLimit(c, genContext, selector))
                .ToList();
            if (valid.Count == 0)
            {
                // In any ending window (phrase or melody-wide), enforce max even in fallback.
                bool inMelodyEndingWindow = genContext.RemainingNotesInMelody.HasValue &&
                    genContext.RemainingNotesInMelody.Value <= genContext.EndingWindowSize;
                bool inAnyEndingWindow = genContext.IsFinalPhrase || inMelodyEndingWindow;

                int maxAllowed = inAnyEndingWindow
                    ? genContext.FinalPhraseEndingWindowMaxAllowedDegree
                    : int.MaxValue;

                valid = candidates
                    .Where(c => CandidateProposer.IsStep(currentDegree, c) && c <= maxAllowed)
                    .ToList();

                if (valid.Count == 0)
                {
                    valid = candidates.Where(c => c <= maxAllowed).ToList();
                }
            }

            // Prefer the requested cadence degree if it is among the valid options.
            if (valid.Contains(requestedDegree))
                return requestedDegree;

            if (valid.Count == 0)
            {
                // Clamp to max allowed if in any ending window.
                bool inMelodyEndingWindow = genContext.RemainingNotesInMelody.HasValue &&
                    genContext.RemainingNotesInMelody.Value <= genContext.EndingWindowSize;
                bool inAnyEndingWindow = genContext.IsFinalPhrase || inMelodyEndingWindow;

                int maxAllowed = inAnyEndingWindow
                    ? genContext.FinalPhraseEndingWindowMaxAllowedDegree
                    : int.MaxValue;
                int safeDegree = Math.Min(currentDegree, maxAllowed);
                // Also respect strict upper ceiling if exceed is not allowed.
                safeDegree = ClampToUpperLimitIfStrict(safeDegree, genContext);
                Debug.WriteLine($"[StochasticChant] Cadence degree rejected ({rejectionReason}); no valid alternatives; returning clamped degree {safeDegree}");
                return safeDegree;
            }

            var scored = valid.Select(c => scorer.ScoreCandidate(c, genContext)).ToList();
            var selection = selector.Select(scored);

            Debug.WriteLine($"[StochasticChant] Cadence degree rejected ({rejectionReason}); reselected {selection.Selected.Degree} (requested {requestedDegree})");
            return selection.Selected.Degree;
        }

        private int GenerateNextNote(
            CandidateProposer proposer,
            ConstraintFilter filter,
            ScoringModel scorer,
            StochasticSelector selector,
            TraceLogger logger,
            StochasticChantPitchContext genContext,
            int stepIndex)
        {
            // Propose candidates
            int currentDegree = genContext.History.Count > 0 ? genContext.History[^1] : _mode.Final;

            List<int> candidates;
            int cadenceAwareWindow = genContext.IsFinalPhrase ? Math.Max(3, genContext.EndingWindowSize) : 3;

            if (genContext.RemainingNotesBeforeCadence.HasValue &&
                genContext.RemainingNotesBeforeCadence.Value <= cadenceAwareWindow &&
                genContext.TargetCadencePattern != null)
            {
                candidates = proposer.ProposeCandidatesForCadence(
                    currentDegree,
                    genContext.TargetCadencePattern,
                    genContext.RemainingNotesBeforeCadence.Value);
            }
            else
            {
                candidates = proposer.ProposeCandidates(currentDegree);
            }

            // Filter by hard constraints
            var validCandidates = filter.FilterCandidates(candidates, genContext);

            // Upper-limit gating uses a graded curve per-candidate:
            // == ceiling uses p; > ceiling uses p/2, p/4, ... by distance.
            // When p=0, this rejects ceiling and above.
            validCandidates = validCandidates
                .Where(c => ShouldAllowAtOrAboveUpperLimit(c, genContext, selector))
                .ToList();

            if (validCandidates.Count == 0)
            {
                Debug.WriteLine($"WARNING: No valid candidates at step {stepIndex}, attempting safe fallback");

                // Determine if we're in any ending window (phrase or melody-wide) - this constraint is non-negotiable.
                bool inFinalPhraseEndingWindow = genContext.IsFinalPhrase &&
                    genContext.RemainingNotesInPhrase.HasValue &&
                    genContext.RemainingNotesInPhrase.Value <= genContext.EndingWindowSize;

                bool inMelodyEndingWindow = genContext.RemainingNotesInMelody.HasValue &&
                    genContext.RemainingNotesInMelody.Value <= genContext.EndingWindowSize;

                bool inAnyEndingWindow = inFinalPhraseEndingWindow || inMelodyEndingWindow;

                int maxAllowedInFallback = inAnyEndingWindow
                    ? genContext.FinalPhraseEndingWindowMaxAllowedDegree
                    : int.MaxValue;

                // Prefer stepwise motion as a fallback, because repeating can keep us in a state where
                // the next generated note becomes a consecutive leap.
                // CRITICAL: In any ending window, enforce max degree even in fallback.
                var stepwise = candidates
                    .Where(c => CandidateProposer.IsStep(currentDegree, c) && c <= maxAllowedInFallback)
                    .ToList();

                if (stepwise.Count > 0)
                {
                    validCandidates = stepwise;
                }
                else if (inAnyEndingWindow)
                {
                    // In ending window with no valid stepwise: pick any candidate within max, or repeat.
                    var anyWithinMax = candidates.Where(c => c <= maxAllowedInFallback).ToList();
                    if (anyWithinMax.Count > 0)
                    {
                        validCandidates = anyWithinMax;
                    }
                    else
                    {
                        // Absolute last resort: clamp to max allowed degree if current is too high.
                        int safeDegree = Math.Min(currentDegree, maxAllowedInFallback);
                        validCandidates = new List<int> { safeDegree };
                        Debug.WriteLine($"[StochasticChant] Ending window fallback clamped to {safeDegree} (max={maxAllowedInFallback})");
                    }
                }
                else
                {
                    // As a last resort, allow repeating the current degree.
                    validCandidates = new List<int> { currentDegree };
                }
            }

            // Score candidates
            var scored = validCandidates.Select(c => scorer.ScoreCandidate(c, genContext)).ToList();

            // Select stochastically
            var selection = selector.Select(scored);

            // Log trace
            var traceEntry = new GenerationTraceEntry
            {
                StepIndex = stepIndex,
                PhraseIndex = genContext.CurrentPhraseIndex,
                Zone = genContext.CurrentZone,
                CurrentDegree = currentDegree,
                CandidateDegrees = validCandidates,
                SelectedDegree = selection.Selected.Degree,
                FinalScore = selection.Selected.TotalScore,
                SelectionProbability = selection.Probabilities.GetValueOrDefault(selection.Selected.Degree, 0),
                RngValue = selection.RngValue,
                LeapConstraintMode = _leapPolicy.StrictMode ? "strict" : "soft",
                FeatureContributions = scored.ToDictionary(s => s.Degree, s => s.Features),
                FinalScores = scored.ToDictionary(s => s.Degree, s => s.TotalScore),
                NormalizedProbabilities = selection.Probabilities
            };

            logger.LogStep(traceEntry);

            return ClampToUpperLimitIfStrict(selection.Selected.Degree, genContext);
        }

        private int SelectStepwiseWindow(StochasticSelector selector)
        {
            // Use leap policy probability distribution to select required stepwise window
            var distribution = _leapPolicy.PostLeapStepwiseWindowProbabilityDistribution;

            if (distribution.Count == 0)
                return _leapPolicy.PostLeapStepwiseWindowMin;

            float totalWeight = distribution.Values.Sum();
            double rng = selector.GetNextRandom();
            double cumulative = 0;

            foreach (var kvp in distribution.OrderBy(x => x.Key))
            {
                cumulative += kvp.Value / totalWeight;
                if (rng <= cumulative)
                    return kvp.Key;
            }

            return _leapPolicy.PostLeapStepwiseWindowMax;
        }

        private void WriteToComposition(
            Composition composition,
            GenerationContext context,
            List<int> melody)
        {
            if (composition == null) throw new ArgumentNullException(nameof(composition));
            if (context == null) throw new ArgumentNullException(nameof(context));
            if (melody == null) throw new ArgumentNullException(nameof(melody));

            // Map degrees to MIDI pitches using a fixed reference final.
            // (Downstream: make final pitch configurable via GenerationContext.Parameters.)
            const int finalMidiPitch = 62; // D4

            var midi = Zylafaun.Services.Generators.GregorianChant.ModalPitchMapper.DegreesToMidiPitches(_mode.ModeNumber, melody, finalMidiPitch);

            Debug.WriteLine($"\n=== MELODY OUTPUT ===");
            Debug.WriteLine($"Degrees (relative to final): {string.Join(", ", melody)}");
            Debug.WriteLine($"MIDI: {string.Join(", ", midi)}");

            // Note event writing is still pending; keep mapping available for the playback/export layer.
        }

        private CadencePattern ResolveOrSynthesizeCadencePattern(
            CandidateProposer proposer,
            ConstraintFilter filter,
            ScoringModel scorer,
            int effectiveSeed,
            int phraseIndex,
            bool isFinalPhrase,
            string requestedCadenceId)
        {
            // Check for very high preference degree (> 0.5) - if present, skip preset patterns
            // because they likely contain degrees that don't match the user's preference
            var veryHighPrefDegree = _mode.PreferredDegrees
                .Where(kvp => kvp.Value > 0.5f)
                .OrderByDescending(kvp => kvp.Value)
                .Select(kvp => (int?)kvp.Key)
                .FirstOrDefault();

            // Only use preset patterns if no very high preference degree
            if (!veryHighPrefDegree.HasValue)
            {
                var fromMode = isFinalPhrase
                    ? _mode.FinalApproachPatterns.FirstOrDefault(c => c.Id == requestedCadenceId)
                    : _mode.MediationCadencePatterns.FirstOrDefault(c => c.Id == requestedCadenceId);

                if (fromMode != null)
                    return fromMode;
            }

            int cadenceSeed = DeterministicHash.Combine(
                effectiveSeed,
                phraseIndex,
                DeterministicHash.Fnv1a32(requestedCadenceId ?? string.Empty));

            // Determine cadence target:
            // - If there's a very high preference degree (> 0.5), use that as the target
            // - Otherwise use dominant (for mediation) or final (for final phrase)
            int target;
            if (veryHighPrefDegree.HasValue)
            {
                // High preference overrides normal cadence target
                target = isFinalPhrase ? _mode.Final : veryHighPrefDegree.Value;
            }
            else
            {
                target = isFinalPhrase ? _mode.Final : _mode.Dominant;
            }

            // Generate a short deterministic cadence using the same proposer/filter/scorer logic.
            // Keep it small to avoid over-constraining phrase lengths.
            int cadenceLength = Math.Clamp(3, 2, 4);
            var cadenceSelector = new StochasticSelector(cadenceSeed);

            var localContext = new StochasticChantPitchContext
            {
                CurrentPhraseIndex = phraseIndex,
                IsFinalPhrase = isFinalPhrase,
                TargetCadencePattern = null,
                RemainingNotesBeforeCadence = null,
                PhrasePosition = 1.0f,
                CurrentZone = PhraseZone.Termination,
                History = new List<int>()
            };

            int currentDegree = target;
            var seq = new List<int>(cadenceLength);

            for (int i = 0; i < cadenceLength - 1; i++)
            {
                // Build a minimal history tail to allow scorer/constraints to behave.
                if (localContext.History.Count == 0)
                    localContext.History.Add(currentDegree);

                var candidates = proposer.ProposeCandidates(currentDegree);
                var valid = filter.FilterCandidates(candidates, localContext);
                if (valid.Count == 0)
                {
                    LogFallbackEvent("SynthCadence.ValidCandidatesEmpty",
                        $"Synth cadence phrase={phraseIndex} step={i}; using unfiltered candidates from degree={currentDegree}");
                    valid = candidates;
                }
                if (valid.Count == 0)
                {
                    LogFallbackEvent("SynthCadence.NoCandidatesBreak",
                        $"Synth cadence phrase={phraseIndex} step={i}; no candidates available, ending synthesis early");
                    break;
                }

                var scored = new List<ScoredCandidate>(valid.Count);
                foreach (var c in valid)
                {
                    var sc = scorer.ScoreCandidate(c, localContext);

                    // Add deterministic convergence pressure toward the target.
                    int distNow = Math.Abs(currentDegree - target);
                    int distNext = Math.Abs(c - target);

                    // Reward getting closer; penalize going away.
                    float delta = distNow - distNext;
                    sc.AddFeature("SynthCadenceConverge", delta * 2.0f);

                    scored.Add(sc);
                }

                var selection = cadenceSelector.Select(scored);
                int next = selection.Selected.Degree;

                seq.Add(next);
                localContext.History.Add(next);
                currentDegree = next;
            }

            // Force final landing on target.
            if (seq.Count == 0 || seq[^1] != target)
                seq.Add(target);

            return new CadencePattern
            {
                Id = $"synth:{requestedCadenceId}",
                Name = $"Synthesized ({requestedCadenceId})",
                DegreeSequence = seq,
                PreferredApproachDirection = 0,
                Weight = 1.0f
            };
        }
    }
}
