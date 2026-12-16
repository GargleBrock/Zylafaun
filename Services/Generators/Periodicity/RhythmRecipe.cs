using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Zylafaun.Services.Generators.Periodicity
{
    /// <summary>
    /// One periodic source in a recipe, as the specification's §3 describes it: a
    /// period and phase in lattice positions, an accent weight for coincidences
    /// (D198: weight sums are an accent source beside coincidence depth; weight never
    /// affects timing), and an enabled flag. A disabled source keeps its place in the
    /// list but strikes nothing — exactly the engine's silent clock.
    /// </summary>
    public sealed record PeriodicSourceSpec(int Period, int Phase = 0, int Weight = 1, bool Enabled = true)
    {
        public int Period { get; init; } = Period >= 0
            ? Period
            : throw new ArgumentOutOfRangeException(nameof(Period), "Period must be ≥ 0 (0 = silent).");

        public int Phase { get; init; } = Phase >= 0
            ? Phase
            : throw new ArgumentOutOfRangeException(nameof(Phase), "Phase must be ≥ 0.");

        public int Weight { get; init; } = Weight >= 0
            ? Weight
            : throw new ArgumentOutOfRangeException(nameof(Weight), "Weight must be ≥ 0.");
    }

    /// <summary>Where a seed resultant's accents come from.</summary>
    public enum RhythmAccentSource
    {
        /// <summary>Every seed event unaccented; accents come later from accent steps, or not at all.</summary>
        None,
        /// <summary>Each onset's accent = how many clocks struck it (the 2026-07-10 coincidence language).</summary>
        CoincidenceDepth,
        /// <summary>Each onset's accent = the sum of the striking clocks' weights (D198 point 3).</summary>
        WeightSum
    }

    /// <summary>
    /// One clock set of a recipe: the sources that interfere, the span they cover,
    /// and the accent source for the seed resultant they produce. Span null means the
    /// natural cycle — the least common multiple of the enabled periods (specification
    /// §4.3) — capped at <see cref="RhythmRecipeRunner.MaxNaturalSpanPositions"/>;
    /// give an explicit span to truncate or extend past one cycle.
    /// </summary>
    public sealed record RhythmSourceSet
    {
        public required IReadOnlyList<PeriodicSourceSpec> Clocks { get; init; }

        public int? SpanPositions { get; init; }

        public RhythmAccentSource AccentSource { get; init; } = RhythmAccentSource.CoincidenceDepth;
    }

    /// <summary>
    /// The final constraints a generated rhythm must satisfy (specification §8/§15) —
    /// a FILTER, checked after the pipeline runs: a rhythm that misses a constraint
    /// FAILS generation; nothing is silently adjusted to fit. Null means the
    /// dimension is unconstrained. Event durations are already ≥ 1 by construction.
    /// </summary>
    public sealed record RhythmConstraints
    {
        public int? ExactEvents { get; init; }
        public int? MinimumEvents { get; init; }
        public int? MaximumEvents { get; init; }

        public int? ExactDuration { get; init; }
        public int? MinimumDuration { get; init; }
        public int? MaximumDuration { get; init; }

        public int? MinimumEventDuration { get; init; }
        public int? MaximumEventDuration { get; init; }

        /// <summary>The first constraint the rhythm violates, in plain words — or null when it satisfies them all.</summary>
        public string? FirstViolation(Rhythm rhythm)
        {
            ArgumentNullException.ThrowIfNull(rhythm);
            int events = rhythm.Events.Count;
            int total = rhythm.OccupiedSpan; // a displaced rhythm's lead-in occupies positions too

            if (ExactEvents != null && events != ExactEvents.Value)
                return $"The rhythm has {events} events; exactly {ExactEvents.Value} are required.";
            if (MinimumEvents != null && events < MinimumEvents.Value)
                return $"The rhythm has {events} events; at least {MinimumEvents.Value} are required.";
            if (MaximumEvents != null && events > MaximumEvents.Value)
                return $"The rhythm has {events} events; at most {MaximumEvents.Value} are allowed.";

            if (ExactDuration != null && total != ExactDuration.Value)
                return $"The rhythm's total duration is {total} positions; exactly {ExactDuration.Value} are required.";
            if (MinimumDuration != null && total < MinimumDuration.Value)
                return $"The rhythm's total duration is {total} positions; at least {MinimumDuration.Value} are required.";
            if (MaximumDuration != null && total > MaximumDuration.Value)
                return $"The rhythm's total duration is {total} positions; at most {MaximumDuration.Value} are allowed.";

            foreach (var e in rhythm.Events)
            {
                if (MinimumEventDuration != null && e.Duration < MinimumEventDuration.Value)
                    return $"An event lasts {e.Duration} positions; every event must last at least {MinimumEventDuration.Value}.";
                if (MaximumEventDuration != null && e.Duration > MaximumEventDuration.Value)
                    return $"An event lasts {e.Duration} positions; no event may last more than {MaximumEventDuration.Value}.";
            }

            return null;
        }
    }

    /// <summary>
    /// The full serializable parameter set of one generated rhythm — the RECIPE that
    /// D198 point 4 attaches to a saved RhythmAsset: clock sets, the transform
    /// pipeline, the final constraints, and the stored seed. Everything a
    /// regeneration needs; same recipe → same rhythm, always (specification §13).
    /// </summary>
    public sealed record RhythmRecipe
    {
        /// <summary>The clock sets, ≥ 1. Set 0's seed resultant is what the pipeline starts from; concatenate steps append the others by index.</summary>
        public required IReadOnlyList<RhythmSourceSet> Sources { get; init; }

        /// <summary>The transform steps, applied in order. May be empty — the seed resultant is then the result.</summary>
        public IReadOnlyList<RhythmTransformStep> Pipeline { get; init; } = Array.Empty<RhythmTransformStep>();

        /// <summary>The final filter; null = no constraints.</summary>
        public RhythmConstraints? Constraints { get; init; }

        /// <summary>The stored seed. Only the seeded steps (randomPermute) read it; a recipe without one is seed-independent.</summary>
        public ulong Seed { get; init; }
    }

    /// <summary>
    /// What running a recipe produced: the rhythm, or the reason generation failed —
    /// which step could not apply, or which constraint the result missed. Failure is
    /// an ANSWER here (the constraint rule forbids silent adjustment), so this is a
    /// result object, not an exception.
    /// </summary>
    public sealed record RhythmGenerationResult
    {
        public bool Success { get; init; }

        public Rhythm? Rhythm { get; init; }

        /// <summary>Why generation failed, in plain words; null on success.</summary>
        public string? FailureReason { get; init; }

        /// <summary>The 0-based pipeline index of the step that failed; null when the failure was not a step's.</summary>
        public int? FailedStepIndex { get; init; }

        public static RhythmGenerationResult Succeeded(Rhythm rhythm) =>
            new() { Success = true, Rhythm = rhythm };

        public static RhythmGenerationResult Failed(string reason, int? stepIndex = null) =>
            new() { Success = false, FailureReason = reason, FailedStepIndex = stepIndex };
    }

    /// <summary>
    /// Runs a <see cref="RhythmRecipe"/>: builds each clock set's seed resultant,
    /// passes set 0's through the pipeline, then applies the constraint filter.
    /// Deterministic throughout — same recipe (seed included) → same result.
    /// </summary>
    public static class RhythmRecipeRunner
    {
        /// <summary>
        /// Cap on a NATURAL span (span left null, so the least common multiple of the
        /// periods decides): co-prime periods can put the LCM in the millions, and a
        /// runaway span must fail with a reason rather than stall the machine. An
        /// EXPLICIT span is the user's own number and is not capped. Draft value —
        /// a knob candidate, not a ruling.
        /// </summary>
        public const int MaxNaturalSpanPositions = 4096;

        /// <summary>
        /// Cap on the event count a pipeline may reach, checked after every step:
        /// repeat and concatenate steps can compound, and a runaway pipeline must
        /// fail with a reason rather than exhaust memory. Draft value — a knob
        /// candidate, not a ruling.
        /// </summary>
        public const int MaxPipelineEvents = 100_000;

        public static RhythmGenerationResult Generate(RhythmRecipe recipe)
        {
            ArgumentNullException.ThrowIfNull(recipe);
            if (recipe.Sources == null || recipe.Sources.Count == 0)
                return RhythmGenerationResult.Failed("A recipe needs at least one clock set.");

            // Every clock set's seed resultant, whether or not a concatenate step asks
            // for it — recipes are small and this keeps the failure surface up front.
            var seeds = new List<Rhythm>(recipe.Sources.Count);
            for (int i = 0; i < recipe.Sources.Count; i++)
            {
                string? failure = BuildSeedResultant(recipe.Sources[i], out var seedRhythm);
                if (failure != null)
                    return RhythmGenerationResult.Failed($"Clock set {i}: {failure}");
                seeds.Add(seedRhythm!);
            }

            var context = new RhythmTransformContext(seeds, recipe.Seed);
            var rhythm = seeds[0];

            var pipeline = recipe.Pipeline ?? Array.Empty<RhythmTransformStep>();
            for (int i = 0; i < pipeline.Count; i++)
            {
                try
                {
                    rhythm = pipeline[i].Apply(rhythm, context);
                }
                catch (RhythmTransformException ex)
                {
                    return RhythmGenerationResult.Failed(
                        $"Step {i + 1} ({pipeline[i].OpName}): {ex.Message}", i);
                }

                if (rhythm.Events.Count > MaxPipelineEvents)
                    return RhythmGenerationResult.Failed(
                        $"Step {i + 1} ({pipeline[i].OpName}) grew the rhythm to {rhythm.Events.Count} events; " +
                        $"the pipeline cap is {MaxPipelineEvents}.", i);
            }

            string? violation = recipe.Constraints?.FirstViolation(rhythm);
            if (violation != null)
                return RhythmGenerationResult.Failed(violation);

            return RhythmGenerationResult.Succeeded(rhythm);
        }

        /// <summary>
        /// One clock set → its seed resultant. Returns a failure reason, or null with
        /// the rhythm delivered through <paramref name="rhythm"/>.
        /// </summary>
        private static string? BuildSeedResultant(RhythmSourceSet set, out Rhythm? rhythm)
        {
            rhythm = null;
            if (set?.Clocks == null)
                return "the clock set is missing its clock list.";

            // A disabled source becomes the engine's silent clock: it keeps its index
            // (so weights stay aligned) and strikes nothing.
            var clocks = set.Clocks
                .Select(s => s.Enabled ? new ImpulseClock(s.Period, s.Phase) : new ImpulseClock(0))
                .ToArray();

            int span;
            if (set.SpanPositions is int explicitSpan)
            {
                if (explicitSpan < 1) return "the span must be ≥ 1 position.";
                span = explicitSpan;
            }
            else
            {
                long lcm = 1;
                foreach (var clock in clocks)
                    if (clock.Strikes)
                        lcm = Lcm(lcm, clock.Period);
                if (lcm > MaxNaturalSpanPositions)
                    return $"the natural cycle of these periods is {lcm} positions, past the cap of " +
                           $"{MaxNaturalSpanPositions}; give the clock set an explicit span.";
                span = (int)lcm;
            }

            var pattern = PeriodicityRhythm.Generate(clocks, span);

            IReadOnlyList<int>? accents = set.AccentSource switch
            {
                RhythmAccentSource.None => new int[pattern.Onsets.Count],
                RhythmAccentSource.WeightSum => WeightSums(pattern, set.Clocks),
                _ => null // CoincidenceDepth — the pattern's own counts
            };

            rhythm = Rhythm.FromPeriodicityPattern(pattern, accents);
            return null;
        }

        /// <summary>Per onset, the sum of the weights of the clocks that struck it, in onset order.</summary>
        private static int[] WeightSums(PeriodicityPattern pattern, IReadOnlyList<PeriodicSourceSpec> specs)
        {
            var sumAt = new Dictionary<int, int>();
            for (int c = 0; c < pattern.ClockOnsets.Count; c++)
            {
                int weight = specs[c].Weight;
                foreach (int position in pattern.ClockOnsets[c])
                    sumAt[position] = sumAt.GetValueOrDefault(position) + weight;
            }

            return pattern.Onsets.Select(pos => sumAt.GetValueOrDefault(pos)).ToArray();
        }

        private static long Gcd(long a, long b)
        {
            while (b != 0) { (a, b) = (b, a % b); }
            return a < 0 ? -a : a;
        }

        private static long Lcm(long a, long b) => a == 0 || b == 0 ? 0 : a / Gcd(a, b) * b;
    }

    /// <summary>
    /// The recipe's JSON form — the "serialized JSON list of {op, params}" of the
    /// ratified operation-sequence design. Steps carry their operation name in the
    /// "op" property; a stored recipe whose "op" is not in the closed table fails to
    /// load (a lookup failure), it is never partially applied. This JSON lives
    /// INSIDE saved assets and is not a user-facing surface.
    /// </summary>
    public static class RhythmRecipeSerializer
    {
        private static readonly JsonSerializerOptions Options = new()
        {
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Converters = { new JsonStringEnumConverter() }
        };

        public static string ToJson(RhythmRecipe recipe)
        {
            ArgumentNullException.ThrowIfNull(recipe);
            return JsonSerializer.Serialize(recipe, Options);
        }

        /// <summary>Throws <see cref="JsonException"/> on malformed JSON or an operation outside the closed table.</summary>
        public static RhythmRecipe? FromJson(string json)
        {
            ArgumentNullException.ThrowIfNull(json);
            return JsonSerializer.Deserialize<RhythmRecipe>(json, Options);
        }
    }
}
