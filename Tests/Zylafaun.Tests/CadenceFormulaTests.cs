using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.Imitation;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C188 and its amendments (2026-12-13; on a switch, 0 as shipped): at a cadence one
/// formula is drawn for the three lower voices from the style's library, with its
/// arrangement, and each voice's notes are fixed at the formula's moments; the voice that
/// rises is drawn by its place. The planner and the pass alone.
/// </summary>
public class CadenceFormulaTests
{
    private const long W = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    private static ModeContext DDorian() =>
        new(Finalis: 62, PitchClasses: ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11), AllowFicta: true);

    private static FreeVoiceSlotSpec Voice(string name, bool above, int lo, int hi) =>
        new(name, Above: above, StackIndex: 1, new Ambitus(lo, hi),
            SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null));

    /// <summary>Four generated voices: 0 the highest, 3 the lowest.</summary>
    private static FreeVoiceSlotSpec[] FourVoices() => new[]
    {
        Voice("Soprano", true, 60, 79), Voice("Alto", true, 55, 74), Voice("Tenor", true, 48, 67), Voice("Bass", false, 40, 60),
    };

    /// <summary>A silent frame of whole bars, <paramref name="phrases"/> phrases of four bars,
    /// each closing on D.</summary>
    private static (List<VoiceEvent> Cf, List<(ulong, ulong)> Phrases) Frame(int phrases = 2)
    {
        var cf = new List<VoiceEvent>();
        var spans = new List<(ulong, ulong)>();
        for (int p = 0; p < phrases; p++)
        {
            long at = p * 4 * W;
            cf.Add(new(at, W, 62));
            cf.Add(new(at + W, W, 62));
            cf.Add(new(at + 2 * W, W, 46));
            cf.Add(new(at + 3 * W, W, 62));
            spans.Add(((ulong)at, (ulong)(at + 4 * W)));
        }
        return (cf, spans);
    }

    private static CadenceExperiments On(double share = 1, double thirdRaised = 0.25,
        IReadOnlyList<CadenceFormulaLibrary>? libraries = null) => new(
        SuspensionCadencesOnOtherDegrees: true, RisingVoiceClosesInItsOwnRange: true,
        CadenceFormulaShare: share, CadenceFormulaThirdRaisedShare: thirdRaised, CadenceFormulaLibraries: libraries);

    private static IReadOnlyList<CadencePlanEntry> Phrases(
        (List<VoiceEvent> Cf, List<(ulong, ulong)> Phrases) frame, CadenceExperiments? experiments, long seed) =>
        CadencePlanner.Plan(frame.Cf, frame.Phrases, FourVoices(), DDorian(),
            CadencePlannerOptions.PracticeDefault, seed: seed, cantusSounds: false, experiments: experiments);

    private static (IReadOnlyList<CadencePlanEntry> Plans, CadenceFormulaPlanner.Tally Tally) WithFormulas(
        (List<VoiceEvent> Cf, List<(ulong, ulong)> Phrases) frame, CadenceExperiments experiments, long seed,
        IReadOnlyList<ImitationPlanEntry>? imitation = null, bool places = true)
    {
        var plans = Phrases(frame, experiments, seed);
        return CadenceFormulaPlanner.Plan(plans, frame.Cf, frame.Phrases, FourVoices(), DDorian(),
            new CadenceFormulaPlanner.Options(experiments.CadenceFormulaShare,
                experiments.CadenceFormulaLibraries ?? PalestrinaCadenceFormulas.Libraries,
                experiments.CadenceFormulaThirdRaisedShare,
                RisingVoicePlaceShares: places ? PalestrinaCadenceFormulas.RisingVoicePlaceShares : null),
            imitation, null, seed);
    }

    private static int Pc(int pitch) => ((pitch % 12) + 12) % 12;

    /// <summary>The degree of a pitch above the goal's note as a formula names it.</summary>
    private static int Degree(int pitch, int goal) => Pc(pitch - goal) switch
    {
        0 => 1, 2 => 2, 3 or 4 => 3, 5 => 4, 7 => 5, 8 or 9 => 6, 11 => 7, var other => 20 + other,
    };

    // ── The values as shipped ─────────────────────────────────────────────────

    [Fact]
    public void AsShipped_NoFormulaIsDrawn()
    {
        var shipped = new CadenceProfile();
        Assert.Equal(0.0, shipped.CadenceFormulaShare);
        Assert.Equal(0.25, shipped.CadenceFormulaThirdRaisedShare);
        Assert.Null(shipped.FormulaLibraries);
        var switches = shipped.ExperimentSwitches();
        Assert.Equal(0.0, switches.CadenceFormulaShare);
        Assert.Same(PalestrinaCadenceFormulas.Libraries, switches.CadenceFormulaLibraries);

        var frame = Frame();
        var plans = Phrases(frame, On(share: 0), seed: 3);
        var (after, tally) = CadenceFormulaPlanner.Plan(plans, frame.Cf, frame.Phrases, FourVoices(), DDorian(),
            new CadenceFormulaPlanner.Options(0, PalestrinaCadenceFormulas.Libraries), null, null, 3);
        Assert.Same(plans, after);
        Assert.Equal(0, tally.Planned);
    }

    [Fact]
    public void PalestrinasFirstLibrary_HoldsTwelveFormulas_EachWithItsArrangementsCounts()
    {
        var library = PalestrinaCadenceFormulas.RisesFromASharpenedNoteAllFour;
        Assert.Equal(CadenceFormulaKind.RisesFromASharpenedNote, library.Kind);
        Assert.Equal(CadenceFormulaVoices.AllFour, library.Voices);
        Assert.Equal(12, library.Formulas.Count);
        Assert.Equal(1333, library.Formulas.Sum(f => f.Weight));
        Assert.All(library.Formulas, f =>
        {
            Assert.Equal(2, f.Others.Count);
            Assert.Equal(1, f.Lowest.Arrival);
            Assert.Contains(f.Lowest.Under, new[] { 2, 5 });
            // A formula's weight as shipped is the sum of its arrangements' counts.
            Assert.Equal(f.Weight, f.Arrangements.Sum(a => a.Count));
        });
        // A fourth held over the arrival falls to the third.
        Assert.All(library.Formulas.SelectMany(f => f.Others).Where(l => l.Held),
            l => Assert.Equal((4, 4, 3), (l.Under, l.Arrival, l.Fall)));
        Assert.Equal(1.0, PalestrinaCadenceFormulas.RisingVoicePlaceShares.Sum(), 3);
    }

    // ── A formula at a cadence inside the piece ───────────────────────────────

    [Fact]
    public void InsideThePiece_TheThreeLowerVoicesTakeOneFormulaOfTheLibrary()
    {
        var library = PalestrinaCadenceFormulas.RisesFromASharpenedNoteAllFour;
        int planned = 0;
        for (long seed = 1; seed <= 40; seed++)
        {
            var frame = Frame();
            var (plans, tally) = WithFormulas(frame, On(), seed);
            if (tally.Planned == 0) continue;
            planned++;
            var entry = plans.Single(e => e.Phrase == 0);
            var rising = entry.Voices.Single(v => v.Role == CadenceRole.Cantizans);
            int last = rising.Pins.Last(p => p.ClosingTone).GivenIndex, penult = last - 1;
            int goal = rising.Pins.Last(p => p.ClosingTone).Pitch;
            int sharp = rising.Pins.Last(p => !p.ClosingTone && p.GivenIndex == penult).Pitch;
            Assert.Equal(goal - 1, sharp);
            Assert.Equal(4, entry.Voices.Select(v => v.Slot).Distinct().Count());

            // The lowest voice: one note fixed under the sharpened note, one at the arrival.
            // Each of the two other voices (seventh amendment): no note fixed and no rhythm
            // prescribed in the two bars; two tones required of it, the first while the
            // sharpened note sounds, the second at the arrival.
            long arrivalAt = frame.Cf[last].StartChronons;
            (int Under, int Arrival) Line(int slot)
            {
                var part = entry.Voices.Single(v => v.Slot == slot);
                if (slot == 3)
                {
                    var under = part.Pins.Single(p => p.GivenIndex == penult);
                    var arrival = part.Pins.Single(p => p.GivenIndex == last);
                    Assert.True(arrival.ClosingTone);
                    Assert.Null(part.RequiredTones);
                    return (Degree(under.Pitch, goal), Degree(arrival.Pitch, goal));
                }
                Assert.DoesNotContain(part.Pins, p => p.GivenIndex == penult || p.GivenIndex == last);
                Assert.DoesNotContain(part.Shapes, s => s.GivenIndex == penult || s.GivenIndex == last);
                var tones = part.RequiredTones!;
                // The first sounds through the second half of the sharpened note's bar at least,
                // and ends at the arrival.
                Assert.True(tones[0].StartChronons <= arrivalAt - W / 2);
                Assert.True(tones[0].StartChronons >= arrivalAt - W);
                Assert.Equal(arrivalAt, tones[0].EndChronons);
                Assert.Equal(arrivalAt, tones[1].StartChronons);
                Assert.False(tones[0].MayBeHeldInto);
                // Tenth amendment. A held fourth: three tones; the fourth, then the note it falls
                // to for the arrival's first minim, into which the fourth may be held, then that
                // note again. It is read as the formula names it: 4 at the arrival.
                if (tones.Count == 3)
                {
                    Assert.True(tones[1].MayBeHeldInto);
                    Assert.Equal(W / 2, tones[1].EndChronons - tones[1].StartChronons);
                    Assert.Equal(tones[1].Pitch, tones[2].Pitch);
                    Assert.Equal((arrivalAt + W / 2, arrivalAt + W), (tones[2].StartChronons, tones[2].EndChronons));
                    Assert.InRange(tones[0].Pitch - tones[1].Pitch, 1, 2);
                    // The fourth is asked in an octave from which the voice can fall: its bound
                    // lies no lower than a note of the fall's name.
                    Assert.True(tones[0].Above > tones[1].Above);
                    Assert.True(tones[0].Pitch > tones[0].Above);
                    return (Degree(tones[0].Pitch, goal), Degree(tones[0].Pitch, goal));
                }
                Assert.Equal(2, tones.Count);
                // A line that stays on its note may be marked to be held over the arrival, for a
                // minim or to the end of the arrival's bar; every other arrival is a minim's stretch.
                if (tones[1].MayBeHeldInto)
                {
                    Assert.Equal(tones[0].Pitch, tones[1].Pitch);
                    Assert.Contains(tones[1].EndChronons - arrivalAt, new[] { W / 2, W });
                }
                else Assert.Equal(W / 2, tones[1].EndChronons - tones[1].StartChronons);
                // No arrival lies further than a fifth from the note before it.
                Assert.InRange(tones[1].Pitch - tones[0].Pitch, -7, 7);
                return (Degree(tones[0].Pitch, goal), Degree(tones[1].Pitch, goal));
            }
            var lowest = Line(3);
            var others = new[] { 0, 1, 2 }.Where(s => s != rising.Slot).Select(Line)
                .OrderBy(l => l.Under).ThenBy(l => l.Arrival).ToList();
            Assert.Contains(library.Formulas, f =>
                (f.Lowest.Under, f.Lowest.Arrival) == lowest
                && f.Others.Select(l => (l.Under, l.Arrival)).OrderBy(l => l.Under).ThenBy(l => l.Arrival).SequenceEqual(others));

            // The lowest voice is the lowest under the sharpened note, and every note lies in its voice's range.
            var voices = FourVoices();
            foreach (var part in entry.Voices.Where(v => v.Slot != rising.Slot))
            {
                foreach (var pin in part.Pins.Where(p => p.GivenIndex == penult || p.GivenIndex == last))
                    Assert.InRange(pin.Pitch, voices[part.Slot].Window.Lowest, voices[part.Slot].Window.Highest);
                foreach (var tone in part.RequiredTones ?? System.Array.Empty<RequiredTone>())
                    Assert.InRange(tone.Pitch, voices[part.Slot].Window.Lowest, voices[part.Slot].Window.Highest);
            }
            int lowUnder = entry.Voices.Single(v => v.Slot == 3).Pins.Single(p => p.GivenIndex == penult).Pitch;
            Assert.All(entry.Voices.Where(v => v.Slot != 3).Select(v =>
                    v.RequiredTones is { Count: > 0 } required ? required[0].Pitch : v.Pins.Last(p => p.GivenIndex == penult).Pitch),
                pitch => Assert.True(pitch > lowUnder));
        }
        Assert.True(planned >= 30, $"a formula was planned for {planned} of 40 seeds");
    }

    [Fact]
    public void ThePiecesLastCadence_IsLeftAsItWas()
    {
        for (long seed = 1; seed <= 12; seed++)
        {
            var frame = Frame();
            var experiments = On();
            var before = Phrases(frame, experiments, seed);
            var (after, tally) = CadenceFormulaPlanner.Plan(before, frame.Cf, frame.Phrases, FourVoices(), DDorian(),
                new CadenceFormulaPlanner.Options(1, PalestrinaCadenceFormulas.Libraries), null, null, seed);
            // The last phrase's plan is the same object: nothing of it was rewritten.
            Assert.Same(before.Single(e => e.Phrase == 1), after.Single(e => e.Phrase == 1));
            Assert.True(tally.PieceEnd <= 1);
        }
    }

    [Fact]
    public void TheThird_IsTheScalesOwn_AndIsRaisedAtTheStylesShare()
    {
        // On D in the Dorian scale the scale's own third is F (minor); raised, F sharp.
        int withThird = 0;
        for (long seed = 1; seed <= 60; seed++)
        {
            var frame = Frame();
            var natural = WithFormulas(frame, On(thirdRaised: 0), seed).Plans.Single(e => e.Phrase == 0);
            var raised = WithFormulas(frame, On(thirdRaised: 1), seed).Plans.Single(e => e.Phrase == 0);
            var close = natural.Voices.Single(v => v.Role == CadenceRole.Cantizans).Pins.Last(p => p.ClosingTone);
            int goal = close.Pitch;
            long arrivalAt = frame.Cf[close.GivenIndex].StartChronons;
            // The tones at the arrival and after it: the fixed closing notes, and the tones
            // required of the two other voices from the arrival on.
            List<int> Thirds(CadencePlanEntry entry) => entry.Voices
                .SelectMany(v => v.Pins.Where(p => p.ClosingTone).Select(p => p.Pitch)
                    .Concat((v.RequiredTones ?? System.Array.Empty<RequiredTone>())
                        .Where(t => t.StartChronons >= arrivalAt).Select(t => t.Pitch)))
                .Where(pitch => Pc(pitch - goal) is 3 or 4).ToList();
            var thirdsNatural = Thirds(natural);
            var thirdsRaised = Thirds(raised);
            Assert.All(thirdsNatural, pitch => Assert.Equal(3, Pc(pitch - goal)));
            Assert.All(thirdsRaised, pitch => Assert.Equal(4, Pc(pitch - goal)));
            if (thirdsRaised.Count > 0) withThird++;
        }
        Assert.True(withThird >= 15, $"{withThird} of 60 cadences hold a third");
    }

    [Fact]
    public void AVoiceThatAnotherPlanHolds_TakesNoFormula()
    {
        var frame = Frame();
        // The bass sings a soggetto's entry in the bar of the arrival (bar 3 of phrase 0).
        var entry = new ImitationEntry(Slot: 3, PreStatement: false, BreathTones: System.Array.Empty<BreathTone>(),
            EntryGivenIndex: 3, Shapes: new[] { new PlannedShape(3, GivenNoteRhythm.SingleNote) },
            Pins: new[] { new PlannedPitch(3, 0, 50) });
        var point = new ImitationPlanEntry(Phrase: 0, FirstGivenIndex: 3, Entries: new[] { entry });
        int held = 0, cadences = 0;
        for (long seed = 1; seed <= 20; seed++)
        {
            var (plans, tally) = WithFormulas(frame, On(), seed, new[] { point });
            cadences += tally.Cadences;
            held += tally.AVoiceHeld;
            Assert.Equal(0, tally.Planned);
            // No voice was given a part of a formula (no tone is required of any).
            Assert.DoesNotContain(plans.Single(e => e.Phrase == 0).Voices, v => v.RequiredTones is { Count: > 0 });
        }
        Assert.True(held > 0, $"{held} of {cadences} cadences were held");
    }

    // ── The draw ──────────────────────────────────────────────────────────────

    [Fact]
    public void AFormulaOfWeightNought_IsNeverDrawn_AndTheOthersAreDrawnByTheirCounts()
    {
        var shipped = PalestrinaCadenceFormulas.RisesFromASharpenedNoteAllFour;
        // Only the second formula keeps its weight.
        var one = shipped with
        {
            Formulas = shipped.Formulas.Select((f, i) => i == 1 ? f : f with { Weight = 0 }).ToList(),
        };
        int planned = 0;
        for (long seed = 1; seed <= 40; seed++)
        {
            var (_, tally) = WithFormulas(Frame(), On(libraries: new[] { one }), seed);
            planned += tally.Planned;
            for (int f = 0; f < tally.ByFormula.Count; f++)
                if (f != 1) Assert.Equal(0, tally.ByFormula[f]);
        }
        Assert.True(planned > 0);
    }

    [Fact]
    public void AFormulaWithNoCountedArrangement_IsTakenInEveryWayThatFits()
    {
        // A formula the user added: lowest voice 5 to 1, one voice 2 to 1, one voice 5 to 5.
        var added = new CadenceFormula(10, new CadenceFormulaLine(5, 1),
            new[] { new CadenceFormulaLine(2, 1), new CadenceFormulaLine(5, 5) },
            System.Array.Empty<CadenceFormulaArrangement>());
        var library = new CadenceFormulaLibrary(CadenceFormulaKind.RisesFromASharpenedNote, CadenceFormulaVoices.AllFour, new[] { added });
        int planned = 0;
        for (long seed = 1; seed <= 40; seed++)
            planned += WithFormulas(Frame(), On(libraries: new[] { library }), seed).Tally.Planned;
        Assert.True(planned >= 20, $"planned at {planned} of 40 seeds");
    }

    // ── The voice that rises ──────────────────────────────────────────────────

    [Fact]
    public void WithTheFormulasOn_TheRisingVoiceIsDrawnByItsPlace()
    {
        var places = new int[3];
        int planned = 0, moved = 0;
        for (long seed = 1; seed <= 400; seed++)
        {
            var (plans, tally) = WithFormulas(Frame(), On(), seed);
            if (tally.Planned == 0) continue;
            planned++;
            moved += tally.RisingVoiceMoved;
            var rising = plans.Single(e => e.Phrase == 0).Voices.Single(v => v.Role == CadenceRole.Cantizans);
            places[rising.Slot]++;
            // Its notes lie in the range of the voice that sings them.
            var voices = FourVoices();
            Assert.All(rising.Pins, p => Assert.InRange(p.Pitch, voices[rising.Slot].Window.Lowest, voices[rising.Slot].Window.Highest));
        }
        // Palestrina: the highest 39.8%, between the two others 33.2%, below them 27.0%.
        Assert.True(planned >= 380, $"{planned} cadences given a formula");
        Assert.True(moved > 0);
        Assert.InRange(places[0] / (double)planned, 0.33, 0.47);
        Assert.InRange(places[1] / (double)planned, 0.26, 0.40);
        Assert.InRange(places[2] / (double)planned, 0.20, 0.34);
    }

    [Fact]
    public void WithNoSharesForItsPlace_TheRisingVoiceStaysTheOneThePlanNames()
    {
        for (long seed = 1; seed <= 40; seed++)
        {
            var (plans, tally) = WithFormulas(Frame(), On(), seed, places: false);
            Assert.Equal(0, tally.RisingVoiceMoved);
            var rising = plans.Single(e => e.Phrase == 0).Voices.FirstOrDefault(v => v.Role == CadenceRole.Cantizans);
            if (rising is not null) Assert.Equal(0, rising.Slot);
        }
    }
}
