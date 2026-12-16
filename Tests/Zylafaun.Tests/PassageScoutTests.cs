using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;

namespace Zylafaun.Tests;

/// <summary>
/// The scouting pass (ruling C165 and its amendments to the eleventh, 2026-12-02 and
/// 2026-12-03): the ordinary note and the limit, chant note lengths, the rests, the stretches
/// and their limits, the melody as the search hears it, and the passage's time map.
/// </summary>
public class PassageScoutTests
{
    private static readonly long C = PassageScout.Crotchet;
    private static readonly long Q = PassageScout.Crotchet / 2;

    /// <summary>A melody from (length, rest after it) pairs in chronons, the notes one after another.</summary>
    private static GivenMelodyOfThePassage Melody(string name, long start, params (long Length, long RestAfter)[] notes)
    {
        var list = new List<(long Start, long Length)>();
        long at = start;
        foreach (var (length, rest) in notes)
        {
            list.Add((at, length));
            at += length + rest;
        }
        return new GivenMelodyOfThePassage(name, list);
    }

    private static (long, long)[] Run(int count, long length) => Enumerable.Repeat((length, 0L), count).ToArray();

    private static (long, long)[] Then(IEnumerable<(long, long)> first, params IEnumerable<(long, long)>[] more)
        => first.Concat(more.SelectMany(x => x)).ToArray();

    private static (long, long)[] RestAfterLast((long Length, long RestAfter)[] notes, long rest)
    {
        var copy = notes.ToArray();
        copy[^1] = (copy[^1].Length, rest);
        return copy;
    }

    private static readonly Func<GivenMelodyRest, GivenMelodyRestAnswer> NeverAsked =
        _ => throw new InvalidOperationException("No rest should be put to the user here.");

    [Fact]
    public void The_ordinary_note_is_the_shortest_length_that_half_the_notes_do_not_exceed()
    {
        Assert.Equal(Q, PassageScout.OrdinaryNote(new[] { Q, Q, C, C }));
        Assert.Equal(C, PassageScout.OrdinaryNote(new[] { Q, C, C, C }));
        Assert.Equal(C, PassageScout.OrdinaryNote(new[] { Q, Q, C, C, C }));
        // The limit is never longer than a crotchet.
        Assert.Equal(C, PassageScout.LimitOf(new[] { 2 * C, 4 * C, 4 * C }));
    }

    [Fact]
    public void A_chant_in_crotchets_goes_on_as_before_and_nothing_is_asked()
    {
        var chant = Melody("chant", 0, Then(RestAfterLast(Run(8, C), 4 * C), RestAfterLast(Run(6, C), 8 * C), Run(10, 2 * C)));
        var scouting = PassageScout.Scout(new[] { chant }, 0, 16, NeverAsked);
        Assert.True(scouting.EveryMelodyInChantNoteLengths);
        Assert.True(scouting.AsNow);
        Assert.Equal(0, scouting.TimesAsked);
        Assert.Null(PassageTimeMap.From(scouting.Stretches));
    }

    [Fact]
    public void A_chant_in_quavers_is_a_chant_with_a_quaver_as_its_limit()
    {
        var chant = Melody("quaver chant", 0, Then(RestAfterLast(Run(20, Q), 4 * Q), Run(20, Q)));
        var scouting = PassageScout.Scout(new[] { chant }, 0, 16, NeverAsked);
        Assert.True(scouting.EveryMelodyInChantNoteLengths);
        Assert.False(scouting.AsNow);
        Assert.All(scouting.Stretches, s => Assert.Equal(Q, s.Limit));

        var map = PassageTimeMap.From(scouting.Stretches)!;
        Assert.Equal(1, map.Pieces);
        Assert.Equal(7 * C, map.ToSearch(7 * Q));          // the melody is heard at twice its lengths
        Assert.Equal(7 * Q, map.ToPage(7 * C));            // a generated crotchet stands as a quaver
        Assert.Equal(3 * Q + Q / 2, map.ToPage(3 * C + C / 2));
    }

    [Fact]
    public void A_rest_is_put_to_the_user_from_a_whole_notes_equivalent_and_the_choice_holds_up_to_two_measures()
    {
        // Not in chant note lengths (two quavers among crotchets), so the rests are put.
        var melody = Melody("melody", 0, Then(
            new[] { (Q, 0L), (Q, 0L) },
            RestAfterLast(Run(6, C), 2 * C),        // under a whole note: the program decides
            RestAfterLast(Run(6, C), 4 * C),        // a whole note: asked
            RestAfterLast(Run(6, C), 6 * C),        // under two measures: the choice holds
            RestAfterLast(Run(6, C), 8 * C),        // two measures: asked again
            Run(6, C)));
        var asked = new List<GivenMelodyRest>();
        var scouting = PassageScout.Scout(new[] { melody }, 0, 16, rest =>
        {
            asked.Add(rest);
            return new GivenMelodyRestAnswer(GivenMelodyRestChoice.HasLeft, AskEachTime: false);
        });
        Assert.False(scouting.EveryMelodyInChantNoteLengths);
        Assert.Equal(new[] { 4 * C, 8 * C }, asked.Select(r => r.Length));
        Assert.Equal(new[] { 4 * C, 6 * C, 8 * C }, scouting.RestDecisions.Select(d => d.Rest.Length));
        Assert.All(scouting.RestDecisions, d => Assert.Equal(GivenMelodyRestChoice.HasLeft, d.Choice));
        Assert.Equal(new[] { true, false, true }, scouting.RestDecisions.Select(d => d.Asked));
    }

    [Fact]
    public void Asked_each_time_where_the_user_wants_it()
    {
        var melody = Melody("melody", 0, Then(
            new[] { (Q, 0L), (Q, 0L) },
            RestAfterLast(Run(6, C), 4 * C), RestAfterLast(Run(6, C), 5 * C), Run(6, C)));
        int times = 0;
        var scouting = PassageScout.Scout(new[] { melody }, 0, 16, _ =>
        {
            times++;
            return new GivenMelodyRestAnswer(GivenMelodyRestChoice.SoundsThrough, AskEachTime: true);
        });
        Assert.Equal(2, times);
        Assert.Equal(2, scouting.TimesAsked);
    }

    [Fact]
    public void A_rest_of_two_measures_is_not_put_again_where_another_given_melody_sounds_through_it()
    {
        var resting = Melody("resting", 0, Then(
            new[] { (Q, 0L), (Q, 0L) },
            RestAfterLast(Run(4, C), 4 * C),        // asked: the choice then holds
            RestAfterLast(Run(4, C), 10 * C),       // two measures and more
            Run(4, C)));
        var through = Melody("through", 0, Run(40, C));
        var asked = new List<GivenMelodyRest>();
        Func<GivenMelodyRest, GivenMelodyRestAnswer> ask = rest =>
        {
            asked.Add(rest);
            return new GivenMelodyRestAnswer(GivenMelodyRestChoice.SoundsThrough, AskEachTime: false);
        };
        PassageScout.Scout(new[] { resting, through }, 0, 16, ask);
        Assert.Single(asked);

        // Alone, the same melody is asked about again at its two-measure rest.
        asked.Clear();
        PassageScout.Scout(new[] { resting }, 0, 16, ask);
        Assert.Equal(2, asked.Count);
    }

    [Theory]
    [InlineData(12, true)]
    [InlineData(16, false)]
    [InlineData(24, false)]
    public void A_stretch_takes_a_limit_of_its_own_only_with_given_notes_enough(int least, bool quaverStretchHasItsOwn)
    {
        // Twenty-four crotchets with one pair of quavers, a rest of two measures, fourteen quavers.
        var melody = Melody("melody", 0, Then(
            Run(10, C), new[] { (Q, 0L), (Q, 0L) }, RestAfterLast(Run(13, C), 8 * C), Run(14, Q)));
        var scouting = PassageScout.Scout(new[] { melody }, 0, least,
            _ => new GivenMelodyRestAnswer(GivenMelodyRestChoice.HasLeft, AskEachTime: false));
        var stretches = scouting.Stretches.Where(s => s.End > s.Start).ToList();
        Assert.Equal(3, stretches.Count);                       // the melody, no melody, the melody
        Assert.Equal(C, stretches[0].Limit);
        Assert.True(stretches[0].LimitIsItsOwn);
        Assert.Empty(stretches[1].Melodies);
        Assert.Equal(C, stretches[1].Limit);                    // no given melody: the limit before is kept
        Assert.False(stretches[1].LimitIsItsOwn);
        Assert.Equal(14, stretches[2].GivenNotes);
        Assert.Equal(quaverStretchHasItsOwn, stretches[2].LimitIsItsOwn);
        Assert.Equal(quaverStretchHasItsOwn ? Q : C, stretches[2].Limit);
    }

    [Fact]
    public void Before_the_first_given_melody_enters_the_limit_is_that_of_the_first_stretch_to_come()
    {
        var melody = Melody("late", 8 * Q, Then(Run(20, Q), new[] { (Q / 2, 0L), (Q / 2, 0L) }));
        var scouting = PassageScout.Scout(new[] { melody }, 0, 16, null);
        Assert.Equal(0, scouting.Stretches[0].Start);
        Assert.Empty(scouting.Stretches[0].Melodies);
        Assert.Equal(Q, scouting.Stretches[0].Limit);
    }

    [Fact]
    public void The_time_map_is_in_pieces_where_the_limit_changes_and_goes_there_and_back()
    {
        var melody = Melody("melody", 0, Then(
            Run(10, C), new[] { (Q, 0L), (Q, 0L) }, RestAfterLast(Run(13, C), 8 * C), Run(14, Q)));
        var scouting = PassageScout.Scout(new[] { melody }, 0, 12,
            _ => new GivenMelodyRestAnswer(GivenMelodyRestChoice.HasLeft, AskEachTime: false));
        var map = PassageTimeMap.From(scouting.Stretches)!;
        Assert.Equal(2, map.Pieces);
        long quaversBegin = 24 * C + 8 * C;                     // on the page
        Assert.Equal(quaversBegin, map.ToSearch(quaversBegin)); // a crotchet is a crotchet up to there
        Assert.Equal(quaversBegin + 6 * C, map.ToSearch(quaversBegin + 6 * Q));
        foreach (long page in new[] { 0, 5 * C, quaversBegin, quaversBegin + 3 * Q, quaversBegin + 14 * Q })
            Assert.Equal(page, map.ToPage(map.ToSearch(page)));
    }

    [Fact]
    public void The_search_hears_a_note_from_the_first_beat_at_which_it_sounds()
    {
        VoiceEvent Note(long start, long length, int pitch) => new(start, length, pitch);
        // A crotchet, two quavers, a crotchet; then a dotted crotchet and a quaver.
        var melody = new[]
        {
            Note(0, C, 60), Note(C, Q, 62), Note(C + Q, Q, 64), Note(2 * C, C, 65),
            Note(3 * C, C + Q, 67), Note(4 * C + Q, Q, 65), Note(5 * C, C, 64),
        };
        var heard = PassageScout.HeardOnTheBeat(melody, out int notHeard);
        Assert.Equal(2, notHeard);                              // the second quaver, and the quaver after the dot
        Assert.Equal(new[] { 60, 62, 65, 67, 64 }, heard.Select(e => e.Pitch));
        Assert.Equal(new[] { 0, C, 2 * C, 3 * C, 5 * C }, heard.Select(e => e.StartChronons));
        Assert.Equal(new[] { C, C, C, 2 * C, C }, heard.Select(e => e.LengthChronons));

        // A melody already on the beat in whole crotchets is returned as it is.
        var plain = new[] { Note(0, C, 60), Note(C, 2 * C, 62) };
        Assert.Same(plain, PassageScout.HeardOnTheBeat(plain, out int none));
        Assert.Equal(0, none);
    }
}
