using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Xunit.Abstractions;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.Imitation;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Styles;
using Manner = Zylafaun.Services.Generators.Counterpoint.Imitation.PieceOpening.Manner;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C204 thirty-first amendment (2027-01-01): how many voices begin a piece of Gesualdo's, and
/// when the others come in.
/// </summary>
public class PieceOpeningTests
{
    private readonly ITestOutputHelper _output;
    public PieceOpeningTests(ITestOutputHelper output) => _output = output;

    private const long Bar = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;
    private const double Crotchet = Bar / 4.0;

    private static readonly FreeVoiceSlotSpec[] Voices =
    {
        new("Free voice 1 (above)", Above: true, StackIndex: 2, new Ambitus(65, 79), SpeciesLevel.Florid),
        new("Free voice 2 (above)", Above: true, StackIndex: 1, new Ambitus(58, 72), SpeciesLevel.Florid),
        new("Free voice 1 (below)", Above: false, StackIndex: 1, new Ambitus(41, 55), SpeciesLevel.Florid),
        new("Composed cantus", Above: true, StackIndex: 0, new Ambitus(53, 67), SpeciesLevel.Florid),
    };

    private static ImitationProfile Gesualdos => StyleSettingsPresets.ShippedFor(StyleLibrary.Gesualdo)!.ImitationProfile!;

    // ── The shares ────────────────────────────────────────────────────────────

    [Fact]
    public void OnlyGesualdoShipsTheShares()
    {
        var names = new[] { "OneVoiceBeginsThePieceShare", "TwoVoicesBeginThePieceShare", "ThreeVoicesBeginThePieceShare", "AllVoicesBeginThePieceShare" };
        foreach (string style in NoStyleChangesAnotherTests.StylesWithValues().Select(s => (string)s[0]))
        {
            var shares = names.Select(n => StyleLibrary.Current.ValuesOf(style).Where(v => v.Path == "ImitationProfile/" + n)
                .Select(v => Convert.ToDouble(v.Shipped)).DefaultIfEmpty(0).Single()).ToArray();
            Assert.Equal(style == StyleLibrary.Gesualdo ? new[] { 0.5, 0.06, 0.17, 0.27 } : new double[4], shares);
        }
        Assert.All(Enumerable.Range(1, 200), s => Assert.Null(PieceOpening.Drawn(s, PalestrinaCorpusProfiles.Imitation, Voices, slow: true)));
    }

    /// <summary>Drawn for four thousand pieces: the number of voices that begin, the place of the voice that
    /// begins alone, and the time until the second comes in, as counted in the madrigals.</summary>
    [Fact]
    public void ThePiecesAreDrawnAsTheMadrigalsBegin()
    {
        var drawn = Enumerable.Range(1, 4000).Select(s => PieceOpening.Drawn(s, Gesualdos, Voices, slow: true)!).ToList();
        double Share(Func<PieceOpening.Places, bool> of, IReadOnlyCollection<PieceOpening.Places>? among = null) => (among ?? drawn).Count(of) / (double)(among ?? drawn).Count;
        Assert.InRange(Share(p => p.Manner == Manner.OneVoiceAlone), 0.47, 0.53);
        Assert.InRange(Share(p => p.Manner == Manner.TwoVoices), 0.045, 0.075);
        Assert.InRange(Share(p => p.Manner == Manner.ThreeVoices), 0.15, 0.19);
        Assert.InRange(Share(p => p.Manner == Manner.AllVoices), 0.25, 0.29);
        Assert.All(drawn, p => Assert.Equal((p.Together, 4 - p.Together), (p.Manner == Manner.AllVoices ? 4 : (int)p.Manner, p.Minims.Count)));
        Assert.All(drawn.Where(p => p.Minims.Count > 0), p => Assert.True(p.Minims[0] >= 1 && p.Minims.Zip(p.Minims.Skip(1)).All(t => t.First <= t.Second)));

        var alone = drawn.Where(p => p.Manner == Manner.OneVoiceAlone).ToList();
        Assert.InRange(Share(p => p.FirstVoice == 0, alone), 0.24, 0.30);   // the highest
        Assert.InRange(Share(p => p.FirstVoice == 2, alone), 0.15, 0.21);   // the lowest
        Assert.InRange(Share(p => p.Minims[0] == 1, alone), 0.47, 0.54);    // after two crotchets

        // A section sung at half the note values has twice as many minims for the same time.
        for (int s = 1; s <= 50; s++)
            Assert.Equal(drawn[s - 1].Minims.Select(m => 2 * m), PieceOpening.Drawn(s, Gesualdos, Voices, slow: false)!.Minims);
    }

    // ── The first notes ───────────────────────────────────────────────────────

    private static readonly ModeContext Dorian = new(62, System.Collections.Immutable.ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11));

    /// <summary>C204 thirty-second amendment: the lowest voice's first note at the style's weights, the final
    /// (D) foremost; where voices begin together, all three notes of one triad, its root in the lowest.</summary>
    [Fact]
    public void TheFirstNotesAreDrawnAtTheWeights_AndVoicesThatBeginTogetherSingOneTriad()
    {
        var drawn = Enumerable.Range(1, 4000).Select(s => PieceOpening.Drawn(s, Gesualdos, Voices, slow: true, Dorian)!).ToList();
        var list = Gesualdos.VoicesFirstNoteWeights.LowestVoiceComingInLater;
        Assert.InRange(drawn.Count(p => p.FirstNotes!.Later[2] == 2) / 4000.0, list[0] / (double)list.Sum() - 0.03, list[0] / (double)list.Sum() + 0.03);
        foreach (var piece in drawn.Where(p => p.Manner == Manner.AllVoices))
        {
            var notes = piece.FirstNotes!.Beginning;
            int root = notes[2]!.Value;
            Assert.Equal(new[] { true, true }, new[] { notes.Any(n => (n - root + 12) % 12 is 3 or 4), notes.Any(n => (n - root + 12) % 12 == 7) });
            Assert.All(notes, n => Assert.Contains((n!.Value - root + 12) % 12, new[] { 0, 3, 4, 7 }));
        }
        // A style without the weights draws none; neither does a mode without seven degrees.
        Assert.Null(PieceOpening.Drawn(1, Gesualdos with { VoicesFirstNoteWeights = PalestrinaCorpusProfiles.Imitation.VoicesFirstNoteWeights }, Voices, slow: true, Dorian)!.FirstNotes);
        Assert.Null(PieceOpening.Drawn(1, Gesualdos, Voices, slow: true)!.FirstNotes);
    }

    /// <summary>Of B natural and B flat, both in the mode, the first notes are drawn on the natural.</summary>
    [Fact]
    public void OfADegreeWithTwoForms_TheFirstNotesTakeTheHigher()
    {
        var phrygian = new ModeContext(64, System.Collections.Immutable.ImmutableArray.Create(0, 2, 4, 5, 7, 9, 10, 11));
        var drawn = Enumerable.Range(1, 500).Select(s => PieceOpening.Drawn(s, Gesualdos, Voices, slow: true, phrygian)!.FirstNotes!).ToList();
        Assert.Contains(drawn, n => n.Later[0] == 11);
        Assert.DoesNotContain(drawn, n => n.Later.Concat(n.Beginning).Contains(10));
    }

    // ── The plans ─────────────────────────────────────────────────────────────

    private static readonly List<VoiceEvent> Line = Enumerable.Range(0, 20).Select(g => new VoiceEvent(g * Bar, Bar, 60)).ToList();
    private static readonly (ulong Start, ulong End)[] Sections = { (0, (ulong)(10 * Bar)), ((ulong)(10 * Bar), (ulong)(20 * Bar)) };

    /// <summary>The cadence of the first section: a tone of the voice in its last bar but one and its last.</summary>
    private static CadenceVoicePlan InTheCadence(int slot) => new(slot, CadenceRole.Cantizans, CadenceDevice.None,
        new[] { new PlannedShape(8, GivenNoteRhythm.SingleNote), new PlannedShape(9, GivenNoteRhythm.SingleNote) },
        new[] { new PlannedPitch(8, 0, 59), new PlannedPitch(9, 0, 60) });

    private static ImitationEntry Statement(int slot, int bar, bool atMiddle = false, int restMinims = -1, bool reachesBack = false) =>
        new(slot, false, Array.Empty<BreathTone>(), bar, new[] { new PlannedShape(bar, atMiddle ? GivenNoteRhythm.RestThenNote : GivenNoteRhythm.SingleNote) },
            new[] { new PlannedPitch(bar, 0, 62) }, restMinims, atMiddle, RestReachesBeforeThePoint: reachesBack);

    private static PieceOpening.Result Opened(PieceOpening.Places places, params ImitationPlanEntry[] points) => PieceOpening.WithItsSilences(
        Line, Sections, Voices, new[] { new CadencePlanEntry(0, CadenceGrade.Full, 60, new[] { InTheCadence(0), InTheCadence(1), InTheCadence(2) }) },
        points, null, null, places, seed: 5);

    [Fact]
    public void TheVoicesThatDoNotBegin_AreSilentUntilTheirPlaces()
    {
        var opened = Opened(new PieceOpening.Places(Manner.OneVoiceAlone, 1, FirstVoice: 2, new[] { 1, 4, 7 }));
        Assert.Equal(0, opened.Tally.Waits[2]);
        Assert.Equal(new[] { 0, 1, 4, 7 }, opened.Tally.Waits.OrderBy(w => w));
        var silences = opened.CadencePlans![^1];
        Assert.True(silences.LineEnding);
        foreach (int slot in new[] { 0, 1, 3 })
        {
            var voice = silences.Voices.Single(v => v.Slot == slot);
            int wait = opened.Tally.Waits[slot];
            Assert.Equal(Enumerable.Range(0, wait / 2), voice.RestGiven ?? Array.Empty<int>());
            Assert.Equal(wait % 2 == 1 ? new[] { new PlannedShape(wait / 2, GivenNoteRhythm.RestThenNote) } : Array.Empty<PlannedShape>(), voice.Shapes);
        }
    }

    /// <summary>A voice of the cadence sings a bar at the least before it; the voice that has no part in it may be
    /// silent through the whole section, and is the one that waits so long.</summary>
    [Fact]
    public void TheLongestSilenceGoesToTheVoiceThatHasNoPartInTheCadence()
    {
        var opened = Opened(new PieceOpening.Places(Manner.ThreeVoices, 3, -1, new[] { 18 }));
        Assert.Equal(new[] { 0, 0, 0, 18 }, opened.Tally.Waits);
        opened = Opened(new PieceOpening.Places(Manner.TwoVoices, 2, -1, new[] { 18, 30 }));
        Assert.Equal(20, opened.Tally.Waits[3]);
        Assert.Equal(new[] { 0, 0, 14 }, opened.Tally.Waits.Take(3).OrderBy(w => w));
    }

    [Fact]
    public void AVoiceThatStatesTheSoggetto_IsLeftWhereThePlannerPutIt()
    {
        var point = new ImitationPlanEntry(0, 0, new[] { Statement(1, 0), Statement(0, 2, atMiddle: true) });
        var opened = Opened(new PieceOpening.Places(Manner.OneVoiceAlone, 1, FirstVoice: 2, new[] { 2, 5, 6 }), point);
        Assert.True(opened.Tally.LedByThePoint);
        Assert.Equal((5, 0), (opened.Tally.Waits[0], opened.Tally.Waits[1]));
        Assert.Equal(new[] { 2, 6 }, new[] { opened.Tally.Waits[2], opened.Tally.Waits[3] }.OrderBy(w => w));
        Assert.DoesNotContain(opened.CadencePlans![^1].Voices, v => v.Slot < 2);
    }

    /// <summary>A rest before an entry of the second section reached back to the piece's first bar, so that a
    /// voice that was to begin the piece was silent through its first section.</summary>
    [Fact]
    public void NoRestBeforeALaterEntry_ReachesBackIntoAVoicesFirstBars()
    {
        var later = new ImitationPlanEntry(1, 10, new[] { Statement(0, 11, restMinims: 24, reachesBack: true), Statement(3, 13, restMinims: 4, reachesBack: true) });
        var opened = Opened(new PieceOpening.Places(Manner.AllVoices, 4, -1, Array.Empty<int>()), later);
        var entries = opened.ImitationPlans!.Single().Entries;
        Assert.Equal(3, entries[0].RestFromGivenIndex(10));
        Assert.Same(later.Entries[1], entries[1]);
        Assert.Equal(1, opened.Tally.RestsShortened);
    }

    // ── The piece ─────────────────────────────────────────────────────────────

    /// <summary>Three Dorian pieces, drawn to begin with one voice, with three and with all: each voice of the finished
    /// piece begins when it was planned to, two crotchets to a minim of the plan, as these pieces begin slow.</summary>
    [Fact]
    public void TheVoicesOfAFinishedPieceBeginAsPlanned()
    {
        var pieces = SideBySide.Compose(SeedsOfThePieces, seed =>
        {
            PieceOpening.Tally? tally = null;
            MultiVoiceComposer.ProbePieceOpening = t => tally = t;
            try
            {
                var agent = CounterpointStyleAgentDefinition.CreateNew("Opening test agent",
                    new List<TextureUnitEntry> { new("cf-free-above-below", 1.0, FreeVoicesAbove: 2, FreeVoicesBelow: 1) }) with
                {
                    RealizationManner = "StyleApproximation",
                    DissonanceMethodId = StyleSettingsPresets.For(StyleLibrary.Gesualdo)!.DissonanceMethodId,
                    StyleLabel = StyleLibrary.Gesualdo, StyleYear = 1600, UsesStylePresets = true,
                    PlanSettings = CounterpointPlanSettings.Values.PracticeDefault with { WritingTechnique = WritingTechnique.ByLengthPitchTogether },
                };
                var result = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), new CounterpointRequest(
                    agent, seed, Mode: new PolyphonyModeSignature(1, 0, PolyphonyMode.Dorian, ModeAmbitus.Authentic), Commissioner: new GregorianCantusFirmusCommissioner(),
                    TimeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(180), _ => false), CaptureAnnotations: false));
                Assert.True(result.Success, result.Message);
                // The plan counts the composed cantus last; the finished piece holds it apart.
                var begins = result.Piece!.Voices.Select(v => v.Events.Min(e => e.StartChronons)).Append(result.Piece.CantusFirmus.Min(e => e.StartChronons))
                    .Select(t => t / Crotchet).ToList();
                int lowestVoicesFirst = result.Piece.Voices[2].Events.MinBy(e => e.StartChronons).Pitch % 12;
                return (Seed: seed, Tally: tally!, Begins: begins, LowestVoicesFirst: lowestVoicesFirst);
            }
            finally { MultiVoiceComposer.ProbePieceOpening = null; }
        });
        foreach (var piece in pieces)
        {
            _output.WriteLine($"seed {piece.Seed}: {piece.Tally.Manner}, planned {string.Join("/", piece.Tally.Waits)}, begins {string.Join(" ", piece.Begins)}");
            Assert.Equal(piece.Tally.Waits.Select(w => 2.0 * w), piece.Begins);
            _output.WriteLine($"   first notes drawn {string.Join("/", piece.Tally.FirstNotes!)}, the lowest voice's {piece.LowestVoicesFirst}");
        }
        // Where the lowest voice begins with the others, it sings the degree drawn for it.
        Assert.Equal(pieces[^1].Tally.FirstNotes![2], pieces[^1].LowestVoicesFirst);
        Assert.Equal(new[] { Manner.OneVoiceAlone, Manner.ThreeVoices, Manner.AllVoices }, pieces.Select(p => p.Tally.Manner));
    }

    private static readonly long[] SeedsOfThePieces = { 107, 111, 105 };
}
