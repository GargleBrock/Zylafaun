using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// The struck-against-sustained pair gate (ISS-136, 2026-08-07). The measure-49
/// report: a bass syncope struck A3 one semitone under a held B-flat, entered
/// from a rest by an upward major seventh, and no judge ever saw the pair —
/// the bass (outer phase) was committed before the holding inner voice
/// existed, and a holder answers only at its own attack columns. These tests
/// pin the closed hole: in a solved piece, no free voice's attack may form a
/// species-table dissonance against another free voice's SUSTAINED tone, with
/// either tone the lowest sounding pitch, entered by leap or from a rest —
/// the entry treatments the grammar licenses nowhere.
/// </summary>
public class StruckAgainstSustainedTests
{
    // D final with the B-flat color of the reported piece: C D E F G A Bb.
    private static readonly ImmutableArray<int> DAeolianClasses =
        ImmutableArray.Create(0, 2, 4, 5, 7, 9, 10);

    private static ModeContext DAeolian() =>
        new(Finalis: 62, PitchClasses: DAeolianClasses, AllowFicta: false);

    private static SonorityPolicy CalmPolicy() =>
        new(Tension: _ => 0.0, TensionWithout: (_, _) => 0.0, Limit: 8.2);

    /// <summary>A toy given line: 480-chronon notes back to back. It is the
    /// SILENT SCAFFOLD here (the reported texture composed a paraphrase in the
    /// chant's register, so the free voices were judged against no sounding
    /// cantus — the configuration the hole needed).</summary>
    private static List<VoiceEvent> Scaffold(params int[] pitches) =>
        pitches.Select((p, i) => new VoiceEvent(i * 480L, 480L, p)).ToList();

    /// <summary>A chooser that plays a fixed script of shapes — pure, so the
    /// grid stays a function of its inputs (ruling C10-11). Under C27 2a it
    /// offers the scripted shape as the ONLY weighted candidate, so the
    /// engine's figure decision is forced to the script.</summary>
    private sealed class ScriptedChooser : IFloridShapeChooser
    {
        private readonly Func<int, GivenNoteRhythm> _shape;
        public ScriptedChooser(Func<int, GivenNoteRhythm> shape) => _shape = shape;
        public GivenNoteRhythm Choose(
            int givenIndex, int givenCount, bool isPhraseLast, bool isPhrasePenultimate,
            IReadOnlyList<GivenNoteRhythm> previous, long seed,
            long? givenLengthChronons = null,
            IReadOnlyList<long?>? previousLengthChronons = null,
            double? phrasePosition = null,
            int? handoffGapSlots = null,
            double? runIntentScale = null) => _shape(givenIndex);
        public IReadOnlyList<(GivenNoteRhythm Shape, int Weight)> WeightedShapes(
            int givenIndex, int givenCount, bool isPhraseLast, bool isPhrasePenultimate,
            IReadOnlyList<GivenNoteRhythm> previous,
            long? givenLengthChronons = null,
            IReadOnlyList<long?>? previousLengthChronons = null,
            double? phrasePosition = null,
            int? handoffGapSlots = null,
            double? runIntentScale = null)
            => new[] { (_shape(givenIndex), 1) };
    }

    private static readonly IFloridShapeChooser Semibreves =
        new ScriptedChooser(_ => GivenNoteRhythm.SingleNote);

    /// <summary>The reported bass rhythm: syncope shapes (a rest then the
    /// mid-note strike) at interior given notes, semibreves at the close.</summary>
    private static readonly IFloridShapeChooser SyncopeBass =
        new ScriptedChooser(g => g is 1 or 3 or 5
            ? GivenNoteRhythm.SuspensionAttack
            : GivenNoteRhythm.SingleNote);

    private static JointVoiceSearchRequest Request(long seed, Ambitus holderWindow)
    {
        var scaffold = Scaffold(62, 64, 65, 67, 65, 64, 64, 62);
        return new JointVoiceSearchRequest(
            new List<FixedVoiceSpec>
            {
                new("Cantus", scaffold, JudgePairwise: true, Sounding: false),
            },
            new[]
            {
                new FreeVoiceSlotSpec("Soprano", Above: true, StackIndex: 1,
                    new Ambitus(66, 80), SpeciesLevel.Florid, Semibreves),
                new FreeVoiceSlotSpec("Holder", Above: false, StackIndex: 1,
                    holderWindow, SpeciesLevel.Florid, Semibreves),
                new FreeVoiceSlotSpec("Bass", Above: false, StackIndex: 2,
                    new Ambitus(45, 57), SpeciesLevel.Florid, SyncopeBass),
            },
            new List<(ulong, ulong)> { (0UL, (ulong)(8 * 480)) },
            DAeolian(), RuleWeights.None, Seed: seed);
    }

    /// <summary>Every place a solved piece breaks the pinned invariant: an
    /// attack forming a species-table dissonance against another free voice's
    /// sustained tone (begun strictly earlier, still sounding), either tone the
    /// lowest sounding pitch at that instant, entered by leap (beyond a step)
    /// or from a rest.</summary>
    private static List<string> InvariantBreaches(IReadOnlyList<SolvedVoice> voices)
    {
        var judge = new GrammarParser(IntervalTables.Renaissance);
        var breaches = new List<string>();
        foreach (var attacker in voices)
        foreach (var holder in voices)
        {
            if (ReferenceEquals(attacker, holder)) continue;
            foreach (var attack in attacker.Events)
            {
                VoiceEvent? held = null;
                foreach (var e in holder.Events)
                    if (e.StartChronons < attack.StartChronons
                        && e.StartChronons + e.LengthChronons > attack.StartChronons)
                    { held = e; break; }
                if (held is not VoiceEvent h) continue;
                if (judge.ClassifyVertical(Math.Abs(attack.Pitch - h.Pitch))
                    != ConsonanceClass.Dissonance) continue;

                int lowest = voices
                    .SelectMany(v => v.Events)
                    .Where(e => e.StartChronons <= attack.StartChronons
                                && e.StartChronons + e.LengthChronons > attack.StartChronons)
                    .Min(e => e.Pitch);
                if (attack.Pitch != lowest && h.Pitch != lowest) continue;

                // The grammar's entry contract under ruling C26 (2026-08-07,
                // "silence is outside that rule"): a struck weak dissonance
                // defers only on a stepwise entry IN MOTION — the note must
                // abut its predecessor. A leap relation, a rest before the
                // strike, or no previous note at all is unlicensed.
                VoiceEvent? prev = null;
                foreach (var e in attacker.Events)
                    if (e.StartChronons < attack.StartChronons
                        && (prev is not VoiceEvent p || e.StartChronons > p.StartChronons))
                        prev = e;
                bool rested = prev is not VoiceEvent q
                    || q.StartChronons + q.LengthChronons < attack.StartChronons;
                bool leaped = prev is VoiceEvent r && Math.Abs(attack.Pitch - r.Pitch) > 2;
                if (rested || leaped)
                    breaches.Add(
                        $"{attacker.Slot.Name} strikes {attack.Pitch} at {attack.StartChronons} "
                        + $"against {holder.Slot.Name}'s sustained {h.Pitch} "
                        + $"({(rested ? "from a rest" : "by leap")})");
            }
        }
        return breaches;
    }

    [Fact]
    public void SyncopeStrikes_AgainstHeldTones_AreNeverUnlicensedDissonances()
    {
        // The reported texture: soprano and bass are the outer phase, the
        // holder between them the inner one — the bass's strikes are committed
        // before the holder exists, which is where the pair went unjudged.
        int solved = 0;
        var breaches = new List<string>();
        for (long seed = 1; seed <= 10; seed++)
        {
            var outcome = new JointVoiceSearchEngine(CalmPolicy())
                .Solve(Request(seed, holderWindow: new Ambitus(53, 60)));
            if (outcome is not JointVoiceSearchSuccess ok) continue;
            solved++;
            breaches.AddRange(InvariantBreaches(ok.Voices));
        }

        Assert.True(solved > 0, "no seed solved — the invariant was never exercised");
        Assert.Empty(breaches);
    }

    [Fact]
    public void HolderCorneredOntoBFlat_ForcesTheStandingBassAwayFromTheClash()
    {
        // The measure-49 shape at its sharpest available form: the holder's
        // window offers only A3, B-flat 3 and C4, so held B-flats stand
        // directly over the bass's syncope strikes — the pre-fix engine
        // happily stood A3 one semitone under a held B-flat, entered from a
        // rest by a leap. A dead end is an acceptable outcome for a given
        // seed (the window is deliberately narrow); a SOLVED piece breaking
        // the invariant is the defect.
        int solved = 0;
        var breaches = new List<string>();
        for (long seed = 1; seed <= 10; seed++)
        {
            var outcome = new JointVoiceSearchEngine(CalmPolicy())
                .Solve(Request(seed, holderWindow: new Ambitus(56, 60)));
            if (outcome is not JointVoiceSearchSuccess ok) continue;
            solved++;
            breaches.AddRange(InvariantBreaches(ok.Voices));
        }

        Assert.Empty(breaches);
        // Not a hard musical claim — only that the scenario is exercised at
        // all. If every seed dead-ends the assertion above proved nothing.
        Assert.True(solved > 0, "no seed solved the narrow-holder scenario");
    }
}
