using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace Zylafaun.Services.Generators.Periodicity
{
    /// <summary>
    /// Thrown by a transform step that cannot apply to its input — an index out of
    /// range, split parts that do not sum to the target duration, a scale factor that
    /// would leave a fractional position count, a truncation the Reject policy
    /// forbids. Per the constraint rule (specification §15), a step that cannot
    /// satisfy its parameters FAILS; it never silently alters them. The recipe runner
    /// catches this and reports which step failed and why.
    /// </summary>
    public sealed class RhythmTransformException : Exception
    {
        public RhythmTransformException(string message) : base(message) { }
    }

    /// <summary>
    /// The deterministic pseudo-random stream every seeded piece of the rhythm
    /// system draws on. SplitMix64, implemented here rather than taken from
    /// <see cref="Random"/>, so the stream can never change between .NET versions
    /// and break stored-seed reproduction. Same seed → the same stream, always.
    /// </summary>
    internal struct SplitMix64Stream
    {
        private ulong _state;

        public SplitMix64Stream(ulong seed) => _state = seed;

        public ulong NextRaw()
        {
            _state += 0x9E3779B97F4A7C15UL;
            ulong z = _state;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        /// <summary>The next integer in [0, maxExclusive).</summary>
        public int NextInt(int maxExclusive)
        {
            if (maxExclusive < 1)
                throw new ArgumentOutOfRangeException(nameof(maxExclusive));
            return (int)(NextRaw() % (ulong)maxExclusive);
        }

        /// <summary>The next value in [0, 1).</summary>
        public double NextDouble() => (NextRaw() >> 11) * (1.0 / (1UL << 53));
    }

    /// <summary>
    /// What a transform step may read besides its input rhythm: the recipe's seed
    /// resultants (for the concatenate step) and a deterministic pseudo-random number
    /// stream started from the recipe's stored seed (for the seeded steps). Same
    /// recipe + same seed → the same stream → the same output, always.
    /// </summary>
    public sealed class RhythmTransformContext
    {
        private SplitMix64Stream _rng;

        public RhythmTransformContext(IReadOnlyList<Rhythm> seedResultants, ulong seed)
        {
            ArgumentNullException.ThrowIfNull(seedResultants);
            SeedResultants = seedResultants;
            _rng = new SplitMix64Stream(seed);
        }

        /// <summary>
        /// One seed rhythm per clock set in the recipe, in the recipe's order. Index 0
        /// is the rhythm the pipeline starts from; the concatenate step appends others
        /// by index.
        /// </summary>
        public IReadOnlyList<Rhythm> SeedResultants { get; }

        /// <summary>
        /// The next pseudo-random integer in [0, <paramref name="maxExclusive"/>),
        /// from the version-stable stream (<see cref="SplitMix64Stream"/>).
        /// </summary>
        public int NextInt(int maxExclusive) => _rng.NextInt(maxExclusive);
    }

    /// <summary>What the truncate step does when a final event would cross the duration target.</summary>
    public enum TruncationPolicy
    {
        /// <summary>Fail the step (the default — duration integrity kept).</summary>
        Reject,
        /// <summary>Shorten the crossing event so the total lands exactly on the target.</summary>
        ShortenFinalEvent,
        /// <summary>Keep the crossing event whole; the total exceeds the target.</summary>
        AllowOvershoot
    }

    /// <summary>
    /// One step of the transform pipeline: takes a <see cref="Rhythm"/>, returns a
    /// <see cref="Rhythm"/>. This is the CLOSED operation table of the ratified
    /// operation-sequence design (ISS-110): each operation is a typed C# record listed
    /// in the <see cref="JsonDerivedType"/> table below, a pipeline is a serialized
    /// JSON list of these steps, and extending the table means editing this file and
    /// recompiling — there is no expression language and none is to be added. An
    /// unknown "op" value in stored JSON is a lookup failure at load, not a syntax
    /// error. A step that cannot apply throws <see cref="RhythmTransformException"/>;
    /// it never silently adjusts its parameters (specification §15).
    /// </summary>
    [JsonPolymorphic(TypeDiscriminatorPropertyName = "op")]
    [JsonDerivedType(typeof(RotateStep), "rotate")]
    [JsonDerivedType(typeof(RetrogradeStep), "retrograde")]
    [JsonDerivedType(typeof(PermuteStep), "permute")]
    [JsonDerivedType(typeof(RandomPermuteStep), "randomPermute")]
    [JsonDerivedType(typeof(SplitStep), "split")]
    [JsonDerivedType(typeof(MergeStep), "merge")]
    [JsonDerivedType(typeof(ScaleStep), "scale")]
    [JsonDerivedType(typeof(ScaleSelectedStep), "scaleSelected")]
    [JsonDerivedType(typeof(RepeatStep), "repeat")]
    [JsonDerivedType(typeof(RepeatToDurationStep), "repeatToDuration")]
    [JsonDerivedType(typeof(TruncateStep), "truncate")]
    [JsonDerivedType(typeof(SubsequenceStep), "subsequence")]
    [JsonDerivedType(typeof(SelectEventsStep), "selectEvents")]
    [JsonDerivedType(typeof(ConcatenateStep), "concatenate")]
    [JsonDerivedType(typeof(SetAccentsStep), "setAccents")]
    [JsonDerivedType(typeof(AccentEveryStep), "accentEvery")]
    [JsonDerivedType(typeof(RotateAccentsStep), "rotateAccents")]
    [JsonDerivedType(typeof(ClearAccentsStep), "clearAccents")]
    [JsonDerivedType(typeof(DisplaceStep), "displace")]
    [JsonDerivedType(typeof(MirrorStep), "mirror")]
    [JsonDerivedType(typeof(SyncopateStep), "syncopate")]
    [JsonDerivedType(typeof(RegroupStep), "regroup")]
    [JsonDerivedType(typeof(PhaseStep), "phase")]
    public abstract record RhythmTransformStep
    {
        /// <summary>The step's name in the operation table, for failure messages.</summary>
        [JsonIgnore]
        public abstract string OpName { get; }

        public abstract Rhythm Apply(Rhythm input, RhythmTransformContext context);

        private protected static void Fail(string message) => throw new RhythmTransformException(message);

        private protected static RhythmEvent[] CopyEvents(Rhythm input) => input.Events.ToArray();

        /// <summary>An offset reduced to [0, count): rotation amounts wrap, both ways.</summary>
        private protected static int WrapOffset(int offset, int count) =>
            count == 0 ? 0 : ((offset % count) + count) % count;
    }

    // ── Order transforms ──

    /// <summary>
    /// Circular shift by <see cref="Offset"/> events, durations and accents moving
    /// together: [3,2,1,3] left-rotated 1 is [2,1,3,3]. A negative offset rotates the
    /// other way; the amount wraps modulo the event count. This is also the selector
    /// among the circular permutations of a sequence (specification §6.3): offset k
    /// selects the k-th of them. An empty rhythm passes through unchanged.
    /// </summary>
    public sealed record RotateStep(int Offset) : RhythmTransformStep
    {
        public override string OpName => "rotate";

        public override Rhythm Apply(Rhythm input, RhythmTransformContext context)
        {
            int n = input.Events.Count;
            int k = WrapOffset(Offset, n);
            if (n == 0 || k == 0) return input;

            var events = new RhythmEvent[n];
            for (int i = 0; i < n; i++)
                events[i] = input.Events[(i + k) % n];
            return new Rhythm(events, input.IsCyclic, input.LeadInPositions);
        }
    }

    /// <summary>
    /// Reverse the event order: [3,2,1,4] becomes [4,1,2,3]. Accents reverse with
    /// their events unless <see cref="ReverseAccents"/> is false, in which case the
    /// durations reverse but each POSITION keeps the accent it had (specification
    /// §6.2's configurable exception).
    /// </summary>
    public sealed record RetrogradeStep(bool ReverseAccents = true) : RhythmTransformStep
    {
        public override string OpName => "retrograde";

        public override Rhythm Apply(Rhythm input, RhythmTransformContext context)
        {
            int n = input.Events.Count;
            if (n <= 1) return input;

            var events = new RhythmEvent[n];
            for (int i = 0; i < n; i++)
            {
                var source = input.Events[n - 1 - i];
                int accent = ReverseAccents ? source.Accent : input.Events[i].Accent;
                events[i] = new RhythmEvent(source.Duration, accent);
            }
            return new Rhythm(events, input.IsCyclic, input.LeadInPositions);
        }
    }

    /// <summary>
    /// Arbitrary reordering by an explicit order: <see cref="Order"/>[i] names which
    /// input event lands at position i. The order must be a permutation of
    /// 0..count-1 — same length as the event list, every index once — or the step
    /// fails. Whole events move (duration and accent together).
    /// </summary>
    public sealed record PermuteStep(int[] Order) : RhythmTransformStep
    {
        public override string OpName => "permute";

        public override Rhythm Apply(Rhythm input, RhythmTransformContext context)
        {
            int n = input.Events.Count;
            if (Order == null || Order.Length != n)
                Fail($"The order must list every event index exactly once ({n} events, {Order?.Length ?? 0} entries).");

            var seen = new bool[n];
            foreach (int index in Order!)
            {
                if (index < 0 || index >= n || seen[index])
                    Fail($"The order must be a permutation of 0..{n - 1}; index {index} is out of range or repeated.");
                seen[index] = true;
            }

            var events = new RhythmEvent[n];
            for (int i = 0; i < n; i++)
                events[i] = input.Events[Order[i]];
            return new Rhythm(events, input.IsCyclic, input.LeadInPositions);
        }
    }

    /// <summary>
    /// A pseudo-random reordering drawn from the recipe's stored seed (Fisher–Yates
    /// over the deterministic stream): same recipe + same seed → the same
    /// permutation, always. Consumes the stream, so two of these in one pipeline give
    /// two different (but both reproducible) orders.
    /// </summary>
    public sealed record RandomPermuteStep : RhythmTransformStep
    {
        public override string OpName => "randomPermute";

        public override Rhythm Apply(Rhythm input, RhythmTransformContext context)
        {
            int n = input.Events.Count;
            if (n <= 1) return input;

            var events = CopyEvents(input);
            for (int i = n - 1; i > 0; i--)
            {
                int j = context.NextInt(i + 1);
                (events[i], events[j]) = (events[j], events[i]);
            }
            return new Rhythm(events, input.IsCyclic, input.LeadInPositions);
        }
    }

    // ── Density transforms ──

    /// <summary>
    /// Replace the event at <see cref="TargetIndex"/> with two or more events whose
    /// durations are <see cref="Parts"/> — each ≥ 1, summing exactly to the original
    /// duration, or the step fails. Attack density rises; total duration does not
    /// change. The first part keeps the original attack's accent; the parts after it
    /// are new, unaccented attacks.
    /// </summary>
    public sealed record SplitStep(int TargetIndex, int[] Parts) : RhythmTransformStep
    {
        public override string OpName => "split";

        public override Rhythm Apply(Rhythm input, RhythmTransformContext context)
        {
            if (TargetIndex < 0 || TargetIndex >= input.Events.Count)
                Fail($"Target index {TargetIndex} is outside the {input.Events.Count} events.");
            if (Parts == null || Parts.Length < 2)
                Fail("A split needs at least two parts.");
            if (Parts!.Any(p => p < 1))
                Fail("Every split part must be ≥ 1 position.");

            var target = input.Events[TargetIndex];
            if (Parts.Sum() != target.Duration)
                Fail($"The parts sum to {Parts.Sum()} but the event's duration is {target.Duration}.");

            var events = new List<RhythmEvent>(input.Events.Count + Parts.Length - 1);
            events.AddRange(input.Events.Take(TargetIndex));
            events.Add(new RhythmEvent(Parts[0], target.Accent));
            events.AddRange(Parts.Skip(1).Select(p => new RhythmEvent(p, 0)));
            events.AddRange(input.Events.Skip(TargetIndex + 1));
            return new Rhythm(events, input.IsCyclic, input.LeadInPositions);
        }
    }

    /// <summary>
    /// Replace <see cref="Count"/> adjacent events starting at
    /// <see cref="StartIndex"/> with one event whose duration is their sum. Attack
    /// density falls; total duration does not change. The merged event keeps the
    /// FIRST event's accent — that attack is the one that survives; the later attacks
    /// disappear into its duration.
    /// </summary>
    public sealed record MergeStep(int StartIndex, int Count) : RhythmTransformStep
    {
        public override string OpName => "merge";

        public override Rhythm Apply(Rhythm input, RhythmTransformContext context)
        {
            if (Count < 2)
                Fail("A merge needs at least two events.");
            if (StartIndex < 0 || StartIndex + Count > input.Events.Count)
                Fail($"Events {StartIndex}..{StartIndex + Count - 1} are outside the {input.Events.Count} events.");

            int sum = 0;
            for (int i = StartIndex; i < StartIndex + Count; i++)
                sum += input.Events[i].Duration;

            var events = new List<RhythmEvent>(input.Events.Count - Count + 1);
            events.AddRange(input.Events.Take(StartIndex));
            events.Add(new RhythmEvent(sum, input.Events[StartIndex].Accent));
            events.AddRange(input.Events.Skip(StartIndex + Count));
            return new Rhythm(events, input.IsCyclic, input.LeadInPositions);
        }
    }

    // ── Scaling transforms ──

    /// <summary>
    /// Multiply every duration by <see cref="Numerator"/>/<see cref="Denominator"/> —
    /// augmentation when the factor exceeds 1, diminution when below it. Every scaled
    /// duration must come out a whole positive count of positions or the step fails
    /// (positions stay integers; nothing is rounded).
    /// </summary>
    public sealed record ScaleStep(int Numerator, int Denominator = 1) : RhythmTransformStep
    {
        public override string OpName => "scale";

        public override Rhythm Apply(Rhythm input, RhythmTransformContext context)
        {
            var events = ScaleEvents(input.Events, _ => true, Numerator, Denominator);

            // A lead-in (metric displacement) is time like any other and scales with
            // the rhythm; it too must come out a whole count of positions.
            long lead = (long)input.LeadInPositions * Numerator;
            if (lead % Denominator != 0)
                Fail($"The lead-in of {input.LeadInPositions} positions × {Numerator}/{Denominator} " +
                     "is not a whole count of positions.");
            return new Rhythm(events, input.IsCyclic, (int)(lead / Denominator));
        }

        internal static RhythmEvent[] ScaleEvents(
            IReadOnlyList<RhythmEvent> source, Func<int, bool> select, int numerator, int denominator)
        {
            if (numerator < 1) Fail("The scale numerator must be ≥ 1.");
            if (denominator < 1) Fail("The scale denominator must be ≥ 1.");

            var events = new RhythmEvent[source.Count];
            for (int i = 0; i < source.Count; i++)
            {
                if (!select(i)) { events[i] = source[i]; continue; }
                long scaled = (long)source[i].Duration * numerator;
                if (scaled % denominator != 0)
                    Fail($"Duration {source[i].Duration} × {numerator}/{denominator} is not a whole count of positions.");
                events[i] = source[i] with { Duration = (int)(scaled / denominator) };
            }
            return events;
        }
    }

    /// <summary>
    /// Scale only selected events: those at the <see cref="Indices"/>, or every event
    /// whose duration equals <see cref="DurationEquals"/> (a duration class), or both
    /// selectors together (an event matching either is scaled). At least one selector
    /// must be given. Scaling itself follows the same whole-positions rule as
    /// <see cref="ScaleStep"/>.
    /// </summary>
    public sealed record ScaleSelectedStep(
        int Numerator, int Denominator = 1, int[]? Indices = null, int? DurationEquals = null) : RhythmTransformStep
    {
        public override string OpName => "scaleSelected";

        public override Rhythm Apply(Rhythm input, RhythmTransformContext context)
        {
            if ((Indices == null || Indices.Length == 0) && DurationEquals == null)
                Fail("Selective scaling needs a selector: event indices, a duration class, or both.");
            if (Indices != null && Indices.Any(i => i < 0 || i >= input.Events.Count))
                Fail($"An index is outside the {input.Events.Count} events.");

            var indexSet = Indices == null ? null : new HashSet<int>(Indices);
            bool Selected(int i) =>
                (indexSet != null && indexSet.Contains(i)) ||
                (DurationEquals != null && input.Events[i].Duration == DurationEquals.Value);

            var events = ScaleStep.ScaleEvents(input.Events, Selected, Numerator, Denominator);
            return new Rhythm(events, input.IsCyclic, input.LeadInPositions);
        }
    }

    // ── Length transforms ──

    /// <summary>
    /// Concatenate <see cref="Count"/> copies of the whole sequence: [3,2,1] repeated
    /// twice is [3,2,1,3,2,1]. Count 1 is the sequence unchanged.
    /// </summary>
    public sealed record RepeatStep(int Count) : RhythmTransformStep
    {
        public override string OpName => "repeat";

        public override Rhythm Apply(Rhythm input, RhythmTransformContext context)
        {
            if (Count < 1) Fail("The repeat count must be ≥ 1.");
            if (Count == 1 || input.Events.Count == 0) return input;

            var events = new List<RhythmEvent>(input.Events.Count * Count);
            for (int i = 0; i < Count; i++)
                events.AddRange(input.Events);
            return new Rhythm(events, input.IsCyclic, input.LeadInPositions);
        }
    }

    /// <summary>
    /// Append whole copies of the sequence until the total duration reaches at least
    /// <see cref="TargetDuration"/> positions (specification §8.6: repeat until a
    /// duration target is reached — a truncate step then cuts any excess). Fails on
    /// an empty input, which could never reach the target.
    /// </summary>
    public sealed record RepeatToDurationStep(int TargetDuration) : RhythmTransformStep
    {
        public override string OpName => "repeatToDuration";

        public override Rhythm Apply(Rhythm input, RhythmTransformContext context)
        {
            if (TargetDuration < 1) Fail("The target duration must be ≥ 1 position.");
            if (input.TotalDuration == 0) Fail("An empty rhythm cannot reach a duration target.");

            var events = new List<RhythmEvent>(input.Events);
            int total = input.OccupiedSpan; // the lead-in counts toward the target
            while (total < TargetDuration)
            {
                events.AddRange(input.Events);
                total += input.TotalDuration;
            }
            return new Rhythm(events, input.IsCyclic, input.LeadInPositions);
        }
    }

    /// <summary>
    /// Cut the sequence to at most <see cref="MaxEvents"/> events and/or at most
    /// <see cref="MaxDuration"/> total positions; at least one limit must be given.
    /// When an event would CROSS the duration limit, <see cref="Policy"/> decides:
    /// Reject fails the step (the default), ShortenFinalEvent trims that event so the
    /// total lands exactly on the limit, AllowOvershoot keeps it whole. A rhythm cut
    /// short no longer closes back onto its start, so a cut result is not cyclic.
    /// </summary>
    public sealed record TruncateStep(
        int? MaxEvents = null, int? MaxDuration = null,
        TruncationPolicy Policy = TruncationPolicy.Reject) : RhythmTransformStep
    {
        public override string OpName => "truncate";

        public override Rhythm Apply(Rhythm input, RhythmTransformContext context)
        {
            if (MaxEvents == null && MaxDuration == null)
                Fail("Truncation needs a limit: a maximum event count, a maximum duration, or both.");
            if (MaxEvents is < 1) Fail("The maximum event count must be ≥ 1.");
            if (MaxDuration is < 1) Fail("The maximum duration must be ≥ 1 position.");

            var events = new List<RhythmEvent>();
            int total = input.LeadInPositions; // the duration limit counts the occupied span
            bool cut = false;

            foreach (var e in input.Events)
            {
                if (MaxEvents != null && events.Count >= MaxEvents.Value) { cut = true; break; }

                if (MaxDuration != null && total + e.Duration > MaxDuration.Value)
                {
                    cut = true;
                    switch (Policy)
                    {
                        case TruncationPolicy.Reject:
                            Fail($"Event {events.Count} would cross the duration limit " +
                                 $"({total} + {e.Duration} > {MaxDuration.Value}) and the policy is Reject.");
                            break;
                        case TruncationPolicy.ShortenFinalEvent:
                            if (MaxDuration.Value - total >= 1)
                                events.Add(e with { Duration = MaxDuration.Value - total });
                            break;
                        case TruncationPolicy.AllowOvershoot:
                            events.Add(e);
                            break;
                    }
                    break;
                }

                events.Add(e);
                total += e.Duration;
                if (MaxDuration != null && total == MaxDuration.Value &&
                    events.Count < input.Events.Count)
                {
                    cut = true;
                    break;
                }
            }

            return cut ? new Rhythm(events, isCyclic: false, input.LeadInPositions) : input;
        }
    }

    /// <summary>
    /// Keep the contiguous run of <see cref="Count"/> events starting at
    /// <see cref="StartIndex"/>, dropping the rest. A partial selection no longer
    /// closes back onto its start, so it is not cyclic.
    /// </summary>
    public sealed record SubsequenceStep(int StartIndex, int Count) : RhythmTransformStep
    {
        public override string OpName => "subsequence";

        public override Rhythm Apply(Rhythm input, RhythmTransformContext context)
        {
            if (Count < 1) Fail("A subsequence needs at least one event.");
            if (StartIndex < 0 || StartIndex + Count > input.Events.Count)
                Fail($"Events {StartIndex}..{StartIndex + Count - 1} are outside the {input.Events.Count} events.");

            if (StartIndex == 0 && Count == input.Events.Count) return input;
            var events = input.Events.Skip(StartIndex).Take(Count);
            return new Rhythm(events, isCyclic: false, input.LeadInPositions);
        }
    }

    /// <summary>
    /// Keep only the events at the listed <see cref="Indices"/> (a selection mask,
    /// specification §8.7). The indices must be strictly increasing and in range —
    /// this selects, it does not reorder (a permute step reorders). A partial
    /// selection is not cyclic.
    /// </summary>
    public sealed record SelectEventsStep(int[] Indices) : RhythmTransformStep
    {
        public override string OpName => "selectEvents";

        public override Rhythm Apply(Rhythm input, RhythmTransformContext context)
        {
            if (Indices == null || Indices.Length == 0)
                Fail("The selection must name at least one event.");
            for (int i = 0; i < Indices!.Length; i++)
            {
                if (Indices[i] < 0 || Indices[i] >= input.Events.Count)
                    Fail($"Index {Indices[i]} is outside the {input.Events.Count} events.");
                if (i > 0 && Indices[i] <= Indices[i - 1])
                    Fail("The selection indices must be strictly increasing (selection does not reorder).");
            }

            if (Indices.Length == input.Events.Count) return input;
            var events = Indices.Select(i => input.Events[i]);
            return new Rhythm(events, isCyclic: false, input.LeadInPositions);
        }
    }

    /// <summary>
    /// Append the seed resultant of the recipe's clock set at <see cref="SourceIndex"/>
    /// (0-based into the recipe's source list) to the current sequence — the join of
    /// independently generated resultants (specification §9.1); alternation (§9.2) is
    /// several of these in a row. The join is cyclic only when both halves were.
    /// </summary>
    public sealed record ConcatenateStep(int SourceIndex) : RhythmTransformStep
    {
        public override string OpName => "concatenate";

        public override Rhythm Apply(Rhythm input, RhythmTransformContext context)
        {
            if (SourceIndex < 0 || SourceIndex >= context.SeedResultants.Count)
                Fail($"The recipe has {context.SeedResultants.Count} clock sets; there is no set {SourceIndex}.");

            var appended = context.SeedResultants[SourceIndex];
            if (appended.Events.Count == 0) return input;
            return new Rhythm(input.Events.Concat(appended.Events), input.IsCyclic && appended.IsCyclic, input.LeadInPositions);
        }
    }

    // ── Accent transforms (admitted to the table by D198) ──

    /// <summary>
    /// Set the whole accent layer from an explicit vector (specification §10.1): one
    /// value ≥ 0 per event, in order — exactly as many as there are events, or the
    /// step fails. Durations are untouched.
    /// </summary>
    public sealed record SetAccentsStep(int[] Accents) : RhythmTransformStep
    {
        public override string OpName => "setAccents";

        public override Rhythm Apply(Rhythm input, RhythmTransformContext context)
        {
            if (Accents == null || Accents.Length != input.Events.Count)
                Fail($"The accent vector must hold one value per event ({input.Events.Count} events, {Accents?.Length ?? 0} values).");
            if (Accents!.Any(a => a < 0))
                Fail("Accent values must be ≥ 0 (0 = unaccented).");

            var events = new RhythmEvent[input.Events.Count];
            for (int i = 0; i < events.Length; i++)
                events[i] = input.Events[i] with { Accent = Accents[i] };
            return new Rhythm(events, input.IsCyclic, input.LeadInPositions);
        }
    }

    /// <summary>
    /// The independent periodic accent cycle (specification §10.2): every
    /// <see cref="Period"/>-th ATTACK — counting attacks, not positions — takes
    /// accent <see cref="Level"/>, starting from attack <see cref="Phase"/>. Other
    /// events keep the accents they had; put a clearAccents step first for a clean
    /// layer. Durations are untouched.
    /// </summary>
    public sealed record AccentEveryStep(int Period, int Phase = 0, int Level = 1) : RhythmTransformStep
    {
        public override string OpName => "accentEvery";

        public override Rhythm Apply(Rhythm input, RhythmTransformContext context)
        {
            if (Period < 1) Fail("The accent period must be ≥ 1 attack.");
            if (Phase < 0) Fail("The accent phase must be ≥ 0.");
            if (Level < 0) Fail("The accent level must be ≥ 0.");

            var events = new RhythmEvent[input.Events.Count];
            for (int i = 0; i < events.Length; i++)
                events[i] = i % Period == Phase % Period
                    ? input.Events[i] with { Accent = Level }
                    : input.Events[i];
            return new Rhythm(events, input.IsCyclic, input.LeadInPositions);
        }
    }

    /// <summary>
    /// Rotate the accent layer alone (specification §10.4): each position takes the
    /// accent that sat <see cref="Offset"/> events later, wrapping around, while the
    /// durations stay put — the same durations under a shifted stress pattern.
    /// </summary>
    public sealed record RotateAccentsStep(int Offset) : RhythmTransformStep
    {
        public override string OpName => "rotateAccents";

        public override Rhythm Apply(Rhythm input, RhythmTransformContext context)
        {
            int n = input.Events.Count;
            int k = WrapOffset(Offset, n);
            if (n == 0 || k == 0) return input;

            var events = new RhythmEvent[n];
            for (int i = 0; i < n; i++)
                events[i] = input.Events[i] with { Accent = input.Events[(i + k) % n].Accent };
            return new Rhythm(events, input.IsCyclic, input.LeadInPositions);
        }
    }

    /// <summary>Set every accent to 0, leaving durations untouched — a clean layer for the accent steps to write on.</summary>
    public sealed record ClearAccentsStep : RhythmTransformStep
    {
        public override string OpName => "clearAccents";

        public override Rhythm Apply(Rhythm input, RhythmTransformContext context)
        {
            if (input.Events.All(e => e.Accent == 0)) return input;
            var events = input.Events.Select(e => e with { Accent = 0 });
            return new Rhythm(events, input.IsCyclic, input.LeadInPositions);
        }
    }

    // ── The classical-catalog steps (2026-08-23; the mapping document's phase 2) ──

    /// <summary>
    /// Metric displacement (classical catalog: Process.MetricDisplacement, and the
    /// Displace transformation kind): the whole rhythm moves <see cref="Offset"/>
    /// positions LATER against the grid, silence opening at the front — the events
    /// themselves are untouched; only <see cref="Rhythm.LeadInPositions"/> grows. This
    /// is the leading-rest reading D224 ruled for the anacrusis. A negative offset
    /// moves the rhythm back toward the grid start and fails if it would pass it.
    /// Distinct from <see cref="RotateStep"/>, which reorders the EVENTS cyclically
    /// and never opens silence.
    /// </summary>
    public sealed record DisplaceStep(int Offset) : RhythmTransformStep
    {
        public override string OpName => "displace";

        public override Rhythm Apply(Rhythm input, RhythmTransformContext context)
        {
            if (Offset == 0) return input;
            int lead = input.LeadInPositions + Offset;
            if (lead < 0)
                Fail($"Displacing by {Offset} would move the rhythm {-lead} positions before the grid start " +
                     $"(its lead-in is {input.LeadInPositions}).");
            return new Rhythm(input.Events, input.IsCyclic, lead);
        }
    }

    /// <summary>
    /// Palindrome construction (classical catalog: Process.NonRetrogradable): the
    /// rhythm followed by its own retrograde, so the result reads the same forward
    /// and backward. With <see cref="RepeatAxis"/> the final event is stated again as
    /// the reflection begins ([a,b,c] → a,b,c,c,b,a); without it the final event is
    /// the shared middle ([a,b,c] → a,b,c,b,a). Accents mirror with their events.
    /// </summary>
    public sealed record MirrorStep(bool RepeatAxis = false) : RhythmTransformStep
    {
        public override string OpName => "mirror";

        public override Rhythm Apply(Rhythm input, RhythmTransformContext context)
        {
            int n = input.Events.Count;
            if (n <= (RepeatAxis ? 0 : 1)) return input;

            var events = new List<RhythmEvent>(input.Events);
            for (int i = n - (RepeatAxis ? 1 : 2); i >= 0; i--)
                events.Add(input.Events[i]);
            return new Rhythm(events, input.IsCyclic, input.LeadInPositions);
        }
    }

    /// <summary>
    /// Syncopation as the tie across a beat (classical catalog: Process.Syncopation,
    /// TieAcrossBoundary): at each listed grid position, the event STARTING exactly
    /// there is merged into the event before it — the earlier attack is held through
    /// the beat, and the on-beat attack disappears into its length, the earlier
    /// event's accent surviving (as in <see cref="MergeStep"/>). A listed position
    /// where no event starts, or where the starting event is the first (nothing
    /// before it to hold), is left alone — that beat is already syncopated or silent;
    /// but if NO listed position ties anything, the step did none of its work and
    /// fails. Positions count from 0 and include the lead-in.
    /// </summary>
    public sealed record SyncopateStep(int[] Positions) : RhythmTransformStep
    {
        public override string OpName => "syncopate";

        public override Rhythm Apply(Rhythm input, RhythmTransformContext context)
        {
            if (Positions == null || Positions.Length == 0)
                Fail("Syncopate needs at least one grid position to tie across.");

            var events = new List<RhythmEvent>(input.Events);

            // Highest position first: merging at a position leaves every earlier
            // event's onset unchanged, so the remaining lookups stay valid.
            bool tied = false;
            foreach (int position in Positions!.Distinct().OrderByDescending(p => p))
            {
                int onset = input.LeadInPositions;
                int index = -1;
                for (int i = 0; i < events.Count; i++)
                {
                    if (onset == position) { index = i; break; }
                    if (onset > position) break;
                    onset += events[i].Duration;
                }
                if (index <= 0) continue; // nothing starts there, or nothing stands before it

                events[index - 1] = events[index - 1] with
                {
                    Duration = events[index - 1].Duration + events[index].Duration
                };
                events.RemoveAt(index);
                tied = true;
            }

            if (!tied)
                Fail("No listed position had an attack to tie into the event before it.");
            return new Rhythm(events, input.IsCyclic, input.LeadInPositions);
        }
    }

    /// <summary>
    /// Regrouping by position (classical catalog: Process.Hemiola, Process.CrossAccent,
    /// the Regroup transformation kind): every event whose ONSET falls on the lattice
    /// <see cref="Phase"/> + k·<see cref="GroupUnits"/> takes the accent
    /// <see cref="Level"/>; every other event keeps the accent it had. This accents by
    /// GRID POSITION where <see cref="AccentEveryStep"/> counts attacks — a hemiola is
    /// six units read 3+3 against a meter's 2+2+2, which only positions can say. The
    /// meter itself is untouched, as the catalog requires of a hemiola. Add a clear
    /// accents step first for a clean layer. Positions include the lead-in.
    /// </summary>
    public sealed record RegroupStep(int GroupUnits, int Phase = 0, int Level = 1) : RhythmTransformStep
    {
        public override string OpName => "regroup";

        public override Rhythm Apply(Rhythm input, RhythmTransformContext context)
        {
            if (GroupUnits < 1) Fail("The group length must be ≥ 1 position.");
            if (Level < 0) Fail("The accent level must be ≥ 0.");

            int phase = ((Phase % GroupUnits) + GroupUnits) % GroupUnits;
            var events = new RhythmEvent[input.Events.Count];
            int onset = input.LeadInPositions;
            for (int i = 0; i < input.Events.Count; i++)
            {
                bool onGroup = onset % GroupUnits == phase;
                events[i] = onGroup ? input.Events[i] with { Accent = Level } : input.Events[i];
                onset += input.Events[i].Duration;
            }
            return new Rhythm(events, input.IsCyclic, input.LeadInPositions);
        }
    }

    /// <summary>
    /// Phase rhythm, written out (classical catalog: Process.Phase): <see cref="Copies"/>
    /// statements of the rhythm end to end, each shifted <see cref="Increment"/> more
    /// grid positions than the last around its own cycle — copy r is the rhythm's onsets
    /// moved by r·increment modulo the cycle length (the occupied span, lead-in
    /// included). Where a shifted copy leaves silence before its first attack, the
    /// previous copy's final event is held through it; silence before the very first
    /// attack becomes the result's lead-in. Each attack keeps its accent through the
    /// shift. An increment of 0 is <see cref="RepeatStep"/>.
    /// </summary>
    public sealed record PhaseStep(int Increment, int Copies) : RhythmTransformStep
    {
        public override string OpName => "phase";

        public override Rhythm Apply(Rhythm input, RhythmTransformContext context)
        {
            if (Copies < 1) Fail("The copy count must be ≥ 1.");
            if (input.Events.Count == 0) Fail("An empty rhythm has nothing to phase.");

            int span = input.OccupiedSpan;

            // Absolute onset of every attack of every copy, each copy shifted within
            // its own span-long block.
            var attacks = new List<(int Position, int Accent)>();
            for (int copy = 0; copy < Copies; copy++)
            {
                int shift = (int)((((long)Increment * copy) % span + span) % span);
                int onset = input.LeadInPositions;
                foreach (var e in input.Events)
                {
                    attacks.Add((copy * span + (onset + shift) % span, e.Accent));
                    onset += e.Duration;
                }
            }
            attacks.Sort((a, b) => a.Position.CompareTo(b.Position));

            // Back to durations: each attack lasts to the next; the last closes the
            // final cycle, so the total occupied span is Copies × span exactly.
            var events = new RhythmEvent[attacks.Count];
            for (int i = 0; i < attacks.Count; i++)
            {
                int end = i + 1 < attacks.Count ? attacks[i + 1].Position : Copies * span;
                events[i] = new RhythmEvent(end - attacks[i].Position, attacks[i].Accent);
            }
            return new Rhythm(events, input.IsCyclic, attacks[0].Position);
        }
    }
}
