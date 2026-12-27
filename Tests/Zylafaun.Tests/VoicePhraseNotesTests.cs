using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Figures;
using Zylafaun.Services.Generators.Counterpoint.NoteRoles;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Notation;
using Zylafaun.Services.Serialization;
using Zylafaun.ViewModels;
using Zylafaun.Views;

namespace Zylafaun.Tests;

/// <summary>
/// D508 fifteenth amendment (2026-12-26, his "yes, show the voices' phrases in notation too"): the
/// notes a voice's phrase shows are the voice's own, as they stand in the score.
/// </summary>
public class VoicePhraseNotesTests
{
    private static long W => (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;
    private static long Q => W / 4;

    /// <summary>
    /// Two sections of four bars and two voices. The Alto rests for a bar, states the soggetto,
    /// sings on, and holds its last note a bar into the second section, where it states the soggetto
    /// twice. The Soprano is free.
    /// </summary>
    internal static (DeepStructureNode Root, Composition Score) Piece()
    {
        VoiceEvent Note(long at, long length, int pitch, bool soggetto = false) => new(at * Q, length * Q, pitch,
            Role: CounterpointNoteRole.Make(figure: soggetto ? FigureKind.Soggetto : null));
        VoiceEvent[] Statement(long at, int pitch) => new[] { 0, 3, 5, 3 }.Select((up, i) => Note(at + 2 * i, 2, pitch + up, soggetto: true)).ToArray();
        var alto = new IReadOnlyList<VoiceEvent>[]
        {
            Statement(4, 64).Append(Note(12, 1, 64)).Append(Note(14, 6, 62)).ToList(),
            Statement(20, 60).Take(3).Append(Note(26, 1, 62)).Concat(Statement(27, 62).Take(2)).Append(Note(31, 1, 60)).ToList(),
        };
        var soprano = new IReadOnlyList<VoiceEvent>[]
        {
            new[] { Note(0, 4, 69), Note(4, 8, 72), Note(12, 4, 71) }, new[] { Note(16, 8, 69), Note(24, 8, 67) },
        };
        var voices = new[] { ("Soprano", (IReadOnlyList<IReadOnlyList<VoiceEvent>>)soprano), ("Alto", alto) };
        var sections = new List<(ulong, ulong)> { (0, (ulong)(4 * W)), ((ulong)(4 * W), (ulong)(8 * W)) };
        var root = TwoSidedTreeBuilder.Build(new MelodyAsset
        {
            Bars = ImmutableArray<ChannelBar>.Empty, BarKind = SurfaceBarKind.Metric, ChannelKey = 0,
            ResourceNameId = "A chant", TotalChronons = (ulong)(8 * W),
        }, voices, (ulong)(8 * W), cantusSections: sections);
        GenerationRecordWriter.RecordMode(root, "Aeolian", "A");
        var score = PieceAssembler.AssembleBareVoices(
            voices.Select(v => (v.Item1, (IReadOnlyList<VoiceEvent>)v.Item2.SelectMany(p => p).ToList())).ToList(), "A piece").Composition;
        score.GenerativeTree = root;
        return (root, score);
    }

    internal static DeepStructureNode Phrase(DeepStructureNode root, string name) =>
        root.SelfAndDescendants().Single(n => n.Name == name);

    private static ZyNote NoteAt(Composition score, string staff, long crotchet) =>
        score.Measures.SelectMany(m => m.GetAllEvents()).OfType<ZyNote>()
            .Single(n => VoiceBranchNames.StaffName(score, n.Channel) == staff && n.AbsoluteStartTime == (ulong)(crotchet * Q));

    [Fact]
    public void A_phrase_has_its_voices_notes_with_their_rests_and_the_soggettos_marked()
    {
        var (root, score) = Piece();
        var first = VoicePhraseNotes.Of(score, root, Phrase(root, "Alto 1"))!;
        // The rest at the beginning is not taken in; the note held over the bar lines and past the
        // section is one note, and belongs to the phrase it begins in.
        Assert.Equal(new[] { (4L, 2L, 64), (6, 2, 67), (8, 2, 69), (10, 2, 67), (12, 1, 64), (14, 6, 62) },
            first.Notes.Select(n => ((long)n.Start / Q, (long)n.Length / Q, n.Pitch)));
        Assert.Equal(new[] { 0, 1, 2, 3 }, first.SoggettoNotes.Order());
        Assert.Equal("Alto 1", first.Title);
        Assert.Equal("Alto", VoiceBranchNames.StaffName(score, first.Channel!.Value));

        // Two statements in one phrase, a free note between them.
        var second = VoicePhraseNotes.Of(score, root, Phrase(root, "Alto 2"))!;
        Assert.Equal((ulong)(20 * Q), second.Notes[0].Start);
        Assert.Equal(new[] { 0, 1, 2, 4, 5 }, second.SoggettoNotes.Order());

        Assert.Empty(VoicePhraseNotes.Of(score, root, Phrase(root, "Soprano 1"))!.SoggettoNotes);
    }

    [Fact]
    public void Only_a_voices_phrase_has_notes()
    {
        var (root, score) = Piece();
        var phrases = CantusTrunk.VoicesOf(root).SelectMany(v => v.PhraseNodes).ToHashSet();
        Assert.Equal(4, phrases.Count);
        Assert.All(root.SelfAndDescendants(), n => Assert.Equal(phrases.Contains(n), VoicePhraseNotes.Of(score, root, n) is not null));
        // A score that holds other music has none of them.
        Assert.All(phrases, n => Assert.Null(VoicePhraseNotes.Of(new Composition(2, 8), root, n)));
    }

    /// <summary>The notes are the score's: an edit shows, and is told from no edit.</summary>
    [Fact]
    public void An_edit_of_the_score_is_followed()
    {
        var (root, score) = Piece();
        var alto = Phrase(root, "Alto 1");
        var before = VoicePhraseNotes.Of(score, root, alto)!;
        Assert.True(VoicePhraseNotes.Of(score, root, alto)!.IsWrittenAs(before));
        NoteAt(score, "Alto", 12).MidiNoteNum = 65;
        var after = VoicePhraseNotes.Of(score, root, alto)!;
        Assert.False(after.IsWrittenAs(before));
        Assert.Equal(65, after.Notes[4].Pitch);
        Assert.False(after.IsWrittenAs(null));
    }

    /// <summary>What the main window tells the Navigator: the score the Piano Roll holds, where the tree
    /// shown is that score's, also when both were read from a file.</summary>
    [Fact]
    public void The_score_of_a_tree_is_the_one_the_piano_roll_holds() => RunOnSta(() =>
    {
        var (root, score) = Piece();
        string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"d508-15-{Guid.NewGuid():N}.zycomp");
        try
        {
            CompositionFileService.Save(score, path, storeDerivedAnnotations: false, storeGenerativeTree: true);
            var opened = CompositionFileService.Load(path).Composition;
            var shown = new CompositionFormTreeRoot("Read back", opened.GenerativeTree!).RootNode;
            var roll = new PianoRollViewModel { Composition = opened };
            Assert.Same(opened, MainWindow.ScoreWithTree(roll, shown));
            Assert.Null(MainWindow.ScoreWithTree(roll, root));
            Assert.Null(MainWindow.ScoreWithTree(null, shown));
            foreach (string name in new[] { "Alto 1", "Alto 2", "Soprano 1", "Soprano 2" })
                Assert.True(VoicePhraseNotes.Of(opened, shown, Phrase(shown, name))!.IsWrittenAs(VoicePhraseNotes.Of(score, root, Phrase(root, name))), name);
        }
        finally { System.IO.File.Delete(path); }
    });

    /// <summary>The Piano Roll's keypad draws its keys, which needs a window's thread.</summary>
    private static void RunOnSta(Action body)
    {
        Exception? error = null;
        var t = new System.Threading.Thread(() => { try { body(); } catch (Exception ex) { error = ex; } });
        t.SetApartmentState(System.Threading.ApartmentState.STA);
        t.Start();
        t.Join();
        if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
    }

    /// <summary>A staff that has another name now, or shares its name, is known by the voice's notes.</summary>
    [Fact]
    public void A_renamed_staff_is_found_by_its_notes()
    {
        var (root, score) = Piece();
        int staff = VoicePhraseNotes.Of(score, root, Phrase(root, "Alto 1"))!.Channel!.Value;
        score.GetChannelMetadata(staff)!.Name = "Viola";
        Assert.Equal(staff, VoicePhraseNotes.Of(score, root, Phrase(root, "Alto 1"))!.Channel);
        foreach (int channel in score.Measures.SelectMany(m => m.GetAllEvents()).OfType<ZyNote>().Select(n => n.Channel).Distinct())
            score.GetChannelMetadata(channel)!.Name = "Alto";
        Assert.Equal(staff, VoicePhraseNotes.Of(score, root, Phrase(root, "Alto 1"))!.Channel);
    }

    /// <summary>The times of a tree made for a passage of the score are counted from the passage's
    /// start, which its generator's record gives; one from before that record shows no notes, rather
    /// than those of other bars.</summary>
    [Fact]
    public void A_tree_made_for_a_passage_finds_its_notes_in_the_passage()
    {
        var (root, _) = Piece();
        var later = CantusTrunk.VoicesOf(root).Select(v => (v.Name, (IReadOnlyList<VoiceEvent>)v.Nodes
            .Select(n => n.SourceNode).OfType<VoiceEvent>().Select(e => e with { StartChronons = e.StartChronons + 16 * W }).ToList())).ToList();
        var score = PieceAssembler.AssembleBareVoices(later, "Later").Composition;
        Assert.Null(VoicePhraseNotes.Of(score, root, Phrase(root, "Alto 1")));
        root.Generator = new GeneratorRecord { PassageStart = (ulong)(16 * W), PassageLength = (ulong)(8 * W) };
        var notes = VoicePhraseNotes.Of(score, root, Phrase(root, "Alto 1"))!.Notes;
        Assert.Equal((6, (ulong)(17 * W)), (notes.Count, notes[0].Start));
    }

    /// <summary>An opening whose notes carry no marks: the record says where the soggetto is, and the
    /// notes there follow it, one of them raised a semitone. Where they do not, none is said to be it.</summary>
    [Fact]
    public void A_statement_without_marks_is_known_by_the_record_and_its_pitches()
    {
        var (root, score) = Piece();
        var soprano = Phrase(root, "Soprano 1");
        CantusTrunk.Of(root)!.PlanSections = new List<PlanSectionRecord> { new() { Number = 1, Length = (ulong)(4 * W) } };
        var soggetto = CantusTrunk.Of(root)!.PlanSections![0].SoggettoPitches;
        soggetto.AddRange(new[] { 60, 58 });
        IReadOnlySet<int> Blue() => VoicePhraseNotes.Of(score, root, soprano)!.SoggettoNotes;
        Assert.Empty(Blue());
        soprano.PhraseRecord = new VoicePhraseRecord { Section = 1, EntersWithSoggetto = true, EntryStart = (ulong)Q, EntryIntervalSemitones = 12 };
        Assert.Equal(new[] { 1, 2 }, Blue().Order());
        soggetto[1] = 57;
        Assert.Empty(Blue());
        soggetto[1] = 58;
        soprano.PhraseRecord.EntryDropped = true;
        Assert.Empty(Blue());
        soprano.PhraseRecord.EntryDropped = false;
        soggetto.Add(57);   // one more than the phrase has notes for
        Assert.Empty(Blue());
    }

    /// <summary>
    /// D508 sixteenth amendment (2026-12-26, his "correct the phrases that still say 'enters' with the
    /// soggetto"): a phrase's Contents say what its notes hold. The record, which names the entry
    /// planned in the section, says the same thing in every one of these.
    /// </summary>
    [Fact]
    public void The_contents_say_what_the_notes_hold_and_not_what_was_planned()
    {
        var (root, score) = Piece();
        CantusTrunk.Of(root)!.PlanSections = new List<PlanSectionRecord> { new() { Number = 1, Length = (ulong)(4 * W) }, new() { Number = 2, Start = (ulong)(4 * W), Length = (ulong)(4 * W) } };
        CantusTrunk.Of(root)!.PlanSections![0].SoggettoPitches.AddRange(new[] { 57, 60, 62, 60 });
        var (one, two) = (Phrase(root, "Alto 1"), Phrase(root, "Alto 2"));
        one.PhraseRecord = new VoicePhraseRecord { Section = 1, EntersWithSoggetto = true, EntryStart = (ulong)(4 * Q), EntryIntervalSemitones = 5 };
        two.PhraseRecord = new VoicePhraseRecord { Section = 2 };
        string[] Lines(DeepStructureNode phrase) => TreeNodeContents.Describe(root, phrase, score).Replace("\r", "").Split('\n').Where(l => l.Contains("soggetto")).ToArray();
        void Mark(long crotchet, bool soggetto, ImitationEntryState state = ImitationEntryState.None, int point = 1, int ordinal = 0) =>
            NoteAt(score, "Alto", crotchet).Role = CounterpointNoteRole.Make(figure: soggetto ? FigureKind.Soggetto : null,
                entry: new ImitationEntryTag(point, ordinal, 2, 0, state, false, false, RefusalCode.None));
        const string free = "Free in this phrase: the voice does not state the soggetto";

        // Sung as planned; its interval is the notes' own. The first note stands before the entry's marks.
        foreach (long at in new long[] { 6, 8, 10 }) Mark(at, true, ImitationEntryState.Realized);
        Assert.Equal(new[] { "Enters with the soggetto at bar 2, a fifth above the first statement" }, Lines(one));
        // One of its notes at another pitch: the interval is the plan's.
        foreach (long at in new long[] { 4, 6, 10 }) Mark(at, true, ImitationEntryState.Unrealized);
        Mark(8, false, ImitationEntryState.Unrealized);
        Assert.Equal(new[] { "Enters with the soggetto at bar 2, a fourth above the first statement; some of its planned notes were not written at their planned pitch" }, Lines(one));
        // None of them at its planned pitch.
        foreach (long at in new long[] { 4, 6, 8, 10 }) Mark(at, false, ImitationEntryState.Unrealized);
        Assert.Equal(new[] { "An entry with the soggetto was planned at bar 2, a fourth above the first statement; none of its notes was written at its planned pitch" }, Lines(one));
        // Given up.
        foreach (long at in new long[] { 4, 6, 8, 10 }) Mark(at, false, ImitationEntryState.Abandoned);
        Assert.Equal(new[] { "An entry with the soggetto was planned at bar 2, a fourth above the first statement; it was given up, and the voice is free there" }, Lines(one));
        // An entry planned without a tone of the soggetto.
        foreach (long at in new long[] { 4, 6, 8, 10 }) Mark(at, false, ImitationEntryState.Realized);
        Assert.Equal(new[] { free }, Lines(one));

        // The second phrase, whose record says it is free, states the soggetto twice.
        Assert.Equal(new[] { "Enters with the soggetto at bar 6", "Enters with the soggetto at bar 7 beat 4" }, Lines(two));
        // The entry planned in the first section is sung in the second phrase, and told of there.
        foreach (long at in new long[] { 4, 6, 8, 10 }) NoteAt(score, "Alto", at).Role = NoteRoleRecord.Untagged;
        foreach (long at in new long[] { 20, 22, 24 }) Mark(at, true, ImitationEntryState.Realized, ordinal: 1);
        Assert.Equal(new[] { free }, Lines(one));
        Assert.Equal(new[] { "Enters with the soggetto at bar 6, a minor third above the first statement", "Enters with the soggetto at bar 7 beat 4" }, Lines(two));
        // Begun on the last note of the first phrase, it goes on in the second.
        Mark(14, true, ImitationEntryState.Realized, ordinal: 1);
        Assert.Equal(new[] { "Enters with the soggetto at bar 4 beat 3, a fourth above the first statement" }, Lines(one));
        Assert.Equal(new[] { "Goes on with the soggetto it began in Alto 1", "Enters with the soggetto at bar 7 beat 4" }, Lines(two));
    }

    /// <summary>Without the score the record speaks; an entry with no tone of the soggetto is none.</summary>
    [Fact]
    public void Without_the_score_an_entry_planned_without_a_tone_is_free()
    {
        var (root, _) = Piece();
        var one = Phrase(root, "Alto 1");
        one.PhraseRecord = new VoicePhraseRecord { Section = 1, EntersWithSoggetto = true, EntryStart = (ulong)(4 * Q) };
        Assert.Contains("Free in this phrase", TreeNodeContents.Describe(root, one, null));
        one.PhraseRecord.EntryIntervalSemitones = 7;
        Assert.Contains("Enters with the soggetto at bar 2, a fifth above the first statement", TreeNodeContents.Describe(root, one, null));
    }

    /// <summary>A voice's phrase stands in the score's own measures, whatever their time signature.</summary>
    [Fact]
    public void It_is_written_in_the_scores_measures()
    {
        var (four, three) = (new TimeSignature(4, 4), new TimeSignature(3, 4));
        ulong q = (ulong)Q;
        var phrase = new VoicePhraseNotation("Alto 1", 0,
            new[] { new NotatedNote(5 * q, 4 * q, 64), new NotatedNote(10 * q, q, 65), new NotatedNote(11 * q, 3 * q, 67) }, new HashSet<int> { 1 },
            new[] { (4 * q, 3 * q, three), (7 * q, 3 * q, three), (10 * q, 4 * q, four) });
        var (measures, written) = PhraseEngraver.Bars(phrase);
        Assert.Equal(new[] { (4 * q, 3 * q, three), (7 * q, 3 * q, three), (10 * q, 4 * q, four) },
            measures.Select(m => (m.StartTime, m.Duration, MeterLookup.SharedTime(m))));
        // The first note is tied over the bar line, two crotchets on each side of it.
        Assert.Equal(new[] { (q, 2 * q), (0UL, 2 * q) }, written[0].Select(n => (n.StartTime, n.MetricChronons!.Value)));
        Assert.Equal(new[] { 2, 1, 1 }, written.Select(n => n.Count));
        var picture = PhraseEngraver.Engrave(phrase, null, 1200, 100)!;
        Assert.Equal(new[] { 2, 1, 1 }, picture.NotePlaces.Select(n => n.Count));
    }
}
