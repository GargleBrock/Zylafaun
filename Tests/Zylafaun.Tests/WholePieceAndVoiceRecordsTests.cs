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
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Serialization;
using Zylafaun.Views;

namespace Zylafaun.Tests;

/// <summary>
/// D508 ninth and tenth amendments (2026-12-22, his "If it's information that all voices share,
/// it should be in a node whose time domain is the entire composition", and his "Yes, build it
/// with that placement"), and D597 first amendment: the mode on the root; on the Cantus the voices'
/// preferences, the order they were composed in, and each voice's name, role, range and place.
/// </summary>
public class WholePieceAndVoiceRecordsTests
{
    private static long W => (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    private static IReadOnlyList<VoiceEvent> Notes(long start, params int[] pitches)
        => pitches.Select((p, i) => new VoiceEvent(start + i * W, W, p)).ToList();

    private static readonly (string Name, int Low, int High)[] Four =
        { ("Soprano", 60, 77), ("Alto", 52, 69), ("Tenor", 48, 65), ("Bass", 41, 60) };

    /// <summary>Four voices of four bars; the search took the Soprano, then the Bass, then the
    /// Alto and the Tenor together.</summary>
    private static DeepStructureNode Piece(ByLengthPitchTogetherWritingSettings? settings)
    {
        var root = TwoSidedTreeBuilder.Build(new MelodyAsset
            {
                Bars = ImmutableArray<ChannelBar>.Empty,
                BarKind = Zylafaun.Services.Generators.GregorianChant.SurfaceBarKind.Metric,
                ChannelKey = 0,
                ResourceNameId = "A chant",
                TotalChronons = (ulong)(4 * W),
            },
            Four.Select(v => (v.Name, (IReadOnlyList<IReadOnlyList<VoiceEvent>>)new[] { Notes(0, v.Low, v.Low + 2, v.Low + 4, v.Low + 2) })).ToList(),
            (ulong)(4 * W), cantusSections: new List<(ulong Start, ulong End)> { (0, (ulong)(4 * W)) });
        GenerationRecordWriter.RecordVoices(root,
            Four.Select((v, slot) => (v.Name, slot)).ToDictionary(p => p.Name, p => p.slot),
            Four.Select(v => new Ambitus(v.Low, v.High)).ToList(),
            new VoicesAsComposed(new[] { new[] { 0 }, new[] { 3 }, new[] { 2, 1 } }, new[] { 0, 1, 2, 3 }, LowestPlace: 3),
            settings);
        GenerationRecordWriter.RecordMode(root, "Aeolian", "A");
        return root;
    }

    private static TreeVoice Voice(DeepStructureNode root, string name)
        => CantusTrunk.VoicesOf(root).Single(v => v.Name == name);

    [Fact]
    public void Each_item_stands_on_its_own_node_and_on_no_other()
    {
        var settings = ByLengthPitchTogetherWritingSettings.ShippedFor("Aeolian");
        var root = Piece(settings);
        var cantus = CantusTrunk.Of(root)!;

        Assert.Equal("Aeolian", root.PieceMode!.Mode);
        Assert.Equal("A", root.PieceMode.Final);
        Assert.Equal(new[] { VoicePlace.Top, VoicePlace.Inner, VoicePlace.Bottom }, cantus.VoicePreferences!.Select(p => p.Place));
        for (int i = 0; i < 3; i++)
        {
            var set = cantus.VoicePreferences![i];
            Assert.Equal(settings.NoteLengthFactorsByVoice[i], new[] { set.CrotchetFactor, set.MinimFactor,
                set.DottedMinimFactor, set.SemibreveFactor, set.DottedSemibreveFactor, set.BreveFactor });
            Assert.Equal(settings.MovePrices.Step + settings.MovePricesByVoice[i][1], set.StepPrice);
            Assert.Equal(settings.MovePrices.Leap + settings.MovePricesByVoice[i][3], set.LargerLeapPrice);
        }
        Assert.Equal(new[] { new[] { "Soprano" }, new[] { "Bass" }, new[] { "Alto", "Tenor" } },
            cantus.VoicesInTheOrderComposed!.Select(g => g.Select(b => CantusTrunk.VoicesOf(root).Single(v => v.BranchIndex == b).Name).ToArray()));

        for (int i = 0; i < Four.Length; i++)
        {
            var own = Voice(root, Four[i].Name).RangeAndPlace!;
            Assert.Equal((Four[i].Low, Four[i].High, i + 1), (own.LowestPitch, own.HighestPitch, own.NumberFromTheTop));
            Assert.Equal(i == 0 ? VoicePlace.Top : i == 3 ? VoicePlace.Bottom : VoicePlace.Inner, own.Place);
        }

        foreach (var node in Everything(root))
        {
            Assert.Equal(ReferenceEquals(node, root), node.PieceMode is not null);
            Assert.Equal(ReferenceEquals(node, cantus), node.VoicePreferences is not null);
            Assert.Equal(ReferenceEquals(node, cantus), node.VoicesInTheOrderComposed is not null);
            Assert.Equal(ReferenceEquals(node, cantus), node.Voices is not null);
            Assert.Null(node.VoiceRangeAndPlace);
        }
    }

    [Fact]
    public void The_contents_say_it_with_the_voices_names_as_they_stand_now()
    {
        var root = Piece(ByLengthPitchTogetherWritingSettings.ShippedFor("Aeolian"));
        var cantus = CantusTrunk.Of(root)!;
        Voice(root, "Tenor").Name = "Tenor I";   // the voices take their staves' names after the records are written

        Assert.Contains("Mode: Aeolian, final A", TreeNodeContents.Describe(root, root, null));

        string shared = TreeNodeContents.Describe(root, cantus, null);
        Assert.Contains("  1. Soprano" + Environment.NewLine, shared);
        Assert.Contains("  2. Bass" + Environment.NewLine, shared);
        Assert.Contains("  3. Alto and Tenor I, together", shared);
        Assert.Contains("Preferences for the top voice:", shared);
        Assert.Contains("Preferences for the inner voices:", shared);
        Assert.Contains("Preferences for the bottom voice:", shared);
        Assert.Contains("The voices made from it:", shared);
        Assert.Contains("  Soprano: Soprano; range C4 to F5; the top voice" + Environment.NewLine
            + "  Alto: Alto; range E3 to A4; an inner voice, just above the Tenor I, number 2 from the top" + Environment.NewLine
            + "  Tenor I: Tenor; range C3 to F4; an inner voice, just above the Bass, number 3 from the top" + Environment.NewLine
            + "  Bass: Bass; range F2 to C4; the bottom voice" + Environment.NewLine, shared);
        // A phrase carries its voice's name as it stands now.
        Assert.Contains("Name: Tenor I 1", TreeNodeContents.Describe(root, Voice(root, "Tenor I").PhraseNodes[0], null));
        Assert.Contains("Voice: Tenor I", TreeNodeContents.Describe(root, Voice(root, "Tenor I").PhraseNodes[0], null));

        // The first writing technique has no preferences by voice: none on the Cantus.
        var older = Piece(settings: null);
        Assert.Null(CantusTrunk.Of(older)!.VoicePreferences);
        Assert.DoesNotContain("Preferences", TreeNodeContents.Describe(older, CantusTrunk.Of(older)!, null));
    }

    [Fact]
    public void The_file_keeps_it()
    {
        var root = Piece(ByLengthPitchTogetherWritingSettings.ShippedFor("Aeolian"));
        var composition = new Composition(surfaceChannelCount: 1, initialMeasureCount: 4) { GenerativeTree = root };
        string path = Path.Combine(Path.GetTempPath(), $"d508-10-{Guid.NewGuid():N}.zycomp");
        try
        {
            CompositionFileService.Save(composition, path, storeDerivedAnnotations: false, storeGenerativeTree: true);
            var back = new CompositionFormTreeRoot("Read back", CompositionFileService.Load(path).Composition.GenerativeTree!).RootNode;
            foreach (var (was, now) in Everything(root).Zip(Everything(back)))
                Assert.Equal(TreeNodeContents.Describe(root, was, null), TreeNodeContents.Describe(back, now, null));
            Assert.Equivalent(CantusTrunk.Of(root)!.VoicePreferences, CantusTrunk.Of(back)!.VoicePreferences, strict: true);
            Assert.Equivalent(CantusTrunk.Of(root)!.Voices, CantusTrunk.Of(back)!.Voices, strict: true);
            Assert.Equal(VoicePlace.Inner, Voice(back, "Alto").RangeAndPlace!.Place);
        }
        finally { File.Delete(path); }
    }

    /// <summary>
    /// Run by hand (WHOLE_PIECE_RECORDS_FOLDER a folder of composed pieces, _OUT the report,
    /// _BEFORE a folder of the same pieces from an earlier build): what each piece's tree
    /// records, any note outside its voice's recorded range, and whether the notes are the
    /// earlier piece's.
    /// </summary>
    [Fact]
    public void Reports_composed_pieces_when_asked()
    {
        string? folder = Environment.GetEnvironmentVariable("WHOLE_PIECE_RECORDS_FOLDER");
        string? outPath = Environment.GetEnvironmentVariable("WHOLE_PIECE_RECORDS_OUT");
        string? before = Environment.GetEnvironmentVariable("WHOLE_PIECE_RECORDS_BEFORE");
        if (string.IsNullOrEmpty(folder) || string.IsNullOrEmpty(outPath)) return;
        var lines = new List<string>();
        foreach (string file in Directory.GetFiles(folder, "*.zycomp").OrderBy(f => f, StringComparer.Ordinal))
        {
            var (score, root) = Read(file);
            var cantus = CantusTrunk.Of(root)!;
            lines.Add("=== " + Path.GetFileNameWithoutExtension(file));
            var voices = CantusTrunk.VoicesOf(root).ToList();
            var ordered = cantus.VoicesInTheOrderComposed?.SelectMany(g => g).OrderBy(b => b).ToList() ?? new List<int>();
            // D597 first amendment: every voice's phrases on the sections their records name,
            // meeting end to end but where the voice is silent through a whole section.
            int onTheirSections = 0, phrasesInAll = 0, pastTheirSection = 0, silentSections = 0;
            var sections = CantusTrunk.SectionsOf(root);
            foreach (var voice in voices)
            {
                ulong reached = 0;
                var heard = NotesOf(score, voice);
                foreach (var p in voice.Phrases)
                {
                    phrasesInAll++;
                    if (p.Section > 0 && ReferenceEquals(p.Node.Parent, sections[p.Section - 1].Node) && p.Node.PhraseRecord?.Section == p.Section) onTheirSections++;
                    if (p.Start > reached && sections.Any(s => s.Start == p.Start)
                        && !heard.Any(n => n.Start < p.Start && n.Start + n.Length > reached))
                        silentSections += sections.Count(s => s.Start >= reached && s.Start < p.Start);
                    else if (p.Start != reached) lines.Add($"   <-- {p.Node.Name} STARTS AT {p.Start}, NOT AT {reached}");
                    reached = p.Start + p.Node.Length;
                    if (p.Section > 0 && reached > sections[p.Section - 1].Start + sections[p.Section - 1].Node.Length) pastTheirSection++;
                }
                if (reached != root.Length) lines.Add($"   <-- {voice.Name} ENDS AT {reached}, THE PIECE AT {root.Length}");
            }
            lines.Add($"{sections.Count} sections; {onTheirSections} of {phrasesInAll} phrases stand on the section their record names, {pastTheirSection} end after it; a voice silent through a whole section, with no phrase on it: {silentSections}");
            lines.Add(ordered.SequenceEqual(voices.Where(v => v.RangeAndPlace is not null).Select(v => v.BranchIndex).OrderBy(b => b))
                ? "every voice stands once in the order" : "   <-- THE ORDER DOES NOT HOLD EACH VOICE ONCE");
            foreach (var voice in voices)
            {
                var pitches = NotesOf(score, voice).Select(n => n.Pitch).ToList();
                if (pitches.Count == 0) { lines.Add($"{voice.Name}: no notes found   <-- NO NOTES"); continue; }
                var own = voice.RangeAndPlace;
                int outside = own is null ? 0 : pitches.Count(p => p < own.LowestPitch || p > own.HighestPitch);
                foreach (var n in NotesOf(score, voice).Where(n => own is not null && (n.Pitch < own.LowestPitch || n.Pitch > own.HighestPitch)))
                    lines.Add($"   {voice.Name}: pitch {n.Pitch} in bar {n.Start / (ulong)W + 1}, crotchet {n.Start % (ulong)W / ((ulong)W / 4) + 1}; its phrase ends in bar "
                        + string.Join(", ", voice.PhraseNodes.Select(p => p.PhraseRecord).OfType<VoicePhraseRecord>().Select(r => cantus.PlanSections!.First(s => s.Number == r.Section))
                            .Where(s => n.Start >= s.Start && n.Start < s.Start + s.Length).Select(s => $"{(s.Start + s.Length - 1) / (ulong)W + 1}, closing on {s.ClosingTone}")));
                lines.Add($"{voice.Name}: {pitches.Count} notes {pitches.Min()} to {pitches.Max()}; recorded "
                    + (own is null ? "nothing   <-- NO RANGE" : $"{own.LowestPitch} to {own.HighestPitch}, {outside} notes outside"));
            }
            string earlier = Path.Combine(before ?? "", Path.GetFileName(file));
            if (before is not null && File.Exists(earlier))
            {
                var (scoreWas, rootWas) = Read(earlier);
                var was = CantusTrunk.VoicesOf(rootWas).Select(v => string.Join(' ', NotesOf(scoreWas, v))).ToList();
                lines.Add(was.SequenceEqual(voices.Select(v => string.Join(' ', NotesOf(score, v))))
                    ? "the notes are the earlier piece's" : "   <-- THE NOTES DIFFER FROM THE EARLIER PIECE'S");
            }
            lines.Add(TreeNodeContents.Describe(root, root, null));
            lines.Add(TreeNodeContents.Describe(root, cantus, null).Split("The plan every voice")[0].TrimEnd());
            foreach (var voice in voices) lines.Add(TreeNodeContents.Describe(root, voice.PhraseNodes[0], null));
        }
        File.WriteAllLines(outPath, lines);
    }

    private static (Composition Score, DeepStructureNode Root) Read(string file)
    {
        var score = CompositionFileService.Load(file).Composition;
        return (score, new CompositionFormTreeRoot("piece", score.GenerativeTree!).RootNode);
    }

    /// <summary>The notes on the staff the voice is named after.</summary>
    private static List<(ulong Start, ulong Length, int Pitch)> NotesOf(Composition score, TreeVoice voice)
    {
        var staff = score.GetSurfaceChannelsByScoreOrder()
            .FirstOrDefault(c => VoiceBranchNames.StaffName(score, c.ChannelIndex) == voice.Name);
        if (staff is null) return new();
        return score.Measures.SelectMany(m => m.GetChannelBar(staff.ChannelIndex)?.Events.OfType<ZyNote>() ?? Enumerable.Empty<ZyNote>())
            .OrderBy(n => n.AbsoluteStartTime).Select(n => (n.AbsoluteStartTime, n.MetricChronons ?? 0UL, n.MidiNoteNum)).ToList();
    }

    private static IEnumerable<DeepStructureNode> Everything(DeepStructureNode node) =>
        new[] { node }.Concat(node.Children.SelectMany(Everything));
}
