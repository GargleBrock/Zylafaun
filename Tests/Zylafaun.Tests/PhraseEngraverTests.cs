using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media.Imaging;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Notation;

namespace Zylafaun.Tests;

/// <summary>
/// D508 eleventh amendment (2026-12-25): the phrase of the Cantus a section's soggetto was taken
/// from, as one line of staff notation. Set PHRASE_ENGRAVER_OUT to a folder to get the pictures.
/// </summary>
public class PhraseEngraverTests
{
    private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE, W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    /// <summary>A phrase from its first note's place, in crotchets, and its (length, pitch) notes;
    /// a pitch of 0 is a rest.</summary>
    private static SoggettoPhraseRecord Phrase(int fromCrotchet, int soggettoFirst, int soggettoCount, params (int Length, int Pitch)[] notes)
    {
        var record = new SoggettoPhraseRecord { Phrase = 1, LastPhrase = 1, SoggettoFirstNote = soggettoFirst, SoggettoNoteCount = soggettoCount };
        ulong at = (ulong)fromCrotchet * Q;
        foreach (var (length, pitch) in notes)
        {
            if (pitch > 0) record.Notes.Add(new CantusNoteRecord { Start = at, Length = (ulong)length * Q, Pitch = pitch });
            at += (ulong)length * Q;
        }
        return record;
    }

    private static readonly PieceModeRecord Aeolian = new() { Mode = "Aeolian", Final = "A" };

    private static readonly (int, int)[] Short = { (2, 57), (2, 55), (2, 57), (2, 59), (1, 60), (4, 57) };

    // 39 notes over 21 bars, the longest measured.
    private static readonly (int, int)[] Long =
        new[] { 1, 2, 1, 2, 1, 3, 2, 4, 1, 2, 1, 4, 1, 2, 2, 1, 1, 1, 1, 3, 1, 1, 1, 3, 1, 1, 1, 2, 3, 4, 4, 3, 1, 3, 3, 1, 1, 4, 4 }
            .Select((length, i) => (length, new[] { 57, 59, 60, 62, 64, 65, 64, 62, 60, 59, 57, 55, 57, 60, 64, 67, 69, 67, 65, 64 }[i % 20])).ToArray();

    [Fact]
    public void A_note_past_a_bar_line_is_tied_and_the_first_bar_holds_no_rest()
    {
        // From the third crotchet: a semibreve over the bar line, a crotchet's rest, a crotchet.
        var (measures, written) = PhraseEngraver.Bars(Phrase(6, 1, 1, (4, 57), (1, 0), (1, 60)));

        Assert.Equal(2, measures.Count);
        Assert.Equal(W, measures[0].StartTime);
        var first = measures[0].GetChannelBar(0)!.Events.ToList();
        var head = Assert.IsType<ZyNote>(Assert.Single(first));
        Assert.Equal((2 * Q, 2 * Q, TieFlags.Right), (head.StartTime, head.MetricChronons!.Value, head.Tie));
        var second = measures[1].GetChannelBar(0)!.Events.ToList();
        Assert.Collection(second,
            e => Assert.Equal((0UL, 2 * Q, TieFlags.Left), (e.StartTime, e.MetricChronons!.Value, Assert.IsType<ZyNote>(e).Tie)),
            e => Assert.Equal((2 * Q, Q), (Assert.IsType<ZyRest>(e).StartTime, e.MetricChronons!.Value)),
            e => Assert.Equal((3 * Q, Q, TieFlags.None), (e.StartTime, e.MetricChronons!.Value, Assert.IsType<ZyNote>(e).Tie)));
        // Both parts of the tied note are the first note's.
        Assert.Equal(new[] { new[] { head, second[0] }, new[] { second[2] } }, written.Select(parts => parts.ToArray<ChannelEvent>()));
    }

    [Fact]
    public void The_notes_are_the_phrases_own_and_only_the_soggetto_is_coloured()
    {
        var (score, written) = PhraseEngraver.Build(Phrase(0, 2, 3, Short), Aeolian);
        var notes = score.Tracks[0].Staves[0].Bars.SelectMany(b => b.Voices[0].Beats).SelectMany(b => b.Notes).ToList();
        Assert.Equal(Short.Select(n => n.Item2), notes.Where(n => !n.IsTieDestination).Select(n => (int)n.RealValue));
        Assert.Equal(new[] { false, true, true, true, false }, notes.Where(n => !n.IsTieDestination).Take(5).Select(n => n.Style is not null));
        Assert.Equal(notes, written.SelectMany(n => n));
    }

    [Theory]
    [InlineData("Aeolian", "A", 0)]
    [InlineData("Hypodorian", "D", 0)]
    [InlineData("Dorian", "G", -1)]
    public void The_modes_letter_stands_for_the_mode_the_piece_was_composed_in(string mode, string final, int ownSignature)
    {
        var letters = PhraseEngraver.LettersOf(new PieceModeRecord { Mode = mode, Final = final });
        Assert.NotNull(letters?.ModeMark);
        Assert.Equal(ownSignature, letters!.ModeSignature);
        Assert.Null(PhraseEngraver.LettersOf(null));
        Assert.Null(PhraseEngraver.LettersOf(new PieceModeRecord { Mode = "", Final = "" }));
    }

    [Fact]
    public void The_picture_fills_the_room_it_is_given_with_the_soggetto_in_blue()
    {
        foreach (var (name, phrase) in new[]
                 {
                     ("short", Phrase(0, 1, 4, Short)), ("long", Phrase(3, 21, 4, Long)),
                     ("two phrases", Phrase(2, 4, 4, Short.Append((1, 0)).Concat(Short).ToArray())),
                 })
            foreach (var (width, height) in new[] { (1380, 110), (3100, 250), (800, 60) })
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                var picture = PhraseEngraver.Engrave(phrase, Aeolian, width, height)!.Picture;
                watch.Stop();
                Save($"{name} {width}x{height} in {watch.ElapsedMilliseconds} ms", picture);
                Assert.True(picture.IsFrozen);
                // As large as it can be: one side is the room's, neither passes it by more than rounding.
                Assert.InRange(picture.PixelWidth, 1, width * 1.03);
                Assert.InRange(picture.PixelHeight, 1, height * 1.03);
                Assert.True(picture.PixelWidth > width * 0.95 || picture.PixelHeight > height * 0.95,
                    $"{name}: {picture.PixelWidth} by {picture.PixelHeight} in {width} by {height}");
                Assert.True(BluePixels(picture) > 20, $"{name}: the soggetto is not blue");
            }
        Assert.Null(PhraseEngraver.Engrave(new SoggettoPhraseRecord(), Aeolian, 100, 100));
    }

    /// <summary>D508 thirteenth amendment: every note's place in the picture, one for each written
    /// part, left to right, none over another, and each with the note's ink in it: the soggetto's blue
    /// stands in the soggetto's places and nowhere else.</summary>
    [Fact]
    public void Each_notes_place_in_the_picture_is_told()
    {
        foreach (var (name, phrase) in new[] { ("short", Phrase(0, 1, 4, Short)), ("long", Phrase(3, 21, 4, Long)) })
            foreach (var (width, height) in new[] { (1380, 110), (3100, 250) })
            {
                var (picture, notes) = PhraseEngraver.Engrave(phrase, Aeolian, width, height)!;
                Assert.Equal(PhraseEngraver.Bars(phrase).Written.Select(n => n.Count), notes.Select(n => n.Count));
                var places = notes.SelectMany(n => n).ToList();
                Assert.All(places, p => Assert.True(p.Left >= -1 && p.Right <= picture.PixelWidth + 1 && p.Right - p.Left > 3, $"{name}: {p} in {picture.PixelWidth}"));
                Assert.All(places.Zip(places.Skip(1)), p => Assert.True(p.Second.Left > p.First.Left && p.Second.Left > p.First.Right - 2, $"{name}: {p.First} then {p.Second}"));

                var blue = notes.Skip(phrase.SoggettoFirstNote - 1).Take(phrase.SoggettoNoteCount).SelectMany(n => n).ToList();
                var columns = BlueColumns(picture);
                Assert.All(blue, p => Assert.Contains(columns, x => x >= p.Left - 1 && x <= p.Right + 1));
                Assert.All(places.Except(blue), p => Assert.DoesNotContain(columns, x => x >= p.Left + 1 && x <= p.Right - 1));
            }
    }

    private static List<int> BlueColumns(BitmapSource picture)
    {
        var pixels = new byte[picture.PixelWidth * picture.PixelHeight * 4];
        picture.CopyPixels(pixels, picture.PixelWidth * 4, 0);
        return Enumerable.Range(0, pixels.Length / 4).Where(i => pixels[i * 4 + 3] > 200 && pixels[i * 4] > 150 && pixels[i * 4 + 2] < 60)
            .Select(i => i % picture.PixelWidth).Distinct().ToList();
    }

    private static int BluePixels(BitmapSource picture)
    {
        var pixels = new byte[picture.PixelWidth * picture.PixelHeight * 4];
        picture.CopyPixels(pixels, picture.PixelWidth * 4, 0);
        return Enumerable.Range(0, pixels.Length / 4).Count(i => pixels[i * 4 + 3] > 200 && pixels[i * 4] > 150 && pixels[i * 4 + 2] < 60);
    }

    /// <summary>Several phrases engraved at the same time, as the sections in view ask for theirs.
    /// The first of all is among them: run by itself, this test is the first use of the engraver.</summary>
    [Fact]
    public void Several_can_be_engraved_at_once()
    {
        var together = new BitmapSource?[8];
        using var start = new System.Threading.Barrier(together.Length);
        var threads = Enumerable.Range(0, together.Length).Select(i => new System.Threading.Tasks.Task(() =>
        {
            start.SignalAndWait();
            together[i] = PhraseEngraver.Engrave(Phrase(0, 1, 4, Short), Aeolian, 1380, 110)?.Picture;
        }, System.Threading.Tasks.TaskCreationOptions.LongRunning)).ToArray();
        foreach (var t in threads) t.Start();
        Assert.True(System.Threading.Tasks.Task.WaitAll(threads, 20_000), "an engraving never ended");
        var alone = PhraseEngraver.Engrave(Phrase(0, 1, 4, Short), Aeolian, 1380, 110)!.Picture;
        Assert.All(together, p => Assert.Equal((alone.PixelWidth, alone.PixelHeight), (p!.PixelWidth, p.PixelHeight)));
    }

    private static void Save(string name, BitmapSource picture)
    {
        string? folder = Environment.GetEnvironmentVariable("PHRASE_ENGRAVER_OUT");
        if (string.IsNullOrEmpty(folder)) return;
        Directory.CreateDirectory(folder);
        // On white, as the node shows it.
        var white = new System.Windows.Media.DrawingVisual();
        using (var drawing = white.RenderOpen())
        {
            var all = new Rect(0, 0, picture.PixelWidth, picture.PixelHeight);
            drawing.DrawRectangle(System.Windows.Media.Brushes.White, null, all);
            drawing.DrawImage(picture, all);
        }
        var target = new RenderTargetBitmap(picture.PixelWidth, picture.PixelHeight, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
        target.Render(white);
        var encoder = new PngBitmapEncoder { Frames = { BitmapFrame.Create(target) } };
        using var file = File.Create(Path.Combine(folder, name + ".png"));
        encoder.Save(file);
    }
}
