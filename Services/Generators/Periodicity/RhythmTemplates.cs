using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Rhythms;

namespace Zylafaun.Services.Generators.Periodicity
{
    /// <summary>
    /// STAGE 1 of the parameterized rhythm-template system (the 2026-08-19
    /// specification). A template is a bounded generative space — meter, onset
    /// streams, pattern vocabulary, constraints and preferences — and a realization is
    /// one concrete member of that space, found by candidate search (spec §41):
    /// generate candidates per stream, discard hard-constraint failures, score the
    /// survivors, combine the streams, score the combinations, and select among the
    /// best.
    ///
    /// <para>WHAT A TEMPLATE PRODUCES is EVENTS WITH ACCENTS, and nothing else
    /// (ruling D274, 2026-08-30). It says nothing about what would play them: the
    /// streams that build it are unnamed and never come out. Each event's accent is a
    /// level 1–8 on the studio's own scale, by whichever of two rules the user chose —
    /// the template's meter, or how many streams struck that position.</para>
    ///
    /// <para>WHAT STAGE 1 DOES NOT HOLD (deliberately, named as limitations): no
    /// transformation policy beyond rotation; no variation, phrase, repetition or
    /// history layer (one cycle is realized, §19–§22); no gate-duration policy
    /// (every attack reads to the next); no template inheritance, composition,
    /// blending or style-match scoring (§34–§37); no JSON template loading (§40 —
    /// templates are compiled, the model is shaped so serialization can come
    /// later); the §14 weighted accent sum is not built — the two accent rules above
    /// are what there is. Every numeric weight here is a knob candidate, not a
    /// ruling.</para>
    /// </summary>
    public enum PatternSourceKind
    {
        /// <summary>A named cell from the system library, quoted by name.</summary>
        NamedCell,
        /// <summary>An explicit onset list, in template grid units (a spec §9 pattern variant).</summary>
        ExplicitPattern,
        /// <summary>The impulse-clock interference engine as a candidate source (spec §23).</summary>
        PeriodicInterference
    }

    /// <summary>
    /// One candidate source of a stream's onset pattern (spec §8). Exactly the fields
    /// its kind needs: a cell name, an explicit onset list, or interference periods.
    /// Onsets are template grid units within one cycle; a shorter pattern tiles to
    /// the cycle length, a longer one truncates.
    /// </summary>
    public sealed record TemplatePatternSource
    {
        public required PatternSourceKind Kind { get; init; }

        public string? CellName { get; init; }

        public int[]? Onsets { get; init; }

        /// <summary>The explicit pattern's own cycle length in grid units (tiling unit). Required for ExplicitPattern.</summary>
        public int? CycleUnits { get; init; }

        public int[]? Periods { get; init; }

        /// <summary>Selection prior among this stream's sources; scores add Weight × the source-prior rule weight.</summary>
        public double Weight { get; init; } = 1.0;
    }

    /// <summary>
    /// One constrained stream of onsets inside a template (spec §7): its candidate
    /// sources, its density range as fractions of the cycle's grid positions, its
    /// position preferences (scored) and requirements (hard), and whether rotation of
    /// its patterns is a legal transformation (spec §11, gated by cell fidelity).
    /// <para>It carries NO NAME, and none of the twelve shipped templates says what
    /// would play it (ruling D274, 2026-08-30): "We do not concern ourselves with
    /// orchestration at this level. For what we need now, events with accents are what
    /// we need and all we need." Until then this type was <c>TemplateRole</c> and each
    /// one was named "Bass" or "Chord" — a part for an instrument, which is
    /// orchestration and is not this layer's business. What survives is the DEVICE: a
    /// template builds its rhythm out of several separately-constrained streams, and
    /// their union, with an accent per event, is the whole of what it produces. The
    /// streams are never shown, never named and never saved apart.</para>
    /// </summary>
    public sealed record TemplateOnsetStream
    {
        public required IReadOnlyList<TemplatePatternSource> Sources { get; init; }

        public double DensityMin { get; init; }
        public double DensityMax { get; init; } = 1.0;

        /// <summary>Positions whose attack scores well / badly (preferences, 0-based grid units).</summary>
        public int[] PreferAttackAt { get; init; } = Array.Empty<int>();
        public int[] AvoidAttackAt { get; init; } = Array.Empty<int>();

        /// <summary>Positions that MUST / MUST NOT carry an attack (hard, spec §13).</summary>
        public int[] RequireAttackAt { get; init; } = Array.Empty<int>();
        public int[] ForbidAttackAt { get; init; } = Array.Empty<int>();

        public int? MinAttacks { get; init; }
        public int? MaxAttacks { get; init; }

        public bool AllowRotation { get; init; }
    }

    /// <summary>The closed set of inter-stream relationship rules stage 1 scores (spec §16).</summary>
    public enum StreamRelationKind
    {
        /// <summary>The two streams should strike apart: satisfaction falls with shared onsets.</summary>
        AvoidCoincidence,
        /// <summary>The two streams should strike together: satisfaction rises with shared onsets.</summary>
        Coincide
    }

    /// <summary>
    /// One scored relationship between two of a template's streams, named by their
    /// INDEX in <see cref="RhythmTemplate.Streams"/>. It was a pair of role names
    /// until D274 took the names away.
    /// <para>The relation still does real work with the names gone: under the
    /// Coincidence depth accent rule, where the streams agree is exactly where the
    /// strongest events fall, so a template saying its streams should keep apart
    /// produces an even surface and one saying they should agree produces a marked
    /// one.</para>
    /// </summary>
    public sealed record StreamRelationRule(int StreamA, int StreamB, StreamRelationKind Kind, double Weight);

    /// <summary>
    /// A rhythm template (spec §5): meter, cycle, onset streams, inter-stream rules,
    /// and the syncopation range the style considers normal. The meter belongs to the
    /// template (spec §6) — a realization is in the template's meter, whatever
    /// meter the hosting studio has chosen.
    /// <para>What it PRODUCES is events with accents and nothing else (D274). It says
    /// nothing about what plays them.</para>
    /// </summary>
    public sealed record RhythmTemplate
    {
        public required string Name { get; init; }

        public string? Tradition { get; init; }

        public required TimeSignature Signature { get; init; }

        /// <summary>Grid units per beat (the §6 Subdivision).</summary>
        public required int UnitsPerBeat { get; init; }

        public int Bars { get; init; } = 1;

        public int UnitsPerBar => Signature.BeatsPerMeasure * UnitsPerBeat;

        public int CycleUnits => UnitsPerBar * Bars;

        /// <summary>The beat-head positions, 0-based grid units; syncopation is measured off these.</summary>
        public int[] StrongPositions { get; init; } = Array.Empty<int>();

        /// <summary>The style's normal syncopation interval (spec §18); the user parameter picks within it.</summary>
        public double SyncopationMin { get; init; }
        public double SyncopationMax { get; init; } = 1.0;

        public required IReadOnlyList<TemplateOnsetStream> Streams { get; init; }

        public IReadOnlyList<StreamRelationRule> Relations { get; init; } = Array.Empty<StreamRelationRule>();
    }

    /// <summary>
    /// The generic user parameters (spec §26, the stage-1 subset), each 0…1; each
    /// template maps them into its own permitted ranges. Density and Syncopation
    /// choose within the template's ranges; CellFidelity gates rotation (spec §27);
    /// StyleStrength scales every preference weight (spec §42); ChoiceFreedom moves
    /// selection from the highest score toward weighted chance among the best
    /// (spec §41).
    /// </summary>
    public sealed record RhythmTemplateParameters
    {
        public double Density { get; init; } = 0.5;
        public double Syncopation { get; init; } = 0.5;
        public double CellFidelity { get; init; } = 1.0;
        public double StyleStrength { get; init; } = 1.0;
        public double ChoiceFreedom { get; init; }

        /// <summary>
        /// Which rule gives the realized events their accents (D274 — his answer was
        /// that BOTH be offered and the user pick). The program's one accent-rule
        /// vocabulary is reused rather than a second one coined: the Rhythm Templates
        /// panel offers <see cref="RhythmAccentPattern.Metric"/> — each event takes the
        /// level the template's own meter gives its position — and
        /// <see cref="RhythmAccentPattern.CoincidenceDepth"/> — each event's level rises
        /// with how many of the template's streams struck there.
        /// <para>Metric is the default, which is also what a recipe stored before this
        /// field existed deserializes to.</para>
        /// </summary>
        public RhythmAccentPattern AccentSource { get; init; } = RhythmAccentPattern.Metric;
    }

    /// <summary>
    /// One concrete member of a template's space: the EVENTS it produces — onsets in
    /// grid units with an accent level 1–8 each, and nothing else (D274) — the winning
    /// score, the seed that reproduces it, and a plain-words trace of what was chosen
    /// and why (spec §39).
    /// <para>Until D274 this carried one track per named role and the caller unioned
    /// them. The streams are now a device inside the search: they decide where the
    /// events fall and, under the Coincidence depth rule, how strong each is, and they
    /// do not come out.</para>
    /// </summary>
    public sealed record RhythmTemplateRealization
    {
        public required string TemplateName { get; init; }
        public required ulong Seed { get; init; }
        public required int CycleUnits { get; init; }

        /// <summary>The event positions, in grid units, ascending.</summary>
        public required IReadOnlyList<int> Onsets { get; init; }

        /// <summary>One accent level 1–8 per onset, on the studio's own accent scale.</summary>
        public required IReadOnlyList<int> Accents { get; init; }

        public required double Score { get; init; }
        public required IReadOnlyList<string> Trace { get; init; }
    }

    /// <summary>
    /// The full serializable parameter set of one template realization — what D242
    /// (2026-08-25) attaches to a saved RhythmAsset, the template counterpart of the
    /// generator's <see cref="RhythmRecipe"/>: the template's name, the slider
    /// parameters, and the stored seed. Everything a re-realization needs; same
    /// template + parameters + seed → the same realization (spec §25). The template
    /// itself is quoted BY NAME against the compiled catalog, the way a recipe's
    /// steps quote the closed operation table: a stored recipe naming a template no
    /// longer in the catalog fails to re-realize, it is never guessed at.
    /// </summary>
    public sealed record RhythmTemplateRecipe
    {
        public required string TemplateName { get; init; }

        public required RhythmTemplateParameters Parameters { get; init; }

        public ulong Seed { get; init; }
    }

    /// <summary>
    /// The template recipe's JSON form. Like the generator recipe's, this JSON lives
    /// INSIDE saved assets and is not a user-facing surface.
    /// </summary>
    public static class RhythmTemplateRecipeSerializer
    {
        private static readonly JsonSerializerOptions Options = new()
        {
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        public static string ToJson(RhythmTemplateRecipe recipe)
        {
            ArgumentNullException.ThrowIfNull(recipe);
            return JsonSerializer.Serialize(recipe, Options);
        }

        /// <summary>Throws <see cref="JsonException"/> on malformed JSON.</summary>
        public static RhythmTemplateRecipe? FromJson(string json)
        {
            ArgumentNullException.ThrowIfNull(json);
            return JsonSerializer.Deserialize<RhythmTemplateRecipe>(json, Options);
        }
    }

    /// <summary>
    /// Realizes a template by candidate search. Deterministic: same template, same
    /// parameters, same seed → the same realization (spec §25).
    /// </summary>
    public static class RhythmTemplateRealizer
    {
        /// <summary>Candidates kept per stream after scoring, and combinations kept for selection. Knob candidates.</summary>
        public const int TopCandidatesPerRole = 8;
        public const int MaxCombinations = 4096;

        // Rule weights (knob candidates, not rulings). Preference weights are
        // scaled by StyleStrength; the density and source-prior weights are
        // structural and are not.
        private const double DensityWeight = 1.0;
        private const double SyncopationWeight = 1.0;
        private const double PositionPreferenceWeight = 1.0;
        private const double FidelityWeight = 1.0;
        private const double SourcePriorWeight = 0.25;

        public static RhythmTemplateRealization Realize(
            RhythmTemplate template, RhythmTemplateParameters parameters, ulong seed,
            Func<string, int[]?>? cellOnsetsByName = null)
        {
            ArgumentNullException.ThrowIfNull(template);
            ArgumentNullException.ThrowIfNull(parameters);
            if (template.Streams.Count == 0)
                throw new ArgumentException("A template needs at least one onset stream.", nameof(template));

            int cycle = template.CycleUnits;
            var trace = new List<string>();

            // Per stream: candidates → hard filter → score → top K.
            var perStream = new List<List<ScoredCandidate>>();
            for (int s = 0; s < template.Streams.Count; s++)
            {
                var stream = template.Streams[s];
                var candidates = BuildCandidates(template, stream, parameters, cellOnsetsByName);
                var survivors = candidates
                    .Where(c => PassesHardConstraints(stream, c.Onsets))
                    .Select(c => Score(template, stream, parameters, c))
                    .OrderByDescending(c => c.Score)
                    .Take(TopCandidatesPerRole)
                    .ToList();

                if (survivors.Count == 0)
                    throw new InvalidOperationException(
                        $"Stream {s + 1} of template '{template.Name}' has no candidate satisfying its hard constraints.");
                perStream.Add(survivors);
            }

            // Combine the streams (cartesian over the kept candidates, capped) and add
            // the inter-stream relationship scores.
            var combinations = new List<(ScoredCandidate[] Picks, double Score)>();
            void Walk(int streamIndex, ScoredCandidate[] picks, double scoreSoFar)
            {
                if (combinations.Count >= MaxCombinations) return;
                if (streamIndex == perStream.Count)
                {
                    double relationScore = 0;
                    foreach (var rule in template.Relations)
                    {
                        if (rule.StreamA < 0 || rule.StreamA >= picks.Length) continue;
                        if (rule.StreamB < 0 || rule.StreamB >= picks.Length) continue;
                        relationScore += rule.Weight * parameters.StyleStrength
                            * RelationSatisfaction(rule.Kind, picks[rule.StreamA].Onsets, picks[rule.StreamB].Onsets);
                    }
                    combinations.Add(((ScoredCandidate[])picks.Clone(), scoreSoFar + relationScore));
                    return;
                }

                foreach (var candidate in perStream[streamIndex])
                {
                    picks[streamIndex] = candidate;
                    Walk(streamIndex + 1, picks, scoreSoFar + candidate.Score);
                }
            }
            Walk(0, new ScoredCandidate[perStream.Count], 0);

            var ranked = combinations.OrderByDescending(c => c.Score).ToList();

            // Selection (spec §41): ChoiceFreedom 0 takes the highest score; above 0,
            // a seeded weighted choice among the best, the weighting flattening as
            // freedom rises.
            var rng = new SplitMix64Stream(seed);
            int chosenIndex = 0;
            if (parameters.ChoiceFreedom > 0 && ranked.Count > 1)
            {
                int pool = Math.Min(TopCandidatesPerRole, ranked.Count);
                double bottom = ranked[pool - 1].Score;
                var weights = new double[pool];
                for (int i = 0; i < pool; i++)
                {
                    double merit = ranked[i].Score - bottom + 0.01;
                    // Freedom 1 = every pooled candidate equally likely; 0⁺ = merit rules.
                    weights[i] = merit * (1 - parameters.ChoiceFreedom) + parameters.ChoiceFreedom;
                }
                double roll = rng.NextDouble() * weights.Sum();
                for (int i = 0; i < pool; i++)
                {
                    roll -= weights[i];
                    if (roll <= 0) { chosenIndex = i; break; }
                }
            }

            var chosen = ranked[chosenIndex];

            // The streams come together here and go no further: the union of their
            // onsets is the rhythm, and each event's DEPTH — how many streams struck
            // that position — is what the Coincidence depth accent rule reads (D274).
            var depthAt = new SortedDictionary<int, int>();
            for (int s = 0; s < template.Streams.Count; s++)
            {
                foreach (int onset in chosen.Picks[s].Onsets)
                    depthAt[onset] = depthAt.GetValueOrDefault(onset) + 1;
                trace.Add($"Stream {s + 1}: {chosen.Picks[s].Description}, score {chosen.Picks[s].Score:0.00}");
            }

            var eventOnsets = depthAt.Keys.ToArray();
            var eventAccents = AccentLevels(template, parameters.AccentSource, eventOnsets, depthAt);

            trace.Add($"Accents: {RhythmAccentPatterns.DisplayName(parameters.AccentSource)}");
            trace.Add($"Combination score {chosen.Score:0.00}, rank {chosenIndex + 1} of {ranked.Count}, seed {seed}");

            return new RhythmTemplateRealization
            {
                TemplateName = template.Name,
                Seed = seed,
                CycleUnits = cycle,
                Onsets = eventOnsets,
                Accents = eventAccents,
                Score = chosen.Score,
                Trace = trace
            };
        }

        /// <summary>
        /// The accent level 1–8 of every event, by the rule the user chose (D274).
        /// <list type="bullet">
        ///   <item><b>Metric</b> — the level the template's own meter gives that position,
        ///   taken from <see cref="MetricAccentMap"/>, the program's one generator of
        ///   metric accent patterns (D217), resampled to the template's grid. Never
        ///   below 1: an event on a position the meter marks at nothing is still an
        ///   event.</item>
        ///   <item><b>Coincidence depth</b> — the level rises with how many streams
        ///   struck the position, the deepest coincidence in this realization taking
        ///   level 8 and the rest falling proportionally. With one stream every event
        ///   is level 8, there being nothing to be deeper than.</item>
        ///   <item>Any other entry of the shared vocabulary (A-metric today) is level 1
        ///   throughout — every event alike.</item>
        /// </list>
        /// <para>The proportional depth mapping is a knob candidate, not a ruling.</para>
        /// </summary>
        private static int[] AccentLevels(
            RhythmTemplate template,
            RhythmAccentPattern source,
            int[] onsets,
            SortedDictionary<int, int> depthAt)
        {
            var levels = new int[onsets.Length];

            switch (source)
            {
                case RhythmAccentPattern.CoincidenceDepth:
                {
                    int deepest = 1;
                    foreach (int depth in depthAt.Values) deepest = Math.Max(deepest, depth);
                    for (int i = 0; i < onsets.Length; i++)
                        levels[i] = Math.Clamp(
                            (int)Math.Round(8.0 * depthAt[onsets[i]] / deepest), 1, 8);
                    break;
                }

                case RhythmAccentPattern.Metric:
                {
                    double[] weights = MetricAccentMap.Weights(
                        template.Signature.Numerator, template.Signature.BeatUnit, template.UnitsPerBar);
                    for (int i = 0; i < onsets.Length; i++)
                    {
                        int inBar = ((onsets[i] % template.UnitsPerBar) + template.UnitsPerBar) % template.UnitsPerBar;
                        int level = weights.Length > 0
                            ? (int)Math.Round(weights[Math.Min(inBar, weights.Length - 1)] * 8.0)
                            : 1;
                        levels[i] = Math.Clamp(level, 1, 8);
                    }
                    break;
                }

                default:
                    for (int i = 0; i < onsets.Length; i++) levels[i] = 1;
                    break;
            }

            return levels;
        }

        private sealed record ScoredCandidate(int[] Onsets, string Description, double SourceWeight, int Rotation, double Score = 0);

        /// <summary>
        /// Every candidate a stream offers: each source's pattern tiled to the cycle,
        /// plus its rotations when the stream allows them and cell fidelity is below
        /// 1 (fidelity 1 = quotation, spec §27/§43).
        /// </summary>
        private static List<ScoredCandidate> BuildCandidates(
            RhythmTemplate template, TemplateOnsetStream stream, RhythmTemplateParameters parameters,
            Func<string, int[]?>? cellOnsetsByName)
        {
            int cycle = template.CycleUnits;
            var candidates = new List<ScoredCandidate>();

            foreach (var source in stream.Sources)
            {
                int[]? baseOnsets;
                int sourceCycle;
                string label;
                switch (source.Kind)
                {
                    case PatternSourceKind.NamedCell:
                        baseOnsets = source.CellName == null ? null : cellOnsetsByName?.Invoke(source.CellName);
                        sourceCycle = baseOnsets == null ? 0 : Math.Max(baseOnsets.DefaultIfEmpty(0).Max() + 1, source.CycleUnits ?? 0);
                        if (source.CycleUnits is int cu) sourceCycle = cu;
                        label = $"cell {source.CellName}";
                        break;
                    case PatternSourceKind.ExplicitPattern:
                        baseOnsets = source.Onsets;
                        sourceCycle = source.CycleUnits ?? cycle;
                        label = $"pattern [{string.Join(",", source.Onsets ?? Array.Empty<int>())}]";
                        break;
                    default: // PeriodicInterference
                        if (source.Periods == null || source.Periods.Length == 0) { baseOnsets = null; sourceCycle = 0; label = ""; break; }
                        var pattern = PeriodicityRhythm.Generate(
                            source.Periods.Select(p => new ImpulseClock(p)).ToArray(), cycle);
                        baseOnsets = pattern.Onsets.ToArray();
                        sourceCycle = cycle;
                        label = $"interference [{string.Join(",", source.Periods)}]";
                        break;
                }

                if (baseOnsets == null || sourceCycle < 1) continue;

                int[] tiled = TileToCycle(baseOnsets, sourceCycle, cycle);
                candidates.Add(new ScoredCandidate(tiled, label, source.Weight, Rotation: 0));

                if (stream.AllowRotation && parameters.CellFidelity < 1.0)
                {
                    for (int k = 1; k < cycle; k++)
                        candidates.Add(new ScoredCandidate(
                            tiled.Select(o => (o + k) % cycle).OrderBy(o => o).ToArray(),
                            $"{label} rotated {k}", source.Weight, Rotation: k));
                }
            }

            return candidates;
        }

        /// <summary>A pattern with its own cycle, repeated across the template's cycle (truncating a longer one).</summary>
        private static int[] TileToCycle(int[] onsets, int sourceCycle, int cycle)
        {
            var result = new SortedSet<int>();
            for (int offset = 0; offset < cycle; offset += sourceCycle)
                foreach (int onset in onsets)
                    if (offset + onset < cycle)
                        result.Add(offset + onset);
            return result.ToArray();
        }

        private static bool PassesHardConstraints(TemplateOnsetStream stream, int[] onsets)
        {
            var set = new HashSet<int>(onsets);
            if (stream.RequireAttackAt.Any(p => !set.Contains(p))) return false;
            if (stream.ForbidAttackAt.Any(set.Contains)) return false;
            if (stream.MinAttacks is int min && onsets.Length < min) return false;
            if (stream.MaxAttacks is int max && onsets.Length > max) return false;
            return true;
        }

        /// <summary>
        /// The per-stream score: Σ weight × satisfaction (spec §13). Density and
        /// syncopation satisfactions measure closeness to the target the user
        /// parameter picks inside the template's range; position preferences count
        /// the fraction honored; fidelity penalizes rotation distance in proportion
        /// to CellFidelity; the source prior carries the source's own weight.
        /// Preference weights scale with StyleStrength (spec §42).
        /// </summary>
        private static ScoredCandidate Score(
            RhythmTemplate template, TemplateOnsetStream stream, RhythmTemplateParameters parameters, ScoredCandidate candidate)
        {
            int cycle = template.CycleUnits;
            var onsets = candidate.Onsets;
            double style = parameters.StyleStrength;
            double score = 0;

            // Density: the parameter maps into the stream's range; closeness wins.
            double targetDensity = stream.DensityMin + (stream.DensityMax - stream.DensityMin) * parameters.Density;
            double density = onsets.Length / (double)cycle;
            score += DensityWeight * (1 - Math.Min(1, Math.Abs(density - targetDensity) * 2));

            // Syncopation: fraction of attacks off the strong positions, against the
            // target the parameter picks inside the template's range (spec §18).
            if (onsets.Length > 0 && template.StrongPositions.Length > 0)
            {
                var strong = new HashSet<int>(template.StrongPositions);
                double measured = onsets.Count(o => !strong.Contains(o % template.UnitsPerBar)) / (double)onsets.Length;
                double target = template.SyncopationMin
                    + (template.SyncopationMax - template.SyncopationMin) * parameters.Syncopation;
                score += SyncopationWeight * style * (1 - Math.Min(1, Math.Abs(measured - target)));
            }

            // Position preferences: fraction of preferred positions struck, fraction
            // of avoided positions left silent.
            var onsetSet = new HashSet<int>(onsets);
            if (stream.PreferAttackAt.Length > 0)
                score += PositionPreferenceWeight * style
                    * stream.PreferAttackAt.Count(onsetSet.Contains) / (double)stream.PreferAttackAt.Length;
            if (stream.AvoidAttackAt.Length > 0)
                score += PositionPreferenceWeight * style
                    * stream.AvoidAttackAt.Count(p => !onsetSet.Contains(p)) / (double)stream.AvoidAttackAt.Length;

            // Cell fidelity: a rotated candidate strays from the quoted pattern in
            // proportion to its rotation distance; fidelity is how much that costs.
            int rotationDistance = Math.Min(candidate.Rotation, cycle - candidate.Rotation);
            score += FidelityWeight * (1 - parameters.CellFidelity * (rotationDistance / (cycle / 2.0)));

            // Source prior.
            score += SourcePriorWeight * candidate.SourceWeight;

            return candidate with { Score = score };
        }

        private static double RelationSatisfaction(StreamRelationKind kind, int[] a, int[] b)
        {
            if (a.Length == 0 || b.Length == 0) return kind == StreamRelationKind.AvoidCoincidence ? 1 : 0;
            int shared = a.Intersect(b).Count();
            double fraction = shared / (double)Math.Min(a.Length, b.Length);
            return kind == StreamRelationKind.AvoidCoincidence ? 1 - fraction : fraction;
        }

    }

    /// <summary>
    /// The templates compiled with the program: the accompaniment scheme of the
    /// specification's §30 Waltz, in four meter families — Duple, Waltz (triple),
    /// Quadruple and Compound Duple — each in three denominations (his order
    /// 2026-08-25, D237: "extend it to 2/4, 4/4 and 6/8, as well as the half-note and
    /// eighth-note denominator forms"). A denomination changes the note values only:
    /// within one family every form shares the same streams, patterns and grid. The
    /// Waltz 3/4 member is §30's Waltz unchanged but for the denomination in its name.
    ///
    /// <para>EVERY ONE OF THE TWELVE IS RE-EXPRESSED WITHOUT ORCHESTRATION (D274,
    /// 2026-08-30, his order to do so). The rhythms they produce are unchanged; what is
    /// gone is the division into a named "Bass" and a named "Chord". Each still holds
    /// two constrained streams — the first required on the primary head(s) at low
    /// density, the second kept OFF the downbeat and preferring the weak heads, the two
    /// scored to strike apart — because that is what shapes the surface, and neither is
    /// named for anything that would play it.</para>
    ///
    /// <para>FLAGGED AS DRAFT: §30 authored only the Waltz. The Duple, Quadruple and
    /// Compound Duple patterns — which positions each stream may strike, and the source
    /// weights — are the implementer's generalization of §30's scheme, NOT the user's
    /// authored content. Every onset list and weight in them awaits his correction
    /// (D237).</para>
    /// </summary>
    public static class SystemRhythmTemplates
    {
        public static IReadOnlyList<RhythmTemplate> All => new[]
        {
            // The common denomination first in each family.
            Duple(4), Duple(2), Duple(8),
            Waltz(4), Waltz(2), Waltz(8),
            Quadruple(4), Quadruple(2), Quadruple(8),
            CompoundDuple(8), CompoundDuple(4), CompoundDuple(16)
        };

        /// <summary>
        /// Spec §30: triple meter, half-beat subdivision (6 units per bar, beat
        /// heads 0/2/4); one stream required on beat 1 at low density, a second
        /// preferring beats 2 and 3 which may omit attacks; low syncopation;
        /// the two kept apart. The vocabulary is DELIBERATELY the thin set §30's
        /// text supports — its own words: the elementary realization is one point
        /// of the template, not its definition.
        /// </summary>
        private static RhythmTemplate Waltz(int denominator) => new()
        {
            Name = $"Waltz 3/{denominator}",
            Tradition = "European ballroom",
            Signature = new TimeSignature(3, denominator),
            UnitsPerBeat = 2,
            Bars = 1,
            StrongPositions = new[] { 0, 2, 4 },
            SyncopationMin = 0.0,
            SyncopationMax = 0.4,
            Streams = new TemplateOnsetStream[]
            {
                new()
                {
                    Sources = new TemplatePatternSource[]
                    {
                        new() { Kind = PatternSourceKind.ExplicitPattern, Onsets = new[] { 0 }, CycleUnits = 6, Weight = 1.0 }
                    },
                    DensityMin = 1 / 6.0,
                    DensityMax = 1 / 6.0,
                    RequireAttackAt = new[] { 0 },
                    PreferAttackAt = new[] { 0 }
                },
                new()
                {
                    Sources = new TemplatePatternSource[]
                    {
                        new() { Kind = PatternSourceKind.ExplicitPattern, Onsets = new[] { 2, 4 }, CycleUnits = 6, Weight = 1.0 },
                        new() { Kind = PatternSourceKind.ExplicitPattern, Onsets = new[] { 2 }, CycleUnits = 6, Weight = 0.6 },
                        new() { Kind = PatternSourceKind.ExplicitPattern, Onsets = new[] { 4 }, CycleUnits = 6, Weight = 0.6 }
                    },
                    DensityMin = 1 / 6.0,
                    DensityMax = 2 / 6.0,
                    PreferAttackAt = new[] { 2, 4 },
                    AvoidAttackAt = new[] { 0 },
                    ForbidAttackAt = new[] { 0 }
                }
            },
            Relations = new StreamRelationRule[]
            {
                new StreamRelationRule(0, 1, StreamRelationKind.AvoidCoincidence, 0.5)
            }
        };

        /// <summary>
        /// DRAFT (D237): duple meter, half-beat subdivision (4 units per bar, beat
        /// heads 0/2). One stream required on beat 1; a second on beat 2, kept off the
        /// downbeat — §30's scheme with one weak beat instead of two.
        /// </summary>
        private static RhythmTemplate Duple(int denominator) => new()
        {
            Name = $"Duple 2/{denominator}",
            Signature = new TimeSignature(2, denominator),
            UnitsPerBeat = 2,
            Bars = 1,
            StrongPositions = new[] { 0, 2 },
            SyncopationMin = 0.0,
            SyncopationMax = 0.4,
            Streams = new TemplateOnsetStream[]
            {
                new()
                {
                    Sources = new TemplatePatternSource[]
                    {
                        new() { Kind = PatternSourceKind.ExplicitPattern, Onsets = new[] { 0 }, CycleUnits = 4, Weight = 1.0 }
                    },
                    DensityMin = 1 / 4.0,
                    DensityMax = 1 / 4.0,
                    RequireAttackAt = new[] { 0 },
                    PreferAttackAt = new[] { 0 }
                },
                new()
                {
                    Sources = new TemplatePatternSource[]
                    {
                        new() { Kind = PatternSourceKind.ExplicitPattern, Onsets = new[] { 2 }, CycleUnits = 4, Weight = 1.0 },
                        new() { Kind = PatternSourceKind.ExplicitPattern, Onsets = new[] { 2, 3 }, CycleUnits = 4, Weight = 0.6 }
                    },
                    DensityMin = 1 / 4.0,
                    DensityMax = 2 / 4.0,
                    PreferAttackAt = new[] { 2 },
                    AvoidAttackAt = new[] { 0 },
                    ForbidAttackAt = new[] { 0 }
                }
            },
            Relations = new StreamRelationRule[]
            {
                new StreamRelationRule(0, 1, StreamRelationKind.AvoidCoincidence, 0.5)
            }
        };

        /// <summary>
        /// DRAFT (D237): quadruple meter, half-beat subdivision (8 units per bar,
        /// beat heads 0/2/4/6). One stream on beat 1, or on beats 1 and 3 (the two
        /// primary heads); a second on beats 2 and 4, kept off beat 1.
        /// </summary>
        private static RhythmTemplate Quadruple(int denominator) => new()
        {
            Name = $"Quadruple 4/{denominator}",
            Signature = new TimeSignature(4, denominator),
            UnitsPerBeat = 2,
            Bars = 1,
            StrongPositions = new[] { 0, 2, 4, 6 },
            SyncopationMin = 0.0,
            SyncopationMax = 0.4,
            Streams = new TemplateOnsetStream[]
            {
                new()
                {
                    Sources = new TemplatePatternSource[]
                    {
                        new() { Kind = PatternSourceKind.ExplicitPattern, Onsets = new[] { 0, 4 }, CycleUnits = 8, Weight = 1.0 },
                        new() { Kind = PatternSourceKind.ExplicitPattern, Onsets = new[] { 0 }, CycleUnits = 8, Weight = 0.8 }
                    },
                    DensityMin = 1 / 8.0,
                    DensityMax = 2 / 8.0,
                    RequireAttackAt = new[] { 0 },
                    PreferAttackAt = new[] { 0, 4 }
                },
                new()
                {
                    Sources = new TemplatePatternSource[]
                    {
                        new() { Kind = PatternSourceKind.ExplicitPattern, Onsets = new[] { 2, 6 }, CycleUnits = 8, Weight = 1.0 },
                        new() { Kind = PatternSourceKind.ExplicitPattern, Onsets = new[] { 2, 4, 6 }, CycleUnits = 8, Weight = 0.6 },
                        new() { Kind = PatternSourceKind.ExplicitPattern, Onsets = new[] { 2 }, CycleUnits = 8, Weight = 0.4 },
                        new() { Kind = PatternSourceKind.ExplicitPattern, Onsets = new[] { 6 }, CycleUnits = 8, Weight = 0.4 }
                    },
                    DensityMin = 1 / 8.0,
                    DensityMax = 3 / 8.0,
                    PreferAttackAt = new[] { 2, 6 },
                    AvoidAttackAt = new[] { 0 },
                    ForbidAttackAt = new[] { 0 }
                }
            },
            Relations = new StreamRelationRule[]
            {
                new StreamRelationRule(0, 1, StreamRelationKind.AvoidCoincidence, 0.5)
            }
        };

        /// <summary>
        /// DRAFT (D237): compound duple meter — two dotted beats, the grid one
        /// division (an eighth in 6/8) per unit, 6 units per bar, beat heads 0/3.
        /// One stream on head 1, or on both heads; a second on the second head, or
        /// filling the divisions after each head, kept off the downbeat. The half-note and
        /// eighth-note analogues of 6/8 are 6/4 and 6/16 — the denominations that
        /// double and halve its division — since a 6/2 is outside common notation.
        /// </summary>
        private static RhythmTemplate CompoundDuple(int denominator) => new()
        {
            Name = $"Compound Duple 6/{denominator}",
            Signature = new TimeSignature(6, denominator),
            UnitsPerBeat = 1,
            Bars = 1,
            StrongPositions = new[] { 0, 3 },
            SyncopationMin = 0.0,
            SyncopationMax = 0.4,
            Streams = new TemplateOnsetStream[]
            {
                new()
                {
                    Sources = new TemplatePatternSource[]
                    {
                        new() { Kind = PatternSourceKind.ExplicitPattern, Onsets = new[] { 0 }, CycleUnits = 6, Weight = 1.0 },
                        new() { Kind = PatternSourceKind.ExplicitPattern, Onsets = new[] { 0, 3 }, CycleUnits = 6, Weight = 0.8 }
                    },
                    DensityMin = 1 / 6.0,
                    DensityMax = 2 / 6.0,
                    RequireAttackAt = new[] { 0 },
                    PreferAttackAt = new[] { 0, 3 }
                },
                new()
                {
                    Sources = new TemplatePatternSource[]
                    {
                        new() { Kind = PatternSourceKind.ExplicitPattern, Onsets = new[] { 3 }, CycleUnits = 6, Weight = 1.0 },
                        new() { Kind = PatternSourceKind.ExplicitPattern, Onsets = new[] { 1, 2, 4, 5 }, CycleUnits = 6, Weight = 0.8 },
                        new() { Kind = PatternSourceKind.ExplicitPattern, Onsets = new[] { 2, 5 }, CycleUnits = 6, Weight = 0.6 }
                    },
                    DensityMin = 1 / 6.0,
                    DensityMax = 4 / 6.0,
                    PreferAttackAt = new[] { 3 },
                    AvoidAttackAt = new[] { 0 },
                    ForbidAttackAt = new[] { 0 }
                }
            },
            Relations = new StreamRelationRule[]
            {
                new StreamRelationRule(0, 1, StreamRelationKind.AvoidCoincidence, 0.5)
            }
        };
    }
}
