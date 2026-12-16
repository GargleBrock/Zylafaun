using System;
using System.Linq;
using Xunit;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// D443 eighth amendment (his "yes" 2026-11-11 to: "we have the words. Can we figure out from
/// them where the accelerando should end and the ritardando begin? That is, where the arsis
/// ends and where the thesis begins"): the THESIS is the word carrying a cadence mark — the
/// ritardando and the notes kept from quickening begin at its first note, never more than eight
/// notes before the mark — and the ARSIS runs through the words before it. An Initium's mark
/// inside the phrase starts no thesis; a phrase ending on a recitation word keeps its thesis.
/// </summary>
public class ThesisByWordsTests
{
    private const ulong T32 = ChrononTime.CHRONONS_PER_32ND_NOTE;

    private static ChantMelodyGenerator.WordSchematic Word(MelodicSegmentKind kind)
        => new(kind, kind.ToString(), new ChantSchematic { Degrees = [0], Mode = 1, FinalisMidi = 62 });

    private static SchematicProcessorOutput Output(int[] lengths32, int pitch, bool markLast = false)
    {
        var flags = Enumerable.Repeat(ChantNoteFlags.StartOfNeume, lengths32.Length).ToArray();
        if (markLast) flags[^1] |= ChantNoteFlags.CadenceConfinal;
        return new()
        {
            Entries = [.. lengths32.Select(v => new TimedPitchEntry(pitch, 0, (ulong)v * T32, 0.5, 0))],
            NoteFlags = [.. flags],
        };
    }

    private static ChantMelodyGenerator.ChantUnitResult Unit(MelodicSegmentKind[] kinds, double thesis = 0.0, double arsis = 0.0)
        => new(ChantLevelKind.Antiphon, "u", 1, [.. kinds.Select(Word)], null, [0],
            PhraseThesis: [thesis], PhraseArsis: [arsis],
            PhraseArsisStrengths: [CadenceApproachSlowing.ArsisStrengths.Default]);

    private static int[] As32(ulong[] d) => d.Select(v => (int)(v / T32)).ToArray();

    [Fact]
    public void The_approach_begins_at_the_cadence_words_first_note_not_across_the_join()
    {
        // The cadence word starts shorter (6) than the recitation before it (7): before this
        // amendment its first note was raised across the join; now its own line already rises.
        var unit = Unit([MelodicSegmentKind.Tenor, MelodicSegmentKind.Termination]);
        var outputs = new[] { Output([7, 7, 7, 7], 69), Output([6, 8, 8, 9, 18], 62, markLast: true) };
        var planned = PhraseCadenceApproach.Plan(unit, w => outputs[w], T32);
        Assert.Null(planned[0]);
        Assert.Null(planned[1]);
    }

    [Fact]
    public void The_ritardando_is_the_cadence_words_own_and_doubles_it()
    {
        var unit = Unit([MelodicSegmentKind.Tenor, MelodicSegmentKind.Termination], thesis: 1.0);
        var outputs = new[] { Output([8, 8, 8, 8], 69), Output([8, 8, 8, 8], 62, markLast: true) };
        var planned = PhraseCadenceApproach.Plan(unit, w => outputs[w], T32);
        Assert.Null(planned[0]);                               // the recitation is not slowed
        var cadenceWord = As32(planned[1]!);
        Assert.True(cadenceWord[^1] >= 2 * cadenceWord[0], string.Join(",", cadenceWord));
    }

    [Fact]
    public void An_initiums_mark_inside_the_phrase_starts_no_ritardando()
    {
        // The initium's last note (6) carries a mark: it is neither raised nor slowed.
        var unit = Unit([MelodicSegmentKind.Initium, MelodicSegmentKind.Tenor, MelodicSegmentKind.Termination], thesis: 1.0);
        var outputs = new[]
        {
            Output([8, 8, 6], 65, markLast: true), Output([8, 8, 8], 69), Output([8, 8, 8, 8], 62, markLast: true),
        };
        var planned = PhraseCadenceApproach.Plan(unit, w => outputs[w], T32);
        Assert.Null(planned[0]);
        Assert.Null(planned[1]);
        Assert.NotNull(planned[2]);
    }

    [Fact]
    public void A_phrase_ending_on_a_recitation_word_keeps_its_ritardando_there()
    {
        var unit = Unit([MelodicSegmentKind.Initium, MelodicSegmentKind.Tenor], thesis: 1.0);
        var outputs = new[] { Output([8, 8, 8], 65), Output([8, 8, 8, 8], 69, markLast: true) };
        var planned = PhraseCadenceApproach.Plan(unit, w => outputs[w], T32);
        var recitation = As32(planned[1]!);
        Assert.True(recitation[^1] >= 2 * recitation[0], string.Join(",", recitation));
    }

    [Fact]
    public void The_accelerando_runs_through_the_word_before_the_cadence_word()
    {
        // A recitation of six notes right before the cadence word: before this amendment the
        // eight-note approach held all of it; now it quickens, its first note twice its fastest.
        var unit = Unit([MelodicSegmentKind.Tenor, MelodicSegmentKind.Termination], arsis: 1.0);
        var outputs = new[] { Output([16, 16, 16, 16, 16, 16], 69), Output([16, 16, 16, 16], 62, markLast: true) };
        var planned = PhraseCadenceApproach.Plan(unit, w => outputs[w], T32);
        var recitation = As32(planned[0]!);
        Assert.True(recitation.Skip(1).Min() < 16, string.Join(",", recitation));
        Assert.True(recitation[0] >= 2 * recitation.Skip(1).Min(), string.Join(",", recitation));
        Assert.Null(planned[1]);                               // the cadence word keeps its lengths
    }
}
