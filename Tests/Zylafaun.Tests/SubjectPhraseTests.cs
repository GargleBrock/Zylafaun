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
using Zylafaun.Services.Generators.Counterpoint.Figures;
using Zylafaun.Services.Generators.Counterpoint.Form;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Midi;
using Zylafaun.Services.Playback;
using Zylafaun.Services.Serialization;
using Zylafaun.Views;

namespace Zylafaun.Tests;

/// <summary>
/// D508 eleventh amendment (2026-12-25, his "Yes, and it should display the phrase in notation on
/// the surface of the node when it is brought forward"): each section of the Cantus records which
/// phrase of the Cantus its subject was taken from, and says so in its contents.
/// </summary>
public class SubjectPhraseTests
{
    private static long W => (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;
    private static long Q => W / 4;

    /// <summary>A Cantus of three phrases: five notes from bar 1, then a crotchet's rest; four
    /// from the middle of bar 2, then a rest of two bars and a half; six from bar 6.</summary>
    internal static readonly (long Start, int[] Pitches)[] ThreePhrases =
    {
        (0, new[] { 57, 60, 62, 60, 57 }), (6 * Q, new[] { 60, 64, 62, 60 }), (5 * W, new[] { 62, 60, 59, 60, 59, 57 }),
    };

    internal static List<VoiceEvent> CantusNotes(long from = 0) => ThreePhrases
        .SelectMany(p => p.Pitches.Select((pitch, i) => new VoiceEvent(from + p.Start + i * Q, Q, pitch))).ToList();

    /// <summary>A plan of one section for each subject given: its first note in the Cantus, from
    /// 0, and how many tones it has.</summary>
    private static FormPlan Plan(params (int First, int Tones)[] subjects) => new(subjects.Select(s =>
        new FormPointPlan(4 * W, new MelodicFigure("subject", FigureKind.Soggetto, 0, Enumerable.Repeat(1, s.Tones - 1).ToList(),
            Enumerable.Repeat(Q, s.Tones).ToList(), s.First), 57, 57)).ToList());

    [Fact]
    public void A_section_names_the_phrase_its_subject_was_taken_from()
    {
        var source = new SubjectSourceLine(CantusNotes(), Q) { Plan = Plan((0, 4), (6, 3), (9, 4)) };

        var second = source.PhraseOfTheSubject(1, firstGivenIndex: 0, tonesStated: 3)!;
        Assert.Equal((2, 2, 2, 3), (second.Phrase, second.LastPhrase, second.SubjectFirstNote, second.SubjectNoteCount));
        Assert.Equal(ThreePhrases[1].Pitches, second.Notes.Select(n => n.Pitch));
        Assert.Equal((ulong)(6 * Q), second.Notes[0].Start);
        Assert.All(second.Notes, n => Assert.Equal((ulong)Q, n.Length));

        // A subject whose last tones were not stated is as long as its statement; one whose
        // statement is not known, as long as the plan's.
        Assert.Equal(2, source.PhraseOfTheSubject(0, 0, tonesStated: 2)!.SubjectNoteCount);
        Assert.Equal(4, source.PhraseOfTheSubject(0, 0, tonesStated: 0)!.SubjectNoteCount);
        Assert.Equal(4, source.PhraseOfTheSubject(2, 0, tonesStated: 9)!.SubjectNoteCount);
        // The closing passage sung again stands after the plan's last section: no subject.
        Assert.Null(source.PhraseOfTheSubject(3, 0, 4));
    }

    [Fact]
    public void A_subject_that_runs_past_its_phrase_takes_in_the_next()
    {
        var source = new SubjectSourceLine(CantusNotes(), Q) { Plan = Plan((3, 4)) };
        var both = source.PhraseOfTheSubject(0, 0, 4)!;
        Assert.Equal((1, 2, 4, 4), (both.Phrase, both.LastPhrase, both.SubjectFirstNote, both.SubjectNoteCount));
        Assert.Equal(9, both.Notes.Count);
    }

    /// <summary>Ruling C194: over a longer span the line goes on with the Cantus's own notes from
    /// its beginning; a subject taken from there is the Cantus's phrase all the same.</summary>
    [Fact]
    public void Where_the_line_is_the_Cantus_over_again_the_phrase_is_the_Cantuss_own()
    {
        int own = CantusNotes().Count;
        // The line's last note, a close on the final, stands where the Cantus has another note.
        var line = CantusNotes().Concat(CantusNotes(from: 8 * W).Take(8)).Append(new VoiceEvent(12 * W, W, 57)).ToList();
        var source = new SubjectSourceLine(line, Q, GoesOnAgainFrom: 8 * W) { Plan = Plan((5, 4), (own, 4), (own + 5, 4)) };

        var again = source.PhraseOfTheSubject(1, 0, 4)!;
        Assert.Equal((1, 1, 4, 5), (again.Phrase, again.SubjectFirstNote, again.SubjectNoteCount, again.Notes.Count));
        Assert.Equal(0UL, again.Notes[0].Start);
        // Three of the last subject's notes are the Cantus's; the fourth is the close.
        var last = source.PhraseOfTheSubject(2, 0, 4)!;
        Assert.Equal((2, 1, 3), (last.Phrase, last.SubjectFirstNote, last.SubjectNoteCount));
        Assert.Equivalent(source.PhraseOfTheSubject(0, 0, 4)!.Notes, last.Notes, strict: true);
    }

    /// <summary>Without a plan, each section is a phrase of the Cantus and its subject the notes
    /// at the head of it.</summary>
    [Fact]
    public void Without_a_plan_the_subject_is_the_point_of_imitations_own()
    {
        var source = new SubjectSourceLine(CantusNotes(), Q);
        var third = source.PhraseOfTheSubject(2, firstGivenIndex: 9, tonesStated: 5)!;
        Assert.Equal((3, 1, 5, 6), (third.Phrase, third.SubjectFirstNote, third.SubjectNoteCount, third.Notes.Count));
        Assert.Null(source.PhraseOfTheSubject(2, firstGivenIndex: -1, tonesStated: 5));
    }

    /// <summary>A plan cut from a Cantus by the composer's own builder: every subject's notes are
    /// found in the phrase it is said to come from.</summary>
    [Fact]
    public void The_plans_own_subjects_are_found_in_their_phrases()
    {
        var notes = CantusNotes();
        var mode = new ModeContext(Finalis: 57, PitchClasses: ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11), AllowFicta: true);
        var plan = ChantLedPlanBuilder.BuildBars(notes, mode, strict: false).Plan;
        var source = new SubjectSourceLine(notes, Q) { Plan = plan };
        for (int k = 0; k < plan.Points.Count; k++)
        {
            var subject = plan.Points[k].Soggetto;
            var phrase = source.PhraseOfTheSubject(k, 0, 0)!;
            Assert.Equal(notes.Skip(subject.FirstGivenIndex).Take(subject.ToneCount).Select(n => n.Pitch),
                phrase.Notes.Skip(phrase.SubjectFirstNote - 1).Take(phrase.SubjectNoteCount).Select(n => n.Pitch));
        }
    }

    /// <summary>A piece of three sections, each with the phrase its subject was taken from.</summary>
    internal static DeepStructureNode PieceWithSubjects()
    {
        var sections = new List<(ulong Start, ulong End)>
        {
            (0, (ulong)(4 * W)), ((ulong)(4 * W), (ulong)(8 * W)), ((ulong)(8 * W), (ulong)(12 * W)),
        };
        IReadOnlyList<VoiceEvent> Four(long start, int pitch)
            => new[] { 0, 2, 4, 2 }.Select((up, i) => new VoiceEvent(start + i * W, W, pitch + up)).ToList();
        var root = TwoSidedTreeBuilder.Build(new MelodyAsset
            {
                Bars = ImmutableArray<ChannelBar>.Empty,
                BarKind = SurfaceBarKind.Metric,
                ChannelKey = 0,
                ResourceNameId = "A chant",
                TotalChronons = (ulong)(12 * W),
            },
            new[] { ("Soprano", 69), ("Alto", 64) }.Select(v => (v.Item1,
                (IReadOnlyList<IReadOnlyList<VoiceEvent>>)new[] { Four(0, v.Item2), Four(4 * W, v.Item2), Four(8 * W, v.Item2) })).ToList(),
            (ulong)(12 * W), cantusSections: sections);
        GenerationRecordWriter.Record(root, sections, CantusNotes(), imitation: null, cadences: null,
            new Dictionary<string, int> { ["Soprano"] = 0, ["Alto"] = 1 }, givenStatesSubjectFirst: false);
        var source = new SubjectSourceLine(CantusNotes(), Q) { Plan = Plan((0, 4), (6, 3), (3, 4)) };
        foreach (var section in CantusTrunk.Of(root)!.PlanSections!)
        {
            section.SubjectPhrase = source.PhraseOfTheSubject(section.Number - 1, 0, 4);
            section.SubjectPitches.AddRange(section.SubjectPhrase!.Notes.Take(4).Select(n => n.Pitch));
        }
        GenerationRecordWriter.RecordMode(root, "Aeolian", "A");
        return root;
    }

    [Fact]
    public void The_contents_say_the_phrase_and_which_of_its_notes()
    {
        var root = PieceWithSubjects();
        var cantus = CantusTrunk.Of(root)!;
        string[] words =
        {
            "soggetto from phrase 1 of the Cantus, its notes 1 to 4;",
            "soggetto from phrase 2 of the Cantus, its notes 2 to 4;",
            "soggetto from phrases 1 to 2 of the Cantus, their notes 4 to 7;",
        };
        for (int i = 0; i < words.Length; i++)
        {
            Assert.Contains(words[i], TreeNodeContents.Describe(root, cantus.Children[i], null));
            Assert.Contains(words[i], TreeNodeContents.Describe(root, cantus, null));
        }

        // One note only; a subject no voice enters with; and a piece from before the record
        // says what it said.
        var first = cantus.PlanSections![0];
        first.NoVoiceEntersWithSubject = true;
        Assert.Contains("its notes 1 to 4, which no voice enters with;", TreeNodeContents.Describe(root, cantus.Children[0], null));
        first.NoVoiceEntersWithSubject = false;
        first.SubjectPhrase!.SubjectNoteCount = 1;
        Assert.Contains("phrase 1 of the Cantus, its note 1;", TreeNodeContents.Describe(root, cantus, null));
        first.SubjectPhrase = null;
        Assert.Contains("soggetto from the given line's notes at the head of the section;", TreeNodeContents.Describe(root, cantus.Children[0], null));
    }

    [Fact]
    public void The_file_keeps_it()
    {
        var root = PieceWithSubjects();
        var composition = new Composition(surfaceChannelCount: 1, initialMeasureCount: 12) { GenerativeTree = root };
        string path = Path.Combine(Path.GetTempPath(), $"d508-11-{Guid.NewGuid():N}.zycomp");
        try
        {
            CompositionFileService.Save(composition, path, storeDerivedAnnotations: false, storeGenerativeTree: true);
            var back = new CompositionFormTreeRoot("Read back", CompositionFileService.Load(path).Composition.GenerativeTree!).RootNode;
            Assert.Equivalent(CantusTrunk.Of(root)!.PlanSections, CantusTrunk.Of(back)!.PlanSections, strict: true);
        }
        finally { File.Delete(path); }
    }

    /// <summary>Ruling C164: a piece the search heard at half its lengths is put on the page at
    /// its own, the recorded phrase with it.</summary>
    [Fact]
    public void The_phrases_notes_go_back_to_the_pages_lengths_with_the_piece()
    {
        var root = PieceWithSubjects();
        var piece = new MultiVoicePiece(CantusNotes(), Array.Empty<ComposedVoice>(),
            new ModeContext(Finalis: 57, PitchClasses: ImmutableArray<int>.Empty, AllowFicta: true), root, Array.Empty<InterVoiceStrain>());
        ByLengthPitchTogetherWriting.MultipliedBy(piece, 2);
        var phrase = CantusTrunk.Of(root)!.PlanSections![1].SubjectPhrase!;
        Assert.Equal((ulong)(12 * Q), phrase.Notes[0].Start);
        Assert.All(phrase.Notes, n => Assert.Equal((ulong)(2 * Q), n.Length));
        Assert.Equal((ulong)(14 * Q), phrase.Notes[1].Start);
    }

    /// <summary>
    /// Run by hand (SUBJECT_PHRASES_FOLDER a folder of composed pieces, _OUT the report): what
    /// each section records of its subject's phrase, and whether the phrase's own notes agree
    /// with the subject as the voices stated it.
    /// </summary>
    [Fact]
    public void Reports_composed_pieces_when_asked()
    {
        string? folder = Environment.GetEnvironmentVariable("SUBJECT_PHRASES_FOLDER");
        string? outPath = Environment.GetEnvironmentVariable("SUBJECT_PHRASES_OUT");
        if (string.IsNullOrEmpty(folder) || string.IsNullOrEmpty(outPath)) return;
        var lines = new List<string>();
        foreach (string file in Directory.GetFiles(folder, "*.zycomp").OrderBy(f => f, StringComparer.Ordinal))
        {
            var piece = CompositionFileService.Load(file).Composition;
            var root = new CompositionFormTreeRoot("piece", piece.GenerativeTree!).RootNode;
            lines.Add("=== " + Path.GetFileNameWithoutExtension(file));
            foreach (var s in CantusTrunk.Of(root)?.PlanSections ?? new List<PlanSectionRecord>())
            {
                if (s.SubjectPhrase is not { } p)
                {
                    lines.Add($"Section {s.Number}: no phrase; {s.SubjectPitches.Count} subject pitches");
                    continue;
                }
                var taken = p.Notes.Skip(p.SubjectFirstNote - 1).Take(p.SubjectNoteCount).Select(n => n.Pitch).ToList();
                // The voices state it at their own pitch: compare the moves from note to note.
                static string Moves(IReadOnlyList<int> pitches) => string.Join(' ', pitches.Zip(pitches.Skip(1), (a, b) => Math.Sign(b - a)));
                bool agrees = Moves(taken) == Moves(s.SubjectPitches);
                if (s.SubjectPitches.Count == 0)
                    foreach (var made in CantusTrunk.MadeWith(root, CantusTrunk.SectionsOf(root)[s.Number - 1].Node))
                        lines.Add($"   {made.Name}: " + TreeNodeContents.Describe(root, made, null).Split("of the Cantus")[^1].Trim().Replace(Environment.NewLine, "; "));
                double bars = (p.Notes[^1].Start + p.Notes[^1].Length - p.Notes[0].Start) / (double)W;
                lines.Add($"Section {s.Number}: phrase {p.Phrase}{(p.LastPhrase > p.Phrase ? $" to {p.LastPhrase}" : "")}, {p.Notes.Count} notes, {bars:0.##} bars, "
                    + $"from bar {p.Notes[0].Start / (double)W + 1:0.##}; subject notes {p.SubjectFirstNote} to {p.SubjectFirstNote + p.SubjectNoteCount - 1}: "
                    + $"{string.Join(' ', taken)}; stated {string.Join(' ', s.SubjectPitches)}{(agrees ? "" : "   <-- NOT THE SAME MOVES")}; lengths in crotchets "
                    + string.Join(' ', p.Notes.Select(n => (n.Length / (double)Q).ToString("0.##"))));
                // As a click on the notes plays it (D508 twelfth amendment).
                var played = SubjectPhrasePlayer.NotesOf(p, piece);
                double tempo = SubjectPhrasePlayer.TempoAt(piece, s.Start);
                var voice = StaffMidiNumbers.SoundingChannels(piece).First(v => v.Value == played[0].Channel).Key;
                lines.Add($"   played: {played.Length} notes, {piece.GetChannelMetadata(voice)?.Name}, loudness {played[0].Velocity}, {tempo:0.#} crotchets a minute, "
                    + $"{played[^1].End / (double)Q * 60 / tempo:0.0} seconds");
            }
        }
        File.WriteAllLines(outPath, lines);
    }
}
