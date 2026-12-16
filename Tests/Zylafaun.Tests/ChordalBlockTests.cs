using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Generators.Counterpoint.Suspensions;
using Zylafaun.Services.Generators.Counterpoint.Texture;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C156 fourth amendment (2026-11-25, his "this is a playground ... put it on a
/// switch. So build the blocks, and we'll work with them"): chordal blocks, an experiment
/// on a switch. The planner draws them only with the switch on, inside the phrases and
/// clear of the other plans; the search gives every voice the block's rhythm and prices a
/// tone that keeps the block's sonority from being a complete triad.
/// </summary>
public class ChordalBlockTests
{
    private static readonly long W = checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE);

    private static readonly ChordalBlockPlannerOptions On = ChordalBlockPlannerOptions.PracticeDefault with { PlanBlocks = true };

    private static FreeVoiceSlotSpec Slot(string name, bool above, int stack, int low, int high) =>
        new(name, Above: above, StackIndex: stack, new Ambitus(low, high),
            SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null));

    private static FreeVoiceSlotSpec[] ThreeSlots() => new[]
    {
        Slot("Free voice 1 (above)", true, 1, 64, 79),
        Slot("Free voice 2 (above)", true, 2, 69, 84),
        Slot("Free voice 1 (below)", false, 1, 43, 60),
    };

    /// <summary>Phrases of the lengths given, in semibreves, a semibreve's rest between.</summary>
    private static (List<VoiceEvent> Given, List<(ulong, ulong)> Phrases) Piece(params int[] phraseLengths)
    {
        int[] tones = { 62, 64, 65, 67, 65, 64, 62, 60, 62, 65, 64, 62 };
        var given = new List<VoiceEvent>();
        var phrases = new List<(ulong, ulong)>();
        long at = 0;
        foreach (int length in phraseLengths)
        {
            long start = at;
            for (int i = 0; i < length; i++, at += W)
                given.Add(new VoiceEvent(at, W, tones[i % tones.Length]));
            phrases.Add(((ulong)start, (ulong)at));
            at += W;
        }
        return (given, phrases);
    }

    private static IReadOnlyList<ChordalBlockPlan> Plan(
        (List<VoiceEvent> Given, List<(ulong, ulong)> Phrases) piece, ChordalBlockPlannerOptions options, long seed = 7,
        IReadOnlyList<SeamPlanEntry>? seams = null, IReadOnlyList<SuspensionFigurePlan>? figures = null,
        FreeVoiceSlotSpec[]? slots = null, IReadOnlyList<long>? soundingAttacks = null)
        => ChordalBlockPlanner.Plan(piece.Given, piece.Phrases, slots ?? ThreeSlots(), null, null, seams, figures, options, seed, soundingAttacks);

    [Fact]
    public void WithTheSwitchOff_NoBlockIsPlanned()
    {
        Assert.False(ChordalBlockPlannerOptions.PracticeDefault.PlanBlocks);
        Assert.False(new TextureProfile().ChordalBlocksPlanned);
        Assert.False(ChordalBlockPlannerOptions.Of(new TextureProfile()).PlanBlocks);
        Assert.False(ChordalBlockPlannerOptions.Of(null).PlanBlocks);
        Assert.Empty(Plan(Piece(12, 12, 12), ChordalBlockPlannerOptions.PracticeDefault));
    }

    [Fact]
    public void TheStylesTextureProfile_GivesThePlannerItsValues()
    {
        var options = ChordalBlockPlannerOptions.Of(new TextureProfile(
            StrictBlockTimeShare: 0.3, BlockMedianQuarters: 9, ChordalBlocksPlanned: true, BlockTwoMinimShare: 0.25));
        Assert.Equal(new ChordalBlockPlannerOptions(true, 0.3, 9, 0.25), options);
    }

    [Fact]
    public void WithTheSwitchOn_BlocksStandInsideThePhrases_AtLeastABreveLong_AndApart()
    {
        var piece = Piece(12, 10, 14, 12);
        var blocks = Plan(piece, On);
        Assert.NotEmpty(blocks);

        var phraseOf = piece.Given.Select(e => piece.Phrases.FindIndex(p => (ulong)e.StartChronons >= p.Item1 && (ulong)e.StartChronons < p.Item2)).ToList();
        var inBlock = new bool[piece.Given.Count];
        foreach (var block in blocks)
        {
            Assert.True(block.Shapes.Count >= 2, "a block is at least a breve: two semibreves");
            Assert.True(block.Shapes.Count <= 4, "a block is at most sixteen crotchets at the median of eleven");
            Assert.All(block.Shapes, s => Assert.True(s is GivenNoteRhythm.SingleNote or GivenNoteRhythm.TwoNotes));
            for (int g = block.FirstGivenIndex; g < block.EndGivenIndex; g++)
            {
                Assert.Equal(block.Phrase, phraseOf[g]);
                Assert.False(g == 0 || phraseOf[g - 1] != phraseOf[g], "not a phrase's first given note");
                Assert.False(g + 1 >= piece.Given.Count || phraseOf[g + 1] != phraseOf[g], "not a phrase's last given note");
                Assert.False(inBlock[g], "no given note in two blocks");
                inBlock[g] = true;
            }
        }
        // At least two given notes stand between two blocks.
        for (int i = 1; i < blocks.Count; i++)
            Assert.True(blocks[i].FirstGivenIndex - blocks[i - 1].EndGivenIndex >= 2);

        // The share asked is reached to within one block, and not passed by more than one.
        double share = inBlock.Count(b => b) / (double)piece.Given.Count;
        Assert.InRange(share, On.TimeShare - 4.0 / piece.Given.Count, On.TimeShare + 4.0 / piece.Given.Count);
    }

    [Fact]
    public void TheSameSeedDrawsTheSameBlocks()
    {
        var piece = Piece(12, 10, 14, 12);
        var first = Plan(piece, On, seed: 31);
        var again = Plan(piece, On, seed: 31);
        Assert.Equal(first.Count, again.Count);
        for (int i = 0; i < first.Count; i++)
        {
            Assert.Equal(first[i].FirstGivenIndex, again[i].FirstGivenIndex);
            Assert.Equal(first[i].Shapes, again[i].Shapes);
        }
    }

    [Fact]
    public void ABlockKeepsClearOfAPlannedRestAndOfASuspensionFigure()
    {
        var piece = Piece(12);
        // A voice rests over given notes 1 to 4; a suspension figure strikes at 7 (prepared in 6).
        var seams = new List<SeamPlanEntry>
        {
            new(Boundary: 0, Bridges: Array.Empty<SeamBridge>(), RestingSlots: new[] { 2 },
                RestFromGivenIndex: 1, RestEntryGivenIndex: 5, GapStartChronons: 0, GapEndChronons: 0, Evasion: null),
        };
        var figures = new List<SuspensionFigurePlan> { new(7, HeldSlot: 0, StrikerSlot: 2, HeldAbove: true, SuspensionInterval.Seventh) };
        for (long seed = 1; seed <= 20; seed++)
        {
            var blocks = Plan(piece, On with { TimeShare = 0.9 }, seed, seams, figures);
            Assert.NotEmpty(blocks);
            foreach (var block in blocks)
                for (int g = block.FirstGivenIndex; g < block.EndGivenIndex; g++)
                {
                    Assert.False(g is >= 1 and <= 4, "a given note where a voice rests");
                    Assert.False(g is 6 or 7, "a given note of a suspension figure");
                }
            // The figure's preparation is tied over out of given note 6, so no block starts at 7 either.
            Assert.DoesNotContain(blocks, b => b.FirstGivenIndex == 7);
        }
    }

    [Fact]
    public void FewerThanThreeVoices_OrAVoiceThatIsNotFlorid_PlansNone()
    {
        var piece = Piece(12, 12);
        Assert.Empty(Plan(piece, On, slots: ThreeSlots().Take(2).ToArray()));
        var notFlorid = ThreeSlots();
        notFlorid[1] = new("Free voice 2 (above)", Above: true, StackIndex: 2, new Ambitus(69, 84), SpeciesLevel.OneToOne);
        Assert.Empty(Plan(piece, On, slots: notFlorid));
    }

    // ── Ruling C169 (2026-12-04, his "build it on a switch"): the blocks placed by the sounding melody. ──

    private static readonly ChordalBlockPlannerOptions BySoundingMelody = On with { TimeShare = 0.9, BySoundingMelody = true };

    /// <summary>The moments a sounding melody is struck at over a phrase of twelve measures:
    /// measure 1 (counted from 0) at its start and its middle, measure 2 at its start,
    /// measure 3 not at all (a held note), measures 4 and 5 on their second quarter notes,
    /// measure 6 at its start, measure 7 at its middle only, and every quarter note from
    /// measure 8 on.</summary>
    private static List<long> MelodyAttacks()
    {
        long q = W / 4;
        var struck = new List<long> { 0, W, W + 2 * q, 2 * W, 4 * W + q, 5 * W + q, 6 * W, 7 * W + 2 * q };
        for (long t = 8 * W; t < 12 * W; t += q) struck.Add(t);
        return struck;
    }

    [Fact]
    public void PlacedByTheSoundingMelody_IsOffAsShipped_AndTheStyleGivesItToThePlanner()
    {
        Assert.False(new TextureProfile().ChordalBlocksPlacedByTheSoundingMelody);
        Assert.False(ChordalBlockPlannerOptions.PracticeDefault.BySoundingMelody);
        Assert.True(ChordalBlockPlannerOptions.Of(new TextureProfile(
            ChordalBlocksPlanned: true, ChordalBlocksPlacedByTheSoundingMelody: true)).BySoundingMelody);
    }

    [Fact]
    public void PlacedByTheSoundingMelody_ABlockStandsOnlyWhereTheMelodyStrikesWithIt_AndTakesItsRhythm()
    {
        var piece = Piece(12);
        var struck = MelodyAttacks();
        bool anyOnTheFirstStretch = false, anyOnTheSecond = false;
        for (long seed = 1; seed <= 20; seed++)
        {
            var blocks = Plan(piece, BySoundingMelody, seed, soundingAttacks: struck);
            Assert.NotEmpty(blocks);
            foreach (var block in blocks)
                for (int g = block.FirstGivenIndex; g < block.EndGivenIndex; g++)
                {
                    // Only the measures where every note of the melody is struck at the start or the middle.
                    Assert.Contains(g, new[] { 1, 2, 3, 6, 7 });
                    var shape = block.Shapes[g - block.FirstGivenIndex];
                    if (g is 1 or 7) Assert.Equal(GivenNoteRhythm.TwoNotes, shape);     // the melody strikes at the middle
                    if (g is 2 or 6) Assert.Equal(GivenNoteRhythm.SingleNote, shape);   // at the start alone
                    anyOnTheFirstStretch |= g <= 3;
                    anyOnTheSecond |= g >= 6;
                }
        }
        Assert.True(anyOnTheFirstStretch && anyOnTheSecond);
    }

    [Fact]
    public void PlacedByTheSoundingMelody_AMelodyThatMovesInQuarterNotesThroughout_GetsNoBlock()
    {
        var piece = Piece(12);
        var struck = new List<long>();
        for (long t = 0; t < 12 * W; t += W / 4) struck.Add(t);
        for (long seed = 1; seed <= 10; seed++)
            Assert.Empty(Plan(piece, BySoundingMelody, seed, soundingAttacks: struck));
    }

    [Fact]
    public void WithThatSwitchOff_OrWithNothingSounding_TheBlocksStandAsBefore()
    {
        var piece = Piece(12, 10, 14);
        var struck = MelodyAttacks();
        var before = Plan(piece, On, seed: 11);
        void Same(IReadOnlyList<ChordalBlockPlan> blocks)
        {
            Assert.Equal(before.Count, blocks.Count);
            for (int i = 0; i < before.Count; i++)
            {
                Assert.Equal(before[i].FirstGivenIndex, blocks[i].FirstGivenIndex);
                Assert.Equal(before[i].Shapes, blocks[i].Shapes);
            }
        }
        Same(Plan(piece, On, seed: 11, soundingAttacks: struck));                                  // the switch off: not read
        Same(Plan(piece, On with { BySoundingMelody = true }, seed: 11));                           // on, nothing sounds
        Same(Plan(piece, On with { BySoundingMelody = true }, seed: 11, soundingAttacks: new List<long>()));
    }

    [Theory]
    // standing tones, the candidate, the voices of the texture, the share of the price
    [InlineData(new[] { 60, 64 }, 67, 4, 0.0)]        // completes C major
    [InlineData(new[] { 60, 64 }, 65, 4, 1.0)]        // C, E and F belong to no one triad
    [InlineData(new[] { 60 }, 72, 4, 0.0)]            // the second voice may double
    [InlineData(new[] { 60, 67 }, 72, 4, 0.5)]        // the third voice doubles while two tones stand
    [InlineData(new[] { 60, 67, 72 }, 79, 4, 1.0)]    // every voice has its tone: C and G only
    [InlineData(new[] { 60, 67, 72 }, 76, 4, 0.0)]    // the last voice completes the triad
    [InlineData(new[] { 62, 65 }, 71, 4, 1.0)]        // B, D and F: the diminished triad is not counted
    [InlineData(new[] { 57, 60 }, 64, 3, 0.0)]        // A minor, three voices
    [InlineData(new[] { 60 }, 72, 3, 1.0)]            // three voices: a doubling leaves one voice for two tones
    public void ATonesShareOfTheBlockPrice(int[] standing, int candidate, int voices, double share)
        => Assert.Equal(share, ChordalBlockSonority.PriceShare(standing, candidate, voices));

    /// <summary>Three written voices over a frame that is not heard (as the app writes when
    /// the chant is not sung): the block's rhythm in every voice, and its sonorities.</summary>
    private static (JointVoiceSearchSuccess Success, List<VoiceEvent> Given) SolveWithABlock(double price)
    {
        var (given, phrases) = Piece(8);
        var block = new ChordalBlockPlan(Phrase: 0, FirstGivenIndex: 2,
            new[] { GivenNoteRhythm.TwoNotes, GivenNoteRhythm.SingleNote, GivenNoteRhythm.TwoNotes });
        var policy = new SonorityPolicy(Tension: _ => 0.0, TensionWithout: (_, _) => 0.0, Limit: 8.2);
        var mode = new ModeContext(Finalis: 62, PitchClasses: ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11), AllowFicta: true);
        var request = new JointVoiceSearchRequest(
            new List<FixedVoiceSpec> { new("Frame", given, JudgePairwise: true, Sounding: false) },
            new List<FreeVoiceSlotSpec>
            {
                Slot("Free voice 2 (above)", true, 2, 67, 81),
                Slot("Free voice 1 (above)", true, 1, 57, 72),
                Slot("Free voice 1 (below)", false, 1, 43, 60),
            },
            phrases, mode, RuleWeights.None, Seed: 12345,
            ChordalBlocks: new[] { block }, ChordalBlockTriadPrice: price);
        return (Assert.IsType<JointVoiceSearchSuccess>(new JointVoiceSearchEngine(policy).Solve(request)), given);
    }

    private static readonly long[] BlockAttacks = { 2 * W, 2 * W + W / 2, 3 * W, 4 * W, 4 * W + W / 2 };

    private static int CompleteTriadsAt(JointVoiceSearchSuccess success, IEnumerable<long> times)
        => times.Count(t =>
        {
            int mask = success.Voices
                .Select(v => v.Events.SingleOrDefault(e => e.StartChronons <= t && t < e.StartChronons + e.LengthChronons))
                .Where(e => e.LengthChronons > 0)
                .Aggregate(0, (m, e) => m | 1 << (e.Pitch % 12));
            return ChordalBlockSonority.FitsOneTriad(mask) && System.Numerics.BitOperations.PopCount((uint)mask) == 3;
        });

    [Fact]
    public void InTheSearch_EveryVoiceSingsTheBlocksRhythm()
    {
        var (success, _) = SolveWithABlock(price: 300);
        // At given notes 2 and 4 two minims, at 3 one semibreve, in every voice.
        foreach (var voice in success.Voices)
            Assert.Equal(BlockAttacks, voice.Events.Where(e => e.StartChronons >= 2 * W && e.StartChronons < 5 * W)
                .Select(e => e.StartChronons).OrderBy(t => t).ToArray());
    }

    /// <summary>The price is a price, not a refusal: it raises the count of complete triads
    /// in the block and does not promise every one (measured here 2026-11-25: 4 of the
    /// block's 5 sonorities with the price, 2 without it).</summary>
    [Fact]
    public void InTheSearch_TheBlocksPriceRaisesItsCompleteTriads()
    {
        var (priced, _) = SolveWithABlock(price: 300);
        var (unpriced, _) = SolveWithABlock(price: 0);
        int with = CompleteTriadsAt(priced, BlockAttacks), without = CompleteTriadsAt(unpriced, BlockAttacks);
        Assert.True(with > without && with >= 4,
            $"{with} of the block's {BlockAttacks.Length} sonorities are complete triads with the price ({without} without it)");
    }
}
