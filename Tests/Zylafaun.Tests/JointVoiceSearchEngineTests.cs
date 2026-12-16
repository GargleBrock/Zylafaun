using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// The joint-voice-search backtracking engine (RULINGS C9, ISS-119 cause 1). All
/// tests drive the engine directly with STUB sonority policies (plain
/// delegates), so nothing here touches the harmonic-analyzer's static tables.
/// </summary>
public class JointVoiceSearchEngineTests
{
    private static readonly ImmutableArray<int> WhiteKeys =
        ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11);

    private static ModeContext DDorian() =>
        new(Finalis: 62, PitchClasses: WhiteKeys, AllowFicta: true);

    /// <summary>A 16-note D-dorian cantus in two 8-note phrases, 480 chronons a note.</summary>
    private static List<VoiceEvent> Cantus()
    {
        int[] pitches = { 62, 64, 65, 67, 65, 64, 62, 62, 65, 67, 69, 67, 65, 64, 62, 62 };
        return pitches.Select((p, i) => new VoiceEvent(i * 480L, 480L, p)).ToList();
    }

    private static IReadOnlyList<(ulong, ulong)> TwoPhrases() =>
        new List<(ulong, ulong)> { (0UL, 8 * 480UL), (8 * 480UL, 16 * 480UL) };

    /// <summary>A sonority policy that never refuses (tension always zero).</summary>
    private static SonorityPolicy CalmPolicy() =>
        new(Tension: _ => 0.0, TensionWithout: (_, _) => 0.0, Limit: 8.2);

    private static JointVoiceSearchRequest Request(
        IReadOnlyList<FreeVoiceSlotSpec> slots,
        IReadOnlyList<FixedVoiceSpec>? fixedVoices = null,
        long seed = 12345,
        RuleWeights? weights = null)
        => new(
            fixedVoices ?? new List<FixedVoiceSpec> { new("Cantus", Cantus(), JudgePairwise: true) },
            slots, TwoPhrases(), DDorian(), weights ?? RuleWeights.None, seed);

    private static List<FreeVoiceSlotSpec> TwoAboveSlots(int sopranoShift = 0) => new()
    {
        new("Free voice 1 (above)", Above: true, StackIndex: 1, new Ambitus(60, 76)),
        new("Free voice 2 (above)", Above: true, StackIndex: 2,
            new Ambitus(72 + sopranoShift, 88 + sopranoShift)),
    };

    [Fact]
    public void SameSeed_ProducesIdenticalOutput()
    {
        var a = new JointVoiceSearchEngine(CalmPolicy()).Solve(Request(TwoAboveSlots()));
        var b = new JointVoiceSearchEngine(CalmPolicy()).Solve(Request(TwoAboveSlots()));

        var sa = Assert.IsType<JointVoiceSearchSuccess>(a);
        var sb = Assert.IsType<JointVoiceSearchSuccess>(b);
        for (int v = 0; v < sa.Voices.Count; v++)
            Assert.Equal(
                sa.Voices[v].Events.Select(e => e.Pitch),
                sb.Voices[v].Events.Select(e => e.Pitch));
    }

    [Fact]
    public void StepBudgetExhausted_OnTheTailPhase_CanBeResumed_ToTheSameOutputAsOneLongerRun()
    {
        // ISS-141 Phase 2 (C30): a single-voice request's own phase is always
        // the tail (nothing follows it), so a low ceiling reliably exhausts
        // there and Resume() should be offered.
        var slots = new List<FreeVoiceSlotSpec>
        {
            new("Free voice 1 (above)", Above: true, StackIndex: 1, new Ambitus(60, 76)),
        };
        var request = Request(slots);

        var engine = new JointVoiceSearchEngine(CalmPolicy(), new EngineLimits(MaxSteps: 3));
        var stopped = engine.Solve(request);
        var dead = Assert.IsType<JointVoiceSearchDeadEnd>(stopped);
        Assert.Equal(DeadEndCause.StepBudgetExhausted, dead.Cause);
        Assert.True(engine.CanResume);

        var resumed = engine.Resume(raisedMaxSteps: 10_000);
        var success = Assert.IsType<JointVoiceSearchSuccess>(resumed);
        Assert.False(engine.CanResume); // consumed on success

        // A single uninterrupted run at the FINAL ceiling reaches the same
        // decisions — resuming changes only WHEN the loop is allowed to stop,
        // never what it chooses (ruling A4: the raised ceiling is a recorded
        // number, not a clock).
        var straightThrough = new JointVoiceSearchEngine(CalmPolicy(), new EngineLimits(MaxSteps: 10_000))
            .Solve(Request(slots));
        var straightSuccess = Assert.IsType<JointVoiceSearchSuccess>(straightThrough);
        Assert.Equal(
            straightSuccess.Voices[0].Events.Select(e => (e.StartChronons, e.Pitch)),
            success.Voices[0].Events.Select(e => (e.StartChronons, e.Pitch)));
    }

    [Fact]
    public void Resume_WithoutAPriorStepBudgetDeadEnd_Throws()
    {
        var engine = new JointVoiceSearchEngine(CalmPolicy());
        Assert.False(engine.CanResume);
        Assert.Throws<InvalidOperationException>(() => engine.Resume(10_000));
    }

    [Fact]
    public void Solves_FillingEveryOnset_InsideEachWindow()
    {
        var result = new JointVoiceSearchEngine(CalmPolicy()).Solve(Request(TwoAboveSlots()));
        var success = Assert.IsType<JointVoiceSearchSuccess>(result);

        Assert.Equal(2, success.Voices.Count);
        foreach (var voice in success.Voices)
        {
            Assert.Equal(16, voice.Events.Count);
            foreach (var e in voice.Events)
                Assert.InRange(e.Pitch, voice.Slot.Window.Lowest, voice.Slot.Window.Highest);
        }
    }

    [Fact]
    public void DissonanceAgainstTheLowestVoice_OnlyAsAHeldSuspension()
    {
        // The categorical gate (C9-16): a strong-position dissonance against
        // the lowest-sounding voice survives only as a licensed device — in
        // 1:1 writing, a HELD pitch struck dissonant. Anything struck fresh
        // must be consonant with the lowest voice.
        var result = new JointVoiceSearchEngine(CalmPolicy()).Solve(Request(TwoAboveSlots()));
        var success = Assert.IsType<JointVoiceSearchSuccess>(result);
        var cf = Cantus();

        foreach (var voice in success.Voices)
        {
            for (int o = 0; o < voice.Events.Count; o++)
            {
                int lowest = Math.Min(cf[o].Pitch, success.Voices.Min(v => v.Events[o].Pitch));
                int pitch = voice.Events[o].Pitch;
                if (pitch == lowest) continue;
                bool dissonant = IntervalTables.Renaissance.Classify(pitch - lowest)
                                 == ConsonanceClass.Dissonance;
                if (!dissonant) continue;
                Assert.True(o > 0 && voice.Events[o - 1].Pitch == pitch,
                    $"{voice.Slot.Name}: fresh dissonance {pitch} over {lowest} at onset {o}");
            }
        }
    }

    [Fact]
    public void CumulativeConstraint_TheBassIsGatedAgainstTheComposedSoprano()
    {
        // C9-4: the soprano, composed first, joins the constraint set of the
        // bass composed after it. The bass sits below the cantus, so at its
        // placement every pair is a vs-lowest pair — including the pair with
        // the ALREADY-COMPOSED soprano. The gate therefore forbids the bass
        // from striking a fresh dissonance against the soprano's line: any
        // soprano/bass dissonance can only be a held (suspension) bass note.
        var slots = new List<FreeVoiceSlotSpec>
        {
            new("Free voice 1 (above)", Above: true, StackIndex: 1, new Ambitus(72, 88)),
            new("Free voice 1 (below)", Above: false, StackIndex: 1, new Ambitus(44, 58)),
        };
        var result = new JointVoiceSearchEngine(CalmPolicy())
            .Solve(Request(slots, weights: RuleWeights.AllMax()));
        var success = Assert.IsType<JointVoiceSearchSuccess>(result);

        var soprano = success.Voices[0].Events;
        var bass = success.Voices[1].Events;
        Assert.Equal(16, soprano.Count);
        Assert.Equal(16, bass.Count);
        for (int o = 0; o < 16; o++)
        {
            bool dissonant = IntervalTables.Renaissance.Classify(
                soprano[o].Pitch - bass[o].Pitch) == ConsonanceClass.Dissonance;
            if (!dissonant) continue;
            Assert.True(o > 0 && bass[o].Pitch == bass[o - 1].Pitch,
                $"fresh soprano/bass dissonance at onset {o} — the composed soprano did not constrain the bass");
        }
    }

    [Fact]
    public void UnconcentratedOverLimitTension_EverywhereIsADeadEnd()
    {
        // Every sonority far over the limit with the excess spread across all
        // tones (leave-one-out never rescues it): no column can complete —
        // the search exhausts and reports the ruled dead-end record.
        var hostile = new SonorityPolicy(
            Tension: _ => 999.0, TensionWithout: (_, _) => 999.0, Limit: 8.2);
        var result = new JointVoiceSearchEngine(hostile).Solve(Request(TwoAboveSlots()));

        var dead = Assert.IsType<JointVoiceSearchDeadEnd>(result);
        Assert.Contains(dead.VoiceName, TwoAboveSlots().Select(s => s.Name));
        Assert.True(dead.Diagnostics.RefusalCounts.ContainsKey("sonority-unresolvable"));
    }

    [Fact]
    public void ConcentratedExcess_RequiresTheCulpritToResolveDownByStep()
    {
        // Ruling C9-20: a sonority containing pitch 77 measures over the
        // limit, and the 77 carries the whole excess (leave-one-out rescues
        // it). The engine may still place 77 — but only where the promise is
        // keepable: never on a phrase-final onset, and wherever it sounds, the
        // voice's NEXT note steps down (76 or 75). Only the 72..88 window
        // (the soprano slot) can reach 77.
        var policy = new SonorityPolicy(
            Tension: pitches => pitches.IndexOf(77) >= 0 ? 20.0 : 0.0,
            TensionWithout: (pitches, k) =>
            {
                for (int i = 0; i < pitches.Length; i++)
                    if (i != k && pitches[i] == 77) return 20.0;
                return 0.0;
            },
            Limit: 8.2);

        var result = new JointVoiceSearchEngine(policy).Solve(Request(TwoAboveSlots()));
        var success = Assert.IsType<JointVoiceSearchSuccess>(result);
        foreach (var voice in success.Voices)
        {
            var pitches = voice.Events.Select(e => e.Pitch).ToList();
            for (int o = 0; o < pitches.Count; o++)
            {
                if (pitches[o] != 77) continue;
                Assert.True(o != 7 && o != 15,
                    $"77 on the phrase-final onset {o} — its resolution promise is unkeepable there");
                Assert.True(pitches[o + 1] is 76 or 75,
                    $"77 at onset {o} was not resolved down by step (next = {pitches[o + 1]})");
            }
        }
    }

    [Fact]
    public void Drone_IsExemptFromPairLegality_ButAJudgedVoiceIsNot()
    {
        // C9-27: a constant cantus on the final with a deep pedal at 51. The
        // free voice's only pitch, 74, is an octave over the cantus (always
        // consonant) but dissonant — 23 semitones, a compound major seventh —
        // against the pedal. Exempt (JudgePairwise false), the pair grammar's
        // reference is the cantus and the solve succeeds; judged, the pedal is
        // the lowest reference and the search dies at the first onset.
        var constantCantus = Enumerable.Range(0, 8)
            .Select(i => new VoiceEvent(i * 480L, 480L, 62)).ToList();
        List<FixedVoiceSpec> FixedWith(bool judgeDrone) => new()
        {
            new("Cantus", constantCantus, JudgePairwise: true),
            new("Drone", new List<VoiceEvent> { new(0L, 8 * 480L, 51) }, judgeDrone),
        };
        var slots = new List<FreeVoiceSlotSpec>
        {
            new("Free voice 1 (above)", true, 1, new Ambitus(74, 74)),
        };
        JointVoiceSearchRequest With(bool judgeDrone) => new(
            FixedWith(judgeDrone), slots,
            new List<(ulong, ulong)> { (0UL, 8 * 480UL) },
            DDorian(), RuleWeights.None, Seed: 12345);

        var exempt = new JointVoiceSearchEngine(CalmPolicy()).Solve(With(judgeDrone: false));
        Assert.IsType<JointVoiceSearchSuccess>(exempt);

        var judged = new JointVoiceSearchEngine(CalmPolicy()).Solve(With(judgeDrone: true));
        Assert.IsType<JointVoiceSearchDeadEnd>(judged);
    }

    // ── C9-30/31 (2026-07-28): the automatic outer-rebuild ladder ────────────

    /// <summary>A policy under which onset 9 can never complete: any sonority
    /// containing 67 is far over the limit with the 67 carrying the whole
    /// excess. Where the CANTUS sounds the 67 and steps DOWN next (onsets 3
    /// and 11), the attribution test accepts it — the promise is already
    /// kept in the given line. At onset 9 the cantus sounds 67 and RISES to
    /// 69 next, so the culprit can never resolve and every candidate there
    /// is refused ("sonority-fixed-unresolved"). A free-voice 67 survives
    /// only by taking its own down-step obligation.</summary>
    private static SonorityPolicy Poisoned67Policy() => new(
        Tension: pitches => pitches.IndexOf(67) >= 0 ? 999.0 : 0.0,
        TensionWithout: (pitches, k) =>
        {
            for (int i = 0; i < pitches.Length; i++)
                if (i != k && pitches[i] == 67) return 999.0;
            return 0.0;
        },
        Limit: 8.2);

    [Fact]
    public void HostileRun_SpendsTheWholeLadder_LinearThenRebuilds()
    {
        // Everything refused: the linear soprano attempt dies at once, then
        // each interleaved rebuild of the outer voices dies too. The trace
        // shows the ladder in order — the first phase with one voice (linear),
        // every later one naming BOTH outer voices (MaxOuterBuildAttempts − 1
        // rebuilds). Under ruling C10-12 as first ruled the negotiation rung
        // stood between them and this count was 5; the C10-12 amendment
        // (2026-08-02) pulled the rung from deployment.
        var hostile = new SonorityPolicy(
            Tension: _ => 999.0, TensionWithout: (_, _) => 999.0, Limit: 8.2);
        var slots = new List<FreeVoiceSlotSpec>
        {
            new("Free voice 1 (above)", Above: true, StackIndex: 1, new Ambitus(72, 88)),
            new("Free voice 1 (below)", Above: false, StackIndex: 1, new Ambitus(44, 58)),
        };
        var recorder = new SearchTraceRecorder();
        var result = new JointVoiceSearchEngine(hostile, recorder: recorder).Solve(Request(slots));

        Assert.IsType<JointVoiceSearchDeadEnd>(result);
        var phases = recorder.Events.OfType<PhaseStartedTraceEvent>().ToList();
        Assert.Equal(4, phases.Count); // 1 linear + 3 rebuilds (C10-12 amendment)
        Assert.Single(phases[0].VoiceNames);
        for (int i = 1; i < phases.Count; i++)
            Assert.Equal(2, phases[i].VoiceNames.Count);
    }

    // FallbackLadder_TraceStaysBalanced_ForwardAndBackward moved to
    // RetiredFeatures/SearchReplay/Tests with the SearchReplayModel it
    // exercises (D140) — the trace-balance fact it pinned is a consumer-side
    // fact, meaningless without the model that replays the events.

    [Fact]
    public void PhraseWorkBudget_FailsTheAttemptEarly_WithTheNewCause()
    {
        // Onset 9 (phrase 2) can never complete, so the search churns inside
        // phrase 2. With a small per-phrase budget the attempt is failed after
        // that many placements instead of grinding to the step or visit caps,
        // and the whole run — all rebuild attempts included — stays far under
        // the old exhaustive cost.
        var slots = new List<FreeVoiceSlotSpec>
        {
            new("Free voice 1 (above)", Above: true, StackIndex: 1, new Ambitus(63, 89)),
        };
        var limits = new EngineLimits(MaxPlacementsPerPhrase: 20);
        var result = new JointVoiceSearchEngine(Poisoned67Policy(), limits).Solve(Request(slots));

        var dead = Assert.IsType<JointVoiceSearchDeadEnd>(result);
        Assert.Equal(DeadEndCause.PhraseWorkBudgetExhausted, dead.Cause);
        Assert.True(dead.Diagnostics.StepsUsed < 500,
            $"expected an early phrase failure, but the run used {dead.Diagnostics.StepsUsed} steps");
    }

    [Fact]
    public void PhraseWorkBudget_GrowsWithThePhrasesLength_PastTheLimitsLength()
    {
        // C135 first amendment (2026-11-21): the same churning phrase, its
        // allowance set for a phrase of a quarter of its length, is allowed four
        // times the work before the attempt is failed; with the length 0 every
        // phrase has the same allowance, as before the amendment.
        var slots = new List<FreeVoiceSlotSpec>
        {
            new("Free voice 1 (above)", Above: true, StackIndex: 1, new Ambitus(63, 89)),
        };
        double phraseBars = 8 * 480.0 / Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        var flat = new JointVoiceSearchEngine(Poisoned67Policy(),
            new EngineLimits(MaxPlacementsPerPhrase: 20, PlacementsPerPhraseUpToBars: 0)).Solve(Request(slots));
        var grown = new JointVoiceSearchEngine(Poisoned67Policy(),
            new EngineLimits(MaxPlacementsPerPhrase: 20, PlacementsPerPhraseUpToBars: phraseBars / 4)).Solve(Request(slots));

        var flatDead = Assert.IsType<JointVoiceSearchDeadEnd>(flat);
        var grownDead = Assert.IsType<JointVoiceSearchDeadEnd>(grown);
        Assert.Equal(DeadEndCause.PhraseWorkBudgetExhausted, flatDead.Cause);
        Assert.Equal(DeadEndCause.PhraseWorkBudgetExhausted, grownDead.Cause);
        Assert.True(grownDead.Diagnostics.StepsUsed > 2 * flatDead.Diagnostics.StepsUsed,
            $"the longer allowance used {grownDead.Diagnostics.StepsUsed} steps against {flatDead.Diagnostics.StepsUsed}");
    }

    [Theory]
    [InlineData(47.0, 10.0, 4.7)]
    [InlineData(10.0, 10.0, 1.0)]
    [InlineData(6.0, 10.0, 1.0)]
    [InlineData(47.0, 0.0, 1.0)]
    public void PhraseLengthAllowanceFactor_IsTheLengthOverTheLimitsLength_NeverBelowOne(
        double bars, double upToBars, double expected)
    {
        ulong whole = Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        ulong start = 3 * whole;
        ulong end = start + (ulong)(bars * whole);
        Assert.Equal(expected, JointVoiceSearchEngine.PhraseLengthAllowanceFactor(start, end, upToBars), 9);
    }

    [Fact]
    public void EngineLimits_AllowAPhraseOfUpToTenBarsTheSameWork()
        => Assert.Equal(10.0, new EngineLimits().PlacementsPerPhraseUpToBars);

    [Fact]
    public void ExhaustedDecisionPoints_WidenTheirCandidateLists_OnLaterArrivals()
    {
        // While the search churns against the unfillable onset 9, the onsets
        // before it exhaust their first 12-candidate lists and are re-arrived
        // at; the adaptive widening must then offer them more than 12. The
        // window is wide enough that more than 12 pitches pass the gates —
        // since the C14.6 mode-ban, out-of-mode pitches are refused outright,
        // so the window reaches higher to keep the DIATONIC pool over 12.
        var slots = new List<FreeVoiceSlotSpec>
        {
            new("Free voice 1 (above)", Above: true, StackIndex: 1, new Ambitus(63, 108)),
        };
        var recorder = new SearchTraceRecorder();
        new JointVoiceSearchEngine(Poisoned67Policy(), recorder: recorder).Solve(Request(slots));

        int widest = recorder.Events.OfType<DecisionPreparedTraceEvent>()
            .Max(d => d.CandidatePitches.Count);
        Assert.True(widest > 12,
            $"no decision ever offered more than 12 candidates (widest {widest})");
    }

    [Fact]
    public void FailingRuns_AreDeterministic_AcrossTheWholeRebuildLadder()
    {
        var slots = new List<FreeVoiceSlotSpec>
        {
            new("Free voice 1 (above)", Above: true, StackIndex: 1, new Ambitus(63, 89)),
        };
        var recA = new SearchTraceRecorder();
        var recB = new SearchTraceRecorder();
        var a = new JointVoiceSearchEngine(Poisoned67Policy(), recorder: recA).Solve(Request(slots));
        var b = new JointVoiceSearchEngine(Poisoned67Policy(), recorder: recB).Solve(Request(slots));

        var da = Assert.IsType<JointVoiceSearchDeadEnd>(a);
        var db = Assert.IsType<JointVoiceSearchDeadEnd>(b);
        Assert.Equal(da.OnsetIndex, db.OnsetIndex);
        Assert.Equal(da.Cause, db.Cause);
        Assert.Equal(recA.Events.Count, recB.Events.Count);
    }

    [Fact]
    public void OuterVoices_AreCompletedBeforeTheInnerPhaseStarts()
    {
        // C9-32: with soprano, bass, and an inner voice all free, the inner
        // phase must not start until both outer phases have committed.
        var slots = new List<FreeVoiceSlotSpec>
        {
            new("Free voice 1 (above)", Above: true, StackIndex: 1, new Ambitus(64, 74)),
            new("Free voice 2 (above)", Above: true, StackIndex: 2, new Ambitus(74, 88)),
            new("Free voice 1 (below)", Above: false, StackIndex: 1, new Ambitus(44, 58)),
        };
        var recorder = new SearchTraceRecorder();
        var result = new JointVoiceSearchEngine(CalmPolicy(), recorder: recorder).Solve(Request(slots));
        Assert.IsType<JointVoiceSearchSuccess>(result);

        var sequence = recorder.Events
            .Where(e => e is PhaseStartedTraceEvent or PhaseCommittedTraceEvent).ToList();
        // soprano started+committed, bass started+committed, inner started+committed
        Assert.Equal(6, sequence.Count);
        var innerStart = Assert.IsType<PhaseStartedTraceEvent>(sequence[4]);
        Assert.Contains("Free voice 1 (above)", innerStart.VoiceNames);
        Assert.IsType<PhaseCommittedTraceEvent>(sequence[1]);
        Assert.IsType<PhaseCommittedTraceEvent>(sequence[3]);
    }

    // ── The time governor (ruling C43, 2026-08-12) ──────────────────────────

    [Fact]
    public void TimeGovernor_DeclinedGrant_EndsTheRunAsTimeAllotmentDeclined()
    {
        // A zero allotment is spent before the first placement, so the first
        // checkpoint asks at once; the declined grant ends the run with the
        // C43 cause instead of grinding to any step budget.
        var governor = new SearchTimeGovernor(TimeSpan.Zero, _ => false);
        var result = new JointVoiceSearchEngine(CalmPolicy(), timeGovernor: governor)
            .Solve(Request(TwoAboveSlots()));

        var dead = Assert.IsType<JointVoiceSearchDeadEnd>(result);
        Assert.Equal(DeadEndCause.TimeAllotmentDeclined, dead.Cause);
    }

    [Fact]
    public void TimeGovernor_GrantedTime_NeverChangesTheOutput()
    {
        // Ruling A4 under C43: the governor can only END a run, never steer
        // it — a run granted all the time it asks for is identical to an
        // ungoverned run of the same seed. The zero allotment makes every
        // placement ask, the worst case.
        var governed = new JointVoiceSearchEngine(
                CalmPolicy(), timeGovernor: new SearchTimeGovernor(TimeSpan.Zero, _ => true))
            .Solve(Request(TwoAboveSlots()));
        var ungoverned = new JointVoiceSearchEngine(CalmPolicy())
            .Solve(Request(TwoAboveSlots()));

        var a = Assert.IsType<JointVoiceSearchSuccess>(governed);
        var b = Assert.IsType<JointVoiceSearchSuccess>(ungoverned);
        for (int v = 0; v < a.Voices.Count; v++)
            Assert.Equal(
                a.Voices[v].Events.Select(e => (e.StartChronons, e.Pitch)),
                b.Voices[v].Events.Select(e => (e.StartChronons, e.Pitch)));
    }

    [Fact]
    public void TimeGovernor_CountsTheSearchsTimeOnly_NotTheTimeBeforeItBegins_NorTheTimeOfTheQuestion()
    {
        // 2026-12-09, his audit of seed 2028: the questions put to him before the search
        // began took 56 of the 60 seconds, and the time box came 4 seconds after his last
        // answer. The clock starts at the search's first decision and stands still while
        // the owner is asked.
        int asks = 0;
        var governor = new SearchTimeGovernor(TimeSpan.FromMilliseconds(300), _ =>
        {
            asks++;
            System.Threading.Thread.Sleep(1000);    // the owner reads the question
            return true;
        });
        System.Threading.Thread.Sleep(400);         // questions before the search begins
        Assert.Equal(TimeSpan.Zero, governor.Elapsed);
        Assert.True(governor.ShouldContinue());     // the first decision starts the clock
        Assert.Equal(0, asks);
        Assert.True(governor.Elapsed < TimeSpan.FromMilliseconds(300));

        System.Threading.Thread.Sleep(350);         // the search works past its allotment
        for (int i = 0; i < 64; i++) Assert.True(governor.ShouldContinue());
        Assert.Equal(1, asks);
        // The second of the question is not counted: the next allotment (to
        // 600 milliseconds of search) is not yet spent, so nothing more is asked.
        Assert.True(governor.Elapsed < TimeSpan.FromMilliseconds(600), $"elapsed {governor.Elapsed.TotalMilliseconds:0} ms");
        for (int i = 0; i < 64; i++) Assert.True(governor.ShouldContinue());
        Assert.Equal(1, asks);
    }

    [Fact]
    public void TimeGovernor_ARefusalLatches_AndNeverAsksAgain()
    {
        // Once the owner says stop, every later checkpoint of the same run —
        // including the engine's internal rebuild attempts — stops without a
        // second question.
        int asks = 0;
        var governor = new SearchTimeGovernor(TimeSpan.Zero, _ => { asks++; return false; });

        Assert.False(governor.ShouldContinue());
        Assert.False(governor.ShouldContinue());
        Assert.False(governor.ShouldContinue());
        Assert.Equal(1, asks);
    }

    [Fact]
    public void TimeGovernor_EachGrant_ExtendsTheAllotmentByTheGrantSize()
    {
        // A generous first allotment is never spent inside this test, so the
        // callback must not be consulted at all — the ask happens only when
        // the allotment is actually exhausted.
        int asks = 0;
        var governor = new SearchTimeGovernor(
            TimeSpan.FromMinutes(10), _ => { asks++; return true; });

        Assert.True(governor.ShouldContinue());
        Assert.True(governor.ShouldContinue());
        Assert.Equal(0, asks);
    }

    // ── The high-note law (ruling C58, 2026-08-19) ──────────────────────────

    [Fact]
    public void HighNoteLaw_RefusesOnlyTheUpwardLeapFromAnAccentedCrotchet()
    {
        // M10 (the palestrina tree's melodic-figure analysis): the upward
        // leap from an accented crotchet is 0.07% of accented crotchets,
        // 37:1 against the unaccented rate; the downward control barely
        // moves. The gate refuses exactly that case and nothing else.
        const MelodicValueClass Crotchet = MelodicValueClass.Semiminim;

        Assert.True(AccentedCrotchetLeapBan.Bans(3, Crotchet, true));    // minor third up
        Assert.True(AccentedCrotchetLeapBan.Bans(5, Crotchet, true));    // fourth up
        Assert.True(AccentedCrotchetLeapBan.Bans(12, Crotchet, true));   // octave up

        Assert.False(AccentedCrotchetLeapBan.Bans(2, Crotchet, true));   // step up passes
        Assert.False(AccentedCrotchetLeapBan.Bans(0, Crotchet, true));   // repetition passes
        Assert.False(AccentedCrotchetLeapBan.Bans(-3, Crotchet, true));  // downward leap passes
        Assert.False(AccentedCrotchetLeapBan.Bans(5, Crotchet, false));  // unaccented crotchet passes
        Assert.False(AccentedCrotchetLeapBan.Bans(5, MelodicValueClass.Minim, true));   // minim passes
        Assert.False(AccentedCrotchetLeapBan.Bans(5, MelodicValueClass.Unknown, true)); // no duration = no charge
    }
}
