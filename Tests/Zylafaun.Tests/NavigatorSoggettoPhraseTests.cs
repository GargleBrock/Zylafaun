using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Views;
using Zylafaun.Views.Help;

namespace Zylafaun.Tests;

/// <summary>
/// D508 eleventh amendment (2026-12-25, his "Yes, and it should display the phrase in notation on
/// the surface of the node when it is brought forward"): a section brought forward shows on its
/// face the phrase of the Cantus its soggetto was taken from.
/// </summary>
public class NavigatorSoggettoPhraseTests
{
    [Fact]
    public void A_section_brought_forward_shows_its_phrase_until_the_view_goes_back()
    {
        var root = SoggettoPhraseTests.PieceWithSoggetti();
        WithNavigator(root, navigator =>
        {
            var sections = CantusTrunk.SectionsOf(root).Select(s => s.Node).ToList();
            Settle(navigator);
            AssertNoPhrase(navigator, "the whole tree in view");

            foreach (var section in sections)
            {
                DoubleClick(navigator, section);
                PumpUntil(() => navigator.PhraseShownOn(section) is not null, $"{section.Name} shows no phrase");
                // Only sections show one where there is no score, and the neighbours theirs as near as they stand.
                Assert.All(navigator.RenderedBoxes().Select(b => b.Node).Where(n => !sections.Contains(n)),
                    n => Assert.Null(navigator.PhraseShownOn(n)));
                WritePictureWhenAsked(navigator, "phrase on " + section.Name);
            }

            var emptyCorner = new Point(5, 5);
            Assert.Null(navigator.HitTestNodeOrLabel(emptyCorner));
            navigator.LeftClickAt(emptyCorner);
            PumpUntil(() => sections.All(s => navigator.PhraseShownOn(s) is null), "the phrase stayed");
            Settle(navigator);
            AssertNoPhrase(navigator, "gone back");
        });
    }

    [Fact]
    public void The_plate_with_the_phrase_stays_inside_the_view()
    {
        var root = SoggettoPhraseTests.PieceWithSoggetti();
        WithNavigator(root, navigator =>
        {
            var section = CantusTrunk.SectionsOf(root)[1].Node;
            DoubleClick(navigator, section);
            PumpUntil(() => navigator.PhraseShownOn(section) is not null, "no phrase");
            Settle(navigator);
            double view = navigator.viewport.ActualWidth;
            double box = navigator.RenderedBoxes().Single(b => ReferenceEquals(b.Node, section)).Bounds.SizeX;
            var (left, right) = navigator.LabelPlateOnScreen(section);
            Assert.True(left >= 0 && right <= view && right - left > view / 2, $"the plate from {left} to {right}, the view {view} wide, the box {box} units");
        }, width: 500);
    }

    /// <summary>A plate wider than the widest picture drawn sharp takes its picture in rows: each
    /// row stands on the plate where the one before it ends, and shows its own part of the picture.</summary>
    [Fact]
    public void A_picture_in_rows_lies_on_the_plate_from_end_to_end()
    {
        var mesh = DeepStructureControl.FoldedPlateMesh(6, 0.4, 2);
        Assert.Equal(new Rect3D(-3, -0.2, 0, 6, 0.4, 0), mesh.Bounds);
        // Corners in the order left and right at the foot, right and left at the head.
        Assert.Equal(new[] { -3.0, 0, 0, -3, 0, 3, 3, 0 }, mesh.Positions.Select(p => p.X));
        Assert.Equal(new[] { (0.0, 0.5), (1, 0.5), (1, 0), (0, 0), (0, 1), (1, 1), (1, 0.5), (0, 0.5) },
            mesh.TextureCoordinates.Select(p => (p.X, p.Y)));
        Assert.Equal(12, mesh.TriangleIndices.Count);
    }

    [Fact]
    public void Lit_by_colours_alone_it_looks_as_drawn_again()
    {
        var root = SoggettoPhraseTests.PieceWithSoggetti();
        WithNavigator(root, navigator =>
        {
            var section = CantusTrunk.SectionsOf(root)[1].Node;
            DoubleClick(navigator, section);
            PumpUntil(() => navigator.PhraseShownOn(section) is not null, "no phrase");
            Settle(navigator);
            var before = navigator.DescribeDrawing().ToList();
            Assert.Contains(before, line => line.Contains("with a phrase"));
            navigator.SelectNode(section, moveCamera: false);
            Assert.Equal(before, navigator.DescribeDrawing().ToList());
        });
    }

    /// <summary>Drawn at other sizes, as the wheel does: the phrase stays on the face throughout,
    /// the picture of the size before until the new one is engraved.</summary>
    [Fact]
    public void Nearer_with_the_wheel_the_phrase_stays_and_is_engraved_again()
    {
        var root = SoggettoPhraseTests.PieceWithSoggetti();
        WithNavigator(root, navigator =>
        {
            var section = CantusTrunk.SectionsOf(root)[1].Node;
            DoubleClick(navigator, section);
            PumpUntil(() => navigator.PhraseShownOn(section) is not null, "no phrase");
            Settle(navigator);
            var before = navigator.PhraseShownOn(section)!;
            var middle = new Point(navigator.viewport.ActualWidth / 2, navigator.viewport.ActualHeight / 2);
            for (int i = 0; i < 4; i++)
            {
                navigator.TurnWheelAt(middle, 120);
                int drawings = navigator.FullDrawings;
                PumpUntil(() =>
                {
                    Assert.True(navigator.PhraseShownOn(section) is not null, $"gone at notch {i + 1}");
                    return navigator.FullDrawings > drawings;
                }, "not drawn again");
            }
            Settle(navigator);
            var after = navigator.PhraseShownOn(section)!;
            Assert.True(after.PixelHeight > before.PixelHeight * 1.1, $"{before.PixelHeight} high before, {after.PixelHeight} after");
        });
    }

    /// <summary>
    /// D508 twelfth amendment (2026-12-25, his "when I click on the representation of the score,
    /// have it play"), with real presses: a click on the notes asks for their phrase, once for a
    /// double-click too; one on the name, on another node or on empty space asks for silence.
    /// </summary>
    [Fact]
    public void A_click_on_the_notes_asks_for_their_phrase_and_one_elsewhere_for_silence()
    {
        var root = SoggettoPhraseTests.PieceWithSoggetti();
        WithNavigator(root, navigator =>
        {
            navigator.Focusable = false;   // a press would give this window the keyboard
            var asked = new List<(INotatedPhrase? Phrase, ulong Start)>();
            navigator.PhraseSoundRequested += (_, e) => asked.Add((e.Phrase, e.Start));
            var mouse = new SyntheticMouse(navigator);
            void Click(Point place, int afterMilliseconds = 2000)
            {
                navigator.PointerPlaceInTests = place;
                mouse.MoveTo(navigator.viewport, place);
                mouse.Click(afterMilliseconds);
                Pump();
            }

            // In the whole tree no notes are shown: a click on a section plays nothing.
            var section = CantusTrunk.SectionsOf(root)[1].Node;
            var record = CantusTrunk.Of(root)!.PlanSections![1];
            var toView = navigator.modelContainer.TransformToAncestor(navigator.viewport);
            var box = navigator.RenderedBoxes().Single(b => ReferenceEquals(b.Node, section)).Bounds;
            Click(toView.Transform(new Point3D(box.X + box.SizeX / 2, box.Y + box.SizeY / 2, box.Z + box.SizeZ)));
            Assert.Equal(new[] { ((INotatedPhrase?)null, 0UL) }, asked);

            DoubleClick(navigator, section);
            PumpUntil(() => navigator.PhraseShownOn(section) is not null, "no phrase");
            Settle(navigator);
            var (left, right) = navigator.LabelPlateOnScreen(section);
            Point On(double along) => new(left + (right - left) * along, navigator.viewport.ActualHeight / 2);

            // From end to end of the notes' white ground: the notes, then the name.
            foreach (double along in new[] { 0.15, 0.3, 0.5, 0.75, 0.98 })
            {
                asked.Clear();
                Click(On(along));
                Assert.Equal(((INotatedPhrase?)record.SoggettoPhrase, record.Start), Assert.Single(asked));
                Assert.NotNull(navigator.PhraseShownOn(section));
            }
            asked.Clear();
            Click(On(0.05));
            Assert.Equal((null, 0UL), Assert.Single(asked));

            // The second press of a double-click asks for nothing more.
            asked.Clear();
            Click(On(0.5));
            Click(On(0.5), afterMilliseconds: 120);
            Assert.Equal(((INotatedPhrase?)record.SoggettoPhrase, record.Start), Assert.Single(asked));
            Settle(navigator);

            asked.Clear();
            Click(new Point(5, 5));
            Assert.Equal((null, 0UL), Assert.Single(asked));

            asked.Clear();
            navigator.TreeRoot = null;
            Assert.Equal((null, 0UL), Assert.Single(asked));
        }, ownPlace: true);
    }

    /// <summary>
    /// D508 thirteenth amendment (2026-12-25, his "yes, mark the note that is sounding"): the note
    /// told has a teal ground on the face of the section that shows its phrase and on no other;
    /// the ground moves with the notes, stays when the face is drawn again, and goes at the end.
    /// </summary>
    [Fact]
    public void The_note_that_sounds_is_marked_on_its_sections_face()
    {
        var root = SoggettoPhraseTests.PieceWithSoggetti();
        WithNavigator(root, navigator =>
        {
            var section = CantusTrunk.SectionsOf(root)[1].Node;
            var phrase = CantusTrunk.Of(root)!.PlanSections![1].SoggettoPhrase!;
            DoubleClick(navigator, section);
            PumpUntil(() => navigator.PhraseShownOn(section) is not null, "no phrase");
            Settle(navigator);
            Assert.Empty(navigator.MarkedOn(section));

            double reached = 0.1;   // the name's end
            for (int note = 0; note < phrase.Notes.Count; note++)
            {
                navigator.MarkSoundingNote((phrase, note));
                var marks = navigator.MarkedOn(section);
                Assert.NotEmpty(marks);
                Assert.All(marks, m => Assert.True(m.Left > reached && m.Right > m.Left && m.Right <= 1, $"note {note}: {m} after {reached}"));
                reached = marks[^1].Left;
                Assert.All(navigator.RenderedBoxes().Select(b => b.Node).Where(n => !ReferenceEquals(n, section)), n => Assert.Empty(navigator.MarkedOn(n)));
                WritePictureWhenAsked(navigator, $"note {note + 1} sounding");
            }

            // Drawn again, nearer, it keeps its mark; with another phrase's note it has none.
            var middle = new Point(navigator.viewport.ActualWidth / 2, navigator.viewport.ActualHeight / 2);
            navigator.TurnWheelAt(middle, 120);
            Settle(navigator);
            Assert.NotEmpty(navigator.MarkedOn(section));
            navigator.MarkSoundingNote((new SoggettoPhraseRecord { Notes = phrase.Notes }, 0));
            Assert.Empty(navigator.MarkedOn(section));
            navigator.MarkSoundingNote((phrase, 0));
            Assert.NotEmpty(navigator.MarkedOn(section));
            navigator.MarkSoundingNote(null);
            Assert.Empty(navigator.MarkedOn(section));
        });
    }

    /// <summary>
    /// D508 fourteenth amendment (2026-12-25, his "Hovering over the blue notes should open a little
    /// explanatory window that explains it"): the help card opens on the blue notes and nowhere
    /// else on the face, links the word to the Glossary, and goes at a press or as the pointer leaves.
    /// </summary>
    [Fact]
    public void The_blue_notes_have_a_help_card_that_says_what_they_are()
    {
        var root = SoggettoPhraseTests.PieceWithSoggetti();
        WithNavigator(root, navigator =>
        {
            navigator.Focusable = false;   // a press would give this window the keyboard
            HelpCard.CardPlaceInTests = new Point(-4000, -4000);
            var section = CantusTrunk.SectionsOf(root)[1].Node;
            var record = CantusTrunk.Of(root)!.PlanSections![1];
            var phrase = record.SoggettoPhrase!;
            DoubleClick(navigator, section);
            PumpUntil(() => navigator.PhraseShownOn(section) is not null, "no phrase");
            Settle(navigator);

            // Where the blue notes stand: from the first one's ground to the last one's.
            navigator.MarkSoundingNote((phrase, phrase.SoggettoFirstNote - 1));
            double from = navigator.MarkedOn(section)[0].Left;
            navigator.MarkSoundingNote((phrase, phrase.SoggettoFirstNote + phrase.SoggettoNoteCount - 2));
            double to = navigator.MarkedOn(section)[^1].Right;
            navigator.MarkSoundingNote(null);
            Assert.True(from > 0.15 && to > from + 0.05 && to < 0.99, $"from {from} to {to}");

            var mouse = new SyntheticMouse(navigator);
            var (left, right) = navigator.LabelPlateOnScreen(section);
            void PointAt(double along, double above = 0)
            {
                var place = new Point(left + (right - left) * along, navigator.viewport.ActualHeight / 2 - above);
                navigator.PointerPlaceInTests = place;
                mouse.MoveTo(navigator.viewport, place);
                Pump();
            }
            void Wait(int milliseconds)
            {
                var end = DateTime.UtcNow.AddMilliseconds(milliseconds);
                while (DateTime.UtcNow < end) { Pump(); Thread.Sleep(5); }
            }
            Border Blue() => record.NoVoiceEntersWithSoggetto ? navigator.soggettoNotesNoVoiceEntersWith : navigator.soggettoNotes;

            foreach (bool noVoice in new[] { false, true })
            {
                record.NoVoiceEntersWithSoggetto = noVoice;
                PointAt((from + to) / 2);
                PumpUntil(() => HelpCard.Hovering is not null, "no card on the blue notes");
                var (card, of) = HelpCard.Hovering!.Value;
                Assert.Same(Blue(), of);
                Assert.Equal("Soggetto", card.TitleText.Text);
                var words = card.BodyPanel.Children.OfType<TextBlock>().ToList();
                Assert.Equal("soggetto", Assert.Single(words.SelectMany(w => w.Inlines.OfType<Hyperlink>())).Tag);
                Assert.True(HelpCard.IsEditable(of));
                // The card's place on the face is the blue notes' own, which it is set beside.
                Assert.Equal(left + (right - left) * from, of.TranslatePoint(new Point(0, 0), navigator.viewport).X, 0.6);
                Assert.Equal((right - left) * (to - from), of.ActualWidth, 0.6);
                WritePictureWhenAsked((FrameworkElement)card.Content, noVoice ? "card, no voice enters" : "card");

                // Along the blue notes it stays the same card; beside them it goes.
                PointAt(from + 0.002);
                PointAt(to - 0.002);
                Assert.True(HelpCard.GetPointerIsOnDrawn(of));
                Assert.Same(card, HelpCard.Hovering?.Card);
                PointAt(from - 0.01);
                PumpUntil(() => HelpCard.Hovering is null, "the card stayed");
            }

            // On the black notes, the name, another node or empty space none opens.
            foreach (double along in new[] { from - 0.01, to + 0.01, 0.05 })
            {
                PointAt(along);
                Assert.False(HelpCard.GetPointerIsOnDrawn(Blue()));
            }
            PointAt((from + to) / 2, above: 200);
            Assert.False(HelpCard.GetPointerIsOnDrawn(Blue()));
            Wait(HelpCard.ShowDelayMilliseconds + 150);
            Assert.Null(HelpCard.Hovering);

            // A press, which plays the phrase, takes the card away; it does not open again under it.
            var asked = new List<INotatedPhrase?>();
            navigator.PhraseSoundRequested += (_, e) => asked.Add(e.Phrase);
            PointAt((from + to) / 2);
            PumpUntil(() => HelpCard.Hovering is not null, "no card");
            mouse.Click(2000);
            Pump();
            Assert.Null(HelpCard.Hovering);
            Assert.Same(phrase, Assert.Single(asked));
            PointAt((from + to) / 2 + 0.01);
            Wait(HelpCard.ShowDelayMilliseconds + 150);
            Assert.Null(HelpCard.Hovering);
        }, ownPlace: true);
    }

    /// <summary>
    /// D508 fifteenth amendment (2026-12-26, his "yes, show the voices' phrases in notation too"): a
    /// voice's phrase brought forward shows its own notes; so do that voice's other phrases as near
    /// as they stand, and the other voices, which turn faint, do not.
    /// </summary>
    [Fact]
    public void A_voices_phrase_brought_forward_shows_its_own_notes()
    {
        var (root, score) = VoicePhraseNotesTests.Piece();
        WithNavigator(root, navigator =>
        {
            Settle(navigator);
            AssertNoPhrase(navigator, "the whole tree in view");
            foreach (string name in new[] { "Alto 1", "Soprano 2", "Alto 2" })
            {
                var phrase = VoicePhraseNotesTests.Phrase(root, name);
                DoubleClick(navigator, phrase);
                PumpUntil(() => navigator.PhraseShownOn(phrase) is not null, $"{name} shows no notes");
                Settle(navigator);
                Assert.All(navigator.RenderedBoxes().Select(b => b.Node).Where(n => n.BranchIndex != phrase.BranchIndex),
                    n => Assert.Null(navigator.PhraseShownOn(n)));
                WritePictureWhenAsked(navigator, "voice, " + name);
            }
        }, score: score);
    }

    /// <summary>A tree the score being worked on does not belong to has no notes to show.</summary>
    [Fact]
    public void Without_its_score_a_voices_phrase_shows_its_name()
    {
        var (root, _) = VoicePhraseNotesTests.Piece();
        WithNavigator(root, navigator =>
        {
            DoubleClick(navigator, VoicePhraseNotesTests.Phrase(root, "Alto 1"));
            Settle(navigator);
            AssertNoPhrase(navigator, "no score");
        });
    }

    /// <summary>An edit of the score shows on the face, the notes before standing there until the
    /// new ones are engraved; a phrase whose notes are all gone shows its name.</summary>
    [Fact]
    public void A_voices_phrase_follows_the_score()
    {
        var (root, score) = VoicePhraseNotesTests.Piece();
        WithNavigator(root, navigator =>
        {
            var alto = VoicePhraseNotesTests.Phrase(root, "Alto 1");
            DoubleClick(navigator, alto);
            PumpUntil(() => navigator.PhraseShownOn(alto) is not null, "no notes");
            Settle(navigator);
            var before = navigator.PhraseShownOn(alto);
            var notes = score.Measures.SelectMany(m => m.GetAllEvents()).OfType<ZyNote>()
                .Where(n => VoiceBranchNames.StaffName(score, n.Channel) == "Alto").ToList();

            // A change that is not one of notes leaves the picture; one of a note's pitch does not.
            notes[0].Velocity = 33;
            Settle(navigator);
            Assert.Same(before, navigator.PhraseShownOn(alto));
            notes[0].MidiNoteNum -= 3;
            PumpUntil(() =>
            {
                Assert.NotNull(navigator.PhraseShownOn(alto));
                return !ReferenceEquals(before, navigator.PhraseShownOn(alto));
            }, "the edit does not show");
            WritePictureWhenAsked(navigator, "voice, edited");

            foreach (var note in notes) ((ChannelBar_Voice)note.OwningBar!).RemoveEvent(note);
            PumpUntil(() => navigator.PhraseShownOn(alto) is null, "notes no longer in the score are shown");
        }, score: score);
    }

    /// <summary>A click on the notes asks for the voice's own phrase, on its own staff, from its first
    /// note's place; the note that sounds is marked; and each statement of the soggetto has the help
    /// card beside it, the free note between two statements none.</summary>
    [Fact]
    public void A_voices_phrase_is_played_marked_and_explained_as_a_sections_is()
    {
        var (root, score) = VoicePhraseNotesTests.Piece();
        WithNavigator(root, navigator =>
        {
            navigator.Focusable = false;   // a press would give this window the keyboard
            HelpCard.CardPlaceInTests = new Point(-4000, -4000);
            var alto = VoicePhraseNotesTests.Phrase(root, "Alto 2");
            DoubleClick(navigator, alto);
            PumpUntil(() => navigator.PhraseShownOn(alto) is not null, "no notes");
            Settle(navigator);

            var asked = new List<(INotatedPhrase? Phrase, ulong Start)>();
            navigator.PhraseSoundRequested += (_, e) => asked.Add((e.Phrase, e.Start));
            var mouse = new SyntheticMouse(navigator);
            var (left, right) = navigator.LabelPlateOnScreen(alto);
            void PointAt(double along)
            {
                var place = new Point(left + (right - left) * along, navigator.viewport.ActualHeight / 2);
                navigator.PointerPlaceInTests = place;
                mouse.MoveTo(navigator.viewport, place);
                Pump();
            }
            PointAt(0.5);
            mouse.Click(2000);
            Pump();
            var (played, start) = Assert.Single(asked);
            var phrase = Assert.IsType<VoicePhraseNotation>(played);
            Assert.Equal(("Alto 2", phrase.Notes[0].Start), (phrase.Title, start));
            Assert.Equal(new[] { 0, 1, 2, 4, 5 }, phrase.SoggettoNotes.Order());
            PointAt(0.6);
            mouse.Click(2000);
            Pump();
            Assert.Same(phrase, asked[1].Phrase);   // the same object, so that the second click ends it

            (double Left, double Right) Place(int note)
            {
                navigator.MarkSoundingNote((phrase, note));
                var marks = navigator.MarkedOn(alto);
                Assert.NotEmpty(marks);
                return (marks[0].Left, marks[^1].Right);
            }
            var places = Enumerable.Range(0, phrase.Notes.Count).Select(Place).ToList();
            navigator.MarkSoundingNote(null);
            Assert.All(places.Zip(places.Skip(1)), p => Assert.True(p.Second.Left > p.First.Left));

            var blue = navigator.soggettoNotesOfAVoice;
            Assert.True(HelpCard.IsEditable(blue));
            foreach (int note in new[] { 1, 4 })
            {
                PointAt((places[note].Left + places[note].Right) / 2);
                PumpUntil(() => HelpCard.Hovering is not null, $"no card on note {note + 1}");
                var (card, of) = HelpCard.Hovering!.Value;
                Assert.Same(blue, of);
                Assert.Equal("Soggetto", card.TitleText.Text);
                Assert.Equal(left + (right - left) * places[note == 1 ? 0 : 4].Left, of.TranslatePoint(new Point(0, 0), navigator.viewport).X, 0.6);
                WritePictureWhenAsked((FrameworkElement)card.Content, "card of a voice's blue notes");
                PointAt((places[3].Left + places[3].Right) / 2);
                Assert.False(HelpCard.GetPointerIsOnDrawn(blue));
                PumpUntil(() => HelpCard.Hovering is null, "the card stayed");
            }
            // Straight from one statement to the other, the card goes with the pointer.
            PointAt((places[1].Left + places[1].Right) / 2);
            PointAt((places[4].Left + places[4].Right) / 2);
            Assert.True(HelpCard.GetPointerIsOnDrawn(blue));
            Assert.Equal(left + (right - left) * places[4].Left, blue.TranslatePoint(new Point(0, 0), navigator.viewport).X, 0.6);
        }, ownPlace: true, score: score);
    }

    // Not a check: with ZZ_NAVIGATOR_FILE set to a piece, writes what the Navigator shows of it.
    [Fact]
    public void Pictures_of_a_piece_when_asked()
    {
        if (Environment.GetEnvironmentVariable("ZZ_NAVIGATOR_FILE") is not { Length: > 0 } file) return;
        var score = Zylafaun.Services.Serialization.CompositionFileService.Load(file).Composition;
        var root = score.GenerativeTree!;
        WithNavigator(root, navigator =>
        {
            foreach (string name in Environment.GetEnvironmentVariable("ZZ_NAVIGATOR_NODES")!.Split(','))
            {
                var node = root.SelfAndDescendants().First(n => n.Name == name);
                DoubleClick(navigator, node);
                PumpUntil(() => navigator.PhraseShownOn(node) is not null, $"{name} shows no notes");
                Settle(navigator);
                WritePictureWhenAsked(navigator, "of the piece, " + name);
            }
        }, width: 1700, score: score);
    }

    /// <summary>A piece from before the phrases were recorded shows the names alone.</summary>
    [Fact]
    public void A_section_without_the_record_keeps_its_name()
    {
        var root = SoggettoPhraseTests.PieceWithSoggetti();
        foreach (var record in CantusTrunk.Of(root)!.PlanSections!) record.SoggettoPhrase = null;
        WithNavigator(root, navigator =>
        {
            var section = CantusTrunk.SectionsOf(root)[1].Node;
            DoubleClick(navigator, section);
            Settle(navigator);
            AssertNoPhrase(navigator, "no phrase recorded");
            Assert.Contains(navigator.DescribeDrawing(), line => line.StartsWith("label: " + section.Name, StringComparison.Ordinal));
        });
    }

    private static void AssertNoPhrase(DeepStructureControl navigator, string when) =>
        Assert.True(!navigator.DescribeDrawing().Any(line => line.Contains("with a phrase")), when + ": a phrase is shown");

    private static void DoubleClick(DeepStructureControl navigator, DeepStructureNode node)
    {
        var arrival = navigator.DoubleClickNode(node);
        PumpUntil(() => arrival.IsCompleted, "the camera did not arrive");
        arrival.GetAwaiter().GetResult();
    }

    /// <summary>D508 sixteenth amendment: the Contents of a voice's phrase, in the node's menu, are
    /// read from the score as it stands when the menu opens.</summary>
    [Fact]
    public void The_contents_of_a_voices_phrase_follow_the_score()
    {
        var (root, score) = VoicePhraseNotesTests.Piece();
        score.GenerativeTree = root;
        var phrase = VoicePhraseNotesTests.Phrase(root, "Alto 1");
        phrase.PhraseRecord = new VoicePhraseRecord { Section = 1 };
        WithNavigator(root, navigator =>
        {
            string Said() => string.Join("|", navigator.BuildContentsSubmenu(phrase)!.Items.OfType<MenuItem>().Select(i => (string)i.Header));
            Assert.Contains("Enters with the soggetto at bar 2", Said());
            foreach (var note in score.Measures.SelectMany(m => m.GetAllEvents()).OfType<ZyNote>()) note.Role = NoteRoleRecord.Untagged;
            Assert.Contains("Free in this phrase", Said());
        }, score: score);
    }

    /// <summary>Long enough for the drawing that follows a camera's rest, and for an engraving.</summary>
    private static void Settle(DeepStructureControl navigator)
    {
        var end = DateTime.UtcNow + DeepStructureControl.RedrawAfterCameraRestsFor + System.TimeSpan.FromMilliseconds(600);
        while (DateTime.UtcNow < end) { Pump(); Thread.Sleep(5); }
    }

    private static void WithNavigator(DeepStructureNode root, Action<DeepStructureControl> check, double width = 1100, bool ownPlace = false, Composition? score = null)
    {
        Exception? error = null;
        var t = new Thread(() =>
        {
            try
            {
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
                EnsureApplicationResources();
                var navigator = new DeepStructureControl();
                var place = ownPlace ? SyntheticMouse.PlaceOfAWindowOfItsOwn : new Point(-4000, -4000);
                var window = new Window
                {
                    Left = place.X, Top = place.Y, Width = width, Height = 650,
                    ShowActivated = false, ShowInTaskbar = false, Content = navigator
                };
                window.Show();
                try
                {
                    Pump();
                    navigator.ScoreOfTree = shown => ReferenceEquals(shown, score?.GenerativeTree) ? score : null;
                    navigator.TreeRoot = new CompositionFormTreeRoot("A piece", root);
                    Pump();
                    check(navigator);
                }
                finally { window.Close(); }
            }
            catch (Exception ex) { error = ex; }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
    }

    private static void EnsureApplicationResources()
    {
        if (Application.Current != null) return;
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        foreach (var name in new[] { "Colors", "ButtonStyles", "ComboBoxStyles", "ScrollBarStyles", "DialogLite", "ChantSectionGroupBox" })
            app.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri($"pack://application:,,,/Zylafaun;component/Styles/{name}.xaml", UriKind.Absolute)
            });
    }

    // Not a check: with ZZ_NAVIGATOR_PNG set to a folder, writes what the Navigator shows.
    private static void WritePictureWhenAsked(FrameworkElement view, string name)
    {
        if (Environment.GetEnvironmentVariable("ZZ_NAVIGATOR_PNG") is not { Length: > 0 } folder) return;
        Pump();
        var bitmap = new RenderTargetBitmap((int)view.ActualWidth, (int)view.ActualHeight, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
        bitmap.Render(view);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(Path.Combine(folder, $"navigator-{name}.png"));
        encoder.Save(file);
    }

    private static void PumpUntil(Func<bool> done, string otherwise)
    {
        var limit = DateTime.UtcNow.AddSeconds(15);
        while (!done())
        {
            Assert.True(DateTime.UtcNow < limit, otherwise);
            Pump();
            Thread.Sleep(5);
        }
    }

    private static void Pump()
    {
        for (int i = 0; i < 6; i++)
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
        }
    }
}
