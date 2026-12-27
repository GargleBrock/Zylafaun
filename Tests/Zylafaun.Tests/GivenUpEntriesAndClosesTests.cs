using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Serialization;
using Zylafaun.Views;
using Cadences = Zylafaun.Services.Generators.Counterpoint.Cadences;
using Imitation = Zylafaun.Services.Generators.Counterpoint.Imitation;
using Roles = Zylafaun.Services.Generators.Counterpoint.NoteRoles;

namespace Zylafaun.Tests;

/// <summary>
/// D508 seventh amendment (2026-12-22, his "It needs to do that", on hearing that the tree did
/// not record a planned entry or close the search gave up): a voice's phrase record says
/// whether its planned entry was given up and whether none of its planned notes of the close
/// was written, read from the tags the search wrote on the voice's notes. Eighth amendment (his
/// "Yes, implement that"): also an entry standing with some planned note not at its planned
/// pitch, and how many of the close's planned notes were written at their planned pitch.
/// </summary>
public class GivenUpEntriesAndClosesTests
{
    private static long W => (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    private static IReadOnlyList<VoiceEvent> Notes(long start, params int[] pitches)
        => pitches.Select((p, i) => new VoiceEvent(start + i * W, W, p)).ToList();

    private static Roles.ImitationEntryTag Entry(int point, int ordinal, Roles.ImitationEntryState state)
        => new(point, ordinal, Count: 2, Distance: ordinal, state, FirstAppearance: false, PreStatement: false,
            Refusal: Roles.RefusalCode.None);

    /// <summary>The notes with a role each: <paramref name="role"/> takes the note's place in the list.</summary>
    private static IReadOnlyList<VoiceEvent> Tagged(IReadOnlyList<VoiceEvent> notes, Func<int, NoteRoleRecord> role)
        => notes.Select((n, i) => n with { Role = role(i) }).ToList();

    /// <summary>
    /// Twelve bars cut into sections of 4, 2 and 6 bars. In section 1 the Soprano's entry was
    /// given up and the Alto's kept; the Soprano's two planned notes of the close carry its
    /// part, the Alto's carry none. In section 3 the Soprano's entry stands, with a tone
    /// changed, one of its two planned notes of the close carries its part, and the Alto is
    /// planned silent at the close.
    /// </summary>
    private static DeepStructureNode Piece()
    {
        var sections = new List<(ulong Start, ulong End)>
        {
            (0, (ulong)(4 * W)), ((ulong)(4 * W), (ulong)(6 * W)), ((ulong)(6 * W), (ulong)(12 * W)),
        };
        var given = Notes(0, 60, 62, 64, 62, 60, 59, 60, 62, 64, 65, 64, 62);

        var soprano1 = Tagged(Notes(0, 72, 74, 76, 74), i => Roles.CounterpointNoteRole.Make(
            cadence: i >= 2 ? Cadences.CadenceRole.Cantizans : null,
            entry: i <= 1 ? Entry(1, 0, Roles.ImitationEntryState.Abandoned) : null));
        var alto1 = Tagged(Notes(W, 65, 67, 69), i => Roles.CounterpointNoteRole.Make(
            entry: i == 0 ? Entry(1, 1, Roles.ImitationEntryState.Realized) : null));
        var soprano3 = Tagged(Notes(6 * W, 72, 74, 76, 77, 76, 74), i => Roles.CounterpointNoteRole.Make(
            cadence: i == 5 ? Cadences.CadenceRole.Cantizans : null,
            entry: i <= 2 ? Entry(3, 0, Roles.ImitationEntryState.Unrealized) : null));

        var root = TwoSidedTreeBuilder.Build(new MelodyAsset
            {
                Bars = ImmutableArray<ChannelBar>.Empty,
                BarKind = Zylafaun.Services.Generators.GregorianChant.SurfaceBarKind.Metric,
                ChannelKey = 0,
                ResourceNameId = "A chant",
                TotalChronons = (ulong)(12 * W),
            },
            new List<(string, IReadOnlyList<IReadOnlyList<VoiceEvent>>)>
            {
                ("Soprano", new[] { soprano1, Notes(4 * W, 72, 71), soprano3 }),
                ("Alto", new[] { alto1, Notes(7 * W, 65, 67, 69, 67, 65) }),
            },
            (ulong)(12 * W), cantusSections: sections);

        Imitation.ImitationEntry Planned(int slot, int enteringOn, int pitch) =>
            new(slot, false, Array.Empty<Imitation.BreathTone>(), enteringOn,
                Array.Empty<Cadences.PlannedShape>(), new[] { new Cadences.PlannedPitch(enteringOn, -1, pitch) });
        var imitation = new List<Imitation.ImitationPlanEntry>
        {
            new(0, 0, new[] { Planned(0, 0, 72), Planned(1, 1, 65) }),
            new(2, 6, new[] { Planned(0, 6, 72) }),
        };
        Cadences.CadenceVoicePlan Part(int slot, Cadences.CadenceRole role, params (int Given, int Pitch)[] pins) =>
            new(slot, role, Cadences.CadenceDevice.None, Array.Empty<Cadences.PlannedShape>(),
                pins.Select(p => new Cadences.PlannedPitch(p.Given, -1, p.Pitch)).ToList());
        var cadences = new List<Cadences.CadencePlanEntry>
        {
            new(0, Cadences.CadenceGrade.Full, 62, new[]
            {
                Part(0, Cadences.CadenceRole.Cantizans, (2, 76), (3, 74)),
                Part(1, Cadences.CadenceRole.Basizans, (2, 67), (3, 69)),
            }),
            new(2, Cadences.CadenceGrade.Full, 62, new[]
            {
                Part(0, Cadences.CadenceRole.Cantizans, (10, 76), (11, 74)),
                Part(1, Cadences.CadenceRole.Altizans),
            }),
        };

        GenerationRecordWriter.Record(root, sections, given, imitation, cadences,
            new Dictionary<string, int> { ["Soprano"] = 0, ["Alto"] = 1 }, givenStatesSoggettoFirst: false);
        return root;
    }

    private static IReadOnlyList<DeepStructureNode> Phrases(DeepStructureNode root, string voice)
        => CantusTrunk.VoicesOf(root).Single(v => v.Name == voice).PhraseNodes;

    [Fact]
    public void A_phrase_record_says_which_planned_entry_and_close_were_given_up()
    {
        var root = Piece();
        var soprano = Phrases(root, "Soprano");
        var alto = Phrases(root, "Alto");

        // Section 1: the Soprano's entry was given up, its close written.
        Assert.True(soprano[0].PhraseRecord!.EntersWithSoggetto);
        Assert.True(soprano[0].PhraseRecord!.EntryDropped);
        Assert.False(soprano[0].PhraseRecord!.EntryNotAllAtPlannedPitch);
        Assert.Equal(2, soprano[0].PhraseRecord!.CloseNotesPlanned);
        Assert.Equal(2, soprano[0].PhraseRecord!.CloseNotesAtPlannedPitch);
        // The Alto's entry was kept as planned; no note of its close carries its part.
        Assert.True(alto[0].PhraseRecord!.EntersWithSoggetto);
        Assert.False(alto[0].PhraseRecord!.EntryDropped);
        Assert.False(alto[0].PhraseRecord!.EntryNotAllAtPlannedPitch);
        Assert.Equal("Basizans", alto[0].PhraseRecord!.PartInClose);
        Assert.Equal(2, alto[0].PhraseRecord!.CloseNotesPlanned);
        Assert.Equal(0, alto[0].PhraseRecord!.CloseNotesAtPlannedPitch);

        // Section 3: an entry standing with a tone changed is not given up, and says so; one
        // of the two planned notes of the close was written; a voice planned silent at the
        // close has nothing to give up.
        Assert.True(soprano[2].PhraseRecord!.EntersWithSoggetto);
        Assert.False(soprano[2].PhraseRecord!.EntryDropped);
        Assert.True(soprano[2].PhraseRecord!.EntryNotAllAtPlannedPitch);
        Assert.Equal("Cantizans", soprano[2].PhraseRecord!.PartInClose);
        Assert.Equal(2, soprano[2].PhraseRecord!.CloseNotesPlanned);
        Assert.Equal(1, soprano[2].PhraseRecord!.CloseNotesAtPlannedPitch);
        Assert.Equal("Altizans", alto[1].PhraseRecord!.PartInClose);
        Assert.Equal(0, alto[1].PhraseRecord!.CloseNotesPlanned);
        Assert.Equal(0, alto[1].PhraseRecord!.CloseNotesAtPlannedPitch);

        // Section 2: nothing was planned for the Soprano there.
        Assert.False(soprano[1].PhraseRecord!.EntersWithSoggetto);
        Assert.False(soprano[1].PhraseRecord!.EntryDropped);
        Assert.False(soprano[1].PhraseRecord!.EntryNotAllAtPlannedPitch);
        Assert.Null(soprano[1].PhraseRecord!.PartInClose);
        Assert.Equal(0, soprano[1].PhraseRecord!.CloseNotesPlanned);
    }

    [Fact]
    public void The_contents_say_it_and_the_file_keeps_it()
    {
        var root = Piece();
        string soprano = TreeNodeContents.Describe(root, Phrases(root, "Soprano")[0], null);
        Assert.Contains("An entry with the soggetto was planned at bar 1", soprano);
        Assert.Contains("it was given up, and the voice is free there", soprano);
        Assert.DoesNotContain("Enters with the soggetto", soprano);
        Assert.Contains("Part in the close: Cantizans", soprano);
        Assert.DoesNotContain("none of its notes was written", soprano);
        Assert.DoesNotContain("planned notes", soprano);

        string alto = TreeNodeContents.Describe(root, Phrases(root, "Alto")[0], null);
        Assert.Contains("Enters with the soggetto at bar 2", alto);
        Assert.DoesNotContain("not written at their planned pitch", alto);
        Assert.Contains("Part in the close: Basizans was planned; none of its notes was written", alto);

        string soprano3 = TreeNodeContents.Describe(root, Phrases(root, "Soprano")[2], null);
        Assert.Contains("Enters with the soggetto at bar 7, at the pitch of the first statement; some of its planned notes were not written at their planned pitch", soprano3);
        Assert.Contains("Part in the close: Cantizans; 1 of its 2 planned notes was written at its planned pitch", soprano3);

        string altoSilent = TreeNodeContents.Describe(root, Phrases(root, "Alto")[1], null);
        Assert.Contains("Part in the close: Altizans", altoSilent);
        Assert.DoesNotContain("planned notes", altoSilent);
        Assert.DoesNotContain("none of its notes", altoSilent);

        var composition = new Composition(surfaceChannelCount: 1, initialMeasureCount: 12) { GenerativeTree = root };
        string path = Path.Combine(Path.GetTempPath(), $"d508-7-{Guid.NewGuid():N}.zycomp");
        try
        {
            CompositionFileService.Save(composition, path, storeDerivedAnnotations: false, storeGenerativeTree: true);
            var back = new CompositionFormTreeRoot("Read back", CompositionFileService.Load(path).Composition.GenerativeTree!).RootNode;
            Assert.True(Phrases(back, "Soprano")[0].PhraseRecord!.EntryDropped);
            Assert.Equal(2, Phrases(back, "Alto")[0].PhraseRecord!.CloseNotesPlanned);
            Assert.Equal(0, Phrases(back, "Alto")[0].PhraseRecord!.CloseNotesAtPlannedPitch);
            Assert.False(Phrases(back, "Alto")[0].PhraseRecord!.EntryDropped);
            Assert.True(Phrases(back, "Soprano")[2].PhraseRecord!.EntryNotAllAtPlannedPitch);
            Assert.Equal(1, Phrases(back, "Soprano")[2].PhraseRecord!.CloseNotesAtPlannedPitch);
        }
        finally { File.Delete(path); }
    }
}
