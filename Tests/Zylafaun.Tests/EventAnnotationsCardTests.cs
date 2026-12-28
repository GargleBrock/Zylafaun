using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Controls;
using Xunit;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Models;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.Figures;
using Zylafaun.Services.Generators.Counterpoint.NoteRoles;
using Zylafaun.Services.Generators.GregorianChant.Cadence;
using Zylafaun.Services.Generators.GregorianChant.NoteRoles;
using Zylafaun.Services.Styles;
using Zylafaun.Views;
using Zylafaun.Views.Help;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The help card of the Event Data window's Annotations tab: it names the entries the tab
    /// shows for the event, each with its explanation (D292), and it can be edited (D595).
    /// </summary>
    public class EventAnnotationsCardTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        /// <summary>The card of every kind of event the tab can show, by a name for the case.</summary>
        private static List<(string Name, string Card)> EveryCard()
        {
            var cards = new List<(string, string)>();
            var c = new Composition(surfaceChannelCount: 2, initialMeasureCount: 1);
            foreach (int ch in new[] { 1, 2 })
                foreach (ulong at in new[] { 0UL, Q })
                    NotePlacement.PlaceNote(c.Measures.ToList(), c.ChannelCount, at, 60 + ch, new MetricLength(4), 90, ch);
            var note = c.Measures.SelectMany(m => m.GetChannelBar(1)!.Events).OfType<ZyNote>().First();
            var other = c.Measures.SelectMany(m => m.GetChannelBar(1)!.Events).OfType<ZyNote>().Last();
            note.SourceKind = other.SourceKind = EventSourceKind.Generated;
            note.Composition = c;
            var dlg = new EventPropertiesDialog(note);
            var tab = (TabItem)dlg.FindName("NoteAnnotationsTab");

            void Read(string name) => cards.Add((name, HelpCard.GetText(tab)));
            void Show(string name, Action<ZyNote> set)
            {
                note.Role = default;
                note.Provenance = default;
                note.Annotation = null;
                note.AnalysisAnnotation = null;
                note.AlteredByUser = false;
                set(note);
                dlg.UpdateEvent(note);
                Read(name);
            }

            Show("nothing recorded", _ => { });
            dlg.ShowGroup(new ChannelEvent[] { note, other });
            Read("several events");
            dlg.ShowNothing();
            Read("no event");
            Show("altered by the user", n => n.AlteredByUser = true);

            foreach (var d in Enum.GetValues<DissonanceRole>())
                Show($"dissonance {d}", n => n.Role = CounterpointNoteRole.Make(d));
            Show("against a suspension", n =>
            {
                n.Role = CounterpointNoteRole.Make();
                n.Annotation = Record(charges: new NoteChargeEntry("Suspension76", 1.5, AgainstHeldTone: true));
            });
            foreach (var r in Enum.GetValues<CadenceRole>())
                foreach (var device in Enum.GetValues<CadenceDevice>())
                    foreach (bool closes in new[] { false, true })
                        Show($"cadence role {r} {device} {closes}", n => n.Role = CounterpointNoteRole.Make(cadence: r, device: device, closesTheCadence: closes));
            foreach (var f in Enum.GetValues<FigureKind>())
                Show($"figure {f}", n => n.Role = CounterpointNoteRole.Make(figure: f, figureIndex: 1));
            foreach (var s in Enum.GetValues<ImitationEntryState>())
                Show($"entry {s}", n => n.Role = CounterpointNoteRole.Make(entry: new ImitationEntryTag(2, 1, 4, 3, s, true, false, default)));

            foreach (var b in Enum.GetValues<NoteBindingKind>())
                Show($"binding {b}", n => n.Annotation = Record(b));
            Show("everything in the generation record", n =>
            {
                n.AlteredByUser = true;
                n.Annotation = Record(NoteBindingKind.FreeDraw, new NoteChargeEntry("PassingTone", 0.5)) with
                { GeneratedPitch = 72, ShapeDrawn = 1, WrittenAgainstGiven = 3 };
            });
            foreach (int above in new[] { -3, -1, 0, 7 })
                Show($"place {above}", n => n.Annotation = Record() with { Phrase = 2, AboveFinal = 7, AboveLowestVoice = above });
            foreach (var p in Enum.GetValues<NoteCadencePlace>())
                Show($"cadence place {p}", n => n.Annotation = Record() with { Cadence = Cadence(p, NoteCadenceKind.LowestFromTheFifth, false) });
            foreach (var k in Enum.GetValues<NoteCadenceKind>())
                Show($"cadence kind {k}", n => n.Annotation = Record() with { Cadence = Cadence(NoteCadencePlace.Arrival, k, false) });
            Show("cadence evaded", n => n.Annotation = Record() with { Cadence = Cadence(NoteCadencePlace.Arrival, NoteCadenceKind.LowestFromTheFifth, true) });
            foreach (var r in Enum.GetValues<CadenceRole>())
                Show($"cadence planned role {r}", n =>
                {
                    n.Role = CounterpointNoteRole.Make(cadence: r);
                    n.Annotation = Record() with { Phrase = 1, AboveFinal = 0, AboveLowestVoice = 4, Cadence = Cadence(NoteCadencePlace.Arrival, NoteCadenceKind.LowestFromTheFifth, false) };
                });

            foreach (var r in Enum.GetValues<SourceRelationKind>())
            {
                c.CantusSource = null;
                Show($"source {r}, not at hand", n => n.Provenance = new NoteProvenance(0, r));
                c.CantusSource = new[] { new CantusSourceTone(0UL, Q, 62, TieFlags.None) };
                Show($"source {r}", n => n.Provenance = new NoteProvenance(0, r));
            }

            Show("analysis", n => n.AnalysisAnnotation = new AnalysisAnnotation("a battery, a run", new[]
            {
                "Source", "Root", "Degree", "Authority", "Hindemith", "Dissonance release", "Dissonant capture",
                "Prospect", "Retrospect", "Revelation", "Piece so far", "Events to close", "A label no one wrote about",
            }.Select(l => new AnalysisLine(l, "1")).ToList()));

            foreach (var o in Enum.GetValues<ChantNoteOrigin>())
                Show($"chant origin {o}", n => n.Role = ChantNoteRole.Make(origin: o));
            foreach (var f in Enum.GetValues<ChantMelodicFunction>())
                Show($"chant function {f}", n => n.Role = ChantNoteRole.Make(function: f));
            foreach (var r in Enum.GetValues<CadentialEventRole>())
                Show($"chant cadence {r}", n => n.Role = ChantNoteRole.Make(ChantNoteFlags.StartOfWord, ChantNoteOrigin.AuthoredCell, r, true, 2));
            dlg.UpdateEvent(new ZyAMNote(0UL, Q) { SourceKind = EventSourceKind.Generated, Role = ChantNoteRole.Make(origin: ChantNoteOrigin.WordProfile, formulaPosition: 1) });
            Read("chant, a note without metre");
            return cards;
        }

        private static NoteAnnotationRecord Record(NoteBindingKind binding = NoteBindingKind.FreeDraw, params NoteChargeEntry[] charges) =>
            new(61, 0, (long)Q, binding, 255, -1, 0.25, 8, charges);

        private static NoteCadenceRecord Cadence(NoteCadencePlace place, NoteCadenceKind kind, bool evaded) =>
            new(1, place, kind, true, true, true, evaded, false, false, 9, 7, NoteCadenceVoicePart.RisesByStep, 0, false, 0);

        /// <summary>Every value the tab can show has words in the page, and the page holds no
        /// words that no card shows.</summary>
        [Fact]
        public void Every_entry_has_its_words_and_every_word_of_the_page_is_shown()
        {
            TestApplication.RunOnApplicationThread(() =>
            {
                var cards = EveryCard();
                var without = cards.Where(c => c.Card.Contains("No description is written", StringComparison.Ordinal)).ToList();
                Assert.Equal("analysis", Assert.Single(without).Name);   // the label no one wrote about
                Assert.Single(System.Text.RegularExpressions.Regex.Matches(without[0].Card, "No description is written"));

                string page = Path.Combine(AppContext.BaseDirectory, "Help", "Content", EventPropertiesDialog.CardPage);
                var unused = StyleValueMeanings.Load(page).Entries.Values
                    .Where(e => !cards.Any(c => c.Card.Contains(e.Text, StringComparison.Ordinal))).Select(e => e.Key).ToList();
                Assert.True(unused.Count == 0, "No card shows the words written under: " + string.Join(", ", unused));
            });
        }

        /// <summary>The whole way of an edit: the pencil, a box for each explanation under its
        /// heading, Save, the page in the project and the one beside the program, and the card
        /// of the next event that shows the same entry.</summary>
        [Fact]
        public void The_card_can_be_edited_and_the_edit_is_kept_in_the_help_page()
        {
            string folder = Path.Combine(Path.GetTempPath(), $"annotation-card-{Guid.NewGuid():N}");
            string content = Path.Combine(folder, "Help", "Content"), beside = Path.Combine(folder, "beside");
            Directory.CreateDirectory(content);
            Directory.CreateDirectory(beside);
            string source = Path.Combine(AppContext.BaseDirectory, "Help", "Content", EventPropertiesDialog.CardPage);
            string page = Path.Combine(content, EventPropertiesDialog.CardPage), copy = Path.Combine(beside, EventPropertiesDialog.CardPage);
            File.Copy(source, page);
            File.Copy(source, copy);
            try
            {
                TestApplication.RunOnApplicationThread(() =>
                {
                    string? rootBefore = HelpCardSource.SourceRootOverride;
                    HelpCardSource.SourceRootOverride = folder;
                    HelpPageCardWords.PagesFolderInTests = beside;
                    try
                    {
                        var note = CadenceNote();
                        var dlg = new EventPropertiesDialog(note);
                        var tab = (TabItem)dlg.FindName("NoteAnnotationsTab");
                        Assert.True(HelpCard.IsEditable(tab));

                        var card = new HelpCardWindow(HelpCard.GetTitle(tab), HelpCard.GetText(tab), "", "")
                        {
                            MakeParts = HelpCard.GetParts(tab), Left = -4000, Top = -4000, ShowActivated = false,
                            WindowStartupLocation = System.Windows.WindowStartupLocation.Manual,
                        };
                        card.Show();
                        try
                        {
                            card.OpenEditor();
                            var children = card.PartsEditPanel.Children.OfType<System.Windows.UIElement>().ToList();
                            var boxes = children.OfType<TextBox>().ToList();
                            Assert.Equal(HelpCard.GetParts(tab)!().Count, boxes.Count);   // every part of it can be edited
                            var kind = boxes.Single(b => b.Text == "The lowest voice falls a fifth or rises a fourth onto the goal note.");
                            var above = (StackPanel)children[children.IndexOf(kind) - 1];
                            Assert.Equal("Kind of cadence", string.Concat(((TextBlock)above.Children[0]).Inlines
                                .OfType<System.Windows.Documents.Run>().Select(r => r.Text)));

                            kind.Text = "His own words.\r\nA second line.";
                            card.SaveEditButton.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                            Assert.False(card.IsEditing);
                            Assert.False(card.EditStatusText.IsVisible);
                        }
                        finally
                        {
                            card.CloseOnce();
                        }

                        var before = StyleValueMeanings.Load(source).Entries;
                        foreach (string written in new[] { page, copy })
                        {
                            var now = StyleValueMeanings.Load(written).Entries;
                            Assert.Equal("His own words.\nA second line.", now["KindOfCadence/LowestFromTheFifth"].Text);
                            Assert.Equal(before.Keys.OrderBy(k => k), now.Keys.OrderBy(k => k));
                            Assert.Equal(new[] { "KindOfCadence/LowestFromTheFifth" }, before.Keys.Where(k => before[k].Text != now[k].Text));
                        }
                        dlg.UpdateEvent(CadenceNote());
                        Assert.Contains("**Kind of cadence**\n  His own words.\n  A second line.\n**Lowest voice**", HelpCard.GetText(tab));
                    }
                    finally
                    {
                        HelpPageCardWords.PagesFolderInTests = null;
                        HelpCardSource.SourceRootOverride = rootBefore;
                    }
                });
            }
            finally
            {
                Directory.Delete(folder, recursive: true);
            }
        }

        /// <summary>A note with nearly everything the tab can show of a counterpoint piece.</summary>
        private static ZyNote CadenceNote() => new(0UL, Q, 61, 90, 1)
        {
            SourceKind = EventSourceKind.Generated,
            Role = CounterpointNoteRole.Make(DissonanceRole.Suspension76, CadenceRole.Cantizans, figure: FigureKind.Soggetto, figureIndex: 1,
                entry: new ImitationEntryTag(2, 1, 4, 3, ImitationEntryState.Realized, true, false, default)),
            Provenance = new NoteProvenance(0, SourceRelationKind.Identical),
            Annotation = Record(NoteBindingKind.CadencePin, new NoteChargeEntry("Suspension76", 0.5)) with
            {
                ShapeDrawn = 1, WrittenAgainstGiven = 3, Phrase = 2, AboveFinal = 7, AboveLowestVoice = 4,
                Cadence = Cadence(NoteCadencePlace.LastBeforeArrival, NoteCadenceKind.LowestFromTheFifth, false),
            },
        };

        /// <summary>Found 2026-12-27: this card is taller than the screen, and its pencil stood
        /// on the part that was cut off. The words scroll and the pencil stays in sight. The card
        /// and its open editor are drawn to two pictures: EVENT_ANNOTATION_CARD_PICTURES, a folder.</summary>
        [Fact]
        public void A_card_taller_than_the_screen_scrolls_and_its_pencil_stays_in_sight()
        {
            string folder = Environment.GetEnvironmentVariable("EVENT_ANNOTATION_CARD_PICTURES") ?? "";
            if (folder.Length > 0) Directory.CreateDirectory(folder);
            TestApplication.RunOnApplicationThread(() =>
            {
                var dlg = new EventPropertiesDialog(CadenceNote());
                var tab = (TabItem)dlg.FindName("NoteAnnotationsTab");
                var card = new HelpCardWindow(HelpCard.GetTitle(tab), HelpCard.GetText(tab), "", "")
                {
                    MakeParts = HelpCard.GetParts(tab), CanEdit = true, Left = -4000, Top = -4000, ShowActivated = false,
                    WindowStartupLocation = System.Windows.WindowStartupLocation.Manual,
                };
                card.Show();
                try
                {
                    card.UpdateLayout();
                    double screen = System.Windows.SystemParameters.WorkArea.Height;
                    var pencil = (Button)card.FindName("EditButton");
                    double pencilsLowerEdge = pencil.TranslatePoint(new System.Windows.Point(0, pencil.ActualHeight), card).Y;
                    Assert.True(card.ActualHeight - 24 <= screen, $"the card is {card.ActualHeight:F0} high on a screen of {screen:F0}");
                    Assert.True(pencil.IsVisible && pencilsLowerEdge <= card.ActualHeight - 12, $"the pencil ends at {pencilsLowerEdge:F0} on a card {card.ActualHeight:F0} high");
                    Assert.Contains("**Debugging**", HelpCard.GetText(tab));
                    var scroll = (ScrollViewer)card.FindName("BodyScroll");
                    Assert.True(scroll.ExtentHeight <= scroll.ViewportHeight || scroll.ComputedVerticalScrollBarVisibility == System.Windows.Visibility.Visible);
                    if (folder.Length == 0) return;
                    double shown = card.ActualHeight, words = scroll.ExtentHeight, inSight = scroll.ViewportHeight;
                    Draw(card, Path.Combine(folder, "card.png"));
                    card.OpenEditor();
                    card.UpdateLayout();
                    Draw(card, Path.Combine(folder, "editor.png"));
                    File.WriteAllText(Path.Combine(folder, "heights.txt"),
                        $"card {shown:F0}, editor {card.ActualHeight:F0}, screen work area {screen:F0}, words {words:F0} in {inSight:F0}");
                }
                finally
                {
                    card.CloseOnce();
                }
            });
        }

        private static void Draw(System.Windows.Window window, string path)
        {
            var content = (System.Windows.FrameworkElement)window.Content;
            var picture = new System.Windows.Media.Imaging.RenderTargetBitmap((int)(content.ActualWidth * 1.5 + 40), (int)(content.ActualHeight * 1.5 + 40),
                144, 144, System.Windows.Media.PixelFormats.Pbgra32);
            picture.Render(content);
            var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
            png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(picture));
            using var file = File.Create(path);
            png.Save(file);
        }

        /// <summary>Writes every card to a text file: EVENT_ANNOTATION_CARDS_OUT.</summary>
        [Fact]
        public void Writes_every_card_to_a_file()
        {
            string? path = Environment.GetEnvironmentVariable("EVENT_ANNOTATION_CARDS_OUT");
            if (string.IsNullOrWhiteSpace(path)) return;
            TestApplication.RunOnApplicationThread(() =>
            {
                var text = new StringBuilder();
                foreach (var (name, card) in EveryCard()) text.Append("=== ").Append(name).Append('\n').Append(card).Append("\n\n");
                File.WriteAllText(path, text.ToString());
            });
        }
    }
}
