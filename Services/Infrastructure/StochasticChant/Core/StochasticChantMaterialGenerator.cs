using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Zylafaun.Models;
using Zylafaun.Services.Generators;

namespace Zylafaun.Services.Infrastructure.StochasticChant.Core
{
    /// <summary>
    /// Generates detached chant material (not a Composition).
    /// Pitch is generated first (degree-space). Rhythm/meter interpretation can be applied later when importing.
    /// </summary>
    public sealed class StochasticChantMaterialGenerator : IChantMaterialGenerator
    {
        public string GeneratorName => "Stochastic Chant Material Generator";

        private readonly StochasticChantConfig _config;

        public StochasticChantMaterialGenerator(StochasticChantConfig config)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
        }

        public async Task<ChantMaterialResult> GenerateMaterialAsync(
            GenerationContext context,
            CancellationToken cancellationToken = default)
        {
            try
            {
                if (context == null) throw new ArgumentNullException(nameof(context));


                // This is still degree-based pitch generation; rhythm import happens later.
                var generator = new StochasticChantCompositionGenerator(
                    _config.Mode,
                    _config.PhrasePlan,
                    _config.LeapPolicy,
                    _config.Weights,
                    _config.Seed,
                    _config.VerboseLogging,
                    hardRejectSiteOscillation: _config.OscillationAllowance <= 0.0f,
                    maxRepeatRun: _config.MaxRepeatRun,
                    hardRejectAmbitusViolation: _config.HardRejectAmbitusViolation,
                    hardRejectMaxRepeatRunExceeded: _config.HardRejectMaxRepeatRunExceeded,
                    hardRejectMaxLeapSizeExceeded: _config.HardRejectMaxLeapSizeExceeded,
                    hardRejectForbiddenDegrees: _config.HardRejectForbiddenDegrees,
                    hardRejectSmoothHillContours: _config.SmoothHillContourLimit >= 2,
                    hardRejectRepeatedPatterns3To5: _config.RepeatedPatternAllowance <= 0.0f,
                    hardRejectConsecutiveLeapsInStrictMode: _config.ConsecutiveLeapsAllowance <= 0.0f,
                    hardRejectUnhealedLeapsInStrictMode: _config.UnhealedLeapsAllowance <= 0.0f,
                    hardRejectUnreachableCadence: _config.HardRejectUnreachableCadence,
                    oscillationAllowance: _config.OscillationAllowance,
                    smoothHillContourLimit: _config.SmoothHillContourLimit,
                    repeatedPatternAllowance: _config.RepeatedPatternAllowance,
                    consecutiveLeapsAllowance: _config.ConsecutiveLeapsAllowance,
                    unhealedLeapsAllowance: _config.UnhealedLeapsAllowance,
                    maxDirectionalRun: _config.MaxDirectionalRun,
                    degreesAboveDominantLimit: _config.DegreesAboveDominantLimit,
                    exceedUpperLimitProbability: _config.ExceedUpperLimitProbability,
                    enableReturnToDominantDecayBias: _config.EnableReturnToDominantDecayBias,
                    returnToDominantDecayBiasStrength: _config.ReturnToDominantDecayBiasStrength,
                    returnToDominantDecayRate: _config.ReturnToDominantDecayRate,
                    phraseStyle: _config.PhraseStyle,
                    avoidSubtonicInIncipit: _config.AvoidSubtonicInIncipit,
                    incipitWindowSize: _config.IncipitWindowSize);

                var tempComposition = new Composition { Title = "DetachedMaterial" };
                var result = await generator.GenerateAsync(tempComposition, context, progress: null, cancellationToken);

                if (!result.Success)
                    return ChantMaterialResult.Fail(result.ErrorMessage ?? "Unknown generation error");

                if (!result.AdditionalData.TryGetValue("MelodyDegrees", out var melodyObj) || melodyObj is not List<int> melody)
                    return ChantMaterialResult.Fail("Generator did not return MelodyDegrees.");

                // Map phrase plan to measures. One measure per phrase, monophonic, single channel bar.
                var meter = new ZyMeter(new TimeSignature(4, 4), label: "Chant (detached)");

                var channel = new ChannelMetadata(channelIndex: 0, name: "Chant", scoreOrder: 0, maxHierarchyLevel: 0)
                {
                    ChannelKind = ChannelKind.AmetricPitchSurface
                };

                var measures = BuildDetachedMeasures(meter, channel, melody, _config.PhrasePlan);

                var material = new ChantMaterial(
                    meter: meter,
                    channels: new[] { channel },
                    measures: measures)
                {
                    Label = "Stochastic Chant"
                };

                var materialResult = ChantMaterialResult.Ok(material);
                foreach (var kvp in result.AdditionalData)
                    materialResult.AdditionalData[kvp.Key] = kvp.Value;

                return materialResult;
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
                return ChantMaterialResult.Fail(ex.Message);
            }
        }

        private static List<Measure> BuildDetachedMeasures(
            ZyMeter meter,
            ChannelMetadata channel,
            List<int> melodyDegrees,
            PhrasePlan phrasePlan)
        {
            if (meter == null) throw new ArgumentNullException(nameof(meter));
            if (channel == null) throw new ArgumentNullException(nameof(channel));
            if (melodyDegrees == null) throw new ArgumentNullException(nameof(melodyDegrees));
            if (phrasePlan == null) throw new ArgumentNullException(nameof(phrasePlan));

            // NOTE: This is placeholder material packing. We intentionally avoid creating ChannelEvents here,
            // because chant generators currently operate in degree-space and rhythm is applied later.
            // For now, we store degrees in Measure-level metadata via AdditionalData in result (caller keeps it).

            var measures = new List<Measure>(Math.Max(1, phrasePlan.NumPhrases));
            for (int i = 0; i < Math.Max(1, phrasePlan.NumPhrases); i++)
            {
                var m = new Measure(measureNumber: i + 1, channelCount: 1, meter: meter, composition: null)
                {
                    StartTime = 0,
                    Duration = 1
                };

                // Initialize the single surface channel bar (empty for now).
                m.InitializeChannelBar(0, channel);
                measures.Add(m);
            }

            return measures;
        }
    }
}
