using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Services.Composing
{
    /// <summary>One piece of early organum, or of a chant over a drone, asked for (ruling C218).</summary>
    /// <param name="Style"><see cref="StyleSettingsPresets.EarlyOrganum"/> or <see cref="StyleSettingsPresets.Drone"/>.</param>
    /// <param name="Seed">The same request with the same seed is the same piece.</param>
    /// <param name="Settings">Where the added voices, or the drone, are heard, and how.</param>
    /// <param name="Chant">The chant; null = one is generated.</param>
    /// <param name="ModeNumber">The church mode of the generated chant, 1 to 8. A chant given has its own.</param>
    /// <param name="Audax">Whether features outside the style may be used (ruling D605).</param>
    public sealed record DroneAndOrganumRequest(
        string Style, long Seed, DroneAndOrganumSettings Settings,
        MelodyAsset? Chant = null, int ModeNumber = 1, bool Audax = false);

    /// <summary>
    /// Composes a chant with its drone or its organum (ruling C218): the request is made into an
    /// agent in its style, and the agent is deployed as every counterpoint agent is.
    /// </summary>
    public static class DroneAndOrganumComposer
    {
        /// <summary>The intervals the added voices begin with, one after the other: the interval of the
        /// style, then the order of Musica enchiriadis at chapter 15, the chant doubled an octave below
        /// and the added voice an octave above.</summary>
        public static IReadOnlyList<ParallelInterval> StartingIntervals =>
            StyleSettingsPresets.For(StyleSettingsPresets.EarlyOrganum)?.OrganumProfile?.Interval == OrganumInterval.Fourth
                ? new[] { ParallelInterval.FourthBelow, ParallelInterval.OctaveBelow, ParallelInterval.OctaveAbove }
                : new[] { ParallelInterval.FifthBelow, ParallelInterval.OctaveBelow, ParallelInterval.FourthAbove };

        /// <summary>Why the request cannot be composed as it stands, or null.</summary>
        public static string? Refusal(DroneAndOrganumRequest request)
        {
            if (request is null) throw new ArgumentNullException(nameof(request));
            if (request.Style == StyleSettingsPresets.Drone) return null;
            if (request.Style != StyleSettingsPresets.EarlyOrganum) return $"The style '{request.Style}' has neither a drone nor early organum.";
            return ParallelIntervals.Refusal(request.Settings.Intervals ?? Array.Empty<ParallelInterval>(), request.Audax);
        }

        /// <summary>What the piece asks of its singers that few can do, or null (ruling C219): a voice below
        /// the lowest note most basses sing. The piece is composed all the same.</summary>
        public static string? Warning(CounterpointAgentDeployment.DeploymentResult result)
        {
            if (result?.Piece is not { } piece) return null;
            int lowest = piece.Voices.SelectMany(v => v.Events).Concat(piece.CantusFirmus).Select(n => n.Pitch).DefaultIfEmpty(127).Min();
            return lowest >= ChantRegister.LowestOfMostBasses ? null
                : $"The lowest voice of this piece goes down to {HotSpotAccount.PitchName(lowest)}. "
                    + $"Most basses sing no lower than {HotSpotAccount.PitchName(ChantRegister.LowestOfMostBasses)}.";
        }

        /// <summary>The agent that composes the request. The piece holds it.</summary>
        public static CounterpointStyleAgentDefinition AgentFor(DroneAndOrganumRequest request)
        {
            if (Refusal(request) is { } refusal) throw new ArgumentException(refusal, nameof(request));
            var preset = StyleSettingsPresets.For(request.Style)!;
            bool drone = request.Style == StyleSettingsPresets.Drone;
            return CounterpointStyleAgentDefinition.CreateNew(request.Style,
                new List<TextureUnitEntry>
                {
                    // The drone stands on the chant's own final (ruling C219).
                    drone ? new("cf-drone", 1.0) { DroneOctave = 0 } : new("cf-free-above-below", 1.0),
                }) with
            {
                StyleLabel = request.Style,
                UsesStylePresets = true,
                RealizationManner = nameof(RealizationManner.StyleApproximation),
                DissonanceMethodId = preset.DissonanceMethodId,
                IntervalTableId = preset.IntervalTableId,
                PlanSettings = CounterpointPlanSettings.Values.NewAgentStart,
                Seed = request.Seed,
                DroneAndOrganum = drone ? request.Settings with { Intervals = null } : request.Settings,
                Audax = !drone && request.Audax,
            };
        }

        /// <summary>Composes the request. The plan settings in force are the same afterwards as before.</summary>
        /// <param name="board">The blackboard the agent is deployed on; null = one of its own.</param>
        public static CounterpointAgentDeployment.DeploymentResult Compose(DroneAndOrganumRequest request, InMemoryBlackboard? board = null)
        {
            if (Refusal(request) is { } refusal) return new CounterpointAgentDeployment.DeploymentResult(false, refusal);
            var mode = PolyphonyModeSignature.OfNumber(request.ModeNumber)
                ?? throw new ArgumentOutOfRangeException(nameof(request), request.ModeNumber, "No such mode.");
            var signature = new PolyphonyModeSignature((int)mode.Mode + 1, 0, mode.Mode, mode.Ambitus);
            var plan = CounterpointPlanSettings.Current;
            try
            {
                var result = CounterpointAgentDeployment.Deploy(board ?? new InMemoryBlackboard(), new CounterpointRequest(
                    AgentFor(request), request.Seed,
                    Mode: request.Chant is null ? signature : null,
                    GivenMelody: request.Chant,
                    Commissioner: new GregorianCantusFirmusCommissioner()));
                if (result.Assembled?.Composition is { } piece)
                    piece.Title = $"{request.Style}, {request.Chant?.ResourceNameId ?? signature.Name}, {request.Seed}";
                return result;
            }
            finally { CounterpointPlanSettings.Current = plan; }
        }
    }
}