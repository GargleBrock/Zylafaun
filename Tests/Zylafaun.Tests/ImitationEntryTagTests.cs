using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.Figures;
using Zylafaun.Services.Generators.Counterpoint.Imitation;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Generators.Counterpoint.NoteRoles;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C106 and its first amendment: the point of imitation a note belongs to
/// is written into the role record's layout B bits, read back exactly, and
/// stamped by the engine on every note of a planned entry's span. The bit
/// positions pinned here are the saved-file format.
/// </summary>
public class ImitationEntryTagTests
{
    // ── The record (layout B) ────────────────────────────────────────────────

    [Fact]
    public void Make_ThenRead_ReturnsTheEntryExactly_AndLeavesLayoutAIntact()
    {
        var tag = new ImitationEntryTag(
            Point: 2, Ordinal: 3, Count: 4, Distance: 6,
            ImitationEntryState.Abandoned, FirstAppearance: true, PreStatement: false,
            RefusalCode.PairCategorical);
        var record = CounterpointNoteRole.Make(
            dissonance: DissonanceRole.Suspension76,
            cadence: CadenceRole.Cantizans,
            device: CadenceDevice.Suspension,
            figure: FigureKind.Soggetto,
            figureIndex: 300,
            entry: tag);

        var view = CounterpointNoteRole.Read(record)!.Value;
        Assert.Equal(tag, view.Entry);
        Assert.Equal(DissonanceRole.Suspension76, view.Dissonance);
        Assert.Equal(CadenceRole.Cantizans, view.Cadence);
        Assert.Equal(CadenceDevice.Suspension, view.Device);
        Assert.Equal(FigureKind.Soggetto, view.Figure);
        Assert.Equal(300, view.FigureIndex);
    }

    [Fact]
    public void LayoutB_PersistedBits_ArePinned()
    {
        // Point in B1 bits 0-4, ordinal in bits 5-7; state in Flags bits 0-1,
        // first appearance bit 2, pre-statement bit 3, distance bits 4-7; the
        // count in B3 bits 4-6 and the refusal's bit 5 in B3 bit 7; the
        // refusal's low five bits in B5 bits 3-7.
        var record = CounterpointNoteRole.Make(
            dissonance: DissonanceRole.PassingTone,          // B3 low nibble 1
            figure: FigureKind.InteriorSegment,              // B5 low bits 4
            entry: new ImitationEntryTag(
                Point: 5, Ordinal: 2, Count: 3, Distance: 9,
                ImitationEntryState.Realized, FirstAppearance: false, PreStatement: true,
                RefusalCode.ReliefVisitCapExhausted));       // 42 = 0b101010

        Assert.Equal((byte)(5 | (2 << 5)), record.CoarseRole);
        Assert.Equal((byte)(1 | 0x08 | (9 << 4)), record.Flags);
        Assert.Equal((byte)(1 | (3 << 4) | 0x80), record.B3);   // 42 >> 5 = 1
        Assert.Equal((byte)(4 | ((42 & 0x1F) << 3)), record.B5);
    }

    [Fact]
    public void ALayoutARecord_ReadsNoEntry_AndItsFieldsUnchanged()
    {
        // Every record written before the amendment has zeros in the new bits.
        var old = new NoteRoleRecord(RoleVocabulary.Counterpoint, 0, 0,
            B3: (byte)DissonanceRole.Cambiata, B4: 0, B5: 1, B6: 7, B7: 0);
        var view = CounterpointNoteRole.Read(old)!.Value;
        Assert.Null(view.Entry);
        Assert.Equal(DissonanceRole.Cambiata, view.Dissonance);
        Assert.Equal(FigureKind.Soggetto, view.Figure);
        Assert.Equal(7, view.FigureIndex);
    }

    [Fact]
    public void Make_ClampsToTheLayoutsWidths()
    {
        var view = CounterpointNoteRole.Read(CounterpointNoteRole.Make(
            entry: new ImitationEntryTag(40, 9, 9, 40,
                ImitationEntryState.Realized, false, false, RefusalCode.None)))!.Value;
        Assert.Equal(new ImitationEntryTag(31, 7, 7, 15,
            ImitationEntryState.Realized, false, false, RefusalCode.None), view.Entry);
    }

    // ── The refusal codes ────────────────────────────────────────────────────

    [Fact]
    public void RefusalCodes_ReadTheEnginesReasons()
    {
        Assert.Equal(RefusalCode.PairCategorical, RefusalCodes.FromAbandonReason("own-pin[pair-categorical]"));
        Assert.Equal(RefusalCode.CadenceLeap, RefusalCodes.FromAbandonReason("own-pin[cadence-leap]"));
        Assert.Equal(RefusalCode.ReliefVisitCapExhausted, RefusalCodes.FromAbandonReason("relief[VisitCapExhausted, successor]"));
        Assert.Equal(RefusalCode.ReliefPhraseWorkBudgetExhausted, RefusalCodes.FromAbandonReason("relief[PhraseWorkBudgetExhausted, own]"));
        Assert.Equal(RefusalCode.ModeBan, RefusalCodes.FromAbandonReason("mode-ban"));
        // Ruling C113: the gate on the striking voice at a suspension's resolution.
        Assert.Equal(RefusalCode.AgentOnResolutionTone, RefusalCodes.FromAbandonReason("own-pin[agent-on-resolution-tone]"));
        Assert.Equal((byte)37, (byte)RefusalCode.AgentOnResolutionTone);
        // Ruling C114: the hold refused for the written striker's unlicensed exit.
        Assert.Equal(RefusalCode.StrikeExitUnlicensed, RefusalCodes.FromGateName("strike-exit-unlicensed"));
        Assert.Equal((byte)38, (byte)RefusalCode.StrikeExitUnlicensed);
        Assert.Equal(RefusalCode.Unknown, RefusalCodes.FromAbandonReason("own-pin[a-gate-not-yet-named]"));
        Assert.Equal(RefusalCode.None, RefusalCodes.FromAbandonReason(null));
        Assert.Equal("pinned tone refused by the pair categorical gate", RefusalCodes.DisplayName(RefusalCode.PairCategorical));
    }

    [Fact]
    public void RefusalCodes_FitSixBits_AndAreDistinct()
    {
        var values = Enum.GetValues<RefusalCode>().Select(c => (int)c).ToList();
        Assert.All(values, v => Assert.InRange(v, 0, 63));
        Assert.Equal(values.Count, values.Distinct().Count());
    }

    // ── The engine's stamping ────────────────────────────────────────────────

    private static readonly long W = checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE);

    private static readonly ImmutableArray<int> WhiteKeys =
        ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11);

    private static ModeContext DDorian() =>
        new(Finalis: 62, PitchClasses: WhiteKeys, AllowFicta: true);

    private static SonorityPolicy CalmPolicy() =>
        new(Tension: _ => 0.0, TensionWithout: (_, _) => 0.0, Limit: 8.2);

    private static FreeVoiceSlotSpec FloridAbove() =>
        new("Free voice 1 (above)", Above: true, StackIndex: 1, new Ambitus(66, 80),
            SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null));

    private static FreeVoiceSlotSpec FloridBelow() =>
        new("Free voice 1 (below)", Above: false, StackIndex: 1, new Ambitus(43, 60),
            SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null));

    /// <summary>The imitation suite's two-phrase fixture (9 + 9 notes, one
    /// semibreve breath).</summary>
    private static (List<VoiceEvent> Cf, List<(ulong, ulong)> Phrases) TwoPhrases()
    {
        int[] shape = { 62, 64, 62, 60, 62, 64, 65, 64, 62 };
        var cf = new List<VoiceEvent>();
        for (int i = 0; i < shape.Length; i++)
            cf.Add(new VoiceEvent(i * 480L, 480L, shape[i]));
        long second = 9 * 480L + W;
        for (int i = 0; i < shape.Length; i++)
            cf.Add(new VoiceEvent(second + i * 480L, 480L, shape[i]));
        var phrases = new List<(ulong, ulong)>
        {
            (0UL, (ulong)(9 * 480L)),
            ((ulong)second, (ulong)(second + 9 * 480L)),
        };
        return (cf, phrases);
    }

    private static FigureVocabulary VocabularyWithPhrase1Soggetto() => new(
        new[]
        {
            new MelodicFigure("P2 soggetto", FigureKind.Soggetto, Phrase: 1,
                new[] { 1, -1 }, new[] { 480L, 480L, 480L }, FirstGivenIndex: 9),
        },
        HeadFigureIndex: -1);

    private static JointVoiceSearchSuccess Solve(
        IReadOnlyList<VoiceEvent> cf, IReadOnlyList<(ulong, ulong)> phrases,
        IReadOnlyList<ImitationPlanEntry> plans, params FreeVoiceSlotSpec[] slots)
        => Assert.IsType<JointVoiceSearchSuccess>(
            new JointVoiceSearchEngine(CalmPolicy()).Solve(new JointVoiceSearchRequest(
                new List<FixedVoiceSpec> { new("Cantus", cf, JudgePairwise: true) },
                slots.ToList(), phrases,
                DDorian(), RuleWeights.None, Seed: 12345,
                ImitationPlans: plans,
                FigureVocabulary: VocabularyWithPhrase1Soggetto())));

    [Fact]
    public void ARealizedEntry_StampsEveryNoteOfItsSpan_AndNothingOutsideIt()
    {
        var (cf, phrases) = TwoPhrases();
        var plans = new List<ImitationPlanEntry>
        {
            new(Phrase: 1, FirstGivenIndex: 9, Entries: new[]
            {
                new ImitationEntry(Slot: 0, PreStatement: false,
                    BreathTones: Array.Empty<BreathTone>(),
                    EntryGivenIndex: 11,
                    Shapes: new[]
                    {
                        new PlannedShape(11, GivenNoteRhythm.SingleNote),
                        new PlannedShape(12, GivenNoteRhythm.TwoNotes),
                    },
                    Pins: new[]
                    {
                        new PlannedPitch(11, 0, 50, SourceGiven: 9, StatementTone: true),
                        new PlannedPitch(12, 0, 52, SourceGiven: 10, StatementTone: true),
                        new PlannedPitch(12, 1, 53, SourceGiven: 11, StatementTone: true),
                    }),
            }),
        };
        var success = Solve(cf, phrases, plans, FloridBelow());
        Assert.False(success.Diagnostics.RefusalCounts.ContainsKey("imitation-entry-abandoned"));

        var below = success.Voices.Single().Events;
        long spanStart = cf[11].StartChronons, spanEnd = cf[12].StartChronons + 480L;
        var inSpan = below.Where(e => e.StartChronons >= spanStart && e.StartChronons < spanEnd).ToList();
        Assert.Equal(3, inSpan.Count);
        foreach (var note in inSpan)
        {
            var entry = CounterpointNoteRole.Read(note.Role)!.Value.Entry;
            Assert.NotNull(entry);
            Assert.Equal(2, entry!.Value.Point);                          // phrase 1 → point 2
            Assert.Equal(0, entry.Value.Ordinal);
            Assert.Equal(1, entry.Value.Count);
            Assert.Equal(2, entry.Value.Distance);                        // given 11 − 9
            Assert.Equal(ImitationEntryState.Realized, entry.Value.State);
            Assert.True(entry.Value.FirstAppearance);
            Assert.False(entry.Value.PreStatement);
            Assert.Equal(RefusalCode.None, entry.Value.Refusal);
        }
        Assert.All(below.Except(inSpan), e => Assert.Null(CounterpointNoteRole.Read(e.Role)!.Value.Entry));
    }

    [Fact]
    public void APreStatement_IsMarkedAsSuch_AndAsTheSoggettosFirstAppearance()
    {
        var (cf, phrases) = TwoPhrases();
        long phraseStart = cf[9].StartChronons;
        var plans = new List<ImitationPlanEntry>
        {
            new(Phrase: 1, FirstGivenIndex: 9, Entries: new[]
            {
                new ImitationEntry(Slot: 0, PreStatement: true,
                    BreathTones: new[]
                    {
                        new BreathTone(phraseStart - W, W / 2, 74, IsStrong: true, SourceGiven: 9),
                        new BreathTone(phraseStart - W / 2, W / 4, 76, IsStrong: false, SourceGiven: 10),
                        new BreathTone(phraseStart - W / 4, W / 4, 77, IsStrong: false, SourceGiven: 11),
                    },
                    EntryGivenIndex: 9,
                    Shapes: new[] { new PlannedShape(9, GivenNoteRhythm.TwoNotes) },
                    Pins: new[] { new PlannedPitch(9, 0, 74, SourceGiven: 9, StatementTone: true) }),
                new ImitationEntry(Slot: 1, PreStatement: false,
                    BreathTones: Array.Empty<BreathTone>(),
                    EntryGivenIndex: 11,
                    Shapes: new[] { new PlannedShape(11, GivenNoteRhythm.SingleNote) },
                    Pins: new[] { new PlannedPitch(11, 0, 50, SourceGiven: 9, StatementTone: true) }),
            }),
        };
        var success = Solve(cf, phrases, plans, FloridAbove(), FloridBelow());

        var above = success.Voices.Single(v => v.Slot.Above).Events;
        foreach (long start in new[] { phraseStart - W, phraseStart - W / 2, phraseStart - W / 4, phraseStart })
        {
            var entry = CounterpointNoteRole.Read(above.Single(e => e.StartChronons == start).Role)!.Value.Entry;
            Assert.NotNull(entry);
            Assert.True(entry!.Value.PreStatement);
            Assert.True(entry.Value.FirstAppearance);
            Assert.Equal(0, entry.Value.Distance);
            Assert.Equal(2, entry.Value.Count);
        }

        var below = success.Voices.Single(v => !v.Slot.Above).Events;
        var follower = CounterpointNoteRole.Read(
            below.Single(e => e.StartChronons == cf[11].StartChronons).Role)!.Value.Entry;
        Assert.NotNull(follower);
        Assert.Equal(1, follower!.Value.Ordinal);
        Assert.Equal(2, follower.Value.Distance);
        Assert.False(follower.Value.FirstAppearance);
        Assert.False(follower.Value.PreStatement);
    }
}
