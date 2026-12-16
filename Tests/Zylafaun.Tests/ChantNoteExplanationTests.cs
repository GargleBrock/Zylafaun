using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Cadence;
using Zylafaun.Services.Generators.GregorianChant.NoteRoles;
using Zylafaun.Services.Generators.GregorianChant.Words;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// D483 (2026-11-10): every generated chant note says where it came from and why it was
/// chosen — the Annotations tab's Source and Why chosen lines, read from the note's chant
/// role record and its progenitor link. The notes a closing rule adds to reach the final read
/// as added steps (not as the word's own supply, nor as cell notes), a profile word's closing
/// figure counts its notes, and the word's source tag travels with every note.
/// </summary>
public class ChantNoteExplanationTests
{
    private static ChantSchematic Word(
        ImmutableArray<int> degrees, ChantNoteOrigin route, int cellRegionStart = -1,
        MelodicClosurePolicy closure = MelodicClosurePolicy.PreserveGeneratedEnding,
        string? tag = null, MelodicSegmentKind kind = MelodicSegmentKind.Mediatio)
        => new()
        {
            Degrees = degrees,
            NoteFlags = [.. degrees.Select((_, i) => i == 0 ? ChantNoteFlags.StartOfWord
                : i == degrees.Length - 1 ? ChantNoteFlags.CadenceFinal : ChantNoteFlags.None)],
            Mode = 1,
            FinalisMidi = 62,
            SegmentKind = kind,
            ClosurePolicy = closure,
            SupplyRoute = route,
            CellRegionStart = cellRegionStart,
            CentoReference = tag,
            CadentialRole = CadentialEventRole.Mediatio,
        };

    private static ImmutableArray<TimedPitchEntry> Emit(ChantSchematic schematic)
    {
        var processor = new SchematicProcessor { Length = 3840, TargetChannel = 0 };
        processor.Process(schematic);
        Assert.NotNull(processor.Output);
        return processor.Output!.Entries;
    }

    private static ChantNoteRole RoleOf(TimedPitchEntry entry)
    {
        var view = ChantNoteRole.Read(entry.Role);
        Assert.NotNull(view);
        return view!.Value;
    }

    [Fact]
    public void Notes_added_to_reach_the_final_read_as_added_steps_not_as_the_words_supply()
    {
        // A walked word ending on degree 2 under ForceFinalis gains two steps (1, 0).
        var walked = Emit(Word([4, 3, 2], ChantNoteOrigin.StochasticWalker,
            closure: MelodicClosurePolicy.ForceFinalis));
        Assert.Equal(5, walked.Length);
        Assert.Equal(ChantNoteOrigin.StochasticWalker, RoleOf(walked[2]).Origin);
        Assert.Equal(ChantNoteOrigin.FinalisBridge, RoleOf(walked[3]).Origin);
        Assert.Equal(ChantNoteOrigin.FinalisBridge, RoleOf(walked[4]).Origin);

        // After a cell they were read as the cell's own notes; now they are the steps.
        var celled = Emit(Word([4, 3, 2], ChantNoteOrigin.StochasticWalker, cellRegionStart: 1,
            closure: MelodicClosurePolicy.ForceFinalis, tag: "cell:Mediatio/Tenor@m1"));
        Assert.Equal(ChantNoteOrigin.AuthoredCell, RoleOf(celled[2]).Origin);
        Assert.Equal(2, RoleOf(celled[2]).FormulaPosition);
        Assert.Equal(ChantNoteOrigin.FinalisBridge, RoleOf(celled[3]).Origin);
        Assert.Equal(0, RoleOf(celled[3]).FormulaPosition);
        Assert.Equal("step to the final, added after the word",
            ChantNoteExplanation.Source(RoleOf(celled[4]), celled[4].ProgenitorLink));
    }

    [Fact]
    public void A_profile_words_closing_figure_stays_the_profiles_and_counts_its_notes()
    {
        var notes = Emit(Word([2, 3, 1, 0], ChantNoteOrigin.WordProfile, cellRegionStart: 2,
            tag: "profile:Gregorian figure"));
        Assert.All(notes, e => Assert.Equal(ChantNoteOrigin.WordProfile, RoleOf(e).Origin));
        Assert.Equal(0, RoleOf(notes[1]).FormulaPosition);
        Assert.Equal(1, RoleOf(notes[2]).FormulaPosition);
        Assert.Equal(2, RoleOf(notes[3]).FormulaPosition);
        Assert.Equal("closing figure of a profile word, note 2",
            ChantNoteExplanation.Source(RoleOf(notes[3]), notes[3].ProgenitorLink));
        // notes[3] ends the word on the final and carries the cadence flag: it arrives.
        Assert.Contains(ChantNoteExplanation.Why(RoleOf(notes[2]), notes[2].ProgenitorLink),
            l => l == "It belongs to the closing figure that leads into the cadence: note 1 of it.");
    }

    [Fact]
    public void Each_note_carries_its_degree_and_mode()
    {
        var notes = Emit(Word([4, 3, 2], ChantNoteOrigin.StochasticWalker,
            closure: MelodicClosurePolicy.ForceFinalis));
        Assert.Equal(new[] { 4, 3, 2, 1, 0 }, notes.Select(e => e.ProgenitorLink!.Value.Degree!.Value).ToArray());
        Assert.All(notes, e => Assert.Equal(1, e.ProgenitorLink!.Value.Mode));
    }

    [Fact]
    public void The_words_source_tag_travels_with_every_note()
    {
        var notes = Emit(Word([3, 2, 1], ChantNoteOrigin.StochasticWalker, cellRegionStart: 1,
            tag: "cell:PhraseFinal/ModeFinal@m3", kind: MelodicSegmentKind.Termination));
        Assert.All(notes, e => Assert.Equal("cell:PhraseFinal/ModeFinal@m3", e.ProgenitorLink?.SourceTag));
    }

    [Fact]
    public void A_mediatio_arrival_on_the_reciting_tone_says_what_it_is()
    {
        var role = ChantNoteRole.Read(ChantNoteRole.Make(
            noteFlags: ChantNoteFlags.CadenceFinal, origin: ChantNoteOrigin.AuthoredCell,
            cadentialRole: CadentialEventRole.Mediatio, formulaPosition: 2))!.Value;
        var link = new ProgenitorLink(System.Guid.NewGuid(), "w", 4, MelodicSegmentKind.Mediatio,
            PhraseComponentKind.StableRecitation, SourceTag: "cell:Mediatio/Tenor@m1", Degree: 4, Mode: 1);

        Assert.Equal("mediatio cell, note 2", ChantNoteExplanation.Source(role, link));
        Assert.Equal(
            new[]
            {
                "It is the arrival note of the mediatio, the cadence in the middle of the phrase.",
                "It is the reciting tone of mode 1 (Dorian).",
            },
            ChantNoteExplanation.Why(role, link));
    }

    [Fact]
    public void A_cell_note_before_the_arrival_leads_into_it()
    {
        var role = ChantNoteRole.Read(ChantNoteRole.Make(origin: ChantNoteOrigin.AuthoredCell, formulaPosition: 1))!.Value;
        var link = new ProgenitorLink(System.Guid.NewGuid(), "w", 3, MelodicSegmentKind.Termination,
            PhraseComponentKind.Cadential, SourceTag: "cell:PhraseFinal/ModeFinal@m1", Degree: 1, Mode: 1);
        Assert.Equal(new[] { "It leads into the arrival of the phrase's final cadence: note 1 of the phrase-final cell." },
            ChantNoteExplanation.Why(role, link));
    }

    [Fact]
    public void The_final_and_the_word_accent_are_named()
    {
        var role = ChantNoteRole.Read(ChantNoteRole.Make(
            noteFlags: ChantNoteFlags.StartOfWord | ChantNoteFlags.AccentWord,
            origin: ChantNoteOrigin.StochasticWalker))!.Value;
        var link = new ProgenitorLink(System.Guid.NewGuid(), "w", 0, MelodicSegmentKind.Initium,
            PhraseComponentKind.Intonation, Degree: 0, Mode: 3);
        Assert.Equal(
            new[]
            {
                "It is the final of mode 3 (Phrygian), the note the mode comes to rest on.",
                "It carries the word's accent.",
                "It begins the phrase's opening.",
            },
            ChantNoteExplanation.Why(role, link));
    }

    [Fact]
    public void A_note_with_no_function_has_no_why_lines_and_no_line_tells_how_the_engine_worked()
    {
        // A plain walked note in the middle of a Body word, on no structural degree.
        var plain = ChantNoteRole.Read(ChantNoteRole.Make(origin: ChantNoteOrigin.StochasticWalker))!.Value;
        var link = new ProgenitorLink(System.Guid.NewGuid(), "w", 2, MelodicSegmentKind.Body,
            PhraseComponentKind.Progressive, Degree: 2, Mode: 1);
        Assert.Empty(ChantNoteExplanation.Why(plain, link));

        foreach (ChantNoteOrigin origin in System.Enum.GetValues<ChantNoteOrigin>())
            foreach (var line in ChantNoteExplanation.Why(ChantNoteRole.Read(ChantNoteRole.Make(origin: origin, formulaPosition: 2))!.Value,
                         link with { SourceTag = "word store:Mediation|m1|37|12|58" }))
                Assert.DoesNotMatch("walker|weights|word store|stored|profile|tables|drawn", line);
    }

    [Fact]
    public void The_note_before_a_cell_reads_as_its_approach()
    {
        var role = ChantNoteRole.Read(ChantNoteRole.Make(origin: ChantNoteOrigin.StochasticWalker))!.Value;
        var link = new ProgenitorLink(System.Guid.NewGuid(), "w", 0, MelodicSegmentKind.Termination,
            PhraseComponentKind.Cadential, SourceTag: "cell:PhraseFinal/ModeFinal@m1");
        Assert.Equal("walked approach to the phrase-final cell", ChantNoteExplanation.Source(role, link));
    }

    [Fact]
    public void A_stored_word_is_named_as_one_in_the_source_line()
    {
        var entry = new WordStoreEntry(WordStorePosition.Mediation, 1, [2, 1, 0], [1, 2], 37, 12);
        string tag = ChantWordProjectionEngine.WordStoreTag(entry, 58);
        Assert.Equal("word store:Mediation|m1|37|12|58", tag);

        var role = ChantNoteRole.Read(ChantNoteRole.Make(origin: ChantNoteOrigin.CorpusWordQuery))!.Value;
        var link = new ProgenitorLink(System.Guid.NewGuid(), "w", 1, MelodicSegmentKind.Mediatio,
            PhraseComponentKind.Progressive, SourceTag: tag);
        Assert.Equal("stored chant word, Mediatio word", ChantNoteExplanation.Source(role, link));
    }

    [Fact]
    public void A_note_written_before_the_tags_still_explains_itself()
    {
        // No link, no tag (an older note): the lines fall back to what the role record holds.
        var role = ChantNoteRole.Read(ChantNoteRole.Make(
            noteFlags: ChantNoteFlags.CadenceFinal, origin: ChantNoteOrigin.AuthoredCell,
            cadentialRole: CadentialEventRole.Terminatio, formulaPosition: 1))!.Value;
        Assert.Equal("authored cell, note 1", ChantNoteExplanation.Source(role, null));
        var walked = ChantNoteRole.Read(ChantNoteRole.Make(origin: ChantNoteOrigin.StochasticWalker))!.Value;
        Assert.Equal("stochastic walk", ChantNoteExplanation.Source(walked, null));
        Assert.Equal(new[] { "It is the arrival note of the terminatio, the phrase's final cadence." },
            ChantNoteExplanation.Why(role, null));
    }

    [Fact]
    public void Every_line_stays_short_enough_to_read_unwrapped()
    {
        // D429: the tab never wraps; keep each line within about a hundred characters.
        var link = new ProgenitorLink(System.Guid.NewGuid(), "w", 0, MelodicSegmentKind.EmphaticFinalisLandingClosure,
            PhraseComponentKind.MelismaticSummary, SourceTag: "word store:Cadence|m8|1234|567|8901");
        foreach (ChantNoteOrigin origin in System.Enum.GetValues<ChantNoteOrigin>())
        {
            var role = ChantNoteRole.Read(ChantNoteRole.Make(
                noteFlags: ChantNoteFlags.CadenceFinal, origin: origin,
                cadentialRole: CadentialEventRole.Terminatio, formulaPosition: 3,
                isRepercussionRepetition: true))!.Value;
            Assert.All(ChantNoteExplanation.Why(role, link), l => Assert.True(l.Length <= 110, $"{origin}: {l}"));
            if (origin != ChantNoteOrigin.Unknown)
                Assert.DoesNotContain("not recorded", ChantNoteExplanation.Source(role, link));
        }
    }
}
