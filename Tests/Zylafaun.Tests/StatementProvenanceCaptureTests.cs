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
/// D124 Stage C, the imitation half: the planner records each planned tone's
/// derivation (which given note it re-sings — SourceGiven — and whether it is
/// a soggetto-statement member), and the engine's emission resolves realized
/// pins to committed columns, stamping the phrase soggetto's figure tag and
/// the provenance pair (the given's own frozen-source index; Identical at the
/// chant's pitch, Transposed otherwise). An abandoned entry tags nothing.
/// Capture is pure — solve outputs are byte-identical with or without it
/// (the standing suite pins are that guarantee).
/// </summary>
public class StatementProvenanceCaptureTests
{
    private static readonly long W =
        checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE);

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
    /// semibreve breath), each given note carrying its own frozen-source
    /// pointer when <paramref name="sourced"/> — the shape the C12
    /// normalizer's output reaches the engine in.</summary>
    private static (List<VoiceEvent> Cf, List<(ulong, ulong)> Phrases) TwoPhrases(
        bool sourced)
    {
        int[] shape = { 62, 64, 62, 60, 62, 64, 65, 64, 62 };
        var cf = new List<VoiceEvent>();
        for (int i = 0; i < shape.Length; i++)
            cf.Add(new VoiceEvent(i * 480L, 480L, shape[i]));
        long second = 9 * 480L + W;
        for (int i = 0; i < shape.Length; i++)
            cf.Add(new VoiceEvent(second + i * 480L, 480L, shape[i]));
        if (sourced)
            for (int i = 0; i < cf.Count; i++)
                cf[i] = cf[i] with
                {
                    Provenance = new NoteProvenance(i, SourceRelationKind.Rescaled),
                };
        var phrases = new List<(ulong, ulong)>
        {
            (0UL, (ulong)(9 * 480L)),
            ((ulong)second, (ulong)(second + 9 * 480L)),
        };
        return (cf, phrases);
    }

    /// <summary>The realizing entry the C20 suite pins (one below voice,
    /// phrase 1, entry at given 11): three statement tones derived from the
    /// phrase head's given notes 9, 10, 11.</summary>
    private static List<ImitationPlanEntry> BelowEntryPlan() => new()
    {
        new ImitationPlanEntry(Phrase: 1, FirstGivenIndex: 9, Entries: new[]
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

    /// <summary>A vocabulary whose phrase-1 soggetto sits at index 1, behind a
    /// decoy figure — the emission must resolve the index, not assume 0.</summary>
    private static FigureVocabulary VocabularyWithPhrase1Soggetto() => new(
        new[]
        {
            new MelodicFigure("decoy head cell", FigureKind.HeadCell, Phrase: 1,
                new[] { 1, -1 }, new[] { 480L, 480L, 480L }, FirstGivenIndex: 9),
            new MelodicFigure("P2 soggetto", FigureKind.Soggetto, Phrase: 1,
                new[] { 1, -1 }, new[] { 480L, 480L, 480L }, FirstGivenIndex: 9),
        },
        HeadFigureIndex: -1);

    private static JointVoiceSearchSuccess Solve(
        IReadOnlyList<VoiceEvent> cf, IReadOnlyList<(ulong, ulong)> phrases,
        IReadOnlyList<ImitationPlanEntry>? plans, FigureVocabulary? vocabulary,
        params FreeVoiceSlotSpec[] slots)
        => Assert.IsType<JointVoiceSearchSuccess>(
            new JointVoiceSearchEngine(CalmPolicy()).Solve(new JointVoiceSearchRequest(
                new List<FixedVoiceSpec> { new("Cantus", cf, JudgePairwise: true) },
                slots.ToList(), phrases,
                DDorian(), RuleWeights.None, Seed: 12345,
                ImitationPlans: plans,
                FigureVocabulary: vocabulary)));

    private static CounterpointNoteRole ViewOf(VoiceEvent e)
    {
        var view = CounterpointNoteRole.Read(e.Role);
        Assert.NotNull(view);
        return view!.Value;
    }

    [Fact]
    public void ThePlanner_RecordsEachTonesDerivation_ByToneNotByPlacement()
    {
        // Two florid slots enter at different delays; every statement pin's
        // SourceGiven must name the SOGGETTO tone it re-sings (gFirst + tone
        // order), independent of where the entry placed it.
        var (cf, phrases) = TwoPhrases(sourced: true);
        var slots = new List<FreeVoiceSlotSpec> { FloridAbove(), FloridBelow() };
        var plans = ImitationPlanner.Plan(
            cf, phrases, slots, DDorian(),
            ImitationPlannerOptions.PracticeDefault, seed: 12345);

        Assert.NotEmpty(plans);
        // ISS-133 repair 2 admits ENTRANCE-ONLY entries (statement failed,
        // entry column kept, no pins) — those carry no derivation to check;
        // at least one realized statement must exist to prove the mapping.
        Assert.Contains(plans, p => p.Entries.Any(e => e.Pins.Count > 0));
        foreach (var point in plans)
            foreach (var entry in point.Entries)
            {
                Assert.True(entry.EntryGivenIndex > point.FirstGivenIndex
                    || entry.PreStatement || entry.Pins.Count > 0);
                for (int k = 0; k < entry.BreathTones.Count; k++)
                    Assert.Equal(point.FirstGivenIndex + k, entry.BreathTones[k].SourceGiven);
                for (int k = 0; k < entry.Pins.Count; k++)
                {
                    Assert.True(entry.Pins[k].StatementTone);
                    Assert.Equal(
                        point.FirstGivenIndex + entry.BreathTones.Count + k,
                        entry.Pins[k].SourceGiven);
                }
            }
    }

    [Fact]
    public void RealizedStatementTones_CarryTheSoggettoFigure_AndTrueProvenance()
    {
        var (cf, phrases) = TwoPhrases(sourced: true);
        var success = Solve(cf, phrases, BelowEntryPlan(),
            VocabularyWithPhrase1Soggetto(), FloridBelow());
        Assert.False(success.Diagnostics.RefusalCounts.ContainsKey("imitation-entry-abandoned"));

        var below = success.Voices.Single(v => !v.Slot.Above).Events;
        var realized = new[]
        {
            (Start: cf[11].StartChronons, Pitch: 50, SourceIndex: 9),
            (Start: cf[12].StartChronons, Pitch: 52, SourceIndex: 10),
            (Start: cf[12].StartChronons + 240, Pitch: 53, SourceIndex: 11),
        };
        foreach (var expected in realized)
        {
            var note = below.Single(e => e.StartChronons == expected.Start);
            Assert.Equal(expected.Pitch, note.Pitch);
            var view = ViewOf(note);
            Assert.Equal(FigureKind.Soggetto, view.Figure);
            Assert.Equal(1, view.FigureIndex); // the decoy at 0 is not it
            // Derived from given note g: that given's OWN source index rides
            // over; the pitch differs from the chant's, so Transposed.
            Assert.Equal(
                new NoteProvenance(expected.SourceIndex, SourceRelationKind.Transposed),
                note.Provenance);
        }
    }

    [Fact]
    public void BreathTones_CarryTheirDerivation_IntoTheEmittedNotes()
    {
        // The Form B pre-statement (the C20 suite's realizing fixture): the
        // leader's three breath tones and its pinned arrival all derive from
        // the phrase head's given notes 9, 10, 11 / 9.
        var (cf, phrases) = TwoPhrases(sourced: true);
        long phraseStart = cf[9].StartChronons;
        var plans = new List<ImitationPlanEntry>
        {
            new(Phrase: 1, FirstGivenIndex: 9, Entries: new[]
            {
                new ImitationEntry(Slot: 0, PreStatement: true,
                    BreathTones: new[]
                    {
                        new BreathTone(phraseStart - W, W / 2, 74, IsStrong: true,
                            SourceGiven: 9),
                        new BreathTone(phraseStart - W / 2, W / 4, 76, IsStrong: false,
                            SourceGiven: 10),
                        new BreathTone(phraseStart - W / 4, W / 4, 77, IsStrong: false,
                            SourceGiven: 11),
                    },
                    EntryGivenIndex: 9,
                    Shapes: new[] { new PlannedShape(9, GivenNoteRhythm.TwoNotes) },
                    Pins: new[]
                    {
                        new PlannedPitch(9, 0, 74, SourceGiven: 9, StatementTone: true),
                    }),
            }),
        };

        var success = Solve(cf, phrases, plans,
            VocabularyWithPhrase1Soggetto(), FloridAbove(), FloridBelow());

        var above = success.Voices.Single(v => v.Slot.Above).Events;
        var expectations = new[]
        {
            (Start: phraseStart - W, SourceIndex: 9),
            (Start: phraseStart - W / 2, SourceIndex: 10),
            (Start: phraseStart - W / 4, SourceIndex: 11),
            (Start: phraseStart, SourceIndex: 9), // the pinned arrival
        };
        foreach (var expected in expectations)
        {
            var note = above.Single(e => e.StartChronons == expected.Start);
            var view = ViewOf(note);
            Assert.Equal(FigureKind.Soggetto, view.Figure);
            Assert.Equal(1, view.FigureIndex);
            Assert.Equal(
                new NoteProvenance(expected.SourceIndex, SourceRelationKind.Transposed),
                note.Provenance);
        }
    }

    [Fact]
    public void WithoutAVocabulary_StatementsCarryProvenance_ButNoFigureTag()
    {
        var (cf, phrases) = TwoPhrases(sourced: true);
        var success = Solve(cf, phrases, BelowEntryPlan(),
            vocabulary: null, FloridBelow());

        var below = success.Voices.Single(v => !v.Slot.Above).Events;
        var sourced = below.Where(e => e.Provenance.HasSource).ToList();
        Assert.Equal(3, sourced.Count);
        Assert.All(sourced, e => Assert.Null(ViewOf(e).Figure));
    }

    [Fact]
    public void AGivenVoiceWithNoSourceLayer_YieldsFigureTags_ButNoProvenance()
    {
        // A hand-shaped cantus has no frozen source to point into: realized
        // statements still carry the figure tag, and their provenance stays
        // None — never a fabricated index.
        var (cf, phrases) = TwoPhrases(sourced: false);
        var success = Solve(cf, phrases, BelowEntryPlan(),
            VocabularyWithPhrase1Soggetto(), FloridBelow());

        var below = success.Voices.Single(v => !v.Slot.Above).Events;
        var tagged = below
            .Where(e => ViewOf(e).Figure == FigureKind.Soggetto)
            .ToList();
        Assert.Equal(3, tagged.Count);
        Assert.All(below, e => Assert.False(e.Provenance.HasSource));
    }
}
